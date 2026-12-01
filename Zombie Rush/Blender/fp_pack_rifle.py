"""First-person rifle arms from the downloaded hand pack (2026-11-28): the G36 arms and moves, holding our AK.

Run (from the project folder; the gun blend is only read):
  blender -b Blender/Gun_Rifle.blend -P Blender/fp_pack_rifle.py -- [--render DIR] [--sheets] [--export] [--save]

What it does:
  1. imports the pack's G36 file (Downloads/Guns_2026-11-28/GameAssets/FPH/g36-...): its arms mesh, its skeleton and
     its idle / fire1 / reload / draw takes. The G36 itself, the wrist watch and the dust overlay are dropped.
  2. puts our rifle's Gun bone on the pack's j_gun bone at GRIP_OFFSET, so the AK's pistol grip sits in the pack's
     right hand (the AK is shown at its true game size).
  3. lifts the left hand onto the AK's slimmer handguard (LEFT_SHIFT) with a two-bone arm solve while that hand is at
     its hold; in the reload it moves freely.
  4. the pack's reload knocks the old magazine out with the new one (tag_clip2 = old, tag_clip = new). Both drive bones
     FP_Mag2 and FP_Mag; the game copies them onto the camera gun's Mag (and a copy of it for the old one).
  5. bakes everything against the pack's eye (tag_view) into FP_Rig, in metres, and exports
     Assets/Models/2026-11-10_FPArms/FP_Rifle.fbx like Blender/fp_viewmodel.py does: FP_Rig (eye at its origin,
     looking -Y, up +Z), FP_Arms (slot 0 sleeve, slot 1 glove) and Rifle_Rig riding j_gun. Takes FPRifle_Idle/Fire/
     Reload/Draw keep the pack's own frame counts (the game plays them stretched to the gun's moment).
  6. writes the arms textures: Textures/Pack_Sleeve_Albedo.png (sleeve recoloured to the survivor's dark jacket)
     and Textures/Pack_Glove_Albedo.png.
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Matrix, Vector, Quaternion

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
PACK = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/GameAssets/FPH/g36-with-hands-and-animation"
PACK_FBX = PACK + "/source/G36 By BillyTheKid.fbx"
PACK_TEX = PACK + "/textures"
OUT_DIR = PROJECT + "/Assets/Models/2026-11-10_FPArms"
TEX_DIR = OUT_DIR + "/Textures"
GUN = "Rifle"

# ------------------------------------------------------------------ tuning
INCH = 0.0254                       # the pack is in inches
GRIP_OFFSET = (0.86, -0.23, -2.6)   # our Gun bone origin in j_gun space, inches (x muzzle, y left, z up)
LEFT_SHIFT = (0.0, -0.4, 0.8)       # left wrist moved in j_gun space while it holds the handguard, inches
LEFT_NEAR, LEFT_FAR = 1.0, 3.0      # left wrist within NEAR inches of its hold: full shift; past FAR: none
MAG_SNAP = (0.5, 3.0)               # inches out of the well: under 0.5 the AK mag keeps its own seat, past 3.0 it sits
                                    # where the pack's mag sits in the hand
MAG_PARK = 30.0                     # inches from the seat: the pack parks its spare magazine bone out of sight
EYE_SHIFT = (0.035, -0.015, 0.05)   # metres (right, up, forward) added to the whole hold in front of the eye
CLIPS = [("Idle", "idle"), ("Fire", "fire1"), ("Reload", "reload"), ("Draw", "draw")]
SLEEVE_RGB = (50, 48, 41)           # survivor jacket (median of HavenSurvivor_Albedo's cloth)
SLEEVE_CONTRAST = 0.45              # how much of the pack's camo pattern stays
WATCH_BONE = "j_wristtwist_le"      # the watch's loose parts are skinned to this bone only
WATCH_MAX_VERTS = 400
DROP_MATERIALS = ("alpha_col", "digit_anim")   # dust overlay and the watch display
FOV = 55.0                          # preview camera (WeaponHoldConfig.viewmodelFov)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def opt(name):
    return argv[argv.index(name) + 1] if name in argv and argv.index(name) + 1 < len(argv) else None
RENDER = opt("--render")
def log(*a): print("[fppack]", *a, flush=True)
sc = bpy.context.scene
def upd(): bpy.context.view_layer.update()

# ------------------------------------------------------------------ 1. scene: our gun + the pack
keep = {GUN + "_Rig", GUN, "Magazine"}
for o in list(bpy.data.objects):
    if o.name not in keep: bpy.data.objects.remove(o, do_unlink=True)
gun = bpy.data.objects[GUN + "_Rig"]
if gun.animation_data: gun.animation_data.action = None
for pb in gun.pose.bones: pb.matrix_basis = Matrix()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)

before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=PACK_FBX)
new = [o for o in bpy.data.objects if o not in before]
pk = next(o for o in new if o.type == "ARMATURE")
arms_src = next(o for o in new if o.type == "MESH" and any(s.material and "sleeve" in s.material.name for s in o.material_slots))
for o in new:
    if o.type == "MESH" and o is not arms_src: bpy.data.objects.remove(o, do_unlink=True)
def pack_action(n):
    return next(a for a in bpy.data.actions if a.name.split("|")[-1] == n)
pk.animation_data_create()
log("pack", pk.name, len(pk.data.bones), "bones; arms", arms_src.name)

# ------------------------------------------------------------------ 2. arms mesh clean-up
me = arms_src.data
bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table(); bm.verts.ensure_lookup_table()
drop_slots = {i for i, s in enumerate(arms_src.material_slots) if s.material and s.material.name.split(".")[0] in DROP_MATERIALS}
kill = {f for f in bm.faces if f.material_index in drop_slots}
dl = bm.verts.layers.deform.active
gi = {g.name: g.index for g in arms_src.vertex_groups}
seen = set(); watch = 0
for v in bm.verts:
    if v.index in seen: continue
    st, comp = [v], []
    seen.add(v.index)
    while st:
        q = st.pop(); comp.append(q)
        for e in q.link_edges:
            o = e.other_vert(q)
            if o.index not in seen: seen.add(o.index); st.append(o)
    if len(comp) <= WATCH_MAX_VERTS and all(set(k for k, w in q[dl].items() if w > 0.05) <= {gi[WATCH_BONE]} for q in comp):
        for q in comp: kill.update(q.link_faces)
        watch += 1
bmesh.ops.delete(bm, geom=list(kill), context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(me); bm.free()
log(f"arms: removed {watch} watch parts and the dust/display faces, {len(me.vertices)} verts left")

# ------------------------------------------------------------------ 3. textures
def load_px(path):
    im = bpy.data.images.load(path); w, h = im.size
    a = np.array(im.pixels[:], np.float32).reshape(h, w, 4); bpy.data.images.remove(im); return a
def save_px(a, path):
    h, w = a.shape[:2]
    im = bpy.data.images.new("fppack_tmp", w, h, alpha=True); im.pixels.foreach_set(a.ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)
os.makedirs(TEX_DIR, exist_ok=True)
sl = load_px(PACK_TEX + "/sleeve_col.png")
lum = sl[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)
mean = float(np.median(lum))
tint = np.array(SLEEVE_RGB, np.float32) / 255.0
sl[..., :3] = np.clip(tint * (1.0 + SLEEVE_CONTRAST * (lum[..., None] - mean) / max(mean, 1e-3)), 0, 1); sl[..., 3] = 1
save_px(sl, TEX_DIR + "/Pack_Sleeve_Albedo.png")
gl = load_px(PACK_TEX + "/glove_2_col.png"); gl[..., 3] = 1
save_px(gl, TEX_DIR + "/Pack_Glove_Albedo.png")
log("wrote", TEX_DIR, "Pack_Sleeve_Albedo.png, Pack_Glove_Albedo.png")

def tex_mat(name, path):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    for n in [n for n in nt.nodes if n.type == "TEX_IMAGE"]: nt.nodes.remove(n)
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True)
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.8
    return m

# ------------------------------------------------------------------ 4. pack poses
def pose_world(act, frame):
    pk.animation_data.action = act
    sc.frame_set(frame); upd()
    return {pb.name: pk.matrix_world @ pb.matrix for pb in pk.pose.bones}

def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0); return t * t * (3 - 2 * t)

IDLE0 = pose_world(pack_action("idle"), int(pack_action("idle").frame_range[0]))
G0i = IDLE0["j_gun"].inverted()
L_HOLD = (G0i @ IDLE0["j_wrist_le"]).translation
C_SEAT_M = G0i @ IDLE0["tag_clip"]                 # the magazine seat (tag_clip in idle; tag_clip2 is parked there)
C_SEAT = C_SEAT_M.translation
OFFJ = Matrix.Translation(GRIP_OFFSET) @ Matrix.Rotation(math.pi / 2, 4, "Z") @ Matrix.Scale(1 / INCH, 4)   # gun space -> j_gun space
MAG_REST = gun.data.bones["Mag"].matrix_local
A0 = OFFJ @ MAG_REST                                # AK mag in j_gun space
S_OFF = A0.translation - C_SEAT                     # AK mag seat vs the pack's mag seat

def chain_ik(W, side):
    """Moves the wrist by LEFT_SHIFT (j_gun space) while it is at its hold; shoulder and elbow turn to reach it,
    the wrist keeps its turn, every other bone rides its parent."""
    Gj = W["j_gun"]
    dist = ((Gj.inverted() @ W["j_wrist_le"]).translation - L_HOLD).length
    w = 1.0 - smooth(LEFT_NEAR, LEFT_FAR, dist)
    if w <= 1e-4: return W
    sh, el, wr = W["j_shoulder_le"], W["j_elbow_le"], W["j_wrist_le"]
    S, E, P = sh.translation, el.translation, wr.translation
    T = P + Gj.to_3x3().normalized() @ Vector(LEFT_SHIFT) * w
    a, b = (E - S).length, (P - E).length
    d = min((T - S).length, a + b - 1e-3)
    dirv = (T - S).normalized()
    pole = (E - S) - dirv * (E - S).dot(dirv)
    n = pole.normalized() if pole.length > 1e-6 else Vector((0, 0, -1))
    cosA = max(-1.0, min(1.0, (a * a + d * d - b * b) / (2 * a * d)))
    E2 = S + dirv * a * cosA + n * a * math.sqrt(max(0.0, 1 - cosA * cosA))
    q1 = (E - S).rotation_difference(E2 - S)
    q2 = (q1 @ (P - E)).rotation_difference(T - E2)
    new = dict(W)
    new["j_shoulder_le"] = Matrix.Translation(S) @ q1.to_matrix().to_4x4() @ Matrix.Translation(-S) @ sh
    new["j_elbow_le"] = Matrix.Translation(E2) @ (q2 @ q1).to_matrix().to_4x4() @ Matrix.Translation(-E) @ el
    new["j_wrist_le"] = Matrix.Translation(T - P) @ wr
    fixed = {"j_shoulder_le", "j_elbow_le", "j_wrist_le"}
    for bone in pk.data.bones:          # parents before children
        if bone.name in fixed or bone.parent is None: continue
        p = bone.parent.name
        if new[p] is not W[p]:
            new[bone.name] = new[p] @ W[p].inverted() @ W[bone.name]
    return new

def mag_pose(W, clip_bone):
    """The AK magazine (j_gun space) moving with the pack's magazine bone."""
    C = W["j_gun"].inverted() @ W[clip_bone]
    out = (C.translation - C_SEAT).length
    if out > MAG_PARK: return A0.copy()       # parked out of sight by the pack: hide it inside the seated one
    s = smooth(MAG_SNAP[0], MAG_SNAP[1], out)
    return C @ C_SEAT_M.inverted() @ Matrix.Translation(-S_OFF * s) @ A0

RZ = Matrix.Rotation(-math.pi / 2, 4, "Z")          # pack view (x fwd, y left, z up) -> eye (-y fwd, +x left, z up)
RIGHT, UP, FWD = Vector((-1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))
EYE = Matrix.Translation(RIGHT * EYE_SHIFT[0] + UP * EYE_SHIFT[1] + FWD * EYE_SHIFT[2])
def to_eye(W):
    return EYE @ RZ @ Matrix.Scale(INCH, 4) @ W["tag_view"].inverted()
def norm(M):
    return M.normalized()

# ------------------------------------------------------------------ 5. FP_Rig (metres, eye at origin) + FP_Arms
K0 = to_eye(IDLE0)
rest = {b.name: norm(K0 @ pk.matrix_world @ b.matrix_local) for b in pk.data.bones}
lens = {b.name: b.length * INCH for b in pk.data.bones}
gun_rest = norm(K0 @ IDLE0["j_gun"] @ OFFJ)          # where the Gun bone rides (rest pose = idle frame 1)
rest["FP_Mag"] = rest["FP_Mag2"] = norm(K0 @ IDLE0["j_gun"] @ A0)
lens["FP_Mag"] = lens["FP_Mag2"] = gun.data.bones["Mag"].length
parents = {b.name: (b.parent.name if b.parent else None) for b in pk.data.bones}
parents["FP_Mag"] = parents["FP_Mag2"] = "j_gun"
order = [b.name for b in pk.data.bones] + ["FP_Mag", "FP_Mag2"]

rig_data = bpy.data.armatures.new("FP_Rig"); rig = bpy.data.objects.new("FP_Rig", rig_data)
sc.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for n in order:
    eb = rig_data.edit_bones.new(n)
    eb.head = (0, 0, 0); eb.tail = (0, max(lens[n], 0.005), 0)
    eb.matrix = rest[n]; eb.length = max(lens[n], 0.005)
for n in order:
    if parents[n]: rig_data.edit_bones[n].parent = rig_data.edit_bones[parents[n]]
bpy.ops.object.mode_set(mode="OBJECT")
REST = {b.name: b.matrix_local.copy() for b in rig_data.bones}

arms = bpy.data.objects.new("FP_Arms", arms_src.data.copy()); sc.collection.objects.link(arms)
arms.data.transform(K0 @ arms_src.matrix_world)
for g in arms_src.vertex_groups:      # names may already come with the mesh data
    if g.name not in arms.vertex_groups: arms.vertex_groups.new(name=g.name)
slot_name = {i: s.material.name.split(".")[0] for i, s in enumerate(arms_src.material_slots) if s.material}
glove = [1 if "glove" in slot_name.get(p.material_index, "") else 0 for p in arms.data.polygons]   # read before the slots change
arms.data.materials.clear()
arms.data.materials.append(tex_mat("FP_PackSleeve", TEX_DIR + "/Pack_Sleeve_Albedo.png"))
arms.data.materials.append(tex_mat("FP_PackGlove", TEX_DIR + "/Pack_Glove_Albedo.png"))
arms.data.polygons.foreach_set("material_index", glove)
arms.parent = rig
mod = arms.modifiers.new("Armature", "ARMATURE"); mod.object = rig
bpy.data.objects.remove(arms_src, do_unlink=True)

# ------------------------------------------------------------------ 6. bake the takes
rig.animation_data_create()
for pb in rig.pose.bones: pb.rotation_mode = "QUATERNION"
def write_frame(P, f, last_q):
    for n in order:
        pn = parents[n]
        local_rest = REST[n] if pn is None else REST[pn].inverted() @ REST[n]
        par = Matrix() if pn is None else P[pn]
        basis = local_rest.inverted() @ par.inverted() @ P[n]
        loc, q, _ = basis.decompose()
        if n in last_q and last_q[n].dot(q) < 0: q.negate()
        last_q[n] = q
        pb = rig.pose.bones[n]
        pb.location = loc; pb.rotation_quaternion = q
        pb.keyframe_insert("location", frame=f, group=n); pb.keyframe_insert("rotation_quaternion", frame=f, group=n)

report = []
for clip, src in CLIPS:
    act_src = pack_action(src)
    f0, f1 = int(act_src.frame_range[0]), int(act_src.frame_range[1])
    act = bpy.data.actions.new(f"FP{GUN}_{clip}"); act.use_fake_user = True
    rig.animation_data.action = act
    last_q = {}; worst_mag = 0.0
    for i, f in enumerate(range(f0, f1 + 1)):
        W = chain_ik(pose_world(act_src, f), "le")
        K = to_eye(W)
        P = {n: norm(K @ W[n]) for n in pk.data.bones.keys()}
        P["FP_Mag"] = norm(K @ W["j_gun"] @ mag_pose(W, "tag_clip"))
        P["FP_Mag2"] = norm(K @ W["j_gun"] @ mag_pose(W, "tag_clip2"))
        write_frame(P, i + 1, last_q)
    report.append(f"FP{GUN}_{clip}: {f1 - f0 + 1} frames from pack '{src}'")
for r in report: log(r)

# the gun's armature rides j_gun (rest pose; the game pins the camera gun's Gun bone to its Gun bone)
rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
gun.parent = rig; gun.parent_type = "BONE"; gun.parent_bone = "j_gun"
upd()
gun.matrix_world = gun_rest @ gun.data.bones["Gun"].matrix_local.inverted()
upd()
gw = gun.matrix_world @ gun.pose.bones["Gun"].matrix
log(f"Gun bone at eye-space {tuple(round(x, 3) for x in gw.translation)} m, muzzle dir {tuple(round(x, 2) for x in (gw.to_3x3() @ Vector((0, -1, 0))))}")
pk_name = pk.name
bpy.data.objects.remove(pk, do_unlink=True)
for a in list(bpy.data.actions):
    if not a.name.startswith(f"FP{GUN}_"): bpy.data.actions.remove(a)

# ------------------------------------------------------------------ previews from the eye
def eye_cam():
    c = bpy.data.objects.get("FP_Cam") or bpy.data.objects.new("FP_Cam", bpy.data.cameras.new("FP_Cam"))
    if c.name not in sc.collection.objects: sc.collection.objects.link(c)
    c.matrix_world = Matrix.Identity(4)
    c.rotation_euler = FWD.to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(FOV); c.data.clip_start = 0.02; c.data.clip_end = 50
    return c

if RENDER:
    os.makedirs(RENDER, exist_ok=True)
    try: sc.render.engine = "BLENDER_EEVEE"
    except TypeError: pass
    sc.world = sc.world or bpy.data.worlds.new("W")
    sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.35, 0.37, 0.36, 1); bg.inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("FP_Sun", bpy.data.lights.new("FP_Sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 3.0; sun.rotation_euler = (math.radians(50), math.radians(-20), math.radians(30))
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.camera = eye_cam()
    for c, _ in CLIPS:
        rig.animation_data.action = bpy.data.actions[f"FP{GUN}_{c}"]
        sc.frame_set(1); upd()
        sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_{c}.png"); bpy.ops.render.render(write_still=True)
    side = bpy.data.objects.new("FP_Side", bpy.data.cameras.new("FP_Side")); sc.collection.objects.link(side)
    side.location = RIGHT * 1.4 + FWD * 0.3
    side.rotation_euler = (-RIGHT).to_track_quat("-Z", "Y").to_euler()
    side.data.type = "ORTHO"; side.data.ortho_scale = 1.0
    rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
    sc.camera = side; sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_Side.png"); bpy.ops.render.render(write_still=True)
    sc.camera = eye_cam()
    if "--sheets" in argv:
        sc.render.resolution_x, sc.render.resolution_y = 640, 360
        for c, _ in CLIPS:
            act = bpy.data.actions[f"FP{GUN}_{c}"]; rig.animation_data.action = act
            n = int(act.frame_range[1])
            tiles = []
            for i in range(8):
                f = 1 + round(i * (n - 1) / 7)
                sc.frame_set(f); upd()
                sc.render.filepath = os.path.join(RENDER, "_t.png"); bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(sc.render.filepath)
                tiles.append(np.array(im.pixels[:], np.float32).reshape(360, 640, 4)); bpy.data.images.remove(im)
            sheet = np.concatenate([np.concatenate(tiles[:4], axis=1), np.concatenate(tiles[4:], axis=1)][::-1], axis=0)
            save_px(sheet, os.path.join(RENDER, f"FPP_{GUN}_Sheet_{c}.png"))
    log("renders in", RENDER)

# ------------------------------------------------------------------ export
if "--save" in argv:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PROJECT, "Blender", f"FP_{GUN}_Pack.blend"), copy=True)
    log("saved", f"Blender/FP_{GUN}_Pack.blend")

if "--export" in argv:
    rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
    os.makedirs(OUT_DIR, exist_ok=True)
    outf = os.path.join(OUT_DIR, f"FP_{GUN}.fbx")
    for o in bpy.context.view_layer.objects: o.select_set(False)
    for o in (rig, arms, gun): o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=outf, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    log("exported", outf)
