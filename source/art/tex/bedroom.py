"""Painter's Bedroom (1.9.22): a cotton-duck drop cloth covered in real paint splatter, honey oak floorboards,
botanical damask wallpaper, a patchwork quilt, mahogany furniture, cloth-bound books, a wooden palette with dried
paint, glossy wet paint, gilt frames and a kilim rug."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *

PAINTS = ['#e8336e', '#f5c518', '#2fb344', '#f4f1ea', '#7b3fe4', '#12b5b0', '#e03131', '#ff7a1a', '#2f6fff', '#1b1b1f']


def weave(N, freq, seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N * 2 * np.pi * freq
    a = np.sin(xx) * 0.5 + 0.5; b = np.sin(yy) * 0.5 + 0.5
    over = (np.floor(xx / np.pi) + np.floor(yy / np.pi)) % 2
    return np.where(over > 0, a, b) * (0.85 + 0.15 * fractal(N, 1.0, freq / 2, seed=seed))


def splat_layer(N, count, rmin, rmax, seed, palette, drops=14, streak=0.6):
    """Coloured, layered paint splats with ragged edges, satellite drops and flick streaks; tileable.
    Returns colour (N,N,3), alpha (N,N), thickness (N,N)."""
    r = np.random.default_rng(seed)
    col = np.zeros((N, N, 3), np.float32); alpha = np.zeros((N, N), np.float32); thick = np.zeros((N, N), np.float32)
    noise = fractal(256, 2.0, 3, seed=seed).astype(np.float32)
    for s in range(count):
        rad = r.uniform(rmin, rmax) * (r.uniform(0.4, 1.0) if r.random() < 0.6 else 1.0)
        P = int(rad * 7) | 1
        cx, cy = r.uniform(0, N, 2)
        f = np.zeros((P, P), np.float32)
        c = P // 2
        cv2.circle(f, (c, c), int(rad), 1.0, -1, cv2.LINE_AA)
        for k in range(r.integers(3, 8)):
            a = r.uniform(0, 2 * np.pi); d = rad * r.uniform(0.5, 1.0); rr = rad * r.uniform(0.25, 0.55)
            cv2.circle(f, (int(c + np.cos(a) * d), int(c + np.sin(a) * d)), int(rr), 1.0, -1, cv2.LINE_AA)
        f = cv2.GaussianBlur(f, (0, 0), max(1.0, rad * 0.25))
        nz = cv2.resize(np.roll(noise, (r.integers(256), r.integers(256)), (0, 1)), (P, P))
        f = f + (nz - 0.5) * 0.55
        m = np.clip((f - 0.45) * 30, 0, 1)
        for k in range(drops):
            a = r.uniform(0, 2 * np.pi); d = rad * r.uniform(1.2, 3.0); rr = max(1.0, rad * r.uniform(0.04, 0.16))
            px, py = c + np.cos(a) * d, c + np.sin(a) * d
            if r.random() < streak:
                L = rr * r.uniform(1.5, 3)
                cv2.ellipse(m, (int(px), int(py)), (int(L), int(max(1, rr * 0.9))), np.degrees(a), 0, 360, 1.0, -1, cv2.LINE_AA)
            else:
                cv2.circle(m, (int(px), int(py)), int(rr), 1.0, -1, cv2.LINE_AA)
        dist = cv2.distanceTransform((m > 0.5).astype(np.uint8), cv2.DIST_L2, 3)
        th = np.clip(dist / max(2.0, rad * 0.35), 0, 1) ** 0.5 * 0.6 + 0.4 * (m > 0.5)
        pc = hexc(palette[r.integers(len(palette))]) * r.uniform(0.85, 1.05)
        ys = (np.arange(P) + int(cy) - c) % N; xs = (np.arange(P) + int(cx) - c) % N
        sub_a = alpha[np.ix_(ys, xs)]
        col[np.ix_(ys, xs)] = col[np.ix_(ys, xs)] * (1 - m[..., None]) + pc * m[..., None]
        alpha[np.ix_(ys, xs)] = np.maximum(sub_a, m)
        thick[np.ix_(ys, xs)] = np.maximum(thick[np.ix_(ys, xs)] * (1 - m), th * m) + thick[np.ix_(ys, xs)] * m * 0.3
    return col, alpha, thick


def dropcloth(name, N=2048, seed=0):
    n = fractal(N, 2.4, 1, seed=seed)
    wr = ridged(N, 2.2, 3, seed=seed + 1)
    wrinkles = blur(wr, 3) * 0.7 + fractal(N, 2.6, 2, seed=seed + 2) * 0.3
    w = fractal(N, 1.0, 300, seed=seed + 9)
    base = ramp(np.clip(n * 0.7 + 0.15, 0, 1), [(0, '#d8cdb7'), (0.5, '#e6dcc8'), (1, '#f1e9d9')])
    base = base * (0.95 + 0.06 * w)[..., None] * (0.92 + 0.1 * wrinkles)[..., None]
    stain = np.clip((fractal(N, 2.4, 4, seed=seed + 3) - 0.62) * 3, 0, 1)
    base = mix(base, hexc('#c7b394'), stain * 0.35)
    col = base.copy(); h = 0.5 + 0.35 * wrinkles + 0.04 * w; sm = np.full((N, N), 0.08)
    for k, (cnt, r0, r1, op, st) in enumerate([(9, 90, 150, 0.6, 0.3), (26, 35, 75, 0.85, 0.3), (120, 6, 18, 1.0, 0.2)]):
        pc, pa, pt = splat_layer(N, cnt, r0, r1, seed + 10 + k, PAINTS, drops=10, streak=st)
        pa = pa * op
        dry = 0.75 + 0.25 * w[..., None]
        col = col * (1 - pa[..., None]) + pc * dry * pa[..., None]
        h = h + pt * 0.18 * pa
        sm = np.maximum(sm, pa * (0.45 + 0.35 * pt))
    save_set(name, painted(col, 0.06, seed), h, strength=4.0, smooth=sm, ao=ao_from_height(h, 6, 1.6))


def damask(name, N=1024, ground='#5f7f6a', motif='#e9e0c8', accent='#c9a24f', seed=0):
    """Botanical ogee damask: ogee lattice of leafy vines, a lily motif in each cell, faint paper texture."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    k = 2
    u = (xx * k) % 1; v = (yy * k * 0.75) % 1
    # ogee lattice: two sine curves mirrored
    s1 = np.abs(u - (0.5 + 0.32 * np.sin(v * 2 * np.pi))) ; s2 = np.abs(u - (0.5 - 0.32 * np.sin(v * 2 * np.pi)))
    vine = np.clip(1 - np.minimum(s1, s2) / 0.018, 0, 1)
    leaves = np.zeros((N, N))
    for t in np.linspace(0, 1, 9)[:-1]:
        for sgn in (1, -1):
            lx = 0.5 + sgn * 0.32 * np.sin(t * 2 * np.pi); ly = t
            dx = (u - lx + 0.5) % 1 - 0.5; dy = (v - ly + 0.5) % 1 - 0.5
            ang = np.cos(t * 2 * np.pi) * sgn
            ex = dx * np.cos(ang) + dy * np.sin(ang); ey = -dx * np.sin(ang) + dy * np.cos(ang)
            leaves = np.maximum(leaves, np.clip(1 - (ex / 0.055) ** 2 - (ey / 0.022) ** 2, 0, 1))
    # lily in each cell centre (u 0/1, v 0.5) and (u .5, v 0)
    lily = np.zeros((N, N))
    for cxu, cyv in [(0.0, 0.5), (1.0, 0.5), (0.5, 0.0), (0.5, 1.0)]:
        dx = u - cxu; dy = v - cyv
        rr = np.sqrt(dx * dx + dy * dy); a = np.arctan2(dy, dx)
        petal = rr < 0.11 * (0.55 + 0.45 * np.abs(np.cos(a * 2.5)))
        stem = (np.abs(dx) < 0.008) & (dy > 0) & (dy < 0.2)
        lily = np.maximum(lily, (petal | stem).astype(float))
        ring = np.abs(rr - 0.03) < 0.006
        lily = np.where(ring, 0.5, lily)
    mot = np.clip(np.maximum(vine, np.maximum(leaves, lily)), 0, 1)
    paper = fractal(N, 1.4, 40, seed=seed)
    col = hexc(ground) * (0.92 + 0.1 * fractal(N, 2.4, 2, seed=seed + 1) + 0.04 * paper)[..., None]
    col = mix(col, hexc(motif) * (0.95 + 0.08 * paper)[..., None], mot * 0.92)
    col = mix(col, hexc(accent), (lily == 0.5).astype(float) * 0.9)
    h = 0.5 + 0.08 * mot + 0.03 * paper
    save_set(name, painted(col, 0.05, seed), h, strength=2.0, smooth=0.2 + 0.25 * mot, metal=(lily == 0.5).astype(float) * 0.6)


def quilt(name, N=1024, seed=0):
    """Patchwork quilt: squares of printed cotton (ginghams, stripes, dots, florals) with quilting stitches and puff."""
    r = np.random.default_rng(seed)
    n = 6
    cid, u, v, edge = tile_grid(N, n, n, 0, seed)
    pal = ['#e8506a', '#f2b33d', '#5fb36b', '#4a86d8', '#f4efe3', '#9a6ad0', '#ef7f45', '#2fb3ad', '#d9e3f2']
    col = np.zeros((N, N, 3))
    yy, xx = np.mgrid[0:N, 0:N] / N
    for c in range(n * n):
        m = cid == c
        a = hexc(pal[r.integers(len(pal))]); b = hexc('#fbf7ee') if r.random() < 0.7 else hexc(pal[r.integers(len(pal))])
        kind = r.integers(4)
        if kind == 0: p = ((np.floor(xx * 48) + np.floor(yy * 48)) % 2)
        elif kind == 1: p = (np.sin(xx * 2 * np.pi * 30) > 0.3).astype(float)
        elif kind == 2: p = ((((xx * 40) % 1 - 0.5) ** 2 + ((yy * 40) % 1 - 0.5) ** 2) < 0.06).astype(float)
        else: p = (fractal(N, 2.0, 30, seed=seed + c) > 0.62).astype(float)
        t = p[m][:, None] * (0.8 if kind != 3 else 1.0)
        col[m] = a[None, :] * (1 - t) + b[None, :] * t
    puff = np.clip(edge / (N / n * 0.5), 0, 1) ** 0.5
    stitch = (np.abs(edge - 10) < 1.2) & ((np.floor((xx + yy) * N / 7) % 2) == 0)
    col = col * (0.82 + 0.2 * puff)[..., None] * (0.92 + 0.1 * weave(N, 300, seed))[..., None]
    col = mix(col, hexc('#fffaf0'), stitch * 0.8)
    h = 0.3 + 0.6 * puff
    save_set(name, col, h, strength=5.0, smooth=0.06)


def bookcloth(name, N=512, seed=0):
    w = weave(N, 90, seed)
    n = fractal(N, 2.2, 3, seed=seed + 1)
    col = np.zeros((N, N, 3)) + 0.78 * (0.85 + 0.12 * w + 0.08 * n)[..., None]
    wear = np.clip((fractal(N, 2.0, 6, seed=seed + 2) - 0.75) * 4, 0, 1)
    col = col * (1 + 0.25 * wear)[..., None]
    save_set(name, col, 0.5 + 0.1 * w, strength=2.0, smooth=0.15)


def wet_paint(name, N=512, seed=0):
    n = fractal(N, 2.8, 2, seed=seed)
    col = np.zeros((N, N, 3)) + 0.82 * (0.95 + 0.06 * n)[..., None]
    save_set(name, col, n, strength=2.0, smooth=0.92)


def kilim(name, N=1024, seed=0):
    """Flat-woven kilim rug: stepped diamonds in madder red, indigo, saffron and ivory, woven texture, fringe-free."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    q = 8
    u = np.floor(xx * N / q) * q / N; v = np.floor(yy * N / q) * q / N
    du = np.abs(((u * 4) % 1) - 0.5); dv = np.abs(((v * 3) % 1) - 0.5)
    d = du + dv
    band_ = (np.floor(v * 3) % 2)
    pal = [hexc('#9e2a2b'), hexc('#e0a33a'), hexc('#f1e6cf'), hexc('#1f3b66'), hexc('#5a7a4a')]
    idx = (np.floor(d * 9) + band_ * 2).astype(int) % 5
    col = np.array(pal)[idx]
    border = (np.minimum(yy, 1 - yy) < 0.0) 
    col = col * (0.85 + 0.2 * weave(N, 160, seed))[..., None] * (0.92 + 0.1 * fractal(N, 2, 3, seed=seed))[..., None]
    save_set(name, col, 0.5 + 0.2 * weave(N, 160, seed), strength=3.0, smooth=0.05)


def gilt(name, N=512, seed=0):
    n = fractal(N, 2.2, 3, seed=seed); leaf = per_cell(tile_grid(N, 8, 8, 0.5, seed)[0], seed + 1, 0.9, 1.08)
    col = ramp(n, [(0, '#8a6420'), (0.6, '#d4a537'), (1, '#f3d27a')]) * leaf[..., None]
    red = np.clip((fractal(N, 2.0, 6, seed=seed + 2) - 0.72) * 4, 0, 1)
    col = mix(col, hexc('#7a2e1d'), red * 0.6)
    save_set(name, col, n, strength=2.5, metal=1 - red * 0.8, smooth=0.6)


def palette_wood(name, N=1024, seed=0):
    """A painter's palette: pale birch ply with daubs of dried paint and smears."""
    n = fractal(N, 1.4, 40, seed=seed, aniso=(0.05, 1.0)); n2 = fractal(N, 2.2, 3, seed=seed + 1)
    col = ramp(np.clip(n * 0.6 + n2 * 0.5 - 0.05, 0, 1), [(0, '#b98d5c'), (0.6, '#d4ad7c'), (1, '#e8c99c')])
    pc, pa, pt = splat_layer(N, 40, 14, 40, seed + 3, PAINTS, drops=4, streak=0.9)
    col = col * (1 - pa[..., None]) + pc * pa[..., None]
    h = 0.5 + pt * 0.3 * pa
    save_set(name, col, h, strength=4.0, smooth=0.25 + 0.5 * pa)


if __name__ == '__main__':
    if '--skip-cloth' not in sys.argv: dropcloth('bd_dropcloth', seed=601)
    wood_planks('bd_oak', rows=8, min_len=0.5, max_len=1.0, early='#d6a368', late='#a8743f', tint_var=0.12, gap=2.0, gap_col='#3a2414',
                nails=False, seed=602, smooth=0.55, knots=0.5, ring_freq=2.6, painted_amt=0.1)
    damask('bd_wallpaper', seed=603)
    plaster('bd_plaster', stops=[(0, '#efebe3'), (1, '#faf8f3')], trowel=0.3, seed=604, smooth=0.1, cracks=0.2)
    quilt('bd_quilt', seed=605)
    plaster('bd_linen', N=512, stops=[(0, '#ece8df'), (1, '#f8f5ef')], trowel=0.1, seed=606, smooth=0.05)
    wood_planks('bd_mahogany', N=1024, rows=4, min_len=0.98, max_len=0.98, early='#7a3a22', late='#4d1f12', tint_var=0.06, gap=1.5,
                gap_col='#2a120a', nails=False, seed=607, smooth=0.7, knots=0.1, ring_freq=3.5, painted_amt=0.06)
    bookcloth('bd_bookcloth', seed=608)
    wet_paint('bd_wetpaint', seed=609)
    kilim('bd_kilim', seed=610)
    gilt('bd_gilt', seed=611)
    palette_wood('bd_palette', seed=612)
    brushed_metal('bd_metal', N=512, c='#c3c7cc', seed=613, smooth=0.8)
    plaster('bd_paper', N=512, stops=[(0, '#f3efe6'), (1, '#fdfbf6')], trowel=0.05, seed=614, smooth=0.05)
    clay('bd_terracotta', N=512, c='#c96a3f', seed=615, bands=0.5)
    foliage('bd_leaf', N=512, dark='#1e4a26', mid='#3f8a3f', light='#8cc760', seed=616, count=500)
    plaster('bd_curtain', N=512, stops=[(0, '#c9395f'), (1, '#f0587f')], trowel=0.2, seed=617, smooth=0.12)
    plaster('bd_shade', N=512, stops=[(0, '#f2c25a'), (1, '#ffe08a')], trowel=0.2, seed=618, smooth=0.1)
    contact(['bd_dropcloth', 'bd_oak', 'bd_wallpaper', 'bd_quilt', 'bd_mahogany', 'bd_bookcloth', 'bd_kilim', 'bd_gilt', 'bd_palette', 'bd_leaf'],
            '/tmp/bd_contact.jpg', 200)
