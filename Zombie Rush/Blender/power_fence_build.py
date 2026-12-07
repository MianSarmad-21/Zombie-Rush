"""The safe base's electric fence art: wall posts, gate pylons and the current textures.

Run:  blender -b -P Blender/power_fence_build.py        (starts from an empty file)

Writes Assets/Models/2026-12-02_PowerFence/:
  FencePost.fbx    a short galvanised post for the wall top with two porcelain insulators on its outer side, where the
                   live wires run. Origin at the foot. Faces Blender -Y (Unity +Z = out of the base).
  GatePylon.fbx    a tall post for a gate pillar with a stack of insulators facing across the opening; the gate's arcs
                   jump between the two pylons. Origin at the foot. Faces -Y (Unity +Z = across the gate).
  (the gate power switch has its own script: Blender/power_switch_build.py)
  Textures/Fence_Arc.png   an arc's cross-section: white, alpha a hot core with a soft glow (v across, u along).
  Textures/Fence_Wire.png  a live wire: white, alpha a thin steady core plus soft pulses along u (tiles; the game scrolls it).
Saves Blender/PowerFence.blend.
"""
import math
import os

import bpy
import numpy as np

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-12-02_PowerFence")
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)

bpy.ops.wm.read_homefile(use_empty=True)
sc = bpy.context.scene

# insulator heights on the gate pylon (metres over its foot); keep in step with SafeZonePowerConfig.gateArcHeights
PYLON_INSULATORS = (0.35, 0.8, 1.25, 1.7, 2.15)
PYLON_HEIGHT = 2.45
# wire heights on the wall posts (metres over the coping); keep in step with SafeZonePowerConfig.wireHeights
POST_INSULATORS = (0.42, 0.78)
POST_HEIGHT = 0.92


def mat(name, rgb, metal=0.0, rough=0.5, emit=None, strength=2.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
    return m


STEEL = mat("PF_Steel", (0.30, 0.31, 0.30), metal=0.8, rough=0.48)
DARK = mat("PF_DarkSteel", (0.07, 0.075, 0.08), metal=0.6, rough=0.45)
PORCELAIN = mat("PF_Porcelain", (0.62, 0.38, 0.22), rough=0.18)   # brown glazed, like real line insulators
HAZARD_Y = mat("PF_HazardYellow", (0.85, 0.62, 0.05), rough=0.5)
HAZARD_K = mat("PF_HazardBlack", (0.03, 0.03, 0.03), rough=0.6)


def box(name, size, loc, material, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = 2
        bpy.ops.object.modifier_apply(modifier=b.name)
    o.data.materials.append(material)
    return o


def cyl(name, r, h, loc, material, rot=(0, 0, 0), verts=16, r2=None):
    if r2 is None:
        bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, location=loc, rotation=rot, vertices=verts)
    else:
        bpy.ops.mesh.primitive_cone_add(radius1=r, radius2=r2, depth=h, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def join(objs, name):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    return o


def origin_at(o, p):
    sc.cursor.location = p
    for x in bpy.context.view_layer.objects:
        x.select_set(x == o)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")


def insulator(name, at, axis_y=-1):
    """A short stack of glazed discs on a pin, sticking out along -Y (axis_y -1) from `at`."""
    x, y, z = at
    parts = [cyl(name + "Pin", 0.008, 0.07, (x, y + axis_y * 0.035, z), STEEL, rot=(math.radians(90), 0, 0), verts=8)]
    for k in range(3):
        parts.append(cyl(name + "Disc%d" % k, 0.032 - k * 0.004, 0.016, (x, y + axis_y * (0.04 + k * 0.018), z), PORCELAIN,
                         rot=(math.radians(90), 0, 0), verts=14))
    return parts


# ------------------------------------------------------------------ wall post
parts = [box("PostPlate", (0.16, 0.16, 0.02), (0, 0, 0.01), STEEL, 0.004),
         box("Post", (0.05, 0.05, POST_HEIGHT), (0, 0, POST_HEIGHT / 2), STEEL, 0.006),
         box("PostCap", (0.07, 0.07, 0.02), (0, 0, POST_HEIGHT + 0.01), DARK, 0.004)]
for i, h in enumerate(POST_INSULATORS):
    parts += insulator("PostIns%d" % i, (0, -0.025, h))
post = join(parts, "FencePost")
origin_at(post, (0, 0, 0))

# ------------------------------------------------------------------ gate pylon
parts = [box("PylonPlate", (0.22, 0.22, 0.025), (0, 0, 0.0125), DARK, 0.005),
         box("Pylon", (0.08, 0.08, PYLON_HEIGHT), (0, 0, PYLON_HEIGHT / 2), STEEL, 0.008),
         cyl("PylonTop", 0.06, 0.12, (0, 0, PYLON_HEIGHT + 0.06), DARK, verts=12, r2=0.02),
         box("JunctionBox", (0.16, 0.1, 0.22), (0, 0.06, 0.18), DARK, 0.01)]
for i, h in enumerate(PYLON_INSULATORS):
    parts += insulator("PylonIns%d" % i, (0, -0.04, h))
# hazard band round the foot
for k in range(4):
    parts.append(box("Band%d" % k, (0.085, 0.085, 0.05), (0, 0, 0.06 + k * 0.1), HAZARD_Y if k % 2 == 0 else HAZARD_K))
pylon = join(parts, "GatePylon")
origin_at(pylon, (0, 0, 0))
pylon.location.x = 1.0

def export(root, path):
    objs = [root] + list(root.children_recursive)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    keep = root.location.copy()
    root.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, add_leaf_bones=False,
                             mesh_smooth_type="FACE", bake_anim=False)
    root.location = keep
    print("ZR_PF exported", path)


export(post, os.path.join(OUT, "FencePost.fbx"))
export(pylon, os.path.join(OUT, "GatePylon.fbx"))

# ------------------------------------------------------------------ current textures
rng = np.random.default_rng(5)


def save(name, alpha):
    h, w = alpha.shape
    img = np.ones((h, w, 4), np.float32)
    img[..., 3] = np.clip(alpha, 0, 1)
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(np.ascontiguousarray(img, np.float32).ravel())
    im.filepath_raw = os.path.join(TEX, name + ".png")
    im.file_format = "PNG"
    im.save()
    print("ZR_PF texture", im.filepath_raw)


# arc: v across the line (0..1), u along it
W, H = 64, 32
v = (np.arange(H) + 0.5) / H
d = np.abs(v - 0.5) / 0.5
core = np.exp(-(d / 0.16) ** 2)
glow = np.exp(-(d / 0.55) ** 2) * 0.45
save("Fence_Arc", np.tile((core + glow)[:, None], (1, W)))

# wire: a steady thin core plus soft pulses travelling along u (tiles)
W, H = 256, 16
u = (np.arange(W) + 0.5) / W
v = (np.arange(H) + 0.5) / H
d = np.abs(v - 0.5) / 0.5
core = np.exp(-(d / 0.22) ** 2)[:, None] * 0.55
pulse = np.zeros(W)
for c, s, a in ((0.18, 0.035, 1.0), (0.52, 0.05, 0.7), (0.80, 0.03, 0.85)):
    du = np.minimum(np.abs(u - c), 1 - np.abs(u - c))
    pulse += np.exp(-(du / s) ** 2) * a
halo = np.exp(-(d / 0.6) ** 2)[:, None] * pulse[None, :] * 0.6
save("Fence_Wire", core + halo + np.exp(-(d / 0.22) ** 2)[:, None] * pulse[None, :] * 0.45)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Blender", "PowerFence.blend"))
print("ZR_PF done")
