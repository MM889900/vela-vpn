@echo off
setlocal
cd /d "%~dp0"
if not exist .env.lab goto end
docker compose --env-file .env.lab stop
:end
pause
