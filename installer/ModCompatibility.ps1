# 仅读取插件程序集标识与已知样本摘要。文件存在不代表本次已加载。
function Get-StoryMapCompatibility([string]$GameDir) {
 $six=Test-Path -LiteralPath (Join-Path $GameDir 'BepInEx/core/BepInEx.Core.dll') -PathType Leaf
 $coffee=0
 $save=0
 $uncertain=$false
 $plugins=Join-Path $GameDir 'BepInEx/plugins'
 if(Test-Path -LiteralPath $plugins -PathType Container){
  try{
   foreach($file in Get-ChildItem -LiteralPath $plugins -File -Recurse -Filter '*.dll'){
    try{$name=[Reflection.AssemblyName]::GetAssemblyName($file.FullName).Name}
    catch [BadImageFormatException]{continue}
    if($name -eq 'LOMAssistant'){
     $known=(Get-FileHash -LiteralPath $file.FullName).Hash -eq '4CA4653F34EB27A304D18D0FDBBFB26A4F7F001FD2F84F09E5D01835F40FFB0D'
     $coffee=[Math]::Max($coffee,1+[int]$known)
    }elseif($name -eq 'LOMSave2'){
     $known=(Get-FileHash -LiteralPath $file.FullName).Hash -in @(
      '4E31BA88DBEEC23C2D8F745DB6758E14AFA13FECDF45660DA2C14B4D24330855'
      '1B9F223FE33A58151324C50DC7244EE7159C714350DEEE14CAC2E32349887A30')
     $save=[Math]::Max($save,1+[int]$known)
    }
   }
  }catch{$uncertain=$true}
 }
 $notes=@(
  if($six){'检测到 BepInEx 6 核心文件。本包仅支持 5，请分开安装，勿覆盖共用加载器。'}
  if($coffee -eq 2){'发现咖啡伴侣 3.9.1。其随附加载器与本包不兼容，请分开使用。'}
  elseif($coffee){'发现咖啡伴侣，版本未经核对。已知 3.9.1 不宜同开。'}
  if($save -eq 2){'发现 LOMSave2 2.0.8。同开时寻迹江湖可能停用，请只启用其中一个。'}
  elseif($save){'发现 LOMSave2，版本未经核对。已知 2.0.8 不宜同开。'}
  if($uncertain){'部分插件无法核对，请自行检查兼容说明。'}
 )
 [pscustomobject]@{IncompatibleLoader=$six;Notes=$notes}
}
