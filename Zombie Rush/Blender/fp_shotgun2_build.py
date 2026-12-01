"""First-person pump shotgun from the Sketchfab "FPS Arms remington (shotgun)" pack by ccransh (CC Attribution:
credit the author in the game). Source: Downloads/Guns_2026-11-28/Shotgun_FPS/source (the original FBX and textures,
fetched as the "source" download so the skinning is the author's own, not a glTF conversion).

Makes the game's first-person file, the same way as the pistol (fp_pistol2_build.py):

  Assets/Models/2026-11-10_FPArms/FP_Shotgun.fbx
      FP_Rig        the pack's armature, eye at the origin looking -Y, up +Z, in real metres (SCALE)
      meshes        Arms (black leather gloves, dark sleeves), Gun_Remington, Gun_Shell
      Shotgun_Rig   our shotgun's bones only, riding the pack's Body bone with its Muzzle on the Remington's muzzle:
                    the game puts its camera gun (hidden while these arms show) on that Gun bone, so shots and the
                    muzzle flash leave from the Remington
      takes         FPShotgun_Idle / _Fire (shot + pump) / _Reload (4 shells + pump) / _Draw (made here)
  Assets/Models/2026-11-10_FPArms/FP_Shotgun_Own/   textures and own.json (view angle, materials, clip lengths and
                    the weapon's numbers), read by GunSetupTools

Run (from the project folder):
  blender -b -P Blender/fp_shotgun2_build.py -- [--render DIR] [--export] [--save] [--set NAME=value]
"""
import bpy, os, sys, math, json
import numpy as np
from mathutils import Matrix, Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
SRC = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/Shotgun_FPS/source"
SRC_FBX = SRC + "/source/Arm_remington.fbx"
TEX = SRC + "/textures/"
OUT_DIR = PROJECT + "/Assets/Models/2026-11-10_FPArms"
OWN_DIR = OUT_DIR + "/FP_Shotgun_Own"
GUN_BLEND = PROJECT + "/Blender/Gun_Shotgun.blend"
SAVE_BLEND = PROJECT + "/Blender/FP_Shotgun2.blend"

SCALE = 0.82                        # pack units -> metres (its Remington is 1.21 long; a real 870 is about 1.0 m)
WRIST_AT = (-0.148, -0.206, -0.225) # the right wrist in eye space (x left, y back, z up): the AK's (FP_Rifle j_wrist_ri)
HOLD_SHIFT = (0.03, 0.09, 0.0)      # then the whole hold moved in the eye's frame: metres (right, up, forward); the
                                    # shotgun's hand sits further back on the gun than the AK's, so it rides higher
PITCH = 0.0                         # barrel pitch after straightening, degrees (+ = muzzle up); the AK is level
GUN_SCALE = 1.0                     # Shotgun.fbx import scale in Unity (the hidden camera gun)
SKIN_SHIFT = 260                    # pixels down the arm texture from the bare-skin band to the sleeve cloth copied over it
DRAW_FRAMES = 28                    # the made draw take (60 fps): arms swing up from below the view
DRAW_DROP = (0.05, -0.16)           # where the draw starts: the hold moved (back, up) in eye-space metres
DRAW_TILT = 15.0                    # and the muzzle dipped by this much, degrees (the long barrel swings far)
FIRE_SPEED = 1.15                   # the shot + pump take sped up by this much in the game
RELOAD_SPEED = 1.52                 # the 4-shell reload (6.8 s in the pack) sped up by this much
WEAPON = dict(name="Pump Shotgun", magazineSize=4, maxReserveAmmo=24)   # fireRate and reloadTime come from the takes
GAME_FOV_V = 0.0                    # 0: the game's own first-person view angle (WeaponHoldConfig.viewmodelFov, 55)
PREVIEW_FOV = 55.0
PREVIEW_SIZE = (1920, 840)
ARMS_TWO_SIDED = True               # the camera sees into the open sleeve end
TAKES = {"SG_FPS_Idle": "FPShotgun_Idle", "SG_FPS_Shot": "FPShotgun_Fire", "SG_FPS_Reload": "FPShotgun_Reload"}
MESHES = {"mesh": "Arms", "main": "Gun_Remington", "12ge_low": "Gun_Shell"}
MATERIALS = {"Mat": "FP3_Arms", "remington": "FP3_Remington", "12ge": "FP3_Shell"}
MAPS = {"FP3_Arms": dict(color="armCcolor.png", rough="armcRoughness.png", normal="armCNormal.png"),
        "FP3_Remington": dict(color="remington_Base_Color.jpg", rough="remington_Roughness.jpg", normal="remington_Normal_DirectX.jpg",
                              metal="remington_Metallic.jpg", ao="remington_Mixed_AO.jpg"),
        "FP3_Shell": dict(color="12ge_Base_Color.png", rough="12ge_Roughness.png", normal="12ge_Normal_DirectX.png",
                          metal="12ge_Metallic.png", ao="12ge_Mixed_AO.png")}

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for _i, _a in enumerate(argv):
    if _a == "--set":
        _k, _v = argv[_i + 1].split("=", 1)
        globals()[_k] = tuple(float(x) for x in _v.split(",")) if "," in _v else float(_v)
RENDER = argv[argv.index("--render") + 1] if "--render" in argv else None
def log(*a): print("[fpshotgun2]", *a, flush=True)
def upd(): bpy.context.view_layer.update()

# ------------------------------------------------------------------ 1. a clean scene with the pack in it
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
sc = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=SRC_FBX)
sc.render.fps, sc.render.fps_base = 60, 1.0
arm = bpy.data.objects["Armature"]
for a in list(bpy.data.actions):
    short = a.name.split("|")[-1]
    if short in TAKES: a.name = TAKES[short]
    else: bpy.data.actions.remove(a)
# the importer keys the armature object's own transform in every take: those keys would undo the eye-space move
for a in bpy.data.actions:
    for layer in a.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in [fc for fc in cb.fcurves if not fc.data_path.startswith("pose.")]: cb.fcurves.remove(fc)
for o, n in MESHES.items(): bpy.data.objects[o].name = n
for m, n in MATERIALS.items(): bpy.data.materials[m].name = n
arm.name = "FP_Rig"; arm.data.name = "FP_Rig"
arm.animation_data_create(); arm.animation_data.action = bpy.data.actions["FPShotgun_Idle"]
sc.frame_set(1); upd()
tops = [pb for pb in arm.pose.bones if pb.parent is None]   # the arms' Root and the gun's Body are separate trees
log("top bones:", ", ".join(pb.name for pb in tops))

# ------------------------------------------------------------------ 2. textures (game files and the preview materials)
def px(path):
    img = bpy.data.images.load(path, check_existing=True); w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, 4); bpy.data.images.remove(img); return a
def save(a, path, color):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
os.makedirs(OWN_DIR, exist_ok=True)
files = {}
for mname, mp in MAPS.items():
    col, rough, nrm = px(TEX + mp["color"]), px(TEX + mp["rough"]), px(TEX + mp["normal"])
    nrm[..., 1] = 1.0 - nrm[..., 1]                         # DirectX normal map -> OpenGL (Unity, Blender)
    if mname == "FP3_Arms":
        # the bare forearm band between glove cuff and sleeve: sleeve cloth copied over it (colour and normal)
        r, g, bl = col[..., 0], col[..., 1], col[..., 2]
        skin = (r > 0.22) & (r > g * 1.2) & (r - bl > 0.10)
        for _ in range(3):                                  # catch the blended edge pixels too
            skin = skin | np.roll(skin, 1, 0) | np.roll(skin, -1, 0) | np.roll(skin, 1, 1) | np.roll(skin, -1, 1)
        ys, xs = np.nonzero(skin)                            # rows run bottom-up: down the texture is a smaller row
        src = np.clip(ys - SKIN_SHIFT, 0, col.shape[0] - 1)
        col[ys, xs, :3] = col[src, xs, :3]; nrm[ys, xs, :3] = nrm[src, xs, :3]; rough[ys, xs, :3] = rough[src, xs, :3]
        log(f"arms: {len(ys)} skin pixels covered with sleeve cloth")
        col[..., 3] = 1.0 - rough[..., 0]                    # smoothness in the albedo's alpha
        save(col, f"{OWN_DIR}/{mname}_Albedo.png", True)
        files[mname] = dict(albedo=f"{mname}_Albedo.png", normal=f"{mname}_Normal.png", smoothFromAlbedo=True, twoSided=ARMS_TWO_SIDED)
    else:
        col[..., 3] = 1.0
        save(col, f"{OWN_DIR}/{mname}_Albedo.png", True)
        met = px(TEX + mp["metal"]); ms = np.zeros_like(met)
        ms[..., 0] = ms[..., 1] = ms[..., 2] = met[..., 0]; ms[..., 3] = 1.0 - rough[..., 0]
        save(ms, f"{OWN_DIR}/{mname}_MetalSmooth.png", False)
        ao = px(TEX + mp["ao"]); ao[..., 1] = ao[..., 2] = ao[..., 0]; ao[..., 3] = 1.0
        save(ao, f"{OWN_DIR}/{mname}_Occlusion.png", False)    # GunSetupTools picks it up next to the albedo
        files[mname] = dict(albedo=f"{mname}_Albedo.png", normal=f"{mname}_Normal.png", metalSmooth=f"{mname}_MetalSmooth.png")
    save(nrm, f"{OWN_DIR}/{mname}_Normal.png", False)
    # the preview material from the same files
    m = bpy.data.materials[mname]; m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes):
        if n.type not in ("BSDF_PRINCIPLED", "OUTPUT_MATERIAL"): nt.nodes.remove(n)
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    def node(f, noncolor):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(f"{OWN_DIR}/{f}", check_existing=True)
        if noncolor: n.image.colorspace_settings.name = "Non-Color"
        return n
    ta = node(files[mname]["albedo"], False); nt.links.new(ta.outputs["Color"], bsdf.inputs["Base Color"])
    inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
    if "metalSmooth" in files[mname]:
        tm = node(files[mname]["metalSmooth"], True)
        nt.links.new(tm.outputs["Color"], bsdf.inputs["Metallic"]); nt.links.new(tm.outputs["Alpha"], inv.inputs[1])
    else:
        nt.links.new(ta.outputs["Alpha"], inv.inputs[1])
    nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
    tn = node(files[mname]["normal"], True); nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    if ARMS_TWO_SIDED: m.use_backface_culling = False
log("textures:", ", ".join(sorted(files)))

# ------------------------------------------------------------------ 3. eye space: Head_Cam at the origin, -Y ahead, +Z up, metres
E = arm.matrix_world @ arm.pose.bones["Head_Cam"].matrix
look = (E.to_3x3() @ Vector((0, 0, 1))).normalized()    # the pack's camera bone: its Z axis runs along the view
log(f"pack eye at {tuple(round(x, 3) for x in E.translation)}, looking {tuple(round(x, 2) for x in look)} (must be -Y)")
arm.matrix_world = Matrix.Scale(SCALE, 4) @ Matrix.Translation(-E.translation) @ arm.matrix_world
upd()

def gun_axes():
    """The Remington's forward and top directions and its muzzle, from its barrel vertices (Body bone) now."""
    dg = bpy.context.evaluated_depsgraph_get()
    g = bpy.data.objects["Gun_Remington"]; ge = g.evaluated_get(dg); gm = ge.to_mesh()
    V = np.array([(ge.matrix_world @ v.co)[:] for v in gm.vertices]); ge.to_mesh_clear()
    c = V.mean(0); _, _, vt = np.linalg.svd(V - c, full_matrices=False)
    f = Vector(vt[0]); f = -f if f.y > 0 else f
    u = Vector(vt[1]); u = -u if u.z < 0 else u; u = (u - f * u.dot(f)).normalized()
    p = (V - c) @ np.array(f)
    tip = Vector(V[p > p.max() - 0.006].mean(0))
    return f.normalized(), u, tip

# straight hold: the whole rig turned about the grip so the barrel points straight ahead, upright, at PITCH
f0, u0, _ = gun_axes()
gp = (arm.matrix_world @ arm.pose.bones["Body"].matrix).translation.copy()
p1 = math.radians(PITCH)
f1 = Vector((0.0, -math.cos(p1), math.sin(p1))); u1 = f1.cross(Vector((1, 0, 0))).normalized()
def frame(f, u): return Matrix((f, u, f.cross(u))).transposed()
Rc = frame(f1, u1) @ frame(f0, u0).transposed()
yaw0 = math.degrees(math.atan2(-f0.x, -f0.y)); pitch0 = math.degrees(math.asin(f0.z)); roll0 = math.degrees(math.atan2(-u0.x, u0.z))
arm.matrix_world = Matrix.Translation(gp) @ Rc.to_4x4() @ Matrix.Translation(-gp) @ arm.matrix_world
upd()
log(f"straightened: yaw {yaw0:+.1f}, pitch {pitch0:+.1f}, roll {roll0:+.1f} -> 0, {PITCH:+.1f}, 0 deg")
# the right wrist onto the AK's, then HOLD_SHIFT
wr = arm.matrix_world @ arm.pose.bones["Hand_R"].head
move = Vector(WRIST_AT) - wr + Vector((-HOLD_SHIFT[0], -HOLD_SHIFT[2], HOLD_SHIFT[1]))
arm.matrix_world = Matrix.Translation(move) @ arm.matrix_world
upd()
log(f"hold moved {tuple(round(x, 3) for x in move)} m (eye x left, y back, z up); right wrist now {tuple(round(x, 3) for x in arm.matrix_world @ arm.pose.bones['Hand_R'].head)}")

# ------------------------------------------------------------------ 4. our shotgun's bones on the pack's Body bone
fwd, up, muzzle = gun_axes()
right = fwd.cross(up)
log(f"Remington muzzle at eye-space {tuple(round(x, 3) for x in muzzle)} m")
with bpy.data.libraries.load(GUN_BLEND, link=False) as (src, dst):
    dst.objects = ["Shotgun_Rig"]
srig = dst.objects[0]; sc.collection.objects.link(srig)
srig.animation_data_clear()
for pb in srig.pose.bones: pb.matrix_basis = Matrix()
upd()
mz0 = srig.data.bones["Muzzle"].head_local.copy()
Rg = Matrix((-right, -fwd, up)).transposed()             # armature axes: -X right, -Y muzzle, +Z top
M = Matrix.Translation(muzzle - Rg @ (GUN_SCALE * mz0)) @ Rg.to_4x4() @ Matrix.Scale(GUN_SCALE, 4)
srig.parent = arm; srig.parent_type = "BONE"; srig.parent_bone = "Body"
upd(); srig.matrix_world = M; upd()
log(f"Shotgun_Rig on Body; its Muzzle {(srig.matrix_world @ mz0 - muzzle).length * 1000:.1f} mm from the Remington's muzzle")

# ------------------------------------------------------------------ 5. the draw take: the idle's first frames, swung up from below
idle = bpy.data.actions["FPShotgun_Idle"]
frames = []
for f in range(1, DRAW_FRAMES + 1):
    sc.frame_set(f); frames.append({pb.name: pb.matrix_basis.copy() for pb in arm.pose.bones})
arm.animation_data.action = None                         # posed by hand below: no action may overwrite it
poses = []
for i, basis in enumerate(frames):
    k = (1.0 - i / (DRAW_FRAMES - 1)) ** 2               # 1 at the start -> 0 at the idle: quick rise, soft settle
    for pb in arm.pose.bones: pb.matrix_basis = basis[pb.name]
    upd()
    grip = (arm.matrix_world @ arm.pose.bones["Body"].matrix).translation
    off = Vector((0.0, DRAW_DROP[0] * k, DRAW_DROP[1] * k))   # eye space: y back, z up
    turn = Matrix.Translation(grip + off) @ Matrix.Rotation(math.radians(DRAW_TILT * k), 4, "X") @ Matrix.Translation(-grip)
    Mi = arm.matrix_world.inverted() @ turn @ arm.matrix_world
    targets = {pb.name: Mi @ pb.matrix for pb in tops}      # every tree turned the same way: arms stay on the gun
    for pb in tops: pb.matrix = targets[pb.name]
    upd()
    poses.append(dict(basis, **{pb.name: pb.matrix_basis.copy() for pb in tops}))
draw = bpy.data.actions.new("FPShotgun_Draw")
arm.animation_data.action = draw
for i, basis in enumerate(poses):
    for pb in arm.pose.bones:
        pb.matrix_basis = basis[pb.name]
        pb.keyframe_insert("location", frame=i + 1)
        pb.keyframe_insert("rotation_quaternion" if pb.rotation_mode == "QUATERNION" else "rotation_euler", frame=i + 1)
        pb.keyframe_insert("scale", frame=i + 1)
log(f"draw take: {DRAW_FRAMES} frames ({DRAW_FRAMES / 60:.2f} s), {len(tops)} top bones swung")
arm.animation_data.action = idle; sc.frame_set(1)

# ------------------------------------------------------------------ 6. what the game needs (GunSetupTools reads own.json)
lens = {n: (bpy.data.actions[n].frame_range[1] - bpy.data.actions[n].frame_range[0]) / 60.0 for n in
        ("FPShotgun_Idle", "FPShotgun_Fire", "FPShotgun_Reload", "FPShotgun_Draw")}
fire_len = lens["FPShotgun_Fire"] / FIRE_SPEED
spec = {"fov": GAME_FOV_V, "fovHorizontal": 0.0,
        "fireLength": round(fire_len, 3), "drawLength": round(lens["FPShotgun_Draw"], 3),
        "weapon": dict(WEAPON, fireRate=round(1.0 / fire_len, 3), reloadTime=round(lens["FPShotgun_Reload"] / RELOAD_SPEED, 2)),
        "materials": [dict(name=n, **files[n]) for n in ("FP3_Arms", "FP3_Remington", "FP3_Shell")]}
spec["materials"][0]["smoothness"] = 1.0
with open(f"{OWN_DIR}/own.json", "w") as fh: json.dump(spec, fh, indent=1)
log(f"own.json: fire {spec['fireLength']} s ({spec['weapon']['fireRate']}/s), reload {spec['weapon']['reloadTime']} s, "
    f"draw {spec['drawLength']} s, takes {', '.join(f'{k} {v:.2f}s' for k, v in lens.items())}")

# ------------------------------------------------------------------ 7. the eye camera (the game's view angle) and a plain light
c = bpy.data.objects.new("FP_Eye", bpy.data.cameras.new("FP_Eye")); sc.collection.objects.link(c)
c.matrix_world = Matrix.Identity(4); c.rotation_euler = Vector((0, -1, 0)).to_track_quat("-Z", "Y").to_euler()
c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(spec["fov"] or PREVIEW_FOV); c.data.clip_start = 0.02
sc.camera = c; sc.render.resolution_x, sc.render.resolution_y = PREVIEW_SIZE
w = bpy.data.worlds.new("Preview"); w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.32, 0.34, 0.37, 1); sc.world = w
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 3.0
sun.rotation_euler = (math.radians(55), math.radians(10), math.radians(-30)); sc.collection.objects.link(sun)
try: sc.render.engine = "BLENDER_EEVEE"
except TypeError: pass
if RENDER:
    os.makedirs(RENDER, exist_ok=True)
    for take, f in (("FPShotgun_Idle", 1), ("FPShotgun_Fire", 30), ("FPShotgun_Reload", 51), ("FPShotgun_Reload", 366), ("FPShotgun_Draw", 10)):
        arm.animation_data.action = bpy.data.actions[take]; sc.frame_set(f)
        sc.render.filepath = os.path.join(RENDER, f"{take}_{f}.png"); bpy.ops.render.render(write_still=True)
    arm.animation_data.action = idle; sc.frame_set(1)
    log("renders in", RENDER)

if "--save" in argv:
    for a in bpy.data.actions: a.use_fake_user = True    # every take kept in the file, not only the active one
    bpy.ops.wm.save_as_mainfile(filepath=SAVE_BLEND, copy=True)
    log("saved", SAVE_BLEND)

# ------------------------------------------------------------------ 8. export
if "--export" in argv:
    arm.animation_data.action = idle; sc.frame_set(1)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    keep = [arm, srig] + [bpy.data.objects[n] for n in MESHES.values()]
    for o in keep: o.hide_viewport = False; o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    outf = os.path.join(OUT_DIR, "FP_Shotgun.fbx")
    bpy.ops.export_scene.fbx(filepath=outf, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    log("exported", outf)
