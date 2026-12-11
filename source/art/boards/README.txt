How the 1.9 decks, trucks and wheels were made (Python 3: numpy, opencv-contrib-python, Pillow, UnityPy)
--------------------------------------------------------------------------------------------------
These scripts ran on the build machine; paths at the top of each one point at its folders and need
editing to run elsewhere. Inputs that are not included: the picture of the 25 deck designs, the game's
own Decksplash_Data files, and the EDSR_x2.pb upscaling model (github.com/Saafke/EDSR_Tensorflow).

1. find_lookup.py / explore2.py / lib.py / export.py   read the game's board item list and resource table,
   export the stock deck, truck and wheel textures (and their normal/metal maps) and the board mesh.
2. mesh.py, uvmasks.py, wheelmesh.py   where the deck's top / bottom / edge and the wheel's faces sit in
   texture space.
3. find_decks2.py -> decks.json         the 25 deck outlines in the picture.
4. run_sr.py                            2x upscale of each deck (EDSR).
5. build_decks.py                       paints out the trucks and wheels drawn on the picture, fits the art
   to the top of the board (bare maple underneath, like the stock decks), writes board_deck_XX.jpg and
   the deck thumbnails.
6. palette.py + build_tw.py             per-deck colours; recolours the stock yellow truck hanger and wheel
   (with a contrasting core ring), writes board_truck_XX.jpg, board_wheel_XX.jpg and their thumbnails.
The thumbnails end up in one atlas: board_thumbs.jpg (colour) + board_thumbs_a.png (alpha).
mod/Boards.cs puts all of it into the game at run time.

1.9.2 (art on the underside, designed grip tape, wheels and trucks)
---------------------------------------------------------------------
Also needs pycairo. The deck mesh's texture has the top (grip) side and the bottom (truck) side in two
regions; 1.9.2 puts the art where the game's own decks have theirs, on the bottom, and gives every deck its
own grip tape on top.
7. design/kit.py                        drawing helpers (cairo): splats, drips, stars, paw prints, windows,
   palms, cacti, hexagons, flames, runes..., and fitted text.
8. design/grips.py                      25 grip tape designs (one per deck, in its colours and theme, with the
   deck's name along the board); design/preview_grips.py draws them side by side.
9. build_decks2.py                      the art on the bottom of the board (upright, like the stock decks), the
   grip design on top with sand grain over it, the edge left as wood -> out2/board_deck_XX.jpg.
10. design/wheels.py + build_tw2.py     25 wheel face designs (both faces of the wheel) and a hanger graphic
   and coloured bushings for every truck -> out2/board_wheel_XX.jpg, board_truck_XX.jpg, their thumbnails.
11. make_atlas.py                       the thumbnail atlas (Customise Deck still shows each deck's art).
12. preview_sheet.py, tw_sheet.py       the pictures in "board previews". render_deck.py renders a deck from
   the mesh (base_board.obj, exported in step 1) for checking both sides.
