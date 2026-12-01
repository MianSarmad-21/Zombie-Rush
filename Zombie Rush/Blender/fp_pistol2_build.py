"""First-person pistol from the Sketchfab "Pistol Animations (BLENDER)" pack by martinezequielgorno (CC Attribution:
credit the author in the game). The working file Blender/FP_Pistol2_Source.blend holds the pack as imported, with the
black leather gloves kept, the watch removed and the forearms turned into thick near-black sleeves
(Blender/fp_sleeve_cloth.py). This script makes the game's first-person file from it:

  Assets/Models/2026-11-10_FPArms/FP_Pistol.fbx
      FP_Rig    the pack's armature, eye at the origin looking -Y, up +Z, in real metres (SCALE)
      meshes    Arms_Gloves, Arms_Sleeves and the pack's own pistol (Gun_Frame, Gun_Slide, Gun_Shell*, Gun_Bullet)
      Pistol_Rig our pistol's bones only, riding the pack's Weapon bone with its Muzzle on the pack gun's muzzle:
                the game puts its camera gun (hidden while these arms show) on that Gun bone, so shots and the
                muzzle flash leave from the pack gun's muzzle
      takes     FPPistol_Idle / _Fire / _Reload (the pack's full reload) / _Draw
  Assets/Models/2026-11-10_FPArms/FP_Pistol_Own/*.png   the textures (gun metallic maps converted to Unity's
                metallic + smoothness), read by GunSetupTools to make the materials

Run (from the project folder):
  blender -b Blender/FP_Pistol2_Source.blend -P Blender/fp_pistol2_build.py -- [--render DIR] [--export]
"""
import bpy, os, sys, math
import numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glove_leather

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
OUT_DIR = PROJECT + "/Assets/Models/2026-11-10_FPArms"
OWN_DIR = OUT_DIR + "/FP_Pistol_Own"
GUN_BLEND = PROJECT + "/Blender/Gun_Pistol.blend"
SCALE = 0.76                        # pack units -> metres (its hands are 1.3x life size; knuckle span becomes 8.5 cm)
HOLD_SHIFT = (0.03, -0.07, -0.38)      # the whole hold moved in the eye's frame after straightening: metres (right, up, forward)
HOLD_TILT = 0.0                     # extra muzzle-down tilt about the gun, degrees
STRAIGHTEN = True                   # turn the hold so the pistol is upright and points straight ahead
GLOVE_DETAIL = dict(lift=1.45, lift_add=0.018, normal_gain=1.8, detail=5.0, grain_amt=0.35)   # Blender/glove_leather.py
GAME_FOV_V = 0.0                    # 0: the game's own first-person view angle (WeaponHoldConfig.viewmodelFov, 55), as the rifle
GAME_FOV_V_DEFAULT = 55.0           # that angle, for the preview renders
PREVIEW_SIZE = (1920, 840)          # the game window's shape the previews are drawn at
_old_GAME_FOV_V = 40.0                   # the arms' view height in the game (degrees): the approved Blender view is 32.6 at 16:9;
                                    # wider keeps the pistol a little smaller on any screen
VIEW_ASPECT = (16, 9)               # the screen shape the approved view was judged at (its 55 deg spans the width)
GLOVE_SMOOTH = 0.2                  # matte black leather (more mirrors the sky in orange and white streaks)
SLEEVE_TILING = 2.0                 # cloth repeats on the sleeves (the preview's UV scale)
GUN_TONE = {"FP2_GunSlide": (1.9, (0.92, 0.96, 1.0)), "FP2_GunFrame": (1.6, (1.0, 1.0, 1.0))}   # brightness, tint
GUN_SCALE = 1.25                    # Pistol.fbx import scale in Unity (the hidden camera gun)
EYE_CAM = "RefCam"                  # the approved first-person view in the source file
TAKES = {"Idle": "FPPistol_Idle", "Fire": "FPPistol_Fire", "Reload_Complete": "FPPistol_Reload", "Draw": "FPPistol_Draw"}
MESHES = {"Object_8": "Arms_Gloves", "Object_9": "Arms_Sleeves", "Object_70": "Gun_Frame", "Object_71": "Gun_Slide",
          "Object_72": "Gun_Shell", "Object_73": "Gun_Shell2", "Object_74": "Gun_Bullet"}
MATERIALS = {"organic": "FP2_Gloves", "FP2_Sleeve": "FP2_Sleeve", "material": "FP2_GunFrame", "material_4": "FP2_GunSlide",
             "shell.001": "FP2_Shell", "shell.002": "FP2_Shell2", "bullet.002": "FP2_Bullet"}

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
for _i, _a in enumerate(argv):
    if _a == "--set":
        _k, _v = argv[_i + 1].split("=", 1)
        globals()[_k] = tuple(float(x) for x in _v.split(",")) if "," in _v else float(_v)
RENDER = argv[argv.index("--render") + 1] if "--render" in argv else None
def log(*a): print("[fppistol2]", *a, flush=True)
sc = bpy.context.scene
def upd(): bpy.context.view_layer.update()

arm = bpy.data.objects["GLTF_created_0"]
root = bpy.data.objects["Sketchfab_model"]
cam = bpy.data.objects[EYE_CAM]

# ------------------------------------------------------------------ 1. clean up
for n in ("Object_7", "Icosphere"):
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
for a in list(bpy.data.actions):
    if a.name not in TAKES: bpy.data.actions.remove(a)
for src, dst in TAKES.items():
    bpy.data.actions[src].name = dst
for o, n in MESHES.items(): bpy.data.objects[o].name = n
for m, n in MATERIALS.items():
    if m in bpy.data.materials: bpy.data.materials[m].name = n
arm.name = "FP_Rig"; arm.data.name = "FP_Rig"
arm.animation_data.action = bpy.data.actions["FPPistol_Idle"]; sc.frame_set(0); upd()

# ------------------------------------------------------------------ 2. eye space: the view camera at the origin, -Y ahead, +Z up, metres
E = cam.matrix_world.normalized()
R4 = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))   # camera (-Z ahead, +Y up) -> eye (-Y ahead, +Z up)
T = R4 @ Matrix.Scale(SCALE, 4) @ E.inverted()
root.matrix_world = T @ root.matrix_world
upd()
Mw = arm.matrix_world.copy()                           # its parents are not exported: the armature carries the eye space itself
arm.parent = None; arm.matrix_world = Mw
upd()

# straight hold: the whole rig turned about the gun so the pistol stands upright (no roll) and points straight ahead
# (no yaw), keeping only its pitch; the same turn on every frame, so the hands stay on the gun
if STRAIGHTEN:
    Wm = arm.matrix_world @ arm.pose.bones["Weapon_55"].matrix
    Wr = Wm.to_3x3().normalized(); gp = Wm.translation.copy()
    f0 = (Wr @ Vector((0, 0, 1))).normalized(); u0 = (Wr @ Vector((0, 1, 0))).normalized(); u0 = (u0 - f0 * u0.dot(f0)).normalized()
    pitch = math.asin(max(-1.0, min(1.0, f0.z)))
    f1 = Vector((0.0, -math.cos(pitch), math.sin(pitch)))          # eye space: -Y ahead, +Z up, +X left
    u1 = f1.cross(Vector((1, 0, 0))).normalized()
    def frame(f, u): return Matrix((f, u, f.cross(u))).transposed()
    Rc = frame(f1, u1) @ frame(f0, u0).transposed()
    yaw0 = math.degrees(math.atan2(-f0.x, -f0.y)); roll0 = math.degrees(math.atan2(-u0.x, u0.z))
    arm.matrix_world = Matrix.Translation(gp) @ Rc.to_4x4() @ Matrix.Translation(-gp) @ arm.matrix_world
    upd()
    log(f"straightened the pistol: yaw {yaw0:+.1f} -> 0, roll {roll0:+.1f} -> 0 deg (pitch {math.degrees(pitch):+.1f} kept)")
if HOLD_TILT or any(HOLD_SHIFT):
    Wm = arm.matrix_world @ arm.pose.bones["Weapon_55"].matrix; gp = Wm.translation.copy()
    tilt = Matrix.Rotation(math.radians(HOLD_TILT), 4, "X")       # eye +X is left: a positive turn about it dips the muzzle
    shift = Vector((-HOLD_SHIFT[0], -HOLD_SHIFT[2], HOLD_SHIFT[1]))
    arm.matrix_world = Matrix.Translation(gp + shift) @ tilt @ Matrix.Translation(-gp) @ arm.matrix_world
    upd()
    log(f"hold moved {HOLD_SHIFT} m (right, up, forward), tilted {HOLD_TILT:+.1f} deg")

# ------------------------------------------------------------------ 3. our pistol's bones on the pack's Weapon bone
dg = bpy.context.evaluated_depsgraph_get()
W = arm.matrix_world @ arm.pose.bones["Weapon_55"].matrix
Wr = W.to_3x3().normalized()
fwd, up = (Wr @ Vector((0, 0, 1))).normalized(), (Wr @ Vector((0, 1, 0))).normalized()
up = (up - fwd * up.dot(fwd)).normalized()
right = fwd.cross(up)
slide = bpy.data.objects["Gun_Slide"]; se = slide.evaluated_get(dg); sm = se.to_mesh()
gi = {g.index: g.name for g in slide.vertex_groups}
pts = [se.matrix_world @ sm.vertices[v.index].co for v in slide.data.vertices
       if v.groups and gi[max(v.groups, key=lambda g: g.weight).group] == "Slide_53"]
se.to_mesh_clear()
front = max(p.dot(fwd) for p in pts)
tip = [p for p in pts if p.dot(fwd) > front - 0.004]
muzzle = sum(tip, Vector()) / len(tip)
log(f"pack gun muzzle at eye-space {tuple(round(x, 3) for x in muzzle)} m, {(muzzle.length):.2f} m from the eye")

before = set(bpy.data.objects)
with bpy.data.libraries.load(GUN_BLEND, link=False) as (src, dst):
    dst.objects = ["Pistol_Rig"]
prig = dst.objects[0]; sc.collection.objects.link(prig)
prig.animation_data_clear()
for pb in prig.pose.bones: pb.matrix_basis = Matrix()
upd()
mz = prig.pose.bones["Muzzle"].head.copy() if "Muzzle" in prig.pose.bones else None   # armature space
mz0 = mz if mz is not None else Vector((0, -0.196, 0.046))
Rg = Matrix((-right, -fwd, up)).transposed()          # armature axes: -X right, -Y muzzle, +Z top
M = Matrix.Translation(muzzle - Rg @ (GUN_SCALE * mz0)) @ Rg.to_4x4() @ Matrix.Scale(GUN_SCALE, 4)
prig.parent = arm; prig.parent_type = "BONE"; prig.parent_bone = "Weapon_55"
upd(); prig.matrix_world = M; upd()
log(f"Pistol_Rig on Weapon_55; its Muzzle {(prig.matrix_world @ mz - muzzle).length * 1000 if mz is not None else -1:.1f} mm from the pack muzzle")

# ------------------------------------------------------------------ 4. textures for the game
def px(img):
    w, h = img.size
    return np.array(img.pixels[:], np.float32).reshape(h, w, 4)
def save(a, path, color):
    h, w = a.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
def tex_of(mat, socket):
    nt = mat.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    def walk(s):
        if not s.is_linked: return None
        n = s.links[0].from_node
        if n.type == "TEX_IMAGE": return n.image
        for i in n.inputs:
            r = walk(i)
            if r: return r
        return None
    return walk(bsdf.inputs[socket])
os.makedirs(OWN_DIR, exist_ok=True)
written = []
for mname in MATERIALS.values():
    if mname == "FP2_Sleeve" or mname not in bpy.data.materials: continue
    mat = bpy.data.materials[mname]
    base, nrm, rough = tex_of(mat, "Base Color"), tex_of(mat, "Normal"), tex_of(mat, "Roughness")
    if base is not None:
        a = px(base)
        if mname == "FP2_Gloves" and nrm is not None:  # leather: lifted a touch, stronger stitches, pebbled grain
            na = px(nrm)
            a[..., :3], na[..., :3] = glove_leather.leather(a[..., :3], na[..., :3], **GLOVE_DETAIL)
            save(na, f"{OWN_DIR}/{mname}_Normal.png", False); nrm = None; written.append(mname + "_Normal(leather)")
        if mname in GUN_TONE:                          # the gun a shade lighter than the black gloves (gunmetal / polymer grey)
            k, tint = GUN_TONE[mname]
            a[..., :3] = np.clip(a[..., :3] * k * np.array(tint, np.float32) + 0.02, 0, 1)
        save(a, f"{OWN_DIR}/{mname}_Albedo.png", True); written.append(mname + "_Albedo")
    if nrm is not None: save(px(nrm), f"{OWN_DIR}/{mname}_Normal.png", False); written.append(mname + "_Normal")
    if rough is not None and "metallicRoughness" in rough.name:
        a = px(rough); out = np.zeros_like(a)
        out[..., 0] = out[..., 1] = out[..., 2] = a[..., 2]   # glTF: blue = metallic, green = roughness
        out[..., 3] = 1.0 - a[..., 1]                         # Unity: alpha = smoothness
        save(out, f"{OWN_DIR}/{mname}_MetalSmooth.png", False); written.append(mname + "_MetalSmooth")
# the sleeve cloth (Blender/fp_sleeve_cloth.py) goes with them
import shutil, json
for n in ("FP2_Sleeve_Albedo.png", "FP2_Sleeve_Normal.png"):
    shutil.copyfile(f"{OUT_DIR}/Textures/{n}", f"{OWN_DIR}/{n}")
log("textures:", ", ".join(written))
# what the game needs to set the file up (GunSetupTools reads it): the view angle and the materials
cam_d = cam.data
fov_v = math.degrees(2 * math.atan(math.tan(cam_d.angle / 2) * VIEW_ASPECT[1] / VIEW_ASPECT[0])) if cam_d.sensor_fit == "AUTO" else math.degrees(cam_d.angle_y)
fov_h = math.degrees(cam_d.angle) if cam_d.sensor_fit == "AUTO" else 0.0   # Blender fits a wide frame by its width
spec = {"fov": GAME_FOV_V, "fovHorizontal": 0.0, "materials": [
    {"name": "FP2_Gloves", "albedo": "FP2_Gloves_Albedo.png", "normal": "FP2_Gloves_Normal.png", "smoothness": GLOVE_SMOOTH, "twoSided": True},
    {"name": "FP2_Sleeve", "albedo": "FP2_Sleeve_Albedo.png", "normal": "FP2_Sleeve_Normal.png", "smoothFromAlbedo": True, "tiling": SLEEVE_TILING, "twoSided": True},
] + [{"name": n, "albedo": f"{n}_Albedo.png", "normal": f"{n}_Normal.png", "metalSmooth": f"{n}_MetalSmooth.png"}
     for n in ("FP2_GunFrame", "FP2_GunSlide", "FP2_Shell", "FP2_Shell2", "FP2_Bullet")]}
with open(f"{OWN_DIR}/own.json", "w") as fh: json.dump(spec, fh, indent=1)
log(f"own.json: view {spec['fov']} deg vertical, {len(spec['materials'])} materials")

# ------------------------------------------------------------------ 5. preview from the eye (the game's vertical view angle from own.json)
if RENDER:
    os.makedirs(RENDER, exist_ok=True)
    c = bpy.data.objects.new("FP_Eye", bpy.data.cameras.new("FP_Eye")); sc.collection.objects.link(c)
    c.matrix_world = Matrix.Identity(4); c.rotation_euler = Vector((0, -1, 0)).to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(spec["fov"] or GAME_FOV_V_DEFAULT); c.data.clip_start = 0.02
    sc.camera = c; sc.render.resolution_x, sc.render.resolution_y = PREVIEW_SIZE
    for take, f in (("FPPistol_Idle", 10), ("FPPistol_Reload", 30), ("FPPistol_Draw", 4)):
        arm.animation_data.action = bpy.data.actions[take]; sc.frame_set(f)
        sc.render.filepath = os.path.join(RENDER, f"{take}.png"); bpy.ops.render.render(write_still=True)
    log("renders in", RENDER)

# ------------------------------------------------------------------ 6. export
if "--export" in argv:
    arm.animation_data.action = bpy.data.actions["FPPistol_Idle"]; sc.frame_set(0)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    keep = [arm, prig] + [bpy.data.objects[n] for n in MESHES.values()]
    for o in keep: o.hide_viewport = False; o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    outf = os.path.join(OUT_DIR, "FP_Pistol.fbx")
    bpy.ops.export_scene.fbx(filepath=outf, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    log("exported", outf)
