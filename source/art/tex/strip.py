"""The Strip (1.9.22): a neon grid world - dark glossy panels with glowing grid lines, circuit-traced decks, team grids,
neon wall bands, glowing rails, a grid ground to the horizon, a night sky with a glowing horizon and a data-city skyline."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *
from orrery import draw_line


def glow_grid(N, k, width, soft):
    yy, xx = np.mgrid[0:N, 0:N] / N
    dx = np.abs(((xx * k) % 1) - 0.5) * 2; dy = np.abs(((yy * k) % 1) - 0.5) * 2
    d = (1 - np.maximum(dx, dy)) * N / k / 2          # pixels to the nearest line
    core = np.clip(1 - d / width, 0, 1)
    halo = np.exp(-(d / soft) ** 2) * 0.5
    return core, halo


def neon_panel(name, N=1024, base='#070b14', line='#39e6ff', k=4, width=1.6, soft=7, seed=0, smooth=0.9, major=None, sub=None):
    n = fractal(N, 2.4, 2, seed=seed)
    col = hexc(base) * (0.8 + 0.4 * n)[..., None]
    cid, u, v, edge = tile_grid(N, k, k, 0, seed)
    seam = np.clip((edge - 1) / 1.5, 0, 1)
    tone = per_cell(cid, seed + 1, 0.85, 1.15)
    col = col * tone[..., None] * (0.6 + 0.4 * seam)[..., None]
    core, halo = glow_grid(N, k, width, soft)
    em = hexc(line) * np.clip(core + halo * 0.5, 0, 1)[..., None]
    if major is not None:
        c2, h2 = glow_grid(N, 1, width * 1.8, soft * 1.6)
        em = em + hexc(major) * np.clip(c2 + h2 * 0.6, 0, 1)[..., None]
    if sub is not None:
        c3, h3 = glow_grid(N, k * 4, 0.7, 2)
        em = em + hexc(sub) * (c3 * 0.25)[..., None]
    em = np.clip(em, 0, 1)
    col = np.clip(col + em * 0.85, 0, 1)
    h = 0.5 + 0.1 * seam - 0.05 * core
    save_set(name, col, h, strength=2.0, metal=0.6, smooth=smooth * (0.85 + 0.15 * seam), emission=em)


def circuit(name, N=1024, base='#0a0f1a', line='#39e6ff', seed=0, density=60):
    """Glowing circuit traces: orthogonal/diagonal routed lines between pads, on a dark panel."""
    r = np.random.default_rng(seed)
    n = fractal(N, 2.4, 2, seed=seed)
    col = hexc(base) * (0.8 + 0.4 * n)[..., None]
    tr = np.zeros((N, N), np.float32); pads = np.zeros((N, N), np.float32)
    G = 32
    for k in range(density):
        x, y = r.integers(0, N // G) * G, r.integers(0, N // G) * G
        pts = [(x, y)]
        for s in range(r.integers(2, 6)):
            d = r.integers(0, 8) * 45
            L = r.integers(1, 6) * G
            x2 = x + int(round(np.cos(np.radians(d)))) * L; y2 = y + int(round(np.sin(np.radians(d)))) * L
            pts.append((x2, y2)); x, y = x2, y2
        for a, b in zip(pts[:-1], pts[1:]): draw_line(tr, a, b, 2.2)
        for p in (pts[0], pts[-1]):
            for dx in (-N, 0, N):
                for dy in (-N, 0, N):
                    cv2.circle(pads, ((p[0] + dx) * 16, (p[1] + dy) * 16), 6 * 16, 1.0, 2 * 16 // 2, cv2.LINE_AA, 4)
    tr = np.clip(tr, 0, 1); pads = np.clip(pads, 0, 1)
    glow = blur(np.maximum(tr, pads), 4) * 0.6
    em = hexc(line) * np.clip(tr * 0.8 + pads + glow, 0, 1)[..., None]
    cid, u, v, edge = tile_grid(N, 2, 2, 0, seed)
    seam = np.clip((edge - 1) / 1.5, 0, 1)
    col = col * (0.6 + 0.4 * seam)[..., None] + em * 0.8
    save_set(name, np.clip(col, 0, 1), 0.5 + 0.1 * seam + 0.05 * tr, strength=2.0, metal=0.6, smooth=0.85, emission=np.clip(em, 0, 1))


def neon_band(name, N=512, base='#06080e', line='#39e6ff', seed=0, bands=((0.5, 0.025),), vlines=0):
    """Wall panel: black gloss, horizontal neon bands at given v (centre, half-width), optional vertical seams."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    n = fractal(N, 2.4, 2, seed=seed)
    col = hexc(base) * (0.8 + 0.4 * n)[..., None]
    em = np.zeros((N, N))
    for c, w in bands:
        d = np.abs(yy - c)
        em = np.maximum(em, np.clip(1 - d / w, 0, 1) ** 0.5 + np.exp(-(d / (w * 4)) ** 2) * 0.35)
    if vlines:
        d = np.abs(((xx * vlines) % 1) - 0.5) * 2
        seam = np.clip((1 - d) * N / vlines / 2 / 1.5, 0, 1)
        col = col * (1 - 0.6 * (seam < 1))[..., None] if False else col * (0.5 + 0.5 * np.clip((1 - d) * N / vlines / 2 - 1, 0, 1))[..., None]
    emc = hexc(line) * np.clip(em, 0, 1)[..., None]
    save_set(name, np.clip(col + emc * 0.8, 0, 1), None, metal=0.5, smooth=0.9, emission=emc)


def sky(name, W=2048, H=1024, seed=0):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    lat = (0.5 - yy / H) * 180        # +90 top
    col = np.zeros((H, W, 3), np.float32)
    top = hexc('#010207'); mid = hexc('#06102a'); hor = hexc('#0b3a5e')
    t = np.clip(lat / 60, 0, 1)
    col = mix(hor, mid, np.clip(t * 3, 0, 1)) * (1 - t[..., None]) + mid * 0 + top * t[..., None]
    glow = np.exp(-np.maximum(lat, 0) / 3.0) * (lat > -2)
    col += glow[..., None] * hexc('#1fd6ff') * 0.55
    glow2 = np.exp(-np.maximum(lat, 0) / 12.0) * (lat > -2)
    col += glow2[..., None] * hexc('#7b2cff') * 0.18
    below = lat < 0
    col = np.where(below[..., None], hexc('#020308'), col)
    r = np.random.default_rng(seed)
    st = np.zeros((H, W), np.float32)
    for x, y, m in zip(r.uniform(0, W, 2500), r.uniform(0, H * 0.42, 2500), r.random(2500) ** 5):
        cv2.circle(st, (int(x * 4), int(y * 4)), max(1, int((0.5 + 1.5 * m) * 4)), 0.3 + 0.7 * m, -1, cv2.LINE_AA, 2)
    col += (st * np.clip(lat / 20, 0, 1))[..., None] * 0.8
    # faint horizontal scan lines in the glow
    col *= (0.96 + 0.04 * np.sin(yy * 1.2))[..., None]
    cv2.imwrite(os.path.join(OUT, name + '_a.jpg'), cv2.cvtColor((np.clip(col, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2BGR), [cv2.IMWRITE_JPEG_QUALITY, 93])
    print(' ', name, W)


def city(name, N=1024, seed=0):
    """Tower facade: black glass with a grid of windows, some lit cyan / white / magenta, lit bands."""
    r = np.random.default_rng(seed)
    cols, rows = 16, 32
    cid, u, v, edge = tile_grid(N, cols, rows, 0, seed)
    lit = per_cell(cid, seed + 1, 0, 1)
    pal = np.array([hexc('#39e6ff'), hexc('#e8fbff'), hexc('#ff3fd8'), hexc('#2a7dff')])
    pick = per_cell(cid, seed + 2, 0, 3.999).astype(int)
    win = (np.minimum(u, 1 - u) > 0.18) & (np.minimum(v, 1 - v) > 0.22)
    on = (lit > 0.8) & win
    em = np.where(on[..., None], pal[pick] * per_cell(cid, seed + 3, 0.4, 1.0)[..., None], 0)
    yy = np.mgrid[0:N, 0:N][0] / N
    band_ = (np.abs(((yy * 4) % 1) - 0.02) < 0.012)
    em = np.where(band_[..., None], hexc('#39e6ff'), em)
    col = hexc('#05070c') + em * 0.7 + win[..., None] * 0.02
    save_set(name, np.clip(col, 0, 1), None, metal=0.6, smooth=0.9, emission=np.clip(em, 0, 1))


if __name__ == '__main__':
    neon_panel('tr_floor', k=4, seed=801, major='#8ff6ff', sub='#39e6ff')
    neon_panel('tr_ramp', k=2, width=2.2, soft=10, seed=802, base='#090e1a', major='#e8fbff')
    circuit('tr_deck', seed=803, density=26)
    neon_band('tr_wall', seed=804, bands=((0.5, 0.02), (0.56, 0.006)), vlines=4)
    neon_band('tr_under', seed=805, base='#030407', line='#1a6f8a', bands=((0.05, 0.01),), vlines=8)
    neon_panel('tr_team1', k=4, seed=806, base='#140a04', line='#ff8a1f', major='#ffd08a')
    neon_panel('tr_team2', k=4, seed=807, base='#040a16', line='#2f8cff', major='#9fd0ff')
    neon_band('tr_beam', N=256, seed=808, bands=((0.5, 0.06),), line='#e8fbff')
    neon_panel('tr_rail', N=256, k=1, width=0.1, soft=0.1, seed=809, base='#cfefff', line='#000000', smooth=0.9)
    neon_panel('tr_ground', k=8, width=1.2, soft=5, seed=810, base='#020309', line='#1fa8d6', smooth=0.7, major='#39e6ff')
    sky('tr_sky', seed=811)
    city('tr_city', seed=812)
    contact(['tr_floor', 'tr_ramp', 'tr_deck', 'tr_wall', 'tr_under', 'tr_team1', 'tr_team2', 'tr_beam', 'tr_ground', 'tr_city'], '/tmp/tr_contact.jpg', 200)
