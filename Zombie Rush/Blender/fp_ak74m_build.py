"""First-person AK arms from the CC BY "AK-74M Animations (BLENDER)" pack by LokitoBlu (martinezequielgorno), holding our
AK. Replaces the old G36 hand pack (Blender/fp_pack_rifle.py, kept for a rollback). Builds on Blender/fp_ak74m_preview.py
(scale, the pistol's gloves and sleeves, our AK on the pack's Gun bone, the eye) and writes the same file layout:

  Assets/Models/2026-11-10_FPArms/FP_Rifle.fbx
      FP_Rig     the pack's skeleton, eye at the origin looking -Y, up +Z, in metres; the pack's Gun bone is j_gun
                 (so the game uses the pack-arms materials) and FP_Mag carries our magazine through the reloads
      FP_Arms    slot 0 sleeve, slot 1 glove (the pistol's UVs: GunSetupTools gives them the pistol's textures)
      Rifle_Rig  our rifle's bones riding j_gun (the game pins the camera gun's Gun bone to its Gun bone)
      takes      FPRifle_Idle / _Fire (pack Shot) / _Reload (pack RELOAD_SOURCE, gun swing calmed + reload pose) / _Draw

Run (the pack file is only read):
  blender -b "<Downloads>/Guns_2026-12-13_AK74M/AK74M_Animations.blend" -P Blender/fp_ak74m_build.py -- [--render DIR] [--export]
"""
import bpy, os, sys, math
from mathutils import Matrix, Vector

HERE = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Blender"
OUT_DIR = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/Models/2026-11-10_FPArms"
GUN = "Rifle"
TAKES = None                        # from fp_ak74m_preview.py (its RELOAD_SOURCE picks the reload)
GUN_BONE_NAME = "j_gun"             # the pack's Gun bone in the file (our rifle's own Gun bone keeps "Gun")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER = argv[argv.index("--render") + 1] if "--render" in argv else None
EXPORT = "--export" in argv
def log(*a): print("[ak74m-build]", *a, flush=True)

# ------------------------------------------------------------------ 1. the preview scene
_argv = sys.argv
sys.argv = [_argv[0], "--", "--build-only"]
P = {"__name__": "__main__"}
exec(open(os.path.join(HERE, "fp_ak74m_preview.py"), encoding="utf-8").read(), P)
sys.argv = _argv
sc, rig, gun, S, bw, set_take, upd = P["sc"], P["rig"], P["gun"], P["S"], P["bw"], P["set_take"], P["upd"]
EYE_L, FWD, FOV = P["EYE_L"], P["FWD"], P["FOV"]
TAKES = P["TAKES"]
GB = gun.data.bones["Gun"].matrix_local

def eye_now():
    return bw("cam_controller") @ EYE_L                    # pack units, no scale
def to_eye(E, M):
    """World matrix (pack units) -> eye space in metres, scale dropped."""
    R = E.inverted() @ M
    return Matrix.LocRotScale(R.translation * S, R.to_quaternion(), None)
def our_mag():
    return gun.matrix_world @ gun.pose.bones["Mag"].matrix
def our_gun():
    return gun.matrix_world @ gun.pose.bones["Gun"].matrix
def name_of(n):
    return GUN_BONE_NAME if n == "Gun" else n

# ------------------------------------------------------------------ 2. FP_Rig in its rest pose (idle frame 0 from the eye)
set_take("Idle"); sc.frame_set(0); upd(); P["adjust_frame"]()
E0 = eye_now()
pack_bones = [b.name for b in rig.data.bones]              # parents before children
rest = {name_of(n): to_eye(E0, rig.matrix_world @ rig.data.bones[n].matrix_local) for n in pack_bones}
lens = {name_of(n): max(rig.data.bones[n].length * S, 0.005) for n in pack_bones}
parents = {name_of(b.name): (name_of(b.parent.name) if b.parent else None) for b in rig.data.bones}
rest["FP_Mag"] = to_eye(E0, our_mag()); lens["FP_Mag"] = max(gun.data.bones["Mag"].length, 0.005); parents["FP_Mag"] = GUN_BONE_NAME
gun_rest = to_eye(E0, our_gun())
order = [name_of(n) for n in pack_bones] + ["FP_Mag"]
log(f"our Gun bone at eye-space {tuple(round(x, 3) for x in gun_rest.translation)} m")

fp_data = bpy.data.armatures.new("FP_Rig"); fp = bpy.data.objects.new("FP_Rig", fp_data); sc.collection.objects.link(fp)
for o in bpy.context.view_layer.objects: o.select_set(False)
bpy.context.view_layer.objects.active = fp
bpy.ops.object.mode_set(mode="EDIT")
for n in order:
    eb = fp_data.edit_bones.new(n); eb.head = (0, 0, 0); eb.tail = (0, lens[n], 0); eb.matrix = rest[n]; eb.length = lens[n]
for n in order:
    if parents[n]: fp_data.edit_bones[n].parent = fp_data.edit_bones[parents[n]]
bpy.ops.object.mode_set(mode="OBJECT")
REST = {b.name: b.matrix_local.copy() for b in fp_data.bones}

# ------------------------------------------------------------------ 3. FP_Arms: the pistol's gloves + sleeves, one mesh
src = [bpy.data.objects["FP_Object_8"], bpy.data.objects["FP_Object_9"]]
copies = []
K0 = Matrix.Scale(S, 4) @ E0.inverted() @ rig.matrix_world
for o in src:
    me = o.data.copy(); me.transform(K0)
    glove = [1 if p.material_index < len(o.material_slots) and o.material_slots[p.material_index].material
             and o.material_slots[p.material_index].material.name.startswith("Prev_Glove") else 0 for p in me.polygons]
    c = bpy.data.objects.new(o.name + "_c", me); sc.collection.objects.link(c)
    for g in o.vertex_groups:
        if g.name not in c.vertex_groups: c.vertex_groups.new(name=g.name)
    me.materials.clear()
    me.materials.append(bpy.data.materials.new("FP_PackSleeve")); me.materials.append(bpy.data.materials.new("FP_PackGlove"))
    me.polygons.foreach_set("material_index", glove)
    copies.append(c)
for o in bpy.context.view_layer.objects: o.select_set(False)
for c in copies: c.select_set(True)
with bpy.context.temp_override(active_object=copies[0], selected_editable_objects=copies, object=copies[0]):
    bpy.ops.object.join()
arms = copies[0]; arms.name = "FP_Arms"; arms.data.name = "FP_Arms"
mats = list(arms.data.materials)
keep = [mats[0], mats[1]]
idx = [0 if m.name.startswith("FP_PackSleeve") else 1 for m in mats]
mi = [idx[p.material_index] for p in arms.data.polygons]
arms.data.materials.clear()
for m in keep: arms.data.materials.append(m)
arms.data.polygons.foreach_set("material_index", mi)
for g in list(arms.vertex_groups):              # weights on bones the file renames
    if g.name == "Gun": g.name = GUN_BONE_NAME
arms.parent = fp; arms.matrix_parent_inverse = Matrix()
am = arms.modifiers.new("Armature", "ARMATURE"); am.object = fp
log(f"FP_Arms: {len(arms.data.vertices)} verts, slots {[m.name for m in arms.data.materials]}")

# ------------------------------------------------------------------ 4. bake the takes
fp.animation_data_create()
for pb in fp.pose.bones: pb.rotation_mode = "QUATERNION"
def write_frame(Pm, f, last_q):
    for n in order:
        pn = parents[n]
        local_rest = REST[n] if pn is None else REST[pn].inverted() @ REST[n]
        par = Matrix() if pn is None else Pm[pn]
        loc, q, _ = (local_rest.inverted() @ par.inverted() @ Pm[n]).decompose()
        if n in last_q and last_q[n].dot(q) < 0: q.negate()
        last_q[n] = q
        pb = fp.pose.bones[n]; pb.location = loc; pb.rotation_quaternion = q
        pb.keyframe_insert("location", frame=f, group=n); pb.keyframe_insert("rotation_quaternion", frame=f, group=n)
for clip, take in TAKES:
    a = set_take(take); f0, f1 = int(a.frame_range[0]), int(a.frame_range[1])
    act = bpy.data.actions.new(f"FP{GUN}_{clip}"); act.use_fake_user = True
    fp.animation_data.action = act
    last_q = {}
    for i, f in enumerate(range(f0, f1 + 1)):
        sc.frame_set(f); upd(); P["adjust_frame"]()
        E = eye_now()
        Pm = {name_of(n): to_eye(E, bw(n)) for n in pack_bones}
        Pm["FP_Mag"] = to_eye(E, our_mag())
        write_frame(Pm, i + 1, last_q)
    log(f"FP{GUN}_{clip}: {f1 - f0 + 1} frames from pack '{take}' at {sc.render.fps} fps")

# ------------------------------------------------------------------ 5. our rifle's bones ride j_gun; drop the rest
fp.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
for c in list(gun.pose.bones["Mag"].constraints): gun.pose.bones["Mag"].constraints.remove(c)
for pb in gun.pose.bones: pb.matrix_basis = Matrix()
gun.parent = fp; gun.parent_type = "BONE"; gun.parent_bone = GUN_BONE_NAME; upd()
gun.matrix_world = gun_rest @ GB.inverted(); upd()
gw = our_gun()
log(f"Rifle_Rig Gun bone at eye-space {tuple(round(x, 3) for x in gw.translation)} m, muzzle {tuple(round(x, 2) for x in (gw.to_3x3() @ Vector((0, -1, 0))))}")
gun_children = [o for o in bpy.data.objects if o.parent == gun]
for o in list(bpy.data.objects):
    if o not in (fp, arms, gun) and o not in gun_children: bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    if not a.name.startswith(f"FP{GUN}_"): bpy.data.actions.remove(a)

# ------------------------------------------------------------------ 6. check renders from the file's own eye
if RENDER:
    os.makedirs(RENDER, exist_ok=True)
    cam = bpy.data.objects.new("FP_Cam", bpy.data.cameras.new("FP_Cam")); sc.collection.objects.link(cam)
    cam.rotation_euler = FWD.to_track_quat("-Z", "Y").to_euler()
    cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(FOV); cam.data.clip_start = 0.02; cam.data.clip_end = 50
    sc.camera = cam
    sun = bpy.data.objects.new("FP_Sun", bpy.data.lights.new("FP_Sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 3.0; sun.rotation_euler = (math.radians(50), math.radians(-20), math.radians(30))
    try: sc.render.image_settings.media_type = "IMAGE"
    except Exception: pass
    sc.render.image_settings.file_format = "PNG"; sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    for clip, at in (("Idle", 0.0), ("Reload", 0.35), ("Reload", 0.8)):
        a = bpy.data.actions[f"FP{GUN}_{clip}"]; fp.animation_data.action = a
        if hasattr(fp.animation_data, "action_slot") and a.slots: fp.animation_data.action_slot = a.slots[0]
        n = int(a.frame_range[1]); sc.frame_set(1 + round(at * (n - 1))); upd()
        sc.render.filepath = os.path.join(RENDER, f"Built_{clip}_{int(at * 100)}.png"); bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True); bpy.data.objects.remove(sun, do_unlink=True)
    log("check renders in", RENDER)

# ------------------------------------------------------------------ 7. export
if EXPORT:
    fp.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
    outf = os.path.join(OUT_DIR, f"FP_{GUN}.fbx")
    for o in bpy.context.view_layer.objects: o.select_set(False)
    for o in (fp, arms, gun): o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = fp
    bpy.ops.export_scene.fbx(filepath=outf, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    log("exported", outf)
