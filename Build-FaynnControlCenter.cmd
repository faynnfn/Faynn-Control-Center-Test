@echo off
cd /d "%~dp0"
dotnet publish "ControlCenter.csproj" -c Release -r win-x64 --self-contained true
if errorlevel 1 (echo Echec compilation Control Center & pause & exit /b 1)
echo EXE dans bin\Release\net8.0-windows\win-x64\publish
pause
