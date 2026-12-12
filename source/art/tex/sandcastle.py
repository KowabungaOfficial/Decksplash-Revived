"""Sandcastle (1.9.22): packed and wet sand, moulded sand bricks, shell-studded tops, pebble mosaic, driftwood,
beach-towel team bases, bright plastic toys."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *
from lagoon import mosaic, stripes, swirl_ink


def sand(name, N=1024, stops=None, ripple=0.6, ripple_freq=9, wet=0.0, grains=1.0, shells=0.0, seed=0, smooth=0.12,
         pebbles=0.0, footprints=0):
    """Sand: fine grains, wind/water ripple marks, optional wet sheen, shell bits and pebbles."""
    r = np.random.default_rng(seed)
    stops = stops or [(0, '#cfae7c'), (0.5, '#e2c592'), (1, '#f1dcb0')]
    n1 = fractal(N, 2.4, 2, seed=seed); n2 = fractal(N, 1.2, 80, seed=seed + 1)
    wx = fractal(N, 2.5, 1, seed=seed + 2) - 0.5; wy = fractal(N, 2.5, 1, seed=seed + 3) - 0.5
    yy, xx = np.mgrid[0:N, 0:N] / N
    rip = np.sin((yy * ripple_freq + wx * 1.6 + 0.3 * np.sin(xx * 2 * np.pi * 2 + wy * 3)) * 2 * np.pi)
    rip = (np.abs(rip) ** 0.7 * np.sign(rip) * 0.5 + 0.5)
    col = ramp(np.clip(n1 * 0.8 + 0.1 + (rip - 0.5) * 0.25 * ripple, 0, 1), stops)
    speck = (n2 > 0.78) * 0.12 * grains - (n2 < 0.2) * 0.08 * grains
    col = col * (1 + speck)[..., None]
    h = 0.5 + 0.25 * (rip - 0.5) * ripple + 0.15 * (n1 - 0.5) + 0.06 * n2 * grains
    sm = np.full((N, N), smooth)
    if wet > 0:
        wm = np.clip((fractal(N, 2.2, 3, seed=seed + 4) - 0.35) * 2.2, 0, 1) * wet
        col = shade(col, 1 - 0.38 * wm)
        sm = sm + wm * 0.55
        h = h * (1 - 0.6 * wm) + 0.5 * 0.6 * wm
    if shells > 0:
        f1, f2, cid, _ = voronoi(N, int(900 * shells), seed + 5, jitter=1.0)
        on = per_cell(cid, seed + 6, 0, 1) < 0.35
        sz = per_cell(cid, seed + 7, 1.2, 3.2)
        m = (f1 < sz) & on
        pal = np.array([hexc(c) for c in ['#fff4ea', '#f6d7c6', '#e9b7a4', '#fdeee0', '#c9a6a0']])
        pick = per_cell(cid, seed + 8, 0, len(pal) - 0.001).astype(int)
        col = np.where(m[..., None], pal[pick], col)
        h = np.where(m, h + 0.06, h)
        sm = np.where(m, 0.45, sm)
    if pebbles > 0:
        f1, f2, cid, _ = voronoi(N, int(300 * pebbles), seed + 9, jitter=1.0)
        on = per_cell(cid, seed + 10, 0, 1) < 0.4
        sz = per_cell(cid, seed + 11, 3, 8)
        d = np.clip(1 - f1 / sz, 0, 1) * on
        pal = np.array([hexc(c) for c in ['#8d8278', '#b5a99a', '#6f6a66', '#c9bdab', '#a07f63']])
        pick = per_cell(cid, seed + 12, 0, len(pal) - 0.001).astype(int)
        col = mix(col, pal[pick] * (0.85 + 0.25 * d[..., None]), (d > 0).astype(float))
        h = h + np.sqrt(d) * 0.25
        sm = np.where(d > 0, 0.4, sm)
    save_set(name, col, h, strength=4.0, smooth=sm, ao=ao_from_height(h, 4, 1.6))


def sand_bricks(name, N=1024, seed=0, palette=None, joint='#b0915f', cols=4, rows=6):
    """Bucket-moulded sand blocks: crumbly, soft edges, tool marks, sand-filled joints."""
    stone_blocks(name, N, cols=cols, rows=rows, palette=palette or [(0, '#c99f64'), (0.5, '#d9b47c'), (1, '#e8c994')],
                 joint_col=joint, joint=5.0, chip=9.0, pits=0.35, seed=seed, smooth=0.08, painted_amt=0.1, rough=1.6)


def pebble_mosaic(name, N=1024, seed=0):
    """Sand-set pebble mosaic in rings and waves (castle courtyard)."""
    f1, f2, cid, pts = voronoi(N, 1500, seed, jitter=0.8, aspect=(1.0, 1.6))
    d = (f2 - f1) * 0.5
    tile = np.clip((d - 3.0) / 3.0, 0, 1)
    x = pts[:, 0] % 1; y = pts[:, 1] % 1
    v = np.sin((y * 3 + 0.18 * np.sin(x * 4 * np.pi)) * 2 * np.pi)
    pal = np.where((v > 0.45)[:, None], hexc('#3f4f5c'), np.where((v < -0.55)[:, None], hexc('#c86f4e'), hexc('#ddd3c2')))
    rr = np.random.default_rng(seed)
    pal = np.clip(pal * rr.uniform(0.82, 1.12, (len(pal), 1)), 0, 1)
    sandc = ramp(fractal(N, 2.2, 6, seed=seed + 1), [(0, '#c8a56f'), (1, '#e2c58f')])
    col = mix(sandc, pal[cid] * (0.9 + 0.15 * bevel(d, 8)[..., None]), tile)
    h = 0.3 + 0.7 * tile * np.sqrt(bevel(d - 3, 9))
    save_set(name, painted(col, 0.1, seed), h, strength=6.0, smooth=0.12 + 0.5 * tile, ao=ao_from_height(h, 4, 2.0))


def towel(name, N=512, stripes_=None, seed=0):
    """Terry-cloth beach towel: soft loops, wide stripes, a woven border band."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    stripes_ = stripes_ or [('#ff8a1f', 0.32), ('#ffd23f', 0.14), ('#ffffff', 0.08), ('#ff5a36', 0.18), ('#ffd23f', 0.14), ('#ffffff', 0.14)]
    edges = np.cumsum([w for _, w in stripes_]); edges = edges / edges[-1]
    idx = np.searchsorted(edges, xx, side='right').clip(0, len(stripes_) - 1)
    pal = np.array([hexc(c) for c, _ in stripes_])
    col = pal[idx]
    loops = band(N, 90, 200, seed) 
    col = col * (0.82 + 0.28 * loops[..., None])
    weave = (np.sin(yy * N * 0.9) * 0.5 + 0.5) * (np.abs(xx - 0.5) > 0.46)
    col = col * (1 - 0.1 * weave[..., None])
    col = col * (0.95 + 0.08 * fractal(N, 2.0, 3, seed=seed + 1))[..., None]
    h = 0.5 + 0.4 * loops
    save_set(name, col, h, strength=3.0, smooth=0.04)


def plastic(name, c, N=256, seed=0, smooth=0.78):
    """Toy plastic: flat colour, faint mould flow lines, very fine scuffs."""
    n = fractal(N, 2.2, 2, seed=seed)
    sc = fractal(N, 0.8, 60, seed=seed + 1, aniso=(1, 0.05))
    col = hexc(c) * (0.96 + 0.06 * n)[..., None]
    smm = smooth - 0.25 * np.clip((sc - 0.8) * 6, 0, 1)
    save_set(name, col, 0.5 + 0.02 * n, strength=1.0, smooth=smm)


def beach_ball(name, N=512):
    """Six coloured panels with white caps (u around, v from pole to pole)."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    pal = np.array([hexc(c) for c in ['#ff4b3e', '#ffffff', '#2f7fe0', '#ffffff', '#ffd23f', '#ffffff']])
    col = pal[(xx * 6).astype(int) % 6]
    cap = (yy < 0.1) | (yy > 0.9)
    col = np.where(cap[..., None], hexc('#ffffff'), col)
    seam = (np.abs((xx * 6) % 1 - 0.0) < 0.01) | (np.abs(yy - 0.1) < 0.004) | (np.abs(yy - 0.9) < 0.004)
    col = col * (1 - 0.15 * seam[..., None])
    save_set(name, col, None, smooth=0.85)


def scallop(name, N=512, seed=0):
    """Scallop shell: radial ribs (along v) with growth bands (along u) in peach and cream."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    ribs = np.abs(np.sin(xx * np.pi * 18))
    growth = np.sin(yy * np.pi * 40 + fractal(N, 2, 3, seed=seed) * 6) * 0.5 + 0.5
    col = ramp(np.clip(0.3 + 0.5 * ribs + 0.2 * growth * (1 - ribs), 0, 1), [(0, '#c4705a'), (0.5, '#f0a689'), (1, '#fff1e2')])
    h = ribs ** 0.6 * 0.8 + growth * 0.08
    save_set(name, col, h, strength=5.0, smooth=0.55)


def driftwood(name, N=512, seed=0):
    """Silvered, sea-worn wood with long cracks (u along the grain)."""
    n = fractal(N, 1.4, 40, seed=seed, aniso=(0.03, 1.0))
    n2 = fractal(N, 2.2, 3, seed=seed + 1)
    cracks = np.clip((ridged(N, 2.0, 6, seed=seed + 2) - 0.86) * 8, 0, 1) * (fractal(N, 2, 4, seed=seed + 3) > 0.5)
    col = ramp(np.clip(n * 0.6 + n2 * 0.5 - 0.05, 0, 1), [(0, '#6f675d'), (0.4, '#a39a8c'), (0.8, '#cfc7b8'), (1, '#e9e2d4')])
    col = shade(col, 1 - 0.6 * cracks)
    h = 0.5 + 0.3 * (n - 0.5) - 0.4 * cracks
    save_set(name, col, h, strength=6.0, smooth=0.15)


def crab_shell(name, N=256, seed=0):
    n = fractal(N, 2.2, 3, seed=seed); sp = fractal(N, 1.5, 30, seed=seed + 1)
    col = ramp(np.clip(n * 0.8 + 0.1, 0, 1), [(0, '#b3261e'), (0.6, '#e8452f'), (1, '#ff7a52')])
    col = mix(col, hexc('#fff0d8'), np.clip((sp - 0.82) * 6, 0, 1) * 0.6)
    save_set(name, col, 0.5 + 0.2 * sp, strength=2.0, smooth=0.6)


if __name__ == '__main__':
    sand('sc_packed', stops=[(0, '#c79f68'), (0.5, '#dcbb87'), (1, '#ecd4a6')], ripple=0.25, ripple_freq=6, shells=0.4, seed=201)
    sand('sc_wet', stops=[(0, '#8f7350'), (0.5, '#a88a61'), (1, '#c2a479')], ripple=0.8, ripple_freq=11, wet=1.0, seed=202, smooth=0.3)
    sand('sc_dune', stops=[(0, '#d6b98a'), (0.5, '#e8d0a3'), (1, '#f5e5c4')], ripple=1.0, ripple_freq=14, seed=203)
    sand('sc_seabed', N=512, stops=[(0, '#6d6a55'), (0.5, '#8a8263'), (1, '#a99c76')], ripple=1.0, ripple_freq=7, wet=1.0, pebbles=1.0, seed=204, smooth=0.4)
    sand('sc_shells', N=512, stops=[(0, '#d3ad73'), (1, '#e9cc98')], ripple=0.1, shells=3.0, pebbles=0.6, seed=205)
    sand_bricks('sc_brick', seed=211)
    sand_bricks('sc_brick_dark', N=512, seed=212, palette=[(0, '#a8834f'), (0.5, '#b8945e'), (1, '#c9a46c')], joint='#8d7046', cols=3, rows=4)
    pebble_mosaic('sc_pebble', seed=221)
    wood_planks('sc_drift', rows=8, min_len=0.45, max_len=0.9, early='#b9b0a1', late='#8e8576', tint_var=0.1, silver=1.0, gap=4,
                gap_col='#2b2620', nails=True, nail_col='#5a3a26', seed=231, smooth=0.15, knots=0.4, ring_freq=2.4)
    towel('sc_team1', seed=241)
    towel('sc_team2', stripes_=[('#1f6fe0', 0.32), ('#7fd0ff', 0.14), ('#ffffff', 0.08), ('#3346c8', 0.18), ('#7fd0ff', 0.14), ('#ffffff', 0.14)], seed=242)
    plastic('sc_red', '#ec3b2f', seed=1); plastic('sc_yellow', '#ffc81e', seed=2); plastic('sc_blue', '#1f8ff0', seed=3); plastic('sc_green', '#3cc46b', seed=4)
    beach_ball('sc_ball')
    scallop('sc_scallop')
    driftwood('sc_log')
    crab_shell('sc_crab')
    stripes('sc_windbreak', '#2bb673', '#fff7e8', 6, seed=251)
    stripes('sc_flag', '#ff4b3e', '#fff3e0', 2, N=256, seed=252)
    painted_metal('sc_rail', paint='#ffcf3f', under='#6d6458', chips=0.4, seed=253, smooth=0.6, rust='#8a4b26')
    contact(['sc_packed', 'sc_wet', 'sc_dune', 'sc_seabed', 'sc_shells', 'sc_brick', 'sc_brick_dark', 'sc_pebble', 'sc_drift', 'sc_team1',
             'sc_team2', 'sc_red', 'sc_ball', 'sc_scallop', 'sc_log', 'sc_crab', 'sc_windbreak', 'sc_rail'], '/tmp/sc_contact.jpg', 200)
