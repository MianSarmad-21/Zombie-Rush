"""Range-of-motion test for the MPFB survivor body: one pose every STEP frames, pushing every joint to the limits a
shooter needs (arms overhead, palms up and down, rifle aim, full elbow bend, deep squat, kicks, torso twist, bends).
Two copies side by side: left with the twist bones working, right with them frozen (as if the rig had none).

Input: Blender/MPFBSurvivor_Body.blend (Blender/mpfb_survivor_build.py). Output: Blender/MPFB_ROM.blend.
Run: blender -b -P Blender/mpfb_rom_test.py
"""
import math
import os

import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "MPFBSurvivor_Body.blend")
OUT = os.path.join(HERE, "MPFB_ROM.blend")
STEP = 20            # frames per pose
GAP = 2.4            # metres between the two copies (arm spans must not touch in the T-pose)
SQUAT_DROP = 0.42    # how far the body sinks in the squat pose


def log(*a):
    print("[mpfb_rom]", *a, flush=True)


bpy.ops.wm.open_mainfile(filepath=SRC)
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
body = next(o for o in bpy.data.objects if o.type == "MESH" and o.parent == rig)
L = 1.0 if rig.data.bones["upperarm_l"].head_local.x > 0 else -1.0   # +x side of the left limbs
R = -L


def P(**bones):
    return bones


# bone: (direction in world: x = character's left when L > 0, -y = front, z = up, or None) and twist degrees
def arms(dl, dr, ll=None, lr=None, hl=None, hr=None, tl=0, tr=0):
    d = {"upperarm_l": (dl, 0), "upperarm_r": (dr, 0), "lowerarm_l": (ll or dl, 0), "lowerarm_r": (lr or dr, 0)}
    d["hand_l"] = (hl or ll or dl, tl)
    d["hand_r"] = (hr or lr or dr, tr)
    return d


T = arms((L, 0, 0), (R, 0, 0))
POSES = [
    ("Rest", {}, 0),
    ("T-pose", T, 0),
    ("Palms up", arms((L, 0, 0), (R, 0, 0), tl=90 * L, tr=90 * R), 0),
    ("Palms down", arms((L, 0, 0), (R, 0, 0), tl=-90 * L, tr=-90 * R), 0),
    ("Arms overhead", arms((0.25 * L, 0, 1), (0.25 * R, 0, 1), (0.12 * L, 0, 1), (0.12 * R, 0, 1)), 0),
    ("Rifle aim", arms((0.3 * L, -0.7, -0.65), (0.35 * R, -0.45, -0.82), (-0.35 * L, -0.94, 0.05), (-0.55 * R, -0.83, 0.05),
                       tl=-60 * L, tr=-30 * R), 0),
    ("Elbows full bend", arms((0.25 * L, -1, -0.1), (0.25 * R, -1, -0.1), (0, 0.6, 0.8), (0, 0.6, 0.8)), 0),
    ("Shrug, reach forward", dict(arms((0.2 * L, -1, 0), (0.2 * R, -1, 0)),
                                  clavicle_l=((0.85 * L, -0.1, 0.5), 0), clavicle_r=((0.85 * R, -0.1, 0.5), 0)), 0),
    ("Deep squat", {"thigh_l": ((0.3 * L, -0.95, -0.05), 0), "thigh_r": ((0.3 * R, -0.95, -0.05), 0),
                    "calf_l": ((0.1 * L, 0.45, -0.9), 0), "calf_r": ((0.1 * R, 0.45, -0.9), 0),
                    "foot_l": ((0, -0.9, -0.45), 0), "foot_r": ((0, -0.9, -0.45), 0),
                    "spine_01": ((0, -0.35, 0.94), 0)}, SQUAT_DROP),
    ("Kick forward", {"thigh_l": ((0.1 * L, -0.95, 0.3), 0), "calf_l": ((0.1 * L, -0.95, 0.3), 0)}, 0),
    ("Leg out to the side", {"thigh_l": ((0.75 * L, 0, -0.65), 0), "calf_l": ((0.75 * L, 0, -0.65), 0)}, 0),
    ("Thighs twisted", {"thigh_l": (None, 45 * L), "thigh_r": (None, 45 * R)}, 0),
    ("Torso twist, look back", dict(T, spine_01=(None, 20), spine_02=(None, 20), spine_03=(None, 15),
                                    neck_01=(None, 30), head=(None, 40)), 0),
    ("Bend forward", {"spine_01": ((0, -0.5, 0.87), 0), "spine_02": ((0, -0.7, 0.7), 0), "spine_03": ((0, -0.8, 0.6), 0)}, 0),
]


def solve(pose):
    """matrix_basis rotation per bone so each listed bone points along its direction, then twists about itself."""
    to_arm = rig.matrix_world.to_3x3().inverted()
    posed, basis = {}, {}
    for b in rig.data.bones:  # parents come first
        rest = b.matrix_local.to_3x3()
        if b.parent:
            inherited = posed[b.parent.name] @ (b.parent.matrix_local.to_3x3().inverted() @ rest)
        else:
            inherited = rest
        final = inherited
        d, twist = pose.get(b.name, (None, 0))
        if d is not None:
            target = (to_arm @ Vector(d)).normalized()
            final = final.col[1].rotation_difference(target).to_matrix() @ final
        if twist:
            final = Matrix.Rotation(math.radians(twist), 3, final.col[1]) @ final
        posed[b.name] = final
        basis[b.name] = (inherited.inverted() @ final).to_quaternion()
    return basis


act = bpy.data.actions.new("ROM")
act.use_fake_user = True
rig.animation_data_create().action = act
for pb in rig.pose.bones:
    pb.rotation_mode = "QUATERNION"
markers = bpy.context.scene.timeline_markers
markers.clear()
for i, (name, pose, drop) in enumerate(POSES):
    f = 1 + i * STEP
    for bn, q in solve(pose).items():
        pb = rig.pose.bones[bn]
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=f)
        pb.keyframe_insert("rotation_quaternion", frame=f + STEP // 2)  # hold, then move on
    rig.location.z = -drop
    rig.keyframe_insert("location", index=2, frame=f)
    rig.keyframe_insert("location", index=2, frame=f + STEP // 2)
    markers.new(name, frame=f)
rig.location.z = 0

# the copy with frozen twist bones, to the right
rig2 = rig.copy()
bpy.context.scene.collection.objects.link(rig2)
body2 = body.copy()
bpy.context.scene.collection.objects.link(body2)
body2.parent = rig2
for m in body2.modifiers:
    if m.type == "ARMATURE":
        m.object = rig2
rig2.location.x = GAP
for pb in rig2.pose.bones:
    for c in pb.constraints:
        if c.name == "TwistFollow":
            c.influence = 0.0
rig.name, rig2.name = "ROM_TwistOn", "ROM_TwistOff"
body.name, body2.name = "ROM_TwistOn_Body", "ROM_TwistOff_Body"
for txt, x in (("Twist bones ON", 0.0), ("Twist bones OFF", GAP)):
    cu = bpy.data.curves.new(txt, "FONT")
    cu.body, cu.size, cu.align_x = txt, 0.14, "CENTER"
    ob = bpy.data.objects.new(txt, cu)
    ob.location, ob.rotation_euler = (x, 0, 2.1), (math.radians(90), 0, 0)
    bpy.context.scene.collection.objects.link(ob)

sc = bpy.context.scene
sc.render.fps = 30
sc.frame_start, sc.frame_end = 1, len(POSES) * STEP
sc.frame_set(1)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
log(f"{len(POSES)} poses, {sc.frame_end} frames -> {OUT}")
for i, (name, _, _) in enumerate(POSES):
    log(f"  frame {1 + i * STEP}: {name}")
