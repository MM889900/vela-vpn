@echo off
setlocal
set "VELA_INSTALL=%~f0"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){Start-Process -FilePath $env:VELA_INSTALL -Verb RunAs; exit 5}"
if errorlevel 1 exit /b
cd /d "%~dp0"
if not exist "Vela.exe" (
 echo Run build.cmd first.
 pause
 exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$ErrorActionPreference='Stop'; if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Right click Install.cmd and Run as administrator'}; $dir=Join-Path $env:ProgramFiles 'VelaDesktop'; [void][IO.Directory]::CreateDirectory($dir); if((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid destination'}; $target=Join-Path $dir 'Vela.exe'; Copy-Item -LiteralPath '.\Vela.exe' -Destination $target -Force; $link=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Vela.lnk')); $link.TargetPath=$target; $link.WorkingDirectory=$dir; $link.Save()"
if errorlevel 1 goto fail
echo Installed. Open Vela from your desktop.
pause
exit /b 0
:fail
echo Installation failed.
pause
exit /b 1
