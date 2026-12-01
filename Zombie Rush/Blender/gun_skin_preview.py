"""Renders the pistol skins (Blender/Skins/<Skin>/) for checking: a side view, a three-quarter view and the
first-person view (the approved RefCam, gloved hands, Idle).

Run (from the project folder):
  blender -b Blender/FP_Pistol2_Source.blend -P Blender/gun_skin_preview.py -- <out_dir> [Skin ...]
  Skin "Original" shows the gun as it is in the game now. The blend file is not saved.
Writes <out_dir>/<Skin>_Side.png, <Skin>_Quarter.png, <Skin>_FP.png
"""
import math
import os
import sys

import bpy
from mathutils import Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SKINS = os.path.join(PROJECT, "Blender", "Skins")
GAME = os.path.join(PROJECT, "Assets", "Models", "2026-11-10_FPArms", "FP_Pistol_Own")
PARTS = {"Object_70": "Frame", "Object_71": "Slide"}
EMISSION_STRENGTH = 3.0

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
NAMES = argv[1:] or ["Original", "DesertCamo", "WornGold", "ToxicGlow"]
os.makedirs(OUT, exist_ok=True)
def log(*a): print("[skinpreview]", *a, flush=True)

sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE"
arm = bpy.data.objects["GLTF_created_0"]
arm.animation_data.action = bpy.data.actions["Idle"]
sc.frame_set(10)
bpy.context.view_layer.update()


def img(path, color):
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    return im


def material(skin, part):
    if skin == "Original":
        alb = f"{GAME}/FP2_Gun{part}_Albedo.png"; ms = f"{GAME}/FP2_Gun{part}_MetalSmooth.png"; em = None
    else:
        d = f"{SKINS}/{skin}/Pistol_{skin}_{part}"
        alb, ms = d + "_Albedo.png", d + "_MetalSmooth.png"
        em = d + "_Emission.png" if os.path.exists(d + "_Emission.png") else None
    m = bpy.data.materials.new(f"Prev_{skin}_{part}"); m.use_nodes = True
    nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = img(alb, True)
    nt.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    tm = nt.nodes.new("ShaderNodeTexImage"); tm.image = img(ms, False)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tm.outputs["Color"], sep.inputs[0]); nt.links.new(sep.outputs["Red"], b.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
    nt.links.new(tm.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img(f"{GAME}/FP2_Gun{part}_Normal.png", False)
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    if em:
        te = nt.nodes.new("ShaderNodeTexImage"); te.image = img(em, True)
        nt.links.new(te.outputs["Color"], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = EMISSION_STRENGTH
    return m


guns = [bpy.data.objects[n] for n in PARTS]
dg = bpy.context.evaluated_depsgraph_get()
pts = []
for o in guns:
    e = o.evaluated_get(dg); me = e.to_mesh()
    pts += [e.matrix_world @ v.co for v in me.vertices]
    e.to_mesh_clear()
lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
centre, size = (lo + hi) / 2, hi - lo
long_axis = max(range(3), key=lambda i: size[i])
thin_axis = min(range(3), key=lambda i: size[i])
log("gun box", tuple(round(x, 3) for x in size), "long axis", long_axis, "thin axis", thin_axis)

# studio: dark world, key, fill and rim lights, an ortho camera from the gun's side
world = bpy.data.worlds.new("SkinStudio"); world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.05, 0.055, 0.06, 1); bg.inputs["Strength"].default_value = 1.0
side = Vector((0, 0, 0)); side[thin_axis] = 1.0
up = Vector((0, 0, 1))
L = size[long_axis]


def light(name, energy, offset, size_m=0.25):
    ld = bpy.data.lights.new(name, "AREA"); ld.energy = energy; ld.size = size_m
    lo_ = bpy.data.objects.new(name, ld); sc.collection.objects.link(lo_)
    lo_.location = centre + offset
    lo_.rotation_euler = (centre - lo_.location).to_track_quat("-Z", "Y").to_euler()
    return lo_


studio = [light("Key", 28, side * 0.5 + up * 0.35), light("Fill", 8, side * 0.4 - up * 0.2 + side.cross(up) * 0.4),
          light("Rim", 30, -side * 0.4 + up * 0.3)]
cd = bpy.data.cameras.new("SkinCam"); cd.type = "ORTHO"; cd.ortho_scale = L * 1.15
cam = bpy.data.objects.new("SkinCam", cd); sc.collection.objects.link(cam)
ref = bpy.data.objects["RefCam"]
fp_hidden = [o for o in bpy.data.objects if o.type == "MESH" and o.name not in PARTS]


def shoot(path, camera, res, studio_on):
    sc.camera = camera
    sc.render.resolution_x, sc.render.resolution_y = res
    for l in studio: l.hide_render = not studio_on
    sc.world = world if studio_on else ref_world
    for o in fp_hidden: o.hide_render = studio_on
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


ref_world = sc.world
for skin in NAMES:
    for o in guns:
        o.data.materials.clear(); o.data.materials.append(material(skin, PARTS[o.name]))
    cam.location = centre + side * 1.0; cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    shoot(os.path.join(OUT, f"{skin}_Side.png"), cam, (1400, 800), True)
    q = (side * 0.8 + side.cross(up) * 0.55 + up * 0.35)
    cam.location = centre + q; cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    shoot(os.path.join(OUT, f"{skin}_Quarter.png"), cam, (1400, 800), True)
    shoot(os.path.join(OUT, f"{skin}_FP.png"), ref, (1400, 788), False)
    log("rendered", skin)
log("done")
