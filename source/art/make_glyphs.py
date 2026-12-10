# Draws the controller / keyboard button prompts for DeckSplash Revival in the style of the game's own Xbox glyphs.
# Output: res/glyph_<style>_<button>.png at 4x the game's glyph size (the mod creates the sprites at 400 pixels per unit,
# so they lay out exactly like the 1x originals but stay sharp at high resolutions).
import os, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'res')
FONTS = sys.argv[1] if len(sys.argv) > 1 else '/tmp/claude-0/s/326062466323/scratchpad'
BOLD = os.path.join(FONTS, 'font_Days_Sans_Black.ttf')        # the game's chunky caps font
COND = os.path.join(FONTS, 'font_ACCIDENTALPRESIDENCY.ttf')   # condensed caps (like LB / RB on the originals)
OUTS = 4          # output scale vs the game's 1x glyphs
SS = 4            # supersampling while drawing
K = OUTS * SS     # drawing units per 1x pixel

def font(path, px):
    return ImageFont.truetype(path, max(1, int(round(px * K))))

def canvas(w, h):
    return Image.new('RGBA', (int(w * K), int(h * K)), (0, 0, 0, 0))

def finish(im, name):
    w, h = im.size
    im = im.resize((w // SS, h // SS), Image.LANCZOS)
    im.save(os.path.join(OUT, 'glyph_' + name + '.png'))
    return im

def shadow(im, off=0.6, blur=0.6, alpha=110):
    # soft drop shadow under the shape, like the originals
    a = im.split()[3]
    sh = Image.new('RGBA', im.size, (0, 0, 0, 0))
    sh.putalpha(a.point(lambda v: v * alpha // 255))
    sh = sh.filter(ImageFilter.GaussianBlur(blur * K))
    base = Image.new('RGBA', im.size, (0, 0, 0, 0))
    base.alpha_composite(sh, (0, int(off * K)))
    base.alpha_composite(im)
    return base

def text_center(d, box, s, f, fill, stroke=0, stroke_fill=None):
    x0, y0, x1, y1 = box
    l, t, r, b = d.textbbox((0, 0), s, font=f, stroke_width=stroke)
    x = (x0 + x1) / 2 - (l + r) / 2
    y = (y0 + y1) / 2 - (t + b) / 2
    d.text((x, y), s, font=f, fill=fill, stroke_width=stroke, stroke_fill=stroke_fill)

# ---------------- round face buttons (28 x 29) ----------------
def face(name, w, h, fill, draw_symbol):
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    cx, cy = w * K / 2, (h - 0.8) * K / 2
    r = (min(w, h - 0.8) / 2 - 0.4) * K
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(255, 255, 255, 255))           # white ring
    ri = r - 1.7 * K
    d.ellipse((cx - ri, cy - ri, cx + ri, cy + ri), fill=fill)
    draw_symbol(d, cx, cy, ri)
    return finish(shadow(im), name)

def ps_cross(col):
    def f(d, cx, cy, r):
        s = r * 0.48; wdt = int(r * 0.30)
        d.line((cx - s, cy - s, cx + s, cy + s), fill=col, width=wdt)
        d.line((cx - s, cy + s, cx + s, cy - s), fill=col, width=wdt)
    return f

def ps_circle(col):
    def f(d, cx, cy, r):
        s = r * 0.50; wdt = int(r * 0.24)
        d.ellipse((cx - s, cy - s, cx + s, cy + s), outline=col, width=wdt)
    return f

def ps_square(col):
    def f(d, cx, cy, r):
        s = r * 0.44; wdt = int(r * 0.22)
        d.rectangle((cx - s, cy - s, cx + s, cy + s), outline=col, width=wdt)
    return f

def ps_triangle(col):
    def f(d, cx, cy, r):
        s = r * 0.56; wdt = int(r * 0.22)
        pts = [(cx, cy - s * 0.95), (cx + s * 0.95, cy + s * 0.62), (cx - s * 0.95, cy + s * 0.62)]
        d.line(pts + [pts[0], pts[1]], fill=col, width=wdt, joint='curve')
    return f

def letter(ch, col, outline):
    def f(d, cx, cy, r):
        fo = font(BOLD, r / K * 1.25)
        text_center(d, (cx - r, cy - r, cx + r, cy + r), ch, fo, col, stroke=int(0.5 * K), stroke_fill=outline)
    return f

# ---------------- pills (LB / RB 53 x 33, View 50 x 26) ----------------
def pill(name, w, h, label, minus=False, small=False):
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    pad = 1.2 * K
    box = (pad, pad, w * K - pad, (h - 1.0) * K - pad)
    rad = (box[3] - box[1]) / 2
    d.rounded_rectangle(box, radius=rad, fill=(15, 15, 15, 255))                       # dark outline
    inner = (box[0] + 1.6 * K, box[1] + 1.6 * K, box[2] - 1.6 * K, box[3] - 1.6 * K)
    d.rounded_rectangle(inner, radius=rad - 1.6 * K, fill=(255, 255, 255, 255))
    if minus:
        cx, cy = (inner[0] + inner[2]) / 2, (inner[1] + inner[3]) / 2
        s = (inner[3] - inner[1]) * 0.28
        d.rounded_rectangle((cx - s * 1.3, cy - s * 0.28, cx + s * 1.3, cy + s * 0.28), radius=s * 0.2, fill=(20, 20, 20, 255))
    else:
        fo = font(COND, (h * (0.42 if small else 0.62)))
        text_center(d, inner, label, fo, (15, 15, 15, 255))
    return finish(shadow(im, 0.8, 0.8, 90), name)

# ---------------- keyboard keys ----------------
def keycap(name, label, h=29, minw=None, size=None):
    fo = font(COND, size if size else h * 0.55)
    tmp = ImageDraw.Draw(canvas(1, 1))
    l, t, r, b = tmp.textbbox((0, 0), label, font=fo)
    tw = (r - l) / K
    w = max(minw if minw else h - 1, tw + 12)
    im = canvas(w, h)
    d = ImageDraw.Draw(im)
    o = 0.9 * K
    body = (o, o, w * K - o, (h - 1.0) * K - o)
    rad = 5.0 * K
    d.rounded_rectangle(body, radius=rad, fill=(20, 20, 24, 255))                       # outline
    b1 = (body[0] + 1.4 * K, body[1] + 1.4 * K, body[2] - 1.4 * K, body[3] - 1.4 * K)
    d.rounded_rectangle(b1, radius=rad - 1.4 * K, fill=(150, 152, 164, 255))            # key side (darker)
    top = (b1[0], b1[1], b1[2], b1[3] - 3.2 * K)
    d.rounded_rectangle(top, radius=rad - 1.6 * K, fill=(248, 248, 250, 255))           # key top
    hl = (top[0] + 1.2 * K, top[1] + 1.0 * K, top[2] - 1.2 * K, top[1] + (top[3] - top[1]) * 0.45)
    d.rounded_rectangle(hl, radius=rad - 2.4 * K, fill=(255, 255, 255, 255))
    text_center(d, (top[0], top[1] + 0.2 * K, top[2], top[3]), label, fo, (24, 24, 28, 255))
    return finish(shadow(im, 0.7, 0.7, 90), name)

def main():
    os.makedirs(OUT, exist_ok=True)
    dark = (38, 38, 44, 255)
    # PlayStation: dark buttons with the four coloured symbols
    face('ps_a', 28, 29, dark, ps_cross((124, 178, 255, 255)))
    face('ps_b', 28, 29, dark, ps_circle((255, 98, 110, 255)))
    face('ps_x', 28, 29, dark, ps_square((246, 140, 214, 255)))
    face('ps_y', 27, 28, dark, ps_triangle((64, 222, 168, 255)))
    pill('ps_lb', 53, 33, 'L1'); pill('ps_rb', 53, 33, 'R1')
    pill('ps_view', 50, 26, 'SHARE', small=True)
    # Nintendo Switch Pro: InControl maps by position, so the bottom button (B) is Action1
    face('nx_a', 28, 29, dark, letter('B', (255, 255, 255, 255), (0, 0, 0, 120)))
    face('nx_b', 28, 29, dark, letter('A', (255, 255, 255, 255), (0, 0, 0, 120)))
    face('nx_x', 28, 29, dark, letter('Y', (255, 255, 255, 255), (0, 0, 0, 120)))
    face('nx_y', 27, 28, dark, letter('X', (255, 255, 255, 255), (0, 0, 0, 120)))
    pill('nx_lb', 53, 33, 'L'); pill('nx_rb', 53, 33, 'R')
    pill('nx_view', 50, 26, '', minus=True)
    # Keyboard: the keys DeckSplash Revival binds for the menus
    keycap('kb_a', 'ENTER')
    keycap('kb_b', 'ESC')
    keycap('kb_x', 'R')
    keycap('kb_y', 'Y')
    keycap('kb_lb', 'Q', h=29)
    keycap('kb_rb', 'E', h=29)
    keycap('kb_view', 'R')
    print('glyphs written to', os.path.abspath(OUT))

if __name__ == '__main__':
    main()

def note_icon():
    # two beamed eighth notes, white on transparent (tinted in game)
    S = 128 * SS
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    u = S / 128.0
    def head(cx, cy):
        d.ellipse((cx - 17 * u, cy - 12 * u, cx + 17 * u, cy + 12 * u), fill=(255, 255, 255, 255))
    head(36 * u, 98 * u); head(96 * u, 86 * u)
    d.rectangle((47 * u, 26 * u, 56 * u, 98 * u), fill=(255, 255, 255, 255))
    d.rectangle((107 * u, 14 * u, 116 * u, 86 * u), fill=(255, 255, 255, 255))
    d.polygon([(47 * u, 26 * u), (116 * u, 12 * u), (116 * u, 34 * u), (47 * u, 48 * u)], fill=(255, 255, 255, 255))
    im = im.resize((128, 128), Image.LANCZOS)
    im.save(os.path.join(OUT, 'ui_note.png'))

note_icon()
