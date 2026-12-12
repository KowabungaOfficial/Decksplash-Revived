# Heights of The Strip's solid surfaces along a few lines (from the extracted colliders).
import sys, pickle
import numpy as np
d = pickle.load(open(sys.argv[1], 'rb'))
tris = np.concatenate(d['collide'])
def ground(x, z, ymax=40):
    best = None
    for t in tris:
        a, b, c = t
        mnx, mxx = min(a[0], b[0], c[0]), max(a[0], b[0], c[0]); mnz, mxz = min(a[2], b[2], c[2]), max(a[2], b[2], c[2])
        if x < mnx or x > mxx or z < mnz or z > mxz: continue
        den = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
        if abs(den) < 1e-9: continue
        l1 = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / den
        l2 = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / den
        l3 = 1 - l1 - l2
        if min(l1, l2, l3) < -1e-4: continue
        y = l1 * a[1] + l2 * b[1] + l3 * c[1]
        if y < ymax and (best is None or y > best): best = y
    return best
for z in [0, 3, 6.5, 10]:
    print('z=%5.1f ' % z + ' '.join('%5s' % ('-' if ground(x, z, 12) is None else '%.1f' % ground(x, z, 12)) for x in range(-66, 67, 4)))
print('x:     ' + ' '.join('%5d' % x for x in range(-66, 67, 4)))
