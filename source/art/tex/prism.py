"""Prism (1.9.22): a space station deck adrift in a nebula - white composite deck plates with violet indicator lights,
pearlescent ramps, gunmetal hex grating, navy hull with light strips, holographic billboards, energy walls, a nebula sky,
a banded gas giant and its rings."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *
from strip import glow_grid


def deck_plates(name, N=1024, base='#d9dde3', line='#3a3f48', light='#a55cff', seed=0, nx=4, ny=4, chevron=None):
    r = np.random.default_rng(seed)
    cid, u, v, edge = tile_grid(N, nx, ny, 0, seed)
    sub_id, su, sv, sedge = tile_grid(N, nx * 2, ny * 2, 0, seed + 1)
    n = fractal(N, 2.2, 3, seed=seed)
    tone = per_cell(cid, seed + 2, 0.93, 1.04)
    col = hexc(base) * tone[..., None] * (0.95 + 0.06 * n)[..., None]
    seam = np.clip((edge - 1.5) / 1.5, 0, 1); sseam = np.clip((sedge - 0.8) / 1.0, 0, 1)
    sub_on = per_cell(sub_id, seed + 3, 0, 1) < 0.35
    col = shade(col, 1 - 0.12 * (1 - sseam) * sub_on)
    col = mix(hexc(line), col, seam)
    # small indicator lights at some panel corners
    em = np.zeros((N, N, 3))
    lights = np.zeros((N, N), np.float32)
    cw, ch = N / nx, N / ny
    for i in range(nx):
        for j in range(ny):
            if r.random() < 0.5:
                x, y = i * cw + 18, j * ch + 18
                cv2.rectangle(lights, (int(x), int(y)), (int(x + 26), int(y + 6)), 1.0, -1, cv2.LINE_AA)
    em += hexc(light) * np.clip(lights + blur(lights, 3) * 0.6, 0, 1)[..., None]
    if chevron:
        yy, xx = np.mgrid[0:N, 0:N] / N
        chev = ((((xx * 6) + np.abs((yy * 6) % 1 - 0.5)) % 1) < 0.18) & (np.abs(yy - 0.5) < 0.35) & (np.abs(xx - 0.5) < 0.35)
        col = np.where(chev[..., None], hexc(chevron) * 0.6, col)
        em += hexc(chevron) * chev[..., None] * 0.9
    scuff = np.clip((fractal(N, 1.6, 10, seed=seed + 4) - 0.7) * 3, 0, 1)
    col = shade(col, 1 - 0.12 * scuff)
    h = 0.5 + 0.08 * bevel(edge - 1.5, 6) - 0.25 * (1 - seam) - 0.06 * (1 - sseam) * sub_on
    save_set(name, np.clip(col + em * 0.7, 0, 1), h, strength=4.0, metal=0.2, smooth=0.55 - 0.2 * scuff, emission=np.clip(em, 0, 1), ao=ao_from_height(h, 3, 1.3))


def pearl(name, N=512, seed=0):
    """Pearlescent ceramic: white with a faint iridescent drift (pink -> mint -> lilac)."""
    n = fractal(N, 2.8, 1, hi=6, seed=seed)
    irid = ramp(n, [(0, '#ddd2e2'), (0.35, '#d2e2dc'), (0.7, '#d8d2ea'), (1, '#e6ddd6')])
    yy, xx = np.mgrid[0:N, 0:N] / N
    lines = (np.abs(((yy * 2) % 1) - 0.5) > 0.497).astype(float)
    col = shade(irid, 1 - 0.3 * lines)
    save_set(name, col, 0.5 - 0.1 * lines, strength=2.0, metal=0.1, smooth=0.88)


def hex_grate(name, N=1024, seed=0, c='#4a515c'):
    cid, e = hex_grid(N, 24, seed)
    hole = e > 4.0
    n = fractal(N, 2.2, 3, seed=seed + 1)
    col = np.where(hole[..., None], hexc('#06080c') + hexc('#5a2a9a') * 0.25 * fractal(N, 2.0, 3, seed=seed + 2)[..., None], hexc(c) * (0.8 + 0.4 * n)[..., None])
    edge = np.clip((4.0 - e) / 4.0, 0, 1)
    h = np.where(hole, 0.0, 0.5 + 0.5 * edge)
    em = np.where(hole[..., None], hexc('#8a4dff') * 0.25 * fractal(N, 2.0, 3, seed=seed + 2)[..., None], 0)
    save_set(name, col, h, strength=6.0, metal=(~hole).astype(float) * 0.8, smooth=0.55, emission=em)


def hull_strips(name, N=1024, base='#1b2236', light='#a55cff', seed=0):
    cid, u, v, edge = tile_grid(N, 3, 4, 0.5, seed)
    n = fractal(N, 2.2, 3, seed=seed)
    col = hexc(base) * per_cell(cid, seed + 1, 0.85, 1.15)[..., None] * (0.9 + 0.15 * n)[..., None]
    seam = np.clip((edge - 1.5) / 1.5, 0, 1)
    greeble = (fractal(N, 1.2, 40, seed=seed + 2) > 0.7).astype(float) * 0.1
    col = col * (0.5 + 0.5 * seam)[..., None] * (1 + greeble)[..., None]
    yy = np.mgrid[0:N, 0:N][0] / N
    strip_ = np.clip(1 - np.abs(yy - 0.5) / 0.008, 0, 1) + np.exp(-((yy - 0.5) / 0.03) ** 2) * 0.4
    em = hexc(light) * np.clip(strip_, 0, 1)[..., None]
    h = 0.5 + 0.1 * bevel(edge - 1.5, 8) + greeble
    save_set(name, np.clip(col + em * 0.8, 0, 1), h, strength=4.0, metal=0.6, smooth=0.6, emission=np.clip(em, 0, 1))


def hologram(name, N=1024, c='#ff8a1f', c2='#ffd36b', seed=0):
    """Holographic billboard: a team emblem (concentric chevrons and rings), data bars, scan lines, all emissive."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    dx = xx - 0.5; dy = yy - 0.5
    rr = np.sqrt(dx * dx + dy * dy)
    em = np.zeros((N, N))
    em += np.clip(1 - np.abs(rr - 0.3) / 0.012, 0, 1) + np.clip(1 - np.abs(rr - 0.22) / 0.006, 0, 1) * 0.7
    chev = np.clip(1 - np.abs(np.abs(dx) * 1.2 - dy + 0.05) / 0.025, 0, 1) * (np.abs(dx) < 0.17) * (rr < 0.2)
    chev += np.clip(1 - np.abs(np.abs(dx) * 1.2 - dy - 0.07) / 0.025, 0, 1) * (np.abs(dx) < 0.14) * (rr < 0.2)
    em += chev
    r = np.random.default_rng(seed)
    for k in range(10):
        x0 = 0.04 + k * 0.012; hgt = r.uniform(0.05, 0.25)
        em += ((np.abs(xx - x0) < 0.004) & (yy > 0.9 - hgt) & (yy < 0.9)).astype(float) * 0.8
        em += ((np.abs(xx - (0.96 - k * 0.012)) < 0.004) & (yy > 0.9 - hgt * 0.8) & (yy < 0.9)).astype(float) * 0.8
    frame = (np.minimum(np.minimum(xx, 1 - xx), np.minimum(yy, 1 - yy)) < 0.012).astype(float)
    em += frame
    scan = 0.75 + 0.25 * np.sin(yy * N * 0.8)
    em = np.clip(em, 0, 1) * scan
    colr = mix(hexc(c), hexc(c2), np.clip(1 - rr * 2, 0, 1))
    emc = colr * em[..., None] + hexc(c) * 0.08
    col = hexc('#05070c') + emc * 0.8
    save_set(name, np.clip(col, 0, 1), None, metal=0.2, smooth=0.9, emission=np.clip(emc, 0, 1))


def energy(name, N=512, c='#ff8a1f', seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N
    n = fractal(N, 2.0, 3, seed=seed, aniso=(1.0, 0.25))
    hexes = hex_grid(N, 10, seed)[1]
    hx = np.clip(1 - hexes / 1.5, 0, 1)
    em = np.clip(0.35 + 0.5 * n + 0.6 * hx, 0, 1) * (0.8 + 0.2 * np.sin(yy * N * 0.6))
    emc = hexc(c) * em[..., None]
    save_set(name, np.clip(emc * 0.6 + 0.05, 0, 1), None, smooth=0.9, emission=np.clip(emc, 0, 1))


def nebula(name, W=4096, H=2048, seed=0):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    n1 = cv2.resize(fractal(1024, 2.4, 1, seed=seed).astype(np.float32), (W, H))
    n2 = cv2.resize(fractal(1024, 2.2, 2, seed=seed + 1).astype(np.float32), (W, H))
    n3 = cv2.resize(fractal(1024, 2.0, 4, seed=seed + 2).astype(np.float32), (W, H))
    lat = (0.5 - yy / H) * np.pi
    dens = np.clip((n1 - 0.36) * 2.0, 0, 1) * np.clip(1 - np.abs(lat - 0.15) / 1.3, 0, 1)
    dust = np.clip((n3 - 0.55) * 3, 0, 1)
    col = np.zeros((H, W, 3), np.float32) + np.array([0.01, 0.012, 0.03], np.float32)
    col += dens[..., None] * mix(hexc('#3b1a7a'), hexc('#c2338f'), n2)[..., :] * 0.9
    col += (dens ** 2)[..., None] * hexc('#ff7ab8') * 0.35
    col += (np.clip((n2 - 0.6) * 2.5, 0, 1) * dens)[..., None] * hexc('#38c8ff') * 0.6
    col *= (1 - 0.7 * dust * dens)[..., None]
    r = np.random.default_rng(seed)
    st = np.zeros((H, W, 3), np.float32)
    for x, y, m, t in zip(r.uniform(0, W, 9000), r.uniform(0, H, 9000), r.random(9000) ** 9, r.random(9000)):
        c = (0.85 + 0.15 * t, 0.88, 1.0 - 0.2 * t)
        cv2.circle(st, (int(x * 4), int(y * 4)), max(1, int((0.4 + 1.8 * m) * 4)), tuple(float(v) * (0.25 + 0.75 * m) for v in c), -1, cv2.LINE_AA, 2)
    col = np.clip(col + st + cv2.GaussianBlur(st, (0, 0), 3) * 0.4, 0, 1)
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor((col * 255).astype(np.uint8), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 92])
    print(' ', name, W)


def gas_giant(name, W=2048, H=1024, seed=0):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lat = yy / H
    turb = cv2.resize((fractal(512, 2.2, 3, seed=seed) - 0.5).astype(np.float32), (W, H))
    v = lat * 22 + turb * 2.5 + 0.6 * np.sin(xx / W * 2 * np.pi * 3 + lat * 30) * 0.2
    bands = np.sin(v) * 0.5 + 0.5
    col = ramp(np.clip(bands * 0.7 + 0.3 * cv2.resize(fractal(512, 2.0, 6, seed=seed + 1).astype(np.float32), (W, H)), 0, 1),
               [(0, '#5a3a8a'), (0.3, '#8a5ab8'), (0.55, '#d9a9d0'), (0.75, '#f0d6c8'), (1, '#b77aa8')])
    sx, sy = W * 0.32, H * 0.62
    d = np.sqrt(((xx - sx) / 1.8) ** 2 + (yy - sy) ** 2)
    storm = np.clip(1 - d / 60, 0, 1)
    col = mix(col, hexc('#f7e2ff'), storm * 0.7)
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor((np.clip(col, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 92])
    print(' ', name, W)


def rings(name, N=1024, seed=0):
    """Ring bands along u (u = 0 inner edge .. 1 outer edge), dark gaps."""
    xx = np.mgrid[0:N, 0:N][0] / N            # bands across v (the ring's radial direction on a lathe)
    n = fractal(N, 1.5, 40, seed=seed, aniso=(0.0001, 1.0))
    dens = np.clip(0.3 + 0.7 * n + 0.3 * np.sin(xx * 60), 0, 1) * (np.abs(xx - 0.62) > 0.02)
    col = ramp(dens, [(0, '#0a0810'), (0.5, '#7a6a8a'), (1, '#e6d8e8')])
    save_set(name, col, None, smooth=0.2, emission=col * 0.25)


if __name__ == '__main__':
    deck_plates('ps_floor', seed=901, base='#b9bfc8')
    pearl('ps_ramp', seed=902)
    hex_grate('ps_deck', seed=903)
    hull_strips('ps_wall', seed=904)
    hull_strips('ps_hull', seed=905, base='#2a3042', light='#38c8ff')
    hologram('ps_holo1', seed=906)
    hologram('ps_holo2', c='#2f8cff', c2='#9fe2ff', seed=907)
    deck_plates('ps_team1', N=512, base='#e7e2da', light='#ff8a1f', seed=908, nx=2, ny=2, chevron='#ff8a1f')
    deck_plates('ps_team2', N=512, base='#dde3ea', light='#2f8cff', seed=909, nx=2, ny=2, chevron='#2f8cff')
    energy('ps_energy', seed=910)
    pearl('ps_bowl', seed=911)
    hull_strips('ps_pillar', N=512, base='#151a26', light='#a55cff', seed=912)
    brushed_metal('ps_chrome', N=512, c='#e3e6ec', seed=913, smooth=0.92, wear=0.05)
    nebula('ps_nebula', seed=914)
    gas_giant('ps_planet', seed=915)
    rings('ps_rings', seed=916)
    contact(['ps_floor', 'ps_ramp', 'ps_deck', 'ps_wall', 'ps_hull', 'ps_holo1', 'ps_holo2', 'ps_team1', 'ps_team2', 'ps_energy', 'ps_bowl', 'ps_rings'], '/tmp/ps_contact.jpg', 200)
