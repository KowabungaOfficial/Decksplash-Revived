"""1.9.2 truck and wheel textures: the wheel faces get each deck's design (both faces), the trucks a hanger graphic
and coloured bushings; plus their thumbnails."""
import sys, os; sys.path.insert(0, '/home/claude/work/boards'); sys.path.insert(0, '/home/claude/work/boards/design')
src = open('/home/claude/work/boards/build_tw.py').read()
src = src[:src.index("thumbs_t, thumbs_w = [], []")]
src = src.replace("S = int(sys.argv[1]) if len(sys.argv) > 1 else 1024", "S = 1024")
exec(src)
import wheels as WD

WS = wheel.shape[0]          # the stock wheel map size (2048)
def face_maps(cx, cy, pairs):
    """remap tables from the wheel texture (WS px) into the 768 px face design, and the face mask."""
    r_grid = np.linspace(0.41, 1.0, 200)
    uvpx = np.array([uvr(pairs, r) for r in r_grid]) * WS
    uvpx = np.maximum.accumulate(uvpx)
    ys, xs = np.mgrid[0:WS, 0:WS].astype(np.float32)
    px, py = cx * WS, (1 - cy) * WS
    d = np.hypot(xs - px, ys - py); th = np.arctan2(ys - py, xs - px)
    r3 = np.interp(d, uvpx, r_grid)
    mapx = (WD.C + r3 * WD.R * np.cos(th)).astype(np.float32)
    mapy = (WD.C + r3 * WD.R * np.sin(th)).astype(np.float32)
    mask = ((d >= uvpx[0] - 1) & (d <= uvpx[-1] + 1.5)).astype(np.float32)
    return mapx, mapy, mask

MAPS = [face_maps(cx, cy, pairs) for name, (cx, cy, pairs) in RR.items()]

def wheel_tex2(i, main):
    img = recolor_flat(wheel, bgr(main)).astype(np.float32)
    f = WD.face(i)
    w = yellow_weight(wheel)                          # only the urethane (not the bearings)
    for mapx, mapy, mask in MAPS:
        lay = cv2.remap(f, mapx, mapy, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=(0, 0, 0, 0)).astype(np.float32)
        al = (lay[..., 3] / 255.0) * mask * np.clip(w * 1.3, 0, 1)
        img = img * (1 - al[..., None]) + lay[..., :3] * al[..., None]
    return np.clip(img, 0, 255).astype(np.uint8)

TS = truck.shape[0]
dark = (cv2.cvtColor(truck, cv2.COLOR_BGR2HSV)[..., 2] < 80).astype(np.float32)
def truck_tex2(i, hanger_col, accent, bush):
    img = recolor_flat(truck, bgr(hanger_col)).astype(np.float32)
    sc = TS / 1024.0
    g = WD.hanger(i, hanger_col, accent)
    g = cv2.resize(g, (int(WD.HW * sc), int(WD.HH * sc)), interpolation=cv2.INTER_AREA).astype(np.float32)
    x0, y0 = int(10 * sc), int(515 * sc)
    yw = yellow_weight(truck)
    region = img[y0:y0 + g.shape[0], x0:x0 + g.shape[1]]
    al = g[..., 3:4] / 255.0 * np.clip(yw[y0:y0 + g.shape[0], x0:x0 + g.shape[1]] * 1.3, 0, 1)[..., None]
    img[y0:y0 + g.shape[0], x0:x0 + g.shape[1]] = region * (1 - al) + g[..., :3] * al
    # bushings (the dark parts) in the deck's colour, keeping their shading
    v = cv2.cvtColor(truck, cv2.COLOR_BGR2HSV)[..., 2].astype(np.float32)[..., None] / 60.0
    bcol = np.array(bgr(bush), np.float32) * np.clip(v, 0.45, 1.2)
    img = img * (1 - dark[..., None]) + bcol * dark[..., None]
    return np.clip(img, 0, 255).astype(np.uint8)

def thumb_wheel2(i, main):
    out = wt.copy()
    a = wt[..., 3]
    ys, xs = np.nonzero(a > 128)
    cx, cy = (xs.min() + xs.max()) / 2.0, (ys.min() + ys.max()) / 2.0
    Rt = (xs.max() - xs.min() + 1) / 2.0
    f = WD.face(i)
    yy, xx = np.mgrid[0:wt.shape[0], 0:wt.shape[1]].astype(np.float32)
    d = np.hypot(xx - cx, yy - cy) / Rt
    th = np.arctan2(yy - cy, xx - cx)
    mapx = (WD.C + d * WD.R * np.cos(th)).astype(np.float32); mapy = (WD.C + d * WD.R * np.sin(th)).astype(np.float32)
    lay = cv2.remap(cv2.resize(f, (768, 768)), mapx, mapy, cv2.INTER_AREA if False else cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT).astype(np.float32)
    v = cv2.cvtColor(wt[..., :3], cv2.COLOR_BGR2HSV)[..., 2].astype(np.float32)
    shade = np.clip(v / 239.0, 0.55, 1.08)[..., None]
    ure = ((d > 0.47) & (a > 0)).astype(np.float32)[..., None] * (lay[..., 3:4] / 255.0)
    col = lay[..., :3] * shade
    out[..., :3] = np.clip(wt[..., :3] * (1 - ure) + col * ure, 0, 255).astype(np.uint8)
    return out

def thumb_truck2(col, bush):
    out = thumb_truck(col)
    v = cv2.cvtColor(tt[..., :3], cv2.COLOR_BGR2HSV)[..., 2]
    m = ((v < 80) & (tt[..., 3] > 128)).astype(np.float32)[..., None]
    out[..., :3] = np.clip(out[..., :3] * (1 - m) + np.array(bgr(bush), np.float32) * np.clip(v[..., None] / 60.0, 0.45, 1.2) * m, 0, 255).astype(np.uint8)
    return out

BUSH = ["#ffffff", "#f47b20", "#5aa34a", "#ffc61a", "#f5f0e8", "#f0e8cd", "#ffd21f", "#f2c14e", "#b7f21f", "#7cf01e", "#ffcc1a", "#ffffff",
        "#2a6df0", "#7cf03c", "#ffffff", "#f48c3c", "#8b7d55", "#e8c084", "#c4c8d2", "#961010", "#28a2de", "#f0dc28", "#f6b61e", "#e650c8", "#e9c25a"]
if __name__ == '__main__':
    os.makedirs('out2', exist_ok=True)
    thumbs_t, thumbs_w = [], []
    for i, (slug, name, wmain, wacc, hanger) in enumerate(P):
        t = truck_tex2(i, hanger, wacc, hexc_rgb(BUSH[i]) if False else tuple(int(BUSH[i][k:k + 2], 16) for k in (1, 3, 5)))
        cv2.imwrite('out2/board_truck_%02d.jpg' % i, cv2.resize(t, (S, S), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
        w = wheel_tex2(i, wmain)
        cv2.imwrite('out2/board_wheel_%02d.jpg' % i, cv2.resize(w, (S, S), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_JPEG_QUALITY, 90])
        thumbs_t.append(thumb_truck2(hanger, tuple(int(BUSH[i][k:k + 2], 16) for k in (1, 3, 5))))
        thumbs_w.append(thumb_wheel2(i, wmain))
        print('tw', i, flush=True)
    np.save('out2/thumbs_tw.npy', np.stack([np.stack(thumbs_t), np.stack(thumbs_w)]))
