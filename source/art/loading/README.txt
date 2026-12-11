Loading pictures for the custom maps (res/loading_<map>.jpg)
------------------------------------------------------------
render_all.sh   renders a wide shot of each custom map with the map previewer used for the package's map
                previews (a three.js scene built from MapDesigns.cs and the extracted arena scenes; not included).
make_loading.py lays each shot into the frame of the game's own arena loading picture (Arena_Plaza, taken from
                the game's files): the orange band gets the map's name in the game's title font (Sweeper Slanted,
                also from the game's files), the slanted panel gets the shot. Paths point at the build machine.
mod/LoadingArt.cs shows them in the game.
