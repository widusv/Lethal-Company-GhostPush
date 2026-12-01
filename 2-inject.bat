@echo off
setlocal
title GhostPush - inject

set "GAME=D:\steam\steamapps\common\Lethal Company"
set "SMI=%~dp0..\smi.exe"
set "DLL=%GAME%\GhostPush.dll"

echo ============================================
echo   Inject GhostPush.dll
echo ============================================
echo.

if not exist "%SMI%" goto NOSMI
if not exist "%DLL%" goto NODLL

tasklist /fi "imagename eq Lethal Company.exe" | find /i "Lethal Company.exe" >nul
if errorlevel 1 goto NOGAME

echo [i] injector : %SMI%
echo [i] assembly : %DLL%
echo [i] contract : GhostPush / Loader / Init
echo.

"%SMI%" inject -p "Lethal Company" -a "%DLL%" -n GhostPush -c Loader -m Init
echo.
echo Keys: F6 attach/detach   F5 next target   F4 picker   ` stealth   2 self-model   3 unstuck   END unload
echo.
pause
exit /b 0

:NOSMI
echo [X] smi.exe not found: %SMI%
pause
exit /b 1

:NODLL
echo [X] GhostPush.dll not found: %DLL%
echo     Run 1-build.bat first.
pause
exit /b 1

:NOGAME
echo [X] Lethal Company.exe is not running.
pause
exit /b 1
