"""First-person pump shotgun (2026-11-29): the AK's hand-pack arms (G36 pack, black leather gloves and black sleeves)
holding our Shadowline pump shotgun, moved by the shotgun's own gun clips (Blender/clips_gun_shotgun.py): the pack has no
pump moves, so its idle pose gives the stance and the two hands' grip, and every frame of each gun clip puts the gun where
the clip moves it (in the pack's j_gun place, as the AK sits), the right hand on the wrist of the stock and the left hand
riding the clip's HandL (on the pump: racks it on every shot; feeds shells into the loading port in the reload), both arms
reaching their wrists by a two-bone solve. Made from Blender/fp_pack_pistol.py.

Run (from the project folder; the gun blend is only read):
  blender -b Blender/Gun_Shotgun.blend -P Blender/fp_pack_shotgun.py -- [--render DIR] [--sheets] [--export] [--save]
ZR_FP_OUT / ZR_FP_BLEND: a trial build outside the game (FBX folder / blend path).
"""
import bpy, bmesh, math, os, re, sys
import numpy as np
from mathutils import Matrix, Vector, Quaternion, Euler

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
PACK_FBX = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/GameAssets/FPH/g36-with-hands-and-animation/source/G36 By BillyTheKid.fbx"
TEX_DIR = PROJECT + "/Assets/Models/2026-11-10_FPArms/Textures"
OUT_DIR = os.environ.get("ZR_FP_OUT") or PROJECT + "/Assets/Models/2026-11-10_FPArms"
GUN = "Shotgun"

# ------------------------------------------------------------------ tuning
INCH = 0.0254
GUN_SCALE = 1.0                     # Shotgun.fbx import scale in Unity
ARM_SCALE = 1.0                     # the arms are drawn this much bigger, so the hand meets the gun at its true size (a hand
                                    # on a 1.25x grip cannot close round it); from the eye it reads as a real hand, a bit nearer
GRIP_OFFSET = (0.86, -0.23, -2.6)  # as the AK: the stock wrist in the pack right hand;   # gun origin (top of the grip) in the pack's j_gun space, inches (x muzzle, y left, z up)
GRIP_TURN = (0.0, 0.0, 0.0)         # the gun turned in the right hand about its origin, degrees about j_gun x, y, z
HOLD_POS = (18.0, 0.0, -1.6)       # gun origin at rest in front of the eye, inches in the game (forward, left, up)
HOLD_TURN = (0.0, 0.0, 0.0)         # degrees: roll (top to the right), pitch (muzzle up), yaw (muzzle left)
SHOULDER_RI = (0.0, 0.0, 0.0)       # shoulder shifts, inches (forward, left, up): the eye never sees the shoulders, so they
SHOULDER_LE = (0.0, 0.0, 0.0)       # sit where the arms reach the gun nearly straight (a folded arm fills the screen)
SHOULDER_AT_RI = (-0.10, -0.24, -0.30)               # or put the shoulder right here: metres from the eye in the game (forward, left, up);
SHOULDER_AT_LE = (0.18, 0.10, -0.30)               # set, it replaces the shift above
SUP_ROT = (0.0, 0.0, 0.0)         # left hand: the pack's handguard wrap turned about the gun's X (left), Y (back), Z (up), degrees
SUP_OFF = (0.0, -0.03, -0.035)           # left palm shift from the clip's HandL, gun metres (right, forward, up)
SUP_HAND_DIR = (0.15, 0.95, 0.2)     # left hand aimed outright (gun axes right, forward, up): wrist to middle knuckle...
SUP_PALM = (1.0, 0.0, 0.2)          # ...and the way its palm faces (onto the grip); SUP_ROT then turns it a little more
POLE_R = (0.2, -1.0, -1.0)          # elbow direction hints in the eye's frame (forward, left, up)
POLE_L = (0.2, 1.0, -1.0)
GUN_AT = (0.15, -0.17, 0.15)         # see HOLD: the stock wrist in the eye frame, metres (right, up, forward); None = AK place
GUN_TURN = (3.0, 2.0, 0.0)           # degrees: muzzle left (towards the crosshair), muzzle up, roll
GUN_SHIFT = (0.05, 0.02, -0.16)         # the gun (and both hands with it) moved in the eye frame, metres (right, up, forward)
LEFT_ROLL = 0.0                      # degrees the left hand turns round the pump (about the barrel)
LEFT_SHIFT = (0.008, 0.03, -0.03)        # the pack's left-hand hold moved onto our pump, gun metres (right, forward, up)
FIT_MODE = 0.0
TWIST_SHARE = 0.5                   # share of the hand's roll the forearm twist bones take
FOV = 55.0
WATCH_BONE = "j_wristtwist_le"; WATCH_MAX_VERTS = 400
DROP_MATERIALS = ("alpha_col", "digit_anim")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def opt(name):
    return argv[argv.index(name) + 1] if name in argv and argv.index(name) + 1 < len(argv) else None
RENDER = opt("--render")
for _i, _a in enumerate(argv):
    if _a == "--set" and _i + 1 < len(argv):
        _k, _v = argv[_i + 1].split("=", 1)
        globals()[_k] = tuple(float(x) for x in _v.split(",")) if "," in _v else float(_v)
        print("[fppistol] set", _k, "=", globals()[_k])
SHOULDER_SHIFT = dict(ri=SHOULDER_RI, le=SHOULDER_LE)
for _n in ['FIT_GAP', 'FIT_CURL', 'FINGER_SHARE', 'SUP_CUP', 'SUP_THUMB', 'SUP_PULL', 'SUP_KEEP', 'FIT_OPEN', 'THUMB_OPEN', 'KNUCKLE_SPOT_R', 'KNUCKLE_SPOT_L', 'LEFT_AIM', 'WEB_PULL', 'THUMB_SPOT_R', 'WRIST_SPOT_R', 'WRIST_PULL', 'THUMB_SPOT_L']:
    if _n in globals(): globals()[_n + "_SET"] = globals()[_n]
def log(*a): print("[fpshotgun]", *a, flush=True)
sc = bpy.context.scene
def upd(): bpy.context.view_layer.update()

# ------------------------------------------------------------------ 1. scene: our gun + the pack
gun = bpy.data.objects[GUN + "_Rig"]
keep = {gun.name} | {o.name for o in bpy.data.objects if o.parent == gun}
for o in list(bpy.data.objects):
    if o.name not in keep: bpy.data.objects.remove(o, do_unlink=True)
gun_clips = {c: bpy.data.actions[c] for c in ("Idle", "Fire", "Reload", "Draw")}
for a in list(bpy.data.actions):
    if a.name not in gun_clips: bpy.data.actions.remove(a)
gun.animation_data_create()

before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=PACK_FBX)
new = [o for o in bpy.data.objects if o not in before]
pk = next(o for o in new if o.type == "ARMATURE")
arms_src = next(o for o in new if o.type == "MESH" and any(s.material and "sleeve" in s.material.name for s in o.material_slots))
for o in new:
    if o.type == "MESH" and o is not arms_src: bpy.data.objects.remove(o, do_unlink=True)
pk.animation_data_create()
pk.animation_data.action = next(a for a in bpy.data.actions if a.name.split("|")[-1] == "idle")
sc.frame_set(1); upd()
BASE = {pb.name: pk.matrix_world @ pb.matrix for pb in pk.pose.bones}   # the pack's idle pose (world, inches)
pk.animation_data.action = None
for pb in pk.pose.bones: pb.matrix_basis = Matrix()
def _subtree(n):
    out = [n]
    for b in pk.data.bones[n].children: out += _subtree(b.name)
    return out
BASE0 = dict(BASE)                                     # before the shoulder shift: the hands' hold on the gun comes from here
for _side, _v in SHOULDER_SHIFT.items():
    _tv = BASE["tag_view"].to_3x3().normalized()
    _at = globals().get(f"SHOULDER_AT_{_side.upper()}")
    _d = (BASE["tag_view"].translation + _tv @ (Vector(_at) / (INCH * ARM_SCALE)) - BASE[f"j_shoulder_{_side}"].translation
          if _at is not None else _tv @ Vector(_v))
    for _n in _subtree(f"j_shoulder_{_side}"): BASE[_n] = Matrix.Translation(_d) @ BASE[_n]
for a in list(bpy.data.actions):
    if a.name not in gun_clips: bpy.data.actions.remove(a)

# arms mesh: no watch, no dust overlay (same clean-up as fp_pack_rifle.py)
me = arms_src.data
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
drop = {i for i, s in enumerate(arms_src.material_slots) if s.material and s.material.name.split(".")[0] in DROP_MATERIALS}
kill = {f for f in bm.faces if f.material_index in drop}
dl = bm.verts.layers.deform.active; gi = {g.name: g.index for g in arms_src.vertex_groups}
seen = set()
for v in bm.verts:
    if v.index in seen: continue
    st, comp = [v], []; seen.add(v.index)
    while st:
        q = st.pop(); comp.append(q)
        for e in q.link_edges:
            o = e.other_vert(q)
            if o.index not in seen: seen.add(o.index); st.append(o)
    if len(comp) <= WATCH_MAX_VERTS and all(set(k for k, w in q[dl].items() if w > 0.05) <= {gi[WATCH_BONE]} for q in comp):
        for q in comp: kill.update(q.link_faces)
bmesh.ops.delete(bm, geom=list(kill), context="FACES")
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
bm.to_mesh(me); bm.free()

# ------------------------------------------------------------------ 2. frames
def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0); return t * t * (3 - 2 * t)
V0 = BASE["tag_view"]                                   # the eye (pack view frame: x forward, y left, z up)
RZ90 = Matrix.Rotation(math.pi / 2, 4, "Z")              # gun axes (muzzle -Y, top +Z) -> pack axes (muzzle +X, top +Z)
GS = Matrix.Scale(GUN_SCALE / ARM_SCALE / INCH, 4)       # gun metres -> pack inches (the pack is drawn ARM_SCALE bigger)
def grip_turn(): return Euler([math.radians(a) for a in GRIP_TURN], "XYZ").to_matrix().to_4x4()
OFFJ = Matrix.Translation(GRIP_OFFSET) @ grip_turn() @ RZ90 @ GS   # gun space -> j_gun space
_vr = V0.to_3x3().normalized()                          # eye frame: x forward, y left, z up
if GUN_AT is not None:
    # placed outright in front of the eye (GUN_AT: the stock wrist, metres right / up / forward; GUN_TURN: degrees muzzle
    # left / muzzle up / roll top-right), as first-person shooters frame a pump gun: low right, receiver in view
    _e = Euler((math.radians(GUN_TURN[2]), -math.radians(GUN_TURN[1]), math.radians(GUN_TURN[0])), "XYZ").to_matrix().to_4x4()
    HOLD = V0 @ Matrix.Translation(Vector((GUN_AT[2], -GUN_AT[0], GUN_AT[1])) / INCH) @ _e @ RZ90 @ GS
else:
    HOLD = (Matrix.Translation(_vr @ Vector((GUN_SHIFT[2], -GUN_SHIFT[0], GUN_SHIFT[1])) / INCH)
            @ BASE["j_gun"] @ OFFJ)                     # in the pack hands as the AK, moved GUN_SHIFT
def gun_axes(v):
    """(right, forward, up) in gun space -> gun vector (right is -X, forward -Y)."""
    return Vector((-v[0], -v[1], v[2]))
def view_dir(v): return (V0.to_3x3().normalized() @ Vector(v)).normalized()

# right hand: its pose on the grip, relative to the gun (from the pack: hand on the G36 grip at GRIP_OFFSET)
GUN_IDLE = BASE["j_gun"] @ OFFJ
children = {}
for b in pk.data.bones:
    if b.parent: children.setdefault(b.parent.name, []).append(b.name)
def subtree(n):
    out = [n]
    for c in children.get(n, []): out += subtree(c)
    return out
R_HAND = subtree("j_wrist_ri"); L_HAND = subtree("j_wrist_le")
# left hand: the pack's wrap, turned into a support grip; its palm point (between wrist and knuckles) at HandL
KNUCK = ("j_index_le_1", "j_mid_le_1", "j_ring_le_1", "j_pinky_le_1")
def palm_point(W):
    k = sum((W[n].translation for n in KNUCK if n in W), Vector()) / len([n for n in KNUCK if n in W])
    return (W["j_wrist_le"].translation + k) / 2
L_REL = {n: BASE["j_wrist_le"].inverted() @ BASE[n] for n in L_HAND}     # fingers relative to the left wrist
PALM_IN_WRIST = BASE["j_wrist_le"].inverted() @ palm_point(BASE)
SUP_R0 = (GUN_IDLE.normalized().inverted() @ BASE["j_wrist_le"]).to_quaternion()  # left wrist turn in gun space (pack hold)
def _frame(a, b):
    a = a.normalized(); b = (b - a * b.dot(a)).normalized()
    return Matrix((a, b, a.cross(b))).transposed()
if SUP_HAND_DIR is not None:
    # the left wrist turned so the hand points SUP_HAND_DIR with its palm to SUP_PALM, held in the clip's HandL space
    gun.animation_data.action = gun_clips["Idle"]; sc.frame_set(1); upd()
    _Gr = (HOLD @ gun.pose.bones["Gun"].matrix).to_3x3().normalized()
    _Hr = (HOLD.to_3x3().normalized() @ gun.pose.bones["HandL"].matrix.to_3x3().normalized())
    _w = BASE["j_wrist_le"]; _hd = BASE["j_mid_le_1"].translation - _w.translation
    _c = BASE["j_mid_le_2_end"].translation - BASE["j_mid_le_1"].translation        # the fingers curl toward the palm
    _Q = _frame(_Gr @ gun_axes(SUP_HAND_DIR), _Gr @ gun_axes(SUP_PALM)) @ _frame(_hd, _c).transposed()
    SUP_R0 = (_Hr.inverted() @ _Q @ _w.to_3x3().normalized()).to_quaternion()
def rebuild_sup():
    global SUP_R
    SUP_R = Euler([math.radians(a) for a in SUP_ROT], "XYZ").to_quaternion() @ SUP_R0   # turned about the gun's X, Y, Z
rebuild_sup()

def solve_arm(W, side, target, pole_v):
    """Two-bone reach of shoulder/elbow to the wrist target (full turn); the twist bone shares the hand's roll;
    every other bone rides its parent. Returns the new pose and how far the wrist fell short (inches)."""
    sh, el, wr = W[f"j_shoulder_{side}"], W[f"j_elbow_{side}"], W[f"j_wrist_{side}"]
    S, E, P = sh.translation, el.translation, wr.translation
    T = target.translation
    a, b = (E - S).length, (P - E).length
    dist = (T - S).length; d = min(dist, a + b - 0.05)
    dirv = (T - S).normalized()
    pole = view_dir(pole_v); pole = pole - dirv * pole.dot(dirv)
    n = pole.normalized() if pole.length > 1e-6 else Vector((0, 0, -1))
    cosA = max(-1.0, min(1.0, (a * a + d * d - b * b) / (2 * a * d)))
    E2 = S + dirv * a * cosA + n * a * math.sqrt(max(0.0, 1 - cosA * cosA))
    q1 = (E - S).rotation_difference(E2 - S)
    P2 = E2 + (T - E2).normalized() * b
    q2 = (q1 @ (P - E)).rotation_difference(P2 - E2)
    new = dict(W)
    new[f"j_shoulder_{side}"] = Matrix.Translation(S) @ q1.to_matrix().to_4x4() @ Matrix.Translation(-S) @ sh
    new[f"j_elbow_{side}"] = Matrix.Translation(E2) @ (q2 @ q1).to_matrix().to_4x4() @ Matrix.Translation(-E) @ el
    wt = target.copy(); wt.translation = P2
    new[f"j_wrist_{side}"] = wt
    # forearm twist: the hand's roll about the forearm, shared with the twist bone
    follow = new[f"j_elbow_{side}"] @ el.inverted() @ wr
    dq = follow.to_quaternion().rotation_difference(wt.to_quaternion())
    axis = (P2 - E2).normalized()
    proj = Vector((dq.x, dq.y, dq.z)).dot(axis)
    twist = Quaternion((dq.w, *(axis * proj))).normalized()
    ang = twist.angle * (1 if Vector((twist.x, twist.y, twist.z)).dot(axis) >= 0 else -1)
    ang = (ang + math.pi) % (2 * math.pi) - math.pi     # the short way round
    fixed = {f"j_shoulder_{side}", f"j_elbow_{side}", f"j_wrist_{side}"}
    tw = f"j_wristtwist_{side}"
    if tw in W:
        rot = Quaternion(axis, ang * TWIST_SHARE).to_matrix().to_4x4()
        base = new[f"j_elbow_{side}"] @ el.inverted() @ W[tw]
        h = base.translation
        new[tw] = Matrix.Translation(h) @ rot @ Matrix.Translation(-h) @ base
        fixed.add(tw)
    for bone in pk.data.bones:
        if bone.name in fixed or bone.parent is None: continue
        p = bone.parent.name
        if new[p] is not W[p]:
            new[bone.name] = new[p] @ W[p].inverted() @ W[bone.name]
    TWIST_LOG.setdefault(side, []).append(math.degrees(ang))
    return new, dist - d

TWIST_LOG = {}
def frame_pose(clip, f):
    gun.animation_data.action = gun_clips[clip]; sc.frame_set(f); upd()
    Gm = gun.pose.bones["Gun"].matrix                  # gun root space (rig at the origin)
    Hm = gun.pose.bones["HandL"].matrix
    G_w = HOLD @ Gm                                    # the gun in the world (with the game's size in its scale)
    Gu = G_w.normalized()
    W = dict(BASE)
    W["j_gun"] = (G_w @ OFFJ.inverted()).normalized()  # the pack's gun bone follows our gun
    # right hand rides the grip
    tgt_r = Gu @ XRN["j_wrist_ri"]                     # right wrist on the grip (its fingers follow the wrist)
    # left hand: turn = the clip's HandL turn x the support turn; palm point on HandL
    tgt_l = (HOLD @ Hm).normalized() @ LREL             # the pack's left-hand hold, carried by the clip's HandL
    W, miss_r = solve_arm(W, "ri", tgt_r, POLE_R)
    W, miss_l = solve_arm(W, "le", tgt_l, POLE_L)
    return W, miss_r, miss_l

XRN = {n: GUN_IDLE.normalized().inverted() @ BASE0[n] for n in R_HAND}  # right hand relative to the gun (unit scale)
gun.animation_data.action = gun_clips["Idle"]; sc.frame_set(1); upd()
_H0 = (HOLD @ gun.pose.bones["HandL"].matrix).normalized()
# the pump sits much further forward than the G36 handguard the pack hand holds: the hand slides along the gun until its
# palm is over the pump (HandL), keeping the pack's height and side; LEFT_SHIFT tunes it from there
_fw = (HOLD.to_3x3() @ Vector((0, -1, 0))).normalized()
_slide = _fw * (_H0.translation - palm_point(BASE0)).dot(_fw)
_roll = (Matrix.Translation(_H0.translation) @ Matrix.Rotation(math.radians(LEFT_ROLL), 4, _fw)
         @ Matrix.Translation(-_H0.translation))       # the hand turned round the pump: palm under it, fingers up the right side
LREL = _H0.inverted() @ Matrix.Translation(_slide + HOLD.to_3x3() @ gun_axes(LEFT_SHIFT)) @ _roll @ BASE0["j_wrist_le"]
log(f"left hand slid {_slide.length * INCH * 100:.1f} cm forward onto the pump")

# ------------------------------------------------------------------ 2b. fit the hands: nothing inside the gun or the other hand
# On the Idle hold (the right hand never moves on the grip, so it holds for every clip): each palm is pushed out of what
# it sinks into (right: the gun, by GRIP_OFFSET; left: the gun and the right hand, by SUP_OFF), then each finger is
# curled or opened until it just touches (FIT_GAP) without going in. Penetration is measured on the skinned glove mesh.
FIT = globals().get("FIT_MODE", 1.0)   # 0 off, 0.3 report only, 1 fit (--set FIT_MODE=)
FIT_GAP = globals().get("FIT_GAP_SET", 0.03)                      # inches left between a glove and what it rests on
FIT_CURL = globals().get("FIT_CURL_SET", (-60.0, 35.0))            # degrees a finger may open or close from the pack's shape
FINGER_SHARE = globals().get("FINGER_SHARE_SET", {"_0": 0.4, "_1": 1.0, "_2": 0.9})   # how much each joint takes of a finger's curl
from mathutils.bvhtree import BVHTree
_PARENT = {b.name: (b.parent.name if b.parent else None) for b in pk.data.bones}
_ORDER = [b.name for b in pk.data.bones]
CURL = {}                                              # bone -> extra turn in its own frame
BASE_ORIG, BASE0_ORIG = dict(BASE), dict(BASE0)
def apply_curls():
    for D, O in ((BASE, BASE_ORIG), (BASE0, BASE0_ORIG)):
        for n in R_HAND[1:] + L_HAND[1:]:
            p = _PARENT[n]
            D[n] = D[p] @ (O[p].inverted() @ O[n]) @ CURL.get(n, Matrix())
def rebuild_grip():
    global OFFJ, GUN_IDLE, XRN
    OFFJ = Matrix.Translation(GRIP_OFFSET) @ grip_turn() @ RZ90 @ GS
    GUN_IDLE = BASE["j_gun"] @ OFFJ
    XRN = {n: GUN_IDLE.normalized().inverted() @ BASE0[n] for n in R_HAND}
LAST_W = {}
def pose_pack(clip="Idle", f=1):
    W, _, _ = frame_pose(clip, f)
    LAST_W.clear(); LAST_W.update(W)
    gun.matrix_world = HOLD
    inv = pk.matrix_world.inverted()
    for n in _ORDER:
        b = pk.data.bones[n]; C = inv @ W[n]
        if b.parent:
            P = inv @ W[b.parent.name]
            pk.pose.bones[n].matrix_basis = (b.parent.matrix_local.inverted() @ b.matrix_local).inverted() @ (P.inverted() @ C)
        else:
            pk.pose.bones[n].matrix_basis = b.matrix_local.inverted() @ C
    upd()
    return W
def world_bvh(objs, keep_vert=None):
    """An obstacle: (nearest-point tree, triangles as an array) of the given meshes as they stand, in the world."""
    dg = bpy.context.evaluated_depsgraph_get(); bmx = bmesh.new()
    for o in objs:
        oe = o.evaluated_get(dg); m = oe.to_mesh(); m.transform(oe.matrix_world)
        if keep_vert is not None:
            t = bmesh.new(); t.from_mesh(m); t.verts.ensure_lookup_table()
            bmesh.ops.delete(t, geom=[v for v in t.verts if not keep_vert(v.index)], context="VERTS")
            t.to_mesh(m); t.free()
        bmx.from_mesh(m); oe.to_mesh_clear()
    bmesh.ops.recalc_face_normals(bmx, faces=bmx.faces)
    bmesh.ops.triangulate(bmx, faces=bmx.faces)
    tris = np.array([[tuple(v.co) for v in f.verts] for f in bmx.faces], np.float64)
    tree = BVHTree.FromBMesh(bmx); bmx.free()
    return tree, tris
RAY_DIRS = [Vector(d).normalized() for d in ((0.83, 0.31, 0.47), (-0.29, 0.91, -0.31), (0.37, -0.42, -0.83))]
def is_inside(tree, p):
    """Ray parity, three slanted rays, majority vote: a point is inside when its rays cross the surface an odd number
    of times (does not trust face directions, which the downloaded gun gets wrong in places)."""
    odd = 0
    for d in RAY_DIRS:
        q, n, far = p.copy(), 0, 40.0
        while n < 40:
            hit = tree.ray_cast(q, d, far)
            if hit[0] is None: break
            n += 1; step = (hit[0] - q).length + 1e-4; far -= step; q = hit[0] + d * 1e-4
            if far <= 0: break
        odd += n % 2
    return odd >= 2
def arm_points():
    dg = bpy.context.evaluated_depsgraph_get(); oe = arms_src.evaluated_get(dg); m = oe.to_mesh()
    pts = [oe.matrix_world @ v.co for v in m.vertices]; oe.to_mesh_clear()
    return pts
def scan(obsts, idx, pts, limit=2.0):
    """Signed distance (inches, inside negative) and the way out (inside) or away (outside) for each vertex."""
    sd = [9.0] * len(idx); way = [None] * len(idx)
    P = np.array([tuple(pts[i]) for i in idx])
    for tree, tris in obsts:
        near = [tree.find_nearest(pts[i], limit) for i in idx]
        cand = [k for k, r in enumerate(near) if r[0] is not None]
        if not cand: continue
        for k in cand:
            loc, _, _, d = near[k]; q = pts[idx[k]]
            v = -d if is_inside(tree, q) else d
            if v < sd[k]: sd[k] = v; way[k] = (loc - q) if v < 0 else (q - loc)
    return sd, way
def closest(obsts, idx, pts):
    sd, way = scan(obsts, idx, pts)
    k = min(range(len(sd)), key=lambda i: sd[i]) if sd else None
    return (sd[k], way[k], pts[idx[k]]) if k is not None else (9.0, None, None)
_GI = {g.index: g.name for g in arms_src.vertex_groups}
def _owner(v):
    w = max(v.groups, key=lambda g: g.weight, default=None)
    return _GI.get(w.group) if w else None
_OWN = [_owner(v) for v in arms_src.data.vertices]
def verts_of(names): return [i for i, n in enumerate(_OWN) if n in names]
def finger_bones(f, s): return [n for n in (f"j_{f}_{s}_0", f"j_{f}_{s}_1", f"j_{f}_{s}_2") if n in pk.data.bones
                                and (f == "thumb" or not n.endswith("_0"))]
def finger_verts(f, s): return verts_of({n for n in _ORDER if n.startswith(f"j_{f}_{s}_") and (f == "thumb" or not n.endswith("_0"))})
def moved_by(f, s, w_min=0.1):
    """Every vertex the finger's curled bones pull (some palm skin too), so a closing finger never drags it inside."""
    names = {_GI_INV[n] for n in finger_bones(f, s) + [b + "_end" for b in finger_bones(f, s)] if n in _GI_INV}
    return [v.index for v in arms_src.data.vertices if sum(g.weight for g in v.groups if g.group in names) >= w_min]
_GI_INV = {n: i for i, n in _GI.items()}
def hand_verts(s): return palm_verts(s) + [i for f in ("index", "mid", "ring", "pinky", "thumb") for i in finger_verts(f, s)]
def palm_verts(s): return verts_of({f"j_wrist_{s}", f"j_ringpalm_{s}", f"j_pinkypalm_{s}"} |
                                   {f"j_{f}_{s}_0" for f in ("index", "mid", "ring", "pinky")})
def set_curl(bones, axis_w, deg):
    for n in bones:
        R = BASE_ORIG[n].to_3x3().normalized()
        a = R.inverted() @ axis_w
        CURL[n] = Quaternion(a.normalized(), math.radians(deg) * FINGER_SHARE[n[-2:]]).to_matrix().to_4x4()
FINGER_AXIS = {}
def finger_axis(f, s, target):
    bones = finger_bones(f, s)
    head, tip = BASE_ORIG[bones[0]].translation, BASE_ORIG[bones[-1]].translation
    if f == "thumb":
        return (tip - head).cross(target - head).normalized()
    k = (BASE_ORIG[f"j_index_{s}_1"].translation - BASE_ORIG[f"j_pinky_{s}_1"].translation).normalized()
    return k if (Quaternion(k, 0.2) @ (tip - head) + head - target).length < (tip - target).length else -k
def open_hand(s, target, deg):
    for f in ("index", "mid", "ring", "pinky", "thumb"):
        FINGER_AXIS[(f, s)] = finger_axis(f, s, target)
        set_curl(finger_bones(f, s), FINGER_AXIS[(f, s)], deg)
    apply_curls(); rebuild_grip()
THUMB_OPEN = globals().get("THUMB_OPEN_SET", -70.0)
def set_thumb(bones, ax1, ax2, a, b):
    for n in bones:
        R = BASE_ORIG[n].to_3x3().normalized().inverted(); k = FINGER_SHARE[n[-2:]]
        CURL[n] = (Quaternion((R @ ax1).normalized(), math.radians(a) * k) @ Quaternion((R @ ax2).normalized(), math.radians(b) * k)).to_matrix().to_4x4()
def gun_spot(v):
    return (HOLD @ gun.pose.bones["Gun"].matrix) @ gun_axes(v)
def fit_thumb(s, trees, spot=None):
    """The thumb has two ways to move (curl and swing): try a grid and keep the spot that rests on the surface
    without going in (or, failing that, goes in least)."""
    bones = finger_bones("thumb", s); idx = sorted(set(finger_verts("thumb", s)) | set(moved_by("thumb", s)))
    ax1 = FINGER_AXIS[("thumb", s)]
    head, tip = BASE_ORIG[bones[0]].translation, BASE_ORIG[bones[-1]].translation
    ax2 = (tip - head).cross(ax1).normalized()
    best = None
    for a in range(-90, 61, 15):
        for b in range(-90, 91, 15):
            set_thumb(bones, ax1, ax2, a, b); apply_curls(); rebuild_grip(); pose_pack()
            g = closest(trees, idx, arm_points())[0]
            # cost: going in is worst, then (with a spot) the tip far from its spot, else turning far from the pack's thumb
            key = 10.0 * max(0.0, FIT_GAP - g)
            if spot is not None: key += (LAST_W[f"j_thumb_{s}_2_end"].translation - gun_spot(spot)).length
            else: key += 0.5 * (abs(a) + abs(b)) / 90.0 + 0.3 * min(max(0.0, g - FIT_GAP), 1.0)
            if best is None or key < best[0]: best = (key, a, b, g)
    set_thumb(bones, ax1, ax2, best[1], best[2]); apply_curls(); rebuild_grip(); pose_pack()
    if spot is not None:
        log(f"  {s} thumb tip {(LAST_W[f'j_thumb_{s}_2_end'].translation - gun_spot(spot)).length * 2.54:.1f} cm from its spot")
        Gi = (HOLD @ gun.pose.bones["Gun"].matrix).inverted()
        def ga(n): v = Gi @ LAST_W[n].translation; return tuple(round(x * 100, 1) for x in (-v.x, -v.y, v.z))
        log(f"  {s} thumb (gun cm right, fwd, up): base {ga(f'j_thumb_{s}_0')} mid {ga(f'j_thumb_{s}_1')} tip {ga(f'j_thumb_{s}_2_end')}; "
            f"index knuckle {ga(f'j_index_{s}_1')} wrist {ga(f'j_wrist_{s}')}")
    return ("thumb", best[1], best[3], best[2])
FINGER_MIN = {("index", "ri"): -30.0}   # the trigger finger lies straight along the frame, never bent back
THUMB_REACH = 1.0                   # inches the glove's thumb tip runs past its last bone
def aim_thumb(s, trees, spot, out_step=0.12, tries=12):
    """Swing the whole thumb from its root so it points at spot (gun metres), then move the spot out along the gun's
    left until the thumb rests on things without going in."""
    b0 = f"j_thumb_{s}_0"; idx = sorted(set(finger_verts("thumb", s)) | set(moved_by("thumb", s)))
    out = Vector((-1.0, 0.0, 0.0)); sp = Vector(spot); g = 9.0   # spots are (right, forward, up): out is to the gun's left
    for k in range(tries):
        pose_pack(); W = LAST_W
        base = W[b0].translation
        tip = W[f"j_thumb_{s}_2"].translation + (W[f"j_thumb_{s}_2"].translation - W[f"j_thumb_{s}_1"].translation).normalized() * THUMB_REACH
        tgt = gun_spot(tuple(sp))
        ax = (tip - base).cross(tgt - base)
        if ax.length > 1e-6:
            ang = (tip - base).angle(tgt - base)
            c0 = CURL.get(b0, Matrix())
            Rb = W[b0].to_3x3().normalized() @ c0.to_3x3().inverted()
            CURL[b0] = (Quaternion((Rb.inverted() @ ax).normalized(), ang).to_matrix() @ c0.to_3x3()).to_4x4()
            apply_curls(); rebuild_grip()
        pose_pack(); g = closest(trees, idx, arm_points())[0]
        if g >= FIT_GAP: break
        sp = sp + out * (out_step * INCH)              # out a little (inches -> gun metres)
    tipd = ((W[f"j_thumb_{s}_2"].translation) - gun_spot(tuple(sp))).length * 2.54
    return sp, g, k
def fit_finger(f, s, trees, open_deg):
    """Close the finger from open until it just touches; returns (finger, curl, gap)."""
    bones = finger_bones(f, s); idx = sorted(set(finger_verts(f, s)) | set(moved_by(f, s))); axis = FINGER_AXIS[(f, s)]
    def gap(deg):
        set_curl(bones, axis, deg); apply_curls(); rebuild_grip(); pose_pack()
        return closest(trees, idx, arm_points())[0]
    # step through the whole range (a finger may wrap round something, so clear/inside is not one-sided): keep the
    # tightest curl that stays clear, then refine against the next step in
    lo = max(FIT_CURL[0], FINGER_MIN.get((f, s), FIT_CURL[0]))
    steps = list(range(int(lo), int(FIT_CURL[1]) + 1, 10))
    gaps = [gap(d) for d in steps]
    clear = [i for i, g in enumerate(gaps) if g >= FIT_GAP]
    if not clear:
        i = max(range(len(gaps)), key=lambda k: gaps[k]); return (f, steps[i], gap(steps[i]))
    i = max(clear)
    if i + 1 < len(steps):
        a, b = steps[i], steps[i + 1]
        for _ in range(5):
            m = (a + b) / 2
            if gap(m) >= FIT_GAP: a = m
            else: b = m
        return (f, a, gap(a))
    return (f, steps[i], gap(steps[i]))
def place_energy(obsts, idx, palm_idx, extra=None):
    """How badly the open hand sits: squared depth of every vertex inside (or closer than FIT_GAP), plus a pull that
    keeps the palm on the surface."""
    pose_pack(); pts = arm_points()
    sd, _ = scan(obsts, idx, pts)
    e = FIT_INSIDE * sum((FIT_GAP - d) ** 2 for d in sd if d < FIT_GAP)
    pal = [sd[k] for k, i in enumerate(idx) if i in palm_idx]
    pg = min(pal) if pal else 9.0
    if pg > FIT_GAP: e += 0.5 * min(pg - FIT_GAP, 2.0) ** 2
    if extra: e += extra()
    return e, min(sd), pg
def place_hand(get, put, obsts, idx, palm_idx, steps, min_step=0.12, extra=None):
    """Pattern search over the hand's placement parameters (get/put a list); steps are the first step sizes."""
    x = list(get()); e, g, pg = place_energy(obsts, idx, palm_idx, extra)
    st = list(steps); n = 0
    while max(s_ / s0 for s_, s0 in zip(st, steps)) > min_step and n < 160:
        better = False
        for i in range(len(x)):
            for sgn in (1, -1):
                y = list(x); y[i] += sgn * st[i]; put(y); n += 1
                e2, g2, pg2 = place_energy(obsts, idx, palm_idx, extra)
                if e2 < e - 1e-6: x, e, g, pg, better = y, e2, g2, pg2, True; break
            put(x)
        if not better: st = [v * 0.5 for v in st]
    put(x)
    return e, g, pg, n
def place_multi(get, put, obsts, idx, palm_idx, steps, starts, extra=None):
    """Run the placement search from several starting points (each a list for put, or None for the current one);
    keep the one that sits best."""
    x0 = list(get()); best = None
    for st in starts:
        put(list(st) if st is not None else x0)
        r = place_hand(get, put, obsts, idx, palm_idx, steps, extra=extra)
        log(f"  start {st}: energy {r[0]:.3f}, worst {r[1] * 2.54:+.2f} cm, palm gap {r[2] * 2.54:.2f} cm")
        if best is None or r[0] < best[0][0] - 0.01: best = (r, list(get()))   # ties go to the earlier start
    put(best[1])
    return best[0]
def get_right(): return list(GRIP_OFFSET) + list(GRIP_TURN)
def put_right(x):
    global GRIP_OFFSET, GRIP_TURN
    GRIP_OFFSET, GRIP_TURN = tuple(x[:3]), tuple(x[3:]); rebuild_grip()
def get_left(): return [v * 100 for v in SUP_OFF] + list(SUP_ROT)          # cm and degrees
def put_left(x):
    global SUP_OFF, SUP_ROT
    SUP_OFF, SUP_ROT = tuple(v / 100 for v in x[:3]), tuple(x[3:]); rebuild_sup()
def move_right(v):                                     # hand out by v = gun in by -v, in j_gun space
    global GRIP_OFFSET
    Rj = LAST_W["j_gun"].to_3x3().normalized()        # the posed gun bone (the hand sits on it as in the pack)
    GRIP_OFFSET = tuple(Vector(GRIP_OFFSET) - Rj.inverted() @ v); rebuild_grip()
def move_left(v):
    global SUP_OFF
    d = HOLD.to_3x3().inverted() @ v                   # world inches -> gun metres
    SUP_OFF = tuple(Vector(SUP_OFF) + Vector((-d.x, -d.y, d.z)))

def fit_report(label, obst_r, obst_l):
    pts = arm_points()
    for s_, ob in (("ri", obst_r), ("le", obst_l)):
        parts = [("palm", palm_verts(s_))] + [(f, finger_verts(f, s_)) for f in ("index", "mid", "ring", "pinky", "thumb")]
        txt = []
        for nm, ids in parts:
            sd, _ = scan(ob, ids, pts)
            txt.append(f"{nm} {min(sd) * 2.54:+.1f}/{sum(d < 0 for d in sd)}")
        log(f"fit {label} {s_}: " + ", ".join(txt) + "  (deepest cm / verts inside)")
SUP_CUP = globals().get("SUP_CUP_SET", (-0.05, -0.015, -0.06))   # left hand centre on the grip's left side, over the right fingers, gun metres (right, fwd, up)
FIT_INSIDE = 10.0                   # weight of any glove inside something, against the pulls
KNUCKLE_SPOT_R = globals().get("KNUCKLE_SPOT_R_SET", (0.028, 0.025, -0.004))   # right index knuckle: front right of the grip, trigger high
KNUCKLE_SPOT_L = globals().get("KNUCKLE_SPOT_L_SET", (-0.035, 0.065, -0.045))   # left index knuckle: front left, under the trigger guard
LEFT_AIM = globals().get("LEFT_AIM_SET", 1.0)       # 1: place the left hand outright (angle + knuckle spot); 0: search   # right index knuckle height on the gun (metres from the grip top): level with the trigger
WEB_PULL = globals().get("WEB_PULL_SET", 0.0)
WRIST_SPOT_R = globals().get("WRIST_SPOT_R_SET", (0.01, -0.085, -0.045))   # right wrist straight behind the grip: palm over the back strap
WRIST_PULL = globals().get("WRIST_PULL_SET", 0.8)
THUMB_SPOT_R = globals().get("THUMB_SPOT_R_SET", (-0.03, 0.03, -0.002))   # right thumb tip: forward on the frame's left side
THUMB_SPOT_L = globals().get("THUMB_SPOT_L_SET", (-0.035, 0.06, -0.018))  # left thumb tip: under and ahead of the right one
SUP_THUMB = globals().get("SUP_THUMB_SET", (-0.03, 0.07, -0.005))  # where the left thumb reaches: forward along the frame's left side, gun metres
SUP_PULL = globals().get("SUP_PULL_SET", 0.05)                     # how hard the left hand is drawn to SUP_CUP (per square inch)
SUP_KEEP = globals().get("SUP_KEEP_SET", 0.0005)                   # how hard it keeps the SUP_ROT turn it was given (per square degree)
FIT_OPEN = globals().get("FIT_OPEN_SET", -45.0)                    # degrees the fingers open before the palm is placed
if FIT > 0:
    gun_parts = [o for o in gun.children_recursive if o.type == "MESH"]
    pose_pack(); gun_tree = world_bvh(gun_parts)
    right_ids = set(i for i, n in enumerate(_OWN) if n and re.search(r"_ri(_|$)", n))   # not j_ring_le
    fit_report("before", [gun_tree], [gun_tree, world_bvh([arms_src], keep_vert=lambda i: i in right_ids)])
if FIT >= 0.5:
    grip_c = (HOLD @ gun.pose.bones["Gun"].matrix).translation
    open_hand("ri", grip_c, FIT_OPEN)
    R0 = get_right()
    def knuckle_height():                              # index knuckle height on the gun (gun metres, up from the grip top)
        G = HOLD @ gun.pose.bones["Gun"].matrix
        return (G.inverted() @ LAST_W["j_index_ri_1"].translation).z
    def right_extra():
        return (WEB_PULL * (LAST_W["j_index_ri_1"].translation - gun_spot(KNUCKLE_SPOT_R)).length ** 2
                + WRIST_PULL * (LAST_W["j_wrist_ri"].translation - gun_spot(WRIST_SPOT_R)).length ** 2
                + SUP_KEEP * sum((a - b) ** 2 for a, b in zip(get_right()[3:], R0[3:])))
    rstarts = [None] + [R0[:3] + [a + b for a, b in zip(R0[3:], r)] for r in ((8, 0, 0), (-8, 0, 0), (0, 8, 0), (0, -8, 0), (0, 0, 8), (0, 0, -8))]
    e, g, pg, n = place_multi(get_right, put_right, [gun_tree], hand_verts("ri"), set(palm_verts("ri")), [0.3, 0.3, 0.3, 8, 8, 8], rstarts,
                              extra=right_extra)
    log(f"fit right wrist: {(LAST_W['j_wrist_ri'].translation - gun_spot(WRIST_SPOT_R)).length * 2.54:.1f} cm from its spot behind the grip")
    log(f"fit right index knuckle: {(LAST_W['j_index_ri_1'].translation - gun_spot(KNUCKLE_SPOT_R)).length * 2.54:.1f} cm from its spot")
    log(f"fit right hand: {n} tries, worst {g * 2.54:+.2f} cm, palm gap {pg * 2.54:.2f} cm; GRIP_OFFSET "
        f"{tuple(round(x, 3) for x in GRIP_OFFSET)}, GRIP_TURN {tuple(round(x, 1) for x in GRIP_TURN)}")
    for f in ("index", "mid", "ring", "pinky"):
        r = fit_finger(f, "ri", [gun_tree], FIT_OPEN)
        log(f"fit right {r[0]}: curl {r[1]:+.0f} deg, gap {r[2]:.3f} in")
    sp, g, k = aim_thumb("ri", [gun_tree], THUMB_SPOT_R)
    log(f"fit right thumb: aimed at {tuple(round(x * 100, 1) for x in sp)} cm, gap {g * 2.54:+.2f} cm after {k + 1} tries")
    apply_curls(); rebuild_grip(); pose_pack()
    hand_tree = world_bvh([arms_src], keep_vert=lambda i: i in right_ids)
    obst = [gun_tree, hand_tree]
    _p0 = arm_points(); DBG_R = {i: _p0[i].copy() for i in right_ids}
    W = pose_pack()
    rc = (W["j_mid_ri_1"].translation + W["j_ring_ri_1"].translation) / 2   # left fingers close round the right fingers
    open_hand("le", rc, FIT_OPEN)
    L0 = get_left()
    CUP = (HOLD @ gun.pose.bones["Gun"].matrix) @ gun_axes(SUP_CUP)              # the left hand's centre, cupping
    def left_extra():
        x = get_left()
        return (SUP_PULL * (LAST_W["j_index_le_1"].translation - gun_spot(KNUCKLE_SPOT_L)).length ** 2
                + SUP_KEEP * sum((a - b) ** 2 for a, b in zip(x[3:], L0[3:])))
    if LEFT_AIM:
        # placed outright: the angle is SUP_HAND_DIR / SUP_PALM; the index knuckle goes on KNUCKLE_SPOT_L, then the hand
        # slides out along the gun's left until nothing of it is inside the right hand or the gun
        for _ in range(4):
            pose_pack(); move_left(gun_spot(KNUCKLE_SPOT_L) - LAST_W["j_index_le_1"].translation)
        out = (HOLD @ gun.pose.bones["Gun"].matrix).to_3x3().normalized() @ gun_axes((-1.0, 0.0, 0.0))
        hv = palm_verts("le"); n = 0
        for n in range(60):
            pose_pack(); g = closest(obst, hv, arm_points())[0]
            if g >= FIT_GAP: break
            move_left(out.normalized() * 0.04)
        log(f"fit left hand: aimed, slid out {n * 0.04 * 2.54:.1f} cm, gap {g * 2.54:+.2f} cm; SUP_OFF {tuple(round(x, 4) for x in SUP_OFF)}")
    else:
        starts = [None] + [L0[:3] + [a + b for a, b in zip(L0[3:], r)] for r in ((15, 0, 0), (-15, 0, 0), (0, 15, 0), (0, -15, 0), (0, 0, 15), (0, 0, -15))]
        e, g, pg, n = place_multi(get_left, put_left, obst, hand_verts("le"), set(palm_verts("le")), [1.0, 1.0, 1.0, 12, 12, 12], starts,
                                  extra=left_extra)
        log(f"fit left hand: {n} tries, worst {g * 2.54:+.2f} cm, palm gap {pg * 2.54:.2f} cm; SUP_OFF "
            f"{tuple(round(x, 4) for x in SUP_OFF)}, SUP_ROT {tuple(round(x, 1) for x in SUP_ROT)}")
    log(f"fit left index knuckle: {(LAST_W['j_index_le_1'].translation - gun_spot(KNUCKLE_SPOT_L)).length * 2.54:.1f} cm from its spot")
    FINGER_AXIS[("thumb", "le")] = finger_axis("thumb", "le", (HOLD @ gun.pose.bones["Gun"].matrix) @ gun_axes(SUP_THUMB))
    for f in ("index", "mid", "ring", "pinky"):
        r = fit_finger(f, "le", obst, FIT_OPEN)
        log(f"fit left {r[0]}: curl {r[1]:+.0f} deg, gap {r[2]:.3f} in")
    sp, g, k = aim_thumb("le", obst, THUMB_SPOT_L)
    log(f"fit left thumb: aimed at {tuple(round(x * 100, 1) for x in sp)} cm, gap {g * 2.54:+.2f} cm after {k + 1} tries")
    apply_curls(); rebuild_grip(); pose_pack()
    if globals().get("FIT_DEBUG"):
        pv = palm_verts("le")
        log("dbg left palm vs obst:", min(scan(obst, pv, arm_points())[0]) * 2.54)
        t2 = world_bvh([arms_src], keep_vert=lambda i: i in right_ids)
        log("dbg left palm vs new right tree:", min(scan([gun_tree, t2], pv, arm_points())[0]) * 2.54)
        log("dbg left palm vs gun only:", min(scan([gun_tree], pv, arm_points())[0]) * 2.54, " vs old right only:", min(scan([hand_tree], pv, arm_points())[0]) * 2.54)
        _p1 = arm_points(); mv = sorted(((DBG_R[i] - _p1[i]).length, i) for i in DBG_R)[-5:]
        log("dbg right verts moved most (in):", [(round(d, 3), _OWN[i]) for d, i in mv])
        open_hand("le", rc, FIT_OPEN); pose_pack()
        log("dbg left palm, fingers open:", min(scan(obst, pv, arm_points())[0]) * 2.54)
    fit_report("after", [gun_tree], [gun_tree, world_bvh([arms_src], keep_vert=lambda i: i in right_ids)])
if FIT > 0:
    for pb in pk.pose.bones: pb.matrix_basis = Matrix()
    gun.matrix_world = Matrix()
    TWIST_LOG.clear()

# ------------------------------------------------------------------ 3. FP_Rig (metres, eye at origin) + FP_Arms
RZ = Matrix.Rotation(-math.pi / 2, 4, "Z")              # pack view (x fwd, y left, z up) -> eye (-y fwd, +x left, z up)
RIGHT, UP, FWD = Vector((-1, 0, 0)), Vector((0, 0, 1)), Vector((0, -1, 0))
K = RZ @ Matrix.Scale(INCH * ARM_SCALE, 4) @ V0.inverted()
def norm(M): return M.normalized()
rest = {b.name: norm(K @ pk.matrix_world @ b.matrix_local) for b in pk.data.bones}
lens = {b.name: b.length * INCH * ARM_SCALE for b in pk.data.bones}
parents = {b.name: (b.parent.name if b.parent else None) for b in pk.data.bones}
order = [b.name for b in pk.data.bones]
rig_data = bpy.data.armatures.new("FP_Rig"); rig = bpy.data.objects.new("FP_Rig", rig_data)
sc.collection.objects.link(rig); bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for n in order:
    eb = rig_data.edit_bones.new(n); eb.head = (0, 0, 0); eb.tail = (0, max(lens[n], 0.005), 0)
    eb.matrix = rest[n]; eb.length = max(lens[n], 0.005)
for n in order:
    if parents[n]: rig_data.edit_bones[n].parent = rig_data.edit_bones[parents[n]]
bpy.ops.object.mode_set(mode="OBJECT")
REST = {b.name: b.matrix_local.copy() for b in rig_data.bones}

arms = bpy.data.objects.new("FP_Arms", arms_src.data.copy()); sc.collection.objects.link(arms)
arms.data.transform(K @ arms_src.matrix_world)
for g in arms_src.vertex_groups:
    if g.name not in arms.vertex_groups: arms.vertex_groups.new(name=g.name)
def tex_mat(name, path, normal=None):
    """Preview material; with a normal map the colour's alpha is smoothness (as the game reads it)."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    for n in [n for n in nt.nodes if n.type in ("TEX_IMAGE", "NORMAL_MAP", "MATH")]: nt.nodes.remove(n)
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(path, check_existing=True)
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"]); bsdf.inputs["Roughness"].default_value = 0.8
    if normal and os.path.exists(normal):
        t.image.alpha_mode = "CHANNEL_PACKED"
        inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
        nt.links.new(t.outputs["Alpha"], inv.inputs[1]); nt.links.new(inv.outputs[0], bsdf.inputs["Roughness"])
        tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = bpy.data.images.load(normal, check_existing=True)
        tn.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m
slot_name = {i: s.material.name.split(".")[0] for i, s in enumerate(arms_src.material_slots) if s.material}
glove = [1 if "glove" in slot_name.get(p.material_index, "") else 0 for p in arms.data.polygons]
arms.data.materials.clear()
arms.data.materials.append(tex_mat("FP_PackSleeve", TEX_DIR + "/FP2_Sleeve_Albedo.png", TEX_DIR + "/FP2_Sleeve_Normal.png"))
arms.data.materials.append(tex_mat("FP_PackGlove", TEX_DIR + "/Pack_Glove_Black_Albedo.png", TEX_DIR + "/Pack_Glove_Black_Normal.png"))
arms.data.polygons.foreach_set("material_index", glove)
arms.parent = rig
mod = arms.modifiers.new("Armature", "ARMATURE"); mod.object = rig
bpy.data.objects.remove(arms_src, do_unlink=True)

# ------------------------------------------------------------------ 4. bake
rig.animation_data_create()
for pb in rig.pose.bones: pb.rotation_mode = "QUATERNION"
def write_frame(P, f, last_q):
    for n in order:
        pn = parents[n]
        local_rest = REST[n] if pn is None else REST[pn].inverted() @ REST[n]
        par = Matrix() if pn is None else P[pn]
        loc, q, _ = (local_rest.inverted() @ par.inverted() @ P[n]).decompose()
        if n in last_q and last_q[n].dot(q) < 0: q.negate()
        last_q[n] = q
        pb = rig.pose.bones[n]; pb.location = loc; pb.rotation_quaternion = q
        pb.keyframe_insert("location", frame=f, group=n); pb.keyframe_insert("rotation_quaternion", frame=f, group=n)

for clip, act_g in gun_clips.items():
    f0, f1 = int(act_g.frame_range[0]), int(act_g.frame_range[1])
    act = bpy.data.actions.new(f"FP{GUN}_{clip}"); act.use_fake_user = True
    rig.animation_data.action = act
    last_q = {}; worst = [0.0, 0.0]
    for i, f in enumerate(range(f0, f1 + 1)):
        W, mr, ml = frame_pose(clip, f)
        worst = [max(worst[0], mr), max(worst[1], ml)]
        write_frame({n: norm(K @ W[n]) for n in order}, i + 1, last_q)
    log(f"FP{GUN}_{clip}: {f1 - f0 + 1} frames, reach short: right {worst[0]:.2f} in, left {worst[1]:.2f} in; hand roll vs forearm"
        f" right {min(TWIST_LOG['ri']):.0f}..{max(TWIST_LOG['ri']):.0f} deg, left {min(TWIST_LOG['le']):.0f}..{max(TWIST_LOG['le']):.0f} deg")
    TWIST_LOG.clear()

# the gun's armature rides j_gun at rest, at the game's size
gun.animation_data.action = None
for pb in gun.pose.bones: pb.matrix_basis = Matrix()
rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
jg = rig.matrix_world @ rig.pose.bones["j_gun"].matrix
gun.parent = rig; gun.parent_type = "BONE"; gun.parent_bone = "j_gun"; upd()
gun.matrix_world = jg @ Matrix.Translation(Vector(GRIP_OFFSET) * INCH * ARM_SCALE) @ grip_turn() @ RZ90 @ Matrix.Scale(GUN_SCALE, 4)
upd()
gw = gun.matrix_world @ gun.pose.bones["Gun"].matrix
log(f"Gun bone at eye-space {tuple(round(x, 3) for x in gw.translation)} m, scale {gw.to_scale()[0]:.2f}")
bpy.data.objects.remove(pk, do_unlink=True)
for a in list(bpy.data.actions):
    if not a.name.startswith(f"FP{GUN}_") and a.name not in gun_clips: bpy.data.actions.remove(a)

# ------------------------------------------------------------------ previews from the eye
def eye_cam():
    c = bpy.data.objects.get("FP_Cam") or bpy.data.objects.new("FP_Cam", bpy.data.cameras.new("FP_Cam"))
    if c.name not in sc.collection.objects: sc.collection.objects.link(c)
    c.matrix_world = Matrix.Identity(4); c.rotation_euler = FWD.to_track_quat("-Z", "Y").to_euler()
    c.data.sensor_fit = "VERTICAL"; c.data.angle_y = math.radians(FOV); c.data.clip_start = 0.02; c.data.clip_end = 50
    return c
# preview gun: a copy that plays the gun clip for its parts (pump, shells) with the clip's own Gun motion undone, its
# Gun bone riding the arms' j_gun as the game does (the exported gun stays parented and at rest)
gun_pv = None
def preview_gun():
    global gun_pv
    if gun_pv is not None: return gun_pv
    gun_pv = gun.copy(); gun_pv.name = GUN + "_Preview"; sc.collection.objects.link(gun_pv)
    for ch in gun.children:
        c2 = ch.copy(); sc.collection.objects.link(c2); c2.parent = gun_pv
    gun_pv.animation_data_create()
    rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; gun.animation_data.action = None
    for pb in gun.pose.bones: pb.matrix_basis = Matrix()
    sc.frame_set(1); upd()
    off = (rig.matrix_world @ rig.pose.bones["j_gun"].matrix).inverted() @ (gun.matrix_world @ gun.pose.bones["Gun"].matrix)
    mw = gun_pv.matrix_world.copy(); gun_pv.parent = None; gun_pv.matrix_world = mw
    for c, act in gun_clips.items():
        pv = act.copy(); pv.name = "Preview_" + c; pv.use_fake_user = True
        rig.animation_data.action = bpy.data.actions[f"FP{GUN}_{c}"]; gun_pv.animation_data.action = pv
        for f in range(int(act.frame_range[0]), int(act.frame_range[1]) + 1):
            sc.frame_set(f); upd()
            gun_pv.matrix_world = rig.matrix_world @ rig.pose.bones["j_gun"].matrix @ off @ gun_pv.pose.bones["Gun"].matrix.inverted()
            gun_pv.keyframe_insert("location", frame=f); gun_pv.keyframe_insert("rotation_euler", frame=f)
    for o in [gun] + list(gun.children): o.hide_render = True
    return gun_pv
def set_clip(c, f):
    g = preview_gun()
    rig.animation_data.action = bpy.data.actions[f"FP{GUN}_{c}"]
    g.animation_data.action = bpy.data.actions["Preview_" + c]
    sc.frame_set(f); upd()
def save_px(a, path):
    h, w = a.shape[:2]
    im = bpy.data.images.new("fpp_tmp", w, h, alpha=True); im.pixels.foreach_set(a.ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)

if RENDER:
    os.makedirs(RENDER, exist_ok=True)
    try: sc.render.engine = "BLENDER_EEVEE"
    except TypeError: pass
    sc.world = sc.world or bpy.data.worlds.new("W")
    sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (0.35, 0.37, 0.36, 1); bg.inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("FP_Sun", bpy.data.lights.new("FP_Sun", "SUN")); sc.collection.objects.link(sun)
    sun.data.energy = 3.0; sun.rotation_euler = (math.radians(50), math.radians(-20), math.radians(30))
    sc.render.resolution_x, sc.render.resolution_y = 1920, 840   # the game window's shape
    sc.camera = eye_cam()
    set_clip("Idle", 1); sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_Idle.png"); bpy.ops.render.render(write_still=True)
    side = bpy.data.objects.new("FP_Side", bpy.data.cameras.new("FP_Side")); sc.collection.objects.link(side)
    side.location = RIGHT * 1.4 + FWD * 0.3; side.rotation_euler = (-RIGHT).to_track_quat("-Z", "Y").to_euler()
    side.data.type = "ORTHO"; side.data.ortho_scale = 1.0
    sc.camera = side; sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_Side.png"); bpy.ops.render.render(write_still=True)
    close = bpy.data.objects.new("FP_Close", bpy.data.cameras.new("FP_Close")); sc.collection.objects.link(close)
    close.location = Vector((0, 0, 0))                     # from the eye, zoomed onto the hands: what the player sees, bigger
    close.rotation_euler = (gw.translation + UP * -0.04).to_track_quat("-Z", "Y").to_euler()
    close.data.angle = math.radians(30)
    sc.camera = close; sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_Close.png"); bpy.ops.render.render(write_still=True)
    close.location = gw.translation + RIGHT * 0.30 + UP * 0.18 + FWD * 0.10   # above and right of the hands
    close.rotation_euler = (gw.translation - close.location).to_track_quat("-Z", "Y").to_euler()
    close.data.angle = math.radians(40)
    sc.camera = close; sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_Top.png"); bpy.ops.render.render(write_still=True)
    close.location = gw.translation - RIGHT * 0.30 + UP * 0.05 + FWD * 0.15   # the left side
    close.rotation_euler = (gw.translation - close.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = close; sc.render.filepath = os.path.join(RENDER, f"FPP_{GUN}_LeftSide.png"); bpy.ops.render.render(write_still=True)
    sc.camera = eye_cam()
    if "--sheets" in argv:
        sc.render.resolution_x, sc.render.resolution_y = 640, 360
        for c in gun_clips:
            n = int(bpy.data.actions[f"FP{GUN}_{c}"].frame_range[1])
            tiles = []
            for i in range(8):
                set_clip(c, 1 + round(i * (n - 1) / 7))
                sc.render.filepath = os.path.join(RENDER, "_t.png"); bpy.ops.render.render(write_still=True)
                im = bpy.data.images.load(sc.render.filepath)
                tiles.append(np.array(im.pixels[:], np.float32).reshape(360, 640, 4)); bpy.data.images.remove(im)
            sheet = np.concatenate([np.concatenate(tiles[4:], axis=1), np.concatenate(tiles[:4], axis=1)], axis=0)
            save_px(sheet, os.path.join(RENDER, f"FPP_{GUN}_Sheet_{c}.png"))
    log("renders in", RENDER)

# ------------------------------------------------------------------ export
if "--save" in argv:
    _bl = os.environ.get("ZR_FP_BLEND") or os.path.join(PROJECT, "Blender", f"FP_{GUN}_Pack.blend")
    bpy.ops.wm.save_as_mainfile(filepath=_bl, copy=True)
    log("saved", _bl)
if "--export" in argv:
    if gun_pv is not None:                             # the preview copy stays out of the game file
        for o in [gun_pv] + list(gun_pv.children): bpy.data.objects.remove(o, do_unlink=True)
        for a in [a for a in bpy.data.actions if a.name.startswith("Preview_")]: bpy.data.actions.remove(a)
        for o in [gun] + list(gun.children): o.hide_render = False
    gun.animation_data.action = None
    for pb in gun.pose.bones: pb.matrix_basis = Matrix()
    for a in list(bpy.data.actions):
        if not a.name.startswith(f"FP{GUN}_"): bpy.data.actions.remove(a)
    rig.animation_data.action = bpy.data.actions[f"FP{GUN}_Idle"]; sc.frame_set(1); upd()
    outf = os.path.join(OUT_DIR, f"FP_{GUN}.fbx")
    for o in bpy.context.view_layer.objects: o.select_set(False)
    for o in (rig, arms, gun): o.hide_viewport = False; o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(filepath=outf, use_selection=True, object_types={"ARMATURE", "MESH"}, add_leaf_bones=False,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    log("exported", outf)
