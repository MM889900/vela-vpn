@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
 echo Install .NET Framework 4.8 on Windows x64 first.
 pause
 exit /b 1
)
set "FLAGS=/nologo /codepage:65001 /optimize+ /platform:x64 /r:System.Net.Http.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll /r:System.ServiceProcess.dll /r:System.Security.dll /r:System.Xml.dll /r:System.Core.dll"
"%CSC%" %FLAGS% /target:exe /out:ClientTests.exe ClientTests.cs Portal.cs Tunnel.cs || goto fail
ClientTests.exe || goto fail
"%CSC%" %FLAGS% /target:winexe /out:Vela.exe Vela.cs Portal.cs Tunnel.cs || goto fail
echo Vela.exe built. Run Install.cmd as administrator to install the app.
pause
exit /b 0
:fail
echo Compilation or tests failed.
pause
exit /b 1
