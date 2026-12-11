# Which objects in a scene file reference the given objects (by fileID 0 + pathID in their raw data), and what's on the anchors.
import sys, os, struct, UnityPy
from UnityPy.streams import EndianBinaryReader
data, fname, names = sys.argv[1], sys.argv[2], sys.argv[3].split(',')
env = UnityPy.load(os.path.join(data, fname), os.path.join(data, 'globalgamemanagers.assets'))
af = [f for k, f in env.files.items() if os.path.basename(k) == fname][0]
gg = [f for k, f in env.files.items() if os.path.basename(k) == 'globalgamemanagers.assets'][0]
targets = {}
for o in af.objects.values():
    if o.type.name == 'GameObject':
        g = o.read(check_read=False)
        if g.m_Name in names:
            targets[o.path_id] = 'GO ' + g.m_Name
            for c in g.m_Component:
                p = c.component if hasattr(c,'component') else c
                co = af.objects.get(p.m_PathID)
                targets[p.m_PathID] = '%s of %s' % (co.type.name if co else '?', g.m_Name)
print('targets:', targets)
def script_name(o):
    r = EndianBinaryReader(o.get_raw_data(), endian=o.reader.endian)
    r.read_int(); r.read_long(); r.read_u_byte(); r.align_stream(); sf = r.read_int(); sp = r.read_long()
    so = (af if sf == 0 else gg).objects.get(sp) if sf in (0, 1, 2) else None
    try:
        s = so.read(); return s.m_ClassName
    except Exception: return '?'
for o in af.objects.values():
    raw = o.get_raw_data()
    for pid, what in targets.items():
        pat = struct.pack('<iq', 0, pid)
        if pat in raw and o.path_id not in targets:
            extra = script_name(o) if o.type.name == 'MonoBehaviour' else ''
            print('ref to', what, 'from', o.type.name, o.path_id, extra)
