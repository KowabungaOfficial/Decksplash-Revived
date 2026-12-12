The Strip (1.9.21): how the developers' unfinished whitebox became res/map_strip.bin
------------------------------------------------------------------------------------
Python 3 with numpy and UnityPy (+ TypeTreeGeneratorAPI). Point DSR_GAME_DATA at the game's
Decksplash_Data folder (the original game, level8 = Level_TheStrip_Whitebox_V02):

  python3 -I extract.py <work folder>        every visible part of the whitebox (triangles, normals, its
                                             own uvs, per material), its solid colliders, the grind
                                             splines, boosts, spawns, landing zone, out-of-bounds
                                             volumes and the paint mesh -> strip.pkl + strip.json
  python3 pack.py <work folder> <res/map_strip.bin>
                                             scales it 0.94 along its length (to fit the game's
                                             128 m paint grid), gives each triangle a material slot,
                                             turns the 4 speed gates into floor boosts, puts the
                                             spawns on the floor and writes the packed file the mod
                                             reads (MapDesigns2.cs, BuildStrip)
  python3 -I colliders.py / objects.py      lists of the scene's colliders and objects (for looking)
  python3 ground.py <work folder>/strip.pkl  heights of the floors along the strip

tt.py and sceneinfo.py are the small UnityPy helpers the scripts use.
