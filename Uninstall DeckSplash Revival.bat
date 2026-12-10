@echo off
setlocal
title DeckSplash Revival - Uninstall
set "HERE=%~dp0"
set "GAME="
if exist "%HERE%Decksplash.exe" set "GAME=%HERE%"
if not defined GAME if exist "%HERE%..\Decksplash.exe" set "GAME=%HERE%..\"
if not defined GAME (
  echo Could not find Decksplash.exe.
  echo Put this "DeckSplash Revival" folder inside your DeckSplash game folder
  echo ^(the folder that has Decksplash.exe in it^) and run this file again.
  echo.
  pause
  exit /b 1
)
set "MANAGED=%GAME%Decksplash_Data\Managed"
set "BACKUP=%GAME%DeckSplash Revival Backup"
if not exist "%BACKUP%\Assembly-CSharp.dll" (
  echo No backup found in "%BACKUP%" - nothing to restore.
  pause
  exit /b 1
)
copy /y "%BACKUP%\Assembly-CSharp.dll" "%MANAGED%\Assembly-CSharp.dll" >nul
if exist "%MANAGED%\DeckSplashRevival.dll" del /q "%MANAGED%\DeckSplashRevival.dll"
if exist "%BACKUP%\globalgamemanagers" copy /y "%BACKUP%\globalgamemanagers" "%GAME%Decksplash_Data\globalgamemanagers" >nul
if exist "%GAME%Play Decksplash (exclusive fullscreen).bat" del /q "%GAME%Play Decksplash (exclusive fullscreen).bat"
if exist "%BACKUP%\launch_Decksplash.exe" move /y "%BACKUP%\launch_Decksplash.exe" "%GAME%launch_Decksplash.exe" >nul
echo The original game files have been restored.
echo (DeckSplashRevival.ini and the Music folder were left in place; delete them if you like.)
pause
