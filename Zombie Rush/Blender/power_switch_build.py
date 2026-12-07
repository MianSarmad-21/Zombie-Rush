"""The gate power switch: an industrial disconnect box for the base's yard wall.

Run:  blender -b -P Blender/power_switch_build.py        (starts from an empty file; uses Cycles to bake the paint)

Writes Assets/Models/2026-12-02_PowerFence/:
  PowerSwitch.fbx  a painted steel box on two wall straps with a conduit running up into the wall: hinged door with a
                   latch, a yellow HIGH VOLTAGE triangle, a red DANGER plate, a hazard band, two lamps in bezels
                   ("LampLive" red, "LampOff" green: the game lights one), and a heavy side handle ("Lever", pivots on its
                   hub about the box's width axis; up = power on). Origin at the back centre (on the wall). Faces Blender
                   -Y (Unity +Z = away from the wall).
  Textures/PF_SwitchPaint.png  the box's baked paint: dark green-grey enamel with grime, streaks and worn edges
                               (dark on purpose: the game's night grade lifts it a lot).
Saves Blender/PowerSwitch.blend. Preview: Blender/power_switch_build.py --preview <png> renders a check shot.
"""
import math
import os
import sys

import bpy
import bmesh

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-12-02_PowerFence")
TEX = os.path.join(OUT, "Textures")
os.makedirs(TEX, exist_ok=True)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = argv[argv.index("--preview") + 1] if "--preview" in argv else None

bpy.ops.wm.read_homefile(use_empty=True)
sc = bpy.context.scene

W, H, D = 0.34, 0.48, 0.16       # box
DOOR_T = 0.012
FRONT = -D - DOOR_T              # door face (y)


def principled(m):
    m.use_nodes = True
    return next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


def mat(name, rgb, metal=0.0, rough=0.5, emit=None, strength=3.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    b = principled(m)
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit is not None:
        b.inputs["Emission Color"].default_value = (*emit, 1.0)
        b.inputs["Emission Strength"].default_value = strength
    return m


STEEL = mat("PF_Galvanised", (0.42, 0.43, 0.42), metal=0.85, rough=0.45)
DARK = mat("PF_DarkSteel", (0.06, 0.065, 0.07), metal=0.6, rough=0.4)
YELLOW = mat("PF_HazardYellow", (0.86, 0.6, 0.04), rough=0.45)
BLACK = mat("PF_HazardBlack", (0.025, 0.025, 0.025), rough=0.55)
RED_PLATE = mat("PF_DangerRed", (0.62, 0.04, 0.03), rough=0.45)
WHITE = mat("PF_LabelWhite", (0.9, 0.9, 0.86), rough=0.5)
HANDLE = mat("PF_HandleRed", (0.7, 0.05, 0.03), rough=0.35)
RUBBER = mat("PF_Rubber", (0.03, 0.03, 0.03), rough=0.85)
LENS_R = mat("PF_LampRed", (0.5, 0.03, 0.02), rough=0.08, emit=(1.0, 0.08, 0.04), strength=2.0)
LENS_G = mat("PF_LampGreen", (0.04, 0.35, 0.08), rough=0.08, emit=(0.1, 1.0, 0.2), strength=0.0)

# the box paint: enamel with grime and worn edges, baked to PF_SwitchPaint.png
PAINT = bpy.data.materials.new("PF_SwitchPaint")
PAINT.use_nodes = True
nt = PAINT.node_tree
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Metallic"].default_value = 0.3
bsdf.inputs["Roughness"].default_value = 0.55


def rgba(sockets, name):
    """A Mix node's colour socket by name (its float and vector sockets share the names)."""
    return next(x for x in sockets if x.name == name and x.type == "RGBA")


tc = nt.nodes.new("ShaderNodeTexCoord")
noise = nt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 4.0; noise.inputs["Detail"].default_value = 8.0
grime = nt.nodes.new("ShaderNodeValToRGB")
grime.color_ramp.elements[0].position = 0.3; grime.color_ramp.elements[0].color = (0.06, 0.085, 0.08, 1)
grime.color_ramp.elements[1].position = 0.8; grime.color_ramp.elements[1].color = (0.15, 0.2, 0.19, 1)
streak = nt.nodes.new("ShaderNodeTexNoise"); streak.inputs["Scale"].default_value = 3.0; streak.inputs["Detail"].default_value = 4.0
mapping = nt.nodes.new("ShaderNodeMapping"); mapping.inputs["Scale"].default_value = (6.0, 6.0, 0.6)   # streaks run down
streak_ramp = nt.nodes.new("ShaderNodeValToRGB")
streak_ramp.color_ramp.elements[0].position = 0.45; streak_ramp.color_ramp.elements[0].color = (0.55, 0.5, 0.42, 1)
streak_ramp.color_ramp.elements[1].position = 0.75; streak_ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
mix_streak = nt.nodes.new("ShaderNodeMix"); mix_streak.data_type = "RGBA"; mix_streak.blend_type = "MULTIPLY"
mix_streak.inputs["Factor"].default_value = 0.6
bevel = nt.nodes.new("ShaderNodeBevel"); bevel.inputs["Radius"].default_value = 0.006
geo = nt.nodes.new("ShaderNodeNewGeometry")
dot = nt.nodes.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"
edge_noise = nt.nodes.new("ShaderNodeTexNoise"); edge_noise.inputs["Scale"].default_value = 40.0; edge_noise.inputs["Detail"].default_value = 6.0
edge = nt.nodes.new("ShaderNodeMath"); edge.operation = "MULTIPLY_ADD"
edge.inputs[1].default_value = 0.8
edge_ramp = nt.nodes.new("ShaderNodeValToRGB")
edge_ramp.color_ramp.elements[0].position = 0.74; edge_ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
edge_ramp.color_ramp.elements[1].position = 0.79; edge_ramp.color_ramp.elements[1].color = (0, 0, 0, 1)
half_noise = nt.nodes.new("ShaderNodeMath"); half_noise.operation = "MULTIPLY"; half_noise.inputs[1].default_value = 0.2
mix_edge = nt.nodes.new("ShaderNodeMix"); mix_edge.data_type = "RGBA"
rgba(mix_edge.inputs, "B").default_value = (0.38, 0.36, 0.33, 1)      # bare worn steel
L = nt.links
L.new(tc.outputs["Object"], noise.inputs["Vector"])
L.new(noise.outputs["Fac"], grime.inputs["Fac"])
L.new(tc.outputs["Object"], mapping.inputs["Vector"])
L.new(mapping.outputs["Vector"], streak.inputs["Vector"])
L.new(streak.outputs["Fac"], streak_ramp.inputs["Fac"])
L.new(grime.outputs["Color"], rgba(mix_streak.inputs, "A"))
L.new(streak_ramp.outputs["Color"], rgba(mix_streak.inputs, "B"))
L.new(bevel.outputs["Normal"], dot.inputs[0])
L.new(geo.outputs["Normal"], dot.inputs[1])
L.new(dot.outputs["Value"], edge.inputs[0])        # dot * 0.8 (about 0.8 on faces, less on edges) ...
L.new(tc.outputs["Object"], edge_noise.inputs["Vector"])
L.new(edge_noise.outputs["Fac"], half_noise.inputs[0])
L.new(half_noise.outputs["Value"], edge.inputs[2])  # ... + noise * 0.2: only edges wear through
L.new(edge.outputs["Value"], edge_ramp.inputs["Fac"])
L.new(edge_ramp.outputs["Color"], mix_edge.inputs["Factor"])
L.new(rgba(mix_streak.outputs, "Result"), rgba(mix_edge.inputs, "A"))
L.new(rgba(mix_edge.outputs, "Result"), bsdf.inputs["Base Color"])


def box(name, size, loc, material, bevel=0.0, segs=2):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = segs
        bpy.ops.object.modifier_apply(modifier=b.name)
    o.data.materials.append(material)
    return o


def cyl(name, r, h, loc, material, rot=(0, 0, 0), verts=20, bevel=0.0):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=h, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object
    o.name = name
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = 2
        bpy.ops.object.modifier_apply(modifier=b.name)
    o.data.materials.append(material)
    return o


def plate(name, pts, y, thick, material):
    """A flat shape on the door (points in x, z), `thick` deep, its face at y."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    front = [bm.verts.new((x, y, z)) for x, z in pts]
    back = [bm.verts.new((x, y + thick, z)) for x, z in pts]
    bm.faces.new(front[::-1])
    bm.faces.new(back)
    n = len(pts)
    for i in range(n):
        bm.faces.new((front[i], front[(i + 1) % n], back[(i + 1) % n], back[i]))
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    sc.collection.objects.link(o)
    o.data.materials.append(material)
    return o


def text(body, size, x, z, y, material, name):
    bpy.ops.object.text_add(location=(x, y, z), rotation=(math.radians(90), 0, 0))
    t = bpy.context.active_object
    t.data.body = body
    t.data.size = size
    t.data.extrude = 0.0008
    t.data.align_x = "CENTER"
    t.data.align_y = "CENTER"
    t.data.space_character = 1.05
    bpy.ops.object.convert(target="MESH")
    t = bpy.context.active_object
    t.name = name
    t.data.materials.clear()
    t.data.materials.append(material)
    return t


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


# ------------------------------------------------------------------ the painted box (baked)
body = join([box("Case", (W, D, H), (0, -D / 2, 0), PAINT, 0.014, 3),
             box("Door", (W - 0.04, DOOR_T, H - 0.04), (0, -D - DOOR_T / 2 + 0.002, 0), PAINT, 0.006, 2),
             box("RainHood", (W + 0.03, 0.06, 0.018), (0, -D + 0.005, H / 2 + 0.006), PAINT, 0.006, 2)], "Body")

# ------------------------------------------------------------------ hardware
hw = []
for z in (H / 2 - 0.06, -H / 2 + 0.06):   # wall straps behind the box, bolted to the wall either side
    hw.append(box("Strap", (W + 0.14, 0.012, 0.045), (0, -0.006, z), STEEL, 0.004))
    for x in (-(W / 2 + 0.045), W / 2 + 0.045):
        hw.append(cyl("StrapBolt", 0.011, 0.012, (x, -0.016, z), STEEL, rot=(math.radians(90), 0, 0), verts=6))
for z in (H / 2 - 0.08, -H / 2 + 0.08):   # door hinges, left edge
    hw.append(cyl("Hinge", 0.011, 0.07, (-W / 2 + 0.012, FRONT + 0.004, z), DARK, verts=12))
hw.append(cyl("Latch", 0.014, 0.014, (W / 2 - 0.042, FRONT - 0.006, 0.035), STEEL, rot=(math.radians(90), 0, 0), verts=16, bevel=0.003))
hw.append(box("LatchKey", (0.004, 0.004, 0.016), (W / 2 - 0.042, FRONT - 0.014, 0.035), DARK))
# conduit: out of the box's top, up the wall to a junction box
cx, cy = -0.07, -0.045
hw.append(cyl("Gland", 0.026, 0.03, (cx, cy, H / 2 + 0.03), DARK, verts=6))
hw.append(cyl("Conduit", 0.017, 0.34, (cx, cy, H / 2 + 0.2), STEEL, verts=14))
hw.append(cyl("ConduitClip", 0.021, 0.02, (cx, cy, H / 2 + 0.2), DARK, verts=14))
hw.append(box("JunctionBox", (0.11, 0.07, 0.09), (cx, -0.035, H / 2 + 0.41), PAINT, 0.008))
# handle boss on the right side
hw.append(cyl("HandleBoss", 0.055, 0.025, (W / 2 + 0.0125, -D / 2, 0.06), DARK, rot=(0, math.radians(90), 0), verts=24, bevel=0.004))

# ------------------------------------------------------------------ labels on the door
face = FRONT - 0.0005
# HIGH VOLTAGE triangle: black rim, yellow face, black bolt
s = 0.15
tri = lambda k: [(-k / 2, 0.0), (k / 2, 0.0), (0.0, k * math.sqrt(3) / 2)]
off = lambda pts, dx, dz: [(x + dx, z + dz) for x, z in pts]
tz = 0.0
hw.append(plate("TriRim", off(tri(s), 0, tz), face, 0.0015, BLACK))
hw.append(plate("TriFace", off(tri(s * 0.82), 0, tz + s * 0.06), face - 0.0008, 0.001, YELLOW))
bolt = [(0.012, 0.105), (-0.022, 0.048), (0.0, 0.048), (-0.014, 0.012), (0.024, 0.066), (0.002, 0.066), (0.016, 0.105)]
hw.append(plate("Bolt", off(bolt, -0.001, tz + 0.004), face - 0.0016, 0.001, BLACK))
# DANGER plate and HIGH VOLTAGE line
hw.append(plate("DangerPlate", [(-0.115, -0.075), (0.115, -0.075), (0.115, -0.03), (-0.115, -0.03)], face, 0.0015, RED_PLATE))
hw.append(text("DANGER", 0.032, 0, -0.0525, face - 0.0012, WHITE, "TxtDanger"))
hw.append(plate("VoltPlate", [(-0.115, -0.115), (0.115, -0.115), (0.115, -0.08), (-0.115, -0.08)], face, 0.0015, WHITE))
hw.append(text("HIGH VOLTAGE", 0.022, 0, -0.0975, face - 0.0012, BLACK, "TxtVolt"))
# hazard band across the bottom of the door
band_z = -H / 2 + 0.06
for k in range(8):
    x0 = -0.14 + k * 0.035
    hw.append(plate("Stripe%d" % k, [(x0, band_z - 0.02), (x0 + 0.02, band_z - 0.02), (x0 + 0.035, band_z + 0.02), (x0 + 0.015, band_z + 0.02)],
                    face - 0.0006, 0.001, BLACK))
hw.append(plate("BandBase", [(-0.14, band_z - 0.02), (0.14, band_z - 0.02), (0.14, band_z + 0.02), (-0.14, band_z + 0.02)], face, 0.0012, YELLOW))
# lamp bezels (the lenses are their own objects)
lamp_z = 0.185
for x in (-0.06, 0.06):
    hw.append(cyl("Bezel", 0.03, 0.016, (x, FRONT - 0.008, lamp_z), DARK, rot=(math.radians(90), 0, 0), verts=24, bevel=0.003))
hw.append(text("LIVE", 0.016, -0.06, lamp_z - 0.045, face - 0.0005, WHITE, "TxtLive"))
hw.append(text("OFF", 0.016, 0.06, lamp_z - 0.045, face - 0.0005, WHITE, "TxtOff"))

switch = join([body] + hw, "PowerSwitch")
origin_at(switch, (0, 0, 0))
for p in switch.data.polygons:
    p.use_smooth = False

lamps = []
for name, x, m in (("LampLive", -0.06, LENS_R), ("LampOff", 0.06, LENS_G)):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.022, location=(x, FRONT - 0.016, lamp_z), segments=20, ring_count=10)
    o = bpy.context.active_object
    o.name = name
    o.scale = (1, 0.55, 1)
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m)
    bpy.ops.object.shade_smooth()
    origin_at(o, (x, FRONT - 0.016, lamp_z))
    o.parent = switch
    o.location = (x, FRONT - 0.016, lamp_z)
    lamps.append(o)

# the handle: hub on the boss, a heavy arm up (power on), red grip with a black rubber sleeve
HUB = (W / 2 + 0.04, -D / 2, 0.06)
lever = join([cyl("Hub", 0.036, 0.03, HUB, STEEL, rot=(0, math.radians(90), 0), verts=20, bevel=0.004),
              box("Arm", (0.022, 0.03, 0.2), (HUB[0] + 0.004, HUB[1], HUB[2] + 0.1), HANDLE, 0.005),
              cyl("Grip", 0.019, 0.1, (HUB[0] + 0.03, HUB[1], HUB[2] + 0.2), RUBBER, rot=(0, math.radians(90), 0), verts=16, bevel=0.004),
              cyl("GripEnd", 0.021, 0.012, (HUB[0] + 0.085, HUB[1], HUB[2] + 0.2), HANDLE, rot=(0, math.radians(90), 0), verts=16, bevel=0.003)],
             "Lever")
for p in lever.data.polygons:
    p.use_smooth = False
origin_at(lever, HUB)
lever.parent = switch
lever.location = HUB

# ------------------------------------------------------------------ bake the paint
for o in bpy.context.view_layer.objects:
    o.select_set(o == switch)
bpy.context.view_layer.objects.active = switch
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
bpy.ops.object.mode_set(mode="OBJECT")

img = bpy.data.images.new("PF_SwitchPaint", 1024, 1024)
img_node = nt.nodes.new("ShaderNodeTexImage")
img_node.image = img
nt.nodes.active = img_node
for m in switch.data.materials:   # the other slots need an active image node too, or the bake complains
    if m is PAINT:
        continue
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = img
    m.node_tree.nodes.active = t
try:
    sc.render.engine = "CYCLES"
except TypeError:
    pass
sc.cycles.samples = 24
sc.cycles.device = "CPU"
sc.render.bake.use_pass_direct = False
sc.render.bake.use_pass_indirect = False
sc.render.bake.margin = 6
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"})
img.filepath_raw = os.path.join(TEX, "PF_SwitchPaint.png")
img.file_format = "PNG"
img.save()
print("ZR_SW baked", img.filepath_raw)
# swap the procedural paint for the baked map; drop the helper nodes from the other slots
for m in switch.data.materials:
    for n in [n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and m is not PAINT]:
        m.node_tree.nodes.remove(n)
for n in list(nt.nodes):
    if n not in (bsdf, img_node) and n.type != "OUTPUT_MATERIAL":
        nt.nodes.remove(n)
nt.links.new(img_node.outputs["Color"], bsdf.inputs["Base Color"])

# ------------------------------------------------------------------ export
for o in bpy.context.view_layer.objects:
    o.select_set(False)
for o in [switch] + list(switch.children_recursive):
    o.select_set(True)
path = os.path.join(OUT, "PowerSwitch.fbx")
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=False, add_leaf_bones=False,
                         mesh_smooth_type="FACE", bake_anim=False, path_mode="RELATIVE")
print("ZR_SW exported", path)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Blender", "PowerSwitch.blend"))

if PREVIEW:
    cam = bpy.data.cameras.new("C"); co = bpy.data.objects.new("C", cam); sc.collection.objects.link(co)
    co.location = (0.55, -0.95, 0.32); cam.lens = 50
    d = (0.03, -0.08, 0.04)
    look = [d[i] - co.location[i] for i in range(3)]
    import mathutils
    co.rotation_euler = mathutils.Vector(look).to_track_quat("-Z", "Y").to_euler()
    sc.camera = co
    wall = box("Wall", (1.4, 0.2, 1.4), (0, 0.1, 0), mat("Concrete", (0.45, 0.45, 0.43), rough=0.9))
    sun = bpy.data.lights.new("S", "SUN"); sun.energy = 3.5
    so = bpy.data.objects.new("S", sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(55), math.radians(10), math.radians(-35))
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    next(n for n in w.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (0.25, 0.27, 0.3, 1)
    sc.cycles.samples = 48
    sc.render.resolution_x, sc.render.resolution_y = 900, 900
    sc.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)
    print("ZR_SW preview", PREVIEW)
print("ZR_SW done")
