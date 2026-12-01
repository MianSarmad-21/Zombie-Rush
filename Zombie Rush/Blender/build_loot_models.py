"""Zombie Rush loot models (2026-11-28): the supply crate (loot chest) and the three ammo cans, modelled from scratch.

Run inside Blender (live, via MCP) step by step:
    exec(open(r"<project>/Blender/build_loot_models.py").read(), {"__name__": "loot"})
    build_all()                 # models + bake sources in scene "ZR_Loot"
    bake_model("chest")         # bake + export one model ("chest", "ammo_9mm", "ammo_rifle", "ammo_shotgun")
or headless: blender -b --factory-startup -P Blender/build_loot_models.py -- all

Each model is low-poly hard-surface geometry (bevelled, sharp edges split) with one texture set baked in Cycles:
  <name>.png         albedo: olive paint with worn edges, grime at the bottom, stencils and marking tape (decal meshes
                     baked "selected to active"), times baked ambient occlusion;
  <name>_Normal.png  tangent normals: rounded edges (Bevel node) and small dents (noise bump).
Exports to Assets/Models/2026-11-28_Loot/:
  ZR_SupplyCrate.fbx  ChestBody (pivot at the ground centre), ChestLid (pivot ON THE HINGE axis, open about local X),
                      ChestLock (padlock, pivot at the top of its shackle). Front of the crate faces -Y in Blender.
  ZR_AmmoCan_9mm.fbx / ZR_AmmoCan_Rifle.fbx / ZR_AmmoCan_Shotgun.fbx  one mesh each, standing on the origin.
Metres, Z up in Blender.
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"C:\Mian Sarmad\Unity\Zombie-Rush\Zombie Rush\Blender"
PROJECT = os.path.dirname(HERE)
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-11-28_Loot")
FONT = os.path.join(PROJECT, "Assets", "UI", "Fonts", "BebasNeue-Regular.ttf")
SCENE = "ZR_Loot"

# ---------------------------------------------------------------- look (linear colours)
OLIVE = (0.055, 0.068, 0.022)
OLIVE_DARK = (0.038, 0.046, 0.016)
TAN = (0.20, 0.15, 0.075)
STEEL = (0.30, 0.29, 0.27)
GUNMETAL = (0.035, 0.036, 0.038)
BRASS = (0.45, 0.30, 0.08)
INSIDE = (0.012, 0.014, 0.008)
STENCIL = (0.62, 0.60, 0.52)
YELLOW = (0.70, 0.45, 0.02)
RED = (0.40, 0.03, 0.02)

MODELS = {
    "chest": dict(file="ZR_SupplyCrate", tex=1024),
    "ammo_9mm": dict(file="ZR_AmmoCan_9mm", tex=512, size=(0.20, 0.095, 0.13), paint=OLIVE, band=YELLOW, label="9MM", sub="PISTOL  50 RDS"),
    "ammo_rifle": dict(file="ZR_AmmoCan_Rifle", tex=512, size=(0.29, 0.125, 0.18), paint=OLIVE_DARK, band=YELLOW, label="5.56", sub="RIFLE  120 RDS"),
    "ammo_shotgun": dict(file="ZR_AmmoCan_Shotgun", tex=512, size=(0.23, 0.11, 0.15), paint=TAN, band=RED, label="12 GA", sub="BUCKSHOT  25 SHELLS"),
}


def log(*a):
    print("[loot]", *a, flush=True)


# ---------------------------------------------------------------- scene

def scene():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    if bpy.context.window is not None:
        bpy.context.window.scene = sc
    sc.render.engine = "CYCLES"
    sc.cycles.device = "GPU"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = kind
                prefs.refresh_devices()
                for d in prefs.devices: d.use = d.type == kind
                break
            except TypeError:
                continue
    except KeyError:
        sc.cycles.device = "CPU"
    sc.unit_settings.system = "METRIC"
    for c in sc.collection.children:   # a hidden collection drops out of the depsgraph and edit mode
        c.hide_viewport = False
        c.hide_render = False
    return sc


def coll(name):
    sc = bpy.data.scenes[SCENE]
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        sc.collection.children.link(c)
    return c


def clear_model(key):
    for suffix in ("_low", "_high"):
        c = bpy.data.collections.get(key + suffix)
        if c is None: continue
        for o in list(c.objects): bpy.data.objects.remove(o, do_unlink=True)


# ---------------------------------------------------------------- materials (bake sources)

def node(nt, kind, loc=(0, 0), **props):
    n = nt.nodes.new(kind)
    n.location = loc
    for k, v in props.items(): setattr(n, k, v)
    return n


def sock(sockets, name, kind=None):
    for s in sockets:
        if s.name == name and (kind is None or s.type == kind) and s.enabled: return s
    for s in sockets:
        if s.name == name and (kind is None or s.type == kind): return s
    raise KeyError(name)


def mix_rgb(nt, fac, a, b, loc=(0, 0), blend="MIX"):
    m = node(nt, "ShaderNodeMix", loc, data_type="RGBA", blend_type=blend)
    nt.links.new(fac, sock(m.inputs, "Factor", "VALUE"))
    for name, v in (("A", a), ("B", b)):
        s = sock(m.inputs, name, "RGBA")
        if isinstance(v, tuple): s.default_value = (*v, 1)
        else: nt.links.new(v, s)
    return sock(m.outputs, "Result", "RGBA")


def ramp(nt, src, stops, loc=(0, 0)):
    r = node(nt, "ShaderNodeValToRGB", loc)
    els = r.color_ramp.elements
    els[0].position, els[0].color = stops[0][0], (stops[0][1],) * 3 + (1,)
    els[1].position, els[1].color = stops[1][0], (stops[1][1],) * 3 + (1,)
    nt.links.new(src, r.inputs["Fac"])
    return r.outputs["Color"]


def noise(nt, scale, detail=6, rough=0.6, loc=(0, 0), coords=None):
    n = node(nt, "ShaderNodeTexNoise", loc)
    n.inputs["Scale"].default_value = scale
    n.inputs["Detail"].default_value = detail
    n.inputs["Roughness"].default_value = rough
    if coords is not None: nt.links.new(coords, n.inputs["Vector"])
    return n.outputs["Fac"]


def painted(name, color, wear=0.55, grime=0.6, metal=STEEL, bevel=0.006):
    """Painted steel: colour variation, worn edges to bare metal, grime low down, rounded edges and dents in the normal."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (900, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (600, 0))
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tc = node(nt, "ShaderNodeTexCoord", (-1200, 0)).outputs["Object"]

    # paint with large blotches and fine speckle
    blot = ramp(nt, noise(nt, 2.0, 3, 0.45, (-1000, 300), tc), ((0.3, 0.0), (0.75, 1.0)), (-800, 300))
    base = mix_rgb(nt, blot, color, tuple(c * 1.12 for c in color), (-600, 300))
    speck = ramp(nt, noise(nt, 220.0, 2, 0.5, (-1000, 150), tc), ((0.55, 0.0), (0.8, 1.0)), (-800, 150))
    base = mix_rgb(nt, speck, base, tuple(c * 0.85 for c in color), (-400, 300))

    # worn edges: convex edges (pointiness) broken up by noise show the steel
    # edge mask: where a rounded-edge normal (Bevel node) leans away from the true normal
    geo = node(nt, "ShaderNodeNewGeometry", (-1000, -50))
    ebev = node(nt, "ShaderNodeBevel", (-1200, -50))
    ebev.inputs["Radius"].default_value = bevel * 1.5
    dot = node(nt, "ShaderNodeVectorMath", (-1000, 50), operation="DOT_PRODUCT")
    nt.links.new(ebev.outputs["Normal"], dot.inputs[0]); nt.links.new(geo.outputs["Normal"], dot.inputs[1])
    lean = node(nt, "ShaderNodeMath", (-900, 50), operation="SUBTRACT")
    lean.inputs[0].default_value = 1.0
    nt.links.new(dot.outputs["Value"], lean.inputs[1])
    edge = ramp(nt, lean.outputs[0], ((0.01, 0.0), (0.08, 1.0)), (-800, -50))
    breakup = ramp(nt, noise(nt, 25.0, 8, 0.65, (-1000, -200), tc), ((0.42, 0.0), (0.58, 1.0)), (-800, -200))
    mul = node(nt, "ShaderNodeMath", (-600, -100), operation="MULTIPLY")
    nt.links.new(edge, mul.inputs[0]); nt.links.new(breakup, mul.inputs[1])
    wearf = node(nt, "ShaderNodeMath", (-450, -100), operation="MULTIPLY")
    nt.links.new(mul.outputs[0], wearf.inputs[0]); wearf.inputs[1].default_value = wear
    base = mix_rgb(nt, wearf.outputs[0], base, metal, (-200, 200))

    # grime: dark brown towards the ground and in noisy streaks
    sep = node(nt, "ShaderNodeSeparateXYZ", (-1000, -400))
    nt.links.new(tc, sep.inputs["Vector"])
    low = ramp(nt, sep.outputs["Z"], ((0.0, 1.0), (0.09, 0.0)), (-800, -400))
    streak_tc = node(nt, "ShaderNodeMapping", (-1000, -600))
    streak_tc.inputs["Scale"].default_value = (40.0, 40.0, 1.5)
    nt.links.new(tc, streak_tc.inputs["Vector"])
    streak = ramp(nt, noise(nt, 2.0, 3, 0.5, (-800, -600), streak_tc.outputs["Vector"]), ((0.6, 0.0), (0.85, 0.35)), (-600, -600))
    # rain streaks only run down the sides, never across the tops
    nsep = node(nt, "ShaderNodeSeparateXYZ", (-1000, -800))
    nt.links.new(geo.outputs["Normal"], nsep.inputs["Vector"])
    nabs = node(nt, "ShaderNodeMath", (-800, -800), operation="ABSOLUTE")
    nt.links.new(nsep.outputs["Z"], nabs.inputs[0])
    side = node(nt, "ShaderNodeMath", (-650, -800), operation="SUBTRACT")
    side.inputs[0].default_value = 1.0
    nt.links.new(nabs.outputs[0], side.inputs[1])
    sstreak = node(nt, "ShaderNodeMath", (-500, -650), operation="MULTIPLY")
    nt.links.new(streak, sstreak.inputs[0]); nt.links.new(side.outputs[0], sstreak.inputs[1])
    gr = node(nt, "ShaderNodeMath", (-450, -450), operation="MAXIMUM")
    nt.links.new(low, gr.inputs[0]); nt.links.new(sstreak.outputs[0], gr.inputs[1])
    grf = node(nt, "ShaderNodeMath", (-300, -450), operation="MULTIPLY")
    nt.links.new(gr.outputs[0], grf.inputs[0]); grf.inputs[1].default_value = grime
    base = mix_rgb(nt, grf.outputs[0], base, (0.025, 0.018, 0.01), (0, 100))
    nt.links.new(base, bsdf.inputs["Base Color"])

    # normal: rounded edges + small dents
    bev = node(nt, "ShaderNodeBevel", (200, -300))
    bev.inputs["Radius"].default_value = bevel
    bump = node(nt, "ShaderNodeBump", (400, -300))
    bump.inputs["Strength"].default_value = 0.35
    bump.inputs["Distance"].default_value = 0.0015   # metres: shallow dents (the default 1 m reads as camouflage blotches)
    nt.links.new(noise(nt, 18.0, 4, 0.5, (200, -500), tc), bump.inputs["Height"])
    nt.links.new(bev.outputs["Normal"], bump.inputs["Normal"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def flat(name, color, bevel=0.003):
    """A plain colour (inside of the crate, stencil and tape decals) with rounded edges."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (600, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (300, 0))
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tc = node(nt, "ShaderNodeTexCoord", (-600, 0)).outputs["Object"]
    var = ramp(nt, noise(nt, 30.0, 5, 0.6, (-400, 100), tc), ((0.3, 0.0), (0.8, 1.0)), (-200, 100))
    nt.links.new(mix_rgb(nt, var, color, tuple(c * 0.75 for c in color), (0, 100)), bsdf.inputs["Base Color"])
    bev = node(nt, "ShaderNodeBevel", (0, -200))
    bev.inputs["Radius"].default_value = bevel
    nt.links.new(bev.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def decal_mat(name, color, under):
    """Stencil paint: `color`, worn through to `under` (the paint it sits on) in a noisy pattern."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (600, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (300, 0))
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    tc = node(nt, "ShaderNodeTexCoord", (-600, 0)).outputs["Object"]
    worn = ramp(nt, noise(nt, 40.0, 8, 0.7, (-400, 0), tc), ((0.6, 0.0), (0.68, 1.0)), (-200, 0))
    nt.links.new(mix_rgb(nt, worn, color, under, (0, 0)), bsdf.inputs["Base Color"])
    return m


# ---------------------------------------------------------------- geometry helpers

def obj_from_bm(bm, name, material, collection):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    collection.objects.link(o)
    o.data.materials.append(material)
    return o


def box(name, size, loc, material, collection, bevel=0.004, segments=2, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    o = obj_from_bm(bm, name, material, collection)
    o.location = loc
    o.rotation_euler = rot
    if bevel > 0: add_bevel(o, bevel, segments)
    return o


def cyl(name, r, depth, loc, material, collection, axis="Z", verts=12, bevel=0.0, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=verts, radius1=r, radius2=r, depth=depth)
    o = obj_from_bm(bm, name, material, collection)
    o.location = loc
    if rot is not None: o.rotation_euler = rot
    elif axis == "X": o.rotation_euler = (0, math.pi / 2, 0)
    elif axis == "Y": o.rotation_euler = (math.pi / 2, 0, 0)
    if bevel > 0: add_bevel(o, bevel, 1)
    return o


def torus(name, R, r, loc, material, collection, rot=(0, 0, 0), major=16, minor=6, arc=1.0):
    """A ring (arc < 1 keeps that share of it, from the top round: an open U for a shackle or handle)."""
    bm = bmesh.new()
    for i in range(major + 1 if arc < 1 else major):
        a = (i / major) * 2 * math.pi * arc + ((math.pi / 2 - math.pi * arc) if arc < 1 else 0)   # arc < 1: centred on the top (+Z)
        c = Vector((math.cos(a) * R, 0, math.sin(a) * R))
        out = Vector((math.cos(a), 0, math.sin(a)))
        for j in range(minor):
            b = j / minor * 2 * math.pi
            bm.verts.new(c + out * math.cos(b) * r + Vector((0, 1, 0)) * math.sin(b) * r)
    bm.verts.ensure_lookup_table()
    rings = major + 1 if arc < 1 else major
    for i in range(rings if arc >= 1 else rings - 1):
        for j in range(minor):
            i2 = (i + 1) % rings
            v = [bm.verts[i * minor + j], bm.verts[i * minor + (j + 1) % minor],
                 bm.verts[i2 * minor + (j + 1) % minor], bm.verts[i2 * minor + j]]
            bm.faces.new(v)
    if arc < 1:   # cap the two ends
        bm.faces.new([bm.verts[j] for j in range(minor)][::-1])
        bm.faces.new([bm.verts[(rings - 1) * minor + j] for j in range(minor)])
    o = obj_from_bm(bm, name, material, collection)
    o.location = loc
    o.rotation_euler = rot
    return o


def add_bevel(o, width, segments=2):
    mod = o.modifiers.new("Bevel", "BEVEL")
    mod.width = width
    mod.segments = segments
    mod.limit_method = "ANGLE"
    mod.angle_limit = math.radians(35)
    mod.miter_outer = "MITER_ARC"
    return mod


def hollow_box(name, size, base_z, wall, depth, material, inside_mat, collection, open_side="TOP", bevel=0.006):
    """A box open on its top (or bottom) with walls `wall` thick and a cavity `depth` deep; the cavity faces get
    `inside_mat` (material slot 1)."""
    sx, sy, sz = size
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector((0, 0, base_z + sz / 2)), verts=bm.verts)
    bm.faces.ensure_lookup_table()
    want = 1 if open_side == "TOP" else -1
    face = max(bm.faces, key=lambda f: f.normal.z * want)
    inset = bmesh.ops.inset_region(bm, faces=[face], thickness=wall, depth=0)
    bmesh.ops.translate(bm, vec=Vector((0, 0, -depth * want)), verts=face.verts)
    # the inset ring's side faces become the cavity walls: everything strictly inside the walls
    for f in bm.faces:   # strictly inside the outer box on every axis: a cavity wall, floor or ceiling
        c = f.calc_center_median()
        inner = abs(c.x) < sx / 2 - 1e-4 and abs(c.y) < sy / 2 - 1e-4 and base_z + 1e-4 < c.z < base_z + sz - 1e-4
        f.material_index = 1 if inner else 0
    o = obj_from_bm(bm, name, material, collection)
    o.data.materials.append(inside_mat)
    add_bevel(o, bevel, 2)
    return o


def text_decal(name, text, size, loc, rot, material, collection, width=None):
    """Flat stencil text as a mesh lying in its local XY plane (faces +Z), placed at `loc` with `rot`."""
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = text
    font = bpy.data.fonts.get("BebasNeue-Regular") or (bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None)
    if font is not None: cu.font = font
    cu.size = size
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    cu.space_character = 1.05
    tmp = bpy.data.objects.new(name + "_txt", cu)
    collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    if width is not None:   # squeeze to fit a width
        xs = [v.co.x for v in me.vertices]
        w = max(xs) - min(xs) if xs else 1
        if w > width:
            for v in me.vertices: v.co.x *= width / w
    o = bpy.data.objects.new(name, me)
    collection.objects.link(o)
    o.data.materials.append(material)
    o.location = loc
    o.rotation_euler = rot
    return o


def plane_decal(name, size, loc, rot, material, collection):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=0.5)
    bmesh.ops.scale(bm, vec=Vector((size[0], size[1], 1)), verts=bm.verts)
    o = obj_from_bm(bm, name, material, collection)
    o.location = loc
    o.rotation_euler = rot
    return o


FRONT = (math.pi / 2, 0, 0)          # decal plane facing -Y (the front)
BACK = (math.pi / 2, 0, math.pi)     # facing +Y
TOP = (0, 0, 0)                      # facing +Z
SIDE_POS_X = (math.pi / 2, 0, math.pi / 2)
SIDE_NEG_X = (math.pi / 2, 0, -math.pi / 2)


# ---------------------------------------------------------------- the supply crate

L, D = 0.80, 0.46          # length (X), depth (Y)
BODY_H, LID_H = 0.30, 0.14  # body top at SKID + BODY_H
SKID = 0.035
TOP_Z = SKID + BODY_H
HINGE = Vector((0, D / 2 + 0.012, TOP_Z))


def build_chest():
    clear_model("chest")
    hi = coll("chest_high")
    paint = painted("ZR_Crate_Paint", OLIVE)
    metal = painted("ZR_Crate_Metal", GUNMETAL, wear=0.45, grime=0.3, metal=STEEL, bevel=0.004)
    inside = flat("ZR_Crate_Inside", INSIDE)
    brass = painted("ZR_Crate_Brass", BRASS, wear=0.6, grime=0.5, metal=(0.7, 0.55, 0.25), bevel=0.003)
    stencil = decal_mat("ZR_Crate_Stencil", STENCIL, OLIVE)
    tape = decal_mat("ZR_Crate_Tape", YELLOW, OLIVE)

    body, lid, lock = [], [], []
    # --- body shell (hollow), skids, ribs, corner guards, handles, latches, staple
    body.append(hollow_box("B_Shell", (L, D, BODY_H), SKID, 0.022, BODY_H - 0.04, paint, inside, hi, "TOP", 0.008))
    for y in (-0.14, 0.14):
        body.append(box(f"B_Skid{y}", (L - 0.04, 0.07, SKID), (0, y, SKID / 2), metal, hi, 0.006))
    for z in (SKID + 0.085, SKID + 0.205):
        body.append(box(f"B_RibF{z}", (L - 0.14, 0.008, 0.024), (0, -D / 2 - 0.004, z), paint, hi, 0.003))
        body.append(box(f"B_RibB{z}", (L - 0.14, 0.008, 0.024), (0, D / 2 + 0.004, z), paint, hi, 0.003))
        body.append(box(f"B_RibL{z}", (0.008, D - 0.14, 0.024), (-L / 2 - 0.004, 0, z), paint, hi, 0.003))
        body.append(box(f"B_RibR{z}", (0.008, D - 0.14, 0.024), (L / 2 + 0.004, 0, z), paint, hi, 0.003))
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (L / 2 - 0.03), sy * (D / 2 - 0.03)
            body.append(box(f"B_GuardX{sx}{sy}", (0.07, 0.006, BODY_H - 0.01), (cx, sy * (D / 2 + 0.003), SKID + BODY_H / 2), metal, hi, 0.002))
            body.append(box(f"B_GuardY{sx}{sy}", (0.006, 0.07, BODY_H - 0.01), (sx * (L / 2 + 0.003), cy, SKID + BODY_H / 2), metal, hi, 0.002))
            for k, z in enumerate((SKID + 0.03, SKID + BODY_H / 2, SKID + BODY_H - 0.03)):
                body.append(cyl(f"B_RivX{sx}{sy}{k}", 0.006, 0.006, (cx, sy * (D / 2 + 0.007), z), metal, hi, axis="Y", verts=8))
                body.append(cyl(f"B_RivY{sx}{sy}{k}", 0.006, 0.006, (sx * (L / 2 + 0.007), cy, z), metal, hi, axis="X", verts=8))
        # side handles: two mounts and a bent bar
        hx = sx * (L / 2 + 0.008)
        for y in (-0.075, 0.075):
            body.append(box(f"B_HandleMount{sx}{y}", (0.016, 0.03, 0.04), (hx, y, TOP_Z - 0.06), metal, hi, 0.003))
        # hangs down (X 180 turns the U over, Z 90 stands it along the side)
        body.append(torus(f"B_Handle{sx}", 0.075, 0.009, (hx + sx * 0.012, 0, TOP_Z - 0.06), metal, hi,
                          rot=(math.pi, 0, math.pi / 2), arc=0.5, major=12, minor=6))
        # front draw latches (lever on the body, keeper on the lid)
        lx = sx * 0.25
        body.append(box(f"B_LatchPlate{sx}", (0.06, 0.006, 0.05), (lx, -D / 2 - 0.004, TOP_Z - 0.035), metal, hi, 0.002))
        body.append(box(f"B_LatchLever{sx}", (0.045, 0.01, 0.06), (lx, -D / 2 - 0.011, TOP_Z - 0.028), metal, hi, 0.003,
                        rot=(math.radians(-8), 0, 0)))
        lid.append(box(f"L_Keeper{sx}", (0.04, 0.012, 0.02), (lx, -D / 2 - 0.011, TOP_Z + 0.012), metal, hi, 0.002))
        # hinge barrels and leaves at the back
        hx2 = sx * 0.24
        body.append(box(f"B_HingeLeaf{sx}", (0.09, 0.005, 0.05), (hx2, D / 2 + 0.004, TOP_Z - 0.028), metal, hi, 0.002))
        body.append(cyl(f"B_Hinge{sx}", 0.011, 0.09, (hx2, HINGE.y, HINGE.z), metal, hi, axis="X", verts=10))
        lid.append(box(f"L_HingeLeaf{sx}", (0.09, 0.005, 0.05), (hx2, D / 2 + 0.006, TOP_Z + 0.03), metal, hi, 0.002))
    # staple the padlock hangs on
    body.append(box("B_StaplePlate", (0.07, 0.006, 0.06), (0, -D / 2 - 0.004, TOP_Z - 0.045), metal, hi, 0.002))
    # a U loop standing out of the plate towards the front
    body.append(torus("B_Staple", 0.014, 0.004, (0, -D / 2 - 0.007, TOP_Z - 0.04), metal, hi, rot=(math.pi / 2, 0, 0), arc=0.5, major=8, minor=5))

    # --- lid: hollow underneath, raised top panel, rim band, corner caps, hasp flap, carry handle
    lid.append(hollow_box("L_Shell", (L + 0.012, D + 0.012, LID_H), TOP_Z, 0.022, LID_H - 0.03, paint, inside, hi, "BOTTOM", 0.01))
    lid.append(box("L_Panel", (L - 0.16, D - 0.16, 0.014), (0, 0, TOP_Z + LID_H + 0.005), paint, hi, 0.006))
    lid.append(box("L_RimF", (L + 0.012, 0.008, 0.03), (0, -D / 2 - 0.01, TOP_Z + 0.018), paint, hi, 0.003))
    lid.append(box("L_RimB", (L + 0.012, 0.008, 0.03), (0, D / 2 + 0.01, TOP_Z + 0.018), paint, hi, 0.003))
    for sx in (-1, 1):
        lid.append(box(f"L_Rim{sx}", (0.008, D + 0.012, 0.03), (sx * (L / 2 + 0.01), 0, TOP_Z + 0.018), paint, hi, 0.003))
        for sy in (-1, 1):
            lid.append(box(f"L_Cap{sx}{sy}", (0.075, 0.075, 0.04), (sx * (L / 2 - 0.03), sy * (D / 2 - 0.03), TOP_Z + LID_H - 0.012), metal, hi, 0.008))
        lid.append(box(f"L_HandleMount{sx}", (0.03, 0.03, 0.02), (sx * 0.12, 0.0, TOP_Z + LID_H + 0.012), metal, hi, 0.004))
    lid.append(cyl("L_HandleBar", 0.009, 0.24, (0, -0.025, TOP_Z + LID_H + 0.02), metal, hi, axis="X", verts=8))
    lid.append(box("L_HandleArmL", (0.012, 0.035, 0.012), (-0.12, -0.012, TOP_Z + LID_H + 0.02), metal, hi, 0.002))
    lid.append(box("L_HandleArmR", (0.012, 0.035, 0.012), (0.12, -0.012, TOP_Z + LID_H + 0.02), metal, hi, 0.002))
    lid.append(box("L_Hasp", (0.05, 0.006, 0.085), (0, -D / 2 - 0.016, TOP_Z - 0.01), metal, hi, 0.002))

    # --- padlock: brass body, steel shackle (pivot at the shackle top, set below)
    lk_top = Vector((0, -D / 2 - 0.02, TOP_Z - 0.03))
    sh = lk_top + Vector((0, 0, -0.0235))          # shackle centre: its top touches the pivot
    lock.append(torus("K_Shackle", 0.019, 0.0045, sh, metal, hi, arc=0.5, major=10, minor=6))
    lock.append(box("K_Body", (0.06, 0.026, 0.055), sh + Vector((0, 0, -0.022)), brass, hi, 0.008))
    lock.append(cyl("K_Keyhole", 0.006, 0.004, sh + Vector((0, -0.0135, -0.03)), metal, hi, axis="Y", verts=8))

    # --- decals (baked into the albedo only)
    dec = []
    dec.append(text_decal("D_Supply", "SUPPLY", 0.085, (0, -D / 2 - 0.0012, SKID + 0.145), FRONT, stencil, hi, width=L - 0.32))
    dec.append(text_decal("D_Code", "ZR-07  //  QUARANTINE SECTOR", 0.022, (0, -D / 2 - 0.0012, SKID + 0.04), FRONT, stencil, hi, width=L - 0.3))
    dec.append(text_decal("D_LidTop", "Z.R. SUPPLY", 0.06, (0, 0.07, TOP_Z + LID_H + 0.0133), TOP, stencil, hi, width=L - 0.36))
    for x in (-0.29, 0.29):
        dec.append(plane_decal(f"D_Tape{x}", (0.05, D - 0.16), (x, 0, TOP_Z + LID_H + 0.0133), TOP, tape, hi))
    dec.append(text_decal("D_BackText", "HANDLE WITH CARE", 0.04, (0, D / 2 + 0.0012, SKID + 0.145), BACK, stencil, hi, width=L - 0.32))
    for sx, rot in ((-1, SIDE_NEG_X), (1, SIDE_POS_X)):
        dec.append(text_decal(f"D_Side{sx}", "07", 0.07, (sx * (L / 2 + 0.0012), 0, SKID + 0.145), rot, stencil, hi))

    groups = {"ChestBody": body, "ChestLid": lid, "ChestLock": lock}
    decals = {"ChestBody": [d for d in dec if d.name in ("D_Supply", "D_Code", "D_BackText") or d.name.startswith("D_Side")],
              "ChestLid": [d for d in dec if d.name.startswith("D_LidTop") or d.name.startswith("D_Tape")],
              "ChestLock": []}
    pivots = {"ChestBody": Vector((0, 0, 0)), "ChestLid": HINGE.copy(), "ChestLock": lk_top}
    return make_lows("chest", groups, decals, pivots)


# ---------------------------------------------------------------- ammo cans

def build_ammo(key):
    clear_model(key)
    spec = MODELS[key]
    hi = coll(key + "_high")
    sx, sy, sz = spec["size"]
    paint = painted(f"ZR_{key}_Paint", spec["paint"], wear=0.6, grime=0.5)
    metal = painted("ZR_Can_Metal", GUNMETAL, wear=0.45, grime=0.3, metal=STEEL, bevel=0.003)
    stencil = decal_mat(f"ZR_{key}_Stencil", STENCIL, spec["paint"])
    band = decal_mat(f"ZR_{key}_Band", spec["band"], spec["paint"])
    lid_h = 0.03
    parts = []
    body = box("C_Body", (sx, sy, sz - lid_h), (0, 0, (sz - lid_h) / 2), paint, hi, 0.006)
    parts.append(body)
    # stamped panels on the long sides
    for s in (-1, 1):
        parts.append(box(f"C_Panel{s}", (sx * 0.72, 0.004, (sz - lid_h) * 0.62), (0, s * (sy / 2 + 0.0015), (sz - lid_h) * 0.47), paint, hi, 0.004))
    parts.append(box("C_Lid", (sx + 0.008, sy + 0.008, lid_h), (0, 0, sz - lid_h / 2), paint, hi, 0.006))
    parts.append(box("C_Gasket", (sx + 0.002, sy + 0.002, 0.006), (0, 0, sz - lid_h - 0.002), metal, hi, 0.001))
    # carry handle folded flat on the lid
    for x in (-sx * 0.28, sx * 0.28):
        parts.append(box(f"C_HMount{x}", (0.018, 0.022, 0.012), (x, 0, sz + 0.005), metal, hi, 0.002))
    parts.append(cyl("C_HBar", 0.006, sx * 0.5, (0, -sy * 0.18, sz + 0.008), metal, hi, axis="X", verts=8))
    for x in (-sx * 0.25, sx * 0.25):
        parts.append(box(f"C_HArm{x}", (0.008, sy * 0.2, 0.008), (x, -sy * 0.09, sz + 0.008), metal, hi, 0.001))
    # latch lever on +X, hinge on -X
    parts.append(box("C_Latch", (0.008, sy * 0.55, lid_h + 0.03), (sx / 2 + 0.006, 0, sz - lid_h / 2 - 0.01), metal, hi, 0.003))
    parts.append(cyl("C_LatchPin", 0.005, sy * 0.6, (sx / 2 + 0.008, 0, sz - lid_h - 0.02), metal, hi, axis="Y", verts=8))
    parts.append(cyl("C_Hinge", 0.006, sy * 0.7, (-sx / 2 - 0.006, 0, sz - lid_h), metal, hi, axis="Y", verts=8))

    dec = []
    for s, rot in ((-1, FRONT), (1, BACK)):
        y = s * (sy / 2 + 0.0035 + 0.0008)
        dec.append(plane_decal(f"D_Band{s}", (sx * 0.72, (sz - lid_h) * 0.18), (0, y, (sz - lid_h) * 0.66), rot, band, hi))
        dec.append(text_decal(f"D_Label{s}", spec["label"], (sz - lid_h) * 0.36, (0, y, (sz - lid_h) * 0.42), rot, stencil, hi, width=sx * 0.6))
        dec.append(text_decal(f"D_Sub{s}", spec["sub"], (sz - lid_h) * 0.09, (0, y, (sz - lid_h) * 0.22), rot, stencil, hi, width=sx * 0.62))
    dec.append(text_decal("D_Top", spec["label"], sy * 0.35, (0, sy * 0.2, sz + 0.0008), TOP, stencil, hi, width=sx * 0.4))
    return make_lows(key, {spec["file"]: parts}, {spec["file"]: dec}, {spec["file"]: Vector((0, 0, 0))})


# ---------------------------------------------------------------- low poly + UVs + bake

def make_lows(key, groups, decals, pivots):
    """For each group: a joined, modifier-applied copy (the low poly that gets exported), unwrapped together into
    one UV atlas, with a bake material holding the target images. The parts stay as the bake source."""
    lo = coll(key + "_low")
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    lows = []
    for name, parts in groups.items():
        bm = bmesh.new()
        for p in parts:
            me = bpy.data.meshes.new_from_object(p.evaluated_get(dg))
            me.transform(p.matrix_world)
            bm.from_mesh(me)
            bpy.data.meshes.remove(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.translate(bm, vec=-pivots[name], verts=bm.verts)
        # smooth shading split at hard edges
        for f in bm.faces: f.smooth = True
        for e in bm.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(40): e.smooth = False
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new(name, me)
        lo.objects.link(o)
        o.location = pivots[name]
        lows.append(o)
        o["decals"] = ",".join(d.name for d in decals[name])
        o["parts"] = ",".join(p.name for p in parts)
    unwrap(lows)
    spec = MODELS[key]
    albedo = image(spec["file"], spec["tex"], False)
    normal = image(spec["file"] + "_Normal", spec["tex"], True)
    ao = image(spec["file"] + "_AO", spec["tex"], False)
    mat = bake_material(spec["file"], albedo, normal, ao)
    for o in lows:
        o.data.materials.clear()
        o.data.materials.append(mat)
    log(key, "lows", [(o.name, len(o.data.polygons), tris(o)) for o in lows])
    return lows


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def unwrap(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, area_weight=0.0, scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(margin=0.006, rotate=True)
    except Exception as e:
        log("pack failed", e)
    bpy.ops.object.mode_set(mode="OBJECT")


def image(name, size, non_color):
    img = bpy.data.images.get(name)
    if img is not None and (img.size[0] != size): bpy.data.images.remove(img); img = None
    if img is None:
        img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
    img.generated_color = (0.5, 0.5, 1, 1) if non_color else (0, 0, 0, 1)
    return img


def bake_material(name, albedo, normal, ao):
    m = bpy.data.materials.get(name + "_Baked") or bpy.data.materials.new(name + "_Baked")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (600, 0))
    bsdf = node(nt, "ShaderNodeBsdfPrincipled", (300, 0))
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    bsdf.inputs["Roughness"].default_value = 0.6
    ta = node(nt, "ShaderNodeTexImage", (-300, 200), image=albedo, name="albedo")
    tn = node(nt, "ShaderNodeTexImage", (-300, -100), image=normal, name="normal")
    tao = node(nt, "ShaderNodeTexImage", (-300, -400), image=ao, name="ao")
    nm = node(nt, "ShaderNodeNormalMap", (0, -100))
    nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def fill(img, rgba):
    img.pixels.foreach_set(np.tile(np.array(rgba, dtype=np.float32), img.size[0] * img.size[1]))


def set_active_image(mat, which):
    for n in mat.node_tree.nodes: n.select = False
    n = mat.node_tree.nodes[which]
    n.select = True
    mat.node_tree.nodes.active = n


def bake_model(key):
    sc = scene()
    spec = MODELS[key]
    lo = bpy.data.collections[key + "_low"]
    hi = bpy.data.collections[key + "_high"]
    lows = list(lo.objects)
    mat = lows[0].data.materials[0]
    # isolate this model
    for c in sc.collection.children:
        c.hide_render = c not in (lo, hi)
        c.hide_viewport = c not in (lo, hi)
    sc.render.bake.margin = 6
    sc.render.bake.use_clear = False

    # 1. albedo + normal: selected (parts + decals) to active (low), one low at a time into the shared images
    for kind, which, samples in (("DIFFUSE", "albedo", 8), ("NORMAL", "normal", 8)):
        fill(mat.node_tree.nodes[which].image, (0.5, 0.5, 1.0, 1.0) if kind == "NORMAL" else (0.0, 0.0, 0.0, 1.0))
        set_active_image(mat, which)
        sc.cycles.samples = samples
        for low in lows:
            src = [bpy.data.objects[n] for n in (low["parts"] + "," + low["decals"]).split(",") if n]
            bpy.ops.object.select_all(action="DESELECT")
            for s in src: s.hide_render = False; s.select_set(True)
            low.select_set(True)
            bpy.context.view_layer.objects.active = low
            kw = dict(type=kind, use_selected_to_active=True, cage_extrusion=0.004, max_ray_distance=0.012, margin=6, use_clear=False)
            if kind == "DIFFUSE": kw["pass_filter"] = {"COLOR"}
            if kind == "NORMAL": kw.update(normal_space="TANGENT")
            bpy.ops.object.bake(**kw)
        log(key, kind, "baked")

    # 2. ambient occlusion on the lows alone (the crate closed: the seam and the cavity darken)
    for o in hi.objects: o.hide_render = True
    set_active_image(mat, "ao")
    fill(mat.node_tree.nodes["ao"].image, (1.0, 1.0, 1.0, 1.0))
    sc.cycles.samples = 48
    sc.world = sc.world or bpy.data.worlds.new("ZR_LootWorld")
    for low in lows:
        bpy.ops.object.select_all(action="DESELECT")
        low.select_set(True)
        bpy.context.view_layer.objects.active = low
        bpy.ops.object.bake(type="AO", margin=6, use_clear=False)
    for o in hi.objects: o.hide_render = False
    log(key, "AO baked")

    # 3. albedo x AO, saved as PNGs
    a = mat.node_tree.nodes["albedo"].image
    o_ = mat.node_tree.nodes["ao"].image
    n = mat.node_tree.nodes["normal"].image
    px = np.empty(len(a.pixels), dtype=np.float32); a.pixels.foreach_get(px)
    ao = np.empty(len(o_.pixels), dtype=np.float32); o_.pixels.foreach_get(ao)
    px = px.reshape(-1, 4); ao = ao.reshape(-1, 4)
    k = 0.5 + 0.5 * ao[:, :1]
    px[:, :3] *= k
    a.pixels.foreach_set(px.ravel())
    os.makedirs(OUT, exist_ok=True)
    for img, fname in ((a, spec["file"] + ".png"), (n, spec["file"] + "_Normal.png")):
        path = os.path.join(OUT, fname)
        img.filepath_raw = path
        img.file_format = "PNG"
        try:
            img.save(filepath=path)
        except TypeError:
            img.save()
    log(key, "saved textures")
    export(lows, spec["file"], turn=math.pi if key == "chest" else 0.0)
    for c in sc.collection.children: c.hide_viewport = False


def export(objs, name, turn=0.0):
    """FBX of `objs`. `turn` spins them about Z for the export only: the crate is modelled facing -Y but the game's
    LootChest expects its front at -Z in Unity (= +Y here), lid hinge at the back."""
    rot = Matrix.Rotation(turn, 4, "Z")
    if turn:
        for o in objs:
            o.data.transform(rot); o.location = rot @ o.location
    try:
        _export(objs, name)
    finally:
        if turn:
            inv = rot.inverted()
            for o in objs:
                o.data.transform(inv); o.location = inv @ o.location


def _export(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="OFF", use_mesh_modifiers=True, path_mode="STRIP",
                             embed_textures=False, add_leaf_bones=False, bake_anim=False, use_tspace=True)
    log("exported", path, [(o.name, tris(o)) for o in objs])


def build_all():
    scene()
    build_chest()
    for key in ("ammo_9mm", "ammo_rifle", "ammo_shotgun"):
        build_ammo(key)


def show(key, part="_low"):
    """Only this model's low (or high) collection visible, for a look."""
    for c in bpy.data.scenes[SCENE].collection.children:
        c.hide_viewport = c.name != key + part
        c.hide_render = c.name != key + part


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    build_all()
    for key in (MODELS if not args or args[0] == "all" else args):
        bake_model(key)
