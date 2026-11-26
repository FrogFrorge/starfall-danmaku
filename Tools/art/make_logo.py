"""The presenter logo that opens the game: a seal ring with a falling star, and a name under it.

The name is a placeholder taken from the author's own handle — change NAME below and run this again.
No company is needed to put a name on a game; this is only a mark, not a legal entity.

    python Tools/art/make_logo.py

Writes Godot/Art/logo_studio.png (1024x384, transparent), which Hud.cs fades in and out at startup.
"""
import math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

NAME = "FRORGE"

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT = os.path.join(ROOT, 'Godot', 'Art', 'logo_studio.png')
FONT = os.path.join(ROOT, 'Godot', 'Fonts', 'NotoSerifTC-SemiBold.ttf')

W, H = 2048, 768            # drawn big, then halved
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


img = Image.new('RGBA', (W, H), (0, 0, 0, 0))
d = ImageDraw.Draw(img)

# the mark: two rings and a four-pointed star, the same language as the game's icon
cx, cy, r = W * 0.5, H * 0.33, H * 0.2
d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=GOLD + (255,), width=int(H * 0.022))
r2 = r * 0.8
d.ellipse([cx - r2, cy - r2, cx + r2, cy + r2], outline=GOLD_SOFT + (180,), width=int(H * 0.008))

# the star's tail, coming in from the upper left
tail = Image.new('RGBA', (W, H), (0, 0, 0, 0))
td = ImageDraw.Draw(tail)
td.polygon([(cx - r * 1.5, cy - r * 1.5), (cx - r * 1.32, cy - r * 1.62),
            (cx + r * 0.2, cy - r * 0.1), (cx - r * 0.1, cy + r * 0.2)], fill=(255, 250, 230, 190))
tail = tail.filter(ImageFilter.GaussianBlur(H * 0.012))
img = Image.alpha_composite(img, tail)

glow = Image.new('RGBA', (W, H), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
gd.ellipse([cx - r * 0.8, cy - r * 0.8, cx + r * 0.8, cy + r * 0.8], fill=(255, 240, 200, 110))
glow = glow.filter(ImageFilter.GaussianBlur(H * 0.05))
img = Image.alpha_composite(img, glow)

d = ImageDraw.Draw(img)
d.polygon(star_points(cx, cy, r * 0.62, r * 0.17, 4, -math.pi / 2), fill=STAR + (255,))
d.polygon(star_points(cx, cy, r * 0.3, r * 0.09, 4, 0), fill=(255, 236, 190, 230))

# the name, letterspaced by hand so it sits like an opening card rather than a caption
size = int(H * 0.16)
font = ImageFont.truetype(FONT, size)
track = int(size * 0.34)
widths = [d.textlength(ch, font=font) for ch in NAME]
total = sum(widths) + track * (len(NAME) - 1)
x = cx - total * 0.5
y = H * 0.66
for ch, w in zip(NAME, widths):
    d.text((x, y), ch, font=font, fill=GOLD + (255,))
    x += w + track

# a hairline under the name, stopping short at both ends
line_w = total * 1.15
d.line([cx - line_w * 0.5, y + size * 1.35, cx + line_w * 0.5, y + size * 1.35],
       fill=GOLD_SOFT + (150,), width=max(1, int(H * 0.004)))

img.resize((W // 2, H // 2), Image.LANCZOS).save(OUT)
print('wrote', OUT)
