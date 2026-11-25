"""The game's icon: a falling star caught in a seal ring.

Writes Godot/Art/icon.png (256) and Godot/icon.ico (the sizes Windows wants). The shapes are kept
simple on purpose — at 16x16 only the ring, the star and its tail survive.

    python Tools/art/make_icon.py
"""
import math, os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT_PNG = os.path.join(ROOT, 'Godot', 'Art', 'icon.png')
OUT_ICO = os.path.join(ROOT, 'Godot', 'icon.ico')

S = 1024                      # drawn big, then scaled down
NAVY_IN = (38, 28, 74)
NAVY_OUT = (12, 8, 28)
GOLD = (232, 196, 118)
GOLD_SOFT = (208, 170, 96)
STAR = (255, 252, 240)


def star_points(cx, cy, outer, inner, points=4, turn=0.0):
    pts = []
    for i in range(points * 2):
        r = outer if i % 2 == 0 else inner
        a = turn + math.pi * i / points
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts


img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# a rounded square of night sky, so the icon fills its tile instead of floating in it
pad = S * 0.02
d.rounded_rectangle([pad, pad, S - pad, S - pad], radius=S * 0.18, fill=NAVY_OUT + (255,))
inner = S * 0.1
d.rounded_rectangle([inner, inner, S - inner, S - inner], radius=S * 0.13, fill=NAVY_IN + (255,))

# a few far stars for texture (invisible at 16px, pleasant at 256)
for sx, sy, sr in ((0.22, 0.26, 0.012), (0.78, 0.2, 0.009), (0.8, 0.72, 0.011), (0.25, 0.75, 0.008)):
    d.ellipse([S * (sx - sr), S * (sy - sr), S * (sx + sr), S * (sy + sr)], fill=(210, 215, 245, 180))

# the seal: two gold rings
c, r = S * 0.5, S * 0.33
d.ellipse([c - r, c - r, c + r, c + r], outline=GOLD + (255,), width=int(S * 0.035))
r2 = S * 0.265
d.ellipse([c - r2, c - r2, c + r2, c + r2], outline=GOLD_SOFT + (190,), width=int(S * 0.012))

# the falling star: a tail from the upper left into a four-pointed star
tail = Image.new('RGBA', (S, S), (0, 0, 0, 0))
td = ImageDraw.Draw(tail)
td.polygon([(S * 0.2, S * 0.2), (S * 0.26, S * 0.17), (S * 0.56, S * 0.49), (S * 0.49, S * 0.56)],
           fill=(255, 250, 230, 210))
tail = tail.filter(ImageFilter.GaussianBlur(S * 0.012))
img = Image.alpha_composite(img, tail)
d = ImageDraw.Draw(img)

glow = Image.new('RGBA', (S, S), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([c - S * 0.16, c - S * 0.16, c + S * 0.16, c + S * 0.16], fill=(255, 240, 200, 120))
glow = glow.filter(ImageFilter.GaussianBlur(S * 0.05))
img = Image.alpha_composite(img, glow)
d = ImageDraw.Draw(img)
d.polygon(star_points(c, c, S * 0.2, S * 0.055, 4, -math.pi / 2), fill=STAR + (255,))
d.polygon(star_points(c, c, S * 0.1, S * 0.03, 4, 0), fill=(255, 236, 190, 230))

os.makedirs(os.path.dirname(OUT_PNG), exist_ok=True)
img.resize((256, 256), Image.LANCZOS).save(OUT_PNG)
img.save(OUT_ICO, sizes=[(256, 256), (128, 128), (64, 64), (48, 48), (32, 32), (16, 16)])
print('wrote', OUT_PNG)
print('wrote', OUT_ICO)
