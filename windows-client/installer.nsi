Unicode True
Name "OLVU"
SetCompressor /SOLID lzma
VIProductVersion "3.0.0.25"
VIAddVersionKey "ProductName" "OLVU"
VIAddVersionKey "FileVersion" "3.0.0-rc.7 build 25"
OutFile "OLVU-Windows-25-R2.exe"
InstallDir "$PROGRAMFILES64\OlvuRC1"
RequestExecutionLevel admin
!include "MUI2.nsh"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\Vela.exe"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Section "OLVU"
  SetOutPath "$INSTDIR"
  RMDir /r "$INSTDIR\$PLUGINSDIR"
  File /r "payload/*"
  CreateShortcut "$DESKTOP\OLVU.lnk" "$INSTDIR\Vela.exe"
  CreateDirectory "$SMPROGRAMS\OLVU"
  CreateShortcut "$SMPROGRAMS\OLVU\OLVU.lnk" "$INSTDIR\Vela.exe"
  CreateShortcut "$SMPROGRAMS\OLVU\卸载 OLVU.lnk" "$INSTDIR\Uninstall.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
SectionEnd
Section "Uninstall"
  RMDir /r "$INSTDIR"
  Delete "$DESKTOP\OLVU.lnk"
  RMDir /r "$SMPROGRAMS\OLVU"
SectionEnd
