"""Thumbnail atlas: a row per item (25 rows of 64 px), columns deck / truck / wheel (128 px each). Ships as a JPG
(colour) and a PNG (alpha) - see Boards.Atlas()."""
import cv2, numpy as np, sys
src = sys.argv[1] if len(sys.argv) > 1 else 'out2'
tw = np.load(src + '/thumbs_tw.npy')
rows = []
for i in range(25):
    d = cv2.imread('out/thumb_deck_%02d.png' % i, cv2.IMREAD_UNCHANGED)
    t, w = tw[0][i], tw[1][i]
    rows.append(np.hstack([d, t, w]))
atlas = np.vstack(rows)

def bleed(tile):
    """Colour the see-through pixels with the nearest visible colour, so filtering never pulls in black edges."""
    a = tile[..., 3]
    known = (a > 8).astype(np.uint8)
    if known.all() or not known.any(): return tile
    _, labels = cv2.distanceTransformWithLabels(1 - known, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    ys, xs = np.nonzero(known)
    lut = np.zeros((labels.max() + 1, 3), np.uint8)
    lab_known = labels[ys, xs]
    lut[lab_known] = tile[ys, xs, :3]
    out = tile.copy()
    m = known == 0
    out[m, :3] = lut[labels[m]]
    return out

for r in range(25):
    for c in range(3):
        y, x = r * 64, c * 128
        atlas[y:y + 64, x:x + 128] = bleed(atlas[y:y + 64, x:x + 128])
print(atlas.shape)
cv2.imwrite(src + '/board_thumbs.jpg', atlas[..., :3], [cv2.IMWRITE_JPEG_QUALITY, 92])
cv2.imwrite(src + '/board_thumbs_a.png', atlas[..., 3])
