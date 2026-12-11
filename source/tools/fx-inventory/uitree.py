# Dumps the UI tree under the GameObject that has a given script (RectTransform layout, components, texts).
import sys, os, json
import UnityPy
from UnityPy.streams import EndianBinaryReader
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
data, script, maxdepth = sys.argv[1], sys.argv[2], int(sys.argv[3]) if len(sys.argv) > 3 else 99
only = sys.argv[4] if len(sys.argv) > 4 else None
files = [f for f in sorted(os.listdir(data)) if (f.startswith('level') or f.endswith('.assets') or f=='globalgamemanagers') and not f.endswith('.resS')]
if only: files = [f for f in files if f in only.split(',') or f == 'globalgamemanagers.assets' or f == 'globalgamemanagers']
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
def script_info(obj):
    gf, gp, en, sf, sp, name = header(obj)
    s = resolve(obj.assets_file, sf, sp)
    if s is None: return None, None, en
    sc = s.read()
    return (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName, sc.m_AssemblyName, en
def mb_dict(obj, full, asm):
    try: return obj.read_typetree(gen.get_nodes_up(asm, full))
    except Exception as e: return None
KEEP = {'UnityEngine.UI.LayoutElement': ['m_IgnoreLayout','m_MinWidth','m_MinHeight','m_PreferredWidth','m_PreferredHeight','m_FlexibleWidth','m_FlexibleHeight'],
        'UnityEngine.UI.VerticalLayoutGroup': ['m_Padding','m_Spacing','m_ChildAlignment','m_ChildForceExpandWidth','m_ChildForceExpandHeight','m_ChildControlWidth','m_ChildControlHeight'],
        'UnityEngine.UI.HorizontalLayoutGroup': ['m_Padding','m_Spacing','m_ChildAlignment','m_ChildForceExpandWidth','m_ChildForceExpandHeight','m_ChildControlWidth','m_ChildControlHeight'],
        'UnityEngine.UI.Text': ['m_Text','m_FontData'],
        'UnityEngine.UI.ContentSizeFitter': ['m_HorizontalFit','m_VerticalFit'],
        'UnityEngine.UI.ScrollRect': ['m_Horizontal','m_Vertical'],
        'UnityEngine.UI.Image': ['m_Type'],
        }
def fmt(v):
    return json.dumps(v, default=str)
def dump(go_obj, depth):
    go = go_obj.read()
    rt = None; comps = []
    for comp in go.m_Component:
        p = comp.component if hasattr(comp, 'component') else comp
        o = resolve(go_obj.assets_file, p.m_FileID, p.m_PathID)
        if o is None: continue
        t = o.type.name
        if t == 'RectTransform': rt = o
        elif t == 'MonoBehaviour':
            full, asm, en = script_info(o)
            s = (full or '?').replace('UnityEngine.UI.', '') + ('' if en else '(off)')
            if full in KEEP:
                d = mb_dict(o, full, asm)
                if d:
                    if full == 'UnityEngine.UI.Text':
                        s += ' "%s" size %s' % (d['m_Text'].replace('\n','\\n')[:40], d['m_FontData'].get('m_FontSize'))
                    else:
                        s += ' ' + fmt({k[2:]: d[k] for k in KEEP[full] if k in d})
            comps.append(s)
        elif t not in ('Transform','CanvasRenderer'):
            comps.append(t)
    geo = ''
    if rt is not None:
        r = rt.read()
        a0, a1, pv, ap, sd = r.m_AnchorMin, r.m_AnchorMax, r.m_Pivot, r.m_AnchoredPosition, r.m_SizeDelta
        geo = 'a(%.2f,%.2f)-(%.2f,%.2f) pos(%.0f,%.0f) size(%.0f,%.0f) piv(%.1f,%.1f)' % (a0.x,a0.y,a1.x,a1.y,ap.x,ap.y,sd.x,sd.y,pv.x,pv.y)
        tr = r
    else:
        tr = None
        for comp in go.m_Component:
            p = comp.component if hasattr(comp, 'component') else comp
            o = resolve(go_obj.assets_file, p.m_FileID, p.m_PathID)
            if o is not None and o.type.name == 'Transform': tr = o.read()
    print('  ' * depth + ('' if go.m_IsActive else '#') + go.m_Name, '|', geo, '|', '; '.join(comps))
    if depth >= maxdepth or tr is None: return
    for ch in tr.m_Children:
        co = resolve(go_obj.assets_file, ch.m_FileID, ch.m_PathID)
        if co is None: continue
        c = co.read()
        g = resolve(co.assets_file, c.m_GameObject.m_FileID, c.m_GameObject.m_PathID)
        if g is not None: dump(g, depth + 1)
for obj in env.objects:
    if obj.type.name != 'MonoBehaviour': continue
    full, asm, en = script_info(obj)
    if full != script: continue
    gf, gp, _, _, _, _ = header(obj)
    g = resolve(obj.assets_file, gf, gp)
    print('#####', os.path.basename(obj.assets_file.name), g.path_id)
    dump(g, 0)
