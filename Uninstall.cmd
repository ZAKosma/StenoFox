@echo off
setlocal
set "dest=%~1"
if not defined dest set /p "dest=Existing StenoFox installation folder: "
if not defined dest exit /b 2
"%~dp0ReleaseTool.exe" uninstall "%dest%"
exit /b %errorlevel%
