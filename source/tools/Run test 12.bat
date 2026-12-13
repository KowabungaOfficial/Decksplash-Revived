@echo off
setlocal
title Decksplash Revived - Online Self-Test
rem Runs test 12 of "Test Online Play.bat" (controls: Customise Deck zoom and light, menu sliders, back to spawn, pause, free look) straight away.
rem Kept in source\tools: the game is two folders up.
set "HERE=%~dp0..\..\"
set "GAME="
if exist "%HERE%Decksplash.exe" set "GAME=%HERE%"
if not defined GAME if exist "%HERE%..\Decksplash.exe" set "GAME=%HERE%..\"
if not defined GAME (
  echo Could not find Decksplash.exe.
  echo Put this "Decksplash Revived" folder inside your DeckSplash game folder and run this again.
  echo.
  pause
  exit /b 1
)
if not exist "%GAME%Decksplash_Data\Managed\DeckSplashRevival.dll" (
  echo Decksplash Revived isn't installed yet. Run "Install Decksplash Revived.bat" first.
  echo.
  pause
  exit /b 1
)
tasklist /fi "imagename eq Decksplash.exe" 2>nul | find /i "Decksplash.exe" >nul && (
  echo Close the game first, then run this again.
  echo.
  pause
  exit /b 1
)
set "N=12"
set "SCEN=basic"
if "%N%"=="2" set "SCEN=crash"
if "%N%"=="3" set "SCEN=leave"
if "%N%"=="4" set "SCEN=cut"
if "%N%"=="5" set "SCEN=p2p"
if "%N%"=="6" set "SCEN=p2prelay"
if "%N%"=="7" set "SCEN=options"
if "%N%"=="8" set "SCEN=graphics"
if "%N%"=="9" set "SCEN=updater"
if "%N%"=="10" set "SCEN=splitscreen"
if "%N%"=="11" set "SCEN=freeskate"
if "%N%"=="12" set "SCEN=controls"
set "T=%GAME%Online Self-Test"
if exist "%T%" rmdir /s /q "%T%"
mkdir "%T%"
set "WIN=-screen-fullscreen 0 -screen-width 800 -screen-height 450"
rem The copies use the game's saved settings (kept in the registry), and their small windows change the
rem window the game opens with next time. Everything there is put back as it was once they have closed.
set "PREFS=HKCU\Software\Bossa Studios\Decksplash"
set "SAVED=%TEMP%\Decksplash Revived settings before the test.reg"
if exist "%SAVED%" del /q "%SAVED%"
reg export "%PREFS%" "%SAVED%" /y >nul 2>&1
echo.
echo  Starting test "%SCEN%"...
start "" "%GAME%Decksplash.exe" -dsrtest host "%T%" %SCEN% -logFile "%T%\host log.txt" %WIN%
if "%SCEN%"=="options" goto started
if "%SCEN%"=="graphics" goto started
if "%SCEN%"=="updater" goto started
if "%SCEN%"=="splitscreen" goto started
if "%SCEN%"=="freeskate" goto started
if "%SCEN%"=="controls" goto started
timeout /t 10 /nobreak >nul
start "" "%GAME%Decksplash.exe" -dsrtest join "%T%" %SCEN% -logFile "%T%\join log.txt" %WIN%
set "THREE=1"
if "%SCEN%"=="basic" set "THREE="
if "%SCEN%"=="p2p" set "THREE="
if "%SCEN%"=="p2prelay" set "THREE="
if defined THREE (
  timeout /t 6 /nobreak >nul
  start "" "%GAME%Decksplash.exe" -dsrtest join2 "%T%" %SCEN% -logFile "%T%\join2 log.txt" %WIN%
)
:started
echo  Running...
set /a WAITED=0
:wait
timeout /t 5 /nobreak >nul
set /a WAITED+=5
if %WAITED% GEQ 720 goto done
tasklist /fi "imagename eq Decksplash.exe" 2>nul | find /i "Decksplash.exe" >nul && goto wait
:done
call :restore
echo.
if "%SCEN%"=="options" goto options_results
if "%SCEN%"=="graphics" goto options_results
if "%SCEN%"=="updater" goto options_results
if "%SCEN%"=="splitscreen" goto options_results
if "%SCEN%"=="freeskate" goto options_results
if "%SCEN%"=="controls" goto options_results
echo ===== HOSTING COPY =====
if exist "%T%\host.txt" (type "%T%\host.txt") else (echo  No results: the hosting copy didn't start the test.)
echo.
echo ===== JOINING COPY =====
if exist "%T%\join.txt" (type "%T%\join.txt") else (echo  No results: the joining copy didn't start the test.)
if defined THREE (
  echo.
  echo ===== SECOND JOINING COPY =====
  if exist "%T%\join2.txt" (type "%T%\join2.txt") else (echo  No results: the second joining copy didn't start the test.)
)
goto results_end
:options_results
echo ===== %SCEN% TEST =====
if exist "%T%\host.txt" (type "%T%\host.txt") else (echo  No results: the game didn't start the test.)
echo.
echo  The pictures it took ^(.png^) are in the same folder.
:results_end
echo.
echo  Everything (results and the game logs) is in:
echo  "%T%"
echo.
pause
exit /b 0

:restore
if not exist "%SAVED%" exit /b 0
tasklist /fi "imagename eq Decksplash.exe" 2>nul | find /i "Decksplash.exe" >nul && (
  echo.
  echo  A copy of the game is still open after 12 minutes. Close it, then press a key
  echo  to put your game's settings back as they were.
  pause >nul
)
reg import "%SAVED%" >nul 2>&1 || goto restore_failed
del /q "%SAVED%" >nul 2>&1
echo.
echo  Your game's settings are as they were before the test.
exit /b 0
:restore_failed
echo.
echo  Note: your game's saved settings could not be put back. They were saved in:
echo  "%SAVED%"
echo  (double-click it to put them back). The game may open in a small window once.
exit /b 0
