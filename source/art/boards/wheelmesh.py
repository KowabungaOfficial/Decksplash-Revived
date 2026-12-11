import numpy as np, cv2
V=[];VT=[];VN=[];F=[]
for line in open('wheel.obj'):
    p=line.split()
    if not p: continue
    if p[0]=='v': V.append([float(x) for x in p[1:4]])
    elif p[0]=='vt': VT.append([float(x) for x in p[1:3]])
    elif p[0]=='vn': VN.append([float(x) for x in p[1:4]])
    elif p[0]=='f': F.append([tuple(int(i) if i else 0 for i in q.split('/')) for q in p[1:]])
V=np.array(V);VT=np.array(VT);VN=np.array(VN)
# axis is x; radius = sqrt(y^2+z^2)
N=1024
img = np.zeros((N,N,3),np.uint8)
R = np.sqrt(V[:,1]**2+V[:,2]**2); Rmax = R.max()
for f in F:
    vi=[a[0]-1 for a in f]; ti=[a[1]-1 for a in f]
    r = R[vi].mean()/Rmax; x = V[vi,0].mean()
    uv=VT[ti]; pts=np.stack([uv[:,0]*N,(1-uv[:,1])*N],1)
    col = (int(255*r), int(128+x/0.0205*127), 60)
    cv2.fillPoly(img,[np.round(pts*16).astype(np.int32)],col,cv2.LINE_8,4)
cv2.imwrite('wheel_r.png', img)
# summarise: for uv circle centres, radius in uv vs 3d radius
for name,(cx,cy) in {'right':(742/1024,1-256/1024),'left':(282/1024,1-537/1024)}.items():
    sel=[]
    for f in F:
        ti=[a[1]-1 for a in f]; vi=[a[0]-1 for a in f]
        uv=VT[ti].mean(0)
        d=np.hypot(uv[0]-cx,uv[1]-cy)
        if d<0.26: sel.append((d*1024, R[vi].mean()/Rmax, V[vi,0].mean()))
    sel=np.array(sel); o=np.argsort(sel[:,0])
    print(name, 'n', len(sel))
    for q in np.linspace(0,len(o)-1,14).astype(int): print('   uvR %.0f  r3d %.2f  x %.4f'%tuple(sel[o[q]]))
