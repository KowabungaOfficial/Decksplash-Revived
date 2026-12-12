# What The Strip's whitebox scene (level8) holds: gameplay objects and their scripts.
import sys, os, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from sceneinfo import analyze
info = analyze('level8'); T, G, W = info['T'], info['G'], info['W']
def path(gp):
    parts = []; tp = G[gp]['transform']
    while tp and tp in T:
        g = G.get(T[tp]['go']); parts.append(g['name'] if g else '?'); fa = T[tp]['father']; tp = fa if fa in T else None
    return '/'.join(reversed(parts))
rows = []
for gp, g in G.items():
    p = path(gp)
    scripts = [c[0] for c in g['comps'] if c[0] not in ('Transform', 'MeshFilter', 'MeshRenderer', 'ext')]
    pos = W[g['transform']][:3, 3] if g['transform'] in W else None
    rows.append((p, g['active'], g['layer'], g['tag'], scripts, None if pos is None else np.round(pos, 2).tolist()))
rows.sort()
want = sys.argv[1] if len(sys.argv) > 1 else ''
for r in rows:
    if want and want not in r[0]: continue
    print(r)
