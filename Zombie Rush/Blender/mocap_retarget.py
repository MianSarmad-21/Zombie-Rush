"""Real motion capture onto the HavenSurvivor body (2026-11-25): CMU recordings (Blender/MocapSource/CMU, BVH) retargeted
to the player's skeleton as in-place loops at the game's speeds, replacing the hand-built Idle_Aim, Walk and Run.

exec() in the Blender session that holds HavenSurvivor_Rig (Blender/PlayerAnim_Scratch.blend, scene NewChar), or run:
    blender -b Blender/PlayerAnim_Scratch.blend -P Blender/mocap_retarget.py
build() makes the actions; the clips are exported with the others (clips_player.py) into HavenSurvivor_Anims.fbx.

How a recording becomes a clip:
  - every mapped bone takes the source bone's world turn, offset by how the two skeletons differ at rest (each target bone
    is first swung so its rest direction matches the source's rest direction, then follows the source), so the limbs
    point where the actor's did and twist as theirs did; unmapped bones (fingers, toe ends) ride their parents;
  - the hips follow the actor's hips scaled by leg length, with the forward travel taken out (the game moves the body);
  - one gait cycle is cut between two touch-downs of the left foot and resampled to 30 fps, long enough that the
    clip's ground speed equals the game's speed for that move; the seam is closed by spreading the end-to-start
    difference over the loop.
The data: CMU Graphics Lab Motion Capture Database (mocap.cs.cmu.edu), created with funding from NSF EIA-0196217.
"""
import math
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

SRC_DIR = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Blender/MocapSource/CMU/"
TARGET = "HavenSurvivor_Rig"
MESH = "HavenSurvivor_Mesh"
FPS = 30
GAME_HEIGHT = 1.9

MAP = {"Hips": "Hips", "LowerBack": "Spine", "Spine": "Chest", "Spine1": "UpperChest", "Neck": "Neck", "Head": "Head",
       "LeftShoulder": "LeftShoulder", "LeftArm": "LeftUpperArm", "LeftForeArm": "LeftLowerArm", "LeftHand": "LeftHand",
       "RightShoulder": "RightShoulder", "RightArm": "RightUpperArm", "RightForeArm": "RightLowerArm", "RightHand": "RightHand",
       "LeftUpLeg": "LeftUpperLeg", "LeftLeg": "LeftLowerLeg", "LeftFoot": "LeftFoot", "LeftToeBase": "LeftToes",
       "RightUpLeg": "RightUpperLeg", "RightLeg": "RightLowerLeg", "RightFoot": "RightFoot", "RightToeBase": "RightToes"}

# clip: source file, game speed (m/s; 0 = standing), cycles cut (gaits: 1 = two steps), time window in the take (s)
CLIPS = {
    "Walk": dict(src="07_01", speed=1.5),
    "Run": dict(src="09_06", speed=4.0),
    "Idle_Aim": dict(src="40_10", speed=0.0, window=(20.0, 26.0)),
}


def log(*a):
    print("[mocap]", *a, flush=True)


def load_source(name):
    before = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=SRC_DIR + name + ".bvh", axis_forward="-Z", axis_up="Y", global_scale=1.0, frame_start=1,
                            use_fps_scale=False, update_scene_fps=False, update_scene_duration=False)
    src = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    src.name = "MOCAP_" + name
    return src


def chain(arm):
    order, seen = [], set()
    def add(b):
        if b.name in seen: return
        if b.parent: add(b.parent)
        seen.add(b.name); order.append(b)
    for b in arm.data.bones: add(b)
    return order


def leg_length(arm, up, lo, foot):
    B = arm.data.bones
    return (B[lo].head_local - B[up].head_local).length + (B[foot].head_local - B[lo].head_local).length


def sample(src, frames):
    """World turns (3x3) of the mapped source bones and the hips and feet positions, per source frame."""
    sc = bpy.context.scene
    out = []
    for f in frames:
        sc.frame_set(int(f), subframe=f - int(f))
        M = src.matrix_world
        rots = {s: (M @ src.pose.bones[s].matrix).to_3x3().normalized() for s in MAP if s in src.pose.bones}
        out.append(dict(rot=rots, hips=(M @ src.pose.bones["Hips"].head).copy(),
                        lf=(M @ src.pose.bones["LeftFoot"].head).copy(), rf=(M @ src.pose.bones["RightFoot"].head).copy()))
    return out


def find_cycle(src, f0, f1):
    """One gait cycle: between two consecutive touch-downs (height minima) of the left foot, in source frames."""
    # a foot is down when it stops moving across the ground (height alone is noisy); the cycle runs from one left
    # touch-down (the foot coming to rest after its swing) to the next, at least a third of a second later
    # (either foot: a short run take may hold a whole stride for one foot only)
    fr = np.arange(f0, f1)
    s = sample(src, fr)
    for side in ("lf", "rf"):
        p = np.array([[q[side].x, q[side].y] for q in s])
        v = np.linalg.norm(np.diff(p, axis=0), axis=1)
        v = np.convolve(v, np.ones(5) / 5, mode="same")
        slow = v < 0.25 * v.max()
        downs = [i for i in range(10, len(slow)) if slow[i] and not slow[i - 1] and not slow[max(0, i - 10):i - 1].any()]
        for a_ in range(len(downs)):
            for b_ in range(a_ + 1, len(downs)):
                if downs[b_] - downs[a_] >= 40:
                    return float(fr[downs[a_]]), float(fr[downs[b_]])
    return None


def retarget(name, spec, tgt):
    src = load_source(spec["src"])
    act = src.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    src_fps = 120.0
    if "window" in spec:
        f0, f1 = f0 + int(spec["window"][0] * src_fps), f0 + int(spec["window"][1] * src_fps)
    k = leg_length(tgt, "LeftUpperLeg", "LeftLowerLeg", "LeftFoot") / leg_length(src, "LeftUpLeg", "LeftLeg", "LeftFoot")
    game_scale = GAME_HEIGHT / max(v.co.z for v in bpy.data.objects[MESH].data.vertices)
    if spec["speed"] > 0:
        cyc = find_cycle(src, f0 + 5, f1 - 5)
        if cyc is None:
            log(name, "no full cycle found"); bpy.data.objects.remove(src); return None
        c0, c1 = cyc
        s = sample(src, [c0, c1])
        travel = (s[1]["hips"] - s[0]["hips"]); travel.z = 0
        dist_tgt = travel.length * k                       # metres the target covers in one cycle (model units)
        v_model = spec["speed"] / game_scale
        n = max(8, round(dist_tgt / v_model * FPS))
        natural = (c1 - c0) / src_fps
        log(f"{name}: {spec['src']} cycle frames {c0:.0f}-{c1:.0f} ({natural:.2f} s, {travel.length * k * game_scale / natural:.2f} m/s in game) "
            f"-> {n} frames at {spec['speed']} m/s (x{natural * FPS / n:.2f})")
    else:
        c0, c1 = float(f0), float(f1)
        n = round((c1 - c0) / src_fps * FPS)
        travel = Vector()
        log(f"{name}: {spec['src']} standing {c0:.0f}-{c1:.0f} -> {n} frames")
    times = [c0 + (c1 - c0) * i / n for i in range(n + 1)]
    S = sample(src, times)
    # face the travel along -Y (forward); standing: face the way the hips face
    if travel.length > 1e-6:
        heading = math.atan2(travel.y, travel.x)
        want = -math.pi / 2
    else:
        # standing: the body's front is square to the line from the left hip joint to the right one (averaged over
        # the clip, so a weight shift does not swing it)
        sc_ = bpy.context.scene; acc = Vector()
        for f in times[::10]:
            sc_.frame_set(int(f))
            M = src.matrix_world
            r = (M @ src.pose.bones["RightUpLeg"].head) - (M @ src.pose.bones["LeftUpLeg"].head)
            acc += Vector((0, 0, 1)).cross(Vector((r.x, r.y, 0)).normalized())
        heading = math.atan2(acc.y, acc.x); want = -math.pi / 2
    yaw = Matrix.Rotation(want - heading, 3, "Z")
    # rest offsets: the target bone swung onto the source's rest direction, then following the source
    C = {}
    for s_name, t_name in MAP.items():
        if s_name not in src.data.bones or t_name not in tgt.data.bones: continue
        Rs0 = (src.matrix_world @ src.data.bones[s_name].matrix_local).to_3x3().normalized()
        Rt0 = tgt.data.bones[t_name].matrix_local.to_3x3().normalized()
        ds, dt = Rs0.col[1].normalized(), Rt0.col[1].normalized()
        sb = src.data.bones[s_name]
        if sb.length < 1e-3 or s_name in ("Hips", "LowerBack", "Spine", "Spine1", "Neck", "Head", "LeftHand", "RightHand"):
            # the torso, neck and head (and zero-length bones, which the BVH import points anywhere) follow the actor's
            # turn away from their rest: both skeletons stand upright at rest, but their spine and neck bones lean
            # differently inside the body, so pointing this body's bones where the actor's point would tip the
            # chest back and the face up. The limbs swing to the actor's rest direction first (T-pose vs A-pose).
            Rv = Rt0
        else:
            Rv = dt.rotation_difference(ds).to_matrix() @ Rt0
        C[t_name] = (s_name, Rs0.inverted() @ Rv)
    order = chain(tgt)
    rest = {b.name: b.matrix_local.to_3x3().normalized() for b in tgt.data.bones}
    hips_rest = tgt.data.bones["Hips"].head_local.copy()
    h0 = S[0]["hips"].copy()
    floor_src = min(min(p["lf"].z, p["rf"].z) for p in S)          # the actor's ankle when the foot is down
    ankle_t = tgt.data.bones["LeftFoot"].head_local.z               # this body's ankle height at rest
    old = bpy.data.actions.get(name)
    if old: bpy.data.actions.remove(old)
    a = bpy.data.actions.new(name); a.use_fake_user = True
    tgt.animation_data_create(); tgt.animation_data.action = a
    keys = []
    for i, smp in enumerate(S):
        W = {}
        basis = {}
        for b in order:
            p = b.parent
            pW = W[p.name] if p else Matrix.Identity(3)
            pR = rest[p.name] if p else Matrix.Identity(3)
            if b.name in C:
                s_name, off = C[b.name]
                W[b.name] = yaw @ smp["rot"][s_name] @ off
            else:
                W[b.name] = pW @ pR.inverted() @ rest[b.name]
            basis[b.name] = ((pW @ pR.inverted() @ rest[b.name]).inverted() @ W[b.name]).to_quaternion()
        # the hips: the actor's, scaled by leg length, the travel taken out, placed over the rest spot
        # (height: above the actor's lowest ankle in the clip, scaled, on top of this body's own ankle height)
        progress = i / n
        d = smp["hips"] - h0 - travel * progress
        d.z = 0.0
        hp = (yaw @ d) * k
        z = (smp["hips"].z - floor_src) * k + ankle_t
        world_h = Vector((hips_rest.x + hp.x, hips_rest.y + hp.y, z))
        keys.append((basis, rest["Hips"].inverted() @ (world_h - hips_rest)))
    # close the loop: the end-to-start difference spread over the cycle
    q_fix = {n_: keys[0][0][n_] @ keys[-1][0][n_].inverted() for n_ in keys[0][0]}
    l_fix = keys[0][1] - keys[-1][1]
    for i, (basis, loc) in enumerate(keys):
        w = i / n
        for n_, q in basis.items():
            pb = tgt.pose.bones[n_]
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Quaternion().slerp(q_fix[n_], w) @ q
            pb.keyframe_insert("rotation_quaternion", frame=i + 1, group=n_)
        hb = tgt.pose.bones["Hips"]
        hb.location = loc + l_fix * w
        hb.keyframe_insert("location", frame=i + 1, group="Hips")
    a.use_frame_range = True; a.frame_start = 1; a.frame_end = n + 1; a.use_cyclic = True
    bpy.data.objects.remove(src, do_unlink=True)
    for act_ in [x for x in bpy.data.actions if x.users == 0 and not x.use_fake_user]: bpy.data.actions.remove(act_)
    return a


def build(names=None):
    tgt = bpy.data.objects[TARGET]
    made = []
    for name, spec in CLIPS.items():
        if names and name not in names: continue
        a = retarget(name, spec, tgt)
        if a: made.append(a.name)
    tgt.animation_data.action = None
    for pb in tgt.pose.bones: pb.rotation_quaternion = Quaternion(); pb.location = (0, 0, 0)
    return made
