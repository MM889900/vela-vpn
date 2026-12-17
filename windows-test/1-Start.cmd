@echo off
setlocal
cd /d "%~dp0"
title Vela - Local Test
echo Checking Docker Desktop...
docker info >nul 2>&1
if errorlevel 1 goto docker
if exist .env.lab goto launch
echo Creating private local test passwords...
docker run --rm -i node:24-bookworm-slim node --input-type=module <tools\credentials.mjs >.env.lab.tmp
if errorlevel 1 goto failed
findstr /B /C:"DEMO_PASSWORD=" .env.lab.tmp >nul
if errorlevel 1 goto failed
move /Y .env.lab.tmp .env.lab >nul
if errorlevel 1 goto failed
:launch
echo Starting Vela and MySQL. The first build can take several minutes.
docker compose --env-file .env.lab up --build -d --wait --wait-timeout 300
if errorlevel 1 goto logs
echo.
echo Vela is ready at http://127.0.0.1:3188
echo.
echo User:  user@example.test
findstr /B /C:"DEMO_PASSWORD=" .env.lab
echo.
echo Admin: admin@example.test
findstr /B /C:"ADMIN_PASSWORD=" .env.lab
echo.
echo Local test only - no real payments. Do not share the passwords.
echo Use 2-Stop.cmd to stop the app.
start "" "http://127.0.0.1:3188/auth"
pause
exit /b 0
:docker
echo Start Docker Desktop in Linux container mode, wait until ready and retry.
pause
exit /b 1
:logs
docker compose --env-file .env.lab ps -a
docker compose --env-file .env.lab logs --tail 12 web
:failed
echo Startup failed. Check the messages above and your network or port 3188.
pause
exit /b 1
