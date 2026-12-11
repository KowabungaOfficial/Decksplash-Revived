"""1.9.2 deck textures (1024^2): the deck art on the BOTTOM of the board (the side the trucks are on, like the
game's own decks), a grip tape designed for each deck on the TOP, the deck's edge left as wood. Thumbnails as before
(the art)."""
import sys, os; sys.path.insert(0, '/home/claude/work/boards'); sys.path.insert(0, '/home/claude/work/boards/design')
src = open('/home/claude/work/boards/build_decks.py').read().split("def build(i):")[0]
src = src.replace("only = [int(a) for a in sys.argv[1:]] or list(range(25))", "only = []")
exec(src)
import grips

def grit(img, seed, mask):
    """Grip tape: sand grain over the print (dark areas lift to the grey of the game's own grip tape)."""
    h, w = img.shape[:2]
    rng = np.random.default_rng(seed)
    n = cv2.GaussianBlur(rng.standard_normal((h, w)).astype(np.float32), (0, 0), 0.55)
    n /= max(n.std(), 1e-4)
    sp = (rng.random((h, w)) > 0.985).astype(np.float32)
    sp = cv2.GaussianBlur(sp, (0, 0), 0.5) * 3.0
    f = img.astype(np.float32)
    out = f * 0.86 + 20.0
    out = out + n[..., None] * 11.0 + sp[..., None] * 26.0
    out = out * (1.0 + n[..., None] * 0.035)
    m = (mask > 0)[..., None]
    return np.where(m, np.clip(out, 0, 255), f).astype(np.uint8)

def build2(i):
    out = wood.copy()
    # bottom: the deck art, inside the bottom outline (the edge stays wood like the game's decks)
    art = art_for(i)
    bw, bh = BX1 - BX0 + 4, BY1 - BY0 + 4
    fitted = unsharp(cv2.resize(art, (bw, bh), interpolation=cv2.INTER_LANCZOS4))
    layer = out.copy()
    layer[BY0 - 2:BY1 + 2, BX0 - 2:BX1 + 2] = fitted
    region = cv2.dilate(bot, np.ones((5, 5), np.uint8))
    a = cv2.GaussianBlur(region, (0, 0), 0.8).astype(np.float32)[..., None] / 255
    out = (layer * a + out * (1 - a)).astype(np.uint8)
    # top: the grip tape
    g = grips.render(i)
    tw, th = TX1 - TX0 + 4, TY1 - TY0 + 4
    g = cv2.resize(g, (tw, th), interpolation=cv2.INTER_AREA)
    region = cv2.dilate(top, np.ones((5, 5), np.uint8))
    gm = region[TY0 - 2:TY1 + 2, TX0 - 2:TX1 + 2]
    g = grit(g, 500 + i, gm)
    layer = out.copy()
    layer[TY0 - 2:TY1 + 2, TX0 - 2:TX1 + 2] = g
    a = cv2.GaussianBlur(region, (0, 0), 0.8).astype(np.float32)[..., None] / 255
    out = (layer * a + out * (1 - a)).astype(np.uint8)
    cv2.imwrite('out2/board_deck_%02d.jpg' % i, out, [cv2.IMWRITE_JPEG_QUALITY, 90])
    return out

if __name__ == '__main__':
    os.makedirs('out2', exist_ok=True)
    for i in ([int(a) for a in sys.argv[1:]] or list(range(25))):
        build2(i); print('deck', i, flush=True)
