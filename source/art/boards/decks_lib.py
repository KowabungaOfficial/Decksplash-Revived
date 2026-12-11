import numpy as np, cv2, json
SRC = '/mnt/user-data/uploads/f4502320-image.png'
NAMES = ["Skate Windows", "MicroOof", "Pear Pro Max", "McKickflip's", "Kentucky Fried Kickflips", "Starbails Coffee",
         "Taco Bail", "Wheely Wonka", "Mountain Oof", "Mobster Energy", "Red Bullfrog", "Pizza Hurt",
         "SkateStation 5", "XBrick Series X", "Nintendon't", "Grand Theft Skateboard", "Call of Ollie", "Red Deck Redemption",
         "Skaterim", "The Walking Deck", "Tony Pork's Pro Skater", "Breaking Board", "Jurassic Skate", "Fast & Flurrious",
         "Lord of the Bearings"]
def load():
    im = cv2.imread(SRC)
    boxes = json.load(open('/home/claude/work/boards/decks.json'))
    # rows share one vertical extent (dark deck ends fool per-deck detection)
    out = []
    for i, (x0, y0, x1, y1) in enumerate(boxes):
        if i < 12: y0, y1 = 7, 444
        else: y0, y1 = 459, 877
        out.append((x0, y0, x1, y1))
    return im, out

def stadium(w, h, inset=0.0):
    m = np.zeros((h, w), np.uint8)
    r = w / 2.0 - inset
    cx = (w - 1) / 2.0
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    top = r + inset; bot = h - 1 - r - inset
    inside = (np.abs(xx - cx) <= r) & (yy >= inset) & (yy <= h - 1 - inset)
    capt = (yy < top) & (((xx - cx) ** 2 + (yy - top) ** 2) > r * r)
    capb = (yy > bot) & (((xx - cx) ** 2 + (yy - bot) ** 2) > r * r)
    m[inside & ~capt & ~capb] = 255
    return m

def truck_mask(w, h):
    m = np.zeros((h, w), np.uint8)
    def rect(x0, x1, y0, y1): m[int(y0 * h):int(y1 * h), int(x0 * w):int(x1 * w)] = 255
    for (a, b) in [(0.095, 0.225), (0.775, 0.93)]:
        rect(0.0, 0.27, a, b); rect(0.73, 1.0, a, b)                              # wheels
        mid = (a + b) / 2
        rect(0.18, 0.82, mid - 0.03, mid + 0.03)                                  # hanger
        rect(0.33, 0.67, a + 0.01, b - 0.005)                                     # baseplate, kingpin
    return m

def hanger_rows(crop):
    """Rows (fractions of height) of the top and bottom truck hangers: long grey bars across the middle."""
    h, w = crop.shape[:2]
    hsv = cv2.cvtColor(crop, cv2.COLOR_BGR2HSV).astype(np.float32)
    s, v = hsv[..., 1], hsv[..., 2]
    grey = ((s < 60) & (v > 70) & (v < 235)).astype(np.float32)
    band = grey[:, int(w * 0.22):int(w * 0.78)].mean(axis=1)
    band = np.convolve(band, np.ones(5) / 5, mode='same')
    def best(a, b):
        ys = range(int(h * a), int(h * b))
        return max(ys, key=lambda y: band[y]) / float(h)
    return best(0.06, 0.30), best(0.70, 0.97)

def truck_mask_at(w, h, tops):
    m = np.zeros((h, w), np.uint8)
    def rect(x0, x1, y0, y1): m[max(0, int(y0 * h)):min(h, int(y1 * h)), int(x0 * w):int(x1 * w)] = 255
    for mid in tops:
        rect(0.0, 0.27, mid - 0.062, mid + 0.068); rect(0.73, 1.0, mid - 0.062, mid + 0.068)   # wheels
        rect(0.17, 0.83, mid - 0.03, mid + 0.03)                                             # hanger
        rect(0.33, 0.67, mid - 0.05, mid + 0.07 if mid < 0.5 else mid + 0.05)                # baseplate, kingpin
        if mid > 0.5: rect(0.33, 0.67, mid - 0.07, mid + 0.05)
    return m

def truck_rows_all(im, boxes):
    raw = []
    for (x0, y0, x1, y1) in boxes:
        raw.append(hanger_rows(im[y0:y1, x0:x1]))
    out = []
    for i, (t, b) in enumerate(raw):
        row = range(0, 12) if i < 12 else range(12, 25)
        mt = float(np.median([raw[j][0] for j in row])); mb = float(np.median([raw[j][1] for j in row]))
        out.append((t if abs(t - mt) < 0.025 else mt, b if abs(b - mb) < 0.025 else mb))
    return out
