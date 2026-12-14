"""The base's emblem in the Rush set (512 x 512, flat white, see-through), drawn 4x big and scaled down:
  Assets/UI/Rush/Icons/ri_haven.png   a shield with battlements on top and a gate arch in it (the fortress)
For the floating HAVEN emblem over the base (UI/SafeZoneLabel.cs, Editor/SafeZoneLabelTools.cs tints it).
Run from the project folder: python Tools/UI/make_icon_haven.py
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "UI", "Rush", "Icons", "ri_haven.png")
S = 4
N = 512 * S
WHITE = (255, 255, 255, 255)
CLEAR = (0, 0, 0, 0)


def p(x, y):
    return (x * S, y * S)


def shield(d, inset, fill):
    """Shield outline: flat top, straight sides, curving to a point at the bottom."""
    import math
    l, r, t = 86 + inset, 426 - inset, 120 + inset
    pts = [p(l, t), p(r, t), p(r, 260)]
    # right curve down to the point
    for i in range(1, 21):
        a = i / 20
        x = r + (256 - r) * a
        y = 260 + (452 - inset * 1.4 - 260) * math.sin(a * math.pi / 2)
        pts.append(p(x, y))
    for i in range(19, -1, -1):
        a = i / 20
        x = l + (256 - l) * a
        y = 260 + (452 - inset * 1.4 - 260) * math.sin(a * math.pi / 2)
        pts.append(p(x, y))
    pts.append(p(l, 260))
    d.polygon(pts, fill=fill)


def main():
    im = Image.new("RGBA", (N, N), CLEAR)
    d = ImageDraw.Draw(im)
    # battlements along the top: merlons standing on the shield's top edge
    for x0 in (86, 166, 246, 326, 386):
        w = 40 if x0 != 386 else 40
        d.rectangle([p(x0, 64), p(x0 + w, 124)], fill=WHITE)
    shield(d, 0, WHITE)
    shield(d, 26, CLEAR)          # hollow it: a thick rim
    # the gate: an arch with a door line, in the middle of the shield
    d.rectangle([p(196, 250), p(316, 380)], fill=WHITE)
    d.ellipse([p(196, 190), p(316, 310)], fill=WHITE)
    d.rectangle([p(220, 262), p(292, 380)], fill=CLEAR)
    d.ellipse([p(220, 214), p(292, 286)], fill=CLEAR)
    d.rectangle([p(252, 250), p(260, 380)], fill=WHITE)     # the two doors
    # a little beacon light over the gate
    d.ellipse([p(240, 150), p(272, 182)], fill=WHITE)
    im.resize((512, 512), Image.LANCZOS).save(OUT)
    print("wrote", OUT)


if __name__ == "__main__":
    main()
