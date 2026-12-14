"""Builds Blender/Skins/<Gun>Skins.blend: the gun in every skin side by side, labelled, lit, ready to look at.

Run (from the project folder), with the gun's source file:
  blender -b Blender/FP_Pistol2_Source.blend -P Blender/gun_skin_showcase.py -- [--gun Pistol] [--icons]
  blender -b Blender/Gun_Rifle.blend          -P Blender/gun_skin_showcase.py -- --gun Rifle [--icons]
  --icons also renders each skin's shop icon to Blender/Skins/<Gun>/<Skin>/Icon.png: a level side view (muzzle right),
  see-through background, trimmed to the gun with a small margin.
  --original renders only the unskinned gun the same way, to Blender/Skins/<Gun>/Original/Icon.png (the workbench
  panel's big gun picture).
Then open Blender/Skins/<Gun>Skins.blend (it opens in Material Preview, looking at the row of guns).
The source blend is not changed.
"""
import os
import sys

import bpy
from mathutils import Matrix, Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS = os.path.join(PROJECT, "Assets", "Models")
# per gun: mesh objects -> texture part, each part's game texture prefix (under Assets/Models), how to pose the gun
GUNS = {
    "Pistol": dict(objects={"Object_70": "Frame", "Object_71": "Slide"},
                   tex={"Frame": "2026-11-10_FPArms/FP_Pistol_Own/FP2_GunFrame", "Slide": "2026-11-10_FPArms/FP_Pistol_Own/FP2_GunSlide"},
                   rig="GLTF_created_0", action="Idle", frame=10),
    "Rifle": dict(objects={"Rifle": "Body", "Magazine": "Body"}, tex={"Body": "2026-11-09_Guns/Rifle/Rifle"},
                  rig="Rifle_Rig", action=None, frame=1),
    # the first-person Remington (what players see most); its shell slot keeps its own material
    "Shotgun": dict(objects={"Gun_Remington": "Remington"}, tex={"Remington": "2026-11-10_FPArms/FP_Shotgun_Own/FP3_Remington"},
                    slot={"Remington": "FP3_Remington"}, rig="FP_Rig", action=None, frame=1, level=True),
}
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
GUN = argv[argv.index("--gun") + 1] if "--gun" in argv else "Pistol"
SPEC = GUNS[GUN]
SKINS = os.path.join(PROJECT, "Blender", "Skins", GUN)
OUT = os.path.join(PROJECT, "Blender", "Skins", f"{GUN}Skins.blend")
PARTS = SPEC["objects"]
NAMES = ["Original", "DesertCamo", "WornGold", "ToxicGlow", "Inferno", "Voltage", "Hazmat", "Quarantine", "PatientZero"]
LABELS = {"Original": "Original", "DesertCamo": "Desert Camo", "WornGold": "Worn Gold", "ToxicGlow": "Toxic Glow",
          "Inferno": "Inferno", "Voltage": "Voltage", "Hazmat": "Hazmat", "Quarantine": "Quarantine", "PatientZero": "Patient Zero"}
if "--skins" in argv:                       # --skins A,B,C: only these (plus the original)
    NAMES = ["Original"] + argv[argv.index("--skins") + 1].split(",")
NAMES = [n for n in NAMES if n == "Original" or os.path.isdir(os.path.join(SKINS, n))]
GAP = 0.48            # metres between guns
EMISSION_STRENGTH = 3.0
ICON_RENDER = 1024     # icon render size before trimming to the gun
ICON_MARGIN = 0.04     # space left around the gun, a fraction of its length
def log(*a): print("[skinshow]", *a, flush=True)

sc = bpy.context.scene
try:                      # true colours: AgX washes saturated paint (flames, goo) out to pastel
    sc.view_settings.view_transform = "Standard"
except TypeError as e:
    log("view transform:", e)
arm = bpy.data.objects[SPEC["rig"]]
if arm.animation_data is None: arm.animation_data_create()
arm.animation_data.action = bpy.data.actions[SPEC["action"]] if SPEC["action"] else None
if not SPEC["action"]:
    for pb in arm.pose.bones: pb.matrix_basis = Matrix()
sc.frame_set(SPEC["frame"])
bpy.context.view_layer.update()


def img(path, color):
    im = bpy.data.images.load(path, check_existing=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    return im


def material(skin, part):
    game = os.path.join(MODELS, SPEC["tex"][part])
    if skin == "Original":
        alb, ms, em = game + "_Albedo.png", game + "_MetalSmooth.png", None
    else:
        d = f"{SKINS}/{skin}/{GUN}_{skin}_{part}"
        alb, ms = d + "_Albedo.png", d + "_MetalSmooth.png"
        em = d + "_Emission.png" if os.path.exists(d + "_Emission.png") else None
    m = bpy.data.materials.new(f"{GUN}_{skin}_{part}"); m.use_nodes = True
    nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = img(alb, True); ta.location = (-700, 300)
    nt.links.new(ta.outputs["Color"], b.inputs["Base Color"])
    tm = nt.nodes.new("ShaderNodeTexImage"); tm.image = img(ms, False); tm.location = (-900, 0)
    sep = nt.nodes.new("ShaderNodeSeparateColor"); sep.location = (-600, 50)
    nt.links.new(tm.outputs["Color"], sep.inputs[0]); nt.links.new(sep.outputs["Red"], b.inputs["Metallic"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0; inv.location = (-600, -100)
    nt.links.new(tm.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = img(game + "_Normal.png", False); tn.location = (-900, -300)
    nm = nt.nodes.new("ShaderNodeNormalMap"); nm.location = (-600, -300)
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    if em:
        te = nt.nodes.new("ShaderNodeTexImage"); te.image = img(em, True); te.location = (-700, -550)
        nt.links.new(te.outputs["Color"], b.inputs["Emission Color"])
        b.inputs["Emission Strength"].default_value = EMISSION_STRENGTH
    return m


# frozen copies of the posed gun parts, moved so the gun sits upright at the origin
dg = bpy.context.evaluated_depsgraph_get()
frozen = {}     # object name -> (texture part, mesh)
for n, part in PARTS.items():
    o = bpy.data.objects[n]
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    me.transform(o.matrix_world)
    frozen[n] = (part, me)
if SPEC.get("level"):
    # the gun as the first-person file holds it is tipped a little: turn it about the side axis so the barrel
    # (the muzzle half, -Y) runs level
    import math
    import numpy as np
    P = np.array([v.co[:] for _, me in frozen.values() for v in me.vertices])
    front = P[P[:, 1] < np.median(P[:, 1])]
    slope = np.polyfit(front[:, 1], front[:, 2], 1)[0]           # z per y along the barrel
    turn = Matrix.Rotation(-math.atan(slope), 4, "X")
    for _, me in frozen.values(): me.transform(turn)
    log("levelled by", round(math.degrees(math.atan(slope)), 2), "deg")
pts = [v.co for _, me in frozen.values() for v in me.vertices]
lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
centre = (lo + hi) / 2
for _, me in frozen.values():
    me.transform(Matrix.Translation(Vector((-centre.x, -centre.y, -lo.z))))
size = hi - lo
K = max(size) / 0.383        # everything below was laid out for the pistol (0.383 long): scaled to this gun
GAP *= K
log("gun size", tuple(round(x, 3) for x in size), "layout scale", round(K, 2))

# a clean scene for the showcase
show = bpy.data.scenes.new(f"{GUN}Skins")
show.render.engine = "BLENDER_EEVEE"
world = bpy.data.worlds.new("SkinStudio"); world.use_nodes = True
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.05, 0.055, 0.06, 1)
show.world = world

for i, skin in enumerate(NAMES):
    x = (i - (len(NAMES) - 1) / 2) * GAP
    mats = {}
    for oname, (part, me) in frozen.items():
        if part not in mats: mats[part] = material(skin, part)
        m2 = me.copy()
        only = SPEC.get("slot", {}).get(part)          # a mesh with other materials: only that slot takes the skin
        if only and len(m2.materials) > 1:
            for i, mm in enumerate(m2.materials):
                if mm is not None and mm.name.split(".")[0] == only: m2.materials[i] = mats[part]
        else:
            m2.materials.clear(); m2.materials.append(mats[part])
        ob = bpy.data.objects.new(f"{skin}_{oname}", m2); show.collection.objects.link(ob)
        ob.location = (x, 0, 0)
        ob.rotation_euler = (0, 0, 1.5708)          # muzzle to the right as seen from the camera
    cu = bpy.data.curves.new(f"{skin}_Label", "FONT"); cu.body = LABELS[skin]; cu.align_x = "CENTER"; cu.size = 0.035 * K
    lab = bpy.data.objects.new(f"{skin}_Label", cu); show.collection.objects.link(lab)
    lab.location = (x, 0, -0.06 * K); lab.rotation_euler = (1.5708, 0, 0)
    lm = bpy.data.materials.new("Label"); lm.use_nodes = True
    next(n for n in lm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.8, 0.8, 0.8, 1)
    cu.materials.append(lm)


def light(name, energy, loc, sz):
    ld = bpy.data.lights.new(name, "AREA"); ld.energy = energy; ld.size = sz
    lo_ = bpy.data.objects.new(name, ld); show.collection.objects.link(lo_)
    lo_.location = Vector(loc) * K
    ld.size = sz * K; ld.energy = energy * K * K
    lo_.rotation_euler = (Vector((0, 0, 0.12 * K)) - lo_.location).to_track_quat("-Z", "Y").to_euler()


light("Key", 110, (0.4, -1.6, 0.7), 2.0)
light("Fill", 45, (-1.2, -1.2, 0.2), 1.5)
light("Rim", 90, (0.0, 1.2, 0.8), 2.0)
cd = bpy.data.cameras.new("ShowCam"); cd.lens = 50
cam = bpy.data.objects.new("ShowCam", cd); show.collection.objects.link(cam)
cam.location = Vector((0, -4.2, 0.3)) * K; cam.rotation_euler = (Vector((0, 0, 0.1 * K)) - cam.location).to_track_quat("-Z", "Y").to_euler()
show.camera = cam
show.render.resolution_x, show.render.resolution_y = 1920, 700

# only the showcase scene goes in the file
for wm in bpy.data.window_managers:
    for win in wm.windows: win.scene = show
for s in list(bpy.data.scenes):
    if s != show: bpy.data.scenes.remove(s)
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type == "VIEW_3D":
            sp = area.spaces.active
            sp.shading.type = "MATERIAL"
            sp.overlay.show_overlays = True
            r3 = sp.region_3d
            r3.view_location = (0, 0, 0.1)
            r3.view_rotation = (cam.rotation_euler.to_quaternion())
            r3.view_distance = 3.8 * K
            r3.view_perspective = "PERSP"
def trim(path, margin):
    """Crops a see-through render to the gun plus `margin` (a fraction of its larger side) and saves it back."""
    import numpy as np
    im = bpy.data.images.load(path)
    w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(im)
    ys, xs = np.nonzero(a[..., 3] > 0.02)
    if len(xs) == 0: return
    m = int(max(xs.max() - xs.min(), ys.max() - ys.min()) * margin)
    x0, x1 = max(0, xs.min() - m), min(w, xs.max() + 1 + m)
    y0, y1 = max(0, ys.min() - m), min(h, ys.max() + 1 + m)
    crop = np.ascontiguousarray(a[y0:y1, x0:x1])
    out = bpy.data.images.new("icon_trim", x1 - x0, y1 - y0, alpha=True)
    out.pixels.foreach_set(crop.ravel())
    out.filepath_raw = path; out.file_format = "PNG"; out.save()
    bpy.data.images.remove(out)


# shop icons: each skin alone, a straight side view (muzzle right, slide on top, no tilt), see-through background,
# trimmed to the gun -> Blender/Skins/<Skin>/Icon.png
ONLY_ORIGINAL = "--original" in argv
if "--icons" in argv or ONLY_ORIGINAL:
    ic = bpy.data.cameras.new("IconCam"); ic.type = "ORTHO"; ic.ortho_scale = 0.46 * K
    icam = bpy.data.objects.new("IconCam", ic); show.collection.objects.link(icam)
    show.render.film_transparent = True
    show.render.resolution_x = show.render.resolution_y = ICON_RENDER
    show.render.image_settings.color_mode = "RGBA"
    show.camera = icam
    labels = [o for o in show.collection.objects if o.name.endswith("_Label")]
    for o in labels: o.hide_render = True
    for i, skin in enumerate(NAMES):
        if (skin == "Original") != ONLY_ORIGINAL: continue
        os.makedirs(os.path.join(SKINS, skin), exist_ok=True)
        x = (i - (len(NAMES) - 1) / 2) * GAP
        for o in show.collection.objects:
            if o.type == "MESH": o.hide_render = not o.name.startswith(skin + "_")
        c = Vector((x, 0, size.z / 2))
        icam.location = c + Vector((0, -1.0 * K, 0)); icam.rotation_euler = (0.5 * 3.14159265, 0, 0)   # level, looking +Y
        show.render.filepath = os.path.join(SKINS, skin, "Icon.png")
        bpy.ops.render.render(scene=show.name, write_still=True)
        trim(show.render.filepath, ICON_MARGIN)
        log("icon", show.render.filepath)
    for o in show.collection.objects: o.hide_render = False
    show.render.film_transparent = False
    show.render.resolution_x, show.render.resolution_y = 1920, 700
    show.camera = cam
try:
    bpy.data.orphans_purge(do_recursive=True)
except Exception as e:
    log("purge skipped:", e)
os.makedirs(SKINS, exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=OUT, copy=True, compress=True)
log("saved", OUT)
