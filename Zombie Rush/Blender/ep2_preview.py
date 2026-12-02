"""Ep2 third-person moves on the player body, for checking in Blender.

Input: Blender/Ep2Bake/<clip>.json, written by Unity (Zombie Rush/Player/Ep2/Bake Clips For Blender, marker "ep2bake"):
every bone's position and rotation per frame, relative to the body root, in Unity space.
Output: one HavenSurvivor per clip on a grid, each looping its clip, name above its head. Saves Blender/Ep2Check.blend.

Run inside Blender: exec(open(r"<project>/Blender/ep2_preview.py").read())
"""
import glob
import json
import math
import os

import bpy
from mathutils import Matrix, Quaternion, Vector

PROJECT = r"C:\Mian Sarmad\Unity\Zombie-Rush\Zombie Rush"
# which body: set EP2_BODY = "mpfb" before exec() for the MPFB survivor; HavenSurvivor otherwise
_BODIES = {
    "haven": (r"Assets\Models\2026-11-25_HavenSurvivor_Final\HavenSurvivor.fbx", r"Blender\Ep2Bake", r"Blender\Ep2Check.blend"),
    "mpfb": (r"Assets\Models\2026-12-01_MPFBSurvivor\MPFBSurvivor.fbx", r"Blender\Ep2Bake_MPFB", r"Blender\Ep2Check_MPFB.blend"),
    # the dressed MPFB survivor (Blender/mpfb_survivor_dress.py), read straight from its .blend
    "dressed": (r"Blender\MPFBSurvivor_Dressed.blend", r"Blender\Ep2Bake_MPFB", r"Blender\Ep2Check_Dressed.blend"),
}
_body = _BODIES[globals().get("EP2_BODY", "haven")]
BODY_FBX = os.path.join(PROJECT, _body[0])
BAKE_DIR = os.path.join(PROJECT, _body[1])
SAVE_AS = os.path.join(PROJECT, _body[2])
SPACING = 1.6          # metres between bodies on the grid
COLUMNS = 7            # one row each for walking, running and crouching
ROW_ORDER = ["Idle", "Walk", "WalkBack", "LeftWalk", "RightWalk", "WalkBackLeft", "WalkBackRight",
             "Run", "RunBack", "LeftRun", "RightRun", "RunBackLeft", "RunBackRight", "CrouchIdle",
             "CrouchWalk", "CrouchWalkBack", "CrouchWalkLeft", "CrouchWalkRight", "CrouchWalkBackLeft", "CrouchWalkBackRight"]

# Unity world (x right, y up, z forward, left-handed) -> Blender world (x, y, z up): (-x, -z, y)
C = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))


def u2b_vec(v):
    return C @ Vector(v)


def u2b_quat(q):
    # Unity quaternion (x, y, z, w) -> rotation matrix in Blender world
    m = Quaternion((q[3], q[0], q[1], q[2])).to_matrix()
    return (C @ m @ C.transposed()).to_quaternion()


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in list(bpy.data.collections):
        bpy.data.collections.remove(coll)
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)


def append_body():
    """Rig and its meshes from a .blend (works headless too)."""
    with bpy.data.libraries.load(BODY_FBX, link=False) as (src, dst):
        dst.objects = list(src.objects)
    arm = next(o for o in dst.objects if o.type == "ARMATURE")
    meshes = [o for o in dst.objects if o.type == "MESH" and o.parent == arm]
    for o in [arm] + meshes:
        bpy.context.scene.collection.objects.link(o)
    arm.data.pose_position = "POSE"
    arm.animation_data_clear()
    return arm, meshes


def import_body():
    if BODY_FBX.lower().endswith(".blend"):
        return append_body()
    win = bpy.context.window_manager.windows[0]
    area = next(a for a in win.screen.areas if a.type == "VIEW_3D")
    region = next(r for r in area.regions if r.type == "WINDOW")
    before = set(bpy.data.objects)
    with bpy.context.temp_override(window=win, area=area, region=region):
        bpy.ops.import_scene.fbx(filepath=BODY_FBX)
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    meshes = [o for o in new if o.type == "MESH"]
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    return arm, meshes


def bone_frames(arm, data):
    """Per frame: {bone name: matrix_basis} so the bone's world pose matches the Unity sample."""
    names = data["bones"]
    rest = data["rest"]
    mw = arm.matrix_world
    bones = arm.data.bones
    hips = data["hips"]
    hi = names.index(hips)
    # scale and offset that put Unity's rest hips on Blender's rest hips
    hips_rest_world = mw @ bones[hips].head_local
    u_hips = u2b_vec(rest[hi][:3])
    scale = hips_rest_world.z / u_hips.z
    offset = hips_rest_world - u_hips * scale
    rest_world = {b.name: mw @ b.matrix_local for b in bones}
    rest_rot_u = {n: u2b_quat(rest[i][3:]) for i, n in enumerate(names) if n in bones}
    order = [b for b in bones]  # parents come before children in Blender's list
    out = []
    for fr in data["frames"]:
        world = {}
        for i, n in enumerate(names):
            if n not in bones:
                continue
            delta = u2b_quat(fr[i][3:]) @ rest_rot_u[n].inverted()
            loc, rot, scl = rest_world[n].decompose()
            new_rot = delta @ rot
            new_loc = u2b_vec(fr[i][:3]) * scale + offset
            world[n] = Matrix.LocRotScale(new_loc, new_rot, scl)
        pose_arm = {}
        basis = {}
        mwi = mw.inverted()
        for b in order:
            if b.name not in world:
                continue
            pa = mwi @ world[b.name]
            pose_arm[b.name] = pa
            if b.parent and b.parent.name in pose_arm:
                rest_rel = b.parent.matrix_local.inverted() @ b.matrix_local
                local = pose_arm[b.parent.name].inverted() @ pa
                basis[b.name] = rest_rel.inverted() @ local
            else:
                basis[b.name] = b.matrix_local.inverted() @ pa
        out.append(basis)
    return out


def make_action(arm_obj, name, frames):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    slot = act.slots.new(id_type="OBJECT", name=arm_obj.name)
    ad = arm_obj.animation_data_create()
    ad.action = act
    ad.action_slot = slot
    from bpy_extras import anim_utils
    cb = anim_utils.action_ensure_channelbag_for_slot(act, slot)
    n = len(frames)
    for pb in arm_obj.pose.bones:
        pb.rotation_mode = "QUATERNION"
        if pb.name not in frames[0]:
            continue
        locs = [f[pb.name].to_translation() for f in frames]
        quats = [f[pb.name].to_quaternion() for f in frames]
        for k in range(1, n):  # keep quaternions on one side so the curves do not flip
            if quats[k].dot(quats[k - 1]) < 0:
                quats[k].negate()
        is_root = pb.parent is None
        channels = [("rotation_quaternion", 4, lambda k, i: quats[k][i])]
        if is_root:
            channels.append(("location", 3, lambda k, i: locs[k][i]))
        for prop, count, get in channels:
            path = f'pose.bones["{pb.name}"].{prop}'
            for i in range(count):
                fc = cb.fcurves.new(path, index=i, group_name=pb.name)
                fc.keyframe_points.add(n)
                co = []
                for k in range(n):
                    co += [k + 1, get(k, i)]
                fc.keyframe_points.foreach_set("co", co)
                for kp in fc.keyframe_points:
                    kp.interpolation = "LINEAR"
                fc.update()
                fc.modifiers.new("CYCLES")
    return act


def label(text, loc):
    curve = bpy.data.curves.new("Label_" + text, "FONT")
    curve.body = text
    curve.size = 0.16
    curve.align_x = "CENTER"
    obj = bpy.data.objects.new("Label_" + text, curve)
    obj.location = loc
    obj.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def run():
    clear_scene()
    arm, meshes = import_body()
    files = {os.path.splitext(os.path.basename(p))[0]: p for p in glob.glob(os.path.join(BAKE_DIR, "*.json"))}
    names = [n for n in ROW_ORDER if n in files] + sorted(n for n in files if n not in ROW_ORDER)
    report = []
    longest = 1
    for idx, name in enumerate(names):
        data = json.load(open(files[name]))
        if idx == 0:
            a, ms = arm, meshes
        else:
            a = arm.copy()
            bpy.context.scene.collection.objects.link(a)
            ms = []
            for m in meshes:
                mc = m.copy()  # shares the mesh data
                bpy.context.scene.collection.objects.link(mc)
                mc.parent = a
                for mod in mc.modifiers:
                    if mod.type == "ARMATURE":
                        mod.object = a
                ms.append(mc)
        a.name = "Ep2_" + name
        row, col = divmod(idx, COLUMNS)
        a.location = (col * SPACING, row * SPACING * 1.6, 0)
        bpy.context.view_layer.update()  # matrix_world must include the grid place before posing
        frames = bone_frames(a, data)
        make_action(a, "Ep2_" + name, frames)
        longest = max(longest, len(frames))
        label(name, (a.location.x, a.location.y, 2.05))
        report.append(f"{name}: {len(frames)} frames ({data['length']:.2f} s), {'loops' if data['loop'] else 'one-shot'}")
    sc = bpy.context.scene
    sc.render.fps = 30
    sc.frame_start, sc.frame_end = 1, 120
    sc.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=SAVE_AS)
    print("\n".join(report))
    print("saved", SAVE_AS)


run()
