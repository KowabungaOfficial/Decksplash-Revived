# Scene analyzer: world transforms + mesh bounds + components, cached as pickle per level.
import sys, os, pickle, struct
sys.path.insert(0, '/home/claude/scratch')
import tt
import numpy as np

def quat_mat(q):
    x, y, z, w = q
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                     [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])

def analyze(name):
    cache = os.path.join(os.path.dirname(os.path.abspath(__file__)), f'cache_{name}.pkl')
    if os.path.exists(cache): return pickle.load(open(cache, 'rb'))
    env = tt.load(name)
    sf = tt.main_file(env, name)
    objs = sf.objects
    def res(p):
        fid, pid = (p['m_FileID'], p['m_PathID'])
        f = sf if fid == 0 else tt.file_by_name(env, sf.externals[fid - 1].path)
        return f, (f.objects.get(pid) if f is not None else None)
    T = {}   # transform pid -> dict
    G = {}   # go pid -> dict
    for pid, o in objs.items():
        if o.type.name in ('Transform', 'RectTransform'):
            d = o.read_typetree()
            T[pid] = dict(go=d['m_GameObject']['m_PathID'], father=d['m_Father']['m_PathID'], children=[c['m_PathID'] for c in d['m_Children']],
                          pos=[d['m_LocalPosition'][k] for k in 'xyz'], rot=[d['m_LocalRotation'][k] for k in 'xyzw'], scale=[d['m_LocalScale'][k] for k in 'xyz'])
    for pid, o in objs.items():
        if o.type.name == 'GameObject':
            d = o.read_typetree()
            comps = []
            for c in d['m_Component']:
                p = c['component'] if 'component' in c else c
                f, co = res(p)
                if co is None: comps.append(('ext', None, None)); continue
                tn = co.type.name
                if tn == 'MonoBehaviour': tn = tt.mb_script(env, f, co)
                comps.append((tn, p['m_PathID'], f is sf))
            G[pid] = dict(name=d['m_Name'], active=d['m_IsActive'], layer=d['m_Layer'], tag=d['m_Tag'], comps=comps)
    # world matrices
    W = {}
    def world(tp):
        if tp in W: return W[tp]
        t = T[tp]
        M = np.eye(4)
        R = quat_mat(t['rot']); S = np.diag(t['scale'])
        M[:3, :3] = R @ S; M[:3, 3] = t['pos']
        if t['father'] and t['father'] in T: M = world(t['father']) @ M
        W[tp] = M
        return M
    for tp in T: world(tp)
    go2t = {t['go']: tp for tp, t in T.items()}
    # meshes
    meshinfo = {}
    def mesh_of(mf_pid):
        o = objs[mf_pid]; d = o.read_typetree(); p = d['m_Mesh']
        if p['m_PathID'] == 0: return None
        f, mo = res(p)
        if mo is None: return None
        key = (getattr(f, 'name', ''), p['m_PathID'])
        if key not in meshinfo:
            md = mo.read_typetree()
            aabb = md['m_LocalAABB']
            meshinfo[key] = dict(name=md['m_Name'], center=[aabb['m_Center'][k] for k in 'xyz'], ext=[aabb['m_Extent'][k] for k in 'xyz'], file=os.path.basename(f.name if hasattr(f, 'name') else ''), pid=p['m_PathID'])
        return key
    for gp, g in G.items():
        g['transform'] = go2t.get(gp)
        for (tn, cp, local) in g['comps']:
            if tn == 'MeshFilter' and local:
                try: g['mesh'] = mesh_of(cp)
                except Exception as e: g['mesh'] = None
            if tn == 'MeshRenderer' and local:
                d = objs[cp].read_typetree()
                g['materials'] = [(m['m_FileID'], m['m_PathID']) for m in d['m_Materials']]
                g['static_batch'] = d['m_StaticBatchInfo']['subMeshCount'] > 0
                g['renderer_enabled'] = d['m_Enabled']
    out = dict(T=T, G=G, W=W, meshinfo=meshinfo, externals=[e.path for e in sf.externals])
    pickle.dump(out, open(cache, 'wb'))
    return out

def world_aabb(info, g):
    if not g.get('mesh') or g['mesh'] not in info['meshinfo'] or g['transform'] is None: return None
    m = info['meshinfo'][g['mesh']]
    M = info['W'][g['transform']]
    c = np.array(m['center']); e = np.array(m['ext'])
    corners = np.array([[c[0]+sx*e[0], c[1]+sy*e[1], c[2]+sz*e[2], 1] for sx in (-1,1) for sy in (-1,1) for sz in (-1,1)])
    w = (M @ corners.T).T[:, :3]
    return w.min(0), w.max(0)

if __name__ == '__main__':
    for n in sys.argv[1:]:
        info = analyze(n)
        print(n, len(info['G']), 'gameobjects', len(info['meshinfo']), 'meshes')
