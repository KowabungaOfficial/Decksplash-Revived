# Shared helper: load a Unity file with MonoBehaviour typetrees generated from the game's Managed DLLs.
import UnityPy, os, json
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator
from UnityPy.helpers.TypeTreeNode import TypeTreeNode
import os as _os
DATA = _os.environ.get('DSR_GAME_DATA', '/home/claude/game/DeckSplash/Decksplash_Data')

class FixedGen(TypeTreeGenerator):
    # The generator labels List<T> fields with the element type; a List<string> then reads as one string.
    def get_nodes_up(self, assembly, fullname):
        key = (assembly, fullname)
        if key in self.cache: return self.cache[key]
        if not assembly.endswith('.dll'): assembly += '.dll'
        base = self.get_nodes(assembly, fullname)
        nodes = []
        for i, b in enumerate(base):
            t = b.m_Type
            nxt = base[i + 1] if i + 1 < len(base) else None
            if nxt is not None and nxt.m_Type == 'Array' and nxt.m_Level == b.m_Level + 1:
                # a real string is string > Array > (int size, char data)
                is_str = t == 'string' and i + 3 < len(base) and base[i + 3].m_Type == 'char' and base[i + 3].m_Level == b.m_Level + 2
                if not is_str: t = 'vector'
            nodes.append(TypeTreeNode(b.m_Level, t, b.m_Name, 0, 0, m_MetaFlag=b.m_MetaFlag))
        node = TypeTreeNode.from_list(nodes)
        self.cache[key] = node
        return node

_gen = None
def gen():
    global _gen
    if _gen is None:
        _gen = FixedGen('5.5.1f1')
        _gen.load_local_dll_folder(os.path.join(DATA, 'Managed'))
    return _gen
def load(name, deps=True):
    path = os.path.join(DATA, name) if not os.path.isabs(name) else name
    env = UnityPy.load(path)
    if deps:
        sf = list(env.files.values())[0]
        extra = []
        for e in sf.externals:
            p = e.path.lower()
            if p.startswith('library/'): p = 'Resources/' + p.split('/', 1)[1]
            fp = os.path.join(DATA, e.path) if not e.path.lower().startswith('library/') else os.path.join(DATA, 'Resources', e.path.split('/', 1)[1])
            if os.path.exists(fp): extra.append(fp)
        if extra:
            env = UnityPy.load(path, *extra)
    env.typetree_generator = gen()
    return env
def main_file(env, name):
    for k, f in env.files.items():
        if os.path.basename(k) == name: return f
    return list(env.files.values())[0]
def script_name(mb):
    try:
        sc = mb.m_Script.read()
        return (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName
    except Exception:
        return '?'
def dumps(x, n=6000):
    return json.dumps(x, indent=1, default=str)[:n]

import struct
_script_cache = {}
def file_by_name(env, name):
    name = os.path.basename(name).lower()
    for k, f in env.files.items():
        if os.path.basename(k).lower() == name: return f
    return None
def mb_script(env, sf, o):
    """Class name of a MonoBehaviour object, read from raw bytes (UnityPy misaligns 5.5 MonoBehaviour headers)."""
    raw = o.get_raw_data()
    fid, pid = struct.unpack_from('<iq', raw, 16)
    target = sf if fid == 0 else file_by_name(env, sf.externals[fid - 1].path)
    if target is None: return '?ext'
    key = (id(target), pid)
    if key not in _script_cache:
        try:
            sc = target.objects[pid].read()
            _script_cache[key] = (sc.m_Namespace + '.' if sc.m_Namespace else '') + sc.m_ClassName
        except Exception as e:
            _script_cache[key] = '?err'
    return _script_cache[key]
def mb_gameobject(o):
    raw = o.get_raw_data()
    return struct.unpack_from('<iq', raw, 0)

# Read texture stream data straight from the .resS files on disk (avoids loading 2 GB into memory).
import ntpath
import UnityPy.helpers.ResourceReader as _RR
def _disk_resource(res_path, assets_file, offset, size):
    base = ntpath.basename(res_path)
    for cand in (base, base.replace('.resource', '.assets.resS')):
        p = os.path.join(DATA, cand)
        if os.path.exists(p):
            with open(p, 'rb') as fh:
                fh.seek(offset); return fh.read(size)
    raise FileNotFoundError(base)
_RR.get_resource_data = _disk_resource
try:
    import UnityPy.classes.legacy_patch.Texture2D as _T2
    _T2.get_resource_data = _disk_resource
except Exception:
    pass
try:
    import UnityPy.export.Texture2DConverter as _TC
    if hasattr(_TC, 'get_resource_data'): _TC.get_resource_data = _disk_resource
except Exception:
    pass
