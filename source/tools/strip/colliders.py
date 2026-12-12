# The Strip (level8): every collider with its mesh, trigger flag, layer, tag and active state.
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tt
import numpy as np
from sceneinfo import analyze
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
for gp, g in sorted(G.items(), key=lambda kv: path(kv[0])):
    for (tn, cp, local) in g['comps']:
        if tn in ('MeshCollider', 'BoxCollider', 'SphereCollider', 'CapsuleCollider'):
            d = sf.objects[cp].read_typetree()
            extra = ''
            if tn == 'MeshCollider':
                m = d['m_Mesh']; extra = 'mesh %d:%d convex %s' % (m['m_FileID'], m['m_PathID'], d.get('m_Convex'))
            elif tn == 'BoxCollider':
                extra = 'c %s s %s' % ([round(d['m_Center'][k], 2) for k in 'xyz'], [round(d['m_Size'][k], 2) for k in 'xyz'])
            print('%-70s %-13s act=%d en=%d trig=%d L%d tag%d %s' % (path(gp)[:70], tn, active(gp), d['m_Enabled'], d['m_IsTrigger'], g['layer'], g['tag'], extra))
