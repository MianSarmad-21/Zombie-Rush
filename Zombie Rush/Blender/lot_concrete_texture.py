"""Zombie Rush lot paving (2026-11-28): seamless concrete paving slabs for ZR_Lot_Concrete (the yard lot round the base).

    blender -b --factory-startup -P Blender/lot_concrete_texture.py
or inside Blender: exec(open(<this file>).read())

Writes Assets/Models/2026-11-24_RoadKit/Textures/ZR_Concrete_Albedo.png and ZR_Concrete_Normal.png (2048 px,
tileable). One tile = SLABS x SLABS square slabs (the lot maps one tile to about 4.4 m, so a slab is about 1.1 m):
each slab its own tone, recessed joints with grime, worn chipped edges, a few fine cracks, oil and water stains,
fine aggregate grain. The old textures are in Backups/2026-11-28_LotConcrete/.
"""
import os

import bpy
import numpy as np

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/"
OUT = PROJECT + "Assets/Models/2026-11-24_RoadKit/Textures/"
N = 2048                 # texture size
SLABS = 4                # slabs per tile side
JOINT = 0.006            # joint half width, share of a slab
SEED = 11
BASE = 0.36              # concrete grey (linear-ish, written as sRGB values 0..1)
rng = np.random.default_rng(SEED)


def fnoise(scale, power=2.0):
    """Tileable fractal noise in 0..1: white noise filtered in frequency space (wraps by construction)."""
    w = rng.standard_normal((N, N))
    fx = np.fft.fftfreq(N)[:, None]; fy = np.fft.fftfreq(N)[None, :]
    f = np.sqrt(fx * fx + fy * fy); f[0, 0] = 1.0
    spec = np.fft.fft2(w) / (f * N / scale) ** power
    spec[0, 0] = 0
    n = np.real(np.fft.ifft2(spec))
    n -= n.min(); n /= max(n.max(), 1e-9)
    return n


def smooth(a, r):
    """Box blur with wrap (tileable), radius r pixels, three passes."""
    for _ in range(3):
        for ax in (0, 1):
            a = sum(np.roll(a, k, axis=ax) for k in range(-r, r + 1)) / (2 * r + 1)
    return a


def crack_map(count):
    """Thin wandering cracks (random walks), each inside one slab, wrapped."""
    m = np.zeros((N, N), np.float32)
    s = N // SLABS
    for _ in range(count):
        sx, sy = rng.integers(0, SLABS, 2)
        x = sx * s + rng.uniform(0.2, 0.8) * s; y = sy * s + rng.uniform(0.2, 0.8) * s
        a = rng.uniform(0, 2 * np.pi); a0 = a; length = rng.integers(int(s * 0.2), int(s * 0.55))
        for _ in range(length):
            a += rng.normal(0, 0.06) + (a0 - a) * 0.02          # mostly straight, a slight jag, no loops
            if rng.random() < 0.004: a0 += rng.choice((-0.7, 0.7))   # an occasional kink
            x += np.cos(a); y += np.sin(a)
            if not (sx * s + 6 < x < (sx + 1) * s - 6 and sy * s + 6 < y < (sy + 1) * s - 6): break
            m[int(y) % N, int(x) % N] = 1.0
    return np.clip(smooth(m, 1) * 2.2, 0, 1)


def main():
    u = (np.arange(N) + 0.5) / N * SLABS
    gx, gy = np.meshgrid(u, u)
    fx, fy = gx % 1.0, gy % 1.0
    ix, iy = np.floor(gx).astype(int), np.floor(gy).astype(int)
    # distance to the nearest joint (share of a slab), with a little wobble so joints are not ruler-straight
    wob = (fnoise(24) - 0.5) * 0.006
    edge = np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy)) + wob
    joint = np.clip(1 - (edge - JOINT) / 0.006, 0, 1)                 # 1 in the joint
    bevel = np.clip((edge - JOINT) / 0.03, 0, 1)                      # 0 at the slab edge -> 1 inside
    chips = ((fnoise(90) > 0.8) & (edge < JOINT + 0.012)).astype(np.float32)   # small chips on slab edges
    # per-slab tone and a gentle gradient across each slab (slabs settle unevenly)
    tone = rng.uniform(-0.05, 0.05, (SLABS, SLABS))[iy % SLABS, ix % SLABS]
    tilt = rng.uniform(-0.03, 0.03, (SLABS, SLABS, 2))
    grad = tilt[iy % SLABS, ix % SLABS, 0] * (fx - 0.5) + tilt[iy % SLABS, ix % SLABS, 1] * (fy - 0.5)
    grain = fnoise(256, 1.0); mottle = fnoise(6, 1.8); pits = (fnoise(500, 0.7) > 0.8).astype(np.float32)
    speck = fnoise(700, 0.5)
    stains = np.clip((fnoise(3, 2.2) - 0.6) * 3.0, 0, 1)              # big oil / water stains
    cracks = crack_map(10)
    v = BASE + tone * 0.7 + grad + (mottle - 0.5) * 0.09 + (grain - 0.5) * 0.10 + (speck - 0.5) * 0.08 - pits * 0.06
    v -= stains * 0.12
    grime = smooth(joint, 6)                                          # dirt collects along the joints
    v = v * (1 - 0.18 * grime) - joint * 0.08 - cracks * 0.09 - chips * 0.04
    v = np.clip(v, 0.03, 0.95)
    col = np.stack([v * 0.99, v * 0.985, v * 1.0], -1)                # a hint of cool grey
    col[..., 0] += stains * 0.012                                     # oil goes slightly brown
    # height -> normal
    h = bevel * 0.6 + (grain - 0.5) * 0.08 - cracks * 0.5 - chips * 0.3 - pits * 0.05 + (mottle - 0.5) * 0.05
    h = smooth(h, 1)
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5 * 9.0
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5 * 9.0
    nz = 1.0 / np.sqrt(dx * dx + dy * dy + 1.0)
    nrm = np.stack([-dx * nz * 0.5 + 0.5, dy * nz * 0.5 + 0.5, nz * 0.5 + 0.5], -1)   # OpenGL / Unity (+Y up)
    save(col, OUT + "ZR_Concrete_Albedo.png", srgb=True)
    save(nrm, OUT + "ZR_Concrete_Normal.png", srgb=False)
    print("[lot] wrote", OUT, N, "px,", SLABS, "x", SLABS, "slabs per tile")


def save(arr, path, srgb):
    img = bpy.data.images.new("ZR_tmp_lot", N, N, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    rgba = np.concatenate([arr, np.ones((N, N, 1))], -1)[::-1].astype(np.float32)   # Blender rows go bottom-up
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path; img.file_format = "PNG"
    try: img.save(filepath=path)
    except TypeError: img.save()
    bpy.data.images.remove(img)


main()
