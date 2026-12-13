"""First-person frag grenade on the pistol pack's arms (black leather gloves, charcoal sleeves), 2026-12-09.

    blender -b Blender/FP_Pistol2_Source.blend -P Blender/fp_grenade2_build.py -- [--render DIR] [--sheet DIR] [--export]

Replaces the old FP arms from grenade_anim.py (the body's own arms, a fist with the grenade outside the fingers).
The same arms as the first-person pistol, posed by code (two-bone arm solve + hand turn + finger curl):
  Cook  (COOK_N frames): the grenade comes up into the lower right of the view in a wrapped grip (thumb over the
        spoon), the left hand hooks the pin ring and pulls it out (PIN_F), the right arm cocks back to the ready pose
        (COOK_READY), then holds with a slow sway (looped by the game while the button is held).
  Throw (THROW_N frames): a short wind back, the release ahead and high (RELEASE_T = GrenadeConfig.releaseAt), the
        follow-through down and across, out of view.
Output: Assets/Models/2026-11-18_Grenade/FP_Grenade.fbx (FP_Rig + Arms_Gloves + Arms_Sleeves, FPGrenade on the right
wrist, FPPin_Grenade on the right wrist, FPPin_Hand on the left wrist; takes FPGrenade_Cook, FPGrenade_Throw), origin =
the eye (-Y ahead, +Z up), the same space as FP_Pistol.fbx. The arms keep their own materials (FP2_Gloves, FP2_Sleeve,
from FP_Pistol_Own).
Tuning: the constants below (hand keys in eye space, metres: right, up, forward; hand turn as finger direction and palm
direction in the same axes).
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
GRENADE = PROJECT + "/Assets/Models/2026-11-18_Grenade/Grenade.fbx"
OUT = PROJECT + "/Assets/Models/2026-11-18_Grenade/FP_Grenade.fbx"
SCALE = 0.76            # pack units -> metres (as fp_pistol2_build.py)
VFOV = 55.0             # the game's first-person view angle (WeaponHoldConfig.viewmodelFov)
FPS = 30
COOK_N, THROW_N = 56, 14
# the cook (2026-12-10 pin pull): the grenade comes up into the middle of the view (UP_F), the left index hooks the
# ring (HOOK_F = GrenadeConfig.pinPullAt), yanks the pin straight out along its shaft (PIN_F), holds it up for a beat
# (SHOW_F), then drops away while the right arm cocks (COOK_READY = GrenadeConfig.cookRaise)
UP_F, HOOK_F, PIN_F, SHOW_F, COOK_READY = 6, 11, 15, 19, 25
PULL = 0.10                                        # metres the left hand pulls the pin out along its shaft and away
RELEASE_T = 0.36                                   # GrenadeConfig.releaseAt

# the grenade in the right hand's frame (metres): along the fingers, out of the palm, toward the thumb side
GRIP = (0.125, 0.05, 0.01)
RING_C = Vector((-0.004, -0.022, 0.052))    # the pull ring's centre in the grenade file (build_grenade.py pin())
SHAFT_C = Vector((-0.004, -0.004, 0.052))   # the pin shaft's middle, through the fuse head
PIN_SCALE = 1.4        # first person only: the ring and pin drawn 1.4x so the pull reads on a phone screen

GRIP_TURN = (0.0, 0.0, 180.0)        # extra turn of the grenade in that frame (deg about along, palm, thumb side):
                                     # 180 about the fuse puts the lever under the palm and the ring away from it
FINGER_CURL = {"index": 0.95, "middle": 0.95, "ring": 0.95, "pinky": 0.95, "thumb": 0.9}   # of the pack's pistol grip
LEFT_CURL = {"index": 1.0, "middle": 1.25, "ring": 1.25, "pinky": 1.25, "thumb": 1.0}    # left hand on the pin: a fist, index hooked

# hand keys: wrist place (right, up, fwd), finger direction, palm direction (right, up, fwd), elbow pole (right, up, fwd)
R = {
    "low":     ((0.26, -0.55, 0.22), (0.0, 0.8, 0.6), (-0.8, 0.0, 0.3), (1.0, -1.0, -0.3)),
    "up":      ((0.15, -0.21, 0.37), (-0.3, 0.6, 0.75), (-0.9, 0.1, -0.3), (1.0, -1.0, -0.3)),
    "present": ((0.12, -0.19, 0.36), (-0.35, 0.65, 0.65), (-0.9, 0.1, -0.35), (1.0, -1.0, -0.3)),
    "ready":   ((0.21, -0.17, 0.30), (-0.25, 0.75, 0.6), (-0.85, 0.0, -0.5), (1.0, -1.0, -0.5)),
    "wind":    ((0.27, -0.06, 0.19), (-0.1, 0.95, 0.25), (-0.8, 0.0, -0.6), (1.0, -0.6, -0.8)),
    "release": ((0.10, 0.00, 0.42), (-0.2, 0.55, 0.8), (-0.3, -0.2, 0.9), (1.0, -1.0, -0.2)),
    "follow":  ((-0.04, -0.62, 0.34), (-0.2, -0.4, 0.9), (0.3, -0.3, -0.9), (1.0, -1.0, 0.0)),
}
L = {
    "low":     ((-0.24, -0.60, 0.18), (0.0, 0.8, 0.6), (0.8, 0.0, 0.3), (-1.0, -1.0, -0.3)),
    "pin":     (None, (0.8, 0.5, 0.3), (0.1, 0.25, -0.95), (-1.0, -1.0, -0.3)),  # palm to the eye, index hooked   # wrist found from the pin ring
    "out":     ((-0.16, -0.34, 0.33), (0.2, 0.3, 0.95), (0.4, -0.9, 0.1), (-1.0, -1.0, -0.3)),
    "show":    ((-0.16, -0.15, 0.33), (0.7, 0.6, 0.3), (0.15, 0.2, -0.95), (-1.0, -1.0, -0.3)),  # the pin held up, in view
}

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RENDER = argv[argv.index("--render") + 1] if "--render" in argv else None
SHEET = argv[argv.index("--sheet") + 1] if "--sheet" in argv else None
POSE_ONLY = argv[argv.index("--pose") + 1] if "--pose" in argv else None
def log(*a): print("[fpgrenade2]", *a, flush=True)

sc = bpy.context.scene
def upd(): bpy.context.view_layer.update()

arm = bpy.data.objects["GLTF_created_0"]
root = bpy.data.objects["Sketchfab_model"]
cam = bpy.data.objects["RefCam"]

# ------------------------------------------------------------------ 1. the arms only, in eye space (as fp_pistol2_build)
for n in ("Object_7", "Icosphere", "Object_70", "Object_71", "Object_72", "Object_73", "Object_74"):
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
bpy.data.objects["Object_8"].name = "Arms_Gloves"; bpy.data.objects["Object_9"].name = "Arms_Sleeves"
for m, n in (("organic", "FP2_Gloves"),):
    if m in bpy.data.materials: bpy.data.materials[m].name = n
idle = bpy.data.actions["Idle"]
arm.animation_data.action = idle; sc.frame_set(0); upd()
E = cam.matrix_world.normalized()
R4 = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
root.matrix_world = R4 @ Matrix.Scale(SCALE, 4) @ E.inverted() @ root.matrix_world
upd()
Mw = arm.matrix_world.copy(); arm.parent = None; arm.matrix_world = Mw; upd()
arm.name = "FP_Rig"; arm.data.name = "FP_Rig"
Mw = arm.matrix_world.copy()
Rm = Mw.to_3x3().normalized()
SW = Mw.to_scale()[0]

# the pack's pistol grip (Idle frame 0) as each bone's local turn: the fingers' shape comes from it
BASE = {pb.name: pb.matrix_basis.copy() for pb in arm.pose.bones}
arm.animation_data.action = None
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"; pb.matrix_basis = Matrix()
upd()

def eye(v): return Vector((-v[0], -v[2], v[1]))          # (right, up, fwd) -> eye space (-Y ahead, +X left)
def W(name): return Mw @ arm.pose.bones[name].matrix      # bone world matrix now
def rest_w(name): return Mw @ arm.data.bones[name].matrix_local
def head_w(name): return W(name).translation.copy()

SIDE = {"r": "r", "l": "l"}
B = {s: dict(up=f"{s}_upperarm_{22 if s == 'l' else 48}", fore=f"{s}_forearm_{21 if s == 'l' else 47}",
             wrist=f"{s}_wrist_{15 if s == 'l' else 42}",
             twist=[f"{s}_foretwist_{k}_{n}" for k, n in zip((1, 2, 3, 4), ((20, 16, 17, 19) if s == 'l' else (46, 43, 44, 45)))])
     for s in ("l", "r")}
FING = {s: {f: [b.name for b in arm.data.bones if b.name.startswith(f"{s}_{f}_")] for f in ("thumb", "index", "middle", "ring", "pinky")}
        for s in ("l", "r")}
for s in FING:
    for f in FING[s]:
        FING[s][f].sort(key=lambda n: ("low", "mid", "tip").index(n.split("_")[2]))

# rest-pose geometry (world, eye space): arm plane, lengths, hand frame
def frame(a, n):
    a = a.normalized(); n = (n - a * n.dot(a)).normalized(); return Matrix((a, n, a.cross(n))).transposed()
REST = {}
for s in ("l", "r"):
    S0, E0, W0 = (rest_w(B[s][k]).translation for k in ("up", "fore", "wrist"))
    n0 = (E0 - S0).cross(W0 - E0)
    mid0, idx0, pk0 = (rest_w(FING[s][f][0]).translation for f in ("middle", "index", "pinky"))
    fdir = (mid0 - W0).normalized()
    across = (idx0 - pk0).normalized()
    palm = fdir.cross(across).normalized()
    # palm faces where the fingers curl in the pistol grip
    arm.pose.bones[FING[s]["middle"][0]].matrix_basis = BASE[FING[s]["middle"][0]]
    arm.pose.bones[FING[s]["middle"][1]].matrix_basis = BASE[FING[s]["middle"][1]]
    upd()
    curl = head_w(FING[s]["middle"][2]) - mid0
    if palm.dot(curl) < 0: palm = -palm
    for n in FING[s]["middle"]: arm.pose.bones[n].matrix_basis = Matrix()
    upd()
    REST[s] = dict(S=S0, L1=(E0 - S0).length, L2=(W0 - E0).length, n=n0, up=frame(E0 - S0, n0), fore=frame(W0 - E0, n0),
                   hand=frame(fdir, palm), Rup=rest_w(B[s]["up"]).to_3x3().normalized(),
                   Rfore=rest_w(B[s]["fore"]).to_3x3().normalized(), Rwrist=rest_w(B[s]["wrist"]).to_3x3().normalized(),
                   Rtw=[rest_w(t).to_3x3().normalized() for t in B[s]["twist"]])
log("arm lengths r", round(REST["r"]["L1"], 3), round(REST["r"]["L2"], 3), "shoulder", tuple(round(x, 3) for x in REST["r"]["S"]))

def set_rot(name, Rworld):
    pb = arm.pose.bones[name]
    h = pb.matrix.translation.copy()
    pb.matrix = Matrix.Translation(h) @ (Rm.transposed() @ Rworld).to_4x4()
    upd()

def solve_arm(s, wrist, fingers, palm, pole):
    r = REST[s]; Sh = r["S"]
    v = wrist - Sh; d = max(abs(r["L1"] - r["L2"]) + 1e-3, min(r["L1"] + r["L2"] - 1e-3, v.length)); u = v.normalized()
    a = (r["L1"] ** 2 - r["L2"] ** 2 + d * d) / (2 * d); h = math.sqrt(max(r["L1"] ** 2 - a * a, 0.0))
    p = pole - u * pole.dot(u); p = p.normalized() if p.length > 1e-6 else Vector((0, 0, -1))
    El = Sh + u * a + p * h; Wr = Sh + u * d
    n = (El - Sh).cross(Wr - El)
    if n.dot(r["n"]) < 0 and False: n = -n
    Rup = frame(El - Sh, n) @ r["up"].transposed()
    Rfo = frame(Wr - El, n) @ r["fore"].transposed()
    Rh = frame(fingers, palm) @ r["hand"].transposed()
    set_rot(B[s]["up"], Rup @ r["Rup"])
    set_rot(B[s]["fore"], Rfo @ r["Rfore"])
    # forearm twist: the hand's roll about the forearm, shared out along the twist bones
    ax = (Wr - El).normalized()
    p0 = Rfo @ r["hand"].col[1]; p1 = Rh @ r["hand"].col[1]
    p0 = (p0 - ax * p0.dot(ax)).normalized(); p1 = (p1 - ax * p1.dot(ax)).normalized()
    tw = math.atan2(ax.dot(p0.cross(p1)), p0.dot(p1))
    for k, (t, Rt) in enumerate(zip(B[s]["twist"], r["Rtw"])):
        set_rot(t, Matrix.Rotation(tw * (k + 1) / 4.0, 3, ax) @ Rfo @ Rt)
    set_rot(B[s]["wrist"], Rh @ r["Rwrist"])
    return math.degrees(tw)

def curl(s, amounts):
    for f, names in FING[s].items():
        k = amounts.get(f, 1.0)
        for i, n in enumerate(names):
            q = BASE[FING[s]["middle"][i] if f == "index" else n].to_quaternion()
            arm.pose.bones[n].rotation_quaternion = Quaternion().slerp(q, k) if k <= 1 else q @ Quaternion().slerp(q, k - 1)
    upd()

INDEX_HOOK = (25.0, 75.0, 55.0)    # left index bend (deg, low/mid/tip joints) to hook the pin ring
def hook_index(s, w):
    """Bend the index about its hinge (the bones' local Z; negative curls toward the palm) by w of INDEX_HOOK."""
    for i, n in enumerate(FING[s]["index"]):
        pb = arm.pose.bones[n]
        pb.rotation_quaternion = pb.rotation_quaternion @ Quaternion(Vector((0, 0, 1)), -math.radians(INDEX_HOOK[i]) * w)
    upd()

def hand_frame(s):
    """World frame of the hand now: columns along the fingers, the palm normal, and their cross."""
    return W(B[s]["wrist"]).to_3x3().normalized() @ REST[s]["Rwrist"].transposed() @ REST[s]["hand"]

def pose_key(s, key, wrist=None):
    k = (R if s == "r" else L)[key]
    place = wrist if wrist is not None else eye(k[0])
    return solve_arm(s, place, eye(k[1]), eye(k[2]), eye(k[3]))

# ------------------------------------------------------------------ 2. the grenade on the right wrist
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=GRENADE)
new = [o for o in bpy.data.objects if o not in before]
for o in [o for o in new if o.type != "MESH"]: bpy.data.objects.remove(o, do_unlink=True)
parts = [o for o in bpy.data.objects if o in new and o.type == "MESH"]
pins = [o for o in parts if o.name.startswith("Grenade_Pin")]
parts = [o for o in parts if o not in pins]
for o in bpy.data.objects: o.select_set(False)
for o in parts: o.select_set(True)
bpy.context.view_layer.objects.active = parts[0]
with bpy.context.temp_override(active_object=parts[0], selected_objects=parts, selected_editable_objects=parts):
    bpy.ops.object.join()
gren = bpy.context.view_layer.objects.active; gren.name = "FPGrenade"
for o in [gren] + pins:
    with bpy.context.temp_override(active_object=o, selected_editable_objects=[o], object=o):
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in pins:      # the first-person pin, scaled about its shaft (see PIN_SCALE)
    for v in o.data.vertices: v.co = SHAFT_C + (v.co - SHAFT_C) * PIN_SCALE
pbb = [Vector(c) for c in pins[0].bound_box]
log("pin box", tuple(round(min(v[i] for v in pbb), 3) for i in range(3)), tuple(round(max(v[i] for v in pbb), 3) for i in range(3)))
gb = [gren.matrix_world @ Vector(c) for c in gren.bound_box]
gsize = max((max(p[i] for p in gb) - min(p[i] for p in gb)) for i in range(3))
log("grenade", len(gren.data.polygons), "faces, size", round(gsize, 3), "m; pins", [p.name for p in pins])
sc.render.fps = FPS
if "--export" not in argv:
    gm = bpy.data.materials.new("PreviewOlive"); gm.diffuse_color = (0.2, 0.24, 0.12, 1)
    gm.use_nodes = True; next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.12, 0.15, 0.07, 1)
    pm = bpy.data.materials.new("PreviewPin"); pm.use_nodes = True
    pb_ = next(n for n in pm.node_tree.nodes if n.type == "BSDF_PRINCIPLED"); pb_.inputs["Base Color"].default_value = (0.7, 0.62, 0.3, 1); pb_.inputs["Metallic"].default_value = 1.0
    gren.data.materials.clear(); gren.data.materials.append(gm)
    for o in pins: o.data.materials.clear(); o.data.materials.append(pm)

def grenade_world():
    F = hand_frame("r")
    t = Vector(GRIP)
    c = head_w(B["r"]["wrist"]) + F @ t
    turn = (Matrix.Rotation(math.radians(GRIP_TURN[0]), 3, "X") @ Matrix.Rotation(math.radians(GRIP_TURN[1]), 3, "Y")
            @ Matrix.Rotation(math.radians(GRIP_TURN[2]), 3, "Z"))
    # the fuse (grenade +Z in its file) points out of the thumb side of the fist
    G = F @ turn
    return Matrix.Translation(c) @ G.to_4x4()

def attach(obj, bone, world):
    obj.parent = arm; obj.parent_type = "BONE"; obj.parent_bone = bone
    upd(); obj.matrix_world = world; upd()

# ------------------------------------------------------------------ 3. a still of the grip (tuning)
def grip_still():
    curl("r", FINGER_CURL); curl("l", LEFT_CURL)
    pose_key("r", "ready"); pose_key("l", "low")
    attach(gren, B["r"]["wrist"], grenade_world())
    for p in pins: attach(p, B["r"]["wrist"], grenade_world())
    F = hand_frame("r"); wr = head_w(B["r"]["wrist"])
    tips = sum((head_w(FING["r"][f][2]) for f in ("index", "middle", "ring", "pinky")), Vector()) / 4
    knu = sum((head_w(FING["r"][f][0]) for f in ("index", "middle", "ring", "pinky")), Vector()) / 4
    th = head_w(FING["r"]["thumb"][2])
    log("hand: fingers", tuple(round(x, 2) for x in F.col[0]), "palm", tuple(round(x, 2) for x in F.col[1]),
        "| tips-knuckles . palm", round((tips - knu).normalized().dot(F.col[1]), 2),
        "| knuckles from wrist (along, thumbside, palm)", tuple(round(x, 3) for x in (F.transposed() @ (knu - wr))),
        "| tips", tuple(round(x, 3) for x in (F.transposed() @ (tips - wr))), "| thumb tip", tuple(round(x, 3) for x in (F.transposed() @ (th - wr))))

def eye_cam():
    c = bpy.data.objects.new("FP_Eye", bpy.data.cameras.new("FP_Eye")); sc.collection.objects.link(c)
    c.matrix_world = Matrix.Identity(4); c.rotation_euler = Vector((0, -1, 0)).to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(VFOV); c.data.clip_start = 0.02
    return c

def render_setup(w, h):
    sc.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
    sc.render.resolution_x, sc.render.resolution_y = w, h
    wd = sc.world or bpy.data.worlds.new("W"); sc.world = wd; wd.use_nodes = True
    bg = next(n for n in wd.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.55, 0.6, 0.66, 1); bg.inputs[1].default_value = 1.0
    if "RefSun" not in bpy.data.objects:
        sun = bpy.data.objects.new("RefSun", bpy.data.lights.new("RefSun", "SUN")); sc.collection.objects.link(sun)
        sun.rotation_euler = (math.radians(50), 0, math.radians(200)); sun.data.energy = 3

if POSE_ONLY == "grip" and RENDER:
    os.makedirs(RENDER, exist_ok=True)
    render_setup(1600, 900)
    grip_still()
    c = eye_cam(); sc.camera = c
    sc.render.filepath = os.path.join(RENDER, "grip_eye.png"); bpy.ops.render.render(write_still=True)
    # close-ups of the hand from three sides
    hc = head_w(B["r"]["wrist"]) + hand_frame("r") @ Vector(GRIP) * 0.7
    c2 = bpy.data.objects.new("Close", bpy.data.cameras.new("Close")); sc.collection.objects.link(c2); sc.camera = c2
    c2.data.lens = 50; c2.data.clip_start = 0.01
    sc.render.resolution_x, sc.render.resolution_y = 700, 700
    for nm, d in (("front", Vector((0, -1, 0.2))), ("side", Vector((-1, 0, 0.2))), ("top", Vector((0.2, -0.3, 1))), ("eyeview", Vector((0, 1, 0)))):
        if nm == "eyeview": c2.location = Vector((0, 0, 0)) + (hc - Vector((0, 0, 0))) * 0.55
        else: c2.location = hc + d.normalized() * 0.45
        c2.rotation_euler = (hc - c2.location).to_track_quat("-Z", "Y").to_euler()
        sc.render.filepath = os.path.join(RENDER, f"grip_{nm}.png"); bpy.ops.render.render(write_still=True)
    log("grip renders in", RENDER)

# ------------------------------------------------------------------ 4. the clips
def ease(x): x = max(0.0, min(1.0, x)); return x * x * (3 - 2 * x)
def seg(t, a, b): return max(0.0, min(1.0, (t - a) / (b - a)))
def mix(k1, k2, w):
    """Blend two hand keys (place, fingers, palm, pole); a key's place may be None (filled in by the caller)."""
    out = []
    for a, b in zip(k1, k2):
        if a is None or b is None: out.append(a if b is None else b if a is None else None); continue
        out.append(tuple(x + (y - x) * w for x, y in zip(a, b)))
    return tuple(out)
def path(keys, t):
    """keys: [(time 0..1, key)], eased between neighbours."""
    if t <= keys[0][0]: return keys[0][1]
    for (t0, k0), (t1, k1) in zip(keys, keys[1:]):
        if t <= t1: return mix(k0, k1, ease(seg(t, t0, t1)))
    return keys[-1][1]
def solve(s, key, wrist=None):
    return solve_arm(s, wrist if wrist is not None else eye(key[0]), eye(key[1]), eye(key[2]), eye(key[3]))

LEFT_RELAX = {"index": 0.6, "middle": 0.6, "ring": 0.6, "pinky": 0.6, "thumb": 0.6}
def curl_mix(a, b, w): return {f: a[f] + (b[f] - a[f]) * w for f in a}

def ring_world():
    return pins[0].matrix_world @ (SHAFT_C + (RING_C - SHAFT_C) * PIN_SCALE)

def left_on_ring(key):
    """Left wrist place so the hooked index (between its middle joint and tip) passes through the pin ring."""
    ring = ring_world()
    solve("l", key, wrist=ring + eye((-0.02, -0.08, -0.08)))
    hook = (head_w(FING["l"]["index"][1]) + head_w(FING["l"]["index"][2])) / 2; wr = head_w(B["l"]["wrist"])
    return ring - (hook - wr)

SHAFT = 0.035          # metres the pin slides straight along its shaft before the pull swings away
PULL_AWAY = (-0.85, 0.25, -0.45)   # then the pull carries on toward the left, a little up and toward the eye

def right_key(f):
    """Right hand: up into the middle of the view and held still for the pull (a small give to the right as the pin
    comes free), then cocked back to the ready; a slow sway once ready."""
    t = f / COOK_N
    rk = path([(0.0, R["low"]), (UP_F / COOK_N, R["present"]), (HOOK_F / COOK_N, R["present"]),
               (COOK_READY / COOK_N, R["ready"])], t)
    give = 0.012 * math.sin(math.pi * seg(f, HOOK_F, SHOW_F))
    rk = (tuple(a + b for a, b in zip(rk[0], (give, 0.0, 0.0))),) + rk[1:]
    if f > COOK_READY:
        u = (f - COOK_READY) / (COOK_N - COOK_READY)
        sway = (0.006 * math.sin(2 * math.pi * u), 0.005 * math.sin(4 * math.pi * u), 0.0)
        rk = (tuple(a + b for a, b in zip(rk[0], sway)),) + rk[1:]
    return rk

def pull_place(f):
    """Left wrist place during the yank: straight out along the pin shaft first, then away to the left."""
    d = PULL * ease(seg(f, HOOK_F, PIN_F))
    return hook_place + shaft_dir * min(d, SHAFT) + eye(PULL_AWAY).normalized() * max(0.0, d - SHAFT)

def cook_pose(f):
    curl("r", FINGER_CURL)
    solve("r", right_key(f))
    # left hand: comes up and hooks the ring, yanks the pin out, holds it up, then drops away with it
    if f <= HOOK_F:
        w = ease(seg(f, 1, HOOK_F))
        curl("l", curl_mix(LEFT_RELAX, LEFT_CURL, w)); hook_index("l", w)
        lk = mix(L["low"], (None,) + L["pin"][1:], w)
        solve("l", lk, wrist=eye(L["low"][0]).lerp(hook_place, w))
    elif f <= PIN_F:
        curl("l", LEFT_CURL); hook_index("l", 1.0)
        solve("l", L["pin"], wrist=pull_place(f))
    elif f <= SHOW_F:
        w = ease(seg(f, PIN_F, SHOW_F))
        curl("l", LEFT_CURL); hook_index("l", 1.0)
        solve("l", mix(L["pin"], L["show"], w), wrist=pull_place(PIN_F).lerp(eye(L["show"][0]), w))
    else:
        w = ease(seg(f, SHOW_F, COOK_READY + 4))
        curl("l", curl_mix(LEFT_CURL, LEFT_RELAX, w)); hook_index("l", 1.0 - w)
        solve("l", mix(L["show"], L["low"], w), wrist=eye(L["show"][0]).lerp(eye(L["low"][0]), w))

def throw_pose(f):
    t = f / THROW_N
    rk = path([(0.0, R["ready"]), (0.18, R["wind"]), (RELEASE_T, R["release"]), (1.0, R["follow"])], t)
    curl("r", curl_mix(FINGER_CURL, {k: 0.35 for k in FINGER_CURL}, ease(seg(t, RELEASE_T - 0.06, RELEASE_T + 0.1))))
    solve("r", rk)
    curl("l", LEFT_RELAX); solve("l", L["low"])

def key_all(f):
    for pb in arm.pose.bones:
        pb.keyframe_insert("rotation_quaternion", frame=f, group=pb.name)
        pb.keyframe_insert("location", frame=f, group=pb.name)

def make(name, n, fn):
    a = bpy.data.actions.new(name); a.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = a
    for f in range(n + 1):
        for pb in arm.pose.bones: pb.matrix_basis = Matrix()
        upd(); fn(f); key_all(f + 1)
    a.frame_range = (1, n + 1)
    return a

if POSE_ONLY != "grip":
    # the grenade rides the right wrist as posed at the ready
    curl("r", FINGER_CURL); solve("r", R["ready"]); attach(gren, B["r"]["wrist"], grenade_world())
    pin_in = pins[0]; attach(pin_in, B["r"]["wrist"], grenade_world())
    # where the ring is when the left hand closes on it (the right hand at its hook-frame place)
    for pb in arm.pose.bones: pb.matrix_basis = Matrix()
    upd()
    curl("r", FINGER_CURL); solve("r", right_key(HOOK_F))
    curl("l", LEFT_CURL); hook_index("l", 1.0)
    hook_place = left_on_ring(L["pin"])
    solve("l", L["pin"], wrist=hook_place)
    # the pin shaft runs along the grenade's Y, the ring on its -Y end: the pull starts along that
    shaft_dir = -(gren.matrix_world.to_3x3().normalized() @ Vector((0, 1, 0))).normalized()
    def rufe(v): return tuple(round(x, 2) for x in (-v[0], v[2], -v[1]))   # eye space -> (right, up, fwd)
    log("at the hook: grenade", rufe(gren.matrix_world.translation), "ring", rufe(ring_world()),
        "pull starts toward", rufe(shaft_dir), "fuse toward", rufe(gren.matrix_world.to_3x3().normalized() @ Vector((0, 0, 1))))
    pin_out = pin_in.copy(); pin_out.data = pin_in.data.copy(); pin_out.name = "FPPin_Hand"; sc.collection.objects.link(pin_out)
    attach(pin_out, B["l"]["wrist"], pin_in.matrix_world.copy())
    pin_in.name = "FPPin_Grenade"
    cook = make("FPGrenade_Cook", COOK_N, cook_pose)
    thr = make("FPGrenade_Throw", THROW_N, throw_pose)
    log("clips", [(a.name, tuple(a.frame_range)) for a in (cook, thr)])

    if SHEET:
        os.makedirs(SHEET, exist_ok=True)
        render_setup(640, 360)
        import numpy as np
        c = eye_cam(); sc.camera = c
        for a, frames in ((cook, [1, 5, 7, 10, 12, 13, 14, 16, 18, 20, 22, 24, 26, 30, 50]), (thr, [1, 3, 5, 6, 7, 9, 11, 14])):
            arm.animation_data.action = a
            tiles = []
            for fr in frames:
                sc.frame_set(fr); upd()
                pin_in.hide_render = a is cook and fr > HOOK_F + 1 or a is thr
                pin_out.hide_render = not (a is cook and HOOK_F + 1 < fr <= COOK_READY + 4)
                gren.hide_render = a is thr and fr > RELEASE_T * THROW_N + 1
                sc.render.filepath = os.path.join(SHEET, "_t.png"); bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(sc.render.filepath)
                tiles.append(np.array(im.pixels[:], np.float32).reshape(360, 640, 4)); bpy.data.images.remove(im)
            while len(tiles) % 5: tiles.append(np.zeros((360, 640, 4), np.float32))
            rows = [np.concatenate(tiles[i:i + 5], axis=1) for i in range(0, len(tiles), 5)]
            sheet = np.concatenate(rows[::-1], axis=0)
            img = bpy.data.images.new("s", sheet.shape[1], sheet.shape[0], alpha=True); img.pixels.foreach_set(sheet.ravel())
            img.filepath_raw = os.path.join(SHEET, f"{a.name}.png"); img.file_format = "PNG"; img.save(); bpy.data.images.remove(img)
        log("sheets in", SHEET)

    if "--stills" in argv:          # --stills DIR 12,16,20: single cook frames at 1280 x 720 (tuning close-ups)
        sdir = argv[argv.index("--stills") + 1]; sfr = [int(x) for x in argv[argv.index("--stills") + 2].split(",")]
        os.makedirs(sdir, exist_ok=True); render_setup(1280, 720)
        c = eye_cam(); sc.camera = c; arm.animation_data.action = cook
        for fr in sfr:
            sc.frame_set(fr); upd()
            pin_in.hide_render = fr > HOOK_F + 1
            pin_out.hide_render = not (HOOK_F + 1 < fr <= COOK_READY + 4)
            sc.render.filepath = os.path.join(sdir, f"cook_{fr:02d}.png"); bpy.ops.render.render(write_still=True)
        log("stills in", sdir)

    if "--export" in argv:
        arm.animation_data.action = None
        for pb in arm.pose.bones: pb.matrix_basis = Matrix()
        upd()
        for o in bpy.context.view_layer.objects: o.select_set(False)
        keep = [arm, gren, pin_in, pin_out, bpy.data.objects["Arms_Gloves"], bpy.data.objects["Arms_Sleeves"]]
        for o in keep: o.hide_viewport = False; o.hide_set(False); o.select_set(True)
        bpy.context.view_layer.objects.active = arm
        bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                                 apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                                 bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                                 bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
        log("exported", OUT)
