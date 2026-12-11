"""Deck textures (1024^2) and deck thumbnails from the upscaled catalogue crops."""
import sys, os; sys.path.insert(0, '/home/claude/work/boards')
from decks_lib import *
cv2.setNumThreads(2)
N = 1024
only = [int(a) for a in sys.argv[1:]] or list(range(25))
im, boxes = load()
rows = truck_rows_all(im, boxes)
base = cv2.resize(cv2.imread('ex_deck_arrows.png'), (N, N), interpolation=cv2.INTER_AREA)
top = cv2.imread('uvmask_top.png', 0); bot = cv2.imread('uvmask_bot.png', 0); side = cv2.imread('uvmask_side.png', 0)
ys, xs = np.nonzero(top); TX0, TX1, TY0, TY1 = xs.min(), xs.max() + 1, ys.min(), ys.max() + 1
# plain wood for the whole sheet: the stock deck's bottom (left outline) is bare maple
ys2, xs2 = np.nonzero(bot); BX0, BX1, BY0, BY1 = xs2.min(), xs2.max() + 1, ys2.min(), ys2.max() + 1
wood = base.copy()
wood_bottom = base[BY0:BY1, BX0:BX1]

def band_mask(w, h, tops):
    """Trucks as drawn on the sheet: wheels, hanger bar and the baseplate on the side toward the middle."""
    m = np.zeros((h, w), np.uint8)
    def rect(x0, x1, y0, y1): m[max(0, int(y0 * h)):min(h, int(y1 * h)), max(0, int(x0 * w)):min(w, int(x1 * w))] = 255
    for k, mid in enumerate(tops):
        rect(-0.01, 0.275, mid - 0.05, mid + 0.054); rect(0.725, 1.01, mid - 0.05, mid + 0.054)
        rect(0.16, 0.84, mid - 0.026, mid + 0.03)
        if k == 0: rect(0.33, 0.69, mid - 0.032, mid + 0.074)
        else: rect(0.33, 0.69, mid - 0.074, mid + 0.034)
    return m

def pyr_fill(img, mask):
    """Smooth membrane fill of the masked pixels (multi-scale normalised averaging)."""
    f = img.astype(np.float32); known = (mask == 0).astype(np.float32)
    levels = [(f * known[..., None], known)]
    for _ in range(8):
        a, b = levels[-1]
        if min(a.shape[:2]) < 4: break
        levels.append((cv2.pyrDown(a), cv2.pyrDown(b)))
    fill = levels[-1][0] / np.maximum(levels[-1][1][..., None], 1e-4)
    for a, b in reversed(levels[:-1]):
        up = cv2.resize(fill, (a.shape[1], a.shape[0]), interpolation=cv2.INTER_LINEAR)
        kn = a / np.maximum(b[..., None], 1e-4)
        wgt = np.clip(b * 1.5, 0, 1)[..., None]
        fill = kn * wgt + up * (1 - wgt)
    return fill

def grain(shape, amp, seed):
    rng = np.random.default_rng(seed)
    n = rng.standard_normal(shape[:2]).astype(np.float32)
    n = cv2.GaussianBlur(n, (0, 0), 1.1)
    n /= max(n.std(), 1e-4)
    big = cv2.GaussianBlur(rng.standard_normal(shape[:2]).astype(np.float32), (0, 0), 9)
    big /= max(big.std(), 1e-4)
    return (n * 0.7 + big * 0.5)[..., None] * amp

def art_for(i):
    sr = cv2.imread('sr/%02d.png' % i)
    sr = sr[4:-4, 4:-4]                       # drop the 2 px context (x2)
    h, w = sr.shape[:2]
    m = band_mask(w, h, rows[i]) | (255 - stadium(w, h, 4))
    m = cv2.dilate(m, np.ones((11, 11), np.uint8))
    fill = pyr_fill(cv2.medianBlur(sr, 9), m)      # median: shadow lines along the hole don't bleed in
    # matching grain: strength of the fine detail around the hole
    ring = cv2.dilate(m, np.ones((31, 31), np.uint8)) & ~m
    hp = sr.astype(np.float32) - cv2.GaussianBlur(sr.astype(np.float32), (0, 0), 2.0)
    amp = float(np.clip(hp[ring > 0].std() * 0.55, 1.5, 8.0))
    fill = fill + grain(sr.shape, amp, i)
    a = cv2.GaussianBlur(m, (0, 0), 3.0).astype(np.float32)[..., None] / 255
    art = np.clip(sr * (1 - a) + fill * a, 0, 255).astype(np.uint8)
    cx, cy = int(w * 0.04), int(h * 0.015)
    return art[cy:h - cy, cx:w - cx]

def unsharp(img, amt=0.6, sigma=1.2):
    bl = cv2.GaussianBlur(img, (0, 0), sigma)
    return cv2.addWeighted(img, 1 + amt, bl, -amt, 0)

def build(i):
    art = art_for(i)
    pad = 6
    W, H = (TX1 - TX0) + 2 * pad, (TY1 - TY0) + 2 * pad
    fitted = unsharp(cv2.resize(art, (W, H), interpolation=cv2.INTER_LANCZOS4))
    out = wood.copy()
    # the top outline and its rim get the art
    region = cv2.dilate(top, np.ones((9, 9), np.uint8))
    layer = out.copy()
    layer[TY0 - pad:TY1 + pad, TX0 - pad:TX1 + pad] = fitted
    a = cv2.GaussianBlur(region, (0, 0), 1.0).astype(np.float32)[..., None] / 255
    out = (layer * a + out * (1 - a)).astype(np.uint8)
    cv2.imwrite('out/board_deck_%02d.jpg' % i, out, [cv2.IMWRITE_JPEG_QUALITY, 90])
    # thumbnail: the deck lying sideways, nose left (like the stock thumbnails)
    th = cv2.rotate(art, cv2.ROTATE_90_COUNTERCLOCKWISE)
    TW, THh = 128, 34
    small = cv2.resize(th, (TW * 4, THh * 4), interpolation=cv2.INTER_AREA)
    mask = cv2.rotate(stadium(THh * 4, TW * 4, 0), cv2.ROTATE_90_COUNTERCLOCKWISE)
    mask = cv2.resize(mask, (TW * 4, THh * 4))
    small = cv2.resize(small, (TW, THh), interpolation=cv2.INTER_AREA)
    alpha = cv2.resize(mask, (TW, THh), interpolation=cv2.INTER_AREA)
    tile = np.zeros((64, 128, 4), np.uint8)
    y0 = (64 - THh) // 2
    tile[y0:y0 + THh, :, :3] = small; tile[y0:y0 + THh, :, 3] = alpha
    cv2.imwrite('out/thumb_deck_%02d.png' % i, tile)

for i in only:
    if not os.path.exists('sr/%02d.png' % i): print('skip', i); continue
    build(i); print('deck', i, flush=True)
