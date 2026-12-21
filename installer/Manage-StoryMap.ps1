#requires -Version 7
[CmdletBinding()]
param([string]$GameDir,[ValidateSet('Window','Status','Enable','Disable','Check')][string]$Action='Window',[switch]$InspectWindow)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ModCompatibility.ps1')
. (Join-Path $PSScriptRoot 'LoaderState.ps1')
function Find-SteamMortal {
 $dir=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
 if(!$dir){return}
 $vdf=Join-Path $dir 'steamapps\libraryfolders.vdf'
 $libs=@($dir)
 if(Test-Path -LiteralPath $vdf){
  $libs+=@([regex]::Matches([IO.File]::ReadAllText($vdf),'(?im)^\s*"path"\s+"([^"]+)"') | ForEach-Object {$_.Groups[1].Value.Replace('\\','\')})
 }
 foreach($lib in $libs){
  $acf=Join-Path $lib 'steamapps\appmanifest_1859910.acf'
  if(!(Test-Path -LiteralPath $acf -PathType Leaf)){continue}
  $data=[IO.File]::ReadAllText($acf)
  if($data -match '(?im)^\s*"installdir"\s+"([^"\\/]+)"' -and $Matches[1] -notin '.','..'){
   $game=Join-Path $lib ('steamapps\common\'+$Matches[1])
   if(Test-Path -LiteralPath (Join-Path $game 'Mortal.exe') -PathType Leaf){return (Resolve-Path -LiteralPath $game).Path}
  }
 }
}
function Read-ModSwitch($path){
 $raw=[IO.File]::ReadAllBytes($path)
 $text=[Text.UTF8Encoding]::new($false,$true).GetString($raw)
 $section=[regex]::Matches($text,'(?im)^\uFEFF?[ \t]*\[General\][ \t]*\r?$(?:\n(?![ \t]*\[)[^\n]*)*')
 if($section.Count -ne 1){throw '找不到唯一的 [General] 段，未改配置。'}
 $items=[regex]::Matches($section[0].Value,'(?im)^[ \t]*Enabled[ \t]*=[ \t]*([^\r\n]*?)[ \t]*\r?$')
 if($items.Count -ne 1 -or $items[0].Groups[1].Value -notmatch '^(true|false)$'){throw '请核对 [General] 下的 Enabled。'}
 $value=$items[0].Groups[1]
 return @{Text=$text;Start=$section[0].Index+$value.Index;Value=$value.Value;Hash=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($raw))}
}
function Set-ModSwitch([string]$dir,[string]$mode){
 $dir=(Resolve-Path -LiteralPath $dir).Path
 if(!(Test-Path -LiteralPath (Join-Path $dir 'Mortal.exe') -PathType Leaf)){throw '请选择含有 Mortal.exe 的文件夹。'}
 $dll=Join-Path $dir 'BepInEx\plugins\XunjiStoryMap\Xunji.StoryMap.dll'
 $cfg=Join-Path $dir 'BepInEx\config\local.mortal.storymap.xunji.cfg'
 if(!(Test-Path -LiteralPath $dll -PathType Leaf)){
  if($mode -eq 'Status'){return '未安装寻迹江湖'}
  throw '请先安装寻迹江湖。'
 }
 if(!(Test-Path -LiteralPath $cfg -PathType Leaf)){throw '缺少寻迹江湖配置，请先检查安装。'}
 if((Get-Item -LiteralPath $cfg).LinkType){throw '配置为链接，未修改。'}
 $key=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($dir.ToLowerInvariant()))).Substring(0,12)
 $lock=[Threading.Mutex]::new($false,'Local\XunjiStoryMapInstall'+$key)
 $owns=$false
 try{
  try{$owns=$lock.WaitOne(0)}catch [Threading.AbandonedMutexException]{$owns=$true}
  if(!$owns){throw '正在安装或卸载，请稍后再试。'}
  $state=Read-ModSwitch $cfg
  if($mode -ne 'Status'){
   if(Get-Process -Name Mortal -ErrorAction SilentlyContinue){throw '请先退出《活侠传》。'}
   $value=if($mode -eq 'Enable'){'true'}else{'false'}
   if($state.Value -ne $value){
    $updated=$state.Text.Remove($state.Start,$state.Value.Length).Insert($state.Start,$value)
    $tmp=$cfg+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
    try{
     [IO.File]::WriteAllText($tmp,$updated,[Text.UTF8Encoding]::new($false))
     if((Read-ModSwitch $tmp).Value -ne $value -or (Get-FileHash -LiteralPath $cfg).Hash -ne $state.Hash){throw '配置已发生变化，请重新打开。'}
     [IO.File]::Move($tmp,$cfg,$true)
    }finally{if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
    $state=Read-ModSwitch $cfg
    if($state.Value -ne $value){throw '设置未能保存。'}
   }
  }
  $status=if($state.Value -eq 'true'){'已开启'}else{'已关闭'}
  if(!(Test-Path -LiteralPath "$dir/winhttp.dll")){$status+='  ·  请核对加载入口'}
  return $status
 }finally{if($owns){$lock.ReleaseMutex()};$lock.Dispose()}
}
function Get-StoryMapCheck([string]$dir) {
 # 只读白名单文件，只返回定长标识和预定义状态。原始日志与路径不进入反馈文本。
 $r=[ordered]@{Build='未核实';Expected='未核实';Plugin='未安装';Switch='无配置';Loader='缺少入口';Runtime='无匹配记录';Advice='请核对游戏目录。'}
 try {
  $pkg=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'package.json') -Raw -Encoding utf8 | ConvertFrom-Json
  if($pkg.gameBuild -match '^([0-9]+)/'){$r.Expected=$Matches[1]}
  $game=Get-Item -LiteralPath $dir
  if(!$game.PSIsContainer -or !(Test-Path -LiteralPath (Join-Path $game.FullName 'Mortal.exe') -PathType Leaf)){return [pscustomobject]$r}
  $dir=$game.FullName
  if($game.Parent.Name -eq 'common' -and $game.Parent.Parent.Name -eq 'steamapps'){
   $acf=Join-Path $game.Parent.Parent.FullName 'appmanifest_1859910.acf'
   if(Test-Path -LiteralPath $acf -PathType Leaf){
    $raw=[IO.File]::ReadAllText($acf)
    $fields=@{}
    foreach($name in 'appid','installdir','buildid','StateFlags','TargetBuildID'){
     $found=[regex]::Matches($raw,'(?im)^[ \t]*"'+$name+'"[ \t]+"([^"\r\n]+)"[ \t]*\r?$')
     if($found.Count -eq 1){$fields[$name]=$found[0].Groups[1].Value}
     elseif($found.Count -gt 1){$fields[$name]='?'}
    }
    if($fields.appid -eq '1859910' -and $fields.installdir -eq $game.Name -and $fields.buildid -match '^[0-9]{1,12}$'){
     $r.Build=$fields.buildid
     if($fields.StateFlags -ne '4' -or ($fields.TargetBuildID -and $fields.TargetBuildID -notin '0',$r.Build)){$r.Build='更新中'}
    }
   }
  }
  $ready=$false
  try{
   $loaderState=Get-StoryLoaderState $dir
   $ready=$loaderState -in '5.4.23.5','5.4.23.6'
   $r.Loader=switch($loaderState){
    'legacy' {'旧入口 version.dll'}
    'missing' {'未安装，安装时自动补齐'}
    default {"BepInEx $loaderState · 已核对"}
   }
  }catch{$r.Loader='加载器不完整或版本不符'}
  $cfg=Join-Path $dir 'BepInEx/config/local.mortal.storymap.xunji.cfg'
  if(Test-Path -LiteralPath $cfg -PathType Leaf){
   try{$r.Switch=if((Read-ModSwitch $cfg).Value -eq 'true'){'已开启'}else{'已关闭'}}catch{$r.Switch='配置异常'}
  }
  $dll=Join-Path $dir 'BepInEx/plugins/XunjiStoryMap/Xunji.StoryMap.dll'
  $same=$false
  if(Test-Path -LiteralPath $dll -PathType Leaf){
   $hash=(Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash
   $same=$hash -eq $pkg.dllSha256
   $r.Plugin=$hash.Substring(0,8)+$(if($same){' · 与本包相同'}else{' · 与本包不同'})
  }
  $log=Join-Path $dir 'BepInEx/LogOutput.log'
  if($same -and $r.Build -eq $r.Expected -and $r.Build -match '^\d+$' -and (Test-Path -LiteralPath $log -PathType Leaf)){
   $stream=[IO.File]::OpenRead($dll)
   try{
    $pe=[Reflection.PortableExecutable.PEReader]::new($stream)
    try{
     $meta=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
     $module=$meta.GetGuid($meta.GetModuleDefinition().Mvid).ToString('N')
    }finally{$pe.Dispose()}
   }finally{$stream.Dispose()}
   $handle=[IO.File]::Open($log,'Open','Read','ReadWrite, Delete')
   try{
    $handle.Position=[Math]::Max([long]0,$handle.Length-2097152)
    $reader=[IO.StreamReader]::new($handle)
    try{$tail=$reader.ReadToEnd()}finally{$reader.Dispose()}
   }finally{$handle.Dispose()}
   # 同次运行可能反复停用和接入。最后状态优先，旧 READY 不能掩盖后来的拒绝。
   $entries=[regex]::Matches($tail,'(?m)^\[Info[ \t]*:[ \t]*寻迹江湖\] XUNJI_HOST_(?<state>READY|LIMITED|CONFLICT|REFUSED|OFF|DRAINING) build=(\d+) module=([a-f0-9]{32}) utc=(\d{18})[ \t]*\r?$')
   if($entries.Count){
    $entry=$entries[$entries.Count-1].Groups
    $at=[datetime]::new([long]$entry[3].Value,[DateTimeKind]::Utc)
    if($entry[1].Value -eq $r.Build -and $entry[2].Value -eq $module -and $at -le [datetime]::UtcNow -and
       $at -ge (Get-Item -LiteralPath $dll).LastWriteTimeUtc -and $at -le (Get-Item -LiteralPath $log).LastWriteTimeUtc.AddSeconds(1)){
     $stamp=$at.ToLocalTime().ToString('yyyy-MM-dd HH:mm')
     $r.Runtime=switch -CaseSensitive ($entry['state'].Value){
      'LIMITED' {"战斗冲突，仅停用减伤 $stamp"}
      'CONFLICT' {"模组冲突，未接入 $stamp"}
      'REFUSED' {"接入失败 $stamp"}
      'OFF' {"已停用 $stamp"}
      'DRAINING' {"正在收尾时的记录 $stamp"}
      'READY' {"最近一次匹配 $stamp"}
     }
     if($entry['state'].Value -ceq 'READY'){
      foreach($app in Get-Process -Name Mortal -ErrorAction SilentlyContinue){
       if($app.Path -eq (Join-Path $dir 'Mortal.exe') -and $app.StartTime.ToUniversalTime() -le $at){$r.Runtime='本次启动有接入记录'}
      }
     }
    }
   }
  }
  $r.Advice=if($r.Build -eq '未核实'){'请选 Steam 库中含 Mortal.exe 的游戏目录。'}
   elseif($r.Build -eq '更新中'){'请等待 Steam 完成更新。'}
   elseif($r.Build -ne $r.Expected){'请换用与游戏 Build 匹配的包。'}
   elseif($r.Loader -eq '加载器不完整或版本不符'){'请先修复原加载器，勿直接覆盖。'}
   elseif($r.Plugin -eq '未安装'){'请先安装寻迹江湖。'}
   elseif(!$same){'请用对应版本的安装包核对。'}
   elseif($r.Switch -eq '已关闭'){'需要使用时，退出游戏后点「开启」。'}
   elseif($r.Switch -ne '已开启'){'请核对本模组的配置。'}
   elseif(!$ready){'请核对共用加载器，勿直接覆盖。'}
   elseif($r.Runtime -like '战斗冲突*'){'仍可重游。可在加载器日志里搜索「单场减伤」核对冲突。'}
   elseif($r.Runtime -like '模组冲突*'){'请在加载器日志里搜索「已有补丁」核对来源。保留共用加载器。'}
   elseif($r.Runtime -like '接入失败*'){'请查看加载器日志中「寻迹江湖」的报错。'}
   elseif($r.Runtime -eq '本次启动有接入记录'){'可在标题或系统菜单查看入口。'}
   else{'下次启动时请看标题入口。旧记录不能证明本次载入。'}
  $compat=Get-StoryMapCompatibility $dir
  if($compat.Notes.Count){$r.Advice=(@($compat.Notes)+$r.Advice) -join [Environment]::NewLine}
 }catch{$r.Advice='部分文件无法核对，请检查目录、安装包和日志。'}
 return [pscustomobject]$r
}
function Format-StoryMapCheck($r){
 @("游戏 Build $($r.Build)　　本包 $($r.Expected)","插件 $($r.Plugin)　　配置 $($r.Switch)","加载入口　$($r.Loader)","运行记录　$($r.Runtime)",$r.Advice) -join [Environment]::NewLine
}
if(!$GameDir){$GameDir=Find-SteamMortal}
if($Action -eq 'Check'){Get-StoryMapCheck $GameDir;return}
if($Action -ne 'Window'){Set-ModSwitch $GameDir $Action;return}
Add-Type -AssemblyName System.Windows.Forms
[Windows.Forms.Application]::EnableVisualStyles()
$f=[Windows.Forms.Form]::new()
$f.Text='寻迹江湖  ·  安装管理'
$f.StartPosition='CenterScreen'
$f.AutoScaleMode='Dpi'
$f.Font=[Drawing.Font]::new('Microsoft YaHei UI',10)
$f.FormBorderStyle='FixedDialog'
$f.MaximizeBox=$false
$f.ClientSize=[Drawing.Size]::new(660,402)
function New-WindowItem($kind,$text,$x,$y,$width,$height){
 $c=New-Object "System.Windows.Forms.$kind"
 $c.SetBounds($x,$y,$width,$height)
 $c.Text=$text
 $f.Controls.Add($c)
 return $c
}
$title=New-WindowItem Label '寻迹江湖' 24 17 200 42
$title.Font=[Drawing.Font]::new('Microsoft YaHei UI',17,[Drawing.FontStyle]::Bold)
$title.ForeColor=[Drawing.Color]::Maroon
$status=New-WindowItem Label '' 219 23 420 30
$path=New-WindowItem TextBox $GameDir 24 71 510 32
$select=New-WindowItem Button '选择目录' 544 66 92 38
$install=New-WindowItem Button '安装 / 更新' 24 122 150 44
$on=New-WindowItem Button '开启' 186 122 140 44
$off=New-WindowItem Button '关闭' 338 122 140 44
$uninstall=New-WindowItem Button '卸载本包' 490 122 146 44
$detail=New-WindowItem TextBox '' 24 185 612 130
$detail.Multiline=$true
$detail.Height=130
$detail.ReadOnly=$true
$detail.ScrollBars='Vertical'
$detail.Text="本包需要 BepInEx 5。请勿与咖啡伴侣 3.9.1、LOMSave2 2.0.8 同开。`r`n安装后请保留本文件夹和备份。开关下次启动时生效。若菜单没有入口，请点「检查安装」。"
$check=New-WindowItem Button '检查安装' 24 332 142 44
$copy=New-WindowItem Button '复制检查结果' 178 332 160 44
$copy.Enabled=$false
$hint=New-WindowItem Label '只复制版本和状态，不含路径或原始日志。' 352 344 291 52
$check.Add_Click({
 $detail.Text=Format-StoryMapCheck (Get-StoryMapCheck $path.Text)
 $copy.Enabled=$true
})
$copy.Add_Click({
 try{
  $detail.Text=Format-StoryMapCheck (Get-StoryMapCheck $path.Text)
  [Windows.Forms.Clipboard]::SetText($detail.Text)
  $hint.Text='已复制版本与状态。'
 }catch{$hint.Text='剪贴板忙，请稍后再试。'}
})
function Refresh-State {
 $copy.Enabled=$false
 $hint.Text='只复制版本和状态，不含路径或原始日志。'
 try{$status.Text=Set-ModSwitch $path.Text 'Status'}catch{$status.Text='请核对游戏目录或配置'}
 $on.Enabled=$status.Text.StartsWith('已关闭')
 $off.Enabled=$status.Text.StartsWith('已开启')
 if($on.Enabled -or $off.Enabled){$status.Text='配置'+$status.Text}
}
function Run-Operation($op){
 try{
  if($op -in 'Enable','Disable'){
   $null=Set-ModSwitch $path.Text $op
   $detail.Text='设置已保存。下次进入游戏生效。'
  }else{
   $scriptPath=Join-Path $PSScriptRoot 'Install-StoryMap.ps1'
   $opts=@{GameDir=$path.Text;AllowFormalInstall=$true;Uninstall=($op -eq 'Remove')}
   try{$preview=& $scriptPath @opts -DryRun}
   catch{
    if(!$_.Exception.Message.StartsWith('XUNJI_LEGACY_PROXY')){throw}
    if([Windows.Forms.MessageBox]::Show($f,'检测到旧 version.dll。Steam 可能无法加载模组。是否保留旧入口并改用 winhttp.dll？其他模组也会使用新入口，卸载本包时恢复。','切换共用加载入口','YesNo','Warning','Button2') -ne 'Yes'){return}
    $opts.SwitchToWinHttp=$true
    $preview=& $scriptPath @opts -DryRun
   }
   $detail.Text=$preview -join [Environment]::NewLine
   $actionText=if($opts.Uninstall){'卸载本包'}else{'安装寻迹江湖'}
   $message=$actionText+'？'+[Environment]::NewLine+$path.Text
   $notes=@($preview | Where-Object {$_ -like '兼容提示　*'})
   if(!$opts.Uninstall -and $notes.Count){
    $message=($notes -join [Environment]::NewLine)+"`r`n本次不会自动关闭其他模组。`r`n`r`n"+$message
    if([Windows.Forms.MessageBox]::Show($f,$message,'请核对模组兼容性','OKCancel','Warning','Button2') -ne 'OK'){return}
   }elseif([Windows.Forms.MessageBox]::Show($f,$message,'确认游戏目录','OKCancel','Question') -ne 'OK'){return}
   $transcript=& $scriptPath @opts
   $detail.Text=$transcript -join [Environment]::NewLine
   if(!$opts.Uninstall -and (Set-ModSwitch $path.Text 'Status').StartsWith('已关闭')){
    $detail.AppendText([Environment]::NewLine+'当前配置为关闭。要在游戏里使用，请点「开启」。')
   }
   $detail.SelectionStart=$detail.TextLength
   $detail.ScrollToCaret()
  }
 }catch{$detail.Text=$_.Exception.Message}
 finally{Refresh-State}
}
$select.Add_Click({
 $p=[Windows.Forms.OpenFileDialog]::new()
 $p.Filter='活侠传|Mortal.exe'
 try{if($p.ShowDialog($f) -eq 'OK'){$path.Text=[IO.Path]::GetDirectoryName($p.FileName)}}finally{$p.Dispose()}
})
$path.Add_TextChanged({$detail.Text='目录已更改，请重新检查。';Refresh-State})
$install.Add_Click({Run-Operation 'Install'})
$uninstall.Add_Click({Run-Operation 'Remove'})
$on.Add_Click({Run-Operation 'Enable'})
$off.Add_Click({Run-Operation 'Disable'})
Refresh-State
try{if($InspectWindow){$path.Text;$status.Text;$f.Controls.Count;return};[void]$f.ShowDialog()}finally{$f.Dispose()}
