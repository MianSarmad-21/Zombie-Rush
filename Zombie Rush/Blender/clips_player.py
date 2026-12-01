"""Player (HavenSurvivor) animations, made from scratch on 2026-11-25 with the zombies' pose library.
exec()'d after zr_anim_lib.py (ARM_NAME "HavenSurvivor_Rig", MESH_NAME "HavenSurvivor_Mesh", PFX_OVERRIDE "",
AL_OVERRIDE = the game's bone names, identity), in the live Blender session on Blender/HavenSurvivor_Rig.blend's
body. Rig faces -Y (left = +X), metres, t runs 0..1.

Character: a trained survivor. Athletic and controlled, never wasteful. Weight low and centred over the feet,
knees always soft. The hips do the work and the chest stays quiet so the gun stays on target; the eyes stay
level. Breathes, shifts weight, checks the corners; runs leaning in with a clear flight phase, the heel coming
up behind and the knee driving through; sprints harder and longer in the stride.

Game rules the clips follow:
  - In place: the game moves the body. A planted foot slides back at exactly the clip's ground speed (game
    speed / 1.052, the prefab's scale), so it never skates.
  - The game holds UpperChest square to the aim for the gun: all twist and roll live in Chest, the head is set
    against the world (steady, level), so the game's own aim on top never turns into a wobble.
  - The arms sit at a low ready (both hands in front of the belly); the game puts the hands on the gun.
"""
import math
import os

BLENDER_DIR = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Blender"
GAME_HEIGHT = 1.9                   # MeshyBodyTools.TargetHeight: the body is scaled to this in the game
GAME_SCALE = GAME_HEIGHT / max(v.co.z for v in LOD.data.vertices)   # 1.66 m as exported -> x1.145
FPS = 30

# ------------------------------------------------------------------ the rig
ANKLE = {s: REST_HAND_POS[s + "Foot"].copy() for s in ("Left", "Right")}
ANKLE_H = ANKLE["Left"].z
HIPJ_Z = HEAD[N("LeftUpperLeg")].z          # the hip joints' height at rest (gait "hip" heights are these)
# foot landmarks from the ankle (rest): the ball under the toe joint, the heel behind and below
BALL = Vector((0.0, HEAD[N("LeftToes")].y - ANKLE["Left"].y, -ANKLE_H))
HEEL = Vector((0.0, 0.07, -ANKLE_H))
LEG = LEN["L_leg"][0] + LEN["L_leg"][1]


def world_rot(P, name, R):
    """Give bone `name` the world rotation R (a 3x3 turn away from its rest orientation in armature space)."""
    name = N(name)
    M = P.fk(); p = PAR[name]
    base = (M[p] @ (ML[p].inverted() @ ML[name])).to_3x3() if p else ML[name].to_3x3()
    P.q[name] = (base.inverted() @ R @ ML[name].to_3x3()).to_quaternion()


def E(pitch=0.0, roll=0.0, yaw=0.0):
    """A turn in armature axes, degrees: pitch + = tips forward (the top toward -Y; a head looks down), roll + = tips
    to the body's right (the right side drops), yaw + = turns to the left."""
    return (Matrix.Rotation(rad(yaw), 3, "Z") @ Matrix.Rotation(rad(-roll), 3, "Y") @ Matrix.Rotation(rad(pitch), 3, "X"))


def torso(P, lean, twist, roll, breathe=0.0, upper_lean=None, hips_yaw=0.0):
    """The spine: Spine and Chest carry the twist and roll (against the hips' turn), UpperChest only leans, so
    the shoulders stay square to the aim where the game holds them."""
    if N("Spine") in P.q:
        world_rot(P, "Spine", E(lean * 0.3, roll * 0.5, 0.5 * (hips_yaw + twist)))
    world_rot(P, "Chest", E(lean * 0.6 + breathe * 0.4, roll, twist))
    world_rot(P, "UpperChest", E(lean if upper_lean is None else upper_lean, 0.0, 0.0) @ E(breathe, 0, 0))


def head(P, pitch=0.0, yaw=0.0, roll=0.0):
    """Neck and head set against the world: the head looks where told whatever the body does."""
    world_rot(P, "Neck", E(pitch * 0.4, roll * 0.4, yaw * 0.4))
    world_rot(P, "Head", E(pitch, roll, yaw))


def grip(P, side, k):
    """Fingers curled toward the palm, 0 open .. 1 a fist (this rig curls about each finger bone's X)."""
    for i, f in enumerate(("Index", "Middle", "Ring", "Pinky")):
        base = 18 + 5 * i + 55 * k
        for j, a in enumerate((base, base * 1.15, base * 0.8)):
            b = N(f"{side}Hand{f}{j + 1}")
            if b in P.q: P.q[b] = Quaternion((1, 0, 0), rad(a))
    for j, a in enumerate((10 + 20 * k, 8 + 25 * k, 6 + 20 * k)):
        b = N(f"{side}HandThumb{j + 1}")
        if b in P.q: P.q[b] = Quaternion((1, 0, 0), rad(a))


def chest_pt(P, pt):
    """A point given at rest that rides with the upper chest (the hands follow the torso)."""
    M = P.fk(); uc = N("UpperChest")
    return M[uc] @ (ML[uc].inverted() @ Vector(pt))


def low_ready(P, bob=0.0, sway=0.0):
    """Both hands in front of the belly as if on a gun held low; the game moves them onto the real gun."""
    P.arm_ik("Right", chest_pt(P, (-0.10 + sway, -0.20, 0.99 + bob)), pole=(-0.6, 0.8, -0.8), roll=0)
    P.arm_ik("Left", chest_pt(P, (0.06 + sway, -0.23, 1.03 + bob)), pole=(0.6, 0.8, -0.8), roll=0)
    grip(P, "Right", 0.75); grip(P, "Left", 0.6)


def plant(side, ground, pitch, pivot):
    """The ankle for a foot whose ground point under the ankle is `ground`, pitched `pitch` deg (+ = toe down)
    about the ball, the heel, or the ankle itself (in the air)."""
    R = Matrix.Rotation(rad(pitch), 3, "X")            # + pitch: the toe goes down
    ankle = Vector(ground) + Vector((0, 0, ANKLE_H))
    if pivot == "ball":
        pv = ankle + BALL
    elif pivot == "heel":
        pv = ankle + HEEL
    else:
        return ankle
    return pv + R @ (ankle - pv)


def place_leg(P, side, ankle, pitch, knee_out=0.0):
    sg = 1 if side == "Left" else -1
    P.leg_ik(side, ankle, pitch=pitch, pole=(sg * knee_out, -1.0, 0.15))
    return (P.pos(side + "Foot") - ankle).length


# ------------------------------------------------------------------ the gait engine
def smooth(x):
    x = max(0.0, min(1.0, x)); return x * x * (3 - 2 * x)


def feet(t, g):
    """Where each foot is at t: side -> (ankle, pitch, planted). Left lands at t = 0, right at t = 0.5."""
    v = g["speed"] / GAME_SCALE
    S = v * g["frames"] / FPS * g["duty"]               # how far a planted foot slides back under the body
    duty = g["duty"]
    d = Vector(g.get("dir", (0.0, 1.0))).normalized()
    Dw = Vector((d.x, -d.y, 0.0))                        # the travel in armature space (forward is -Y)
    out = {}
    for side, ph in (("Left", 0.0), ("Right", 0.5)):
        u = (t - ph) % 1.0
        x = ANKLE[side].x * g["width"]
        y0 = ANKLE[side].y
        front, back = S * g["land"], -S * (1 - g["land"])
        if u < duty:                                    # stance: slides back at exactly the ground speed
            s = u / duty
            y = front - S * s
            if s < 0.15:
                pitch, pivot = -g["strike"] * (1 - smooth(s / 0.15)), "heel"
            elif s > 0.55:
                pitch, pivot = g["push"] * smooth((s - 0.55) / 0.45), "ball"
            else:
                pitch, pivot = 0.0, "heel"
            gp = V(x, y0, 0) + Dw * y
            out[side] = (plant(side, gp, pitch, pivot), pitch, True)
        else:                                           # swing
            s = (u - duty) / (1 - duty)
            y = back + (front - back) * smooth(s) ** g.get("lag", 1.0)
            # the heel rises steeply as the knee folds (highest as the foot passes under the hip), then the shin
            # opens and the foot reaches down for the ground
            up = g["lift"] * math.sin(pi * s) + g["heel"] * math.sin(pi * min(1.0, s / 0.8)) ** 1.3
            ankle = V(x, y0, 0) + Dw * y + V(0, 0, ANKLE_H + up)
            # joined onto the stance: off the ball at toe-off, onto the heel at touch-down (no pop either end)
            g0, g1 = V(x, y0, 0) + Dw * back, V(x, y0, 0) + Dw * front
            off0 = plant(side, g0, g["push"], "ball") - (g0 + V(0, 0, ANKLE_H))
            off1 = plant(side, g1, -g["strike"], "heel") - (g1 + V(0, 0, ANKLE_H))
            ankle = ankle + off0 * (1 - smooth(s / 0.35)) + off1 * smooth((s - 0.65) / 0.35)
            # the foot: from the push, hanging relaxed off the shin, then toe up to strike
            hang = g.get("hang", 30.0)
            pitch = g["push"] + (hang - g["push"]) * smooth(s / 0.3)
            pitch = pitch + (-g["strike"] - pitch) * smooth((s - 0.65) / 0.35)
            out[side] = (ankle, pitch, False)
    return out


def hip_rhythm(t, g):
    """The hips' wanted height (hip joints; g["hip"] is a share of their rest height): lowest at each mid-stance
    in a run, highest there in a walk."""
    return g["hip"] * HIPJ_Z - g["bob"] * math.cos(4 * pi * (t - g["duty"] / 2))


def hip_table(g, n=240):
    """The hip height over the cycle: the wanted rhythm, but never higher than a planted leg reaches (a knee never
    locks straight on the ground), smoothed round the loop so the sinking is one soft curve, not a kink."""
    reach = LEG * g.get("reach", 0.975)
    want, cap = [], []
    for i in range(n):
        t = i / n
        z = hip_rhythm(t, g)
        c = z
        for side, (ankle, pitch, planted) in feet(t, g).items():
            if not planted: continue
            hx = HEAD[N(side + "UpperLeg")].x + g.get("sway", 0.0) * math.cos(tau(t - g["duty"] / 2))
            h = Vector((ankle.x - hx, ankle.y - HEAD[N(side + "UpperLeg")].y, 0)).length
            c = min(c, ankle.z + math.sqrt(max(0.0, reach * reach - h * h)))
        want.append(z); cap.append(c)
    z = [min(a, b) for a, b in zip(want, cap)]
    for _ in range(3):                                  # smooth round the loop, then never above the cap again
        k = int(n * 0.04)
        z = [sum(z[(i + j) % n] for j in range(-k, k + 1)) / (2 * k + 1) for i in range(n)]
        z = [min(a, c) for a, c in zip(z, cap)]
    return z


def gait(t, P, g):
    """One frame of a forward gait (see feet() and hip_table()).
    g: speed (game m/s), frames, duty (stance share), land (share of the stance sweep ahead of the hip at landing),
    width, hip (hip joint height, share of rest), bob, lean, twist, roll, lift (swing height), heel (heel rise in the swing),
    strike (toe-up at landing, deg), push (toe-down at toe-off, deg), hang (foot hanging in the swing, deg)."""
    step = 4 * pi * t                                   # two landings per cycle
    zt = g.get("_z")
    z = zt[int(round(t * len(zt))) % len(zt)] if zt else hip_rhythm(t, g)
    osc = -g["twist"] * math.cos(tau(t))                # left hip forward as the left foot lands (the pelvis turns right)
    yaw = g.get("hip_yaw", 0.0) + osc                   # the hips also turn toward a sideways travel
    roll = g["roll"] * math.cos(tau(t - g["duty"] / 2))   # over the left foot the right (swinging) side drops
    sway = g.get("sway", 0.0) * math.cos(tau(t - g["duty"] / 2))   # over the planted foot
    P.hips = V(sway, 0.0, z - HIPJ_Z)
    world_rot(P, "Hips", E(g.get("hip_pitch", 4.0), roll, yaw))
    short = 0.0
    for side, (ankle, pitch, planted) in feet(t, g).items():
        miss = place_leg(P, side, ankle, pitch, knee_out=g.get("knee_out", 0.08))
        if planted: short = max(short, miss)
    # upper body: leaned in, the chest turned back against the hips (quiet shoulders), a little give per landing
    give = g.get("give", 1.0) * math.sin(step - 1.2)
    torso(P, g["lean"] + give, -g.get("counter", 0.75) * osc, -0.5 * roll, hips_yaw=yaw)
    head(P, g.get("look", 2.0) + g.get("nod", 0.5) * math.sin(step - 2.2), 0.0, -0.15 * roll)
    low_ready(P, bob=0.006 * math.sin(step - 1.8), sway=0.004 * math.sin(tau(t)))
    return short


# ------------------------------------------------------------------ the clips
GAITS = {
    # a run at the game's run speed (4 m/s): 180 steps/min, a short ground contact and a clear flight, the heel high
    # behind, the knee driving through
    "Run": dict(speed=4.0, frames=20, duty=0.27, land=0.38, width=0.85, hip=0.96, bob=0.02, lean=9.0, twist=7.0, roll=3.0,
                lift=0.06, heel=0.24, strike=10.0, push=34.0, hang=32.0, counter=0.75, give=1.3, nod=0.5, look=2.0),
    # the sprint (6.5 m/s): 225 steps/min, the shortest contact, more lean, the heel highest
    "Sprint": dict(speed=6.5, frames=16, duty=0.22, land=0.36, width=0.80, hip=0.95, bob=0.024, lean=15.0, twist=8.0, roll=3.0,
                   lift=0.08, heel=0.32, strike=6.0, push=40.0, hang=38.0, counter=0.8, give=1.6, nod=0.6, look=3.0),
    # a walk (1.5 m/s): 133 steps/min, heel to toe, no flight, the hips riding highest over the planted foot
    "Walk": dict(speed=1.5, frames=25, duty=0.56, land=0.40, width=0.95, hip=0.975, bob=-0.012, lean=3.0, twist=5.0, roll=3.0,
                 lift=0.045, heel=0.05, strike=16.0, push=24.0, hang=12.0, counter=0.6, give=0.5, nod=0.3, look=1.0, sway=0.012),
}
# the other directions, at the game's speeds (PlayerController: strafes and backpedal at 0.75 of the run)
_side = dict(speed=3.0, frames=18, duty=0.34, land=0.5, width=1.1, hip=0.95, bob=0.012, lean=6.0, twist=2.0, roll=2.0,
             lift=0.07, heel=0.08, strike=0.0, push=14.0, hang=18.0, counter=0.6, give=0.6, nod=0.2, look=2.0)
GAITS["Strafe_Left"] = dict(_side, dir=(1.0, 0.0), hip_yaw=18.0)
GAITS["Strafe_Right"] = dict(_side, dir=(-1.0, 0.0), hip_yaw=-18.0)
# backpedalling: short quick steps landing on the ball, the body leaning a touch into the direction it faces
GAITS["Run_Back"] = dict(speed=3.0, frames=20, duty=0.34, land=0.45, width=0.95, hip=0.955, bob=0.014, lean=4.0, twist=4.0, roll=2.5,
                         lift=0.07, heel=0.12, strike=-12.0, push=10.0, hang=24.0, counter=0.7, give=0.8, nod=0.3, look=2.0, dir=(0.0, -1.0))
_dfwd, _dback = 4.0 * math.sqrt(0.5 + 0.5 * 0.75 ** 2), 4.0 * math.sqrt(0.5 * 0.75 ** 2 + 0.5 * 0.75 ** 2)
GAITS["Run_FwdLeft"] = dict(GAITS["Run"], speed=_dfwd, dir=(0.7071, 0.7071), hip_yaw=28.0)
GAITS["Run_FwdRight"] = dict(GAITS["Run"], speed=_dfwd, dir=(-0.7071, 0.7071), hip_yaw=-28.0)
GAITS["Run_BackLeft"] = dict(GAITS["Run_Back"], speed=_dback, dir=(0.7071, -0.7071), hip_yaw=-24.0)
GAITS["Run_BackRight"] = dict(GAITS["Run_Back"], speed=_dback, dir=(-0.7071, -0.7071), hip_yaw=24.0)
# crouched: knees deep, chest over the knees, steps rolled heel to toe and kept low and quiet
GAITS["Crouch_Walk"] = dict(speed=2.5, frames=22, duty=0.55, land=0.42, width=1.0, hip=0.78, bob=0.006, lean=18.0, twist=4.0, roll=2.0,
                            lift=0.05, heel=0.08, strike=10.0, push=20.0, hang=16.0, counter=0.6, give=0.4, nod=0.15, look=0.0, sway=0.008)
CROUCH_HIP = 0.78                                    # crouch idle's hip height share: the same as the crouch walk
SHORT = {}                                           # planted-foot miss per gait (metres), filled by make_gait


def make_gait(name):
    g = GAITS[name]
    g["_z"] = hip_table(g)
    worst = [0.0]
    def fn(t, P):
        worst[0] = max(worst[0], gait(t, P, g))
    a = make(name, g["frames"], fn, loop=True)
    SHORT[name] = worst[0]
    return a


def idle(t, P):
    """Idle_Aim: a ready stance, feet a little wider than the hips, left foot half a step ahead, knees soft. The
    weight drifts from foot to foot, the chest breathes, the eyes check left and right now and then."""
    br = sin(tau(3 * t))                                # three breaths per 4 s loop
    shift = sin(tau(t))                                 # one slow weight shift
    look = 7 * ease(seg_(t, 0.20, 0.30)) * (1 - ease(seg_(t, 0.42, 0.52))) - 6 * ease(seg_(t, 0.66, 0.74)) * (1 - ease(seg_(t, 0.84, 0.94)))
    P.hips = V(0.012 * shift, 0.0, -0.016 - 0.003 * br)
    world_rot(P, "Hips", E(3.0, 1.5 * shift, 9.0 + 1.0 * shift))
    place_leg(P, "Left", plant("Left", V(ANKLE["Left"].x * 1.08, ANKLE["Left"].y - 0.08, 0), 0, "heel"), 0, knee_out=0.04)
    place_leg(P, "Right", plant("Right", V(ANKLE["Right"].x * 1.08, ANKLE["Right"].y + 0.05, 0), 0, "heel"), 0, knee_out=0.04)
    torso(P, 4.0, -7.0 - 1.0 * shift, -0.8 * shift, breathe=0.8 * br)
    head(P, 1.5 + 0.6 * sin(tau(3 * t) - 0.8), look, 0.0)
    low_ready(P, bob=0.004 * br)


def crouch_idle(t, P):
    """Crouch_Idle: a low ready crouch at the crouch walk's height (so the two blend without the head moving), left
    foot ahead flat, right foot back on the ball, chest over the front knee, breathing, small weight shifts."""
    br = sin(tau(3 * t)); shift = sin(tau(t))
    P.hips = V(0.012 * shift, 0.02, CROUCH_HIP * HIPJ_Z - HIPJ_Z - 0.004 * br)
    world_rot(P, "Hips", E(10.0, 1.0 * shift, 12.0))
    place_leg(P, "Left", plant("Left", V(ANKLE["Left"].x * 1.12, ANKLE["Left"].y - 0.16, 0), 0, "heel"), 0, knee_out=0.06)
    place_leg(P, "Right", plant("Right", V(ANKLE["Right"].x * 1.12, ANKLE["Right"].y + 0.14, 0), 28, "ball"), 28, knee_out=0.06)
    torso(P, 18.0, -10.0, -0.6 * shift, breathe=0.7 * br, hips_yaw=12.0)
    head(P, 0.5 + 0.5 * sin(tau(3 * t) - 0.8), 0.0, 0.0)
    low_ready(P, bob=0.003 * br)


def fall(t, P):
    """Fall (in the air): knees drawn up a little, feet apart, arms a touch out for balance, a slow paddle."""
    k = sin(tau(t))
    P.hips = V(0.0, 0.0, -0.03)
    world_rot(P, "Hips", E(-4.0, 0.0, 0.0))
    for side, sg, ph in (("Left", 1, 0.0), ("Right", -1, pi)):
        kk = sin(tau(t) + ph)
        a = V(ANKLE[side].x * 1.2, ANKLE[side].y - 0.10 + 0.05 * kk, ANKLE_H + 0.22 + 0.05 * kk)
        place_leg(P, side, a, 18.0)
    torso(P, 6.0 + 1.5 * k, 0.0, 0.0)
    head(P, 4.0, 0.0, 0.0)
    low_ready(P, bob=0.01 * k)


def death(t, P):
    """Death: hit, the knees give, he drops to them and topples onto his side, then lies still."""
    a = ease(t / 0.22)                                  # knees buckle
    b = ease((t - 0.18) / 0.42)                         # topples over
    c = ease((t - 0.55) / 0.3)                          # settles
    P.hips = V(0.05 * b, 0.10 * b, -0.30 * a - 0.40 * b)
    world_rot(P, "Hips", E(-10.0 * a + 25.0 * b, 75.0 * b, 8.0 * b))
    for side, sg in (("Left", 1), ("Right", -1)):
        ank = V(ANKLE[side].x * (1.1 + 0.4 * b), ANKLE[side].y + 0.15 * a + 0.25 * b, ANKLE_H + 0.05 * b)
        place_leg(P, side, ank, 20.0 * a, knee_out=0.3)
    torso(P, 25.0 * a - 10.0 * b, 10.0 * b, 70.0 * b + 6.0 * c)
    head(P, 20.0 * a - 15.0 * b, 25.0 * b, 75.0 * b + 10.0 * c)
    P.arm_ik("Right", chest_pt(P, (-0.25 - 0.15 * b, -0.10 + 0.15 * b, 0.85 - 0.2 * b)), pole=(-0.6, 0.8, -0.8))
    P.arm_ik("Left", chest_pt(P, (0.30 + 0.10 * b, -0.20, 0.95 - 0.2 * b)), pole=(0.6, 0.8, -0.8))
    grip(P, "Right", 0.3); grip(P, "Left", 0.2)


def upper(t, P, kind):
    """Fire / Reload / Hit_Reaction: the idle body with the torso doing the move (the game plays these on the upper
    body over the legs, and puts the hands on the gun itself)."""
    idle(0.0, P)
    if kind == "Fire":                                  # the kick: a sharp push back, eased recovery
        k = ease(t / 0.12) * (1 - ease((t - 0.12) / 0.88))
        torso(P, 4.0 - 5.0 * k, -7.0 + 2.0 * k, 0.0, hips_yaw=9.0)
        head(P, 1.5 - 2.0 * k, 0.0, 0.0)
    elif kind == "Reload":                              # dips the chest, eyes on the gun, then back up
        k = ease(t / 0.2) * (1 - ease((t - 0.75) / 0.25))
        torso(P, 4.0 + 9.0 * k, -7.0 - 6.0 * k, -3.0 * k * sin(pi * t), hips_yaw=9.0)
        head(P, 1.5 + 22.0 * k, -6.0 * k, 0.0)
    else:                                               # Hit_Reaction: jolted back and round, the head snaps
        k = math.exp(-((t - 0.18) / 0.14) ** 2)
        torso(P, 4.0 - 14.0 * k, -7.0 + 12.0 * k, 8.0 * k, hips_yaw=9.0)
        head(P, 1.5 - 10.0 * k, 10.0 * k, 6.0 * k)
    low_ready(P)


# ------------------------------------------------------------------ the helicopter door (the match intro)
# Sitting on the cabin floor in the open door, facing out (the clip's origin is on the floor at the sill; the game
# puts it there): the left leg over the edge, its shin swinging loose above the skid, the right knee drawn up with
# the foot flat by the edge, the right forearm over that knee with the pistol hanging from the hand muzzle down, the
# left hand on the left thigh. The shooting hand takes the pistol grip's own hand turn and finger curls
# (haven_pistol_grip.json, read off Grip_Pistol.blend), so the game's gun, which rides the hand by that same grip,
# sits in it properly. The eyes roam: down at the streets, along the flight either way, a look at the gun.
import json as _json
_GRIP = _json.load(open(os.path.join(BLENDER_DIR, "haven_pistol_grip.json"), encoding="utf-8"))
HAND_TO_GUN = Matrix(_GRIP["hand_to_gun"])
GRIP_FINGERS = {n: Quaternion(q) for n, q in _GRIP["fingers"].items()}
DOOR_LOOKS = [(0.00, 0.0, 12.0, 0.0, 0.0), (0.07, 4.0, 14.0, 0.0, 0.0), (0.14, 38.0, 4.0, 0.0, 0.0), (0.25, 32.0, 7.0, 0.0, 0.0),
              (0.31, 6.0, 32.0, 0.0, 1.0), (0.40, 10.0, 38.0, 0.0, 1.0), (0.46, 0.0, 28.0, 1.0, 0.0), (0.55, -4.0, 30.0, 1.0, 0.0),
              (0.61, -8.0, 10.0, 0.0, 0.0), (0.69, -40.0, 4.0, 0.0, 0.0), (0.80, -34.0, 6.0, 0.0, 0.0), (0.88, -6.0, 12.0, 0.0, 0.0)]


def keyed(t, keys, i):
    """Value i of a looping eased key list at time t (0..1): each move eases in and out, keys hold in between."""
    t = t % 1.0
    for k in range(len(keys)):
        t0 = keys[k][0]
        t1 = keys[(k + 1) % len(keys)][0] + (1.0 if k == len(keys) - 1 else 0.0)
        if t0 <= t < t1 or (k == len(keys) - 1 and t >= t0):
            u = smooth((t - t0) / max(1e-6, t1 - t0))
            return keys[k][i] + (keys[(k + 1) % len(keys)][i] - keys[k][i]) * u
    return keys[0][i]


def gun_rot(muzzle, top):
    """A gun frame (gun space: muzzle -Y, top +Z) pointing the muzzle along `muzzle` with its top toward `top`."""
    y = -Vector(muzzle).normalized()
    z = Vector(top); z = (z - y * z.dot(y)).normalized()
    return Matrix((y.cross(z), y, z)).transposed()


DOOR_THIGH, DOOR_SHIN = LEN["L_leg"][0], LEN["L_leg"][1]
DOOR = dict(hip_back=DOOR_THIGH + 0.03, hip_up=0.09, tilt=-12.0, lean=24.0, thigh_dip=8.0, shin_swing=14.0, foot_drop=38.0,
            right_foot=(-0.20, 0.10))


def door(t, P):
    w = tau(t); br = w * 5
    yaw, pitch = keyed(t, DOOR_LOOKS, 1), keyed(t, DOOR_LOOKS, 2)
    check, out = keyed(t, DOOR_LOOKS, 3), keyed(t, DOOR_LOOKS, 4)
    chest_yaw = -10.0 + 0.35 * keyed(t - 0.02, DOOR_LOOKS, 1)
    sway = 1.6 * sin(w + 0.4) + 0.8 * sin(3 * w + 1.1)
    hips_yaw = -6.0 + 0.15 * chest_yaw
    # the hip joints just behind the sill, just off the floor (the pelvis rolled back as a seated pelvis is)
    want = V(0.0, DOOR["hip_back"], DOOR["hip_up"])
    rest = (HEAD[N("LeftUpperLeg")] + HEAD[N("RightUpperLeg")]) / 2
    P.hips = want - rest
    world_rot(P, "Hips", E(DOOR["tilt"] + 1.2 * sin(2 * w + 0.7), sway, hips_yaw))
    # the left leg over the edge: thigh along the floor, the shin hanging and swinging loose, the foot relaxed
    H = P.pos("LeftUpperLeg")
    dip = rad(DOOR["thigh_dip"])
    K = H + Vector((0.03, -math.cos(dip), -math.sin(dip))).normalized() * DOOR_THIGH
    phi = rad(DOOR["shin_swing"] + 5.0 * sin(6 * w + 0.3) + 2.5 * sin(13 * w + 1.9) - 6.0 * out)
    A = K + Vector((0.02 * sin(4 * w + 2.2), -math.sin(phi), -math.cos(phi))) * DOOR_SHIN
    P.leg_ik("Left", A, pitch=DOOR["foot_drop"] + 6.0 * sin(6 * w - 0.6), pole=(0.0, -1.0, 0.2))
    # the right knee drawn up, the foot flat by the edge
    rx, ry = DOOR["right_foot"]
    P.leg_ik("Right", plant("Right", V(rx, ry, 0), 0, "heel"), pitch=0, pole=(-0.35, -0.3, 1.0))
    # leaned in over the raised knee, breathing; further in to look at the gun or to lean out and look down
    torso(P, DOOR["lean"] + 1.3 * sin(br) + 5.0 * check + 16.0 * out, chest_yaw, sway * 0.5 + 3.0 * out, hips_yaw=hips_yaw)
    head(P, pitch + 1.0 * sin(br - 0.8), yaw, 1.5 * sin(w + 2.0) - 0.04 * yaw)
    # the right forearm over the knee, the pistol hanging from the hand (muzzle down and a little in); the check brings
    # it up in front of the chest, turned so he sees its side
    knee = P.pos("RightLowerLeg")
    chest = P.pos("UpperChest")
    rest_w = knee + V(0.02, -0.07, 0.05 + 0.006 * sin(br - 1.0))
    check_w = chest.lerp(knee, 0.45) + V(0.06, -0.20, 0.04)
    wrist = rest_w.lerp(check_w, check)
    FWDv, UPv, LEFTv = Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))
    muzzle = (-UPv * 0.85 + FWDv * 0.3 + LEFTv * 0.35).lerp(FWDv * 0.55 - UPv * 0.35 + LEFTv * 0.55, check)
    top = (FWDv * 0.9 + UPv * 0.1).lerp(UPv * 0.55 - FWDv * 0.2 - LEFTv * 0.5, check)
    hand_R = gun_rot(muzzle, top) @ HAND_TO_GUN.to_3x3().inverted()
    P.arm_ik("Right", wrist, pole=(-0.7, 0.2, -0.5))
    world_rot(P, "RightHand", hand_R @ ML[N("RightHand")].to_3x3().inverted())
    for n, q in GRIP_FINGERS.items():
        if n in P.q: P.q[n] = q.copy()
    # the left hand on the left thigh, sliding onto the knee while he leans out
    lh, lk = P.pos("LeftUpperLeg"), P.pos("LeftLowerLeg")
    lw = (lh.lerp(lk, 0.5) + V(0.03, 0, 0.10)).lerp(lh.lerp(lk, 0.8) + V(0.02, 0, 0.09), out)
    P.arm_ik("Left", lw, pole=(0.8, 0.3, -0.2))
    grip(P, "Left", 0.25 + 0.3 * out)


# every clip: name, frames, function, loops
CLIP_LIST = [("Idle_Aim", 120, idle, True), ("Crouch_Idle", 120, crouch_idle, True), ("Fall", 30, fall, True),
             ("Death", 75, death, False), ("Fire", 10, lambda t, P: upper(t, P, "Fire"), False),
             ("Reload", 60, lambda t, P: upper(t, P, "Reload"), False), ("Hit_Reaction", 18, lambda t, P: upper(t, P, "Hit"), False),
             ("Sit_Door", 600, door, True)]


def build_all():
    out = []
    for n in GAITS:
        make_gait(n); out.append(f"{n}: {GAITS[n]['frames']} frames, planted foot off by {SHORT[n] * 1000:.0f} mm")
    for n, f, fn, loop in CLIP_LIST:
        make(n, f, fn, loop=loop, ground=(n == "Death")); out.append(f"{n}: {f} frames")
    return out
