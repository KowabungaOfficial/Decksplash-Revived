# Bake, per yaw (V2.Dir convention: x = sin, z = cos), where the sand fill around the Beach maps ends:
#   rEnd = first distance past the island's edge where the island surface is at least LEVEL high, plus MARGIN
#   hEnd = the island's lowest height over [rEnd - MARGIN, rEnd] minus SINK (so the fill's edge hides under the island)
import numpy as np, math, sys
he = np.load(sys.argv[1]); RES = 0.25; X0 = -75; Z0 = -75
H, W = he.shape
LEVEL, MARGIN, SINK = 2.95, 0.7, 0.06
def h_at(x, z):
    i = int((x - X0) / RES); j = int((z - Z0) / RES)
    return he[j, i] if (0 <= i < W and 0 <= j < H) else -1e9
vals = []
for yaw in range(360):
    a = math.radians(yaw); dx, dz = math.sin(a), math.cos(a)
    r = 34.0
    while r < 70 and h_at(dx * r, dz * r) < -0.95: r += 0.05
    rim = r
    r2 = rim
    while r2 < rim + 12 and h_at(dx * r2, dz * r2) < LEVEL: r2 += 0.05
    if r2 >= rim + 12: r2 = rim + 1.0
    rend = r2 + MARGIN
    hs = [h_at(dx * q, dz * q) for q in np.arange(r2, rend + 0.01, 0.1)]
    hend = min(hs) - SINK
    vals.append((rend, hend))
s = ';'.join('%.2f,%.2f' % v for v in vals)
open(sys.argv[2], 'w').write(s)
print(len(s), 'chars; rEnd range %.1f-%.1f, hEnd range %.2f-%.2f' % (min(v[0] for v in vals), max(v[0] for v in vals), min(v[1] for v in vals), max(v[1] for v in vals)))
print([ (i,v) for i,v in enumerate(vals) if v[1] < 2.7])
