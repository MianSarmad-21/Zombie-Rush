"""Zombie Rush road kit: the streets of the downtown grid, built from code in Blender.

Run:  blender -b -P Blender/build_road_kit.py            (add  -- preview  to also render Docs/Look/RoadKit_Preview.png)
Sizes come from Blender/road_kit_spec.json, written by Unity (Zombie Rush > Level > City Grid > Write Road Kit Spec)
from Assets/Data/CityGridConfig.asset, so the pieces always fit the grid Unity lays out. Makes:
  - ZR_Road_Straight_A/B/C: one street between two crossings (asphalt, curbs, sidewalks, worn paint, manholes,
    storm drains); three variants so the repeats don't show,
  - ZR_Road_Cross: the crossing (asphalt, rounded sidewalk corners, zebra crossings on every arm, a manhole),
  - tileable textures: cracked, patched, oil-stained asphalt with wet patches (albedo, normal, smoothness),
    sidewalk slabs with cracks, stains and moss in the joints, and the worn road paint atlas,
  - saves Blender/RoadKit.blend.
Every piece is centred on the origin, lies on the ground (Blender +Z up), runs along +Y (forward in Unity),
uses metres. Materials: ZR_Road_Asphalt, ZR_Road_Sidewalk, ZR_Road_Paint (Unity makes them from the textures).
"""
import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-11-24_RoadKit")
TEX = os.path.join(OUT, "Textures")
BLEND = os.path.join(HERE, "RoadKit.blend")
SPEC_PATH = os.path.join(HERE, "road_kit_spec.json")
PREVIEW = os.path.join(PROJECT, "Docs", "Look", "RoadKit_Preview.png")

SPEC = {
    "blockPitch": 104.0,       # metres from one crossing to the next
    "roadWidth": 12.0,         # asphalt, curb to curb
    "sidewalkWidth": 4.0,
    "curbHeight": 0.15,
    "asphaltLift": 0.03,       # asphalt sits this high over the terrain (no flicker)
    "paintLift": 0.015,        # paint over the asphalt (far streets must not flicker)
    "cornerRadius": 2.5,       # rounded curb at the crossing corners
    "asphaltTile": 8.0,        # metres per asphalt texture repeat
    "sidewalkTile": 4.0,
    "paintRepeat": 6.0,        # metres of worn line per paint texture repeat
    "dash": 3.0, "dashGap": 6.0, "lineWidth": 0.15, "edgeLineInset": 0.6,
    "zebraBar": 0.5, "zebraGap": 0.55, "zebraLength": 3.0,
    "drainSpacing": 28.0,
    "textureSize": 1024,
}
if os.path.exists(SPEC_PATH):
    SPEC.update(json.load(open(SPEC_PATH)))

ROAD = SPEC["roadWidth"]
WALK = SPEC["sidewalkWidth"]
CORR = ROAD + 2 * WALK                     # the whole street, building line to building line
LENGTH = SPEC["blockPitch"] - CORR         # one straight piece, crossing edge to crossing edge
ZA = SPEC["asphaltLift"]                   # asphalt top
ZS = ZA + SPEC["curbHeight"]               # sidewalk top
ZP = ZA + SPEC["paintLift"]                # paint over the asphalt
HW = ROAD / 2                              # half the asphalt
HC = CORR / 2                              # half the street

MAT_NAMES = ["ZR_Road_Asphalt", "ZR_Road_Sidewalk", "ZR_Road_Paint", "ZR_Lot_Gravel", "ZR_Lot_Concrete", "ZR_Lot_Dirt"]
ASPHALT, SIDEWALK, PAINT, GRAVEL, CONCRETE, DIRT = 0, 1, 2, 3, 4, 5
TEX_OF = {"ZR_Road_Asphalt": "ZR_Asphalt_Albedo.png", "ZR_Road_Sidewalk": "ZR_Sidewalk_Albedo.png", "ZR_Road_Paint": "ZR_RoadPaint.png",
          "ZR_Lot_Gravel": "ZR_Gravel_Albedo.png", "ZR_Lot_Concrete": "ZR_Concrete_Albedo.png", "ZR_Lot_Dirt": "ZR_Dirt_Albedo.png"}
LOT = LENGTH                               # a block's ground, sidewalk to sidewalk
ZL = SPEC.get("lotLift", 0.02)             # block ground over the terrain
# paint atlas: four horizontal strips, each line drawn in the middle half of its strip
STRIP_YELLOW, STRIP_WHITE, STRIP_METAL = 0, 1, 3


def strip_v(k):
    return k / 4 + 1 / 16, k / 4 + 3 / 16


# ---------------------------------------------------------------- scene


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    path = os.path.join(TEX, TEX_OF[name])
    if os.path.exists(path):   # for the preview render and the .blend; Unity builds its own materials
        img = bpy.data.images.load(path, check_existing=True)
        node = m.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = img
        m.node_tree.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        if name == "ZR_Road_Paint":
            m.node_tree.links.new(node.outputs["Alpha"], bsdf.inputs["Alpha"])
            try:
                m.surface_render_method = "DITHERED"
            except AttributeError:
                pass
    bsdf.inputs["Roughness"].default_value = 0.8
    return m


class Builder:
    """Quads with their own UVs and material slot, made into one mesh object."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def quad(self, pts, uvs, mat):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = mat
        for loop, uv in zip(f.loops, uvs):
            loop[self.uv].uv = uv
        return f

    def poly(self, pts, uv_of, mat):
        vs = [self.bm.verts.new(p) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = mat
        for loop in f.loops:
            loop[self.uv].uv = uv_of(loop.vert.co)
        return f

    def flat(self, x0, y0, x1, y1, z, mat, tile):
        """A flat rectangle facing up, UVs in world metres / tile."""
        pts = [(x0, y0, z), (x1, y0, z), (x1, y1, z), (x0, y1, z)]
        self.quad(pts, [(p[0] / tile, p[1] / tile) for p in pts], mat)

    def wall_x(self, x, y0, y1, z0, z1, facing, mat, tile):
        """A vertical face at x, spanning y0..y1, facing +X (facing=1) or -X."""
        pts = [(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)]
        if facing < 0:
            pts = pts[::-1]
        self.quad(pts, [(p[1] / tile, p[2] / tile) for p in pts], mat)

    def wall_y(self, y, x0, x1, z0, z1, facing, mat, tile):
        pts = [(x1, y, z0), (x0, y, z0), (x0, y, z1), (x1, y, z1)]
        if facing < 0:
            pts = pts[::-1]
        self.quad(pts, [(p[0] / tile, p[2] / tile) for p in pts], mat)

    def paint(self, cx, cy, length, width, strip, along_y=True, u0=0.0, z=None):
        """A worn paint line centred at (cx, cy), `length` along Y (or X), from atlas strip `strip`."""
        ZP = SPEC["asphaltLift"] + SPEC["paintLift"] if z is None else z
        v0, v1 = strip_v(strip)
        u1 = u0 + length / SPEC["paintRepeat"]
        if along_y:
            pts = [(cx - width / 2, cy - length / 2, ZP), (cx + width / 2, cy - length / 2, ZP),
                   (cx + width / 2, cy + length / 2, ZP), (cx - width / 2, cy + length / 2, ZP)]
            uvs = [(u0, v0), (u0, v1), (u1, v1), (u1, v0)]
        else:
            pts = [(cx - length / 2, cy - width / 2, ZP), (cx + length / 2, cy - width / 2, ZP),
                   (cx + length / 2, cy + width / 2, ZP), (cx - length / 2, cy + width / 2, ZP)]
            uvs = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
        self.quad(pts, uvs, PAINT)

    def metal(self, cx, cy, sx, sy, cell):
        """Manhole (cell 0) or storm drain (cell 1) from the atlas metal strip, lying on the asphalt."""
        u0, u1 = cell * 0.25 + 0.01, cell * 0.25 + 0.24
        v0, v1 = 0.75 + 0.01, 0.99
        pts = [(cx - sx / 2, cy - sy / 2, ZP + 0.002), (cx + sx / 2, cy - sy / 2, ZP + 0.002),
               (cx + sx / 2, cy + sy / 2, ZP + 0.002), (cx - sx / 2, cy + sy / 2, ZP + 0.002)]
        self.quad(pts, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], PAINT)

    def finish(self, name):
        me = bpy.data.meshes.new(name)
        self.bm.to_mesh(me)
        self.bm.free()
        o = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(o)
        # only the materials this piece uses, in slot order
        used = sorted({p.material_index for p in me.polygons})
        remap = {old: new for new, old in enumerate(used)}
        for p in me.polygons:
            p.material_index = remap[p.material_index]
            p.use_smooth = False
        for old in used:
            me.materials.append(material(MAT_NAMES[old]))
        return o


# ---------------------------------------------------------------- pieces


def sidewalk_strip(b, x_in, x_out, y0, y1, side):
    """A raised sidewalk from the curb (x_in) to the building line (x_out) with the curb face and the outer drop."""
    tile = SPEC["sidewalkTile"]
    lo, hi = min(x_in, x_out), max(x_in, x_out)
    b.flat(lo, y0, hi, y1, ZS, SIDEWALK, tile)
    b.wall_x(x_in, y0, y1, ZA - 0.02, ZS, -side, SIDEWALK, 1.0)       # curb face, toward the road
    b.wall_x(x_out, y0, y1, -0.1, ZS, side, SIDEWALK, 1.0)           # drop to the block ground


def straight(name, seed):
    rnd = random.Random(seed)
    b = Builder()
    y0, y1 = -LENGTH / 2, LENGTH / 2
    b.flat(-HW, y0, HW, y1, ZA, ASPHALT, SPEC["asphaltTile"])
    sidewalk_strip(b, HW, HC, y0, y1, 1)
    sidewalk_strip(b, -HW, -HC, y0, y1, -1)
    # centre line: dashes, stopped short of the crossings
    dash, gap, lw = SPEC["dash"], SPEC["dashGap"], SPEC["lineWidth"]
    y = y0 + 4.0
    while y + dash < y1 - 4.0:
        if rnd.random() > 0.08:   # now and then a dash is worn away completely
            b.paint(0.0, y + dash / 2, dash, lw, STRIP_YELLOW, u0=rnd.random())
        y += dash + gap
    # edge lines, in pieces so the wear doesn't repeat
    inset = SPEC["edgeLineInset"]
    for sx in (-1, 1):
        y = y0 + 1.0
        while y < y1 - 1.0:
            seg = min(12.0, y1 - 1.0 - y)
            b.paint(sx * (HW - inset), y + seg / 2, seg, lw, STRIP_WHITE, u0=rnd.random())
            y += seg
    # stop lines on the lane coming into each crossing
    b.paint(HW / 2, y1 - 1.2, HW - 0.4, 0.4, STRIP_WHITE, along_y=False, u0=rnd.random())
    b.paint(-HW / 2, y0 + 1.2, HW - 0.4, 0.4, STRIP_WHITE, along_y=False, u0=rnd.random())
    # manholes in the lanes, storm drains at the curbs
    for _ in range(rnd.randint(1, 2)):
        b.metal(rnd.choice((-1, 1)) * HW / 2 + rnd.uniform(-0.6, 0.6), rnd.uniform(y0 + 10, y1 - 10), 0.9, 0.9, 0)
    y = y0 + SPEC["drainSpacing"] / 2 + rnd.uniform(-3, 3)
    while y < y1 - 6:
        for sx in (-1, 1):
            b.metal(sx * (HW - 0.3), y + rnd.uniform(-2, 2), 0.45, 0.9, 1)
        y += SPEC["drainSpacing"]
    return b.finish(name)


def corner(b, sx, sy):
    """Rounded sidewalk corner in the quadrant (sx, sy) of the crossing: top, then the curb face round it."""
    r = SPEC["cornerRadius"]
    tile = SPEC["sidewalkTile"]
    cx, cy = sx * (HW + r), sy * (HW + r)                  # centre of the rounded curb
    n = 8
    # arc from the curb along Y (x = sx HW) round to the curb along X (y = sy HW), bulging toward the crossing
    arc = [(cx - sx * r * math.cos(math.pi / 2 * i / n), cy - sy * r * math.sin(math.pi / 2 * i / n)) for i in range(n + 1)]
    outline = [(sx * HC, sy * HC), (sx * HW, sy * HC)] + arc + [(sx * HC, sy * HW)]
    area = sum(outline[i][0] * outline[(i + 1) % len(outline)][1] - outline[(i + 1) % len(outline)][0] * outline[i][1]
               for i in range(len(outline)))
    if area < 0:   # counter-clockwise seen from above, so the top faces up
        outline = outline[::-1]
    b.poly([(p[0], p[1], ZS) for p in outline], lambda co: (co.x / tile, co.y / tile), SIDEWALK)
    curb = [(sx * HW, sy * HC)] + arc + [(sx * HC, sy * HW)]
    dist = 0.0
    for i in range(len(curb) - 1):
        (x0, y0), (x1, y1) = curb[i], curb[i + 1]
        seg = math.hypot(x1 - x0, y1 - y0)
        nx, ny = (y1 - y0), -(x1 - x0)                      # this quad's facing with the points in this order
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        if nx * (mx - cx) + ny * (my - cy) < 0:             # must face away from the sidewalk, toward the asphalt
            (x0, y0), (x1, y1) = (x1, y1), (x0, y0)
        pts = [(x0, y0, ZA - 0.02), (x1, y1, ZA - 0.02), (x1, y1, ZS), (x0, y0, ZS)]
        uvs = [(dist, ZA - 0.02), (dist + seg, ZA - 0.02), (dist + seg, ZS), (dist, ZS)]
        b.quad(pts, uvs, SIDEWALK)
        dist += seg


def cross(name, seed):
    rnd = random.Random(seed)
    b = Builder()
    b.flat(-HC, -HC, HC, HC, ZA, ASPHALT, SPEC["asphaltTile"])   # the parts under the corners don't show
    for sx in (-1, 1):
        for sy in (-1, 1):
            corner(b, sx, sy)
    # zebra crossings on every arm (bars run along the traffic)
    bar, gapz, ln = SPEC["zebraBar"], SPEC["zebraGap"], SPEC["zebraLength"]
    count = int((ROAD - 1.0 + gapz) // (bar + gapz))
    start = -(count * (bar + gapz) - gapz) / 2 + bar / 2
    mid = HW + (HC - HW) / 2
    for k in range(count):
        o = start + k * (bar + gapz)
        b.paint(o, mid, ln, bar, STRIP_WHITE, along_y=True, u0=rnd.random())
        b.paint(o, -mid, ln, bar, STRIP_WHITE, along_y=True, u0=rnd.random())
        b.paint(mid, o, ln, bar, STRIP_WHITE, along_y=False, u0=rnd.random())
        b.paint(-mid, o, ln, bar, STRIP_WHITE, along_y=False, u0=rnd.random())
    b.metal(rnd.uniform(-1.5, 1.5), rnd.uniform(-1.5, 1.5), 0.9, 0.9, 0)
    o = b.finish(name)
    return o


# ---------------------------------------------------------------- block ground


def lot(name, mat, tile, seed, parking=False, yard=False):
    """The ground of one block, sidewalk to sidewalk: gravel, dirt, a parking lot (old asphalt, faded stalls) or the
    base yard (concrete, a yellow painted border and walkway)."""
    rnd = random.Random(seed)
    b = Builder()
    h = LOT / 2
    b.flat(-h, -h, h, h, ZL, mat, tile)
    zp = ZL + SPEC["paintLift"]
    if parking:
        # two back-to-back rows of stalls across the middle, a few lines worn away
        sw, sd = SPEC.get("stallWidth", 2.6), SPEC.get("stallDepth", 5.2)
        n = int((LOT - 12.0) // sw)
        x0 = -n * sw / 2
        b.paint(0.0, 0.0, n * sw, 0.15, STRIP_WHITE, along_y=False, u0=rnd.random(), z=zp)
        for i in range(n + 1):
            for sy in (-1, 1):
                if rnd.random() < 0.15:
                    continue
                b.paint(x0 + i * sw, sy * sd / 2, sd, 0.12, STRIP_WHITE, along_y=True, u0=rnd.random(), z=zp)
    if yard:
        inset = SPEC.get("yardBorder", 3.0)
        e = h - inset
        for along in (True, False):
            for sg in (-1, 1):
                if along:
                    b.paint(sg * e, 0.0, 2 * e, 0.3, STRIP_YELLOW, along_y=True, u0=rnd.random(), z=zp)
                else:
                    b.paint(0.0, sg * e, 2 * e, 0.3, STRIP_YELLOW, along_y=False, u0=rnd.random(), z=zp)
        # a walkway from each side's middle toward the fortress: two dashed edges
        for ang in range(4):
            for off in (-1.2, 1.2):
                for k in range(6):
                    t = e - 2.0 - k * 3.2
                    x, y = (off, t) if ang % 2 == 0 else (t, off)
                    if ang >= 2:
                        x, y = -x, -y
                    b.paint(x, y, 1.6, 0.15, STRIP_YELLOW, along_y=ang % 2 == 0, u0=rnd.random(), z=zp)
    return b.finish(name)


# ---------------------------------------------------------------- textures


def tile_noise(size, cells, octaves, seed):
    """Tileable value noise in 0..1."""
    rng = np.random.default_rng(seed)
    out = np.zeros((size, size), np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        n = cells * (2 ** o)
        grid = rng.random((n, n)).astype(np.float32)
        t = np.arange(size, dtype=np.float32) * n / size
        i0 = np.floor(t).astype(int) % n
        i1 = (i0 + 1) % n
        f = t - np.floor(t)
        f = f * f * (3 - 2 * f)
        a = grid[i0][:, i0] * (1 - f)[None, :] + grid[i0][:, i1] * f[None, :]
        b = grid[i1][:, i0] * (1 - f)[None, :] + grid[i1][:, i1] * f[None, :]
        out += amp * (a * (1 - f)[:, None] + b * f[:, None])
        total += amp
        amp *= 0.5
    return out / total


def worley(size, cells, seed):
    """Tileable cell noise: distance to the nearest and second nearest point (F1, F2), in cell units."""
    rng = np.random.default_rng(seed)
    pts = rng.random((cells, cells, 2)).astype(np.float32)
    t = (np.arange(size, dtype=np.float32) + 0.5) * cells / size
    gx, gy = np.meshgrid(t, t)
    cx, cy = np.floor(gx).astype(int), np.floor(gy).astype(int)
    f1 = np.full((size, size), 9.0, np.float32)
    f2 = np.full((size, size), 9.0, np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            nx, ny = cx + dx, cy + dy
            p = pts[ny % cells, nx % cells]
            d = np.hypot(nx + p[..., 0] - gx, ny + p[..., 1] - gy)
            f2 = np.where(d < f1, f1, np.minimum(f2, d))
            f1 = np.minimum(f1, d)
    return f1, f2


def warp(img, amount, seed):
    """Bends a tileable image with low noise (amount in pixels): straight cell borders turn into wandering cracks."""
    S = img.shape[0]
    dx = (tile_noise(S, 6, 3, seed) - 0.5) * 2 * amount
    dy = (tile_noise(S, 6, 3, seed + 1) - 0.5) * 2 * amount
    yy, xx = np.mgrid[0:S, 0:S]
    return img[(yy + dy).astype(int) % S, (xx + dx).astype(int) % S]


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.dstack([-dx, -dy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def save_png(path, rgb, alpha=None):
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    px = np.ones((h, w, 4), np.float32)
    px[:, :, :3] = np.clip(rgb, 0, 1)
    if alpha is not None:
        px[:, :, 3] = np.clip(alpha, 0, 1)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def asphalt_textures(S):
    tone = tile_noise(S, 4, 5, 11)
    fine = tile_noise(S, 96, 2, 12)
    grit = np.clip((tile_noise(S, 192, 1, 13) - 0.62) * 6, 0, 1)            # light aggregate stones
    # cracks: cell borders, kept only where a mask says so (not a full mesh of cracks)
    f1, f2 = worley(S, 5, 14)
    crack = warp(1 - smooth(0.0, 0.03, f2 - f1), S * 0.03, 70)
    crack *= smooth(0.5, 0.65, tile_noise(S, 3, 3, 15))
    g1, g2 = worley(S, 14, 16)
    fine_crack = (1 - smooth(0.0, 0.05, g2 - g1)) * smooth(0.55, 0.7, tile_noise(S, 5, 3, 17))
    crack = np.maximum(crack, fine_crack * 0.7)
    # repair patches: a few darker rectangles with a sealed edge
    rng = np.random.default_rng(18)
    patch = np.zeros((S, S), np.float32)
    edge = np.zeros((S, S), np.float32)
    yy, xx = np.mgrid[0:S, 0:S]
    for _ in range(3):
        x0, y0 = rng.integers(0, S, 2)
        w, h = rng.integers(S // 10, S // 4, 2)
        dx = (xx - x0) % S
        dy = (yy - y0) % S
        inside = (dx < w) & (dy < h)
        patch = np.maximum(patch, inside.astype(np.float32))
        ring = inside & ((dx < 4) | (dy < 4) | (dx > w - 5) | (dy > h - 5))
        edge = np.maximum(edge, ring.astype(np.float32))
    oil = smooth(0.62, 0.8, tile_noise(S, 6, 4, 19))
    wet = smooth(0.6, 0.72, tile_noise(S, 3, 4, 20))                         # shallow puddles
    albedo = 0.25 + (tone - 0.5) * 0.08 + (fine - 0.5) * 0.06 + grit * 0.1
    albedo = albedo * (1 - patch * 0.1) - oil * 0.07 - wet * 0.05
    albedo = albedo * (1 - crack * 0.6) * (1 - edge * 0.25)
    rgb = np.dstack([albedo * 0.98, albedo * 0.99, albedo * 1.02])
    save_png(os.path.join(TEX, "ZR_Asphalt_Albedo.png"), rgb)
    height = (fine - 0.5) * 0.5 + grit * 0.4 - crack * 1.4 + patch * 0.15 - wet * 0.2
    save_png(os.path.join(TEX, "ZR_Asphalt_Normal.png"), normal_from_height(height, 3.0))
    smooth_map = np.clip(0.12 + oil * 0.12 + crack * 0.1 + edge * 0.1 + wet * 0.18, 0, 0.45)
    save_png(os.path.join(TEX, "ZR_Asphalt_MetalSmooth.png"), np.zeros((S, S, 3)), smooth_map)


def sidewalk_textures(S):
    slabs = int(SPEC["sidewalkTile"])                                       # one-metre slabs
    t = np.arange(S) * slabs / S
    gx, gy = np.meshgrid(t, t)
    fx, fy = gx - np.floor(gx), gy - np.floor(gy)
    jw = 0.012
    joint = 1 - smooth(0.0, jw, np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy)))
    rng = np.random.default_rng(21)
    slab_tone = rng.random((slabs, slabs)).astype(np.float32)
    tone = slab_tone[np.floor(gy).astype(int) % slabs, np.floor(gx).astype(int) % slabs]
    broken = (slab_tone[np.floor(gy).astype(int) % slabs, np.floor(gx).astype(int) % slabs] > 0.78).astype(np.float32)
    f1, f2 = worley(S, 10, 22)
    crack = warp(1 - smooth(0.0, 0.04, f2 - f1), S * 0.02, 71) * broken
    dirt = tile_noise(S, 4, 5, 23)
    stain = smooth(0.65, 0.85, tile_noise(S, 7, 4, 24))
    moss = joint * smooth(0.4, 0.7, tile_noise(S, 6, 3, 25))
    grain = tile_noise(S, 128, 2, 26)
    base = 0.42 + (tone - 0.5) * 0.06 + (dirt - 0.5) * 0.1 + (grain - 0.5) * 0.05 - stain * 0.08
    base = base * (1 - joint * 0.45) * (1 - crack * 0.5)
    r = base * (1 - moss * 0.45)
    g = base * (1 - moss * 0.2)
    b = base * (1 - moss * 0.5) * 1.01
    save_png(os.path.join(TEX, "ZR_Sidewalk_Albedo.png"), np.dstack([r, g, b]))
    height = -joint * 1.0 - crack * 0.8 + (grain - 0.5) * 0.3 + (tone - 0.5) * 0.2
    save_png(os.path.join(TEX, "ZR_Sidewalk_Normal.png"), normal_from_height(height, 2.5))
    save_png(os.path.join(TEX, "ZR_Sidewalk_MetalSmooth.png"), np.zeros((S, S, 3)), 0.08 + stain * 0.15)


def paint_atlas(S):
    rgb = np.zeros((S, S, 3), np.float32)
    alpha = np.zeros((S, S), np.float32)
    q = S // 4
    wear_big = tile_noise(S, 8, 4, 31)
    wear_fine = tile_noise(S, 64, 2, 32)
    wear = np.clip(smooth(0.3, 0.5, wear_big * 0.7 + wear_fine * 0.3), 0, 1)   # 1 = paint still there
    for k, col in ((STRIP_YELLOW, (0.80, 0.60, 0.16)), (STRIP_WHITE, (0.86, 0.86, 0.82))):
        v0, v1 = strip_v(k)
        y0, y1 = int(v0 * S), int(v1 * S)
        a = wear[y0:y1, :] * 0.95
        rgb[y0:y1, :] = np.array(col)[None, None, :] * (0.85 + 0.15 * wear_fine[y0:y1, :, None])
        alpha[y0:y1, :] = a
    # metal: manhole cover (cell 0) and storm drain grate (cell 1) in the top strip
    m0 = STRIP_METAL * q
    yy, xx = np.mgrid[0:q, 0:q]
    u, v = (xx + 0.5) / q * 2 - 1, (yy + 0.5) / q * 2 - 1
    r = np.hypot(u, v)
    disc = (r < 0.92).astype(np.float32)
    rings = 0.5 + 0.5 * np.cos(r * 40)
    grid = ((np.abs(np.sin(u * 22)) > 0.85) | (np.abs(np.sin(v * 22)) > 0.85)).astype(np.float32)
    rim = ((r > 0.82) & (r < 0.92)).astype(np.float32)
    rust = tile_noise(q, 6, 3, 33)
    tone = 0.14 + rings * 0.03 + grid * 0.05 + rim * 0.06
    rgb[m0:m0 + q, 0:q] = np.dstack([tone + rust * 0.07, tone + rust * 0.035, tone]) * disc[..., None]
    alpha[m0:m0 + q, 0:q] = disc
    bars = (np.abs(np.sin(v * 9 * math.pi)) > 0.45).astype(np.float32)
    frame = ((np.abs(u) > 0.86) | (np.abs(v) > 0.86)).astype(np.float32)
    grate = np.maximum(bars, frame)
    tone = 0.05 + grate * 0.11
    rgb[m0:m0 + q, q:2 * q] = np.dstack([tone + rust * 0.06, tone + rust * 0.03, tone])
    alpha[m0:m0 + q, q:2 * q] = 1.0
    save_png(os.path.join(TEX, "ZR_RoadPaint.png"), rgb, alpha)


def gravel_textures(S):
    """Loose grey-brown gravel with dirt patches and dead weeds, puddles in the low spots."""
    tone = tile_noise(S, 4, 5, 41)
    stones = tile_noise(S, 160, 1, 42)
    big = tile_noise(S, 60, 1, 43)
    pebble = smooth(0.55, 0.75, stones) * 0.6 + smooth(0.62, 0.8, big) * 0.6
    dirt = smooth(0.5, 0.75, tile_noise(S, 5, 4, 44))
    weeds = smooth(0.62, 0.8, tile_noise(S, 9, 4, 45)) * (0.6 + 0.4 * tile_noise(S, 90, 1, 46))
    wet = smooth(0.66, 0.78, tile_noise(S, 3, 4, 47))
    base = 0.30 + (tone - 0.5) * 0.08 + pebble * 0.12 - dirt * 0.06 - wet * 0.06
    r = base * (1.02 + dirt * 0.05) * (1 - weeds * 0.25)
    g = base * (0.99 + dirt * 0.02) * (1 - weeds * 0.05)
    b = base * (0.93 - dirt * 0.04) * (1 - weeds * 0.35)
    save_png(os.path.join(TEX, "ZR_Gravel_Albedo.png"), np.dstack([r, g, b]))
    save_png(os.path.join(TEX, "ZR_Gravel_Normal.png"), normal_from_height(pebble * 1.2 - wet * 0.4 + (tone - 0.5) * 0.3, 3.0))
    save_png(os.path.join(TEX, "ZR_Gravel_MetalSmooth.png"), np.zeros((S, S, 3)), 0.06 + wet * 0.2)


def concrete_textures(S):
    """Yard concrete: big slabs with saw-cut joints, cracks, oil stains and tyre marks."""
    slabs = max(1, int(round(SPEC.get("concreteTile", 8.0) / SPEC.get("slabSize", 4.0))))
    t = np.arange(S) * slabs / S
    gx, gy = np.meshgrid(t, t)
    fx, fy = gx - np.floor(gx), gy - np.floor(gy)
    joint = 1 - smooth(0.0, 0.0035, np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy)))
    rng = np.random.default_rng(51)
    slab_tone = rng.random((slabs, slabs)).astype(np.float32)
    tone = slab_tone[np.floor(gy).astype(int) % slabs, np.floor(gx).astype(int) % slabs]
    f1, f2 = worley(S, 6, 52)
    crack = warp(1 - smooth(0.0, 0.012, f2 - f1), S * 0.04, 72) * smooth(0.6, 0.72, tile_noise(S, 3, 3, 53))
    oil = smooth(0.66, 0.85, tile_noise(S, 5, 4, 54))
    # tyre marks: a few long soft dark bands running one way
    yy = np.arange(S)[:, None] / S
    tyre = np.zeros((S, S), np.float32)
    for k, c in enumerate((0.18, 0.24, 0.63, 0.69)):
        tyre = np.maximum(tyre, (1 - smooth(0.0, 0.012, np.abs(yy - c))) * smooth(0.35, 0.6, tile_noise(S, 4, 3, 55 + k)))
    dirt = tile_noise(S, 4, 5, 59)
    grain = tile_noise(S, 128, 2, 60)
    base = 0.34 + (tone - 0.5) * 0.05 + (dirt - 0.5) * 0.12 + (grain - 0.5) * 0.05
    base = base * (1 - joint * 0.28) * (1 - crack * 0.4) * (1 - oil * 0.35) * (1 - tyre * 0.25)
    save_png(os.path.join(TEX, "ZR_Concrete_Albedo.png"), np.dstack([base * 1.0, base * 0.99, base * 0.97]))
    save_png(os.path.join(TEX, "ZR_Concrete_Normal.png"), normal_from_height(-joint * 1.0 - crack * 0.9 + (grain - 0.5) * 0.25, 2.5))
    save_png(os.path.join(TEX, "ZR_Concrete_MetalSmooth.png"), np.zeros((S, S, 3)), 0.1 + oil * 0.15)


def dirt_textures(S):
    """Dark churned dirt with brick and glass bits: the ground of the collapsed lots."""
    tone = tile_noise(S, 4, 5, 61)
    clods = tile_noise(S, 40, 3, 62)
    bits = smooth(0.7, 0.8, tile_noise(S, 120, 1, 63))
    brick = smooth(0.72, 0.82, tile_noise(S, 70, 1, 64))
    wet = smooth(0.62, 0.76, tile_noise(S, 3, 4, 65))
    base = 0.2 + (tone - 0.5) * 0.06 + (clods - 0.5) * 0.08 - wet * 0.05
    r = base * 1.08 + bits * 0.08 + brick * 0.14
    g = base * 0.96 + bits * 0.08 + brick * 0.04
    b = base * 0.85 + bits * 0.08 + brick * 0.02
    save_png(os.path.join(TEX, "ZR_Dirt_Albedo.png"), np.dstack([r, g, b]))
    save_png(os.path.join(TEX, "ZR_Dirt_Normal.png"), normal_from_height(clods * 0.9 + bits * 0.5 + brick * 0.6 - wet * 0.3, 3.0))
    save_png(os.path.join(TEX, "ZR_Dirt_MetalSmooth.png"), np.zeros((S, S, 3)), 0.05 + wet * 0.2)


def textures():
    os.makedirs(TEX, exist_ok=True)
    S = int(SPEC["textureSize"])
    asphalt_textures(S)
    sidewalk_textures(S)
    paint_atlas(S)
    gravel_textures(S)
    concrete_textures(S)
    dirt_textures(S)


# ---------------------------------------------------------------- export and preview


def export(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    path = os.path.join(OUT, o.name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, path_mode="STRIP",
                             embed_textures=False, add_leaf_bones=False, bake_anim=False)
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def preview(pieces):
    """A crossing with a street on each side, under a cool moon and two warm street lights."""
    scene = bpy.context.scene
    for n, o in pieces.items():   # the kit pieces themselves sit at the origin: only the crossing stays in view
        o.hide_render = n != "ZR_Road_Cross"
    step = (LENGTH + CORR) / 2
    for i, (dx, dy, rot) in enumerate(((0, 1, 0), (0, -1, math.pi), (1, 0, -math.pi / 2), (-1, 0, math.pi / 2))):
        src = pieces[["ZR_Road_Straight_A", "ZR_Road_Straight_B", "ZR_Road_Straight_C", "ZR_Road_Straight_A"][i]]
        c = src.copy()
        c.data = src.data
        c.hide_render = False
        scene.collection.objects.link(c)
        c.location = (dx * step, dy * step, 0)
        c.rotation_euler = (0, 0, rot)
    bpy.ops.mesh.primitive_plane_add(size=400, location=(0, 0, -0.01))
    ground = bpy.context.active_object
    gm = bpy.data.materials.new("Ground")
    gm.use_nodes = True
    next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.03, 0.04, 0.03, 1)
    ground.data.materials.append(gm)
    sun = bpy.data.lights.new("Moon", "SUN")
    sun.energy = 0.6
    sun.color = (0.6, 0.7, 1.0)
    so = bpy.data.objects.new("Moon", sun)
    so.rotation_euler = (math.radians(55), 0, math.radians(30))
    scene.collection.objects.link(so)
    for k, pos in enumerate(((HW + 2.5, 14, 6), (-HW - 2.5, -16, 6))):
        l = bpy.data.lights.new(f"Lamp{k}", "POINT")
        l.energy = 4000
        l.color = (1.0, 0.72, 0.42)
        lo = bpy.data.objects.new(f"Lamp{k}", l)
        lo.location = pos
        scene.collection.objects.link(lo)
    cam = bpy.data.cameras.new("Cam")
    cam.lens = 24
    co = bpy.data.objects.new("Cam", cam)
    co.location = (-14, -34, 12)
    co.rotation_euler = (math.radians(68), 0, math.radians(-22))
    scene.collection.objects.link(co)
    scene.camera = co
    world = bpy.data.worlds.new("Night")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.01, 0.012, 0.02, 1)
    scene.world = world
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except TypeError:
            continue
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    scene.render.filepath = PREVIEW
    os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)
    bpy.ops.render.render(write_still=True)


def main():
    reset()
    os.makedirs(OUT, exist_ok=True)
    textures()
    pieces = {}
    for i, n in enumerate(("A", "B", "C")):
        o = straight(f"ZR_Road_Straight_{n}", 100 + i)
        pieces[o.name] = o
    o = cross("ZR_Road_Cross", 200)
    pieces[o.name] = o
    lot_tile, yard_tile = SPEC.get("lotTile", 6.0), SPEC.get("concreteTile", 8.0)
    for o in (lot("ZR_Lot_Gravel", GRAVEL, lot_tile, 300), lot("ZR_Lot_Dirt", DIRT, lot_tile, 301),
              lot("ZR_Lot_Parking", ASPHALT, SPEC["asphaltTile"], 302, parking=True),
              lot("ZR_Lot_Yard", CONCRETE, yard_tile, 303, yard=True)):
        pieces[o.name] = o
    report =[f"{n}: {export(o)} tris, {o.dimensions.x:.1f} x {o.dimensions.y:.1f} m" for n, o in pieces.items()]
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    if "preview" in sys.argv:
        preview(pieces)
    print("ZR_ROADKIT_DONE", f"street {CORR} m wide, straight {LENGTH} m long")
    for line in report:
        print("ZR_ROADKIT " + line)


main()
