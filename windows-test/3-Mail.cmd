@echo off
setlocal
cd /d "%~dp0"
if not exist .env.lab goto end
echo Local verification and password reset links. Do not share.
docker compose --env-file .env.lab logs --no-color --no-log-prefix --tail 200 web | findstr /L /C:"[LOCAL MAIL]"
:end
pause
