@echo off
rem NetSwitch NIC check launcher. Read-only, changes nothing.
rem Right-click -> Run as administrator.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Check-NicInfo.ps1"
echo.
pause
