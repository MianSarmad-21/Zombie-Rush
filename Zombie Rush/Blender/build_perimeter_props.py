"""Zombie Rush perimeter props: what closes the play area (an original quarantine-compound look).

Run:  blender -b -P Blender/build_perimeter_props.py [-- --render]
Uses the helpers and material names of build_city_props.py (Unity maps the names to its own materials in
CityPropsTools). Writes Blender/PerimeterProps.blend and one FBX per prop to Assets/Models/2026-12-13_PerimeterProps/:
  ZR_PerimeterWall      6 m of precast concrete wall (two panels, footing, cap) with Y-posts, barbed strands and a
                        razor-wire coil on top,
  ZR_PerimeterPillar    the thicker pier that hides the joint where two wall runs meet at a corner,
  ZR_GuardTower         a concrete-legged watchtower: braced legs, a ladder, a cabin with half walls and open windows,
                        a balcony rail, a sloped roof,
  ZR_SearchlightHead    the lamp that sits on a tower roof (pivot at its turning point, the glass faces +Y),
  ZR_SearchlightBeam    the light shaft: an open cone, apex at the origin, 1 m long along +Y, v runs 0 (lamp) to 1,
  ZR_RazorCoil          a 5 m coil of razor wire for the ground.
Metres, standing on the origin, faces +Y in Blender. --render writes Docs/Look/Perimeter_Props.png.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

import importlib.util
_HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("zr_city", os.path.join(_HERE, "build_city_props.py"))
city = importlib.util.module_from_spec(_spec)
city.__name__ = "zr_city"
_src = open(_spec.origin, encoding="utf-8").read().replace("\nmain()\n", "\n")
exec(compile(_src, _spec.origin, "exec"), city.__dict__)
box, cyl, join, finish, mat, reset, collection, export = (
    city.box, city.cyl, city.join, city.finish, city.mat, city.reset, city.collection, city.export)
OUT = os.path.join(city.PROJECT, "Assets", "Models", "2026-12-13_PerimeterProps")
city.OUT = OUT
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

city.MATS.update({
    "ZR_SearchGlow": ((1.0, 0.97, 0.9), 0.0, 0.6, (1.0, 0.93, 0.8), 6.0),
    "ZR_Wire": ((0.25, 0.25, 0.25), 0.9, 0.4, None, 0),
    "ZR_Beam": ((1.0, 0.95, 0.85), 0.0, 1.0, (1.0, 0.95, 0.85), 1.0),
    "ZR_Plywood": ((0.40, 0.30, 0.18), 0.0, 0.9, None, 0),
    "ZR_SteelPlate": ((0.30, 0.30, 0.30), 0.7, 0.6, None, 0),
})

# sizes (metres)
WALL = dict(length=6.0, height=4.2, thick=0.32, footing=(0.75, 0.35), cap=(0.46, 0.14), panel_gap=0.035,
            post_every=3.0, post_rise=0.45, arm=0.55, strands=3, coil_r=0.32, coil_pitch=0.22)
TOWER = dict(leg_span=3.0, leg=0.42, deck=8.0, deck_size=4.4, cabin=3.6, half_wall=1.1, cabin_h=2.4, roof_over=0.45,
             roof_slope=0.25, rail_h=1.0)


def rod(name, p0, p1, r, material, verts=6):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    o = cyl(name, r, d.length, (p0 + p1) / 2, (0, 0, 0), verts, material)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    bpy.ops.object.transform_apply(rotation=True)
    return o


def helix(name, length, radius, pitch, tube, material, axis="X", segs=14, ring=5):
    """A razor-wire coil: a tube swept along a helix (loops slightly irregular)."""
    bm = bmesh.new()
    turns = length / pitch
    steps = int(turns * segs)
    prev = None
    for s in range(steps + 1):
        a = s / segs * 2 * math.pi
        t = s / steps
        wob = 1.0 + 0.08 * math.sin(a * 0.37 + 1.3)
        c = Vector((t * length - length / 2, math.cos(a) * radius * wob, math.sin(a) * radius * wob + radius))
        tang = Vector((pitch / (2 * math.pi), -math.sin(a) * radius, math.cos(a) * radius)).normalized()
        n1 = tang.orthogonal().normalized(); n2 = tang.cross(n1)
        cur = [bm.verts.new(c + (n1 * math.cos(k / ring * 2 * math.pi) + n2 * math.sin(k / ring * 2 * math.pi)) * tube) for k in range(ring)]
        if prev:
            for k in range(ring):
                bm.faces.new((prev[k], prev[(k + 1) % ring], cur[(k + 1) % ring], cur[k]))
        prev = cur
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(material))
    return o


def perimeter_wall(col, name="ZR_PerimeterWall"):
    W = WALL
    L, H, T = W["length"], W["height"], W["thick"]
    parts = []
    half = (L - W["panel_gap"]) / 2
    for sx in (-1, 1):
        parts.append(box(f"{name}_panel{sx}", (half, T, H), (sx * (half / 2 + W["panel_gap"] / 2), 0, H / 2), "ZR_Concrete", bevel=0.02))
        # a cast-in lifting recess and a drain slot low down on each panel (both faces)
        for fy in (-1, 1):
            parts.append(box(f"{name}_drain{sx}{fy}", (0.5, 0.02, 0.12), (sx * L / 4, fy * (T / 2 + 0.005), 0.55), "ZR_DarkMetal"))
    fw, fh = W["footing"]
    parts.append(box(name + "_footing", (L, fw, fh), (0, 0, fh / 2), "ZR_Concrete", bevel=0.03))
    cw, ch = W["cap"]
    parts.append(box(name + "_cap", (L, cw, ch), (0, 0, H + ch / 2), "ZR_Concrete", bevel=0.02))
    top = H + ch
    # Y-posts with barbed strands both sides, a razor coil between them
    n = int(round(L / W["post_every"]))
    xs = [(-L / 2 + W["post_every"] * (k + 0.5)) for k in range(n)]
    for k, x in enumerate(xs):
        parts.append(rod(f"{name}_post{k}", (x, 0, top - 0.05), (x, 0, top + W["post_rise"]), 0.03, "ZR_DarkMetal"))
        for sy in (-1, 1):
            a = (x, 0, top + W["post_rise"])
            b = (x, sy * W["arm"] * 0.7, top + W["post_rise"] + W["arm"] * 0.7)
            parts.append(rod(f"{name}_arm{k}{sy}", a, b, 0.022, "ZR_DarkMetal"))
    for sy in (-1, 1):
        for s in range(W["strands"]):
            f = (s + 1) / W["strands"]
            y = sy * W["arm"] * 0.7 * f
            z = top + W["post_rise"] + W["arm"] * 0.7 * f
            parts.append(rod(f"{name}_strand{sy}{s}", (-L / 2, y, z), (L / 2, y, z), 0.007, "ZR_Wire", verts=4))
    coil = helix(name + "_coil", L, W["coil_r"], W["coil_pitch"], 0.009, "ZR_Wire")
    coil.location.z = top + 0.02
    bpy.context.view_layer.objects.active = coil; coil.select_set(True)
    bpy.ops.object.transform_apply(location=True)
    parts.append(coil)
    o = join(parts, name)
    finish(o, col)
    return o


def perimeter_pillar(col, name="ZR_PerimeterPillar"):
    H = WALL["height"]
    parts = [box(name + "_body", (0.9, 0.9, H + 0.35), (0, 0, (H + 0.35) / 2), "ZR_Concrete", bevel=0.03),
             box(name + "_cap", (1.05, 1.05, 0.18), (0, 0, H + 0.44), "ZR_Concrete", bevel=0.02),
             box(name + "_foot", (1.1, 1.1, 0.35), (0, 0, 0.175), "ZR_Concrete", bevel=0.03)]
    parts.append(cyl(name + "_lamp", 0.12, 0.2, (0, 0.47, H - 0.3), (math.pi / 2, 0, 0), 10, "ZR_DarkMetal"))
    o = join(parts, name)
    finish(o, col)
    return o


def guard_tower(col, name="ZR_GuardTower"):
    T = TOWER
    s, leg, deck = T["leg_span"] / 2, T["leg"], T["deck"]
    parts = []
    for ix in (-1, 1):
        for iy in (-1, 1):
            # legs lean in a little toward the top
            parts.append(rod(f"{name}_leg{ix}{iy}", (ix * (s + 0.25), iy * (s + 0.25), 0), (ix * s, iy * s, deck), leg / 2, "ZR_Concrete", verts=8))
            parts.append(box(f"{name}_foot{ix}{iy}", (0.9, 0.9, 0.4), (ix * (s + 0.25), iy * (s + 0.25), 0.2), "ZR_Concrete", bevel=0.03))
    # cross bracing (steel) on all four sides, in three bays
    bays = [0.6, 3.2, 5.8, deck - 0.2]
    for side in range(4):
        for b in range(3):
            z0, z1 = bays[b], bays[b + 1]
            def corner(c, z):
                k = 1 - z / deck
                ox = s + 0.25 * k
                pts = [(-ox, -ox), (ox, -ox), (ox, ox), (-ox, ox)]
                return (*pts[c % 4], z)
            a0, a1 = corner(side, z0), corner(side + 1, z0)
            b0, b1 = corner(side, z1), corner(side + 1, z1)
            parts.append(rod(f"{name}_x{side}{b}a", a0, b1, 0.035, "ZR_Rust"))
            parts.append(rod(f"{name}_x{side}{b}b", a1, b0, 0.035, "ZR_Rust"))
            parts.append(rod(f"{name}_h{side}{b}", b0, b1, 0.045, "ZR_DarkMetal"))
    # ladder on the -Y side
    ly = -(s + 0.55)
    for lx in (-0.25, 0.25):
        parts.append(rod(f"{name}_rail{lx}", (lx, ly - 0.25, 0), (lx, ly, deck + T["rail_h"]), 0.03, "ZR_DarkMetal"))
    for r in range(int(deck / 0.3)):
        z = 0.3 + r * 0.3
        y = ly - 0.25 * (1 - z / deck)
        parts.append(rod(f"{name}_rung{r}", (-0.25, y, z), (0.25, y, z), 0.018, "ZR_DarkMetal", verts=4))
    # deck, cabin half walls, corner posts, roof
    D = T["deck_size"]
    parts.append(box(name + "_deck", (D, D, 0.25), (0, 0, deck + 0.125), "ZR_Concrete", bevel=0.03))
    C, hw, ch = T["cabin"], T["half_wall"], T["cabin_h"]
    z0 = deck + 0.25
    for k, (cx, cy, sx, sy) in enumerate([(0, C / 2, C, 0.14), (0, -C / 2, C, 0.14), (C / 2, 0, 0.14, C), (-C / 2, 0, 0.14, C)]):
        if k == 1:   # the ladder side: a gap for the hatch
            for g in (-1, 1):
                parts.append(box(f"{name}_wall{k}{g}", (C * 0.35, 0.14, hw), (g * C * 0.325, cy, z0 + hw / 2), "ZR_Plywood"))
        else:
            parts.append(box(f"{name}_wall{k}", (sx, sy, hw), (cx, cy, z0 + hw / 2), "ZR_Plywood" if k % 2 else "ZR_SteelPlate"))
    for ix in (-1, 1):
        for iy in (-1, 1):
            parts.append(box(f"{name}_post{ix}{iy}", (0.14, 0.14, ch + 0.2), (ix * C / 2, iy * C / 2, z0 + (ch + 0.2) / 2), "ZR_DarkMetal"))
    parts.append(box(name + "_sill", (C + 0.1, C + 0.1, 0.08), (0, 0, z0 + hw + 0.04), "ZR_DarkMetal"))
    R = C + 2 * T["roof_over"]
    roof = box(name + "_roof", (R, R, 0.14), (0, 0, z0 + ch + 0.25), "ZR_SteelPlate", rot=(T["roof_slope"] * 0.5, 0, 0))
    parts.append(roof)
    # balcony rail round the deck edge
    e = D / 2 - 0.08
    for k in range(4):
        a = [(-e, -e), (e, -e), (e, e), (-e, e)][k]; b = [(-e, -e), (e, -e), (e, e), (-e, e)][(k + 1) % 4]
        for h in (0.5, T["rail_h"]):
            parts.append(rod(f"{name}_brail{k}{h}", (*a, deck + 0.25 + h), (*b, deck + 0.25 + h), 0.03, "ZR_Rust"))
        parts.append(rod(f"{name}_bpost{k}", (*a, deck + 0.25), (*a, deck + 0.25 + T["rail_h"]), 0.035, "ZR_Rust"))
    # sandbags along the deck front
    for k in range(5):
        parts.append(box(f"{name}_bag{k}", (0.7, 0.35, 0.2), (-1.4 + k * 0.7, e - 0.3, deck + 0.35), "ZR_Sandbag", bevel=0.06))
    o = join(parts, name)
    finish(o, col)
    return o


def searchlight_head(col, name="ZR_SearchlightHead"):
    parts = [cyl(name + "_drum", 0.32, 0.6, (0, 0.05, 0), (math.pi / 2, 0, 0), 16, "ZR_DarkMetal"),
             cyl(name + "_glass", 0.29, 0.02, (0, 0.36, 0), (math.pi / 2, 0, 0), 16, "ZR_SearchGlow"),
             cyl(name + "_rim", 0.34, 0.06, (0, 0.34, 0), (math.pi / 2, 0, 0), 16, "ZR_Rust", cap=False),
             box(name + "_yoke_l", (0.05, 0.12, 0.5), (-0.38, 0, -0.12), "ZR_DarkMetal"),
             box(name + "_yoke_r", (0.05, 0.12, 0.5), (0.38, 0, -0.12), "ZR_DarkMetal"),
             cyl(name + "_base", 0.18, 0.18, (0, 0, -0.42), (0, 0, 0), 12, "ZR_DarkMetal")]
    o = join(parts, name)
    finish(o, col)
    return o


def searchlight_beam(col, name="ZR_SearchlightBeam", spread=0.11, segs=20):
    """An open cone 1 m long along +Y; UV v = distance along it (0 at the lamp), u = round it."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rings = 6
    rows = []
    for r in range(rings + 1):
        t = r / rings
        rad = 0.04 + spread * t
        rows.append([bm.verts.new((math.cos(k / segs * 2 * math.pi) * rad, t, math.sin(k / segs * 2 * math.pi) * rad)) for k in range(segs)])
    for r in range(rings):
        for k in range(segs):
            f = bm.faces.new((rows[r][k], rows[r][(k + 1) % segs], rows[r + 1][(k + 1) % segs], rows[r + 1][k]))
            for loop, (uu, vv) in zip(f.loops, [(k / segs, r / rings), ((k + 1) / segs, r / rings), ((k + 1) / segs, (r + 1) / rings), (k / segs, (r + 1) / rings)]):
                loop[uv].uv = (uu, vv)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat("ZR_Beam"))
    for c in o.users_collection: c.objects.unlink(o)
    col.objects.link(o)
    return o


def razor_coil(col, name="ZR_RazorCoil", length=5.0):
    parts = [helix(name + "_coil", length, 0.42, 0.28, 0.01, "ZR_Wire")]
    for k in range(3):
        x = -length / 2 + k * length / 2
        parts.append(rod(f"{name}_stake{k}", (x, 0, 0), (x, 0, 0.95), 0.025, "ZR_Rust", verts=5))
    o = join(parts, name)
    finish(o, col)
    return o


def render_sheet(objs):
    sc = bpy.context.scene
    x = 0.0
    for o in objs:
        o.location.x = x
        x += max(o.dimensions.x, 3.0) + 2.5
    bpy.ops.object.camera_add(location=(x / 2, -38, 9), rotation=(math.radians(82), 0, 0))
    sc.camera = bpy.context.active_object
    sc.camera.data.lens = 35
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(50), math.radians(20), math.radians(30)))
    bpy.context.active_object.data.energy = 4
    sc.world = sc.world or bpy.data.worlds.new("W")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs[0].default_value = (0.35, 0.3, 0.3, 1)
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1800, 800
    sc.render.filepath = os.path.join(city.PROJECT, "Docs", "Look", "Perimeter_Props.png")
    bpy.ops.render.render(write_still=True)


def main():
    reset()
    os.makedirs(OUT, exist_ok=True)
    col = collection("Perimeter")
    props = [perimeter_wall(col), perimeter_pillar(col), guard_tower(col), searchlight_head(col),
             searchlight_beam(col), razor_coil(col)]
    for o in props:
        print(f"perimeter {o.name}: {export(o)} tris, size {tuple(round(v, 2) for v in o.dimensions)}")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(_HERE, "PerimeterProps.blend"))
    if "--render" in argv:
        render_sheet([p for p in props if p.name != "ZR_SearchlightBeam"])


main()
