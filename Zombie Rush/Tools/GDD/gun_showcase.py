"""Side-view showcase render of one gun: muzzle right, level, transparent background.
blender -b <file.blend> --factory-startup -P gun_showcase.py -- <out.png> <side +1|-1> <obj1,obj2,...>
"""
import bpy, sys, math
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
out, side, names = argv[0], float(argv[1]), argv[2].split(",")
scene = bpy.context.scene

keep = [bpy.data.objects[n] for n in names]
for o in list(bpy.data.objects):
    if o.type in {"LIGHT", "CAMERA"}:
        bpy.data.objects.remove(o, do_unlink=True)
    elif o not in keep:
        o.hide_render = True
for o in keep:
    o.hide_render = False

# optional: <obj>=<texture prefix> pairs (Unity-style Albedo / Normal / MetalSmooth PNGs)
if len(argv) > 3:
    for pair in argv[3].split(";"):
        oname, prefix = pair.split("=")
        m = bpy.data.materials.new(oname + "_show"); m.use_nodes = True
        nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        def tex(suffix, non_color):
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(prefix + suffix)
            if non_color: t.image.colorspace_settings.name = "Non-Color"
            return t
        a = tex("_Albedo.png", False); nt.links.new(a.outputs["Color"], bsdf.inputs["Base Color"])
        ms = tex("_MetalSmooth.png", True)
        sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(ms.outputs["Color"], sep.inputs[0])
        nt.links.new(sep.outputs[0], bsdf.inputs["Metallic"])
        inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
        nt.links.new(ms.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
        nm = tex("_Normal.png", True); nmap = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(nm.outputs["Color"], nmap.inputs["Color"]); nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
        o = bpy.data.objects[oname]
        for slot in o.material_slots:
            slot.material = m

dg = bpy.context.evaluated_depsgraph_get()
lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
for o in keep:
    ev = o.evaluated_get(dg)
    me = ev.to_mesh()
    for v in me.vertices:
        p = ev.matrix_world @ v.co
        lo = Vector(map(min, lo, p)); hi = Vector(map(max, hi, p))
    ev.to_mesh_clear()
c = (lo + hi) / 2; size = hi - lo
print("BBOX", tuple(lo), tuple(hi))

# camera: orthographic from the side (+/-X), Z up
cam_data = bpy.data.cameras.new("ShowCam"); cam_data.type = "ORTHO"
long = max(size.y, size.z * 1.7067)
cam_data.ortho_scale = long * 1.22
cam = bpy.data.objects.new("ShowCam", cam_data); scene.collection.objects.link(cam)
cam.location = c + Vector((side * 3.0, 0, 0))
cam.rotation_euler = (Vector((-side, 0, 0))).to_track_quat("-Z", "Y").to_euler()
cam_data.clip_end = 10
scene.camera = cam

def area(name, loc, energy, sz, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, "AREA"); ld.energy = energy; ld.size = sz; ld.color = color
    lo_ = bpy.data.objects.new(name, ld); scene.collection.objects.link(lo_)
    lo_.location = c + Vector(loc)
    lo_.rotation_euler = (c - lo_.location).to_track_quat("-Z", "Y").to_euler()

s = max(size.y, 0.2)
area("Key", (side * 1.2 * s, -0.3 * s, 1.4 * s), 220 * s * s, 1.6 * s)
area("Fill", (side * 1.6 * s, 0.6 * s, -0.2 * s), 60 * s * s, 2.0 * s, (0.85, 0.9, 1.0))
area("Rim", (-side * 0.8 * s, 0.4 * s, 1.0 * s), 160 * s * s, 1.2 * s, (1.0, 0.95, 0.9))
area("Top", (0, 0, 2.0 * s), 90 * s * s, 2.5 * s)

world = scene.world or bpy.data.worlds.new("W"); scene.world = world
world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (0.05, 0.05, 0.05, 1); bg.inputs[1].default_value = 0.6

try:
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 96
    scene.cycles.use_denoising = True
except Exception as e:
    print("engine", e)
scene.render.film_transparent = True
scene.render.resolution_x, scene.render.resolution_y = 1600, 938
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("WROTE", out)
