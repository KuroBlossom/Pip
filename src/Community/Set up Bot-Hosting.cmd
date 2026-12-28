@echo off
setlocal
cd /d "%~dp0"
node "%~dp0CommunityServer\configure.cjs"
pause
