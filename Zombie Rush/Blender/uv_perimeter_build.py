"""The safe base's UV perimeter art: the wall lamp, the gate sign and the glow textures.

Run:  blender -b -P Blender/uv_perimeter_build.py        (or exec in a live Blender; it starts from an empty file)

Writes Assets/Models/2026-11-30_UVPerimeter/:
  UVLamp.fbx   an industrial floodlight on a short post: Base (plate, post, yoke) with child Head (housing, cooling fins,
               lens) pivoting on the yoke, so the game tips the head down at the strip outside the wall. Faces Blender -Y
               (Unity +Z). Materials UV_LampBody (dark gunmetal), UV_Lens (violet; the game drives its glow).
  UVSign.fbx   a gate sign, "UV PERIMETER" / "THE DEAD BURN IN THE LIGHT" in raised letters on a dark plate with a
               violet band. Faces -Y. Materials UV_SignPlate, UV_SignText, UV_SignBand.
  Textures/UV_Pool.png   one lamp's light on the ground: white, alpha a soft oval, brightest near the wall (v 0.3) and
                         fading out to every edge, with faint grain so it reads as light on paving, not a decal.
  Textures/UV_Beam.png   one lamp's beam in the night haze: white, alpha soft across (u) and fading from the lens (v 0)
                         to the ground (v 1), with faint streaks.
Saves Blender/UVPerimeter.blend.
"""
import math
import os

import bpy
import bmesh
import numpy as np
from mathutils import Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-11-30_UVPerimeter")
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)

bpy.ops.wm.read_homefile(use_empty=True)
sc = bpy.context.scene


def mat(name, rgb, metal=0.0, rough=0.5, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    if emit is not None:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 3.0
    return m


BODY = mat("UV_LampBody", (0.075, 0.078, 0.085), metal=0.65, rough=0.42)
LENS = mat("UV_Lens", (0.22, 0.12, 0.50), rough=0.15, emit=(0.40, 0.18, 1.0))
PLATE = mat("UV_SignPlate", (0.10, 0.11, 0.10), metal=0.4, rough=0.55)
TEXT = mat("UV_SignText", (0.86, 0.86, 0.82), rough=0.6)
BAND = mat("UV_SignBand", (0.30, 0.14, 0.75), rough=0.4, emit=(0.30, 0.14, 0.75))


def box(name, size, loc, material, bevel=0.0, parent=None):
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
    if parent:
        o.parent = parent
    return o


def cyl(name, r, h, loc, material, rot=(0, 0, 0), verts=16):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, location=loc, rotation=rot, vertices=verts)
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


def smooth(o):
    for p in o.data.polygons:
        p.use_smooth = False


# ------------------------------------------------------------------ the lamp
YOKE_Z = 0.42
parts = [box("Plate", (0.24, 0.24, 0.03), (0, 0, 0.015), BODY, 0.006),
         cyl("Post", 0.03, 0.34, (0, 0, 0.19), BODY),
         box("YokeBar", (0.44, 0.05, 0.03), (0, 0, 0.35), BODY, 0.006),
         box("YokeL", (0.025, 0.05, 0.14), (-0.21, 0, YOKE_Z), BODY, 0.005),
         box("YokeR", (0.025, 0.05, 0.14), (0.21, 0, YOKE_Z), BODY, 0.005)]
base = join(parts, "UVLamp")
sc.cursor.location = (0, 0, 0)   # the lamp's origin on the wall top, under the post
bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
head_parts = [box("Housing", (0.36, 0.20, 0.22), (0, 0, YOKE_Z), BODY, 0.02),
              box("Visor", (0.38, 0.06, 0.02), (0, -0.12, YOKE_Z + 0.12), BODY, 0.004)]
for i in range(5):   # cooling fins on the back
    head_parts.append(box("Fin%d" % i, (0.012, 0.05, 0.19), (-0.13 + i * 0.065, 0.12, YOKE_Z), BODY))
for s in (-1, 1):     # pivot knobs on the yoke
    head_parts.append(cyl("Knob", 0.03, 0.03, (s * 0.19, 0, YOKE_Z), BODY, rot=(0, math.radians(90), 0), verts=12))
head = join(head_parts, "Head")
lens = box("Lens", (0.32, 0.012, 0.18), (0, -0.101, YOKE_Z), LENS, 0.004)
lens.name = "Lens"
# head pivots on the yoke: origin at the yoke axis
for o in (head, lens):
    sc.cursor.location = (0, 0, YOKE_Z)
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.view_layer.objects:
        x.select_set(x == o)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
lens.parent = head
lens.location = (0, 0, 0)
head.parent = base
head.location = (0, 0, YOKE_Z)
lamp_objs = [base, head, lens]

# ------------------------------------------------------------------ the sign
plate = box("UVSign", (1.10, 0.03, 0.46), (0, 0, 0), PLATE, 0.01)
band = box("Band", (1.06, 0.006, 0.05), (0, -0.017, -0.16), BAND)
band.parent = plate


def text(body, size, z, name):
    bpy.ops.object.text_add(location=(0, -0.016, z), rotation=(math.radians(90), 0, 0))
    t = bpy.context.active_object
    t.data.body = body
    t.data.size = size
    t.data.extrude = 0.004
    t.data.align_x = "CENTER"
    t.data.align_y = "CENTER"
    bpy.ops.object.convert(target="MESH")
    t = bpy.context.active_object
    t.name = name
    t.data.materials.clear()
    t.data.materials.append(TEXT)
    t.parent = plate
    t.location = (0, -0.02, z)
    return t


t1 = text("UV PERIMETER", 0.13, 0.08, "Title")
t2 = text("THE DEAD BURN IN THE LIGHT", 0.055, -0.07, "Sub")
sign_objs = [plate, band, t1, t2]
for o in sign_objs:
    o.location.x += 0 if o.parent else 3.0     # set the sign aside from the lamp in the file


def export(objs, path):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    root = next(o for o in objs if o.parent is None)
    keep = root.location.copy()
    root.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, add_leaf_bones=False,
                             mesh_smooth_type="FACE", bake_anim=False)
    root.location = keep
    print("ZR_UV exported", path)


export(lamp_objs, os.path.join(OUT, "UVLamp.fbx"))
export(sign_objs, os.path.join(OUT, "UVSign.fbx"))

# ------------------------------------------------------------------ glow textures
rng = np.random.default_rng(7)


def save(name, rgba):
    h, w = rgba.shape[:2]
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels.foreach_set(np.ascontiguousarray(rgba, np.float32).ravel())
    im.filepath_raw = os.path.join(TEX, name + ".png")
    im.file_format = "PNG"
    im.save()
    print("ZR_UV texture", im.filepath_raw)


# pool: u across the wall, v out from the wall (0 at the wall face)
W, H = 256, 256
u = (np.arange(W) + 0.5) / W
v = (np.arange(H) + 0.5) / H
du = ((u - 0.5) / 0.5)[None, :]
dv = np.where(v < 0.3, (v - 0.3) / 0.3, (v - 0.3) / 0.7)[:, None]
r = np.sqrt(du ** 2 + dv ** 2)
core = np.clip(1 - r, 0, 1) ** 2.2                       # smooth falloff to every edge
hot = np.exp(-(r / 0.35) ** 2) * 0.35                     # brighter right under the lamp
grain = 1 - rng.random((H, W)) * 0.10
blot = np.ones((H, W))
for k in range(4):                                        # uneven paving: broad soft patches
    blot += (np.sin(u[None, :] * math.pi * rng.uniform(2, 5) + rng.uniform(0, 6.3))
             * np.sin(v[:, None] * math.pi * rng.uniform(2, 5) + rng.uniform(0, 6.3))) * 0.05
a = np.clip((core + hot) * grain * blot, 0, 1)
img = np.ones((H, W, 4), np.float32)
img[..., 3] = a
save("UV_Pool", img)

# beam: u across, v from the lens (row 0) to the ground
W, H = 64, 256
u = (np.arange(W) + 0.5) / W
v = (np.arange(H) + 0.5) / H
across = np.exp(-((u - 0.5) / 0.24) ** 2)[None, :]
along = (((1 - v) ** 1.6) * 0.85 + 0.15 * (1 - v))[:, None] * np.clip(v / 0.04, 0, 1)[:, None]
streak = np.ones(W)
for k in range(5):
    streak += np.sin(u * math.pi * 2 * rng.integers(2, 9) + rng.uniform(0, 6.3)) * rng.uniform(0.04, 0.09)
a = np.clip(across * along * streak[None, :], 0, 1)
img = np.ones((H, W, 4), np.float32)
img[..., 3] = a                                           # row 0 is the image bottom: Unity v 0, the lens end
save("UV_Beam", img)

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Blender", "UVPerimeter.blend"))
print("ZR_UV done")
