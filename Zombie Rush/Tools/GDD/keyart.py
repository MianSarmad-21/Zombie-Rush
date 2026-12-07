"""Zombie Rush key art: the five zombies walking out of fog on a wet street, city skyline behind, backlit.
blender -b --factory-startup -P keyart.py -- <out.png> <wide|tall> <samples> [scale%]"""
import bpy, sys, math, random
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out, mode, samples = argv[0], argv[1], int(argv[2])
pct = int(argv[3]) if len(argv) > 3 else 100
BL = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Blender/"
random.seed(4)
scene = bpy.context.scene
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

def load(name, loc, yaw, act, frame01, scale=1.0):
    path = BL + name + "_Rig.blend"
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = [n for n in src.objects]
        dst.actions = [a for a in src.actions if a == act]
    objs = [o for o in dst.objects if o is not None]
    rig = next(o for o in objs if o.type == "ARMATURE")
    for o in objs:
        if o.type in {"MESH", "ARMATURE"} and not (o.type == "MESH" and o.hide_render):
            scene.collection.objects.link(o)
    action = dst.actions[0]
    rig.animation_data_create(); rig.animation_data.action = action
    try:
        if action.slots: rig.animation_data.action_slot = action.slots[0]
    except Exception:
        pass
    a, b = action.frame_range
    # bake the pose at this frame so every zombie can sit on its own frame
    scene.frame_set(int(a + (b - a) * frame01))
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = rig; rig.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.select_all(action="SELECT")
    bpy.ops.pose.copy()
    rig.animation_data.action = None
    bpy.ops.pose.paste()
    bpy.ops.object.mode_set(mode="OBJECT")
    rig.location = loc; rig.rotation_euler = (0, 0, math.radians(yaw - 180)); rig.scale = (scale,) * 3
    return rig

# the horde: Horror at the back as the giant, the others fanned out in front
load("Horror", (0.2, 5.5, 0), 180, "Walk", 0.3, 1.45)
load("Wanderer", (-1.7, 1.6, 0), 188, "Walk", 0.1)
load("Runner", (1.8, 2.4, 0), 170, "Run", 0.55)
load("Ghoul", (-3.6, 4.0, 0), 192, "Walk", 0.6)
load("Bloater", (3.7, 4.6, 0), 168, "Walk", 0.8)
for i in range(9):   # shapes further back in the fog
    nm = random.choice(["Wanderer", "Runner", "Ghoul"])
    load(nm, (random.uniform(-9, 9), random.uniform(9, 18), 0), 180 + random.uniform(-15, 15), "Walk", random.random())

# wet street
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 20, 0))
ground = bpy.context.object
m = bpy.data.materials.new("Wet"); m.use_nodes = True
bs = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
bs.inputs["Base Color"].default_value = (0.012, 0.012, 0.014, 1); bs.inputs["Roughness"].default_value = 0.22
nt = m.node_tree; noise = nt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 6
ramp = nt.nodes.new("ShaderNodeValToRGB"); ramp.color_ramp.elements[0].position = 0.45; ramp.color_ramp.elements[1].position = 0.6
ramp.color_ramp.elements[0].color = (0.12, 0.12, 0.12, 1); ramp.color_ramp.elements[1].color = (0.45, 0.45, 0.45, 1)
nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"]); nt.links.new(ramp.outputs["Color"], bs.inputs["Roughness"])
ground.data.materials.append(m)

# skyline silhouettes
dark = bpy.data.materials.new("Dark"); dark.use_nodes = True
db = next(n for n in dark.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); db.inputs["Base Color"].default_value = (0.01, 0.01, 0.012, 1)
win = bpy.data.materials.new("Window"); win.use_nodes = True
wb = next(n for n in win.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
wb.inputs["Emission Color"].default_value = (1.0, 0.55, 0.25, 1); wb.inputs["Emission Strength"].default_value = 2.5
for i in range(46):
    x = random.uniform(-110, 110); y = random.uniform(90, 160); w = random.uniform(8, 20); hgt = random.uniform(18, 75)
    if abs(x) < 6 and hgt > 40: hgt *= 0.6
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, hgt / 2)); b = bpy.context.object
    b.scale = (w, random.uniform(6, 14), hgt); b.data.materials.append(dark)
    for k in range(random.randint(0, 5)):   # a few lit windows
        bpy.ops.mesh.primitive_plane_add(size=1, location=(x + random.uniform(-w / 2.5, w / 2.5), y - b.scale[1] / 2 - 0.05, random.uniform(3, hgt - 2)), rotation=(math.radians(90), 0, 0))
        p = bpy.context.object; p.scale = (0.5, 0.8, 1); p.data.materials.append(win)

# fog volume
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 30, 15)); fog = bpy.context.object; fog.scale = (200, 90, 30)
fm = bpy.data.materials.new("Fog"); fm.use_nodes = True; fn = fm.node_tree
for n in list(fn.nodes):
    if n.type != "OUTPUT_MATERIAL": fn.nodes.remove(n)
vol = fn.nodes.new("ShaderNodeVolumePrincipled"); vol.inputs["Density"].default_value = 0.0055
vol.inputs["Color"].default_value = (0.75, 0.78, 0.85, 1); vol.inputs["Anisotropy"].default_value = 0.55
fn.links.new(vol.outputs[0], next(n for n in fn.nodes if n.type == "OUTPUT_MATERIAL").inputs["Volume"])
fog.data.materials.append(fm)

# moon and lights
bpy.ops.mesh.primitive_uv_sphere_add(radius=9, location=(-14, 120, 46)); moon = bpy.context.object
mm = bpy.data.materials.new("Moon"); mm.use_nodes = True
mb = next(n for n in mm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); mb.inputs["Emission Color"].default_value = (1.0, 0.32, 0.22, 1); mb.inputs["Emission Strength"].default_value = 9
moon.data.materials.append(mm)
def light(kind, loc, rot_to, energy, color, size=1.0, spot=None):
    ld = bpy.data.lights.new(kind, kind); ld.energy = energy; ld.color = color
    if kind == "AREA": ld.size = size
    if kind == "SPOT": ld.spot_size = math.radians(spot or 45); ld.spot_blend = 0.6
    ob = bpy.data.objects.new(kind, ld); scene.collection.objects.link(ob); ob.location = loc
    ob.rotation_euler = (Vector(rot_to) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); return ob
light("SPOT", (0, 24, 6), (0, 2, 1.2), 14000, (1.0, 0.42, 0.22), spot=65)          # back light through the fog
light("SPOT", (-10, 26, 3), (-2, 3, 1), 5000, (1.0, 0.25, 0.18), spot=50)
light("AREA", (-6, -6, 4), (0, 3, 1.4), 2400, (0.55, 0.7, 1.0), size=4)             # cold key
light("AREA", (6, -4, 1.5), (0, 3, 1.2), 700, (0.5, 0.65, 1.0), size=3)            # fill
scene.world = bpy.data.worlds.new("W"); scene.world.use_nodes = True
bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.012, 0.016, 0.03, 1); bg.inputs[1].default_value = 1.0

# camera
cd = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cd); scene.collection.objects.link(cam); scene.camera = cam
if mode == "wide":
    cd.lens = 32; cam.location = (0.4, -5.6, 0.75); tgt = (0.2, 4, 1.65)
    scene.render.resolution_x, scene.render.resolution_y = 2400, 1100
else:
    cd.lens = 24; cam.location = (0.3, -3.2, 0.45); tgt = (0.2, 4, 3.1)
    scene.render.resolution_x, scene.render.resolution_y = 2480, 3508
cam.rotation_euler = (Vector(tgt) - cam.location).to_track_quat("-Z", "Y").to_euler()
cd.dof.use_dof = True; cd.dof.focus_distance = 7.5; cd.dof.aperture_fstop = 2.8
scene.render.resolution_percentage = pct
scene.render.engine = "CYCLES"; scene.cycles.samples = samples; scene.cycles.use_denoising = True
scene.cycles.volume_step_rate = 4; scene.cycles.max_bounces = 6
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for t in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = t; prefs.get_devices()
            for dv in prefs.devices: dv.use = True
            scene.cycles.device = "GPU"; print("GPU", t); break
        except Exception:
            pass
except Exception as e:
    print("cpu", e)
scene.view_settings.view_transform = "AgX"
try: scene.view_settings.look = "AgX - Medium High Contrast"
except Exception: pass
scene.render.filepath = out; scene.render.image_settings.file_format = "PNG"
bpy.ops.render.render(write_still=True)
print("WROTE", out)
