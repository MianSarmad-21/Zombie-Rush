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
        self.albedo = fit(load(prefix + "_Albedo.png"))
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


def wear_mask(p, amount, breakup=0.5):
    """Where paint has rubbed off: sharp edges, broken up by fine noise so it isn't a clean outline."""
    raw = smooth(0.25, 0.75, p.edge) * smooth(breakup - 0.12, breakup + 0.12, p.fine + (amount - 0.5) * 0.5)
    return np.clip(raw, 0, 1)


def bare_steel(p):
    """The metal under the paint: the gun's own gunmetal, a little brighter."""
    return np.clip(p.albedo[..., :3] * 1.35 + 0.05, 0, 1)


# ------------------------------------------------------------------------------------------------ skins

def desert_camo(p):
    SAND, TAN, BROWN = rgb(0.64, 0.54, 0.38), rgb(0.49, 0.38, 0.25), rgb(0.29, 0.22, 0.15)
    WEAR = 0.55               # 0 none .. 1 heavy
    PAINT_SMOOTH = 0.22
    t1, t2 = p.pct(p.n1, 50), p.pct(p.n2, 68)
    tan = smooth(t1 - 0.012, t1 + 0.012, p.n1)[..., None]
    brown = smooth(t2 - 0.012, t2 + 0.012, p.n2)[..., None]
    paint = SAND * (1 - tan) + TAN * tan
    paint = paint * (1 - brown) + BROWN * brown
    paint = paint * np.clip(p.detail, 0.8, 1.2)[..., None]
    cav = (0.55 + 0.45 * p.ao)[..., None]                       # grime in the cavities
    paint = paint * cav
    w = wear_mask(p, WEAR)[..., None]
    albedo = paint * (1 - w) + bare_steel(p) * w
    metal = w[..., 0] * 0.9
    sm = PAINT_SMOOTH * (1 - w[..., 0]) + 0.55 * w[..., 0]
    p.write("DesertCamo", albedo, metal, sm)


def worn_gold(p):
    GOLD = rgb(1.0, 0.80, 0.42)        # metal colour (Unity metallic: albedo is the reflection tint)
    TARNISH = rgb(0.55, 0.40, 0.18)
    WEAR = 0.45
    BLACK = rgb(0.045, 0.045, 0.05)
    if p.gun != "Pistol":
        # gold-plated metal, the wooden furniture left as rich varnished wood
        g = GOLD * (0.85 + 0.15 * np.clip(p.detail, 0.6, 1.3)[..., None])
        tarn = (1 - smooth(0.35, 0.85, p.ao))[..., None]
        g = g * (1 - tarn * 0.6) + TARNISH * tarn * 0.6
        w = wear_mask(p, WEAR)[..., None] * 0.85
        gold = g * (1 - w) + bare_steel(p) * w
        wood = p.wood[..., None]
        varnish = np.clip(p.albedo[..., :3] * 1.15, 0, 1)
        albedo = gold * (1 - wood) + varnish * wood
        metal = (1 - p.wood)
        sm = (0.78 - 0.25 * tarn[..., 0] - 0.2 * w[..., 0]) * (1 - p.wood) + 0.5 * p.wood
    elif p.name == "Slide":
        g = GOLD * (0.85 + 0.15 * p.detail[..., None])
        tarn = (1 - smooth(0.35, 0.85, p.ao))[..., None]        # darker, duller gold in the cavities
        g = g * (1 - tarn * 0.6) + TARNISH * tarn * 0.6
        w = wear_mask(p, WEAR)[..., None] * 0.85
        albedo = g * (1 - w) + bare_steel(p) * w
        metal = np.ones(albedo.shape[:2], np.float32)
        sm = 0.78 - 0.25 * tarn[..., 0] - 0.12 * np.clip(1 - p.detail, 0, 1) - 0.2 * w[..., 0]
        gp = p.grip[..., None]                                   # grip panels stay black polymer
        albedo = albedo * (1 - gp) + BLACK * p.detail[..., None] * gp
        metal = metal * (1 - gp[..., 0])
        sm = sm * (1 - gp[..., 0]) + 0.35 * gp[..., 0]
    else:
        # black frame with gold rubbed onto the sharp edges, so the two halves read as one gun
        black = BLACK * p.detail[..., None]
        e = (smooth(0.3, 0.8, p.edge) * smooth(0.4, 0.6, p.fine))[..., None] * 0.9
        albedo = black * (1 - e) + GOLD * 0.9 * e
        metal = e[..., 0]
        sm = 0.45 * (1 - e[..., 0]) + 0.7 * e[..., 0]
    p.write("WornGold", albedo, metal, sm)


def toxic_glow(p):
    METAL = rgb(0.075, 0.085, 0.075)
    GREEN = rgb(0.55, 1.0, 0.12)
    VEIN_W = 0.010            # vein width (cell-edge distance)
    COVER = 55                # percent of the surface where veins show
    base = METAL * p.detail[..., None] * (0.6 + 0.4 * p.ao)[..., None]
    t = p.pct(p.n2, COVER)
    patch = 1 - smooth(t - 0.06, t + 0.06, p.n2)
    vein = (1 - smooth(VEIN_W * 0.4, VEIN_W, p.cells)) * patch
    halo = np.clip(blur(vein, 6) * 1.6, 0, 1) * patch
    burnt = np.clip(halo - vein, 0, 1)[..., None]
    albedo = base * (1 - burnt * 0.5) + rgb(0.10, 0.22, 0.03) * burnt * 0.5
    albedo = albedo * (1 - vein[..., None]) + GREEN * vein[..., None]
    edge_glow = smooth(0.4, 0.9, p.edge) * 0.25
    emission = GREEN * np.clip(vein + halo * 0.18 + edge_glow, 0, 1)[..., None]
    metal = 0.5 * (1 - vein)
    sm = 0.5 * (1 - vein) + 0.2 * vein
    p.write("ToxicGlow", albedo, metal, sm, emission)


def inferno(p):
    """Charred black metal split by molten cracks: white-hot core, orange body, red halo (the halo also glows)."""
    CHAR = rgb(0.035, 0.03, 0.028)
    CORE, MOLTEN, EMBER = rgb(1.0, 0.92, 0.55), rgb(1.0, 0.42, 0.05), rgb(0.55, 0.06, 0.01)
    CRACK_W = 0.024           # crack width (cell-edge distance)
    COVER = 70                # percent of the surface the cracks reach
    t = p.pct(p.n2, COVER)
    patch = 1 - smooth(t - 0.08, t + 0.08, p.n2)
    core = (1 - smooth(CRACK_W * 0.15, CRACK_W * 0.5, p.cells)) * patch
    body = (1 - smooth(CRACK_W * 0.4, CRACK_W, p.cells)) * patch
    halo = np.clip(blur(body, 9) * 1.8, 0, 1) * patch
    soot = (0.55 + 0.45 * p.ao) * np.clip(p.detail, 0.7, 1.2)
    base = CHAR * soot[..., None]
    heat = np.clip(halo - body, 0, 1)[..., None]                 # metal heated red around the cracks
    albedo = base * (1 - heat) + EMBER * 0.35 * heat
    albedo = albedo * (1 - body[..., None]) + MOLTEN * body[..., None]
    albedo = albedo * (1 - core[..., None]) + CORE * core[..., None]
    emission = (MOLTEN * body[..., None] + CORE * core[..., None] * 0.8 + EMBER * halo[..., None] * 0.45)
    emission = np.clip(emission + rgb(0.25, 0.04, 0.0) * smooth(0.5, 0.95, p.edge)[..., None] * patch[..., None], 0, 1)
    metal = 0.05 * (1 - body)
    sm = 0.35 * (1 - body) + 0.1 * body
    p.write("Inferno", albedo, metal, sm, emission)


def voltage(p):
    """Storm-grey metal struck by forked lightning: jagged blue-white bolts (contour lines of a noise field, shaken by
    fine noise so they zigzag) with thinner branches forking off them, a white-hot core and a blue glow around them."""
    STORM, CLOUD = rgb(0.05, 0.055, 0.07), rgb(0.11, 0.12, 0.15)
    BOLT, CORE = rgb(0.3, 0.62, 1.0), rgb(0.9, 0.96, 1.0)
    MAIN_W = 0.010            # main bolt width (noise-value units)
    BRANCH_W = 0.006          # branch width
    JAG = 0.05                # how hard the bolts zigzag
    BRANCH_REACH = 10         # how far branches run from a main bolt (pixels of blur)
    shake = (p.fine - 0.5) * JAG
    t1 = p.pct(p.n1, 50)
    main = 1 - smooth(MAIN_W * 0.4, MAIN_W, np.abs(p.n1 + shake - t1))
    t2 = p.pct(p.n2, 50)
    near = np.clip(blur(main, BRANCH_REACH) * 4.0, 0, 1)            # branches only fork off near a main bolt
    branch = (1 - smooth(BRANCH_W * 0.4, BRANCH_W, np.abs(p.n2 - shake * 1.3 - t2))) * near
    bolt = np.clip(main + branch * 0.85, 0, 1)
    core = (1 - smooth(MAIN_W * 0.1, MAIN_W * 0.35, np.abs(p.n1 + shake - t1)))
    halo = np.clip(blur(bolt, 6) * 1.6, 0, 1)
    flick = 0.7 + 0.3 * smooth(0.3, 0.7, p.cells * 8)              # brightness varies along a bolt
    clouds = smooth(0.35, 0.75, blur(p.n2, 3))[..., None]            # faint storm clouds in the metal
    base = (STORM * (1 - clouds) + CLOUD * clouds) * np.clip(p.detail, 0.75, 1.25)[..., None] * (0.6 + 0.4 * p.ao)[..., None]
    lit = np.clip(halo - bolt, 0, 1)[..., None] * 0.35                # metal lit blue around the bolts
    albedo = base * (1 - lit) + BOLT * 0.4 * lit
    albedo = albedo * (1 - bolt[..., None]) + BOLT * bolt[..., None]
    albedo = albedo * (1 - core[..., None]) + CORE * core[..., None]
    emission = np.clip(BOLT * (bolt * flick + halo * 0.3)[..., None] + CORE * core[..., None] * 0.9, 0, 1)
    metal = 0.8 * (1 - bolt)
    sm = 0.55 * (1 - bolt) + 0.3 * bolt
    p.write("Voltage", albedo, metal, sm, emission)


SKINS = {"DesertCamo": desert_camo, "WornGold": worn_gold, "ToxicGlow": toxic_glow, "Inferno": inferno, "Voltage": voltage}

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
}


def write_info(gun, skin):
    import json
    d = os.path.join(OUT, gun, skin); os.makedirs(d, exist_ok=True)
    parts = [dict(name=k, material=v[1]) for k, v in GUNS[gun]["parts"].items()]
    with open(os.path.join(d, "skin.json"), "w") as fh:
        json.dump(dict(INFO[skin], weapon=gun.lower(), skin=skin, parts=parts), fh, indent=1)


if __name__ == "__main__":
    args = sys.argv[1:]
    gun = "Pistol"
    if "--gun" in args:
        i = args.index("--gun"); gun = args[i + 1]; del args[i:i + 2]
    names = args or list(SKINS)
    parts = [Part(gun, n) for n in GUNS[gun]["parts"]]
    for n in names:
        for p in parts:
            SKINS[n](p)
        write_info(gun, n)
