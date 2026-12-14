"""Card and track art for the BATTLE PASS, GEMS store and LOCKER windows (premium-shooter look).
Run: python Tools/UI/make_pass_art.py   (Pillow + numpy) -> Assets/UI/Pass/*.png

tile_<rarity>.png   reward card: rounded dark glass, the rarity's colour rising from the bottom, a bright rarity
                    strip along the bottom edge, a thin lit border and a soft diagonal sheen
tile_premium.png    the premium row's card for coins / boosts: the same in gold
ready.png           claimable: a glowing gold frame drawn just outside a card (pulsed by the window)
dim.png             locked / claimed: a dark rounded veil over a card
node_on/off.png     tier number disc on the track (reached: gold; not yet: steel ring)
track.png           the track line between nodes
ribbon.png          gold corner ribbon for a gem pack's bonus
row_premium.png     the gold-tinted band behind the premium row; row_free.png the neutral one
header.png          season header: toxic-green haze, hazard stripes along the bottom, the biohazard emblem faint
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(__file__), "..", "..")
OUT = os.path.join(ROOT, "Assets", "UI", "Pass")
os.makedirs(OUT, exist_ok=True)
RARITY = {"common": (150, 160, 170), "rare": (60, 140, 255), "epic": (170, 80, 255), "legendary": (255, 180, 40),
          "premium": (255, 196, 60)}


def rounded(w, h, r):
    m = Image.new("L", (w, h), 0); ImageDraw.Draw(m).rounded_rectangle([0, 0, w - 1, h - 1], r, fill=255)
    return np.asarray(m, np.float32) / 255


def save(a, name):
    Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name))
    print("[pass art]", name)


def tile(name, col):
    W, H, R = 256, 320, 26
    y = np.linspace(0, 1, H)[:, None] * np.ones((1, W))
    x = np.ones((H, 1)) * np.linspace(0, 1, W)[None, :]
    c = np.array(col, np.float32) / 255
    base = np.array([0.055, 0.06, 0.07])
    rise = np.clip((y - 0.35) / 0.65, 0, 1) ** 1.6                    # rarity colour rising from the bottom
    rgb = base[None, None] * (1 - rise[..., None] * 0.9) + c[None, None] * rise[..., None] * 0.55
    sheen = np.clip(1 - np.abs((x - y * 0.8) - 0.1) / 0.18, 0, 1) * 0.06    # soft diagonal sheen
    rgb = rgb + sheen[..., None]
    strip = (y > 0.94).astype(np.float32)
    rgb = rgb * (1 - strip[..., None]) + c[None, None] * strip[..., None]
    mask = rounded(W, H, R)
    inner = rounded(W - 6, H - 6, R - 3); inner = np.pad(inner, ((3, 3), (3, 3)))
    border = np.clip(mask - inner, 0, 1)
    lit = 0.25 + 0.75 * (1 - y)                                        # border brighter at the top
    rgb = rgb * (1 - border[..., None]) + (c * 0.6 + 0.4)[None, None] * (border * lit)[..., None]
    save(np.dstack([rgb, mask]), f"tile_{name}.png")


def ready():
    W, H, pad = 256 + 48, 320 + 48, 24
    ring = Image.new("L", (W, H), 0); d = ImageDraw.Draw(ring)
    d.rounded_rectangle([pad - 4, pad - 4, W - pad + 3, H - pad + 3], 30, outline=255, width=7)
    glow = np.asarray(ring.filter(ImageFilter.GaussianBlur(9)), np.float32) / 255 * 1.8
    core = np.asarray(ring, np.float32) / 255
    a = np.clip(glow + core, 0, 1)
    col = np.array([1.0, 0.82, 0.3])
    rgb = np.ones((H, W, 3)) * col + core[..., None] * 0.25
    save(np.dstack([rgb, a]), "ready.png")


def dim():
    m = rounded(256, 320, 26)
    save(np.dstack([np.zeros((320, 256, 3)), m * 0.62]), "dim.png")


def node(name, on):
    S = 128
    yy, xx = np.mgrid[0:S, 0:S]; d = np.hypot(xx - S / 2 + 0.5, yy - S / 2 + 0.5) / (S / 2)
    a = np.clip((1 - d) * S / 3, 0, 1)
    if on:
        g = np.clip(1 - d, 0, 1)
        rgb = np.dstack([0.75 + 0.25 * g, 0.5 + 0.35 * g, 0.12 + 0.2 * g])
        ring = np.clip(1 - np.abs(d - 0.86) * 18, 0, 1)
        rgb = rgb * (1 - ring[..., None]) + np.array([1, 0.95, 0.7]) * ring[..., None]
    else:
        rgb = np.ones((S, S, 3)) * 0.09
        ring = np.clip(1 - np.abs(d - 0.86) * 14, 0, 1)
        rgb = rgb * (1 - ring[..., None]) + np.array([0.45, 0.47, 0.5]) * ring[..., None]
    save(np.dstack([rgb, a]), f"node_{name}.png")


def track():
    W, H = 256, 16
    y = np.linspace(-1, 1, H)[:, None] * np.ones((1, W))
    a = np.clip((1 - np.abs(y)) * 3, 0, 1)
    rgb = np.ones((H, W, 3)) * (0.75 + 0.25 * (1 - np.abs(y)))[..., None]
    save(np.dstack([rgb, a]), "track.png")


def ribbon():
    W, H = 256, 64
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.polygon([(0, 0), (W, 0), (W - 18, H / 2), (W, H), (0, H), (18, H / 2)], fill=(255, 190, 50, 255))
    d.line([(6, 6), (W - 6, 6)], fill=(255, 235, 160, 255), width=3)
    im.save(os.path.join(OUT, "ribbon.png")); print("[pass art] ribbon.png")


def row(name, col, alpha):
    W, H = 512, 128
    x = np.linspace(0, 1, W)[None, :] * np.ones((H, 1))
    c = np.array(col, np.float32) / 255
    a = (0.35 + 0.65 * (1 - x)) * alpha
    stripes = ((np.arange(W)[None, :] + np.arange(H)[:, None]) // 10 % 2) * 0.05 if name == "premium" else 0
    rgb = np.ones((H, W, 3)) * c + stripes[..., None] if name == "premium" else np.ones((H, W, 3)) * c
    save(np.dstack([rgb, a * rounded(W, H, 18)]), f"row_{name}.png")


def header():
    W, H = 1600, 280
    rng = np.random.default_rng(3)
    y = np.linspace(0, 1, H)[:, None] * np.ones((1, W)); x = np.ones((H, 1)) * np.linspace(0, 1, W)[None, :]
    haze = np.asarray(Image.fromarray((rng.random((H // 20, W // 20)) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)
                      .filter(ImageFilter.GaussianBlur(28)), np.float32) / 255
    haze = (haze - haze.min()) / max(1e-3, haze.max() - haze.min())
    g = np.clip(0.15 + 0.5 * (1 - x) * haze, 0, 1)
    rgb = np.dstack([0.02 + 0.12 * g, 0.05 + 0.45 * g, 0.02 + 0.06 * g])
    stripes = (((np.arange(W)[None, :] + np.arange(H)[:, None]) // 22) % 2).astype(np.float32) * (y > 0.88)
    rgb = rgb * (1 - (y > 0.88)[..., None] * 0.6) + np.array([0.95, 0.75, 0.05]) * (stripes * 0.9)[..., None]
    emb = os.path.join(ROOT, "Assets", "UI", "Icons", "Season1", "Badges", "badge.biohazard.png")
    a = rounded(W, H, 22)
    out = Image.fromarray(np.clip(np.dstack([rgb, a]) * 255, 0, 255).astype(np.uint8), "RGBA")
    if os.path.exists(emb):
        e = Image.open(emb).convert("RGBA").resize((380, 380))
        ea = np.asarray(e, np.float32); ea[..., 3] *= 0.22
        out.alpha_composite(Image.fromarray(ea.astype(np.uint8), "RGBA"), (W - 420, -50))
    out.save(os.path.join(OUT, "header.png")); print("[pass art] header.png")


for k, v in RARITY.items(): tile(k, v)
ready(); dim(); node("on", True); node("off", False); track(); ribbon()
row("premium", (255, 190, 60), 0.16); row("free", (255, 255, 255), 0.06)
header()
