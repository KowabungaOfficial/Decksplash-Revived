import numpy as np, cv2, json
im = cv2.imread('/mnt/user-data/uploads/f4502320-image.png')
h, w = im.shape[:2]
mx = im.max(axis=2).astype(np.float32)
gap = 448
decks = []
for (y0, y1) in [(0, gap), (gap, h)]:
    hh = y1 - y0
    core = mx[y0 + int(hh * 0.3):y0 + int(hh * 0.7)]
    bgfrac = (core < 30).mean(axis=0)
    isgap = bgfrac > 0.85
    runs = []
    x = 0
    while x < w:
        if not isgap[x]:
            s = x
            while x < w and not isgap[x]: x += 1
            if x - s > 40: runs.append((s, x))
        else: x += 1
    for (x0, x1) in runs:
        sub = mx[y0:y1, x0:x1]
        r = (sub < 30).mean(axis=1) < 0.6
        ys = np.where(r)[0]
        decks.append([int(x0), int(y0 + ys.min()), int(x1), int(y0 + ys.max() + 1)])
print(len(decks))
for d in decks: print(d, d[2]-d[0], d[3]-d[1])
json.dump(decks, open('decks.json', 'w'))
