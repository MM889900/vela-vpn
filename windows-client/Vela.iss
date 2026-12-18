[Setup]
AppId=VelaDesktop
AppName=Vela VPN
AppVersion=1.0.0
DefaultDirName={autopf}\VelaDesktop
DefaultGroupName=Vela VPN
OutputDir=package
OutputBaseFilename=Vela-Setup
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
UninstallDisplayIcon={app}\Vela.exe
CloseApplications=yes
[Files]
Source: "Vela.exe"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{commondesktop}\Vela"; Filename: "{app}\Vela.exe"
Name: "{group}\Vela"; Filename: "{app}\Vela.exe"
[Code]
function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Code: Integer;
  Script: String;
begin
  Result := '';
  if FileExists(ExpandConstant('{pf64}\WireGuard\wireguard.exe')) and FileExists(ExpandConstant('{pf64}\WireGuard\wg.exe')) then Exit;
  Script := '$ErrorActionPreference=''Stop''; $p=Join-Path $env:TEMP (''vela-wg-''+[guid]::NewGuid()+''.exe''); try { Invoke-WebRequest -UseBasicParsing https://download.wireguard.com/windows-client/wireguard-installer.exe -OutFile $p; $s=Get-AuthenticodeSignature $p; if ($s.Status -ne ''Valid'' -or $s.SignerCertificate.Subject -notmatch ''WireGuard'') { throw ''Invalid WireGuard signature'' }; $r=Start-Process $p -Wait -PassThru; if ($r.ExitCode -ne 0) { exit 1 } } finally { Remove-Item $p -Force -ErrorAction SilentlyContinue }';
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'), '-NoProfile -Command "' + Script + '"', '', SW_HIDE, ewWaitUntilTerminated, Code) then begin
    Result := 'Unable to start WireGuard installer.'; Exit;
  end;
  if (Code <> 0) or not FileExists(ExpandConstant('{pf64}\WireGuard\wg.exe')) or not FileExists(ExpandConstant('{pf64}\WireGuard\wireguard.exe')) then
    Result := 'WireGuard installation failed. Please retry.';
end;
function InitializeUninstall(): Boolean;
begin
  Result := not FileExists(ExpandConstant('{app}\Tunnel\VelaDesk.conf'));
  if not Result then MsgBox('Disconnect Vela before uninstalling.', mbError, MB_OK);
end;
