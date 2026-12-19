@echo off
setlocal
chcp 65001 >nul
where pwsh.exe >nul 2>&1
if errorlevel 1 (
  echo 需要 PowerShell 7。请安装后重新双击。
  echo https://aka.ms/powershell-release?tag=stable
  pause
  exit /b 1
)
pwsh.exe -NoProfile -STA -File "%~dp0Manage-StoryMap.ps1"
if errorlevel 1 pause
