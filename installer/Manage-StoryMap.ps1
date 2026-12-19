#requires -Version 7
[CmdletBinding()]
param([string]$GameDir,[ValidateSet('Window','Status','Enable','Disable')][string]$Action='Window',[switch]$InspectWindow)
$ErrorActionPreference='Stop'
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
if(!$GameDir){$GameDir=Find-SteamMortal}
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
$f.ClientSize=[Drawing.Size]::new(660,342)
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
$detail.Text='退出游戏后再操作。开关在下次启动时生效，只影响寻迹江湖。安装后请保留本文件夹和备份。'
function Refresh-State {
 try{$status.Text=Set-ModSwitch $path.Text 'Status'}catch{$status.Text='请核对游戏目录或配置'}
 $on.Enabled=$status.Text.StartsWith('已关闭')
 $off.Enabled=$status.Text.StartsWith('已开启')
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
   if([Windows.Forms.MessageBox]::Show($f,($actionText+'？'+[Environment]::NewLine+$path.Text),'确认游戏目录','OKCancel','Question') -ne 'OK'){return}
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
$path.Add_TextChanged({Refresh-State})
$install.Add_Click({Run-Operation 'Install'})
$uninstall.Add_Click({Run-Operation 'Remove'})
$on.Add_Click({Run-Operation 'Enable'})
$off.Add_Click({Run-Operation 'Disable'})
Refresh-State
try{if($InspectWindow){$path.Text;$status.Text;$f.Controls.Count;return};[void]$f.ShowDialog()}finally{$f.Dispose()}
