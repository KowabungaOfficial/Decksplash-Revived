"""Drawing kit for the 1.9.2 grip tapes, wheel faces and truck graphics (cairo, antialiased)."""
import math, numpy as np, cairocffi as cairo, cv2
from PIL import Image, ImageDraw, ImageFont

FONTS = "/home/claude/work/fonts/"
F = {
    "title": FONTS + "font_Sweeper_Slanted.ttf", "title2": FONTS + "font_Sweeper.ttf",
    "graffiti": FONTS + "font_Sprite_Graffiti.ttf", "black": FONTS + "font_Days_Sans_Black.ttf",
    "aero": FONTS + "font_Aero.ttf", "tofino": FONTS + "font_Tofino_Medium.ttf", "robot": FONTS + "font_mrrobot.ttf",
    "president": FONTS + "font_ACCIDENTALPRESIDENCY.ttf",
    "serif": "/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf", "sans": "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
}

def hexc(h):
    h = h.lstrip("#")
    if len(h) == 3: h = "".join(ch * 2 for ch in h)
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))

class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h)
        self.c = cairo.Context(self.s)
        self.c.set_line_join(cairo.LINE_JOIN_ROUND); self.c.set_line_cap(cairo.LINE_CAP_ROUND)

    def rgba(self):
        self.s.flush()
        a = np.frombuffer(self.s.get_data(), np.uint8).reshape(self.h, self.s.get_stride() // 4, 4)[:, :self.w].astype(np.float32)
        al = a[..., 3:4] / 255.0
        rgb = np.where(al > 0, a[..., :3] / np.maximum(al, 1e-6), 0)          # un-premultiply (BGR order)
        return np.concatenate([np.clip(rgb, 0, 255), a[..., 3:4]], 2).astype(np.uint8)

    # ---- basics ----
    def col(self, c, a=1.0):
        if isinstance(c, str): c = hexc(c)
        self.c.set_source_rgba(c[0], c[1], c[2], a)
    def fill(self, c, a=1.0): self.col(c, a); self.c.paint()
    def rect(self, x, y, w, h, c, a=1.0): self.col(c, a); self.c.rectangle(x, y, w, h); self.c.fill()
    def circle(self, x, y, r, c, a=1.0): self.col(c, a); self.c.arc(x, y, r, 0, 2 * math.pi); self.c.fill()
    def ring(self, x, y, r, width, c, a=1.0):
        self.col(c, a); self.c.set_line_width(width); self.c.arc(x, y, r, 0, 2 * math.pi); self.c.stroke()
    def poly(self, pts, c, a=1.0, close=True):
        self.col(c, a); self.c.move_to(*pts[0])
        for p in pts[1:]: self.c.line_to(*p)
        if close: self.c.close_path()
        self.c.fill()
    def line(self, pts, c, width, a=1.0):
        self.col(c, a); self.c.set_line_width(width); self.c.move_to(*pts[0])
        for p in pts[1:]: self.c.line_to(*p)
        self.c.stroke()
    def smooth(self, pts, c, a=1.0):
        """Closed smooth blob through the points (Catmull-Rom)."""
        n = len(pts); self.col(c, a); self.c.move_to(*pts[0])
        for i in range(n):
            p0, p1, p2, p3 = pts[i - 1], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
            self.c.curve_to(p1[0] + (p2[0] - p0[0]) / 6, p1[1] + (p2[1] - p0[1]) / 6, p2[0] - (p3[0] - p1[0]) / 6, p2[1] - (p3[1] - p1[1]) / 6, p2[0], p2[1])
        self.c.close_path(); self.c.fill()
    def gradient(self, stops, x0, y0, x1, y1):
        g = cairo.LinearGradient(x0, y0, x1, y1)
        for t, c in stops:
            cc = hexc(c) if isinstance(c, str) else c
            g.add_color_stop_rgb(t, *cc)
        self.c.set_source(g); self.c.paint()
    def radial(self, stops, x, y, r):
        g = cairo.RadialGradient(x, y, 0, x, y, r)
        for t, c, a in stops:
            cc = hexc(c) if isinstance(c, str) else c
            g.add_color_stop_rgba(t, cc[0], cc[1], cc[2], a)
        self.c.set_source(g); self.c.paint()
    def save(self): self.c.save()
    def restore(self): self.c.restore()
    def at(self, x, y, rot=0.0, scale=1.0):
        self.c.save(); self.c.translate(x, y); self.c.rotate(math.radians(rot)); self.c.scale(scale, scale)

# ---- motifs (drawn around the origin, size ~1) ----
def splat(cv, x, y, r, c, rng, a=1.0, drops=7, spikes=14):
    pts = []
    for k in range(spikes):
        ang = 2 * math.pi * k / spikes + rng.uniform(-0.15, 0.15)
        rr = r * (rng.uniform(0.7, 1.0) if k % 2 else rng.uniform(0.85, 1.35))
        pts.append((x + rr * math.cos(ang), y + rr * math.sin(ang)))
    cv.smooth(pts, c, a)
    for _ in range(drops):
        ang = rng.uniform(0, 2 * math.pi); d = r * rng.uniform(1.3, 2.2)
        cv.circle(x + d * math.cos(ang), y + d * math.sin(ang), r * rng.uniform(0.06, 0.18), c, a)

def drip_band(cv, y, h, c, rng, top=True, a=1.0, n=9):
    """A paint edge with drips running down (top=True) or up."""
    w = cv.w
    cv.col(c, a); cr = cv.c
    base = y
    cr.move_to(0, base if top else base)
    xs = np.linspace(0, w, n * 2 + 1)
    pts = [(0, y - (0 if top else 0))]
    sgn = 1 if top else -1
    for i, xv in enumerate(xs):
        dl = h * (rng.uniform(0.2, 1.0) if i % 2 else rng.uniform(0.0, 0.15))
        pts.append((xv, y + sgn * dl))
    if top: poly = [(0, 0)] + pts + [(w, 0)]
    else: poly = [(0, cv.h)] + pts + [(w, cv.h)]
    cv.poly(poly, c, a)
    for i in range(1, len(xs), 2):
        L = h * rng.uniform(0.5, 1.6)
        cv.circle(xs[i], y + sgn * L, rng.uniform(5, 10) * (w / 514), c, a)

def star(cv, x, y, r, c, n=5, inner=0.45, rot=-90, a=1.0):
    pts = []
    for k in range(2 * n):
        rr = r if k % 2 == 0 else r * inner
        ang = math.radians(rot) + math.pi * k / n
        pts.append((x + rr * math.cos(ang), y + rr * math.sin(ang)))
    cv.poly(pts, c, a)

def paw(cv, x, y, s, c, rot=0, a=1.0):
    cv.at(x, y, rot)
    cv.smooth([(0, -0.05 * s), (0.32 * s, 0.1 * s), (0.28 * s, 0.42 * s), (0, 0.5 * s), (-0.28 * s, 0.42 * s), (-0.32 * s, 0.1 * s)], c, a)
    for dx, dy, r in ((-0.38, -0.28, 0.13), (-0.13, -0.5, 0.14), (0.13, -0.5, 0.14), (0.38, -0.28, 0.13)):
        cv.circle(dx * s, dy * s, r * s, c, a)
    cv.restore()

def window4(cv, x, y, s, frame, pane, rot=0, a=1.0, crack=None):
    cv.at(x, y, rot)
    cv.rect(-s / 2, -s / 2, s, s, frame, a)
    g = s * 0.07; p = (s - 3 * g) / 2
    for i in range(2):
        for j in range(2):
            cv.rect(-s / 2 + g + i * (p + g), -s / 2 + g + j * (p + g), p, p, pane, a)
    if crack:
        for ang in (20, 95, 160, 230, 300):
            r1 = s * 0.55; aa = math.radians(ang)
            cv.line([(s * 0.08, -s * 0.05), (s * 0.08 + r1 * 0.5 * math.cos(aa) + s * 0.05, -s * 0.05 + r1 * 0.5 * math.sin(aa)), (s * 0.08 + r1 * math.cos(aa), -s * 0.05 + r1 * math.sin(aa))], crack, s * 0.025, a)
    cv.restore()

def nosign(cv, x, y, r, c, width=None, a=1.0):
    width = width or r * 0.22
    cv.ring(x, y, r - width / 2, width, c, a)
    d = (r - width / 2) * 0.7071
    cv.line([(x - d, y - d), (x + d, y + d)], c, width, a)

def bolt(cv, x, y, s, c, rot=0, a=1.0):
    cv.at(x, y, rot)
    cv.poly([(0.15 * s, -0.5 * s), (-0.25 * s, 0.05 * s), (0.02 * s, 0.05 * s), (-0.15 * s, 0.5 * s), (0.28 * s, -0.1 * s), (0.02 * s, -0.1 * s)], c, a)
    cv.restore()

def bean(cv, x, y, s, c, seam, rot=0, a=1.0):
    cv.at(x, y, rot)
    cv.smooth([(0, -0.5 * s), (0.3 * s, -0.3 * s), (0.34 * s, 0.1 * s), (0.18 * s, 0.45 * s), (-0.18 * s, 0.45 * s), (-0.34 * s, 0.1 * s), (-0.3 * s, -0.3 * s)], c, a)
    cv.col(seam, a); cv.c.set_line_width(0.07 * s); cv.c.move_to(0, -0.4 * s); cv.c.curve_to(0.1 * s, -0.1 * s, -0.1 * s, 0.1 * s, 0, 0.38 * s); cv.c.stroke()
    cv.restore()

def pear(cv, x, y, s, c, leaf=None, rot=0, a=1.0):
    cv.at(x, y, rot)
    cv.smooth([(0, -0.42 * s), (0.14 * s, -0.3 * s), (0.18 * s, -0.05 * s), (0.36 * s, 0.2 * s), (0.3 * s, 0.45 * s), (0, 0.52 * s), (-0.3 * s, 0.45 * s), (-0.36 * s, 0.2 * s), (-0.18 * s, -0.05 * s), (-0.14 * s, -0.3 * s)], c, a)
    cv.line([(0, -0.4 * s), (0.04 * s, -0.56 * s)], c, 0.06 * s, a)
    if leaf: cv.smooth([(0.05 * s, -0.5 * s), (0.22 * s, -0.62 * s), (0.36 * s, -0.56 * s), (0.2 * s, -0.46 * s)], leaf, a)
    cv.restore()

def palm(cv, x, y, s, c, a=1.0, lean=8):
    cv.at(x, y, 0)
    # trunk
    cv.poly([(-0.04 * s, 0), (0.04 * s, 0), (0.06 * s + math.sin(math.radians(lean)) * 0.9 * s, -0.9 * s), (0.0 + math.sin(math.radians(lean)) * 0.9 * s, -0.9 * s)], c, a)
    tx, ty = math.sin(math.radians(lean)) * 0.9 * s + 0.03 * s, -0.92 * s
    for ang in (-170, -140, -110, -70, -40, -10, 20):
        aa = math.radians(ang); L = 0.55 * s
        mx, my = tx + L * 0.55 * math.cos(aa), ty + L * 0.55 * math.sin(aa) - 0.12 * s
        ex, ey = tx + L * math.cos(aa), ty + L * math.sin(aa) + 0.12 * s
        cv.poly([(tx, ty), (mx, my - 0.05 * s), (ex, ey), (mx, my + 0.06 * s)], c, a)
    cv.restore()

def cactus(cv, x, y, s, c, a=1.0):
    w = 0.16 * s
    cv.at(x, y)
    cv.rect(-w / 2, -s, w, s, c, a); cv.circle(0, -s, w / 2, c, a)
    cv.rect(-w / 2 - 0.25 * s, -0.55 * s, 0.25 * s, w * 0.8, c, a); cv.rect(-w / 2 - 0.25 * s, -0.85 * s, w * 0.8, 0.32 * s, c, a); cv.circle(-w / 2 - 0.25 * s + w * 0.4, -0.85 * s, w * 0.4, c, a)
    cv.rect(w / 2, -0.4 * s, 0.22 * s, w * 0.8, c, a); cv.rect(w / 2 + 0.22 * s - w * 0.8, -0.7 * s, w * 0.8, 0.32 * s, c, a); cv.circle(w / 2 + 0.22 * s - w * 0.4, -0.7 * s, w * 0.4, c, a)
    cv.restore()

def footprint(cv, x, y, s, c, rot=0, a=1.0):
    """Three-toed dinosaur footprint."""
    cv.at(x, y, rot)
    cv.smooth([(0, 0.05 * s), (0.18 * s, 0.2 * s), (0.12 * s, 0.42 * s), (-0.12 * s, 0.42 * s), (-0.18 * s, 0.2 * s)], c, a)
    for ang, L in ((-115, 0.55), (-90, 0.65), (-65, 0.55)):
        aa = math.radians(ang)
        tip = (L * s * math.cos(aa), L * s * math.sin(aa) + 0.12 * s)
        cv.poly([(-0.07 * s, 0.12 * s), (tip[0], tip[1]), (0.07 * s, 0.12 * s)], c, a)
    cv.restore()

def hexagon(cv, x, y, r, c, width, a=1.0):
    pts = [(x + r * math.cos(math.radians(60 * k + 30)), y + r * math.sin(math.radians(60 * k + 30))) for k in range(6)]
    cv.line(pts + [pts[0]], c, width, a)

def flame(cv, x, y, w, h, c, a=1.0, rng=None):
    rng = rng or np.random.default_rng(1)
    pts = [(x - w / 2, y)]
    n = 5
    for k in range(n):
        t = (k + 0.5) / n
        pts.append((x - w / 2 + w * t, y - h * rng.uniform(0.55, 1.0)))
        pts.append((x - w / 2 + w * (k + 1) / n, y - h * rng.uniform(0.15, 0.35)))
    pts[-1] = (x + w / 2, y)
    cv.poly(pts, c, a)

def rune(cv, x, y, s, c, seed, width=None, a=1.0):
    """An invented angular glyph (not any real script)."""
    rng = np.random.default_rng(seed)
    width = width or s * 0.12
    cv.line([(x, y - s / 2), (x, y + s / 2)], c, width, a)
    for _ in range(int(rng.integers(1, 3))):
        y0 = y + rng.uniform(-0.45, 0.2) * s; d = 1 if rng.random() < 0.5 else -1
        cv.line([(x, y0), (x + d * 0.35 * s, y0 + rng.uniform(0.15, 0.35) * s)], c, width, a)
    if rng.random() < 0.5:
        cv.line([(x - 0.25 * s, y + 0.05 * s), (x + 0.25 * s, y - 0.12 * s)], c, width, a)

def text_layer(w, h, s, font, size, color, x, y, rot=0, outline=None, ow=0, anchor="mm", tracking=0, shadow=None, max_len=None):
    """Text drawn with PIL on its own RGBA layer (BGR order like the cairo layers). max_len: the longest the text may
    run (its width before rotating); bigger text is made smaller to fit."""
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    if max_len:
        f0 = ImageFont.truetype(F.get(font, font), size)
        tw = f0.getlength(s) + 2 * ow
        if tw > max_len:
            k = max_len / tw
            size = max(10, int(size * k)); ow = max(1, int(round(ow * k))) if ow else 0
    fnt = ImageFont.truetype(F.get(font, font), size)
    tmp = Image.new("RGBA", (int(size * (len(s) + 2) * 0.9) + 2 * ow + 20, int(size * 1.6) + 2 * ow + 20), (0, 0, 0, 0))
    d = ImageDraw.Draw(tmp)
    cx, cy = tmp.size[0] // 2, tmp.size[1] // 2
    if shadow: d.text((cx + shadow[0], cy + shadow[1]), s, font=fnt, fill=shadow[2], anchor="mm", stroke_width=ow, stroke_fill=shadow[2])
    d.text((cx, cy), s, font=fnt, fill=tuple(int(v) for v in color) + (255,), anchor="mm", stroke_width=ow, stroke_fill=(tuple(int(v) for v in outline) + (255,)) if outline else None)
    bb = tmp.getbbox()
    if bb: tmp = tmp.crop(bb)
    if rot: tmp = tmp.rotate(rot, expand=True, resample=Image.BICUBIC)
    img.alpha_composite(tmp, (int(x - tmp.size[0] / 2), int(y - tmp.size[1] / 2)))
    a = np.array(img)
    return np.concatenate([a[..., 2::-1], a[..., 3:4]], 2)   # RGBA -> BGRA

def over(base, layer):
    """Alpha-composite a BGRA layer over a BGR float image."""
    al = layer[..., 3:4].astype(np.float32) / 255.0
    return base * (1 - al) + layer[..., :3].astype(np.float32) * al

def rgb255(c):
    if isinstance(c, str): c = hexc(c)
    return tuple(int(round(v * 255)) for v in c)
