"""The skins card's selection outline: a thin line traced on the exact edge of the kit's row plate (rp_row), so it
sits on the card's frame at any size (sliced with the same border as rp_row).

Run:  python Tools/UI/make_row_line.py
Reads   Assets/UI/Rush/Menu/rp_row.png
Writes  Assets/UI/Rush/Menu/rn_row_line.png       white line, alpha = the plate's outer edge band
        Assets/UI/Rush/Menu/rn_row_line_glow.png  the same, blurred (a soft glow round it)
In Unity both are Sprites, Sliced, border 16 px all round (like rp_row), pixels per unit multiplier 1.6.
"""
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Assets", "UI", "Rush", "Menu", "rp_row.png")
OUT = os.path.join(ROOT, "Assets", "UI", "Rush", "Menu", "rn_row_line.png")
GLOW = os.path.join(ROOT, "Assets", "UI", "Rush", "Menu", "rn_row_line_glow.png")
WIDTH = 4     # line width in source pixels

a = np.asarray(Image.open(SRC).convert("RGBA"))[..., 3].astype(np.float32) / 255.0
solid = Image.fromarray(((a > 0.5) * 255).astype(np.uint8))
inner = solid.filter(ImageFilter.MinFilter(2 * WIDTH + 1))            # the plate shrunk by WIDTH
band = np.clip(np.asarray(solid, np.float32) - np.asarray(inner, np.float32), 0, 255)
line = Image.fromarray(band.astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7))
rgba = np.zeros(a.shape + (4,), np.uint8)
rgba[..., :3] = 255
rgba[..., 3] = np.asarray(line)
Image.fromarray(rgba).save(OUT)
glow = Image.fromarray(band.astype(np.uint8)).filter(ImageFilter.GaussianBlur(5))
g = np.zeros(a.shape + (4,), np.uint8)
g[..., :3] = 255
g[..., 3] = np.clip(np.asarray(glow, np.float32) * 1.6, 0, 255).astype(np.uint8)
Image.fromarray(g).save(GLOW)
print("wrote", OUT, GLOW)
