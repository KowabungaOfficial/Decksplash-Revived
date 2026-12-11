import sys; sys.path.insert(0,'.')
import lib, numpy as np
name, mats, meshes = lib.piece('Decks','deck_arrows')
me = lib.objs()[meshes[0][1]].read()
obj = me.export()
open('base_board.obj','w').write(obj)
V=[];VT=[];VN=[];F=[]
for line in obj.splitlines():
    p=line.split()
    if not p: continue
    if p[0]=='v': V.append([float(x) for x in p[1:4]])
    elif p[0]=='vt': VT.append([float(x) for x in p[1:3]])
    elif p[0]=='vn': VN.append([float(x) for x in p[1:4]])
    elif p[0]=='f': F.append([tuple(int(i) if i else 0 for i in q.split('/')) for q in p[1:]])
V=np.array(V);VT=np.array(VT);VN=np.array(VN)
print('verts',len(V),'uvs',len(VT),'normals',len(VN),'faces',len(F))
print('bounds', V.min(0), V.max(0))
# per face: average normal, uv centroid and position centroid
top=[];bot=[]
for f in F:
    vi=[a[0]-1 for a in f]; ti=[a[1]-1 for a in f]; ni=[a[2]-1 for a in f]
    n=VN[ni].mean(0); uv=VT[ti].mean(0); pos=V[vi].mean(0)
    (top if n[1]>0.7 else bot if n[1]<-0.7 else []).append((uv,pos))
for nm,L in (('top',top),('bottom',bot)):
    uv=np.array([a for a,b in L]); pos=np.array([b for a,b in L])
    print(nm, len(L), 'u range', uv[:,0].min(), uv[:,0].max(), 'v range', uv[:,1].min(), uv[:,1].max())
    # correlation of u with x and z, v with x and z
    for ax,an in ((0,'x'),(2,'z')):
        print('   corr u~%s %.2f  v~%s %.2f'%(an, np.corrcoef(uv[:,0],pos[:,ax])[0,1], an, np.corrcoef(uv[:,1],pos[:,ax])[0,1]))
