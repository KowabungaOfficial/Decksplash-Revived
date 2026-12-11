# Decksplash Revived 1.9 - textures for the Painter's Bedroom and the Moon.
# Same output layout as make_textures.py: res/tex_<name>.jpg (albedo) + res/tex_<name>_n.png (DXT5nm-style normal map).
# Tiling textures wrap seamlessly; the pictures (paintings, stars, Earth) are single images mapped once (Mpr 1).
import os, sys, math
import numpy as np
import cv2
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'res')
cv2.setNumThreads(2)

def hexrgb(h):
    h = h.lstrip('#'); return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)], np.float32)

# ---------------- noise (wrapping) ----------------
def lattice(size, cells, seed, cy=None):
    cx, cy = cells, cy or cells
    r = np.random.default_rng(seed)
    g = r.random((cy, cx)).astype(np.float32)
    def axis(n, c):
        t = np.arange(n) * c / n
        i0 = np.floor(t).astype(int) % c
        f = (t - np.floor(t)).astype(np.float32); f = f * f * (3 - 2 * f)
        return i0, (i0 + 1) % c, f
    if isinstance(size, tuple): h, w = size
    else: h = w = size
    xi0, xi1, fx = axis(w, cx); yi0, yi1, fy = axis(h, cy)
    a = g[yi0][:, xi0] * (1 - fx)[None, :] + g[yi0][:, xi1] * fx[None, :]
    b = g[yi1][:, xi0] * (1 - fx)[None, :] + g[yi1][:, xi1] * fx[None, :]
    return a * (1 - fy)[:, None] + b * fy[:, None]

def fbm(size, base, octaves, seed, gain=0.5, aspect=1):
    if isinstance(size, tuple): h, w = size
    else: h = w = size
    out = np.zeros((h, w), np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        c = base * (2 ** o)
        if c > min(h, w): break
        out += amp * lattice((h, w), c * aspect, seed + o * 17, c); tot += amp; amp *= gain
    return out / tot

def colorize(t, stops):
    out = np.zeros(t.shape + (3,), np.float32)
    ps = [p for p, _ in stops]; cs = [hexrgb(c) for _, c in stops]
    tt = np.clip(t, ps[0], ps[-1])
    for i in range(len(stops) - 1):
        a, b = ps[i], ps[i + 1]
        m = (tt >= a) & (tt <= b)
        f = np.clip((tt - a) / max(1e-6, b - a), 0, 1)[..., None]
        out[m] = (cs[i] * (1 - f) + cs[i + 1] * f)[m]
    return out

def mix(a, b, t):
    t = t[..., None] if np.ndim(t) == 2 else t
    return a * (1 - t) + b * t

def wrap_blur(a, sigma):
    if sigma <= 0: return a
    p = int(math.ceil(sigma * 3)) + 1
    pad = [(p, p), (p, p)] + [(0, 0)] * (a.ndim - 2)
    b = cv2.GaussianBlur(np.pad(a, pad, mode='wrap'), (0, 0), sigma)
    return b[p:-p, p:-p]

def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    nx, ny, nz = -dx, dy, np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    X = np.clip((nx / l * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)
    Y = np.clip((ny / l * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)
    return np.dstack([Y, Y, Y, X])

def save(name, rgb, height=None, strength=4.0, nsize=512, quality=90):
    rgb = np.clip(rgb, 0, 1)
    Image.fromarray((rgb * 255 + 0.5).astype(np.uint8), 'RGB').save(os.path.join(OUT, 'tex_' + name + '.jpg'), quality=quality, subsampling=0)
    if height is not None:
        h = height.astype(np.float32)
        if h.shape[0] != nsize:
            f = nsize / h.shape[0]
            h = cv2.resize(h, (int(round(h.shape[1] * f)), nsize), interpolation=cv2.INTER_AREA)
            strength = strength * f
        Image.fromarray(normal_from_height(h, strength), 'RGBA').save(os.path.join(OUT, 'tex_' + name + '_n.png'))
    print('  ', name, rgb.shape[1], 'x', rgb.shape[0])

# ---------------- drawing on a wrapping canvas ----------------
class Canvas:
    """Float RGB + height layers; shapes drawn at 9 offsets so they wrap around the tile edges."""
    def __init__(self, w, h, rgb, height=None):
        self.w, self.h = w, h
        self.rgb = np.ones((h, w, 3), np.float32) * rgb if np.ndim(rgb) == 1 else rgb.astype(np.float32)
        self.ht = np.zeros((h, w), np.float32) if height is None else height.astype(np.float32)
    def mask(self, draw):
        m = np.zeros((self.h, self.w), np.float32)
        for ox in (-self.w, 0, self.w):
            for oy in (-self.h, 0, self.h):
                draw(m, ox, oy)
        return np.clip(m, 0, 1)
    def paint(self, m, col, alpha=1.0, raise_h=0.0, soft=0.0):
        if soft > 0: m = wrap_blur(m, soft)
        a = m * alpha
        self.rgb = mix(self.rgb, np.asarray(col, np.float32), a)
        self.ht += m * raise_h

def blob_poly(cx, cy, r, rng, lumps=14, rough=0.35):
    n = 48
    ph = rng.random(lumps) * 6.28; amp = rng.random(lumps) * rough / np.arange(1, lumps + 1) ** 0.6
    pts = []
    for i in range(n):
        a = 2 * np.pi * i / n
        rr = r * (1 + sum(amp[k] * np.sin((k + 2) * a + ph[k]) for k in range(lumps)))
        pts.append((cx + rr * np.cos(a), cy + rr * np.sin(a)))
    return np.array(pts)

def splat(cv, cx, cy, r, col, rng, h=0.6, drops=10):
    """Paint splatter: a lumpy blob, satellite droplets and a few thrown streaks."""
    poly = blob_poly(cx, cy, r, rng)
    def draw(m, ox, oy):
        cv2.fillPoly(m, [np.round((poly + [ox, oy]) * 8).astype(np.int32)], 1.0, cv2.LINE_AA, 3)
    m = cv.mask(draw)
    rr = np.random.default_rng(int(rng.integers(1 << 30)))
    drops_xy = []
    for _ in range(drops):
        a = rr.random() * 6.28; d = r * (1.2 + rr.random() * 1.8); s = r * (0.05 + rr.random() * 0.16)
        drops_xy.append((cx + np.cos(a) * d, cy + np.sin(a) * d, s, a))
    def draw2(m2, ox, oy):
        for (x, y, s, a) in drops_xy:
            cv2.circle(m2, (int((x + ox) * 8), int((y + oy) * 8)), max(1, int(s * 8)), 1.0, -1, cv2.LINE_AA, 3)
            if s > r * 0.12:   # thrown streak toward the blob
                x2, y2 = x - np.cos(a) * s * 4, y - np.sin(a) * s * 4
                cv2.line(m2, (int((x + ox) * 8), int((y + oy) * 8)), (int((x2 + ox) * 8), int((y2 + oy) * 8)), 1.0, max(1, int(s * 8)), cv2.LINE_AA, 3)
    m = np.maximum(m, cv.mask(draw2))
    shade = 1 - 0.12 * wrap_blur(m, 3)          # slightly darker rim where the paint pools
    cv.paint(m, np.asarray(col, np.float32), 0.96, h)
    cv.rgb *= np.where(m[..., None] > 0.5, (0.94 + 0.06 * shade)[..., None], 1)

PALETTE = ['#e83f6f', '#2fb344', '#f5c518', '#7b3fe4', '#12b5b0', '#ff5d8f', '#9be15d', '#c2185b', '#00a6a6', '#ffd23f']

# =====================================================================================
#  PAINTER'S BEDROOM
# =====================================================================================
def dropcloth():
    S = 1024; rng = np.random.default_rng(901)
    n = fbm(S, 3, 6, 902); fine = fbm(S, 64, 2, 903)
    base = colorize(np.clip(0.55 + (n - 0.5) * 0.7 + (fine - 0.5) * 0.15, 0, 1), [(0, '#d9ceb4'), (0.5, '#e8dfc8'), (1, '#f4eedd')])
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    weave = (np.sin(xx * 2 * np.pi / 4) * np.sin(yy * 2 * np.pi / 4)).astype(np.float32)
    base += weave[..., None] * 0.018
    cv = Canvas(S, S, base, weave * 0.08)
    # a few faded old stains
    for i in range(4):
        col = hexrgb(PALETTE[rng.integers(len(PALETTE))]) * 0.3 + hexrgb('#e8dfc8') * 0.7
        splat(cv, rng.random() * S, rng.random() * S, 16 + rng.random() * 26, col, rng, h=0.0, drops=3)
    cv.rgb = mix(cv.rgb, base, 0.5)
    # small fresh splatters, spread out
    for i in range(11):
        col = hexrgb(PALETTE[rng.integers(len(PALETTE))])
        splat(cv, ((i % 4) + 0.2 + rng.random() * 0.6) * S / 4, ((i // 4) + 0.2 + rng.random() * 0.6) * S / 3, 5 + rng.random() * 13, col, rng, h=0.9, drops=4 + int(rng.integers(6)))
    save('dropcloth', cv.rgb, cv.ht + (n - 0.5) * 0.3, 5.0)

def floorboards():
    S = 1024; rng = np.random.default_rng(911)
    nb = 5
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / S
    gx = xx * nb; col = np.floor(gx).astype(int); lx = gx - col
    shift = np.random.default_rng(912).random(nb)[col % nb]
    gy = (yy + shift) * 1.0; seg = np.floor(gy).astype(int); ly = gy - seg
    cid = col * 10 + seg % 3
    tone = np.random.default_rng(913).random(200)[cid % 200].astype(np.float32)
    grain = 0.5 * lattice(S, 64, 914, 3) + 0.3 * lattice(S, 128, 915, 6) + 0.2 * lattice(S, 32, 916, 2)
    knots = fbm(S, 5, 4, 917)
    t = np.clip(0.45 + (tone - 0.5) * 0.45 + (grain - 0.5) * 0.9 + (knots - 0.5) * 0.25, 0, 1)
    rgb = colorize(t, [(0, '#a8632c'), (0.35, '#c47f3f'), (0.7, '#dc9d58'), (1, '#efbf7d')])
    ex = np.minimum(lx, 1 - lx) * (S / nb)
    gap = np.clip((3.0 - ex) / 1.5, 0, 1)
    butt = np.clip((2.5 - np.minimum(ly, 1 - ly) * S) / 1.2, 0, 1)
    edge = np.maximum(gap, butt)
    rgb = mix(rgb, hexrgb('#4a2a12'), edge * 0.85)
    varnish = np.clip(1 - np.abs(lx - 0.5) * 2.2, 0, 1) ** 2
    rgb += varnish[..., None] * 0.035
    cv = Canvas(S, S, rgb, (1 - edge) * 0.8 + (grain - 0.5) * 0.08)
    for i in range(14):                                   # dried paint drops
        c = hexrgb(PALETTE[rng.integers(len(PALETTE))])
        splat(cv, rng.random() * S, rng.random() * S, 3 + rng.random() * 9, c, rng, h=0.5, drops=3)
    save('floorboards', cv.rgb, cv.ht, 5.0)

def wallpaper():
    S = 1024; rng = np.random.default_rng(921)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32) / S
    stripe = (np.floor(xx * 8) % 2).astype(np.float32)
    n = fbm(S, 4, 5, 922)
    base = mix(hexrgb('#16707a'), hexrgb('#1d8590'), stripe * 0.8)
    base = base * (0.92 + 0.16 * n)[..., None]
    cv = Canvas(S, S, base, stripe * 0.05)
    # hand-painted flowers on a jittered grid (6 x 6 per tile, alternate rows offset)
    cols = ['#ff7a59', '#ffc93c', '#ff5d8f', '#f9f3e3', '#c77dff']
    for r in range(6):
        for c in range(6):
            cx = (c + 0.5 + (r % 2) * 0.5) * S / 6 + rng.normal() * 10
            cy = (r + 0.5) * S / 6 + rng.normal() * 10
            col = hexrgb(cols[(r * 2 + c) % len(cols)]); rot = rng.random() * 6.28; R = 40 + rng.random() * 12
            leaves = []
            for k in range(2):                              # two leaves
                a = rot + np.pi * 0.75 + k * 1.3
                p = blob_poly(cx + np.cos(a) * R * 1.15, cy + np.sin(a) * R * 1.15, R * 0.45, rng, 6, 0.2)
                p = (p - [cx + np.cos(a) * R * 1.15, cy + np.sin(a) * R * 1.15]) * [1.0, 0.45]
                ca, sa = np.cos(a), np.sin(a)
                p = p @ np.array([[ca, sa], [-sa, ca]]) + [cx + np.cos(a) * R * 1.15, cy + np.sin(a) * R * 1.15]
                leaves.append(p)
            def dl(m, ox, oy, leaves=leaves):
                for p in leaves: cv2.fillPoly(m, [np.round((p + [ox, oy]) * 8).astype(np.int32)], 1.0, cv2.LINE_AA, 3)
            cv.paint(cv.mask(dl), hexrgb('#7bd389'), 0.95, 0.4)
            petals = []
            for k in range(5):
                a = rot + k * 2 * np.pi / 5
                petals.append(blob_poly(cx + np.cos(a) * R * 0.55, cy + np.sin(a) * R * 0.55, R * 0.42, rng, 6, 0.25))
            def dp(m, ox, oy, petals=petals):
                for p in petals: cv2.fillPoly(m, [np.round((p + [ox, oy]) * 8).astype(np.int32)], 1.0, cv2.LINE_AA, 3)
            m = cv.mask(dp)
            cv.paint(m, col, 0.97, 0.6)
            cv.rgb -= (wrap_blur(m, 2) - m).clip(0, 1)[..., None] * 0.25   # painted outline shading
            def dc(m, ox, oy, cx=cx, cy=cy, R=R):
                cv2.circle(m, (int((cx + ox) * 8), int((cy + oy) * 8)), int(R * 0.28 * 8), 1.0, -1, cv2.LINE_AA, 3)
            cv.paint(cv.mask(dc), hexrgb('#4a2b6b') if col[0] > 0.9 and col[1] > 0.9 else hexrgb('#ffe08a'), 1.0, 0.8)
    # brush texture over everything
    brush = lattice(S, 3, 930, 180)
    cv.rgb *= (0.95 + 0.1 * brush)[..., None]
    save('wallpaper', cv.rgb, cv.ht + brush * 0.15, 4.0)

def plaster():
    S = 512
    n = fbm(S, 4, 6, 941); f = fbm(S, 32, 3, 942)
    rgb = colorize(np.clip(0.5 + (n - 0.5) * 0.6 + (f - 0.5) * 0.3, 0, 1), [(0, '#ddd5c7'), (0.5, '#ebe5da'), (1, '#f6f2ea')])
    save('plaster', rgb, n * 0.6 + f * 0.4, 3.0)

def quilt():
    S = 1024; rng = np.random.default_rng(951)
    k = 6; cell = S // k
    yy, xx = np.mgrid[0:S, 0:S]
    cx, cy = xx // cell, yy // cell
    lx, ly = (xx % cell) / cell, (yy % cell) / cell
    cols = ['#e63946', '#f4a261', '#2a9d8f', '#e9c46a', '#8e44ad', '#ff70a6', '#70d6ff', '#7bd389', '#ffd670', '#f15bb5']
    rgb = np.zeros((S, S, 3), np.float32)
    for i in range(k):
        for j in range(k):
            m = (cx == i) & (cy == j)
            c1 = hexrgb(cols[(i * 3 + j * 5) % len(cols)]); c2 = hexrgb(cols[(i * 7 + j * 2 + 3) % len(cols)])
            pat = (i * 2 + j) % 4
            u, v = lx[m], ly[m]
            if pat == 0: t = np.zeros_like(u)
            elif pat == 1: t = ((np.hypot((u * 5) % 1 - 0.5, (v * 5) % 1 - 0.5) < 0.22)).astype(np.float32)
            elif pat == 2: t = ((np.floor((u + v) * 7) % 2) == 0).astype(np.float32) * 0.85
            else: t = ((np.floor(u * 4) + np.floor(v * 4)) % 2).astype(np.float32)
            rgb[m] = c1 * (1 - t[:, None]) + c2 * t[:, None]
    e = np.minimum(np.minimum(lx, 1 - lx), np.minimum(ly, 1 - ly))
    puff = np.clip(e / 0.25, 0, 1) ** 0.5
    rgb *= (0.78 + 0.22 * puff)[..., None]
    dash = ((np.floor((xx + yy) / 6) % 2) == 0)
    stitch = (np.abs(e - 0.035) < 0.006) & dash
    rgb[stitch] = hexrgb('#fff7e6')
    weave = np.sin(xx * np.pi / 2) * np.sin(yy * np.pi / 2) * 0.02
    rgb += weave[..., None]
    save('quilt', rgb, puff * 1.0 - stitch * 0.15, 6.0, quality=85)

def linen():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    weave = np.sin(xx * np.pi / 2) * np.sin(yy * np.pi / 2)
    wr = fbm(S, 3, 5, 961)
    rgb = colorize(np.clip(0.6 + (wr - 0.5) * 0.6, 0, 1), [(0, '#d8dbe2'), (0.6, '#eef0f4'), (1, '#fbfcff')])
    rgb += weave[..., None] * 0.015
    save('linen', rgb, wr * 1.5 + weave * 0.05, 5.0)

def darkwood():
    S = 512
    grain = 0.55 * lattice(S, 48, 971, 2) + 0.3 * lattice(S, 96, 972, 4) + 0.15 * lattice(S, 24, 973, 1)
    ring = np.sin((grain * 9 + fbm(S, 3, 3, 974) * 3) * np.pi) * 0.5 + 0.5
    t = np.clip(0.35 + (grain - 0.5) * 0.8 + ring * 0.25, 0, 1)
    rgb = colorize(t, [(0, '#3b2214'), (0.4, '#5a341d'), (0.75, '#7a4a2a'), (1, '#93603a')])
    save('darkwood', rgb.transpose(1, 0, 2).copy(), (grain * 0.2).T.copy(), 3.0)

def bookcloth():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    weave = np.sin(xx * np.pi / 1.5) * 0.5 + np.sin(yy * np.pi / 1.5) * 0.5
    n = fbm(S, 4, 5, 981)
    rgb = colorize(np.clip(0.6 + (n - 0.5) * 0.5, 0, 1), [(0, '#cfcfcf'), (0.6, '#e6e6e6'), (1, '#f5f5f5')])
    rgb += weave[..., None] * 0.02
    # gilt corner tooling: a thin frame line near the tile border reads as a pattern on big covers
    e = np.minimum(np.minimum(xx, S - 1 - xx), np.minimum(yy, S - 1 - yy))
    line = (np.abs(e - 18) < 2.5).astype(np.float32)
    rgb = mix(rgb, hexrgb('#fff1c1'), line * 0.75)
    save('bookcloth', rgb, weave * 0.1 + n * 0.3 - line * 0.2, 4.0)

def pages():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    lines = 0.5 + 0.5 * np.sin(yy * 2 * np.pi / 5.12 + lattice(S, 4, 991, 64) * 2)
    n = fbm(S, 4, 4, 992)
    rgb = colorize(np.clip(0.55 + (n - 0.5) * 0.4, 0, 1), [(0, '#e4d8bb'), (1, '#f6efdc')])
    rgb *= (0.9 + 0.1 * lines)[..., None]
    save('pages', rgb, lines * 0.3, 4.0)

def paint():
    S = 512
    n = fbm(S, 3, 5, 1001); sw = fbm(S, 6, 4, 1002)
    swirl = np.sin((n * 8 + sw * 4) * np.pi) * 0.5 + 0.5
    rgb = colorize(np.clip(0.75 + (swirl - 0.5) * 0.25 + (n - 0.5) * 0.15, 0, 1), [(0, '#c9c9c9'), (0.7, '#ebebeb'), (1, '#ffffff')])
    save('paint', rgb, swirl * 0.6 + n * 0.4, 4.0)

def paper():
    S = 512; rng = np.random.default_rng(1011)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    n = fbm(S, 8, 4, 1012)
    rgb = colorize(np.clip(0.7 + (n - 0.5) * 0.3, 0, 1), [(0, '#ece9e1'), (1, '#fbfaf6')])
    gridl = ((xx % 32) < 1.2) | ((yy % 32) < 1.2)
    rgb = mix(rgb, hexrgb('#a9c4e8'), gridl.astype(np.float32) * 0.55)
    cv = Canvas(S, S, rgb)
    for i in range(5):                        # loose pencil sketch curves and a hatched patch
        p0 = rng.random(2) * S; c1 = p0 + (rng.random(2) - 0.5) * 300; c2 = p0 + (rng.random(2) - 0.5) * 300; p3 = p0 + (rng.random(2) - 0.5) * 260
        t = np.linspace(0, 1, 60)[:, None]
        pts = (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * c1 + 3 * (1 - t) * t ** 2 * c2 + t ** 3 * p3
        def draw(m, ox, oy, pts=pts):
            cv2.polylines(m, [np.round((pts + [ox, oy]) * 8).astype(np.int32)], False, 1.0, 9, cv2.LINE_AA, 3)
        cv.paint(cv.mask(draw), hexrgb('#5b5c63'), 0.5)
        hx, hy = rng.random() * S, rng.random() * S
        def hatch(m, ox, oy, hx=hx, hy=hy):
            for k in range(9):
                a = (int((hx + ox + k * 7) * 8), int((hy + oy) * 8)); b = (int((hx + ox + k * 7 + 24) * 8), int((hy + oy + 36) * 8))
                cv2.line(m, a, b, 1.0, 8, cv2.LINE_AA, 3)
        cv.paint(cv.mask(hatch), hexrgb('#6a6b72'), 0.35)
    save('paper', cv.rgb, n * 0.3, 3.0)

def wrapper():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    n = fbm(S, 6, 3, 1021)
    rgb = colorize(np.clip(0.7 + (n - 0.5) * 0.3, 0, 1), [(0, '#e6e6e6'), (1, '#ffffff')])
    # wrapper u runs round the crayon, v along it: two zigzag bands across v
    for c in (0.22, 0.78):
        zig = c * S + np.abs(((xx / 32) % 2) - 1) * 18 - 9
        band = (np.abs(yy - zig) < 6) | (np.abs(yy - zig - 26) < 6)
        rgb[band] = hexrgb('#141414')
    # a dark label band with lighter "lettering" dashes
    lab = (np.abs(yy - S * 0.5) < 34)
    rgb[lab] = rgb[lab] * 0.55
    dashes = lab & (np.abs(yy - S * 0.5) < 9) & ((xx % 40) < 26)
    rgb[dashes] = hexrgb('#fafafa')
    save('wrapper', rgb, n * 0.3, 3.0)

def metal():
    S = 512; rng = np.random.default_rng(1031)
    r = rng.random((S, S)).astype(np.float32)
    brushed = cv2.blur(np.pad(r, ((0, 0), (31, 31)), mode='wrap'), (61, 1))[:, 31:-31]
    n = fbm(S, 3, 4, 1032)
    t = np.clip(0.55 + (brushed - 0.5) * 2.2 + (n - 0.5) * 0.3, 0, 1)
    rgb = colorize(t, [(0, '#8d9196'), (0.5, '#b9bdc2'), (1, '#e3e6ea')])
    save('metal', rgb, brushed * 0.3, 2.0)

def palette_wood():
    S = 1024; rng = np.random.default_rng(1041)
    grain = 0.6 * lattice(S, 96, 1042, 3) + 0.4 * lattice(S, 32, 1043, 2)
    n = fbm(S, 3, 5, 1044)
    t = np.clip(0.5 + (grain - 0.5) * 0.7 + (n - 0.5) * 0.35, 0, 1)
    rgb = colorize(t, [(0, '#c99a5e'), (0.5, '#dcb27a'), (1, '#ecc893')])
    cv = Canvas(S, S, rgb, grain * 0.1)
    for i in range(18):                        # old smeared paint: blobs dragged sideways
        c = hexrgb(PALETTE[rng.integers(len(PALETTE))])
        x, y, r = rng.random() * S, rng.random() * S, 14 + rng.random() * 30
        p = blob_poly(x, y, r, rng, 8, 0.3)
        p[:, 0] = x + (p[:, 0] - x) * (1.6 + rng.random() * 1.4)
        def draw(m, ox, oy, p=p):
            cv2.fillPoly(m, [np.round((p + [ox, oy]) * 8).astype(np.int32)], 1.0, cv2.LINE_AA, 3)
        m = cv.mask(draw)
        drag = lattice(S, 2, 1050 + i, 90)
        cv.paint(m * np.clip(drag * 1.6, 0.35, 1), c, 0.92, 0.6)
    save('palette', cv.rgb, cv.ht + n * 0.2, 4.0)

def curtain():
    S = 512
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    stripe = ((xx // 64) % 2).astype(np.float32)
    n = fbm(S, 4, 4, 1061)
    rgb = mix(hexrgb('#f2f2f2'), hexrgb('#c8c8c8'), stripe)
    weave = np.sin(xx * np.pi / 1.5) * np.sin(yy * np.pi / 1.5) * 0.02
    rgb = rgb * (0.92 + 0.12 * n)[..., None] + weave[..., None]
    save('curtain', rgb, n * 0.4 + weave, 3.0)

# ---------------- paintings (single pictures, mapped once) ----------------
def strokes_field(h, w, seed, angle_noise=1.0, scale=6):
    """Flow field of short brush strokes: returns per-pixel offset noise used to smear colour along strokes."""
    a = fbm((h, w), 2, 3, seed) * np.pi * 2 * angle_noise
    return np.cos(a).astype(np.float32), np.sin(a).astype(np.float32)

def brushify(img, seed, length=9, ang=None):
    """Impasto look: smear the picture along a flow field (line integral convolution, a few steps)."""
    h, w = img.shape[:2]
    if ang is None:
        ang = fbm((h, w), 3, 3, seed) * np.pi * 2
    dx, dy = np.cos(ang).astype(np.float32), np.sin(ang).astype(np.float32)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    acc = np.zeros_like(img); wsum = 0
    for k in range(-length, length + 1):
        mx = (xx + dx * k).astype(np.float32); my = (yy + dy * k).astype(np.float32)
        acc += cv2.remap(img, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT); wsum += 1
    out = acc / wsum
    rng = np.random.default_rng(seed)
    noise = rng.random((h, w)).astype(np.float32)
    nx = np.zeros_like(noise)
    for k in range(-length, length + 1):
        nx += cv2.remap(noise, (xx + dx * k).astype(np.float32), (yy + dy * k).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    nx /= (2 * length + 1)
    ridges = (nx - nx.mean()) * 3
    return np.clip(out * (1 + ridges[..., None] * 0.12), 0, 1), ridges

def canvas_weave(h, w):
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    return (np.sin(xx * np.pi / 2) * np.sin(yy * np.pi / 2)).astype(np.float32)

def painting_sunset():
    W, H = 1024, 1280
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    v = yy / H
    sky = colorize(np.clip(v * 1.6, 0, 1), [(0, '#3a1c71'), (0.3, '#d76d77'), (0.65, '#ffaf7b'), (1, '#ffe29a')])
    img = sky.copy()
    # sun
    d = np.hypot(xx - W * 0.62, yy - H * 0.47)
    img = mix(img, hexrgb('#fff3b0'), np.clip((90 - d) / 6, 0, 1))
    img += (np.clip(1 - d / 380, 0, 1) ** 2)[..., None] * hexrgb('#ffb36b') * 0.35
    # hills (back to front)
    hills = [(0.55, '#7a4fa3', 40, 1), (0.63, '#2a9d8f', 60, 2), (0.72, '#3fb950', 50, 3), (0.82, '#1f7a4a', 70, 4)]
    for base, col, amp, s in hills:
        x = np.arange(W) / W
        prof = base * H + amp * np.sin(x * 2 * np.pi * (1 + s * 0.4) + s) + amp * 0.5 * np.sin(x * 2 * np.pi * (3.3 + s) + s * 2)
        m = (yy > prof[None, :]).astype(np.float32)
        shade = np.clip((yy - prof[None, :]) / 200, 0, 1)
        c = hexrgb(col)
        img = mix(img, c[None, None, :] * (1 - 0.25 * shade[..., None]) + 0.08, m)
    # flower field dots in the foreground
    rng = np.random.default_rng(1101)
    cv = Canvas(W, H, img)
    for i in range(420):
        x = rng.random() * W; y = H * (0.84 + rng.random() * 0.16)
        r = 3 + (y / H - 0.84) * 60 * rng.random()
        c = hexrgb(['#ff4d6d', '#ffd23f', '#ffffff', '#ff8fab', '#c77dff'][rng.integers(5)])
        cv2.circle(cv.rgb, (int(x), int(y)), int(max(1, r)), tuple(float(q) for q in c), -1, cv2.LINE_AA)
    ang = fbm((H, W), 3, 3, 1102) * np.pi * 0.6 + np.where(yy < H * 0.55, 0.0, np.pi * 0.05)
    img, ridges = brushify(cv.rgb, 1103, 7, ang)
    weave = canvas_weave(H, W)
    img = img * (1 + weave[..., None] * 0.02)
    save('painting1', img, ridges * 0.5 + weave * 0.15, 3.0, nsize=256)

def painting_circles():
    W, H = 1024, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    n = fbm((H, W), 3, 4, 1111)
    img = colorize(np.clip(0.6 + (n - 0.5) * 0.4, 0, 1), [(0, '#e9dcc0'), (1, '#f7efdc')])
    rng = np.random.default_rng(1112)
    cols = ['#e63946', '#1d3557', '#f4a261', '#2a9d8f', '#ffbe0b', '#8338ec', '#ff006e', '#3a86ff', '#111111']
    for i in range(14):                         # concentric circles
        cx, cy, R = rng.random() * W, rng.random() * H, 40 + rng.random() * 150
        for k in range(3):
            r = R * (1 - k * 0.3)
            d = np.hypot(xx - cx, yy - cy)
            img = mix(img, hexrgb(cols[rng.integers(len(cols))]), np.clip((r - d) / 2, 0, 1) * 0.95)
    for i in range(10):                         # bold lines and arcs
        p0 = (int(rng.random() * W), int(rng.random() * H)); p1 = (int(rng.random() * W), int(rng.random() * H))
        cv2.line(img, p0, p1, tuple(float(q) for q in hexrgb('#111111')), int(4 + rng.random() * 10), cv2.LINE_AA)
    for i in range(6):                          # triangles
        pts = (rng.random((3, 2)) * [W, H]).astype(np.int32)
        ov = img.copy(); cv2.fillPoly(ov, [pts], tuple(float(q) for q in hexrgb(cols[rng.integers(len(cols))])), cv2.LINE_AA)
        img = img * 0.35 + ov * 0.65
    img, ridges = brushify(img, 1113, 5)
    weave = canvas_weave(H, W)
    save('painting2', img * (1 + weave[..., None] * 0.02), ridges * 0.5 + weave * 0.15, 3.0, nsize=256)

def painting_swirls():
    W, H = 1280, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    v = yy / H
    swirl = np.sin((xx / W * 7 + np.sin(yy / H * 9 + fbm((H, W), 2, 3, 1121) * 6)) * np.pi)
    sky = colorize(np.clip(0.45 + swirl * 0.25 + (fbm((H, W), 4, 4, 1122) - 0.5) * 0.5, 0, 1), [(0, '#0b1d51'), (0.45, '#1e4fa3'), (0.8, '#5aa9e6'), (1, '#c9e4ff')])
    img = sky
    for (cx, cy, r) in [(0.82, 0.17, 70), (0.2, 0.15, 26), (0.4, 0.3, 20), (0.6, 0.12, 24), (0.12, 0.38, 18), (0.7, 0.36, 22)]:
        d = np.hypot(xx - cx * W, yy - cy * H)
        img = img + (np.clip(1 - d / (r * 3.2), 0, 1) ** 1.5)[..., None] * hexrgb('#ffe066') * 0.6
        img = mix(img, hexrgb('#fff3a3'), np.clip((r - d) / 3, 0, 1))
    # village hills and a cypress
    x = np.arange(W) / W
    hill = H * (0.72 + 0.05 * np.sin(x * 9) + 0.03 * np.sin(x * 23 + 1))
    m = (yy > hill[None, :]).astype(np.float32)
    img = mix(img, colorize(np.clip((yy - hill[None, :]) / 300, 0, 1), [(0, '#1b3a4b'), (1, '#0b1a24')]), m)
    rng = np.random.default_rng(1123)
    for i in range(16):                          # little lit windows
        wx, wy = int(rng.random() * W), int(H * (0.8 + rng.random() * 0.12))
        cv2.rectangle(img, (wx, wy), (wx + 10, wy + 8), tuple(float(q) for q in hexrgb('#ffd166')), -1)
    cyp = np.abs(xx - W * 0.16) < (np.clip((yy - H * 0.12) / H, 0, 1) * 110) * (1 + 0.15 * np.sin(yy / 18))
    img = mix(img, hexrgb('#10261b'), (cyp & (yy > H * 0.12)).astype(np.float32))
    ang = np.arctan2(np.cos(yy / H * 9), 1.0) + swirl * 0.8
    img, ridges = brushify(img, 1124, 8, ang)
    weave = canvas_weave(H, W)
    save('painting3', img * (1 + weave[..., None] * 0.02), ridges * 0.5 + weave * 0.15, 3.0, nsize=256)

# =====================================================================================
#  MOON
# =====================================================================================
def regolith():
    S = 1024; rng = np.random.default_rng(1201)
    n = fbm(S, 3, 7, 1202); f = fbm(S, 48, 3, 1203)
    h = (n - 0.5) * 0.6 + (f - 0.5) * 0.25
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    alb = np.zeros((S, S), np.float32)
    # craters: bowl + raised rim + bright ejecta, wrapped
    for i in range(110):
        cx, cy = rng.random() * S, rng.random() * S
        R = 5 + (rng.random() ** 3) * 80
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                x0, x1 = int(max(0, cx + ox - R * 2.2)), int(min(S, cx + ox + R * 2.2))
                y0, y1 = int(max(0, cy + oy - R * 2.2)), int(min(S, cy + oy + R * 2.2))
                if x1 <= x0 or y1 <= y0: continue
                d = np.hypot(xx[y0:y1, x0:x1] - cx - ox, yy[y0:y1, x0:x1] - cy - oy) / R
                bowl = np.where(d < 1, -(1 - d * d) * 0.9, 0)
                rim = np.exp(-((d - 1.0) / 0.18) ** 2) * 0.35
                ej = np.where(d > 1, np.exp(-(d - 1) * 2.5) * 0.25, 0)
                s = min(1.0, R / 25.0)
                h[y0:y1, x0:x1] += (bowl + rim) * s * 0.55
                alb[y0:y1, x0:x1] += (ej * 0.6 - np.where(d < 0.9, 0.03, 0)) * s
    peb = (rng.random((S, S)) > 0.996).astype(np.float32)
    peb = cv2.dilate(peb, np.ones((3, 3), np.uint8)); h += wrap_blur(peb, 0.8) * 0.4
    mare = fbm(S, 2, 4, 1204)
    t = np.clip(0.5 + (n - 0.5) * 0.9 + (f - 0.5) * 0.3 + alb * 0.6 + (mare - 0.5) * 0.5, 0, 1)
    rgb = colorize(t, [(0, '#5f5e5b'), (0.35, '#7d7c78'), (0.65, '#9d9c97'), (1, '#c4c3bd')])
    # astronaut boot prints: a short trail
    for k in range(9):
        px, py = 180 + k * 70, 600 + (k % 2) * 34 + np.sin(k * 0.6) * 30
        def draw(m, ox, oy, px=px, py=py):
            cv2.ellipse(m, (int((px + ox) * 8), int((py + oy) * 8)), (int(22 * 8), int(10 * 8)), 8, 0, 360, 1.0, -1, cv2.LINE_AA, 3)
        cvm = Canvas(S, S, np.zeros(3, np.float32)).mask(draw)
        tread = (np.sin(xx * 2 * np.pi / 6) > 0.2).astype(np.float32)
        h -= cvm * (0.35 + 0.15 * tread)
        rgb *= (1 - cvm * 0.12)[..., None]
    save('regolith', rgb, h, 9.0)

def foil():
    S = 512; rng = np.random.default_rng(1211)
    pts = np.zeros((S, S), np.uint8)
    seeds = (rng.random((260, 2)) * S).astype(int)
    big = np.ones((S * 3, S * 3), np.uint8)
    lab_img = np.zeros((S * 3, S * 3), np.int32)
    for k, (x, y) in enumerate(seeds):
        for ox in (0, S, 2 * S):
            for oy in (0, S, 2 * S):
                big[y + oy, x + ox] = 0
    dist, lab = cv2.distanceTransformWithLabels(big, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL)
    lab = lab[S:2 * S, S:2 * S]; dist = dist[S:2 * S, S:2 * S]
    shade = np.random.default_rng(1212).random(lab.max() + 1).astype(np.float32)[lab]
    edge = np.clip(1 - cv2.Laplacian(lab.astype(np.float32), cv2.CV_32F) ** 2, 0, 1)
    t = np.clip(0.3 + shade * 0.6 + (fbm(S, 4, 4, 1213) - 0.5) * 0.3, 0, 1)
    rgb = colorize(t, [(0, '#7a5410'), (0.35, '#b8860b'), (0.7, '#e2b84a'), (1, '#fff1a8')])
    rgb *= (0.85 + 0.15 * edge)[..., None]
    save('foil', rgb, shade * 0.6 + dist * 0.01, 6.0)

def hull():
    S = 512; rng = np.random.default_rng(1221)
    yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
    n = fbm(S, 4, 5, 1222)
    rgb = colorize(np.clip(0.65 + (n - 0.5) * 0.3, 0, 1), [(0, '#c9ccd1'), (1, '#f1f2f4')])
    seam = ((xx % 128) < 2) | ((yy % 256) < 2)
    rgb[seam] = hexrgb('#7c8088')
    for x in range(8, S, 32):
        for y in (6, 250, 262, 506):
            cv2.circle(rgb, (x, y), 2, tuple(float(q) for q in hexrgb('#9aa0a8')), -1, cv2.LINE_AA)
    # a black and yellow hazard band
    band = (np.abs(yy - 384) < 14)
    stripes = ((np.floor((xx + yy) / 16) % 2) == 0)
    rgb[band & stripes] = hexrgb('#f2c200'); rgb[band & ~stripes] = hexrgb('#1a1a1a')
    save('hull', rgb, n * 0.2 - seam * 0.4, 4.0)

def stars():
    W, H = 4096, 2048
    rng = np.random.default_rng(1301)
    img = np.zeros((H, W, 3), np.float32)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lon = xx / W * 2 * np.pi; lat = (yy / H - 0.5) * np.pi
    # Milky Way: a tilted great-circle band of soft glow with dark dust lanes
    vx, vy, vz = np.cos(lat) * np.cos(lon), np.sin(lat), np.cos(lat) * np.sin(lon)
    nrm = np.array([0.0, 0.88, 0.47]); nrm /= np.linalg.norm(nrm)
    band = np.abs(vx * nrm[0] + vy * nrm[1] + vz * nrm[2])
    glow = np.exp(-(band / 0.16) ** 2)
    n = cv2.resize(fbm(512, 4, 6, 1302), (W, H))
    dust = cv2.resize(fbm(512, 8, 5, 1303), (W, H))
    mw = glow * np.clip(0.4 + (n - 0.5) * 1.6, 0, 1) * np.clip(1.2 - np.clip((dust - 0.55) * 4, 0, 1), 0, 1)
    img += mw[..., None] * np.array([0.11, 0.115, 0.13], np.float32)
    neb = cv2.resize(fbm(256, 3, 4, 1304), (W, H))
    img += (np.clip((neb - 0.62) * 3, 0, 1) * glow * 0.5)[..., None] * np.array([0.08, 0.03, 0.07], np.float32)
    # stars: more inside the band, power-law brightness, a few coloured
    count = 26000
    sx = rng.random(count * 2) * W; sy = rng.random(count * 2) * H
    keep = rng.random(count * 2) < (0.35 + 0.65 * glow[sy.astype(int), sx.astype(int)])
    keep &= rng.random(count * 2) < np.cos((sy / H - 0.5) * np.pi) + 0.02         # equirect: fewer near the poles
    sx, sy = sx[keep][:count], sy[keep][:count]
    b = rng.random(len(sx)) ** 6
    for x, y, br in zip(sx, sy, b):
        c = np.array([1, 1, 1], np.float32)
        tint = rng.random()
        if tint < 0.15: c = np.array([0.75, 0.85, 1.0], np.float32)
        elif tint < 0.25: c = np.array([1.0, 0.88, 0.7], np.float32)
        v = 0.25 + br * 0.75
        r = 0.6 + br * 2.4
        cv2.circle(img, (int(x), int(y)), int(round(r)), tuple(float(q) for q in c * v), -1, cv2.LINE_AA)
    img = img + cv2.GaussianBlur(img, (0, 0), 2.0) * 0.6
    save('stars', img, None, quality=88)

# rough continent outlines (lon, lat) - stylised, enough to read as Earth from the Moon
CONTINENTS = [
    [(-168, 66), (-140, 70), (-95, 72), (-80, 63), (-62, 58), (-55, 48), (-66, 44), (-76, 35), (-81, 25), (-97, 18), (-87, 13), (-78, 8), (-82, 9), (-105, 21), (-115, 30), (-124, 40), (-125, 49), (-135, 58), (-152, 59), (-165, 62)],
    [(-78, 8), (-60, 10), (-50, 0), (-35, -6), (-39, -15), (-48, -26), (-58, -35), (-65, -42), (-69, -52), (-74, -50), (-73, -38), (-71, -18), (-81, -6), (-80, 1)],
    [(-17, 15), (-15, 28), (-6, 35), (10, 37), (32, 31), (35, 28), (43, 12), (51, 12), (42, -2), (40, -15), (35, -24), (27, -34), (18, -34), (12, -18), (9, -2), (6, 4), (-8, 5)],
    [(-10, 36), (-9, 44), (-2, 48), (5, 51), (8, 55), (12, 56), (25, 66), (30, 70), (60, 70), (80, 73), (105, 77), (140, 72), (170, 68), (180, 66), (160, 59), (142, 52), (140, 40), (122, 31), (121, 23), (108, 18), (105, 10), (100, 14), (98, 8), (92, 21), (80, 15), (77, 8), (72, 20), (66, 25), (57, 25), (55, 18), (45, 14), (35, 28), (36, 36), (28, 41), (24, 37), (16, 39), (12, 44), (5, 43)],
    [(114, -22), (122, -18), (130, -12), (136, -12), (142, -11), (146, -19), (153, -25), (151, -33), (146, -39), (138, -35), (130, -32), (117, -35), (114, -28)],
    [(-180, -72), (-120, -74), (-60, -66), (0, -70), (60, -67), (120, -66), (180, -70), (180, -90), (-180, -90)],
    [(-73, 78), (-60, 82), (-30, 83), (-20, 76), (-25, 70), (-45, 60), (-55, 66), (-70, 72)],
    [(96, 5), (105, -6), (115, -8), (118, 1), (110, 3)], [(130, 33), (141, 41), (142, 35), (135, 33)], [(-8, 50), (-5, 58), (1, 57), (1, 51)],
    [(44, -12), (50, -15), (49, -25), (44, -24)],
]

def earth():
    W, H = 2048, 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lat = 90 - yy / H * 180; lon = xx / W * 360 - 180
    land = np.zeros((H, W), np.float32)
    rng = np.random.default_rng(1401)
    for poly in CONTINENTS:
        p = np.array([((lo + 180) / 360 * W, (90 - la) / 180 * H) for lo, la in poly], np.float32)
        cv2.fillPoly(land, [np.round(p * 8).astype(np.int32)], 1.0, cv2.LINE_AA, 3)
    # noisy coastlines
    warp = (fbm((H, W), 8, 5, 1402) - 0.5) * 2
    land = np.clip(cv2.GaussianBlur(land, (0, 0), 6) + warp * 0.35, 0, 1)
    land = np.clip((land - 0.45) * 8, 0, 1)
    n = fbm((H, W), 6, 6, 1403)
    dry = np.clip(1 - np.abs(np.abs(lat) - 24) / 14, 0, 1) * np.clip((n - 0.35) * 2.2, 0, 1)
    greens = colorize(np.clip(n, 0, 1), [(0, '#2f5d2a'), (0.5, '#4d7a35'), (1, '#6f8f45')])
    desert = colorize(np.clip(n, 0, 1), [(0, '#b8925a'), (1, '#dcc08a')])
    landc = mix(greens, desert, dry)
    ocean = colorize(np.clip(0.5 + (fbm((H, W), 3, 4, 1404) - 0.5) * 0.6 - land * 0.0, 0, 1), [(0, '#0b2a6b'), (1, '#1d4f9c')])
    shallow = np.clip(cv2.GaussianBlur(land, (0, 0), 10) * 1.5, 0, 1) * (1 - land)
    ocean = mix(ocean, hexrgb('#2a7fb8'), shallow * 0.6)
    img = mix(ocean, landc, land)
    ice = np.clip((np.abs(lat) - 76) / 4, 0, 1) + np.clip((np.abs(lat) - 62) / 8, 0, 1) * land * 0.8
    img = mix(img, hexrgb('#f4f8ff'), np.clip(ice, 0, 1))
    cl = fbm((H, W), 6, 8, 1405, 0.6)
    ww = (fbm((H, W), 3, 3, 1407) - 0.5) * 60
    yy2 = np.clip(yy + ww, 0, H - 1).astype(np.float32); xx2 = (xx + ww * 2) % W
    cl = cv2.remap(cl, xx2.astype(np.float32), yy2, cv2.INTER_LINEAR)
    swirl = fbm((H, W), 16, 4, 1406)
    clouds = np.clip((cl * 0.85 + swirl * 0.3 - 0.6) * 4.0, 0, 1)
    clouds *= np.clip(1.2 - np.exp(-((np.abs(lat) - 5) / 8) ** 2) * 0.6, 0.3, 1)
    img = mix(img, hexrgb('#ffffff'), clouds * 0.92)
    save('earth', img, None, quality=90)

def main():
    which = sys.argv[1:] or None
    jobs = [dropcloth, floorboards, wallpaper, plaster, quilt, linen, darkwood, bookcloth, pages, paint, paper, wrapper, metal,
            palette_wood, curtain, painting_sunset, painting_circles, painting_swirls, regolith, foil, hull, stars, earth]
    for j in jobs:
        if which and j.__name__ not in which: continue
        j()

if __name__ == '__main__':
    main()
