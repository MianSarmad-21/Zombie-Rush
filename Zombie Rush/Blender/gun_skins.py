"""Paints the gun skins from the baked masks (Blender/gun_skin_masks.py) and each gun's own game textures.

Run (from the project folder, plain Python with numpy + Pillow):
  python Blender/gun_skins.py [--gun Pistol|Rifle] [SkinName ...]        (no names = every skin; gun default Pistol)

Reads   Blender/Skins/Masks/<Gun>/<Part>_MaskA..D.png and the gun's game textures (GUNS below)
Writes  Blender/Skins/<Gun>/<Skin>/<Gun>_<Skin>_<Part>_Albedo.png       (sRGB)
                                   <Gun>_<Skin>_<Part>_MetalSmooth.png  (R metallic, A smoothness: Unity URP Lit)
                                   <Gun>_<Skin>_<Part>_Emission.png     (glowing skins only)
                                   skin.json  (shop name, rarity, prices, glow, effects: INFO below; the parts and the
                                               game materials they replace)
The normal maps stay the gun's own. Pistol parts: Frame (lower, grip, trigger guard), Slide (top, barrel, sights).
Rifle: one Body sheet (wood found by MaskD).

Each skin is one function below: colours and amounts are at the top of it.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MASKS = os.path.join(PROJECT, "Blender", "Skins", "Masks")
OUT = os.path.join(PROJECT, "Blender", "Skins")
# per gun: parts -> (texture prefix under Assets/Models, the game material the skin replaces)
# grid: Voltage's trace grid (rows up the gun, columns along it); grip: find the pistol's black grip panels; size: the
# skin textures' size (the game caps gun textures at 2048)
GUNS = {
    "Pistol": dict(parts={
        "Frame": ("2026-11-10_FPArms/FP_Pistol_Own/FP2_GunFrame", "Assets/Models/2026-11-10_FPArms/FP_Pistol_Own/FP2_GunFrame.mat"),
        "Slide": ("2026-11-10_FPArms/FP_Pistol_Own/FP2_GunSlide", "Assets/Models/2026-11-10_FPArms/FP_Pistol_Own/FP2_GunSlide.mat")},
        grid=(13.0, 18.0), grip=True, size=2048),
    "Rifle": dict(parts={
        "Body": ("2026-11-09_Guns/Rifle/Rifle", "Assets/Models/2026-11-09_Guns/Rifle/Materials/Rifle.mat")},
        grid=(12.0, 64.0), grip=False, size=2048),
    # first person shows the pack's Remington, third person the Meshy shotgun: a skin paints both
    "Shotgun": dict(parts={
        "Remington": ("2026-11-10_FPArms/FP_Shotgun_Own/FP3_Remington", "Assets/Models/2026-11-10_FPArms/FP_Shotgun_Own/FP3_Remington.mat"),
        "Body": ("2026-11-09_Guns/Shotgun/Shotgun", "Assets/Models/2026-11-09_Guns/Shotgun/Materials/Shotgun.mat")},
        grid=(12.0, 60.0), grip=False, size=2048),
    # turret and grenade skins (cosmetics, not guns): same painter; albedo / ms name the textures when they don't
    # follow <prefix>_Albedo / _MetalSmooth (ms None = plain painted metal)
    "Turret": dict(parts={
        "Body": ("Sci-fi turrets/Textures/Canon", "Assets/Weapons/Materials/Turrets_URP.mat")},
        albedo="Sci-fi turrets/Textures/Canon_d.png", ms=None, grid=(12.0, 40.0), grip=False, size=2048),
    "Grenade": dict(parts={
        "Body": ("2026-11-18_Grenade/Grenade", "Assets/Models/2026-11-18_Grenade/Grenade.mat")},
        grid=(8.0, 8.0), grip=False, size=1024),
}
GAME = os.path.join(PROJECT, "Assets", "Models")


def load(path, mode="RGBA"):
    return np.asarray(Image.open(path).convert(mode), np.float32) / 255.0


def save(a, path):
    a = np.clip(a, 0, 1)
    mode = "RGBA" if a.shape[-1] == 4 else "RGB"
    Image.fromarray((a * 255 + 0.5).astype(np.uint8), mode).save(path)


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def rgb(*c):
    return np.array(c, np.float32)


def blur(a, r):
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    return np.asarray(im.filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


class Part:
    """One gun part's inputs: the game textures and the masks, at the same size."""

    def __init__(self, gun, name):
        self.gun, self.name = gun, name
        spec = GUNS[gun]
        prefix = os.path.join(GAME, spec["parts"][name][0])
        n = spec["size"]
        def fit(m):
            if m.shape[:2] == (n, n): return m
            return np.asarray(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).resize((n, n), Image.LANCZOS), np.float32) / 255
        A = os.path.join(PROJECT, "Assets", spec["albedo"]) if spec.get("albedo") else prefix + "_Albedo.png"
        self.albedo = fit(load(A))
        if "ms" in spec and spec["ms"] is None:
            self.ms = np.zeros((n, n, 4), np.float32); self.ms[..., 0] = 0.6; self.ms[..., 3] = 0.45
        else:
            self.ms = fit(load(prefix + "_MetalSmooth.png"))
        masks = os.path.join(MASKS, gun)
        a = fit(load(os.path.join(masks, f"{name}_MaskA.png"), "RGB"))
        b = fit(load(os.path.join(masks, f"{name}_MaskB.png"), "RGB"))
        c = fit(load(os.path.join(masks, f"{name}_MaskC.png"), "RGB"))
        dp = os.path.join(masks, f"{name}_MaskD.png")
        self.wood = fit(load(dp, "RGB"))[..., 0] if os.path.exists(dp) else np.zeros((n, n), np.float32)
        self.grid = spec["grid"]
        self.n1, self.n2, self.cells = a[..., 0], a[..., 1], a[..., 2]
        self.edge, self.ao, self.fine = b[..., 0], b[..., 1], b[..., 2]
        self.across, self.along = c[..., 0], c[..., 1]   # side to side, muzzle to back (0..1 over the gun)
        self.height = c[..., 2]                      # 0 bottom of the grip .. 1 top of the slide
        used = self.n1 > 0.01
        # the original paint's light and dark (scratches, lettering, grip texture) as a factor around 1
        lum = self.albedo[..., :3] @ rgb(0.2126, 0.7152, 0.0722)
        med = np.median(lum[used]) if used.any() else 0.5
        self.detail = np.clip(lum / max(med, 1e-3), 0.55, 1.5) ** 0.7
        self.used = used
        # the pistol's black textured grip panels (the darkest paint on the gun)
        self.grip = 1 - smooth(0.07, 0.13, blur(lum, 2)) if spec["grip"] else np.zeros_like(lum)
        # second-pass masks (gun_skin_masks.py kinds E, F, G): scratches, dust, streaks, engraving, pits, drift, normal
        e = fit(load(os.path.join(masks, f"{name}_MaskE.png"), "RGB"))
        f = fit(load(os.path.join(masks, f"{name}_MaskF.png"), "RGB"))
        g = fit(load(os.path.join(masks, f"{name}_MaskG.png"), "RGB"))
        hp = os.path.join(masks, f"{name}_MaskH.png")
        if os.path.exists(hp):                       # MaskC is 8-bit: add MaskH's fine part for an exact position
            h = np.asarray(Image.open(hp).convert("RGB"), np.float32) / 255.0
            if h.shape[0] != n: h = fit(h)
            cpos = np.stack([self.across, self.along, self.height], -1) * 255.0
            k = np.round(cpos - h)
            exact = (k + h) / 255.0
            self.across, self.along, self.height = exact[..., 0], exact[..., 1], exact[..., 2]
        self.scratch = np.clip(e[..., 0] * 2.4, 0, 1)
        self.up = e[..., 1]
        self.streak = e[..., 2]
        self.swirl, self.pit, self.drift = f[..., 0], f[..., 1], f[..., 2]
        nrm = g * 2 - 1
        self.nrm = nrm / np.maximum(np.linalg.norm(nrm, axis=-1, keepdims=True), 1e-4)
        import json
        bx = json.load(open(os.path.join(masks, f"{name}_Box.json")))
        self.box, self.pattern = bx["box"], bx["pattern"]
        self.lo = bx.get("lo", [0.0, 0.0, 0.0])
        self.siblings = [self]
        # flat-pattern coordinates in "pattern lengths" (the same size on every gun) for each axis
        self.mx = self.across * self.box[0] / self.pattern
        self.my = self.along * self.box[1] / self.pattern
        self.mz = self.height * self.box[2] / self.pattern
        w = np.abs(self.nrm) ** 4
        self.tri = w / np.maximum(w.sum(-1, keepdims=True), 1e-4)   # how much each face looks along x, y, z

    def triplanar(self, fn):
        """A flat 2D pattern fn(u, v) laid on every face from its closest side, so it never smears along a face."""
        return (fn(self.my, self.mz) * self.tri[..., 0] + fn(self.mx, self.mz) * self.tri[..., 1]
                + fn(self.my, self.mx) * self.tri[..., 2])

    def side(self):
        """1 on the gun's flat left and right faces (where stencils go), 0 elsewhere."""
        return smooth(0.62, 0.85, np.abs(self.nrm[..., 0]))

    def pct(self, a, p):
        return np.percentile(a[self.used], p)

    def write(self, skin, albedo, metal, smoothness, emission=None):
        d = os.path.join(OUT, self.gun, skin); os.makedirs(d, exist_ok=True)
        base = f"{self.gun}_{skin}_{self.name}"
        save(np.dstack([albedo, np.ones(albedo.shape[:2], np.float32)]), os.path.join(d, base + "_Albedo.png"))
        m = np.clip(metal, 0, 1)
        save(np.dstack([m, m, m, np.clip(smoothness, 0, 1)]), os.path.join(d, base + "_MetalSmooth.png"))
        if emission is not None:
            save(emission, os.path.join(d, base + "_Emission.png"))
        print(f"[skins] {skin} {self.name} written", flush=True)


FONTS = os.path.join(PROJECT, "Assets", "UI", "Fonts")
SYMBOLS = "C:/Windows/Fonts/seguisym.ttf"     # Segoe UI Symbol: the biohazard and lightning glyphs


def wear_mask(p, amount, breakup=0.5):
    """Where paint has rubbed off: sharp edges, broken up by fine noise so it isn't a clean outline."""
    raw = smooth(0.25, 0.75, p.edge) * smooth(breakup - 0.12, breakup + 0.12, p.fine + (amount - 0.5) * 0.5)
    return np.clip(raw, 0, 1)


def bare_steel(p):
    """The metal under the paint: the gun's own gunmetal, a little brighter."""
    return np.clip(p.albedo[..., :3] * 1.35 + 0.05, 0, 1)


# ------------------------------------------------------------------------------------------------ shared layers

def chips(p, amount):
    """Paint chipped off in two depths: (primer showing, bare steel showing). Chips start on sharp edges and spread
    onto flat faces as small round flakes where the pitting mask clusters."""
    e = smooth(0.18, 0.7, p.edge)
    breakup = p.fine + (p.pit - 0.5) * 0.5 + (amount - 0.5) * 0.6
    primer = e * smooth(0.42, 0.52, breakup)
    steel = e * smooth(0.52, 0.6, breakup)
    flakes = (1 - smooth(0.0, 0.09 * amount, p.pit)) * smooth(0.62, 0.7, p.n2)   # flakes in patches on flat faces
    primer = np.clip(primer + flakes, 0, 1)
    steel = np.clip(steel + (1 - smooth(0.0, 0.05 * amount, p.pit)) * smooth(0.66, 0.72, p.n2), 0, 1)
    return primer, steel


def scratch_mask(p, amount):
    """Thin scratches through the paint, thinned out so they come in groups, not evenly everywhere."""
    return np.clip(p.scratch * smooth(0.3, 0.6, p.n1 * 0.6 + p.fine * 0.4) * amount * 1.4, 0, 1)


def finish(p, paint, metal, sm, wear=0.5, primer=None, scratches=0.6, dust=0.4, grime=0.5, streaks=0.3,
           dust_col=None, steel_sm=0.62):
    """Puts the shared wear over a skin's paint: primer and steel in the chips, bright scratches, dirt in the
    cavities, dust on the top faces, dirty run-down streaks on the sides, and smoothness that varies a little."""
    primer = rgb(0.32, 0.31, 0.27) if primer is None else primer
    dust_col = rgb(0.52, 0.47, 0.39) if dust_col is None else dust_col
    steel_col = bare_steel(p)
    pr, st = chips(p, wear)
    sc = scratch_mask(p, scratches)
    st = np.clip(st + sc, 0, 1)
    pr3, st3 = pr[..., None], st[..., None]
    albedo = paint * (1 - pr3) + primer * pr3
    albedo = albedo * (1 - st3) + steel_col * st3
    metal = metal * (1 - pr) * (1 - st) + 0.15 * pr * (1 - st) + 0.95 * st
    sm = sm * (0.85 + 0.3 * p.drift) * (1 - st) + steel_sm * st
    cav = (1 - smooth(0.35, 0.95, p.ao)) * grime
    albedo = albedo * (1 - 0.55 * cav[..., None])
    run = smooth(0.58, 0.74, p.streak) * (1 - smooth(0.3, 0.8, p.up)) * streaks
    albedo = albedo * (1 - 0.3 * run[..., None])
    d = np.clip(smooth(0.25, 0.75, p.up) * (0.35 + 0.65 * smooth(0.45, 0.6, p.n1 * 0.5 + p.fine * 0.5)) + cav * 0.5,
                0, 1) * dust
    albedo = albedo * (1 - d[..., None]) + dust_col * d[..., None]
    metal = metal * (1 - d)
    sm = sm * (1 - 0.7 * d) * (1 - 0.3 * cav)
    return albedo, metal, sm


# ------------------------------------------------------------------------------------------------ stencils

_decals = {}


def decal(key):
    """A stencil as an alpha image (0..1) and its width / height."""
    if key in _decals: return _decals[key]
    from PIL import ImageDraw, ImageFont
    W, H = 1024, 256
    im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
    if key == "biohazard":
        W = H = 512; im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
        dr.text((W / 2, H / 2), "\u2623", fill=255, font=ImageFont.truetype(SYMBOLS, 460), anchor="mm")
    elif key == "voltage":
        W, H = 512, 460; im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
        dr.polygon([(W / 2, 8), (W - 8, H - 8), (8, H - 8)], fill=255)
        dr.polygon([(W / 2, 70), (W - 82, H - 50), (82, H - 50)], fill=0)
        dr.text((W / 2, H * 0.64), "\u26A1", fill=255, font=ImageFont.truetype(SYMBOLS, 250), anchor="mm")
    elif key == "unit":
        dr.text((W / 2, H / 2), "ZR-07", fill=255, font=ImageFont.truetype(os.path.join(FONTS, "BlackOpsOne-Regular.ttf"), 210), anchor="mm")
    elif key == "tally":
        W, H = 512, 256; im = Image.new("L", (W, H), 0); dr = ImageDraw.Draw(im)
        for i in range(4): dr.line([(70 + i * 80, 40), (60 + i * 80, 216)], fill=255, width=20)
        dr.line([(30, 190), (380, 60)], fill=255, width=20)
    elif key == "biohazard_word":
        dr.text((W / 2, H / 2), "BIOHAZARD", fill=255, font=ImageFont.truetype(os.path.join(FONTS, "BlackOpsOne-Regular.ttf"), 170), anchor="mm")
    elif key == "hv":
        dr.text((W / 2, H / 2), "HIGH VOLTAGE", fill=255, font=ImageFont.truetype(os.path.join(FONTS, "ShareTechMono-Regular.ttf"), 150), anchor="mm")
    a = np.asarray(im, np.float32) / 255.0
    _decals[key] = (a, W / H)
    return _decals[key]


def stamp(p, key, along, up, height, flip=False):
    """Where a stencil sits on both flat sides of the gun: centred at (along, up) in MaskC's 0..1 gun box, at most
    `height` pattern-lengths tall (wide stencils are made lower so they keep within height * 3.2 across).
    The far side is mirrored back so the stencil reads the right way from both sides."""
    a, aspect = decal(key)
    h, w = a.shape
    tall = height
    wy = tall * aspect * p.pattern / p.box[1]         # width as a share of the gun's length
    hz = tall * p.pattern / p.box[2]                  # height as a share of the gun's height
    u = (p.along - along) / wy + 0.5
    v = 1 - ((p.height - up) / hz + 0.5)
    face = p.nrm[..., 0] > 0
    if flip: face = ~face
    u = np.where(face, u, 1 - u)
    inside = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
    # bilinear sample, so the stencil's edges stay clean
    x = np.clip(u * (w - 1), 0, w - 1.001); y = np.clip(v * (h - 1), 0, h - 1.001)
    x0, y0 = x.astype(np.int32), y.astype(np.int32); fx, fy = x - x0, y - y0
    val = (a[y0, x0] * (1 - fx) * (1 - fy) + a[y0, x0 + 1] * fx * (1 - fy)
           + a[y0 + 1, x0] * (1 - fx) * fy + a[y0 + 1, x0 + 1] * fx * fy)
    out = np.where(inside, val, 0.0) * p.side()
    return out


def worn(p, m, amount=0.5):
    """A stencil rubbed and chipped like old spray paint."""
    return m * smooth(amount - 0.15, amount + 0.1, p.fine * 0.7 + p.n2 * 0.3 + 0.25) * (1 - smooth(0.4, 0.8, p.edge))


# stencil sizes (height in pattern lengths) and the stretch of the gun each one may sit in (share of the length
# from the muzzle) and height (rise, share of the gun's height). The spot itself is found: the flattest, emptiest side panel there that fits the stencil.
SPOTS = {"main": dict(height=0.11, span=(0.42, 0.68), rise=(0.5, 1.0)),
         "small": dict(height=0.06, span=(0.72, 0.98), rise=(0.3, 1.0))}
HEIGHT_SCALE = {"Pistol": 0.9}       # per gun, times the heights above


def find_spot(p, key, which):
    """The centre (along, up) of the largest flat side panel in the span that fits this stencil."""
    cache = p.__dict__.setdefault("_spots", {})
    if (key, which) in cache: return cache[(key, which)]
    a, aspect = decal(key)
    spec = SPOTS[which]
    height = spec["height"] * HEIGHT_SCALE.get(p.gun, 1.0)
    tall = min(height, height * 3.2 / aspect)
    wy = tall * aspect * p.pattern / p.box[1]; hz = tall * p.pattern / p.box[2]
    flat = (p.side() > 0.9) & (p.edge < 0.12) & p.used
    N = 200
    H, _, _ = np.histogram2d(p.along[flat], p.height[flat], bins=N, range=[[0, 1], [0, 1]])
    occ = (H > 0).astype(np.float32)
    # share of a stencil-sized window that is flat side panel (summed-area table)
    ky, kz = max(1, int(round(wy * N))), max(1, int(round(hz * N)))
    S = np.pad(occ.cumsum(0).cumsum(1), ((1, 0), (1, 0)))
    win = (S[ky:, kz:] - S[:-ky, kz:] - S[ky:, :-kz] + S[:-ky, :-kz]) / (ky * kz)
    cy = (np.arange(win.shape[0]) + ky / 2) / N
    lo, hi = spec["span"]
    win[(cy < lo) | (cy > hi), :] = -1
    cz = (np.arange(win.shape[1]) + kz / 2) / N
    r0, r1 = spec["rise"]
    win[:, (cz < r0) | (cz > r1)] = -1
    i, j = np.unravel_index(np.argmax(win), win.shape)
    cache[(key, which)] = ((i + ky / 2) / N, (j + kz / 2) / N, tall, float(win[i, j]))
    return cache[(key, which)]


MAIN_STENCIL_PART = {"Pistol": "Slide"}     # guns of two parts: the one big stencil goes on this part only


def spot(p, key, which="main", flip=False):
    if which == "main" and MAIN_STENCIL_PART.get(p.gun, p.name) != p.name:
        return np.zeros(p.along.shape, np.float32)
    along, up, tall, fill = find_spot(p, key, which)
    print(f"[skins] {p.gun} {p.name} {key} at along {along:.2f} up {up:.2f} (panel fill {fill:.2f})", flush=True)
    return stamp(p, key, along, up, tall, flip)


# ------------------------------------------------------------------------------------------------ skins

def desert_camo(p):
    """Three-tone desert camo sprayed by hand: soft overspray edges and spray speckle, a stencilled unit number,
    olive primer and steel in the chips, sand dust on everything that faces up."""
    SAND, TAN, BROWN = rgb(0.60, 0.49, 0.33), rgb(0.44, 0.33, 0.21), rgb(0.25, 0.18, 0.12)
    PRIMER = rgb(0.24, 0.26, 0.17)
    t1, t2 = p.pct(p.n1, 50), p.pct(p.n2, 70)
    spray = (p.fine - 0.5) * 0.05                               # speckle along the edges of each colour
    tan_core = smooth(t1 - 0.004, t1 + 0.004, p.n1 + spray)
    tan_halo = smooth(t1 - 0.04, t1 + 0.004, p.n1 + spray) * 0.35
    brown_core = smooth(t2 - 0.004, t2 + 0.004, p.n2 + spray)
    brown_halo = smooth(t2 - 0.035, t2 + 0.004, p.n2 + spray) * 0.3
    tan = np.clip(tan_core + tan_halo, 0, 1)[..., None]
    brown = np.clip(brown_core + brown_halo, 0, 1)[..., None]
    paint = SAND * (1 - tan) + TAN * tan
    paint = paint * (1 - brown) + BROWN * brown
    paint = paint * (0.9 + 0.2 * p.drift)[..., None] * np.clip(p.detail, 0.85, 1.15)[..., None]
    sten = worn(p, spot(p, "unit"), 0.45)[..., None]
    paint = paint * (1 - sten * 0.85) + rgb(0.06, 0.055, 0.045) * sten * 0.85
    albedo, metal, sm = finish(p, paint, np.zeros(paint.shape[:2], np.float32), np.full(paint.shape[:2], 0.2, np.float32),
                               wear=0.62, primer=PRIMER, scratches=0.6, dust=0.4, grime=0.65, streaks=0.35,
                               dust_col=rgb(0.62, 0.55, 0.42))
    tally = spot(p, "tally", "small")[..., None]                # kill tally scratched into the paint
    albedo = albedo * (1 - tally) + bare_steel(p) * tally
    metal = metal * (1 - tally[..., 0]) + 0.9 * tally[..., 0]
    p.write("DesertCamo", albedo, metal, sm)


# ------------------------------------------------------------------------------------------------ side-view artwork
# Premium skins are drawn like a real paint job: on a flat side view of the gun (its outline found from where the
# texture's pixels sit), then laid back onto the texture by each pixel's position along and up the gun.
REAL_LENGTH = {"Pistol": 0.19, "Rifle": 0.88, "Shotgun": 1.0, "Turret": 1.0, "Grenade": 0.12}     # metres, for line widths in millimetres
ART_W = 2048
_canvas = {}


class Canvas:
    """The gun's side view: W x H pixels over the length and height of every part sharing one coordinate space,
    S = the gun's outline (True inside), mm = pixels per millimetre."""

    def __init__(self, parts):
        self.parts = parts
        y0 = min(p.lo[1] for p in parts); y1 = max(p.lo[1] + p.box[1] for p in parts)
        z0 = min(p.lo[2] for p in parts); z1 = max(p.lo[2] + p.box[2] for p in parts)
        self.y0, self.sy, self.z0, self.sz = y0, y1 - y0, z0, z1 - z0
        self.W = ART_W
        self.H = int(round(ART_W * self.sz / self.sy))
        self.mm = ART_W / (REAL_LENGTH[parts[0].gun] * 1000.0)
        occ = np.zeros((self.H, self.W), np.float32)
        for p in parts:
            x, y = self.xy(p)
            ok = p.used
            np.add.at(occ, (np.clip(y[ok], 0, self.H - 1).astype(int), np.clip(x[ok], 0, self.W - 1).astype(int)), 1)
        im = Image.fromarray(((occ > 0) * 255).astype(np.uint8))
        k = max(3, int(self.mm * 1.2) | 1)
        im = im.filter(ImageFilter.MaxFilter(k)).filter(ImageFilter.MinFilter(k))
        self.S = np.asarray(im) > 127

    def xy(self, p):
        gy = p.lo[1] + p.along * p.box[1]; gz = p.lo[2] + p.height * p.box[2]
        return (gy - self.y0) / self.sy * (self.W - 1), (1 - (gz - self.z0) / self.sz) * (self.H - 1)

    def sample(self, p, art):
        """art (H x W or H x W x C) read back at every texture pixel (bilinear)."""
        x, y = self.xy(p)
        x = np.clip(x, 0, self.W - 1.001); y = np.clip(y, 0, self.H - 1.001)
        x0, y0 = x.astype(np.int32), y.astype(np.int32); fx, fy = x - x0, y - y0
        if art.ndim == 3: fx, fy = fx[..., None], fy[..., None]
        return (art[y0, x0] * (1 - fx) * (1 - fy) + art[y0, x0 + 1] * fx * (1 - fy)
                + art[y0 + 1, x0] * (1 - fx) * fy + art[y0 + 1, x0 + 1] * fx * fy)

    def band(self, x, gap_mm=3.0):
        """Top and bottom row of the gun's main body in column x: the first run of the outline from the top, so a
        magazine or grip hanging below a gap is left out (None where the column is empty)."""
        col = np.nonzero(self.S[:, int(np.clip(x, 0, self.W - 1))])[0]
        if not len(col): return None
        breaks = np.nonzero(np.diff(col) > gap_mm * self.mm)[0]
        return (col[0], col[breaks[0]] if len(breaks) else col[-1])


def canvas(p):
    key = (p.gun, SPACE.get(p.gun) or p.name)
    if key not in _canvas:
        group = [q for q in p.siblings if (SPACE.get(q.gun) or q.name) == key[1]]
        _canvas[key] = Canvas(group)
    return _canvas[key]


SPACE = {"Pistol": "shared"}      # parts drawn as one picture (the pistol's frame and slide share one side view)
_art = {}


def art(p, name, fn):
    """Draws a design once per side view and hands it to every part sharing it."""
    cv = canvas(p)
    key = (id(cv), name)
    if key not in _art: _art[key] = fn(cv)
    return cv, _art[key]


def layer(cv, scale=2):
    """A blank PIL layer at `scale` x the canvas size (drawn big, shrunk later: smooth edges)."""
    from PIL import ImageDraw
    im = Image.new("RGBA", (cv.W * scale, cv.H * scale), (0, 0, 0, 0))
    return im, ImageDraw.Draw(im)


def shrink(im, cv):
    return np.asarray(im.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255.0


FLAME_ROOT = {"Rifle": 0.3, "Shotgun": 0.36, "Pistol": 0.06}   # where the flames start, share of the length from the muzzle


def flame_art(cv):
    """Hot-rod flames: tongues that start near the front of the gun and lick back, pale yellow at the root, through
    orange, to deep red at the tips, each with a dark red pinstripe. Longer tongues are drawn first."""
    rng = np.random.default_rng(7)
    SC = 2
    im, dr = layer(cv, SC)
    STOPS = [(0.0, (255, 206, 52)), (0.18, (255, 150, 10)), (0.42, (236, 82, 4)), (0.7, (184, 30, 4)), (1.0, (110, 8, 4))]
    def col(t):
        for (a, ca), (b, cb) in zip(STOPS, STOPS[1:]):
            if t <= b:
                f = (t - a) / (b - a)
                return tuple(int(ca[i] * (1 - f) + cb[i] * f) for i in range(3))
        return STOPS[-1][1]
    tongues = []
    # one rank of big licks rooted along a wavy start line near the front, then a second rank of shorter ones on top
    for rank, (count, lmin, lmax, wmin, wmax) in enumerate([(8, 0.4, 0.62, 13, 19), (4, 0.2, 0.34, 9, 13)]):
        for i in range(count):
            x0 = (FLAME_ROOT.get(cv.parts[0].gun, 0.1) + 0.04 * rank + rng.uniform(-0.03, 0.03)) * cv.W
            L = rng.uniform(lmin, lmax) * cv.W
            b = None
            for tries in range(20):
                b = cv.band(x0 + rng.uniform(0.25, 0.45) * L)
                if b: break
            if not b: continue
            top, bot = b
            y0 = top + (i + 0.5) / count * (bot - top) + rng.uniform(-0.04, 0.04) * (bot - top)
            tall = bot - top                                 # keep each lick within the body it sits on
            w0 = min(rng.uniform(wmin, wmax) * cv.mm, tall * rng.uniform(0.18, 0.28))
            amp = min(rng.uniform(0.05, 0.09) * L, tall * 0.22)
            f = rng.uniform(0.7, 1.2); ph = rng.uniform(0, 6.28)
            curl = rng.choice([-1, 1]) * min(rng.uniform(0.07, 0.14) * L, tall * 0.45)
            tongues.append((L, x0, y0, w0, amp, f, ph, curl))
    tongues.sort(key=lambda t: -t[0])
    N = 90
    line_w = max(2, int(1.1 * cv.mm * SC))
    for L, x0, y0, w0, amp, f, ph, curl in tongues:
        t = np.linspace(0, 1, N)
        cx = x0 + t * L
        cy = y0 + amp * np.sin(2 * np.pi * f * t + ph) * t ** 0.7 + curl * t ** 3
        hw = w0 * (1 - t) ** 0.85 * (0.75 + 0.35 * np.sin(np.pi * np.clip(t * 1.6, 0, 1))) * np.sqrt(np.clip(t * 10, 0, 1)) + 0.3 * cv.mm
        dx, dy = np.gradient(cx), np.gradient(cy)
        n = np.hypot(dx, dy); nx, ny = -dy / n, dx / n
        up = np.stack([cx + nx * hw, cy + ny * hw], 1) * SC
        lo = np.stack([cx - nx * hw, cy - ny * hw], 1) * SC
        outline = [tuple(v) for v in np.concatenate([up, lo[::-1]])]
        dr.polygon(outline, fill=(110, 10, 5, 255))                     # pinstripe colour under the fill
        for k in range(N - 1):                                          # fill in short steps: colour runs root to tip
            quad = [tuple(up[k]), tuple(up[k + 1]), tuple(lo[k + 1]), tuple(lo[k])]
            c = col(t[k] ** 0.85)
            # inset the fill by the pinstripe width so the dark line shows round each tongue
            cxk, cyk = (up[k] + lo[k]) / 2, (up[k + 1] + lo[k + 1]) / 2
            shrink_k = max(0.0, 1 - line_w / max(1.0, np.linalg.norm(up[k] - lo[k])))
            q = [tuple(cxk + (up[k] - cxk) * shrink_k), tuple(cyk + (up[k + 1] - cyk) * shrink_k),
                 tuple(cyk + (lo[k + 1] - cyk) * shrink_k), tuple(cxk + (lo[k] - cxk) * shrink_k)]
            dr.polygon(q, fill=c + (255,))
    a = shrink(im, cv)
    return a


def inferno(p):
    """Hot-rod flames on deep gloss black with a fine metal flake under the clear coat: yellow at the roots, orange,
    then deep red at the tips, dark red pinstripes. Clear coat, barely worn."""
    cv, a = art(p, "flames", flame_art)
    f = cv.sample(p, a)
    fl, fc = f[..., 3], f[..., :3]
    flake = smooth(0.55, 0.9, p.fine) * 0.04
    base = rgb(0.018, 0.016, 0.016) + flake[..., None] * rgb(0.9, 0.5, 0.3)
    paint = base * (1 - fl[..., None]) + fc * fl[..., None]
    metal = 0.35 * (1 - fl)
    sm = np.full(fl.shape, 0.86, np.float32)
    albedo, metal, sm = finish(p, paint, metal, sm, wear=0.22, primer=rgb(0.12, 0.1, 0.09), scratches=0.25,
                               dust=0.05, grime=0.45, streaks=0.0, dust_col=rgb(0.2, 0.18, 0.16))
    root = fl * smooth(0.55, 0.95, fc[..., 1])                         # the yellow roots glow a little
    emission = np.clip(fc * (root * 0.12)[..., None], 0, 1)          # faint warmth only: the colours stay rich
    p.write("Inferno", albedo, metal, sm, emission)


def ooze_art(cv):
    """Toxic ooze: a band of goo along every upper edge of the gun, drips of different lengths running down from
    it with round ends, and a few bubbles. Returns (goo amount, drip-tip glow) as two layers."""
    rng = np.random.default_rng(11)
    S = cv.S
    top = S & ~np.vstack([np.zeros((1, cv.W), bool), S[:-1]])          # inside, with outside just above
    D = np.zeros((cv.H, cv.W), np.float32); prev = np.full(cv.W, 1e9, np.float32)
    for r in range(cv.H):
        cur = np.where(top[r], 0.0, prev + 1)
        cur = np.where(S[r], cur, 1e9)
        D[r] = cur; prev = cur
    x = np.arange(cv.W, dtype=np.float32)
    nb = np.asarray(Image.fromarray((rng.random(cv.W // 16 + 2) * 255).astype(np.uint8)[None]).resize((cv.W, 1), Image.BICUBIC), np.float32)[0] / 255
    size = float(np.clip(REAL_LENGTH[cv.parts[0].gun] / 0.88, 0.3, 1.0))  # small guns get smaller goo
    length = (1.0 + 2.5 * nb) * cv.mm * (0.5 + 0.5 * size)               # the goo band along each edge
    tipd = np.full(cv.W, 1e9, np.float32)
    for i in range(int(cv.W / (9 * cv.mm * (0.5 + 0.5 * size))) + 6):
        xd = rng.uniform(0, cv.W); wd = rng.uniform(1.6, 4.2) * cv.mm * (0.5 + 0.5 * size)
        Ld = rng.uniform(4, 30) * cv.mm * rng.choice([0.4, 1, 1, 1.6]) * size
        u = np.clip(1 - ((x - xd) / wd) ** 2, 0, 1) ** 0.5
        add = Ld * u
        length = np.maximum(length, add + (1.5 * cv.mm) * (u > 0))
        tipd = np.where(u > 0, np.minimum(tipd, np.abs(x - xd)), tipd)
    goo = 1 - smooth(-1.2, 1.2, D - length[None, :])
    tip = goo * smooth(0.55, 1.0, D / np.maximum(length[None, :], 1)) * (length[None, :] > 6 * cv.mm)
    # bubbles inside the goo
    bub = np.zeros_like(goo)
    ys, xs = np.nonzero(goo > 0.9)
    if len(xs):
        for i in rng.choice(len(xs), size=min(220, len(xs)), replace=False):
            r = rng.uniform(0.4, 1.3) * cv.mm
            y0, x0 = ys[i], xs[i]
            a0, a1 = int(max(0, y0 - r - 2)), int(min(cv.H, y0 + r + 3)); b0, b1 = int(max(0, x0 - r - 2)), int(min(cv.W, x0 + r + 3))
            yy, xx = np.mgrid[a0:a1, b0:b1]
            d = np.hypot(yy - y0, xx - x0)
            ring = np.clip(1 - np.abs(d - r) / 0.8, 0, 1)
            bub[a0:a1, b0:b1] = np.maximum(bub[a0:a1, b0:b1], ring)
    return np.dstack([goo, tip, bub * goo])


def toxic_glow(p):
    if p.gun in OBJECTS: return ooze_3d(p)
    """Gloss black with radioactive green ooze running down from every upper edge: wet and glowing, brightest at
    the drip ends, small bubbles in it, the metal stained green around it, and a glowing biohazard stencil."""
    BLACK = rgb(0.022, 0.028, 0.022)
    GOO, GOO_DARK, GLOW = rgb(0.46, 0.96, 0.10), rgb(0.16, 0.42, 0.03), rgb(0.55, 1.0, 0.12)
    cv, a = art(p, "ooze", ooze_art)
    o = cv.sample(p, a)
    goo, tip, bub = o[..., 0], o[..., 1], o[..., 2]
    stain = np.clip(blur(goo, 8) * 1.3 - goo, 0, 1)
    base = BLACK * (0.8 + 0.4 * p.drift)[..., None]
    base = base * (1 - stain[..., None] * 0.6) + rgb(0.06, 0.12, 0.03) * stain[..., None] * 0.6
    bio = worn(p, spot(p, "biohazard"), 0.35)
    base = base * (1 - bio[..., None]) + GOO * 0.75 * bio[..., None]
    albedo, metal, sm = finish(p, base, np.full(goo.shape, 0.25, np.float32), np.full(goo.shape, 0.78, np.float32),
                               wear=0.3, primer=rgb(0.1, 0.12, 0.1), scratches=0.4, dust=0.05, grime=0.5, streaks=0.0,
                               dust_col=rgb(0.2, 0.22, 0.18))
    edge_dark = smooth(0.0, 0.6, goo) * (1 - smooth(0.6, 1.0, goo))
    gc = GOO * (1 - edge_dark[..., None] * 0.6) + GOO_DARK * edge_dark[..., None] * 0.6
    gc = gc * (1 - bub[..., None] * 0.5) + rgb(0.8, 1.0, 0.5) * bub[..., None] * 0.5
    albedo = albedo * (1 - goo[..., None]) + gc * goo[..., None]
    metal = metal * (1 - goo)
    sm = sm * (1 - goo) + 0.95 * goo
    emission = GLOW * np.clip(goo * 0.35 + tip * 0.6 + bio * 0.5, 0, 1)[..., None]
    p.write("ToxicGlow", albedo, metal, sm, np.clip(emission, 0, 1))


def bolt_points(rng, a, b, depth, rough):
    pts = [np.array(a, float), np.array(b, float)]
    for d in range(depth):
        out = [pts[0]]
        for u, v in zip(pts, pts[1:]):
            m = (u + v) / 2; seg = v - u; L = np.hypot(*seg)
            nrm = np.array([-seg[1], seg[0]]) / max(L, 1e-6)
            out += [m + nrm * rng.normal(0, rough * L), v]
        pts = out
    return np.array(pts)


def lightning_art(cv):
    """Forked lightning drawn along the gun: three main bolts from the front to the back, jagged by midpoint
    displacement, with branches forking off. Layers: glow, bolt body, white-hot core."""
    rng = np.random.default_rng(5)
    from PIL import ImageDraw
    glow = Image.new("L", (cv.W, cv.H)); body = Image.new("L", (cv.W, cv.H)); core = Image.new("L", (cv.W, cv.H))
    dg, db, dc = ImageDraw.Draw(glow), ImageDraw.Draw(body), ImageDraw.Draw(core)
    def draw(pts, w):
        P = [tuple(v) for v in pts]
        dg.line(P, fill=255, width=max(2, int(w * 4))); db.line(P, fill=255, width=max(1, int(w)))
        dc.line(P, fill=255, width=max(1, int(w * 0.35)))
    def y_in(x, f):
        b = cv.band(x)
        return (b[0] + f * (b[1] - b[0])) if b else cv.H * 0.5
    for i, f in enumerate([0.2, 0.42, 0.62, 0.82]):
        xa, xb = rng.uniform(0, 0.08) * cv.W, rng.uniform(0.92, 1.0) * cv.W
        pts = bolt_points(rng, (xa, y_in(xa + 40, f + rng.uniform(-0.1, 0.1))), (xb, y_in(xb - 40, f + rng.uniform(-0.15, 0.15))), 8, 0.22)
        w = (1.6 if i == 1 else 1.2) * cv.mm
        draw(pts, w)
        for k in rng.choice(len(pts) - 1, size=7, replace=False):
            st = pts[k]; ang = rng.uniform(0.5, 1.1) * rng.choice([-1, 1]); L = rng.uniform(0.05, 0.16) * cv.W
            d = pts[min(k + 4, len(pts) - 1)] - st; base = np.arctan2(d[1], d[0])
            end = st + L * np.array([np.cos(base + ang), np.sin(base + ang)])
            draw(bolt_points(rng, st, end, 6, 0.25), w * 0.55)
    g = np.asarray(glow.filter(ImageFilter.GaussianBlur(3 * cv.mm)), np.float32) / 255
    b = np.asarray(body.filter(ImageFilter.GaussianBlur(0.4 * cv.mm)), np.float32) / 255
    c = np.asarray(core.filter(ImageFilter.GaussianBlur(0.25 * cv.mm)), np.float32) / 255
    return np.dstack([np.clip(g * 2.2, 0, 1), np.clip(b * 1.5, 0, 1), np.clip(c * 1.5, 0, 1)])


def voltage(p):
    """Anodised metal shading from deep blue at the muzzle to violet at the back, split by forked lightning (blue
    body, white-hot core, glow lighting the metal around it), electric-blue pinstriped edges and a warning stencil."""
    BLUE, VIOLET = rgb(0.05, 0.10, 0.30), rgb(0.16, 0.06, 0.30)
    BOLT, CORE = rgb(0.35, 0.68, 1.0), rgb(0.92, 0.97, 1.0)
    cv, a = art(p, "lightning", lightning_art)
    l = cv.sample(p, a)
    glow, body, core = l[..., 0], l[..., 1], l[..., 2]
    x, _ = cv.xy(p)
    t = np.clip(x / cv.W, 0, 1)[..., None]
    base = (BLUE * (1 - t) + VIOLET * t) * (0.85 + 0.3 * p.drift)[..., None]
    base = base * (1 - glow[..., None] * 0.5) + BOLT * 0.55 * glow[..., None] * 0.5
    sten = worn(p, np.maximum(spot(p, "voltage"), spot(p, "hv", "small")), 0.35)
    albedo, metal, sm = finish(p, base, np.full(glow.shape, 0.85, np.float32), np.full(glow.shape, 0.72, np.float32),
                               wear=0.28, primer=rgb(0.22, 0.22, 0.24), scratches=0.35, dust=0.05, grime=0.45,
                               streaks=0.0, dust_col=rgb(0.3, 0.3, 0.34))
    pin = smooth(0.55, 0.9, p.edge) * smooth(0.45, 0.55, p.fine)    # thin electric pinstripes on sharp edges
    albedo = albedo * (1 - sten[..., None]) + BOLT * 0.8 * sten[..., None]
    albedo = albedo * (1 - body[..., None]) + BOLT * body[..., None]
    albedo = albedo * (1 - core[..., None]) + CORE * core[..., None]
    metal = metal * (1 - body); sm = sm * (1 - body) + 0.4 * body
    emission = np.clip(BOLT * (body * 0.9 + glow * 0.28 + sten * 0.45 + pin * 0.25)[..., None] + CORE * core[..., None], 0, 1)
    p.write("Voltage", albedo, metal, sm, emission)


def scroll_art(cv):
    """Hand-engraved scrollwork: wavy vines running along the gun in bands, spirals curling off them, small leaves,
    and a border line just inside the gun's outline. Layers: cut (the engraved line), shine (its lit upper edge)."""
    rng = np.random.default_rng(3)
    from PIL import ImageDraw
    SC = 2
    cut = Image.new("L", (cv.W * SC, cv.H * SC)); dr = ImageDraw.Draw(cut)
    lw = max(3, int(0.7 * cv.mm * SC))
    gap = 17 * cv.mm
    for yb in np.arange(gap * 0.6, cv.H, gap):
        ph = rng.uniform(0, 6.28); amp = gap * 0.22
        xs = np.linspace(0, cv.W, 400)
        ys = yb + amp * np.sin(xs / (gap * 1.6) + ph)
        dr.line([(a * SC, b * SC) for a, b in zip(xs, ys)], fill=255, width=lw)
        for x0 in np.arange(rng.uniform(0, gap), cv.W, gap * 1.3):
            y0 = yb + amp * np.sin(x0 / (gap * 1.6) + ph)
            side = rng.choice([-1, 1]); r0 = gap * rng.uniform(0.34, 0.44)
            th = np.linspace(0, 3.4 * np.pi, 140)
            r = r0 * np.exp(-0.17 * th)
            cx, cy = x0 + r0 * 0.9, y0 + side * r0
            px = cx - r * np.cos(th); py = cy - side * r * np.sin(th)
            dr.line([(a * SC, b * SC) for a, b in zip(px, py)], fill=255, width=lw)
            for k in range(2):                                      # two small leaves off the stem
                lx = x0 + gap * rng.uniform(0.3, 0.55); ly = yb + amp * np.sin(lx / (gap * 1.6) + ph)
                L = gap * rng.uniform(0.18, 0.28); ang = rng.uniform(0.6, 1.1) * -side
                tt = np.linspace(0, 1, 30)
                bx = lx + L * tt * np.cos(ang * 0.4); by = ly + L * tt * np.sin(ang)
                wv = L * 0.18 * np.sin(np.pi * tt)
                dr.line([(a * SC, b * SC) for a, b in zip(bx, by - wv)], fill=255, width=lw)
                dr.line([(a * SC, b * SC) for a, b in zip(bx, by + wv)], fill=255, width=lw)
    c = np.asarray(cut.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255
    # border line just inside the outline
    S = Image.fromarray((cv.S * 255).astype(np.uint8))
    k1 = max(3, int(2.0 * cv.mm) | 1); k2 = max(k1 + 2, int(2.8 * cv.mm) | 1)
    e1 = np.asarray(S.filter(ImageFilter.MinFilter(k1)), np.float32) / 255
    e2 = np.asarray(S.filter(ImageFilter.MinFilter(k2)), np.float32) / 255
    border = np.clip(e1 - e2, 0, 1)
    c = np.maximum(c * e2, border)                                  # vines stay inside the border
    shine = np.clip(c - np.vstack([c[1:], c[-1:]]), 0, 1)              # the lit top edge of each cut
    return np.dstack([c, shine])


def worn_gold(p):
    """Polished gold plate hand-engraved with scrollwork (vines, spirals, leaves, a border line), black enamel in
    the cuts, bright where hands polish the edges, tarnished in the cavities. Wood stays varnished wood."""
    GOLD, BRIGHT = rgb(1.0, 0.78, 0.38), rgb(1.0, 0.90, 0.62)
    TARNISH = rgb(0.46, 0.32, 0.14)
    BLACK = rgb(0.03, 0.025, 0.02)
    cv, a = art(p, "scroll", scroll_art)
    s = cv.sample(p, a)
    eng = (s[..., 0] * smooth(0.4, 0.75, np.abs(p.nrm[..., 0])) * (1 - smooth(0.45, 0.8, p.edge)))[..., None]
    shine = (s[..., 1] * smooth(0.4, 0.75, np.abs(p.nrm[..., 0])))[..., None]
    polish = smooth(0.35, 0.85, p.edge)[..., None]
    tarn = (1 - smooth(0.35, 0.9, p.ao))[..., None]
    gold = GOLD * (0.9 + 0.1 * np.clip(p.detail, 0.6, 1.3)[..., None]) * (0.94 + 0.12 * p.drift[..., None])
    gold = gold * (1 - polish) + BRIGHT * polish
    gold = gold * (1 - tarn * 0.6) + TARNISH * tarn * 0.6
    gold = np.clip(gold + shine * 0.25, 0, 1)
    sc = scratch_mask(p, 0.35)
    gold_sm = 0.86 - 0.3 * tarn[..., 0] - 0.2 * sc + 0.08 * polish[..., 0]
    if p.gun == "Pistol" and p.name == "Frame":
        # black frame with the scrollwork inlaid in gold and gold rubbed onto the sharp edges
        black = BLACK * p.detail[..., None]
        e = np.clip(smooth(0.3, 0.8, p.edge) * smooth(0.4, 0.6, p.fine) * 0.9 + eng[..., 0], 0, 1)[..., None]
        albedo = black * (1 - e) + gold * e
        metal = e[..., 0]
        sm = 0.45 * (1 - e[..., 0]) + gold_sm * e[..., 0]
    else:
        albedo = gold * (1 - eng) + BLACK * eng
        metal = 1 - eng[..., 0] * 0.9
        sm = gold_sm * (1 - eng[..., 0]) + 0.3 * eng[..., 0]
        if p.gun == "Pistol":
            gp = p.grip[..., None]                                   # grip panels stay black polymer
            albedo = albedo * (1 - gp) + BLACK * p.detail[..., None] * gp
            metal = metal * (1 - gp[..., 0]); sm = sm * (1 - gp[..., 0]) + 0.35 * gp[..., 0]
    if p.wood.any():
        wood = p.wood[..., None]
        varnish = np.clip(p.albedo[..., :3] * 1.1, 0, 1) * (1 - 0.3 * tarn)
        albedo = albedo * (1 - wood) + varnish * wood
        metal = metal * (1 - p.wood)
        sm = sm * (1 - p.wood) + (0.62 - 0.2 * sc) * p.wood
    cav = (1 - smooth(0.35, 0.95, p.ao))
    albedo = albedo * (1 - 0.35 * cav[..., None])
    p.write("WornGold", albedo, metal, sm)


# ------------------------------------------------------------------------------------------------ season 1: toxic outbreak

def hazmat(p):
    if p.gun == "Turret": return hazmat_3d(p)
    """Hazmat (Rare): hazard-yellow paint over a black frame, black-and-yellow chevron bands at both ends, a BIOHAZARD
    stencil, worn to black primer on the edges and dusty on top."""
    YELLOW, BLACK = rgb(0.93, 0.70, 0.04), rgb(0.03, 0.03, 0.03)
    cv, stripes = art(p, "hazmat", hazmat_bands)
    s = cv.sample(p, stripes)
    paint = YELLOW * (0.9 + 0.2 * p.drift)[..., None] * np.clip(p.detail, 0.85, 1.15)[..., None]
    paint = paint * (1 - s[..., None]) + BLACK * s[..., None]
    if p.gun == "Pistol" and p.name == "Frame":                    # the pistol frame stays black polymer
        paint = BLACK * np.clip(p.detail, 0.7, 1.3)[..., None]
    sten = worn(p, spot(p, "biohazard_word"), 0.4)
    paint = paint * (1 - sten[..., None]) + BLACK * sten[..., None]
    albedo, metal, sm = finish(p, paint, np.zeros(s.shape, np.float32), np.full(s.shape, 0.42, np.float32),
                               wear=0.55, primer=rgb(0.06, 0.06, 0.06), scratches=0.55, dust=0.35, grime=0.6, streaks=0.4)
    p.write("Hazmat", albedo, metal, sm)


def hazmat_bands(cv):
    from PIL import ImageDraw
    SC = 2
    W, H = cv.W * SC, cv.H * SC
    stripes = Image.new("L", (W, H)); ds = ImageDraw.Draw(stripes)
    pitch = HAZMAT_PITCH.get(cv.parts[0].gun, 22) * cv.mm * SC   # one black + one yellow stripe
    x = -H
    while x < W:
        ds.polygon([(x, H), (x + pitch / 2, H), (x + pitch / 2 + H, 0), (x + H, 0)], fill=255)
        x += pitch
    band = Image.new("L", (W, H)); db = ImageDraw.Draw(band)
    edges = Image.new("L", (W, H)); de = ImageDraw.Draw(edges)
    lw = 1.4 * cv.mm * SC
    for x0, x1 in HAZMAT_BANDS.get(cv.parts[0].gun, [(0.03, 0.17), (0.84, 0.98)]):
        a, b = x0 * W, x1 * W
        db.rectangle([a, 0, b, H], fill=255)
        de.rectangle([a, 0, a + lw, H], fill=255); de.rectangle([b - lw, 0, b, H], fill=255)
    s = np.asarray(stripes, np.float32) / 255 * np.asarray(band, np.float32) / 255
    s = np.maximum(s, np.asarray(edges, np.float32) / 255)
    return np.asarray(Image.fromarray((s * 255).astype(np.uint8)).resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255


HAZMAT_PITCH = {"Pistol": 12, "Rifle": 24, "Shotgun": 24}       # millimetres
HAZMAT_BANDS = {"Pistol": [(0.02, 0.2)], "Rifle": [(0.3, 0.42), (0.86, 0.99)], "Shotgun": [(0.36, 0.5), (0.86, 0.99)]}


def tape_art(cv):
    """Quarantine tape: three yellow plastic strips wrapped across the gun at an angle, each printed with
    QUARANTINE · DO NOT ENTER in black, edges a little torn. Layers: tape, print."""
    from PIL import ImageDraw, ImageFont
    rng = np.random.default_rng(21)
    SC = 2
    W, H = cv.W * SC, cv.H * SC
    th = TAPE_WIDTH.get(cv.parts[0].gun, 24) * cv.mm * SC           # tape width
    font = ImageFont.truetype(os.path.join(FONTS, "Oswald-Bold.ttf"), int(th * 0.62))
    words = "QUARANTINE  •  DO NOT ENTER  •  "
    tape = Image.new("L", (W, H)); prt = Image.new("L", (W, H)); back = Image.new("L", (W, H))
    for xc, ang in TAPE_SPOTS.get(cv.parts[0].gun, [(0.3, 18), (0.58, -14), (0.85, 22)]):
        L = int(np.hypot(W, H) * 1.2)
        strip = Image.new("L", (L, int(th))); sp = Image.new("L", (L, int(th)))
        ImageDraw.Draw(strip).rectangle([0, 0, L, th], fill=255)
        d = ImageDraw.Draw(sp); x = 0
        while x < L:
            d.text((x, th / 2), words, fill=255, font=font, anchor="lm"); x += font.getlength(words)
        # torn edges: nibble the long edges with noise
        nb = (rng.random(L // 6 + 2) * 255).astype(np.uint8)
        nib = np.asarray(Image.fromarray(nb[None]).resize((L, 1), Image.BICUBIC), np.float32)[0] / 255
        a = np.asarray(strip, np.float32) / 255
        rows = np.arange(int(th))[:, None]
        cut = 0.9 * cv.mm * SC * nib[None, :]
        a = a * (rows >= cut) * (rows <= th - 1 - cut)
        strip = Image.fromarray((a * 255).astype(np.uint8))
        for im, dst in ((strip, tape), (sp, prt), (sp.transpose(Image.FLIP_LEFT_RIGHT), back)):
            r = im.rotate(ang, expand=True, resample=Image.BICUBIC)
            dst.paste(r, (int(xc * W - r.width / 2), int(H * 0.45 - r.height / 2)), r)
    t = np.asarray(tape.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255
    pr = np.asarray(prt.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255 * t
    bk = np.asarray(back.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255 * t
    return np.dstack([t, pr, bk])


TAPE_WIDTH = {"Pistol": 13, "Rifle": 26, "Shotgun": 26}         # millimetres
TAPE_SPOTS = {"Pistol": [(0.25, 22), (0.55, -16), (0.8, 18)], "Rifle": [(0.22, 16), (0.42, -18), (0.6, 14), (0.84, -20)],
              "Shotgun": [(0.3, 16), (0.5, -18), (0.68, 14), (0.88, -20)]}


def quarantine(p):
    """Quarantine (Epic): dark gunmetal wrapped in glossy yellow QUARANTINE tape (printed black text, torn edges),
    a red biohazard stencil and grime."""
    GUNMETAL, TAPE, INK, RED = rgb(0.10, 0.105, 0.11), rgb(0.96, 0.80, 0.06), rgb(0.02, 0.02, 0.02), rgb(0.62, 0.05, 0.04)
    cv, a = art(p, "tape", tape_art)
    t = cv.sample(p, a)
    tape = t[..., 0]
    ink = np.where(p.nrm[..., 0] > 0, t[..., 1], t[..., 2])         # the far side gets the mirrored print: reads right
    base = GUNMETAL * np.clip(p.detail, 0.7, 1.3)[..., None] * (0.85 + 0.3 * p.drift)[..., None]
    bio = worn(p, spot(p, "biohazard"), 0.4) * (1 - tape)
    base = base * (1 - bio[..., None]) + RED * bio[..., None]
    albedo, metal, sm = finish(p, base, np.full(tape.shape, 0.7, np.float32), np.full(tape.shape, 0.45, np.float32),
                               wear=0.45, primer=rgb(0.2, 0.2, 0.2), scratches=0.6, dust=0.2, grime=0.7, streaks=0.45)
    tc = TAPE * (1 - ink[..., None]) + INK * ink[..., None]
    tc = tc * (1 - 0.35 * (1 - smooth(0.35, 0.95, p.ao)))[..., None]
    albedo = albedo * (1 - tape[..., None]) + tc * tape[..., None]
    metal = metal * (1 - tape); sm = sm * (1 - tape) + 0.7 * tape
    p.write("Quarantine", albedo, metal, sm)


def infection_art(cv):
    """Patient Zero's infection: veins growing out from the grip in curving, forking, tapering lines (a random walk
    that bends and splits), with pustules clustered near where it started. Layers: vein, glow, pustule."""
    from PIL import ImageDraw
    rng = np.random.default_rng(13)
    infection_art._roots = 0
    SC = 2
    W, H = cv.W * SC, cv.H * SC
    vein = Image.new("L", (W, H)); dv = ImageDraw.Draw(vein)
    ox, oy = INFECTION_ORIGIN.get(cv.parts[0].gun, (0.6, 0.7))
    b = cv.band(ox * cv.W)
    oy_px = (b[0] + 0.5 * (b[1] - b[0])) if b else oy * cv.H
    size = float(np.clip(REAL_LENGTH[cv.parts[0].gun] / 0.88, 0.3, 1.0))
    stack = [(ox * W, oy_px * SC, rng.uniform(0, 2 * np.pi), 3.0 * cv.mm * SC * (0.6 + 0.4 * size), 0)]
    step = 4.0 * cv.mm * SC * (0.4 + 0.6 * size)
    while stack:
        x, y, ang, w, depth = stack.pop()
        for k in range(int(rng.uniform(32, 85) / (1 + depth * 0.5))):
            nx, ny = x + np.cos(ang) * step, y + np.sin(ang) * step
            dv.line([(x, y), (nx, ny)], fill=255, width=max(1, int(w)))
            x, y = nx, ny
            ang += rng.normal(0, 0.28)
            w *= 0.99
            if w < 0.35 * cv.mm * SC: break
            if depth < 3 and rng.random() < 0.065:
                stack.append((x, y, ang + rng.choice([-1, 1]) * rng.uniform(0.5, 1.1), w * 0.75, depth + 1))
        roots = getattr(infection_art, "_roots", 0)
        if depth == 0 and roots < 7:
            infection_art._roots = roots + 1
            stack.append((ox * W, oy_px * SC, rng.uniform(0, 2 * np.pi), 3.0 * cv.mm * SC * (0.6 + 0.4 * size), 0))
    v = np.asarray(vein.resize((cv.W, cv.H), Image.LANCZOS), np.float32) / 255
    g = np.asarray(Image.fromarray((v * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2.5 * cv.mm)), np.float32) / 255
    pus = np.zeros((cv.H, cv.W), np.float32)
    for i in range(70):
        r = rng.uniform(0.6, 2.0) * cv.mm
        x0 = ox * cv.W + rng.normal(0, 14 * cv.mm); y0 = oy_px + rng.normal(0, 8 * cv.mm)
        a0, a1 = int(max(0, y0 - r - 2)), int(min(cv.H, y0 + r + 3)); b0, b1 = int(max(0, x0 - r - 2)), int(min(cv.W, x0 + r + 3))
        if a1 <= a0 or b1 <= b0: continue
        yy, xx = np.mgrid[a0:a1, b0:b1]
        d = np.hypot(yy - y0, xx - x0) / r
        pus[a0:a1, b0:b1] = np.maximum(pus[a0:a1, b0:b1], np.clip(1 - d * d, 0, 1))
    return np.dstack([np.clip(v * 1.3, 0, 1), np.clip(g * 1.8, 0, 1), pus])


INFECTION_ORIGIN = {"Pistol": (0.62, 0.55), "Rifle": (0.62, 0.6), "Shotgun": (0.7, 0.6)}


def patient_zero(p):
    """Patient Zero (Legendary): dark bruised flesh-purple metal taken over by an infection: glowing yellow-green
    veins branching out from the grip, a sick green glow around them, and glowing pustules where it started."""
    FLESH, BRUISE = rgb(0.20, 0.04, 0.09), rgb(0.05, 0.015, 0.04)
    VEIN, CORE = rgb(0.55, 0.95, 0.12), rgb(0.92, 1.0, 0.55)
    cv, a = art(p, "infection", infection_art)
    i = cv.sample(p, a)
    vein, glow, pus = i[..., 0], i[..., 1], i[..., 2]
    mott = smooth(0.35, 0.75, p.n1 * 0.6 + p.drift * 0.4)[..., None]
    base = FLESH * (1 - mott) + BRUISE * mott
    base = base * np.clip(p.detail, 0.8, 1.2)[..., None]
    base = base * (1 - glow[..., None] * 0.45) + rgb(0.20, 0.34, 0.05) * glow[..., None] * 0.45
    albedo, metal, sm = finish(p, base, np.full(vein.shape, 0.15, np.float32), np.full(vein.shape, 0.62, np.float32),
                               wear=0.3, primer=rgb(0.1, 0.04, 0.06), scratches=0.3, dust=0.05, grime=0.55, streaks=0.0)
    albedo = albedo * (1 - vein[..., None]) + VEIN * vein[..., None]
    albedo = albedo * (1 - pus[..., None]) + (VEIN * (1 - pus[..., None] ** 2) + CORE * pus[..., None] ** 2) * pus[..., None]
    metal = metal * (1 - np.maximum(vein, pus)); sm = sm * (1 - vein) + 0.85 * np.maximum(vein, pus)
    emission = np.clip(VEIN * (vein * 0.8 + glow * 0.18 + pus * 0.8)[..., None] + CORE * (pus ** 2 * 0.5)[..., None], 0, 1)
    p.write("PatientZero", albedo, metal, sm, emission)


# ------------------------------------------------------------------------------------------------ turret and grenade
OBJECTS = ("Turret", "Grenade")      # not guns: designs made from the 3D masks, not a side view


def ooze_3d(p):
    """Toxic for objects seen from every side: gloss black, green goo pooled on the top faces and running down the
    sides in drips of different lengths, glowing."""
    BLACK, GOO, GLOW = rgb(0.022, 0.028, 0.022), rgb(0.46, 0.96, 0.10), rgb(0.55, 1.0, 0.12)
    pool = smooth(0.55, 0.85, p.up) * smooth(0.42, 0.55, p.n2)
    runs = smooth(0.6, 0.68, p.streak) * smooth(0.25, 0.75, p.height + (p.n1 - 0.5) * 0.5) * (1 - smooth(0.3, 0.8, p.up))
    goo = np.clip(np.maximum(pool, runs), 0, 1)
    goo = smooth(0.35, 0.6, blur(goo, 2))
    tip = runs * (1 - smooth(0.3, 0.6, p.height))
    stain = np.clip(blur(goo, 8) * 1.3 - goo, 0, 1)
    base = BLACK * (0.8 + 0.4 * p.drift)[..., None]
    base = base * (1 - stain[..., None] * 0.6) + rgb(0.06, 0.12, 0.03) * stain[..., None] * 0.6
    albedo, metal, sm = finish(p, base, np.full(goo.shape, 0.3, np.float32), np.full(goo.shape, 0.75, np.float32),
                               wear=0.35, primer=rgb(0.1, 0.12, 0.1), scratches=0.4, dust=0.05, grime=0.5, streaks=0.0)
    edge = smooth(0.0, 0.6, goo) * (1 - smooth(0.6, 1.0, goo))
    gc = GOO * (1 - edge[..., None] * 0.6) + rgb(0.16, 0.42, 0.03) * edge[..., None] * 0.6
    albedo = albedo * (1 - goo[..., None]) + gc * goo[..., None]
    metal = metal * (1 - goo); sm = sm * (1 - goo) + 0.95 * goo
    emission = GLOW * np.clip(goo * 0.35 + tip * 0.5, 0, 1)[..., None]
    p.write("ToxicGlow", albedo, metal, sm, np.clip(emission, 0, 1))


def hazmat_3d(p):
    """Hazmat turret: hazard-yellow paint, black-and-yellow chevron stripes round the lower base and on the barrels'
    muzzle ends, black on the sharp edges where the paint has gone."""
    YELLOW, BLACK = rgb(0.93, 0.70, 0.04), rgb(0.03, 0.03, 0.03)
    cells = 1.0 / (24 / 1000.0 / REAL_LENGTH[p.gun] * p.box[1] / p.pattern)   # stripes 24 mm wide
    stripe = p.triplanar(lambda u, v: (np.floor((u + v) * cells) % 2).astype(np.float32))
    zone = np.maximum(1 - smooth(0.2, 0.24, p.height), 1 - smooth(0.08, 0.12, p.along))
    s = stripe * zone
    paint = YELLOW * (0.9 + 0.2 * p.drift)[..., None] * np.clip(p.detail, 0.85, 1.15)[..., None]
    paint = paint * (1 - s[..., None]) + BLACK * s[..., None]
    albedo, metal, sm = finish(p, paint, np.zeros(s.shape, np.float32), np.full(s.shape, 0.42, np.float32),
                               wear=0.55, primer=rgb(0.06, 0.06, 0.06), scratches=0.55, dust=0.35, grime=0.6, streaks=0.4)
    p.write("Hazmat", albedo, metal, sm)


SKINS = {"DesertCamo": desert_camo, "WornGold": worn_gold, "ToxicGlow": toxic_glow, "Inferno": inferno, "Voltage": voltage,
         "Hazmat": hazmat, "Quarantine": quarantine, "PatientZero": patient_zero}
SEASON1 = ["Hazmat", "Quarantine", "PatientZero"]                  # battle pass only: no coin or gem price

# shop details, written next to the textures as skin.json. Unity's SkinSetupTools uses them only when it first makes a
# skin's asset: after that, tune the asset (Assets/Resources/ZombieRush/Skins/Skin_Pistol_<Name>.asset), not this.
# emission: glow strength in the game (URP emission colour multiplier, 0 = no glow).
# fx: legendary effects, copied onto GunSkin.fx (field names match it; colours [r, g, b, a], above 1 glows; enums by
# name: glow None/Pulse/Flicker, particles None/Embers/Sparks, kill None/Burn/Zap). SkinSetupTools fills them in while
# the asset's effects are still off; after that, tune them on the asset.
INFO = {
    "DesertCamo": dict(name="Desert Camo", rarity="Rare", coins=2500, gems=0, level=0, emission=0.0),
    "WornGold": dict(name="Worn Gold", rarity="Legendary", coins=10000, gems=450, level=0, emission=0.0),
    "ToxicGlow": dict(name="Toxic Glow", rarity="Epic", coins=6000, gems=300, level=0, emission=2.5),
    "Inferno": dict(name="Inferno", rarity="Legendary", coins=15000, gems=800, level=0, emission=3.5, fx=dict(
        glow="Pulse", glowMin=0.55, glowMax=1.5, glowSpeed=0.7,
        particles="Embers", particleColor=[2.4, 0.9, 0.25, 1], particleRate=9, particleSize=0.007, particleLife=1.1, particleSpeed=0.12,
        muzzleColor=[2.2, 0.8, 0.2, 1], muzzleCount=14, muzzleSize=0.05, tracerColor=[1.8, 0.7, 0.2, 1],
        kill="Burn", killColor=[2.0, 0.7, 0.15, 1], killTint=[0.18, 0.14, 0.12, 1], killTime=1.6, killLight=3.5)),
    "Voltage": dict(name="Voltage", rarity="Legendary", coins=15000, gems=800, level=0, emission=3.0, fx=dict(
        glow="Flicker", glowMin=0.35, glowMax=1.5, glowSpeed=1.2,
        particles="Sparks", particleColor=[0.8, 1.6, 3.0, 1], particleRate=14, particleSize=0.006, particleLife=1.0, particleSpeed=0.12,
        muzzleColor=[0.6, 1.3, 3.0, 1], muzzleCount=18, muzzleSize=0.05, tracerColor=[0.5, 1.1, 2.4, 1],
        kill="Zap", killColor=[0.6, 1.3, 3.0, 1], killTint=[0.25, 0.27, 0.32, 1], killTime=1.1, killLight=4.0)),
    "Hazmat": dict(name="Hazmat", rarity="Rare", coins=0, gems=0, level=0, emission=0.0),
    "Quarantine": dict(name="Quarantine", rarity="Epic", coins=0, gems=0, level=0, emission=0.0),
    "PatientZero": dict(name="Patient Zero", rarity="Legendary", coins=0, gems=0, level=0, emission=3.0, fx=dict(
        glow="Pulse", glowMin=0.45, glowMax=1.4, glowSpeed=0.55,
        particles="Embers", particleColor=[0.9, 2.2, 0.3, 1], particleRate=7, particleSize=0.006, particleLife=1.4, particleSpeed=0.08,
        muzzleColor=[0.8, 2.0, 0.3, 1], muzzleCount=12, muzzleSize=0.05, tracerColor=[0.7, 1.8, 0.3, 1],
        kill="Burn", killColor=[0.7, 2.0, 0.2, 1], killTint=[0.14, 0.2, 0.08, 1], killTime=1.8, killLight=3.0)),
}


# each gun's own name for a theme (Pistol, Rifle, Shotgun); the theme name in INFO is the pack's name
GUN_NAMES = {
    "DesertCamo": ("Dune Viper", "Sandstorm", "Mirage"),
    "WornGold": ("Gilded Sovereign", "Midas Reign", "Golden Verdict"),
    "ToxicGlow": ("Acid Bite", "Sludge Runner", "Bile Spitter"),
    "Inferno": ("Hellspark", "Firestorm", "Dragon's Breath"),
    "Voltage": ("Static Shock", "Thunderstrike", "Storm Breaker"),
    "Hazmat": ("Hazard Pay", "Containment", "Decon Unit"),
    "Quarantine": ("Lockdown", "Red Zone", "Do Not Enter"),
    "PatientZero": ("First Bite", "Ground Zero", "Outbreak"),
}


def write_info(gun, skin):
    import json
    d = os.path.join(OUT, gun, skin); os.makedirs(d, exist_ok=True)
    parts = [dict(name=k, material=v[1]) for k, v in GUNS[gun]["parts"].items()]
    with open(os.path.join(d, "skin.json"), "w") as fh:
        info = dict(INFO[skin], weapon=gun.lower(), skin=skin, parts=parts)
        names = GUN_NAMES.get(skin)
        if names and gun in ("Pistol", "Rifle", "Shotgun"): info["name"] = names[("Pistol", "Rifle", "Shotgun").index(gun)]
        json.dump(info, fh, indent=1)


if __name__ == "__main__":
    args = sys.argv[1:]
    gun = "Pistol"
    if "--gun" in args:
        i = args.index("--gun"); gun = args[i + 1]; del args[i:i + 2]
    names = args or list(SKINS)
    parts = [Part(gun, n) for n in GUNS[gun]["parts"]]
    for q in parts: q.siblings = parts
    for n in names:
        for p in parts:
            SKINS[n](p)
        if gun not in OBJECTS: write_info(gun, n)          # turret / grenade skins are cosmetics, not gun skins
