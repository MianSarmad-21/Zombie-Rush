"""Sleeve cloth for the first-person pistol arms (FP_Pistol2): a tileable charcoal jacket fabric (twill weave, fibre
grain, soft wear) to sit with the pack's black leather gloves. Writes, at SIZE:
  Assets/Models/2026-11-10_FPArms/Textures/FP2_Sleeve_Albedo.png    colour (alpha = smoothness)
  Assets/Models/2026-11-10_FPArms/Textures/FP2_Sleeve_Normal.png    tangent-space normal (OpenGL, green up)
Every pattern is periodic over the tile, so it repeats without seams. Run:
  blender -b -P Blender/fp_sleeve_cloth.py
"""
import bpy, os, math
import numpy as np

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
OUT = PROJECT + "/Assets/Models/2026-11-10_FPArms/Textures"
SIZE = 1024
BASE_RGB = (17, 17, 18)             # near-black, the tone of the pack's leather gloves (0-255)
TONE_VAR = 0.14                     # large soft light/dark patches (wear)
WEAVE_PERIOD = 16                   # px between twill ribs (must divide SIZE)
WEAVE_DEPTH = 1.0
FIBRE = 0.35                        # fine fibre grain in the height
NORMAL_STRENGTH = 3.0
CREASE = 2.5                        # soft cloth creases (big, stretched noise) in the height
CREASE_TONE = 0.12                  # creases a little darker in the folds
SMOOTH = 0.30                       # cloth is matte
SEED = 11

def save(a, path, color=True):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=False)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)

def periodic_noise(rng, cells):
    """Smooth tileable noise: random values on a cells x cells grid, upsampled with wraparound cosine blending."""
    g = rng.standard_normal((cells, cells)).astype(np.float32)
    t = np.arange(SIZE, dtype=np.float32) * cells / SIZE
    i0 = np.floor(t).astype(int) % cells; i1 = (i0 + 1) % cells
    f = t - np.floor(t); f = (1 - np.cos(f * math.pi)) * 0.5
    rows = g[i0][:, i0] * (1 - f)[None, :] + g[i0][:, i1] * f[None, :]
    rows2 = g[i1][:, i0] * (1 - f)[None, :] + g[i1][:, i1] * f[None, :]
    return rows * (1 - f)[:, None] + rows2 * f[:, None]

rng = np.random.default_rng(SEED)
yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
# 2/1 twill: diagonal ribs, with the warp/weft crossing showing as a finer cross pattern
rib = np.sin(2 * math.pi * (xx + yy) / WEAVE_PERIOD)
cross = np.sin(2 * math.pi * xx / (WEAVE_PERIOD / 2)) * np.sin(2 * math.pi * yy / (WEAVE_PERIOD / 2))
fibre = periodic_noise(rng, 256) * 0.6 + periodic_noise(rng, 128) * 0.4
wear = periodic_noise(rng, 6) * 0.7 + periodic_noise(rng, 16) * 0.3
cr = periodic_noise(rng, 24)                      # creases: noise squashed along one axis (rings round the sleeve)
cr = (cr + np.roll(cr, SIZE // 48, 1) + np.roll(cr, -SIZE // 48, 1) + np.roll(cr, SIZE // 24, 1) + np.roll(cr, -SIZE // 24, 1)) / 5
cr = 1 - np.abs(cr) / (np.abs(cr).max() + 1e-6)     # sharp ridges where the noise crosses zero
height = WEAVE_DEPTH * (0.7 * rib + 0.3 * cross) + FIBRE * fibre + CREASE * cr ** 4

col = np.array(BASE_RGB, np.float32) / 255.0
shade = 1.0 + TONE_VAR * wear / (np.abs(wear).max() + 1e-6) + 0.08 * rib + 0.06 * fibre - CREASE_TONE * (1 - cr ** 4)
rgb = np.clip(col[None, None, :] * shade[..., None], 0, 1)
alb = np.concatenate([rgb, np.full((SIZE, SIZE, 1), SMOOTH, np.float32)], -1)

gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
nx, ny, nz = -gx * NORMAL_STRENGTH * 0.15, -gy * NORMAL_STRENGTH * 0.15, np.ones_like(height)
ln = np.sqrt(nx * nx + ny * ny + nz * nz)
nrm = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5, np.ones_like(height)], -1)

os.makedirs(OUT, exist_ok=True)
save(alb, OUT + "/FP2_Sleeve_Albedo.png", True)
save(nrm, OUT + "/FP2_Sleeve_Normal.png", False)
print("[cloth] wrote FP2_Sleeve_Albedo.png and FP2_Sleeve_Normal.png at", SIZE, flush=True)
