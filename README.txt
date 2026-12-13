DECKSPLASH REVIVED 1.9.26
=========================
Makes the old Decksplash build playable again:
  * No Easy Anti-Cheat, no Steam login, no dead Bossa/PlayFab servers needed
  * PLAY OFFLINE against bots (2 to 12 players, 8 by default) - and SPLIT-SCREEN: 2 to 4
    players on one screen, each with their own controller, against bots
  * PLAY ONLINE: one player's game hosts the match and everyone connects to them. Public
    matches go on a world match list (on public relays, no servers of our own) so players
    anywhere can find them; or share an invite code. P2P mode needs no router ports, and
    works behind carrier-grade NAT and strict firewalls too (through a relay).
    No accounts. Bots fill empty slots. If the host leaves or drops out mid-match, the
    match moves to another player and goes on.
  * 10 NEW MAPS: five built from the game's own art on top of the original arenas, a
    giant painter's bedroom, the Moon, and the three maps the developers left "under
    construction" (The Strip, Prism, Trinity), finished
  * 25 NEW DECKS (art underneath, their own grip tape on top) with matching designed
    trucks and wheels - won from loot boxes
  * Loot boxes work again: one per level up, plus a one-time free box
  * MUSIC: 13 songs by Melodic In Fusion (CC BY 4.0) - one button in Options > Audio gets
    them - and you can drop your own MP3s in the Music folder; a music player is on the
    pause menu
  * UPDATE NOW: when a new version is out, a button on the main menu downloads and
    installs it (never required)
  * Button prompts that match what you play with: keyboard, Xbox, PlayStation or Switch
  * PC-style options: one APPLY button, Window Mode, Field of View, smooth high-refresh play,
    a switch for every post-processing effect, and Help as an Options tab
  * Edit your name and pick a profile picture in-game; everyone in the match sees both
  * Customise Deck from the pause menu in any match - the match stays visible behind it;
    turn the board and zoom in on it (R2 / L2); the pause menu shows the map's name, and
    Free Skate's has Change Map
  * The small left button on a controller (Create / Share / Back / View / -) takes you back
    to spawn when you're stuck; the right stick looks around freely
  * Controllers: Xbox, DualShock 4, DualSense / DualSense Edge and Switch Pro, over USB or
    Bluetooth (PlayStation and Switch pads are read straight from Windows)
The original game's graphics and menus are kept; the additions are listed below.
Project page: https://github.com/KowabungaOfficial/Decksplash-Revived


NEW IN 1.9.26
-------------
* CUSTOMISE DECK: ZOOM. Pull R2 (RT, ZR) to zoom in on the board and L2 (LT, ZL) to zoom out,
  the way games let you inspect an item up close: the harder you pull, the faster it zooms,
  it eases in and out, and it stops at sensible limits (from a bit smaller than the game's
  view to about 2.5 times bigger, less if that would put the board into the camera). The
  mouse wheel zooms too (with the pointer off the list, where the wheel still scrolls).
  Switching tabs, or opening the screen again, shows the board the game's way. The hint
  under the board says how, with your controller's own button names.
* CUSTOMISE DECK: A LIGHT FOR THE BOARD. A soft light from the front lights the board you
  are looking at, so it isn't dark (it lights only that board, nothing else in the game).
* CUSTOMISE DECK: ONLY THE BOARD YOU PICK IS SHOWN. Pointing at other entries with the mouse
  used to put them on the board - and with the pointer resting over the list, scrolling it
  with a controller kept changing the board to whatever passed under the pointer. Now the
  board changes only when you pick an entry (click it, or move to it with a controller).
* BACK TO SPAWN ON THE LEFT SMALL BUTTON: Create (DualSense), Share (DualShock 4), Back /
  View (Xbox) or - (Switch Pro) takes you back to spawn when you get stuck - online, offline,
  split-screen and Free Skate (F1 on the keyboard, as before).
* THE PAUSE BUTTON ONLY PAUSES, AND ONLY IT DOES. The game had "back to spawn" on the
  PlayStation's Options button as well, so pausing with a DualSense / DualShock 4 also put you
  back at spawn; and since 1.9.19 every small button of a pad paused (the mod had pause listen
  to InControl's "Command", which any of them presses), so Create / Share / Back / View opened
  the pause menu. Now Options / Menu / Start (+ on Switch) pause, nothing else. In Free Skate
  the left small button used to restart the level ("press A to start"); from a controller it
  now takes you back to spawn instead.
* NO PLAY ONLINE ON FREE SKATE'S PAUSE MENU (or the tutorials'): Resume, Customise Deck,
  Change Map, Options, Exit.
* FREE LOOK. On the ground, push the right stick and the camera turns around your skater
  (all the way round, and up / down within limits) and stays where you put it. After 10
  seconds without looking around it slowly swings back behind you. Right looks right, up looks
  up; each split-screen player looks with their own controller. (The game's camera had no
  look at all: its own was never switched on.) Options > General > Free Look switches it off.
  In the air the right stick still does air control, and the pause menu stops the look.
* SPLIT-SCREEN WITH RENDER SCALE ABOVE 100% WAS BLACK (since 1.9.24): every player's part
  showed only the HUD (with 3 players, only the map overview in the 4th part showed). Each
  player's view is now drawn at the higher resolution on its own and put into its part of
  the screen by a camera of the mod's own. Test 10 now checks that every part shows the
  world, with TAA and ambient occlusion on and off, at 100% and 200%.
* MENU SLIDERS ON A CONTROLLER: one step for each press of left / right on the d-pad, the left
  stick or the right stick - Field of View 90 -> 89 -> 90, TAA Sharpness 0.1, Render Scale 10%,
  volumes 5%. Held down, it keeps stepping after a moment. (The game moved a slider 4% of its
  length every frame the stick was held - hundreds of percent a second at a high frame rate -
  and on Render Scale those 4% were rounded away, so it didn't move at all.)
* Test 12 ("Test Online Play.bat", press C; or "source\tools\Run test 12.bat"), with a
  virtual controller: Customise Deck's zoom with R2 / L2 (in, out to the limit, faster the
  harder it's pulled, the next tab resets it), its light, pointing at entries leaving the
  board as picked; Options: Field of View and Render Scale one step a press (d-pad, both
  sticks) and repeating when held; Free Skate: no Play Online on the pause menu, Create /
  Share back to spawn without a restart, Options pausing without moving the skater (also
  after the pause menu), and free look turning, staying, and going back after 10 seconds.
  Pictures of each are saved. Tests 10 and 11 expect Free Skate's pause menu without Play
  Online.


NEW IN 1.9.25
-------------
* FREE SKATE: CHANGE MAP. Free Skate's pause menu has a Change Map button (below Customise
  Deck): it takes you straight to Free Skate's map grid, without the "leave?" question, so
  you can go to any map from inside Free Skate. Pick a map there, or B / Esc for the main
  menu. (Exit still asks first, and also comes back to the map grid, as the game always did.)
* THE PAUSE MENU SHOWS THE MAP'S NAME, above its buttons, in their lettering: in Free Skate
  and in matches.
* CORAL LAGOON, only these parts changed (the map is otherwise as it was):
  - the bunting over each base now hangs from a bamboo pole at each end (lashed where the
    line is tied); it used to end in mid-air beside the palms
  - both lifeguard towers have a floor under the cabin (you could look up into the cabin
    from below), undersides on the ramp's steps and the roof's frame, and posts holding up
    the ramp's handrails (five a side) and the deck's side rails
* NOTHING TO SEE THROUGH ON THE TEN NEW MAPS. Each map was checked from where you ride: about
  8,000 spots on its riding surfaces, with the camera 1.3 m and 2.8 m up, and 1,000 lines of
  sight from each, for any surface seen from its back side - the game doesn't draw those, so
  they are holes you see straight through. Before / after (lines of sight ending in a hole,
  per million): Coral Lagoon 313 / 4, Sandcastle 144 / 19, Pool Courtyard 4,180 / 3,
  Orrery 56 / 1, Gearworks 0 / 0, Painter's Bedroom 5,230 / 320 (all from inside a solid base,
  where no one can be), Lunar Bowls 740 / 2, The Strip 17,460 / 0, Prism 78 / 78 (thin
  seams under the station, far below), Trinity 18,520 / 25. Fixed:
  - blocks off the ground, and every prop's blocks, have undersides: decks, shelves, crates,
    steps, flags (bookshelves in the Bedroom, the Moon's flags, the lifeguard towers)
  - arches were turned inside out (Pool Courtyard's loggias: you saw through their curve)
  - two-sided things (agave leaves, flags, bunting, umbrellas) no longer show slivers of their
    back side
  - thin shells are solid from both sides: the clams and their rims (Coral Lagoon), the agave
    pots (Pool Courtyard), the telescopes and globe stands (Orrery), the lamp shades and the
    tipped paint tin (Painter's Bedroom), the dishes (Lunar Bowls), the buckets' rims
    (Sandcastle), the parasols' tops
  - The Strip: the developers' whitebox had no undersides and no backs - its raised walkways
    were see-through from the lanes below
  - Trinity: the grandstands' back walls above the top row of the crowd showed their backs
    from the arena; the lighting rig's truss tubes are closed
  - Sandcastle and Trinity: thin slivers where the banks meet the round walls are closed
  Nothing was moved or reshaped. The new undersides and insides are only drawn (they aren't
  things you can hit); the banks' closed backs stand against the walls they lean on.
  The check is in source\tools\see-through (its README says how to run it).
* Test 11 ("Test Online Play.bat", press F; or "source\tools\Run test 11.bat"): picks Coral
  Lagoon from Free Skate's map grid, takes pictures of the bunting poles and both lifeguard
  towers (one from below), opens the pause menu (its buttons, the map's name above them),
  presses Change Map and checks it comes to the map grid with no question, picks Pool
  Courtyard there and takes pictures of the arches and an agave pot, checks the name on the
  pause menu again, then leaves with Exit (back to the grid) and B (the main menu).
  Test 10 now expects Change Map in Free Skate's pause menu, and leaves Free Skate through
  the map grid. "Run test 10.bat" and "Run test 11.bat" are in source\tools.
* "Test Online Play.bat": test 8's description says what it tests now (SMAA, Render Scale
  and the anti-aliasing mixes; it still described MSAA).
* Online: 1.9.25 plays with 1.9.25.


NEW IN 1.9.24
-------------
* MSAA IS GONE - SMAA AND RENDER SCALE INSTEAD. In this game MSAA could only work by
  switching the cameras to forward rendering without HDR, which lit and shaded the maps
  differently from the game's own picture (one spot on Plaza 12% brighter, Beach 6% darker,
  the main menu 1.5% brighter). Both new options leave the game drawing exactly as made -
  its deferred rendering, HDR, lights, fog, ambient occlusion, colour grading - and only
  smooth edges. On the Video tab, below FXAA:
    SMAA Anti-Aliasing   Off (default), Low, Medium, High, Ultra. Edge smoothing on the
                         finished picture (after the game's post-processing). Sharper than
                         FXAA, steadier than TAA.
    Render Scale         100% (default) to 200%, in steps of 10. The world is drawn bigger
                         and shrunk to fit the screen (supersampling): smoother edges and
                         finer detail with the same look. It costs graphics card power -
                         200% draws four times the pixels. The menus and HUD stay sharp at
                         the screen's size. Goes with any anti-aliasing.
  - TAA, FXAA and SMAA now go together - any two, or all three (they used to take turns).
    The game's own post-processing runs TAA or FXAA, never both, so with both on it runs
    TAA and the mod runs the game's own FXAA (the level chosen) on its finished picture,
    the way the game does with FXAA alone; SMAA comes last. The ini keeps FXAA's level as
    FXAA= (0 off, 1-5 Very Low - Very High).
  - The game ships no SMAA, so it runs in a small plugin of the mod's own
    (Decksplash_Data\Plugins\dsr_smaa.dll) on Direct3D 11, made from the SMAA reference
    (Jimenez et al., MIT licence). It needs Windows' shader compiler (d3dcompiler_47.dll,
    part of Windows 10 and 11); the first time a quality is used it takes a moment to
    prepare, and the picture is shown without SMAA until then. If the plugin can't run, the
    row says "(unavailable)" and the game's log says why.
  - Settings from 1.9.23 or older with MSAA on get SMAA High once. The ini lines are
    SMAA= (0 off, 1-4 Low-Ultra) and RenderScale= (100-200).
  - The MSAA patches to the game's ambient occlusion and post-processing (1.9.20 - 1.9.23)
    are gone: those run as the game made them again.
  - Test 8 now checks SMAA and render scale in the main menu (held still) and in a match
    (paused): each must keep the game's picture - brightness within 0.5% (SMAA) or 1%
    (render scale), the same colours and everything in the same place - while smoothing
    edges; render scale is also tried on a camera drawing only half the screen (as in split
    screen), and checked to give the game's own code the screen's size between frames.
    "source\tools\Run test 8.bat" runs test 8 alone ("Run test 7.bat" next to it runs the
    Options test). On an RX 9070 XT (960x540 test window): SMAA within 0.3% of the game's
    brightness and render scale within 0.5% (menu and match), the pictures alike 0.99 - 1.00
    of 1 (the paused match by itself: 0.99); SMAA took a fifth of the jagged edge detail
    away in the match (FXAA and TAA a quarter); the shaders were ready in under 0.1 s.
    Test 8 also tries TAA + FXAA High, TAA + SMAA High, FXAA High + SMAA High and all
    three: each kept the picture of the anti-aliasing under it (brightness within 0.4%,
    alike 0.997 - 1.000) and smoothed edges more (menu: TAA's fine detail 618 -> 400 with
    FXAA, 376 with all three), and the mod's FXAA ran only with TAA and FXAA both on. It
    now waits for a match's opening fade before its first picture. Test 7 checks that the
    three rows switch independently and that APPLY saves all three together.
* CONTROLLERS: the log (Decksplash_Data\output_log.txt) now says when a PlayStation or
  Switch pad read straight from Windows is found but hasn't joined after 5 seconds, and
  why: nothing has come from it yet, what it sends can't be read (with the report's id),
  or its sticks haven't been seen in the middle. Before, such a pad wasn't mentioned.
* Online: 1.9.24 plays with 1.9.24.


NEW IN 1.9.23
-------------
* CONTROLLERS READ STRAIGHT FROM WINDOWS - for a DualSense or DualShock 4 that stopped
  working. On Bluetooth these pads stop sending what DirectInput (and so the game) can read
  once Steam, DS4Windows, a web browser or another game has switched them to their extended
  mode - the game then sees a controller that never moves, until the pad is turned off.
  PlayStation controllers (DualShock 4, DualSense, DualSense Edge) and Switch Pro
  controllers are now also read straight from Windows, over USB or Bluetooth, in either
  mode (tried with a real DualSense over USB and Bluetooth; the other pads not yet - see
  NOT TESTED IN THE GAME below):
  - Switch Pro controllers are supported: over USB the reader sends them the handshake a
    Switch gives them (they send nothing until then), and on Bluetooth they have their own
    buttons (B A Y X by position, - is Back, + is Start). The game didn't know them at all.
  - One pad is never two players: its DirectInput copy is taken out of the game.
  - Pads that Steam Input, DS4Windows, DualSenseX or BetterJoy turn into a virtual Xbox
    controller are left to them. A pad another program holds to itself is left to the
    game's own controller support, as before. Xbox controllers are unchanged (XInput).
  - Off switch: ReadControllersDirectly=false in DeckSplashRevival.ini.
  - The log (Decksplash_Data\output_log.txt) now lists the controllers Windows reports
    and how the game reads each one, whenever that changes.
* Test 10 ("Test Online Play.bat", press 0) now starts with the controllers read straight
  from Windows: it lists the PlayStation / Switch pads plugged in, then makes a stand-in
  DualSense and a stand-in USB Switch Pro (Windows named pipes the reader opens like a
  controller), presses their buttons and sticks, checks the Switch handshake, and unplugs
  them.
* Online: 1.9.23 plays with 1.9.23.


NEW IN 1.9.22
-------------
* THE DEVELOPERS' UNFINISHED MAPS, FINISHED. The game has three maps it never finished:
  their loading pictures say "UNDER CONSTRUCTION". The Strip was in the game's map list as
  a bare grey test level floating in the sky; Prism and Trinity were only those pictures.
  All three are now real maps, in match rotation, Match Settings > Maps (they count as new
  maps), Play Offline and Free Skate, each with its own loading picture and minimap:
  - THE STRIP: the developers' own layout, kept as they built it - two long lanes that dip
    and climb, raised walkways down the middle, a raised centre with a quarter-pipe at
    each side, wall rides under glass, grinds along the walls and walkways, rails high up
    on the glass ("sky grinds"), U-bend grinds at both ends, round end bowls with glass
    roofs (the team bases), their boosts, spawns, paint area and out-of-bounds. Finished
    as a neon grid world: dark glossy panels with glowing grid lines, circuit-traced
    walkways, neon bands along the walls, glowing grinds, orange and blue glowing team
    bowls, a grid plain to the horizon under a night sky, a ring of data towers, light
    pylons along the lanes, light trails racing across the plain and halo rings over the
    end bowls. The cross beams the developers had switched off now hold up the sky grinds,
    and walls go down to the ground where the test level stopped in mid-air. 6% shorter
    than the test level so all of it counts for painting (the game's paint grid is 128 m;
    the test level was 135 m long).
  - PRISM: built from its picture - a raised triangle, now a space station deck adrift in
    a nebula. The team bases are its two back corners (a round pad with a grind round its
    edge - the picture's red circles); dark wall-ride panels along the back with a rail in
    front; holographic team billboards behind pillars along the two long sides; a round
    bowl deck with glowing amber energy walls in the far corner; a three-sided pyramid in
    the middle (the landing zone is on top) with a crystal prism floating over it in
    rainbow rings; kickers, humps, ledges and rails between. Under the deck: a hull with
    glowing thrusters, docking trusses with beacons, and a ringed gas giant in the sky.
  - TRINITY: built from its picture - a round arena with three raised bowl platforms, each
    with a tall coloured wall round its outer side and a ramp down to the floor: orange
    (team 1's base), blue (team 2's) and green at the back; a mound in the middle with a
    drum on top (grind round it, landing zone above it), grind rings round the middle, and
    wall-ride panels between the platforms. Set up as a paint-sport game show on the beach:
    a glossy stage floor with a splat-burst graphic, LED decks, three grandstands full of
    fans, scoreboards on truss towers, a lighting ring with spotlights and banners.
  Like the other new maps they work offline and online (bots too) with painting, the
  minimap, spawns, out-of-bounds and the mid-match landing zone.
  Match Settings > Maps: Classic Maps Only is now the game's four finished arenas (the
  grey Strip used to count as one); a saved choice that names The Strip still works.
* ALL TEN NEW MAPS REBUILT TO LOOK MUCH BETTER. Every map has its own materials now (none
  of the game's textures on the floors, ramps, decks and walls): proper surface detail,
  bumps and shine, and new set dressing that fits its theme. Nothing about how they play
  changed (same layout, spawns, boosts and grinds).
  - CORAL LAGOON: a pool-floor glass mosaic, bleached teak boardwalk, reef limestone walls,
    seafoam terrazzo ramps, fish-scale and blue swirl team mosaics. Staghorn, brain and fan
    corals and tube sponges in the planters, giant clams and starfish, a lifeguard tower
    behind each base, bunting across the bases, umbrellas, loungers, surfboards and tiki
    torches round the boardwalk.
  - SANDCASTLE: packed and wet sand, moulded sand bricks, a pebble mosaic courtyard, a
    shell-studded tower top, a driftwood boardwalk and beach-towel team bases. Water in the
    moat, four big corner keeps with drip-sand roofs and flags, a crenellated gatehouse
    behind each base, buckets, spades, a beach ball, scallops, crabs, driftwood and
    windbreaks.
  - POOL COURTYARD: a Mediterranean villa - travertine paving, terracotta tiles, white
    stucco, polished plaster ramps, an aqua mosaic pool with lane lines, green zellige
    bands, patterned cement-tile team bases, marble manual pads and steel rails. An arcaded
    loggia and a bougainvillea pergola at each base, rows of cypress trees, potted agaves,
    pool ladders, parasols and loungers.
  - ORRERY: an antique brass orrery - a navy enamel star chart floor with gold
    constellations, walnut parquet with brass inlay, engine-turned brass, a hammered gold
    sun bowl with a sunburst floor, cloisonne enamel team balconies. A glowing sun hangs
    over the bowl in an armillary cage; armillary spheres, telescopes, globes and brass
    lamps round the rim.
  - GEARWORKS: inside the clock - riveted tread plate, heat-blued steel transitions,
    riveted brass, cast-iron gear grating, copper and cobalt team decks, and a white
    enamel clock dial with Roman numerals at the bottom of the pit. Gear trains behind the
    bases and under the corners, copper steam pipes, a pendulum over the dial and hoist
    chains.
  - PAINTER'S BEDROOM: a cotton drop cloth covered in real paint splatter, honey oak
    floorboards, botanical wallpaper, a patchwork quilt, mahogany furniture, cloth-bound
    books, glossy wet paint, gilt frames and a kilim rug.
  - LUNAR BOWLS: powdery regolith with tiny craters, boot prints and rover tracks, rocky
    crater rims, basalt boulders, white spacecraft panels, anti-slip ramps, crinkled gold
    foil, solar cells, a Milky Way sky, a new Earth, and a supply dump of cargo crates and
    foil-wrapped tanks by each habitat.
  The textures are installed in Decksplash_Data\DSR\maps (about 54 MB); the uninstaller
  removes that folder.
* NEW LOADING PICTURES for all ten new maps: action shots like the game's own - a board
  mid-trick close to the camera, paint splashing and trails, speed lines, depth of field.
  Made with the game's own boards and paint splat sprites. Free Skate's map grid shows them
  too.
* Free Skate's map grid is five across now, so all 13 maps fit on one page (LB / RB turn
  the page if there are ever more than 15). Fixed: the old green background no longer
  shows beside the grid, the tiles' corners now match the rounded selection outline, and
  the Random tile shows its "?".
* Fixed: with MSAA (anti-aliasing) and Ambient Occlusion both on, the screen went black
  (1.9.20's fix for the white-texture problem). The occlusion is now multiplied onto the
  picture by the game's own shader pass, which works with MSAA.
* Online: 1.9.22 plays with 1.9.22.


NEW IN 1.9.21
-------------
* FREE SKATE: PICK A MAP BY ITS PICTURE. Play > Free Skate now shows "SELECT A MAP": a tile
  for every map with its picture and name (the game's maps with their arena pictures, the
  new maps with theirs), a Random tile on the left, and the picked map's name and
  description at the bottom. Made from the game's own parts: the Customise Deck screen's
  blue panel and rounded boxes, its orange for the picked tile, the menu's brush font.
  D-pad / stick / arrow keys move around it, A / Enter / a click starts Free Skate there,
  B / Esc goes back; LB / RB turn the page if there are ever more maps than fit (12).
* TURN THE BOARD IN CUSTOMISE DECK, on the main menu and in the pause menu (online,
  offline, split-screen, Free Skate): drag it with the mouse (left button anywhere outside
  the list, or the right button anywhere), or push a controller's right stick. Switching
  tab (Decks / Trucks / Wheels) shows the board the game's way for that tab again.
* FIXED: in a match's pause menu, "Customise Deck" lost its name after you'd used it once
  (only its highlighted look was left, so it seemed to disappear). The pause menu was
  switched off under Customise Deck while the button was still pressed, which froze its
  text off for good. It is now faded out instead, as the game does for Options.
* FIXED: with Customise Deck open in a match, its 3D board also showed up huge in the
  level behind it. The menus' 3D boards (Customise Deck, the pre-match and results
  screens, loot boxes) are drawn by a camera of their own; the match and Free Skate cameras
  drew them too. Now no camera that draws the level draws them (no level uses their layer).
* Online: 1.9.21 plays with 1.9.21.


NEW IN 1.9.20
-------------
* CUSTOMISE DECK FROM THE PAUSE MENU, in any match: online, offline against bots,
  split-screen and Free Skate. Pause, pick Customise Deck (it sits above Options), and the
  game's own Customise Deck screen opens over the match. Its background is half
  see-through, so you can watch the match carry on behind it (online, it doesn't stop).
  Decks, Trucks and Wheels tabs as on the main menu: click or press A to equip, LB / RB for
  the tabs, Back / Esc / B to go back to the pause menu.
  - What you equip goes on your skater straight away, and everyone else in the match sees
    it on your skater too (players who join later as well). It is saved, so the main menu
    and your next matches use it.
  - The main menu's Customise Deck looks exactly as before: its background stays solid.
  - In split-screen it changes Player 1's board (the other players' boards are picked by
    the match).
  - While the screen is open, the pause button doesn't close the pause menu under it.
* MSAA FIXED: with MSAA on and Ambient Occlusion on, the main menu and the maps came out
  white (only the shading and the paint showed). The game's ambient occlusion copies the
  picture before multiplying its shading in, and with MSAA that copy came back white. Now,
  with MSAA on, the shading is multiplied into the finished picture instead, so MSAA and
  Ambient Occlusion work together. With MSAA off nothing changes.
* YOUR NAME. With no name typed in, the game used your Windows account name, so everyone
  saw the name you log in to Windows with. Now you get a made-up skater name instead (like
  "GnarlyKickflip42"). It is saved, so it stays the same until you change it in Match
  Settings > Name. If your name was your Windows account name because you never chose one,
  it is replaced by a made-up one once; a name you type in (any name) is always kept.
* Online: 1.9.20 plays with 1.9.20.


NEW IN 1.9.19
-------------
* UPDATE NOW, fixed. On some PCs the update check never reached GitHub, so the button never
  showed. The most likely reason: antivirus programs that scan HTTPS (and company proxies)
  put their own certificate in Windows, and the mod's network library only trusted its own
  built-in list, so it refused the connection. It now also trusts the certificates Windows
  trusts. The world match list had the same problem and gets the same fix.
  The check is also sturdier:
  - It reads GitHub's list of releases and takes the newest version that has a
    "Decksplash-Revived...zip" (drafts, pre-releases and releases without that zip are
    skipped), not only the release marked Latest. Only a file whose name starts with
    Decksplash is ever downloaded as the mod (with several, the highest version number in
    the name). So when publishing, name the mod's zip Decksplash-Revived-x.y.z.zip.
  - If GitHub's API can't be used (it allows 60 questions an hour per internet address,
    which shared connections can use up), it goes to the latest release's page instead and
    takes the file there that starts with Decksplash-Revived.
  - If GitHub can't be reached at all (no internet yet when the game starts), it tries
    again after 1, 5 and 15 minutes.
  - Options > Audio > Included Music downloads addedmusic.zip from the newest release that
    has it.
  If you're on 1.9.17 or 1.9.18 and UPDATE NOW never showed, install 1.9.19 by hand once
  (run its installer); from then on the button works.
* PAUSE ON EVERY CONTROLLER. The game only knew the Xbox 360's Start button. On Xbox One /
  Series controllers that button is called Menu, and on PlayStation controllers (DualShock 4,
  DualSense) Options - so pressing it in a match or in Free Skate did nothing. Now Menu and
  Options pause too (and close the pause menu), and the Xbox One's View button works as Back
  like the 360's Back and PlayStation's Share already did. All 134 controller types the game
  knows were checked.
* Options > Audio: "Play My Music (N songs)" now updates while Options is open - at once
  when Included Music has installed the songs, and within about 10 seconds when you put MP3s
  in (or take them out of) the Music folder.
* The "Decksplash Revived - GitHub" box on the main menu no longer jumps when the mouse is
  near its edge (its highlight moved it, which moved it away from the mouse, which moved it
  back). It stays put and still lights up. The same for UPDATE NOW below it.
* "Test Online Play.bat" test 9 also asks the release pages (as when the API says no) and
  checks they give the same answer; test 10 pauses with each controller's pause button.


NEW IN 1.9.18
-------------
* PROFILE PICTURES FOR EVERYONE. The picture you pick (Match Settings > Profile Picture)
  now goes to the other players in your match, as a small 128x128 picture sent along with
  your name and board. Everyone's picture is shown, in a frame of their team's colour:
  - on the pre-match (VS) screen, before the level and name;
  - on the results screens (victory, defeat and stats), beside the name;
  - beside the name over each skater during the match.
  Offline your own picture shows the same way, and in split-screen the other players see it
  over your skater. Players without a picture (bots, split-screen players 2-4, players on
  an older version) show just their name, as before. A new picture chosen while you wait in
  a lobby reaches the others at once. Another player's picture is only opened if it is a
  PNG or JPG of at most 256x256 and 32 KB; anything else is ignored.
* NAMES OVER EVERY SKATER. The game hid the name and team marker over every skater run by
  your own PC. Offline that was every skater, so no names showed over bots or split-screen
  players; online, the host didn't see the bots' names. Now every other skater has its name
  and marker over it, online and offline. In split-screen each player sees the others'
  names on their part of the screen, never their own.
* Names and boards: every player's name, level and board (deck, trucks, wheels) already
  travel with them to everyone; the tests now check it (below).
* "Test Online Play.bat": in test 1 both copies now check they see each other's name, board
  and profile picture - in the lobby, on the pre-match screen, on the skaters and on the
  name tags (each copy has its own test picture, so it can tell them apart) - and that the
  bots' names show; it saves pictures of the pre-match screen and the name tags. Test 10
  checks the name tags over the other players on each player's part of the screen, with
  Player 1's picture.
* Online: 1.9.18 plays with 1.9.18.


NEW IN 1.9.17
-------------
* SPLIT-SCREEN: Play > Play Offline > Split-Screen (2-4 Players). 2 to 4 players on this PC
  play a match together against bots, each on their own part of the screen.
  - Joining: each player presses A / Cross on their controller (Enter on the keyboard) to
    take the next place. The first to join is Player 1. Left / Right on your controller
    (the arrow keys on the keyboard) switches your team, yellow or blue. Y / Triangle
    (Backspace) leaves. Select a player's row and press A / Enter to type their name.
    Start Match when everyone is in (2 or more). Bots fill the other places; the match is
    made big enough for the team with the most players.
  - Names and teams are kept per player number (Player 1, Player 2 ...) until you change
    them (DeckSplashRevival.ini, [SplitScreen]). Player 1's name starts as your own name.
  - The screen: 2 players top and bottom; 3 or 4 players in quarters (with 3, the fourth
    quarter shows the arena from above). Each player has their own camera and their own
    HUD (score, shockwave meter, minimap, markers over the other players), sized to their
    part of the screen. Each part keeps a full screen's sideways view (so 2-player views
    are wide and short). Sounds come from wherever the nearest player is.
  - Controls: each player's controller only works their own skater. The keyboard and mouse
    belong to whoever joined with them, or to Player 1 as well if nobody did. Remapped
    controls (Options > Controls) apply to everyone.
  - Any player's Start opens the pause menu; nobody skates while it's open (the match clock
    keeps running, as it always has in this game). Your names, teams and the results
    screen show the players' names; only Player 1 earns XP and loot boxes.
  - Split-screen is offline only.
* MUSIC as its own download. The songs are no longer inside the mod's zip: each GitHub
  release has the mod (Decksplash-Revived-1.9.x.zip) and the songs (addedmusic.zip).
  - Options > Audio > Included Music (under Shuffle Songs): DOWNLOAD fetches addedmusic.zip
    from the latest release and puts the songs in your Music folder. It says INSTALLED
    (greyed out) when all the included songs are there, also right after the download.
  - UPDATE NOW: the new version lists its songs; if you have them all (or deleted some on
    purpose), only the mod is downloaded. Otherwise addedmusic.zip is downloaded too and the
    missing songs are added ("Downloading music - 42%" on the button).
  - Installing by hand: unzip addedmusic.zip into the Music folder in your game folder (or
    use the Included Music button).
  Songs already in the Music folder are never replaced, and your own songs are left alone.
* "Test Online Play.bat" has a 10th test (press 0): split-screen with virtual controllers
  for 2, 3 and 4 players - joining, teams, names, each player's part of the screen, camera
  and HUD, each controller driving only its own skater, the pause menu - with pictures.
  Test 9 now also covers the separate music download and the Included Music button, and
  test 7 checks the Included Music row.
* Online: 1.9.17 plays with 1.9.17.


NEW IN 1.9.16
-------------
* UPDATE NOW. A few seconds after the game starts it asks GitHub for the latest release of
  Decksplash Revived (github.com/KowabungaOfficial/Decksplash-Revived/releases). Only when
  that is newer than yours does a button appear on the main menu, under the GitHub link:
    UPDATE NOW - Decksplash Revived 1.9.x
  Updating is never required: ignore the button and play as usual; it simply stays there at
  every start until you update. Pressing it:
    1. downloads the release's zip into "Decksplash Revived Update" in the game folder and
       unpacks it (the button shows the progress: "Downloading 1.9.x - 42%");
    2. the button then says INSTALL 1.9.x AND RESTART. Pressing that closes the game, runs
       the new version's own installer in a small window (the same installer you run by
       hand, without the "press a key" stops) and starts the game again. Your settings file,
       your Music folder and the backup of the original game files are kept, as with any
       update. If anything goes wrong the window stays open and says how to finish by hand.
  If the download fails the button says UPDATE FAILED - PRESS TO TRY AGAIN. The download
  folder is removed again at the next start. Only zips from this project's GitHub
  releases are downloaded, over HTTPS with the certificate checked.
  No internet, or don't want the check? DeckSplashRevival.ini: CheckForUpdates=false.
  (GitHub is asked once per start; nothing about you is sent beyond a normal web request.)
* MUSIC: the Music folder now comes with 13 songs by Melodic In Fusion
  (https://melodinfusion.bandcamp.com), licensed under Creative Commons Attribution 4.0
  (CC BY 4.0, https://creativecommons.org/licenses/by/4.0/). They are credited at the end
  of Options > Credits and in Music\Music credits.txt. The recordings are unchanged; only
  the file names were set to "Melodic In Fusion - Song.mp3" so the game shows the artist
  and song. The installer adds each of them once and never touches your own songs:
  don't want one? Delete it from the Music folder and later updates won't add it again
  (the installer keeps its list in Music\Songs added by Decksplash Revived.txt).
* "Test Online Play.bat" has a 9th test (needs internet): asks GitHub for the latest
  release and checks the button only shows when there is an update; then pretends a newer
  version is out, presses UPDATE NOW, downloads and unpacks the real latest release, and
  runs INSTALL AND RESTART's script on a stand-in game folder inside the test folder
  (your game is not changed) - checking that it waits for the game to close, installs
  everything (the mod, the network library, the songs) and then starts the game.
  Test 7 also checks the music credits on the Credits tab.
* FIXED (P2P): the host's match server could fail to recognise a player who came in
  through a P2P connection, and treat them like a second copy of the game on the host's
  own PC. Then a player who had been voted out could get back in over P2P, and the log
  didn't say "over P2P". The network library told the game who was behind each P2P
  connection through a message the game picks up a moment later - sometimes after the
  player's first message had already arrived. Now the match server asks the library at
  that moment, and the library records the player before passing on any of their data.
  It depended on timing: the P2P test on the build machine hit it in 7 of 10 runs with
  one build of the library (never with 1.9.15's); with the fix it passed every run.
* The installer can be run as  "Install Decksplash Revived.bat" /quiet "<game folder>"
  (what UPDATE NOW uses); run by hand it works exactly as before.
* Online: 1.9.16 plays with 1.9.16.


NEW IN 1.9.15
-------------
* SKIP TITLE SCREEN (Options > General) now also skips the Bossa Studios logo - from the
  NEXT start. The logo is Unity's start-up splash screen: Unity draws it from the game's
  start-up file (Decksplash_Data\globalgamemanagers) before any of the game's or the mod's
  code runs, and this Unity has no way for code to stop it once it is showing. So the
  setting switches that one value in the file:
  - straight away if the game lets go of the file while it runs;
  - otherwise as the game closes: a hidden command waits for the game to exit and puts the
    changed copy in place (it tries for about a minute).
  Turning Skip Title Screen off (or DEFAULTS on the General tab) brings the logo back the
  same way. Only the two versions of the file this mod installs are ever changed; the
  installer keeps the logo-skipped one, and uninstalling puts the game's original back.
* Test 7 also reports whether the logo will show at the next start and whether the running
  game lets the file be changed (it changes nothing).
* Online: 1.9.15 plays with 1.9.15.


NEW IN 1.9.14
-------------
* ANTI-ALIASING on the Video tab is now four rows:
    TAA Anti-Aliasing    on / off. ON by default again: that is how the game looked (its
                         effect profiles use TAA), even though its saved default was FXAA.
                         Settings from 1.9.13 or older still at that saved default (FXAA Low)
                         switch to TAA once; any other choice is kept.
    TAA Sharpness        0 to 3 (0.3 = the game's). TAA softens the picture a little; this
                         sharpens it back. Greyed out while TAA is off.
    FXAA Anti-Aliasing   Off (default), Very Low ... Very High.
    MSAA Anti-Aliasing   Off (default), 2x, 4x, 8x. (1.9.24: gone - SMAA and Render Scale.)
  TAA and FXAA are one setting inside the game (its post-processing does one or the other),
  so switching TAA on sets FXAA to Off, and picking an FXAA level switches TAA off. MSAA
  goes with either. DEFAULTS on the Video tab: TAA on, sharpness 0.3, FXAA and MSAA off.
* MSAA - what it takes in this game: Unity 5.5 can only multisample in forward rendering
  and without HDR, and Decksplash draws in deferred rendering (its menu camera also in
  HDR). So with MSAA on, every camera switches to forward rendering without HDR, and the
  per-pixel light limit goes up to 40 so the maps' point lights (18 to 34 on the bigger
  maps) still light everything. Turning MSAA off puts every camera back as the game made it.
  It costs frame rate (more so at 8x and on the maps with many lights), and the main menu
  loses HDR while it is on. Test 8 measures all of this on your PC (below).
* FIELD OF VIEW goes up to 120 (was 95). 60 is still the game's own; the game's widening at
  speed still adds on top.
* All of these, and the other Video switches, apply to every camera in the game - main
  menu, Customise Deck, matches, Free Skate and challenges - and are saved.
* "Test Online Play.bat" has an 8th test (no network, one window, about 3 minutes):
  - in the main menu it draws a white triangle on black with a test camera set up like the
    game's, at MSAA off / 2x / 4x / 8x, and counts the grey steps on its edges (n samples
    give up to n-1 steps; none without MSAA), also through the post-processing and in the
    game's own deferred rendering;
  - then in an offline match on Plaza, paused, it takes the same picture with no
    anti-aliasing, FXAA High, TAA at sharpness 0 / 0.3 / 3, forward rendering alone, MSAA
    2x / 4x / 8x and MSAA 8x + TAA, and checks that each one smooths the picture (less fine
    jagged detail), that sharpness sharpens, and that forward rendering lights the map like
    deferred; with the frame rate of each and a picture of each. (1.9.20: Ambient Occlusion
    is on in every picture, and MSAA 8x must look like forward rendering without it.)
  Test 7 now also tries the anti-aliasing rows (TAA / FXAA taking turns, APPLY, putting
  them back) and the Field of View going to 120.
* Online: 1.9.14 plays with 1.9.14.


NEW IN 1.9.13
-------------
* POST-PROCESSING: every camera, effect profile and scene in the game was checked for the
  effects it draws over the picture. The game uses five, and Options > Video now has a
  switch for each:
    Anti Aliasing        (the game's own: Off, FXAA Very Low to Very High, or TAA)
    Ambient Occlusion    (the game's own: shading where surfaces meet)
    Bloom                (the game's own: glow around bright things)
    Color Grading        NEW - the game's colour look: film-style tone mapping, warmer white
                         balance and a little extra saturation. Off = plain colours.
    Vignette             darker screen edges (and the darker edges painted on the match
                         screen)
  Not used by the game (so no switch): Depth of Field, Motion Blur, Chromatic Aberration,
  Film Grain, Eye Adaptation, Screen Space Reflections. The board outline is the game's own
  "Show Personal Board Outline" in Options > General.
* FIXED: two switches did nothing and are gone. "Depth of Field" and "Chromatic
  Aberration" (added in 1.1) switched effects the game never shows: its depth of field
  cameras are never turned on, and chromatic aberration is off everywhere.
* FIXED: the game applied its own Anti Aliasing, Ambient Occlusion and Bloom settings only
  when one of them was changed on the Video tab, and only to the first camera it found.
  After a restart matches used the effect profiles' own values (TAA, Ambient Occlusion on,
  Bloom on) whatever Options said. Now every camera uses what Options says, from the start
  of the game and on every map. The game's defaults are FXAA (Low), Ambient Occlusion on
  and Bloom OFF, so if you never changed them the picture can look a little different:
  tick Bloom and pick TAA in Options > Video for the look you had before. (1.9.14: TAA is
  the default again.)
* OPTIONS TABS are now GENERAL, VIDEO, AUDIO, CONTROLS, CREDITS, HELP, and Options opens on
  GENERAL. LB / RB go through them in that order. The window is 120 wider (799 instead of
  679) so the sixth tab fits; everything in it stays centred, and the Controls list stays
  under its column headings.
* HELP moved from the main menu into Options as the last tab: the game's 15 "Tricks & Tips"
  pages with their pictures. Left / right (stick, d-pad or arrow keys) or the PREVIOUS /
  NEXT buttons turn the pages. The main menu is now Play, Match Settings, Customise Deck,
  Open Loot Boxes, Options, Exit.
* DeckSplashRevival.ini: ColorGrading= is new; DepthOfField= and ChromaticAberration= are
  no longer used (lines left in an old file are ignored).
* "Test Online Play.bat" has a 7th test (no network, one window, about a minute): it opens
  Options, goes through all six tabs with RB checking the order and that everything on each
  tab is inside the window with no rows overlapping, turns the Help pages and checks every
  page's text fits, switches Color Grading and Vignette off and on against the menu camera,
  and saves a picture of each tab in the "Online Self-Test" folder.
* Online: 1.9.13 plays with 1.9.13.


NEW IN 1.9.12
-------------
"Test Online Play.bat" tests 1 to 6 all pass in the game with 1.9.11.
* FIXED: the game started as a window, went black or garbled for a moment, then switched
  to fullscreen (it used to start in a window). Most likely two things did this (it
  could not be watched happening here):
  - The self-test's small windows changed the window the game opens with next time
    (Unity keeps the last window size and fullscreen on/off with the game's saved
    settings). So the game opened as a small window and then switched to fullscreen
    when its own settings loaded - and exclusive fullscreen switches the monitor itself,
    which is the black / garbled moment.
  - With Window Mode not set yet, the mod copied the game's old Fullscreen tick box,
    which can be left on from long ago, and picked exclusive Fullscreen.
  Now:
  - The game starts in a window. A new settings file means Windowed, and settings from
    1.9.11 or older that say Fullscreen become Windowed once. To play fullscreen, pick
    Fullscreen or Borderless Window in Options > Video > Window Mode and press APPLY;
    that choice is kept from then on.
  - The window the game opens with is kept the same as your Window Mode and Resolution
    (when you press APPLY and when the game closes), so the game opens the way it stays.
    If the window already opened that way, the game doesn't touch the screen at start-up.
  - The installer sets that start-up window to "not fullscreen" when it updates settings
    from 1.9.11 or older (or there are none yet), so the first start is a window too.
  - "Test Online Play.bat" saves the game's settings before the test and puts them back
    afterwards (and its copies leave the start-up window as your settings want it), so
    testing no longer changes how the game starts.
* DeckSplashRevival.ini has a new line near the top, SettingsVersion= (the game writes it;
  it is how 1.9.12 knows the one-time Window Mode change has been done).
* Online: 1.9.12 plays with 1.9.12.


NEW IN 1.9.11
-------------
"Test Online Play.bat" tests 1 to 4 pass. Test 5 (P2P) found no match: neither copy could
reach the public IPFS network the world list used ("0 peers"; the log doesn't say why,
but that network uses ports many networks block, and its public relays aren't made to
carry a game). P2P is rebuilt on two things that only need ordinary web traffic:
* THE WORLD MATCH LIST AND INVITE CODES: public Nostr relays (several at once, run by
  different people) over secure WebSockets on port 443, like any web site. A host's
  match is listed for as long as it hosts and drops off within a few minutes if its game
  vanishes. Invite codes are looked up the same way (only a hash of the code is public).
* CONNECTIONS BETWEEN PLAYERS: iroh (github.com/n0-computer/iroh). Players connect
  straight through both routers when they can (hole punching, UPnP / NAT-PMP / PCP);
  when they can't (carrier-grade NAT, strict firewalls, UDP blocked), the connection goes
  through a relay over HTTPS port 443, and switches to direct by itself if that starts
  to work. Host migration's standby servers are reached the same way.
* No servers of our own: the relays are free public ones; your own can be set in
  DeckSplashRevival.ini (P2PMatchListRelays=, P2PRelays=; P2PBootstrap= is gone).
* "Test Online Play.bat" has a 6th test: like test 5, but direct connections are switched
  off in both copies, so the match must be found and joined through the internet relay.
* FIXED: in the lobby, the game's old Steam party buttons INVITE and LEAVE showed through
  the lobby's text (they did nothing: there are no Steam parties). They are hidden now.
  The lobby's note is shorter, and if a long one would reach the player cards at the top
  of the screen, its text gets smaller instead. The self-test checks both.
* Online: 1.9.11 plays with 1.9.11 (older versions can't see 1.9.11's P2P matches).


NEW IN 1.9.10
-------------
"Test Online Play.bat" tests 1 to 3 pass. Test 4 (the host's network cable "pulled") got
through every step on all three copies; the errors it logged after the host change point
to two real problems, now fixed:
* FIXED: a bot that was grinding a rail at the moment of the host change made errors on
  the new host every frame of that grind (NullReferenceException in the grind physics,
  ArgumentNullException in the trick names). On that player's game the bot had only been
  shown grinding; the rail itself was on the old host. The new host now ends such a grind
  when it takes the bots over (the bot just drops off the rail where it is).
* FIXED: a player who got back to the new host a moment later than the new host's own game
  missed anything the new host made in between (in the test: a bot's shockwave), and
  then got a "could not find" error when it was removed. A returning player now gets
  everything the new host has kept for the match since the change, and only that (what
  they already had isn't sent again, so no doubled skaters).
* Online: 1.9.10 plays with 1.9.10.


NEW IN 1.9.9
------------
"Test Online Play.bat" test 3 with 1.9.8: every step worked on all three copies (the
match clock stayed steady, the new host's bots ran with no errors). The two failures
came from 1.9.8's new "no errors after the host change" check:
* FIXED: the player who was voted out got one NullReferenceException as the match
  closed: the name tags over other skaters' heads kept skaters that no longer existed.
  Name tags of skaters that are gone are now removed before the game updates them.
* The new host's failure was the game's own "[Photon] Disconnected" message, which the
  game logs as an error every time it disconnects, also when leaving normally. The
  self-test no longer counts it.
* Online: 1.9.9 plays with 1.9.9.


NEW IN 1.9.8
------------
"Test Online Play.bat" test 3 (the host leaves) now gets through every step on the host
and the new host; the third copy only failed its match clock check. That and one problem
found in the new host's log are fixed:
* FIXED: right after a host change, the match clock read 0 for a moment on the other
  players (the test saw it jump by 56 s when it came back). The mod asked Photon for the
  new host's clock, and Photon reads 0 until the answer arrives; anything timed by the
  match clock in that moment (remote skaters' smoothing, timers) saw 0. The clock each
  player keeps across the move is now simply kept: the new host sends its clock with the
  rejoin answer, and a player's clock is only corrected (in one step) if the two really
  differ (by more than 0.75 s).
* FIXED: after taking over the bots, the new host's log filled with errors (2,600 in the
  test) every time a bot landed a trick, and bots that fell out of the map couldn't be put
  back. Those bots had been set up as another player's skaters, without a camera, and the
  bot code kept the empty one. They now get the stand-in camera, and a skater with no
  camera at all is skipped instead of throwing an error.
* The self-test is stricter: the match clock must carry straight on across the host
  change (it used to start counting again after it), and any error logged after the host
  change fails the test, naming the first one.
* Online: 1.9.8 plays with 1.9.8.


NEW IN 1.9.7
------------
"Test Online Play.bat" tests 1 (basic) and 2 (host migration after the host's game
crashes) now pass in the real game. Test 3 (the host LEAVES the match on purpose) found
two timing problems that only show when the match moves at once, which it does when the
host says it's leaving:
* FIXED: the player taking over as host couldn't get into its own new match server: its
  game sent skater positions a moment before signing in, the server answered "Authenticate
  first", and that was counted as a failed reconnect (four times, then it gave up). Game
  traffic that arrives before signing in is now dropped quietly, and only the sign-in and
  joining the room decide whether reconnecting worked.
* FIXED: the other players gave up with "Lost the connection to the host" within a fraction
  of a second: they asked the next host where the match was before that player had
  noticed the host was gone, got "still with the old host", and took that to mean only
  their own connection had dropped. Once the host has said it's leaving, that answer is
  no longer given, and if it comes anyway the players keep asking.
* Online: 1.9.7 plays with 1.9.7.


NEW IN 1.9.6
------------
More from "Test Online Play.bat" (the 1.9.5 minimap fix is confirmed working in the game):
* FIXED: a player removed from a match still didn't get back to the main menu: the
  results screen asked the room for its match id, and the player had already left the
  room. It now uses the last match's id.
* FIXED: after an online match the main menu could switch to the game's "unrecoverable
  error" screen (seen on the hosting copy of the self-test). The game read the player's
  id from a setting every copy of the game on one PC shares, so the second test window
  changed the first one's id. Each copy now uses its own, and if a step of the menu's
  start-up fails anyway, it is written to the log and the menu carries on (that screen
  was meant for Bossa's old version check with its servers).
* Online: 1.9.6 plays with 1.9.6.


NEW IN 1.9.5
------------
Found with "Test Online Play.bat" (test 1 now gets through hosting, the code check,
joining, a match and the vote to kick in the real game):
* FIXED: a player removed from an online match (voted out, or the connection to the host
  lost) was stuck on the frozen match instead of going back to the main menu with a
  message. The game's own "leave the match" code stopped every skater's sounds, and a
  skater the disconnect had already removed made it fail half way, so the game never
  switched screens. Each step of leaving a match is now done on its own, so one gone
  skater can't stop the rest.
* FIXED: the MINIMAP stopped updating and filled the log with errors every frame when a
  match had more players than the game's original minimap has dots (it happened in every
  8-player match, the default). It now gets a dot for every player, up to 12, and a
  player who leaves mid-match disappears from it. The steady stream of errors (thousands
  per match, which also costs frame time) is gone.
* FIXED: an error when going back to the main menu after a match (a menu was closed
  before it had started); the clean-up after it was being skipped.
* Online: 1.9.5 plays with 1.9.5.


NEW IN 1.9.4
------------
* FIXED: "Test Online Play.bat" stopped at the second game window with "Fatal error -
  Player is already running". The game's own start-up settings allow only one copy of
  Decksplash at a time. The installer now switches that off (in
  Decksplash_Data\globalgamemanagers, like the fullscreen setting; the original stays in
  the backup folder), so the test's two or three windows can start. Nothing else in
  that file changes.
* Online: 1.9.4 plays with 1.9.4.


NEW IN 1.9.3
------------
* FIXED: hosting an online match failed with "The host has a different GameVersion
  setting in DeckSplashRevival.ini" - even the host's own game was turned away by its
  own match server. The game's network code (PUN) adds its own version tag to the
  version it sends ("..._1.76"), and the match server compared the whole text. It now
  ignores that tag and still checks the rest, so players on a different Decksplash
  Revived version, map set or GameVersion setting are still kept out (they would break
  the match). This bug was there since online play arrived in 1.7.
* The online tests now sign in exactly the way the game's PUN does, so they catch this.
* Online: 1.9.3 plays with 1.9.3.


NEW IN 1.9.2
------------
* THE NEW DECKS, TRUCKS AND WHEELS, REDONE:
    - Each deck's art is now on the BOTTOM of the board (the side the trucks are on),
      the right way up, like the game's own decks.
    - The TOP is grip tape designed for that deck, in its colours and theme, with the
      deck's name along it and sand grain over the print (for example window panes for
      Skate Windows, coffee beans for Starbails Coffee, a green brick wall over a grid
      floor for XBrick Series X, camouflage and a scope for Call of Ollie, a golden ring
      for Lord of the Bearings).
    - Every WHEEL has a design on both faces that goes with its deck (a crosshair, a
      sun, a spiral, paw prints, a zig-zag...).
    - Every TRUCK has a graphic on its hanger and coloured bushings.
    - Customise Deck still shows each deck's art in its picture.
  "board previews" has all 25 (underside and grip tape) and close-ups of the wheel and
  truck designs.
* THE NEW BOARDS ARE LOOT BOX PRIZES: the 75 new items are locked and only come out of
  loot boxes (level-up boxes and the free box). The free set that 1.9 / 1.9.1 handed out
  is taken back once when 1.9.2 first starts (new pieces won from boxes in 1.9 / 1.9.1
  go too - they can't be told apart); if you had a new piece equipped, a stock piece
  goes back on. Stock items you own are not touched.
* FREE LOOT BOX: the whole flow (claim, the box arrives, open it) was traced through the
  game's code. Its buttons can now be pressed with a controller or the keyboard (they
  had no focus), and claiming twice can't hand out a second box.
* MAIN MENU:
    - "Decksplash Revived - GitHub" is at the TOP RIGHT.
    - Free Skate moved into Play (Play > Free Skate).
    - Options and Help swapped places (Options first).
    - EXIT ASKS FIRST: "Are you sure you want to quit Decksplash?" Yes, Quit / No
      (No is selected first). Leaving a match from the pause menu asks too.
* STILL MENU CAMERA (Options > General): the main menu camera stops circling and holds
  one view aimed at the yellow splash, backed up so all the skateboards are in view.
  Only the main menu; MenuCameraDistance= in DeckSplashRevival.ini sets how far back.
* VICTORY SCREEN: the winning player with the most points stands in the MIDDLE, the next
  ones above and below.
* START-UP: the Bossa Studios logo shows at launch again (1.5 to 1.9.1 had hidden it).
  With Skip Title Screen on, the "controller recommended" picture no longer shows; you
  get the plain loading picture.
* PLAY OFFLINE now opens a list: Join Offline Match, Maps: All (12) (pick the maps,
  as in Play Online), Back.
* PLAY ONLINE - the player who hosts is the server (a listen server) and everyone
  connects to them. The list is now:
    Join Public Match       finds an open public match - on your network first, then in
                            the WORLD MATCH LIST - and joins it (none: offers to host)
    Host Public Match       the match goes on the world list for players anywhere
    Host Invite-Only Match  only players with the invite code
    Join with Invite Code
    Browse Matches          public matches on your network and in the world list
    Network: Internet (you host) / P2P (no port forwarding) / Your Network (LAN)
    Maps / Back
  - INTERNET (the default now; everyone is switched to it once): your game is the server.
    Your router is asked to open the match port (UPnP); players connect straight to your
    address. If the router can't be opened, players still get in through P2P.
  - P2P (new): no router ports at all. Your game is still the host; the two games make a
    direct connection through both routers (hole punching), using a public relay only to
    set it up. Invite codes for P2P matches work from anywhere (they hold no address).
  - LAN: as before, your network only.
  - The world match list and P2P go through dsr_net.dll, which the installer puts in
    Decksplash_Data\Plugins. There is no server of ours anywhere. (Since 1.9.11 it uses
    Nostr relays for the list and iroh for connections: see NEW IN 1.9.11.)
  - Host migration works for P2P players too (their standby servers are reached through
    P2P), and a player voted out over P2P stays out even with a new player id.
  - Windows Firewall may ask about Decksplash when you open Play or host: choose Allow.
* The "PLAY ONLINE" header and its text no longer run off the left of the screen: the
  header lines up with the buttons and stays on screen at any resolution.
* "Test Online Play.bat" has a 5th test: two windows host and join through the real
  world match list and a P2P connection (needs an internet connection).
* Fixed: the self-test pressed the wrong rows after the Play / Play Online lists changed;
  the installer said 5 new maps (there are 7); the source's patcher project pointed at a
  file on the build machine (it now gets Mono.Cecil from NuGet).
* Online: 1.9.2 plays with 1.9.2.

NOT TESTED IN THE GAME - please read
* 1.9.24's SMAA and render scale: see test 8 in this release's notes for what was run in
  the game; split screen with render scale on was only tried with one camera drawing half
  the screen, not in a real split-screen match.
* 1.9.23's controller reading was built with no Windows and no controllers. Checked
  outside the game: every report layout it reads (DualSense / Edge on USB, Bluetooth simple
  and extended; DualShock 4 on USB / Bluetooth simple and extended; Switch Pro simple and
  full) with made-up reports - sticks, triggers, every button and d-pad direction; that a
  pad only joins once seen with its sticks in the middle, and a button held when it joins
  counts once let go; the pads' InControl controls (the same buttons the game's menus and
  matches use); the Switch Pro's DirectInput profile; which DirectInput copy is taken out;
  Steam Input's list of pads it has taken over; the log line for a pad found but not
  joined (its three wordings, and that the reader says it).
  TRIED IN THE GAME with a real DualSense, in the menus: over USB (plugged in while the game
  ran) and over Bluetooth (connected before it started) it was found, opened and read
  directly, its DirectInput copy was taken out and the button prompts switched to
  PlayStation; pulling the USB cable was noticed and the pad removed.
  Not tried yet: a whole match with a pad read directly, a real DualShock 4, DualSense Edge
  or Switch Pro, the Switch Pro USB handshake on a real pad, the Bluetooth Switch Pro's
  DirectInput button numbers, that DS4Windows / DualSenseX / BetterJoy are spotted, and the
  new log line with a real pad. Test 10 runs the Windows calls in the game with stand-in
  pads (named pipes, not real controllers) - please run it, and play with your controller;
  if one doesn't work, send the "[DSR] Controllers:" lines from Decksplash_Data\output_log.txt.
* 1.9.22's finished maps (The Strip, Prism, Trinity) could not be played here (no Windows,
  no game window). Checked outside the game: each map is built by the same code the game
  runs and checked - 8 spawns a team on solid ground, boosts on the ground, every grind,
  the landing zone and everything paintable inside the play area, the paint area inside
  the game's paint grid; The Strip keeps the developers' 14 grinds, boosts, spawn lines,
  paint mesh and colliders; the three loading pictures are in the mod; the map list has
  each map once. Pictures of each map were drawn outside the game (map previews folder);
  the real maps were not seen in the game, nor ridden. Not checked here at all: the
  see-through glass, the boosts lying on The Strip's slopes, how the maps feel to ride,
  and the bots on them. Test 10 now also skates each of the three in Free Skate (checks
  the map was built, the skater stands on it, every part has a working material, The
  Strip is not the old test level, its glass is see-through and its boosts lie on their
  slopes) and saves a picture of each. Please run test 10 and send the results and
  pictures - and play them.
* 1.9.21 could not be run in the game here (no Windows, no game window). Checked outside
  the game: the map grid's layout (every tile fits; the panel fits 1920 x 1080 between the
  top bar and the button prompts), its arrows (rows, Random on the left, a shorter last
  row, pages), the picture cut from each loading picture, the turning maths (direction,
  stick dead zone, speed), that the world cameras lose the menu-board layer and the board
  camera keeps it, that the pause menu under Customise Deck is faded and never switched
  off, and that the installed game hands every Customise Deck screen and Free Skate's map
  screen to the mod. A picture of the grid was drawn outside the game from the game's own
  fonts, colours and map pictures; the real screen was not seen. Test 10 now also: opens
  the main menu's Customise Deck and turns the board with the right stick; opens Play >
  Free Skate, checks every tile has its picture and name, moves around the grid with the
  D-pad and starts Punchbowl Plaza with A; then in Free Skate's pause menu opens Customise
  Deck (with the controller), turns the board, equips trucks, goes back, and checks the
  button still reads Customise Deck. Tests 1 and 10 also check no level camera draws the
  menu board. Please run test 10 and test 1 and send the results and pictures.
* 1.9.20's Customise Deck in the pause menu could not be run here (no Windows, no game
  window). Checked outside the game: the pause menus get the button in the right place
  (matches, online matches with Vote to Kick, and Free Skate); the installed game passes
  both pause menus, the pause menu closing, and the board clear-out to the mod; the main
  menu's Customise Deck code is byte-for-byte the game's own, and only the pause menu's
  copy of the screen is made see-through; a board changed mid-match reaches everyone
  through the match server in one go, keeps the player's name, picture and level, and a
  later joiner gets it. Not seen: the screen over a match (how see-through looks, the 3D
  board on the right in the match's lighting), your skater's board changing, and Free Skate.
  Test 1 (the joining window opens Customise Deck from the pause menu, equips a deck and
  wheels and goes back; the host window checks the joiner's skater got the new board) and
  test 10 (the same with a virtual controller: D-pad, A, RB, B, and the pause button not
  closing it) check it in the game and save pictures; please run them and send the results.
* 1.9.20's MSAA fix could not be run here either. Checked outside the game: the game's
  ambient occlusion shader (its pass 6 multiplies the shading into the picture; passes and
  inputs read from the game's files) and that the installed game sends the copy, the
  multiply and the post-processing's starting picture through the mod. Not seen: the
  picture. Test 8 now checks it in the game: with Ambient Occlusion on and MSAA 8x, its test
  picture's black background must stay black, and the paused match picture with MSAA 8x
  must look like forward rendering without MSAA (it used to come out white). Please run it.
* 1.9.20's made-up names were checked outside the game (which names get replaced, what the
  made-up ones look like); not seen in the game.
* 1.9.19 could not be run in the game here. Checked here: the new network library asked
  the real GitHub through this workspace's HTTPS-scanning proxy and got v1.9.18 with its
  zip and songs (the 1.9.18 library failed the same request: "invalid peer certificate:
  UnknownIssuer"). The whole UPDATE NOW run with the mod's own update code (outside the
  game, on stand-ins for the game's buttons): 1.9.17 finds 1.9.18, the button appears and
  stays, pressing it downloads and unpacks the zip and the 13 songs ("Downloading 1.9.18 -
  N%", "Downloading music - N%"), then "INSTALL 1.9.18 AND RESTART" writes the script that
  runs the new installer. Up to date: no button. GitHub's API refusing (a real "rate limit
  exceeded"): the release page is used instead. No internet at start: it asks again a
  minute later and the button appears. Also how the newest release is picked from a list,
  the library's own tests, the local P2P network test and the world list tests.
  Not checked: running the installer at the end (a Windows batch file); the Windows build
  of the library (it reads Windows' certificate store, which only exists on Windows); the
  button, the song count in Options and the GitHub box on screen; pausing with a real
  controller. Test 9 checks UPDATE NOW in the game, up to installing into a stand-in game
  folder; test 10 presses Menu, Options and Start on a virtual controller in a match and
  checks each opens and closes the pause menu.
* 1.9.18's pictures and name tags could not be seen here (no Windows, no game window).
  Checked outside the game: pictures pass through the match server unchanged (at join both
  ways, when changed, when removed, to a later joiner, and 12 players with the largest
  pictures) and through a P2P tunnel; which pictures are opened (PNG/JPG headers and the
  size limits); the frame colours; and that the installed game hands the pre-match, stats,
  victory and defeat screens and the name tags to the mod and hides only your own tag. Not
  seen: the pictures and the new name tags on screen - where exactly they sit next to the
  names and how they look. Tests 1 and 10 check them in the game and save pictures; please
  run them and send the results and pictures. The victory, defeat and stats screens come
  only at the end of a whole match, which the tests don't play: please look at them after
  a match.
* 1.9.17's split-screen could not be run here (no Windows, no game window). It is built
  from the game's own parts: each extra player's camera and HUD are made exactly the way
  the game makes Player 1's, and their skaters the way the mod already makes bots' skaters
  (which play in every offline match). Checked outside the game: the screen layouts and the
  gaps between parts, the field of view kept sideways, the room size for the teams chosen,
  names cleaned for the roster, the join screen's rows, the roster carrying the extra
  players, and that the installed game calls the mod where split-screen needs it (the HUD
  picking its player, the match being prepared, starting, counting down, playing, pausing
  and resuming). Not seen: any of it on screen, real controllers joining, playing a whole
  match. Test 10 does it all in the game with virtual controllers - please run it and send
  the results and pictures. Things only real hands can show: whether 4 players on one PC
  run smoothly (four cameras, each with the game's screen effects) and how the HUD sizes
  feel in quarters.
* 1.9.17's separate music download: GitHub's "latest release" download address was checked
  with the library (it gave the real release's file); addedmusic.zip itself isn't on
  GitHub until you publish a release with it, so until then the Included Music button says
  "Failed - Try Again" (the log says HTTP 404). Checked outside the game: a release's
  addedmusic.zip found and never taken for the mod's zip, which songs count as there (any
  folder, any case), songs moved in without replacing any, songs deleted on purpose left
  out by updates but brought back by the button, and the button's wording.
* 1.9.16's UPDATE NOW could not be run in the game here (no Windows). Checked outside the
  game: the network library on GitHub itself - it read this project's real releases answer
  and downloaded the real 109 MB release zip through GitHub's redirect, and its unpacking
  came out identical to a standard unzip tool; HTTPS certificate checks (a fake certificate
  is refused, https can't be sent on to http), downloads that are cut short, too big or
  missing leave nothing behind, unsafe and damaged zips are refused; GitHub's answer read
  into a version, zip and page (only this project's zips), the version comparison, the
  button's wording at each step, finding the installer in the unpacked zip, and the
  finishing script's text. The new Windows network library exports the download functions
  and needs nothing new from Windows. Not seen: the button on the main menu, a real
  download and install in the game, and the finishing script and the installer's /quiet
  mode on Windows (batch files can't run on the build machine) - test 9 does all of these
  on a stand-in game folder.
  Test 9's download needs a numbered release (a tag like v1.9.16) on GitHub: the only
  release there now is the old "Pre-Release", which the updater ignores (it isn't a
  version number), so until 1.9.16 is published test 9 stops after the check.
* The Credits tab text and the installer's song copying were not seen in the game or run
  on Windows here (test 7 checks the credits; test 9 checks the copying).
* 1.9.15's logo skip could not be run here. Checked outside the game: the installed start-up
  file shows the logo, switching its one value gives the known logo-skipped file and back,
  other files are left alone, and the closing-time command is put together right. Not
  seen: the logo actually gone at the next start, and the hidden command on Windows.
* 1.9.14's anti-aliasing could not be run here (no Windows, no graphics card). Checked
  outside the game: the TAA switch / FXAA list <-> the game's setting, the sharpness slider's
  range, what each choice gives the effect profiles, the MSAA setting's values, the settings
  version check for the one-time switch to TAA, the 45-120 field of view, the installed
  game's defaults going through the mod, and test 8's edge measure. Whether MSAA really
  smooths the picture on your PC, what it costs, and whether forward rendering looks the same
  are exactly what test 8 measures - please run it and send the results and pictures.
* 1.9.13's Options changes could not be run here (no Windows). Checked outside the game:
  the tab order and LB / RB going round it both ways, the Help pages' text clean-up, which
  settings each effect switch gives a profile (all seven Anti Aliasing choices), the old
  settings lines being ignored, and that the installed game's LB / RB and tab changes go
  through the mod. The effect inventory was read from the game's own files (cameras,
  profiles, scenes, prefabs). Not seen yet: the wider window, the six tabs, the Help tab
  and the switches on screen - "Test Online Play.bat" test 7 checks exactly these in the
  game and saves pictures of each tab.
* 1.9.12's start-up fix could not be run here (no Windows). Checked outside the game:
  blank Window Mode means Windowed; an old Fullscreen becomes Windowed once and a new
  one is kept; a window that already opened the right way is left alone and anything
  else is still changed; the start-up window written for each mode; the names of the
  values match Unity 5.5's own; the game's start-up video settings go through Window
  Mode; closing the game (and the self-test's on-purpose crash) writes the values.
  Not seen: the game actually opening in a window on your PC, and the two batch files'
  new registry steps (batch files can't run on the build machine).
* 1.9.11: all six self-tests pass in the game on a Windows PC, including P2P through
  the public relays (tests 5 and 6). The lobby fix was checked in the installed game's
  code (the party buttons are hidden every time the game sets them up), not on screen.
* 1.9.8 to 1.9.10's fixes (host migration's clock, taken-over bots' cameras and grinds,
  name tags, a returning player's events) were first checked outside the game; the
  self-tests that showed those problems (2, 3 and 4) now pass in the game.
* Nothing in 1.9.2 could be run inside Decksplash here (the game can't run on the build
  machine). Every change was checked with automated tests outside the game (listed in
  source\BUILD.txt), but none of these has been seen working in the game yet: the new
  deck/grip/wheel/truck textures on the 3D board, the GitHub link position, the still
  camera's view, the victory screen order, the quit and leave questions, the Play
  Offline list, the header fix, the free loot box buttons, the start-up logo and the
  loading picture, and all of online play's new parts.
* dsr_net.dll (P2P, rebuilt in 1.9.11) was built for 32-bit Windows; it was first loaded
  on Windows by the self-tests 5 and 6 on your PC (both pass). Before that the same code
  was tested as a Linux library on one PC,
  with a stand-in Nostr relay and a stand-in iroh relay: the match list, invite codes,
  a match through the tunnel with the real match server and Photon client, players with
  no direct path at all (everything through the relay), a direct path when there is
  one, host migration's standby servers, bans. If the DLL doesn't load, the game still
  runs: online falls back to your network and invite codes with addresses, and the log
  says why.
* The real internet wasn't reachable from the build machine; the public Nostr relays and
  iroh's public relays were first used for real by "Test Online Play.bat" tests 5 and 6
  on your PC (6 forces the relay path). Two PCs on different networks haven't been tried.


NEW IN 1.9.1
------------
* No real company logos on the new decks any more. The eight decks that carried one
  now have an original emblem, drawn into the deck in that deck's own style; their
  names, characters and everything else are unchanged:
    Skate Windows        - a cracked, glowing porthole window
    MicroOof             - an orange tile with a skateboard snapped in two
    McKickflip's         - a golden skateboard mid-kickflip
    Mobster Energy       - a neon-green raccoon paw print (on the cans too)
    SkateStation 5       - a navy skateboard badge with a white rim
    XBrick Series X      - a glowing green brick
    The Elder Skates: Skaterim - a winged silver shield with a skateboard
    Nintendon't          - the (R) mark is gone
  Pear Pro Max and the rest are unchanged.
* Every new map has its own LOADING PICTURE: the map's name in the game's title
  lettering over a picture of that map, laid out like the game's own arena loading
  pictures (before, a new map showed the picture of the arena it is built in). The
  "game found" screen after matchmaking shows it too.
* Online: 1.9.1 plays with 1.9.1.
* Checked against the game's code: the new decks, trucks and wheels go through the
  same code as the stock ones everywhere they appear (Customise Deck list and 3D
  preview, the main menu, your board and everyone else's in matches and online, bots,
  loot box reveals), and the new maps' loading pictures go everywhere the arena
  pictures go (loading screen for online, offline and Free Skate, and the "game found"
  screen). The game has no other place that shows a board item or a map picture. The
  edited deck art is what is inside the mod.


NEW IN 1.9
----------
* 25 NEW DECKS, each with its own matching TRUCKS and WHEELS (75 new items):
    Skate Windows, MicroOof, Pear Pro Max, McKickflip's, Kentucky Fried Kickflips,
    Starbails Coffee, Taco Bail, Wheely Wonka, Mountain Oof, Mobster Energy,
    Red Bullfrog, Pizza Hurt, SkateStation 5, XBrick Series X, Nintendon't,
    Grand Theft Skateboard, Call of Ollie, Red Deck Redemption,
    The Elder Skates: Skaterim, The Walking Deck, Tony Pork's Pro Skater,
    Breaking Board, Jurassic Skate, Fast & Flurrious, Lord of the Bearings
  The deck art is on the top of the board; the bottom is bare maple (1.9.2: art
  underneath, designed grip tape on top). Each truck's hanger and each wheel (with a
  contrasting core ring) are coloured to go with their deck (1.9.2: with designs).
  Decks are Epic, trucks and wheels Rare.
  Everyone gets all 75 once, the first time 1.9 starts (they're in Customise Deck,
  with their own names and pictures); after that they can also turn up in loot boxes.
  (1.9.2: loot boxes only.)
  They show for everyone online and bots use them too.
* NEW MAP - PAINTER'S BEDROOM (built in the Plaza arena): you skate at 1:20 scale on a
  paint-spattered drop cloth spread over an artist's bedroom floor. The drop cloth's
  rolled-up edges are the quarter-pipe all round; the bases are stacks of giant art
  portfolios in the team colours; in the middle a round paint palette with paint-blob
  bumps; book manual pads with grind edges, books stacked with a sketchbook leaning on
  them, paintbrushes lying on erasers as rails, paint-tube rollers and a tipped-over
  paint tin. Around it the room towers over you: the bed (taller than five skaters),
  the easel with its painting, the desk and chair, a bookshelf, a dresser and a door,
  a bucket of brushes, a leaning tower of books, a big window with curtains and a
  ceiling lamp, flowered wallpaper, framed paintings.
* NEW MAP - LUNAR BOWLS (built in the Beach arena, relit): skate the Moon. The arena is
  the floor of a huge crater: its banked wall is the edge, smaller craters are the
  bowls (their raised rims make the transitions; the big one in the middle has coping
  and the landing zone), launch ramps fire you over the big crater's rim, pipeline rails,
  boulders, a lunar lander and a rover. Team bases are habitat decks with domes, solar
  panels, antennas and team flags. Grey plains and mountains run to the horizon under a
  black sky full of stars and the Milky Way, with Earth hanging over the horizon. The
  sunlight is harsh and white and the shadows are deep.
* New textures for both maps, painted for them: drop cloth, floorboards, wallpaper,
  patchwork quilt, linen, wood, book cloth, page edges, sketch paper, paint, brushed
  metal, the palette, three paintings, moon dust with craters and boot prints, gold
  foil, spacecraft panels, the star sky and Earth.
* Pictures: "board previews" shows all 25 decks with their trucks and wheels; "map
  previews" has the two new maps and all seven loading pictures (rendered outside the
  game, so the lighting differs).
* Online: 1.9 plays with 1.9 (new maps and items).


NEW IN 1.8
----------
* AUTOMATIC HOST MIGRATION: if the host leaves, crashes or loses their connection in the
  middle of an online match, the match isn't over. "MIGRATING HOST..." appears at the
  top of the screen, another player's game becomes the host, and everyone else
  reconnects to it by themselves, usually within a few seconds. Scores, teams, painted
  ground, the timer and everyone's skater carry on where they were; the new host's game
  takes over the bots too. "HOST MIGRATED" says who hosts now.
* How it works: while you play, the host's game keeps every player supplied with a copy
  of the match, plus the order in which players should take over: players the others
  can connect to first, then enough upload speed, then the steadiest and lowest ping.
  Every player's game runs a small standby server for this (on HostPort, 46700, or the
  next free even port above it). If the host disappears, the first player in that order who
  is still there takes over; if they can't, the next one does, and so on.
* No double hosts: before anyone takes over, the players check that the old host is
  really gone (if only YOUR connection dropped, you get "Lost the connection to the
  host" instead of starting a match of your own), and they all follow the same order. A
  host that was cut off notices that the others carried on without it and leaves the
  match with a message.
* Invite-only matches stay invite-only after a move, and players who were voted out stay
  out. A player who doesn't come back within 20 seconds is removed.
* Before a match starts (in the lobby), a host who leaves still closes the lobby.
* "Test Online Play.bat" can now also test host migration with three game windows: the
  host's game is killed, leaves, or is cut off from the others mid-match.


NEW IN 1.7
----------
* ONLINE PLAY WITHOUT PHOTON: the game no longer uses Photon's cloud (no App ID, no
  account, no region). The player who hosts runs the match on their own PC and
  everyone else connects straight to them. Your DeckSplashRevival.ini's old
  PhotonAppId / Region / NameServer / SearchSeconds lines are simply ignored and
  tidied away the next time the game saves settings.
* PLAY now offers, in this order:
    Quick Match   finds a public match on your network (any map) and joins it. If
                  there is none it says so and offers to host one.
    Play Online   Host Public Match / Host Invite-Only Match / Join with Invite Code /
                  Find Matches on Your Network / Network: Your Network or Internet /
                  Maps / Back
    Play Offline  as before
* PUBLIC MATCHES show up for everyone on your network (Quick Match and Find Matches).
  INVITE-ONLY MATCHES never show up in searches and refuse anyone without the code.
* INVITE CODES look like 4K7Q-M9XA-2BTR-HE6P. They hold the host's address, port and
  the match's secret, plus a check digit (a typo is caught instead of joining the
  wrong place; O/0 and I/1/L mix-ups are forgiven). The host's lobby shows the code
  and has "Copy Invite Code"; joiners press Play > Play Online > Join with Invite
  Code, then type it or press Paste (Ctrl+V works while typing). The same code keeps
  working for the next match until you close the game.
* NETWORK: "Your Network (LAN)" is for players on the same router / Wi-Fi.
  "Internet" also asks your router to open the match port (UPnP) and puts your internet
  address in the invite code, so friends anywhere can join. If the router refuses, the
  lobby says why and which ports to forward by hand.
* THE HOST'S LOBBY opens by itself with the invite code. Start Now starts at once;
  otherwise the match starts when the room is full, or LobbyWaitSeconds after the first
  friend joins (a host waiting alone is no longer rushed into a bot match).
  Joiners see "Leave Lobby (players/max)" on the Play button.
* VOTE TO KICK: online, the pause menu has "Vote to Kick". Pick a player; everyone
  else sees a banner at the top of the screen and votes Yes / No from their own pause
  menu. More than half of the other players must vote yes within 30 seconds. The vote
  is counted by the host's game, one vote per player, the host can't be voted out,
  you can't start a new vote for 60 s (or re-vote the same player for 90 s), and a
  player who was voted out can't come back into that match.
* CLEAR MESSAGES when things go wrong: wrong / missing invite code, match full,
  already started, different version, host left, connection lost, voted out.
* Play Online in Free Skate's pause menu joins a public match on your network, or hosts
  one if there is none.
* "Test Online Play.bat": starts two small game windows on this PC that host and join
  each other through the real menus, play a short match and run a vote to kick, then
  prints PASS / FAIL for every step (see IF SOMETHING GOES WRONG).
* Online, 1.7 only plays with 1.7 (the online system is new).


NEW IN 1.6
----------
* NEW NAME: the mod is now called Decksplash Revived. Your settings file
  (DeckSplashRevival.ini), Music folder and backup carry over; the backup folder is
  renamed to "Decksplash Revived Backup" the next time you install or uninstall.
  The old "DeckSplash Revival" package folder can be deleted after installing.
* MUSIC PLAYER ON THE PAUSE MENU (right side), while your own music is playing:
    - the song and artist, the time and the song's length
    - PREV, PAUSE / PLAY and NEXT
    - a progress bar: click it or drag it to jump. With a controller or the keyboard,
      move onto the bar (right from the pause buttons, then up) and use left / right
      to skip through the song 5 seconds at a time (10 when held); it jumps when you
      let go.
  The song keeps going (or stays paused) when you close the pause menu. Without
  songs, or with My Music switched off, it says why instead.
* D-PAD LEFT / RIGHT while skating: previous / next song (F7 / F8 on the keyboard).
  On a controller the D-pad was only used for quick chat, which this game version
  never finished, so nothing else is lost.
* GITHUB LINK: "Decksplash Revived - GitHub" at the bottom right (1.9.2: top right) of the main menu
  opens the project page in your web browser (click it, or move to it with the
  controller / arrow keys and press A / Enter).
* MAP FIXES (Coral Lagoon and Sandcastle):
    - sand now fills the gap between the boardwalk and the island, so there's no water
      or empty space between them any more
    - the clean-up of the old arena no longer leaves palm-tree tops floating in the air
      (a tree is now removed whole, trunk and leaves)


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
  picks Fullscreen if the game was fullscreen, Windowed otherwise. (1.9.12: Windowed.)
  "Play Decksplash (exclusive fullscreen).bat" is no longer needed; the installer
  removes it.
* FIELD OF VIEW slider (Options > General): 45 to 95 (1.9.14: 120), 60 is the game's own. The game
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
  in the backup folder). (1.9.2: the logo is back.)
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
* Options > Video: Depth of Field, Vignette and Chromatic Aberration can be turned off
  (1.9.13: only Vignette ever did anything; Color Grading was added),
  and Resolution and Refresh Rate are now two separate lists.
* Options > General: "Skip Title Screen" goes straight to the main menu on launch.
* Fixed: leaving Match Settings no longer makes the "Match Settings" button vanish.


INSTALL
-------
1. Copy this whole "Decksplash Revived" folder into your DeckSplash game folder
   (the folder that contains Decksplash.exe).
2. Double-click "Install Decksplash Revived.bat".
   It backs up the original files to "Decksplash Revived Backup" first
   (Assembly-CSharp.dll and globalgamemanagers).
   (Updating from an older version? Just run it again - your settings file is kept.)
3. Start the game with Decksplash.exe.
   (The installer moves the anti-cheat launcher launch_Decksplash.exe into the backup
   folder so it can't be started by accident. The EasyAntiCheat folder is no longer used
   and can be deleted.)

To undo everything, run "Uninstall Decksplash Revived.bat".


PLAY OFFLINE (vs bots)
----------------------
Main menu > Play > Play Offline > Join Offline Match. A match starts on one of the maps
chosen in "Maps" (all of them by default) with bots filling every other slot. Use
"Match Settings" to change the number of players and bot skill.


PLAY ONLINE
-----------
Someone hosts, the others join. Nobody needs an account. The host's game is the server.

Anywhere (Network: Internet, the default, or P2P):
  Host:   Play > Play Online > Host Public Match (or Host Invite-Only Match).
          Public matches go on the world match list. The lobby shows the invite code;
          press Copy Invite Code to send it to friends.
          Internet: your router is asked to open TCP port 46700 and UDP 46701 (UPnP) so
          players can connect straight to you; if it can't, they connect through P2P.
          P2P: no ports are opened; players connect through both routers (hole punching),
          or through a relay when their networks don't allow that.
  Others: Play > Quick Match or Play Online > Join Public Match (or Browse Matches to
          pick one), or Join with Invite Code and type / Paste the code.
  If UPnP can't tell your internet address, put it after PublicAddress= in
  DeckSplashRevival.ini (only needed for direct connections).
  When Windows Firewall asks about Decksplash (the first time you open Play, host or
  join), choose Allow: other players need to reach your game, also to keep a match going
  if the host leaves.

On the same network (same router / Wi-Fi) - any Network setting finds these:
  Host:   Play > Play Online > Host Public Match.
  Others: Play > Quick Match (or Play Online > Browse Matches).
  Network: Your Network (LAN) keeps everything on your network (no world list).

In the lobby the host presses Start Now, or the match starts when the room is full or
LobbyWaitSeconds (60 by default) after the first friend joined. Empty slots are filled
with bots unless "Online Bots" is off in Match Settings. A public match can also be
joined with an address instead of a code (Join with Invite Code: 192.168.1.20).
Friends you joined over the internet are remembered, and Quick Match asks them too.


CONTROLLERS
-----------
Xbox (360 / One / Series), DualShock 4, DualSense / DualSense Edge and Switch Pro
controllers are supported over USB or Bluetooth. Plug the controller in (or pair it) before
starting the game; PlayStation and Switch Pro pads are also picked up while it runs.
Xbox pads go through XInput as in the original game. PlayStation and Switch Pro pads are
read straight from Windows (1.9.23), so they keep working after Steam or another program
has switched them to a mode DirectInput can't read; pads that Steam Input or DS4Windows /
DualSenseX / BetterJoy turn into a virtual Xbox pad are left to them. 8BitDo pads in
Switch mode show up as a Switch Pro controller, in X-input mode as an Xbox controller.
Other pads work through Steam Input set to act as an Xbox controller.
The button prompts follow the controller you last used (see 1.4 above).
If a controller does nothing: look in Decksplash_Data\output_log.txt for the lines
starting "[DSR] Controllers:" - they list every controller Windows reports and how the
game reads it ("UNKNOWN - no buttons" means no profile matched its name).
If a Bluetooth controller isn't in those lines at all ("Windows joysticks: none"), Windows
isn't connected to it, so the game can't see it. In Windows' Settings > Bluetooth & devices
it should say Connected, not only Paired. If it doesn't connect, remove it there and pair it
again (DualSense / DualShock 4: hold Create / Share and PS until the light bar flashes fast;
Switch Pro: hold the small sync button on top), then start the game. A pad last paired with
a PlayStation or Switch goes back to it when you press its home button, until it is paired
with the PC again.


MATCH SETTINGS (main menu)
--------------------------
  Name            click, type a new name, press Enter (Esc cancels)
  Profile Picture pick a PNG/JPG from your PC
  Players         2/4/6/8/10/12 total, split into two teams (8 = 4v4)
  Online Bots     fill empty online slots with bots, or not
  Bot Skill       Easy / Normal / Hard
  Maps            opens a list: All / New Maps Only / Classic Maps Only / one map
                  (also in Play > Play Online; the host's choice is used)
Everything is also in DeckSplashRevival.ini.


IF SOMETHING GOES WRONG
-----------------------
The game writes a log to  Decksplash_Data\output_log.txt
Every line from this mod starts with [DSR]. If something breaks, close the game and
send that file - it shows exactly where things went wrong.
Online not working? Close the game and run "Test Online Play.bat" (in this folder). It
starts the game two or three times in small windows, and the copies host, join, play,
vote, and (if you pick a host migration test) move the match to a new host by
themselves. Don't touch them; it takes about 3-6 minutes. Then it prints every step
with ok / FAIL and keeps the results and the game logs in the "Online Self-Test" folder
in your game folder. It puts your game's settings back as they were when it finishes.
If the game opens in the wrong size or mode, pick Window Mode and Resolution in
Options > Video and press APPLY; it opens that way from the next start.
If the profile picture window opens behind the game, switch the game to windowed
mode (Options > Video) first.


KNOWN LIMITS
------------
* Online, the host's PC runs the match; if it goes away mid-match the match moves to
  another player (see NEW IN 1.8). A player can take over as host only if the others can
  connect to their PC: on your own network that's normal; over the internet their router
  has to allow it (UPnP is tried automatically). If nobody can take over, the match ends
  with a message. Moments of play during the move itself (a second or two) can be lost.
* If two players lose contact with the host AND with each other at the same moment
  (for example both their internet connections drop), each could end up carrying on
  alone with the bots; nothing breaks, but they won't be in the same match any more.
* The world match list lives on public Nostr relays: finding matches there takes a few
  seconds (your network answers at once). Matches show up for players with the same
  version only. It needs at least one of the relays to be reachable; they are run by
  different people, and others can be set in DeckSplashRevival.ini (P2PMatchListRelays).
* Direct connections need the host's router to let players in (UPnP does it on most home
  routers; or forward the ports by hand). Without that, players connect through P2P: hole
  punching through both routers where possible, otherwise through a relay over HTTPS.
  Nothing is fully unblockable: a network that blocks all web traffic blocks this too.
* The relays for players who can't connect directly are iroh's free public ones (run by
  n0, the makers of iroh). Their limits are theirs and could change; a match through a
  relay also has a little more delay than a direct one. You can run your own relay (the
  free iroh-relay program) and list it in P2PRelays= in DeckSplashRevival.ini.
* P2P needs dsr_net.dll (Windows 10 or later). Without it, online play works on your
  network and with invite codes that hold an address.
* The match runs over TCP. On a bad connection with lost packets this can cause short
  stutters that UDP would hide.
* Bots are run by whoever hosts.
* The pre-match and results screens only have a few name slots per team, so in big
  matches they list the first players on each team (humans are listed first).
  Everyone still plays and scores normally.
* The shop used the old servers and does nothing. Steam party invites are not used
  (friends join with Play > Play Online). Your profile picture is only shown to you.
* Power-up pickups were unfinished in this build of the game and are left as they were.
* The new decks are made from a picture of 25 deck designs (about 130 x 435 pixels per
  deck), upscaled and with the trucks and wheels drawn on the picture painted out, so
  they are a little soft close up, and where the trucks were the art is filled in
  smoothly (on some decks a faint shadow of the drawn truck still shows at the ends).
  Higher-resolution art would make sharper decks.
* The deck designs are parodies of real brands and games: parody names and looks, with
  no real company logos on them (since 1.9.1).
* Bots skate, jump, spin, grind and fire shockwaves, but they are simple: they can
  get stuck on scenery (they respawn themselves after a while).


MUSIC CREDITS
-------------
The songs in the Music folder are by Melodic In Fusion - https://melodinfusion.bandcamp.com
  From "2013 Home Recordings": "Time Goes By", "See You Smile", "This Silence",
    "Faked Reality", "Let Go", "Isolation", "Lost & Found", "Sleep My Thoughts Away",
    "Point Of No Return"
  From "start somewhere": "EmptyV", "Don't Count On Me", "Down Again",
    "The Future Is The Past"
Licensed under Creative Commons Attribution 4.0 International (CC BY 4.0):
  https://creativecommons.org/licenses/by/4.0/
The recordings are unchanged (only the file names were set to "Artist - Song.mp3").


The "source" folder has the full source code of the mod and the patcher.
MP3 decoding uses NLayer (MIT licence, (c) Mark Heath, Andrew Ward and contributors);
its licence is in source\mod\thirdparty\NLayer\LICENSE.txt.
SMAA (1.9.24) is the SMAA reference shader by Jorge Jimenez, Jose I. Echevarria, Belen
Masia, Fernando Navarro and Diego Gutierrez (MIT licence, (c) 2013 the authors,
https://github.com/iryoku/smaa); its licence is in source\smaa\LICENSE-SMAA.txt.
