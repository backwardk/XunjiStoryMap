#requires -Version 7
# 对照发布包和本机重建的程序集，仅使用 Mono.Cecil 读取元数据。不会加载插件或运行游戏。
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishedDll,
    [Parameter(Mandatory)][string]$Core,
    [switch]$RequireExact,
    [string]$SourceRoot=(Split-Path -Parent $PSScriptRoot)
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $SourceRoot).Path
$spec=Get-Content -Raw -LiteralPath "$root/inputs.json" | ConvertFrom-Json -AsHashtable
if($spec.build -cne '27412509' -or $spec.revision -notmatch '^[1-9][0-9]*$' -or $spec.candidate -notmatch '^[a-f0-9]{64}$'){throw '未知构建'}
$before=(Resolve-Path -LiteralPath $PublishedDll).Path
$after=(Resolve-Path -LiteralPath "$root/bin/Release/net48/Xunji.StoryMap.dll").Path
if($before -eq $after){throw '请选择解压后的发布包 DLL，与本机重建文件分开。'}
if((Get-FileHash -LiteralPath $before).Hash -ne $spec.candidate){throw '发布包 DLL 与 inputs.json 记录不符'}
$cecil=(Resolve-Path -LiteralPath (Join-Path $Core 'Mono.Cecil.dll')).Path
$expectedCecil='7ae470288fff4a402899c254d0a76cefef55877f5c54f96e83c797cc5bb6e2f6'
if((Get-FileHash -LiteralPath $cecil).Hash -ine $expectedCecil){throw '请使用说明中指定的 BepInEx 5.4.23.5 的 Mono.Cecil.dll'}
if('Mono.Cecil.ModuleDefinition' -as [type]){throw '请用新的 pwsh -NoProfile 进程核对，避免复用已加载的 Mono.Cecil。'}
$tested=& "$PSScriptRoot/Test-PlayerBinary.ps1" -Dll $after -CecilPath $cecil
. "$PSScriptRoot/MethodStamp.ps1"

function Get-AssemblyInventory([string]$File) {
    $module=[Mono.Cecil.ModuleDefinition]::ReadModule((Resolve-Path -LiteralPath $File).Path)
    try {
        if($module.Assembly.Name.Name -cne 'Xunji.StoryMap' -or $module.Kind.ToString() -cne 'Dll'){
            throw '程序集名称或类型不符'
        }
        $items=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
        foreach($ref in $module.AssemblyReferences){$items.Add("Ref $($ref.FullName)",'')}
        foreach($resource in $module.Resources){
            $sha=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($resource.GetResourceData()))
            if($spec.outputs[$resource.Name] -ne $sha){throw "内嵌数据未固定 $($resource.Name)"}
            $items.Add("Resource $($resource.Name)",$sha)
        }
        foreach($type in $module.GetTypes()){
            $interfaces=($type.Interfaces | ForEach-Object { $_.InterfaceType.FullName }) -join ','
            $items.Add($type.FullName,"$($type.Attributes) $($type.BaseType) $interfaces")
            foreach($field in $type.Fields){
                $items.Add($field.FullName,"$($field.Attributes) $($field.Constant) $([Convert]::ToHexString($field.InitialValue))")
            }
            foreach($method in $type.Methods){
                $body=if($method.HasBody){Get-MethodStamp $method}else{'-'}
                $items.Add($method.FullName,"$($method.Attributes) $body")
            }
        }
        return $items
    } finally { $module.Dispose() }
}

$expected=Get-AssemblyInventory $before
$actual=Get-AssemblyInventory $after
$changes=@(
    foreach($key in $expected.Keys){
        if(!$actual.ContainsKey($key) -or $expected[$key] -cne $actual[$key]){$key}
    }
    foreach($key in $actual.Keys){if(!$expected.ContainsKey($key)){$key}}
)
if ($changes.Count) {throw "发现 $($changes.Count) 项差异，首项 $($changes[0])"}
if ($tested.resources -ne 8){throw '资源数量变化'}
if ($RequireExact -and $spec.candidate -ine $tested.sha256){
    throw '成员检查已通过，但文件摘要不同。请核对 dotnet --version、构建选项和源码版本。'
}
[ordered]@{
    build=$spec.build
    revision=$spec.revision
    candidate=$spec.candidate
    rebuilt=$tested.sha256
    byteIdentical=($spec.candidate -eq $tested.sha256)
    inventory=$expected.Count
    types=$tested.types
    resources=$tested.resources
    references=@($actual.Keys -clike 'Ref *').Count
    differences=$changes.Count
    playerOnly=$true
    gameLaunched=$false
} | ConvertTo-Json
