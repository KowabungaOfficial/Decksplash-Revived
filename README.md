# <img style="width: 52px; height: 52px;" src="images/logo.png"> Decksplash Revived

<p align="center"><a href="#installation"><img src="https://img.shields.io/badge/PLATFORM-WINDOWS-1f6feb?style=flat" alt="Platform: Windows" width="19.08%"></a> <a href="https://github.com/KowabungaOfficial/Decksplash-Revived/releases"><img src="https://img.shields.io/badge/DOWNLOAD-1f6feb?style=flat&logo=github&logoColor=white" alt="Download" width="13.14%"></a> <a href="https://github.com/KowabungaOfficial/Decksplash-Revived/releases/latest"><img src="https://img.shields.io/github/v/release/KowabungaOfficial/Decksplash-Revived?style=flat&label=VERSION&color=1f6feb" alt="Current version" width="15.77%"></a> <a href="#online-play"><img src="https://img.shields.io/badge/PLAYERS-UP%20TO%2012-1f6feb?style=flat" alt="Players: up to 12" width="16.59%"></a></p>

Decksplash is back. Now with modern features including FOV slider, Better Controller Support, More Setting Options, New In-Game Music Player, Loot Box Overhall, More Maps, Bots for Offline and Online, and much more. The game from 2017 is now back!


<h2 align="center">Screenshots</h2>
<p align="center">
  <img src="images/screenshot(1).png" width="49%">
  <img src="images/screenshot(2).png" width="49%">
  <img src="images/screenshot(3).png" width="49%">
  <img src="images/screenshot(4).png" width="49%">
</p>

> [!WARNING] 
> Claude Opus 5.5 was used to do a lot of this work.
> 
> I just provide files and give it the vision.

DeckSplash Revival restores the original Decksplash build, making it playable
again without Easy Anti-Cheat, a Steam login, or the discontinued Bossa/PlayFab
servers. It preserves the game's original graphics, menus and gameplay while
adding offline bots, 2-4 player split-screen, online multiplayer (no accounts, with host migration), ten new maps (three of them the developers' unfinished ones, finished),
modern PC settings, music (13 songs available, or add your own), controller support and restored cosmetic progression.

Current version: **1.9.26** - download it from [Releases](https://github.com/KowabungaOfficial/Decksplash-Revived/releases).
README.txt has the full list of changes in every version.


Installation
-------

> [!IMPORTANT]
> To Get Game Go Here And Add License (Must have SteamDB Browser Extension):
> 
> https://steamdb.info/sub/205020/
> After that you can put the game where you'd like.

1. Download the release zip (Decksplash-Revived-1.9.x.zip) and copy the "Decksplash Revived"
   folder from it into your game directory, where Decksplash.exe is located.
2. Run "Install Decksplash Revived.bat". The installer backs up the original
   Assembly-CSharp.dll and globalgamemanagers files to "Decksplash Revived Backup".
3. Launch the game using Decksplash.exe.

For the included songs, use Options > Audio > Included Music in the game, or download
addedmusic.zip from the same release and unzip it into the Music folder in your game directory.

To undo everything, run "Uninstall Decksplash Revived.bat".


Updates
-------
When a new version is released here, an UPDATE NOW button appears on the main menu
(under the GitHub link). Press it to download the update; it then says INSTALL AND
RESTART, which closes the game, runs the new installer and starts the game again.
Updating is never required: the button just stays there until you update. To turn the
check off, set CheckForUpdates=false in DeckSplashRevival.ini. If you already have all the
included songs, only the mod is downloaded; otherwise the missing songs come too.

The check takes the newest release that has a Decksplash-Revived zip. If GitHub's API can't
be used it reads the release pages instead, and if GitHub can't be reached it tries again
after 1, 5 and 15 minutes. On 1.9.17 or 1.9.18 the button may never show on some PCs (for
example with antivirus HTTPS scanning); install 1.9.19 or newer by hand once.

Updating by hand: run the new version's installer. Your existing settings are preserved.


> [!NOTE] 
> The installer moves launch_Decksplash.exe into the backup folder to prevent accidental use of the old anti-cheat launcher. The unused EasyAntiCheat folder can be deleted. The old exclusive fullscreen batch file is also removed.


Linux and Steam Deck
-------

Decksplash Revived runs on Linux and the Steam Deck through Proton (Steam's Windows compatibility layer), with the same
files as on Windows. The installer is a Windows batch file, so on Linux you copy the files yourself: the same files the
installer copies, with the same backup.

> [!NOTE]
> These steps haven't been tested on Linux or a Steam Deck yet. If something doesn't work, open an
> [issue](https://github.com/KowabungaOfficial/Decksplash-Revived/issues) and attach Decksplash_Data/output_log.txt
> from the game folder.

**Installing**

> [!IMPORTANT]
> To Get Game Go Here And Add License (Must have SteamDB Browser Extension):
> 
> https://steamdb.info/sub/205020/
> After that you can put the game where you'd like.

1. On a Steam Deck, do steps 2 to 6 in Desktop Mode (Steam
   button > Power > Switch to Desktop).
2. Open the game folder: in Steam, right-click Decksplash Free Week > Manage > Browse local files. It is the folder
   with Decksplash.exe in it.
3. Download the release zip (Decksplash-Revived-1.9.x.zip) from [Releases](https://github.com/KowabungaOfficial/Decksplash-Revived/releases),
   extract it (in Dolphin: right-click > Extract > Extract archive here) and copy the "Decksplash Revived" folder from
   it into the game folder.
4. Back up the original files, as the installer does: make a folder called "Decksplash Revived Backup" in the game
   folder, copy Decksplash_Data/Managed/Assembly-CSharp.dll and Decksplash_Data/globalgamemanagers into it, and move
   launch_Decksplash.exe into it.
5. Copy everything inside "Decksplash Revived/files" into the game folder, merging the folders and replacing the
   files (its Decksplash_Data goes into the game's Decksplash_Data, its Music into Music).
6. Copy "Decksplash Revived/DeckSplashRevival.ini" into the game folder (not when updating: it holds your settings).
7. Steam starts launch_Decksplash.exe, which is now in the backup folder. To have it start Decksplash.exe instead,
   open the game's Properties > General > Launch Options in Steam and put in:
   ```
   bash -c 'exec "${@/launch_Decksplash.exe/Decksplash.exe}"' -- %command%
   ```
8. Press Play. On a Linux PC, if Steam doesn't offer Play: Properties > Compatibility > Force the use of a specific
   Steam Play compatibility tool, then pick Proton Experimental or the newest Proton.

Steps 4 to 6 in a terminal instead, opened in the game folder (Shift+F4 in Dolphin) once the "Decksplash Revived"
folder is in it. Running them again for an update keeps the first backup and your settings:

```sh
B="Decksplash Revived Backup"; mkdir -p "$B"
[ -e "$B/Assembly-CSharp.dll" ] || cp Decksplash_Data/Managed/Assembly-CSharp.dll "$B/"
[ -e "$B/globalgamemanagers" ]  || cp Decksplash_Data/globalgamemanagers "$B/"
[ ! -e launch_Decksplash.exe ]  || mv launch_Decksplash.exe "$B/"
cp -r "Decksplash Revived/files/." .
[ -e DeckSplashRevival.ini ]    || cp "Decksplash Revived/DeckSplashRevival.ini" .
```

If you keep the game outside Steam, add Decksplash.exe to Steam instead (Games > Add a Non-Steam Game to My
Library) and force Proton in its Properties > Compatibility. It needs no launch options.

**On a Steam Deck**

- The game starts in a window. In Options > Video, set Window Mode to Fullscreen and Resolution to 1280 x 800, then
  APPLY (Y). A Frame Rate Limit of 60 (90 on a Steam Deck OLED) saves battery.
- The Deck's controls reach the game as an Xbox controller, so the prompts are Xbox buttons, which match the Deck's
  A, B, X and Y. Menu pauses and View takes you back to spawn.
- STEAM + X opens the keyboard, to type your name or an invite code.
- Match Settings > Profile Picture: the file picker shows the Deck's files on drive Z: (your home folder is
  Z:\home\deck).
- Split-screen needs a controller for each player; the Deck's own controls count as one.

**Notes for Linux**

- Online play works as on Windows, and Linux and Windows players can play together (everyone needs the same
  version). There is no Windows Firewall question to answer.
- UPDATE NOW finishes an update by running the Windows installer through Proton. If INSTALL AND RESTART doesn't bring
  the game back on the new version, update by hand: steps 3 to 5 with the new zip (or the terminal lines above).
  Your settings and the backup are kept.
- SMAA builds its shaders with Proton's own shader compiler. If SMAA changes nothing and
  Decksplash_Data/output_log.txt has a line starting "SMAA: can't make SMAA", that compiler couldn't build them. TAA,
  FXAA and Render Scale still work, or install Microsoft's compiler into the game's Proton prefix with
  [Protontricks](https://github.com/Matoking/protontricks):
  ```
  protontricks 709310 d3dcompiler_47
  ```
  On a Steam Deck, Protontricks is in the Discover store and runs as
  `flatpak run com.github.Matoking.protontricks 709310 d3dcompiler_47`.

**Uninstalling on Linux**

Put the files in "Decksplash Revived Backup" back where they came from (Assembly-CSharp.dll into
Decksplash_Data/Managed, globalgamemanagers into Decksplash_Data, launch_Decksplash.exe into the game folder). Then
delete Decksplash_Data/Managed/DeckSplashRevival.dll, dsr_net.dll and dsr_smaa.dll in Decksplash_Data/Plugins and the
Decksplash_Data/DSR folder, and clear the launch options.


OFFLINE PLAY
-------
Select Play > Play Offline from the main menu. A match begins with bots filling
all remaining player slots. Match Settings controls player count, bot skill
and map selection.

SPLIT-SCREEN
-------
Play > Play Offline > Split-Screen (2-4 Players): 2 to 4 players on one screen against bots.

- Each player presses A / Cross on their controller (Enter on the keyboard) to join.
- Left / Right on your controller (arrow keys) switches your team; Y / Triangle (Backspace) leaves.
- Select a player and press A / Enter to type their name. Names and teams are kept until changed.
- 2 players split top and bottom; 3 or 4 players get quarters (with 3, the fourth shows the arena).
- Each player has their own camera and HUD, and each controller only works its own skater.
- Each player sees the other players' names over their skaters (with Player 1's profile picture).
- Split-screen is offline only.

ONLINE PLAY
------
Someone hosts, the others join. Nobody needs an account, and there is no server to
set up: the host's game is the server.

Select Play > Play Online:

  Host Public Match        Your match goes on the world match list, so players
                           anywhere can find it. The lobby shows an invite code.
  Host Invite-Only Match   Only players with the invite code can join.
  Join Public Match /      Find a match on the world list or your own network.
  Browse Matches
  Join with Invite Code    Type or paste a friend's code.

Play > Quick Match joins a match if there is one, or hosts one.

Everyone in a match sees each player's name, board and profile picture: on the
pre-match screen, on the results screens and over each skater.

Customise Deck is also in the pause menu of every match (online, offline, split-screen and
Free Skate). It opens over the match with a see-through background, and the board you equip
goes on your skater straight away, for everyone in the match. The main menu's Customise
Deck is unchanged. In both, drag the board with the mouse or use the right stick to turn it
and look at it from any side, and pull R2 / L2 (or use the mouse wheel) to zoom in and out.
The board only changes when you pick an entry (pointing at one with the mouse leaves it as it is).

The small left button on a controller (Create / Share / Back / View / -) takes you back to
spawn when you're stuck; the pause button only pauses. On the ground the right stick turns
the camera freely; it stays where you put it and swings back after 10 seconds.

Play > Free Skate shows every map as a picture with its name (plus Random); pick one to skate.
In Free Skate, Change Map on the pause menu brings the map grid back, so you can move to any
map without leaving for the main menu (Free Skate's pause menu has no Play Online). Every pause
menu shows the name of the map you're on.

Network (in Play Online):

  Internet (default)   Your router is asked to open the match ports (UPnP) so players
                       connect straight to you; if it can't, they connect through P2P.
  P2P                  No router ports needed: players connect through both routers,
                       or through a relay behind strict firewalls or carrier-grade NAT.
  Your Network (LAN)   Only players on your own network.

If the host leaves or drops out mid-match, the match moves to another player and goes
on. If Windows Firewall asks about Decksplash, choose Allow.

In the lobby the host can press Start Now. Matches start automatically when the lobby
is full or the LobbyWaitSeconds timer expires (60 seconds by default). Empty slots are
filled with bots unless Online Bots is disabled.

"Test Online Play.bat" runs self-tests (hosting, joining, host migration, P2P, the
Options window, anti-aliasing, updates) by starting the game in small windows.


Match Settings:

Available from the main menu, directly below Play:

  Name            Enter a player name; Enter saves, Esc cancels. Until you do, you
                  get a made-up skater name.
  Profile Picture Select a PNG or JPG. Everyone in your match sees it next to
                  your name.
  Players         2, 4, 6, 8, 10 or 12 total players in two teams.
                  Default: 8 players (4v4). Maximum: 12 players (6v6).
  Online Bots     Enable or disable bots in empty online slots.
  Bot Skill       Easy, Normal or Hard.
  Maps            All Maps, New Maps Only, Classic Maps Only or a single map.

The selected map option is marked with ">". Online matches use the host's map
selection. Match settings are also available in DeckSplashRevival.ini.


MAPS
=======

Ten new arenas supplement the original maps. Each is set in one of the game's
arenas with its own PBR materials (none of the game's textures on floors, ramps,
decks and walls), themed set dressing and a Splatoon-inspired layout with mirrored
halves, opposing team bases and a central contested area.

  CORAL LAGOON (Beach)
  A sunken mosaic bowl surrounded by a quarter-pipe boardwalk, with a central
  volcano, funboxes, kickers and ledges. A glass mosaic pool floor, teak boardwalk,
  reef stone, coral gardens, giant clams, lifeguard towers, umbrellas, surfboards
  and tiki torches.
  Landing zone: volcano.

  SANDCASTLE (Beach)
  A three-tier sandcastle surrounded by a moat, with banked tiers, grindable
  turrets and gap kickers. Packed and wet sand, sand bricks, moat water, corner
  keeps with flags, gatehouses, buckets, spades and crabs.
  Landing zone: castle tower.

  POOL COURTYARD (Plaza)
  Yellow and blue courtyards separated by a deep, empty tiled pool, with
  pyramids, a manual pad and long rails. A Mediterranean villa: travertine,
  terracotta, stucco, mosaic tiles, loggias, bougainvillea pergolas and cypresses.
  Landing zone: pool bottom.

  ORRERY (Observatory)
  A circular track beneath rotating planets, with a glowing sun bowl, orbit
  rails and kickers. Star-chart enamel, walnut parquet, brass, a glowing sun in an
  armillary cage, telescopes and globes.
  Landing zone: sun bowl.

  GEARWORKS (Quadrant)
  An octagonal gear pit inside a clock, with raised terraces, brass quarter-pipes
  and boost-strip lanes. Riveted tread plate, blued steel, a clock dial in the pit,
  gear trains, copper pipes and a pendulum.
  Landing zone: gear hub.

  PAINTER'S BEDROOM (Plaza)
  Skate at 1:20 scale on a paint-spattered drop cloth on an artist's bedroom floor,
  with giant art portfolios as team bases, a paint palette, books, brushes as rails
  and the room towering around you: oak floorboards, botanical wallpaper, a patchwork
  quilt and a kilim rug.

  LUNAR BOWLS (Beach)
  Skate the Moon: the floor of a huge crater with smaller craters as bowls, launch
  ramps, pipeline rails, a lunar lander and a rover, under the Milky Way with Earth
  over the horizon. Regolith with boot prints and rover tracks, gold foil and solar
  panels.

The game also had three maps its developers never finished (their loading pictures
said "under construction"). They are now finished:

  THE STRIP (Plaza)
  The developers' own layout, kept as they built it: two long lanes that dip and
  climb, raised walkways, wall rides under glass, sky grinds and glass-roofed end
  bowls as team bases. It was a bare grey test level floating in the sky; now it is
  a neon grid world with glowing floors and grinds, data towers and light trails.
  Landing zone: the raised centre.

  PRISM (Plaza)
  Built from its loading picture: a raised triangle with team bases in two corners,
  wall-ride panels, billboards behind pillars and a round bowl deck - a space station
  deck adrift in a nebula, with a crystal prism and a ringed planet.
  Landing zone: the pyramid in the middle.

  TRINITY (Beach)
  Built from its loading picture: a round arena with three raised bowl platforms
  and wall-ride panels, set up as a paint-sport game show with grandstands full of
  fans, scoreboards and a lighting rig.
  Landing zone: the drum in the middle.

All ten maps support offline play, online multiplayer, bots and Free Skate.
Painting, minimaps, spawns, out-of-bounds detection and mid-match landing zones
are supported. The map name appears during loading.

The "map previews" folder has each map's loading picture with two views of the map,
and all the loading pictures together; "board previews" shows the
new decks, trucks and wheels. Previews are rendered outside the game, so
lighting may differ.

OPTIONS, IMPROVEMENTS, AND PERFORMANCE
------------------
Changes on the Video, Audio and General tabs are saved using APPLY, located
beside DEFAULTS. Activate APPLY by clicking it or pressing Y.

APPLY is enabled when there are pending changes and disabled once they are
applied. Leaving Options without applying discards pending changes. DEFAULTS
immediately resets the current tab, including Revival settings. Control
rebinding continues to work as in the original game.

All dropdown menus support mouse-wheel scrolling. The old Apply Resolution
button has been replaced by the unified APPLY button.

VIDEO:

  Window Mode          Fullscreen, Borderless Window or Windowed.
  Resolution           Displays available resolutions with aspect ratios,
                       highest resolution first.
  Refresh Rate         Displays monitor-supported rates for the selected
                       resolution.
  Frame Rate Limit     30-360 FPS, Unlimited or Custom (type a value and press
                       Enter).
  VSync                Synchronizes frame rate with the display. Disable it
                       to use the frame rate limit.
  TAA Anti-Aliasing    On by default (the game's own look). TAA Sharpness
                       0 to 3 (default 0.3).
  FXAA Anti-Aliasing   Off by default, Very Low to Very High.
  SMAA Anti-Aliasing   Off by default, Low to Ultra. Edge smoothing on the
                       finished picture: sharper than FXAA, steadier than TAA.
                       TAA, FXAA and SMAA can be combined (any two, or all
                       three); they only smooth edges, the game's lighting and
                       colours stay as made. (MSAA is gone from 1.9.24: it
                       changed the game's lighting.)
  Render Scale         100% (default) to 200%. Draws the world larger and
                       shrinks it to the screen (supersampling): smoother
                       edges, finer detail, same look. Costs graphics card
                       power: 200% draws four times the pixels.
  Ambient Occlusion,   A switch for each post-processing effect the game uses.
  Bloom, Color Grading,
  Vignette

GENERAL:

  Field of View     Adjustable from 45 to 120 degrees (original default: 60).
                    The camera still widens the view at higher speeds.
  Smooth Motion     Interpolates board rendering between the game's 50 Hz
                    physics steps and updates the camera every rendered frame,
                    improving motion on high-refresh displays without changing
                    the physics update rate. Disable for the original feel.
  Skip Title Screen Launches directly into the main menu and skips the Bossa
                    Studios logo from the next start.

The Options tabs are General, Video, Audio, Controls, Credits and Help (the game's
Tricks & Tips pages, moved here from the main menu).


CONTROLLERS AND BUTTON PROMPTS
=================================

Xbox One, Xbox Series, DualShock 4, DualSense, DualSense Edge and Switch Pro
controllers are automatically recognized, over USB or Bluetooth. Connect or pair
your controller before launching the game. Since 1.9.23, PlayStation and Switch Pro
controllers are also read directly from Windows, so they keep working after Steam
or another app has switched them to a mode DirectInput can't read.

The pause button pauses on every controller: Start (Xbox 360), Menu (Xbox One /
Series) and Options (PlayStation). View and Share work as Back.

Switch Pro controllers get Nintendo prompts. 8BitDo controllers in Switch mode
count as a Switch Pro controller; other controllers work best through Steam Input
configured to emulate an Xbox controller.

Button prompts automatically follow the most recently used input device:

  Keyboard / Mouse   Enter, Esc, Q / E, R
  Xbox               A, B, X, Y / LB, RB
  PlayStation        Cross, Circle, Square, Triangle / L1, R1
  Nintendo Switch    B, A, Y, X / L, R

Keyboard menu shortcuts:

  Enter       Select / confirm
  Esc         Back / cancel
  Q / E       Previous / next tab (Tab also supported)
  R           Restart Free Skate or challenges; restore defaults in Options

To force a particular prompt style, set ButtonPrompts= in DeckSplashRevival.ini
to Auto (default), Keyboard, Xbox, PlayStation or Nintendo.


LOOT BOXES AND COSMETICS
==========================

Loot boxes and cosmetic progression are restored without the original servers.

- Get a Free Loot Box grants one box as a one-time reward, with no
  email required.
- Each level-up awards one box and displays a "LEVEL n!" notice on the results
  screen. Previously missed level rewards are granted when the game starts.
- Each box contains two items, one on each side of the crate.
- Boxes unlock decks, trucks and wheels. Duplicate items convert into coins.
- Customize Deck displays all cosmetics, with unowned items marked as locked.
- Players retain a starter set and their currently equipped items.

To bypass cosmetic progression, set UnlockAllCosmetics=true in
DeckSplashRevival.ini.


CUSTOM MUSIC
===============

13 songs by Melodic In Fusion (see Music Credits below) are available as addedmusic.zip on
each release: Options > Audio > Included Music downloads them into the Music folder next to
Decksplash.exe. Add your own MP3 files there too; subfolders are supported. A song you delete
isn't added back by later updates.

Recommended filename formats:

  Artist - Song.mp3
  01 - Artist - Song.mp3

Custom music replaces match music during online and offline matches, Free Skate
and challenges. The original menu music remains unchanged. A Now Playing card
shows the artist and song title when a track starts.

Options > Audio:

  My Music Volume   Independent volume control for custom music. The original
                    Music Volume setting controls the game's own music.
  Play My Music     Enable or disable custom music; displays song count.
  Show Song Names   Enable or disable the Now Playing card.
  Shuffle Songs     Random playback; disable to play in filename order.
  Included Music    Download downloads the included songs (addedmusic.zip from the latest
                    release) into the Music folder; it says Installed once they're all there.

Press F8 to skip to the next song. To use another music directory, set
MusicFolder= under [Music] in DeckSplashRevival.ini.


INTERFACE FIXES
==================

- Removed the Wishlist on Steam panel from the main menu.
- Removed the promotional screen shown when exiting the game.
- Fixed disappearing or disabled main menu buttons after leaving Match Settings.
- Adjusted the Video options layout so all rows fit inside the panel.


TROUBLESHOOTING
===================

The game writes its log to Decksplash_Data\output_log.txt. Revival messages are
prefixed with [DSR]. If a problem occurs, close the game and provide this log
when reporting the issue.

If the profile picture file picker opens behind the game, switch to Windowed
mode before opening it.


KNOWN LIMITATIONS
=====================

- Bots are controlled by the host. If the host leaves mid-match, the match (and the
  bots) move to another player.
- Bots can skate, jump, spin, grind and fire shockwaves, but may get stuck on
  scenery. Stuck bots automatically respawn after a period of time.
- Larger matches may not display every player's name on pre-match and results
  screens due to limited slots. Human players are listed first; all players
  still participate and score normally.
- The original shop is nonfunctional because it relied on discontinued servers.
- Steam party invites are not supported. Friends join through Play Online.
- Bots and split-screen players 2-4 have no profile picture, only their name.
- Unfinished power-up pickups remain unchanged from the original build.


MUSIC CREDITS
=============================

The songs in the Music folder are by **Melodic In Fusion** - https://melodinfusion.bandcamp.com

- From "2013 Home Recordings": "Time Goes By", "See You Smile", "This Silence",
  "Faked Reality", "Let Go", "Isolation", "Lost & Found", "Sleep My Thoughts Away",
  "Point Of No Return"
- From "start somewhere": "EmptyV", "Don't Count On Me", "Down Again", "The Future Is The Past"

Licensed under [Creative Commons Attribution 4.0 International (CC BY 4.0)](https://creativecommons.org/licenses/by/4.0/).
The recordings are unchanged (only the file names were set to "Artist - Song.mp3").
They are also credited in Options > Credits and in Music\Music credits.txt. The songs
are in each release's addedmusic.zip, not in this repository.


SOURCE CODE AND LICENSING
=============================

The "source" folder contains the complete source code for the mod and patcher.

MP3 decoding uses NLayer, licensed under the MIT License.
Copyright (c) Mark Heath, Andrew Ward and contributors.
License: source\mod\thirdparty\NLayer\LICENSE.txt
