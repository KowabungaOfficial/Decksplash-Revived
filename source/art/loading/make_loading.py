"""Loading pictures for the custom maps, in the layout of the game's own arena loading pictures: orange band with the
map's name in the game's title font, the slanted picture panel (a render of the map) between thin white strokes,
blue below. Template: the game's Plaza loading picture (only its frame is kept)."""
import numpy as np, cv2
from PIL import Image, ImageDraw, ImageFont, ImageFilter

TEMPLATE = '/home/claude/work/loading/Arena_Plaza.png'
FONT = '/home/claude/work/fonts/font_Sweeper_Slanted.ttf'
OUT = '/home/claude/build/res/'
MAPS = [('lagoon', 'Coral Lagoon'), ('sandcastle', 'Sandcastle'), ('courtyard', 'Pool Courtyard'), ('orrery', 'Orrery'),
        ('gearworks', 'Gearworks'), ('bedroom', "Painter's Bedroom"), ('moon', 'Lunar Bowls'),
        ('strip', 'The Strip'), ('prism', 'Prism'), ('trinity', 'Trinity')]
import sys
if len(sys.argv) > 1: MAPS = [m for m in MAPS if m[0] in sys.argv[1:]]

tpl = np.array(Image.open(TEMPLATE).convert('RGB')).astype(np.float32)
H, W = tpl.shape[:2]
# the two white strokes: find them per column, fit straight lines
wh = (tpl.min(axis=2) > 225)
top_pts, bot_pts = [], []
for x in range(0, W, 16):
    col = np.nonzero(wh[:, x])[0]
    et, eb = 247 - 0.05625 * x, 918 - 0.0562 * x          # where the strokes roughly are (measured)
    t = col[np.abs(col - et) < 14]; b = col[np.abs(col - eb) < 14]
    if len(t): top_pts.append((x, t.mean()))
    if len(b): bot_pts.append((x, b.mean()))
tp = np.polyfit(*np.array(top_pts).T, 1); bp = np.polyfit(*np.array(bot_pts).T, 1)
print('top stroke y = %.4f x + %.1f   bottom stroke y = %.4f x + %.1f' % (tp[0], tp[1], bp[0], bp[1]))
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
ytop = tp[0] * xx + tp[1]; ybot = bp[0] * xx + bp[1]
# panel interior (soft by half a pixel), and the band above the top stroke
inside = np.clip(yy - (ytop + 2.2), 0, 1) * np.clip((ybot - 2.2) - yy, 0, 1)
band = np.clip((ytop - 3.0) - yy, 0, 1)
ORANGE = np.array([255, 166, 0], np.float32)

def grade(img):
    """Punchier, game-like colour: a touch more contrast and saturation, and a soft vignette."""
    f = img.astype(np.float32) / 255
    f = np.clip((f - 0.5) * 1.08 + 0.5, 0, 1)
    hsv = cv2.cvtColor((f * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
    hsv[..., 1] = np.clip(hsv[..., 1] * 1.15, 0, 255)
    f = cv2.cvtColor(hsv.astype(np.uint8), cv2.COLOR_HSV2RGB).astype(np.float32) / 255
    h, w = f.shape[:2]
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    v = 1 - 0.22 * (((x - w / 2) / (w / 2)) ** 2 + ((y - h / 2) / (h / 1.2)) ** 2)
    return np.clip(f * v[..., None], 0, 1) * 255

def title(canvas, text):
    """White brush capitals with a black outline and a dropped black shadow, sized to stay clear of the slant."""
    text = text.upper()
    size = 124
    while True:
        f = ImageFont.truetype(FONT, size)
        x0, y0, x1, y1 = f.getbbox(text)
        right = 42 + (x1 - x0)
        clearance = (tp[0] * right + tp[1]) - (172 + 12)
        if clearance > 8 or size < 70: break
        size -= 4
    S = 2                                      # draw at 2x for clean edges
    w, h = W * S, 260 * S
    fs = ImageFont.truetype(FONT, size * S)
    bx, by = 42 * S - x0 * S, (172 - y1) * S    # baseline so the letters end around y=172 like the stock title
    def layer(dx, dy, stroke, fill):
        im = Image.new('L', (w, h), 0)
        ImageDraw.Draw(im).text((bx + dx * S, by + dy * S), text, font=fs, fill=255 if fill else 0, stroke_width=stroke * S, stroke_fill=255)
        return np.array(im).astype(np.float32) / 255
    shadow = layer(-3, 9, 7, True)
    outline = layer(0, 0, 6, True)
    white = layer(0, 0, 0, True)
    # brushy edge: nibble the white with a little noise along its border
    rng = np.random.default_rng(len(text))
    n = cv2.GaussianBlur(rng.random((h, w)).astype(np.float32), (0, 0), 1.6 * S)
    edge = cv2.GaussianBlur(white, (0, 0), 1.2 * S)
    white = np.clip(white - (1 - edge) * (n > 0.52) * 1.5, 0, 1)
    def down(a): return cv2.resize(a, (W, 260), interpolation=cv2.INTER_AREA)
    shadow, outline, white = down(shadow), down(outline), down(white)
    reg = canvas[:260]
    reg[:] = reg * (1 - shadow[..., None] * 0.85)
    reg[:] = reg * (1 - outline[..., None])
    reg[:] = reg * (1 - white[..., None]) + 255 * white[..., None]
    return size

for key, name in MAPS:
    shot = np.array(Image.open('/home/claude/preview/shots/load_%s_0.png' % key).convert('RGB').resize((W, 820), Image.LANCZOS)).astype(np.float32)
    shot = grade(shot)
    pic = np.zeros_like(tpl); pic[120:940] = shot
    out = tpl.copy()
    out = out * (1 - band[..., None]) + ORANGE * band[..., None]            # the old title goes
    out = out * (1 - inside[..., None]) + pic * inside[..., None]
    sz = title(out, name)
    img = Image.fromarray(np.clip(out, 0, 255).astype(np.uint8))
    fn = OUT + 'loading_' + key + '.jpg'
    img.save(fn, quality=88)
    img.resize((640, 360), Image.LANCZOS).save('/home/claude/work/loading/small_' + key + '.png')
    print(name, 'title size', sz, '->', fn)
