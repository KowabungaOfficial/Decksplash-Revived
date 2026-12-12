# Pack The Strip (developer whitebox, level8) into res/map_strip.bin for the mod's finished version.
# Everything is scaled by SX along x so the whole strip fits the game's 128 m paint grid (the whitebox reached +-67.5 m).
# Render triangles get a material slot from their original material, facing and position:
#   glass -> glass; the curved end walls -> team1 / team2; vertical faces -> wall; downward faces -> under;
#   white floors -> floor (flat) or ramp (sloped); teal tops (catwalks, wall tops) -> deck.
# Layout of the file (little endian): "DSRM" int32 version
#   groups:   int n; { str slot; int tris; tris*3 * (pos3 nrm3 uv2) floats }
#   collide:  int tris; tris*3 * pos3
#   paint:    int tris; tris*3 * pos3
#   rails:    int n; { str style; int pts; pts * pos3 }
#   boosts:   int n; { pos3 fwd3 up3 }
#   spawns:   int n; { int team; pos3; yaw }
#   landing:  pos3 (the surface point; the objective floats 0.95 m above it)
#   kill:     int n; { min3 max3 }
import sys, json, pickle, struct
import numpy as np

SRC, OUT = sys.argv[1], sys.argv[2]
SX = 0.94
d = pickle.load(open(SRC + '/strip.pkl', 'rb'))
s = json.load(open(SRC + '/strip.json'))
S = np.array([SX, 1.0, 1.0])

def sp(p): return np.asarray(p, np.float64) * S
def sn(n):
    n = np.asarray(n, np.float64) / S
    return n / np.maximum(np.linalg.norm(n, axis=-1, keepdims=True), 1e-9)

# ---------------- render groups (deduplicated: some objects in the whitebox are drawn twice)
groups = {}
seen = set()
def key(tri): return tuple(sorted(tuple(np.round(v, 3)) for v in tri))
for mat, parts in d['render'].items():
    for P, N, UV, path in parts:
        P = sp(P); N = sn(N) if N is not None else None
        for i in range(len(P)):
            k = key(P[i])
            if k in seen: continue
            seen.add(k)
            fn = np.cross(P[i, 1] - P[i, 0], P[i, 2] - P[i, 0]); fn /= max(np.linalg.norm(fn), 1e-9)
            ny = fn[1]
            cx = P[i, :, 0].mean()
            if 'skyride support' in path or ('skyride' in path and '/Cube (1' in path): slot = 'beam'
            elif 'glass' in mat: slot = 'glass'
            elif 'curved end wall' in path and abs(ny) < 0.6: slot = 'team1' if cx < 0 else 'team2'
            elif ny < -0.6: slot = 'under'
            elif abs(ny) < 0.2: slot = 'wall'
            elif 'Prism' in mat: slot = 'deck'
            elif ny >= 0.95: slot = 'floor'
            else: slot = 'ramp'
            n = N[i] if N is not None else np.tile(fn, (3, 1))
            # flat-shade the walls and decks (the whitebox shares normals across hard edges in a few places)
            if slot in ('wall', 'under', 'deck', 'floor', 'beam'): n = np.tile(fn, (3, 1))
            groups.setdefault(slot, []).append((P[i], n, UV[i]))

# ---------------- collision (deduplicated)
col = []
cseen = set()
for P in d['collide']:
    for t in sp(P):
        k = key(t)
        if k in cseen: continue
        cseen.add(k); col.append(t)
col = np.array(col)

def ground(x, z, below=60.0):
    """highest collision surface under (x, below) and its normal"""
    best, bn = None, None
    for t in col:
        a, b, c = t
        if x < min(a[0], b[0], c[0]) - 1e-6 or x > max(a[0], b[0], c[0]) + 1e-6 or z < min(a[2], b[2], c[2]) - 1e-6 or z > max(a[2], b[2], c[2]) + 1e-6: continue
        den = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
        if abs(den) < 1e-9: continue
        l1 = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / den
        l2 = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / den
        if min(l1, l2, 1 - l1 - l2) < -1e-4: continue
        y = l1 * a[1] + l2 * b[1] + (1 - l1 - l2) * c[1]
        if y <= below and (best is None or y > best):
            n = np.cross(b - a, c - a); n /= max(np.linalg.norm(n), 1e-9)
            if n[1] < 0: n = -n
            best, bn = y, n
    return best, bn

# ---------------- paint mesh
paint = sp(d['paint'])

# ---------------- rails (linear splines as they are; Catmull-Rom ones sampled)
def catmull(pts, per=6):
    pts = [np.array(p) for p in pts]
    out = []
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out
rails = []
for spl in s['splines']:
    if not spl['trigger']: continue
    pts = spl['cps'] if spl['interp'] == 0 else catmull(spl['cps'])
    pts = [sp(p) for p in pts]
    style = 'coping' if ('catwalk' in spl['path'] or 'ubend' in spl['path']) else 'rail'
    rails.append((style, pts))

# ---------------- boosts: chevrons as placed; the four speed gates become chevrons on the floor across the gate
boosts = []
for b in s['boosts']:
    pos = sp(b['pos']); fwd = sn(b['fwd']); up = sn(b['up'])
    if 'speedboost' in b['path']:
        x = pos[0]
        z0, z1 = b['min'][2], b['max'][2]
        zs = [0.0] if z1 - z0 < 8 else [-7.0, 0.0, 7.0]
        for z in zs:
            y, n = ground(x, z, b['max'][1] + 1.0)
            if y is None: continue
            f = np.array([1.0, 0, 0]) * (1 if x < 0 else -1)          # pointing away from the team's own end
            f = f - n * np.dot(f, n); f /= np.linalg.norm(f)
            boosts.append((np.array([x, y + 0.02, z]), f, n))
        continue
    boosts.append((pos, fwd, up))

# ---------------- spawns (dropped onto the surface below them)
spawns = []
for p in s['spawns']:
    pos = sp(p['pos'])
    y, n = ground(pos[0], pos[2], pos[1] + 0.5)
    spawns.append((p['team'], np.array([pos[0], (y if y is not None else pos[1] - 0.5) + 0.5, pos[2]]), p['yaw']))

# ---------------- landing zone: on the centre block
ly, _ = ground(0.0, 0.0, 20)
landing = np.array([0.0, ly, 0.0])

# ---------------- out of bounds: the whitebox's kill volumes (the trapezoid under the middle as steps below its slope)
kill = []
kill.append((np.array([-20.0 * SX, -1.5, -11.6]), np.array([20.0 * SX, 3.4, 11.6])))
for side in (-1, 1):
    x = 20.0
    while x < 42.0:
        x2 = min(42.0, x + 2.0)
        top = -2.5 + (42.0 - x2) / 22.0 * 6.0 - 0.1          # the slope's height at the outer end of the step
        a, b = sorted([side * x * SX, side * x2 * SX])
        kill.append((np.array([a, -7.5, -11.6]), np.array([b, top, -0.0 + 11.6])))
        x = x2
kill.append((np.array([-66.0, -2.5, -14.0]), np.array([66.0, -1.5, 14.0])))   # the kill plane under the whole strip

# ---------------- write
buf = bytearray(b'DSRM') + struct.pack('<i', 1)
def wstr(t):
    b = t.encode('utf-8'); buf.extend(struct.pack('<i', len(b))); buf.extend(b)
def wf(*vals): buf.extend(struct.pack('<%df' % len(vals), *[float(v) for v in vals]))
def wi(v): buf.extend(struct.pack('<i', int(v)))
wi(len(groups))
for slot, tris in sorted(groups.items()):
    wstr(slot); wi(len(tris))
    for P, N, UV in tris:
        for k in range(3): wf(*P[k], *N[k], *UV[k])
wi(len(col))
for t in col:
    for v in t: wf(*v)
wi(len(paint))
for t in paint:
    for v in t: wf(*v)
wi(len(rails))
for style, pts in rails:
    wstr(style); wi(len(pts))
    for p in pts: wf(*p)
wi(len(boosts))
for p, f, u in boosts: wf(*p, *f, *u)
wi(len(spawns))
for team, p, yaw in spawns: wi(team); wf(*p, yaw)
wf(*landing)
wi(len(kill))
for a, b in kill: wf(*a, *b)
open(OUT, 'wb').write(buf)
print('wrote', OUT, len(buf), 'bytes')
print('groups', {k: len(v) for k, v in groups.items()}, 'collide', len(col), 'paint', len(paint), 'rails', len(rails), 'boosts', len(boosts), 'spawns', len(spawns), 'landing', landing, 'kill', len(kill))
print('extent x', paint[:, :, 0].min(), paint[:, :, 0].max())
