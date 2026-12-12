#!/bin/bash
# wide in-arena shots for the loading pictures (1920 x 820)
cd /home/claude/preview
shot() { # key "Map Name" view-json opts-json
  dotnet /home/claude/tools/mapprev/out/mapprev.dll "$2" maps/$1 | head -1
  python3 compose.py maps/$1 | tail -1
  timeout 900 node shoot.js "shots/load_$1" "maps/$1/,maps/$1/env/" "$3" 1920 820 "$4" 2>&1 | tail -1
}
SKY='{"sky":"#8fb8dc"}'
shot lagoon "Coral Lagoon" '[{"pos":[-52,13,-38],"look":[8,0,6]}]' "$SKY"
shot sandcastle "Sandcastle" '[{"pos":[-50,12,-34],"look":[6,2,4]}]' "$SKY"
shot courtyard "Pool Courtyard" '[{"pos":[-60,15,-38],"look":[6,0,4]}]' "$SKY"
shot orrery "Orrery" '[{"pos":[-32,25,-24],"look":[2,17,2]}]' '{"sky":"#1c2440"}'
shot gearworks "Gearworks" '[{"pos":[-58,20,-48],"look":[-2,5,-10]}]' '{"sky":"#2a3040"}'
shot bedroom "Painter's Bedroom" '[{"pos":[-44,10,-36],"look":[12,12,70]}]' "$SKY"
shot moon "Lunar Bowls" '[{"pos":[-34,7,-30],"look":[40,40,300]}]' '{"sky":"#000000","ambient":0.55}'
# 1.9.21: the developers' unfinished maps, finished (spawn and landing markers left out)
NOMARK='{"sky":"#8fb8dc","skipNames":"DSR/(spawns|landing)"}'
shot strip "The Strip" '[{"pos":[-84,25,-44],"look":[12,2,6]}]' "$NOMARK"
shot prism "Prism" '[{"pos":[-52,17,-47],"look":[8,0,12]}]' "$NOMARK"
shot trinity "Trinity" '[{"pos":[-36,11,-35],"look":[8,1,9]}]' "$NOMARK"
