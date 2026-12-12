SEE-THROUGH CHECK (1.9.25)
==========================
Finds holes in the ten new maps: places where a skater could look at the BACK of a one-sided surface. The game
doesn't draw back faces, so there the player sees straight through (a deck with no underside, an arch turned
inside out, a thin shell with no inside).

  dotnet run -c Release              exports every map's triangles and riding surfaces to out/
  gcc -O3 -o see see.c -lm           the checker (C, a bounding-volume tree, millions of rays a second)
  gcc -O3 -o render render.c -lm     a little renderer: back faces in magenta
  ./see out <map 0-9> 8000 1000      8000 spots where a skater rides (camera 1.3 m and 2.8 m up), 1000 lines of
                                     sight from each; prints how many ended on a back face; out/<map>.back lists them
  python3 cluster.py out <map> 20    groups them into places (with where they were seen from)
  python3 shots.py pic.png "<map>:ox,oy,oz:tx,ty,tz[:fov]" ...   renders a sheet of views to look at them

Counted only from 1.5 m away; two-sided surfaces count as their front; spots inside a block (the floor runs on
under it) are skipped. Maps 0-9: Coral Lagoon, Sandcastle, Pool Courtyard, Orrery, Gearworks, Painter's Bedroom,
Lunar Bowls, The Strip, Prism, Trinity. The game's own scenery under the five arena maps isn't in the export.
Results in 1.9.25: README.txt, NEW IN 1.9.25.
