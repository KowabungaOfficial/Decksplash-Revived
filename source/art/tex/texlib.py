# Decksplash Revived 1.9.22 - texture kit for the custom maps (tileable PBR sets, painted look).
# Every set: NAME_a.jpg (colour, sRGB), NAME_n.jpg (normal: x in R, y in G, OpenGL / Unity convention),
# NAME_m.jpg (R metallic, G ambient occlusion, B smoothness), NAME_e.jpg (glow, optional).
# All noise is tileable (spectral synthesis with the FFT, Voronoi on a wrapped point set), so every texture repeats
# seamlessly. Python 3 + numpy + OpenCV + SciPy.
import os
import numpy as np
import cv2
from scipy.spatial import cKDTree

OUT = os.environ.get('DSR_TEX_OUT', os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'assets', 'maps'))
os.makedirs(OUT, exist_ok=True)


# ---------------------------------------------------------------- noise
def fractal(N, beta=2.0, lo=1.0, hi=None, seed=0, aniso=(1.0, 1.0)):
    """Tileable fractal noise (spectrum ~ 1/f^beta between frequencies lo..hi cycles per tile), 0..1."""
    r = np.random.default_rng(seed)
    w = r.standard_normal((N, N))
    fy = np.fft.fftfreq(N)[:, None] * N * aniso[1]
    fx = np.fft.fftfreq(N)[None, :] * N * aniso[0]
    f = np.sqrt(fx * fx + fy * fy)
    f[0, 0] = 1
    amp = 1.0 / f ** (beta / 2.0)
    amp[f < lo] = 0
    if hi is not None: amp[f > hi] *= np.exp(-((f[f > hi] - hi) / max(1.0, hi * 0.25)) ** 2)
    out = np.real(np.fft.ifft2(np.fft.fft2(w) * amp))
    out -= out.min(); out /= max(1e-9, out.max())
    return out


def band(N, f0, f1, seed=0):
    return fractal(N, beta=0.0, lo=f0, hi=f1, seed=seed)


def ridged(N, beta=2.0, lo=2, seed=0):
    n = fractal(N, beta, lo, seed=seed) * 2 - 1
    return 1 - np.abs(n)


def warp(img, dx, dy, amount):
    """Moves each pixel by (dx, dy) * amount pixels (dx, dy in -1..1), wrapping."""
    N = img.shape[0]
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    mx = (xx + dx.astype(np.float32) * amount) % N
    my = (yy + dy.astype(np.float32) * amount) % N
    return cv2.remap(img.astype(np.float32), mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)


def blur(a, sigma):
    """Gaussian blur that wraps around the edges (tileable)."""
    if sigma <= 0: return a
    a = np.asarray(a, np.float32)
    p = min(int(sigma * 3) + 2, a.shape[0])
    pad = ((p, p), (p, p)) + (((0, 0),) if a.ndim == 3 else ())
    b = cv2.GaussianBlur(np.pad(a, pad, mode='wrap'), (0, 0), sigma)
    return b[p:-p, p:-p]


def voronoi(N, count, seed=0, jitter=1.0, points=None, aspect=(1.0, 1.0)):
    """Tileable Voronoi: F1, F2 (pixels) and cell index per pixel."""
    r = np.random.default_rng(seed)
    if points is None:
        g = int(np.ceil(np.sqrt(count)))
        base = np.stack(np.meshgrid((np.arange(g) + 0.5) / g, (np.arange(g) + 0.5) / g), -1).reshape(-1, 2)[:count]
        points = (base + (r.random((len(base), 2)) - 0.5) * jitter / g) % 1.0
    P = points * N
    tiles = np.concatenate([P + np.array([dx, dy]) * N for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
    ids = np.tile(np.arange(len(P)), 9)
    tree = cKDTree(tiles * np.array(aspect))
    yy, xx = np.mgrid[0:N, 0:N]
    q = np.stack([xx.ravel() + 0.5, yy.ravel() + 0.5], -1) * np.array(aspect)
    d, i = tree.query(q, k=2, workers=2)
    return d[:, 0].reshape(N, N), d[:, 1].reshape(N, N), ids[i[:, 0]].reshape(N, N), points


def per_cell(cid, seed, lo=0.0, hi=1.0):
    r = np.random.default_rng(seed)
    v = r.uniform(lo, hi, int(cid.max()) + 1)
    return v[cid]


# ---------------------------------------------------------------- layouts
def tile_grid(N, nx, ny, stagger=0.0, seed=0):
    """Rectangular tiles: cell id, local u/v (0..1) and distance to the nearest joint in pixels."""
    yy, xx = np.mgrid[0:N, 0:N] + 0.5
    gy = yy * ny / N
    row = np.floor(gy).astype(int)
    gx = xx * nx / N + (row % 2) * stagger
    col = np.floor(gx).astype(int) % nx
    u, v = gx - np.floor(gx), gy - row
    edge = np.minimum(np.minimum(u, 1 - u) * N / nx, np.minimum(v, 1 - v) * N / ny)
    return (row % ny) * nx + col, u, v, edge


def planks(N, rows, min_len, max_len, seed=0, vertical=False):
    """Boards in rows with random lengths: board id, u along, v across, distance to the board edge (pixels), end dist."""
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:N, 0:N] + 0.5
    if vertical: xx, yy = yy, xx
    row = np.floor(yy * rows / N).astype(int) % rows
    v = yy * rows / N - np.floor(yy * rows / N)
    bid = np.zeros((N, N), int); u = np.zeros((N, N)); endd = np.zeros((N, N))
    k = 0
    for rr in range(rows):
        cuts = [r.uniform(0, 1)]
        while True:
            L = r.uniform(min_len, max_len)
            if cuts[-1] + L >= cuts[0] + 1 - min_len * 0.5: break
            cuts.append(cuts[-1] + L)
        cuts = np.array(cuts) % 1.0
        cuts.sort()
        m = row == rr
        x = xx[m] / N
        idx = np.searchsorted(cuts, x, side='right') - 1          # -1 means wrapped from the last board
        start = np.where(idx >= 0, cuts[idx % len(cuts)], cuts[-1] - 1)
        nxt = np.where(idx + 1 < len(cuts), cuts[(idx + 1) % len(cuts)], cuts[0] + 1)
        bid[m] = k + (idx % len(cuts))
        u[m] = (x - start) / (nxt - start)
        endd[m] = np.minimum(x - start, nxt - x) * N
        k += len(cuts)
    side = np.minimum(v, 1 - v) * N / rows
    if vertical: bid, u, v, side, endd = bid.T, u.T, v.T, side.T, endd.T
    return bid, u, v, side, endd


def hex_grid(N, cols, seed=0):
    """Pointy hexagons, 'cols' across (tileable when the tile is square: rows = cols * 2/sqrt3 rounded to even)."""
    rows = int(round(cols * 2 / np.sqrt(3) / 2)) * 2
    pts = []
    for j in range(rows):
        for i in range(cols):
            pts.append(((i + 0.5 * (j % 2) + 0.25) / cols, (j + 0.5) / rows))
    f1, f2, cid, _ = voronoi(N, 0, seed, points=np.array(pts) % 1.0)
    return cid, (f2 - f1) * 0.5


# ---------------------------------------------------------------- shading helpers
def bevel(edge, width):
    """0 at a joint rising to 1 at 'width' pixels in (rounded)."""
    t = np.clip(edge / max(1e-6, width), 0, 1)
    return np.sin(t * np.pi / 2)


def normal_map(h, strength):
    """Height (0..1) to a tangent-space normal map, x in R and y in G (Unity / OpenGL convention)."""
    h = h.astype(np.float32)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    nx, ny, nz = -dx, dy, np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.dstack([nx / l * 0.5 + 0.5, ny / l * 0.5 + 0.5, nz / l * 0.5 + 0.5])


def cavity(h, sigma):
    """Positive in dips (for dirt / occlusion), negative on ridges (for wear)."""
    return blur(h, sigma) - h


def ao_from_height(h, sigma=6.0, strength=2.5):
    return np.clip(1 - np.maximum(cavity(h, sigma), 0) * strength, 0, 1)


def hexc(c):
    c = c.lstrip('#'); return np.array([int(c[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def ramp(t, stops):
    """Colour ramp: t 0..1 through [(pos, '#rrggbb'), ...]."""
    ps = np.array([p for p, _ in stops]); cs = np.array([hexc(c) for _, c in stops])
    t = np.clip(t, ps[0], ps[-1])
    out = np.zeros(t.shape + (3,))
    for k in range(3): out[..., k] = np.interp(t, ps, cs[:, k])
    return out


def mix(a, b, t):
    t = np.asarray(t)
    if t.ndim == 2 and (np.ndim(a) in (1, 3) or np.ndim(b) in (1, 3)): t = t[..., None]
    return a * (1 - t) + b * t


def overlay(base, layer, amount=1.0):
    o = np.where(base < 0.5, 2 * base * layer, 1 - 2 * (1 - base) * (1 - layer))
    return mix(base, o, amount)


def shade(col, k):
    return np.clip(col * (np.asarray(k)[..., None] if np.ndim(k) == 2 else k), 0, 1)


def hue_jitter(col, amount, field):
    """Shifts hue / value a little per pixel by 'field' (-1..1)."""
    hsv = cv2.cvtColor(np.clip(col, 0, 1).astype(np.float32), cv2.COLOR_RGB2HSV)
    hsv[..., 0] = (hsv[..., 0] + field * amount * 360) % 360
    return cv2.cvtColor(hsv, cv2.COLOR_HSV2RGB)


def painted(col, strength=0.35, seed=0):
    """The game's painted look: soft brush-stroke streaks in the colour (not in the shape)."""
    N = col.shape[0]
    s1 = fractal(N, 2.4, 6, seed=seed, aniso=(0.25, 1.0))
    s2 = fractal(N, 2.4, 6, seed=seed + 1, aniso=(1.0, 0.25))
    m = band(N, 2, 6, seed + 2)
    streak = np.where(m > 0.5, s1, s2)
    return np.clip(col * (1 + (streak - 0.5)[..., None] * strength), 0, 1)


def splatter(N, count, rmin, rmax, seed=0, drops=6):
    """Paint splats (0..1 masks): round blobs with ragged edges and a ring of droplets, tileable."""
    r = np.random.default_rng(seed)
    m = np.zeros((N * 3, N * 3), np.float32)
    for _ in range(count):
        cx, cy = r.uniform(0, N, 2) + N
        rad = r.uniform(rmin, rmax)
        cv2.circle(m, (int(cx), int(cy)), int(rad), 1.0, -1, cv2.LINE_AA)
        for k in range(r.integers(4, 9)):
            a = r.uniform(0, 2 * np.pi); d = rad * r.uniform(0.6, 1.1); rr = rad * r.uniform(0.25, 0.5)
            cv2.circle(m, (int(cx + np.cos(a) * d), int(cy + np.sin(a) * d)), int(rr), 1.0, -1, cv2.LINE_AA)
        for k in range(drops):
            a = r.uniform(0, 2 * np.pi); d = rad * r.uniform(1.3, 2.6); rr = max(1, rad * r.uniform(0.05, 0.16))
            cv2.circle(m, (int(cx + np.cos(a) * d), int(cy + np.sin(a) * d)), int(rr), 1.0, -1, cv2.LINE_AA)
    t = sum(m[y * N:(y + 1) * N, x * N:(x + 1) * N] for y in range(3) for x in range(3))
    return np.clip(t, 0, 1)


# ---------------------------------------------------------------- output
def to8(a):
    return np.clip(np.asarray(a) * 255 + 0.5, 0, 255).astype(np.uint8)


def save_set(name, albedo, height=None, strength=4.0, metal=0.0, ao=None, smooth=0.3, emission=None, normal=None, quality=90):
    """Writes NAME_a/_n/_m(/_e).jpg. 'metal' and 'smooth' are numbers or maps (0..1); 'ao' a map or None (from height)."""
    N = albedo.shape[0]
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor(to8(albedo), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, quality])
    if normal is None:
        normal = normal_map(height if height is not None else np.zeros((N, N)), strength)
    cv2.imwrite(os.path.join(OUT, name + '_n.jpg'), cv2.cvtColor(to8(normal), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 94])
    if ao is None: ao = ao_from_height(height) if height is not None else np.ones((N, N))
    mm = np.dstack([np.broadcast_to(metal, (N, N)), np.broadcast_to(ao, (N, N)), np.broadcast_to(smooth, (N, N))])
    cv2.imwrite(os.path.join(OUT, name + '_m.jpg'), cv2.cvtColor(to8(mm), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 92])
    if emission is not None:
        cv2.imwrite(os.path.join(OUT, name + '_e.jpg'), cv2.cvtColor(to8(emission), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, quality])
    print('  ' + name, N)


def contact(names, out, size=256):
    """A contact sheet of colour / normal / mask for checking."""
    rows = []
    for n in names:
        ims = []
        for k in ('a', 'n', 'm', 'e'):
            p = os.path.join(OUT, n + '_' + k + '.jpg')
            ims.append(cv2.resize(cv2.imread(p), (size, size)) if os.path.exists(p) else np.zeros((size, size, 3), np.uint8))
        row = np.concatenate(ims, 1)
        cv2.putText(row, n, (6, 20), cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 255), 2)
        rows.append(row)
    cv2.imwrite(out, np.concatenate(rows, 0))


# ---------------------------------------------------------------- material generators (shared engines, per-map looks)
def wood_planks(name, N=1024, rows=12, min_len=0.3, max_len=0.65, early='#c79b6a', late='#8a5d35', tint_var=0.12,
                silver=0.0, gap=2.0, gap_col='#24180f', nails=True, nail_col='#4a443d', stain=None, seed=0, smooth=0.28,
                vertical=False, painted_amt=0.16, knots=0.6, ring_freq=3.2):
    """Planks with real-looking grain: long wavy growth rings (cathedral figure), fibres, knots, per-board tone,
    bevelled edges, gaps and nail heads."""
    r = np.random.default_rng(seed)
    bid, u, v, side, endd = planks(N, rows, min_len, max_len, seed, vertical)
    nb = int(bid.max()) + 1
    off = r.uniform(0, 50, nb); tone = r.uniform(-1, 1, nb); slope = r.uniform(-0.4, 0.4, nb)
    # coordinates along (a) and across (b) the board in board units
    a = u * r.uniform(0.8, 1.2, nb)[bid] * 4.0
    b = v
    wl = fractal(N, 2.6, 1, seed=seed + 1, aniso=(0.15, 1.0) if not vertical else (1.0, 0.15)) - 0.5
    ws = fractal(N, 2.2, 3, seed=seed + 2, aniso=(0.1, 1.0) if not vertical else (1.0, 0.1)) - 0.5
    # cathedral arcs: rings around a centre line that drifts along the board
    centre = 0.5 + 0.35 * np.sin(a * 0.9 + off[bid]) + slope[bid] * (a - 2)
    ring_pos = np.sqrt(np.abs(b - centre) * 2.2 + (wl * 0.9) ** 2 + 0.002) * ring_freq + off[bid] + ws * 0.5
    ring = ring_pos - np.floor(ring_pos)
    late_m = np.clip((ring - 0.62) / 0.3, 0, 1) ** 1.5
    fib = fractal(N, 1.2, 60, seed=seed + 3, aniso=(0.02, 1.0) if not vertical else (1.0, 0.02))
    col = mix(hexc(early), hexc(late), late_m * 0.85)
    col = col * (0.93 + 0.12 * fib[..., None])
    col = col * (1 + tone[bid] * tint_var)[..., None]
    # knots
    if knots > 0:
        kx, ky = r.random(int(14 * knots)), r.random(int(14 * knots))
        yy, xx = np.mgrid[0:N, 0:N] / N
        for x0, y0 in zip(kx, ky):
            dx = ((xx - x0 + 0.5) % 1) - 0.5; dy = ((yy - y0 + 0.5) % 1) - 0.5
            if vertical: dx, dy = dy, dx
            d = np.sqrt((dx * 3.5) ** 2 + (dy * 9) ** 2)
            col = mix(col, hexc(late) * 0.7, np.clip(1 - d / 0.07, 0, 1) * 0.9)
            ringk = 0.5 + 0.5 * np.sin(d * 260)
            col = mix(col, hexc(late) * 0.85, np.clip(1 - d / 0.14, 0, 1) * ringk * 0.35)
    if silver > 0:
        sil = np.clip((fractal(N, 2.0, 2, seed=seed + 4) - 0.45) * 2.5, 0, 1) * silver
        grey = np.dot(col, [0.33, 0.33, 0.34])[..., None] * hexc('#e8e4dc') * 1.15
        col = mix(col, grey, sil)
    if stain is not None:
        col = mix(col, hexc(stain[0]), np.clip((fractal(N, 2.2, 3, seed=seed + 5) - 0.6) * 3, 0, 1) * stain[1])
    edge = np.minimum(side, endd)
    plank = np.clip((edge - gap * 0.5) / 1.5, 0, 1)
    h = 0.1 + 0.7 * bevel(edge - gap * 0.5, 5) + 0.06 * (1 - late_m) + 0.05 * fib
    metal = np.zeros((N, N))
    if nails:
        near = (endd > 4) & (endd < 11)
        nail = near & ((np.abs(v - 0.25) < 0.05) | (np.abs(v - 0.75) < 0.05)) if not vertical else near & ((np.abs(u - 0.25) < 0.05) | (np.abs(u - 0.75) < 0.05))
        col = mix(col, hexc(nail_col), nail * 0.9)
        h = h - nail * 0.05
        metal = nail.astype(float) * 0.85
    col = mix(hexc(gap_col), col, plank)
    col = painted(col, painted_amt, seed)
    ao = ao_from_height(h, 4, 2.0) * (0.45 + 0.55 * plank)
    save_set(name, col, h, strength=6.0, metal=metal, smooth=smooth * (0.8 + 0.4 * late_m) + metal * 0.3, ao=ao)


def stone_blocks(name, N=1024, cols=3, rows=5, stagger=0.5, palette=None, joint_col='#9b8a70', joint=3.0, chip=4.0,
                 pits=0.5, seed=0, smooth=0.15, painted_amt=0.16, moss=None, rough=1.0):
    """Ashlar blocks with chipped, uneven edges, tonal variation, pits and wear."""
    r = np.random.default_rng(seed)
    cid, u, v, edge = tile_grid(N, cols, rows, stagger)
    wx = fractal(N, 2.2, 4, seed=seed + 1) - 0.5; wy = fractal(N, 2.2, 4, seed=seed + 2) - 0.5
    edge_w = warp(edge, wx, wy, chip) + (fractal(N, 2.0, 16, seed=seed + 3) - 0.5) * chip
    tone = per_cell(cid, seed + 4, 0, 1)
    n1 = fractal(N, 2.3, 3, seed=seed + 5); n2 = fractal(N, 1.8, 20, seed=seed + 6)
    palette = palette or [(0, '#cbb497'), (0.5, '#dcc8aa'), (1, '#eadac0')]
    col = ramp(np.clip(tone * 0.55 + n1 * 0.6 - 0.1, 0, 1), palette)
    col = col * (0.88 + 0.2 * n2[..., None])
    h = 0.25 + 0.65 * bevel(edge_w - joint * 0.5, 10) + 0.12 * (n1 - 0.5) * rough + 0.06 * n2 * rough
    if pits > 0:
        for k, (cnt, rad, thr) in enumerate([(3600, 3.2, 0.5), (700, 7.0, 0.75), (120, 12.0, 0.9)]):
            f1, f2, pc, _ = voronoi(N, cnt, seed + 10 + k)
            sz = per_cell(pc, seed + 20 + k, 0.4, 1.0)
            on = per_cell(pc, seed + 30 + k, 0, 1) > (1 - pits * (1 - thr) * 2)
            p = np.clip(1 - f1 / (rad * sz), 0, 1) * on
            h -= p * 0.35
            col = shade(col, 1 - 0.45 * p ** 0.7)
            rim = np.clip(1 - np.abs(f1 - rad * sz) / 1.2, 0, 1) * on
            col = mix(col, col * 1.12, rim * 0.5)
    if moss is not None:
        mm = np.clip((fractal(N, 2.4, 3, seed=seed + 7) - 0.58) * 3, 0, 1) * np.clip(1.3 - v, 0, 1)
        col = mix(col, hexc(moss), mm * 0.5)
    jm = np.clip((edge_w - joint * 0.5) / 1.5, 0, 1)
    grime = np.clip(1 - (edge_w - joint * 0.5) / 18.0, 0, 1) ** 2 * (0.5 + 0.5 * fractal(N, 2.0, 8, seed=seed + 8))
    col = shade(col, 1 - 0.28 * grime)
    col = shade(col, 0.82 + 0.3 * per_cell(cid, seed + 9, 0, 1) * (0.6 + 0.4 * n1))
    col = mix(hexc(joint_col) * (0.8 + 0.3 * n2[..., None]), col, jm)
    col = painted(col, painted_amt, seed)
    save_set(name, col, h, strength=7.0, smooth=smooth * (0.7 + 0.6 * jm), ao=ao_from_height(h, 5, 2.4) * (0.6 + 0.4 * jm))


def terrazzo_floor(name, N=1024, matrix=None, palette=None, chips=3200, fill=0.62, seed=0, smooth=0.7, painted_amt=0.08):
    """Polished terrazzo: angular chips of several sizes packed in a cement matrix."""
    r = np.random.default_rng(seed)
    matrix = matrix or [(0, '#d9d4ca'), (1, '#ebe6dc')]
    base = fractal(N, 2.4, 2, seed=seed)
    col = ramp(base, matrix) * (0.95 + 0.08 * fractal(N, 1.5, 40, seed=seed + 1))[..., None]
    h = np.full((N, N), 0.5)
    pal = np.array([hexc(c) for c in palette])
    for k, (cnt, f) in enumerate([(chips, fill), (chips // 4, fill * 0.95), (chips * 3, fill * 0.8)]):
        f1, f2, cid, _ = voronoi(N, cnt, seed + 10 + k, jitter=1.0)
        d = (f2 - f1) * 0.5
        size = per_cell(cid, seed + 20 + k, 0.3, 1.0)
        on = per_cell(cid, seed + 30 + k, 0, 1) < (0.55 if k != 2 else 0.35)
        cell_r = np.sqrt((N * N) / cnt) * 0.5
        chip = (d > cell_r * (1 - f * size)) & on
        pick = per_cell(cid, seed + 40 + k, 0, len(pal) - 0.001).astype(int)
        shadev = per_cell(cid, seed + 50 + k, 0.85, 1.1)
        col = np.where(chip[..., None], pal[pick] * shadev[..., None], col)
        h = np.where(chip, 0.52, h)
    col = painted(col, painted_amt, seed)
    save_set(name, col, h, strength=2.0, smooth=smooth, ao=np.ones((N, N)) * 0.98)


def painted_metal(name, N=512, paint='#e8f4f2', under='#5d6466', chips=0.35, seed=0, smooth=0.6, rust=None, scratches=0.5):
    """Painted steel (rails, posts, frames): glossy paint with chipped edges showing bare metal, fine scratches."""
    n = fractal(N, 2.2, 3, seed=seed)
    col = hexc(paint) * (0.95 + 0.08 * n)[..., None]
    chipm = np.clip((fractal(N, 1.6, 6, seed=seed + 1) - (1 - chips * 0.4)) * 8, 0, 1)
    sc = np.zeros((N, N))
    if scratches > 0:
        s = fractal(N, 0.8, 80, seed=seed + 2, aniso=(1.0, 0.02))
        sc = np.clip((s - 0.78) * 10, 0, 1) * scratches
    metalc = hexc(under) * (0.9 + 0.2 * fractal(N, 1.5, 40, seed=seed + 3))[..., None]
    col = mix(col, metalc, np.maximum(chipm, sc * 0.6))
    if rust is not None:
        rm = np.clip((fractal(N, 2.2, 4, seed=seed + 4) - 0.7) * 4, 0, 1) * chipm
        col = mix(col, hexc(rust), rm)
    h = 0.5 - chipm * 0.1 - sc * 0.03
    metal = np.maximum(chipm, sc * 0.6) * 0.9
    save_set(name, col, h, strength=3.0, metal=metal, smooth=smooth * (1 - chipm * 0.4))


def board_graphic(name, N=512, base='#fdf6ea', stripe='#18a7b5', stripe2='#ff6b5b', seed=0):
    """Surfboard: glossy resin over a base colour with two stripes along it (u along the board)."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    col = np.zeros((N, N, 3)) + hexc(base)
    d = np.minimum(xx, 1 - xx)          # stripes run along v, centred on u = 0 (the middle of the board)
    s1 = d < 0.06
    s2 = (d > 0.09) & (d < 0.12)
    col = np.where(s1[..., None], hexc(stripe), col)
    col = np.where(s2[..., None], hexc(stripe2), col)
    col = col * (0.96 + 0.06 * fractal(N, 2, 4, seed=seed))[..., None]
    save_set(name, col, None, smooth=0.9)


def square_tiles(name, N=1024, n=8, colours=None, weights=None, grout='#d9d3c6', gap=2.0, glaze=0.5, wonk=0.0, seed=0,
                 smooth=0.85, bevel_w=3.0, crackle=0.0, ny=None, stagger=0.0, pattern=None, strength=4.0, painted_amt=0.08):
    """Glazed square tiles (pool mosaic, zellige, saltillo): per-tile colour pick and tone, glaze pooling at the edges,
    handmade wobble (wonk), optional crackle; 'pattern(u, v, cid)' can paint a motif inside each tile."""
    r = np.random.default_rng(seed)
    ny = ny or n
    cid, u, v, edge = tile_grid(N, n, ny, stagger, seed)
    if wonk > 0:
        wx = fractal(N, 2.0, n * 1.5, seed=seed + 1) - 0.5; wy = fractal(N, 2.0, n * 1.5, seed=seed + 2) - 0.5
        edge = warp(edge, wx, wy, wonk) + (fractal(N, 2.0, n * 6, seed=seed + 3) - 0.5) * wonk * 0.6
    colours = colours or ['#7fd0d6']
    w = np.array(weights or [1] * len(colours), float); w /= w.sum()
    pal = np.array([hexc(c) for c in colours])
    pick = np.searchsorted(np.cumsum(w), per_cell(cid, seed + 4, 0, 0.9999))
    tone = per_cell(cid, seed + 5, 0.9, 1.08)
    col = pal[pick] * tone[..., None]
    if pattern is not None:
        col = pattern(u, v, cid, col)
    t = np.clip((edge - gap * 0.5) / 1.2, 0, 1)
    pool = np.clip(1 - (edge - gap * 0.5) / (N / n * 0.18), 0, 1) * glaze
    col = col * (1 - 0.18 * pool[..., None])
    col = col * (0.96 + 0.06 * fractal(N, 2.0, n * 2, seed=seed + 6))[..., None]
    if crackle > 0:
        f1, f2, _, _ = voronoi(N, int(n * n * 12), seed + 7)
        cr = np.clip(1 - (f2 - f1) / 1.2, 0, 1) * crackle
        col = shade(col, 1 - 0.25 * cr)
    gc = hexc(grout) * (0.9 + 0.15 * fractal(N, 1.8, 20, seed=seed + 8))[..., None]
    col = mix(gc, col, t)
    col = painted(col, painted_amt, seed)
    h = 0.2 + 0.7 * t * bevel(edge - gap * 0.5, bevel_w) + 0.03 * fractal(N, 2.0, n * 3, seed=seed + 9) * t
    save_set(name, col, h, strength=strength, smooth=mix(0.25, smooth, t), ao=ao_from_height(h, 3, 1.4))


def veined_stone(name, N=1024, base=None, vein='#7a7a80', vein_amt=0.6, pores=0.0, slabs=(2, 2), joint='#cfc8bb', seed=0,
                 smooth=0.75, layered=False, painted_amt=0.06):
    """Marble / travertine slabs: warped vein network (or horizontal strata when layered), pores, fine joints."""
    base = base or [(0, '#e9e6e0'), (1, '#f7f5f1')]
    n = fractal(N, 2.4, 2, seed=seed)
    wx = fractal(N, 2.2, 2, seed=seed + 1) - 0.5; wy = fractal(N, 2.2, 2, seed=seed + 2) - 0.5
    if layered:
        yy, xx = np.mgrid[0:N, 0:N] / N
        strata = np.sin((yy * 9 + wx * 0.8 + 0.4 * fractal(N, 2.0, 6, seed=seed + 3)) * 2 * np.pi) * 0.5 + 0.5
        col = ramp(np.clip(strata * 0.45 + n * 0.55, 0, 1), base)
        veins = np.clip((strata - 0.9) * 6, 0, 1) * vein_amt
    else:
        veins = np.zeros((N, N))
        for k, (hi, amt, width, wamt) in enumerate([(4, 1.0, 0.012, 0.10), (6, 0.7, 0.007, 0.07), (9, 0.5, 0.004, 0.05), (14, 0.35, 0.003, 0.03)]):
            wsx = fractal(N, 2.0, 2, hi=24, seed=seed + 11 + k) - 0.5; wsy = fractal(N, 2.0, 2, hi=24, seed=seed + 21 + k) - 0.5
            f = warp(fractal(N, 3.0, 1, hi=hi, seed=seed + 4 + k), wsx, wsy, N * wamt)
            thick = width * (0.4 + 1.2 * fractal(N, 2.5, 1, hi=6, seed=seed + 31 + k))
            v = np.clip(1 - np.abs(f - 0.5) / thick, 0, 1) ** 1.5
            veins = np.maximum(veins, v * amt * vein_amt)
        halo = blur(veins, 4) * 0.35
        veins = np.maximum(veins, halo)
        col = ramp(n * 0.5 + 0.25, base)
    col = mix(col, hexc(vein), veins)
    h = 0.5 - 0.05 * veins
    if pores > 0:
        f1, f2, cid, _ = voronoi(N, int(3000 * pores), seed + 6, aspect=(1.0, 0.35) if layered else (1.0, 1.0))
        on = per_cell(cid, seed + 7, 0, 1) < 0.5
        sz = per_cell(cid, seed + 8, 0.8, 3.0)
        p = np.clip(1 - f1 / sz, 0, 1) * on
        col = shade(col, 1 - 0.35 * p)
        h = h - 0.3 * p
    cid, u, v, edge = tile_grid(N, slabs[0], slabs[1], 0.5 if slabs[1] > 1 else 0, seed)
    tone = per_cell(cid, seed + 9, 0.94, 1.05)
    col = col * tone[..., None]
    t = np.clip((edge - 1.0) / 1.0, 0, 1)
    col = mix(hexc(joint), col, t)
    h = h * t + 0.3 * (1 - t)
    col = painted(col, painted_amt, seed)
    save_set(name, col, h, strength=3.0, smooth=smooth * (0.5 + 0.5 * t) * (1 - 0.3 * (h < 0.4)), ao=ao_from_height(h, 3, 1.2))


def plaster(name, N=1024, stops=None, trowel=0.5, seed=0, smooth=0.2, cracks=0.0, painted_amt=0.08, stains=0.0):
    """Lime plaster / stucco: soft cloudy tone, trowel sweeps, fine sand texture, hairline cracks, rain stains."""
    stops = stops or [(0, '#ece6da'), (1, '#f8f4ec')]
    n = fractal(N, 2.6, 2, seed=seed)
    tr = fractal(N, 2.0, 4, seed=seed + 1, aniso=(1.0, 0.3))
    sweep = np.sin((tr * 6 + n * 2) * np.pi) * 0.5 + 0.5
    col = ramp(np.clip(n * 0.7 + sweep * 0.3 * trowel, 0, 1), stops)
    sandn = fractal(N, 1.0, 120, seed=seed + 2)
    col = col * (0.97 + 0.05 * sandn)[..., None]
    h = 0.5 + 0.1 * sweep * trowel + 0.08 * sandn
    if cracks > 0:
        cr = np.clip((ridged(N, 1.9, 5, seed=seed + 3) - 0.93) * 12, 0, 1) * (fractal(N, 2, 3, seed=seed + 4) > 0.55) * cracks
        col = shade(col, 1 - 0.4 * cr); h = h - 0.2 * cr
    if stains > 0:
        yy = np.mgrid[0:N, 0:N][0] / N
        st = np.clip(fractal(N, 2.0, 6, seed=seed + 5, aniso=(1.0, 0.1)) - 0.55, 0, 1) * 2 * stains
        col = shade(col, 1 - 0.25 * st)
    col = painted(col, painted_amt, seed)
    save_set(name, col, h, strength=3.0, smooth=smooth + 0.1 * sweep * trowel)


def brushed_metal(name, N=512, c='#c9ccd0', seed=0, smooth=0.75, wear=0.2):
    s = fractal(N, 0.9, 80, seed=seed, aniso=(1.0, 0.01))
    n = fractal(N, 2.2, 3, seed=seed + 1)
    col = hexc(c) * (0.9 + 0.12 * s + 0.06 * n)[..., None]
    sm = smooth * (0.85 + 0.15 * s) - wear * np.clip((n - 0.7) * 3, 0, 1)
    save_set(name, col, 0.5 + 0.03 * s, strength=1.0, metal=1.0, smooth=sm)


def foliage(name, N=512, dark='#23462a', mid='#3f7a3a', light='#86b65a', seed=0, count=2600, flowers=None, flower_amt=0.0):
    """Clumped leaves seen from a distance (hedges, cypress, bougainvillea): leaf cells shaded by a lumpy height."""
    f1, f2, cid, _ = voronoi(N, count, seed, aspect=(1.0, 0.55))
    lump = fractal(N, 2.4, 4, seed=seed + 1)
    tone = per_cell(cid, seed + 2, 0, 1)
    leafsh = np.clip(1 - f1 / ((N * N / count) ** 0.5 * 0.7), 0, 1)
    t = np.clip(lump * 0.7 + tone * 0.3 + leafsh * 0.2 - 0.1, 0, 1)
    col = ramp(t, [(0, dark), (0.55, mid), (1, light)])
    gap = np.clip(1 - (f2 - f1) / 1.6, 0, 1)
    col = shade(col, 1 - 0.5 * gap - 0.35 * (1 - lump))
    if flowers:
        fm = (per_cell(cid, seed + 3, 0, 1) < flower_amt) & (lump > 0.4)
        pal = np.array([hexc(c) for c in flowers])
        pick = per_cell(cid, seed + 4, 0, len(pal) - 0.001).astype(int)
        col = np.where(fm[..., None], pal[pick] * (0.75 + 0.35 * leafsh[..., None]), col)
    h = lump * 0.6 + leafsh * 0.3 - gap * 0.3
    save_set(name, col, h, strength=5.0, smooth=0.35, ao=ao_from_height(h, 4, 2.5))


def clay(name, N=512, c='#c4683f', seed=0, smooth=0.2, bands=0.0):
    n = fractal(N, 2.3, 3, seed=seed); fine = fractal(N, 1.2, 60, seed=seed + 1)
    col = hexc(c) * (0.88 + 0.18 * n + 0.06 * fine)[..., None]
    if bands > 0:
        yy = np.mgrid[0:N, 0:N][0] / N
        col = col * (1 - bands * 0.08 * (np.sin(yy * 2 * np.pi * 30) * 0.5 + 0.5))[..., None]
    col = mix(col, hexc('#efe2cf'), np.clip((fractal(N, 2.0, 5, seed=seed + 2) - 0.72) * 3, 0, 1) * 0.35)
    save_set(name, col, 0.5 + 0.1 * n + 0.05 * fine, strength=2.0, smooth=smooth)
