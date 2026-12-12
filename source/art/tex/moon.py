"""Lunar Bowls (1.9.22): powdery regolith with micro-craters, boot prints and rover tracks, rocky crater rims, vesicular
basalt boulders, white spacecraft hull panels, anti-slip ramp plate, crinkled gold MLI foil, solar cells, a Milky Way
sky and a cloudy blue Earth."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *


def craters(N, count, rmin, rmax, seed=0):
    """Height field of bowl-shaped craters with raised rims (tileable)."""
    r = np.random.default_rng(seed)
    h = np.zeros((N, N), np.float32)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    for _ in range(count):
        cx, cy = r.uniform(0, N, 2); rad = rmin * (rmax / rmin) ** r.random() ** 2
        x0, x1 = int(cx - rad * 2), int(cx + rad * 2) + 1; y0, y1 = int(cy - rad * 2), int(cy + rad * 2) + 1
        xs = np.arange(x0, x1) % N; ys = np.arange(y0, y1) % N
        X, Y = np.meshgrid(np.arange(x0, x1) - cx, np.arange(y0, y1) - cy)
        d = np.sqrt(X * X + Y * Y) / rad
        bowl = np.where(d < 1, (d * d - 1) * 0.8, 0) + np.exp(-((d - 1) / 0.18) ** 2) * 0.35 * (d > 0.7)
        h[np.ix_(ys, xs)] += bowl * rad / rmax
    return h


def regolith(name, N=1024, seed=0, tone=('#5d5d5f', '#8a8a8c', '#b4b4b6'), rocks=0.4, tracks=True, boots=True, crater_n=160, big=False):
    n = fractal(N, 2.2, 2, seed=seed); fine = fractal(N, 1.0, 120, seed=seed + 1)
    h = craters(N, crater_n, 4 if not big else 10, 40 if not big else 140, seed + 2)
    h = h + 0.25 * (n - 0.5) + 0.05 * fine
    col = ramp(np.clip(n * 0.6 + 0.2 + 0.3 * fine - 0.15, 0, 1), [(0, tone[0]), (0.5, tone[1]), (1, tone[2])])
    ej = np.clip(blur(np.maximum(h, 0), 6) * 6, 0, 1)
    col = mix(col, hexc(tone[2]) * 1.08, ej * 0.35)
    if rocks > 0:
        f1, f2, cid, _ = voronoi(N, int(700 * rocks), seed + 3)
        on = per_cell(cid, seed + 4, 0, 1) < 0.25; sz = per_cell(cid, seed + 5, 1.5, 5)
        d = np.clip(1 - f1 / sz, 0, 1) * on
        col = mix(col, hexc('#4a4a4c') * (0.8 + 0.5 * d[..., None]), (d > 0).astype(float))
        h = h + np.sqrt(d) * 0.3
    if tracks:
        yy, xx = np.mgrid[0:N, 0:N] / N
        path = 0.5 + 0.18 * np.sin(xx * 2 * np.pi) + 0.06 * np.sin(xx * 6 * np.pi + 1)
        for off in (-0.022, 0.022):
            dd = np.abs(yy - path - off)
            tr = np.clip(1 - dd / 0.008, 0, 1)
            chev = (np.sin(xx * N * 0.9) > 0.2).astype(float)
            h = h - tr * (0.12 + 0.05 * chev)
            col = shade(col, 1 - 0.18 * tr)
    if boots:
        r = np.random.default_rng(seed + 6)
        m = np.zeros((N, N), np.float32)
        x, y, a = r.uniform(0, N), r.uniform(0, N), r.uniform(0, 2 * np.pi)
        for k in range(40):
            a += r.uniform(-0.25, 0.25)
            x = (x + np.cos(a) * 18) % N; y = (y + np.sin(a) * 18) % N
            side = 6 if k % 2 else -6
            px, py = x - np.sin(a) * side, y + np.cos(a) * side
            cv2.ellipse(m, (int(px * 16), int(py * 16)), (int(7 * 16), int(3.2 * 16)), np.degrees(a), 0, 360, 1.0, -1, cv2.LINE_AA, 4)
        tread = (np.sin(np.mgrid[0:N, 0:N][1] * 1.6) > 0).astype(float)
        h = h - m * (0.1 + 0.04 * tread)
        col = shade(col, 1 - 0.15 * m)
    save_set(name, col, h, strength=6.0, smooth=0.05, ao=ao_from_height(h, 5, 2.2))


def basalt(name, N=512, seed=0):
    n = fractal(N, 2.4, 3, seed=seed)
    f1, f2, cid, _ = voronoi(N, 900, seed + 1)
    on = per_cell(cid, seed + 2, 0, 1) < 0.5; sz = per_cell(cid, seed + 3, 1, 4)
    ves = np.clip(1 - f1 / sz, 0, 1) * on
    col = ramp(n, [(0, '#2e2e31'), (0.6, '#48484c'), (1, '#6a6a6e')])
    col = shade(col, 1 - 0.6 * ves)
    h = n * 0.6 - ves * 0.4 + ridged(N, 2.0, 4, seed=seed + 4) * 0.3
    save_set(name, col, h, strength=7.0, smooth=0.15, ao=ao_from_height(h, 4, 2.0))


def hull(name, N=1024, seed=0, base='#e9ebee', stripe=None):
    """Spacecraft panels: off-white painted aluminium in a grid of panels, panel lines, screw rows, a few access hatches,
    scuffs and a hazard stripe."""
    r = np.random.default_rng(seed)
    cid, u, v, edge = tile_grid(N, 3, 2, 0.0, seed)
    tone = per_cell(cid, seed + 1, 0.94, 1.03)
    n = fractal(N, 2.2, 3, seed=seed + 2)
    col = hexc(base) * tone[..., None] * (0.96 + 0.05 * n)[..., None]
    seam = np.clip((edge - 1.5) / 1.5, 0, 1)
    screws = np.zeros((N, N), np.float32)
    cw, ch = N / 3, N / 2
    for i in range(3):
        for j in range(2):
            for t in np.linspace(0, 1, 9):
                for (x, y) in [(i * cw + 10 + t * (cw - 20), j * ch + 10), (i * cw + 10 + t * (cw - 20), (j + 1) * ch - 10),
                               (i * cw + 10, j * ch + 10 + t * (ch - 20)), ((i + 1) * cw - 10, j * ch + 10 + t * (ch - 20))]:
                    cv2.circle(screws, (int(x * 16) % (N * 16), int(y * 16) % (N * 16)), 3 * 16, 1.0, -1, cv2.LINE_AA, 4)
    hatch = np.zeros((N, N), np.float32)
    for k in range(3):
        x, y = r.uniform(0.1, 0.8) * N, r.uniform(0.1, 0.8) * N; w, hh = r.uniform(60, 150), r.uniform(40, 110)
        cv2.rectangle(hatch, (int(x), int(y)), (int(x + w), int(y + hh)), 1.0, 2, cv2.LINE_AA)
    scuff = np.clip((fractal(N, 1.6, 10, seed=seed + 3) - 0.7) * 3, 0, 1)
    col = shade(col, 1 - 0.2 * scuff)
    col = mix(col, hexc('#9a9da3'), screws * 0.8)
    col = shade(col, 1 - 0.55 * hatch - 0.6 * (1 - seam))
    if stripe:
        yy = np.mgrid[0:N, 0:N][0] / N
        sb = (np.abs(yy - 0.5) < 0.03)
        diag = (np.floor((np.mgrid[0:N, 0:N][1] + np.mgrid[0:N, 0:N][0]) / 24) % 2) == 0
        col = np.where((sb & diag)[..., None], hexc(stripe), np.where(sb[..., None], hexc('#222225'), col))
    h = 0.5 + 0.06 * bevel(edge - 1.5, 6) - 0.2 * (1 - seam) - 0.15 * hatch + 0.2 * screws
    save_set(name, col, h, strength=4.0, metal=0.15 + 0.6 * screws, smooth=0.45 - 0.2 * scuff, ao=ao_from_height(h, 3, 1.4))


def antislip(name, N=1024, seed=0):
    g = fractal(N, 0.6, 200, seed=seed)
    grit = (g > 0.6).astype(float) * g
    cid, u, v, edge = tile_grid(N, 2, 2, 0.5, seed)
    seam = np.clip((edge - 2) / 2, 0, 1)
    n = fractal(N, 2.2, 3, seed=seed + 1)
    col = hexc('#6f747c') * (0.85 + 0.2 * n + 0.15 * grit)[..., None]
    yy, xx = np.mgrid[0:N, 0:N]
    edge_band = (np.minimum(v, 1 - v) * N / 2 < 22) & (((xx + yy) // 26) % 2 == 0)
    col = np.where(edge_band[..., None], hexc('#f2b51c'), np.where((np.minimum(v, 1 - v) * N / 2 < 22)[..., None], hexc('#202124'), col))
    col = shade(col, 0.4 + 0.6 * seam)
    h = 0.4 + 0.3 * grit + 0.2 * seam
    save_set(name, col, h, strength=3.0, metal=0.5, smooth=0.25)


def mli_foil(name, N=1024, seed=0, c='#d8a531'):
    """Crinkled multi-layer insulation: faceted gold Kapton, sharp creases, bright speculars."""
    f1, f2, cid, _ = voronoi(N, 500, seed, jitter=1.0)
    f1b, f2b, cid2, _ = voronoi(N, 2200, seed + 1, jitter=1.0)
    nx = per_cell(cid, seed + 2, -1, 1) + per_cell(cid2, seed + 3, -0.5, 0.5)
    ny = per_cell(cid, seed + 4, -1, 1) + per_cell(cid2, seed + 5, -0.5, 0.5)
    yy, xx = np.mgrid[0:N, 0:N] / N
    h = (nx * xx + ny * yy) * 0.6 + fractal(N, 2.6, 4, seed=seed + 6) * 0.4
    crease = np.clip(1 - (f2 - f1) / 2, 0, 1) + np.clip(1 - (f2b - f1b) / 1.5, 0, 1) * 0.5
    col = hexc(c) * (0.75 + 0.35 * per_cell(cid, seed + 7, 0, 1) + 0.1 * per_cell(cid2, seed + 8, 0, 1))[..., None]
    col = shade(col, 1 - 0.3 * crease)
    nrm_x = nx * 0.35; nrm_y = ny * 0.35
    nz = np.ones_like(nrm_x)
    L = np.sqrt(nrm_x ** 2 + nrm_y ** 2 + 1)
    normal = np.dstack([nrm_x / L * 0.5 + 0.5, nrm_y / L * 0.5 + 0.5, nz / L * 0.5 + 0.5])
    save_set(name, col, None, metal=1.0, smooth=0.88 - 0.25 * np.clip(crease, 0, 1), normal=normal)


def solar_cells(name, N=1024, seed=0):
    cid, u, v, edge = tile_grid(N, 8, 8, 0, seed)
    n = fractal(N, 2.0, 4, seed=seed)
    col = hexc('#14244f') * (0.85 + 0.25 * per_cell(cid, seed + 1, 0, 1))[..., None] * (0.95 + 0.1 * n)[..., None]
    yy, xx = np.mgrid[0:N, 0:N] / N
    bus = (np.abs((xx * 8 % 1) - 0.33) < 0.006) | (np.abs((xx * 8 % 1) - 0.66) < 0.006)
    fingers = (np.abs((yy * 8 * 12) % 1 - 0.5) > 0.47)
    col = np.where(bus[..., None], hexc('#c9ccd1'), np.where(fingers[..., None], col * 1.3, col))
    t = np.clip((edge - 2) / 1.5, 0, 1)
    col = mix(hexc('#d9dce0'), col, t)
    save_set(name, col, 0.5 + 0.1 * t, strength=2.0, metal=bus.astype(float) * 0.9 + (1 - t) * 0.8, smooth=0.9)


def starfield(name, W=4096, H=2048, seed=0):
    """Equirectangular night sky: Milky Way band with dust lanes, coloured stars of many magnitudes."""
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lon = xx / W * 2 * np.pi; lat = (yy / H - 0.5) * np.pi
    # galactic band: a great circle tilted 60 degrees
    gx = np.cos(lat) * np.cos(lon); gy = np.cos(lat) * np.sin(lon); gz = np.sin(lat)
    tilt = np.radians(60)
    b = gy * np.sin(tilt) + gz * np.cos(tilt)
    nz = cv2.resize(fractal(1024, 2.2, 2, seed=seed).astype(np.float32), (W, H))
    nz2 = cv2.resize(fractal(1024, 2.0, 8, seed=seed + 1).astype(np.float32), (W, H))
    band_ = np.exp(-(b / 0.22) ** 2) * (0.5 + 0.8 * nz)
    dust = np.clip((nz2 - 0.55) * 3, 0, 1) * np.exp(-(b / 0.08) ** 2)
    glow = np.clip(band_ - dust * 0.8, 0, 1)
    sky = np.zeros((H, W, 3), np.float32)
    sky += glow[..., None] * np.array([0.10, 0.10, 0.13], np.float32)
    sky += (glow ** 2)[..., None] * np.array([0.12, 0.10, 0.08], np.float32)
    count = 26000
    sx = r.uniform(0, W, count); sy = np.arcsin(r.uniform(-1, 1, count)) / np.pi * H + H / 2
    near = np.exp(-((np.sin(sy / H * np.pi - np.pi / 2) * 0) ** 2))
    mag = r.random(count) ** 6
    temp = r.random(count)
    stars = np.zeros((H, W, 3), np.float32)
    for x, y, m, t in zip(sx, sy, mag, temp):
        c = np.array([0.75 + 0.25 * t, 0.85, 1.0 - 0.3 * t], np.float32) if t > 0.5 else np.array([0.8, 0.88, 1.0], np.float32)
        rad = 0.6 + 2.6 * m
        cv2.circle(stars, (int(x * 4), int(y * 4)), max(1, int(rad * 4)), (0.25 + 0.75 * m) * c, -1, cv2.LINE_AA, 2)
    halo = cv2.GaussianBlur(stars, (0, 0), 3) * 0.5
    sky = np.clip(sky + stars + halo, 0, 1)
    to = lambda a: (np.clip(a, 0, 1) ** (1 / 2.2) * 255 + 0.5).astype(np.uint8)
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor(to(sky ** 2.2 * 1.0), cv2.COLOR_RGB2BGR) if False else cv2.cvtColor((np.clip(sky, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 92])
    print(' ', name, W)


def earth(name, W=2048, H=1024, seed=0):
    """Equirectangular invented Earth-like planet: deep oceans, green-brown continents, ice caps, swirling clouds."""
    land = cv2.resize((fractal(1024, 2.8, 1, hi=10, seed=seed) * 0.8 + fractal(1024, 2.0, 8, hi=60, seed=seed + 9) * 0.2).astype(np.float32), (W, H))
    yy = np.mgrid[0:H, 0:W][0] / H
    lat = np.abs(yy - 0.5) * 2
    lm = land > 0.6
    ocean = mix(hexc('#0b2a6b'), hexc('#1f5fae'), np.clip((land - 0.3) * 3, 0, 1))
    veg = ramp(np.clip((land - 0.6) * 5, 0, 1), [(0, '#4f7a35'), (0.5, '#7a7a45'), (1, '#b49a6a')])
    veg = mix(veg, hexc('#c9b382'), np.clip((0.35 - np.abs(lat - 0.3)) * 3, 0, 1) * 0.5)
    col = np.where(lm[..., None], veg, ocean)
    ice = lat > 0.82 + 0.05 * cv2.resize(fractal(512, 2, 6, seed=seed + 1).astype(np.float32), (W, H))
    col = np.where(ice[..., None], hexc('#f2f6fb'), col)
    cl = cv2.resize(fractal(1024, 2.0, 3, hi=60, seed=seed + 2).astype(np.float32), (W, H))
    sw = cv2.resize((fractal(512, 2.2, 2, seed=seed + 3) - 0.5).astype(np.float32), (W, H))
    yyy, xxx = np.mgrid[0:H, 0:W].astype(np.float32)
    cl = cv2.remap(cl, (xxx + sw * 140) % W, np.clip(yyy + sw * 40, 0, H - 1), cv2.INTER_LINEAR)
    clouds = np.clip((cl - 0.52) * 3, 0, 1) * 0.9
    col = mix(col, hexc('#ffffff'), clouds)
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor((np.clip(col, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 92])
    print(' ', name, W)


if __name__ == '__main__':
    regolith('mn_regolith', seed=701)
    regolith('mn_rimrock', seed=702, tone=('#4a4a4c', '#707073', '#98989b'), rocks=1.5, tracks=False, boots=False, crater_n=60)
    regolith('mn_far', seed=703, tone=('#606063', '#8c8c8f', '#b0b0b3'), rocks=0.2, tracks=False, boots=False, crater_n=90, big=True)
    basalt('mn_basalt', seed=704)
    hull('mn_hull', seed=705)
    hull('mn_hull_stripe', seed=706, stripe='#f2b51c')
    antislip('mn_ramp', seed=707)
    mli_foil('mn_foil', seed=708)
    mli_foil('mn_foil_silver', seed=709, c='#c9ccd2')
    solar_cells('mn_solar', seed=710)
    brushed_metal('mn_alu', N=512, c='#c9cdd3', seed=711, smooth=0.75)
    plaster('mn_flag', N=256, stops=[(0, '#d0d0d0'), (1, '#f0f0f0')], trowel=0.1, seed=712, smooth=0.1)
    starfield('mn_stars', seed=713)
    earth('mn_earth', seed=714)
    contact(['mn_regolith', 'mn_rimrock', 'mn_far', 'mn_basalt', 'mn_hull', 'mn_hull_stripe', 'mn_ramp', 'mn_foil', 'mn_solar', 'mn_alu'], '/tmp/mn_contact.jpg', 200)
