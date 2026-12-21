# 两版按完整执行文件组合匹配。配置只核对启动相关键，不改动玩家的其他设置。
function Get-StoryLoaderState([string]$GameDir){
 $profiles=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'LoaderProfiles.json') -Raw | ConvertFrom-Json -AsHashtable
 $win=Join-Path $GameDir 'winhttp.dll'
 $old=Join-Path $GameDir 'version.dll'
 $core=Join-Path $GameDir 'BepInEx/core'
 $ini=Join-Path $GameDir 'doorstop_config.ini'
 $legacy=Test-Path -LiteralPath $old
 if($legacy -and (Test-Path -LiteralPath $win)){throw '双入口冲突。请保留现有文件，核对原加载器。'}
 if(!$legacy -and !(Test-Path -LiteralPath $win) -and !(Test-Path -LiteralPath $core) -and !(Test-Path -LiteralPath $ini)){
  return 'missing'
 }
 if(!(Test-Path -LiteralPath $core -PathType Container) -or !(Test-Path -LiteralPath $ini -PathType Leaf)){throw '加载器不完整，请先修复 BepInEx。'}
 if(Test-Path -LiteralPath (Join-Path $core 'BepInEx.Core.dll')){throw '检测到 BepInEx 6，不能与 5 系混装。'}
 $proxy=if($legacy){$old}else{$win}
 if(!(Test-Path -LiteralPath $proxy -PathType Leaf)){throw '缺少加载入口，请先修复 BepInEx。'}
 $hash=(Get-FileHash -LiteralPath $proxy).Hash
 if($legacy){
  if((Get-Item -LiteralPath $old).LinkType -or $hash -ne 'CC643B54484F694A8E0E6641CAC79D74141009AFC9E24D826F6FD7FD48FD182A'){throw '无法识别已有 version.dll，保留原加载器。'}
  if(Test-Path -LiteralPath ($old+'.xunji-disabled')){throw '旧代理保留位置已有文件，请先核对安装记录。'}
  $version='5.4.23.5'
 }else{
  $known=@($profiles.Keys|Where-Object {$profiles[$_].files['winhttp.dll'] -eq $hash})
  if($known.Count -ne 1){throw '现有 winhttp.dll 未经此版核对，已保留原件。'}
  $version=$known[0]
 }
 $pins=$profiles[$version].files
 if($pins.Count -ne 13){throw '加载器核对清单不完整。'}
 foreach($rel in $pins.Keys){
  if($rel -eq 'winhttp.dll'){continue}
  $p=Join-Path $GameDir $rel
  if(!(Test-Path -LiteralPath $p -PathType Leaf) -or (Get-FileHash -LiteralPath $p).Hash -ne $pins[$rel]){
   throw '加载器核心缺失、版本混用或文件有变，未覆盖。'
  }
 }
 $extra=@(Get-ChildItem -LiteralPath $core -Force -File -Filter '*.dll'|Where-Object {!$pins.Contains('BepInEx/core/'+$_.Name)})
 if($extra.Count){throw '加载器核心目录有未经核对的 DLL，请核实原加载器。'}
 $cfg=[IO.File]::ReadAllText($ini)
 $general=[regex]::Matches($cfg,'(?ims)^[ \t]*\[General\][ \t]*\r?\n(.*?)(?=^[ \t]*\[|\z)')
 if($general.Count -ne 1){throw '请检查 doorstop_config.ini 的 General 段。'}
 foreach($item in @(@('enabled','true|1'),@('target_assembly','(?:\.[\\/])?BepInEx[\\/]core[\\/]BepInEx\.Preloader\.dll'))){
  $settings=[regex]::Matches($general[0].Groups[1].Value,'(?im)^[ \t]*'+$item[0]+'[ \t]*=[ \t]*([^\r\n]*)')
  if($settings.Count -ne 1 -or $settings[0].Groups[1].Value.Trim() -notmatch ('^(?:'+$item[1]+')$')){throw '请先核对 doorstop_config.ini 的预加载开关与目标。'}
 }
 if($legacy){return 'legacy'}
 return $version
}
