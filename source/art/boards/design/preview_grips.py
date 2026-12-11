import sys, numpy as np, cv2
sys.path.insert(0, '.')
import grips
ids = [int(a) for a in sys.argv[1:]] or list(range(25))
tiles = []
for i in ids:
    g = grips.render(i)
    tiles.append(np.pad(cv2.resize(g, (g.shape[1] // 3, g.shape[0] // 3), interpolation=cv2.INTER_AREA), ((4, 4), (4, 4), (0, 0)), constant_values=255))
cv2.imwrite('/home/claude/work/verify/grips_%s.png' % ('all' if len(ids) == 25 else '_'.join(map(str, ids))), np.hstack(tiles))
