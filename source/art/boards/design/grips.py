"""Grip tape designs for the 25 new decks (top of the board). Canvas: 514 x 1974 (the deck's top at 2x), y=0 at
the end the art's top points to. Each returns (cairo Canvas, [text layers])."""
import math, numpy as np
from kit import *

W, H = 514, 1974
GRIP = "#232327"          # plain grip tape

def name_text(s, font, size, color, y=None, outline=None, ow=0, x=None, rot=90, shadow=None, max_len=None):
    y = y if y is not None else H * 0.80
    if max_len is None:
        # along the board: keep clear of the rounded ends (the outline narrows within ~W/2 of each end)
        max_len = 2 * min(y - W * 0.55, H - W * 0.55 - y) if rot else W * 0.86
    return text_layer(W, H, s, font, size, rgb255(color) if not isinstance(color, tuple) else color, x if x is not None else W / 2, y, rot,
                      rgb255(outline) if isinstance(outline, str) else outline, ow, shadow=shadow, max_len=max(120, max_len))

def g00(cv, rng):   # Skate Windows: dark blue grip, light beams, windows, the middle one cracked
    cv.fill("#101a3a")
    for k, x in enumerate((-120, 60, 240, 420)):
        cv.poly([(x, 0), (x + 90, 0), (x + 380, H), (x + 260, H)], "#2f7cff", 0.16 + 0.04 * (k % 2))
    for y, cr in ((300, None), (620, "#ffffff"), (940, None)):
        window4(cv, W / 2, y, 210, "#e8f2ff", "#1f8bff", rot=-8 if cr else 6, crack=cr)
    return [name_text("SKATE WINDOWS", "sans", 64, "#ffffff", y=H * 0.70)]

def g01(cv, rng):   # MicroOof: black grip, orange/yellow splats, snapped board
    cv.fill(GRIP)
    for _ in range(9):
        splat(cv, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(40, 95), rng.choice(["#f47b20", "#ffb000", "#f47b20"]), rng, 0.95)
    cv.at(W / 2, 700, -20)
    cv.rect(-180, -34, 165, 68, "#ffffff"); cv.rect(15, -34, 165, 68, "#ffffff")
    cv.poly([(-15, -34), (5, -10), (-12, 6), (8, 34), (-15, 34)], "#ffffff"); cv.restore()
    return [name_text("MICROOOF", "sans", 80, "#ffffff", y=H * 0.68, outline="#000000", ow=4)]

def g02(cv, rng):   # Pear Pro Max: charcoal grip, brushed silver centre band, a grid of pears
    cv.fill("#26272b")
    for y in range(0, H, 6):
        cv.rect(W * 0.28, y, W * 0.44, 6, "#b9bcc4" if (y // 6) % 3 else "#d5d8de", 0.95)
    for row in range(9):
        for col in (0, 1):
            x = (W * 0.14, W * 0.86)[col]; y = 150 + row * 205 + (col * 100)
            pear(cv, x, y, 90, "#6b6e76")
    pear(cv, W / 2, 520, 200, "#3b3d44", leaf="#5aa34a")
    return [name_text("PEAR  PRO MAX", "aero", 60, "#2b2c30", y=H * 0.68)]

def g03(cv, rng):   # McKickflip's: red grip with yellow brush flames and a golden board
    cv.fill("#b8140f")
    for k in range(7):
        y = 120 + k * 270
        cv.c.save(); cv.c.translate(W / 2, y); cv.c.rotate(math.radians(-25)); cv.c.translate(-W / 2, -y)
        flame(cv, W / 2, y + 40, W * 1.4, 130, "#ffc61a", 0.95, rng); cv.c.restore()
    cv.at(W / 2, 640, -30)
    cv.rect(-200, -36, 400, 72, "#ffc61a"); cv.circle(-200, 0, 36, "#ffc61a"); cv.circle(200, 0, 36, "#ffc61a")
    cv.circle(-120, 60, 26, "#b8140f"); cv.circle(120, 60, 26, "#b8140f"); cv.restore()
    return [name_text("McKICKFLIP'S", "black", 76, "#ffffff", y=H * 0.70, outline="#7a0b08", ow=5)]

def g04(cv, rng):   # Kentucky Fried Kickflips: bucket stripes, drumsticks band
    cv.fill("#ffffff")
    sw = W / 7
    for k in range(0, 7, 2): cv.rect(k * sw, 0, sw, H, "#d8141b")
    cv.rect(0, 600, W, 330, "#161616")
    for k, x in enumerate((110, 257, 404)):
        cv.at(x, 765, -35 + 35 * k)
        cv.smooth([(0, -80), (48, -50), (52, 10), (20, 40), (-20, 40), (-52, 10), (-48, -50)], "#c8771f")
        cv.rect(-10, 35, 20, 60, "#f2e6cf"); cv.circle(-12, 100, 14, "#f2e6cf"); cv.circle(12, 100, 14, "#f2e6cf"); cv.restore()
    return [name_text("KENTUCKY FRIED KICKFLIPS", "black", 52, "#ffffff", y=H * 0.66, outline="#161616", ow=6)]

def g05(cv, rng):   # Starbails Coffee: green grip, coffee beans, steam
    cv.fill("#0b6b3a")
    for _ in range(46):
        bean(cv, rng.uniform(20, W - 20), rng.uniform(20, H - 20), rng.uniform(46, 70), "#3b2416", "#1a0e08", rot=rng.uniform(0, 360))
    cv.circle(W / 2, 600, 175, "#ffffff"); cv.circle(W / 2, 600, 150, "#0b6b3a")
    cv.at(W / 2, 660)   # a cup
    cv.poly([(-70, -90), (70, -90), (52, 60), (-52, 60)], "#ffffff"); cv.rect(-80, -110, 160, 26, "#ffffff")
    for k in (-35, 5, 45):
        cv.line([(k, -130), (k + 18, -160), (k - 6, -195), (k + 14, -225)], "#ffffff", 12)
    cv.restore()
    return [name_text("STARBAILS  COFFEE", "tofino", 60, "#ffffff", y=H * 0.68, outline="#06331c", ow=3)]

def g06(cv, rng):   # Taco Bail: purple grip, yellow lightning rays, tacos
    cv.fill("#4b148c")
    cx, cy = W / 2, 640
    for k in range(18):
        a0 = 2 * math.pi * k / 18
        cv.poly([(cx, cy), (cx + 1600 * math.cos(a0 - 0.06), cy + 1600 * math.sin(a0 - 0.06)), (cx + 1600 * math.cos(a0 + 0.06), cy + 1600 * math.sin(a0 + 0.06))], "#7a2fd6", 0.8)
    for y, s, r in ((250, 120, 20), (1760, 110, -25)):
        bolt(cv, W / 2 + (60 if r > 0 else -60), y, s * 2, "#ffd21f", r)
    cv.at(cx, cy, -10)   # taco
    cv.c.arc(0, 30, 150, math.pi, 2 * math.pi); cv.col("#f3b51c"); cv.c.fill()
    for k in range(7): cv.circle(-120 + k * 40, -40 - (k % 2) * 25, 30, "#58b52c")
    cv.c.arc(0, 30, 150, math.pi, 2 * math.pi); cv.col("#ffcd38"); cv.c.set_line_width(26); cv.c.stroke()
    cv.restore()
    return [name_text("TACO BAIL", "graffiti", 96, "#ffd21f", y=H * 0.68, outline="#2a0a52", ow=5)]

def g07(cv, rng):   # Wheely Wonka: chocolate bar ends, gold swirl lollipop
    cv.fill("#4a2312")
    for yb in (0, H - 400):
        for r in range(3):
            for c in range(2):
                cv.rect(30 + c * 232, yb + 20 + r * 125, 218, 110, "#5c2d17"); cv.rect(40 + c * 232, yb + 30 + r * 125, 198, 90, "#6d3820")
    cx, cy = W / 2, 680
    cv.circle(cx, cy, 215, "#7b2a9c")
    cv.col("#f2c14e"); cv.c.set_line_width(30); cv.c.move_to(cx, cy)
    for t in np.linspace(0, 6 * math.pi, 220):
        r = 12 + t * 10.2; cv.c.line_to(cx + r * math.cos(t), cy + r * math.sin(t))
    cv.c.stroke()
    return [name_text("WHEELY WONKA", "president", 90, "#f2c14e", y=H * 0.62, outline="#2a0f05", ow=4)]

def g08(cv, rng):   # Mountain Oof: black grip, neon green drips, mountains
    cv.fill("#151815")
    cv.poly([(0, 1300), (120, 1080), (210, 1180), (330, 950), (514, 1260), (514, 1500), (0, 1500)], "#1f5c1f")
    cv.poly([(0, 1500), (160, 1330), (300, 1420), (420, 1300), (514, 1380), (514, 1600), (0, 1600)], "#2f7d23")
    drip_band(cv, 150, 220, "#b7f21f", rng, top=True)
    for _ in range(6): splat(cv, rng.uniform(0, W), rng.uniform(450, 900), rng.uniform(30, 60), "#b7f21f", rng)
    return [name_text("MOUNTAIN OOF", "black", 70, "#b7f21f", y=H * 0.62, outline="#0a2a0a", ow=5)]

def g09(cv, rng):   # Mobster Energy: black grip, neon green paw trail, drips
    cv.fill("#121212")
    drip_band(cv, 110, 200, "#7cf01e", rng, top=True)
    for k in range(7):
        if k < 4: paw(cv, W / 2 + (70 if k % 2 else -70), 920 - k * 190, 120, "#7cf01e", rot=-8 if k % 2 else 8)
    return [name_text("MOBSTER ENERGY", "black", 62, "#ffffff", y=H * 0.70, outline="#000000", ow=4)]

def g10(cv, rng):   # Red Bullfrog: blue grip, yellow sun, lily pads, a red frog leaping
    cv.fill("#123c9e")
    cv.circle(W / 2, 640, 190, "#ffcc1a")
    for y in (1000, 1760):
        for x in (130, 380):
            cv.c.save(); cv.c.translate(x + (y % 3) * 10, y); cv.c.move_to(0, 0); cv.c.arc(0, 0, 90, math.radians(20), math.radians(340)); cv.c.close_path(); cv.col("#2fa64a"); cv.c.fill(); cv.c.restore()
    cv.at(W / 2, 660, -15)   # frog
    cv.smooth([(0, -120), (70, -80), (90, 30), (50, 110), (-50, 110), (-90, 30), (-70, -80)], "#d81e2a")
    cv.circle(-45, -110, 32, "#d81e2a"); cv.circle(45, -110, 32, "#d81e2a"); cv.circle(-45, -112, 14, "#111"); cv.circle(45, -112, 14, "#111")
    for sx in (-1, 1):
        cv.line([(sx * 70, 60), (sx * 150, 120), (sx * 120, 190)], "#d81e2a", 26); cv.line([(sx * 60, -20), (sx * 140, -70), (sx * 160, -130)], "#d81e2a", 20)
    cv.restore()
    return [name_text("RED BULLFROG", "black", 72, "#ffcc1a", y=H * 0.70, outline="#0a1f55", ow=4)]

def g11(cv, rng):   # Pizza Hurt: checkered ends, flames, pepperoni
    cv.fill("#1b1b1b")
    s = W / 6
    for yb in (0, H - 4 * s):
        for r in range(4):
            for c in range(6):
                cv.rect(c * s, yb + r * s, s, s, "#d5161d" if (r + c) % 2 else "#ffffff")
    for k in range(5):
        flame(cv, W / 2, 4 * s + 420 + k * 230, W * 1.2, 260, ["#ff7a00", "#ffb000", "#ff4a00"][k % 3], 0.95, rng)
    for _ in range(12): cv.circle(rng.uniform(60, W - 60), rng.uniform(4 * s + 80, H - 4 * s - 80), rng.uniform(26, 40), "#a8191b")
    return [name_text("PIZZA HURT", "black", 92, "#ffffff", y=H * 0.5, outline="#a8191b", ow=7)]

def g12(cv, rng):   # SkateStation 5: white/grey grip, blue sweeps, d-pads
    cv.fill("#e9edf3")
    for k, (y, w) in enumerate(((1500, 150), (1700, 110), (1860, 80))):
        cv.c.save(); cv.c.translate(0, y); cv.c.rotate(math.radians(-24)); cv.rect(-200, 0, 1200, w, "#1543b8" if k != 1 else "#2a6df0"); cv.c.restore()
    for y in range(160, 820, 220):
        for x in (130, 384):
            cv.at(x + (60 if (y // 230) % 2 else 0), y)
            cv.rect(-18, -55, 36, 110, "#1543b8"); cv.rect(-55, -18, 110, 36, "#1543b8"); cv.restore()
    return [name_text("SKATESTATION 5", "sans", 64, "#1543b8", y=H * 0.52)]

def g13(cv, rng):   # XBrick Series X: black grip, green grid, bricks
    cv.fill("#0e0f0e")
    for k in range(13): cv.line([(W / 2, 1180), (-700 + k * 160, H)], "#5ce01c", 4, 0.8)
    y = 1240
    for k in range(12):
        y += 18 + k * 7
        if y > H: break
        cv.line([(0, y), (W, y)], "#5ce01c", 4, 0.8)
    bw, bh = W / 4, 70
    for r in range(6):
        off = (r % 2) * bw / 2
        for c in range(-1, 5):
            cv.rect(c * bw + off + 4, 60 + r * (bh + 8), bw - 8, bh, "#3fa316"); cv.rect(c * bw + off + 4, 60 + r * (bh + 8), bw - 8, 14, "#7cf03c")
    return [name_text("XBRICK  SERIES X", "sans", 62, "#ffffff", y=H * 0.44)]

def g14(cv, rng):   # Nintendon't: red grip, white no-signs, the name plate
    cv.fill("#c9101c")
    for r in range(8):
        for c in range(2):
            y = 140 + r * 240
            if 560 < y < 1420: continue
            nosign(cv, 130 + c * 254, y, 80, "#ffffff", 16, 0.85)
    cv.rect(W / 2 - 110, 580, 220, 820, "#ffffff"); cv.rect(W / 2 - 94, 596, 188, 788, "#c9101c")
    return [name_text("NINTENDON'T", "black", 110, "#ffffff", y=990, max_len=740)]

def g15(cv, rng):   # Grand Theft Skateboard: sunset print, palms, skyline
    cv.gradient([(0, "#2b1055"), (0.45, "#a63c8c"), (0.75, "#f48c3c"), (1, "#ffd27a")], 0, 0, 0, H)
    cv.circle(W / 2, 1380, 200, "#ffe08a", 0.9)
    rngb = np.random.default_rng(5)
    x = 0
    while x < W:
        bw = rngb.uniform(40, 90); bh = rngb.uniform(120, 330)
        cv.rect(x, H - bh, bw, bh, "#1a0b26"); x += bw - 2
    palm(cv, 110, H - 160, 420, "#1a0b26", lean=10); palm(cv, 420, H - 120, 360, "#1a0b26", lean=-12)
    return [name_text("GRAND THEFT SKATEBOARD", "president", 64, "#ffffff", y=H * 0.37, outline="#1a0b26", ow=4)]

def g16(cv, rng):   # Call of Ollie: camo, crosshair
    cv.fill("#5b5a3a")
    for colr in ("#3f4128", "#8b7d55", "#2b2a1e", "#6f6a42"):
        for _ in range(26):
            x, y, r = rng.uniform(0, W), rng.uniform(0, H), rng.uniform(40, 110)
            cv.smooth([(x + r * rng.uniform(0.6, 1.3) * math.cos(t), y + r * rng.uniform(0.6, 1.3) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 9)[:-1]], colr)
    cv.ring(W / 2, 700, 150, 18, "#e8e2c8"); cv.ring(W / 2, 700, 70, 10, "#e8e2c8")
    for d in ((0, -1), (0, 1), (-1, 0), (1, 0)):
        cv.line([(W / 2 + d[0] * 95, 700 + d[1] * 95), (W / 2 + d[0] * 215, 700 + d[1] * 215)], "#e8e2c8", 14)
    return [name_text("CALL OF OLLIE", "black", 76, "#e8e2c8", y=H * 0.68, outline="#2b2a1e", ow=5)]

def g17(cv, rng):   # Red Deck Redemption: desert sunset, cacti, hills
    cv.gradient([(0, "#3a0a0a"), (0.5, "#a3201a"), (0.8, "#e06a1f"), (1, "#f2a64a")], 0, 0, 0, H)
    cv.circle(W / 2, 1300, 160, "#f9d27a", 0.9)
    cv.poly([(0, 1500), (150, 1420), (300, 1470), (514, 1380), (514, H), (0, H)], "#3a0d08")
    cactus(cv, 120, 1600, 330, "#1d0604"); cactus(cv, 400, 1700, 250, "#1d0604")
    star(cv, W / 2, 330, 120, "#f2c14e"); cv.circle(W / 2, 330, 34, "#3a0a0a")
    return [name_text("RED DECK REDEMPTION", "serif", 60, "#f2e2c4", y=H * 0.38, outline="#1d0604", ow=3)]

def g18(cv, rng):   # Skaterim: slate, dragon claw scratches, invented runes
    cv.gradient([(0, "#3c434c"), (1, "#22262c")], 0, 0, 0, H)
    for k in range(3):
        x0 = 110 + k * 120
        cv.poly([(x0, 1250), (x0 + 30, 1250), (x0 + 120, 1800), (x0 + 100, 1810)], "#a9b3bf", 0.85)
    for k in range(9):
        rune(cv, 70, 620 + k * 70, 50, "#c9d2dc", seed=k + 3, width=6)
        rune(cv, W - 70, 620 + k * 70, 50, "#c9d2dc", seed=k + 40, width=6)
    cv.at(W / 2, 400)
    cv.smooth([(0, -120), (90, -90), (80, 40), (0, 130), (-80, 40), (-90, -90)], "#9aa4b0")
    cv.poly([(-95, -80), (-230, -150), (-170, -40)], "#9aa4b0"); cv.poly([(95, -80), (230, -150), (170, -40)], "#9aa4b0")
    cv.restore()
    return [name_text("SKATERIM", "serif", 90, "#e9eef4", y=H * 0.47, outline="#1a1d21", ow=3)]

def g19(cv, rng):   # The Walking Deck: dark grip, blood splatter, zombie hands from the bottom
    cv.fill("#1c1a17")
    for _ in range(10): splat(cv, rng.uniform(0, W), rng.uniform(100, 1200), rng.uniform(25, 70), "#8a0b0b", rng, 0.9)
    for k, x in enumerate((110, 280, 430)):
        cv.at(x, H - 40, -10 + k * 12)
        cv.rect(-45, -380, 90, 380, "#6f7a5a")
        for j, dx in enumerate((-40, -14, 12, 36)):
            cv.rect(dx - 10, -480 + (j % 2) * 20, 22, 120, "#6f7a5a"); cv.circle(dx + 1, -480 + (j % 2) * 20, 11, "#6f7a5a")
        cv.rect(46, -360, 60, 22, "#6f7a5a"); cv.restore()
    return [name_text("THE WALKING DECK", "graffiti", 74, "#e8e2d4", y=H * 0.47, outline="#000000", ow=4)]

def g20(cv, rng):   # Tony Pork's Pro Skater: pink/cyan splashes, pig snout
    cv.fill("#151515")
    for _ in range(14):
        splat(cv, rng.uniform(0, W), rng.uniform(0, H), rng.uniform(40, 100), rng.choice(["#ff2e8a", "#22b8f0", "#ff2e8a"]), rng, 0.9)
    cv.circle(W / 2, 600, 150, "#ff8fb8"); cv.circle(W / 2 - 50, 600, 34, "#8a2a50"); cv.circle(W / 2 + 50, 600, 34, "#8a2a50")
    return [name_text("TONY PORK'S", "black", 84, "#ffffff", y=H * 0.66, outline="#ff2e8a", ow=5)]

def g21(cv, rng):   # Breaking Board: dark green, smoke, element tiles
    cv.fill("#0f2a17")
    for _ in range(14):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        cv.radial([(0, "#4fae3a", 0.35), (1, "#4fae3a", 0.0)], x, y, rng.uniform(80, 200))
    tiles = [("Sk", 22), ("Bo", 8), ("Ol", 14)]
    out = []
    for k, (sym, num) in enumerate(tiles):
        x, y = (150, 360)[k % 2], 330 + k * 300
        cv.rect(x - 105, y - 105, 210, 210, "#1e6b2e"); cv.rect(x - 95, y - 95, 190, 190, "#2f8f3e")
        out.append(text_layer(W, H, sym, "sans", 110, (255, 255, 255), x, y + 10, 0))
        out.append(text_layer(W, H, str(num), "sans", 34, (220, 240, 220), x - 62, y - 70, 0))
    out.append(name_text("BREAKING BOARD", "sans", 64, "#ffffff", y=H * 0.70))
    return out

def g22(cv, rng):   # Jurassic Skate: black grip, amber sun, dino footprints, jungle leaves
    cv.fill("#141210")
    cv.circle(W / 2, 450, 200, "#f2a024"); cv.circle(W / 2, 450, 160, "#e0661c")
    for k in range(4): footprint(cv, W / 2 + (60 if k % 2 else -60), 1800 - k * 160, 130, "#f2a024", rot=8 if k % 2 else -8)
    for x, y, r in ((0, 120, 30), (W, 200, 200), (0, 900, -20)):
        cv.at(x, y, r)
        for j in range(5): cv.smooth([(0, 0), (160, -30 + j * 15), (260, 10 + j * 20), (150, 40 + j * 10)], "#1f3d17")
        cv.restore()
    return [name_text("JURASSIC SKATE", "black", 72, "#f2a024", y=H * 0.49, outline="#000000", ow=4)]

def g23(cv, rng):   # Fast & Flurrious: purple checks, speed streaks
    cv.fill("#1a0e2c")
    s = W / 6
    for r in range(6):
        for c in range(6):
            if (r + c) % 2: cv.rect(c * s, r * s, s, s, "#9b3cf0")
    for k in range(16):
        y = 1300 + k * 40; x0 = rng.uniform(-200, 100)
        cv.line([(x0, y), (x0 + rng.uniform(250, 600), y - 140)], ["#ff4fc8", "#3fa9ff"][k % 2], rng.uniform(8, 18), 0.9)
    return [name_text("FAST & FLURRIOUS", "black", 62, "#ffffff", y=H * 0.62, outline="#ff4fc8", ow=4)]

def g24(cv, rng):   # Lord of the Bearings: dark grip, gold ring with invented runes, mountains
    cv.fill("#17120c")
    cv.poly([(0, 1760), (90, 1640), (170, 1700), (280, 1580), (380, 1690), (514, 1620), (514, H), (0, H)], "#3a2a12")
    cx, cy = W / 2, 520
    cv.ring(cx, cy, 190, 46, "#d9a62e"); cv.ring(cx, cy, 190, 10, "#f6d77a", 0.7)
    for k in range(22):
        a0 = 2 * math.pi * k / 22
        cv.at(cx + 190 * math.cos(a0), cy + 190 * math.sin(a0), math.degrees(a0) + 90)
        rune(cv, 0, 0, 30, "#5a3a08", seed=200 + k, width=5); cv.restore()
    return [name_text("LORD OF THE BEARINGS", "serif", 60, "#e9c25a", y=H * 0.58, outline="#17120c", ow=2)]

DESIGNS = [g00, g01, g02, g03, g04, g05, g06, g07, g08, g09, g10, g11, g12, g13, g14, g15, g16, g17, g18, g19, g20, g21, g22, g23, g24]

def render(i):
    cv = Canvas(W, H)
    rng = np.random.default_rng(1000 + i)
    layers = DESIGNS[i](cv, rng)
    img = cv.rgba()[..., :3].astype(np.float32)
    for l in layers: img = over(img, l)
    return np.clip(img, 0, 255).astype(np.uint8)
