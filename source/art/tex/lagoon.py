# Coral Lagoon - a tropical reef lagoon park: sea-glass mosaics, sun-bleached teak, coral limestone, seafoam terrazzo.
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *


def mosaic(name, N, count, colour_at, grout='#d8ccae', smooth_tile=0.82, seed=1, jitter=0.75, gap=2.2, mpr_note=''):
    """Glass tesserae: each tile takes the colour of the pattern at its centre (the mosaic look), domed, glossy."""
    f1, f2, cid, pts = voronoi(N, count, seed, jitter=jitter)
    d = (f2 - f1) * 0.5                                   # distance to the joint, pixels
    tile = np.clip((d - gap * 0.5) / 1.2, 0, 1)
    cols = colour_at(pts)                                 # one colour per tile (from its centre)
    r = np.random.default_rng(seed + 5)
    cols = np.clip(cols * r.uniform(0.9, 1.08, (len(cols), 1)) + r.uniform(-0.025, 0.025, (len(cols), 3)), 0, 1)
    base = cols[cid]
    # glass: a lighter sheen across each tile and tiny bubbles
    sheen = per_cell(cid, seed + 7, 0, 1)
    grad = np.clip(0.5 + 0.5 * np.sin(np.arctan2(*np.gradient(f1)) + sheen * 6.28), 0, 1)
    base = base * (0.92 + 0.12 * grad[..., None])
    bub = (band(N, 120, 260, seed + 9) > 0.8) * 0.06
    base = np.clip(base + bub[..., None], 0, 1)
    g = hexc(grout) * (0.85 + 0.25 * fractal(N, 2.0, 8, seed=seed + 11))[..., None]
    alb = mix(g, base, tile)
    h = 0.25 + 0.6 * tile * bevel(d - gap * 0.5, 5.0) + 0.04 * fractal(N, 2.2, 30, seed=seed + 13)
    alb = painted(alb, 0.12, seed)
    ao = np.clip(0.55 + 0.45 * tile, 0, 1) * ao_from_height(h, 3, 1.5)
    save_set(name, alb, h, strength=5.0, smooth=mix(0.22, smooth_tile, tile), ao=ao)


def sea_waves(scale=1.0, seed=3):
    """Swirling wave bands, sampled at tile centres: deep teal -> turquoise -> aqua -> white foam crests."""
    N = 512
    wx = fractal(N, 2.4, 1, seed=seed) * 2 - 1
    wy = fractal(N, 2.4, 1, seed=seed + 1) * 2 - 1
    def at(p):
        x = (p[:, 0] % 1.0); y = (p[:, 1] % 1.0)
        ix = (x * N).astype(int) % N; iy = (y * N).astype(int) % N
        v = np.sin((y * 4 + wx[iy, ix] * 0.55 + 0.25 * np.sin(x * 2 * np.pi)) * 2 * np.pi * scale + wy[iy, ix] * 1.5)
        t = v * 0.5 + 0.5
        return ramp(t, [(0, '#0b6f7c'), (0.35, '#16a3ad'), (0.62, '#3fd0cf'), (0.84, '#8fe8de'), (0.93, '#e9fbf6'), (1, '#ffffff')])
    return at


def pale_waves(seed=3):
    """Pool-floor mosaic: pale aqua and white with soft, broad wave bands and a few deeper accent tiles."""
    N = 512
    wx = fractal(N, 2.4, 1, seed=seed) * 2 - 1
    wy = fractal(N, 2.4, 1, seed=seed + 1) * 2 - 1
    r = np.random.default_rng(seed)
    def at(p):
        x = (p[:, 0] % 1.0); y = (p[:, 1] % 1.0)
        ix = (x * N).astype(int) % N; iy = (y * N).astype(int) % N
        v = np.sin((y * 3 + wx[iy, ix] * 0.45 + 0.2 * np.sin(x * 2 * np.pi)) * 2 * np.pi + wy[iy, ix] * 1.2)
        t = v * 0.5 + 0.5
        c = ramp(t, [(0, '#a9e0dc'), (0.3, '#c9efea'), (0.6, '#e6f8f4'), (0.85, '#f7fcfa'), (1, '#ffffff')])
        acc = (t > 0.06) & (t < 0.16) & (r.random(len(t)) < 0.55)
        c[acc] = hexc('#4fbfc0')
        dots = r.random(len(t)) < 0.025
        c[dots] = hexc('#ff9b85')
        return c
    return at


def fish_scales(c1, c2, c3, rows=7, seed=5):
    """Overlapping scales (a tileable scale pattern) in three tones."""
    def at(p):
        x = p[:, 0] % 1.0; y = p[:, 1] % 1.0
        gy = y * rows; row = np.floor(gy); fy = gy - row
        gx = x * rows + (row % 2) * 0.5; fx = gx - np.floor(gx) - 0.5
        rr = np.sqrt(fx ** 2 + (fy - 0.0) ** 2)
        t = np.clip(rr * 1.6, 0, 1)
        out = np.where(t[:, None] < 0.45, hexc(c1), np.where(t[:, None] < 0.8, hexc(c2), hexc(c3)))
        return out.astype(float)
    return at


def swirl_ink(stops, seed=7, freq=3.0):
    N = 512
    a = fractal(N, 2.6, 1, seed=seed); b = fractal(N, 2.6, 1, seed=seed + 1)
    def at(p):
        ix = ((p[:, 0] % 1) * N).astype(int); iy = ((p[:, 1] % 1) * N).astype(int)
        t = 0.5 + 0.5 * np.sin((a[iy, ix] * 2.0 + b[iy, ix]) * freq * np.pi)
        return ramp(t, stops)
    return at


def teak(name, N=1024, seed=21):
    bid, u, v, side, endd = planks(N, 14, 0.28, 0.62, seed)
    tone = per_cell(bid, seed + 1, 0, 1)
    grain = fractal(N, 2.2, 4, seed=seed + 2, aniso=(0.06, 1.0))
    rings = 0.5 + 0.5 * np.sin((v * 7 + grain * 6 + per_cell(bid, seed + 3, 0, 9)) * np.pi)
    fine = fractal(N, 1.6, 40, seed=seed + 4, aniso=(0.05, 1.0))
    col = ramp(tone, [(0, '#a8875f'), (0.45, '#bd9e74'), (0.75, '#cbb595'), (1, '#c7c2b8')])     # last: silvered
    col = col * (0.86 + 0.14 * rings[..., None]) * (0.9 + 0.12 * fine[..., None])
    weather = fractal(N, 2.0, 2, seed=seed + 5)
    col = mix(col, hexc('#cfcac0') * (0.9 + 0.1 * fine[..., None]), np.clip((weather - 0.55) * 2.2, 0, 0.55))
    edge = np.minimum(side, endd)
    plank = np.clip(edge / 2.5, 0, 1)
    h = 0.15 + 0.75 * bevel(edge, 6) + 0.05 * rings + 0.04 * fine
    # nails: two near each board end
    nails = np.zeros((N, N))
    near_end = endd < 9
    nail = near_end & (np.abs(v - 0.28) < 0.05) | near_end & (np.abs(v - 0.72) < 0.05)
    nail &= (endd > 3.5)
    col = mix(col, hexc('#3b3631'), nail.astype(float) * 0.85)
    col = mix(hexc('#2b2017'), col, plank)
    col = painted(col, 0.2, seed)
    save_set(name, col, h, strength=6.0, metal=nail.astype(float) * 0.8, smooth=0.22 + 0.25 * nail, ao=ao_from_height(h, 4, 2.0) * (0.5 + 0.5 * plank))


def reef_stone(name, N=1024, seed=31):
    cid, u, v, edge = tile_grid(N, 3, 5, stagger=0.5, seed=seed)
    tone = per_cell(cid, seed + 1, 0, 1)
    f1, f2, pc, _ = voronoi(N, 3200, seed + 2, jitter=1.0)
    pores = np.clip(1 - f1 / 4.5, 0, 1) * (per_cell(pc, seed + 3, 0, 1) > 0.45)
    big = np.clip(1 - f1 / 7.0, 0, 1) * (per_cell(pc, seed + 4, 0, 1) > 0.93)
    n = fractal(N, 2.2, 3, seed=seed + 5)
    col = ramp(np.clip(tone * 0.6 + n * 0.5, 0, 1), [(0, '#d9bf9b'), (0.4, '#e9d3b2'), (0.7, '#f1dfc4'), (1, '#e7b9a2')])
    col = col * (0.9 + 0.14 * fractal(N, 1.8, 24, seed=seed + 6))[..., None]
    algae = np.clip((fractal(N, 2.4, 3, seed=seed + 7) - 0.62) * 3, 0, 1) * (1 - v)
    col = mix(col, hexc('#8d9a6c'), algae * 0.35)
    col = shade(col, 1 - 0.55 * np.maximum(pores, big))
    block = bevel(edge, 9)
    joint = np.clip(edge / 3.0, 0, 1)
    col = mix(hexc('#a99475'), col, joint)
    h = 0.2 + 0.7 * block + 0.12 * n - 0.35 * np.maximum(pores, big) + 0.05 * fractal(N, 2, 40, seed=seed + 8)
    col = painted(col, 0.18, seed)
    save_set(name, col, h, strength=7.0, smooth=0.12 + 0.1 * (1 - block), ao=ao_from_height(h, 5, 2.2))


def terrazzo(name, N=1024, seed=41):
    base = fractal(N, 2.4, 2, seed=seed)
    col = ramp(base, [(0, '#1f8f92'), (0.5, '#2aa7a5'), (1, '#4cc2b5')])
    trowel = fractal(N, 2.0, 6, seed=seed + 1, aniso=(1.0, 0.3))
    col = col * (0.93 + 0.1 * trowel[..., None])
    h = 0.5 + 0.02 * trowel
    sm = np.full((N, N), 0.62)
    for k, (cnt, r_frac, palette) in enumerate([(9000, 0.42, ['#f6f1e4', '#e9e0c9', '#0c5f66', '#ff8f78', '#ffd27a', '#bfe9e2']),
                                                 (2200, 0.35, ['#ffffff', '#1a3f4a', '#f5b89b'])]):
        f1, f2, cid, _ = voronoi(N, cnt, seed + 10 + k, jitter=1.0)
        size = per_cell(cid, seed + 20 + k, 0.4, 1.0)
        chip = (f1 < (f2 - f1 + f1) * r_frac * size) & (per_cell(cid, seed + 30 + k, 0, 1) > 0.35)
        pal = np.array([hexc(c) for c in palette])
        pick = (per_cell(cid, seed + 40 + k, 0, len(palette) - 0.001)).astype(int)
        col = np.where(chip[..., None], pal[pick], col)
        h = np.where(chip, h + 0.02, h)
        sm = np.where(chip, 0.8, sm)
    col = painted(col, 0.1, seed)
    save_set(name, col, h, strength=3.0, smooth=sm, ao=np.ones((N, N)))


def coral(name, N=512, seed=51, stops=None):
    w1 = fractal(N, 2.6, 2, seed=seed) * 2 - 1; w2 = fractal(N, 2.6, 2, seed=seed + 1) * 2 - 1
    r = ridged(N, 2.0, 10, seed=seed + 2)
    r = warp(r, w1, w2, 30)
    maze = np.clip((r - 0.55) * 4, 0, 1)
    pores = np.clip(1 - voronoi(N, 1800, seed + 3)[0] / 3.0, 0, 1) * 0.6
    h = 0.4 * maze + 0.3 * r - 0.25 * pores + 0.05 * fractal(N, 2, 30, seed=seed + 4)
    stops = stops or [(0, '#b8475a'), (0.45, '#ec6f6a'), (0.8, '#ff9a7d'), (1, '#ffd0b0')]
    col = ramp(np.clip(h * 1.2, 0, 1), stops)
    col = painted(col, 0.15, seed)
    save_set(name, col, h, strength=8.0, smooth=0.18, ao=ao_from_height(h, 3, 3.0))


def ledge_stone(name, N=512, seed=61):
    n = fractal(N, 2.3, 2, seed=seed)
    col = ramp(n, [(0, '#e6d8bf'), (0.6, '#f1e6d2'), (1, '#fbf3e4')])
    f1, f2, cid, _ = voronoi(N, 140, seed + 1)
    fossil = (np.abs(np.sin(f1 * 1.4)) < 0.25) & (f1 < 9) & (per_cell(cid, seed + 2, 0, 1) > 0.75)
    col = shade(col, 1 - 0.18 * fossil)
    h = 0.5 + 0.08 * n - 0.06 * fossil + 0.03 * fractal(N, 2, 40, seed=seed + 3)
    save_set(name, painted(col, 0.12, seed), h, strength=4.0, smooth=0.3)


def azulejo(name, N=512, seed=71):
    """Hand-painted blue and white tiles (planters)."""
    T = 4; s = N // T
    img = np.zeros((N, N, 3), np.float32) + hexc('#f6f2e8')
    r = np.random.default_rng(seed)
    ink = tuple(float(x) for x in hexc('#1d4f9a')); ink2 = tuple(float(x) for x in hexc('#3d8fd1'))
    for ty in range(T):
        for tx in range(T):
            o = np.array([tx * s, ty * s]); c = o + s / 2
            def P(x, y): return (int(c[0] + x * s / 2 + r.normal(0, 0.6)), int(c[1] + y * s / 2 + r.normal(0, 0.6)))
            cv2.circle(img, P(0, 0), int(s * 0.16), ink, -1, cv2.LINE_AA)
            for a in range(4):
                ang = a * np.pi / 2
                cv2.ellipse(img, P(np.cos(ang) * 0.5, np.sin(ang) * 0.5), (int(s * 0.2), int(s * 0.1)), np.degrees(ang), 0, 360, ink2, -1, cv2.LINE_AA)
                cv2.circle(img, P(np.cos(ang + np.pi / 4) * 0.98, np.sin(ang + np.pi / 4) * 0.98), int(s * 0.2), ink, 3, cv2.LINE_AA)
            cv2.rectangle(img, tuple(int(x) for x in o + 3), tuple(int(x) for x in o + s - 4), ink, 2, cv2.LINE_AA)
    img = blur(img, 0.7)
    cid, u, v, edge = tile_grid(N, T, T)
    grout = np.clip(edge / 2.0, 0, 1)
    img = mix(hexc('#cfc6b4'), img, grout)
    craze = (np.abs(ridged(N, 1.0, 20, seed + 3) - 1) < 0.015).astype(float)
    img = shade(img, 1 - 0.15 * craze)
    h = 0.3 + 0.6 * bevel(edge, 4) - 0.05 * craze
    save_set(name, img, h, strength=4.0, smooth=0.85 * grout + 0.2 * (1 - grout))


def soil(name, N=512, seed=81):
    n = fractal(N, 2.0, 4, seed=seed)
    col = ramp(n, [(0, '#3c2c20'), (0.6, '#5a4330'), (1, '#6f5a43')])
    f1, f2, cid, _ = voronoi(N, 900, seed + 1)
    bits = (f1 < 2.6) & (per_cell(cid, seed + 2, 0, 1) > 0.6)
    col = np.where(bits[..., None], hexc('#efe3cf'), col)
    h = n * 0.6 + bits * 0.2
    save_set(name, col, h, strength=6.0, smooth=0.1)


def shell(name, N=512, seed=91):
    yy, xx = np.mgrid[0:N, 0:N] / N
    ribs = 0.5 + 0.5 * np.cos(xx * 2 * np.pi * 14)
    n = fractal(N, 2.2, 3, seed=seed)
    col = ramp(yy * 0.7 + n * 0.3, [(0, '#f7d8cf'), (0.5, '#f2b9a8'), (1, '#e48d7d')])
    col = mix(col, hexc('#fff6f0'), (ribs ** 4) * 0.5)
    growth = 0.5 + 0.5 * np.sin(yy * 2 * np.pi * 18 + n * 4)
    col = shade(col, 0.92 + 0.08 * growth)
    h = ribs * 0.7 + growth * 0.1
    save_set(name, col, h, strength=6.0, smooth=0.7)


def stripes(name, c1, c2, count=8, N=512, seed=101, canvas=True):
    yy, xx = np.mgrid[0:N, 0:N] / N
    s = (np.floor(xx * count) % 2).astype(float)
    col = mix(hexc(c1), hexc(c2), s)
    weave = 0.5 + 0.25 * (np.sin(xx * N * np.pi / 2) + np.sin(yy * N * np.pi / 2))
    col = shade(col, 0.9 + 0.12 * weave) if canvas else col
    h = weave * 0.3
    save_set(name, painted(col, 0.1, seed), h, strength=2.0, smooth=0.2)


def buoy(name, N=512, seed=111):
    yy, xx = np.mgrid[0:N, 0:N] / N
    s = (np.floor(xx * 8) % 2).astype(float)
    col = mix(hexc('#ef3b2d'), hexc('#fbf7ef'), s)
    dirt = fractal(N, 2, 4, seed=seed)
    col = shade(col, 0.88 + 0.12 * dirt)
    rope = (np.abs(((xx * 4) % 1) - 0.5) < 0.03).astype(float)
    col = mix(col, hexc('#d9c08b'), rope)
    h = 0.5 + rope * 0.3 + 0.03 * dirt
    save_set(name, col, h, strength=4.0, smooth=0.55)


def bamboo(name, N=512, seed=121):
    yy, xx = np.mgrid[0:N, 0:N] / N
    node = np.exp(-((((yy * 3) % 1) - 0.5) / 0.02) ** 2)
    streak = fractal(N, 2.0, 4, seed=seed, aniso=(1.0, 0.05))
    col = ramp(streak, [(0, '#a27a3e'), (0.5, '#c99c55'), (1, '#e0bd7a')])
    col = shade(col, 1 - 0.35 * node)
    h = 0.5 + 0.3 * node + 0.05 * streak
    save_set(name, painted(col, 0.15, seed), h, strength=5.0, smooth=0.45)


def flame(name, N=256, seed=131):
    yy, xx = np.mgrid[0:N, 0:N] / N
    n = fractal(N, 2.0, 3, seed=seed)
    t = np.clip(1 - yy + (n - 0.5) * 0.5, 0, 1)
    col = ramp(t, [(0, '#5a1300'), (0.35, '#d9480f'), (0.65, '#ff9d1e'), (1, '#fff1a8')])
    save_set(name, col, None, smooth=0.0, emission=col)


def starfish(name, N=512, seed=141):
    f1, f2, cid, _ = voronoi(N, 700, seed)
    bump = np.clip(1 - f1 / 6.0, 0, 1)
    n = fractal(N, 2.2, 3, seed=seed + 1)
    col = ramp(n, [(0, '#e0582b'), (0.6, '#f27a33'), (1, '#ffa14a')])
    col = mix(col, hexc('#ffe1b0'), bump ** 2 * 0.6)
    h = bump * 0.8 + n * 0.2
    save_set(name, painted(col, 0.15, seed), h, strength=7.0, smooth=0.35)


if __name__ == '__main__':
    N = 1024
    mosaic('lag_mosaic', N, 2600, pale_waves(), grout='#e4dccb', seed=1)
    mosaic('lag_team1', N, 2600, fish_scales('#ffd23f', '#ffb21e', '#f08a12'), grout='#e9dcc0', seed=2)
    mosaic('lag_team2', N, 2600, swirl_ink([(0, '#0b2f7a'), (0.5, '#1f5fd0'), (0.85, '#4aa0f0'), (1, '#d7ecff')]), grout='#cfd6dc', seed=3)
    mosaic('lag_ring', 512, 700, swirl_ink([(0, '#c2335a'), (0.5, '#ff6f7d'), (1, '#ffc2a8')], seed=11, freq=2), grout='#eadfc6', seed=4)
    mosaic('lag_deep', 512, 700, swirl_ink([(0, '#06263f'), (0.6, '#0b4f73'), (1, '#1b7f9c')], seed=12), grout='#bfb59f', seed=5)
    wood_planks('lag_teak', rows=12, early='#c9a77e', late='#93714d', silver=0.55, seed=21, smooth=0.25)
    stone_blocks('lag_reef', cols=3, rows=5, palette=[(0, '#d7bd98'), (0.45, '#e8d2b0'), (0.8, '#f2e1c6'), (1, '#eebfa6')],
                 joint_col='#b9a27f', pits=0.7, moss='#7f9a6a', seed=31)
    terrazzo_floor('lag_terrazzo', matrix=[(0, '#2a9e9d'), (1, '#3bb5ae')],
                   palette=['#f6f1e4', '#e6dcc3', '#0c5f66', '#ff8f78', '#ffd27a', '#bfe9e2', '#1a3f4a', '#7fd6cf'], chips=2400, seed=41)
    coral('lag_coral')
    coral('lag_coral_purple', seed=55, stops=[(0, '#4a2a6e'), (0.5, '#7d4fb0'), (0.85, '#b48be0'), (1, '#efd9ff')])
    coral('lag_coral_gold', seed=57, stops=[(0, '#9a5a12'), (0.5, '#e09a25'), (0.85, '#ffc94d'), (1, '#fff0b8')])
    ledge_stone('lag_ledge')
    azulejo('lag_azulejo')
    soil('lag_soil')
    shell('lag_shell')
    stripes('lag_canvas', '#ff6b5b', '#fff4e6', 10)
    stripes('lag_canvas2', '#13a3b3', '#fff6ea', 8, seed=103)
    painted_metal('lag_rail', paint='#f2fbf8', under='#6c7476', chips=0.3, seed=7, smooth=0.65)
    board_graphic('lag_surf', base='#fdf6ea', stripe='#18a7b5', stripe2='#ff6b5b')
    wood_planks('lag_hut', N=512, rows=7, min_len=0.98, max_len=0.98, early='#3fb7b0', late='#2f9c97', tint_var=0.08, gap=3, gap_col='#1d4f52', nails=False, seed=61, smooth=0.35, vertical=True, knots=0, painted_amt=0.1)
    board_graphic('lag_surf2', base='#ffd34d', stripe='#ff5a4e', stripe2='#1b5fb0', seed=3)
    buoy('lag_buoy')
    bamboo('lag_bamboo')
    flame('lag_flame')
    starfish('lag_starfish')
    contact(['lag_mosaic', 'lag_team1', 'lag_team2', 'lag_ring', 'lag_deep', 'lag_teak', 'lag_reef', 'lag_terrazzo', 'lag_coral', 'lag_coral_purple',
             'lag_ledge', 'lag_azulejo', 'lag_soil', 'lag_shell', 'lag_canvas', 'lag_buoy', 'lag_bamboo', 'lag_flame', 'lag_starfish'], '/tmp/lag_contact.jpg', 200)
