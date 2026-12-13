"""Keycap badge (2026-12-10): the small key hint on the HUD weapon squares (1, 2, 3) and the grenade square (G).

Run:  blender -b --factory-startup -P Blender/rush_keycap.py -- [--out DIR]

Draws one full-colour sprite, a physical keyboard key seen from the front: a dark gunmetal cap with a soft top
light, a deeper lip under it (the key's side wall), a thin amber rim and a faint drop shadow. The letter is a Unity
Text on top, so one sprite serves every key. Writes rk_keycap.png (192 x 192) into Assets/UI/Rush/Sprites/.
"""
import os
import sys

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[argv.index("--out") + 1] if "--out" in argv else \
    "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/UI/Rush/Sprites/"
N = 192                      # sprite size in pixels
CAP = (0.13, 0.08, 0.87, 0.80)   # cap face box (x0, y0 from top, x1, y1), fraction of N
LIP = 0.10                   # lip depth under the face, fraction of N
RADIUS = 0.16                # corner radius, fraction of N
RIM = 0.022                  # amber rim width, fraction of N
FACE_TOP = np.array([0.30, 0.32, 0.36])
FACE_BOT = np.array([0.13, 0.14, 0.16])
LIP_COL = np.array([0.06, 0.065, 0.075])
RIM_COL = np.array([0.94, 0.78, 0.37])    # KitStyle neonOrange-like amber, the squares' key colour
SHADOW_A = 0.45


def rrect_sdf(px, py, box, r):
    """Signed distance (pixels) to a rounded rectangle; negative inside."""
    x0, y0, x1, y1 = box
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    hx, hy = (x1 - x0) / 2 - r, (y1 - y0) / 2 - r
    qx, qy = np.abs(px - cx) - hx, np.abs(py - cy) - hy
    out = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0))
    return out + np.minimum(np.maximum(qx, qy), 0) - r


def cover(d):
    """Anti-aliased coverage from a signed distance."""
    return np.clip(0.5 - d, 0, 1)


def over(dst_rgb, dst_a, rgb, a):
    out_a = a + dst_a * (1 - a)
    safe = np.maximum(out_a, 1e-6)[..., None]
    out_rgb = (rgb * a[..., None] + dst_rgb * (dst_a * (1 - a))[..., None]) / safe
    return out_rgb, out_a


def main():
    yy, xx = np.mgrid[0:N, 0:N].astype(float) + 0.5
    r = RADIUS * N
    face = tuple(v * N for v in CAP)
    body = (face[0], face[1], face[2], face[3] + LIP * N)          # face plus the lip below it
    rgb = np.zeros((N, N, 3)); a = np.zeros((N, N))

    # drop shadow: the body shifted down, blurred by a wide edge
    d_sh = rrect_sdf(xx, yy - 0.03 * N, body, r)
    sh = np.clip(1 - (d_sh + 2) / (0.06 * N), 0, 1) ** 2 * SHADOW_A
    rgb, a = over(rgb, a, np.zeros((N, N, 3)), sh)

    # body (lip colour), then rim line round the whole key
    d_body = rrect_sdf(xx, yy, body, r)
    lip_shade = LIP_COL * (1 + 0.25 * np.clip((yy - face[3]) / (LIP * N), 0, 1))[..., None]
    rgb, a = over(rgb, a, lip_shade, cover(d_body))

    # face: vertical gradient, soft top light, slight dish toward the middle
    d_face = rrect_sdf(xx, yy, face, r * 0.85)
    t = np.clip((yy - face[1]) / (face[3] - face[1]), 0, 1)[..., None]
    col = FACE_TOP * (1 - t) + FACE_BOT * t
    cx, cy = (face[0] + face[2]) / 2, (face[1] + face[3]) / 2
    dish = np.hypot((xx - cx) / (face[2] - face[0]), (yy - cy) / (face[3] - face[1]))
    col = col * (0.9 + 0.2 * np.clip(dish, 0, 0.7))[..., None]
    top_light = np.clip(1 - (yy - face[1]) / (0.08 * N), 0, 1) * cover(d_face)
    col = col + top_light[..., None] * 0.10
    rgb, a = over(rgb, a, col, cover(d_face))

    # amber rim: a thin ring on the outer edge of the body and a fainter one where face meets lip
    rim = cover(np.abs(d_body + RIM * N * 0.5) - RIM * N * 0.5)
    rgb, a = over(rgb, a, np.broadcast_to(RIM_COL, (N, N, 3)), rim)
    seam = cover(np.abs(d_face) - RIM * N * 0.3) * (yy > cy) * 0.55
    rgb, a = over(rgb, a, np.broadcast_to(RIM_COL * 0.8, (N, N, 3)), seam)

    img = bpy.data.images.new("rk_keycap", N, N, alpha=True)
    px = np.concatenate([np.clip(rgb, 0, 1), a[..., None]], axis=2)[::-1]   # Blender rows go bottom-up
    img.pixels.foreach_set(px.astype(np.float32).ravel())
    img.filepath_raw = os.path.join(OUT, "rk_keycap.png")
    img.file_format = "PNG"
    img.alpha_mode = "STRAIGHT"
    img.save()
    print("[keycap] wrote", img.filepath_raw, flush=True)


main()
