"""Two flat white icons in the Rush set (256 x 256, see-through), drawn 4x big and scaled down for smooth edges:
  Assets/UI/Rush/Icons/ri_upgrade.png   two stacked up chevrons over a bar (UPGRADE READY badge, workbench)
  Assets/UI/Rush/Icons/ri_magazine.png  a curved rifle magazine with a round on top (workbench MAGAZINE card)
Run from the project folder: python Tools/UI/make_icon_upgrade.py
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "UI", "Rush", "Icons")
S = 4               # supersampling
N = 256 * S
WHITE = (255, 255, 255, 255)


def canvas():
    im = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def save(im, name):
    im = im.resize((256, 256), Image.LANCZOS)
    path = os.path.join(OUT, name)
    im.save(path)
    print("wrote", path)


def p(x, y):
    return (x * S, y * S)


def upgrade():
    im, d = canvas()
    # two chevrons, each a thick V turned up
    for top in (34, 104):
        d.polygon([p(128, top), p(218, top + 76), p(218, top + 116), p(128, top + 40), p(38, top + 116), p(38, top + 76)], fill=WHITE)
    # a bar under them
    d.rounded_rectangle([p(46, 206), p(210, 230)], radius=6 * S, fill=WHITE)
    save(im, "ri_upgrade.png")


def magazine():
    # drawn on a larger sheet (the curve runs past 256), then cropped to the shape and squared
    im = Image.new("RGBA", (2 * N, 2 * N), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    # the magazine body: a curved box (front curve to the left), drawn as a polygon along two arcs
    import math
    outer, inner = [], []
    cx, cy, r0, r1 = 460, 260, 250, 168        # curve centre right of the icon: the body bends forward
    a0, a1 = math.radians(150), math.radians(208)
    steps = 24
    for i in range(steps + 1):
        a = a0 + (a1 - a0) * i / steps
        outer.append(p(cx + r0 * math.cos(a), cy - r0 * math.sin(a) * -1))
        inner.append(p(cx + r1 * math.cos(a), cy - r1 * math.sin(a) * -1))
    d.polygon(outer + inner[::-1], fill=WHITE)
    # window slots cut out of the side
    for k in range(3):
        a = a0 + (a1 - a0) * (0.3 + 0.2 * k)
        r = (r0 + r1) / 2
        x, y = cx + r * math.cos(a), cy + r * math.sin(a)
        d.ellipse([p(x - 9, y - 9), p(x + 9, y + 9)], fill=(0, 0, 0, 0))
    # the top round, a bullet tip poking out
    top_a = a1
    tx, ty = cx + (r0 + r1) / 2 * math.cos(top_a), cy + (r0 + r1) / 2 * math.sin(top_a)
    d.rounded_rectangle([p(tx - 34, ty - 52), p(tx + 34, ty - 10)], radius=8 * S, fill=WHITE)
    d.polygon([p(tx - 22, ty - 56), p(tx + 22, ty - 56), p(tx + 8, ty - 84), p(tx - 8, ty - 84)], fill=WHITE)
    im = im.crop(im.getbbox())
    w, h = im.size
    side = int(max(w, h) * 1.12)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.alpha_composite(im, ((side - w) // 2, (side - h) // 2))
    save(sq.resize((N, N), Image.LANCZOS), "ri_magazine.png")


upgrade()
magazine()
