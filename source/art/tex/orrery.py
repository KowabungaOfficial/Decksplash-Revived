"""Orrery (1.9.22): an antique brass orrery - navy enamel star chart, walnut parquet with brass inlay, polished and
engine-turned brass, hammered gold sun bowl, burgundy velvet, cloisonne enamel team balconies, an antique globe."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *


def draw_line(img, a, b, w, val=1.0):
    """Anti-aliased line onto a float image, wrapping across the tile edges."""
    N = img.shape[0]
    for dx in (-N, 0, N):
        for dy in (-N, 0, N):
            p0 = (int((a[0] + dx) * 16), int((a[1] + dy) * 16)); p1 = (int((b[0] + dx) * 16), int((b[1] + dy) * 16))
            cv2.line(img, p0, p1, val, max(1, int(w)), cv2.LINE_AA, 4)


def starmap(name, N=1024, seed=0):
    r = np.random.default_rng(seed)
    neb = fractal(N, 2.6, 1, hi=10, seed=seed)
    col = ramp(neb, [(0, '#0f1f4f'), (0.5, '#16306e'), (0.8, '#22438a'), (1, '#3a5aa0')])
    # coordinate grid: fine gold lines every 1/8, bold every 1/2
    yy, xx = np.mgrid[0:N, 0:N] / N
    def grid(k, w):
        gx = np.abs(((xx * k) % 1) - 0.5); gy = np.abs(((yy * k) % 1) - 0.5)
        return np.clip(1 - (0.5 - np.maximum(gx, gy)) * N / k / w, 0, 1)
    gold = hexc('#d9b45a')
    gl = np.maximum(grid(8, 0.9) * 0.35, grid(2, 1.6) * 0.8)
    # stars
    stars = np.zeros((N, N), np.float32)
    pts = r.random((260, 2)) * N
    mags = r.random(260) ** 3
    for (x, y), m in zip(pts, mags):
        for dx in (-N, 0, N):
            for dy in (-N, 0, N):
                cv2.circle(stars, (int((x + dx) * 16), int((y + dy) * 16)), int((0.8 + 3.5 * m) * 16), 1.0, -1, cv2.LINE_AA, 4)
    glow = blur(stars, 4) * 0.6
    # constellations: chains between near stars
    lines = np.zeros((N, N), np.float32)
    for c in range(16):
        i = r.integers(len(pts)); chain = [pts[i]]
        for k in range(r.integers(3, 7)):
            p = chain[-1]
            d = np.linalg.norm(pts - p, axis=1); d[d < 1] = 1e9
            cand = np.argsort(d)[:4]
            q = pts[r.choice(cand)]
            if np.linalg.norm(q - p) > N * 0.2: break
            chain.append(q)
        for a, b in zip(chain[:-1], chain[1:]): draw_line(lines, a, b, 1.6 * 16 / 16)
    lines = np.clip(lines, 0, 1)
    col = mix(col, gold * 0.85, gl * 0.6)
    col = mix(col, gold, lines * 0.85)
    col = mix(col, hexc('#fff7df'), np.clip(stars + glow, 0, 1))
    metal = np.clip(gl * 0.8 + lines, 0, 1)
    h = 0.5 + 0.05 * gl + 0.06 * lines + 0.04 * stars
    em = (hexc('#fff3c8') * np.clip(stars + glow * 0.8, 0, 1)[..., None]) * 0.9
    save_set(name, painted(col, 0.05, seed), h, strength=2.0, metal=metal, smooth=0.86, emission=em)


def hammered(name, N=1024, stops=None, seed=0, glow=None, dents=900):
    f1, f2, cid, _ = voronoi(N, dents, seed)
    cell = np.sqrt((N * N) / dents) * 0.6
    dent = np.clip(f1 / cell, 0, 1) ** 2
    n = fractal(N, 2.2, 2, seed=seed + 1)
    stops = stops or [(0, '#8a4a12'), (0.5, '#c9801f'), (0.85, '#f2bb4a'), (1, '#ffe39a')]
    col = ramp(np.clip(0.25 + 0.5 * n + 0.3 * (1 - dent), 0, 1), stops)
    h = 1 - dent * 0.6
    em = None
    if glow:
        em = hexc(glow) * (0.25 + 0.75 * n)[..., None] * (0.5 + 0.5 * (1 - dent))[..., None]
    save_set(name, col, h, strength=5.0, metal=0.95, smooth=0.7 - 0.2 * dent, emission=em)


def sunburst(name, N=1024, seed=0):
    """Centred on the tile corner (uv 0,0): flame rays in gold over a red-orange disc, a face-less inner sun."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    dx = (xx + 0.5) % 1 - 0.5; dy = (yy + 0.5) % 1 - 0.5
    rr = np.sqrt(dx * dx + dy * dy) * 2; ang = np.arctan2(dy, dx)
    n = fractal(N, 2.4, 2, seed=seed)
    rays = 0.5 + 0.5 * np.cos(ang * 16 + np.sin(rr * 10) * 0.6)
    rays2 = 0.5 + 0.5 * np.cos(ang * 32 + 1.0)
    reach = 0.55 + 0.3 * rays + 0.1 * rays2
    ray_m = (rr < reach) & (rr > 0.3)
    col = ramp(np.clip(rr + 0.1 * n, 0, 1), [(0, '#ffe7a3'), (0.3, '#ffbf3f'), (0.6, '#e2631a'), (1, '#5e1608')])
    col = np.where(ray_m[..., None], mix(hexc('#ffcc55'), hexc('#d9822a'), np.clip((rr - 0.3) / 0.6, 0, 1)), col)
    ring = (np.abs(rr - 0.3) < 0.012) | (np.abs(rr - 0.95) < 0.01)
    col = np.where(ring[..., None], hexc('#ffe9a8'), col)
    metal = (ray_m | ring | (rr < 0.3)).astype(float) * 0.9
    em = col * np.clip(1.2 - rr, 0, 1)[..., None] * 0.8
    h = 0.5 + 0.1 * ray_m + 0.08 * ring
    save_set(name, col, h, strength=3.0, metal=metal, smooth=0.75, emission=em)


def cloisonne(name, N=1024, fills=None, seed=0, cells=180):
    f1, f2, cid, _ = voronoi(N, cells, seed, jitter=0.9)
    d = (f2 - f1) * 0.5
    wire = np.clip(1 - (d - 1.5) / 1.5, 0, 1)
    pal = np.array([hexc(c) for c in fills])
    pick = per_cell(cid, seed + 1, 0, len(pal) - 0.001).astype(int)
    shadev = per_cell(cid, seed + 2, 0.85, 1.1)
    inner = np.clip(d / 18.0, 0, 1)
    col = pal[pick] * shadev[..., None] * (0.8 + 0.25 * inner[..., None])
    col = mix(col, hexc('#e1bd62'), wire)
    h = 0.4 + 0.35 * wire + 0.1 * inner
    save_set(name, painted(col, 0.05, seed), h, strength=4.0, metal=wire * 0.95, smooth=0.9 - 0.1 * wire)


def guilloche(name, N=512, c='#cfa24c', seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N * 2 * np.pi
    v = np.zeros((N, N))
    for k in range(6):
        a = k * np.pi / 6
        v += np.sin(8 * (xx * np.cos(a) + yy * np.sin(a)) + 3 * np.sin(4 * (xx * np.sin(a) - yy * np.cos(a))))
    lines = np.abs(np.sin(v * 2.2))
    col = hexc(c) * (0.82 + 0.25 * lines)[..., None]
    save_set(name, col, 0.5 + 0.2 * lines, strength=3.0, metal=1.0, smooth=0.72 + 0.15 * lines)


def velvet(name, N=512, c='#5c0f22', seed=0):
    n = fractal(N, 2.0, 3, seed=seed); f = fractal(N, 1.0, 120, seed=seed + 1)
    col = hexc(c) * (0.7 + 0.5 * n + 0.1 * f)[..., None]
    r = np.random.default_rng(seed)
    st = np.zeros((N, N), np.float32)
    for x, y in r.random((40, 2)) * N:
        for k in range(4):
            a = k * np.pi / 4
            draw_line(st, (x - 6 * np.cos(a), y - 6 * np.sin(a)), (x + 6 * np.cos(a), y + 6 * np.sin(a)), 1.2)
    col = mix(col, hexc('#e3c06a'), np.clip(st, 0, 1))
    save_set(name, col, 0.5 + 0.1 * f, strength=1.5, metal=np.clip(st, 0, 1) * 0.9, smooth=0.12 + 0.6 * np.clip(st, 0, 1))


def antique_globe(name, N=1024, seed=0):
    """Equirectangular antique globe: parchment seas, olive-ochre lands with coast shading, meridians and parallels."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    land = fractal(N, 2.4, 2, hi=24, seed=seed)
    lm = land > 0.58
    coast = np.clip(1 - np.abs(land - 0.58) / 0.012, 0, 1)
    sea = ramp(fractal(N, 2.0, 2, seed=seed + 1), [(0, '#cbb88f'), (1, '#e6d7b0')])
    lnd = ramp(np.clip((land - 0.58) * 4, 0, 1), [(0, '#a8955a'), (0.5, '#8c7a42'), (1, '#6f5d33')])
    col = np.where(lm[..., None], lnd, sea)
    col = mix(col, hexc('#5a4528'), coast * 0.8)
    mer = (np.abs(((xx * 12) % 1) - 0.5) > 0.495) | (np.abs(((yy * 6) % 1) - 0.5) > 0.493)
    col = mix(col, hexc('#7a5a33'), mer.astype(float) * 0.7)
    col = col * (0.85 + 0.2 * fractal(N, 2.2, 4, seed=seed + 2))[..., None]
    save_set(name, col, 0.5 + 0.05 * lm, strength=2.0, smooth=0.55)


if __name__ == '__main__':
    starmap('or_starmap', seed=401)
    wood_planks('or_walnut', rows=9, min_len=0.35, max_len=0.7, early='#6b4126', late='#3f2414', tint_var=0.1, gap=3.0,
                gap_col='#c79b45', nails=False, seed=402, smooth=0.78, knots=0.2, ring_freq=3.0, painted_amt=0.08)
    brushed_metal('or_brass', N=512, c='#c9a24f', seed=403, smooth=0.78, wear=0.25)
    guilloche('or_guilloche', seed=404)
    hammered('or_sun', stops=[(0, '#7a2a0c'), (0.45, '#c0561a'), (0.8, '#f29a2e'), (1, '#ffd77a')], seed=405, glow='#ff7a24')
    sunburst('or_sunburst', seed=406)
    velvet('or_velvet', seed=407)
    cloisonne('or_team1', fills=['#c8341e', '#e8561f', '#f08a2a', '#a6231a', '#ffb347'], seed=408)
    cloisonne('or_team2', fills=['#1a4fb5', '#2a74d6', '#14336f', '#3aa0e8', '#0f8a9e'], seed=409)
    brushed_metal('or_bronze', N=512, c='#6b5232', seed=410, smooth=0.6, wear=0.3)
    antique_globe('or_globe', seed=411)
    plaster('or_glow', N=256, stops=[(0, '#fff1cf'), (1, '#fff8e6')], trowel=0.2, seed=412, smooth=0.9)
    contact(['or_starmap', 'or_walnut', 'or_brass', 'or_guilloche', 'or_sun', 'or_sunburst', 'or_velvet', 'or_team1', 'or_team2',
             'or_bronze', 'or_globe', 'or_glow'], '/tmp/or_contact.jpg', 200)
