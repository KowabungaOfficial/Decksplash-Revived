DECKSPLASH REVIVAL 1.5
======================
Makes the old Decksplash build playable again:
  * No Easy Anti-Cheat, no Steam login, no dead Bossa/PlayFab servers needed
  * PLAY OFFLINE against bots (2 to 12 players, 8 by default)
  * PLAY ONLINE with friends through a free Photon account, with bots filling empty slots
  * 5 NEW MAPS built from the game's own art, on top of the original arenas
  * Loot boxes work again: one per level up, plus a one-time free box
  * YOUR OWN MUSIC: drop MP3s in the Music folder and they play while you skate
  * Button prompts that match what you play with: keyboard, Xbox, PlayStation or Switch
  * PC-style options: one APPLY button, Window Mode, Field of View, smooth high-refresh play
  * Edit your name and pick a profile picture in-game
  * DualSense (PS5) controller support
The original game's graphics and menus are kept; the additions are listed below.


NEW IN 1.5
----------
* APPLY BUTTON (Options): changes on the Video, Audio and General tabs now wait for
  APPLY, next to DEFAULTS at the bottom of the page (Y on a controller, Y on the
  keyboard, or click it). APPLY is greyed out while everything is applied, lights up as
  soon as you change something, and greys out again once your changes are applied.
  Leaving Options without pressing APPLY drops the changes.
  DEFAULTS still resets the tab you are on straight away (this mod's settings on that
  tab included). Rebinding keys on the Controls tab works as before.
  The old "Apply Resolution" button is gone.
* WINDOW MODE (Options > Video) is a drop-down in place of the Fullscreen tick box:
    Fullscreen          exclusive fullscreen: the game switches your monitor to the
                        Resolution and Refresh Rate you pick
    Borderless Window   a window with no borders covering the whole monitor, at the
                        monitor's own resolution (quick to alt-tab)
    Windowed            a normal window at the Resolution you pick
  Rows that do nothing in the chosen mode are greyed out. The first time 1.5 starts it
  picks Fullscreen if the game was fullscreen, Windowed otherwise.
  "Play Decksplash (exclusive fullscreen).bat" is no longer needed; the installer
  removes it.
* FIELD OF VIEW slider (Options > General): 45 to 95, 60 is the game's own. The game
  still widens the view at speed on top of it.
* SMOOTHER MOTION: the game's physics runs 50 times a second and the camera moved in
  those steps, so on a 120 Hz or 144 Hz monitor it looked like 30-50 fps whatever the
  frame counter said. Your board is now drawn between physics steps and the camera
  moves once per frame. "Smooth Motion" (Options > General) switches it off if you
  prefer the old feel.
  For the smoothest picture: Window Mode Fullscreen, your monitor's highest Refresh
  Rate, and VSync on (or Frame Rate Limit set to your refresh rate).
* SKIP TITLE SCREEN (Options > General) now goes straight to the main menu: no
  "controller recommended" picture while the game starts (just the plain loading
  screen while it loads) and no title screen.
  The Bossa logo at launch is gone for everyone: the installer switches it off in the
  game's start-up settings (Decksplash_Data\globalgamemanagers; the original is kept
  in the backup folder).
* Online: 1.5 plays with 1.3 and 1.4 (the maps are the same).


NEW IN 1.4
----------
* PLAY button: the main menu has one "Play" button that asks "Play Online" or
  "Play Offline". While you host an online lobby it shows "Lobby (players/max)": press it
  for "Start Now" or "Cancel Matchmaking".
  "Match Settings" now sits right under Play, above Free Skate.
* LOOT BOXES
  - "Get a Free Loot Box" gives one box (once).
  - Every level up gives a loot box. The game remembers which levels have paid out, so a
    level is never skipped (any missed ones are paid when the game starts), and a
    "LEVEL n!" notice shows on the results screen.
  - Each box holds two items, either side of the crate.
  - Fixed: Customise Deck showed nothing. It now lists every deck, truck and wheel; the
    ones you own (including everything from loot boxes) can be equipped, the rest are
    shown locked.
* Fixed: "Skip Title Screen" (Options > General) now skips the title screen.
* BUTTON PROMPTS follow what you are using, and switch as soon as you touch something else:
    Keyboard / mouse   ENTER, ESC, Q / E, R keys
    Xbox               the game's own A B X Y / LB RB
    PlayStation        Cross, Circle, Square, Triangle / L1 R1 (DualShock 4, DualSense)
    Nintendo Switch    B A Y X / L R (Switch Pro controller)
  New menu keys on the keyboard, to match: Enter = select, Esc = back, Q / E (or Tab) =
  previous / next tab, R = restart (Free Skate and challenges) and Restore Defaults
  (Options). To always show one style, set ButtonPrompts= in DeckSplashRevival.ini to
  Keyboard, Xbox, PlayStation or Nintendo (Auto is the default).
* NEW TEXTURES on the five custom maps, drawn to match the game's art (its brush-stroke
  shader still paints over them, like it does on the original arenas):
    Pool Courtyard   a tiled aqua pool, sandstone block walls and planters, light
                     skatepark concrete on the decks and ledges
    Coral Lagoon,    nailed boardwalk planks, sandstone planters, skatepark-concrete ledges
    Sandcastle
    Orrery           navy floor panels with brass seams and faint stars
    Gearworks        steel tread plates with brass bolts
  These replace textures that were made for other shapes (they showed seams when tiled).
  The "map previews" pictures are updated.
* YOUR MUSIC
  1. Put MP3 files in the "Music" folder next to Decksplash.exe (the installer makes it;
     sub-folders are fine).
  2. Name them  Artist - Song.mp3  (for example  My Band - My Song.mp3).
     "01 - Artist - Song.mp3" works too.
  They play shuffled in every game mode - online and offline matches, Free Skate and the
  challenges - in place of the game's match music, and a "Now Playing" card with the
  song and artist slides in each time a song starts. The menus keep the game's music.
  Options > Audio:
    My Music Volume   its own slider (the game's Music Volume still sets the game's music)
    Play My Music     on/off (shows how many songs it found)
    Show Song Names   on/off for the Now Playing card
    Shuffle Songs     off = play in file-name order
  F8 skips to the next song. Also in DeckSplashRevival.ini ([Music]), where MusicFolder=
  can point at another folder, such as your own music library.
* Online: 1.4 plays with 1.3 and 1.3.1 (the maps are the same).


NEW IN 1.3.1
------------
* Free Skate (main menu) now lists the five new maps too.
* Match Settings > Maps opens a list: pick All Maps, New Maps Only, Classic Maps Only or
  any single map (the current choice is marked with ">").
* Fixed: after closing Match Settings, the main menu buttons could stay greyed out.
* Fixed: the bottom of Options > Video (Chromatic Aberration) ran off the panel. The rows
  are now fitted to the panel.


NEW IN 1.3
----------
* Five new maps. Each one is built inside one of the original arenas, using that arena's
  own textures, palm trees, lamps, boost pads and rail look, and laid out the Splatoon way:
  two mirrored halves with a team base at each end and the fight for the middle.

    Coral Lagoon     (Beach)        A sunken mosaic bowl ringed by a quarter-pipe boardwalk,
                                    with a volcano in the middle, funboxes, kickers and ledges.
    Sandcastle       (Beach)        A three-tier sandcastle in a moat: bank up the tiers,
                                    grind the turrets, use the gap kickers to clear the moat.
    Pool Courtyard   (Plaza)        Yellow and blue courtyards split by a deep empty pool,
                                    with pyramids, a manual pad and long rails.
    Orrery           (Observatory)  A round track under the turning planets with a glowing
                                    sun bowl in the middle, orbit rails and kickers.
    Gearworks        (Quadrant)     Inside the clock: an octagonal gear pit, raised terraces,
                                    brass quarter-pipes and boost-strip lanes.

  They work offline and online (bots know them too) with painting, the minimap, spawns,
  out-of-bounds, and the mid-match landing zone, which now sits in the middle of each map
  (on the volcano, the castle tower, the bottom of the pool, the sun bowl, the gear hub).
  The map's name is shown when it loads. The "map previews" folder has an overview of each
  one (rendered outside the game, so lighting differs; spawn points and the landing zone are
  marked there with coloured posts).
* Match Settings > Maps: All, New Maps Only, Classic Maps Only, or any single map.
  Online, the host's choice is used. The new maps are also in Free Skate.
* Options > Video now works like other PC games:
    Resolution        "2560 x 1440  (16:9)", largest first
    Refresh Rate      only the rates your monitor supports at that resolution
    Frame Rate Limit  30 to 360 FPS, Unlimited, or "Custom..." (type a number, press Enter).
                      It applies straight away. Your 1.2 refresh-rate choice carries over here.
  (1.5: the refresh rate note that was here no longer applies - see Window Mode.)
  With VSync on, the frame rate always follows the monitor; turn VSync off to use the limit.
* Every dropdown list scrolls with the mouse wheel.
* Online: 1.3 only sees games hosted by other 1.3 players (so nobody joins a match on a map
  they don't have). Everyone in your group needs to update.


NEW IN 1.2
----------
* Refresh rate could be set to anything (now replaced by the Frame Rate Limit in 1.3).


NEW IN 1.1
----------
* DualSense and DualSense Edge controllers work (USB or Bluetooth). DualShock 4 and
  Xbox controllers already worked.
* The "help us reach 100,000" screen when you quit is gone - Exit now just quits.
* The "Wishlist on Steam" panel is gone from the main menu.
* Loot boxes: you get one every time you level up, and "Free loot boxes" on the loot
  box screen gives boxes once (no email needed). Loot boxes unlock decks, trucks
  and wheels you don't own yet (duplicates turn into coins).
  NOTE: because loot boxes need something to unlock, cosmetics are now earned. You keep
  a starter set plus whatever you have equipped. To unlock everything instead, set
  UnlockAllCosmetics=true in DeckSplashRevival.ini.
* Match Settings has "Name" (click it, type, press Enter; Esc cancels) and
  "Profile Picture" (pick any PNG or JPG; it shows on your player card).
* Options > Video: Depth of Field, Vignette and Chromatic Aberration can be turned off,
  and Resolution and Refresh Rate are now two separate lists.
* Options > General: "Skip Title Screen" goes straight to the main menu on launch.
* Fixed: leaving Match Settings no longer makes the "Match Settings" button vanish.


INSTALL
-------
1. Copy this whole "DeckSplash Revival" folder into your DeckSplash game folder
   (the folder that contains Decksplash.exe).
2. Double-click "Install DeckSplash Revival.bat".
   It backs up the original files to "DeckSplash Revival Backup" first
   (Assembly-CSharp.dll and globalgamemanagers).
   (Updating from an older version? Just run it again - your settings file is kept.)
3. Start the game with Decksplash.exe.
   (The installer moves the anti-cheat launcher launch_Decksplash.exe into the backup
   folder so it can't be started by accident. The EasyAntiCheat folder is no longer used
   and can be deleted.)

To undo everything, run "Uninstall DeckSplash Revival.bat".


PLAY OFFLINE (vs bots)
----------------------
Main menu > Play > Play Offline. A match starts on a random map with bots filling every
other slot. Use "Match Settings" to change the number of players, bot skill and maps.


PLAY ONLINE WITH FRIENDS (one-time setup, about 5 minutes)
----------------------------------------------------------
The original online servers belonged to Bossa and are gone, so online play uses
Photon (the same service the game was built on) with your own free account.
The free plan allows 20 people online at once, which is plenty for a 12-player match
(bots don't count).

1. Go to photonengine.com and create a free account.
2. In the dashboard choose "Create a new app". Set the type to PUN (Photon Unity
   Networking) and give it any name.
3. Copy the App ID (a long code like 1a2b3c4d-....).
4. Open DeckSplashRevival.ini (in the game folder, next to Decksplash.exe) with
   Notepad and paste it after  PhotonAppId=
5. Give your friends the same App ID (or send them your whole game folder after
   installing). Everyone must use the SAME App ID and the SAME Region.

Then everyone presses Play > Play Online. The first player looks for a game for a few
seconds and, if none is found, hosts one. Others who press Play Online join it.
While you are hosting, the Play button shows "Lobby (players/max)": press it and choose
"Start Now" to start immediately, or the match starts by itself when the room is full or
after LobbyWaitSeconds (60 by default). Empty slots are filled with bots unless you
switch "Online Bots" off in Match Settings.


CONTROLLERS
-----------
Xbox (One / Series), DualShock 4 and DualSense / DualSense Edge are recognised
automatically. Plug the controller in (or pair it) before starting the game.
Switch Pro controllers get Switch button prompts when Windows reports them as one.
Other pads (8BitDo...) work best through Steam's controller support set to act as an
Xbox controller. The button prompts follow the controller you last used (see 1.4 above).


MATCH SETTINGS (main menu)
--------------------------
  Name            click, type a new name, press Enter (Esc cancels)
  Profile Picture pick a PNG/JPG from your PC
  Players         2/4/6/8/10/12 total, split into two teams (8 = 4v4)
  Online Bots     fill empty online slots with bots, or not
  Bot Skill       Easy / Normal / Hard
  Online Region   must match your friends'
  Maps            opens a list: All / New Maps Only / Classic Maps Only / one map
Everything is also in DeckSplashRevival.ini.


IF SOMETHING GOES WRONG
-----------------------
The game writes a log to  Decksplash_Data\output_log.txt
Every line from this mod starts with [DSR]. If something breaks, close the game and
send that file - it shows exactly where things went wrong.
If the profile picture window opens behind the game, switch the game to windowed
mode (Options > Video) first.


KNOWN LIMITS
------------
* Bots are run by whoever hosts. If the host quits mid-match, the bots stop moving.
* The pre-match and results screens only have a few name slots per team, so in big
  matches they list the first players on each team (humans are listed first).
  Everyone still plays and scores normally.
* The shop used the old servers and does nothing. Steam party invites are not used
  (friends join with Play Online). Your profile picture is only shown to you.
* Power-up pickups were unfinished in this build of the game and are left as they were.
* The loading picture for a new map is the one of the arena it is built in.
* Bots skate, jump, spin, grind and fire shockwaves, but they are simple: they can
  get stuck on scenery (they respawn themselves after a while).


The "source" folder has the full source code of the mod and the patcher.
MP3 decoding uses NLayer (MIT licence, (c) Mark Heath, Andrew Ward and contributors);
its licence is in source\mod\thirdparty\NLayer\LICENSE.txt.
