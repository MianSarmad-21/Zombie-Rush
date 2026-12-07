"""Studio portrait of one zombie in its Idle pose, three-quarter front, transparent background.
blender -b <Name>_Rig.blend --factory-startup -P zombie_showcase.py -- <out.png> <front +1|-1> [action] [frame01]
"""
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out, front = argv[0], float(argv[1])
act_name = argv[2] if len(argv) > 2 else "Idle"
f01 = float(argv[3]) if len(argv) > 3 else 0.35
face = len(argv) > 4 and argv[4] == "face"
scene = bpy.context.scene

rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.hide_render]
for o in list(bpy.data.objects):
    if o.type in {"LIGHT", "CAMERA"}:
        bpy.data.objects.remove(o, do_unlink=True)

act = bpy.data.actions[act_name]
rig.animation_data_create(); rig.animation_data.action = act
try:
    if act.slots: rig.animation_data.action_slot = act.slots[0]
except Exception as e:
    print("slot", e)
a, b = act.frame_range
scene.frame_set(int(round(a + (b - a) * f01)))

dg = bpy.context.evaluated_depsgraph_get()
lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
for o in meshes:
    ev = o.evaluated_get(dg); me = ev.to_mesh()
    for v in me.vertices:
        p = ev.matrix_world @ v.co
        lo = Vector(map(min, lo, p)); hi = Vector(map(max, hi, p))
    ev.to_mesh_clear()
c = (lo + hi) / 2; h = hi.z - lo.z
print("BBOX", tuple(lo), tuple(hi))

# three-quarter front view: front is -Y * front
view = Vector((0.55, -1.0 * front, 0.08)).normalized()
cam_data = bpy.data.cameras.new("ShowCam"); cam_data.lens = 70
cam = bpy.data.objects.new("ShowCam", cam_data); scene.collection.objects.link(cam)
dist = h * 2.25
if face:
    # head: top 14% of the body, the face's own centre
    ys = [];
    for o in meshes:
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        for v in me.vertices:
            p = ev.matrix_world @ v.co
            if p.z > hi.z - h * 0.13: ys.append(p)
        ev.to_mesh_clear()
    hc = sum(ys, Vector()) / len(ys)
    c = hc; view = Vector((0.25, -1.0 * front, 0.02)).normalized(); dist = h * 0.55; cam_data.lens = 85
cam.location = c + view * dist
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam

def area(name, loc, energy, sz, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, "AREA"); ld.energy = energy; ld.size = sz; ld.color = color
    ob = bpy.data.objects.new(name, ld); scene.collection.objects.link(ob)
    ob.location = c + Vector(loc)
    ob.rotation_euler = (c - ob.location).to_track_quat("-Z", "Y").to_euler()

fy = -front
area("Key", (1.6, fy * 2.0, 1.6), 420, 1.8)
area("Fill", (-2.2, fy * 1.6, 0.3), 120, 2.5, (0.85, 0.9, 1.0))
area("Rim", (-1.2, -fy * 2.0, 1.8), 380, 1.5, (1.0, 0.92, 0.85))
area("Top", (0, 0, 3.0), 150, 3.0)

world = scene.world or bpy.data.worlds.new("W"); scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.05, 0.05, 0.05, 1); bg.inputs[1].default_value = 0.6

scene.render.engine = "CYCLES"; scene.cycles.samples = 96; scene.cycles.use_denoising = True
scene.render.film_transparent = True
scene.render.resolution_x, scene.render.resolution_y = (900, 900) if face else (1000, 1400)
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"; scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("WROTE", out)
