import sys, os, json
import UnityPy
from UnityPy.streams import EndianBinaryReader
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
data = sys.argv[1]
files = [f for f in sorted(os.listdir(data)) if (f.startswith('level') or f.endswith('.assets') or f=='globalgamemanagers') and not f.endswith('.resS')]
env = UnityPy.load(*[os.path.join(data, f) for f in files])
gen = TypeTreeGenerator("5.5.1f1")
gen.load_local_dll_folder(os.path.join(data, 'Managed'))
def find_file(nm):
    for k, f in env.files.items():
        if os.path.basename(k) == nm: return f
def resolve(af, fid, pid):
    if fid != 0:
        af = find_file(os.path.basename(af.externals[fid-1].path))
        if af is None: return None
    return af.objects.get(pid)
def header(obj):
    r = EndianBinaryReader(obj.get_raw_data(), endian=obj.reader.endian)
    gf = r.read_int(); gp = r.read_long(); en = r.read_u_byte(); r.align_stream()
    sf = r.read_int(); sp = r.read_long(); name = r.read_aligned_string()
    return gf, gp, en, sf, sp, name
WANT = sys.argv[2].split(',')
for obj in env.objects:
    if obj.type.name != 'MonoBehaviour': continue
    gf, gp, en, sf, sp, name = header(obj)
    s = resolve(obj.assets_file, sf, sp)
    if s is None: continue
    sc = s.read()
    full = (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName
    if full not in WANT: continue
    go = resolve(obj.assets_file, gf, gp) if gp else None
    gname = go.read().m_Name if go is not None else '-'
    try:
        nodes = gen.get_nodes_up(sc.m_AssemblyName, full)
        d = obj.read_typetree(nodes)
    except Exception as e:
        print('!!', full, e); continue
    print('=====', os.path.basename(obj.assets_file.name), obj.path_id, full, 'on GO', repr(gname), 'name', repr(name), 'enabled', en)
    if full.endswith('PostProcessingProfile'):
        for k, v in d.items():
            if isinstance(v, dict) and 'm_Enabled' in v:
                print('  %-22s %s %s' % (k, 'ON ' if v['m_Enabled'] else 'off', json.dumps(v.get('m_Settings'), default=str)[:400] if v['m_Enabled'] else ''))
    else:
        dd = {k: v for k, v in d.items() if k not in ('m_GameObject', 'm_Script')}
        print('  ', json.dumps(dd, default=str)[:700])
