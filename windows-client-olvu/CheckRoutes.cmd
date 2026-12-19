@echo off
powershell.exe -NoProfile -Command "foreach($ip in '223.5.5.5','114.114.114.114','1.1.1.1','8.8.8.8','192.168.1.1'){try{$r=Find-NetRoute -RemoteIPAddress $ip -ErrorAction Stop | Where-Object DestinationPrefix | Select-Object -First 1; if(!$r){throw 'No route'}; Write-Host $ip $r.InterfaceAlias $r.DestinationPrefix}catch{Write-Host $ip 'Unavailable'}}"
pause
