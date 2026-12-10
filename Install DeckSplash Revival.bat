@echo off
setlocal
title DeckSplash Revival - Install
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
if not exist "%MANAGED%\Assembly-CSharp.dll" (
  echo Game files were not found in "%MANAGED%".
  pause
  exit /b 1
)
if not exist "%BACKUP%" mkdir "%BACKUP%"
if not exist "%BACKUP%\Assembly-CSharp.dll" copy /y "%MANAGED%\Assembly-CSharp.dll" "%BACKUP%\Assembly-CSharp.dll" >nul
copy /y "%HERE%files\Decksplash_Data\Managed\Assembly-CSharp.dll" "%MANAGED%\Assembly-CSharp.dll" >nul || goto fail
copy /y "%HERE%files\Decksplash_Data\Managed\DeckSplashRevival.dll" "%MANAGED%\DeckSplashRevival.dll" >nul || goto fail
if not exist "%GAME%DeckSplashRevival.ini" copy /y "%HERE%DeckSplashRevival.ini" "%GAME%DeckSplashRevival.ini" >nul
if exist "%GAME%Play Decksplash (exclusive fullscreen).bat" del /q "%GAME%Play Decksplash (exclusive fullscreen).bat"
call :ggm || goto fail
if not exist "%GAME%Music" mkdir "%GAME%Music"
if not exist "%GAME%Music\Put your MP3s here.txt" copy /y "%HERE%files\Music\Put your MP3s here.txt" "%GAME%Music\Put your MP3s here.txt" >nul
if exist "%GAME%launch_Decksplash.exe" move /y "%GAME%launch_Decksplash.exe" "%BACKUP%\launch_Decksplash.exe" >nul
echo.
echo  DeckSplash Revival is installed.
echo.
echo  - Start the game with Decksplash.exe (Easy Anti-Cheat is no longer used).
echo  - Play ^> Play Offline works right away.
echo  - Options ^> Video ^> Window Mode: Fullscreen, Borderless Window or Windowed.
echo  - 5 new maps are in the rotation (Match Settings ^> Maps to choose).
echo  - Put MP3s named "Artist - Song.mp3" in the Music folder to skate to your own music.
echo  - For online play, put your Photon App ID in DeckSplashRevival.ini
echo    (see README.txt). Your original files are in "DeckSplash Revival Backup".
echo.
pause
exit /b 0
:ggm
rem The game's start-up settings (globalgamemanagers): no start-up logo, and "Fullscreen" is real
rem exclusive fullscreen (Borderless Window is a separate choice in Options). Only the original file is replaced.
set "GGM=%GAME%Decksplash_Data\globalgamemanagers"
set "NEWGGM=%HERE%files\Decksplash_Data\globalgamemanagers"
if not exist "%GGM%" exit /b 0
fc /b "%NEWGGM%" "%GGM%" >nul 2>&1 && exit /b 0
set "SUM="
for /f "skip=1 delims=" %%H in ('certutil -hashfile "%GGM%" MD5 2^>nul') do if not defined SUM set "SUM=%%H"
if defined SUM set "SUM=%SUM: =%"
set "SIZE=0"
for %%A in ("%GGM%") do set "SIZE=%%~zA"
set "ORIGINAL=0"
if /i "%SUM%"=="df25d44df0c44d0c0a7cd647e6293cb9" set "ORIGINAL=1"
if not defined SUM if "%SIZE%"=="1233380" set "ORIGINAL=1"
if "%ORIGINAL%"=="1" goto ggm_copy
echo  Note: Decksplash_Data\globalgamemanagers is not the version this mod knows, so it was left
echo  alone. Everything works, but the start-up logo stays and Fullscreen is borderless.
exit /b 0
:ggm_copy
if not exist "%BACKUP%\globalgamemanagers" copy /y "%GGM%" "%BACKUP%\globalgamemanagers" >nul
copy /y "%NEWGGM%" "%GGM%" >nul || exit /b 1
exit /b 0
:fail
echo.
echo Copying failed. Close the game if it is running and try again.
pause
exit /b 1
