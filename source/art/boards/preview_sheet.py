"""The package's board preview: each new deck from below (its art) and from above (its grip tape), with its truck and
wheel, rendered from the textures that ship."""
import cv2, numpy as np, subprocess, sys
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, '/home/claude/work/boards')
from palette import P
R = '/home/claude/build/res/'
ver = sys.argv[1] if len(sys.argv) > 1 else '1.9.2'
cells = []
font = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 15)
atlas = cv2.imread(R + 'board_thumbs.jpg'); alpha = cv2.imread(R + 'board_thumbs_a.png', 0)
for i in range(25):
    subprocess.run(['python3', 'render_deck.py', R + 'board_deck_%02d.jpg' % i, '/tmp/rd.png'], check=True, cwd='/home/claude/work/boards')
    r = cv2.imread('/tmp/rd.png'); h, w = r.shape[:2]
    top = cv2.flip(r[:, :w // 2], 1)          # from above (the mesh export mirrors X)
    bottom = cv2.flip(r[:, w // 2:], 0)       # from below, art upright
    pair = np.hstack([bottom[20:-20], top[20:-20]])
    pair = cv2.resize(pair, (196, int(pair.shape[0] * 196 / pair.shape[1])), interpolation=cv2.INTER_AREA)
    def thumb(col):
        t = atlas[i * 64:(i + 1) * 64, col * 128:(col + 1) * 128].astype(np.float32); a = alpha[i * 64:(i + 1) * 64, col * 128:(col + 1) * 128, None] / 255.0
        return (t * a + 32 * (1 - a)).astype(np.uint8)
    tw = np.hstack([thumb(1)[:, 14:114], thumb(2)[:, 14:114]])
    tw = cv2.resize(tw, (196, 64), interpolation=cv2.INTER_AREA)
    cell = np.full((pair.shape[0] + 64 + 46, 210, 3), 32, np.uint8)
    cell[4:4 + pair.shape[0], 7:203] = pair
    cell[8 + pair.shape[0]:8 + pair.shape[0] + 64, 7:203] = tw
    im = Image.fromarray(cv2.cvtColor(cell, cv2.COLOR_BGR2RGB)); d = ImageDraw.Draw(im)
    name = P[i][1]
    while d.textlength(name, font=font) > 200 and len(name) > 4: name = name[:-2]
    d.text((105, cell.shape[0] - 26), name if name == P[i][1] else name + '.', font=font, fill=(235, 235, 235), anchor='mm')
    cells.append(cv2.cvtColor(np.array(im), cv2.COLOR_RGB2BGR))
cols = 9
rows = []
for k in range(0, 25, cols):
    row = cells[k:k + cols]
    while len(row) < cols: row.append(np.full_like(cells[0], 32))
    rows.append(np.hstack(row))
sheet = np.vstack(rows)
head = np.full((60, sheet.shape[1], 3), 32, np.uint8)
im = Image.fromarray(cv2.cvtColor(np.vstack([head, sheet]), cv2.COLOR_BGR2RGB)); d = ImageDraw.Draw(im)
d.text((16, 16), 'Decksplash Revived %s - 25 new decks (art underneath, grip tape on top) with their trucks and wheels' % ver, font=ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', 24), fill=(240, 240, 240))
im.save('/home/claude/work/verify/boards_sheet.jpg', quality=88)
print(im.size)
