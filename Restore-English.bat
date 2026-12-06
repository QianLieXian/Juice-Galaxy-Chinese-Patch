@echo off
chcp 65001 >nul
"%~dp0JuiceChinesePatch.exe" restore %*
pause
