"""Wheel face designs (768 x 768, face radius 384; the visible face is 0.41..1.0 of the radius) and truck hanger
graphics for the 25 new decks."""
import math, numpy as np
from kit import *

S = 768; C = S / 2; R = S / 2

def ring_of(n, r):
    return [(C + r * math.cos(2 * math.pi * k / n - math.pi / 2), C + r * math.sin(2 * math.pi * k / n - math.pi / 2), 360.0 * k / n) for k in range(n)]

def base(cv, main, edge=None):
    cv.circle(C, C, R, main)
    if edge: cv.ring(C, C, R * 0.965, R * 0.07, edge)

def wedges(cv, n, c1, c2, r0=0, r1=None, rot=0):
    r1 = r1 or R
    for k in range(n):
        a0 = math.radians(rot) + 2 * math.pi * k / n; a1 = a0 + 2 * math.pi / n
        cv.col(c1 if k % 2 == 0 else c2); cv.c.move_to(C + r0 * math.cos(a0), C + r0 * math.sin(a0))
        cv.c.arc(C, C, r1, a0, a1); cv.c.arc_negative(C, C, max(r0, 0.01), a1, a0); cv.c.close_path(); cv.c.fill()

def w00(cv, rng):
    base(cv, "#1482f0", "#0b4fa8")
    for ang in (0, 90):
        cv.at(C, C, ang); cv.rect(-R, -R * 0.06, 2 * R, R * 0.12, "#ffffff"); cv.restore()
    cv.ring(C, C, R * 0.88, R * 0.06, "#ffffff")
    for a in (25, 140, 250):
        aa = math.radians(a); cv.line([(C + R * 0.5 * math.cos(aa), C + R * 0.5 * math.sin(aa)), (C + R * 0.68 * math.cos(aa + 0.15), C + R * 0.68 * math.sin(aa + 0.15)), (C + R * 0.86 * math.cos(aa + 0.05), C + R * 0.86 * math.sin(aa + 0.05))], "#dff0ff", 5)
def w01(cv, rng):
    base(cv, "#f4f2ee", "#d8d6d2")
    for x, y, _ in ring_of(4, R * 0.72): splat(cv, x, y, R * 0.17, "#f47b20", rng)
    cv.ring(C, C, R * 0.5, R * 0.05, "#1a1a1a")
def w02(cv, rng):
    base(cv, "#d6dae2", "#9aa0aa")
    for x, y, a in ring_of(6, R * 0.7): pear(cv, x, y, R * 0.36, "#4a4d55", leaf="#5aa34a", rot=a)
def w03(cv, rng):
    base(cv, "#fcc814")
    cv.ring(C, C, R * 0.72, R * 0.26, "#d81e14")
    pts = []
    for k in range(48):
        a = 2 * math.pi * k / 48; r = R * (0.64 if k % 2 else 0.8)
        pts.append((C + r * math.cos(a), C + r * math.sin(a)))
    cv.line(pts + [pts[0]], "#fcc814", 10)
def w04(cv, rng):
    wedges(cv, 16, "#de2224", "#f5f0e8")
    cv.ring(C, C, R * 0.96, R * 0.06, "#de2224")
def w05(cv, rng):
    base(cv, "#14ac50", "#0b6b3a")
    cv.ring(C, C, R * 0.5, R * 0.06, "#f0e8cd")
    for x, y, a in ring_of(8, R * 0.74): bean(cv, x, y, R * 0.2, "#3b2416", "#1a0e08", rot=a)
def w06(cv, rng):
    base(cv, "#923ae2", "#5a1c99")
    for x, y, a in ring_of(8, R * 0.72): bolt(cv, x, y, R * 0.3, "#ffc828", rot=a)
def w07(cv, rng):
    base(cv, "#702890")
    cv.col("#f2c14e"); cv.c.set_line_width(R * 0.09); cv.c.move_to(C, C)
    for t in np.linspace(0, 7 * math.pi, 400):
        r = R * 0.05 + t * R * 0.042; cv.c.line_to(C + r * math.cos(t), C + r * math.sin(t))
    cv.c.stroke()
def w08(cv, rng):
    base(cv, "#acec1e", "#164a16")
    for x, y, _ in ring_of(5, R * 0.74): splat(cv, x, y, R * 0.15, "#164a16", rng)
def w09(cv, rng):
    base(cv, "#1c1c1c", "#7cf01e")
    for x, y, a in ring_of(5, R * 0.72): paw(cv, x, y, R * 0.28, "#80e814", rot=a)
def w10(cv, rng):
    base(cv, "#1a4ce2")
    for x, y, a in ring_of(16, R * 0.75):
        cv.at(x, y, a); cv.poly([(-R * 0.05, R * 0.18), (R * 0.05, R * 0.18), (0, -R * 0.18)], "#f2c420"); cv.restore()
    cv.ring(C, C, R * 0.53, R * 0.07, "#d61a2a")
def w11(cv, rng):
    base(cv, "#e0b060")
    cv.circle(C, C, R * 0.88, "#d43a1c"); cv.circle(C, C, R * 0.8, "#f5c842")
    for x, y, _ in ring_of(7, R * 0.68): cv.circle(x, y, R * 0.11, "#a8191b")
def w12(cv, rng):
    base(cv, "#eef0f6", "#1543b8")
    for k in range(3):
        a0 = math.radians(k * 120)
        cv.col("#1543b8"); cv.c.set_line_width(R * 0.08); cv.c.arc(C, C, R * 0.72, a0, a0 + math.radians(70)); cv.c.stroke()
    for x, y, a in ring_of(3, R * 0.72):
        cv.at(x, y, a + 60); cv.rect(-R * 0.03, -R * 0.09, R * 0.06, R * 0.18, "#2a6df0"); cv.rect(-R * 0.09, -R * 0.03, R * 0.18, R * 0.06, "#2a6df0"); cv.restore()
def w13(cv, rng):
    base(cv, "#1e1e1e", "#42c80c")
    for x, y, a in ring_of(12, R * 0.73):
        cv.at(x, y, a); cv.rect(-R * 0.13, -R * 0.1, R * 0.26, R * 0.2, "#3fa316"); cv.rect(-R * 0.13, -R * 0.1, R * 0.26, R * 0.05, "#7cf03c"); cv.restore()
def w14(cv, rng):
    base(cv, "#e4e4e8")
    nosign(cv, C, C, R * 0.92, "#e60012", R * 0.16)
def w15(cv, rng):
    cv.radial([(0, "#ffd27a", 1), (0.5, "#f48c3c", 1), (0.72, "#a63c8c", 1), (1, "#2b1055", 1)], C, C, R)
    for k in range(40):   # a skyline all round the rim
        a0 = 2 * math.pi * k / 40; a1 = a0 + 2 * math.pi / 40 * 0.9
        h = R * rng.uniform(0.1, 0.24)
        cv.col("#1a0b26"); cv.c.move_to(C + R * math.cos(a0), C + R * math.sin(a0)); cv.c.arc(C, C, R, a0, a1)
        cv.c.line_to(C + (R - h) * math.cos(a1), C + (R - h) * math.sin(a1)); cv.c.arc_negative(C, C, R - h, a1, a0); cv.c.close_path(); cv.c.fill()
def w16(cv, rng):
    base(cv, "#5b5a3a")
    for colr in ("#3f4128", "#8b7d55", "#2b2a1e"):
        for _ in range(10):
            x, y, r = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(40, 90)
            cv.smooth([(x + r * rng.uniform(0.6, 1.3) * math.cos(t), y + r * rng.uniform(0.6, 1.3) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 9)[:-1]], colr)
    cv.ring(C, C, R * 0.72, R * 0.05, "#e8e2c8")
    for a in range(0, 360, 90):
        aa = math.radians(a); cv.line([(C + R * 0.52 * math.cos(aa), C + R * 0.52 * math.sin(aa)), (C + R * 0.95 * math.cos(aa), C + R * 0.95 * math.sin(aa))], "#e8e2c8", R * 0.05)
def w17(cv, rng):
    base(cv, "#ac622e", "#5a2a10")
    star(cv, C, C, R * 0.92, "#e8c084", inner=0.55)
    cv.circle(C, C, R * 0.5, "#ac622e")
    for x, y, a in ring_of(28, R * 0.95): cv.circle(x, y, R * 0.025, "#3a1a08")
def w18(cv, rng):
    base(cv, "#3e4248", "#c4c8d2")
    for x, y, a in ring_of(14, R * 0.72):
        cv.at(x, y, a); rune(cv, 0, 0, R * 0.2, "#c4c8d2", seed=int(a) + 7, width=R * 0.03); cv.restore()
def w19(cv, rng):
    base(cv, "#e8e0cc")
    for _ in range(6):
        a = rng.uniform(0, 2 * math.pi); r = R * rng.uniform(0.55, 0.85)
        splat(cv, C + r * math.cos(a), C + r * math.sin(a), R * rng.uniform(0.08, 0.15), "#961010", rng)
    for x, y, a in ring_of(24, R * 0.93):
        cv.at(x, y, a); cv.rect(-R * 0.01, -R * 0.04, R * 0.02, R * 0.08, "#2a2a2a"); cv.restore()
def w20(cv, rng):
    base(cv, "#e01e78")
    cv.ring(C, C, R * 0.55, R * 0.07, "#ff8fb8")
    for x, y, _ in ring_of(5, R * 0.78): splat(cv, x, y, R * 0.13, "#28a2de", rng)
def w21(cv, rng):
    base(cv, "#52a61e", "#1e5c0c")
    for x, y, _ in ring_of(6, R * 0.68): hexagon(cv, x, y, R * 0.17, "#f0dc28", R * 0.035)
    for x, y, _ in ring_of(6, R * 0.68):
        pass
def w22(cv, rng):
    base(cv, "#e63e24", "#8a1e0c")
    cv.ring(C, C, R * 0.72, R * 0.3, "#f6b61e")
    for x, y, a in ring_of(4, R * 0.7): footprint(cv, x, y, R * 0.42, "#5a1e0c", rot=a + 180)
def w23(cv, rng):
    for k, (r0, r1) in enumerate(((R * 0.4, R * 0.6), (R * 0.6, R * 0.8), (R * 0.8, R))):
        wedges(cv, 16, "#111111" if k % 2 else "#e650c8", "#e650c8" if k % 2 else "#111111", r0, r1, rot=k * 11.25)
def w24(cv, rng):
    base(cv, "#f6de8c", "#ce9624")
    cv.ring(C, C, R * 0.72, R * 0.24, "#3a2a12")
    for x, y, a in ring_of(16, R * 0.72):
        cv.at(x, y, a + 90); rune(cv, 0, 0, R * 0.15, "#e9c25a", seed=300 + int(a), width=R * 0.025); cv.restore()

FACES = [w00, w01, w02, w03, w04, w05, w06, w07, w08, w09, w10, w11, w12, w13, w14, w15, w16, w17, w18, w19, w20, w21, w22, w23, w24]

def face(i):
    cv = Canvas(S, S)
    FACES[i](cv, np.random.default_rng(700 + i))
    return cv.rgba()

# ---------------- trucks: hanger graphics ----------------
HW, HH = 760, 470            # the hanger's big face in the 1024 truck map: x 10..770, y 515..985
def hanger(i, main, accent):
    """Graphics for the hanger face (BGRA, transparent where the plain hanger colour shows): the deck's motif along
    both arms of the hanger, with a band behind them."""
    cv = Canvas(HW, HH)
    rng = np.random.default_rng(900 + i)
    cy = 262
    a = accent
    if i == 16:   # camo all over
        for colr in ("#3f4128", "#8b7d55", "#2b2a1e"):
            for _ in range(14):
                x, y, r = rng.uniform(0, HW), rng.uniform(40, 330), rng.uniform(25, 60)
                cv.smooth([(x + r * rng.uniform(0.6, 1.3) * math.cos(t), y + r * rng.uniform(0.6, 1.3) * math.sin(t)) for t in np.linspace(0, 2 * math.pi, 9)[:-1]], colr)
        return cv.rgba()
    if i in (4, 11, 23):   # a band of stripes / checks
        for k in range(19):
            if i == 4: cv.rect(10 + k * 40, cy - 58, 20, 115, a)
            else:
                for r in range(3):
                    if (r + k) % 2: cv.rect(10 + k * 40, cy - 60 + r * 40, 40, 40, a if i == 11 else "#111111")
    xs = [HW / 2 + sd * (130 + k * 100) for sd in (-1, 1) for k in range(3)]
    for k, x in enumerate(xs):
        rot = rng.uniform(-15, 15)
        if i == 0: window4(cv, x, cy, 70, "#ffffff", "#1f8bff", rot=rot)
        elif i == 1: splat(cv, x, cy, 30, "#f47b20", rng, drops=3)
        elif i == 2: pear(cv, x, cy, 80, "#d6dae2", leaf="#5aa34a", rot=rot)
        elif i == 3: flame(cv, x, cy + 40, 90, 90, "#ffc61a", rng=rng)
        elif i == 5: bean(cv, x, cy, 60, "#3b2416", "#1a0e08", rot=rot * 3)
        elif i == 6: bolt(cv, x, cy, 90, "#ffd21f", rot=rot)
        elif i == 7: cv.circle(x, cy, 34, "#702890"); cv.ring(x, cy, 18, 8, "#f2c14e")
        elif i == 8: splat(cv, x, cy, 30, "#b7f21f", rng, drops=3)
        elif i == 9: paw(cv, x, cy, 70, "#1c1c1c", rot=rot)
        elif i == 10: star(cv, x, cy, 38, "#ffcc1a", n=8, inner=0.5)
        elif i == 11: cv.circle(x, cy, 28, "#a8191b")
        elif i == 12: cv.rect(x - 9, cy - 30, 18, 60, "#3f86ff"); cv.rect(x - 30, cy - 9, 60, 18, "#3f86ff")
        elif i == 13: cv.rect(x - 34, cy - 24, 68, 48, "#3fa316"); cv.rect(x - 34, cy - 24, 68, 12, "#7cf03c")
        elif i == 14: nosign(cv, x, cy, 32, "#ffffff", 8)
        elif i == 15: palm(cv, x, cy + 45, 95, "#1a0b26", lean=8)
        elif i == 17: star(cv, x, cy, 36, "#e8c084")
        elif i == 18: rune(cv, x, cy, 60, "#3e4248", seed=k + 11, width=7)
        elif i == 19: splat(cv, x, cy, 28, "#e8e0cc", rng, drops=4)
        elif i == 20: splat(cv, x, cy, 30, "#28a2de" if k % 2 else "#ff2e8a", rng, drops=3)
        elif i == 21: hexagon(cv, x, cy, 30, "#1e5c0c", 8)
        elif i == 22: footprint(cv, x, cy, 70, "#5a1e0c", rot=rot)
        elif i == 24: cv.ring(x, cy, 24, 10, "#3a2a12")
    return cv.rgba()
