"""100STYLE motion capture onto the HavenSurvivor body (2026-11-29): same method as mocap_retarget.py (CMU), for the
100STYLE dataset's Xsens recordings (BVH, 60 fps, centimetres).
The data: "The 100STYLE Dataset - Ian Mason" (Mason, Starke, Komura), CC BY 4.0: credited in the game's CREDITS.
Source files: Downloads/100STYLE_2026-11-29/<Style>/<Style>_<Move>.bvh (FW/FR walk/run forward, BW/BR backward,
SW/SR sidestep, ID idle).
exec() in a Blender session whose scene holds HavenSurvivor_Rig and HavenSurvivor_Mesh, then build(); or build(["Walk"]).
"""
import math
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

SRC_DIR = "C:/Mian Sarmad/Unity/Downloads/100STYLE_2026-11-29/"
SRC_FPS = 60.0
HEAD_LEVEL = 1.0       # share of the clip's average forward tilt taken off the neck and head (the actors look down a little)
LEVEL_BONES = ("Neck", "Head")
MAX_RATE = 1.25        # a clip plays at most this much faster than the actor moved (faster looked frantic); the feet slide beyond
CYCLE_MIN = 20          # frames between two touch-downs of the same foot, at least (a third of a second)
TARGET = "HavenSurvivor_Rig"
MESH = "HavenSurvivor_Mesh"
FPS = 30
GAME_HEIGHT = 1.9
PREFIX = "M100_"         # action names: M100_<Clip>

MAP = {"Hips": "Hips", "Chest": "Spine", "Chest3": "Chest", "Chest4": "UpperChest", "Neck": "Neck", "Head": "Head",
       "LeftCollar": "LeftShoulder", "LeftShoulder": "LeftUpperArm", "LeftElbow": "LeftLowerArm", "LeftWrist": "LeftHand",
       "RightCollar": "RightShoulder", "RightShoulder": "RightUpperArm", "RightElbow": "RightLowerArm", "RightWrist": "RightHand",
       "LeftHip": "LeftUpperLeg", "LeftKnee": "LeftLowerLeg", "LeftAnkle": "LeftFoot", "LeftToe": "LeftToes",
       "RightHip": "RightUpperLeg", "RightKnee": "RightLowerLeg", "RightAnkle": "RightFoot", "RightToe": "RightToes"}
TORSO = ("Hips", "Chest", "Chest3", "Chest4", "Neck", "Head", "LeftWrist", "RightWrist")

# clip: source file, game speed (m/s; 0 = standing), cycles cut (gaits: 1 = two steps), time window in the take (s)
CLIPS = {
    "Idle": dict(src="Neutral/Neutral_ID", speed=0.0, window=(10.0, 16.0)),
    "SlowWalk": dict(src="Neutral/Neutral_FW", speed=1.5),
    "Walk": dict(src="Neutral/Neutral_FR", speed=4.0),
    "Run": dict(src="Neutral/Neutral_FR", speed=6.5),
    "Back": dict(src="Neutral/Neutral_BR", speed=3.0, way="back"),
    "CrouchWalk": dict(src="Crouched/Crouched_FW", speed=2.0),
    "CrouchIdle": dict(src="Crouched/Crouched_ID", speed=0.0, window=(10.0, 16.0)),
    "Swat_Idle": dict(src="Swat/Swat_ID", speed=0.0, window=(10.0, 16.0)),
    "Swat_SlowWalk": dict(src="Swat/Swat_FW", speed=1.5),
    "Swat_Walk": dict(src="Swat/Swat_FR", speed=4.0),
    "Swat_Back": dict(src="Swat/Swat_BR", speed=3.0, way="back"),
    "Swat_StrafeLeft": dict(src="Swat/Swat_SR", speed=3.0, way="left"),
    "Swat_StrafeRight": dict(src="Swat/Swat_SR", speed=3.0, way="right"),
    "Neutral_Idle": dict(src="Neutral/Neutral_ID", speed=0.0, window=(10.0, 16.0)),
    "Neutral_Walk": dict(src="Neutral/Neutral_FR", speed=4.0),
    "Neutral_SlowWalk": dict(src="Neutral/Neutral_FW", speed=1.5),
    "Neutral_StrafeLeft": dict(src="Neutral/Neutral_SR", speed=3.0, way="left"),
    "Neutral_StrafeRight": dict(src="Neutral/Neutral_SR", speed=3.0, way="right"),
    "Mix_Idle": dict(fbx="Rifle/Y Bot@Rifle Idle Low Ready.fbx", fps=30.0, speed=0.0),
    "Mix_Walk": dict(fbx="Rifle/Y Bot@Rifle Run.fbx", fps=30.0, speed=4.0, whole=True),
}


def log(*a):
    print("[mocap100]", *a, flush=True)


MIXAMO_DIR = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/Models/2026-11-26_MixamoPlayer/"
# Mixamo bone -> the 100STYLE name the rest of this script uses (so one retarget serves both)
MIXAMO_NAMES = {"Hips": "Hips", "Spine": "Chest", "Spine1": "Chest3", "Spine2": "Chest4", "Neck": "Neck", "Head": "Head",
                "LeftShoulder": "LeftCollar", "LeftArm": "LeftShoulder", "LeftForeArm": "LeftElbow", "LeftHand": "LeftWrist",
                "RightShoulder": "RightCollar", "RightArm": "RightShoulder", "RightForeArm": "RightElbow", "RightHand": "RightWrist",
                "LeftUpLeg": "LeftHip", "LeftLeg": "LeftKnee", "LeftFoot": "LeftAnkle", "LeftToeBase": "LeftToe",
                "RightUpLeg": "RightHip", "RightLeg": "RightKnee", "RightFoot": "RightAnkle", "RightToeBase": "RightToe"}


def load_mixamo(rel):
    """A Mixamo FBX (Y Bot) as a source: scale applied (world = local units), bones renamed to the 100STYLE names."""
    before = set(bpy.data.objects); before_a = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=MIXAMO_DIR + rel, automatic_bone_orientation=False)
    new = [o for o in bpy.data.objects if o not in before]
    src = next(o for o in new if o.type == "ARMATURE")
    for o in new:
        if o is not src: bpy.data.objects.remove(o, do_unlink=True)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    src.select_set(True); bpy.context.view_layer.objects.active = src
    k_ = src.scale.x
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    # the bones are now in metres, but the animation's position keys are still in the file's units: scale them too
    act0 = src.animation_data.action if src.animation_data else None
    if act0:
        for layer in act0.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    for fc in cb.fcurves:
                        if fc.data_path.endswith(".location"):
                            for kp in fc.keyframe_points:
                                kp.co[1] *= k_; kp.handle_left[1] *= k_; kp.handle_right[1] *= k_
    for b in src.data.bones:
        short = b.name.split(":")[-1]
        if short in MIXAMO_NAMES: b.name = "M_" + MIXAMO_NAMES[short]
    for b in src.data.bones:
        if b.name.startswith("M_"): b.name = b.name[2:]
    src.name = "MIX_" + rel.split("@")[-1].replace(".fbx", "")
    acts = [a for a in bpy.data.actions if a not in before_a]
    if acts and src.animation_data: src.animation_data.action = acts[0]
    return src


def load_source(name):
    before = set(bpy.data.objects)
    bpy.ops.import_anim.bvh(filepath=SRC_DIR + name + ".bvh", axis_forward="-Z", axis_up="Y", global_scale=1.0, frame_start=1,
                            use_fps_scale=False, update_scene_fps=False, update_scene_duration=False)
    src = next(o for o in bpy.data.objects if o not in before and o.type == "ARMATURE")
    src.name = "M100_" + name.replace("/", "_")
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


def _facing(M, src):
    """The body's facing: square to the line from the left hip joint to the right one, level."""
    r = (M @ src.pose.bones["RightHip"].head) - (M @ src.pose.bones["LeftHip"].head)
    return Vector((0, 0, 1)).cross(Vector((r.x, r.y, 0))).normalized()


def sample(src, frames):
    """World turns (3x3) of the mapped source bones and the hips and feet positions, per source frame."""
    sc = bpy.context.scene
    out = []
    for f in frames:
        sc.frame_set(int(f), subframe=f - int(f))
        M = src.matrix_world
        rots = {s: (M @ src.pose.bones[s].matrix).to_3x3().normalized() for s in MAP if s in src.pose.bones}
        out.append(dict(rot=rots, hips=(M @ src.pose.bones["Hips"].head).copy(),
                        lf=(M @ src.pose.bones["LeftAnkle"].head).copy(), rf=(M @ src.pose.bones["RightAnkle"].head).copy(),
                        face=_facing(M, src)))
    return out


def find_cycle(src, f0, f1, way="fwd"):
    """One steady gait cycle: between two touch-downs of the same foot (the foot coming to rest after its swing),
    picked where the actor moves fastest (100STYLE takes start and stop, and turn at the ends of the room)."""
    fr = np.arange(f0, f1)
    s = sample(src, fr)
    best = None
    for side in ("lf", "rf"):
        p = np.array([[q[side].x, q[side].y] for q in s])
        v = np.linalg.norm(np.diff(p, axis=0), axis=1)
        v = np.convolve(v, np.ones(5) / 5, mode="same")
        slow = v < 0.25 * v.max()
        downs = [i for i in range(10, len(slow)) if slow[i] and not slow[i - 1] and not slow[max(0, i - 10):i - 1].any()]
        for a_, b_ in zip(downs, downs[1:]):
            if not (CYCLE_MIN <= b_ - a_ <= 4 * CYCLE_MIN): continue
            h0, h1 = s[a_]["hips"], s[b_]["hips"]
            d = Vector((h1.x - h0.x, h1.y - h0.y)).length
            # straight: the hips' path over the cycle should be close to a line (no turning at a wall)
            mid = s[(a_ + b_) // 2]["hips"]
            straight = d > 1e-6 and abs((Vector((mid.x - h0.x, mid.y - h0.y))).cross(Vector((h1.x - h0.x, h1.y - h0.y)).normalized())) < 0.15 * d
            speed = d / (b_ - a_)
            if straight:
                f_ = s[(a_ + b_) // 2]["face"]; t_ = Vector((h1.x - h0.x, h1.y - h0.y, 0)).normalized()
                fwd_, left_ = t_.dot(f_), t_.dot(Vector((0, 0, 1)).cross(f_))
                got = "fwd" if fwd_ > 0.7 else "back" if fwd_ < -0.7 else "left" if left_ > 0.7 else "right" if left_ < -0.7 else ""
                straight = got == way
            if straight and (best is None or speed > best[0]): best = (speed, float(fr[a_]), float(fr[b_]))
    return (best[1], best[2]) if best else None


def retarget(name, spec, tgt):
    src = load_mixamo(spec["fbx"]) if "fbx" in spec else load_source(spec["src"])
    act = src.animation_data.action
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    src_fps = spec.get("fps", SRC_FPS)
    if "window" in spec:
        f0, f1 = f0 + int(spec["window"][0] * src_fps), f0 + int(spec["window"][1] * src_fps)
    k = leg_length(tgt, "LeftUpperLeg", "LeftLowerLeg", "LeftFoot") / leg_length(src, "LeftHip", "LeftKnee", "LeftAnkle")
    game_scale = GAME_HEIGHT / max(v.co.z for v in bpy.data.objects[MESH].data.vertices)
    if spec["speed"] > 0:
        cyc = (float(f0), float(f1)) if spec.get("whole") else find_cycle(src, f0 + 5, f1 - 5, spec.get("way", "fwd"))
        if cyc is None:
            log(name, "no full cycle found"); bpy.data.objects.remove(src); return None
        c0, c1 = cyc
        s = sample(src, [c0, c1])
        travel = (s[1]["hips"] - s[0]["hips"]); travel.z = 0
        dist_tgt = travel.length * k                       # metres the target covers in one cycle (model units)
        v_model = spec["speed"] / game_scale
        natural = (c1 - c0) / src_fps
        n = max(8, round(dist_tgt / v_model * FPS), round(natural * FPS / MAX_RATE))
        if spec.get("whole") and dist_tgt < 0.05: n = max(8, round(natural * FPS))   # an in-place loop: its own timing
        log(f"{name}: {spec.get('src', spec.get('fbx'))} cycle frames {c0:.0f}-{c1:.0f} ({natural:.2f} s, {travel.length * k * game_scale / natural:.2f} m/s in game) "
            f"-> {n} frames at {spec['speed']} m/s (x{natural * FPS / n:.2f})")
    else:
        c0, c1 = float(f0), float(f1)
        n = round((c1 - c0) / src_fps * FPS)
        travel = Vector()
        log(f"{name}: {spec.get('src', spec.get('fbx'))} standing {c0:.0f}-{c1:.0f} -> {n} frames")
    times = [c0 + (c1 - c0) * i / n for i in range(n + 1)]
    S = sample(src, times)
    # the body's facing (square to its hip line, averaged over the clip) along -Y: forward, backward and sideways
    # steps keep their real direction relative to the body
    acc = Vector()
    for smp in S[::max(1, len(S) // 12)]: acc += smp["face"]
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
        if sb.length < 1e-3 or s_name in TORSO:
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
    name = PREFIX + name
    old = bpy.data.actions.get(name)
    if old: bpy.data.actions.remove(old)
    a = bpy.data.actions.new(name); a.use_fake_user = True
    tgt.animation_data_create(); tgt.animation_data.action = a
    # neck and head: the clip's average tilt away from this body's rest elevation, taken off every frame (the motion around it stays)
    def elev(v): return math.asin(max(-1.0, min(1.0, v.z)))
    level = {}
    for t_name in LEVEL_BONES:
        if t_name not in C: continue
        s_name, off = C[t_name]
        d = sum(elev((yaw @ smp["rot"][s_name] @ off).col[1]) for smp in S) / len(S) - elev(rest[t_name].col[1])
        level[t_name] = -d * HEAD_LEVEL
    if level: log(f"{name}: neck/head levelled by " + ", ".join(f"{k} {math.degrees(v):+.1f} deg" for k, v in level.items()))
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
                if b.name in level:
                    v = W[b.name].col[1]; k_ = v.cross(Vector((0, 0, 1)))
                    if k_.length > 1e-6: W[b.name] = Matrix.Rotation(level[b.name], 3, k_.normalized()) @ W[b.name]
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
