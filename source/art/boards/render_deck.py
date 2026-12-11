import numpy as np, cv2, sys
V=[];VT=[];VN=[];F=[]
for line in open('base_board.obj'):
    p=line.split()
    if not p: continue
    if p[0]=='v': V.append([float(x) for x in p[1:4]])
    elif p[0]=='vt': VT.append([float(x) for x in p[1:3]])
    elif p[0]=='vn': VN.append([float(x) for x in p[1:4]])
    elif p[0]=='f': F.append([tuple(int(i) if i else 0 for i in q.split('/')) for q in p[1:]])
V=np.array(V);VT=np.array(VT);VN=np.array(VN)
tex = cv2.imread(sys.argv[1]); T = tex.shape[0]
S = 400
def render(sign):
    # Unity is left-handed: from above, screen right=+x, up=+z. From below (flipped about z): right=-x, up=+z.
    img = np.full((S*2+40, S//2+40, 3), 90, np.uint8)
    xs = V[:,0]; zs = V[:,2]
    sc = (S*2) / (zs.max()-zs.min())
    for f in F:
        vi=[a[0]-1 for a in f]; ti=[a[1]-1 for a in f]; ni=[a[2]-1 for a in f]
        n = VN[ni].mean(0)
        if n[1]*sign < 0.5: continue
        P = np.stack([(xs[vi]*sign)*sc + img.shape[1]/2, -(zs[vi])*sc + img.shape[0]/2], 1).astype(np.float32)
        UV = np.stack([VT[ti,0]*T, (1-VT[ti,1])*T], 1).astype(np.float32)
        for k in range(1, len(vi)-1):
            tri = np.array([0,k,k+1])
            M = cv2.getAffineTransform(P[tri], UV[tri])
            x0,y0 = np.floor(P[tri].min(0)).astype(int); x1,y1 = np.ceil(P[tri].max(0)).astype(int)
            if x1<=x0 or y1<=y0: continue
            gx, gy = np.meshgrid(np.arange(x0,x1), np.arange(y0,y1))
            u = M[0,0]*gx+M[0,1]*gy+M[0,2]; v = M[1,0]*gx+M[1,1]*gy+M[1,2]
            mask = np.zeros((y1-y0, x1-x0), np.uint8)
            cv2.fillConvexPoly(mask, np.round((P[tri]-[x0,y0])*16).astype(np.int32), 1, cv2.LINE_8, 4)
            samp = cv2.remap(tex, u.astype(np.float32), v.astype(np.float32), cv2.INTER_LINEAR)
            reg = img[y0:y1, x0:x1]
            reg[mask>0] = samp[mask>0]
    return img
cv2.imwrite(sys.argv[2], np.hstack([render(1), render(-1)]))
