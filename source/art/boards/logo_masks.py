import cv2, numpy as np
def hsv_of(im): return cv2.cvtColor(im, cv2.COLOR_BGR2HSV).astype(int)
def biggest(m, n=1, min_area=30):
    k, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    order = sorted(range(1, k), key=lambda j: -st[j, cv2.CC_STAT_AREA])
    out = np.zeros_like(m)
    for j in order[:n]:
        if st[j, cv2.CC_STAT_AREA] >= min_area: out[lab == j] = 255
    return out
def region(shape, box):
    m = np.zeros(shape[:2], np.uint8); x0, y0, x1, y1 = box; m[y0:y1, x0:x1] = 255; return m

def mask_for(i, im):
    h, w = im.shape[:2]; s = hsv_of(im)
    if i == 0:      # the four-pane window logo with its glow and cracks (bright pixels only, the grunge stays)
        b = (((s[..., 2] > 150) & ((s[..., 1] > 70) | (s[..., 2] > 225))) * 255).astype(np.uint8) & region(im.shape, (4, 334, w - 4, 553))
        b = cv2.morphologyEx(b, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
        return cv2.dilate(b, np.ones((9, 9), np.uint8))
    if i == 1:      # four coloured squares: the whole block (white background around it)
        return region(im.shape, (56, 234, 221, 399))
    if i == 3:      # golden arches
        m = (((s[..., 0] > 12) & (s[..., 0] < 42) & (s[..., 1] > 100) & (s[..., 2] > 140)) * 255).astype(np.uint8) & region(im.shape, (40, 190, 232, 318))
        m = biggest(m, 1, 500)
        return cv2.dilate(m, np.ones((9, 9), np.uint8))
    if i == 9:      # claw M at the top, and the claw M on each can
        g = (((s[..., 0] > 22) & (s[..., 0] < 90) & (s[..., 1] > 80) & (s[..., 2] > 70)) * 255).astype(np.uint8)
        top = biggest(g & region(im.shape, (50, 186, 240, 336)), 3, 150)
        cans = (g & (region(im.shape, (40, 628, 98, 700)) | region(im.shape, (196, 590, 244, 676))))
        return cv2.dilate(top, np.ones((9, 9), np.uint8)) | cv2.dilate(cans, np.ones((5, 5), np.uint8))
    if i == 12:     # P/S symbol (navy with a white rim)
        return region(im.shape, (54, 200, 208, 320))
    if i == 13:     # green sphere with the X
        g = (((s[..., 0] > 30) & (s[..., 0] < 90) & (s[..., 1] > 100) & (s[..., 2] > 120)) * 255).astype(np.uint8)
        g = cv2.morphologyEx(g & region(im.shape, (60, 140, 190, 268)), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        m = biggest(g, 4, 150)
        (cx, cy), r = cv2.minEnclosingCircle(np.argwhere(m > 0)[:, ::-1].astype(np.float32))
        out = np.zeros_like(m); cv2.circle(out, (int(round(cx)), int(round(cy))), int(r + 5), 255, -1)
        return out
    if i == 18:     # dragon emblem
        m = ((s[..., 2] > 120) * 255).astype(np.uint8) & region(im.shape, (88, 128, 168, 226))
        m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
        m = biggest(m, 1, 100)
        return cv2.dilate(m, np.ones((7, 7), np.uint8))
    if i == 14:     # the (R) mark: a small white glyph, separate from the white racetrack border around the name
        wht = (((s[..., 1] < 90) & (s[..., 2] > 150)) * 255).astype(np.uint8) & region(im.shape, (208, 252, 246, 296))
        k, lab, st, _ = cv2.connectedComponentsWithStats(wht, 8)
        out = np.zeros_like(wht)
        for j in range(1, k):
            x, y, ww, hh, area = st[j]
            if area < 120 and ww < 18 and hh < 18 and x > 212: out[lab == j] = 255
        return cv2.dilate(out, np.ones((7, 7), np.uint8))
    return None
