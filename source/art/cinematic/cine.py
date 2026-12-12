"""Cinematic loading-picture shots (1.9.22): the game's own board (deck, trucks, wheels) mid-trick in each map, paint
trails and splashes made from the game's splat sprites, speed streaks, bloom, depth of field and a lens grade.
python3 cine.py [keys...]  -> /home/claude/preview/shots/load_<key>_0.png (1920 x 820)"""
import json, subprocess, sys, math, random

ORANGE, BLUE = '#ff8a1f', '#2f8cff'
PRE = '/home/claude/preview'


def splash(pos, color, size=3.0, seed=0, burst=True, drops=8, streak_dir=None):
    """Sprites around a point: a big splat, droplets, spray dots (the game's VFX textures)."""
    r = random.Random(seed)
    out = []
    if burst:
        out.append({'file': 'cine/g_HUD_Splat.png', 'color': color, 'size': size, 'pos': pos, 'rot': r.uniform(0, 360), 'glow': 0.35, 'opacity': 0.96})
        out.append({'file': 'cine/g_SplatImpactx4_256.png', 'frame': [2, 2, r.randrange(4)], 'color': color, 'size': size * 0.8,
                    'pos': [pos[0] + r.uniform(-0.4, 0.4), pos[1] + r.uniform(-0.3, 0.3), pos[2] + r.uniform(-0.4, 0.4)], 'rot': r.uniform(0, 360), 'glow': 0.3})
    for k in range(drops):
        a = r.uniform(0, 2 * math.pi); d = size * r.uniform(0.5, 1.3)
        p = [pos[0] + math.cos(a) * d * 0.8, pos[1] + math.sin(a) * d * 0.6 + r.uniform(-0.2, 0.4), pos[2] + r.uniform(-d, d) * 0.5]
        out.append({'file': 'cine/g_VFX_paintBlobs512.png', 'frame': [4, 1, r.randrange(4)], 'color': color, 'size': size * r.uniform(0.35, 0.6),
                    'pos': p, 'rot': math.degrees(a) - 90, 'glow': 0.3})
    out.append({'file': 'cine/g_Splatter_256.png', 'frame': [2, 2, r.randrange(4)], 'color': color, 'size': size * 1.4, 'pos': pos, 'rot': r.uniform(0, 360), 'glow': 0.25})
    return out


def streaks(pos, n, spread, rot, color='#ffffff', size=0.5, stretch=14, seed=0, opacity=0.55):
    r = random.Random(seed)
    return [{'file': 'cine/g_VFX_TrailLines.png', 'color': color, 'size': size * r.uniform(0.6, 1.2), 'stretch': stretch * r.uniform(0.6, 1.3),
             'pos': [pos[0] + r.uniform(-spread, spread), pos[1] + r.uniform(-spread, spread) * 0.6, pos[2] + r.uniform(-spread, spread)],
             'rot': rot + r.uniform(-3, 3), 'add': True, 'opacity': opacity} for _ in range(n)]


def shoot(key, name, cam, look, opts, fov=62, roll=0, W=1920, H=820, fx=None):
    view = {'pos': cam, 'look': look, 'fov': fov, 'roll': roll}
    if fx: view['fx'] = fx
    o = dict(opts); o.setdefault('skipNames', 'DSR/(spawns|landing)')
    cmd = ['node', 'shoot2.js', 'shots/load_%s' % key, 'maps/%s/,maps/%s/env/' % (key, key), json.dumps([view]), str(W), str(H), json.dumps(o)]
    p = subprocess.run(cmd, cwd=PRE, capture_output=True, text=True, timeout=1500)
    out = (p.stdout + p.stderr).strip().splitlines()
    print(key, out[-1:] if 'wrote' in ''.join(out[-1:]) else out[:6], flush=True)


def prep(key, name):
    subprocess.run(['dotnet', '/home/claude/tools/mapprev/out/mapprev.dll', name, 'maps/' + key], cwd=PRE, capture_output=True)
    subprocess.run(['python3', 'compose.py', 'maps/' + key], cwd=PRE, capture_output=True)


SHOTS = {}


def frame(cam, look, roll=0.0):
    """Camera basis (forward, right, up) in map coordinates (x right, y up, z forward as in the maps)."""
    f = [look[i] - cam[i] for i in range(3)]; L = math.sqrt(sum(v * v for v in f)); f = [v / L for v in f]
    r = [f[2], 0.0, -f[0]]; Lr = math.sqrt(r[0] ** 2 + r[2] ** 2); r = [r[0] / Lr, 0.0, r[2] / Lr]
    u = [r[1] * f[2] - r[2] * f[1], r[2] * f[0] - r[0] * f[2], r[0] * f[1] - r[1] * f[0]]
    if u[1] < 0: u = [-v for v in u]
    return f, r, u


def at(cam, look, d, x=0.0, y=0.0):
    """A point d metres in front of the camera, offset x right / y up (metres)."""
    f, r, u = frame(cam, look)
    return [cam[i] + f[i] * d + r[i] * x + u[i] * y for i in range(3)]


def lagoon():
    # low on the mosaic by the long quarter-pipe: an orange board blasts out over the coping with a splash of paint
    # behind it, a blue one carves the floor leaving its trail; palms, umbrellas and tiki torches beyond
    cam, look = [-3.0, 1.1, 24.0], [-7.4, 3.6, 31.6]
    hero = at(cam, look, 2.2, 0.3, 0.2)
    o = {'sunDir': [-0.45, 0.7, 0.55], 'sun': 2.1, 'exposure': 0.95,
         'skateboards': [
             {'deck': 'cine/board_deck_03.jpg', 'pos': hero, 'showTo': cam, 'bottom': True, 'spin': 118, 'tilt': 28, 'scale': 2.5},
             {'deck': 'cine/board_deck_12.jpg', 'pos': at(cam, look, 7.5, -4.2, -2.4), 'rot': [0, 70, -16], 'scale': 1.4, 'ghost': {'dir': [0.95, 0, -0.3], 'n': 5, 'step': 0.35}}],
         'trails': [{'pts': [[-27, 0, 20], [-22, 0, 24], [-16, 0, 26.6], [-11.5, 0, 27.3]], 'width': 0.95, 'color': BLUE},
                    {'pts': [[4, 0, 14], [0, 0, 21], [-3.5, 0, 27], [-5, 0.8, 29.4], [-5.8, 2.4, 30.8]], 'width': 0.95, 'color': ORANGE}],
         'sprites': splash(at(cam, look, 4.4, 1.3, 0.5), ORANGE, 3.0, seed=1) + streaks(at(cam, look, 3.2, -0.8, -0.5), 6, 0.7, 32, '#ffffff', seed=3, opacity=0.16) + streaks(at(cam, look, 8, -4, -2.2), 8, 0.8, 12, '#bfe0ff', seed=2, opacity=0.35),
         }
    shoot('lagoon', 'Coral Lagoon', cam, look, o, fov=70, roll=-10,
          fx={'bloom': 0.5, 'bloomThreshold': 0.92, 'dof': {'focus': 2.5, 'aperture': 0.0004, 'maxblur': 0.006},
              'lens': {'radial': 0.05, 'vignette': 0.45, 'sat': 1.12, 'contrast': 1.1, 'warm': 0.04, 'center': [0.52, 0.5]}})


SHOTS['lagoon'] = ('Coral Lagoon', lagoon)

LENS = {'radial': 0.045, 'vignette': 0.45, 'sat': 1.12, 'contrast': 1.12, 'warm': 0.03}


def hero_shot(key, name, cam, look, deck, color, extra=None, d=2.2, hx=0.3, hy=0.2, spin=118, tilt=28, scale=2.6, splash_at=(4.4, 1.3, 0.5),
              splash_size=3.0, roll=-10, fov=70, light=None, bloom=0.5, thr=0.92, warm=0.03, second=None, trails=None, center=(0.52, 0.5), streak_color='#ffffff', seed=0, splash_glow=None, fill=0.0):
    hero = at(cam, look, d, hx, hy)
    o = dict(light or {})
    o['skateboards'] = [{'deck': deck, 'pos': hero, 'showTo': cam, 'bottom': True, 'spin': spin, 'tilt': tilt, 'scale': scale, 'fill': fill}] + (second or [])
    o['trails'] = trails or []
    sp = splash(at(cam, look, *splash_at), color, splash_size, seed=seed + 1)
    if splash_glow is not None:
        for q in sp: q['glow'] = splash_glow
    o['sprites'] = sp + streaks(at(cam, look, 3.2, -0.9, -0.6), 4, 0.6, 32, streak_color, seed=seed + 3, opacity=0.11) + (extra or [])
    lens = dict(LENS); lens['warm'] = warm; lens['center'] = list(center)
    shoot(key, name, cam, look, o, fov=fov, roll=roll,
          fx={'bloom': bloom, 'bloomThreshold': thr, 'dof': {'focus': d, 'aperture': 0.0003, 'maxblur': 0.005}, 'lens': lens})


def sandcastle():
    cam, look = [-7.0, -0.9, -16.2], [-1.0, 4.6, -3.0]
    hero_shot('sandcastle', 'Sandcastle', cam, look, 'cine/board_deck_15.jpg', BLUE, roll=9, spin=60, seed=10,
              light={'sunDir': [-0.4, 0.75, 0.4], 'sun': 2.1, 'exposure': 0.95},
              second=[{'deck': 'cine/board_deck_05.jpg', 'pos': [-9.4, 1.55, -5.6], 'rot': [0, 120, -18], 'scale': 1.5}],
              trails=[{'pts': [[-13, 1.4, 2], [-11, 1.4, -2.5], [-9.4, 1.4, -5.6]], 'width': 0.9, 'color': ORANGE},
                      {'pts': [[-4, -1.75, -17.5], [-8, -1.75, -15.5], [-11.5, -1.75, -12.5]], 'width': 0.9, 'color': BLUE}])


def courtyard():
    cam, look = [-2.0, -1.6, -21.0], [-7.0, 3.2, -11.0]
    hero_shot('courtyard', 'Pool Courtyard', cam, look, 'cine/board_deck_07.jpg', ORANGE, roll=-11, spin=100, seed=20,
              light={'sunDir': [-0.35, 0.75, 0.5], 'sun': 1.9, 'exposure': 0.92},
              second=[{'deck': 'cine/board_deck_00.jpg', 'pos': [3.5, -2.3, -14.0], 'rot': [0, 20, 8], 'scale': 1.5}],
              trails=[{'pts': [[2.5, -2.4, -24], [3.0, -2.4, -19], [3.5, -2.4, -14]], 'width': 0.9, 'color': BLUE},
                      {'pts': [[-1, -2.4, -14], [-4.5, -2.0, -11.5], [-6.8, -0.2, -10.6], [-7.8, 1.2, -10.2]], 'width': 0.9, 'color': ORANGE}])


def orrery():
    F = 17.03
    cam, look = [-11.0, F + 0.7, -6.5], [0.0, F + 6.5, 1.5]
    hero_shot('orrery', 'Orrery', cam, look, 'cine/board_deck_15.jpg', BLUE, roll=8, spin=70, seed=30,
              light={'sky': '#0b1430', 'skyTop': '#2a3d7a', 'skyBottom': '#3a4a70', 'ground': '#6a5a40', 'ambient': 1.6, 'sunDir': [-0.3, 0.85, 0.4],
                     'sun': 2.4, 'exposure': 1.4, 'envIntensity': 1.4}, bloom=0.8, thr=0.85, warm=0.06,
              second=[{'deck': 'cine/board_deck_09.jpg', 'pos': [6.0, F - 1.4, 7.5], 'rot': [0, 220, 30], 'scale': 1.5}],
              trails=[{'pts': [[11, F - 0.3, -2], [9, F - 1.6, 4], [6, F - 1.6, 7.5]], 'width': 0.9, 'color': ORANGE}])


def gearworks():
    F, OX, OZ = 5.0, -4.1, -12.4
    cam, look = [OX - 14.0, F + 0.8, OZ - 6.0], [OX + 6.0, F + 2.4, OZ + 2.0]
    hero_shot('gearworks', 'Gearworks', cam, look, 'cine/board_deck_20.jpg', ORANGE, roll=-9, spin=75, seed=40,
              light={'noShadow': 'Roof|OuterCasing|Planets|Point', 'sky': '#1b2340', 'skyTop': '#2a3560', 'skyBottom': '#3a4160', 'ground': '#6a5a40',
                     'ambient': 1.4, 'sunDir': [-0.35, 0.8, 0.3], 'sun': 2.4, 'exposure': 1.15}, bloom=0.6, thr=0.88, warm=0.05,
              second=[{'deck': 'cine/board_deck_03.jpg', 'pos': [OX + 1.0, F - 2.25, OZ + 6.5], 'rot': [0, 300, -10], 'scale': 1.5}],
              trails=[{'pts': [[OX - 4, F - 2.4, OZ + 8], [OX - 1, F - 2.4, OZ + 7.5], [OX + 1, F - 2.4, OZ + 6.5]], 'width': 0.9, 'color': BLUE}])


def bedroom():
    cam, look = [-22.0, 0.9, -18.0], [-4.0, 7.0, 20.0]
    hero_shot('bedroom', "Painter's Bedroom", cam, look, 'cine/board_deck_05.jpg', ORANGE, roll=-8, spin=95, seed=50,
              light={'sky': '#cfe3f5', 'skyTop': '#9cc4ea', 'skyBottom': '#e8eef2', 'ground': '#d8d0c4', 'ambient': 1.3, 'sunDir': [0.25, 0.75, 0.6],
                     'sun': 1.7, 'exposure': 0.82, 'noShadow': 'ceiling'},
              second=[{'deck': 'cine/board_deck_09.jpg', 'pos': [-12.0, 0.12, -6.0], 'rot': [0, 40, -12], 'scale': 1.5}],
              trails=[{'pts': [[-24, 0, -14], [-18, 0, -10], [-12, 0, -6]], 'width': 0.9, 'color': BLUE}])


def moon():
    cam, look = [-2.0, 0.6, -16.0], [16.0, 20.0, 60.0]
    hero_shot('moon', 'Lunar Bowls', cam, look, 'cine/board_deck_00.jpg', BLUE, roll=7, spin=40, seed=60, fill=0.3,
              light={'sky': '#000000', 'skyTop': '#05060a', 'skyBottom': '#0a0b10', 'ground': '#3a3a3c', 'ambient': 0.45, 'sunDir': [-0.55, 0.45, -0.35],
                     'sun': 3.0, 'exposure': 1.1, 'envIntensity': 0.4}, bloom=0.7, thr=0.85, warm=-0.02, splash_at=(4.6, 1.4, 0.2),
              second=[{'deck': 'cine/board_deck_07.jpg', 'pos': [3.0, 0.12, -6.0], 'rot': [0, 30, 10], 'scale': 1.5}],
              trails=[{'pts': [[-6, 0, -12], [-1, 0, -9], [3, 0, -6]], 'width': 0.9, 'color': ORANGE}])


def strip():
    cam, look = [-44.0, 4.2, -3.0], [-20.0, 5.5, 2.5]
    hero_shot('strip', 'The Strip', cam, look, 'cine/board_deck_15.jpg', '#2fd0ff', roll=-9, spin=60, seed=70, fill=0.35,
              light={'sky': '#02040a', 'skyTop': '#04081a', 'skyBottom': '#0b2a44', 'ground': '#0a0f18', 'ambient': 1.4, 'sunDir': [-0.3, 0.7, 0.4],
                     'sun': 1.4, 'sunColor': '#8cc0ff', 'exposure': 1.15, 'envIntensity': 1.4}, bloom=0.9, thr=0.8, warm=-0.04, streak_color='#8ff6ff', splash_glow=0.02, splash_at=(4.8, 1.5, 0.6),
              second=[{'deck': 'cine/board_deck_20.jpg', 'pos': [-30.0, 3.6, 4.0], 'rot': [0, 95, -12], 'scale': 1.5}])


def prism():
    cam, look = [-14.0, 1.0, -20.0], [-2.0, 14.0, 0.0]
    hero_shot('prism', 'Prism', cam, look, 'cine/board_deck_07.jpg', ORANGE, roll=10, spin=50, seed=80, fill=0.45,
              light={'sky': '#05040c', 'skyTop': '#0a0820', 'skyBottom': '#1a1030', 'ground': '#20202a', 'ambient': 1.3, 'sunDir': [-0.55, 0.45, -0.7],
                     'sun': 1.8, 'exposure': 1.0, 'envIntensity': 1.0}, bloom=0.8, thr=0.9, warm=0.0,
              second=[{'deck': 'cine/board_deck_12.jpg', 'pos': [-6.0, 0.12, -14.0], 'rot': [0, 60, -12], 'scale': 1.5}],
              trails=[{'pts': [[-14, 0, -8], [-10, 0, -11], [-6, 0, -14]], 'width': 0.9, 'color': BLUE}])


def trinity():
    cam, look = [5.0, 0.8, -3.0], [-19.0, 6.0, -12.0]
    confetti = []
    import random as _r
    rr = _r.Random(5)
    for k in range(40):
        p = at(cam, look, rr.uniform(3, 18), rr.uniform(-9, 9), rr.uniform(-1, 7))
        confetti.append({'file': 'cine/g_VFX_paintBlobs512.png', 'frame': [4, 1, rr.randrange(4)], 'color': rr.choice(['#ff2fa8', '#b6ff2f', '#ffe03a', '#2fffd8', '#ffffff']),
                         'size': rr.uniform(0.25, 0.6), 'pos': p, 'rot': rr.uniform(0, 360), 'glow': 0.3})
    hero_shot('trinity', 'Trinity', cam, look, 'cine/board_deck_03.jpg', ORANGE, roll=-9, spin=55, seed=90, extra=confetti,
              light={'sunDir': [-0.35, 0.75, 0.45], 'sun': 2.0, 'exposure': 0.95}, bloom=0.6, thr=0.9,
              second=[{'deck': 'cine/board_deck_15.jpg', 'pos': [-6.0, 0.12, -1.0], 'rot': [0, 250, 12], 'scale': 1.5}],
              trails=[{'pts': [[4, 0, 6], [0, 0, 3], [-6, 0, -1]], 'width': 0.9, 'color': BLUE}])


for _k, _n, _f in [('sandcastle', 'Sandcastle', sandcastle), ('courtyard', 'Pool Courtyard', courtyard), ('orrery', 'Orrery', orrery),
                   ('gearworks', 'Gearworks', gearworks), ('bedroom', "Painter's Bedroom", bedroom), ('moon', 'Lunar Bowls', moon),
                   ('strip', 'The Strip', strip), ('prism', 'Prism', prism), ('trinity', 'Trinity', trinity)]:
    SHOTS[_k] = (_n, _f)


if __name__ == '__main__':
    keys = sys.argv[1:] or list(SHOTS)
    for k in keys:
        name, fn = SHOTS[k]
        prep(k, name)
        fn()
