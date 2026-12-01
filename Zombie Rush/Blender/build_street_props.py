"""Zombie Rush street props, set 4: what a city street and a military outpost have.

Run:  blender -b -P Blender/build_street_props.py
Uses the helpers and materials from build_city_props.py (same folder). Writes:
  - Blender/StreetProps.blend,
  - one FBX per prop to Assets/Models/2026-11-24_StreetProps/,
  - poster, chain-link and camouflage-net textures to Assets/Models/2026-11-09_CityProps/Textures/.
Same rules as the other sets: metres, standing on the origin, faces +Y in Blender, cube-projected UVs
(the billboard and bus shelter posters get their own 0..1 UVs).
Street: fire hydrant, trash bin, bench, bus shelter, newspaper box, street name sign, stop sign, billboard,
chain-link fence, power pole, trash bag pile. Outpost: shipping containers (three paints), military truck, jeep,
guard booth, boom barrier, camouflage net, the HAVEN sign.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector

import importlib.util
_HERE = os.path.dirname(os.path.abspath(__file__))
_spec = importlib.util.spec_from_file_location("zr_city", os.path.join(_HERE, "build_city_props.py"))
city = importlib.util.module_from_spec(_spec)
city.__name__ = "zr_city"  # stops build_city_props.main() from running on import
_src = open(_spec.origin, encoding="utf-8").read().replace("\nmain()\n", "\n")
exec(compile(_src, _spec.origin, "exec"), city.__dict__)
box, cyl, join, finish, mat, dent, reset, collection, export, wheel = (
    city.box, city.cyl, city.join, city.finish, city.mat, city.dent, city.reset, city.collection, city.export, city.wheel)
OUT = os.path.join(city.PROJECT, "Assets", "Models", "2026-11-24_StreetProps")
city.OUT = OUT  # export() writes here
TEX = city.TEX

city.MATS.update({
    "ZR_HydrantRed": ((0.40, 0.07, 0.04), 0.3, 0.6, None, 0),
    "ZR_SignRed": ((0.45, 0.04, 0.03), 0.2, 0.5, None, 0),
    "ZR_SignWhite": ((0.70, 0.70, 0.67), 0.1, 0.6, None, 0),
    "ZR_ContainerRed": ((0.30, 0.08, 0.05), 0.4, 0.7, None, 0),
    "ZR_ContainerBlue": ((0.07, 0.13, 0.22), 0.4, 0.7, None, 0),
    "ZR_TrashBag": ((0.015, 0.015, 0.02), 0.0, 0.3, None, 0),
    "ZR_Poster": ((0.8, 0.8, 0.8), 0.0, 0.8, None, 0),
    "ZR_ChainLink": ((0.35, 0.36, 0.37), 0.8, 0.5, None, 0),
    "ZR_CamoNet": ((0.16, 0.18, 0.10), 0.0, 0.95, None, 0),
    "ZR_Plywood": ((0.40, 0.30, 0.18), 0.0, 0.9, None, 0),
    "ZR_SprayRed": ((0.50, 0.03, 0.02), 0.0, 0.7, None, 0),
    "ZR_Canvas": ((0.22, 0.24, 0.15), 0.0, 0.95, None, 0),
    "ZR_ArmyGreen": ((0.12, 0.16, 0.09), 0.4, 0.6, None, 0),
    "ZR_GreenMetal": ((0.07, 0.12, 0.08), 0.5, 0.6, None, 0),
    "ZR_Wood": ((0.28, 0.18, 0.10), 0.0, 0.85, None, 0),
    "ZR_WoodOld": ((0.20, 0.16, 0.12), 0.0, 0.9, None, 0),
    "ZR_Stone": ((0.25, 0.24, 0.23), 0.0, 0.95, None, 0),
})


def rod(name, p0, p1, r, material, verts=8):
    """A cylinder from p0 to p1."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    o = cyl(name, r, d.length, tuple((p0 + p1) / 2), verts=verts, material=material)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    return o


def planar_uv(o, material, axis_u=0, axis_v=2):
    """0..1 UVs across the faces that use `material`, laid flat on two axes (posters, signs)."""
    me = o.data
    idx = next((i for i, m in enumerate(me.materials) if m and m.name == material), None)
    if idx is None:
        return
    uv = me.uv_layers.active.data
    vs = [me.vertices[v].co for p in me.polygons if p.material_index == idx for v in p.vertices]
    lo_u, hi_u = min(v[axis_u] for v in vs), max(v[axis_u] for v in vs)
    lo_v, hi_v = min(v[axis_v] for v in vs), max(v[axis_v] for v in vs)
    for p in me.polygons:
        if p.material_index != idx:
            continue
        for li, vi in zip(p.loop_indices, p.vertices):
            c = me.vertices[vi].co
            uv[li].uv = ((c[axis_u] - lo_u) / max(1e-4, hi_u - lo_u), (c[axis_v] - lo_v) / max(1e-4, hi_v - lo_v))


# ---------------------------------------------------------------- street


def hydrant(col, name="ZR_Hydrant"):
    parts = [cyl(name + "_base", 0.2, 0.06, (0, 0, 0.03), verts=12, material="ZR_HydrantRed"),
             cyl(name + "_body", 0.15, 0.55, (0, 0, 0.33), verts=12, material="ZR_HydrantRed"),
             cyl(name + "_bonnet", 0.17, 0.08, (0, 0, 0.64), verts=12, material="ZR_HydrantRed"),
             cyl(name + "_cap", 0.1, 0.1, (0, 0, 0.73), verts=10, material="ZR_HydrantRed"),
             cyl(name + "_nut", 0.035, 0.06, (0, 0, 0.81), verts=5, material="ZR_DarkMetal")]
    for sx in (-1, 1):
        parts.append(rod(name + "_side", (sx * 0.12, 0, 0.45), (sx * 0.25, 0, 0.45), 0.055, "ZR_HydrantRed"))
    parts.append(rod(name + "_front", (0, 0.1, 0.4), (0, 0.26, 0.4), 0.08, "ZR_HydrantRed"))
    parts.append(box(name + "_rust", (0.2, 0.2, 0.08), (0, 0, 0.1), "ZR_Rust"))
    return finish(join(parts, name), col)


def trash_bin(col, name="ZR_TrashBin", seed=81):
    body = cyl(name + "_body", 0.3, 0.88, (0, 0, 0.44), verts=16, material="ZR_GreenMetal")
    dent(body, 0.02, seed)
    rim = cyl(name + "_rim", 0.32, 0.05, (0, 0, 0.9), verts=16, material="ZR_DarkMetal")
    lid = cyl(name + "_lid", 0.31, 0.06, (0.05, -0.04, 0.95), verts=16, material="ZR_DarkMetal")
    lid.rotation_euler = (math.radians(8), math.radians(-6), 0)
    band = cyl(name + "_band", 0.305, 0.06, (0, 0, 0.6), verts=16, material="ZR_Rust")
    return finish(join([body, rim, lid, band], name), col)


def bench(col, name="ZR_Bench"):
    parts = []
    for sx in (-0.75, 0.75):
        parts.append(box(name + "_leg", (0.12, 0.5, 0.42), (sx, 0, 0.21), "ZR_Concrete", bevel=0.02))
        parts.append(box(name + "_back_leg", (0.08, 0.08, 0.5), (sx, -0.22, 0.65), "ZR_DarkMetal"))
    for i in range(3):
        parts.append(box(name + "_slat", (1.8, 0.13, 0.05), (0, -0.16 + i * 0.16, 0.45), "ZR_WoodOld", bevel=0.01))
    for i in range(2):
        s = box(name + "_back", (1.8, 0.05, 0.13), (0, -0.25, 0.68 + i * 0.18), "ZR_WoodOld", bevel=0.01)
        s.rotation_euler.x = math.radians(-12)
        parts.append(s)
    o = join(parts, name)
    dent(o, 0.01, 82)
    return finish(o, col)


def bus_shelter(col, name="ZR_BusShelter"):
    W, D, H = 4.0, 1.5, 2.5
    parts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(box(name + "_post", (0.08, 0.08, H), (sx * W / 2, sy * D / 2 - 0.0, H / 2), "ZR_DarkMetal"))
    roof = box(name + "_roof", (W + 0.3, D + 0.3, 0.12), (0, 0, H + 0.06), "ZR_DarkMetal", bevel=0.02)
    roof.rotation_euler.x = math.radians(-3)
    parts.append(roof)
    # back glass: one pane smashed out
    for i, x in enumerate((-1.33, 0.0, 1.33)):
        if i == 1:
            continue
        parts.append(box(name + "_glass", (1.25, 0.03, 1.8), (x, -D / 2, 1.2), "ZR_GlassBroken"))
    parts.append(box(name + "_rail", (W, 0.05, 0.06), (0, -D / 2, 0.28), "ZR_DarkMetal"))
    # the advert box at one end (its poster gets 0..1 UVs)
    parts.append(box(name + "_adframe", (0.16, 1.45, 1.95), (W / 2 + 0.1, 0, 1.15), "ZR_DarkMetal"))
    parts.append(box(name + "_ad", (0.2, 1.3, 1.8), (W / 2 + 0.1, 0, 1.15), "ZR_Poster"))
    for i in range(3):
        parts.append(box(name + "_seat", (2.4, 0.12, 0.04), (-0.4, -0.55 + i * 0.13, 0.48), "ZR_DarkMetal"))
    parts.append(box(name + "_seatleg", (0.05, 0.35, 0.46), (-1.4, -0.42, 0.23), "ZR_DarkMetal"))
    parts.append(box(name + "_seatleg", (0.05, 0.35, 0.46), (0.6, -0.42, 0.23), "ZR_DarkMetal"))
    o = finish(join(parts, name), col)
    planar_uv(o, "ZR_Poster", axis_u=1, axis_v=2)
    return o


def news_box(col, name="ZR_NewsBox", paint="ZR_FadedPaint_Blue", seed=83):
    parts = [box(name + "_body", (0.5, 0.45, 0.75), (0, 0, 0.62), paint, bevel=0.02),
             box(name + "_window", (0.38, 0.03, 0.3), (0, 0.23, 0.78), "ZR_GlassBroken"),
             box(name + "_slot", (0.3, 0.03, 0.05), (0, 0.23, 0.45), "ZR_DarkMetal"),
             box(name + "_top", (0.52, 0.47, 0.04), (0, 0, 1.01), "ZR_DarkMetal")]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(box(name + "_leg", (0.04, 0.04, 0.25), (sx * 0.2, sy * 0.18, 0.125), "ZR_DarkMetal"))
    o = join(parts, name)
    dent(o, 0.012, seed)
    return finish(o, col)


def street_sign(col, name="ZR_StreetSign"):
    parts = [cyl(name + "_pole", 0.04, 3.2, (0, 0, 1.6), verts=8, material="ZR_DarkMetal"),
             box(name + "_plateA", (0.95, 0.02, 0.2), (0.4, 0, 3.05), "ZR_Sign"),
             box(name + "_plateB", (0.02, 0.95, 0.2), (0, 0.4, 2.82), "ZR_Sign")]
    return finish(join(parts, name), col)


def stop_sign(col, name="ZR_StopSign"):
    pole = cyl(name + "_pole", 0.035, 2.3, (0, 0, 1.15), verts=8, material="ZR_DarkMetal")
    face = cyl(name + "_face", 0.38, 0.03, (0, 0.03, 2.35), rot=(math.pi / 2, 0, math.pi / 8), verts=8, material="ZR_SignRed")
    rim = cyl(name + "_rim", 0.4, 0.02, (0, 0.01, 2.35), rot=(math.pi / 2, 0, math.pi / 8), verts=8, material="ZR_SignWhite")
    o = join([pole, face, rim], name)
    o.rotation_euler = (math.radians(10), math.radians(4), 0)   # knocked crooked
    bpy.ops.object.transform_apply(rotation=True)
    return finish(o, col)


def billboard(col, name="ZR_Billboard"):
    parts = []
    for sx in (-3.5, 3.5):
        parts.append(box(name + "_post", (0.45, 0.45, 7.2), (sx, 0, 3.6), "ZR_DarkMetal"))
        parts.append(box(name + "_brace", (0.15, 1.6, 0.15), (sx, -0.6, 6.4), "ZR_Rust"))
    parts.append(box(name + "_walk", (10.0, 0.9, 0.08), (0, 0.5, 7.15), "ZR_DarkMetal"))
    parts.append(box(name + "_frame", (10.4, 0.25, 4.4), (0, 0, 9.3), "ZR_DarkMetal"))
    parts.append(box(name + "_poster", (10.0, 0.32, 4.0), (0, 0, 9.3), "ZR_Poster"))
    for x in (-3, 0, 3):
        parts.append(box(name + "_lamp", (0.1, 0.6, 0.1), (x, 0.7, 7.3), "ZR_DarkMetal"))
    o = finish(join(parts, name), col)
    planar_uv(o, "ZR_Poster", axis_u=0, axis_v=2)
    return o


def chain_fence(col, name="ZR_ChainFence", L=4.0, H=2.2):
    parts = [cyl(name + "_postA", 0.04, H, (-L / 2, 0, H / 2), verts=8, material="ZR_DarkMetal"),
             cyl(name + "_postB", 0.04, H, (L / 2, 0, H / 2), verts=8, material="ZR_DarkMetal"),
             rod(name + "_rail", (-L / 2, 0, H - 0.05), (L / 2, 0, H - 0.05), 0.025, "ZR_DarkMetal"),
             box(name + "_mesh", (L, 0.01, H - 0.1), (0, 0, (H - 0.1) / 2 + 0.02), "ZR_ChainLink")]
    return finish(join(parts, name), col)


def power_pole(col, name="ZR_PowerPole"):
    parts = [cyl(name + "_pole", 0.14, 9.0, (0, 0, 4.5), verts=10, material="ZR_WoodOld"),
             box(name + "_arm", (2.2, 0.12, 0.12), (0, 0, 8.4), "ZR_WoodOld"),
             cyl(name + "_transformer", 0.3, 0.8, (0, 0.38, 6.6), verts=12, material="ZR_DarkMetal")]
    for x in (-0.95, 0.0, 0.95):
        parts.append(cyl(name + "_insulator", 0.05, 0.16, (x, 0, 8.55), verts=8, material="ZR_SignWhite"))
    return finish(join(parts, name), col)


def trash_bags(col, name="ZR_TrashBags", seed=84):
    rnd = random.Random(seed)
    parts = []
    for i in range(7):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=7, radius=rnd.uniform(0.3, 0.42),
                                             location=(rnd.uniform(-0.7, 0.7), rnd.uniform(-0.5, 0.5), 0.3))
        b = bpy.context.active_object
        b.name = name + "_bag"
        b.scale = (rnd.uniform(0.9, 1.2), rnd.uniform(0.9, 1.2), rnd.uniform(0.7, 0.85))
        bpy.ops.object.transform_apply(scale=True)
        b.data.materials.append(mat("ZR_TrashBag" if rnd.random() < 0.75 else "ZR_FadedPaint_Cream"))
        dent(b, 0.05, seed + i)
        parts.append(b)
    o = join(parts, name)
    for v in o.data.vertices:   # flatten the bottoms onto the ground
        v.co.z = max(0.0, v.co.z)
    return finish(o, col)


# ---------------------------------------------------------------- outpost


def container(col, name, paint, seed):
    L, W, H = 6.06, 2.44, 2.59
    parts = [box(name + "_body", (W, L, H), (0, 0, H / 2), paint)]
    n = 16
    for sx in (-1, 1):
        for i in range(n):
            y = -L / 2 + 0.25 + i * (L - 0.5) / (n - 1)
            parts.append(box(name + "_rib", (0.06, 0.12, H - 0.25), (sx * (W / 2 + 0.03), y, H / 2), paint))
    for i in range(6):
        x = -W / 2 + 0.25 + i * (W - 0.5) / 5
        parts.append(box(name + "_roofrib", (0.12, L - 0.3, 0.04), (x, 0, H + 0.02), paint))
    for sx in (-1, 1):   # door end: two leaves, lock bars
        parts.append(box(name + "_door", (W / 2 - 0.05, 0.05, H - 0.2), (sx * W / 4, L / 2 + 0.03, H / 2), paint))
        for k in (0.35, 0.8):
            parts.append(cyl(name + "_bar", 0.025, H - 0.3, (sx * W * k / 2, L / 2 + 0.08, H / 2), verts=6, material="ZR_DarkMetal"))
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (0.08, H - 0.08):
                parts.append(box(name + "_corner", (0.18, 0.18, 0.16), (sx * (W / 2 - 0.05), sy * (L / 2 - 0.05), z), "ZR_DarkMetal"))
    rnd = random.Random(seed)
    for i in range(5):
        sx = rnd.choice((-1, 1))
        parts.append(box(name + "_rust", (0.02, rnd.uniform(0.4, 1.4), rnd.uniform(0.3, 1.2)),
                         (sx * (W / 2 + 0.07), rnd.uniform(-L / 2 + 0.6, L / 2 - 0.6), rnd.uniform(0.4, H - 0.4)), "ZR_Rust"))
    o = join(parts, name)
    dent(o, 0.015, seed)
    return finish(o, col)


def military_truck(col, name="ZR_MilitaryTruck", seed=85):
    rnd = random.Random(seed)
    parts = [box(name + "_chassis", (2.2, 7.2, 0.35), (0, 0, 0.95), "ZR_DarkMetal"),
             box(name + "_hood", (2.3, 1.4, 0.9), (0, 2.85, 1.55), "ZR_ArmyGreen", bevel=0.05),
             box(name + "_cab", (2.4, 1.7, 1.5), (0, 1.35, 1.85), "ZR_ArmyGreen", bevel=0.05),
             box(name + "_windshield", (2.1, 0.05, 0.6), (0, 2.21, 2.25), "ZR_GlassBroken"),
             box(name + "_bed", (2.5, 4.4, 0.25), (0, -1.6, 1.25), "ZR_ArmyGreen"),
             box(name + "_canvas", (2.5, 4.4, 1.9), (0, -1.6, 2.35), "ZR_Canvas", bevel=0.25),
             box(name + "_bumper", (2.5, 0.2, 0.3), (0, 3.6, 0.95), "ZR_DarkMetal"),
             box(name + "_grille", (1.4, 0.04, 0.6), (0, 3.56, 1.5), "ZR_DarkMetal")]
    for sx in (-1, 1):
        parts.append(box(name + "_mirror", (0.06, 0.2, 0.35), (sx * 1.35, 2.0, 2.3), "ZR_DarkMetal"))
        for y in (2.75, -0.9, -2.3):
            parts += wheel(name + "_w", sx * 1.0, y, r=0.52, w=0.36, flat=rnd.random() < 0.2, burnt=False)
    o = join(parts, name)
    dent(o, 0.02, seed)
    return finish(o, col)


def jeep(col, name="ZR_Jeep", seed=86):
    parts = [box(name + "_body", (2.2, 4.6, 0.95), (0, 0, 0.95), "ZR_ArmyGreen", bevel=0.06),
             box(name + "_cabin", (2.0, 2.2, 0.7), (0, -0.4, 1.78), "ZR_ArmyGreen", bevel=0.04),
             box(name + "_windshield", (1.8, 0.05, 0.5), (0, 0.72, 1.8), "ZR_GlassBroken"),
             box(name + "_bumper", (2.3, 0.25, 0.3), (0, 2.35, 0.65), "ZR_DarkMetal"),
             cyl(name + "_spare", 0.42, 0.25, (0, -2.4, 1.1), rot=(math.pi / 2, 0, 0), verts=14, material="ZR_Tire")]
    for sx in (-1, 1):
        for sy in (1.5, -1.5):
            parts += wheel(name + "_w", sx * 1.0, sy, r=0.45, w=0.32, flat=False, burnt=False)
        parts.append(box(name + "_window", (0.04, 1.4, 0.4), (sx * 1.0, -0.4, 1.82), "ZR_GlassBroken"))
    o = join(parts, name)
    dent(o, 0.015, seed)
    return finish(o, col)


def guard_booth(col, name="ZR_GuardBooth"):
    S, H = 2.0, 2.6
    parts = [box(name + "_base", (S, S, 1.1), (0, 0, 0.55), "ZR_Stone", bevel=0.02),
             box(name + "_glass", (S - 0.1, S - 0.1, 0.9), (0, 0, 1.55), "ZR_GlassBroken"),
             box(name + "_roof", (S + 0.5, S + 0.5, 0.15), (0, 0, H - 0.5 + 0.08), "ZR_DarkMetal", bevel=0.02),
             box(name + "_door", (0.8, 0.05, 1.9), (0.4, S / 2 + 0.01, 0.95), "ZR_DarkMetal")]
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(box(name + "_post", (0.1, 0.1, 1.0), (sx * (S / 2 - 0.05), sy * (S / 2 - 0.05), 1.6), "ZR_DarkMetal"))
    return finish(join(parts, name), col)


def boom_barrier(col, name="ZR_BoomBarrier", L=5.0):
    parts = [box(name + "_post", (0.45, 0.45, 1.05), (0, 0, 0.525), "ZR_HazardStripe", bevel=0.02),
             box(name + "_weight", (0.5, 0.3, 0.3), (-0.55, 0, 0.95), "ZR_Concrete")]
    seg = 0.5
    for i in range(int(L / seg)):
        parts.append(box(name + "_arm", (seg, 0.1, 0.1), (0.25 + seg / 2 + i * seg, 0, 0.98),
                         "ZR_SignRed" if i % 2 == 0 else "ZR_SignWhite"))
    parts.append(box(name + "_rest", (0.15, 0.15, 0.95), (0.25 + L - 0.1, 0, 0.475), "ZR_DarkMetal"))
    return finish(join(parts, name), col)


def camo_net(col, name="ZR_CamoNet", S=6.0, H=2.6, seed=87):
    rnd = random.Random(seed)
    parts = []
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(cyl(name + "_pole", 0.05, H, (sx * S / 2 * 0.9, sy * S / 2 * 0.9, H / 2), verts=6, material="ZR_WoodOld"))
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=14, y_subdivisions=14, size=S, location=(0, 0, H))
    net = bpy.context.active_object
    net.name = name + "_net"
    for v in net.data.vertices:
        r = max(abs(v.co.x), abs(v.co.y)) / (S / 2)
        v.co.z = -0.45 * (1 - r * r) + 0.04 * math.sin(v.co.x * 2.1) * math.cos(v.co.y * 1.7)   # a smooth sag between the poles
    net.data.materials.append(mat("ZR_CamoNet"))
    parts.append(net)
    return finish(join(parts, name), col)


def haven_sign(col, name="ZR_HavenSign"):
    parts = [box(name + "_board", (3.0, 0.06, 1.4), (0, 0, 1.8), "ZR_Plywood"),
             box(name + "_postA", (0.12, 0.12, 2.5), (-1.3, -0.08, 1.25), "ZR_WoodOld"),
             box(name + "_postB", (0.12, 0.12, 2.5), (1.3, -0.08, 1.25), "ZR_WoodOld")]
    for body, size, z in (("HAVEN", 0.62, 1.95), ("SURVIVORS  ->", 0.24, 1.38)):
        bpy.ops.object.text_add(location=(0, 0.035, z), rotation=(math.pi / 2, 0, 0))
        t = bpy.context.active_object
        t.data.body = body
        t.data.size = size
        t.data.extrude = 0.008
        t.data.align_x = "CENTER"
        t.data.align_y = "CENTER"
        bpy.ops.object.convert(target="MESH")
        t = bpy.context.active_object
        t.rotation_euler = (math.pi / 2, 0, math.pi)   # stands up, reads from +Y
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        t.location = (0, 0.04, z)
        bpy.ops.object.transform_apply(location=True)
        t.data.materials.append(mat("ZR_SprayRed"))
        parts.append(t)
    return finish(join(parts, name), col)


# ---------------------------------------------------------------- textures


def save_png(path, rgb, alpha=None):
    """PNG with an optional alpha channel (the shared saver writes opaque images only)."""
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


def textures():
    tile_noise = city.tile_noise
    S = 512
    # faded, peeling advert: big colour fields, a dark band, torn paper showing the grey board
    yy, xx = np.mgrid[0:S, 0:S] / S
    base = np.dstack([0.55 + 0.1 * xx, 0.22 + 0.15 * yy, 0.12 + 0.05 * xx])
    band = ((yy > 0.58) & (yy < 0.78)).astype(np.float32)[..., None]
    circle = (np.hypot(xx - 0.72, yy - 0.35) < 0.2).astype(np.float32)[..., None]
    text = ((np.sin(xx * 90) > 0.2) & (yy > 0.62) & (yy < 0.74) & (xx > 0.1) & (xx < 0.6)).astype(np.float32)[..., None]
    img = base * (1 - band) + np.array([0.08, 0.08, 0.1]) * band
    img = img * (1 - circle) + np.array([0.85, 0.78, 0.5]) * circle
    img = img * (1 - text) + np.array([0.85, 0.85, 0.8]) * text
    torn = (tile_noise(S, 6, 4, 91) > 0.62).astype(np.float32)[..., None]
    fade = 0.55 + 0.35 * tile_noise(S, 4, 3, 92)[..., None]
    img = img * fade * (1 - torn) + np.array([0.3, 0.3, 0.28]) * torn
    save_png(os.path.join(TEX, "ZR_Poster.png"), img)
    # chain link: wire diamonds, one corner cut open
    p = S / 24
    d1 = np.abs(((xx * S + yy * S) % p) - p / 2)
    d2 = np.abs(((xx * S - yy * S) % p) - p / 2)
    wire = np.clip(1.6 - np.minimum(d1, d2) * 0.9, 0, 1) * (np.minimum(d1, d2) < 1.6)
    hole = np.hypot(xx - 0.8, yy - 0.25) < 0.12
    alpha = np.where(hole, 0.0, wire)
    save_png(os.path.join(TEX, "ZR_ChainLink.png"), np.dstack([np.full((S, S), 0.7)] * 3), alpha)
    # camouflage net: leafy strips of olive and brown with holes between them
    leaf = tile_noise(S, 10, 3, 93)
    tone = tile_noise(S, 6, 3, 94)
    col = np.dstack([0.25 + 0.15 * tone, 0.28 + 0.08 * tone, 0.14 + 0.04 * tone])
    save_png(os.path.join(TEX, "ZR_CamoNet.png"), col, (leaf > 0.3).astype(np.float32))   # mostly cover, small holes


# ---------------------------------------------------------------- main


def main():
    reset()
    os.makedirs(OUT, exist_ok=True)
    street = collection("Street")
    outpost = collection("Outpost")
    props = [
        hydrant(street), trash_bin(street), bench(street), bus_shelter(street),
        news_box(street), news_box(street, "ZR_NewsBox_Red", "ZR_FadedPaint_Red", 88),
        street_sign(street), stop_sign(street), billboard(street), chain_fence(street), power_pole(street), trash_bags(street),
        container(outpost, "ZR_Container_Red", "ZR_ContainerRed", 101), container(outpost, "ZR_Container_Blue", "ZR_ContainerBlue", 102),
        container(outpost, "ZR_Container_Olive", "ZR_ArmyGreen", 103), military_truck(outpost), jeep(outpost),
        guard_booth(outpost), boom_barrier(outpost), camo_net(outpost), haven_sign(outpost),
    ]
    x = 0.0
    for o in props:
        o.location.x = x + o.dimensions.x / 2
        x += o.dimensions.x + 2.0
    report = []
    for o in props:
        loc = o.location.copy()
        o.location = (0, 0, 0)
        report.append(f"{o.name}: {export(o)} tris, {o.dimensions.x:.1f} x {o.dimensions.y:.1f} x {o.dimensions.z:.1f} m")
        o.location = loc
    textures()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(_HERE, "StreetProps.blend"))
    print("ZR_PROPS_DONE")
    for line in report:
        print("ZR_PROP " + line)


main()
