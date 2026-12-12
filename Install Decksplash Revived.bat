@echo off
setlocal
title Decksplash Revived - Install
set "HERE=%~dp0"
rem 1.9.16: UPDATE NOW in the game runs this as  "Install Decksplash Revived.bat" /quiet "<game folder>"
rem (no waiting for keys; the game folder is given because the update is unpacked elsewhere)
set "QUIET="
if /i "%~1"=="/quiet" set "QUIET=1"
set "GAME="
if not "%~2"=="" if exist "%~2\Decksplash.exe" set "GAME=%~f2\"
if not defined GAME if exist "%HERE%Decksplash.exe" set "GAME=%HERE%"
if not defined GAME if exist "%HERE%..\Decksplash.exe" set "GAME=%HERE%..\"
if not defined GAME (
  echo Could not find Decksplash.exe.
  echo Put this "Decksplash Revived" folder inside your DeckSplash game folder
  echo ^(the folder that has Decksplash.exe in it^) and run this file again.
  echo.
  if not defined QUIET pause
  exit /b 1
)
set "MANAGED=%GAME%Decksplash_Data\Managed"
set "BACKUP=%GAME%Decksplash Revived Backup"
rem versions before 1.6 kept the backup in "DeckSplash Revival Backup"
if not exist "%BACKUP%" if exist "%GAME%DeckSplash Revival Backup" move "%GAME%DeckSplash Revival Backup" "%BACKUP%" >nul
if not exist "%MANAGED%\Assembly-CSharp.dll" (
  echo Game files were not found in "%MANAGED%".
  if not defined QUIET pause
  exit /b 1
)
if not exist "%BACKUP%" mkdir "%BACKUP%"
if not exist "%BACKUP%\Assembly-CSharp.dll" copy /y "%MANAGED%\Assembly-CSharp.dll" "%BACKUP%\Assembly-CSharp.dll" >nul
copy /y "%HERE%files\Decksplash_Data\Managed\Assembly-CSharp.dll" "%MANAGED%\Assembly-CSharp.dll" >nul || goto fail
copy /y "%HERE%files\Decksplash_Data\Managed\DeckSplashRevival.dll" "%MANAGED%\DeckSplashRevival.dll" >nul || goto fail
rem the P2P network library (world match list, connections through routers)
if not exist "%GAME%Decksplash_Data\Plugins" mkdir "%GAME%Decksplash_Data\Plugins"
copy /y "%HERE%files\Decksplash_Data\Plugins\dsr_net.dll" "%GAME%Decksplash_Data\Plugins\dsr_net.dll" >nul || goto fail
copy /y "%HERE%files\Decksplash_Data\Plugins\dsr_smaa.dll" "%GAME%Decksplash_Data\Plugins\dsr_smaa.dll" >nul || goto fail
rem 1.9.22: the custom maps' own textures (Decksplash_Data\DSR\maps; old ones are replaced)
if not exist "%GAME%Decksplash_Data\DSR\maps" mkdir "%GAME%Decksplash_Data\DSR\maps"
del /q "%GAME%Decksplash_Data\DSR\maps\*.jpg" >nul 2>&1
copy /y "%HERE%files\Decksplash_Data\DSR\maps\*.jpg" "%GAME%Decksplash_Data\DSR\maps\" >nul || goto fail
rem 1.9.12: the game starts in a window (1.9.11 and older could switch it to fullscreen at every start).
rem With settings from 1.9.11 or older, or none yet, the window the game opens with is set to "not
rem fullscreen" as well (a value the game keeps in the registry), so the first start doesn't switch either.
set "INI=%GAME%DeckSplashRevival.ini"
set "WINRESET=1"
if exist "%INI%" (
  findstr /b /i /c:"SettingsVersion=" "%INI%" >nul 2>&1 && set "WINRESET="
)
if defined WINRESET reg add "HKCU\Software\Bossa Studios\Decksplash" /v "Screenmanager Is Fullscreen mode_h3981298716" /t REG_DWORD /d 0 /f >nul 2>&1
if not exist "%GAME%DeckSplashRevival.ini" copy /y "%HERE%DeckSplashRevival.ini" "%GAME%DeckSplashRevival.ini" >nul
if exist "%GAME%Play Decksplash (exclusive fullscreen).bat" del /q "%GAME%Play Decksplash (exclusive fullscreen).bat"
call :ggm || goto fail
if not exist "%GAME%Music" mkdir "%GAME%Music"
copy /y "%HERE%files\Music\Put your MP3s here.txt" "%GAME%Music\Put your MP3s here.txt" >nul
rem 1.9.16: the songs that come with the mod, and their credits. Each song is added once: one you have
rem deleted isn't added again by a later update (the list of added songs is kept in the Music folder).
if exist "%HERE%files\Music\Music credits.txt" copy /y "%HERE%files\Music\Music credits.txt" "%GAME%Music\Music credits.txt" >nul
set "ADDED=%GAME%Music\Songs added by Decksplash Revived.txt"
if exist "%HERE%files\Music\*.mp3" if not exist "%ADDED%" (
  >"%ADDED%" echo Songs the Decksplash Revived installer has added to this folder. A song you delete is not added again.
)
for %%F in ("%HERE%files\Music\*.mp3") do (
  findstr /l /x /i /c:"%%~nxF" "%ADDED%" >nul 2>&1 || (
    if not exist "%GAME%Music\%%~nxF" copy "%%~fF" "%GAME%Music\%%~nxF" >nul
    >>"%ADDED%" echo %%~nxF
  )
)
if exist "%GAME%launch_Decksplash.exe" move /y "%GAME%launch_Decksplash.exe" "%BACKUP%\launch_Decksplash.exe" >nul
echo.
echo  Decksplash Revived is installed.
echo.
echo  - Start the game with Decksplash.exe (Easy Anti-Cheat is no longer used).
echo  - Play ^> Play Offline works right away.
echo  - The game starts in a window. Options ^> Video ^> Window Mode: Fullscreen,
echo    Borderless Window or Windowed.
echo  - Options ^> Video has a switch for each screen effect the game uses; Help
echo    ^(Tricks ^& Tips^) is now the last tab in Options.
echo  - 10 new maps are in the rotation, the developers' unfinished The Strip, Prism and
echo    Trinity finished among them (Match Settings ^> Maps to choose).
echo  - Music: Options ^> Audio ^> Included Music downloads the 13 songs by Melodic In Fusion
echo    (CC BY 4.0) into the Music folder - or unzip addedmusic.zip from the release page there.
echo    Add your own MP3s named "Artist - Song.mp3" to skate to your own music.
echo  - Split-screen: Play ^> Play Offline ^> Split-Screen, 2-4 players with a controller each.
echo  - When a new version is out, UPDATE NOW shows on the main menu.
echo  - Your profile picture ^(Match Settings^) is shown to everyone in a match, next to your name.
echo  - Online: Play ^> Quick Match or Play Online. One player hosts and the others
echo    connect to them: find public matches anywhere with Join Public Match, or use an
echo    invite code (see README.txt). No account needed. If Windows Firewall asks about
echo    Decksplash, choose Allow.
echo  - Your original files are in "Decksplash Revived Backup".
echo.
if not defined QUIET pause
exit /b 0
:ggm
rem The game's start-up settings (globalgamemanagers): "Fullscreen" is real
rem exclusive fullscreen (Borderless Window is a separate choice in Options), and more than
rem one copy of the game can run (for "Test Online Play.bat"). Only known versions are replaced.
set "GGM=%GAME%Decksplash_Data\globalgamemanagers"
set "NEWGGM=%HERE%files\Decksplash_Data\globalgamemanagers"
if not exist "%GGM%" exit /b 0
fc /b "%NEWGGM%" "%GGM%" >nul 2>&1 && exit /b 0
set "SUM="
for /f "skip=1 delims=" %%H in ('certutil -hashfile "%GGM%" MD5 2^>nul') do if not defined SUM set "SUM=%%H"
if defined SUM set "SUM=%SUM: =%"
rem this same file with the start-up logo switched off by Skip Title Screen (1.9.15): kept as it is
if /i "%SUM%"=="f6846522af29f67a42ae3c2fc7b1621d" exit /b 0
set "SIZE=0"
for %%A in ("%GGM%") do set "SIZE=%%~zA"
set "ORIGINAL=0"
if /i "%SUM%"=="df25d44df0c44d0c0a7cd647e6293cb9" set "ORIGINAL=1"
rem the version Decksplash Revived 1.5 to 1.9.1 installed (it also hid the start-up logo)
if /i "%SUM%"=="c1faec91ba5aaaf46b838937edea7a99" set "ORIGINAL=1"
rem the version Decksplash Revived 1.9.2 and 1.9.3 installed (it still allowed only one copy of the game)
if /i "%SUM%"=="523469ff6c8b19a22fc95d2b8b39a44d" set "ORIGINAL=1"
if not defined SUM if "%SIZE%"=="1233380" set "ORIGINAL=1"
if "%ORIGINAL%"=="1" goto ggm_copy
echo  Note: Decksplash_Data\globalgamemanagers is not the version this mod knows, so it was left
echo  alone. Everything works, but Fullscreen is borderless and only one copy of the game
echo  can run at a time ("Test Online Play.bat" needs more than one).
exit /b 0
:ggm_copy
if not exist "%BACKUP%\globalgamemanagers" copy /y "%GGM%" "%BACKUP%\globalgamemanagers" >nul
copy /y "%NEWGGM%" "%GGM%" >nul || exit /b 1
exit /b 0
:fail
echo.
echo Copying failed. Close the game if it is running and try again.
if not defined QUIET pause
exit /b 1
