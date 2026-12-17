@echo off
setlocal EnableExtensions DisableDelayedExpansion
title Vela Test - Checkout Fix 1.0.1
set "SRC=%~dp0files"
set "APP=E:\ceshi\Vela-Test"
if exist "%~dp0.env.lab" set "APP=%~dp0."
if exist "%~dp0..\.env.lab" set "APP=%~dp0.."
if not "%~1"=="" set "APP=%~1"
if not exist "%APP%\.env.lab" goto notfound
cd /d "%APP%"
if errorlevel 1 goto notfound
if not exist "tools\lab-user.mjs" goto notfound
if not exist "1-Start.cmd" goto notfound
findstr /L /C:"VELA_TEST: local-only" compose.yaml >nul
if errorlevel 1 goto notfound
findstr /B /L /C:"COMPOSE_PROJECT_NAME=velalab" .env.lab >nul
if errorlevel 1 goto notfound
echo Updating the local test site in "%CD%"
docker info >nul 2>&1
if errorlevel 1 goto nodocker
docker compose --env-file .env.lab config --quiet
if errorlevel 1 goto failed
set "BK=%~dp0backup-%RANDOM%-%RANDOM%"
if exist "%BK%" goto failed
if not exist "components\Plans.vue" goto notfound
if not exist "%SRC%\components\Plans.vue" goto missing
if not exist "pages\account.vue" goto notfound
if not exist "%SRC%\pages\account.vue" goto missing
if not exist "server\lib\payment.ts" goto notfound
if not exist "%SRC%\server\lib\payment.ts" goto missing
mkdir "%BK%\components" || goto failed
mkdir "%BK%\pages" || goto failed
mkdir "%BK%\server\lib" || goto failed
copy /B /Y "components\Plans.vue" "%BK%\components\Plans.vue" >nul || goto failed
copy /B /Y "pages\account.vue" "%BK%\pages\account.vue" >nul || goto failed
copy /B /Y "server\lib\payment.ts" "%BK%\server\lib\payment.ts" >nul || goto failed
echo Backup: "%BK%"
copy /B /Y "%SRC%\components\Plans.vue" "components\Plans.vue" >nul || goto restore
fc /B "%SRC%\components\Plans.vue" "components\Plans.vue" >nul || goto restore
copy /B /Y "%SRC%\pages\account.vue" "pages\account.vue" >nul || goto restore
fc /B "%SRC%\pages\account.vue" "pages\account.vue" >nul || goto restore
copy /B /Y "%SRC%\server\lib\payment.ts" "server\lib\payment.ts" >nul || goto restore
fc /B "%SRC%\server\lib\payment.ts" "server\lib\payment.ts" >nul || goto restore
echo Building the updated local site. Please wait...
docker compose --env-file .env.lab build web
if errorlevel 1 goto restore
echo Starting updated site...
docker compose --env-file .env.lab up -d --no-build --wait --wait-timeout 300 web
if errorlevel 1 goto launchfailed
echo.
echo UPDATE OK - Vela Test 1.0.1
echo Open your user window and press Ctrl+F5.
start "" "http://127.0.0.1:3188/account"
pause
exit /b 0
:restore
echo Could not copy or build. Restoring original source files.
copy /B /Y "%BK%\components\Plans.vue" "components\Plans.vue" >nul || goto failed
copy /B /Y "%BK%\pages\account.vue" "pages\account.vue" >nul || goto failed
copy /B /Y "%BK%\server\lib\payment.ts" "server\lib\payment.ts" >nul || goto failed
echo Original source files restored. No database changes requested.
goto failed
:launchfailed
docker compose --env-file .env.lab ps -a
echo Could not confirm startup. Keep the backup and run 1-Start.cmd to retry.
goto failed
:nodocker
echo Open Docker Desktop and wait for Engine running.
goto failed
:missing
echo Extract the entire ZIP first. Keep the files folder next to this script.
goto failed
:notfound
echo Cannot find the original Vela-Test folder. Drag the correct folder onto 1-Fix.cmd.
:failed
echo UPDATE FAILED - keep this window open for troubleshooting.
pause
exit /b 1
