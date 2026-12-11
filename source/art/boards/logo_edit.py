"""Replaces the real brand logos on eight of the decks with original emblems drawn in the same flat/glossy style.
Reads sr_orig/XX.png (the 2x upscaled crops), writes sr/XX.png; build_decks.py then makes the textures."""
import sys, math
sys.path.insert(0, '/home/claude/work/boards')
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFilter
from logo_masks import mask_for

SS = 4   # supersampling for drawing

def pyr_fill(img, mask):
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

def grunge(shape, seed):
    """Synthetic wear for filled areas: fine grain, blotches, dark specks and thin scratches (no copied structure)."""
    h, w = shape[:2]
    rng = np.random.default_rng(seed)
    fine = cv2.GaussianBlur(rng.standard_normal((h, w)).astype(np.float32), (0, 0), 0.8)
    blot = cv2.GaussianBlur(rng.standard_normal((h, w)).astype(np.float32), (0, 0), 6.0)
    g = fine / max(fine.std(), 1e-4) * 0.6 + blot / max(blot.std(), 1e-4) * 0.5
    specks = np.zeros((h, w), np.float32)
    for _ in range(int(h * w / 900)):
        x, y = int(rng.random() * w), int(rng.random() * h)
        cv2.circle(specks, (x, y), int(rng.integers(1, 3)), 1.0, -1, cv2.LINE_AA)
    for _ in range(int(h * w / 9000)):
        x, y = rng.random() * w, rng.random() * h; a = rng.random() * math.pi; L = 8 + rng.random() * 30
        cv2.line(specks, (int(x), int(y)), (int(x + math.cos(a) * L), int(y + math.sin(a) * L)), 0.7, 1, cv2.LINE_AA)
    return g - specks * 2.2

def clean(im, mask, seed, bright=False):
    """Paint the logo out: colours carried in smoothly from the surroundings, then the deck's kind of wear on top
    (synthetic, at the strength measured around the hole), so the area reads as part of the same print."""
    ring = cv2.dilate(mask, np.ones((25, 25), np.uint8)) & ~mask
    if bright:
        # paper: its typical (upper-middle) tone with the surroundings' slow shading, not the average of its grime
        tone = np.percentile(im[ring > 0].astype(np.float32), 70, axis=0)
        slow = pyr_fill(cv2.medianBlur(im, 15), mask)
        fill = tone + (slow - slow[mask > 0].mean(axis=0)) * 0.5
    else:
        fill = pyr_fill(cv2.medianBlur(im, 5), mask)
    hp = im.astype(np.float32) - cv2.GaussianBlur(im.astype(np.float32), (0, 0), 2.0)
    amp = float(np.clip(np.median(np.abs(hp[ring > 0])) * 1.6, 1.5, 14.0))
    g = grunge(im.shape, seed)
    fill = fill * (1 + g[..., None] * amp / 255.0 * 1.2)
    a = cv2.GaussianBlur(mask, (0, 0), 2.0).astype(np.float32)[..., None] / 255
    return np.clip(im * (1 - a) + fill * a, 0, 255).astype(np.uint8)

def paintify(layer, seed, wear=0.12, soft=0.55):
    """Make a drawn emblem sit in the print: the same softness as the upscaled art, uneven ink and a little wear."""
    out = layer.copy()
    a = out[..., 3]
    out[..., 3] = cv2.GaussianBlur(a, (0, 0), soft)
    out[..., :3] = cv2.GaussianBlur(out[..., :3], (0, 0), soft * 0.8)
    g = grunge(a.shape, seed)
    out[..., :3] = np.clip(out[..., :3] * (1 + g[..., None] * 0.035), 0, 255)
    rng = np.random.default_rng(seed + 1)
    chips = (rng.random(a.shape) > 1 - wear * 0.02).astype(np.float32)
    chips = cv2.GaussianBlur(cv2.dilate(chips, np.ones((2, 2), np.uint8)), (0, 0), 0.6)
    out[..., 3] = np.clip(out[..., 3] * (1 - chips * 0.85), 0, 255)
    # a soft inner shade along the edges, like printed ink with depth
    edge = cv2.GaussianBlur(out[..., 3], (0, 0), 3.0)
    inner = np.clip((out[..., 3] - edge) / 255.0, 0, 1)
    out[..., :3] = np.clip(out[..., :3] * (1 - inner[..., None] * 0.25), 0, 255)
    return out

class Layer:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.img = Image.new('RGBA', (w * SS, h * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)
    def S(self, pts): return [(x * SS, y * SS) for x, y in pts]
    def poly(self, pts, fill, outline=None, width=0):
        self.d.polygon(self.S(pts), fill=fill, outline=outline, width=int(width * SS) if width else 0)
    def ell(self, cx, cy, rx, ry, fill, outline=None, width=0):
        self.d.ellipse([(cx - rx) * SS, (cy - ry) * SS, (cx + rx) * SS, (cy + ry) * SS], fill=fill, outline=outline, width=int(width * SS) if width else 0)
    def line(self, pts, fill, width):
        self.d.line(self.S(pts), fill=fill, width=max(1, int(width * SS)), joint='curve')
    def done(self, blur=0.0):
        im = self.img.resize((self.w, self.h), Image.LANCZOS)
        if blur: im = im.filter(ImageFilter.GaussianBlur(blur))
        return np.array(im).astype(np.float32)

_seed = [900]
def over(base, layer_rgba, raw=False):
    """Alpha-composite an RGBA float layer (PIL RGB order) onto a BGR uint8 image (in the print's style unless raw)."""
    if not raw:
        _seed[0] += 7
        layer_rgba = paintify(layer_rgba, _seed[0])
    a = layer_rgba[..., 3:4] / 255
    rgb = layer_rgba[..., :3][..., ::-1]
    return np.clip(base * (1 - a) + rgb * a, 0, 255).astype(np.uint8)

def shadow(base, layer_rgba, dx=2.5, dy=3.5, blur=3.0, strength=0.55):
    a = layer_rgba[..., 3] / 255
    M = np.float32([[1, 0, dx], [0, 1, dy]])
    sh = cv2.warpAffine(a, M, (a.shape[1], a.shape[0]))
    sh = cv2.GaussianBlur(sh, (0, 0), blur) * strength
    return np.clip(base * (1 - sh[..., None]), 0, 255).astype(np.uint8)

def rot(pts, cx, cy, deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return [(cx + (x - cx) * c - (y - cy) * s, cy + (x - cx) * s + (y - cy) * c) for x, y in pts]

def stadium(cx, cy, hw, hl, n=24):
    """Board outline (top view): half width hw, half length hl (along y)."""
    pts = []
    r = hw
    for i in range(n + 1):
        a = math.pi + math.pi * i / n
        pts.append((cx + r * math.cos(a), cy - (hl - r) + r * math.sin(a)))
    for i in range(n + 1):
        a = math.pi * i / n
        pts.append((cx + r * math.cos(a), cy + (hl - r) + r * math.sin(a)))
    return pts

def gradient_fill(layer_rgba, top_rgb, bot_rgb, y0, y1):
    """Recolour the opaque part of a layer with a vertical gradient (keeps alpha)."""
    h = layer_rgba.shape[0]
    t = np.clip((np.arange(h) - y0) / max(1, y1 - y0), 0, 1)[:, None, None]
    col = np.array(top_rgb, np.float32) * (1 - t) + np.array(bot_rgb, np.float32) * t
    out = layer_rgba.copy(); out[..., :3] = col
    return out

# --------------------------------------------------------------------------------------------
def deck0(im):
    """Skate Windows: a round porthole window with cracked, glowing glass."""
    h, w = im.shape[:2]
    cx, cy, R = w / 2, 444, 100
    L = Layer(w, h)
    L.ell(cx, cy, R, R, (22, 46, 120, 255))                       # dark frame
    L.ell(cx, cy, R - 4, R - 4, (120, 170, 230, 255))              # bright frame edge
    L.ell(cx, cy, R - 9, R - 9, (40, 80, 170, 255))
    frame = L.done()
    im = shadow(im, frame, 3, 4, 4, 0.6)
    im = over(im, frame)
    # glass: radial glow from the impact point
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    ix, iy = cx + 32, cy + 22
    d = np.hypot(xx - ix, yy - iy) / (R * 1.3)
    glass = np.clip(1 - d, 0, 1)
    col = np.stack([np.full_like(d, 1.0), 0.75 + 0.25 * glass, 0.35 + 0.65 * glass], -1)      # BGR: blue -> white
    base_b = np.array([225, 120, 20], np.float32)
    mid = np.array([255, 200, 90], np.float32)
    g1 = glass[..., None]
    rgb = base_b * (1 - g1) ** 2 + mid * 2 * g1 * (1 - g1) + np.array([255, 252, 245], np.float32) * g1 ** 2
    inside = (np.hypot(xx - cx, yy - cy) < R - 12).astype(np.float32)
    inside = cv2.GaussianBlur(inside, (0, 0), 0.7)
    im = np.clip(im * (1 - inside[..., None]) + rgb * inside[..., None], 0, 255).astype(np.uint8)
    # bolts round the frame
    B = Layer(w, h)
    for k in range(12):
        a = 2 * math.pi * k / 12
        bx, by = cx + math.cos(a) * (R - 5), cy + math.sin(a) * (R - 5)
        B.ell(bx, by, 3.2, 3.2, (200, 220, 245, 255), (20, 40, 100, 255), 0.8)
    im = over(im, B.done())
    # cracks: white jagged lines radiating from the impact, a few rings
    C = Layer(w, h)
    rng = np.random.default_rng(5)
    for k in range(11):
        a = 2 * math.pi * k / 11 + rng.random() * 0.3
        pts = [(ix, iy)]; x, y = ix, iy
        seg = 7 + rng.integers(4)
        for s in range(seg):
            a += (rng.random() - 0.5) * 0.5
            step = 9 + rng.random() * 10
            x, y = x + math.cos(a) * step, y + math.sin(a) * step
            if math.hypot(x - cx, y - cy) > R - 13: break
            pts.append((x, y))
        C.line(pts, (255, 255, 255, 240), 1.9)
    for rr in (11, 24):
        arc = [(ix + math.cos(t) * rr * (0.9 + 0.2 * rng.random()), iy + math.sin(t) * rr * (0.9 + 0.2 * rng.random())) for t in np.linspace(0, 2 * math.pi, 14)]
        C.line(arc, (255, 255, 255, 200), 1.0)
    C.ell(ix, iy, 5, 5, (20, 30, 70, 255))
    cr = C.done()
    mask_in = (np.hypot(xx - cx, yy - cy) < R - 12)[..., None]
    cr = cr * mask_in
    im = over(im, cr)
    # glass glint
    G = Layer(w, h)
    G.poly([(cx - 70, cy - 30), (cx - 55, cy - 55), (cx - 20, cy - 75), (cx - 30, cy - 60), (cx - 52, cy - 38)], (255, 255, 255, 120))
    im = over(im, G.done(0.8))
    return im

def rrect(L, x0, y0, x1, y1, r, col):
    L.d.rounded_rectangle([x0 * SS, y0 * SS, x1 * SS, y1 * SS], radius=r * SS, fill=col)

def deck1(im):
    """MicroOof: one flat orange app-style tile, the same footprint as the old emblem, with a white skateboard
    snapped in two on it."""
    h, w = im.shape[:2]
    x0, y0, x1, y1 = 53, 231, 223, 401
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2 + 8
    T = Layer(w, h)
    rrect(T, x0, y0, x1, y1, 18, (242, 106, 34, 255))
    tile = T.done()
    tile = gradient_fill(tile, (250, 122, 44), (228, 92, 24), y0, y1)
    im = over(im, tile)
    white = (250, 250, 246, 255)
    L = Layer(w, h)
    def half(sgn, ang, ox, oy):
        ex = sgn * 56
        pts = [(ex, -11), (sgn * 3, -11), (sgn * -4, -6), (sgn * 3, 0), (sgn * -5, 5), (sgn * 2, 11), (ex, 11)]
        P = rot([(cx + ox + x, cy + oy + y) for x, y in pts], cx + ox, cy + oy, ang)
        L.poly(P, white)
        a = math.radians(ang)
        L.ell(cx + ox + ex * math.cos(a), cy + oy + ex * math.sin(a), 11, 11, white)
        tx = sgn * 36
        bx, by = cx + ox + tx * math.cos(a) - 16 * math.sin(a), cy + oy + tx * math.sin(a) + 16 * math.cos(a)
        L.poly(rot([(bx - 15, by - 3), (bx + 15, by - 3), (bx + 15, by + 3), (bx - 15, by + 3)], bx, by, ang), white)
        for s_ in (-13, 13):
            wx, wy = bx + s_ * math.cos(a) - 7 * math.sin(a), by + s_ * math.sin(a) + 7 * math.cos(a)
            L.ell(wx, wy, 8, 8, white)
    half(-1, -16, -6, -4)
    half(1, 18, 6, 4)
    for dx, dy in ((-6, -44), (5, -47), (16, -39), (-17, -36)):
        L.line([(cx + dx * 0.4, cy - 19 + dy * 0.15), (cx + dx, cy + dy)], white, 3.4)
    im = over(im, L.done())
    # wheel hubs punched back to the tile colour
    H = Layer(w, h)
    for sgn, ang, ox, oy in ((-1, -16, -6, -4), (1, 18, 6, 4)):
        a = math.radians(ang); tx = sgn * 36
        bx, by = cx + ox + tx * math.cos(a) - 16 * math.sin(a), cy + oy + tx * math.sin(a) + 16 * math.cos(a)
        for s_ in (-13, 13):
            wx, wy = bx + s_ * math.cos(a) - 7 * math.sin(a), by + s_ * math.sin(a) + 7 * math.cos(a)
            H.ell(wx, wy, 3, 3, (236, 100, 30, 255))
    im = over(im, H.done())
    return im

def deck3(im):
    """McKickflip's: a golden skateboard mid-flip with motion arcs."""
    h, w = im.shape[:2]
    cx, cy = w / 2, 254
    L = Layer(w, h)
    gold_d = (214, 140, 10, 255)
    deck = [(-76, -10), (76, -10), (88, -22), (96, -20), (84, 6), (-84, 6), (-96, -20), (-88, -22)]
    pts = rot([(cx + x, cy + y) for x, y in deck], cx, cy, -16)
    L.poly(pts, (255, 200, 30, 255))
    a = math.radians(-16)
    for tx in (-52, 52):
        bx, by = cx + tx * math.cos(a) - 11 * math.sin(a), cy + tx * math.sin(a) + 11 * math.cos(a)
        L.poly(rot([(bx - 16, by - 3), (bx + 16, by - 3), (bx + 16, by + 5), (bx - 16, by + 5)], bx, by, -16), gold_d)
        for s_ in (-13, 13):
            wx, wy = bx + s_ * math.cos(a) - 10 * math.sin(a), by + s_ * math.sin(a) + 10 * math.cos(a)
            L.ell(wx, wy, 9.5, 9.5, (255, 214, 70, 255)); L.ell(wx, wy, 3.5, 3.5, gold_d)
    board = L.done()
    board = gradient_fill(board, (255, 218, 70), (236, 150, 8), cy - 45, cy + 40)
    im = shadow(im, board, 3, 4, 3, 0.5)
    im = over(im, board)
    A = Layer(w, h)
    for r, a0, a1, wd in ((104, 196, 292, 7), (118, 206, 274, 4.5), (104, 16, 112, 7), (118, 26, 94, 4.5)):
        arc = [(cx + math.cos(math.radians(t)) * r, cy + math.sin(math.radians(t)) * r * 0.5) for t in np.linspace(a0, a1, 28)]
        A.line(arc, (255, 205, 40, 255), wd)
    im = over(im, A.done())
    return im

def paw(L, cx, cy, s, col):
    """Raccoon paw print: palm pad and five slender toes with claw tips."""
    L.ell(cx, cy + 6 * s, 15 * s, 12 * s, col)
    L.poly([(cx - 15 * s, cy + 6 * s), (cx + 15 * s, cy + 6 * s), (cx + 9 * s, cy + 18 * s), (cx - 9 * s, cy + 18 * s)], col)
    for k, ang in enumerate((-62, -30, 0, 30, 62)):
        a = math.radians(ang - 90)
        r = 23 * s if k in (1, 2, 3) else 20 * s
        tx, ty = cx + math.cos(a) * r, cy + math.sin(a) * r
        L.ell(tx, ty, 5.2 * s, 7.6 * s, col)
        ex, ey = cx + math.cos(a) * (r + 12 * s), cy + math.sin(a) * (r + 12 * s)
        L.poly([(tx + math.cos(a + 1.57) * 2.4 * s, ty + math.sin(a + 1.57) * 2.4 * s), (ex, ey), (tx - math.cos(a + 1.57) * 2.4 * s, ty - math.sin(a + 1.57) * 2.4 * s)], col)

def deck9(im):
    """Mobster Energy: a neon-green raccoon paw print (and the same on the cans)."""
    h, w = im.shape[:2]
    neon = (140, 255, 40, 255)
    # main emblem
    L = Layer(w, h)
    paw(L, w / 2 - 4, 262, 2.05, neon)
    p = L.done()
    glow = cv2.GaussianBlur(p[..., 3], (0, 0), 6) / 255 * 0.8
    im = np.clip(im + glow[..., None] * np.array([20, 210, 90], np.float32), 0, 255).astype(np.uint8)
    p = gradient_fill(p, (210, 255, 90), (60, 200, 20), 200, 330)
    im = over(im, p)
    # drips under the pad
    D = Layer(w, h)
    for dx, ln in ((-14, 22), (2, 34), (16, 16)):
        D.line([(w / 2 - 4 + dx, 296), (w / 2 - 4 + dx, 296 + ln)], (90, 220, 30, 255), 3.6)
        D.ell(w / 2 - 4 + dx, 296 + ln, 2.6, 3.2, (90, 220, 30, 255))
    im = over(im, D.done())
    # cans
    C = Layer(w, h)
    paw(C, 68, 668, 0.95, neon)
    paw(C, 219, 632, 0.95, neon)
    im = over(im, C.done())
    return im

def deck12(im):
    """SkateStation 5: a glossy navy skateboard emblem with a white rim, tilted."""
    h, w = im.shape[:2]
    cx, cy = w / 2 + 2, 258
    L = Layer(w, h)
    rim = rot(stadium(cx, cy, 30, 70), cx, cy, 38)
    L.poly(rim, (255, 255, 255, 255))
    body = rot(stadium(cx, cy, 24, 64), cx, cy, 38)
    L.poly(body, (18, 30, 72, 255))
    # truck bolts (four dots near each end) and a wheel peeking out at each corner
    a = math.radians(38)
    for t in (-42, 42):
        bx, by = cx - t * math.sin(a), cy + t * math.cos(a)
        for ox in (-6, 6):
            for oy in (-3.5, 3.5):
                px = bx + ox * math.cos(a) - oy * math.sin(a); py = by + ox * math.sin(a) + oy * math.cos(a)
                L.ell(px, py, 2.2, 2.2, (170, 185, 220, 255))
        for s in (-32, 32):
            wx, wy = bx + s * math.cos(a), by + s * math.sin(a)
            L.ell(wx, wy, 10, 10, (255, 255, 255, 255)); L.ell(wx, wy, 7.5, 7.5, (18, 30, 72, 255))
    e = L.done()
    im = shadow(im, e, 2, 3, 2.5, 0.35)
    im = over(im, e)
    # gloss
    G = Layer(w, h)
    G.poly(rot(stadium(cx - 8, cy - 5, 7, 48), cx - 8, cy - 5, 38), (255, 255, 255, 55))
    im = over(im, G.done(1.0))
    return im

def deck13(im):
    """XBrick: a glossy green brick block emblem (no sphere, no letter)."""
    h, w = im.shape[:2]
    cx, cy = w / 2 - 6, 226
    L = Layer(w, h)
    top = [(cx - 44, cy - 18), (cx + 4, cy - 38), (cx + 48, cy - 22), (cx, cy - 2)]
    front = [(cx - 44, cy - 18), (cx, cy - 2), (cx, cy + 40), (cx - 44, cy + 22)]
    side = [(cx, cy - 2), (cx + 48, cy - 22), (cx + 48, cy + 20), (cx, cy + 40)]
    L.poly(front, (80, 200, 20, 255)); L.poly(side, (50, 150, 10, 255)); L.poly(top, (160, 240, 70, 255))
    blk = L.done()
    glow = cv2.GaussianBlur(blk[..., 3], (0, 0), 7) / 255 * 0.6
    im = np.clip(im + glow[..., None] * np.array([10, 160, 60], np.float32), 0, 255).astype(np.uint8)
    im = over(im, blk)
    # mortar lines (running bond) on the two visible faces
    M = Layer(w, h)
    mort = (20, 60, 10, 255)
    for k in (1, 2):                       # horizontal courses
        f = k / 3
        M.line([(cx - 44, cy - 18 + 40 * f), (cx, cy - 2 + 42 * f)], mort, 1.6)
        M.line([(cx, cy - 2 + 42 * f), (cx + 48, cy - 22 + 42 * f)], mort, 1.6)
    for f0, f1, u in ((0, 1 / 3, 0.5), (1 / 3, 2 / 3, 0.2), (1 / 3, 2 / 3, 0.75), (2 / 3, 1, 0.5)):
        x = cx - 44 + 44 * u; y0 = cy - 18 + 16 * u
        M.line([(x, y0 + 40 * f0 + 1), (x, y0 + 40 * f1 - 1)], mort, 1.4)
        x2 = cx + 48 * u; y2 = cy - 2 - 20 * u
        M.line([(x2, y2 + 42 * f0 + 1), (x2, y2 + 42 * f1 - 1)], mort, 1.4)
    M.line([(cx - 44, cy - 18), (cx + 4, cy - 38), (cx + 48, cy - 22), (cx + 48, cy + 20), (cx, cy + 40), (cx - 44, cy + 22), (cx - 44, cy - 18)], (15, 40, 8, 255), 1.4)
    M.line([(cx - 44, cy - 18), (cx, cy - 2), (cx + 48, cy - 22)], (230, 255, 190, 200), 1.0)
    M.line([(cx, cy - 2), (cx, cy + 40)], (15, 40, 8, 255), 1.2)
    im = over(im, M.done())
    return im

def deck18(im):
    """Skaterim: a silver heraldic shield with a skateboard and two small wings."""
    h, w = im.shape[:2]
    cx, cy = w / 2 - 1, 176
    L = Layer(w, h)
    shield = [(cx - 22, cy - 34), (cx + 22, cy - 34), (cx + 22, cy + 6), (cx + 14, cy + 26), (cx, cy + 40), (cx - 14, cy + 26), (cx - 22, cy + 6)]
    L.poly(shield, (205, 210, 218, 255))
    inner = [(cx - 17, cy - 29), (cx + 17, cy - 29), (cx + 17, cy + 4), (cx + 11, cy + 21), (cx, cy + 33), (cx - 11, cy + 21), (cx - 17, cy + 4)]
    L.poly(inner, (40, 44, 52, 255))
    L.poly(stadium(cx, cy, 6, 26), (215, 220, 228, 255))                        # the deck
    for t in (-15, 15):
        L.ell(cx - 8, cy + t, 2.6, 2.6, (215, 220, 228, 255)); L.ell(cx + 8, cy + t, 2.6, 2.6, (215, 220, 228, 255))
    for sgn in (-1, 1):                                                        # wings
        wing = [(cx + sgn * 22, cy - 26), (cx + sgn * 40, cy - 38), (cx + sgn * 36, cy - 28), (cx + sgn * 44, cy - 26), (cx + sgn * 36, cy - 18), (cx + sgn * 40, cy - 12), (cx + sgn * 22, cy - 12)]
        L.poly(wing, (195, 200, 210, 255))
    e = L.done()
    e = gradient_fill(e, (240, 242, 246), (140, 146, 156), cy - 40, cy + 40) * (e[..., 3:4] > 0) + e * 0
    e[..., 3] = L.done()[..., 3]
    # keep the dark inner field dark
    I = Layer(w, h); I.poly(inner, (40, 44, 52, 255)); inner_l = I.done()
    D = Layer(w, h); D.poly(stadium(cx, cy, 6, 26), (220, 224, 232, 255))
    for t in (-15, 15):
        D.ell(cx - 8, cy + t, 2.6, 2.6, (220, 224, 232, 255)); D.ell(cx + 8, cy + t, 2.6, 2.6, (220, 224, 232, 255))
    deck_l = D.done()
    im = shadow(im, e, 2, 3, 2.5, 0.5)
    im = over(im, e); im = over(im, inner_l); im = over(im, deck_l)
    return im

def pear_outline(cx, top, bottom, r_top, r_bot, n=120):
    """A pear silhouette: narrow rounded neck, waist, full round base."""
    H = bottom - top
    def ss(a, b, x):
        t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
    R = []
    for k in range(n + 1):
        t = k / n
        neck = r_top * math.sqrt(max(0, 1 - ((t - 0.2) / 0.2) ** 2)) if t < 0.2 else r_top * (1 - 0.18 * ss(0.2, 0.42, t))
        neck *= 1 - ss(0.55, 0.85, t)
        body = r_bot * math.sqrt(max(0, 1 - ((t - 0.66) / 0.34) ** 2))
        r = (neck ** 6 + body ** 6) ** (1 / 6)
        R.append((top + H * t, r))
    return [(cx + r, y) for y, r in R] + [(cx - r, y) for y, r in reversed(R)]

def brushed_fill(im, mask):
    """Brushed metal runs vertically: fill each column between the rows just above and below the hole."""
    out = im.astype(np.float32).copy()
    h, w = mask.shape
    for x in range(w):
        col = np.nonzero(mask[:, x])[0]
        if len(col) == 0: continue
        y0, y1 = col.min() - 1, col.max() + 1
        if y0 < 0 or y1 >= h: continue
        a = np.median(out[max(0, y0 - 10):max(1, y0 - 3), x], 0); b = np.median(out[min(h - 1, y1 + 3):min(h, y1 + 11), x], 0)
        t = ((np.arange(y0 + 1, y1) - y0) / (y1 - y0))[:, None]
        out[y0 + 1:y1, x] = a * (1 - t) + b * t
    # streak detail: vertical noise, like the surrounding metal
    rng = np.random.default_rng(22)
    n = cv2.GaussianBlur(rng.standard_normal((h, w)).astype(np.float32), (0, 0), sigmaX=0.7, sigmaY=12)
    n /= max(n.std(), 1e-4)
    out += (mask > 0)[..., None] * n[..., None] * 7
    soft = cv2.GaussianBlur(mask, (0, 0), 1.2).astype(np.float32)[..., None] / 255
    return np.clip(im * (1 - soft) + out * soft, 0, 255).astype(np.uint8)

def deck14(im):
    """Nintendon't: only the (R) mark goes."""
    return im

EDITS = {0: deck0, 1: deck1, 3: deck3, 9: deck9, 12: deck12, 13: deck13, 14: deck14, 18: deck18}

if __name__ == '__main__':
    which = [int(a) for a in sys.argv[1:]] or list(EDITS)
    for i in which:
        im = cv2.imread('/home/claude/work/boards/sr_orig/%02d.png' % i)
        m = mask_for(i, im)
        out = clean(im, m, 500 + i, bright=i in (1, 12))
        out = EDITS[i](out)
        cv2.imwrite('/home/claude/work/boards/sr/%02d.png' % i, out)
        print('edited', i)
