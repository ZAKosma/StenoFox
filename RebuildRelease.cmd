@echo off
cd /d "%~dp0"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /optimize+ /platform:x64 /target:exe /out:ReleaseTool.exe ReleaseFiles.cs ReleaseTool.cs
exit /b %errorlevel%
