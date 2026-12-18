@echo off
setlocal
cd /d "%~dp0"
if not exist "Vela.exe" (
 echo Run build.cmd first.
 pause
 exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$ErrorActionPreference='Stop'; if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Right click Install.cmd and Run as administrator'}; $dir=Join-Path $env:ProgramFiles 'VelaDesktop'; [void][IO.Directory]::CreateDirectory($dir); if((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Invalid destination'}; $target=Join-Path $dir 'Vela.exe'; Copy-Item -LiteralPath '.\Vela.exe' -Destination $target -Force; $link=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Vela.lnk')); $link.TargetPath=$target; $link.WorkingDirectory=$dir; $link.Save()"
if errorlevel 1 goto fail
echo Installed. Right-click Vela on your desktop, Run as administrator.
pause
exit /b 0
:fail
echo Installation failed.
pause
exit /b 1
