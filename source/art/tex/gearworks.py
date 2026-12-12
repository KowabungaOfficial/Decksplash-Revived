"""Gearworks (1.9.22): inside a clock - riveted tread plate, blued steel, riveted brass, a white enamel dial with Roman
numerals, cast-iron gear fretwork, copper and cobalt-enamel team decks."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from texlib import *
from orrery import draw_line


def rivet_field(N, nx, ny, r, margin, seed=0):
    """Rivet heads along the edges of an nx * ny panel grid: returns dome height (0..1)."""
    h = np.zeros((N, N), np.float32)
    cw, chh = N / nx, N / ny
    for i in range(nx):
        for j in range(ny):
            x0, y0 = i * cw, j * chh
            k = max(2, int(cw / (r * 7)))
            for t in range(k + 1):
                for (x, y) in [(x0 + margin + (cw - 2 * margin) * t / k, y0 + margin), (x0 + margin + (cw - 2 * margin) * t / k, y0 + chh - margin),
                               (x0 + margin, y0 + margin + (chh - 2 * margin) * t / k), (x0 + cw - margin, y0 + margin + (chh - 2 * margin) * t / k)]:
                    cv2.circle(h, (int(x * 16) % (N * 16), int(y * 16) % (N * 16)), int(r * 16), 1.0, -1, cv2.LINE_AA, 4)
    d = cv2.distanceTransform((h > 0.5).astype(np.uint8), cv2.DIST_L2, 3)
    return np.sqrt(np.clip(d / r, 0, 1))


def tread_plate(name, N=1024, c='#7d8590', seed=0, panels=2):
    """Diamond tread plate in riveted panels: raised lentils in alternating directions, worn shiny on top."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    k = 16
    u = (xx * k) % 1; v = (yy * k) % 1
    cell = (np.floor(xx * k) + np.floor(yy * k)) % 2
    def lentil(a, b):
        return np.clip(1 - ((a - 0.5) / 0.38) ** 2 - ((b - 0.5) / 0.09) ** 2, 0, 1)
    rot = np.where(cell > 0, lentil((u + v) / 2 + 0.0, (u - v) / 2 + 0.5), lentil((u - v) / 2 + 0.5, (u + v) / 2))
    rot = np.sqrt(rot)
    cid, pu, pv, edge = tile_grid(N, panels, panels, 0, seed)
    seam = np.clip((edge - 2) / 2, 0, 1)
    riv = rivet_field(N, panels, panels, 5, 14, seed)
    n = fractal(N, 2.2, 3, seed=seed)
    grime = np.clip((fractal(N, 2.4, 4, seed=seed + 1) - 0.45) * 2, 0, 1)
    base = hexc(c) * (0.75 + 0.3 * n)[..., None]
    col = base * (0.85 + 0.35 * rot)[..., None]
    col = shade(col, 1 - 0.35 * grime * (1 - rot))
    col = mix(col, hexc('#c9a24f'), riv * 0.95)
    col = shade(col, 0.4 + 0.6 * seam)
    h = 0.3 + 0.35 * rot + 0.5 * riv
    h = h * (0.5 + 0.5 * seam)
    save_set(name, painted(col, 0.08, seed), h, strength=5.0, metal=0.85, smooth=0.35 + 0.35 * rot - 0.2 * grime, ao=ao_from_height(h, 3, 1.5))


def riveted(name, N=1024, stops=None, nx=2, ny=3, seed=0, metal=1.0, smooth=0.6, rivet='#e2c06a', tint_rivet=True):
    cid, u, v, edge = tile_grid(N, nx, ny, 0, seed)
    n = fractal(N, 2.4, 2, seed=seed)
    br = fractal(N, 1.0, 50, seed=seed + 1, aniso=(1.0, 0.05))
    tone = per_cell(cid, seed + 2, 0.9, 1.08)
    stops = stops or [(0, '#9a7a2f'), (0.5, '#c9a04a'), (1, '#e8c879')]
    col = ramp(np.clip(n * 0.7 + br * 0.3, 0, 1), stops) * tone[..., None]
    seam = np.clip((edge - 2) / 2, 0, 1)
    riv = rivet_field(N, nx, ny, 6, 16, seed)
    patina = np.clip((fractal(N, 2.4, 3, seed=seed + 3) - 0.62) * 3, 0, 1) * np.clip(1.2 - seam, 0.3, 1)
    col = mix(col, hexc('#4f6a55'), patina * 0.0)
    if tint_rivet: col = mix(col, hexc(rivet), riv * 0.7)
    col = shade(col, 0.35 + 0.65 * seam)
    h = 0.4 + 0.5 * riv + 0.05 * bevel(edge - 2, 10)
    save_set(name, painted(col, 0.06, seed), h, strength=5.0, metal=metal, smooth=smooth * (0.85 + 0.15 * br), ao=ao_from_height(h, 3, 1.4))


def blued_steel(name, N=1024, seed=0):
    """Heat-blued steel: purple -> royal blue -> teal temper colours swirling, polished, with machined circular graining."""
    n = fractal(N, 2.6, 1, hi=8, seed=seed)
    yy, xx = np.mgrid[0:N, 0:N] / N
    swirl = 0
    for cx, cy in [(0.25, 0.25), (0.75, 0.25), (0.25, 0.75), (0.75, 0.75)]:
        dx = (xx - cx + 0.5) % 1 - 0.5; dy = (yy - cy + 0.5) % 1 - 0.5
        swirl = np.maximum(swirl, np.abs(np.sin(np.sqrt(dx * dx + dy * dy) * 900)) * (np.sqrt(dx * dx + dy * dy) < 0.25))
    col = ramp(n, [(0, '#2a1f5c'), (0.35, '#23338a'), (0.6, '#1d4fa8'), (0.85, '#2a7aa6'), (1, '#4a8f9a')])
    col = col * (0.9 + 0.12 * swirl)[..., None]
    save_set(name, painted(col, 0.05, seed), 0.5 + 0.02 * swirl, strength=1.0, metal=0.9, smooth=0.82 + 0.06 * swirl)


def dial(name, N=2048, seed=0):
    """Clock dial centred on the tile corner: white enamel, Roman numerals, minute track, blued centre boss ring."""
    img = np.zeros((N, N, 3), np.float32) + hexc('#f4efe3')
    img *= (0.95 + 0.07 * fractal(N, 2.2, 3, seed=seed))[..., None]
    c = N // 2; R = N * 0.47
    ink = (0.1, 0.1, 0.12)
    mask = np.zeros((N, N), np.float32)
    cv2.circle(mask, (c, c), int(R), 1.0, max(2, N // 300), cv2.LINE_AA)
    cv2.circle(mask, (c, c), int(R * 0.88), 1.0, max(2, N // 400), cv2.LINE_AA)
    for k in range(60):
        a = k * np.pi / 30
        r0 = R * (0.88 if k % 5 == 0 else 0.92)
        p0 = (int(c + np.sin(a) * r0), int(c - np.cos(a) * r0)); p1 = (int(c + np.sin(a) * R), int(c - np.cos(a) * R))
        cv2.line(mask, p0, p1, 1.0, max(2, N // (180 if k % 5 == 0 else 500)), cv2.LINE_AA)
    nums = ['XII', 'I', 'II', 'III', 'IIII', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']
    for k, s in enumerate(nums):
        a = k * np.pi / 6
        tmp = np.zeros((N, N), np.uint8)
        sc = N / 330
        (tw, th), _ = cv2.getTextSize(s, cv2.FONT_HERSHEY_TRIPLEX, sc, max(2, int(sc * 1.6)))
        pc = (c, int(c - R * 0.72))
        cv2.putText(tmp, s, (pc[0] - tw // 2, pc[1] + th // 2), cv2.FONT_HERSHEY_TRIPLEX, sc, 255, max(2, int(sc * 1.6)), cv2.LINE_AA)
        M = cv2.getRotationMatrix2D((c, c), -k * 30, 1.0)
        mask = np.maximum(mask, cv2.warpAffine(tmp, M, (N, N)).astype(np.float32) / 255.0)
    cv2.circle(mask, (c, c), int(R * 0.12), 1.0, max(2, N // 250), cv2.LINE_AA)
    img = mix(img, np.array(ink), np.clip(mask, 0, 1))
    blue = np.zeros((N, N), np.float32); cv2.circle(blue, (c, c), int(R * 0.06), 1.0, -1, cv2.LINE_AA)
    img = mix(img, hexc('#23338a'), blue)
    # outside the dial: brass
    yy, xx = np.mgrid[0:N, 0:N]
    out = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) > R * 1.02
    img = np.where(out[..., None], hexc('#b8913f') * (0.85 + 0.2 * fractal(N, 1.0, 60, seed=seed + 1, aniso=(1, 0.05)))[..., None], img)
    img = np.roll(np.roll(img, c, 0), c, 1); mask = np.roll(np.roll(mask, c, 0), c, 1); out = np.roll(np.roll(out, c, 0), c, 1)
    h = 0.5 - 0.05 * mask
    save_set(name, img, h, strength=2.0, metal=out.astype(float) * 0.95, smooth=np.where(out, 0.6, 0.9))


def gear_fret(name, N=1024, seed=0, c='#2c2a2b'):
    """Cast-iron floor grating: a lattice of gear-toothed openings over a dark void, raised iron webs."""
    yy, xx = np.mgrid[0:N, 0:N] / N
    k = 4
    u = (xx * k) % 1 - 0.5; v = (yy * k) % 1 - 0.5
    rr = np.sqrt(u * u + v * v); ang = np.arctan2(v, u)
    teeth = 0.36 + 0.035 * np.sign(np.sin(ang * 12))
    hole = (rr < teeth) & (rr > 0.14)
    spokes = np.abs(np.sin(ang * 3)) < 0.18
    hole &= ~spokes
    corner = np.sqrt((np.abs(u) - 0.5) ** 2 + (np.abs(v) - 0.5) ** 2) < 0.11
    hole |= corner
    iron = ~hole
    d = cv2.distanceTransform(iron.astype(np.uint8), cv2.DIST_L2, 3)
    n = fractal(N, 2.2, 3, seed=seed)
    col = hexc(c) * (0.8 + 0.4 * n)[..., None] * (0.7 + 0.5 * np.clip(d / 6, 0, 1))[..., None]
    wear = np.clip(d / 4, 0, 1) * np.clip((fractal(N, 2, 6, seed=seed + 1) - 0.5) * 3, 0, 1)
    col = mix(col, hexc('#9aa0a6'), wear * 0.5)
    col = np.where(hole[..., None], hexc('#120d08') + hexc('#4a2c10') * fractal(N, 2.0, 4, seed=seed + 2)[..., None] * 0.5, col)
    h = np.where(hole, 0.0, 0.6 + 0.4 * np.clip(d / 6, 0, 1))
    em = np.where(hole[..., None], hexc('#ff9a3c') * 0.18 * fractal(N, 2.0, 3, seed=seed + 3)[..., None], 0)
    save_set(name, col, h, strength=8.0, metal=iron.astype(float) * 0.8, smooth=0.3 + 0.3 * wear, emission=em, ao=ao_from_height(h, 4, 2.5))


if __name__ == '__main__':
    tread_plate('gw_tread', c='#7e8794', seed=501)
    blued_steel('gw_blued', seed=502)
    riveted('gw_brass', seed=503)
    riveted('gw_copper', stops=[(0, '#8a3d1c'), (0.5, '#c7652f'), (1, '#f0995a')], nx=2, ny=2, seed=504, rivet='#f3c27a')
    riveted('gw_cobalt', stops=[(0, '#0e2a6e'), (0.5, '#1c48a8'), (1, '#3c78d8')], nx=2, ny=2, seed=505, metal=0.2, smooth=0.85, rivet='#d9dde3')
    dial('gw_dial', seed=506)
    gear_fret('gw_fret', seed=507)
    brushed_metal('gw_steel', N=512, c='#c4c8cd', seed=508, smooth=0.8)
    brushed_metal('gw_iron', N=512, c='#3a3b3e', seed=509, smooth=0.45, wear=0.3)
    riveted('gw_gear', N=512, stops=[(0, '#8f6c25'), (0.5, '#b98d3a'), (1, '#dcb769')], nx=1, ny=1, seed=510, smooth=0.55)
    riveted('gw_pipe', N=512, stops=[(0, '#7a3518'), (0.5, '#b4582a'), (1, '#e08a50')], nx=1, ny=1, seed=511, smooth=0.65, tint_rivet=False)
    contact(['gw_tread', 'gw_blued', 'gw_brass', 'gw_copper', 'gw_cobalt', 'gw_dial', 'gw_fret', 'gw_steel', 'gw_iron', 'gw_gear', 'gw_pipe'], '/tmp/gw_contact.jpg', 200)
