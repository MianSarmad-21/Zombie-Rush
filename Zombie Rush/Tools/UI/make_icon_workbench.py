"""Workbench icon in the Rush set (256 x 256, flat white, see-through), drawn 4x big and scaled down for smooth edges:
  Assets/UI/Rush/Icons/ri_workbench.png   an open-end wrench crossed over the AK (ri_gun_rifle.png), for the floating
                                          sign over the base workbench (WorkbenchMarker) and anything that points at it
Run from the project folder: python Tools/UI/make_icon_workbench.py
"""
import math
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ICONS = os.path.join(ROOT, "Assets", "UI", "Rush", "Icons")
S = 4                       # supersampling
N = 256 * S
WHITE = (255, 255, 255, 255)
GUN_TILT = 35               # degrees the rifle is turned (muzzle up-right)
WRENCH_TILT = -40           # degrees the wrench is turned (head up-left)
GAP = 10 * S                # see-through outline cut around the wrench where it crosses the gun


def wrench(size):
    """An open-end wrench lying along +X (head on the right), on its own see-through sheet."""
    w, h = size, size // 3
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cy = h // 2
    hw = h * 0.16                                   # half the handle width
    d.rounded_rectangle([w * 0.06, cy - hw, w * 0.74, cy + hw], radius=int(hw), fill=WHITE)
    # the head: a round boss with a jaw opening cut out of its far side
    r = h * 0.42
    hx = w - r - w * 0.02
    d.ellipse([hx - r, cy - r, hx + r, cy + r], fill=WHITE)
    jaw = h * 0.17
    d.polygon([(hx - r * 0.15, cy - jaw), (w, cy - jaw * 1.6), (w, cy + jaw * 1.6), (hx - r * 0.15, cy + jaw)], fill=(0, 0, 0, 0))
    d.ellipse([hx - r * 0.15 - jaw, cy - jaw, hx - r * 0.15 + jaw, cy + jaw], fill=(0, 0, 0, 0))
    # a hole at the handle end
    hr = hw * 0.55
    d.ellipse([w * 0.06 + hw - hr, cy - hr, w * 0.06 + hw + hr, cy + hr], fill=(0, 0, 0, 0))
    return im


def main():
    out = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    gun = Image.open(os.path.join(ICONS, "ri_gun_rifle.png")).convert("RGBA")
    gw = int(N * 0.98)
    gun = gun.resize((gw, int(gun.height * gw / gun.width)), Image.LANCZOS).rotate(GUN_TILT, expand=True, resample=Image.BICUBIC)
    out.alpha_composite(gun, ((N - gun.width) // 2, (N - gun.height) // 2))

    wr = wrench(int(N * 0.9)).rotate(180 + WRENCH_TILT, expand=True, resample=Image.BICUBIC)
    pos = ((N - wr.width) // 2, (N - wr.height) // 2)
    # cut a see-through outline around the wrench so the two shapes read apart, then lay the wrench on top
    alpha = wr.split()[3]
    grown = alpha
    from PIL import ImageFilter
    grown = alpha.filter(ImageFilter.MaxFilter(GAP * 2 + 1))
    hole = Image.new("L", out.size, 0); hole.paste(grown, pos)
    a = out.split()[3]
    a = Image.composite(Image.new("L", out.size, 0), a, hole)
    out.putalpha(a)
    out.alpha_composite(wr, pos)

    path = os.path.join(ICONS, "ri_workbench.png")
    out.resize((256, 256), Image.LANCZOS).save(path)
    print("wrote", path)


if __name__ == "__main__":
    main()
