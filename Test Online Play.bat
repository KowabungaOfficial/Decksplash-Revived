@echo off
setlocal
title Decksplash Revived - Online Self-Test
set "HERE=%~dp0"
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
echo.
echo  This starts the game more than once, in small windows on this PC, and the copies
echo  play online together by themselves. Don't touch the windows. Your settings are
echo  not changed. If Windows Firewall asks about Decksplash, choose Allow.
echo.
echo   1 = Basic: one copy hosts an invite-only match, the other checks it is hidden and
echo       refused without the code, joins with it, they play, the host votes it out.
echo       Both check they see each other's name, board and profile picture (lobby,
echo       pre-match screen, skaters, name tags). The joiner changes its board with
echo       Customise Deck in the pause menu; the host checks it sees the new board.
echo       (2 windows, about 3-5 minutes)
echo   2 = Host migration, crash: two players join, then the host's game is killed
echo       mid-match. The two must move the match to a new host and play on.
echo   3 = Host migration, leaving: the same, but the host leaves the match normally.
echo   4 = Host migration, network loss: the same, but the host's PC is cut off from
echo       the others; it must also notice they carried on without it.
echo       (2-4: 3 windows, about 4-6 minutes)
echo   5 = P2P world list: one copy hosts a public P2P match, the other finds it in the
echo       world match list on the internet (public Nostr relays) and joins it through a
echo       P2P connection (direct, or through a relay). Needs internet. (2 windows, 2-5 minutes)
echo   6 = P2P through the relay: the same as 5, but direct connections are switched off in
echo       both copies, as for two players behind carrier-grade NAT or strict firewalls: the
echo       match must still be found and joined, through the internet relay. (2 windows, 2-5 minutes)
echo   7 = Options window (no network): opens Options, goes through every tab with RB and
echo       checks the order and that everything fits inside the window, the Help pages, and
echo       the post-processing switches; saves a picture of each tab. (1 window, about 1 minute)
echo   8 = Anti-aliasing and render scale (no network): in the main menu (held still) and in an
echo       offline match (paused) compares the game's own picture with SMAA, Render Scale,
echo       TAA, FXAA and their mixes: each must keep the game's look and only smooth edges;
echo       with the frame rate; saves a picture of each. (1 window, about 3 minutes)
echo   9 = Update Now (needs internet): asks GitHub for the newest release (with and without
echo       GitHub's API), checks the button shows only when there is an update, then
echo       pretends a newer version is out, downloads
echo       and unpacks the real latest release, and installs it into a stand-in game folder in
echo       the test folder (your game is not changed); the songs come separately (addedmusic.zip);
echo       also the Options ^> Audio ^> Included Music button. (1 window, 2-8 minutes)
echo   0 = Split-screen (no network): plays 2-, 3- and 4-player split-screen matches with
echo       virtual controllers: joining, teams, names (also over the skaters, with Player 1's
echo       picture), each player's part of the screen, camera and HUD, each controller
echo       driving only its own skater, the pause menu (also opened with each controller's
echo       pause button: Xbox Menu, PlayStation Options, Xbox 360 Start), and Customise
echo       Deck from the pause menu with a controller. First: controllers read straight from
echo       Windows (a stand-in DualSense and USB Switch Pro on named pipes, and the list of
echo       PlayStation / Switch pads plugged in), the main menu's Customise Deck (turning the
echo       board), Free Skate (map grid, then its pause menu), and a skate on each finished
echo       map: The Strip, Prism and Trinity. Each player's part of the screen must show the
echo       world (at render scale 100%% and 200%%, TAA and ambient occlusion on and off).
echo       (1 window, about 10-15 minutes)
echo   F = Free Skate (no network): picks Coral Lagoon from the map grid and saves pictures of
echo       its bunting poles and lifeguard towers, opens the pause menu (the map's name, Change
echo       Map), presses Change Map and picks Pool Courtyard from the map grid it opens; pictures
echo       of its arches and agave pots. (1 window, about 3-5 minutes)
echo   C = Controls (no network), with a virtual controller: Customise Deck (R2 / L2 zoom,
echo       the board's light, pointing at the list doesn't change the board), Options sliders
echo       (one step a press on the d-pad and both sticks, Render Scale too), and in Free
echo       Skate: no Play Online on the pause menu, Create / Share back to spawn, the pause
echo       button only pausing, and free look (stays turned, back after 10 s).
echo       (1 window, about 3-5 minutes)
echo.
choice /c 1234567890FC /n /m "Which test? Press 1 to 9, 0 for test 10, F for test 11 or C for test 12: "
set "N=%errorlevel%"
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
