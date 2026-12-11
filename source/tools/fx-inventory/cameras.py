import sys, os, struct
import UnityPy
data = sys.argv[1]
files = [f for f in sorted(os.listdir(data)) if (f.startswith('level') or f.endswith('.assets') or f=='globalgamemanagers') and not f.endswith('.resS')]
env = UnityPy.load(*[os.path.join(data, f) for f in files])
byfile = {os.path.basename(f.name) if hasattr(f,'name') else k: f for k, f in env.files.items()}
def mb_header(obj):
    import io
    from UnityPy.streams import EndianBinaryReader
    raw = obj.get_raw_data()
    r = EndianBinaryReader(raw, endian=obj.reader.endian)
    go_file = r.read_int(); go_path = r.read_long()
    enabled = r.read_u_byte(); r.align_stream()
    sc_file = r.read_int(); sc_path = r.read_long()
    name = r.read_aligned_string()
    return enabled, sc_file, sc_path, name
def resolve(assets_file, file_id, path_id):
    if file_id == 0: af = assets_file
    else:
        ext = assets_file.externals[file_id-1]
        nm = os.path.basename(ext.path)
        af = None
        for k, f in env.files.items():
            if os.path.basename(k) == nm or getattr(f,'name','').endswith(nm): af = f
        if af is None: return None
    return af.objects.get(path_id)
def script_of(obj):
    en, f, p, name = mb_header(obj)
    s = resolve(obj.assets_file, f, p)
    if s is None: return '?', en
    sc = s.read()
    return (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName, en
for obj in env.objects:
    if obj.type.name != 'Camera': continue
    cam = obj.read()
    go = cam.m_GameObject.read()
    comps = []
    for comp in go.m_Component:
        p = comp.component if hasattr(comp, 'component') else comp
        o = resolve(obj.assets_file, p.m_FileID, p.m_PathID)
        if o is None: comps.append('<ext>'); continue
        if o.type.name == 'MonoBehaviour':
            n, en = script_of(o)
            comps.append('%s[%s]' % (n, 'on' if en else 'off'))
        elif o.type.name not in ('Transform','Camera','GUILayer','FlareLayer','AudioListener'):
            comps.append(o.type.name)
    print(os.path.basename(obj.assets_file.name), '|', go.m_Name, '|', 'active' if go.m_IsActive else 'inactive', '|', ', '.join(comps))
