"""Zombie Rush themed night skies, made in Blender (lat-long panoramas for Unity's Skybox/Panoramic).

Run:  blender -b --factory-startup -P Blender/build_sky_themes.py -- [--only Name,Name] [--size 4096] [--preview]
  Writes Assets/Environment/Sky/Sky_<Name>_4K.exr for each theme below (HDR: the moon, halos and fire glow can bloom).
  --preview also writes Docs/Look/Sky_<Name>.png (tone-mapped, 1024 wide) and Docs/Look/Sky_Themes.png (all of them).

Themes (all original): BloodMoon (a huge red moon in torn crimson clouds), BurningCity (thick smoke lit orange from
the fires below), ToxicStorm (a low green-grey storm deck with lightning-lit cloud cores), DeadDusk (the last purple
and orange light behind streaks of black smoke). Every number is in THEMES.
"""
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
OUT_DIR = os.path.join(PROJECT, "Assets", "Environment", "Sky")
LOOK = os.path.join(PROJECT, "Docs", "Look")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

# the moon / light direction toward the scene's moonlight (Unity axes), shared by every theme
MOON_DIR = (0.262, 0.530, 0.807)

BASE = dict(
    zenith=(0.01, 0.01, 0.02), horizon=(0.05, 0.05, 0.06), ground=(0.015, 0.014, 0.016), horizon_power=3.0,
    glow=(0.0, 0.0, 0.0), glow_height=0.07, glow_patchy=0.45,
    cloud_scale=1.6, cloud_cover=0.5, cloud_soft=0.2, cloud_dark=(0.02, 0.02, 0.025), cloud_lit=(0.15, 0.15, 0.17),
    cloud_moonlit=1.6, cloud_underlit=(0.0, 0.0, 0.0), underlit_height=0.25, cloud_stretch=1.0, cloud_seed=1.0,
    cloud_horizon_fade=0.18, cloud_octaves=6, cloud_contrast=1.0,
    cloud_warp=1.6, shade_step=0.06, shade_strength=7.0, silver=0.35, wisps=0.0,
    star_density=0.9993, star_bright=1.2,
    moon=True, moon_dir=MOON_DIR, moon_radius_deg=1.2, moon_color=(1.0, 0.97, 0.9), moon_bright=4.0, moon_cloud_hide=0.6,
    halo_color=(0.75, 0.8, 0.95), halo=(0.3, 0.06, 0.1, 0.35),
    lightning=0.0, lightning_color=(0.6, 0.9, 0.7), lightning_seed=4.0,
    streaks=0.0, streak_color=(0.0, 0.0, 0.0), streak_height=(0.03, 0.22), streak_freq=7.0, streak_spread=6.0,
)

THEMES = {
    "Moonlit": dict(
        zenith=(0.003, 0.006, 0.016), horizon=(0.03, 0.045, 0.075), ground=(0.01, 0.012, 0.018), horizon_power=3.5,
        glow=(0.06, 0.03, 0.012), glow_height=0.05, glow_patchy=0.6,
        cloud_scale=1.35, cloud_cover=0.53, cloud_soft=0.15, cloud_dark=(0.008, 0.011, 0.02), cloud_lit=(0.095, 0.11, 0.145),
        cloud_moonlit=2.6, cloud_contrast=1.3, cloud_warp=1.1, shade_step=0.05, shade_strength=9.0, silver=0.8, wisps=0.45,
        cloud_octaves=7,
        star_density=0.9991, star_bright=1.4,
        moon_radius_deg=2.0, moon_color=(0.9, 0.95, 1.0), moon_bright=6.0, moon_cloud_hide=0.55,
        halo_color=(0.6, 0.72, 0.95), halo=(0.4, 0.07, 0.45, 0.4)),
    "BloodMoon": dict(
        zenith=(0.012, 0.004, 0.006), horizon=(0.11, 0.025, 0.02), ground=(0.02, 0.008, 0.008),
        glow=(0.22, 0.04, 0.015), glow_height=0.08,
        cloud_scale=1.3, cloud_cover=0.5, cloud_soft=0.16, cloud_dark=(0.022, 0.006, 0.007), cloud_lit=(0.32, 0.06, 0.04),
        cloud_moonlit=2.4, cloud_contrast=1.25, cloud_warp=2.2, shade_strength=8.0, silver=0.5, wisps=0.6,
        star_density=0.9995, star_bright=0.8,
        moon_radius_deg=4.2, moon_color=(1.0, 0.32, 0.18), moon_bright=3.2, moon_cloud_hide=0.45,
        halo_color=(1.0, 0.22, 0.12), halo=(0.55, 0.09, 0.6, 0.45)),
    "BurningCity": dict(
        zenith=(0.008, 0.007, 0.008), horizon=(0.16, 0.06, 0.02), ground=(0.03, 0.012, 0.006), horizon_power=4.0,
        glow=(0.75, 0.24, 0.05), glow_height=0.09, glow_patchy=0.7,
        cloud_scale=1.1, cloud_cover=0.36, cloud_soft=0.2, cloud_dark=(0.018, 0.015, 0.014), cloud_lit=(0.07, 0.06, 0.06),
        cloud_moonlit=0.6, cloud_underlit=(0.9, 0.3, 0.07), underlit_height=0.3, cloud_horizon_fade=0.06, cloud_contrast=1.2,
        star_density=0.99985, star_bright=0.5,
        moon_radius_deg=1.1, moon_color=(1.0, 0.78, 0.55), moon_bright=1.6, moon_cloud_hide=0.9,
        halo_color=(1.0, 0.6, 0.35), halo=(0.12, 0.05, 0.1, 0.3),
        streaks=0.9, streak_color=(0.012, 0.01, 0.01), streak_height=(0.05, 0.35)),
    "ToxicStorm": dict(
        zenith=(0.008, 0.016, 0.012), horizon=(0.07, 0.11, 0.06), ground=(0.012, 0.018, 0.012),
        glow=(0.16, 0.24, 0.05), glow_height=0.07,
        cloud_scale=1.5, cloud_cover=0.34, cloud_soft=0.2, cloud_dark=(0.014, 0.022, 0.017), cloud_lit=(0.07, 0.12, 0.08),
        cloud_moonlit=0.8, cloud_horizon_fade=0.05, cloud_contrast=1.4,
        star_density=1.0,
        moon=False,
        lightning=1.0, lightning_color=(0.55, 1.0, 0.65), lightning_seed=4.0),
    "DeadDusk": dict(
        zenith=(0.014, 0.008, 0.03), horizon=(0.42, 0.13, 0.06), ground=(0.03, 0.015, 0.02), horizon_power=5.0,
        glow=(0.6, 0.18, 0.06), glow_height=0.05, glow_patchy=0.25,
        cloud_scale=1.4, cloud_cover=0.6, cloud_soft=0.18, cloud_dark=(0.03, 0.016, 0.035), cloud_lit=(0.22, 0.08, 0.12),
        cloud_moonlit=0.5, cloud_underlit=(0.7, 0.22, 0.08), underlit_height=0.22, cloud_stretch=2.4,
        star_density=0.9994, star_bright=0.9,
        moon_dir=(-0.55, 0.38, 0.74), moon_radius_deg=0.9, moon_color=(0.95, 0.9, 1.0), moon_bright=2.4, moon_cloud_hide=0.7,
        halo_color=(0.7, 0.55, 0.95), halo=(0.12, 0.05, 0.1, 0.25),
        streaks=0.85, streak_color=(0.01, 0.006, 0.01), streak_height=(0.04, 0.2)),
}


# ---------------------------------------------------------------- noise

def hash3(ix, iy, iz, seed):
    n = np.sin(ix * 127.1 + iy * 311.7 + iz * 74.7 + seed * 13.37) * 43758.5453
    return n - np.floor(n)


def vnoise2(x, y, seed):
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = x - ix, y - iy
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a = hash3(ix, iy, 0.0, seed); b = hash3(ix + 1, iy, 0.0, seed)
    c = hash3(ix, iy + 1, 0.0, seed); d = hash3(ix + 1, iy + 1, 0.0, seed)
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm2(x, y, octaves, seed):
    out, amp, total = np.zeros_like(x), 1.0, 0.0
    for o in range(octaves):
        out += amp * vnoise2(x, y, seed + o * 7.1)
        total += amp
        x, y = x * 2.03 + 17.1, y * 2.03 - 9.4
        amp *= 0.5
    return out / total


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def V(c):
    return np.array(c, np.float64)


# ---------------------------------------------------------------- sky

def build(theme, W):
    S = dict(BASE); S.update(THEMES[theme])
    H = W // 2
    moon = V(S["moon_dir"]); moon /= np.linalg.norm(moon)
    img = np.zeros((H, W, 3), np.float32)
    cols = (np.arange(W) + 0.5) / W
    for r0 in range(0, H, 128):
        rows = np.arange(r0, min(H, r0 + 128))
        v = 1.0 - (rows + 0.5) / H
        U, Vv = np.meshgrid(cols, v)
        lon = (0.5 - U) * 2 * math.pi                     # Unity Skybox/Panoramic: lon = atan2(z, x), lat = acos(y)
        lat = (1.0 - Vv) * math.pi
        y = np.cos(lat); s = np.sin(lat)
        x = s * np.cos(lon); z = s * np.sin(lon)
        up = np.clip(y, 0, 1)

        t = np.power(1 - up, S["horizon_power"])[..., None]
        col = V(S["zenith"]) * (1 - t) + V(S["horizon"]) * t
        col = np.where((y < 0)[..., None], V(S["ground"]) + (V(S["horizon"]) - V(S["ground"])) * np.exp(y / 0.04)[..., None], col)
        burn = (1 - S["glow_patchy"]) + S["glow_patchy"] * fbm2(np.cos(lon) * 3 + 10, np.sin(lon) * 3 + 10, 4, 5.0)
        col += V(S["glow"]) * (np.exp(-np.abs(y) / S["glow_height"]) * burn)[..., None]

        sx, sy, sz = np.floor(x * 900), np.floor(y * 900), np.floor(z * 900)
        hs = hash3(sx, sy, sz, 3.0)
        dens = S["star_density"]
        star = np.where((hs > dens) & (y > 0.05), (hs - dens) / max(1e-6, 1 - dens), 0.0) if dens < 1 else np.zeros_like(y)
        star = star * smooth(0.05, 0.35, y) * (0.6 + 0.4 * hash3(sx, sy, sz, 9.0)) * S["star_bright"]

        cosang = np.clip(x * moon[0] + y * moon[1] + z * moon[2], -1, 1)
        ang = np.arccos(cosang)
        mr = math.radians(S["moon_radius_deg"])
        if S["moon"]:
            disc = smooth(mr, mr * 0.92, ang)
            limb = np.sqrt(np.clip(1 - (ang / mr) ** 2, 0, 1))
            # maria: big soft dark patches plus fine craters, in the moon's own 2D frame
            right = np.cross(moon, [0, 1, 0]); right /= np.linalg.norm(right); upv = np.cross(right, moon)
            mu = (x * right[0] + y * right[1] + z * right[2]) / mr; mv = (x * upv[0] + y * upv[1] + z * upv[2]) / mr
            maria = 0.72 + 0.28 * smooth(0.35, 0.65, fbm2(mu * 2.2 + 4, mv * 2.2 - 3, 4, 31.0))
            craters = 0.85 + 0.15 * fbm2(mu * 14, mv * 14, 3, 21.0)
            moon_col = V(S["moon_color"]) * S["moon_bright"] * ((0.5 + 0.5 * limb) * maria * craters)[..., None]
            a1, r1, a2, r2 = S["halo"]
            halo = a1 * np.exp(-np.maximum(ang - mr, 0) / r1) + a2 * 0.3 * np.exp(-np.maximum(ang - mr, 0) / r2)
        else:
            disc = np.zeros_like(y); moon_col = np.zeros((*y.shape, 3)); halo = np.zeros_like(y)

        # clouds: a layer seen in perspective. Domain-warped noise (the noise bends its own coordinates) gives billows
        # and torn edges instead of a flat smear; a second sample nudged toward the moon gives each billow a lit side
        # and a shaded side; high thin wisps sit above the main deck.
        k = 1.0 / (np.maximum(y, 0.0) + 0.12)
        cx, cz = x * k * S["cloud_scale"] / S["cloud_stretch"], z * k * S["cloud_scale"]
        oc = S["cloud_octaves"]; sd = S["cloud_seed"]; wp = S["cloud_warp"]

        def warped(px, pz):
            qx = fbm2(px + 1.7, pz + 9.2, 4, sd + 11.0)
            qz = fbm2(px + 8.3, pz + 2.8, 4, sd + 23.0)
            return fbm2(px + wp * qx + 3.1, pz + wp * qz - 7.7, oc, sd)

        n = warped(cx, cz)
        n = np.clip(0.5 + (n - 0.5) * S["cloud_contrast"], 0, 1)
        cover = smooth(S["cloud_cover"] - S["cloud_soft"], S["cloud_cover"] + S["cloud_soft"], n)
        cover *= smooth(0.0, S["cloud_horizon_fade"], y)
        thick = smooth(S["cloud_cover"], S["cloud_cover"] + 0.4, n)          # 0 at thin edges, 1 in dense cores
        thin = 1 - thick
        near_moon = np.exp(-ang / 0.55) if S["moon"] else np.zeros_like(y)
        # self-shading: denser toward the light = the near side is shadowed, thinner = lit rim
        lx, lz = (moon[0], moon[2]) if S["moon"] else (0.6, 0.8)
        ll = math.hypot(lx, lz) or 1.0
        nl = warped(cx + lx / ll * S["shade_step"], cz + lz / ll * S["shade_step"])
        shade = np.clip(0.5 + (n - nl) * S["shade_strength"], 0, 1)            # 1 = facing the light
        lit = (0.18 + 0.82 * shade) * (0.35 + 0.65 * thin + 0.3 * thick)
        cloud_col = V(S["cloud_dark"]) + V(S["cloud_lit"]) * (lit * (0.6 + S["cloud_moonlit"] * near_moon))[..., None]
        cloud_col = cloud_col + V(S["halo_color"]) * (S["silver"] * near_moon * thin * shade)[..., None]   # silver lining near the moon
        # high wisps: long thin streaks above the deck
        if S["wisps"] > 0:
            kw = 1.0 / (np.maximum(y, 0.0) + 0.25)
            wv = fbm2(x * kw * 0.5 + 40, z * kw * 4.0 - 10, 5, sd + 5.0)
            wisp = smooth(0.55, 0.75, wv) * smooth(0.05, 0.3, y) * (1 - smooth(0.45, 0.8, y)) * S["wisps"] * (1 - cover)
            wisp_col = V(S["cloud_lit"]) * (0.5 + 1.2 * near_moon)[..., None]
            col = col * (1 - wisp[..., None] * 0.7) + wisp_col * (wisp[..., None] * 0.7)
        # lit from below by fires on the horizon: strongest low down and on the cloud bellies (dense parts)
        under = np.exp(-np.maximum(y, 0) / S["underlit_height"]) * (0.4 + 0.6 * thick) * burn
        cloud_col = cloud_col + V(S["cloud_underlit"]) * under[..., None]
        # lightning: a few cloud cores glow from inside
        if S["lightning"] > 0:
            bolts = fbm2(cx * 0.8 + 50, cz * 0.8 - 20, 3, S["lightning_seed"])
            flash = smooth(0.6, 0.9, bolts) * thick * smooth(0.06, 0.25, y) * S["lightning"]
            cloud_col = cloud_col * (1 + V(S["lightning_color"]) * (flash * 3.0)[..., None])        # glows from inside, keeps the cloud detail

        sky = col + (star * 1.5)[..., None] + halo[..., None] * V(S["halo_color"])
        sky = sky * (1 - cover[..., None]) + cloud_col * cover[..., None] + (halo * 0.5 * cover)[..., None] * V(S["halo_color"])
        hide = disc * (1 - S["moon_cloud_hide"] * cover)
        sky = sky * (1 - hide[..., None]) + moon_col * hide[..., None]

        # black smoke columns/streaks rising from the skyline
        if S["streaks"] > 0:
            lo, hi = S["streak_height"]
            # columns: noise round the ring (seamless), widening and drifting as they rise
            yy = np.maximum(y, 0)
            spread = 1.0 + yy * S["streak_spread"]
            sw = np.cos(lon + yy * 1.2) * S["streak_freq"] / spread
            sz2 = np.sin(lon + yy * 1.2) * S["streak_freq"] / spread
            plume = fbm2(sw + 3, sz2 - 2 + yy * 4, 5, 77.0)
            body = fbm2(sw * 4 + 11, sz2 * 4 + yy * 16, 4, 91.0)               # billows inside a column
            shape = smooth(0.52, 0.66, plume) * (0.6 + 0.4 * body) * smooth(-0.01, 0.01, y) * (1 - smooth(lo, hi, yy))
            a = np.clip(shape * S["streaks"], 0, 0.95)[..., None]
            sky = sky * (1 - a) + V(S["streak_color"]) * a
        img[rows] = sky.astype(np.float32)
    return img


def save_exr(path, rgb):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w = rgb.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=True)
    px = np.ones((h, w, 4), np.float32); px[..., :3] = rgb[::-1]     # Blender images run bottom-up
    im.pixels.foreach_set(px.ravel())
    st = bpy.context.scene.render.image_settings
    st.file_format = "OPEN_EXR"; st.color_depth = "16"; st.exr_codec = "DWAA"
    im.save_render(path, scene=bpy.context.scene)
    bpy.data.images.remove(im)


def save_preview(path, rgb, width=1024, exposure=2.2):
    """Tone-mapped sRGB PNG, roughly what the game shows."""
    h, w = rgb.shape[:2]
    step = max(1, w // width)
    small = rgb[::step, ::step] * exposure
    mapped = small / (1 + small)                                    # Reinhard
    srgb = np.where(mapped <= 0.0031308, mapped * 12.92, 1.055 * np.power(np.clip(mapped, 0, 1), 1 / 2.4) - 0.055)
    hh, ww = srgb.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), ww, hh, alpha=True)
    px = np.ones((hh, ww, 4), np.float32); px[..., :3] = srgb[::-1]
    im.pixels.foreach_set(px.ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save()
    bpy.data.images.remove(im)
    return srgb


if __name__ == "__main__":
    size = int(argv[argv.index("--size") + 1]) if "--size" in argv else 4096
    names = argv[argv.index("--only") + 1].split(",") if "--only" in argv else list(THEMES)
    previews = []
    for name in names:
        img = build(name, size)
        save_exr(os.path.join(OUT_DIR, f"Sky_{name}_4K.exr"), img)
        if "--preview" in argv:
            previews.append(save_preview(os.path.join(LOOK, f"Sky_{name}.png"), img))
        print("sky", name, "done")
    if previews:
        sheet = np.concatenate(previews, axis=0)
        hh, ww = sheet.shape[:2]
        im = bpy.data.images.new("Sky_Themes", ww, hh, alpha=True)
        px = np.ones((hh, ww, 4), np.float32); px[..., :3] = sheet[::-1]
        im.pixels.foreach_set(px.ravel())
        im.filepath_raw = os.path.join(LOOK, "Sky_Themes.png"); im.file_format = "PNG"; im.save()
