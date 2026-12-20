Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!ifndef BUILD
!define BUILD "publish"
!endif
Name "OLVU RC3"
OutFile "OLVU-Setup-RC3.exe"
RequestExecutionLevel admin
InstallDir "$PROGRAMFILES64\OlvuRC1"
SetCompressor /SOLID zlib
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\Vela.exe"
!define MUI_FINISHPAGE_RUN_TEXT "启动 OLVU"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Section
${IfNot} ${RunningX64}
 MessageBox MB_OK "需要 x64 Windows。"
 Abort
${EndIf}
SetRegView 64
SetShellVarContext all
StrCpy $INSTDIR "$PROGRAMFILES64\OlvuRC1"
IfFileExists "$PROGRAMFILES64\WireGuard\wireguard.exe" 0 need
IfFileExists "$PROGRAMFILES64\WireGuard\wg.exe" ready
need:
MessageBox MB_YESNO "需要 WireGuard for Windows。是否从官方地址下载、校验并安装 0.5.3？取消将停止安装。" IDYES fetch
Abort
fetch:
SetOutPath "$INSTDIR"
Sleep 1500
ExecWait '"$SYSDIR\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -NonInteractive -Command "& { $$ErrorActionPreference = $\'Stop$\'; [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12; $$f = Join-Path (Get-Location) $\'wireguard.msi$\'; Invoke-WebRequest -UseBasicParsing -Uri $\'https://download.wireguard.com/windows-client/wireguard-amd64-0.5.3.msi$\' -OutFile $$f; if ((Get-FileHash $$f).Hash -ne $\'76FCEC042C5989C5B816CD32EAED1E5B1C3B998A4B1C9ECA55F299E3314EF7E4$\' -or (Get-AuthenticodeSignature $$f).Status -ne $\'Valid$\') { exit 2 } }"' $0
StrCmp $0 0 +2
Goto failed
ExecWait '"$SYSDIR\msiexec.exe" /i "$INSTDIR\wireguard.msi" /passive /norestart DO_NOT_LAUNCH=1' $0
Delete "$INSTDIR\wireguard.msi"
IfFileExists "$PROGRAMFILES64\WireGuard\wireguard.exe" 0 failed
IfFileExists "$PROGRAMFILES64\WireGuard\wg.exe" ready
failed:
Delete "$INSTDIR\wireguard.msi"
MessageBox MB_OK "组件下载、校验或安装未完成。请从 www.wireguard.com/install/ 安装 WireGuard 后重试。"
Abort
ready:
SetOutPath "$INSTDIR"
Sleep 1500
File /r "${BUILD}\*.*"
WriteUninstaller "$INSTDIR\Uninstall.exe"
Delete "$DESKTOP\OLVU RC1.lnk"
Delete "$DESKTOP\OLVU RC2.lnk"
CreateShortcut "$DESKTOP\OLVU RC3.lnk" "$INSTDIR\Vela.exe"
WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\OlvuRC1" "DisplayName" "OLVU RC3"
WriteRegStr HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\OlvuRC1" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd
Section "Uninstall"
SetRegView 64
SetShellVarContext all
MessageBox MB_OKCANCEL "请确认已断开并退出 OLVU。保留共享的 WireGuard 组件。" IDOK go
Abort
go:
Delete "$DESKTOP\OLVU RC3.lnk"
DeleteRegKey HKLM "Software\Microsoft\Windows\CurrentVersion\Uninstall\OlvuRC1"

!include "files.nsh"
Delete "$INSTDIR\Uninstall.exe"
RMDir "$INSTDIR"
SectionEnd
