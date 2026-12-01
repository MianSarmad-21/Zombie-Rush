# The tactical night-vision UI kit for Zombie Rush: 9-slice panels, corner brackets, lines, bars, scanlines and a
# set of line icons, all drawn white on transparent (Unity tints them phosphor green, amber or red), anti-aliased from
# signed distance fields so every edge is clean at any size.
# Writes Assets/UI/Tactical/Sprites/*.png and Assets/UI/Tactical/Icons/*.png, plus a contact sheet if asked.
# Run: blender -b --factory-startup -P Blender/ui_tactical.py -- [--sheet PATH]
import bpy, sys, os, math
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SHEET = argv[argv.index("--sheet") + 1] if "--sheet" in argv else None
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "Assets", "UI", "Tactical"))
SPR, ICO = os.path.join(ROOT, "Sprites"), os.path.join(ROOT, "Icons")
os.makedirs(SPR, exist_ok=True); os.makedirs(ICO, exist_ok=True)


def save(name, rgba, folder):
    """rgba: float array (h, w, 4), row 0 at the top."""
    h, w = rgba.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.colorspace_settings.name = "sRGB"
    img.pixels.foreach_set(np.ascontiguousarray(rgba[::-1]).ravel().astype(np.float32))
    img.filepath_raw = os.path.join(folder, name + ".png"); img.file_format = "PNG"; img.save()
    bpy.data.images.remove(img)
    return rgba


def white(alpha):
    out = np.ones(alpha.shape + (4,), np.float32); out[..., 3] = np.clip(alpha, 0, 1); return out


def grid(w, h):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x + 0.5, y + 0.5


def cover(d):                      # signed distance (px, inside < 0) -> anti-aliased coverage
    return np.clip(0.5 - d, 0.0, 1.0)


# ------------------------------------------------------------------ signed distance primitives (pixel units)
def d_seg(x, y, a, b, w):
    ax, ay = a; bx, by = b
    px, py = x - ax, y - ay; vx, vy = bx - ax, by - ay
    t = np.clip((px * vx + py * vy) / max(vx * vx + vy * vy, 1e-6), 0, 1)
    return np.hypot(px - vx * t, py - vy * t) - w / 2


def d_poly(x, y, pts, w=None):
    """Filled polygon (w None) or its outline of width w."""
    n = len(pts)
    d = np.full(x.shape, 1e9, np.float32); inside = np.zeros(x.shape, bool)
    for i in range(n):
        (ax, ay), (bx, by) = pts[i], pts[(i + 1) % n]
        d = np.minimum(d, d_seg(x, y, (ax, ay), (bx, by), 0))
        cond = ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-9) + ax)
        inside ^= cond
    if w is not None: return d - w / 2
    return np.where(inside, -d, d)


def d_circle(x, y, c, r):
    return np.hypot(x - c[0], y - c[1]) - r


def d_ring(x, y, c, r, w):
    return np.abs(np.hypot(x - c[0], y - c[1]) - r) - w / 2


def d_arc(x, y, c, r, w, a0, a1):
    """Ring from angle a0 to a1 (degrees, 0 = right, counter-clockwise on screen with y down => use -y)."""
    ang = np.degrees(np.arctan2(-(y - c[1]), x - c[0])) % 360
    a0 %= 360; a1 %= 360
    on = (ang >= a0) & (ang <= a1) if a0 <= a1 else (ang >= a0) | (ang <= a1)
    ring = d_ring(x, y, c, r, w)
    p0 = (c[0] + r * math.cos(math.radians(a0)), c[1] - r * math.sin(math.radians(a0)))
    p1 = (c[0] + r * math.cos(math.radians(a1)), c[1] - r * math.sin(math.radians(a1)))
    caps = np.minimum(d_circle(x, y, p0, w / 2), d_circle(x, y, p1, w / 2))
    return np.where(on, ring, caps)


def d_box(x, y, c, half, r=0.0):
    qx = np.abs(x - c[0]) - (half[0] - r); qy = np.abs(y - c[1]) - (half[1] - r)
    return np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r


def d_box_line(x, y, c, half, w, r=0.0):
    return np.abs(d_box(x, y, c, half, r)) - w / 2


U = np.minimum                         # union
def SUB(a, b): return np.maximum(a, -b)  # a minus b


# ------------------------------------------------------------------ sprites (9-slice and tiles)
def sprite_fill():
    """Dark see-through panel body: near black, a touch of green, faint scanlines; tinted by Image.color alpha."""
    W = H = 64
    x, y = grid(W, H)
    a = np.full((H, W), 0.72, np.float32) - 0.06 * (y / H)
    a -= 0.05 * ((y.astype(int) % 3) == 0)
    out = np.zeros((H, W, 4), np.float32); out[..., 0] = 0.02; out[..., 1] = 0.045; out[..., 2] = 0.035; out[..., 3] = a
    return save("tac_fill", out, SPR)


def sprite_frame():
    """Thin outline with bright corner brackets (9-slice border 24)."""
    W = H = 96; x, y = grid(W, H)
    edge = d_box_line(x, y, (48, 48), (45, 45), 1.6)
    br = np.full(x.shape, 1e9, np.float32)
    L, t, i = 20, 3.4, 3
    for cx, cy, sx, sy in ((i, i, 1, 1), (W - i, i, -1, 1), (i, H - i, 1, -1), (W - i, H - i, -1, -1)):
        br = U(br, d_seg(x, y, (cx, cy), (cx + sx * L, cy), t))
        br = U(br, d_seg(x, y, (cx, cy), (cx, cy + sy * L), t))
    a = np.maximum(cover(edge) * 0.42, cover(br))
    return save("tac_frame", white(a), SPR)


def sprite_brackets():
    """Corner brackets only (9-slice border 24): target boxes, selection, the reticle frame."""
    W = H = 96; x, y = grid(W, H)
    br = np.full(x.shape, 1e9, np.float32)
    L, t, i = 22, 3.4, 3
    for cx, cy, sx, sy in ((i, i, 1, 1), (W - i, i, -1, 1), (i, H - i, 1, -1), (W - i, H - i, -1, -1)):
        br = U(br, d_seg(x, y, (cx, cy), (cx + sx * L, cy), t))
        br = U(br, d_seg(x, y, (cx, cy), (cx, cy + sy * L), t))
    return save("tac_brackets", white(cover(br)), SPR)


def sprite_tag():
    """Solid tag with the top-left and bottom-right corners cut (9-slice border 20); buttons and labels."""
    W = H = 64; x, y = grid(W, H); c = 14
    poly = [(c, 1), (W - 1, 1), (W - 1, H - 1 - c), (W - 1 - c, H - 1), (1, H - 1), (1, 1 + c)]
    return save("tac_tag", white(cover(d_poly(x, y, poly))), SPR)


def sprite_tag_line():
    """The tag's outline only (same 9-slice as tac_tag)."""
    W = H = 64; x, y = grid(W, H); c = 14
    poly = [(c, 2), (W - 2, 2), (W - 2, H - 2 - c), (W - 2 - c, H - 2), (2, H - 2), (2, 2 + c)]
    return save("tac_tag_line", white(cover(d_poly(x, y, poly, 2.2))), SPR)


def sprite_line():
    """A divider: bright in the middle, fading to both ends, with a small tick at each end."""
    W, H = 512, 12; x, y = grid(W, H)
    core = cover(d_seg(x, y, (4, 6), (W - 4, 6), 1.8))
    fade = np.clip(1.0 - np.abs(x - W / 2) / (W / 2), 0, 1) ** 0.6
    ticks = cover(U(d_seg(x, y, (4, 2), (4, 10), 2.4), d_seg(x, y, (W - 4, 2), (W - 4, 10), 2.4)))
    return save("tac_line", white(np.maximum(core * (0.25 + 0.75 * fade), ticks)), SPR)


def sprite_bar():
    """Progress bar track: outline with a tick every 8 % (9-slice border 6 left/right)."""
    W, H = 256, 24; x, y = grid(W, H)
    box = d_box_line(x, y, (W / 2, H / 2), (W / 2 - 1.5, H / 2 - 1.5), 1.6)
    ticks = np.full(x.shape, 1e9, np.float32)
    for k in range(1, 12):
        tx = W * k / 12
        ticks = U(ticks, d_seg(x, y, (tx, H - 2), (tx, H - 7), 1.4))
    return save("tac_bar", white(np.maximum(cover(box) * 0.7, cover(ticks) * 0.5)), SPR)


def sprite_bar_fill():
    """Bar fill: solid, slightly brighter along the top edge (Image.type Filled, horizontal)."""
    W, H = 256, 24; x, y = grid(W, H)
    a = np.where((y > 4) & (y < H - 4), 1.0, 0.0).astype(np.float32)
    out = white(a); out[..., :3] *= (0.85 + 0.15 * (1 - (y[..., None] - 4) / (H - 8)))
    return save("tac_bar_fill", out, SPR)


def sprite_scan():
    """Scanline tile for a whole-screen overlay (Image.type Tiled): one faint dark row in four."""
    out = np.zeros((4, 4, 4), np.float32); out[0, :, 3] = 0.16
    return save("tac_scan", out, SPR)


def sprite_glow():
    W = H = 128; x, y = grid(W, H)
    r = np.hypot(x - 64, y - 64) / 64
    return save("tac_glow", white(np.clip(1 - r, 0, 1) ** 2.2), SPR)


def sprite_chevron():
    W = H = 64; x, y = grid(W, H)
    d = U(d_seg(x, y, (20, 12), (44, 32), 7), d_seg(x, y, (44, 32), (20, 52), 7))
    return save("tac_chevron", white(cover(d)), SPR)


def sprite_hatch():
    """Diagonal warning hatching tile (Tiled), for amber alerts."""
    W = H = 32; x, y = grid(W, H)
    a = (((x + y) % 16) < 7).astype(np.float32)
    return save("tac_hatch", white(a), SPR)


def sprite_vignette():
    """Screen edge darkening for menus (stretched over the screen)."""
    W, H = 256, 144; x, y = grid(W, H)
    r = np.hypot((x - W / 2) / (W / 2), (y - H / 2) / (H / 2))
    out = np.zeros((H, W, 4), np.float32); out[..., 3] = np.clip((r - 0.45) / 0.75, 0, 1) ** 1.6 * 0.9
    return save("tac_vignette", out, SPR)


def sprite_reticle_ring():
    """Thin ring with four gaps, for the round touch buttons and the scope."""
    W = H = 128; x, y = grid(W, H)
    ring = d_ring(x, y, (64, 64), 58, 2.6)
    ang = (np.degrees(np.arctan2(y - 64, x - 64)) + 360) % 90
    gap = (ang > 40) & (ang < 50)
    a = np.where(gap, 0.0, cover(ring))
    return save("tac_ring", white(a), SPR)


def sprite_disc():
    """Solid disc (touch button body, dots)."""
    W = H = 128; x, y = grid(W, H)
    return save("tac_disc", white(cover(d_circle(x, y, (64, 64), 60))), SPR)


# ------------------------------------------------------------------ icons: 128 px, 9 px strokes, centred in a 104 px box
S = 128; T = 9.0


def icon(name, fn):
    x, y = grid(S, S)
    d = fn(x, y)
    return name, save("ic_" + name, white(cover(d)), ICO)


def person(x, y, cx, cy, s=1.0, w=T):
    head = d_ring(x, y, (cx, cy - 22 * s), 13 * s, w)
    body = d_arc(x, y, (cx, cy + 28 * s), 26 * s, w, 20, 160)
    return U(head, body)


ICONS = {
    "scrap": lambda x, y: U(d_poly(x, y, [(64 + 46 * math.cos(math.radians(a)), 64 + 46 * math.sin(math.radians(a))) for a in range(0, 360, 60)], T),
                            d_ring(x, y, (64, 64), 16, T)),
    "skull": lambda x, y: SUB(SUB(SUB(U(d_circle(x, y, (64, 56), 38), d_box(x, y, (64, 92), (22, 16), 5)),
                                      U(d_circle(x, y, (49, 58), 10), d_circle(x, y, (79, 58), 10))),
                                  d_poly(x, y, [(64, 70), (58, 82), (70, 82)])),
                              U(d_seg(x, y, (56, 98), (56, 110), 4), d_seg(x, y, (72, 98), (72, 110), 4))),
    "turret": lambda x, y: U(U(d_poly(x, y, [(30, 112), (98, 112), (86, 92), (42, 92)], T), d_box_line(x, y, (60, 70), (24, 18), T, 4)),
                             U(d_seg(x, y, (84, 64), (118, 50), T + 2), d_seg(x, y, (64, 88), (64, 92), T))),
    "eye": lambda x, y: U(U(d_arc(x, y, (64, 112), 74, T, 52, 128), d_arc(x, y, (64, 16), 74, T, 232, 308)), d_circle(x, y, (64, 64), 13)),
    "expand": lambda x, y: U(U(U(d_seg(x, y, (14, 14), (42, 42), T), d_seg(x, y, (114, 14), (86, 42), T)),
                               U(d_seg(x, y, (14, 114), (42, 86), T), d_seg(x, y, (114, 114), (86, 86), T))),
                             U(U(U(d_seg(x, y, (14, 14), (38, 14), T), d_seg(x, y, (14, 14), (14, 38), T)),
                                 U(d_seg(x, y, (114, 14), (90, 14), T), d_seg(x, y, (114, 14), (114, 38), T))),
                               U(U(d_seg(x, y, (14, 114), (38, 114), T), d_seg(x, y, (14, 114), (14, 90), T)),
                                 U(d_seg(x, y, (114, 114), (90, 114), T), d_seg(x, y, (114, 114), (114, 90), T))))),
    "grenade": lambda x, y: U(U(d_box_line(x, y, (60, 78), (28, 34), T, 24), d_box(x, y, (60, 38), (14, 6), 2)),
                              U(d_seg(x, y, (68, 36), (96, 54), T - 2), d_ring(x, y, (92, 30), 10, T - 3))),
    "crate": lambda x, y: U(d_box_line(x, y, (64, 64), (46, 40), T, 3), U(d_seg(x, y, (24, 30), (104, 98), T - 2), d_seg(x, y, (24, 54), (104, 54), T - 3))),
    "gear": lambda x, y: SUB(U(d_circle(x, y, (64, 64), 36),
                               np.minimum.reduce([d_box(x * 0 + (x - 64) * math.cos(a) + (y - 64) * math.sin(a) + 64,
                                                        -(x - 64) * math.sin(a) + (y - 64) * math.cos(a) + 64, (64, 20), (9, 14), 2)
                                                  for a in [math.radians(k * 45) for k in range(8)]])),
                             d_circle(x, y, (64, 64), 16)),
    "play": lambda x, y: d_poly(x, y, [(38, 22), (38, 106), (106, 64)]),
    "restart": lambda x, y: U(d_arc(x, y, (64, 66), 40, T, 120, 60), d_poly(x, y, [(84, 14), (110, 36), (80, 46)])),
    "exit": lambda x, y: U(U(d_seg(x, y, (60, 18), (22, 18), T), U(d_seg(x, y, (22, 18), (22, 110), T), d_seg(x, y, (22, 110), (60, 110), T))),
                           U(d_seg(x, y, (48, 64), (110, 64), T), d_poly(x, y, [(92, 44), (116, 64), (92, 84)]))),
    "home": lambda x, y: U(d_poly(x, y, [(18, 62), (64, 20), (110, 62)], None) * 0 + d_seg(x, y, (16, 64), (64, 20), T) * 1,
                           U(d_seg(x, y, (64, 20), (112, 64), T), d_poly(x, y, [(32, 60), (32, 110), (96, 110), (96, 60)], T))),
    "star": lambda x, y: d_poly(x, y, [(64 + (48 if k % 2 == 0 else 20) * math.sin(math.radians(k * 36)),
                                        68 - (48 if k % 2 == 0 else 20) * math.cos(math.radians(k * 36))) for k in range(10)]),
    "star_empty": lambda x, y: d_poly(x, y, [(64 + (46 if k % 2 == 0 else 19) * math.sin(math.radians(k * 36)),
                                              68 - (46 if k % 2 == 0 else 19) * math.cos(math.radians(k * 36))) for k in range(10)], 6),
    "ammo": lambda x, y: U(d_box_line(x, y, (64, 82), (16, 30), T, 2), d_arc(x, y, (64, 52), 16, T, 0, 180)),
    "armor": lambda x, y: d_poly(x, y, [(64, 14), (106, 30), (100, 76), (64, 114), (28, 76), (22, 30)], T),
    "solo": lambda x, y: person(x, y, 64, 66, 1.3),
    "squad": lambda x, y: U(person(x, y, 40, 72, 0.95, T - 1), person(x, y, 88, 72, 0.95, T - 1)),
    "link": lambda x, y: U(d_box_line(x, y, (46, 64), (30, 16), T, 16), d_box_line(x, y, (82, 64), (30, 16), T, 16)),
    "sound": lambda x, y: U(d_poly(x, y, [(18, 48), (40, 48), (66, 24), (66, 104), (40, 80), (18, 80)]),
                            U(d_arc(x, y, (66, 64), 22, T - 2, -50, 50), d_arc(x, y, (66, 64), 42, T - 2, -50, 50))),
    "fire": lambda x, y: U(d_circle(x, y, (64, 64), 16), np.minimum.reduce([d_seg(x, y, (64 + 30 * math.cos(a), 64 + 30 * math.sin(a)),
                                                                                  (64 + 52 * math.cos(a), 64 + 52 * math.sin(a)), T)
                                                                            for a in [math.radians(k * 45) for k in range(8)]])),
    "aim": lambda x, y: U(d_ring(x, y, (64, 64), 36, T - 2), U(U(d_seg(x, y, (64, 10), (64, 40), T - 2), d_seg(x, y, (64, 88), (64, 118), T - 2)),
                                                               U(d_seg(x, y, (10, 64), (40, 64), T - 2), d_seg(x, y, (88, 64), (118, 64), T - 2)))),
    "jump": lambda x, y: U(U(d_seg(x, y, (64, 92), (64, 30), T), d_poly(x, y, [(38, 46), (64, 16), (90, 46)])), d_seg(x, y, (24, 112), (104, 112), T)),
    "crouch": lambda x, y: U(U(d_seg(x, y, (64, 16), (64, 74), T), d_poly(x, y, [(38, 64), (64, 94), (90, 64)])), d_seg(x, y, (24, 112), (104, 112), T)),
    "reload": lambda x, y: U(U(d_arc(x, y, (64, 64), 40, T, 30, 160), d_poly(x, y, [(14, 56), (30, 30), (44, 58)])),
                             U(d_arc(x, y, (64, 64), 40, T, 210, 340), d_poly(x, y, [(114, 72), (98, 98), (84, 70)]))),
    "swap": lambda x, y: U(U(d_seg(x, y, (20, 44), (100, 44), T), d_poly(x, y, [(88, 26), (112, 44), (88, 62)])),
                           U(d_seg(x, y, (108, 86), (28, 86), T), d_poly(x, y, [(40, 68), (16, 86), (40, 104)]))),
    "hand": lambda x, y: U(d_box_line(x, y, (64, 64), (44, 44), T - 2, 10), d_poly(x, y, [(48, 40), (48, 88), (88, 64)])),
    "pause": lambda x, y: U(d_box(x, y, (46, 64), (11, 40), 2), d_box(x, y, (82, 64), (11, 40), 2)),
    "close": lambda x, y: U(d_seg(x, y, (26, 26), (102, 102), T + 2), d_seg(x, y, (102, 26), (26, 102), T + 2)),
    "lock": lambda x, y: U(d_box(x, y, (64, 82), (36, 28), 5), d_arc(x, y, (64, 52), 22, T, 0, 180)),
    # rank chevrons, stacked: the wave count
    "wave": lambda x, y: np.minimum.reduce([U(d_seg(x, y, (20, 54 + k * 26), (64, 28 + k * 26), T + 1), d_seg(x, y, (64, 28 + k * 26), (108, 54 + k * 26), T + 1))
                                            for k in range(3)]),
    "zone": lambda x, y: U(d_arc(x, y, (64, 104), 82, T, 30, 150), U(d_arc(x, y, (64, 104), 48, T - 2, 40, 140), d_circle(x, y, (64, 104), 10))),
    "target": lambda x, y: U(U(d_ring(x, y, (64, 64), 44, T - 2), d_ring(x, y, (64, 64), 18, T - 2)),
                             U(d_seg(x, y, (64, 4), (64, 26), T - 2), d_seg(x, y, (64, 102), (64, 124), T - 2))),
}

for fn in (sprite_fill, sprite_frame, sprite_brackets, sprite_tag, sprite_tag_line, sprite_line, sprite_bar, sprite_bar_fill,
           sprite_scan, sprite_glow, sprite_chevron, sprite_hatch, sprite_vignette, sprite_reticle_ring, sprite_disc):
    fn()
made = [icon(n, f) for n, f in ICONS.items()]
print(f"[ui_tactical] {len(made)} icons and 15 sprites written to {ROOT}", flush=True)

if SHEET:
    cols = 8; rows = math.ceil(len(made) / cols); pad = 16
    sheet = np.zeros((rows * (S + pad) + pad, cols * (S + pad) + pad, 4), np.float32)
    sheet[..., 0] = 0.02; sheet[..., 1] = 0.05; sheet[..., 2] = 0.04; sheet[..., 3] = 1
    green = np.array([0.45, 1.0, 0.55], np.float32)
    for k, (n, rgba) in enumerate(made):
        r, c = divmod(k, cols)
        y0, x0 = pad + r * (S + pad), pad + c * (S + pad)
        a = rgba[..., 3:4]
        sheet[y0:y0 + S, x0:x0 + S, :3] = sheet[y0:y0 + S, x0:x0 + S, :3] * (1 - a) + green * a
    img = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0], alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(sheet[::-1]).ravel())
    img.filepath_raw = SHEET; img.file_format = "PNG"; img.save()
    print("[ui_tactical] sheet", SHEET, "order:", " ".join(n for n, _ in made), flush=True)
