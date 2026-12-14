"""Art for the animated results screen (Rush kit, white, tinted in Unity):
  Assets/UI/Rush/Sprites/rn_rays.png    soft light rays from the centre (spins behind the rank badge)
  Assets/UI/Rush/Sprites/rn_burst.png   a bright round flash with a soft edge (rank up / down pop)
Run from the project folder: python Tools/UI/make_results_art.py
"""
import math
import os
import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Assets", "UI", "Rush", "Sprites")
N = 512
RAYS = 14            # light rays round the circle
RAY_SHARPNESS = 6.0  # higher = thinner rays


def grid():
    y, x = np.mgrid[0:N, 0:N].astype(np.float32)
    dx, dy = (x - N / 2 + 0.5) / (N / 2), (y - N / 2 + 0.5) / (N / 2)
    return np.sqrt(dx * dx + dy * dy), np.arctan2(dy, dx)


def save(alpha, name):
    a = np.clip(alpha, 0, 1)
    img = np.zeros((N, N, 4), np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a * 255).astype(np.uint8)
    path = os.path.join(OUT, name)
    Image.fromarray(img, "RGBA").save(path)
    print("wrote", path)


r, ang = grid()
rays = (0.5 + 0.5 * np.cos(ang * RAYS)) ** RAY_SHARPNESS
fade = np.clip(1 - r, 0, 1) ** 1.4 * np.clip(r / 0.12, 0, 1)       # dark middle (the badge sits there), soft rim
save(rays * fade, "rn_rays.png")
burst = np.clip(1 - r, 0, 1) ** 2.2
save(burst, "rn_burst.png")
