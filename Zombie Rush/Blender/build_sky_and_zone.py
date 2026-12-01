"""Zombie Rush night sky and quarantine wall text, made in Blender.

Run:  blender -b --factory-startup -P Blender/build_sky_and_zone.py -- [--sky] [--text] [--moon x,y,z]
  --sky   writes Assets/Environment/Sky/Sky_Night_4K.exr: a 4096 x 2048 lat-long night sky (Unity's Skybox/Panoramic
          mapping): deep blue zenith, layered moonlit clouds that thin toward the horizon, stars between them, the
          moon with a soft halo where the scene's moonlight comes from (--moon: the direction toward it, Unity axes),
          and an orange glow along the horizon from the burning city. HDR, so the moon and halo can glow.
  --text  writes Assets/Environment/Zone/ZR_QuarantineText.png: one tileable strip of the zone wall's warning text,
          white on clear (the QuarantineWall shader tints it and scrolls it round the ring).
"""
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
SKY_OUT = os.path.join(PROJECT, "Assets", "Environment", "Sky", "Sky_Night_4K.exr")
TEXT_OUT = os.path.join(PROJECT, "Assets", "Environment", "Zone", "ZR_QuarantineText.png")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

SKY = dict(width=4096, height=2048,
           zenith=(0.010, 0.016, 0.038), horizon=(0.055, 0.065, 0.10), ground=(0.018, 0.017, 0.024),
           glow=(0.32, 0.11, 0.035), glow_height=0.07,
           cloud_scale=1.6, cloud_cover=0.52, cloud_soft=0.22, cloud_dark=(0.028, 0.032, 0.048), cloud_lit=(0.20, 0.21, 0.25),
           star_density=0.9992, moon_radius_deg=1.2, moon_bright=4.0, halo=(0.30, 0.06, 0.10, 0.35))
TEXT = dict(width=4096, height=256, fill=0.6, body="QUARANTINE ZONE    ///    DO NOT CROSS    ///    ")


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


# ---------------------------------------------------------------- sky

def build_sky(moon):
    W, H = SKY["width"], SKY["height"]
    moon = np.array(moon, np.float64)
    moon /= np.linalg.norm(moon)
    img = np.zeros((H, W, 3), np.float32)
    cols = (np.arange(W) + 0.5) / W
    for r0 in range(0, H, 128):                       # in bands of rows: keeps memory small
        rows = np.arange(r0, min(H, r0 + 128))
        v = 1.0 - (rows + 0.5) / H                    # v = 1 at the top
        U, V = np.meshgrid(cols, v)
        lon = (0.5 - U) * 2 * math.pi                 # Unity Skybox/Panoramic: lon = atan2(z, x), lat = acos(y)
        lat = (1.0 - V) * math.pi
        y = np.cos(lat); s = np.sin(lat)
        x = s * np.cos(lon); z = s * np.sin(lon)
        up = np.clip(y, 0, 1)
        # base: zenith to horizon, a dim ground below
        t = np.power(1 - up, 3.0)[..., None]
        col = np.array(SKY["zenith"]) * (1 - t) + np.array(SKY["horizon"]) * t
        col = np.where((y < 0)[..., None], np.array(SKY["ground"]) + (np.array(SKY["horizon"]) - np.array(SKY["ground"])) * np.exp(y / 0.04)[..., None], col)
        # the burning city on the horizon: an orange glow that rises and falls round the ring
        burn = 0.55 + 0.45 * fbm2(np.cos(lon) * 3 + 10, np.sin(lon) * 3 + 10, 3, 5.0)
        glow = np.exp(-np.abs(y) / SKY["glow_height"]) * burn
        col += np.array(SKY["glow"]) * glow[..., None]
        # stars: only above the horizon, fewer near it
        sx, sy, sz = np.floor(x * 900), np.floor(y * 900), np.floor(z * 900)
        hs = hash3(sx, sy, sz, 3.0)
        star = np.where((hs > SKY["star_density"]) & (y > 0.05), (hs - SKY["star_density"]) / (1 - SKY["star_density"]), 0.0)
        star *= smooth(0.05, 0.35, y) * (0.6 + 0.4 * hash3(sx, sy, sz, 9.0))
        # the moon: a disc with a little texture, darker toward its edge, and a soft two-part halo
        cosang = np.clip(x * moon[0] + y * moon[1] + z * moon[2], -1, 1)
        ang = np.arccos(cosang)
        mr = math.radians(SKY["moon_radius_deg"])
        disc = smooth(mr, mr * 0.9, ang)
        limb = np.sqrt(np.clip(1 - (ang / mr) ** 2, 0, 1))
        craters = 0.8 + 0.2 * fbm2(x * 400, z * 400, 3, 21.0)
        moon_col = np.array([1.0, 0.97, 0.9]) * SKY["moon_bright"] * (0.55 + 0.45 * limb)[..., None] * craters[..., None]
        a1, r1, a2, r2 = SKY["halo"]
        halo = a1 * np.exp(-ang / r1) + a2 * 0.3 * np.exp(-ang / r2)
        # clouds: a layer seen in perspective (it recedes and thins toward the horizon), lit from the moon's side
        k = 1.0 / (np.maximum(y, 0.0) + 0.12)
        cx, cz = x * k * SKY["cloud_scale"], z * k * SKY["cloud_scale"]
        n = fbm2(cx + 3.1, cz - 7.7, 6, 1.0)
        cover = smooth(SKY["cloud_cover"] - SKY["cloud_soft"], SKY["cloud_cover"] + SKY["cloud_soft"], n)
        cover *= smooth(0.0, 0.18, y)                                        # into haze at the horizon
        thin = 1 - smooth(SKY["cloud_cover"], SKY["cloud_cover"] + 0.35, n)   # edges and wisps are thin
        near_moon = np.exp(-ang / 0.55)
        cloud_col = np.array(SKY["cloud_dark"]) + np.array(SKY["cloud_lit"]) * (0.25 + 1.6 * near_moon * thin)[..., None]
        sky = col + (star * 1.5)[..., None] + (halo[..., None] * np.array([0.75, 0.8, 0.95]))
        sky = sky * (1 - cover[..., None]) + cloud_col * cover[..., None] + (halo * 0.5 * cover)[..., None] * np.array([0.7, 0.75, 0.9])
        sky = sky * (1 - disc[..., None] * (1 - 0.6 * cover[..., None])) + moon_col * (disc * (1 - 0.6 * cover))[..., None]
        img[rows] = sky.astype(np.float32)
    save_image(SKY_OUT, img[::-1], "OPEN_EXR")   # Blender images run bottom-up


def save_image(path, rgb, fmt, alpha=None):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    h, w = rgb.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=(fmt == "OPEN_EXR"))
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = rgb
    if alpha is not None:
        px[..., 3] = alpha
    im.pixels.foreach_set(px.ravel())
    if fmt == "OPEN_EXR":
        # half floats, DWAA compression: a few MB instead of 134 (the scene's settings drive save_render)
        st = bpy.context.scene.render.image_settings
        st.file_format = "OPEN_EXR"
        st.color_depth = "16"
        st.exr_codec = "DWAA"
        im.save_render(path, scene=bpy.context.scene)
    else:
        im.filepath_raw = path
        im.file_format = fmt
        im.save()
    bpy.data.images.remove(im)


# ---------------------------------------------------------------- warning text

def build_text():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    W, H = TEXT["width"], TEXT["height"]
    bpy.ops.object.text_add(location=(0, 0, 0))
    t = bpy.context.active_object
    t.data.body = TEXT["body"]
    font = os.path.join(PROJECT, "Assets", "UI", "Fonts", "BebasNeue-Regular.ttf")   # the HUD's font
    if os.path.exists(font):
        t.data.font = bpy.data.fonts.load(font)
    t.data.align_x = "LEFT"
    t.data.align_y = "CENTER"
    t.data.size = 1.0
    t.data.space_character = 1.1
    bpy.context.view_layer.update()
    m = bpy.data.materials.new("White")
    m.use_nodes = True
    nodes = m.node_tree.nodes
    for nd in list(nodes):
        nodes.remove(nd)
    em = nodes.new("ShaderNodeEmission"); em.inputs["Strength"].default_value = 1.0
    out = nodes.new("ShaderNodeOutputMaterial")
    m.node_tree.links.new(em.outputs[0], out.inputs[0])
    t.data.materials.append(m)
    # fit the line across the whole strip (it repeats end to end round the ring)
    bpy.ops.object.convert(target="MESH")
    t = bpy.context.active_object
    xs = [v.co.x for v in t.data.vertices]
    ys = [v.co.y for v in t.data.vertices]
    width, text_h = max(xs) - min(xs), max(ys) - min(ys)
    strip_w = width * 1.035                       # the trailing gap closes the seam
    strip_h = text_h / TEXT["fill"]                # the letters fill this share of the band's height
    H = int(round(W * strip_h / strip_w / 8.0)) * 8
    strip_h = strip_w * H / W
    cam_data = bpy.data.cameras.new("cam")
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = strip_w
    cam = bpy.data.objects.new("cam", cam_data)
    sc.collection.objects.link(cam)
    cam.location = (min(xs) + strip_w / 2, 0.0, 10.0)
    sc.camera = cam
    t.location.y = -(max(ys) + min(ys)) / 2
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.filepath = TEXT_OUT
    os.makedirs(os.path.dirname(TEXT_OUT), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    print("ZR_TEXT", TEXT_OUT, f"{W} x {H} px; strip length = {strip_w / strip_h:.3f} x the text band height")


if "--text" in argv:
    build_text()
if "--sky" in argv:
    moon = (0.262, 0.530, 0.807)
    if "--moon" in argv:
        moon = tuple(float(v) for v in argv[argv.index("--moon") + 1].split(","))
    build_sky(moon)
    print("ZR_SKY", SKY_OUT)
