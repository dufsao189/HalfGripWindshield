"""Draws Windshield/icon.png: a rain-covered windshield in its frame, with the arc its wiper has swept clear, a bullet crack,
a window crank, and a magazine tumbling away (lost out of the window), on a 32x32 grid scaled 4x to 128x128.
Run: python make_icon.py <out.png>   (needs Pillow)"""
import math, random, sys
from PIL import Image

N = 32
img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
px = img.load()
random.seed(7)

FRAME = (30, 28, 32, 255)
TRIM = (150, 18, 24, 255)
CLEAR = (150, 200, 220, 255)
CLEAR_DARK = (112, 162, 184, 255)
WET = (150, 160, 170, 255)
WET_DARK = (118, 128, 140, 255)
DROP = (226, 236, 244, 255)
DROP_SHADE = (88, 98, 112, 255)
SHINE = (232, 246, 255, 255)
CRACK = (244, 250, 255, 255)
CHROME = (178, 178, 184, 255)
KNOB = (44, 34, 30, 255)
WIPER = (20, 20, 22, 255)
MAG = (44, 44, 50, 255)
MAG_EDGE = (16, 16, 18, 255)
BRASS = (214, 166, 64, 255)

def inside_glass(x, y, inset=0.0):
    # A windshield: a trapezoid, wider at the bottom, rows 4..21
    top, bottom = 4 + inset, 21 - inset
    if not (top <= y <= bottom):
        return False
    t = (y - 4) / 17.0
    half = 9.5 + 4.5 * t - inset
    return abs(x + 0.5 - 16) <= half

# The wiper's pivot, just below the glass, and the arc it sweeps clear
PX, PY, REACH = 16.0, 22.5, 12.5
LO, HI = 28, 148
def wiped(x, y):
    dx, dy = x + 0.5 - PX, PY - (y + 0.5)
    r = math.hypot(dx, dy)
    a = math.degrees(math.atan2(dy, dx))
    return 3.5 < r < REACH and LO < a < HI

for y in range(N):
    for x in range(N):
        if inside_glass(x, y):
            px[x, y] = FRAME
        if inside_glass(x, y, 1.0):
            px[x, y] = TRIM
        if inside_glass(x, y, 2.0):
            low = y > 15
            px[x, y] = (CLEAR_DARK if low else CLEAR) if wiped(x, y) else (WET_DARK if low else WET)

# Rain on the unwiped glass: beads, a bright pixel with a dark one under it
for _ in range(260):
    x, y = random.randrange(N), random.randrange(N)
    if inside_glass(x, y, 2.0) and inside_glass(x, y + 1, 2.0) and not wiped(x, y) and not wiped(x, y + 1):
        px[x, y] = DROP
        px[x, y + 1] = DROP_SHADE

# Reflection streaks, on the clear glass only
for y in range(N):
    for x in range(N):
        if inside_glass(x, y, 2.0) and wiped(x, y):
            d = x + y * 0.8
            if abs(d - 19) < 0.5:
                px[x, y] = SHINE

# A bullet hole with cracks running out of it
cx, cy = 21, 10
for a in range(0, 360, 45):
    length = 4 if a % 90 else 6
    for s in range(length * 4):
        r = s / 4.0
        x = int(round(cx + math.cos(math.radians(a + 7 * math.sin(r))) * r))
        y = int(round(cy + math.sin(math.radians(a + 7 * math.sin(r))) * r))
        if inside_glass(x, y, 2.0):
            px[x, y] = CRACK
for dx in (-1, 0, 1):
    for dy in (-1, 0, 1):
        px[cx + dx, cy + dy] = FRAME if dx == 0 or dy == 0 else CRACK

# The wiper, at the left end of its sweep: an arm from the pivot, the blade along its outer half
ang = math.radians(HI)
for st in range(120):
    r = st / 119.0 * (REACH - 1.0)
    x, y = PX + math.cos(ang) * r, PY - math.sin(ang) * r
    xx, yy = int(math.floor(x)), int(math.floor(y))
    if 0 <= xx < N and 0 <= yy < N:
        px[xx, yy] = WIPER
        if r > REACH * 0.4 and inside_glass(xx, yy + 1, 2.0):
            px[xx, yy + 1] = WIPER
for dx in (-1, 0, 1):
    px[int(PX) + dx, int(PY)] = WIPER

def disc(cx, cy, r, c):
    for y in range(N):
        for x in range(N):
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                px[x, y] = c

# The crank, bottom left: escutcheon, arm, black knob
disc(6, 26.5, 4.2, FRAME)
disc(6, 26.5, 3.0, CHROME)
for s in range(40):
    t = s / 39.0
    x, y = 6 + (13.5 - 6) * t, 26.5 + (28.5 - 26.5) * t
    for ox in (-0.6, 0, 0.6):
        for oy in (-0.6, 0, 0.6):
            xx, yy = int(x + ox), int(y + oy)
            if 0 <= xx < N and 0 <= yy < N:
                px[xx, yy] = CHROME
disc(6, 26.5, 1.2, FRAME)
disc(14, 28.5, 2.6, FRAME)
disc(14, 28.5, 1.8, KNOB)

# A magazine tumbling away, bottom right: lost out of the window, with motion marks behind it
mx, my, ma = 25.5, 27.0, math.radians(-35)
for y in range(N):
    for x in range(N):
        u = (x + 0.5 - mx) * math.cos(ma) + (y + 0.5 - my) * math.sin(ma)
        v = -(x + 0.5 - mx) * math.sin(ma) + (y + 0.5 - my) * math.cos(ma)
        if abs(u) <= 2.1 and abs(v) <= 4.2:
            px[x, y] = MAG_EDGE if abs(u) > 1.3 or abs(v) > 3.4 else MAG
            if v < -2.6 and abs(u) <= 1.3:
                px[x, y] = BRASS
for (x, y) in ((19, 24), (18, 25), (20, 23)):
    px[x, y] = CHROME

img.resize((N * 4, N * 4), Image.NEAREST).save(sys.argv[1] if len(sys.argv) > 1 else "icon.png")
