#requires -Version 7
# 寻迹江湖 一键安装 / 卸载（STAGE2，2026-11-16）
# 用法：
#   安装： pwsh -File Install-StoryMap.ps1 -GameDir "<活侠传安装目录>"
#   卸载： pwsh -File Install-StoryMap.ps1 -GameDir "<活侠传安装目录>" -Uninstall
#   只检查不改： 加 -DryRun
# 做什么：
#   - 安装前给游戏目录（除 Mortal_Data、MonoBleedingEdge 的大文件只记大小和时间外）做一份摘要快照；
#   - 沿用已核对的 BepInEx，切换已知旧入口须明确同意，只放本插件和本插件的配置；没有 BepInEx 才把包里的 BepInEx 放进去；
#   - 要覆盖的已有文件先备份；所有改动写进清单（备份目录里）；
#   - 卸载按清单逆序：自己加的文件摘要没变才删，被覆盖的从备份还原，自己建的空目录删掉；
#     按安装前快照核对本包文件。游戏更新等外部变化按卸载前现场复核，另列在报告里。
#   - 不碰存档、不碰注册表、不联网。游戏在运行时拒绝执行。
# 安全：默认只认目录名里带 sandbox 的隔离副本；对正式游戏执行必须显式 -AllowFormalInstall。
param([Parameter(Mandatory)][string]$GameDir,[switch]$Uninstall,[switch]$DryRun,[switch]$AllowFormalInstall,[string]$BackupRoot='',[switch]$SwitchToWinHttp)
$ErrorActionPreference='Stop'
$package=$PSScriptRoot
$payload=Join-Path $package 'payload'
$loader=Join-Path $package 'loader'
$GameDir=(Resolve-Path -LiteralPath $GameDir).Path
if(!$BackupRoot){$BackupRoot=Join-Path $package 'backups'}
$key=([BitConverter]::ToString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($GameDir.ToLowerInvariant()))) -replace '-','').Substring(0,12)
$backup=Join-Path $BackupRoot $key
$manifestPath=Join-Path $backup 'install-manifest.json'
$bigDirs=@('Mortal_Data','MonoBleedingEdge')
$settings='BepInEx\config\local.mortal.storymap.xunji.cfg'
$legacyRel='BepInEx\plugins\MortalStoryMap\MortalStoryMap.dll'
$legacyPath=Join-Path $GameDir $legacyRel
$parkedPath=$legacyPath+'.xunji-disabled'
$legacyHash='D7D53C9557B0A3A6EDD389299D1F67F58A2ACB47A239D75C87E770E893B90ED1'
# BepInEx 运行游戏后自己会写的文件：卸载比对时单独列出，不算不一致
$runtimeNoise='^BepInEx[\\/](LogOutput\.log|cache[\\/].*|config[\\/]BepInEx\.cfg)$'

function Say($t){Write-Output $t}
function Rel([string]$p){[IO.Path]::GetRelativePath($GameDir,$p)}
function GamePath([string]$relative){
 $target=[IO.Path]::GetFullPath((Join-Path $GameDir $relative))
 if(!$target.StartsWith($GameDir.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)){throw "安装记录路径不属于当前游戏：$relative"}
 return $target
}
function Write-VerifiedFile([string]$source,[string]$target,[string]$expected,[bool]$overwrite){
 # 在目标文件夹写完并核对，再一次性换名。中途退出时原件仍完整。
 $stage=Join-Path (Split-Path -Parent $target) $stageName
 $stream=[IO.File]::Open($stage,'CreateNew','Write','None')
 try{
  try{
   $inputFile=[IO.File]::OpenRead($source)
   try{$inputFile.CopyTo($stream);$stream.Flush($true)}finally{$inputFile.Dispose()}
  }finally{$stream.Dispose()}
  if((Get-FileHash -LiteralPath $stage).Hash -ne $expected){throw "写入临时文件摘要不符：$target"}
  [IO.File]::Move($stage,$target,$overwrite)
 }finally{if([IO.File]::Exists($stage)){[IO.File]::Delete($stage)}}
}
function Snapshot{
 $map=[ordered]@{}
 foreach($f in Get-ChildItem -LiteralPath $GameDir -Recurse -File -Force){
  $r=Rel $f.FullName;$top=($r -split '[\\/]')[0]
  if($bigDirs -contains $top){$map[$r]='size='+$f.Length+';mtime='+$f.LastWriteTimeUtc.Ticks}else{$map[$r]=(Get-FileHash -LiteralPath $f.FullName).Hash}
 }
 $map
}
# 与运行时版本门使用同一个 Steam 安装位置。游戏更新后仍允许按原清单卸载。
function Assert-SteamBuild([string]$expected){
 $game=[IO.DirectoryInfo]::new($GameDir)
 $common=$game.Parent
 if($common.Name -ine 'common' -or $common.Parent.Name -ine 'steamapps'){return}
 if(!$AllowFormalInstall){throw 'Steam 正式目录需要显式指定 -AllowFormalInstall。'}
 if($expected -notmatch '^([0-9]+)/[^/]+$'){throw '安装包未注明游戏版本。'}
 $supported=$Matches[1]
 $acf=Join-Path $common.Parent.FullName 'appmanifest_1859910.acf'
 if(!(Test-Path -LiteralPath $acf -PathType Leaf)){throw '未找到《活侠传》的 Steam 清单，请核对游戏目录。'}
 $raw=[IO.File]::ReadAllText($acf)
 $identity=@{}
 foreach($field in 'appid','installdir','buildid','StateFlags','TargetBuildID'){
  $entries=[regex]::Matches($raw,'(?im)^[ \t]*"'+$field+'"[ \t]+"([^"\r\n]+)"[ \t]*\r?$')
  if(!$entries.Count -and $field -eq 'TargetBuildID'){continue}
  if($entries.Count -ne 1){throw "无法核实 Steam 清单中的 $field，请在 Steam 中检查游戏更新。"}
  $identity[$field]=$entries[0].Groups[1].Value
 }
 if($identity.appid -cne '1859910' -or $identity.installdir -ine $game.Name){throw '所选目录与《活侠传》的 Steam 安装位置不符。'}
 if($identity.buildid -cne $supported){throw "游戏是 Build $($identity.buildid)，本包适用 Build $supported。未安装，请换用对应版本。"}
 if($identity.StateFlags -ne '4' -or ($identity.TargetBuildID -and $identity.TargetBuildID -notin '0',$supported)){
  throw 'Steam 中的游戏尚未就绪或有更新待完成，请稍后再装。'
 }
}
function Assert-Safe{
 if(!(Test-Path -LiteralPath (Join-Path $GameDir 'Mortal.exe'))){throw '这不是活侠传安装目录（没有 Mortal.exe）：'+$GameDir}
 if($GameDir -notmatch 'sandbox' -and !$AllowFormalInstall){throw '默认只对隔离副本执行（目录名需含 sandbox）。对正式游戏执行要显式加 -AllowFormalInstall。'}
 $gameExe=Join-Path $GameDir 'Mortal.exe'
 $running=Get-CimInstance Win32_Process -Filter "Name='Mortal.exe'"|Where-Object {$_.ExecutablePath -eq $gameExe}
 if($running){throw '游戏正在运行，先退出游戏'}
}
function Find-LegacyUpgrade{
 $plugins=Join-Path $GameDir 'BepInEx/plugins'
 $found=$false
 if(!(Test-Path -LiteralPath $plugins -PathType Container)){return $false}
 foreach($candidate in Get-ChildItem -LiteralPath $plugins -Filter '*.dll' -Recurse -File){
  try{$name=[Reflection.AssemblyName]::GetAssemblyName($candidate.FullName).Name}catch [BadImageFormatException]{continue}
  if($name -eq 'Xunji.StoryMap' -and $candidate.FullName -ne (GamePath $dll)){throw "其他位置已有寻迹江湖插件：$($candidate.FullName)"}
  if($name -eq 'Xunji.RuntimeValidation'){throw "检测到隔离验证宿主，请先停用：$($candidate.FullName)"}
  if($name -ne 'MortalStoryMap'){continue}
  if($candidate.FullName -ne $legacyPath -or (Get-FileHash -LiteralPath $candidate.FullName).Hash -ne $legacyHash){
   throw "检测到其他版本或位置的旧版寻迹江湖，请先停用：$($candidate.FullName)"
  }
  $found=$true
 }
 if(Test-Path -LiteralPath $parkedPath){
  # 只接受已发布的上游插件和本包，旧 0.3.41 的备份继续由原安装器持有。
  $knownPrevious=@(
   '118C5D59451B0189F05B6713E01BC24502FBD46A2EC11E15143A40C34CDEDC93' # R469
   '9A01890E4036834312A20B9EE443A7EF217A4B6C03E5941272BA55B46806666E' # R471
   '709DA4422B962BFCC3317F16ACEF8C436AB48C0F6CE5D8E8C43928AF19530959' # R473
   'F996F5528D5105F6050ED0DA0E0B073DE529809B183603F5181990203DDB6E92' # R485
   '536D45CC248A7356ADF54DA6302A631A7C537BB94564DB50B133F0485065C5A3' # R491
   $metadata.dllSha256
  )
  $previous=GamePath $dll
  if($found -or !(Test-Path -LiteralPath $previous -PathType Leaf) -or
     (Get-FileHash -LiteralPath $parkedPath).Hash -ne $legacyHash -or
     (Get-FileHash -LiteralPath $previous).Hash -notin $knownPrevious){
   throw '旧版 DLL 的保留位置已有文件，请先核对原安装记录。'
  }
 }
 return $found
}

# 只有已核定的旧代理可以迁移。不能通过有无 BepInEx.dll 判断 Steam 会不会载入插件。
$oldProxyHash='CC643B54484F694A8E0E6641CAC79D74141009AFC9E24D826F6FD7FD48FD182A'
$proxyHash='8C6CDBC38836DEE87E3368F5DE1994D7C0CCEBF29E4CE7ABA3C0981F9375412C'
$versionPath=GamePath 'version.dll'
$parkedVersion=$versionPath+'.xunji-disabled'
function Get-LoaderState {
 $hasWin=Test-Path -LiteralPath (GamePath 'winhttp.dll')
 $hasVersion=Test-Path -LiteralPath $versionPath
 if($hasVersion -and $hasWin){throw '同时存在 winhttp.dll 和 version.dll。请核实其他模组的加载方式，未覆盖文件。'}
 foreach($rel in 'BepInEx/core/BepInEx.Preloader.dll','BepInEx/core/0Harmony.dll','doorstop_config.ini'){
  if(!(Test-Path -LiteralPath (GamePath $rel) -PathType Leaf)){throw "现有加载器不完整，缺少 $rel。请先修复 BepInEx 5。"}
 }
 $cfg=[IO.File]::ReadAllText((GamePath 'doorstop_config.ini'))
 $general=[regex]::Matches($cfg,'(?ims)^\s*\[General\]\s*(.*?)(?=^\s*\[|\z)')
 if($general.Count -ne 1){throw '请检查 doorstop_config.ini 的 General 段。'}
 foreach($item in @(@('enabled','true|1'),@('target_assembly','(?:\.[\\/])?BepInEx[\\/]core[\\/]BepInEx\.Preloader\.dll'))){
  $matchesIni=[regex]::Matches($general[0].Groups[1].Value,'(?im)^[ \t]*'+$item[0]+'[ \t]*=[ \t]*([^\r\n]*)')
  if($matchesIni.Count -ne 1 -or $matchesIni[0].Groups[1].Value.Trim() -notmatch ('^('+$item[1]+')$')){throw "doorstop_config.ini 的 $($item[0]) 未启用原版 BepInEx 入口，请检查后再装。"}
 }
 if($hasWin){
  $proxy=GamePath 'winhttp.dll'
  if((Get-FileHash -LiteralPath $proxy).Hash -ne $proxyHash){throw '现有 winhttp.dll 未经此版核对，无法确定由哪个模组管理。已保留原件。'}
  return 'ready'
 }
 if(!$hasVersion){throw '现有 BepInEx 缺少启动入口，请先修复原加载器。'}
 if((Get-Item -LiteralPath $versionPath).LinkType -or (Get-FileHash -LiteralPath $versionPath).Hash -ne $oldProxyHash){throw '无法识别已有 version.dll，保留原加载器，请向它的提供者确认。'}
 if(Test-Path -LiteralPath $parkedVersion){throw '旧代理保留位置已有文件，请先核对安装记录。'}
 return 'legacy'
}
$mutex=[Threading.Mutex]::new($false,'Local\XunjiStoryMapInstall'+$key)
$ownsLock=$false
try{
try{$ownsLock=$mutex.WaitOne(0)}catch [Threading.AbandonedMutexException]{$ownsLock=$true}
if(!$ownsLock){throw '同一游戏目录正在安装或卸载寻迹江湖。'}
Assert-Safe

if(!$Uninstall){
 if(Test-Path -LiteralPath $manifestPath){throw '这个目录已经装过（有安装清单）。先卸载再装：'+$manifestPath}
 $core=Join-Path $GameDir 'BepInEx/core/BepInEx.dll'
 $hasLoader=Test-Path -LiteralPath $core -PathType Leaf
 if($hasLoader -and [Reflection.AssemblyName]::GetAssemblyName($core).Version.Major -ne 5){throw '这个版本需要 BepInEx 5。'}
 $switchProxy=$hasLoader -and (Get-LoaderState) -eq 'legacy'
 if($switchProxy -and !$SwitchToWinHttp){throw 'XUNJI_LEGACY_PROXY 检测到旧 version.dll，Steam 可能不加载模组。请用安装窗口确认切换，或核对后加 -SwitchToWinHttp。'}
 if($SwitchToWinHttp -and !$switchProxy){throw '没有可切换的旧入口，请重新检查。'}
 if(!$hasLoader){
  foreach($name in 'winhttp.dll','version.dll','doorstop_config.ini','BepInEx/core'){
   if(Test-Path -LiteralPath (Join-Path $GameDir $name)){throw "发现已有加载器文件 $name。请先确认游戏使用的加载器。"}
  }
 }
 $metadata=Get-Content -Raw -LiteralPath (Join-Path $package 'package.json')|ConvertFrom-Json
 Assert-SteamBuild $metadata.gameBuild
 $hashes=@{}
 foreach($file in $metadata.files){$hashes[$file.path.Replace('/','\')]=$file.sha256}
 $plan=@()
 if($switchProxy){
  if($hashes['loader\winhttp.dll'] -ne $proxyHash){throw '加载器摘要未通过核对'}
  Say '旧 version.dll 将保留为 version.dll.xunji-disabled，卸载时还原。'
  $plan+=[pscustomobject]@{src=(Join-Path $loader 'winhttp.dll');rel='winhttp.dll';part='proxy'}
 }
 if(!$hasLoader){foreach($f in Get-ChildItem -LiteralPath $loader -Recurse -File){$plan+=[pscustomobject]@{src=$f.FullName;rel=[IO.Path]::GetRelativePath($loader,$f.FullName);part='loader'}}}
 foreach($f in Get-ChildItem -LiteralPath $payload -Recurse -File){
  $rel=[IO.Path]::GetRelativePath($payload,$f.FullName)
  if($rel -eq $settings -and (Test-Path -LiteralPath (Join-Path $GameDir $rel) -PathType Leaf)){Say '沿用已有的寻迹江湖配置';continue}
  $plan+=[pscustomobject]@{src=$f.FullName;rel=$rel;part='plugin'}
 }
 $dll='BepInEx\plugins\XunjiStoryMap\Xunji.StoryMap.dll'
 if(!$metadata.dllSha256 -or $hashes["payload\$dll"] -ne $metadata.dllSha256){throw '包内插件身份不符'}
 foreach($file in $metadata.files){
  $path=Join-Path $package $file.path
  if(!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-FileHash -LiteralPath $path).Hash -ne $file.sha256){throw "包内文件不完整：$($file.path)"}
 }
 foreach($item in $plan){if(!$hashes.ContainsKey([IO.Path]::GetRelativePath($package,$item.src))){throw "包内有清单以外的文件：$($item.rel)"}}
 if((Test-Path -LiteralPath (GamePath $settings)) -and
    ((Get-Content -LiteralPath (GamePath $settings) -Raw) -match '(?im)^\s*Enabled\s*=\s*false\s*$')){
  Say '配置将插件设为关闭。安装后请在管理窗口点「开启」。'
 }
 $migrate=Find-LegacyUpgrade
 if($migrate){Say '检测到寻迹江湖 0.3.41。安装时保留并停用旧 DLL，卸载后还原。'}
 Say ('游戏目录：'+$GameDir);Say ('BepInEx：'+$(if($switchProxy){'沿用核心，切换启动入口'}elseif($hasLoader){'已有，保留'}else{'没有，将放入包里的 BepInEx'}));Say ('将写入 '+$plan.Count+' 个文件：');$plan|ForEach-Object{Say ('  '+$_.rel)}
 if($DryRun){Say 'DRYRUN：没有写任何文件';return}
 New-Item -ItemType Directory -Force -Path $backup|Out-Null
 $before=Snapshot
 $snapshotPath=Join-Path $backup 'snapshot-before.json'
 [IO.File]::WriteAllText($snapshotPath,($before|ConvertTo-Json -Depth 3),[Text.UTF8Encoding]::new($false))
 $snapshotHash=(Get-FileHash -LiteralPath $snapshotPath).Hash
 # 全部原件备份且核对后，先发布完整的卸载清单，再写入游戏目录。
 $entries=@()
 $createdDirs=[Collections.Generic.List[string]]::new()
 $stageName='.xunji-'+[guid]::NewGuid().ToString('N')+'.tmp'
 foreach($p in $plan){
  $dst=GamePath $p.rel
  $dir=Split-Path -Parent $dst
  $missing=@()
  while(!(Test-Path -LiteralPath $dir)){
   $missing+=Rel $dir
   $dir=Split-Path -Parent $dir
  }
  [array]::Reverse($missing)
  foreach($relative in $missing){if(!$createdDirs.Contains($relative)){$createdDirs.Add($relative)}}
  $e=[ordered]@{rel=$p.rel;part=$p.part;action='added';backup=$null;sha256=$hashes[[IO.Path]::GetRelativePath($package,$p.src)]}
  if(Test-Path -LiteralPath $dst){
   if(!(Test-Path -LiteralPath $dst -PathType Leaf)){throw "安装位置已被目录占用：$($p.rel)"}
   $e.backup=Join-Path $backup ('files/'+$p.rel)
   $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $e.backup)
   Copy-Item -LiteralPath $dst -Destination $e.backup -Force
   $e.action='replaced'
   $e.oldSha256=$before[$p.rel]
   if((Get-FileHash -LiteralPath $e.backup).Hash -ne $e.oldSha256){throw "备份时文件已变动：$($p.rel)"}
  }
  $entries+=[pscustomobject]$e
 }
 $m=[ordered]@{gameDir=$GameDir;installedUtc=[DateTime]::UtcNow.ToString('o');loaderInstalled=!$hasLoader;switchedProxy=$switchProxy;legacyUpgrade=$migrate;files=$entries;createdDirs=$createdDirs;stageName=$stageName;snapshotSha256=$snapshotHash}
 $pendingManifest=Join-Path $backup 'install-manifest.pending'
 [IO.File]::WriteAllText($pendingManifest,($m|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
 [IO.File]::Move($pendingManifest,$manifestPath)
 foreach($dir in $createdDirs){$null=New-Item -ItemType Directory -Force -Path (GamePath $dir)}
 for($i=0;$i -lt $entries.Count;$i++){
  $entry=$entries[$i]
  $dst=GamePath $entry.rel
  if($entry.part -eq 'proxy'){
   if((Get-LoaderState) -ne 'legacy'){throw '加载器在安装过程中发生变化'}
   [IO.File]::Move($versionPath,$parkedVersion)
   try{Write-VerifiedFile $plan[$i].src $dst $entry.sha256 $false}
   catch{if(!(Test-Path -LiteralPath $dst)){[IO.File]::Move($parkedVersion,$versionPath)};throw}
   continue
  }
  if($entry.action -eq 'replaced' -and (Get-FileHash -LiteralPath $dst).Hash -ne $entry.oldSha256){throw "安装前文件已变动：$($entry.rel)"}
  Write-VerifiedFile $plan[$i].src $dst $entry.sha256 ($entry.action -eq 'replaced')
 }
 # 先留卸载记录，最后才原子改名。若进程在改名之前停止，卸载同样识别原件。
 if($migrate){[IO.File]::Move($legacyPath,$parkedPath)}
 Say ('INSTALLED 写入 '+$entries.Count+' 个文件；清单和备份：'+$backup)
 return
}

# 卸载
if(!(Test-Path -LiteralPath $manifestPath)){throw '没有安装清单，不知道装了什么，不做任何删除：'+$manifestPath}
$m=Get-Content -LiteralPath $manifestPath -Raw|ConvertFrom-Json
if($m.gameDir -ne $GameDir){throw '卸载记录与当前游戏目录不符'}
# 先读原件快照。丢失或写坏时，连插件都不动。早期安装清单未保存快照摘要。
$snapshotPath=Join-Path $backup 'snapshot-before.json'
$bytes=[IO.File]::ReadAllBytes($snapshotPath)
if($m.snapshotSha256 -and [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -ine $m.snapshotSha256){
 throw '安装前快照与清单不符，请先恢复安装备份。'
}
$before=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json -AsHashtable
if($before -isnot [Collections.IDictionary] -or !$before.Contains('Mortal.exe')){throw '安装前快照不完整。'}
$stageName=$m.stageName
if($stageName -and $stageName -cnotmatch '^\.xunji-[a-f0-9]{32}\.tmp$'){throw '安装记录中的临时文件名无效'}
if($m.switchedProxy){
 $retained=Test-Path -LiteralPath $parkedVersion -PathType Leaf
 $present=Test-Path -LiteralPath $versionPath -PathType Leaf
 $proxyEntry=@($m.files|Where-Object {$_.part -eq 'proxy'})
 if($present -eq $retained -or $proxyEntry.Count -ne 1 -or $proxyEntry[0].rel -ne 'winhttp.dll' -or
    $proxyEntry[0].sha256 -ne $proxyHash -or $before['version.dll'] -ne $oldProxyHash -or $before.Contains('winhttp.dll')){
  throw '加载入口或备份记录冲突，停止卸载。'
 }
 $file=if($retained){$parkedVersion}else{$versionPath}
 if((Get-Item -LiteralPath $file).LinkType -or (Get-FileHash -LiteralPath $file).Hash -ne $oldProxyHash){throw '旧 version.dll 有变，未卸载。'}
 Say '将还原原有的 version.dll 加载入口。'
}
if($m.legacyUpgrade){
 $parked=Test-Path -LiteralPath $parkedPath -PathType Leaf
 $live=Test-Path -LiteralPath $legacyPath -PathType Leaf
 if($live -eq $parked){throw '旧版 DLL 原位置和保留位置出现冲突，请核对后重试。'}
 $oldFile=if($parked){$parkedPath}else{$legacyPath}
 if((Get-FileHash -LiteralPath $oldFile).Hash -ne $legacyHash){throw "旧版 DLL 已被修改，保留现场：$oldFile"}
 Say '将还原寻迹江湖 0.3.41 的 DLL。'
}
Say ('按清单卸载 '+@($m.files).Count+' 个文件')
$owned=@{}
foreach($entry in $m.files){$owned[$entry.rel]=$entry}
$sharedLoader=$false
if($m.loaderInstalled){
 foreach($folder in 'BepInEx/plugins','BepInEx/patchers'){
  $path=GamePath $folder
  if(!(Test-Path -LiteralPath $path -PathType Container)){continue}
  foreach($module in Get-ChildItem -LiteralPath $path -Recurse -Filter '*.dll' -File){
   $entry=$owned[(Rel $module.FullName)]
   if(!$entry -or $entry.action -ne 'added' -or $entry.sha256 -ne (Get-FileHash -LiteralPath $module.FullName).Hash){
    $sharedLoader=$true
    break
   }
  }
  if($sharedLoader){break}
 }
 if($m.legacyUpgrade){$sharedLoader=$true}
}
if($sharedLoader){Say '其他模组还要使用 BepInEx，保留加载器。'}
# 2026-12-08：BepInEx 首次运行会按插件定义重写配置（加注释、换顺序），取值不变。只比各节各项的取值，一样就当没改过。
function Get-CfgValues([string]$path){
 $section='';$values=[Collections.Generic.List[string]]::new()
 foreach($line in [IO.File]::ReadAllLines($path)){
  $t=$line.Trim()
  if(!$t -or $t.StartsWith('#')){continue}
  if($t -match '^\[(.+)\]$'){$section=$Matches[1].Trim();continue}
  if($t -match '^([^=]+)=(.*)$'){$values.Add($section+'.'+$Matches[1].Trim()+'='+$Matches[2].Trim())}else{$values.Add('?'+$t)}
 }
 (@($values|Sort-Object) -join "`n")
}
function Get-UninstallAction($entry){
 if($sharedLoader -and $entry.part -eq 'loader'){return '保留'}
 $target=GamePath $entry.rel
 if(!(Test-Path -LiteralPath $target)){
  if($entry.action -eq 'replaced'){return '还原'}
  return '已移除'
 }
 if(!(Test-Path -LiteralPath $target -PathType Leaf)){return '冲突'}
 $hash=(Get-FileHash -LiteralPath $target).Hash
 if($entry.action -eq 'replaced' -and $hash -eq $entry.oldSha256){return '已还原'}
 if($hash -ne $entry.sha256){
  if($entry.rel -eq $settings -and $entry.action -eq 'added'){
   # 解压包可能已被替换。只有安装时那份默认配置可以用来认定注释和顺序变化。
   $default=Join-Path $payload $settings
   if((Test-Path -LiteralPath $default -PathType Leaf) -and
      (Get-FileHash -LiteralPath $default).Hash -eq $entry.sha256 -and
      (Get-CfgValues $target) -ceq (Get-CfgValues $default)){return '移除'}
   return '保留'
  }
  return '冲突'
 }
 if($entry.action -eq 'replaced'){return '还原'}
 return '移除'
}

# 先核对整份清单。预览和卸载对玩家修改过的文件做相同处理。
$plan=foreach($entry in $m.files){
 if($entry.action -eq 'replaced'){
  $original=Join-Path $backup ('files/'+$entry.rel)
  if($entry.backup -ne $original -or !(Test-Path -LiteralPath $original -PathType Leaf) -or
     (Get-FileHash -LiteralPath $original).Hash -ne $entry.oldSha256){throw "备份与安装时不符：$($entry.rel)"}
 }
 $action=Get-UninstallAction $entry
 if($action -eq '冲突'){throw "文件被改过，请核对后再卸载：$($entry.rel)"}
 [pscustomobject]@{entry=$entry;action=$action}
}
if($DryRun){
 foreach($item in $plan){Say ('  '+$item.action+' '+$item.entry.rel)}
 Say 'DRYRUN：没有删除或还原任何文件'
 return
}
# 游戏更新、存放截图等操作可能早已改变目录。只允许非本包文件原样保留这些既有差异。
$atStart=Snapshot
if($stageName){
 # 断电可能留下尚未提交的临时文件，只收拾本清单曾预留的文件名和目录。
 $folders=@($m.files | ForEach-Object {Split-Path -Parent (GamePath $_.rel)} | Sort-Object -Unique)
 foreach($folder in $folders){
  $stage=Join-Path $folder $stageName
  if([IO.File]::Exists($stage)){[IO.File]::Delete($stage)}
 }
}else{$stageName='.xunji-'+[guid]::NewGuid().ToString('N')+'.tmp'}
$keepSettings=$false
$reverse=@($plan)
[array]::Reverse($reverse)
foreach($item in $reverse){
 $entry=$item.entry
 $dst=GamePath $entry.rel
 # 玩家可能在预检之后保存配置；逐项写入前再读一次。
 $action=Get-UninstallAction $entry
 switch($action){
  '冲突' {throw "文件被改过，保留卸载清单：$($entry.rel)"}
  '保留' {
   if($entry.rel -eq $settings){$keepSettings=$true;Say ('保留玩家修改过的配置：'+$entry.rel)}
  }
  '还原' {
   $null=New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst)
   Write-VerifiedFile $entry.backup $dst $entry.oldSha256 ([IO.File]::Exists($dst))
  }
  '移除' {Remove-Item -LiteralPath $dst -Force}
 }
}
if($m.switchedProxy -and $retained){
 if((Test-Path -LiteralPath (GamePath 'winhttp.dll')) -or (Get-FileHash -LiteralPath $parkedVersion).Hash -ne $oldProxyHash){throw '加载入口发生变化，保留备份。'}
 [IO.File]::Move($parkedVersion,$versionPath)
}
if($m.legacyUpgrade -and $parked){
 [IO.File]::Move($parkedPath,$legacyPath)
}
foreach($d in @($m.createdDirs)[(@($m.createdDirs).Count-1)..0]){
 if(!$d){continue};$full=GamePath $d
 if((Test-Path -LiteralPath $full) -and @(Get-ChildItem -LiteralPath $full -Force).Count -eq 0){Remove-Item -LiteralPath $full -Force}
}
$after=Snapshot
$diff=@();$noise=@();$shared=@();$external=@()
foreach($k in @($before.Keys)+@($atStart.Keys)+@($after.Keys)|Sort-Object -Unique){
 $tracked=$owned.ContainsKey($k) -or ($m.switchedProxy -and $k -in 'version.dll','version.dll.xunji-disabled') -or ($m.legacyUpgrade -and $k -in $legacyRel,($legacyRel+'.xunji-disabled'))
 $staging=$stageName -and (Split-Path -Leaf $k) -ceq $stageName -and $folders -contains (Split-Path -Parent (GamePath $k))
 if(!$tracked -and !$staging -and $atStart[$k] -ne $after[$k] -and $k -notmatch $runtimeNoise){
  $diff+=($k+' 卸载期间有变动')
  continue
 }
 if($before[$k] -eq $after[$k]){continue}
 if($k -eq $settings -and ($keepSettings -or ($before.Contains($k) -and $after.Contains($k)))){continue}
 if($k -match $runtimeNoise){$noise+=$k;continue}
 # 已有加载器下，玩家后来装入或调整的其他模组也归玩家所有。
 $otherModFile=!$owned.ContainsKey($k) -and $k -match '^BepInEx[\\/](plugins|patchers|config)[\\/]'
 if(($sharedLoader -and $owned[$k].part -eq 'loader') -or
    (($sharedLoader -or !$m.loaderInstalled) -and $otherModFile)){
  $shared+=$k
  continue
 }
 if(!$tracked -and !$staging -and $atStart[$k] -eq $after[$k]){
  $external+=$k
  continue
 }
 $diff+=($k+' : '+$(if($before.Contains($k)){'有'}else{'无'})+' → '+$(if($after.Contains($k)){'有'}else{'无'}))
}
$configChanged=$before[$settings] -ne $after[$settings] -and $after.Contains($settings) -and ($keepSettings -or $before.Contains($settings))
$report=[ordered]@{gameDir=$GameDir;uninstalledUtc=[DateTime]::UtcNow.ToString('o');identical=($diff.Count -eq 0 -and !$configChanged -and !$shared.Count -and !$external.Count);preExistingChanges=$external;playerConfigPreserved=$configChanged;sharedLoaderPreserved=$sharedLoader;sharedFiles=$shared;differences=$diff;runtimeGenerated=$noise;problems=@()}
[IO.File]::WriteAllText((Join-Path $backup ('uninstall-report-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmss')+'.json')),($report|ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
if($diff.Count -eq 0){
 Remove-Item -LiteralPath $manifestPath -Force
 if($external.Count){Say ('保留卸载前已有的目录变化 '+$external.Count+' 项，详见卸载报告。')}
 Say ('UNINSTALLED 已移除插件，玩家配置有改动并保留='+$configChanged+'，BepInEx 运行生成 '+$noise.Count+' 项')
}else{
 Say 'UNINSTALL_MISMATCH 有文件需核对，保留卸载记录。'
 @($diff)|ForEach-Object{Say ('  '+$_)}
 exit 2
}
}finally{if($ownsLock){$mutex.ReleaseMutex()};$mutex.Dispose()}
