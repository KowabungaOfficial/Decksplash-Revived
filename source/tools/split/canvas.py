# Prints the Canvas and CanvasScaler settings of the GameObjects that carry a given script (e.g. UI.Player.HUD).
import sys, os
import UnityPy
from UnityPy.streams import EndianBinaryReader
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
data, script = sys.argv[1], sys.argv[2]
env = UnityPy.load(os.path.join(data, 'resources.assets'), os.path.join(data, 'globalgamemanagers.assets'))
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
def sname(obj):
    r = EndianBinaryReader(obj.get_raw_data(), endian=obj.reader.endian)
    gf = r.read_int(); gp = r.read_long(); en = r.read_u_byte(); r.align_stream()
    sf = r.read_int(); sp = r.read_long()
    s = resolve(obj.assets_file, sf, sp)
    if s is None: return None
    sc = s.read()
    return (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName, sc.m_AssemblyName
for f in env.files.values():
    for pid, o in getattr(f, 'objects', {}).items():
        if o.type.name != 'MonoBehaviour': continue
        try: full = sname(o)
        except Exception: continue
        if not full or full[0] != script: continue
        r = EndianBinaryReader(o.get_raw_data(), endian=o.reader.endian)
        gf = r.read_int(); gp = r.read_long()
        go = resolve(o.assets_file, gf, gp).read()
        print('==', go.m_Name)
        for comp in go.m_Component:
            p = comp.component if hasattr(comp, 'component') else comp
            c = resolve(o.assets_file, p.m_FileID, p.m_PathID)
            if c is None: continue
            if c.type.name == 'Canvas':
                d = c.read_typetree()
                print('  Canvas', {k: d[k] for k in d if k.startswith('m_') and k not in ('m_GameObject',)})
            elif c.type.name == 'MonoBehaviour':
                n = sname(c)
                if n and n[0] == 'UnityEngine.UI.CanvasScaler':
                    d = c.read_typetree(gen.get_nodes_up(n[1], n[0]))
                    print('  CanvasScaler', {k: d[k] for k in d if k.startswith('m_') and k not in ('m_GameObject','m_Script','m_Name','m_EditorHideFlags','m_EditorClassIdentifier','m_ObjectHideFlags','m_Enabled')})
