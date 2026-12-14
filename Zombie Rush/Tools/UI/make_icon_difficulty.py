"""Difficulty icons in the Rush set (256 x 256, flat white, see-through), made from the skull icon:
  Assets/UI/Rush/Icons/ri_diff_easy.png     one skull
  Assets/UI/Rush/Icons/ri_diff_medium.png   two skulls side by side
  Assets/UI/Rush/Icons/ri_diff_hard.png     three skulls, the middle one raised and bigger
For the CHOOSE DIFFICULTY cards in the lobby (Editor/DifficultyMenuTools.cs tints them).
Run from the project folder: python Tools/UI/make_icon_difficulty.py
"""
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ICONS = os.path.join(ROOT, "Assets", "UI", "Rush", "Icons")
S = 4
N = 256 * S


def skull(size):
    im = Image.open(os.path.join(ICONS, "ri_skull.png")).convert("RGBA")
    return im.resize((size, size), Image.LANCZOS)


def save(layout, name):
    """layout: (size as share of the icon, centre x share, centre y share) per skull, drawn back to front."""
    out = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    for size, cx, cy in layout:
        s = skull(int(N * size))
        out.alpha_composite(s, (int(N * cx - s.width / 2), int(N * cy - s.height / 2)))
    path = os.path.join(ICONS, name)
    out.resize((256, 256), Image.LANCZOS).save(path)
    print("wrote", path)


save([(0.78, 0.5, 0.5)], "ri_diff_easy.png")
save([(0.56, 0.3, 0.52), (0.56, 0.7, 0.52)], "ri_diff_medium.png")
save([(0.44, 0.2, 0.58), (0.44, 0.8, 0.58), (0.56, 0.5, 0.44)], "ri_diff_hard.png")
