"""Move a gun's third-person grip from the Shadow Operative onto the HavenSurvivor body (2026-11-25).

Run:  blender -b Blender/Grip_<Gun>.blend -P Blender/grip_port_haven.py -- <Gun>
then: blender -b Blender/Grip_<Gun>.blend -P Blender/grip_build.py -- <Gun> --export [--render DIR]

The grips in grips.json were built by eye on the Shadow Operative: each hand's bone frame in the gun's space plus
every finger joint. Bone frames do not carry over to another skeleton, but the hand itself does: grip_lab's hand
frame (wrist at the origin, t across the knuckles, u wrist -> knuckles, n out of the palm) is measured on each
body's own bones. So each hand placement goes old bone frame -> hand frame -> new bone frame, and the palm lands
where it was on the gun. The game scales the new body more (x1.145 against x1.052), so the gun is made smaller in
the body's space by the same ratio to keep its size in the game, and the hand placements shrink with it. The
fingers start from the old curls (both skeletons now curl a finger about its local +X) and are closed onto the
gun until they touch (grip_lab.wrap_digit). The scene's body is swapped for HavenSurvivor.fbx and saved.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
BODY = PROJECT + "/Assets/Models/2026-11-25_HavenSurvivor_Final/HavenSurvivor.fbx"
GAME_SCALE_OLD, GAME_SCALE_NEW = 1.052, 1.9 / 1.66     # MeshyBodyTools: each body scaled to 1.9 m
GUN = sys.argv[sys.argv.index("--") + 1]
GRIPS = PROJECT + "/Blender/grips.json"
FINGERS = ("Index", "Middle", "Ring", "Pinky")
DIGITS = ("Thumb",) + FINGERS


def log(*a):
    print("[grip_port]", *a, flush=True)


def tun_rest(rig, side):
    """grip_lab.tun_rest on a given rig: the hand frame at rest, armature space."""
    B = rig.data.bones
    W = B[side + "Hand"].head_local
    kn = [B[f"{side}Hand{f}1"].head_local for f in FINGERS]
    u = (sum(kn, Vector()) / 4 - W).normalized()
    t = B[f"{side}HandIndex1"].head_local - B[f"{side}HandPinky1"].head_local
    t = (t - u * t.dot(u)).normalized()
    n = t.cross(u) if side == "Right" else u.cross(t)
    M = Matrix((t, u, n)).transposed().to_4x4()
    M.translation = W
    return M


def hb2tun(rig, side):
    return rig.data.bones[side + "Hand"].matrix_local.inverted() @ tun_rest(rig, side)


def arm_len(rig, side):
    B = rig.data.bones
    return (B[side + "LowerArm"].head_local - B[side + "UpperArm"].head_local).length + \
           (B[side + "Hand"].head_local - B[side + "LowerArm"].head_local).length


# ------------------------------------------------------------------ the old body's hands, then the swap
old = bpy.data.objects["Player_Rig"]
H_OLD = {s: hb2tun(old, s) for s in ("Right", "Left")}
S_OLD = old.data.bones["RightUpperArm"].head_local.copy()
A_OLD = arm_len(old, "Right")
for o in [o for o in bpy.data.objects if o.parent == old] + [old]:
    bpy.data.objects.remove(o, do_unlink=True)
for a in [a for a in bpy.data.actions if "|" in a.name]:
    bpy.data.actions.remove(a)
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=BODY)
new_objs = [o for o in bpy.data.objects if o not in before]
body = next(o for o in new_objs if o.type == "ARMATURE")
mesh = max((o for o in new_objs if o.type == "MESH"), key=lambda o: len(o.data.vertices))
body.name, mesh.name = "Player_Rig", "Player_Body"
for a in [a for a in bpy.data.actions if "|" in a.name]:
    bpy.data.actions.remove(a)
for p in body.pose.bones:
    p.rotation_mode = "QUATERNION"
H_NEW = {s: hb2tun(body, s) for s in ("Right", "Left")}
S_NEW = body.data.bones["RightUpperArm"].head_local.copy()
A_NEW = arm_len(body, "Right")
log(f"body swapped: arm {A_OLD:.3f} -> {A_NEW:.3f} m, right shoulder {tuple(round(x, 3) for x in S_OLD)} -> {tuple(round(x, 3) for x in S_NEW)}")

# ------------------------------------------------------------------ the grip, carried over
data = json.load(open(GRIPS, encoding="utf-8"))
gr = data[GUN]
meta = gr["meta"]
K = GAME_SCALE_OLD / GAME_SCALE_NEW                     # the gun in the new body's space, so its game size holds
meta["scale"] = meta.get("scale", 1.0) * K
meta["rig_loc"] = list(S_NEW + (Vector(meta["rig_loc"]) - S_OLD) * (A_NEW / A_OLD))
for s in ("Right", "Left"):
    Hg = Matrix(gr[s]["hand_in_gun"])
    F = Hg @ H_OLD[s]                                    # the hand frame in the gun's space
    F.translation = F.translation * K                    # the gun is smaller in this body's space
    gr[s]["hand_in_gun"] = [list(r) for r in (F @ H_NEW[s].inverted())]
log(f"gun scale x{K:.3f} -> {meta['scale']:.3f}, rig at {tuple(round(x, 3) for x in meta['rig_loc'])}")

# ------------------------------------------------------------------ fingers: the old curls, then closed onto the gun
body.name, mesh.name = "Op_Rig", "Op_Mesh"
ns = {}
exec(open(PROJECT + "/Blender/grip_lab.py", encoding="utf-8").read(), ns)
pb, upd, torso, reset_pose = ns["pb"], ns["upd"], ns["torso"], ns["reset_pose"]
gun_rig = bpy.data.objects[GUN + "_Rig"]
for p in gun_rig.pose.bones:
    p.rotation_mode = "QUATERNION"; p.rotation_quaternion = Quaternion(); p.location = (0, 0, 0)
if gun_rig.animation_data:
    gun_rig.animation_data.action = None
gun_rig.location = Vector(meta["rig_loc"])
gun_rig.scale = (meta["scale"],) * 3
reset_pose()
torso(meta["turn"], meta["lean"])
upd()
def gun_frame():
    upd()
    Gw = gun_rig.matrix_world @ gun_rig.pose.bones["Gun"].matrix
    gl, gq, _ = Gw.decompose()
    return Matrix.LocRotScale(gl, gq, None)


# the new arms are a little shorter and the shoulders sit further back: the gun comes back toward the body (5 mm
# a step) until both wrists are within REACH of their arm's full length from the leaned shoulders
REACH = 0.95
G = gun_frame()
step, worst = 0, 0.0
if "pocket" in meta:
    # long guns: grip_build seats the stock in the right shoulder pocket; the fingers are fitted there too
    S = body.pose.bones["RightUpperArm"].head.copy()
    pocket = S + Vector((meta["pocket"][0], -meta["pocket"][2], -meta["pocket"][1]))
    pts = [o.matrix_world @ v.co for o in bpy.data.objects if o.type == "MESH" and o.parent == gun_rig for v in o.data.vertices]
    butt = max(pts, key=lambda p: p.y)
    gun_rig.location = gun_rig.location + (pocket - butt)
    G = gun_frame()
for step in range(0 if "pocket" in meta else 80):
    worst = 0.0
    for s in ("Right", "Left"):
        Sh = body.pose.bones[s + "UpperArm"].head
        W = (G @ Matrix(gr[s]["hand_in_gun"])).translation
        worst = max(worst, (W - Sh).length / arm_len(body, s))
    if worst <= REACH:
        break
    gun_rig.location.y += 0.005
    G = gun_frame()
meta["rig_loc"] = list(gun_rig.location)
log(f"gun brought back {step * 5} mm so the wrists reach (worst {worst:.3f} of the arm's length); rig at {tuple(round(x, 3) for x in gun_rig.location)}")
obst = ns["Obstacles"](ns["gun_bvh"](GUN))
report = []
for s in ("Right", "Left"):
    Hg = Matrix(gr[s]["hand_in_gun"])
    F = G @ Hg @ ns["HB2TUN"][s]
    F2, moved = ns["slide_until_touch"](obst, s, F, F.col[2].to_3d(), max_d=0.04)   # palm onto the gun
    Hg = G.inverted() @ F2 @ ns["HB2TUN"][s].inverted()
    gr[s]["hand_in_gun"] = [list(r) for r in Hg]
    ns["solve_arm2"](s, G @ Hg)
    upd()
    miss = (pb(s + "Hand").matrix.translation - (G @ Hg).translation).length
    fingers = {}
    for d in DIGITS:
        angs = []
        for k in (1, 2, 3):
            q = Quaternion(gr[s]["fingers"].get(f"{s}Hand{d}{k}", (1, 0, 0, 0)))
            angs.append(math.degrees(2 * math.atan2(q.x, q.w)))
        ns["set_digit"](s, d, angs)
        upd()
        if d != "Thumb":
            got, gaps = ns["wrap_digit"](obst, s, d)
        else:
            got, gaps = [round(a) for a in angs], [round(ns["seg_gap"](obst, c) * 1000, 1) for c in ns["digit_caps"](s, d)]
        report.append(f"{s} {d}: {got} deg, gaps {gaps} mm")
        for k in (1, 2, 3):
            n = f"{s}Hand{d}{k}"
            fingers[n] = list(pb(n).rotation_quaternion)
    gr[s]["fingers"] = fingers
    log(f"{s.lower()} hand: palm slid {moved * 1000:.0f} mm onto the gun, wrist off its target by {miss * 1000:.0f} mm")
for r in report:
    log("  " + r)

body.name, mesh.name = "Player_Rig", "Player_Body"
reset_pose()
data[GUN] = gr
json.dump(data, open(GRIPS, "w", encoding="utf-8"), indent=1)
bpy.ops.wm.save_mainfile()
log(f"grips.json [{GUN}] written, {bpy.data.filepath} saved")
