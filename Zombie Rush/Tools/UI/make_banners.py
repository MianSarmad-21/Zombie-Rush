"""Profile banners in four tiers, from simple to rich (Pillow + numpy), 1024 x 256, no title text.
Run: python Tools/UI/make_banners.py  -> Blender/Season1/Banners/Extra/<tier>_<name>.png and a contact sheet.

common     a two-colour gradient and one diagonal stripe
rare       a two-tone diagonal split, a pattern in the colour side (hex grid, hazard stripes, camo, scanlines)
epic       rare + a soft glow behind an emblem (the game's 3D badge / medal / booster pictures) and light streaks
legendary  epic + a light burst, sparks, a bright edge band and a gold frame
"""
import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
OUT = os.path.join(ROOT, "Blender", "Season1", "Banners", "Extra")
ICONS = os.path.join(ROOT, "Assets", "UI", "Pass", "Icons")
BADGES = os.path.join(ROOT, "Assets", "UI", "Icons", "Season1", "Badges")
W, H = 1024, 256
os.makedirs(OUT, exist_ok=True)

THEMES = {  # name: (dark, colour, accent)
    "toxic": ((8, 18, 8), (60, 170, 20), (170, 255, 60)),
    "blood": ((20, 4, 6), (150, 15, 20), (255, 90, 60)),
    "frost": ((6, 12, 24), (30, 110, 200), (140, 220, 255)),
    "inferno": ((22, 8, 2), (200, 80, 10), (255, 200, 60)),
    "royal": ((12, 6, 24), (110, 40, 190), (220, 150, 255)),
    "gold": ((20, 14, 4), (170, 120, 30), (255, 220, 120)),
    "steel": ((12, 14, 16), (80, 90, 100), (200, 210, 220)),
    "hazard": ((18, 16, 4), (220, 170, 10), (255, 235, 120)),
}


def grad(c0, c1, horizontal=True):
    t = np.linspace(0, 1, W if horizontal else H)
    t = t[None, :, None] if horizontal else t[:, None, None]
    return np.array(c0, np.float32) * (1 - t) + np.array(c1, np.float32) * t + np.zeros((H, W, 3), np.float32)


def split_mask(x0, slope=0.35):
    yy, xx = np.mgrid[0:H, 0:W]
    return ((xx - x0) + (yy - H / 2) * slope > 0).astype(np.float32)


def pattern(kind, rnd):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    if kind == "hex":
        s = 26.0
        q = (xx / s + yy / (s * 1.732)) % 1; r = (yy / (s * 0.866)) % 1
        return ((np.minimum(q, 1 - q) < 0.06) | (np.minimum(r, 1 - r) < 0.06)).astype(np.float32)
    if kind == "stripes":
        return (((xx + yy) // 34) % 2).astype(np.float32)
    if kind == "scan":
        return ((yy % 6) < 2).astype(np.float32)
    small = Image.fromarray((np.random.default_rng(rnd.randint(0, 999)).random((H // 24, W // 24)) * 255).astype(np.uint8))
    n = np.asarray(small.resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6)), np.float32) / 255
    return (n > 0.55).astype(np.float32)                                       # camo blobs


def glow(cx, cy, r, color, strength=1.0):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.hypot(xx - cx, yy - cy) / r
    return np.clip(1 - d, 0, 1)[..., None] ** 2 * np.array(color, np.float32) * strength


def paste_icon(img, path, cx, cy, size):
    if not os.path.exists(path): return
    ic = Image.open(path).convert("RGBA"); ic.thumbnail((size, size), Image.LANCZOS)
    img.alpha_composite(ic, (int(cx - ic.width / 2), int(cy - ic.height / 2)))


def finish(arr):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB").convert("RGBA")


def banner(tier, theme, emblem, pat, seed):
    rnd = random.Random(seed)
    dark, col, acc = THEMES[theme]
    a = grad(dark, tuple(c * 0.6 for c in col))                                 # every tier: a gradient
    if tier == "common":
        m = split_mask(W * 0.62, 0.5) - split_mask(W * 0.66, 0.5)               # one stripe
        a = a * (1 - m[..., None]) + np.array(acc, np.float32) * m[..., None] * 0.8
        return finish(a)
    split = split_mask(W * 0.42)
    side = grad(tuple(c * 0.5 for c in col), col)
    p = pattern(pat, rnd)[..., None]
    side = side * (1 - p * 0.25) + np.array(acc, np.float32) * p * 0.12
    a = a * (1 - split[..., None]) + side * split[..., None]
    edge = split_mask(W * 0.42) - split_mask(W * 0.445)
    a = a * (1 - edge[..., None]) + np.array(acc, np.float32) * edge[..., None]
    if tier == "rare":
        return finish(a)
    ex, ey = W * 0.8, H * 0.5
    a = a + glow(ex, ey, 260, acc, 0.6)
    for i in range(5):                                                         # light streaks
        y = rnd.uniform(0.15, 0.85) * H
        a = a + glow(rnd.uniform(0.5, 1.0) * W, y, rnd.uniform(60, 160), acc, 0.15)
    if tier == "legendary":
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        ang = np.arctan2(yy - ey, xx - ex)
        rays = (np.sin(ang * 16) > 0.6).astype(np.float32) * np.clip(1 - np.hypot(xx - ex, yy - ey) / 420, 0, 1)
        a = a + rays[..., None] * np.array(acc, np.float32) * 0.35
        band = split_mask(W * 0.47) - split_mask(W * 0.49)
        a = a + band[..., None] * np.array(acc, np.float32) * 0.6
    img = finish(a)
    # no emblem: the banner is pure design (the profile card puts the player on it)
    if tier == "legendary":
        d = ImageDraw.Draw(img)
        for i in range(45):                                                    # sparks
            x, y, r = rnd.uniform(0.4, 1) * W, rnd.uniform(0, 1) * H, rnd.uniform(1.5, 3.5)
            d.ellipse([x - r, y - r, x + r, y + r], fill=tuple(int(c) for c in acc) + (230,))
        gold = (230, 180, 80, 255)
        d.rectangle([2, 2, W - 3, H - 3], outline=gold, width=5)
        d.rectangle([10, 10, W - 11, H - 11], outline=(255, 230, 160, 160), width=1)
        for cx in (0, W):                                                      # corner pieces
            for cy in (0, H):
                d.polygon([(cx, cy), (cx + (40 if cx == 0 else -40), cy), (cx, cy + (40 if cy == 0 else -40))], fill=gold)
    return img


def emb(name):
    for folder in (ICONS, BADGES):
        p = os.path.join(folder, name + ".png")
        if os.path.exists(p): return p
    return ""


PLAN = [  # tier, name, theme, emblem, pattern
    ("common", "dusk", "steel", "", ""), ("common", "toxic", "toxic", "", ""), ("common", "ember", "inferno", "", ""), ("common", "ice", "frost", "", ""),
    ("rare", "hexlab", "toxic", "", "hex"), ("rare", "caution", "hazard", "", "stripes"), ("rare", "nightops", "steel", "", "camo"), ("rare", "signal", "frost", "", "scan"),
    ("epic", "bloodmoon", "blood", emb("badge.skullcrack"), "camo"), ("epic", "voltage", "frost", emb("booster_ammo"), "scan"), ("epic", "royalguard", "royal", emb("badge.braineater"), "hex"), ("epic", "wildfire", "inferno", emb("booster_damage"), "stripes"),
    ("legendary", "patientzero", "toxic", emb("badge.patientzero"), "hex"), ("legendary", "goldenreign", "gold", emb("medal_1"), "stripes"), ("legendary", "deathmarch", "blood", emb("badge.skullcrack"), "camo"), ("legendary", "lifeline", "royal", emb("booster_health"), "scan"),
]

sheet = Image.new("RGBA", (W, H * len(PLAN) // 2 // 2 * 2), (20, 20, 22, 255))
sheet = Image.new("RGBA", (W * 2, H * (len(PLAN) // 2)), (20, 20, 22, 255))
for i, (tier, name, theme, emblem, pat) in enumerate(PLAN):
    im = banner(tier, theme, emblem, pat or "hex", i * 7 + 3)
    im.save(os.path.join(OUT, f"{tier}_{name}.png"))
    sheet.alpha_composite(im, ((i % 2) * W, (i // 2) * H))
sheet.convert("RGB").resize((W, H * len(PLAN) // 4)).save(os.path.join(OUT, "_sheet.png"))
print("banners:", len(PLAN))


# the profile card's default banner (worn when nothing else is): dark steel, a thin cool stripe and faint scanlines
def default_banner():
    a = grad((14, 16, 20), (42, 48, 58))
    m = split_mask(W * 0.7, 0.5) - split_mask(W * 0.715, 0.5)
    a = a * (1 - m[..., None]) + np.array((120, 140, 160), np.float32) * m[..., None]
    a = a * (1 - pattern("scan", random.Random(1))[..., None] * 0.08)
    return finish(a)

default_banner().save(os.path.join(ROOT, "Assets", "UI", "Pass", "Icons", "banner_default.png"))
print("default banner")
