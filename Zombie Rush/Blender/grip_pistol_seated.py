"""The survivor's one-hand pistol grip for the match intro (sitting in the helicopter door, gun in the right hand).

Run:  blender -b Blender/Grip_Pistol.blend -P Blender/grip_pistol_seated.py -- [--export] [key=value ...]

The grip copies the first-person pack's hold (Blender/FP_Pistol2_Source.blend, Idle):
  - the hand high on the handle, the web up under the beavertail, the palm flat on the right panel;
  - middle, ring and little fingers wrapped tight round the front strap, each closing until it touches;
  - the index finger straight along the frame above the trigger guard (finger off the trigger while riding);
  - the thumb forward along the left side of the frame.
Only the right hand's placement on the gun and its finger curls matter to the game: the intro clip moves the arm.

--export writes Assets/Models/2026-11-09_Guns/Pistol/Survivor_Pistol_Seated.fbx: the body skeleton (Armature.002)
with the gun's skeleton riding the right hand, one take Pistol_Seated. Then rerun the gun setup in Unity
(marker Temp/ZR_RunMapCleanup "guns"): GunRig.seatedProxy/seatedClip, used by BodyGunPose while HandsFromBody.
The blend file is not saved.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(bpy.data.filepath))
PROJECT = os.path.dirname(HERE)
OUTF = os.path.join(PROJECT, "Assets", "Models", "2026-11-09_Guns", "Pistol", "Survivor_Pistol_Seated.fbx")
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
EXPORT = "--export" in args
TUNE = {}
for a in args:
    if "=" in a:
        k, v = a.split("=")
        TUNE[k] = float(v)


def T(k, d):
    return TUNE.get(k, d)


def log(*a):
    print("ZR_SEATED", *a)


# ------------------------------------------------------------------ the rigs from the grip file, at rest
body = bpy.data.objects["Player_Rig"]
mesh = bpy.data.objects["Player_Body"]
gun_rig = bpy.data.objects["Pistol_Rig"]
for rig in (body, gun_rig):
    rig.animation_data_create()
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion()
        pb.location = (0, 0, 0)
if gun_rig.parent is not None:
    mw = gun_rig.matrix_world.copy()
    gun_rig.parent = None
    gun_rig.matrix_world = mw

BONES = [b.name for b in body.data.bones]
ML = {b.name: b.matrix_local.copy() for b in body.data.bones}
PAR = {b.name: (b.parent.name if b.parent else None) for b in body.data.bones}
HEAD = {b.name: b.head_local.copy() for b in body.data.bones}
TAIL = {b.name: b.tail_local.copy() for b in body.data.bones}


class Pose:
    def __init__(self):
        self.q = {n: Quaternion() for n in BONES}

    def fk(self):
        M = {}
        for n in BONES:
            basis_ = self.q[n].to_matrix().to_4x4()
            p = PAR[n]
            M[n] = ML[n] @ basis_ if p is None else M[p] @ (ML[p].inverted() @ ML[n]) @ basis_
        return M

    def world_rot(self, n, R):
        M = self.fk()
        p = PAR[n]
        base = (M[p] @ (ML[p].inverted() @ ML[n])).to_3x3()
        self.q[n] = (base.inverted() @ R).to_quaternion()

    def aim(self, n, d):
        M = self.fk()
        p = PAR[n]
        base = (M[p] @ (ML[p].inverted() @ ML[n])).to_3x3()
        y0 = (base @ Vector((0, 1, 0))).normalized()
        S = y0.rotation_difference(Vector(d).normalized()).to_matrix()
        self.world_rot(n, S @ base)

    def two_bone(self, upper, lower, end, target, pole):
        M = self.fk()
        sh = M[upper].translation
        l1 = (HEAD[lower] - HEAD[upper]).length
        l2 = (HEAD[end] - HEAD[lower]).length
        v = Vector(target) - sh
        d = max(abs(l1 - l2) + 1e-3, min(l1 + l2 - 1e-3, v.length))
        u = v.normalized()
        a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
        h = math.sqrt(max(l1 * l1 - a * a, 0.0))
        pole = Vector(pole)
        perp = (pole - u * pole.dot(u)).normalized()
        elbow = sh + u * a + perp * h
        self.aim(upper, elbow - sh)
        self.aim(lower, sh + u * d - elbow)
        return v.length - d


# ------------------------------------------------------------------ skinning for contact tests
gi = {g.index: g.name for g in mesh.vertex_groups}
NV = len(mesh.data.vertices)
REST_CO = np.array([v.co for v in mesh.data.vertices], np.float64)
W = {}
for v in mesh.data.vertices:
    for g in v.groups:
        n = gi.get(g.group)
        if n in ML and g.weight > 0.001:
            W.setdefault(n, ([], []))
            W[n][0].append(v.index)
            W[n][1].append(g.weight)
W = {n: (np.array(i), np.array(w)) for n, (i, w) in W.items()}


def owned(names, thr=0.5):
    s = set()
    for n in names:
        if n in W:
            i, w = W[n]
            s |= set(i[w > thr].tolist())
    return np.array(sorted(s), int)


WB = list(W.keys())
WD = np.zeros((NV, len(WB)))
for b, n in enumerate(WB):
    WD[W[n][0], b] = W[n][1]
WD /= np.maximum(WD.sum(1, keepdims=True), 1e-9)
MLI = {n: ML[n].inverted() for n in WB}


def skin(P, ids):
    M = P.fk()
    A = np.array([np.array(M[n] @ MLI[n]) for n in WB])
    co = np.c_[REST_CO[ids], np.ones(len(ids))]
    X = np.einsum("bij,kj->kbi", A[:, :3, :], co)
    return np.einsum("kb,kbi->ki", WD[ids], X)


# ------------------------------------------------------------------ the gun in front of the right shoulder (only the hand-to-gun is used)
sh = HEAD["RightUpperArm"]
gun_rig.location = sh + Vector((-0.05, -T("gfwd", 0.38), -T("gdown", 0.30)))
gun_rig.rotation_euler = (0, 0, 0)
# the pistol at its in-game size: Unity imports Pistol.fbx at 1.25 (BodyGunPose.Place takes only the grip's position
# and turn, so the scale here only makes the hand close on the gun the player sees)
gun_rig.scale = (T("gscale", 1.25),) * 3
bpy.context.view_layer.update()
GM = gun_rig.matrix_world.copy()
GR = GM.to_3x3().normalized()
gun_parts = [o for o in bpy.data.objects if o.type == "MESH" and o.parent == gun_rig]


def gun_bvh():
    dg = bpy.context.evaluated_depsgraph_get()
    verts, polys = [], []
    for o in gun_parts:
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        base = len(verts)
        verts += [o.matrix_world @ v.co for v in me.vertices]
        polys += [[base + i for i in p.vertices] for p in me.polygons]
        ev.to_mesh_clear()
    return BVHTree.FromPolygons(verts, polys)


BVH = gun_bvh()


def inside(p):
    n, o, d = 0, Vector(p), Vector((0.0123, 0.0071, 1.0)).normalized()
    for _ in range(16):
        hit, nrm, idx, dist = BVH.ray_cast(o, d, 2.0)
        if hit is None:
            break
        n += 1
        o = hit + d * 1e-4
    return n % 2 == 1


def gap(points):
    best = 1e9
    for p in points:
        loc, nrm, idx, d = BVH.find_nearest(Vector(p))
        if loc is None:
            continue
        if d < 0.02 and inside(p):
            d = -d
        best = min(best, d)
    return best


def G(right=0.0, up=0.0, fwd=0.0):
    """Gun-space direction (shooter's right, up, muzzle) in world."""
    return (GR @ Vector((-right, -fwd, up))).normalized()


def GP(right=0.0, up=0.0, fwd=0.0):
    return GM @ Vector((-right, -fwd, up))


# ------------------------------------------------------------------ the right hand's frame (as grip_pistol.py measures it)
def hand_frame(side):
    h = side + "Hand"
    ids = owned([h] + [side + "Hand%s%d" % (f, i) for f in ("Index", "Middle", "Ring", "Pinky") for i in (1, 2, 3)] + [side + "HandThumb%d" % i for i in (1, 2, 3)], 0.3)
    V = REST_CO[ids]
    _, _, vt = np.linalg.svd(V - V.mean(0))
    nrm = Vector(vt[2].tolist())
    wrist = HEAD[h]
    fmid = (HEAD[side + "HandMiddle1"] + TAIL[side + "HandMiddle3"]) * 0.5
    along = fmid - wrist
    along = (along - nrm * along.dot(nrm)).normalized()
    tv = TAIL[side + "HandThumb3"] - wrist
    thumb = (tv - along * tv.dot(along) - nrm * tv.dot(nrm)).normalized()
    palm = thumb.cross(along) if side == "Right" else along.cross(thumb)
    curl_ = along.cross(palm).normalized()
    tdir = (TAIL[side + "HandThumb3"] - HEAD[side + "HandThumb1"]).normalized()
    tcurl = tdir.cross((palm * 0.8 - thumb * 0.5).normalized()).normalized()
    return dict(along=along, palm=palm.normalized(), curl=curl_, tcurl=tcurl, thumb=thumb,
                rest=ML[h].to_3x3(), wrist_to_palm=(HEAD[side + "HandIndex1"] - wrist).length)


HF = hand_frame("Right")


def basis(a, n):
    a = a.normalized()
    n = (n - a * n.dot(a)).normalized()
    return Matrix((a, n, a.cross(n))).transposed()


def hand_rot(along, palm):
    R = basis(along, palm) @ basis(HF["along"], HF["palm"]).transposed()
    return R @ HF["rest"]


def chain(f):
    return ["RightHand%s%d" % (f, k) for k in (1, 2, 3)]


def bend(P, bones, axis, degs):
    for b, d in zip(bones, degs):
        local = (ML[b].to_3x3().inverted() @ axis).normalized()
        P.q[b] = Quaternion(local, math.radians(d))


# a gloved hand gives a little: palm and fingers may press this far into the gun before they count as stopped
SQUEEZE = T("squeeze", 0.004)


def wrap(P, bones, axis, ratio, limit, step=2.0, touch=None):
    """Close one chain the way a hand closes (all joints in a fixed ratio) until it touches the gun,
    then each joint past the touching one closes on until it touches too (fingertips round the far side)."""
    touch = -SQUEEZE if touch is None else touch
    ids = [owned(bones[j:]) for j in range(len(bones))]
    k = 0.0
    while k < limit:
        k += step
        bend(P, bones, axis, [k * r for r in ratio])
        if gap(skin(P, ids[0])) < touch:
            k -= step
            break
    degs = [k * r for r in ratio]
    bend(P, bones, axis, degs)
    for j in range(1, len(bones)):
        while degs[j] < k * ratio[j] + 45:
            degs[j] += step
            bend(P, bones, axis, degs)
            if gap(skin(P, ids[j])) < touch:
                degs[j] -= step
                bend(P, bones, axis, degs)
                break
    return degs


# ------------------------------------------------------------------ the hold
P = Pose()
# hand line forward-down across the grip (the handle rakes back), palm on the right panel facing the gun's left
# r_in turns the knuckles in towards the gun: this hand is thick, and with its line straight along the gun the heel
# touches the panel while the knuckles stand 5 cm off it, so the fingers curl round in front of the strap
r_along = G(-T("r_in", 0.0), -T("r_down", 0.30), T("r_fwd", 0.91))
r_palm = G(-1.0, 0, 0)
# palm centre on the handle's right panel, high: the handle runs 4-10 cm under the Gun bone's origin (the frame
# over the trigger guard) and from 2 cm in front of it to 4 cm behind; the web sits up under the beavertail
r_anchor = GP(0.0, T("r_up", -0.042), T("r_fwd0", 0.0)) - r_along * HF["wrist_to_palm"] * 0.55
R = hand_rot(r_along, r_palm)
# the palm sinks into the panel: this stylised glove is about 3 cm thick from the palm skin to the knuckle bones (twice
# a real hand), so with the palm only touching, the fingers are too short to reach round the front strap. The sunk part
# is hidden inside the gun; seen from outside the hand closes tight on the handle.
palm_ids = owned(["RightHand"], 0.6)
best = None
for k in range(0, 41):
    s = 0.05 - k * 0.0025
    wrist = r_anchor - r_palm * s
    P.two_bone("RightUpperArm", "RightLowerArm", "RightHand", wrist, (-0.8, 0.2, -1.0))
    P.world_rot("RightHand", R)
    if gap(skin(P, palm_ids)) < -T("palm_sink", 0.015):
        break
    best = s
s = best if best is not None else 0.05
miss = P.two_bone("RightUpperArm", "RightLowerArm", "RightHand", r_anchor - r_palm * s, (-0.8, 0.2, -1.0))
P.world_rot("RightHand", R)
log("palm slid in to", round(s, 4), "m off the panel; arm short by", round(miss, 3))

# middle, ring, little: wrapped round the front strap at set bends (base, middle, tip joints), tips on the left panel.
# Set, not solved: the middle finger's base starts against the strap, so a contact solve never closes it.
curls = {}
FIST = {"Middle": (T("m1", 45), T("m2", 65), T("m3", 40)), "Ring": (T("r1", 58), T("r2", 65), T("r3", 40)),
        "Pinky": (T("p1", 60), T("p2", 65), T("p3", 40))}
for f, d in FIST.items():
    bend(P, chain(f), HF["curl"], d)
    curls[f] = list(d)
# index: straight along the frame over the trigger guard, a slight natural bend, stopped short of the frame
# (the base joint also swings up about the palm's normal, so the finger lies on the frame instead of under the guard)
idx = chain("Index")
want = [T("i1", 6.0), T("i2", 5.0), T("i3", 3.0)]


def index_pose(w):
    bend(P, idx, HF["curl"], w)
    local = (ML[idx[0]].to_3x3().inverted() @ HF["palm"]).normalized()
    P.q[idx[0]] = Quaternion(local, math.radians(T("i_up", -55.0))) @ P.q[idx[0]]


index_pose(want)
while gap(skin(P, owned(idx))) < -0.002 and want[0] > -12:
    want = [w - 1.0 for w in want]
    index_pose(want)
curls["Index"] = want
# thumb: forward along the left side, resting on the frame
curls["Thumb"] = wrap(P, chain("Thumb"), HF["tcurl"], ratio=(0.5, 1.0, 0.8), limit=T("thumb", 30))
log("curls", {k: [round(d) for d in v] for k, v in curls.items()})
_M = P.fk()
_t = GM.inverted() @ (body.matrix_world @ _M["RightHandIndex3"].translation)
log("index tip joint: right %+.3f up %+.3f fwd %+.3f" % (-_t.x, _t.z, -_t.y))
for _f in ("Index", "Middle", "Ring", "Pinky"):
    _p = GM.inverted() @ (body.matrix_world @ _M["RightHand%s1" % _f].translation)
    log(_f, "knuckle: right %+.3f up %+.3f fwd %+.3f" % (-_p.x, _p.z, -_p.y))
hand_ids = owned(["RightHand"] + sum((chain(f) for f in ("Index", "Middle", "Ring", "Pinky", "Thumb")), []), 0.3)
log("deepest point inside the gun (m)", round(-min(0.0, gap(skin(P, hand_ids))), 4))
for _n in ["RightHand"] + sum((chain(f) for f in ("Index", "Middle", "Ring", "Pinky", "Thumb")), []):
    _ids = owned([_n], 0.5)
    if len(_ids):
        _g = gap(skin(P, _ids))
        if _g < 0.003:
            log("  ", _n, "gap", round(_g, 4))
M = P.fk()
th = (M["RightHandThumb3"].translation - M["RightHandThumb1"].translation).normalized()
g = GR.inverted() @ th
log("thumb runs: right %+.2f up %+.2f fwd %+.2f" % (-g.x, g.z, -g.y))

for n in BONES:
    body.pose.bones[n].rotation_quaternion = P.q[n]
bpy.context.view_layer.update()

# ------------------------------------------------------------------ the take and the export
ARM = ["RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand"] + sum((chain(f) for f in ("Index", "Middle", "Ring", "Pinky", "Thumb")), [])
old = bpy.data.actions.get("Pistol_Seated")
if old:
    bpy.data.actions.remove(old)
act = bpy.data.actions.new("Pistol_Seated")
body.animation_data.action = act
for f in (1, 2):
    for n in ARM:
        body.pose.bones[n].keyframe_insert("rotation_quaternion", frame=f, group=n)

if EXPORT:
    mw = gun_rig.matrix_world.copy()
    gun_rig.parent = body
    gun_rig.parent_type = "BONE"
    gun_rig.parent_bone = "RightHand"
    bpy.context.view_layer.update()
    gun_rig.matrix_world = mw
    bpy.context.view_layer.update()
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    body.select_set(True)
    gun_rig.select_set(True)
    bpy.context.view_layer.objects.active = body
    body.name = "Armature.002"          # the survivor's armature node in the game
    sc = bpy.context.scene
    sc.frame_start, sc.frame_end = 1, 2
    bpy.ops.export_scene.fbx(filepath=OUTF, use_selection=True, object_types={"ARMATURE"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    body.name = "Player_Rig"
    gun_rig.parent = None
    gun_rig.matrix_world = mw
    bpy.context.view_layer.update()
    log("exported", OUTF)
