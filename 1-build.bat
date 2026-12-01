@echo off
setlocal
title GhostPush - build

set "GAME=D:\steam\steamapps\common\Lethal Company"
set "MG=%GAME%\Lethal Company_Data\Managed"
set "HERE=%~dp0"
set "OUT=%HERE%GhostPush.dll"
set "LOG=%HERE%build_errors.txt"

echo ============================================
echo   GhostPush.dll  build
echo ============================================
echo.

if not exist "%MG%\Assembly-CSharp.dll" goto NOGAME

set "CSC="
if exist "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not defined CSC if exist "%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not defined CSC goto NOCOMP

set "R="
call :addref "%MG%\Assembly-CSharp.dll"
call :addref "%MG%\UnityEngine.dll"
call :addref "%MG%\UnityEngine.CoreModule.dll"
call :addref "%MG%\UnityEngine.IMGUIModule.dll"
call :addref "%MG%\UnityEngine.InputLegacyModule.dll"
call :addref "%MG%\UnityEngine.UIModule.dll"
call :addref "%MG%\UnityEngine.TextRenderingModule.dll"
call :addref "%MG%\UnityEngine.AIModule.dll"
call :addref "%MG%\UnityEngine.PhysicsModule.dll"
call :addref "%MG%\UnityEngine.AudioModule.dll"
call :addref "%MG%\UnityEngine.AnimationModule.dll"
call :addref "%MG%\Unity.Netcode.Runtime.dll"
call :addref "%MG%\netstandard.dll"

if exist "%OUT%" del /q "%OUT%" >nul 2>&1

echo [1/2] compiling ...
"%CSC%" /nologo /target:library /codepage:65001 /optimize+ /nowarn:1701,1702 /out:"%OUT%" %R% "%HERE%GhostPush.cs" > "%LOG%" 2>&1
if not exist "%OUT%" goto BUILDFAIL
echo       OK

echo [2/2] copying to game folder ...
copy /y "%OUT%" "%GAME%\GhostPush.dll" >nul 2>&1
if not exist "%GAME%\GhostPush.dll" goto COPYFAIL
echo       OK  -^> %GAME%\GhostPush.dll
echo.
echo ============================================
echo   DONE
echo   1) start game, join a lobby
echo   2) run 2-inject.bat
echo   3) press F6 to attach to nearest enemy
echo ============================================
echo.
pause
exit /b 0

:addref
if exist "%~1" set "R=%R% /r:"%~1""
goto :eof

:NOGAME
echo [X] Game not found: %MG%
pause
exit /b 1

:NOCOMP
echo [X] No C# compiler found.
pause
exit /b 1

:BUILDFAIL
echo.
echo [X] BUILD FAILED
echo ----------------------------------------------
type "%LOG%"
echo ----------------------------------------------
pause
exit /b 1

:COPYFAIL
echo [X] copy to game folder failed.
pause
exit /b 1
