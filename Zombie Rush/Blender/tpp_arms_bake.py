"""Third-person gun-holding arms baked into keyframes (no runtime arm code).

For a body clip on HavenSurvivor_Rig (legs, hips, torso, head: 100STYLE motion capture or a hand-keyed clip), every
frame: the gun is placed against the upper chest exactly as in the approved grip (Grip_<Gun>.blend, <Gun>_Idle frame 1),
both arms are solved onto the gun's grip points (two-bone, elbows toward where the grip has them), the hands take the
grip's turn on the gun, the fingers the grip's curl; a share of each wrist's twist goes into the forearm. The result is
keyed into a new action <Gun>_<Clip> with the body's own keys for every other bone.

exec() in the Blender session that holds HavenSurvivor_Rig and the grip (bpy.app.driver_namespace['grip_<gun>'] made by
load_grip()), then bake(body_action, out_name, gun).
"""
import bpy, math
from mathutils import Matrix, Vector, Quaternion

RIG = "HavenSurvivor_Rig"
GRIP_FILE = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Blender/Grip_{gun}.blend"
TWIST_SHARE = 0.5          # of the wrist's twist (against the grip's) moved into the forearm
# long guns, shouldered: the stock's end in the right shoulder pocket (from the shoulder joint: inward, forward, up, metres),
# the gun pointing straight ahead with the muzzle READY_PITCH degrees down; the body faces -Y, its right side is -X
POCKET = (0.045, 0.075, -0.025)
READY_PITCH = {"Rifle": 8.0, "Shotgun": 8.0}
SPRINT_PITCH = 35.0         # sprinting: the rifle carried low across the body
BUTT = {"Rifle": (0.007, 0.282, 0.067)}       # the stock's end in the Gun bone's frame (-Y muzzle, +Z top), measured
ELBOW_POLE = {"R": (-0.30, 0.10, -0.35), "L": (0.10, 0.15, -0.45)}   # elbows bend toward these offsets from the hand
REACH_MAX = 0.86           # a support hand further than this share of its arm's length slides back along the gun (no locked arm)
FOOT_MIN_HALF = 0.06       # each ankle stays at least this far out from the hips' centre line (no crossing, catwalk steps)
GUN_FOLLOW = 0.55         # share of the upper chest's turn and roll (against its clip average) the shouldered gun takes
FINGER_KEYS = ("Thumb", "Index", "Middle", "Ring", "Pinky")
# pistol low ready (idle): the gun held low in front, both hands on it, elbows down. Armature space: the body faces -Y,
# its right side is -X. grip = the right hand's spot from the hips joint (m); pitch = muzzle down, yaw = muzzle turned
# out to the right, roll = cant (deg); follow = share of the chest's sway the gun takes; poles = where each elbow bends
# toward, as an offset from its hand
# index_along = the right index finger's direction in gun axes (straight along the frame, off the trigger)
LOW_READY = dict(grip=(-0.03, -0.30, 0.26), pitch=38.0, yaw=15.0, roll=0.0, follow=0.3,
                 pole_R=(-0.15, 0.2, -0.2), pole_L=(0.15, 0.2, -0.2),
                 index_along=(0.15, -1.0, 0.0))
# high grip: both hands moved up the gun's grip from the grip file (the gun's own local units: -Y muzzle, +Z top), so the
# web of the hand sits under the slide instead of the fist under the frame. The game's third-person gun-in-hand offset
# must use the same shifted relation.
HIGH_GRIP = {"Pistol": (0.0, -0.005, 0.03)}
# standing stance for the idles (see _adjust_body): bake("M100_Neutral_Idle", "Pistol_Idle", "Pistol", None, IDLE_STANCE, LOW_READY)
IDLE_STANCE = dict(half_width=0.14, right_back=0.14, hip_drop=0.03, lean=4.0, toe_out=10.0, blade=12.0, blade_chest=0.5,
                   shoulder_drop=6.0)


def log(*a): print("[tpparms]", *a, flush=True)


def load_grip(gun="Rifle"):
    """Reads the approved grip: gun, hands and elbows against the upper chest, hands against the gun, finger curls."""
    sc = bpy.context.scene
    p = GRIP_FILE.format(gun=gun)
    with bpy.data.libraries.load(p, link=False) as (src, dst):
        dst.objects = ["Player_Rig", f"{gun}_Rig"]
        dst.actions = [f"{gun}_Idle", "Idle"]
    pr, gr = dst.objects
    for o in (pr, gr): sc.collection.objects.link(o)
    for o, a in ((pr, dst.actions[0]), (gr, dst.actions[1])):
        o.animation_data_create(); o.animation_data.action = a
        if a.slots: o.animation_data.action_slot = a.slots[0]
    sc.frame_set(1)
    def W(o, b): return o.matrix_world @ o.pose.bones[b].matrix
    UC = W(pr, "UpperChest"); G = W(gr, "Gun")
    g = {"gun": UC.inverted() @ G,
         "hR_gun": G.inverted() @ W(pr, "RightHand"), "hL_gun": G.inverted() @ W(pr, "LeftHand"),
         "eR": UC.inverted() @ W(pr, "RightLowerArm").translation, "eL": UC.inverted() @ W(pr, "LeftLowerArm").translation,
         "lowR": pr.pose.bones["RightLowerArm"].matrix.inverted() @ pr.pose.bones["RightHand"].matrix,
         "lowL": pr.pose.bones["LeftLowerArm"].matrix.inverted() @ pr.pose.bones["LeftHand"].matrix,
         "fingers": {pb.name: pb.matrix_basis.copy() for pb in pr.pose.bones if any(k in pb.name for k in FINGER_KEYS)}}
    for o in (pr, gr): bpy.data.objects.remove(o, do_unlink=True)
    if gun in HIGH_GRIP:
        T = Matrix.Translation(HIGH_GRIP[gun])
        g["hR_gun"] = T @ g["hR_gun"]; g["hL_gun"] = T @ g["hL_gun"]
    bpy.app.driver_namespace["grip_" + gun.lower()] = g
    log(f"grip {gun}: gun {tuple(round(x, 3) for x in g['gun'].translation)} from the upper chest, {len(g['fingers'])} finger bones")
    return g


def _reach(rig, up, lo, hand, target, pole):
    """Two-bone solve in armature space: the wrist to `target`, the elbow bending toward `pole`."""
    U, L, H = rig.pose.bones[up], rig.pose.bones[lo], rig.pose.bones[hand]
    a, b, c = U.head.copy(), L.head.copy(), H.head.copy()
    l1, l2 = (b - a).length, (c - b).length
    to = target - a
    d = max(abs(l1 - l2) + 1e-4, min(to.length, l1 + l2 - 1e-4))
    dirn = to.normalized()
    pv = (pole - a); pv = (pv - dirn * pv.dot(dirn))
    if pv.length < 1e-6: pv = Vector((0, 0, -1)) - dirn * dirn.z
    pv.normalize()
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d); h = math.sqrt(max(0.0, l1 * l1 - x * x))
    elbow = a + dirn * x + pv * h
    def turn(pb, frm, to_, pivot):
        q = frm.rotation_difference(to_)
        M = Matrix.Translation(pivot) @ q.to_matrix().to_4x4() @ Matrix.Translation(-pivot)
        pb.matrix = M @ pb.matrix
        bpy.context.view_layer.update()
    turn(U, b - a, elbow - a, a)
    turn(L, H.head - L.head, (a + dirn * d) - L.head, L.head)


def _straight_wrist_pole(rig, up, lo, hand, target, hand_y, lim=0.0, low=0.5, steps=72):
    """The elbow spot (on the circle the arm allows for a wrist at `target`) whose forearm lines up best with the hand's
    own axis `hand_y` (a bend up to `lim` radians is free), the elbow kept below the shoulder and, by `low` per metre,
    as low as it can go: used as the pole so the wrist stays near straight."""
    U, L, H = rig.pose.bones[up], rig.pose.bones[lo], rig.pose.bones[hand]
    S = U.head.copy(); l1, l2 = (L.head - U.head).length, (H.head - L.head).length
    to = target - S; d = max(abs(l1 - l2) + 1e-4, min(to.length, l1 + l2 - 1e-4)); n = to.normalized()
    x = (l1 * l1 - l2 * l2 + d * d) / (2 * d); r = math.sqrt(max(0.0, l1 * l1 - x * x))
    a = n.orthogonal().normalized(); b = n.cross(a)
    best, best_s = None, 1e9
    for i in range(steps):
        t = 2 * math.pi * i / steps
        e = S + n * x + (a * math.cos(t) + b * math.sin(t)) * r
        f = (S + n * d - e).normalized()
        s = max(0.0, f.angle(hand_y) - lim) + low * e.z + (10.0 if e.z > S.z - 0.08 else 0.0)
        if s < best_s: best, best_s = e, s
    return best


def _spread_twist(rig, lo, hand, grip_low, share):
    """Moves `share` of the hand's twist (against the grip's forearm-to-hand turn) into the forearm."""
    L, H = rig.pose.bones[lo], rig.pose.bones[hand]
    keep = H.matrix.copy()
    now = (L.matrix.inverted() @ H.matrix).to_quaternion()
    diff = now @ grip_low.to_quaternion().inverted()
    axis = (L.matrix.to_3x3().inverted() @ (H.head - L.head)).normalized()
    v = Vector((diff.x, diff.y, diff.z)); p = axis * v.dot(axis)
    tw = Quaternion((diff.w, p.x, p.y, p.z))
    if tw.magnitude < 1e-6: return
    tw.normalize()
    ang = tw.angle if Vector((tw.x, tw.y, tw.z)).dot(axis) >= 0 else -tw.angle
    if ang > math.pi: ang -= 2 * math.pi
    piv = L.head.copy(); ax_w = (H.head - L.head).normalized()
    L.matrix = Matrix.Translation(piv) @ Matrix.Rotation(ang * share, 4, ax_w) @ Matrix.Translation(-piv) @ L.matrix
    bpy.context.view_layer.update()
    H.matrix = keep                                   # the hand stays where and how the grip has it
    bpy.context.view_layer.update()


def _widen_stance(rig):
    """Feet that swing in past FOOT_MIN_HALF from the hips' centre line are put back out there (legs re-solved, the
    knee keeping its direction, the foot its turn)."""
    centre = 0.5 * (rig.pose.bones["LeftUpperLeg"].head + rig.pose.bones["RightUpperLeg"].head)
    for side, sign in (("Left", 1.0), ("Right", -1.0)):          # the body's left side is +X
        foot = rig.pose.bones[side + "Foot"]
        out_ = (foot.head.x - centre.x) * sign
        if out_ >= FOOT_MIN_HALF: continue
        keep = foot.matrix.copy()
        target = foot.head + Vector((sign * (FOOT_MIN_HALF - out_), 0, 0))
        knee = rig.pose.bones[side + "LowerLeg"].head
        _reach(rig, side + "UpperLeg", side + "LowerLeg", side + "Foot", target, knee + Vector((0, -0.3, 0)) + Vector((sign * 0.05, 0, 0)))
        foot.matrix = Matrix.Translation(foot.head) @ keep.to_3x3().to_4x4()
        bpy.context.view_layer.update()


def _adjust_body(rig, adj):
    """Per-clip stance on top of the motion capture: hips lowered and the chest leaned forward, feet set wider and the
    right foot back (legs re-solved, knees bending forward), so a standing clip reads as a ready shooter's stance."""
    if not adj: return
    H = rig.pose.bones["Hips"]
    feet = {s: rig.pose.bones[s + "Foot"].matrix.copy() for s in ("Left", "Right")}
    drop = adj.get("hip_drop", 0.0)
    if drop: H.matrix = Matrix.Translation((0, 0, -drop)) @ H.matrix; bpy.context.view_layer.update()
    blade = adj.get("blade", 0.0)                   # body turned toward its right (left side forward), feet stay
    if blade:
        piv = H.head.copy()
        H.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(-blade), 4, "Z") @ Matrix.Translation(-piv) @ H.matrix
        bpy.context.view_layer.update()
        back_turn = blade * (1.0 - adj.get("blade_chest", 0.5))     # the chest keeps blade_chest of it
        for b, share in (("Spine", 0.3), ("Chest", 0.35), ("UpperChest", 0.35)):
            pb = rig.pose.bones[b]; piv = pb.head.copy()
            pb.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(back_turn * share), 4, "Z") @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
        rest = blade - back_turn                     # the head faces straight ahead again
        for b, share in (("Neck", 0.5), ("Head", 0.5)):
            pb = rig.pose.bones[b]; piv = pb.head.copy()
            pb.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(rest * share), 4, "Z") @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
    sdrop = adj.get("shoulder_drop", 0.0)           # shoulders let down (relaxed)
    if sdrop:
        for b, sign in (("LeftShoulder", 1.0), ("RightShoulder", -1.0)):
            pb = rig.pose.bones.get(b)
            if not pb: continue
            piv = pb.head.copy()
            pb.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(sign * sdrop), 4, "Y") @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
    lean = adj.get("lean", 0.0)
    if lean:
        for b, share in (("Spine", 0.35), ("Chest", 0.35), ("UpperChest", 0.3)):
            pb = rig.pose.bones[b]; piv = pb.head.copy()
            pb.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(-lean * share), 4, "X") @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
        for b in ("Neck", "Head"):                     # the eyes stay level
            pb = rig.pose.bones[b]; piv = pb.head.copy()
            pb.matrix = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(lean * 0.5), 4, "X") @ Matrix.Translation(-piv) @ pb.matrix
            bpy.context.view_layer.update()
    width, back = adj.get("half_width"), adj.get("right_back", 0.0)
    centre = 0.5 * (rig.pose.bones["LeftUpperLeg"].head + rig.pose.bones["RightUpperLeg"].head)
    for side, sign in (("Left", 1.0), ("Right", -1.0)):
        M = feet[side]; t = M.translation.copy()
        if width is not None: t.x = centre.x + sign * max(abs(t.x - centre.x), width)
        if side == "Right": t.y += back                # +Y is back (the body faces -Y)
        if side == "Left": t.y -= adj.get("left_fwd", 0.0)
        knee = rig.pose.bones[side + "LowerLeg"].head
        _reach(rig, side + "UpperLeg", side + "LowerLeg", side + "Foot", t, knee + Vector((sign * 0.05, -0.4, 0)))
        foot = rig.pose.bones[side + "Foot"]
        turn = Matrix.Rotation(math.radians(sign * adj.get("toe_out", 0.0)), 3, "Z")
        foot.matrix = Matrix.Translation(foot.head) @ (turn @ M.to_3x3()).to_4x4()
        bpy.context.view_layer.update()


def bake(body_action, out_name, gun="Rifle", pitch=None, adj=None, hold=None):
    """pitch: muzzle-down angle for this clip (degrees); None = READY_PITCH. hold: a handgun placement such as LOW_READY
    (the gun set from the hips instead of the grip file's chest spot)."""
    rig = bpy.data.objects[RIG]; sc = bpy.context.scene
    g = bpy.app.driver_namespace.get("grip_" + gun.lower()) or load_grip(gun)
    src = bpy.data.actions[body_action]
    f0, f1 = int(src.frame_range[0]), int(src.frame_range[1])
    rig.animation_data_create()
    # a clean skeleton first: the body clips key rotations (and the hips' position) only, so anything else left on a
    # bone from earlier work would leak into every frame
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"; pb.location = (0, 0, 0); pb.scale = (1, 1, 1); pb.rotation_quaternion = (1, 0, 0, 0)
    bpy.context.view_layer.update()
    # the upper chest's average turn over the clip: the gun follows the chest's movement around it (GUN_FOLLOW)
    rig.animation_data.action = src
    if src.slots: rig.animation_data.action_slot = src.slots[0]
    qs = []
    for f in range(f0, f1 + 1, max(1, (f1 - f0) // 24)):
        sc.frame_set(f); qs.append(rig.pose.bones["UpperChest"].matrix.to_quaternion())
    qmean = qs[0].copy()
    for i, q in enumerate(qs[1:], 2): qmean = qmean.slerp(q if q.dot(qmean) >= 0 else -q, 1.0 / i)
    poses = []
    for f in range(f0, f1 + 1):
        rig.animation_data.action = src
        if src.slots: rig.animation_data.action_slot = src.slots[0]
        sc.frame_set(f)
        basis = {pb.name: pb.matrix_basis.copy() for pb in rig.pose.bones}
        rig.animation_data.action = None
        for pb in rig.pose.bones: pb.matrix_basis = basis[pb.name]
        bpy.context.view_layer.update()
        _widen_stance(rig)
        _adjust_body(rig, adj)
        UC = rig.pose.bones["UpperChest"].matrix
        if gun in BUTT:
            # shouldered: the stock's end in the shoulder pocket, the gun straight ahead, muzzle READY_PITCH down
            p = math.radians(READY_PITCH.get(gun, 0.0) if pitch is None else pitch)
            fwd = Vector((0.0, -math.cos(p), -math.sin(p))); upv = Vector((0.0, -math.sin(p), math.cos(p)))
            R = Matrix((Vector((1, 0, 0)), -fwd, upv)).transposed()        # columns: +X left, +Y toward the butt, +Z top
            pocket = rig.pose.bones["RightUpperArm"].head + Vector((POCKET[0], -POCKET[1], POCKET[2]))
            # the gun sways with the upper body (its turn and roll against the clip's average), pivoting on the shoulder
            dq = UC.to_quaternion() @ qmean.inverted()
            R = Quaternion().slerp(dq, GUN_FOLLOW).to_matrix() @ R
            G = Matrix.Translation(pocket - R @ Vector(BUTT[gun])) @ R.to_4x4()
        elif hold:
            # held low in front: the right hand's spot set from the hips, the muzzle `pitch` down and `yaw` out
            p, y = math.radians(hold["pitch"]), math.radians(hold["yaw"])
            fwd = Vector((-math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), -math.sin(p)))
            upv = (Vector((0, 0, 1)) - fwd * fwd.z).normalized()
            upv = Matrix.Rotation(math.radians(hold.get("roll", 0.0)), 3, fwd) @ upv
            Y = -fwd; X = Y.cross(upv)
            R = Matrix((X, Y, upv)).transposed()
            dq = UC.to_quaternion() @ qmean.inverted()
            R = Quaternion().slerp(dq, hold.get("follow", 0.0)).to_matrix() @ R
            S = g["gun"].to_scale()
            RS = R @ Matrix.Diagonal(S)
            if hold.get("upper_arm") or hold.get("wrist_xy") or hold.get("arm_drop") is not None:
                # arm first, wrist straight: the right upper arm hangs along `upper_arm` from the shoulder, the forearm
                # lines up with the hand (at most `wrist_bend` degrees off), and the gun sits in that hand
                Ub, Lb, Hb = (rig.pose.bones[n] for n in ("RightUpperArm", "RightLowerArm", "RightHand"))
                l1, l2 = (Lb.head - Ub.head).length, (Hb.head - Lb.head).length
                Hq = (R @ g["hR_gun"].to_3x3().normalized()).to_quaternion()
                hand_y = Hq @ Vector((0, 1, 0))
                fa = (Hq @ g["lowR"].to_quaternion().inverted()) @ Vector((0, 1, 0))
                bend = hand_y.angle(fa)
                keep = min(bend, math.radians(hold.get("wrist_bend", 15.0)))
                ax = hand_y.cross(fa)
                f = (Matrix.Rotation(keep, 3, ax.normalized()) @ hand_y) if ax.length > 1e-6 else hand_y
                f = f.normalized()
                if hold.get("forearm_mix") is not None:
                    # forearm between the hand's axis (0) and the barrel's line (1): the wrist stays near straight
                    bore = (R @ Vector((0, -1, 0))).normalized()
                    f = hand_y.lerp(bore, hold["forearm_mix"]).normalized()
                if hold.get("arm_drop") is not None:
                    # upper arm: the forearm's line pitched `arm_drop` deg further down (the elbow sags a little below the
                    # shoulder-to-wrist line) and turned `arm_in` deg in toward the body's middle
                    side_ax = f.cross(Vector((0, 0, 1))).normalized()
                    u = Matrix.Rotation(math.radians(-hold["arm_drop"]), 3, side_ax) @ f
                    u = Matrix.Rotation(math.radians(hold.get("arm_in", 0.0)), 3, "Z") @ u   # +Z turn = toward +X, the body's left
                    hold["upper_arm"] = tuple(u.normalized())
                if hold.get("wrist_xy"):
                    # the wrist set over a floor spot (from the hips joint); its height is where the arm reaches it
                    C = Ub.head + f * l2
                    hx, hy_ = rig.pose.bones["Hips"].head.x + hold["wrist_xy"][0], rig.pose.bones["Hips"].head.y + hold["wrist_xy"][1]
                    r2 = (hx - C.x) ** 2 + (hy_ - C.y) ** 2
                    if r2 > l1 * l1 * 0.999:              # out of reach: pulled toward the shoulder's line
                        k = l1 * 0.999 / math.sqrt(r2); hx = C.x + (hx - C.x) * k; hy_ = C.y + (hy_ - C.y) * k; r2 = (l1 * 0.999) ** 2
                    wrist = Vector((hx, hy_, C.z - math.sqrt(l1 * l1 - r2)))
                    elbow = wrist - f * l2
                else:
                    elbow = Ub.head + Vector(hold["upper_arm"]).normalized() * l1
                    wrist = elbow + f * l2
                G = (Matrix.Translation(wrist) @ Hq.to_matrix().to_4x4()) @ g["hR_gun"].inverted()
                hold["_elbow_R"] = elbow
            else:
                target = rig.pose.bones["Hips"].head + Vector(hold["grip"])
                G = Matrix.Translation(target - RS @ g["hR_gun"].translation) @ RS.to_4x4()
        else:
            G = UC @ g["gun"]
            if pitch:
                # held in front (pistol): tipped muzzle-down by `pitch` about the grip (the right hand's spot)
                grip = (G @ g["hR_gun"]).translation
                G = Matrix.Translation(grip) @ Matrix.Rotation(math.radians(pitch), 4, "X") @ Matrix.Translation(-grip) @ G
        for side, up, lo, hand, hkey, ekey, lkey in (("R", "RightUpperArm", "RightLowerArm", "RightHand", "hR_gun", "eR", "lowR"),
                                                     ("L", "LeftUpperArm", "LeftLowerArm", "LeftHand", "hL_gun", "eL", "lowL")):
            Ht = G @ g[hkey]
            if side == "L" and hold and hold.get("support_turn"):
                # the support hand turned around the pistol's grip (the gun's up axis through the right hand's spot) so its
                # forearm comes in from the left side instead of from straight behind the gun
                piv = g["hR_gun"].translation
                turn = Matrix.Translation(piv) @ Matrix.Rotation(math.radians(-hold["support_turn"]), 4, "Z") @ Matrix.Translation(-piv)
                Ht = G @ turn @ g[hkey]
            if hold and hold.get("hand_off"):
                # both hands moved together on the gun (metres along the gun's axes: +X its left, -Y muzzle, +Z top)
                Ht = Matrix.Translation(G.to_3x3().normalized() @ Vector(hold["hand_off"])) @ Ht
            if side == "L":
                # the support hand slides back along the gun (toward the stock: the gun's +Y) until the arm keeps a bend
                Ub, Lb, Hb = rig.pose.bones[up], rig.pose.bones[lo], rig.pose.bones[hand]
                arm_len = (Lb.head - Ub.head).length + (Hb.head - Lb.head).length
                back = (G.to_3x3() @ Vector((0, 1, 0))).normalized()
                for _ in range(40):
                    if (Ht.translation - Ub.head).length <= REACH_MAX * arm_len: break
                    Ht = Matrix.Translation(back * 0.005) @ Ht
            if gun in BUTT: pole = Ht.translation + Vector(ELBOW_POLE[side])
            elif hold and side == "R" and "_elbow_R" in hold: pole = hold["_elbow_R"]
            elif hold and hold.get("wrist_bend") is not None:
                pole = _straight_wrist_pole(rig, up, lo, hand, Ht.translation, Ht.to_quaternion() @ Vector((0, 1, 0)),
                                            math.radians(hold["wrist_bend"]), hold.get("elbow_low", 0.5))
            elif hold: pole = Ht.translation + Vector(hold["pole_" + side])
            else: pole = UC @ g[ekey]
            _reach(rig, up, lo, hand, Ht.translation, pole)
            H = rig.pose.bones[hand]
            hq = Ht.to_quaternion()
            if hold and hold.get("wrist_bend") is not None:
                # wrist kept near straight: the hand swung toward the forearm's line until at most wrist_bend degrees off
                fy = (rig.pose.bones[lo].matrix.to_3x3() @ Vector((0, 1, 0))).normalized()
                hy = hq @ Vector((0, 1, 0))
                ang, lim = hy.angle(fy), math.radians(hold["wrist_bend"])
                if ang > lim:
                    hq = Quaternion().slerp(hy.rotation_difference(fy), (ang - lim) / ang) @ hq
            H.matrix = Matrix.Translation(H.head) @ hq.to_matrix().to_4x4()   # pure turn (a scaled gun's grip must not stretch the hand)
            bpy.context.view_layer.update()
            _spread_twist(rig, lo, hand, g[lkey], TWIST_SHARE)
        for n, m in g["fingers"].items():
            if n in rig.pose.bones: rig.pose.bones[n].matrix_basis = m
        bpy.context.view_layer.update()
        if hold and hold.get("index_along"):
            # trigger discipline: the right index finger straight along the frame, outside the trigger guard
            Gn = G.to_3x3().normalized()
            want = (Gn @ Vector(hold["index_along"])).normalized()
            for i, n in enumerate(("RightHandIndex1", "RightHandIndex2", "RightHandIndex3")):
                pb = rig.pose.bones.get(n)
                if not pb: continue
                if i: pb.matrix_basis = Matrix.Identity(4); bpy.context.view_layer.update(); continue
                q = (pb.tail - pb.head).rotation_difference(want)
                piv = pb.head.copy()
                pb.matrix = Matrix.Translation(piv) @ q.to_matrix().to_4x4() @ Matrix.Translation(-piv) @ pb.matrix
                bpy.context.view_layer.update()
        # clean: only the hips move; no bone keeps any scale (it would stretch the mesh and go out with the export)
        for pb in rig.pose.bones:
            q = pb.matrix_basis.to_quaternion()
            loc = pb.matrix_basis.translation.copy() if pb.name == "Hips" else Vector()
            pb.matrix_basis = Matrix.Translation(loc) @ q.to_matrix().to_4x4()
        bpy.context.view_layer.update()
        poses.append({pb.name: pb.matrix_basis.copy() for pb in rig.pose.bones})
    old = bpy.data.actions.get(out_name)
    if old: bpy.data.actions.remove(old)
    out = bpy.data.actions.new(out_name); out.use_fake_user = True
    rig.animation_data.action = out
    for i, basis in enumerate(poses):
        for pb in rig.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.matrix_basis = basis[pb.name]
            pb.keyframe_insert("rotation_quaternion", frame=f0 + i, group=pb.name)
            pb.keyframe_insert("location", frame=f0 + i, group=pb.name)
            pb.keyframe_insert("scale", frame=f0 + i, group=pb.name)
    out.use_frame_range = True; out.frame_start = f0; out.frame_end = f1; out.use_cyclic = src.use_cyclic
    log(f"{out_name}: {len(poses)} frames from {body_action}, arms on the {gun.lower()}")
    return out
