import numpy as np, cv2
V=[];VT=[];VN=[];F=[]
for line in open('base_board.obj'):
    p=line.split()
    if not p: continue
    if p[0]=='v': V.append([float(x) for x in p[1:4]])
    elif p[0]=='vt': VT.append([float(x) for x in p[1:3]])
    elif p[0]=='vn': VN.append([float(x) for x in p[1:4]])
    elif p[0]=='f': F.append([tuple(int(i) if i else 0 for i in q.split('/')) for q in p[1:]])
V=np.array(V);VT=np.array(VT);VN=np.array(VN)
N=1024
masks={'top':np.zeros((N,N),np.uint8),'bot':np.zeros((N,N),np.uint8),'side':np.zeros((N,N),np.uint8)}
for f in F:
    ti=[a[1]-1 for a in f]; ni=[a[2]-1 for a in f]
    n=VN[ni].mean(0)
    k='top' if n[1]>0.5 else 'bot' if n[1]<-0.5 else 'side'
    uv=VT[ti]; pts=np.stack([uv[:,0]*N, (1-uv[:,1])*N],1)
    cv2.fillPoly(masks[k],[np.round(pts*16).astype(np.int32)],255,cv2.LINE_8,4)
for k,m in masks.items():
    ys,xs=np.nonzero(m); print(k, 'x',xs.min(),xs.max(),'y',ys.min(),ys.max(), 'px',len(xs))
    cv2.imwrite('uvmask_%s.png'%k, m)
v=np.dstack([masks['side'],masks['top'],masks['bot']])
ref=cv2.resize(cv2.imread('ex_deck_arrows.png'),(N,N))
cv2.imwrite('uvmask_view.png', cv2.addWeighted(ref,0.5,v,0.5,0))
