@echo off
setlocal
chcp 65001 >nul
"%~dp0JuiceChinesePatch.exe" install %*
set "patch_exit=%errorlevel%"
pause
exit /b %patch_exit%
