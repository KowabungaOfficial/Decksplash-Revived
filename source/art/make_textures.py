# Paints tileable textures for the DeckSplash Revival custom maps, colour-matched to the game's own textures.
# Each texture: res/tex_<name>.jpg (albedo, sRGB) and res/tex_<name>_n.png (normal map, Unity "DXT5nm" layout: x in A, y in G).
# The in-game BrushStrokes shader paints its brush-stroke pass over these, like it does over the originals.
import os, sys
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'res')
PREVIEW = sys.argv[1] if len(sys.argv) > 1 else None
N = 512
rng = np.random.default_rng(1404)

# ---------------- tileable noise ----------------
def lattice(size, cells, seed):
    r = np.random.default_rng(seed)
    g = r.random((cells, cells))
    # smooth (cosine) interpolation on a wrapping lattice
    t = np.arange(size) * cells / size
    i0 = np.floor(t).astype(int) % cells
    i1 = (i0 + 1) % cells
    f = t - np.floor(t)
    f = f * f * (3 - 2 * f)
    a = g[i0][:, i0] * (1 - f)[None, :] + g[i0][:, i1] * f[None, :]
    b = g[i1][:, i0] * (1 - f)[None, :] + g[i1][:, i1] * f[None, :]
    return a * (1 - f)[:, None] + b * f[:, None]

def lattice2(size, cx, cy, seed):
    # anisotropic version: cx cells across, cy cells down (streaks when cx << cy)
    r = np.random.default_rng(seed)
    g = r.random((cy, cx))
    def axis(cells):
        t = np.arange(size) * cells / size
        i0 = np.floor(t).astype(int) % cells
        f = t - np.floor(t); f = f * f * (3 - 2 * f)
        return i0, (i0 + 1) % cells, f
    xi0, xi1, fx = axis(cx); yi0, yi1, fy = axis(cy)
    a = g[yi0][:, xi0] * (1 - fx)[None, :] + g[yi0][:, xi1] * fx[None, :]
    b = g[yi1][:, xi0] * (1 - fx)[None, :] + g[yi1][:, xi1] * fx[None, :]
    return a * (1 - fy)[:, None] + b * fy[:, None]

def fbm(size, base, octaves, seed, gain=0.5):
    out = np.zeros((size, size)); amp = 1.0; tot = 0
    for o in range(octaves):
        cells = base * (2 ** o)
        if cells > size: break
        out += amp * lattice(size, cells, seed + o * 17); tot += amp; amp *= gain
    return out / tot

def blur_wrap(a, r):
    # box blur (wrapping) repeated 3x ~ gaussian
    if r <= 0: return a
    for _ in range(3):
        k = 2 * r + 1
        a = sum(np.roll(a, s, 0) for s in range(-r, r + 1)) / k
        a = sum(np.roll(a, s, 1) for s in range(-r, r + 1)) / k
    return a

def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * strength
    nx, ny, nz = -dx, dy, np.ones_like(h)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    nx, ny = nx / l, ny / l
    X = np.clip((nx * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)
    Y = np.clip((ny * 0.5 + 0.5) * 255, 0, 255).astype(np.uint8)
    # DXT5nm layout read by UnpackNormal on PC: x from alpha, y from green
    return np.dstack([Y, Y, Y, X])

def save(name, rgb, height, strength):
    rgb = np.clip(rgb, 0, 1)
    Image.fromarray((rgb * 255 + 0.5).astype(np.uint8), 'RGB').save(os.path.join(OUT, 'tex_' + name + '.jpg'), quality=92, subsampling=0)
    Image.fromarray(normal_from_height(height, strength), 'RGBA').save(os.path.join(OUT, 'tex_' + name + '_n.png'), optimize=True)
    print('  ', name)

def hexrgb(h):
    h = h.lstrip('#'); return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])

def mix(a, b, t):
    t = t[..., None] if np.ndim(t) == 2 else t
    return a * (1 - t) + b * t

def colorize(t, stops):
    # t: 0..1 map -> gradient through colour stops [(pos, '#rrggbb'), ...]
    out = np.zeros(t.shape + (3,))
    ps = [p for p, _ in stops]; cs = [hexrgb(c) for _, c in stops]
    for i in range(len(stops) - 1):
        a, b = ps[i], ps[i + 1]
        m = (t >= a) & (t <= b) if i == len(stops) - 2 else (t >= a) & (t < b)
        f = np.clip((t - a) / max(1e-6, b - a), 0, 1)
        out[m] = (cs[i] * (1 - f[..., None]) + cs[i + 1] * f[..., None])[m]
    out[t < ps[0]] = cs[0]; out[t > ps[-1]] = cs[-1]
    return out

Y, X = np.mgrid[0:N, 0:N] / N

# ---------------- tile / block grids ----------------
def grid(nx, ny, offset_rows=0.0, seed=0):
    """Per-pixel cell id, local coords (0..1) and distance to the nearest joint (in cell units) for a running-bond grid."""
    gy = Y * ny
    row = np.floor(gy).astype(int)
    gx = X * nx + (row % 2) * offset_rows
    col = np.floor(gx).astype(int) % nx
    lx, ly = gx - np.floor(gx), gy - row
    edge = np.minimum(np.minimum(lx, 1 - lx) * (1.0 / ny) * nx, np.minimum(ly, 1 - ly))   # roughly square units
    cid = (row % ny) * 1000 + col
    return cid, lx, ly, np.minimum(np.minimum(lx, 1 - lx), np.minimum(ly, 1 - ly)), edge

def per_cell(cid, seed, lo, hi):
    r = np.random.default_rng(seed)
    ids, inv = np.unique(cid, return_inverse=True)
    v = r.uniform(lo, hi, len(ids))
    return v[inv].reshape(cid.shape)

# ---------------- textures ----------------
def pool_tiles():
    # light aqua pool tiles (8 x 8 per repeat) with white grout, a few darker tiles, soft water stains
    cid, lx, ly, e, _ = grid(8, 8)
    tile_v = per_cell(cid, 11, -0.06, 0.06)
    dark = per_cell(cid, 12, 0, 1) > 0.93
    n1 = fbm(N, 4, 5, 21)
    n2 = fbm(N, 16, 4, 22)
    base = colorize(np.clip(0.5 + tile_v * 3 + (n1 - 0.5) * 0.6, 0, 1), [(0, '#4fb7c4'), (0.5, '#6fcbd3'), (1, '#93dde0')])
    base = np.where(dark[..., None], base * np.array([0.72, 0.86, 0.95]), base)
    # glaze highlight towards tile centres, grime towards edges
    glaze = np.clip(1 - np.hypot(lx - 0.42, ly - 0.38) * 1.6, 0, 1) ** 2
    base = base + glaze[..., None] * 0.06
    grout_w = 0.055
    grout = np.clip((grout_w - e) / 0.02, 0, 1)
    grout_col = colorize(n2, [(0, '#c9d6d2'), (1, '#eef3ee')])
    rgb = mix(base, grout_col, grout)
    stain = np.clip((fbm(N, 3, 5, 23) - 0.58) * 3, 0, 1) * 0.18
    rgb = rgb * (1 - stain[..., None] * np.array([0.6, 0.4, 0.3]))
    height = np.clip(e / grout_w, 0, 1) ** 0.5 + (n2 - 0.5) * 0.05
    save('pool_tiles', rgb, height, 6.0)

def planks():
    # boardwalk planks: 6 boards per repeat, staggered butt joints, warm wood like the game's ramps
    nb = 6
    gy = Y * nb
    row = np.floor(gy).astype(int)
    ly = gy - row
    shift = per_cell(row, 31, 0, 1)
    gx = (X + shift) * 2.0                      # two plank lengths per repeat
    seg = np.floor(gx).astype(int)
    lx = gx - seg
    cid = row * 10 + (seg % 2)
    tone = per_cell(cid, 32, 0, 1)
    grain = 0.5 * lattice2(N, 4, 96, 33) + 0.3 * lattice2(N, 8, 192, 35) + 0.2 * lattice2(N, 2, 48, 36)
    knots = fbm(N, 6, 3, 34)
    t = np.clip(0.42 + (tone - 0.5) * 0.5 + (grain - 0.5) * 0.9 + (knots - 0.5) * 0.2, 0, 1)
    rgb = colorize(t, [(0, '#5a3218'), (0.35, '#7a4622'), (0.65, '#98592c'), (1, '#b97a4b')])
    gr = grain
    ex = np.minimum(lx, 1 - lx) * 2.0 / nb * nb * 0.5    # along-board distance
    ey = np.minimum(ly, 1 - ly)
    gap = np.clip((0.05 - ey) / 0.025, 0, 1)
    butt = np.clip((0.012 - np.minimum(lx, 1 - lx) / 1.0) / 0.006, 0, 1)
    edge = np.maximum(gap, butt)
    rgb = mix(rgb, hexrgb('#2b170b'), edge * 0.85)
    # two nail heads at each plank end
    px = lx * (1.0 / 2.0) * nb        # plank-local x in "board widths"
    plank_len = nb / 2.0
    for ex_ in (0.18, plank_len - 0.18):
        for cy in (0.3, 0.7):
            d = np.hypot(px - ex_, ly - cy)
            nail = np.clip((0.07 - d) / 0.025, 0, 1)
            rgb = mix(rgb, hexrgb('#3b3531'), nail * 0.85)
    height = 1 - edge + (gr - 0.5) * 0.06
    save('planks', rgb, height, 5.0)

def stone_blocks():
    # pale sandstone blocks (4 x 6 running bond) with soft sandy grout - for planters and low walls
    cid, lx, ly, e, edge = grid(4, 6, 0.5)
    tone = per_cell(cid, 41, -1, 1)
    n = fbm(N, 6, 6, 42)
    fine = fbm(N, 64, 2, 43)
    t = np.clip(0.55 + tone * 0.13 + (n - 0.5) * 0.28 + (fine - 0.5) * 0.12, 0, 1)
    rgb = colorize(t, [(0, '#bba27e'), (0.5, '#d6c09a'), (1, '#ecdcbb')])
    # rounded block edges: darker near the joints
    bev = np.clip(edge / 0.09, 0, 1)
    rgb = rgb * (0.82 + 0.18 * bev)[..., None]
    grout = np.clip((0.035 - edge) / 0.015, 0, 1)
    rgb = mix(rgb, hexrgb('#a08a6a'), grout)
    height = np.sqrt(bev) * 0.9 + (n - 0.5) * 0.15
    save('stone_blocks', rgb, height, 7.0)

def park_concrete():
    # light skatepark concrete slabs (2 x 2 per repeat), saw-cut joints, fine speckle and trowel swirls
    cid, lx, ly, e, _ = grid(2, 2)
    tone = per_cell(cid, 51, -1, 1)
    n = fbm(N, 4, 6, 52)
    swirl = np.sin((np.hypot(lx - 0.5, ly - 0.5) * 14 + fbm(N, 8, 3, 53) * 4) * np.pi) * 0.5 + 0.5
    speck = rng.random((N, N))
    t = np.clip(0.55 + tone * 0.05 + (n - 0.5) * 0.35 + (swirl - 0.5) * 0.05, 0, 1)
    rgb = colorize(t, [(0, '#a8a197'), (0.5, '#c4beb3'), (1, '#dcd7cc')])
    rgb = rgb - (speck > 0.985)[..., None] * 0.12 + (speck < 0.01)[..., None] * 0.06
    joint = np.clip((0.012 - e) / 0.006, 0, 1)
    rgb = mix(rgb, hexrgb('#6f6a62'), joint * 0.9)
    height = 1 - joint + (n - 0.5) * 0.04
    save('park_concrete', rgb, height, 4.0)

def observatory_panels():
    # deep blue-grey floor panels with thin brass seams and faint star flecks (Orrery)
    cid, lx, ly, e, _ = grid(4, 4)
    tone = per_cell(cid, 61, -1, 1)
    n = fbm(N, 6, 6, 62)
    t = np.clip(0.5 + tone * 0.08 + (n - 0.5) * 0.4, 0, 1)
    rgb = colorize(t, [(0, '#3d4660'), (0.5, '#4e5a78'), (1, '#64708f')])
    # brushed finish along x
    brush = blur_wrap(rng.random((N, N)), 0)
    brush = np.mean([np.roll(brush, s, 1) for s in range(-12, 13)], axis=0)
    rgb = rgb + (brush - 0.5)[..., None] * 0.06
    stars = (rng.random((N, N)) > 0.9993).astype(float)
    stars = blur_wrap(stars, 1) * 9
    rgb = rgb + np.clip(stars, 0, 1)[..., None] * np.array([0.35, 0.35, 0.3])
    seam = np.clip((0.018 - e) / 0.008, 0, 1)
    rgb = mix(rgb, hexrgb('#c79a4a'), seam)
    # corner rivets
    for cx in (0.06, 0.94):
        for cy in (0.06, 0.94):
            d = np.hypot(lx - cx, ly - cy)
            rv = np.clip((0.022 - d) / 0.01, 0, 1)
            rgb = mix(rgb, hexrgb('#e0b766'), rv)
    height = 1 - seam * 0.8 + (n - 0.5) * 0.05
    save('observatory_panels', rgb, height, 4.0)

def gear_plates():
    # industrial tread plates with brass bolts and painted hazard chevrons on alternate plates (Gearworks)
    cid, lx, ly, e, _ = grid(2, 2)
    tone = per_cell(cid, 71, -1, 1)
    n = fbm(N, 6, 6, 72)
    t = np.clip(0.5 + tone * 0.06 + (n - 0.5) * 0.45, 0, 1)
    rgb = colorize(t, [(0, '#5c6066'), (0.5, '#727780'), (1, '#8c9199')])
    # diamond tread bumps
    k = 18
    u, v = (X * k * 2) % 1, (Y * k * 2) % 1
    a = np.abs(((u + v) % 1) - 0.5) < 0.12
    b = np.abs(((u - v) % 1) - 0.5) < 0.12
    tread = (a & ((np.floor(X * k * 2) + np.floor(Y * k * 2)) % 2 == 0)) | (b & ((np.floor(X * k * 2) + np.floor(Y * k * 2)) % 2 == 1))
    tread_h = blur_wrap(tread.astype(float), 1)
    rgb = rgb + tread_h[..., None] * 0.07
    seam = np.clip((0.012 - e) / 0.006, 0, 1)
    rgb = mix(rgb, hexrgb('#2c2f33'), seam)
    for cx in (0.05, 0.95):
        for cy in (0.05, 0.95):
            d = np.hypot(lx - cx, ly - cy)
            bolt = np.clip((0.03 - d) / 0.01, 0, 1)
            rgb = mix(rgb, hexrgb('#c89b4f'), bolt)
    wear = np.clip((fbm(N, 5, 5, 73) - 0.55) * 2.5, 0, 1)
    rgb = mix(rgb, hexrgb('#a6a9ad'), wear * 0.25)
    height = tread_h * 0.35 + (1 - seam) * 0.65
    save('gear_plates', rgb, height, 5.0)

def main():
    os.makedirs(OUT, exist_ok=True)
    print('textures:')
    pool_tiles(); planks(); stone_blocks(); park_concrete(); observatory_panels(); gear_plates()
    if PREVIEW:
        names = ['pool_tiles', 'planks', 'stone_blocks', 'park_concrete', 'observatory_panels', 'gear_plates']
        sheet = Image.new('RGB', (len(names) * 260, 520), (30, 30, 30))
        for i, n in enumerate(names):
            im = Image.open(os.path.join(OUT, 'tex_' + n + '.jpg')).resize((256, 256))
            tiled = Image.new('RGB', (256, 256))
            small = im.resize((128, 128))
            for a in (0, 128):
                for b in (0, 128): tiled.paste(small, (a, b))
            sheet.paste(im, (i * 260, 0)); sheet.paste(tiled, (i * 260, 262))
        sheet.save(PREVIEW)
        print('preview', PREVIEW)

if __name__ == '__main__':
    main()
