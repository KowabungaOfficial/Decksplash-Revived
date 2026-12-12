import sys; sys.path.insert(0, '/home/claude/work/boards')
import lib, numpy as np
name, mats, meshes = lib.piece('Trucks', 'truck_colour_amber')
print(name, len(meshes))
for i, (f, pid) in enumerate(meshes):
    me = lib.objs()[pid].read()
    obj = me.export()
    open('/home/claude/work/cine/truck_%d.obj' % i, 'w').write(obj)
    V = np.array([list(map(float, l.split()[1:4])) for l in obj.splitlines() if l.startswith('v ')])
    print(i, me.m_Name, len(V), V.min(0), V.max(0))
img = lib.maintex('Trucks', 'truck_colour_amber'); img.save('/home/claude/work/cine/truck_tex.png'); print(img.size)
img = lib.maintex('Wheels', list(__import__('json').load(open('/home/claude/work/boards/lookup.json'))['Wheels'].keys())[3]); img.save('/home/claude/work/cine/wheel_tex.png'); print(img.size)
