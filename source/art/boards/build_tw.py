"""Truck and wheel textures + thumbnails, recoloured from the game's yellow common truck/wheel."""
import sys; sys.path.insert(0, '/home/claude/work/boards')
import numpy as np, cv2
from palette import P
S = int(sys.argv[1]) if len(sys.argv) > 1 else 1024
YEL = np.array([0, 217, 255], np.float32)          # BGR of the flat yellow (measured below)

def bgr(c): return np.array(c[::-1], np.float32)

def yellow_weight(img):
    hsv = cv2.cvtColor(img, cv2.COLOR_BGR2HSV).astype(np.float32)
    h, s = hsv[..., 0], hsv[..., 1]
    near = np.clip(1.0 - np.abs(h - 26.0) / 8.0, 0, 1)
    return near * np.clip(s / 255.0, 0, 1)

def recolor_flat(img, target, w=None):
    f = img.astype(np.float32)
    if w is None: w = yellow_weight(img)
    out = f + w[..., None] * (target - YEL)
    return np.clip(out, 0, 255).astype(np.uint8)

def recolor_shaded(img, target, vref):
    """For pre-lit thumbnails: keep the shading (value) of the yellow."""
    f = img.astype(np.float32)
    w = np.clip(yellow_weight(img) * 1.4, 0, 1)
    v = cv2.cvtColor(img, cv2.COLOR_BGR2HSV)[..., 2].astype(np.float32)
    shade = (v / vref)[..., None]
    col = np.clip(target * shade, 0, 255)
    return np.clip(f * (1 - w[..., None]) + col * w[..., None], 0, 255).astype(np.uint8)

truck = cv2.imread('ex_truck_common001.png')
wheel = cv2.imread('ex_wheel_common002.png')
ys = truck[yellow_weight(truck) > 0.95]
print('truck yellow BGR', ys.mean(0).round(1))
YEL = ys.mean(0).astype(np.float32)

# wheel faces: concentric circles in UV (2048 px); radii from wheel.obj (uv radius per 3D radius)
def ring_radii():
    V=[];VT=[];F=[]
    for line in open('wheel.obj'):
        p=line.split()
        if not p: continue
        if p[0]=='v': V.append([float(x) for x in p[1:4]])
        elif p[0]=='vt': VT.append([float(x) for x in p[1:3]])
        elif p[0]=='f': F.append([tuple(int(i) if i else 0 for i in q.split('/')) for q in p[1:]])
    V=np.array(V);VT=np.array(VT)
    R=np.sqrt(V[:,1]**2+V[:,2]**2); R/=R.max()
    out={}
    for name,(cx,cy) in {'right':(742/1024,1-256/1024),'left':(282/1024,1-537/1024)}.items():
        pairs=[]
        for f in F:
            for a in f:
                uv=VT[a[1]-1]; d=np.hypot(uv[0]-cx,uv[1]-cy)
                if d<0.26: pairs.append((R[a[0]-1], d))
        pairs=np.array(sorted(set(pairs)))
        # refine the centre: least squares over the outer rim vertices
        out[name]=(cx,cy,pairs)
    return out
RR = ring_radii()
def uvr(pairs, r):
    # median uv radius of vertices with 3D radius near r
    sel = pairs[np.abs(pairs[:,0]-r) < 0.03]
    if len(sel) == 0: return float(np.interp(r, pairs[:,0], pairs[:,1]))
    return float(np.median(sel[:,1]))

def wheel_tex(main, accent):
    img = recolor_flat(wheel, bgr(main))
    H = img.shape[0]
    w = yellow_weight(wheel)
    acc = recolor_flat(wheel, bgr(accent))
    hub = recolor_flat(wheel, bgr(main) * 0.78)
    m_acc = np.zeros(img.shape[:2], np.float32); m_hub = np.zeros_like(m_acc)
    for name, (cx, cy, pairs) in RR.items():
        c = (int(round(cx * H * 16)), int(round((1 - cy) * H * 16)))
        r1, r2 = uvr(pairs, 0.56), uvr(pairs, 0.74)
        cv2.circle(m_acc, c, int(r2 * H * 16), 1.0, -1, cv2.LINE_AA, 4)
        cv2.circle(m_acc, c, int(r1 * H * 16), 0.0, -1, cv2.LINE_AA, 4)
        cv2.circle(m_hub, c, int(r1 * H * 16), 1.0, -1, cv2.LINE_AA, 4)
    m_acc *= w; m_hub *= w
    out = img.astype(np.float32)
    out = out * (1 - m_acc[..., None]) + acc * m_acc[..., None]
    out = out * (1 - m_hub[..., None]) + hub * m_hub[..., None]
    return np.clip(out, 0, 255).astype(np.uint8)

tt = cv2.imread('thumb_common_trucks_001.png', cv2.IMREAD_UNCHANGED)
wt = cv2.imread('thumb_wheel_colour001.png', cv2.IMREAD_UNCHANGED)
def thumb_truck(col):
    out = tt.copy(); out[..., :3] = recolor_shaded(tt[..., :3], bgr(col), 222.0); return out
def thumb_wheel(main, accent):
    out = wt.copy()
    v = cv2.cvtColor(wt[..., :3], cv2.COLOR_BGR2HSV)[..., 2].astype(np.float32)
    shade = np.clip(v / 239.0, 0.55, 1.08)[..., None]
    a = wt[..., 3]
    ys, xs = np.nonzero(a > 128)
    cx, cy = (xs.min() + xs.max()) / 2.0, (ys.min() + ys.max()) / 2.0
    R = (xs.max() - xs.min() + 1) / 2.0
    def disc(r):
        m = np.zeros(a.shape, np.float32)
        cv2.circle(m, (int(cx * 16), int(cy * 16)), int(R * r * 16), 1.0, -1, cv2.LINE_AA, 4)
        return m
    yw = np.clip(yellow_weight(wt[..., :3]) * 1.6, 0, 1)
    ure = np.maximum(yw, disc(1.2) - disc(0.47))          # urethane: everything outside the bearing
    ring = (disc(0.74) - disc(0.56)) * ure
    hub = (disc(0.56)) * ure
    col = bgr(main) * (1 - ring[..., None]) + bgr(accent) * ring[..., None]
    col = col * (1 - 0.22 * hub[..., None])
    f = wt[..., :3].astype(np.float32)
    out[..., :3] = np.clip(f * (1 - ure[..., None]) + col * shade * ure[..., None], 0, 255).astype(np.uint8)
    return out

thumbs_t, thumbs_w = [], []
for i, (slug, name, wmain, wacc, hanger) in enumerate(P):
    t = recolor_flat(truck, bgr(hanger))
    cv2.imwrite('out/board_truck_%02d.jpg' % i, cv2.resize(t, (S, S), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
    w = wheel_tex(wmain, wacc)
    cv2.imwrite('out/board_wheel_%02d.jpg' % i, cv2.resize(w, (S, S), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
    thumbs_t.append(thumb_truck(hanger)); thumbs_w.append(thumb_wheel(wmain, wacc))
np.save('out/thumbs_tw.npy', np.stack([np.stack(thumbs_t), np.stack(thumbs_w)]))
print('done')
