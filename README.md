# Decksplash-Revived
Decksplash is back. Now with modern features including FOV, Better Controller Support, More Setting Options, New In-Game Music Player, Loot Box Overhall, More Maps, Bots for Offline and Online. The Game From 2017 is now back!


> [!WARNING] 
> Claude Opus 5.5 was used to do a lot of this work.
> 
> I just provide files and give it the vision.

DeckSplash Revival restores the original Decksplash build, making it playable
again without Easy Anti-Cheat, a Steam login, or the discontinued Bossa/PlayFab
servers. It preserves the game's original graphics, menus and gameplay while
adding offline bots, online multiplayer, five new maps (work in progress), modern PC settings,
custom music, controller support and restored cosmetic progression.


1. INSTALLATION
===============

1. Copy the entire "DeckSplash Revival" folder into your game directory, where
   Decksplash.exe is located.
2. Run "Install DeckSplash Revival.bat". The installer backs up the original
   Assembly-CSharp.dll and globalgamemanagers files to "DeckSplash Revival Backup".
3. Launch the game using Decksplash.exe.

Updating: Run the installer again. Your existing settings are preserved.
Uninstalling: Run "Uninstall DeckSplash Revival.bat".

The installer moves launch_Decksplash.exe into the backup folder to prevent
accidental use of the old anti-cheat launcher. The unused EasyAntiCheat folder
can be deleted. The old exclusive fullscreen batch file is also removed.


2. OFFLINE AND ONLINE PLAY
==========================

OFFLINE
-------
Select Play > Play Offline from the main menu. A match begins with bots filling
all remaining player slots. Match Settings controls player count, bot skill
and map selection.

ONLINE (WORK IN PROGESS, NOT FINAL ONLINE SOLUTION)
------
Online multiplayer uses Photon, the networking service the original game was
built on. A free Photon account supports 20 concurrent players under the plan
described for this release. Bots do not count toward that limit.

One-time setup:

1. Create a free account at https://www.photonengine.com/.
2. In the Photon dashboard, create a new app using PUN (Photon Unity Networking).
3. Copy the App ID.
4. Open DeckSplashRevival.ini, located next to Decksplash.exe, in Notepad.
5. Paste the App ID after PhotonAppId= and save the file.
6. Have your friends use the same App ID, region and Revival version.

Select Play > Play Online. The first player searches for an existing match and
hosts one if none is found. Other players can join using the same menu option.

While hosting, Play becomes "Lobby (players/max)". Select it for Start Now or
Cancel Matchmaking. Matches start automatically when the lobby is full or the
LobbyWaitSeconds timer expires (60 seconds by default). Empty slots are filled
with bots unless Online Bots is disabled.


3. MATCH SETTINGS
=================

Available from the main menu, directly below Play:

  Name            Enter a player name; Enter saves, Esc cancels.
  Profile Picture Select a PNG or JPG for your local player card.
  Players         2, 4, 6, 8, 10 or 12 total players in two teams.
                  Default: 8 players (4v4). Maximum: 12 players (6v6).
  Online Bots     Enable or disable bots in empty online slots.
  Bot Skill       Easy, Normal or Hard.
  Online Region   Must match your friends' region.
  Maps            All Maps, New Maps Only, Classic Maps Only or a single map.

The selected map option is marked with ">". Online matches use the host's map
selection. Match settings are also available in DeckSplashRevival.ini.


4. MAPS
=======

Five new arenas supplement the original maps. Each uses assets from an existing
arena, custom textures styled to match the game's brush-stroke visuals, and a
Splatoon-inspired layout with mirrored halves, opposing team bases and a
central contested area.

  CORAL LAGOON (Beach)
  A sunken mosaic bowl surrounded by a quarter-pipe boardwalk, with a central
  volcano, funboxes, kickers and ledges. Features nailed wooden planks,
  sandstone planters and skatepark concrete.
  Landing zone: volcano.

  SANDCASTLE (Beach)
  A three-tier sandcastle surrounded by a moat, with banked tiers, grindable
  turrets and gap kickers. Features boardwalk planks, sandstone planters and
  concrete ledges.
  Landing zone: castle tower.

  POOL COURTYARD (Plaza)
  Yellow and blue courtyards separated by a deep, empty tiled pool, with
  pyramids, a manual pad, long rails, sandstone walls and concrete ledges.
  Landing zone: pool bottom.

  ORRERY (Observatory)
  A circular track beneath rotating planets, with a glowing sun bowl, orbit
  rails, kickers and navy floor panels with brass seams and faint stars.
  Landing zone: sun bowl.

  GEARWORKS (Quadrant)
  An octagonal gear pit inside a clock, with raised terraces, brass quarter-pipes,
  boost-strip lanes and steel tread plates with brass bolts.
  Landing zone: gear hub.

All five maps support offline play, online multiplayer, bots and Free Skate.
Painting, minimaps, spawns, out-of-bounds detection and mid-match landing zones
are supported. The map name appears during loading.

The "map previews" folder contains overhead views with spawn points and landing
zones marked by coloured posts. Previews are rendered outside the game, so
lighting may differ.


5. OPTIONS AND PERFORMANCE
==========================

APPLY AND DEFAULTS
------------------
Changes on the Video, Audio and General tabs are saved using APPLY, located
beside DEFAULTS. Activate APPLY by clicking it or pressing Y.

APPLY is enabled when there are pending changes and disabled once they are
applied. Leaving Options without applying discards pending changes. DEFAULTS
immediately resets the current tab, including Revival settings. Control
rebinding continues to work as in the original game.

All dropdown menus support mouse-wheel scrolling. The old Apply Resolution
button has been replaced by the unified APPLY button.

VIDEO
-----
  Window Mode          Fullscreen, Borderless Window or Windowed.
  Resolution           Displays available resolutions with aspect ratios,
                       highest resolution first.
  Refresh Rate         Displays monitor-supported rates for the selected
                       resolution.
  Frame Rate Limit     30-360 FPS, Unlimited or Custom (type a value and press
                       Enter).
  VSync                Synchronizes frame rate with the display. Disable it
                       to use the frame rate limit.
  Depth of Field       Can be disabled.
  Vignette             Can be disabled.
  Chromatic Aberration Can be disabled.

Window modes:

  Fullscreen        Exclusive fullscreen using the selected resolution and
                    refresh rate.
  Borderless Window Borderless desktop-sized window for quick Alt+Tab.
  Windowed          Standard window using the selected resolution.

Settings that do not apply to the selected mode are greyed out. On the first
launch of version 1.5, the previous fullscreen preference determines the initial
window mode. The refresh-rate preference from version 1.2 carries over to the
Frame Rate Limit setting.

GENERAL
-------
  Field of View     Adjustable from 45 to 95 degrees (original default: 60).
                    The camera still widens the view at higher speeds.
  Smooth Motion     Interpolates board rendering between the game's 50 Hz
                    physics steps and updates the camera every rendered frame,
                    improving motion on high-refresh displays without changing
                    the physics update rate. Disable for the original feel.
  Skip Title Screen Launches directly into the main menu.

Recommended for smooth gameplay: use Fullscreen, select your monitor's highest
supported refresh rate, and enable VSync or cap the frame rate to match it.


6. CONTROLLERS AND BUTTON PROMPTS
=================================

Xbox One, Xbox Series, DualShock 4, DualSense and DualSense Edge controllers
are automatically recognized. Connect or pair your controller before launching
the game. DualSense and DualSense Edge support USB and Bluetooth.

Nintendo Switch Pro prompts are supported when Windows identifies the device
as a Switch controller. Other controllers, including 8BitDo models, work best
through Steam Input configured to emulate an Xbox controller.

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


7. LOOT BOXES AND COSMETICS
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


8. CUSTOM MUSIC
===============

Add MP3 files to the Music folder next to Decksplash.exe. The installer creates
this folder automatically, and subfolders are supported.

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

Press F8 to skip to the next song. To use another music directory, set
MusicFolder= under [Music] in DeckSplashRevival.ini.


9. INTERFACE FIXES
==================

- Removed the Wishlist on Steam panel from the main menu.
- Removed the promotional screen shown when exiting the game.
- Fixed disappearing or disabled main menu buttons after leaving Match Settings.
- Adjusted the Video options layout so all rows fit inside the panel.


10. TROUBLESHOOTING
===================

The game writes its log to Decksplash_Data\output_log.txt. Revival messages are
prefixed with [DSR]. If a problem occurs, close the game and provide this log
when reporting the issue.

If the profile picture file picker opens behind the game, switch to Windowed
mode before opening it.


11. KNOWN LIMITATIONS
=====================

- Bots are controlled by the host. If the host leaves mid-match, bots stop moving.
- Bots can skate, jump, spin, grind and fire shockwaves, but may get stuck on
  scenery. Stuck bots automatically respawn after a period of time.
- Larger matches may not display every player's name on pre-match and results
  screens due to limited slots. Human players are listed first; all players
  still participate and score normally.
- The original shop is nonfunctional because it relied on discontinued servers.
- Steam party invites are not supported. Friends join through Play Online.
- Profile pictures are visible only to the local player.
- Unfinished power-up pickups remain unchanged from the original build.
- New maps use the loading artwork of their original base arenas.


12. SOURCE CODE AND LICENSING
=============================

The "source" folder contains the complete source code for the mod and patcher.

MP3 decoding uses NLayer, licensed under the MIT License.
Copyright (c) Mark Heath, Andrew Ward and contributors.
License: source\mod\thirdparty\NLayer\LICENSE.txt
