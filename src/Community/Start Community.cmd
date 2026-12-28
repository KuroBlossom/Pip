@echo off
setlocal
cd /d "%~dp0"
if exist "CommunityServer.txt" goto launch
node -e "process.exit(Number(process.versions.node.split('.')[0])>=24?0:1)" >nul 2>&1
if errorlevel 1 (
 echo Install Node.js 24 from nodejs.org before starting the local server.
 pause
 exit /b 1
)
set "SERVER_PORT="
set "PIP_DATA_DIR="
set "PIP_LOCAL_PORT="
start "Pip Community - close to stop the local server" /min node "%~dp0CommunityServer\index.js"
:launch
start "" "%~dp0Pip.exe" --community
