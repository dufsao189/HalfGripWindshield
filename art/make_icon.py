"""Draws Windshield/icon.png: a cracked windshield in its frame, with a window crank, on a 32x32 grid scaled 4x to 128x128.
Run: python make_icon.py <out.png>   (needs Pillow)"""
import math, sys
from PIL import Image

N = 32
img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
px = img.load()

FRAME = (30, 28, 32, 255)
TRIM = (150, 18, 24, 255)
GLASS = (150, 196, 214, 255)
GLASS_DARK = (112, 158, 178, 255)
SHINE = (232, 246, 255, 255)
CRACK = (244, 250, 255, 255)
CHROME = (178, 178, 184, 255)
KNOB = (44, 34, 30, 255)

def inside_glass(x, y, inset=0.0):
    # A windshield: a trapezoid, wider at the bottom, rows 4..21
    top, bottom = 4 + inset, 21 - inset
    if not (top <= y <= bottom):
        return False
    t = (y - 4) / 17.0
    half = 9.5 + 4.5 * t - inset
    return abs(x + 0.5 - 16) <= half

for y in range(N):
    for x in range(N):
        if inside_glass(x, y):
            px[x, y] = FRAME
        if inside_glass(x, y, 1.0):
            px[x, y] = TRIM
        if inside_glass(x, y, 2.0):
            # Glass, darker towards the bottom
            px[x, y] = GLASS_DARK if y > 15 else GLASS

# Two reflection streaks
for y in range(N):
    for x in range(N):
        if inside_glass(x, y, 2.0):
            d = x + y * 0.8
            if abs(d - 17) < 1.3 or abs(d - 21) < 0.6:
                px[x, y] = SHINE

# A bullet hole with cracks running out of it
cx, cy = 20, 11
for a in range(0, 360, 45):
    length = 6 if a % 90 else 8
    for s in range(length * 4):
        r = s / 4.0
        x = int(round(cx + math.cos(math.radians(a + 7 * math.sin(r))) * r))
        y = int(round(cy + math.sin(math.radians(a + 7 * math.sin(r))) * r))
        if inside_glass(x, y, 2.0):
            px[x, y] = CRACK
for dx in (-1, 0, 1):
    for dy in (-1, 0, 1):
        px[cx + dx, cy + dy] = FRAME if dx == 0 or dy == 0 else CRACK

# The crank, bottom left: escutcheon, arm, black knob
def disc(cx, cy, r, c):
    for y in range(N):
        for x in range(N):
            if (x + 0.5 - cx) ** 2 + (y + 0.5 - cy) ** 2 <= r * r:
                px[x, y] = c
disc(8, 26, 4.2, FRAME)
disc(8, 26, 3.0, CHROME)
for s in range(40):
    t = s / 39.0
    x, y = 8 + (17 - 8) * t, 26 + (28.5 - 26) * t
    for ox in (-0.6, 0, 0.6):
        for oy in (-0.6, 0, 0.6):
            xx, yy = int(x + ox), int(y + oy)
            if 0 <= xx < N and 0 <= yy < N:
                px[xx, yy] = CHROME
disc(8, 26, 1.2, FRAME)
disc(17.5, 28.5, 2.6, FRAME)
disc(17.5, 28.5, 1.8, KNOB)

img.resize((N * 4, N * 4), Image.NEAREST).save(sys.argv[1] if len(sys.argv) > 1 else "icon.png")
