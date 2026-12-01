"""First-person glove maps for the hand-pack arms (2026-11-29): the pack ships one 1024 colour map, so up close the gloves
look flat and the black stretch-mesh smears into streaks. This builds, at MAP_SIZE, from the pack's own glove_2_col.png
(recoloured to dark tactical olive, GLOVE_RGB) and sleeve_col.png (its camo, darkened):

  Textures/Pack_Glove_Albedo2K.png   colour: upscaled, sharpened, the black mesh cleaned of streaks;
                                     alpha = smoothness (URP Lit reads it with Smoothness Source = Albedo Alpha)
  Textures/Pack_Sleeve_Albedo2K.png / Pack_Sleeve_Normal2K.png   the camo sleeve, same layout
  Textures/Pack_Glove_Normal2K.png   tangent-space normal (OpenGL, green up) from a height built of the map's own
                                     stitching and weave plus a fine grain per material

Materials come from the colours: tan leather (knuckle armour, palm), light knit fabric (fingers, back), black
stretch mesh / rubber (straps, pads). Run:
  blender -b -P Blender/fp_glove_maps.py
"""
import bpy, os
import numpy as np

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
SRC = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/GameAssets/FPH/g36-with-hands-and-animation/textures/glove_2_col.png"
OUT = PROJECT + "/Assets/Models/2026-11-10_FPArms/Textures"
MAP_SIZE = 2048

SHARPEN = 0.6                       # unsharp amount on the upscaled colour
MESH_CLEAN = 0.7                    # how much of the black mesh's streaky detail is replaced by its smoothed colour
SMOOTH = dict(leather=0.38, knit=0.12, mesh=0.22, rubber=0.48)   # smoothness per material
HEIGHT_DETAIL = 1.0                 # the map's own fine detail (stitching, weave) as height
HEIGHT_SEAM = 0.8                   # panel edges where materials meet
GRAIN = dict(leather=0.15, knit=0.55, mesh=0.45, rubber=0.15)    # fine procedural grain per material
KNIT_PERIOD = 9.0                   # px at MAP_SIZE between knit ridges
NORMAL_STRENGTH = 1.6
SEED = 7
# dark tactical look (the user's references): each glove material recoloured, its own light and shade kept
GLOVE_RGB = dict(leather=(54, 54, 42), knit=(52, 54, 44), mesh=(32, 33, 28), rubber=(28, 28, 26))   # 0-255
GLOVE_CONTRAST = 0.9                # how much of the original light/shade survives the recolour
SLEEVE_SRC = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/GameAssets/FPH/g36-with-hands-and-animation/textures/sleeve_col.png"
SLEEVE_DARK = 0.55                  # camo brightness kept
SLEEVE_SAT = 0.75                   # camo colour kept
SLEEVE_TINT = (0.92, 1.0, 0.88)     # towards green-grey
SLEEVE_SMOOTH = 0.12

def log(*a): print("[gloves]", *a, flush=True)

def load(path):
    im = bpy.data.images.load(path, check_existing=False)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    return a

def save(a, path, alpha=True):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=alpha, float_buffer=False)
    im.colorspace_settings.name = "sRGB" if alpha else "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)

def upscale(a, size):
    """Bicubic-ish: Blender's own scale (bilinear) twice through, then sharpened by the caller."""
    h, w = a.shape[:2]
    im = bpy.data.images.new("up", w, h, alpha=True, float_buffer=True)
    im.pixels.foreach_set(a.ravel()); im.scale(size, size)
    out = np.array(im.pixels[:], np.float32).reshape(size, size, 4)
    bpy.data.images.remove(im)
    return out

def blur(x, sigma):
    """Separable Gaussian (edges clamped)."""
    r = max(1, int(3 * sigma)); k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    def run(v, axis):
        pad = [(0, 0)] * v.ndim; pad[axis] = (r, r)
        p = np.pad(v, pad, mode="edge")
        out = np.zeros_like(v)
        for i, kk in enumerate(k):
            sl = [slice(None)] * v.ndim; sl[axis] = slice(i, i + v.shape[axis]); out += kk * p[tuple(sl)]
        return out
    return run(run(x, 0), 1)

def hsv(rgb):
    mx = rgb.max(-1); mn = rgb.min(-1); d = mx - mn + 1e-6
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    hue = np.where(mx == r, ((g - b) / d) % 6, np.where(mx == g, (b - r) / d + 2, (r - g) / d + 4)) / 6.0
    sat = np.where(mx > 1e-4, d / (mx + 1e-6), 0)
    return hue, sat, mx

src = load(SRC)
log("source", src.shape[1], "x", src.shape[0])
col = upscale(src, MAP_SIZE)
col[..., :3] = np.clip(col[..., :3] + SHARPEN * (col[..., :3] - blur(col[..., :3], 1.6)), 0, 1)
rgb = col[..., :3]
lum = rgb @ np.array([0.299, 0.587, 0.114], np.float32)

# materials from colour (soft masks)
h, s, v = hsv(blur(rgb, 2.0))
leather = np.clip((s - 0.18) / 0.12, 0, 1) * np.clip(1 - np.abs(h - 0.09) / 0.07, 0, 1) * np.clip((v - 0.2) / 0.1, 0, 1)
dark = np.clip((0.22 - v) / 0.08, 0, 1)
knit = np.clip(1 - leather - dark, 0, 1)
rubber = dark * np.clip((blur(lum, 1.0) - blur(lum, 6.0)) * 12, 0, 1)    # raised shiny pads stand out of the dark areas
mesh = np.clip(dark - rubber, 0, 1)
masks = dict(leather=leather, knit=knit, mesh=mesh, rubber=rubber)
for k, m in masks.items(): log(f"{k}: {m.mean() * 100:.0f}% of the map")

# recolour: each material to its dark colour times its own local light/shade
base_l = blur(lum, 12.0) + 1e-3
shade = np.clip(1.0 + GLOVE_CONTRAST * (lum / base_l - 1.0), 0.3, 1.8)
zone = sum(np.array(GLOVE_RGB[k], np.float32)[None, None, :] / 255.0 * m[..., None] for k, m in masks.items())
zone_l = sum(float((lum * m).sum() / max(m.sum(), 1)) * m for m in masks.values()) + 1e-3
form = np.clip(base_l / zone_l, 0.7, 1.2)          # big shading (folds) kept relative to each material's mean
rgb = np.clip(zone * (shade * form)[..., None], 0, 1)

# the black stretch mesh: smoothed colour (no streaks) with a little of its detail kept
smooth_col = blur(rgb, 3.0)
rgb = rgb * (1 - MESH_CLEAN * mesh[..., None]) + smooth_col * (MESH_CLEAN * mesh[..., None])

# height: own detail + seams + grain per material
rng = np.random.default_rng(SEED)
detail = lum - blur(lum, 2.5)
seam = sum(blur(m, 1.5) for m in masks.values())
edges = np.zeros_like(lum)
for m in masks.values():
    gy, gx = np.gradient(blur(m, 1.2)); edges += np.hypot(gx, gy)
yy, xx = np.mgrid[0:MAP_SIZE, 0:MAP_SIZE].astype(np.float32)
knit_pat = 0.5 * (np.sin(2 * np.pi * xx / KNIT_PERIOD) * np.sin(2 * np.pi * yy / KNIT_PERIOD))
noise = blur(rng.standard_normal(lum.shape).astype(np.float32), 0.8)
noise /= noise.std() + 1e-6
coarse = blur(rng.standard_normal(lum.shape).astype(np.float32), 3.0); coarse /= coarse.std() + 1e-6
height = HEIGHT_DETAIL * detail * 4 - HEIGHT_SEAM * blur(edges, 1.0) * 2
height += GRAIN["leather"] * leather * (0.06 * noise + 0.04 * coarse)
height += GRAIN["knit"] * knit * (0.08 * knit_pat + 0.02 * noise)
height += GRAIN["mesh"] * mesh * 0.07 * np.abs(np.sin(2 * np.pi * xx / 6.0) + np.sin(2 * np.pi * yy / 6.0)) * 0.5
height += GRAIN["rubber"] * rubber * 0.03 * coarse
gy, gx = np.gradient(height)
nx, ny, nz = -gx * NORMAL_STRENGTH, gy * NORMAL_STRENGTH, np.ones_like(height)   # image rows run bottom-up in Blender
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
normal = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5, np.ones_like(height)], -1)

smooth = sum(SMOOTH[k] * m for k, m in masks.items())
alb = np.concatenate([np.clip(rgb, 0, 1), smooth[..., None]], -1)
os.makedirs(OUT, exist_ok=True)
save(alb, OUT + "/Pack_Glove_Albedo2K.png")
save(normal, OUT + "/Pack_Glove_Normal2K.png", alpha=False)
log("wrote Pack_Glove_Albedo2K.png (alpha = smoothness) and Pack_Glove_Normal2K.png at", MAP_SIZE)

# ------------------------------------------------------------------ sleeve: the pack's camo, darker and greener
sl = upscale(load(SLEEVE_SRC), MAP_SIZE)
srgb = np.clip(sl[..., :3] + SHARPEN * 0.6 * (sl[..., :3] - blur(sl[..., :3], 1.6)), 0, 1)
sl_l = srgb @ np.array([0.299, 0.587, 0.114], np.float32)
srgb = (sl_l[..., None] + SLEEVE_SAT * (srgb - sl_l[..., None])) * SLEEVE_DARK * np.array(SLEEVE_TINT, np.float32)
sh = (sl_l - blur(sl_l, 2.0)) * 4 + 0.08 * blur(rng.standard_normal(sl_l.shape).astype(np.float32), 0.7) / 3
gy, gx = np.gradient(sh)
nx, ny, nz = -gx * NORMAL_STRENGTH, gy * NORMAL_STRENGTH, np.ones_like(sh)
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
save(np.concatenate([np.clip(srgb, 0, 1), np.full_like(sl_l, SLEEVE_SMOOTH)[..., None]], -1), OUT + "/Pack_Sleeve_Albedo2K.png")
save(np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5, np.ones_like(sh)], -1), OUT + "/Pack_Sleeve_Normal2K.png", alpha=False)
log("wrote Pack_Sleeve_Albedo2K.png and Pack_Sleeve_Normal2K.png (camo)")
