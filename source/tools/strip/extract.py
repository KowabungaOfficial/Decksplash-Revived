# Extract The Strip's whitebox (level8) for the finished map: render triangles per material (world space, with the
# original uvs + normals), solid colliders, grind splines, boosts, spawns, landing zone, out-of-bounds volumes and
# the paint mesh. Writes strip.json (summary) and the packed resource strip.bin for the mod.
import sys, os, json, struct
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tt
import numpy as np
from sceneinfo import analyze
from UnityPy.helpers.MeshHelper import MeshHandler

OUT = sys.argv[1]
info = analyze('level8'); T, G, W = info['T'], info['G'], info['W']
env = tt.load('level8'); sf = tt.main_file(env, 'level8')

def path(gp):
    parts = []; tp = G[gp]['transform']
    while tp and tp in T:
        g = G.get(T[tp]['go']); parts.append(g['name'] if g else '?'); fa = T[tp]['father']; tp = fa if fa in T else None
    return '/'.join(reversed(parts))
def active(gp):
    tp = G[gp]['transform']
    while tp and tp in T:
        g = G.get(T[tp]['go'])
        if g and not g['active']: return False
        fa = T[tp]['father']; tp = fa if fa in T else None
    return True
def res(f, p):
    fid, pid = p['m_FileID'], p['m_PathID']
    ff = f if fid == 0 else tt.file_by_name(env, f.externals[fid - 1].path)
    return ff, (ff.objects.get(pid) if ff is not None else None)

_mesh_cache = {}
def mesh_data(f, p):
    ff, mo = res(f, p)
    if mo is None: return None
    key = (id(ff), p['m_PathID'])
    if key in _mesh_cache: return _mesh_cache[key]
    m = mo.read()
    h = MeshHandler(m); h.process()
    v = np.array(h.m_Vertices, np.float64).reshape(-1, 3)
    n = np.array(h.m_Normals, np.float64).reshape(-1, 3) if h.m_Normals is not None and len(h.m_Normals) else None
    uv = np.array(h.m_UV0, np.float64).reshape(-1, 2) if h.m_UV0 is not None and len(h.m_UV0) else None
    subs = []
    idx = h.m_IndexBuffer
    for sm in m.m_SubMeshes:
        first = sm.firstByte // 2 if h.m_Use16BitIndices else sm.firstByte // 4
        tri = np.array(idx[first:first + sm.indexCount], np.int64).reshape(-1, 3)
        subs.append(tri)
    r = dict(name=m.m_Name, v=v, n=n, uv=uv, subs=subs)
    _mesh_cache[key] = r
    return r

def world(gp): return np.array(W[G[gp]['transform']])
def xf(M, v): return (M[:3, :3] @ v.T).T + M[:3, 3]
def xn(M, n):
    nm = np.linalg.inv(M[:3, :3]).T
    r = (nm @ n.T).T
    return r / np.maximum(np.linalg.norm(r, axis=1, keepdims=True), 1e-9)

def comp(gp, name):
    for (tn, cp, local) in G[gp]['comps']:
        if tn == name and local: return sf.objects[cp].read_typetree()
    return None

mats = {}
def mat_name(p):
    key = (p['m_FileID'], p['m_PathID'])
    if key not in mats:
        ff, mo = res(sf, p)
        mats[key] = mo.read().m_Name if mo is not None else '?'
    return mats[key]

paths = {gp: path(gp) for gp in G}
render = {}      # material -> list of (pos[n,3,3], nrm[n,3,3], uv[n,3,2])
collide = []     # tris [n,3,3]
summary = dict(render={}, colliders=[], splines=[], boosts=[], spawns=[], oob=[], skipped=[])

def under(p, prefix): return p == prefix or p.startswith(prefix + '/')
for gp, g in G.items():
    p = paths[gp]
    extra = paths[gp] == 'Whitebox Geometry/skyride support'      # the developers' cross supports for the skyrides (switched off in the whitebox)
    if not active(gp) and not extra: continue
    is_grind = g['layer'] == 10
    is_boost = '/boosts/' in p or p.endswith('grindboost')
    is_oob = p.startswith('OutOfBounds')
    is_paint = p.startswith('Level_TheStrip_Paintmesh')
    # ---- renderers
    mr = comp(gp, 'MeshRenderer'); mf = comp(gp, 'MeshFilter')
    if mr is not None and mf is not None and (mr['m_Enabled'] or extra) and not is_grind and not is_boost and not is_oob and not is_paint:
        md = mesh_data(sf, mf['m_Mesh'])
        if md is not None:
            M = world(gp)
            for si, tri in enumerate(md['subs']):
                if si >= len(mr['m_Materials']): break
                mn = mat_name(mr['m_Materials'][si])
                P = xf(M, md['v'])[tri]
                N = xn(M, md['n'])[tri] if md['n'] is not None else None
                UV = md['uv'][tri] if md['uv'] is not None else np.zeros((len(tri), 3, 2))
                if np.linalg.det(M[:3, :3]) < 0: P = P[:, ::-1]; N = N[:, ::-1] if N is not None else None; UV = UV[:, ::-1]
                render.setdefault(mn, []).append((P, N, UV, p))
                summary['render'].setdefault(mn, []).append((p, len(tri)))
    elif mr is not None and (is_grind or is_boost):
        summary['skipped'].append(p)
    # ---- solid colliders
    mc = comp(gp, 'MeshCollider')
    if extra: mc = None
    if mc is not None and mc['m_Enabled'] and not mc['m_IsTrigger'] and not is_grind and not is_paint and mc['m_Mesh']['m_PathID'] != 0:
        md = mesh_data(sf, mc['m_Mesh'])
        M = world(gp)
        P = np.concatenate([xf(M, md['v'])[t] for t in md['subs']])
        if np.linalg.det(M[:3, :3]) < 0: P = P[:, ::-1]
        collide.append(P)
        summary['colliders'].append((p, len(P)))
    bc = comp(gp, 'BoxCollider')
    if bc is not None and bc['m_Enabled'] and not bc['m_IsTrigger'] and not is_boost:
        summary['colliders'].append((p, 'BOX!'))
    # ---- out of bounds (tag 20000)
    if is_oob and g['tag'] != 0:
        M = world(gp)
        if mc is not None and mc['m_Mesh']['m_PathID'] != 0:
            md = mesh_data(sf, mc['m_Mesh']); w = xf(M, md['v'])
            summary['oob'].append(dict(path=p, min=w.min(0).tolist(), max=w.max(0).tolist(), axis=np.allclose(np.abs(M[:3, :3]) / np.maximum(np.abs(M[:3, :3]).max(0), 1e-9), np.eye(3), atol=1e-3)))
        if bc is not None:
            c = np.array([bc['m_Center'][k] for k in 'xyz']); s = np.array([bc['m_Size'][k] for k in 'xyz'])
            corners = np.array([[c[0] + sx * s[0] / 2, c[1] + sy * s[1] / 2, c[2] + sz * s[2] / 2] for sx in (-1, 1) for sy in (-1, 1) for sz in (-1, 1)])
            w = xf(M, corners)
            summary['oob'].append(dict(path=p, min=w.min(0).tolist(), max=w.max(0).tolist()))
    # ---- boosts
    if is_boost and any(c[0] == 'Bossa.Skateyboard.SkateboardBoost' for c in g['comps']):
        M = world(gp)
        R = M[:3, :3]; S = np.linalg.norm(R, axis=0); Rn = R / S
        fwd = Rn[:, 2]; up = Rn[:, 1]
        b = dict(path=p, pos=M[:3, 3].tolist(), fwd=fwd.tolist(), up=up.tolist(), scale=S.tolist())
        if bc is not None: b['box'] = dict(c=[bc['m_Center'][k] for k in 'xyz'], s=[bc['m_Size'][k] for k in 'xyz'])
        if mc is not None:
            md = mesh_data(sf, mc['m_Mesh']); w = xf(M, md['v']); b['min'] = w.min(0).tolist(); b['max'] = w.max(0).tolist()
        summary['boosts'].append(b)
    # ---- splines
    cs = comp(gp, 'FluffyUnderware.Curvy.CurvySpline') if any(c[0] == 'FluffyUnderware.Curvy.CurvySpline' for c in g['comps']) else None
    if cs is None:
        for (tn, cp, local) in g['comps']:
            if tn == 'FluffyUnderware.Curvy.CurvySpline': cs = sf.objects[cp].read_typetree()
    if cs is not None:
        cps = []
        for ref in cs['ControlPoints']:
            seg_pid = ref['m_PathID']
            seg = sf.objects[seg_pid].read_typetree()
            ggp = seg['m_GameObject']['m_PathID']
            cps.append(np.array(W[G[ggp]['transform']])[:3, 3].tolist())
        # the grind trigger this spline belongs to (parent or sibling 'collider')
        parent = p.rsplit('/', 1)[0]
        trig = [q for q in paths.values() if (q == parent or q == parent + '/collider')]
        trig_active = [q for gq, q in paths.items() if q in trig and active(gq) and any(c[0] == 'Bossa.Skateyboard.GrindTrigger' for c in G[gq]['comps'])]
        summary['splines'].append(dict(path=p, interp=cs['m_Interpolation'], closed=cs['m_Closed'], cps=cps, trigger=trig_active))
    # ---- spawns / landing
    if p.startswith('Spawner/Team') and p.count('/') == 2:
        M = world(gp); fwd = M[:3, 2]
        summary['spawns'].append(dict(team=1 if 'Team1' in p else 2, pos=M[:3, 3].tolist(), yaw=float(np.degrees(np.arctan2(fwd[0], fwd[2])))))
    if p == 'LandingZoneSpawn': summary['landing'] = world(gp)[:3, 3].tolist()

# paint mesh (MapMeshData._paintMesh, root transform at the origin)
for gp, g in G.items():
    for (tn, cp, local) in g['comps']:
        if tn == 'Bossa.Skateyboard.MapMeshData':
            d = sf.objects[cp].read_typetree()
            md = mesh_data(sf, d['_paintMesh'])
            paint = np.concatenate([md['v'][t] for t in md['subs']])
            summary['paint'] = dict(name=md['name'], tris=len(paint), min=paint.reshape(-1, 3).min(0).tolist(), max=paint.reshape(-1, 3).max(0).tolist())

for k, v in render.items(): print('render', k, sum(len(x[0]) for x in v), 'tris in', len(v), 'parts')
print('colliders', sum(len(c) for c in collide), 'tris in', len(collide))
print('splines', len(summary['splines']), 'boosts', len(summary['boosts']), 'spawns', len(summary['spawns']), 'oob', len(summary['oob']))
print('paint', summary.get('paint'))
import pickle
pickle.dump(dict(render=render, collide=collide, paint=paint, summary=summary), open(os.path.join(OUT, 'strip.pkl'), 'wb'))
json.dump(summary, open(os.path.join(OUT, 'strip.json'), 'w'), indent=1, default=str)
