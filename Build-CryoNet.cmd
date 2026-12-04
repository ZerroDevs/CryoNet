@echo off
setlocal
cd /d "%~dp0"

echo ========================================
echo   CryoNet Build, Test & Installer Pack
echo ========================================

powershell -NoProfile -ExecutionPolicy Bypass -Command "Get-Process CryoNet -ErrorAction SilentlyContinue | Stop-Process -Force"
dotnet build "CryoNet.csproj" -c Release
if errorlevel 1 goto :fail

dotnet run --project "Tests\CryoNet.Tests.csproj" -c Release
if errorlevel 1 goto :fail

bin\Release\net10.0-windows\CryoNet.exe --cmd ip >nul
if errorlevel 1 goto :fail

powershell -NoProfile -ExecutionPolicy Bypass -File "build-installer.ps1" -Variant All
if errorlevel 1 goto :fail

echo.
echo [SUCCESS] CryoNet build, tests, and Full/Lite installers ready in release\
pause
exit /b 0

:fail
echo.
echo [FAILED] Build or packaging failed with exit code %ERRORLEVEL%.
pause
exit /b %ERRORLEVEL%
