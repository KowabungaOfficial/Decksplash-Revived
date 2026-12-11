import UnityPy, struct, json
D="/home/claude/game/DeckSplash/Decksplash_Data/"
_env = None
def env():
    global _env
    if _env is None: _env = UnityPy.load(D+"resources.assets")
    return _env
_objs = None
def objs():
    global _objs
    if _objs is None: _objs = {o.path_id: o for o in env().objects}
    return _objs
cont = {k: p for k, f, p in json.load(open("/home/claude/work/boards/container.json"))}
lookup = json.load(open("/home/claude/work/boards/lookup.json"))
def parse_piece(o):
    raw = o.get_raw_data()
    p = 12 + 4 + 12
    n = struct.unpack_from("<i", raw, p)[0]; p += 4
    name = raw[p:p+n].decode(); p += n; p = (p + 3) & ~3
    cnt = struct.unpack_from("<i", raw, p)[0]; p += 4
    mats = []
    for i in range(cnt):
        f, pid = struct.unpack_from("<iq", raw, p); p += 12; mats.append((f, pid))
    meshes = []
    while p + 12 <= len(raw):
        f, pid = struct.unpack_from("<iq", raw, p); p += 12; meshes.append((f, pid))
    return name, mats, meshes
def piece(kind, item):
    path = lookup[kind][item]["AssetPath"].lower()
    return parse_piece(objs()[cont[path]])
def maintex(kind, item):
    name, mats, meshes = piece(kind, item)
    m = objs()[mats[0][1]].read_typetree()
    for tname, tex in m["m_SavedProperties"]["m_TexEnvs"]:
        if tname["name"] == "_MainTex":
            return objs()[tex["m_Texture"]["m_PathID"]].read().image
