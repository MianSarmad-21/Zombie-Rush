"""Preview of the AK on the CC BY "AK-74M Animations (BLENDER)" arms by LokitoBlu (martinezequielgorno), to compare
with the current AK arms before anything goes into the game. Nothing is exported.

Run (the pack file is only read):
  blender -b "<Downloads>/Guns_2026-12-13_AK74M/AK74M_Animations.blend" -P Blender/fp_ak74m_preview.py -- OUT_DIR [--debug]

What it does:
  1. scales the pack so its hands match the pistol arms (KNUCKLE_SPAN), the same people holding every gun.
  2. swaps the pack's bare arms for the pistol's finished black leather gloves and sleeves (same skeleton, same artist):
     Object_8 / Object_9 from Blender/FP_Pistol2_Source.blend, fitted onto the pack's rest pose.
  3. puts our AK (Blender/Gun_Rifle.blend) on the pack's Gun bone where the pack's AK-74M sits (magazine on magazine,
     barrel on barrel); our magazine follows the pack's magazine bone in the reloads.
  4. places the eye on the pack's camera bone so that, in the idle, our AK sits exactly where the current AK sits in front
     of the eye (CURRENT_GUN, from Blender/fp_pack_rifle.py); EYE_SHIFT moves the whole hold from there.
  5. renders from the eye at the game's view angle (55 deg vertical): one picture per take and an 8-frame strip of each.
  --debug also shows the pack's own AK-74M in red over ours, to check the fit.
"""
import bpy, os, sys, math
import numpy as np
from mathutils import Matrix, Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
GUN_BLEND = PROJECT + "/Blender/Gun_Rifle.blend"
PISTOL_BLEND = PROJECT + "/Blender/FP_Pistol2_Source.blend"
PISTOL_ARMS = ("Object_8", "Object_9")          # gloves (organic + FP2_Sleeve) and sleeves (FP2_Sleeve)
TEX = PROJECT + "/Assets/Models/2026-11-10_FPArms"

# ------------------------------------------------------------------ tuning
KNUCKLE_SPAN = 0.085                # metres from index to pinky knuckle (the pistol arms)
CURRENT_GUN = (-0.121, -0.344, -0.217)   # current AK Gun bone in eye space, metres (x left, y back, z up); muzzle -Y
EYE_SHIFT = (0.0, 0.0, 0.0)         # metres (right, up, forward) added to the whole hold after matching
GUN_NUDGE = (0.0, 0.0, 0.0)         # our AK moved in the pack's Gun-bone space, metres (side, up, forward)
LEFT_SHIFT = (-0.02, 0.035, -0.02)  # left hand moved while it holds the gun, metres in the pack's Gun frame (left, up, forward)
LEFT_ROLL = 0.0                     # left hand rolled about the barrel while holding, degrees (negative: under the handguard)
LEFT_TILT = 0.0                     # left hand tipped about its wrist while holding, degrees (positive: fingers toward the muzzle)
LEFT_PIVOT_UP = -0.03               # height of that roll axis in the Gun frame, metres (the handguard's middle)
L_SHOULDER_SHIFT = (0.133, 0.02, 0.015)  # left shoulder moved in front of the eye, metres (right, up, forward): a steeper forearm
LEFT_NEAR, LEFT_FAR = 0.03, 0.09    # metres from its hold: full adjustment within NEAR, none past FAR (reload moves stay)
CALM_SHARE = 0.95                   # share of the pack's reload swing taken out (GUN_CALM)
GUN_CALM = {"Reload_Fast": CALM_SHARE, "Reload_Complete": CALM_SHARE}   # share of the gun's swing (seen from the eye) taken out per pack take:
                                    # the gun stays low and the magazine swap stays in view
RELOAD_TAKES = ("Reload_Fast", "Reload_Complete")   # takes that get the reload pose below, on top of the calmed swing
RELOAD_CANT = 15.0                  # gun canted about the barrel at the reload's middle, degrees
RELOAD_PITCH = 18.0                 # muzzle raised, degrees
RELOAD_YAW = 25.0                    # muzzle turned left, degrees (the magazine well toward the eye)
RELOAD_MOVE = (-0.04, 0.10, 0.0)    # gun moved from the eye, metres (right, up, forward)
RELOAD_EASE = (0.15, 0.85)          # the pose eases in until, and out from, these shares of the take
FOV = 55.0                          # WeaponHoldConfig.viewmodelFov
SIZE = (1280, 720)
RELOAD_SOURCE = "Reload_Complete"   # the pack take behind the reload: Reload_Complete (with the bolt pull) or Reload_Fast
TAKES = [("Idle", "Idle"), ("Fire", "Shot"), ("Reload", RELOAD_SOURCE), ("Draw", "Draw")]
STILL = {"Idle": 0.0, "Fire": 0.15, "Reload": 0.35, "Draw": 0.6}   # where in each take the single picture is

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else ""
DEBUG = "--debug" in argv
QUICK = "--quick" in argv               # only the idle and one reload picture
RELOAD_ONLY = "--reload" in argv        # only the reload picture and strip
BUILD_ONLY = "--build-only" in argv     # set up the scene and stop (for a live Blender)
for _i, _a in enumerate(argv):
    if _a == "--set":
        _k, _v = argv[_i + 1].split("=", 1)
        globals()[_k] = tuple(float(x) for x in _v.split(",")) if "," in _v else float(_v)
def log(*a): print("[ak74m]", *a, flush=True)
sc = bpy.context.scene
def upd(): bpy.context.view_layer.update()
if OUT and not OUT.startswith("--"): os.makedirs(OUT, exist_ok=True)

rig = bpy.data.objects["Hands"]
pack_ak = bpy.data.objects["AK-74M"]
rig.animation_data_create()
def set_take(name):
    a = bpy.data.actions[name]; rig.animation_data.action = a
    if hasattr(rig.animation_data, "action_slot") and a.slots: rig.animation_data.action_slot = a.slots[0]
    return a
def bw(n):
    return rig.matrix_world @ rig.pose.bones[n].matrix

# ------------------------------------------------------------------ 1. scale
rest_head = {b.name: rig.matrix_world @ b.head_local for b in rig.data.bones}
span_units = (rest_head["r_index_low"] - rest_head["r_pinky_low"]).length
S = KNUCKLE_SPAN / span_units
log(f"knuckle span {span_units:.3f} units -> {S:.5f} m per unit")

# ------------------------------------------------------------------ 2. the pistol's gloves and sleeves
with bpy.data.libraries.load(PISTOL_BLEND, link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n in PISTOL_ARMS or n == "GLTF_created_0"]
for o in dst.objects: sc.collection.objects.link(o)
p_rig = next(o for o in dst.objects if o.type == "ARMATURE")
def strip(n):
    head, _, tail = n.rpartition("_")
    return head if tail.isdigit() and head else n
p_head = {strip(b.name): p_rig.matrix_world @ b.head_local for b in p_rig.data.bones}
common = [n for n in rest_head if n in p_head and n.startswith(("l_", "r_"))]
A = np.array([p_head[n] for n in common]); B = np.array([rest_head[n] for n in common])
ma, mb = A.mean(0), B.mean(0); A0, B0 = A - ma, B - mb
U, D, Vt = np.linalg.svd(B0.T @ A0)
d = np.sign(np.linalg.det(U @ Vt)); Dm = np.diag([1, 1, d])
R = U @ Dm @ Vt; k = (D * np.diag(Dm)).sum() / (A0 ** 2).sum()
t = mb - k * R @ ma
fit = np.linalg.norm((k * (R @ A.T)).T + t - B, axis=1)
log(f"pistol arms fitted on {len(common)} bones: scale {k:.3f}, worst bone {fit.max():.3f} units, mean {fit.mean():.3f}")
T = Matrix(((*(k * R[0]), t[0]), (*(k * R[1]), t[1]), (*(k * R[2]), t[2]), (0, 0, 0, 1)))
new_arms = []
for n in PISTOL_ARMS:
    o = bpy.data.objects[n]
    me = o.data.copy(); me.transform(rig.matrix_world.inverted() @ T @ o.matrix_world)
    a = bpy.data.objects.new("FP_" + n, me); sc.collection.objects.link(a)
    for g in o.vertex_groups:           # the names come with the mesh data: rename them to the pack's bones
        (a.vertex_groups.get(g.name) or a.vertex_groups.new(name=g.name)).name = strip(g.name)
    a.parent = rig; a.matrix_parent_inverse = Matrix()
    m = a.modifiers.new("Armature", "ARMATURE"); m.object = rig
    new_arms.append(a)
for o in list(dst.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.data.objects.remove(bpy.data.objects["Leather Gloves"], do_unlink=True)
for n in ("Sphere", "Circle.001", "smd_bone_vis", "Circle"):
    if n in bpy.data.objects: bpy.data.objects[n].hide_render = True
for o in bpy.data.objects:
    if o.type == "LIGHT": o.hide_render = True
# preview materials as the game draws the pistol arms: black glove textures, tiled black cloth
def lit(name, albedo, normal, tiling=1.0, rough=0.8):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    bs = next(x for x in nt.nodes if x.type == "BSDF_PRINCIPLED"); bs.inputs["Roughness"].default_value = rough
    uv = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (tiling, tiling, 1)
    nt.links.new(uv.outputs["UV"], mp.inputs["Vector"])
    ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load(albedo, check_existing=True)
    nt.links.new(mp.outputs[0], ta.inputs[0]); nt.links.new(ta.outputs[0], bs.inputs["Base Color"])
    tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(normal, check_existing=True); tn.image.colorspace_settings.name = "Non-Color"
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(mp.outputs[0], tn.inputs[0]); nt.links.new(tn.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], bs.inputs["Normal"])
    return m
GLOVE = lit("Prev_Glove", TEX + "/FP_Pistol_Own/FP2_Gloves_Albedo.png", TEX + "/FP_Pistol_Own/FP2_Gloves_Normal.png", 1.0, 0.75)
SLEEVE = lit("Prev_Sleeve", TEX + "/Textures/FP2_Sleeve_Albedo.png", TEX + "/Textures/FP2_Sleeve_Normal.png", 2.0, 0.9)
for a in new_arms:
    for s in a.material_slots:
        s.material = GLOVE if s.material and s.material.name.split(".")[0] == "organic" else SLEEVE

# ------------------------------------------------------------------ 3. our AK on the pack's Gun bone
with bpy.data.libraries.load(GUN_BLEND, link=False) as (src, dst):
    dst.objects = [n for n in src.objects if n in ("Rifle_Rig", "Rifle", "Magazine")]
for o in dst.objects: sc.collection.objects.link(o)
gun = bpy.data.objects["Rifle_Rig"]
if gun.animation_data: gun.animation_data.action = None
for pb in gun.pose.bones: pb.matrix_basis = Matrix()
GB = gun.data.bones["Gun"].matrix_local; MB = gun.data.bones["Mag"].matrix_local
# our gun space: muzzle -Y, up +Z, side X.  pack Gun-bone space: muzzle +Z, up +Y, side X (measured).
ROT = Matrix.Rotation(-math.pi / 2, 4, "X")
# magazine on magazine: our mag box centre (gun space, metres) onto the pack's mag box centre (Gun space, units)
set_take("Idle"); sc.frame_set(0); upd()
G0 = bw("Gun")
dg = bpy.context.evaluated_depsgraph_get()
def box(obj, space, group=None):
    ev = obj.evaluated_get(dg); me = ev.to_mesh()
    gi = obj.vertex_groups[group].index if group else None
    pts = [space @ (obj.matrix_world @ v.co) for v in me.vertices
           if gi is None or any(g.group == gi and g.weight > 0.5 for g in obj.data.vertices[v.index].groups)]
    ev.to_mesh_clear()
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])
pmn, pmx = box(pack_ak, G0.inverted(), "Magazine")
amn, amx = box(pack_ak, G0.inverted())
mag_obj = bpy.data.objects["Magazine"]
omn, omx = box(mag_obj, (gun.matrix_world @ GB).inverted())
rmn, rmx = box(bpy.data.objects["Rifle"], (gun.matrix_world @ GB).inverted())
log(f"pack AK length {amx.z - amn.z:.2f} units = {(amx.z - amn.z) * S:.3f} m at that scale; our AK {rmx.y - rmn.y:.3f} m")
ours_top = ROT @ Vector(((omn.x + omx.x) / 2, (omn.y + omx.y) / 2, omx.z))     # our mag top centre, in pack axes (m)
pack_top = Vector(((pmn.x + pmx.x) / 2, pmx.y, (pmn.z + pmx.z) / 2))           # pack mag top centre (units)
OFF = Matrix.Translation(pack_top + Vector(GUN_NUDGE) / S) @ Matrix.Scale(1 / S, 4) @ Matrix.Translation(-ours_top) @ ROT
gun.parent = rig; gun.parent_type = "BONE"; gun.parent_bone = "Gun"; upd()
gun.matrix_world = G0 @ OFF @ GB.inverted(); upd()
# the pack stays at its own size (its IK and Child Of constraints break when the rig is scaled): our AK and the eye
# are scaled to it instead, so every length below is in pack units
if not DEBUG: pack_ak.hide_render = True
else:
    red = bpy.data.materials.new("Dbg"); red.use_nodes = True
    next(x for x in red.node_tree.nodes if x.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.8, 0.05, 0.05, 1)
    pack_ak.data.materials.clear(); pack_ak.data.materials.append(red)

# ------------------------------------------------------------------ 3b. the left hand's hold
# the pack's left arm is a 2-bone IK aimed at bone l_IK (wrist turn copied from it); both now aim at L_Hold, which
# follows l_IK and adds LEFT_SHIFT / LEFT_ROLL while the hand is at its hold (adjust_left, every frame)
set_take("Idle"); sc.frame_set(0); upd()
H0 = (bw("Gun").inverted() @ bw("l_IK")).translation.copy()
hold = bpy.data.objects.new("L_Hold", None); sc.collection.objects.link(hold)
hold.empty_display_size = 0.03 / S
for bn, ctype in (("l_forearm", "IK"), ("l_wrist", "COPY_ROTATION")):
    for c in rig.pose.bones[bn].constraints:
        if c.type == ctype and c.subtarget == "l_IK": c.target = hold; c.subtarget = ""
def smoothstep(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0); return t * t * (3 - 2 * t)
# the gun's swing calmed: a Child Of on the Gun bone to GunAdj, which carries the change (the hands and the magazine
# ride the Gun bone, so they stay on the gun)
gadj = bpy.data.objects.new("GunAdj", None); sc.collection.objects.link(gadj)
gcon = rig.pose.bones["Gun"].constraints.new("CHILD_OF")
gcon.target = gadj; gcon.owner_space = "WORLD"; gcon.target_space = "WORLD"; gcon.inverse_matrix = Matrix(); gcon.set_inverse_pending = False
CALM_REF = {}
def calm_gun():
    act = rig.animation_data.action.name if rig.animation_data and rig.animation_data.action else ""
    k = GUN_CALM.get(act, 0.0)
    gadj.matrix_world = Matrix(); upd()
    if k <= 0.0: return
    rel = bw("cam_controller").inverted() @ bw("Gun")
    if act not in CALM_REF:
        f = sc.frame_current; sc.frame_set(int(rig.animation_data.action.frame_range[0])); upd()
        CALM_REF[act] = bw("cam_controller").inverted() @ bw("Gun")
        sc.frame_set(f); upd()
        rel = bw("cam_controller").inverted() @ bw("Gun")
    want = bw("cam_controller") @ CALM_REF[act].lerp(rel, 1.0 - k)
    if act in RELOAD_TAKES:
        fr = rig.animation_data.action.frame_range
        t = (sc.frame_current - fr[0]) / max(1.0, fr[1] - fr[0])
        e = smoothstep(0.0, RELOAD_EASE[0], t) * (1.0 - smoothstep(RELOAD_EASE[1], 1.0, t))
        Ew = bw("cam_controller") @ EYE_L
        move = Ew.to_3x3() @ (RIGHT * RELOAD_MOVE[0] + UP * RELOAD_MOVE[1] + FWD * RELOAD_MOVE[2]) * (e / S)
        # turned about our AK's own grip: cant about its barrel, muzzle up about its side axis
        og = want @ bw("Gun").inverted() @ gun.matrix_world @ gun.pose.bones["Gun"].matrix
        grip = og.translation; barrel = (og.to_3x3() @ Vector((0, -1, 0))).normalized(); side = (og.to_3x3() @ Vector((1, 0, 0))).normalized()
        eye_up = (Ew.to_3x3() @ UP).normalized()
        rot = (Matrix.Rotation(math.radians(RELOAD_YAW * e), 4, eye_up) @ Matrix.Rotation(math.radians(RELOAD_CANT * e), 4, barrel)
               @ Matrix.Rotation(math.radians(-RELOAD_PITCH * e), 4, side))
        want = Matrix.Translation(move) @ Matrix.Translation(grip) @ rot @ Matrix.Translation(-grip) @ want
    gadj.matrix_world = want @ bw("Gun").inverted(); upd()
def shift_shoulder():
    if not any(L_SHOULDER_SHIFT): return
    E = bw("cam_controller") @ EYE_L
    d = E.to_3x3() @ (RIGHT * L_SHOULDER_SHIFT[0] + UP * L_SHOULDER_SHIFT[1] + FWD * L_SHOULDER_SHIFT[2]) / S
    pb = rig.pose.bones["l_upperarm"]
    pb.matrix = rig.matrix_world.inverted() @ Matrix.Translation(d) @ rig.matrix_world @ pb.matrix
    upd()
def adjust_frame():
    calm_gun(); shift_shoulder(); adjust_left()
def adjust_left():
    G = bw("Gun"); H = G.inverted() @ bw("l_IK")
    w = 1.0 - smoothstep(LEFT_NEAR / S, LEFT_FAR / S, (H.translation - H0).length)
    piv = Matrix.Translation((0.0, LEFT_PIVOT_UP / S, 0.0))
    roll = piv @ Matrix.Rotation(math.radians(LEFT_ROLL * w), 4, "Z") @ piv.inverted()
    wp = Matrix.Translation(H.translation)
    tilt = wp @ Matrix.Rotation(math.radians(LEFT_TILT * w), 4, "X") @ wp.inverted()
    hold.matrix_world = G @ Matrix.Translation(Vector(LEFT_SHIFT) * (w / S)) @ roll @ tilt @ H
    upd()
adjust_left()

# ------------------------------------------------------------------ 4. the eye
RIGHT, UP, FWD = Vector((-1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))
def gun_world():
    return gun.matrix_world @ gun.pose.bones["Gun"].matrix
set_take("Idle"); sc.frame_set(0); upd()
target = Matrix.Translation(Vector(CURRENT_GUN) / S)          # eye space: identity turn, muzzle -Y
shift = Matrix.Translation((RIGHT * EYE_SHIFT[0] + UP * EYE_SHIFT[1] + FWD * EYE_SHIFT[2]) / S)
EYE_W0 = gun_world().normalized() @ (shift @ target).inverted()   # eye frame in the world at idle frame 0
EYE_L = bw("cam_controller").inverted() @ EYE_W0             # eye on the camera bone (keeps the pack's camera moves)
cam = bpy.data.objects.new("FP_Cam", bpy.data.cameras.new("FP_Cam")); sc.collection.objects.link(cam)
cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(FOV); cam.data.clip_start = 0.02 / S; cam.data.clip_end = 50 / S
CAM_TURN = FWD.to_track_quat("-Z", "Y").to_matrix().to_4x4()
sc.camera = cam
# the camera rides the pack's camera bone and our magazine follows the pack's magazine bone, so the moves also play
# live in the viewport (Alt+A in the camera view)
cam.parent = rig; cam.parent_type = "BONE"; cam.parent_bone = "cam_controller"; upd()
cam.matrix_world = EYE_W0 @ CAM_TURN
follow = bpy.data.objects.new("FP_MagFollow", None); sc.collection.objects.link(follow)   # rides the pack's magazine
follow.empty_display_size = 0.05 / S
follow.parent = rig; follow.parent_type = "BONE"; follow.parent_bone = "Magazine"; upd()
follow.matrix_world = gun.matrix_world @ gun.pose.bones["Mag"].matrix
cmag = gun.pose.bones["Mag"].constraints.new("COPY_TRANSFORMS")
cmag.target = follow; cmag.owner_space = "WORLD"; cmag.target_space = "WORLD"
upd()
def pose_frame(f):
    sc.frame_set(f); upd(); adjust_frame()

# ------------------------------------------------------------------ 5. render
if not BUILD_ONLY:
    try: sc.render.engine = "BLENDER_EEVEE"
    except TypeError: pass
    try: sc.render.image_settings.media_type = "IMAGE"
    except Exception: pass
    sc.render.image_settings.file_format = "PNG"
    sc.world = sc.world or bpy.data.worlds.new("W"); sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.35, 0.37, 0.36, 1); bg.inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("FP_Sun", bpy.data.lights.new("FP_Sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 3.0; sun.rotation_euler = (math.radians(50), math.radians(-20), math.radians(30))
    def render(path, w, h):
        sc.render.resolution_x, sc.render.resolution_y = w, h; sc.render.filepath = path; bpy.ops.render.render(write_still=True)
    for name, take in TAKES:
        if QUICK and name not in ("Idle", "Reload"): continue
        if RELOAD_ONLY and name != "Reload": continue
        a = set_take(take); n = int(a.frame_range[1])
        pose_frame(round(STILL[name] * n)); render(os.path.join(OUT, f"New_{name}.png"), *SIZE)
        if QUICK: continue
        tiles = []
        for i in range(8):
            pose_frame(round(i * n / 7)); p = os.path.join(OUT, "_t.png"); render(p, SIZE[0] // 2, SIZE[1] // 2)
            im = bpy.data.images.load(p); tiles.append(np.array(im.pixels[:], np.float32).reshape(SIZE[1] // 2, SIZE[0] // 2, 4)); bpy.data.images.remove(im)
        sheet = np.concatenate([np.concatenate(tiles[:4], axis=1), np.concatenate(tiles[4:], axis=1)][::-1], axis=0)
        img = bpy.data.images.new("sheet", SIZE[0] * 2, SIZE[1], alpha=True); img.pixels[:] = sheet.ravel()
        img.filepath_raw = os.path.join(OUT, f"New_Sheet_{name}.png"); img.file_format = "PNG"; img.save(); bpy.data.images.remove(img)
    if os.path.exists(os.path.join(OUT, "_t.png")): os.remove(os.path.join(OUT, "_t.png"))
    log("renders in", OUT)
