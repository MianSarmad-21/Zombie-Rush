"""Black leather glove maps, shared by the first-person arms (Blender/fp_pistol2_build.py for the pistol, Blender/fp_glove_black.py
for the rifle's pack arms). Plain numpy on image arrays (rows bottom-up, as Blender stores pixels).

leather(rgb, nrm) takes a glove colour map and its normal map (0..1 arrays, H x W x 3) and returns new ones:
  colour: either the map's own colour lifted (keeps the pack's panels) or recoloured to BLACK with the map's light and shade;
  normal: the map's own normal made stronger, plus the map's fine detail (stitching, perforations) as relief and a pebbled
          leather grain, so the glove reads as leather up close instead of a flat dark shape.
"""
import numpy as np

BLACK = (0.145, 0.143, 0.150)        # black leather base colour (linear-ish 0..1 in the sRGB image)

def blur(x, s):
    r = max(1, int(3 * s)); k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2); k /= k.sum()
    def run(v, ax):
        pad = [(0, 0)] * v.ndim; pad[ax] = (r, r); p = np.pad(v, pad, mode="wrap")
        out = np.zeros_like(v)
        for i, kk in enumerate(k):
            sl = [slice(None)] * v.ndim; sl[ax] = slice(i, i + v.shape[ax]); out += kk * p[tuple(sl)]
        return out
    return run(run(x, 0), 1)

def grain(shape, seed, cell):
    """Pebbled leather: rounded bumps about `cell` px across (thresholded blurred noise, then softened)."""
    rng = np.random.default_rng(seed)
    n = blur(rng.standard_normal(shape).astype(np.float32), cell * 0.35)
    n = (n - n.mean()) / (n.std() + 1e-6)
    pebbles = blur(np.clip(n, 0, None), cell * 0.18)
    fine = blur(rng.standard_normal(shape).astype(np.float32), 0.7)
    return pebbles / (pebbles.std() + 1e-6) + 0.25 * fine / (fine.std() + 1e-6)

def leather(rgb, nrm, recolor=False, lift=1.45, lift_add=0.018, normal_gain=1.8, detail=5.0, grain_amt=0.35,
            grain_cell=None, strength=0.9, seed=3):
    h, w = rgb.shape[:2]
    lum = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
    if recolor:
        shade = np.clip(blur(lum, max(h, w) / 160) / (lum.mean() + 1e-4), 0.55, 1.5)
        local = np.clip(1.0 + 1.6 * (lum - blur(lum, 2.0)) / (lum.mean() + 1e-4), 0.6, 1.5)
        out = np.array(BLACK, np.float32)[None, None, :] * (shade * local)[..., None]
    else:
        out = np.clip(rgb * lift + lift_add, 0, 1)
    # relief: the map's own fine detail (seams, stitches, holes) + leather grain
    cell = grain_cell or max(3.0, w / 340)
    height = detail * (lum - blur(lum, 1.5)) + grain_amt * grain((h, w), seed, cell) * 0.05
    gx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5
    gy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5
    n0 = nrm * 2.0 - 1.0
    nx = n0[..., 0] * normal_gain - gx * strength * 10
    ny = n0[..., 1] * normal_gain - gy * strength * 10
    nz = np.clip(n0[..., 2], 0.2, 1.0)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nout = np.stack([nx / ln, ny / ln, nz / ln], -1) * 0.5 + 0.5
    return np.clip(out, 0, 1), np.clip(nout, 0, 1)
