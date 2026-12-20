$ErrorActionPreference='Stop'
$target='192.0.2.1'
$out=Join-Path $PSScriptRoot ('OLVU-test-'+(Get-Date -Format yyyyMMdd-HHmmss)+'.csv')
function Read-Exit([string]$addr){
 $answer=& curl.exe --noproxy '*' --interface $addr -4 -fsS --max-time 12 'https://www.cloudflare.com/cdn-cgi/trace'
 if($LASTEXITCODE -ne 0 -or !($answer -contains "ip=$target")){throw 'Exit mismatch or Cloudflare unavailable. Check Taiwan01 / Global mode.'}
}
foreach($p in @('WireGuard','VLESS','Shadowsocks')){
 Write-Host "Select Taiwan01, Global, $p. Connect and confirm protocol on screen."
 Read-Host 'Press ENTER to test or close to stop'
 $alias=if($p -eq 'WireGuard'){'VelaDesk'}else{'OLVU-RC'}
 $addr=(Get-NetIPAddress -AddressFamily IPv4 -InterfaceAlias $alias | Select-Object -First 1).IPAddress
 if(!$addr){throw 'Missing tunnel'}
 Read-Exit $addr
 $success=0
 for($i=1;$i -le 10;$i++){
  $res=& curl.exe --noproxy '*' --interface $addr -4 -fsS --max-time 25 --output NUL --write-out '%{http_code} %{size_download} %{time_total} %{speed_download}' "https://speed.cloudflare.com/__down?bytes=4194304&run=$i"
  $code=$LASTEXITCODE
  $parts="$res" -split ' '
  $ok=($code -eq 0 -and $parts[0] -eq '200' -and $parts[1] -eq '4194304')
  $rate=0
  if($ok){$rate=[Math]::Round([double]$parts[3]*8/1000000,2);$success++}
  $r=[pscustomobject]@{time=(Get-Date -Format s);selected=$p;trial=$i;valid=$ok;Mbps=$rate;curlCode=$code;seconds=$parts[2]}
  $r | Export-Csv -Path $out -NoTypeInformation -Append
  Write-Host "$p $i/10 $rate Mbps"
  Start-Sleep -Seconds 3
 }
 Read-Exit $addr
 Write-Host "$p : $success / 10 | $out"
}
