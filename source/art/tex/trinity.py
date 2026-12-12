"""Trinity (1.9.22): a paint-sport game show - a glossy stage floor with a splat-burst centre graphic, LED deck tiles
and ribbons, vinyl ramps, team billboards, a packed crowd for the grandstands, a scoreboard screen, speaker grilles."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *
from bedroom import splat_layer
from strip import glow_grid

NEUTRAL = ['#ff2fa8', '#b6ff2f', '#8a3dff', '#ffe03a', '#2fffd8']


def show_floor(name, N=2048, seed=0):
    """Centred on the tile corner (the arena centre): deep plum gloss, a starburst of stripes, concentric rings,
    neutral-colour paint bursts and confetti."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    dx = (xx + 0.5) % 1 - 0.5; dy = (yy + 0.5) % 1 - 0.5
    rr = np.sqrt(dx * dx + dy * dy) * 2; ang = np.arctan2(dy, dx)
    n = fractal(N, 2.4, 2, seed=seed)
    col = ramp(np.clip(rr * 0.8 + n * 0.3, 0, 1), [(0, '#3a1460'), (0.5, '#25104a'), (1, '#160a2e')])
    rays = (np.cos(ang * 24) > 0.55) & (rr > 0.2) & (rr < 0.96)
    col = np.where(rays[..., None], col * 1.35, col)
    em = np.zeros((N, N, 3))
    for rad, w, c in [(0.19, 0.006, '#ff2fa8'), (0.37, 0.004, '#b6ff2f'), (0.385, 0.002, '#b6ff2f'), (0.76, 0.006, '#2fffd8'), (0.97, 0.008, '#ff2fa8')]:
        ring = np.clip(1 - np.abs(rr - rad) / w, 0, 1)
        em += hexc(c) * ring[..., None]
    pc, pa, pt = splat_layer(N, 22, 50, 120, seed + 1, NEUTRAL, drops=14, streak=0.5)
    m = pa * (rr > 0.42)[..., None][..., 0] * (rr < 0.92)
    col = col * (1 - m[..., None]) + pc * m[..., None]
    r = np.random.default_rng(seed + 2)
    conf = np.zeros((N, N, 3), np.float32)
    for k in range(1600):
        x, y = r.uniform(0, N, 2); a = r.uniform(0, 180); c = hexc(NEUTRAL[r.integers(len(NEUTRAL))])
        cv2.ellipse(conf, (int(x), int(y)), (5, 2), a, 0, 360, tuple(float(v) for v in c), -1, cv2.LINE_AA)
    cm = (conf.sum(-1) > 0).astype(float)
    col = col * (1 - cm[..., None]) + conf * cm[..., None]
    col = np.clip(col + em * 0.8, 0, 1)
    h = 0.5 + 0.1 * m + 0.05 * cm
    save_set(name, col, h, strength=2.0, smooth=0.86 - 0.2 * cm, emission=np.clip(em, 0, 1))


def vinyl(name, N=512, base='#f4f2f7', dots='#d9d4e3', stripe=None, seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N
    d = np.sqrt(((xx * 32) % 1 - 0.5) ** 2 + ((yy * 32) % 1 - 0.5) ** 2)
    dot = np.clip(1 - (d - 0.18) / 0.05, 0, 1)
    col = mix(hexc(base), hexc(dots), dot)
    if stripe:
        sb = (np.abs(((xx * 2) % 1) - 0.5) < 0.06)
        col = np.where(sb[..., None], hexc(stripe), col)
    col = col * (0.97 + 0.05 * fractal(N, 2.0, 3, seed=seed))[..., None]
    save_set(name, col, 0.5 + 0.2 * dot, strength=2.0, smooth=0.7)


def led_tiles(name, N=1024, seed=0, pal=('#ff2fa8', '#2fffd8', '#8a3dff', '#b6ff2f')):
    cid, u, v, edge = tile_grid(N, 8, 8, 0, seed)
    yy, xx = np.mgrid[0:N, 0:N] / N
    px = ((xx * 128) % 1 > 0.2) & ((yy * 128) % 1 > 0.2)
    wave = np.sin(xx * 2 * np.pi * 2 + np.sin(yy * 2 * np.pi) * 2) * 0.5 + 0.5
    pick = np.clip((wave * len(pal)).astype(int), 0, len(pal) - 1)
    c = np.array([hexc(p) for p in pal])[pick]
    lvl = per_cell(cid, seed + 1, 0.2, 1.0) * (0.5 + 0.5 * wave)
    em = c * (px * lvl)[..., None] * 0.9
    seam = np.clip((edge - 1.5) / 1.5, 0, 1)
    col = hexc('#0b0a12') * seam[..., None] + em * 0.6
    save_set(name, np.clip(col, 0, 1), None, metal=0.3, smooth=0.9, emission=np.clip(em, 0, 1))


def led_ribbon(name, N=512, seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N
    hue = (xx * 2 + yy * 0.3) % 1
    pal = [hexc('#ff2fa8'), hexc('#8a3dff'), hexc('#2fffd8'), hexc('#b6ff2f'), hexc('#ffe03a')]
    i = (hue * len(pal)).astype(int) % len(pal); j = (i + 1) % len(pal); t = (hue * len(pal)) % 1
    c = np.array(pal)[i] * (1 - t[..., None]) + np.array(pal)[j] * t[..., None]
    px = ((xx * 96) % 1 > 0.25) & ((yy * 24) % 1 > 0.25)
    band_ = (np.abs(yy - 0.5) < 0.32)
    em = c * (px & band_)[..., None]
    col = hexc('#0a0910') + em * 0.6
    save_set(name, np.clip(col, 0, 1), None, metal=0.4, smooth=0.85, emission=np.clip(em, 0, 1))


def team_panel(name, N=1024, c1='#ff8a1f', c2='#ffd36b', seed=0):
    """Glossy team-colour panel with a big paint-burst emblem and diagonal racing stripes."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    col = np.zeros((N, N, 3)) + hexc(c1)
    diag = (((xx + yy) * 6) % 1 < 0.12)
    col = np.where(diag[..., None], hexc(c2), col)
    pc, pa, pt = splat_layer(N, 3, 110, 170, seed, ['#ffffff'], drops=16, streak=0.4)
    col = col * (1 - pa[..., None]) + hexc('#fffaf0') * pa[..., None]
    pc2, pa2, pt2 = splat_layer(N, 3, 40, 70, seed + 5, [c1], drops=8, streak=0.4)
    col = col * (1 - (pa2 * pa)[..., None]) + hexc(c1) * (pa2 * pa)[..., None]
    col = col * (0.96 + 0.06 * fractal(N, 2.0, 3, seed=seed + 1))[..., None]
    save_set(name, col, 0.5 + 0.08 * pa, strength=2.0, smooth=0.8)


def billboard(name, N=1024, c='#ff8a1f', seed=0):
    """LED billboard: big chevrons racing across, a splat icon and a progress meter, pixel-grid emissive."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    chev = ((((xx * 4) - np.abs(yy - 0.5) * 2) % 1) < 0.35)
    meter = (np.abs(yy - 0.85) < 0.05) & (xx > 0.08) & (xx < 0.08 + 0.84 * 0.7)
    frame = (np.abs(yy - 0.85) < 0.06) & (xx > 0.07) & (xx < 0.93) & ~((np.abs(yy - 0.85) < 0.05) & (xx > 0.08) & (xx < 0.92))
    pc, pa, pt = splat_layer(N, 1, 120, 120, seed, ['#ffffff'], drops=12, streak=0.3)
    lit = np.clip(chev * 0.45 + meter + frame + pa * (yy < 0.72), 0, 1)
    px = ((xx * 160) % 1 > 0.22) & ((yy * 160) % 1 > 0.22)
    em = mix(hexc(c), hexc('#ffffff'), pa[..., None][..., 0] * (yy < 0.72) * 0.8) * (lit * px)[..., None]
    col = hexc('#08070c') + em * 0.6
    save_set(name, np.clip(col, 0, 1), None, metal=0.3, smooth=0.9, emission=np.clip(em, 0, 1))


def crowd(name, N=1024, rows=12, seed=0):
    """A packed crowd seen from the arena: rows of heads and shoulders in bright clothes, a few raised arms and foam
    hands, team-colour shirts mixed in; rows go along u, each row is 1/rows of v (seat backs between rows)."""
    r = np.random.default_rng(seed)
    S = 4
    img = np.zeros((N * S // 2, N * S // 2, 3), np.float32)
    M = N * S // 2
    img[:] = hexc('#24202e')
    shirts = ['#ff8a1f', '#2f8cff', '#ffffff', '#ff2fa8', '#b6ff2f', '#ffe03a', '#8a3dff', '#2fffd8', '#e23b3b', '#3a3a46', '#f2f2f2', '#ff8a1f', '#2f8cff', '#6b6b78']
    skins = ['#f1c7a8', '#d9a07a', '#b07a52', '#7a4e32', '#4f3221', '#ffd9c0']
    hair = ['#1b120c', '#4a2f1b', '#7a5530', '#d9b46a', '#222222', '#b3402a', '#e6e6e6']
    k = M / N
    rh = N / rows
    C = lambda c: tuple(float(v) for v in c)
    for row in range(rows):
        y0 = row * rh
        seat_y = y0 + rh * 0.9
        cv2.rectangle(img, (0, int(seat_y * k)), (M, int((y0 + rh) * k)), C(hexc('#3c3848')), -1)
        x = r.uniform(0, 12)
        while x < N + 30:
            w = r.uniform(26, 34)
            cx = x + w / 2
            sc = hexc(shirts[r.integers(len(shirts))]); sk = hexc(skins[r.integers(len(skins))]); hc = hexc(hair[r.integers(len(hair))])
            top = seat_y - w * 1.25
            for ox in (-N, 0, N):
                X = (cx + ox) * k
                cv2.ellipse(img, (int(X), int(seat_y * k)), (int(w * 0.6 * k), int(w * 0.62 * k)), 0, 180, 360, C(sc), -1, cv2.LINE_AA)
                hy = top + w * 0.32
                cv2.circle(img, (int(X), int(hy * k)), int(w * 0.3 * k), C(sk), -1, cv2.LINE_AA)
                cv2.ellipse(img, (int(X), int((hy - w * 0.06) * k)), (int(w * 0.31 * k), int(w * 0.26 * k)), 0, 180, 360, C(hc), -1, cv2.LINE_AA)
                if r.random() < 0.12:
                    side = 1 if r.random() < 0.5 else -1
                    ax = (cx + side * w * 0.45 + ox) * k
                    cv2.line(img, (int(ax), int((seat_y - w * 0.5) * k)), (int(ax + side * 4 * k), int((top - w * 0.3) * k)), C(sc), int(6 * k), cv2.LINE_AA)
                    fc = hexc(['#ff8a1f', '#2f8cff', '#b6ff2f', '#ff2fa8'][r.integers(4)]) if r.random() < 0.5 else sk
                    cv2.ellipse(img, (int(ax + side * 4 * k), int((top - w * 0.42) * k)), (int(5 * k), int(8 * k)), 0, 0, 360, C(fc), -1, cv2.LINE_AA)
            x += w * r.uniform(0.85, 1.0)
    img = cv2.resize(img, (N, N), interpolation=cv2.INTER_AREA)
    img = img * (0.92 + 0.12 * fractal(N, 2.0, 6, seed=seed + 1))[..., None]
    save_set(name, np.clip(img, 0, 1), None, smooth=0.15)


def scoreboard(name, N=1024, seed=0):
    """Scoreboard screen: orange vs blue turf meter, splat icons, a timer bar, pixel grid (emissive)."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    em = np.zeros((N, N, 3))
    bar = (np.abs(yy - 0.62) < 0.08) & (xx > 0.06) & (xx < 0.94)
    split = 0.06 + 0.88 * 0.52
    em += np.where((bar & (xx < split))[..., None], hexc('#ff8a1f'), 0) + np.where((bar & (xx >= split))[..., None], hexc('#2f8cff'), 0)
    tick = (np.abs(xx - split) < 0.006) & (np.abs(yy - 0.62) < 0.11)
    em = np.where(tick[..., None], hexc('#ffffff'), em)
    for cxp, c in ((0.22, '#ff8a1f'), (0.78, '#2f8cff')):
        d = np.sqrt((xx - cxp) ** 2 + ((yy - 0.27) * 1.0) ** 2)
        a = np.arctan2(yy - 0.27, xx - cxp)
        blob = d < 0.11 * (0.85 + 0.15 * np.sin(a * 7))
        em = np.where(blob[..., None], hexc(c), em)
    timer = (np.abs(yy - 0.86) < 0.02) & (np.abs(xx - 0.5) < 0.3)
    em = np.where(timer[..., None], hexc('#ffe03a'), em)
    px = ((xx * 200) % 1 > 0.22) & ((yy * 200) % 1 > 0.22)
    em = em * px[..., None]
    col = hexc('#06060a') + em * 0.6
    save_set(name, np.clip(col, 0, 1), None, metal=0.2, smooth=0.9, emission=np.clip(em, 0, 1))


def speaker(name, N=512, seed=0):
    yy, xx = np.mgrid[0:N, 0:N] / N
    holes = (np.sqrt(((xx * 40) % 1 - 0.5) ** 2 + ((yy * 40) % 1 - 0.5) ** 2) < 0.3)
    col = np.where(holes[..., None], hexc('#050507'), hexc('#26262c'))
    save_set(name, col, 0.5 - 0.3 * holes, strength=4.0, metal=0.5, smooth=0.4)


if __name__ == '__main__':
    show_floor('tn_floor', seed=1001)
    vinyl('tn_ramp', base='#f3f0f8', dots='#ddd6ea', stripe='#ff2fa8', seed=1002)
    led_tiles('tn_led', seed=1003)
    led_ribbon('tn_ribbon', seed=1004)
    vinyl('tn_pad', base='#2a1450', dots='#3a1f6a', seed=1005)
    team_panel('tn_team1', seed=1006)
    team_panel('tn_team2', c1='#2f8cff', c2='#9fd0ff', seed=1007)
    team_panel('tn_green', c1='#7dd42f', c2='#d8ff8a', seed=1008)
    billboard('tn_board1', seed=1009)
    billboard('tn_board2', c='#2f8cff', seed=1010)
    painted_metal('tn_rail', paint='#ffe03a', under='#6d6458', chips=0.15, seed=1011, smooth=0.75)
    crowd('tn_crowd', seed=1012)
    scoreboard('tn_screen', seed=1013)
    speaker('tn_speaker', seed=1014)
    brushed_metal('tn_truss', N=512, c='#2c2c33', seed=1015, smooth=0.55, wear=0.2)
    contact(['tn_floor', 'tn_ramp', 'tn_led', 'tn_ribbon', 'tn_pad', 'tn_team1', 'tn_team2', 'tn_green', 'tn_board1', 'tn_crowd', 'tn_screen', 'tn_speaker'], '/tmp/tn_contact.jpg', 200)
