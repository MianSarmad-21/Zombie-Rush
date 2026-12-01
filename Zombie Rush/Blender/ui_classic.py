# The "classic military" UI kit for Zombie Rush: bold white glyph icons (tinted in Unity), weapon silhouettes,
# a compass dial and radar frame, key boxes, bars, fades and touch-button bases. Anti-aliased signed-distance
# drawing, white on transparent, so every colour is set on the Image in Unity.
# Writes Assets/UI/Classic/Icons/*.png and Assets/UI/Classic/Sprites/*.png (+ a contact sheet with --sheet PATH).
# Run: blender -b --factory-startup -P Blender/ui_classic.py -- [--sheet PATH]
import bpy, sys, os, math
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHEET = argv[argv.index("--sheet") + 1] if "--sheet" in argv else None
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "Assets", "UI", "Classic"))
SPR, ICO = os.path.join(ROOT, "Sprites"), os.path.join(ROOT, "Icons")
os.makedirs(SPR, exist_ok=True); os.makedirs(ICO, exist_ok=True)


def save(name, rgba, folder):
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1]).ravel().astype(np.float32))
    img.filepath_raw = os.path.join(folder, name + ".png"); img.file_format = "PNG"; img.save()
    bpy.data.images.remove(img)
    return rgba


def white(a):
    out = np.ones(a.shape + (4,), np.float32); out[..., 3] = np.clip(a, 0, 1); return out


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x + 0.5, y + 0.5


def cover(d):
    return np.clip(0.5 - d, 0.0, 1.0)


def seg(x, y, a, b, w):
    px, py = x - a[0], y - a[1]; vx, vy = b[0] - a[0], b[1] - a[1]
    t = np.clip((px * vx + py * vy) / max(vx * vx + vy * vy, 1e-6), 0, 1)
    return np.hypot(px - vx * t, py - vy * t) - w / 2


def poly(x, y, pts, w=None):
    d = np.full(x.shape, 1e9, np.float32); inside = np.zeros(x.shape, bool)
    for i in range(len(pts)):
        (ax, ay), (bx, by) = pts[i], pts[(i + 1) % len(pts)]
        d = np.minimum(d, seg(x, y, (ax, ay), (bx, by), 0))
        inside ^= ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-9) + ax)
    return d - w / 2 if w is not None else np.where(inside, -d, d)


def circ(x, y, c, r): return np.hypot(x - c[0], y - c[1]) - r
def ring(x, y, c, r, w): return np.abs(np.hypot(x - c[0], y - c[1]) - r) - w / 2


def arc(x, y, c, r, w, a0, a1):
    ang = np.degrees(np.arctan2(-(y - c[1]), x - c[0])) % 360
    a0 %= 360; a1 %= 360
    on = (ang >= a0) & (ang <= a1) if a0 <= a1 else (ang >= a0) | (ang <= a1)
    p0 = (c[0] + r * math.cos(math.radians(a0)), c[1] - r * math.sin(math.radians(a0)))
    p1 = (c[0] + r * math.cos(math.radians(a1)), c[1] - r * math.sin(math.radians(a1)))
    return np.where(on, ring(x, y, c, r, w), np.minimum(circ(x, y, p0, w / 2), circ(x, y, p1, w / 2)))


def box(x, y, c, half, r=0.0):
    qx = np.abs(x - c[0]) - (half[0] - r); qy = np.abs(y - c[1]) - (half[1] - r)
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


U = np.minimum
def SUB(a, b): return np.maximum(a, -b)
def round_(d, r): return d - r   # grow a shape by r (rounded corners)


# ------------------------------------------------------------------ icons (128 px, bold glyphs)
S = 128; T = 12.0


def icon(name, fn, w=S, h=S):
    x, y = grid(w, h)
    return name, save("ic_" + name, white(cover(fn(x, y))), ICO)


def person(x, y, cx, cy, s=1.0):
    return U(circ(x, y, (cx, cy - 24 * s), 16 * s), SUB(circ(x, y, (cx, cy + 38 * s), 34 * s), box(x, y, (cx, cy + 62 * s), (60 * s, 22 * s))))


HEART = lambda x, y: round_(U(U(circ(x, y, (44, 46), 26), circ(x, y, (84, 46), 26)), poly(x, y, [(20, 58), (108, 58), (64, 112)])), 1)
ICONS = {
    "heart": HEART,
    "pulse": lambda x, y: SUB(HEART(x, y), poly(x, y, [(8, 62), (40, 62), (50, 42), (62, 86), (74, 54), (80, 62), (120, 62)], 7)),
    "armor": lambda x, y: SUB(poly(x, y, [(64, 10), (108, 26), (102, 78), (64, 118), (26, 78), (20, 26)]), poly(x, y, [(64, 30), (88, 40), (84, 74), (64, 98)])),
    "scrap": lambda x, y: SUB(round_(poly(x, y, [(64 + 50 * math.cos(math.radians(a + 30)), 64 + 50 * math.sin(math.radians(a + 30))) for a in range(0, 360, 60)]), 3), circ(x, y, (64, 64), 18)),
    "skull": lambda x, y: SUB(SUB(SUB(U(circ(x, y, (64, 54), 42), box(x, y, (64, 94), (26, 20), 6)),
                                      U(circ(x, y, (47, 58), 12), circ(x, y, (81, 58), 12))),
                                  poly(x, y, [(64, 72), (56, 86), (72, 86)])),
                              U(seg(x, y, (55, 100), (55, 116), 5), seg(x, y, (73, 100), (73, 116), 5))),
    "grenade": lambda x, y: SUB(U(U(box(x, y, (60, 80), (32, 38), 30), box(x, y, (60, 36), (16, 8), 3)), seg(x, y, (70, 34), (102, 54), 9)),
                                U(seg(x, y, (36, 70), (84, 70), 4), seg(x, y, (36, 92), (84, 92), 4))),
    "turret": lambda x, y: U(U(poly(x, y, [(24, 116), (104, 116), (90, 92), (38, 92)]), box(x, y, (58, 70), (28, 20), 6)),
                             U(seg(x, y, (82, 62), (122, 46), 12), box(x, y, (64, 90), (6, 6)))),
    "eye": lambda x, y: U(U(arc(x, y, (64, 118), 76, T, 52, 128), arc(x, y, (64, 10), 76, T, 232, 308)), circ(x, y, (64, 64), 17)),
    "expand": lambda x, y: np.minimum.reduce([U(seg(x, y, (14 if sx < 0 else 114, 14 if sy < 0 else 114), (46 if sx < 0 else 82, 14 if sy < 0 else 114), T),
                                                seg(x, y, (14 if sx < 0 else 114, 14 if sy < 0 else 114), (14 if sx < 0 else 114, 46 if sy < 0 else 82), T))
                                              for sx in (-1, 1) for sy in (-1, 1)]),
    "crate": lambda x, y: SUB(box(x, y, (64, 66), (52, 44), 6), U(U(box(x, y, (64, 46), (42, 4)), box(x, y, (64, 86), (42, 4))), box(x, y, (64, 66), (4, 34)))),
    "ammo": lambda x, y: U(box(x, y, (64, 88), (16, 30), 3), U(SUB(circ(x, y, (64, 52), 16), box(x, y, (64, 72), (40, 18))), box(x, y, (64, 112), (18, 4)))),
    "star": lambda x, y: poly(x, y, [(64 + (54 if k % 2 == 0 else 22) * math.sin(math.radians(k * 36)), 70 - (54 if k % 2 == 0 else 22) * math.cos(math.radians(k * 36))) for k in range(10)]),
    "star_empty": lambda x, y: poly(x, y, [(64 + (50 if k % 2 == 0 else 20) * math.sin(math.radians(k * 36)), 70 - (50 if k % 2 == 0 else 20) * math.cos(math.radians(k * 36))) for k in range(10)], 8),
    "play": lambda x, y: round_(poly(x, y, [(40, 24), (40, 104), (104, 64)]), 4),
    "restart": lambda x, y: U(arc(x, y, (64, 66), 40, T, 120, 60), poly(x, y, [(80, 10), (112, 36), (76, 50)])),
    "gear": lambda x, y: SUB(U(circ(x, y, (64, 64), 38), np.minimum.reduce([box((x - 64) * math.cos(a) + (y - 64) * math.sin(a) + 64, -(x - 64) * math.sin(a) + (y - 64) * math.cos(a) + 64, (64, 18), (11, 14), 3) for a in [math.radians(k * 45) for k in range(8)]])), circ(x, y, (64, 64), 16)),
    "exit": lambda x, y: U(U(seg(x, y, (62, 18), (20, 18), T), U(seg(x, y, (20, 18), (20, 110), T), seg(x, y, (20, 110), (62, 110), T))), U(seg(x, y, (46, 64), (100, 64), T), poly(x, y, [(88, 40), (118, 64), (88, 88)]))),
    "home": lambda x, y: SUB(U(poly(x, y, [(12, 64), (64, 16), (116, 64), (104, 64), (104, 114), (24, 114), (24, 64)]), box(x, y, (64, 120), (0, 0))), box(x, y, (64, 96), (14, 20))),
    "solo": lambda x, y: person(x, y, 64, 56, 1.25),
    "squad": lambda x, y: U(person(x, y, 40, 64, 0.9), person(x, y, 90, 64, 0.9)),
    "link": lambda x, y: U(SUB(box(x, y, (44, 64), (32, 18), 18), box(x, y, (44, 64), (22, 8), 8)), SUB(box(x, y, (84, 64), (32, 18), 18), box(x, y, (84, 64), (22, 8), 8))),
    "lock": lambda x, y: SUB(U(box(x, y, (64, 82), (38, 30), 6), arc(x, y, (64, 50), 24, T, 0, 180)), circ(x, y, (64, 80), 8)),
    "sound": lambda x, y: U(poly(x, y, [(14, 46), (40, 46), (70, 20), (70, 108), (40, 82), (14, 82)]), U(arc(x, y, (70, 64), 24, 9, -50, 50), arc(x, y, (70, 64), 44, 9, -50, 50))),
    "fire": lambda x, y: U(SUB(circ(x, y, (64, 64), 28), circ(x, y, (64, 64), 18)), np.minimum.reduce([seg(x, y, (64 + 36 * math.cos(a), 64 + 36 * math.sin(a)), (64 + 56 * math.cos(a), 64 + 56 * math.sin(a)), T) for a in [math.radians(k * 90) for k in range(4)]])),
    "aim": lambda x, y: U(ring(x, y, (64, 64), 40, 9), U(circ(x, y, (64, 64), 7), np.minimum.reduce([seg(x, y, (64 + 30 * math.cos(a), 64 + 30 * math.sin(a)), (64 + 58 * math.cos(a), 64 + 58 * math.sin(a)), 8) for a in [math.radians(k * 90) for k in range(4)]]))),
    "jump": lambda x, y: U(U(seg(x, y, (64, 96), (64, 36), T), poly(x, y, [(34, 50), (64, 14), (94, 50)])), seg(x, y, (22, 114), (106, 114), T)),
    "crouch": lambda x, y: U(U(seg(x, y, (64, 14), (64, 70), T), poly(x, y, [(34, 62), (64, 98), (94, 62)])), seg(x, y, (22, 114), (106, 114), T)),
    "reload": lambda x, y: U(U(arc(x, y, (64, 64), 40, T, 30, 160), poly(x, y, [(10, 58), (30, 26), (46, 60)])), U(arc(x, y, (64, 64), 40, T, 210, 340), poly(x, y, [(118, 70), (98, 102), (82, 68)]))),
    "swap": lambda x, y: U(U(seg(x, y, (18, 42), (100, 42), T), poly(x, y, [(86, 20), (116, 42), (86, 64)])), U(seg(x, y, (110, 86), (28, 86), T), poly(x, y, [(42, 64), (12, 86), (42, 108)]))),
    "hand": lambda x, y: U(U(box(x, y, (64, 84), (30, 28), 14), np.minimum.reduce([box(x, y, (40 + 16 * k, 46 - (6 if k in (1, 2) else 0)), (6, 26), 6) for k in range(4)])), box(x, y, (28, 74), (8, 20), 8)),
    "pause": lambda x, y: U(box(x, y, (44, 64), (14, 44), 3), box(x, y, (84, 64), (14, 44), 3)),
    "close": lambda x, y: U(seg(x, y, (28, 28), (100, 100), T + 2), seg(x, y, (100, 28), (28, 100), T + 2)),
    "target": lambda x, y: U(U(ring(x, y, (64, 64), 44, 9), ring(x, y, (64, 64), 18, 9)), U(seg(x, y, (64, 2), (64, 26), 9), seg(x, y, (64, 102), (64, 126), 9))),
    "wave": lambda x, y: np.minimum.reduce([U(seg(x, y, (18, 52 + k * 26), (64, 24 + k * 26), T + 2), seg(x, y, (64, 24 + k * 26), (110, 52 + k * 26), T + 2)) for k in range(3)]),
    "base": lambda x, y: SUB(U(poly(x, y, [(14, 116), (14, 54), (40, 54), (40, 36), (52, 36), (52, 54), (76, 54), (76, 36), (88, 36), (88, 54), (114, 54), (114, 116)]), box(x, y, (64, 120), (0, 0))), box(x, y, (64, 98), (14, 18), 6)),
}

# weapon silhouettes, drawn side on (muzzle right), 256 x 96
W_PISTOL = [(60, 30), (196, 30), (200, 34), (200, 50), (186, 50), (186, 54), (120, 54), (116, 60), (104, 62), (92, 88), (66, 88), (76, 54), (60, 50)]
W_RIFLE = [(6, 40), (40, 34), (72, 34), (80, 28), (150, 28), (150, 24), (160, 24), (160, 28), (232, 30), (250, 30), (250, 36), (196, 38), (196, 44), (150, 44),
           (146, 50), (136, 50), (128, 72), (112, 86), (104, 82), (114, 58), (104, 50), (96, 50), (90, 72), (76, 74), (82, 48), (50, 50), (8, 62)]
W_SHOTGUN = [(4, 42), (44, 34), (84, 32), (92, 28), (250, 28), (250, 36), (210, 36), (210, 46), (128, 46), (124, 52), (108, 52), (100, 70), (86, 70), (92, 50), (60, 50), (6, 64)]
WEAPONS = {"pistol": W_PISTOL, "rifle": W_RIFLE, "shotgun": W_SHOTGUN}


# ------------------------------------------------------------------ sprites
def sprite_fade(name, w, h, axis, a0, a1, power=1.0):
    x, y = grid(w, h)
    t = (x / w) if axis == "x" else (y / h)
    out = np.zeros((h, w, 4), np.float32)
    out[..., 3] = (a0 + (a1 - a0) * t ** power)
    return save(name, out, SPR)


def sprite_radial(name, size, inner, outer, a_in, a_out):
    x, y = grid(size, size)
    r = np.hypot(x - size / 2, y - size / 2) / (size / 2)
    t = np.clip((r - inner) / max(1e-3, outer - inner), 0, 1)
    out = np.zeros((size, size, 4), np.float32); out[..., 3] = a_in + (a_out - a_in) * t * t
    out[r > 1.0, 3] = 0
    return save(name, out, SPR)


def sprite_shape(name, w, h, fn, folder=SPR):
    x, y = grid(w, h)
    return save(name, white(cover(fn(x, y))), folder)


def dial():
    """Compass dial, 512 px: 72 ticks (long every 30 deg), N/E/S/W drawn as strokes at the rim; N at the top."""
    n = 512; c = (n / 2, n / 2); x, y = grid(n, n)
    d = np.full(x.shape, 1e9, np.float32)
    for k in range(72):
        a = math.radians(k * 5)
        if k % 18 == 0: continue                      # the letters stand there
        long_ = k % 6 == 0
        r0, r1 = (n * 0.47, n * (0.38 if long_ else 0.42))
        d = U(d, seg(x, y, (c[0] + r0 * math.sin(a), c[1] - r0 * math.cos(a)), (c[0] + r1 * math.sin(a), c[1] - r1 * math.cos(a)), 6 if long_ else 3.5))
    L = 26; R = n * 0.405; w = 7
    def at(ang):
        a = math.radians(ang); return c[0] + R * math.sin(a), c[1] - R * math.cos(a)
    nx, ny = at(0); ex, ey = at(90); sx, sy = at(180); wx, wy = at(270)
    d = U(d, np.minimum.reduce([seg(x, y, (nx - L * .5, ny + L * .6), (nx - L * .5, ny - L * .6), w), seg(x, y, (nx - L * .5, ny - L * .6), (nx + L * .5, ny + L * .6), w), seg(x, y, (nx + L * .5, ny + L * .6), (nx + L * .5, ny - L * .6), w)]))
    d = U(d, np.minimum.reduce([seg(x, y, (ex - L * .4, ey - L * .6), (ex - L * .4, ey + L * .6), w), seg(x, y, (ex - L * .4, ey - L * .6), (ex + L * .45, ey - L * .6), w), seg(x, y, (ex - L * .4, ey), (ex + L * .3, ey), w), seg(x, y, (ex - L * .4, ey + L * .6), (ex + L * .45, ey + L * .6), w)]))
    d = U(d, np.minimum.reduce([arc(x, y, (sx, sy - L * .3), L * .32, w, 20, 270), arc(x, y, (sx, sy + L * .3), L * .32, w, 200, 90)]))
    d = U(d, np.minimum.reduce([seg(x, y, (wx - L * .6, wy - L * .6), (wx - L * .3, wy + L * .6), w), seg(x, y, (wx - L * .3, wy + L * .6), (wx, wy - L * .1), w), seg(x, y, (wx, wy - L * .1), (wx + L * .3, wy + L * .6), w), seg(x, y, (wx + L * .3, wy + L * .6), (wx + L * .6, wy - L * .6), w)]))
    return save("cl_dial", white(cover(d)), SPR)


for fn in [
    lambda: sprite_fade("cl_fade_right", 256, 8, "x", 0.62, 0.0, 1.2),     # dark at the left edge, gone to the right
    lambda: sprite_fade("cl_fade_left", 256, 8, "x", 0.0, 0.62, 0.8),
    lambda: sprite_fade("cl_fade_up", 8, 256, "y", 0.0, 0.7, 1.4),        # dark at the bottom
    lambda: sprite_fade("cl_fade_down", 8, 256, "y", 0.7, 0.0, 1.4),
    lambda: sprite_radial("cl_vignette", 512, 0.45, 1.0, 0.0, 0.85),
    lambda: sprite_radial("cl_soft_dot", 128, 0.0, 1.0, 1.0, 0.0),
    lambda: sprite_shape("cl_keybox", 48, 48, lambda x, y: np.abs(box(x, y, (24, 24), (22, 22), 6)) - 1.2),
    lambda: sprite_shape("cl_pill", 48, 48, lambda x, y: box(x, y, (24, 24), (23, 23), 10)),
    lambda: sprite_shape("cl_bar", 64, 12, lambda x, y: box(x, y, (32, 6), (31, 5), 2)),
    lambda: sprite_shape("cl_line", 512, 6, lambda x, y: seg(x, y, (3, 3), (509, 3), 2)),
    lambda: sprite_shape("cl_disc", 256, 256, lambda x, y: circ(x, y, (128, 128), 126)),
    lambda: sprite_shape("cl_ring", 256, 256, lambda x, y: ring(x, y, (128, 128), 123, 3.5)),
    lambda: sprite_shape("cl_ring_thick", 256, 256, lambda x, y: ring(x, y, (128, 128), 120, 9)),
    lambda: sprite_shape("cl_pip", 64, 64, lambda x, y: poly(x, y, [(32, 4), (52, 50), (32, 40), (12, 50)])),
    lambda: sprite_shape("cl_chevron", 64, 64, lambda x, y: U(seg(x, y, (20, 12), (44, 32), 8), seg(x, y, (44, 32), (20, 52), 8))),
    lambda: sprite_shape("cl_diamond", 64, 64, lambda x, y: np.abs(poly(x, y, [(32, 4), (60, 32), (32, 60), (4, 32)])) - 2.5),
    lambda: sprite_shape("cl_tick", 8, 32, lambda x, y: box(x, y, (4, 16), (2, 15), 1)),
    dial,
]:
    fn()

made = [icon(n, f) for n, f in ICONS.items()]
for n, pts in WEAPONS.items():
    made.append(icon(n, lambda x, y, p=pts: round_(poly(x, y, p), 1.5), 256, 96))
print(f"[ui_classic] {len(made)} icons and sprites written to {ROOT}", flush=True)

if SHEET:
    cols = 8; pad = 14; cell = 140
    rows = math.ceil(len(made) / cols)
    sheet = np.zeros((rows * (cell + pad) + pad, cols * (cell * 2 + pad) // 2 + pad + cell, 4), np.float32)
    sheet[..., :3] = (0.05, 0.06, 0.07); sheet[..., 3] = 1
    for k, (n, rgba) in enumerate(made):
        r, c = divmod(k, cols)
        h, w = rgba.shape[:2]
        sc = min(cell / w, cell / h)
        ys = (np.arange(int(h * sc)) / sc).astype(int); xs = (np.arange(int(w * sc)) / sc).astype(int)
        small = rgba[ys][:, xs]
        y0, x0 = pad + r * (cell + pad), pad + c * (cell + pad)
        a = small[..., 3:4]
        sheet[y0:y0 + small.shape[0], x0:x0 + small.shape[1], :3] = sheet[y0:y0 + small.shape[0], x0:x0 + small.shape[1], :3] * (1 - a) + 0.95 * a
    img = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0], alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(sheet[::-1]).ravel())
    img.filepath_raw = SHEET; img.file_format = "PNG"; img.save()
    print("[ui_classic] sheet", SHEET, " ".join(n for n, _ in made), flush=True)
