"""Touch controls restyle (2026-11-30): mobile-shooter buttons, a translucent dark disc with a thin light ring and a
detailed white icon, no neon glow. Also the lobby's SKINS tile icon (a pistol with a paint sparkle).

Run:  blender -b Blender/RushUI.blend -P Blender/rush_touch_icons.py [-- name ...]
Uses RushUI.blend's flat icon drawing (rush_icons). Writes white-on-clear PNGs (tinted in Unity) into Assets/UI/Rush:
  Icons/ti_fire, ti_aim, ti_jump, ti_crouch, ti_reload, ti_swap, ti_grenade, ti_side, ti_turret, ri_skins
  Sprites/tb_disc   filled circle (the button's dark glass, tinted black and see-through in Unity)
  Sprites/tb_ring   thin ring (the button's edge)
  Sprites/tb_ring2  the fire button's ring: a thin outer ring and a thinner inner one
The blend is not saved.
"""
import math
import sys

import bpy

exec(bpy.data.texts["rush_icons"].as_string())   # Ico, icon(), render_icons, ICONS, rot, person, arc_end_head


def fill_rot(I, pts, deg, cx=64, cy=64, cut=False):
    return I.fill(rot(pts, cx, cy, deg), cut)


@icon("ti_fire")
def _(I):
    # a rifle round lying 45 degrees, base low left, tip high right: rim, case, shoulder, neck, ogive bullet
    def T(u, v):
        a = math.radians(-45)
        return (64 + u * math.cos(a) - v * math.sin(a), 64 + u * math.sin(a) + v * math.cos(a))
    I.fill([T(-52, -15), T(-46, -15), T(-46, 15), T(-52, 15)])                      # rim
    I.fill([T(-44, -13), T(4, -13), T(14, -8), T(14, 8), T(4, 13), T(-44, 13)])      # case to shoulder
    I.stroke([T(-36, -13), T(-36, 13)], 3, cut=True)                                 # extractor groove
    I.fill([T(16, -8), T(22, -8), T(22, 8), T(16, 8)])                               # neck
    tip = [T(24 + 30 * t, 8 * math.sqrt(max(0.0, 1 - t ** 1.6))) for t in [i / 20 for i in range(21)]]
    tip += [T(24 + 30 * t, -8 * math.sqrt(max(0.0, 1 - t ** 1.6))) for t in [i / 20 for i in range(20, -1, -1)]]
    I.fill(tip)                                                                       # bullet


@icon("ti_aim")
def _(I):
    I.ring(64, 64, 44, 6)
    for a, b in (((64, 8), (64, 46)), ((64, 82), (64, 120)), ((8, 64), (46, 64)), ((82, 64), (120, 64))):
        I.stroke([a, b], 5)
    for r in (30,):                                                                   # range ticks
        for k in range(4):
            ang = math.radians(45 + 90 * k)
            I.stroke([(64 + r * math.cos(ang), 64 + r * math.sin(ang)), (64 + (r + 7) * math.cos(ang), 64 + (r + 7) * math.sin(ang))], 4)
    I.circle(64, 64, 5)


@icon("ti_jump")
def _(I):
    I.circle(70, 20, 11)                                                              # head
    I.stroke([(66, 34), (58, 62)], 16)                                                # torso
    I.stroke([(64, 38), (88, 26)], 8); I.stroke([(88, 26), (100, 10)], 7)            # front arm up
    I.stroke([(62, 40), (40, 34)], 8); I.stroke([(40, 34), (30, 20)], 7)             # back arm up
    I.stroke([(58, 62), (80, 72)], 12); I.stroke([(80, 72), (76, 92)], 10)           # front leg tucked
    I.stroke([(56, 64), (42, 84)], 12); I.stroke([(42, 84), (26, 82)], 10)           # back leg
    for y in (104, 118):                                                              # lift chevrons
        I.stroke([(48, y + 6), (64, y - 4), (80, y + 6)], 6)


@icon("ti_crouch")
def _(I):
    I.circle(58, 24, 12)                                                              # head
    I.stroke([(56, 40), (46, 70)], 18)                                                # back, hunched
    I.stroke([(46, 72), (78, 76)], 15); I.stroke([(78, 76), (78, 112)], 13)          # front leg, knee to foot
    I.stroke([(78, 112), (96, 114)], 8)
    I.stroke([(44, 74), (34, 104)], 14); I.stroke([(34, 106), (12, 108)], 10)        # back leg, knee down
    rifle = [(50, 48), (112, 36), (114, 42), (54, 56)]                               # rifle held forward
    I.fill(rifle); I.stroke([(70, 50), (66, 64)], 6); I.stroke([(56, 52), (60, 62)], 7)
    I.stroke([(54, 46), (72, 50)], 7)                                                 # arm on the rifle


@icon("ti_reload")
def _(I):
    I.arc(64, 64, 54, 7, 120, 400); arc_end_head(I, 64, 64, 54, 400, True, 12)        # turning arrow
    # a curved rifle magazine tilted forward, with two rounds showing at the lips
    mag = [(48, 30), (74, 30), (78, 52), (88, 84), (90, 98), (66, 104), (62, 88), (54, 56)]
    I.fill(mag)
    I.stroke([(56, 48), (76, 46)], 3, cut=True); I.stroke([(60, 66), (82, 62)], 3, cut=True); I.stroke([(64, 84), (86, 80)], 3, cut=True)
    for (x, y) in ((54, 22), (66, 16)):
        I.box(x, y, x + 12, y + 9, r=4)                                               # rounds


@icon("ti_swap")
def _(I):
    rifle = [(6, 40), (40, 34), (72, 34), (80, 28), (150, 28), (160, 28), (232, 30), (250, 30), (250, 36), (196, 38), (196, 44), (150, 44), (146, 50), (136, 50), (128, 72), (112, 86), (104, 82), (114, 58), (104, 50), (96, 50), (90, 72), (76, 74), (82, 48), (50, 50), (8, 62)]
    I.fill([(14 + x * 0.4, 14 + y * 0.5) for x, y in rifle])                         # rifle on top
    pistol = [(0, 0), (54, 0), (54, 12), (22, 12), (26, 34), (12, 36), (8, 14), (0, 12)]
    I.fill([(56 + x * 1.0, 74 + y * 1.0) for x, y in pistol])                         # pistol under
    I.stroke([(10, 70), (10, 96), (40, 96)], 6); I.arrowhead((50, 96), (36, 96), 9)   # swap arrows
    I.stroke([(118, 56), (118, 30)], 6); I.arrowhead((118, 18), (118, 32), 9)


@icon("ti_grenade")
def _(I):
    I.box(34, 44, 94, 122, r=28)                                                      # body
    for x in (54, 74):
        I.stroke([(x, 48), (x, 118)], 4, cut=True)                                    # frag grid
    for y in (66, 84, 102):
        I.stroke([(38, y), (90, y)], 4, cut=True)
    I.box(52, 30, 76, 46, r=3)                                                        # fuse cap
    I.fill([(72, 32), (100, 40), (104, 58), (98, 70), (94, 56), (76, 44)])           # spoon lever
    I.ring(46, 26, 11, 4)                                                             # pin ring


@icon("ti_side")
def _(I):
    person(I, 64, 70, 0.85)
    I.arc(64, 64, 54, 7, 30, 150); arc_end_head(I, 64, 64, 54, 150, True, 11)        # over-the-shoulder arrow
    arc_end_head(I, 64, 64, 54, 30, False, 11)


@icon("ti_turret")
def _(I):
    for b in ((22, 120), (62, 122), (102, 120)):
        I.stroke([(60, 76), b], 7)
    I.box(52, 62, 70, 82, r=2)
    I.box(28, 44, 96, 64, r=6)
    I.fill([(30, 46), (8, 40), (8, 68), (30, 62)])
    I.box(94, 48, 108, 60, r=2); I.stroke([(104, 54), (124, 54)], 6)
    I.box(40, 64, 58, 80, r=2); I.box(56, 28, 72, 44, r=2)                            # ammo box, sight


@icon("ri_skins")
def _(I):
    # a pistol (side view, muzzle right) with a paint sparkle: weapon skins
    I.fill([(14, 36), (104, 36), (108, 40), (108, 54), (100, 56), (56, 56), (52, 62), (46, 62), (40, 104), (18, 104), (26, 66), (14, 56)])
    I.stroke([(20, 45), (100, 45)], 2.5, cut=True)                                    # slide line
    for x in range(64, 100, 7):
        I.stroke([(x, 38), (x, 43)], 2, cut=True)                                     # slide serrations
    I.fill([(46, 56), (62, 56), (66, 70), (56, 78), (48, 72)])                        # trigger guard
    I.fill([(50, 60), (60, 60), (60, 68), (54, 72)], cut=True)
    I.stroke([(54, 61), (56, 68)], 3)                                                 # trigger
    for (cx, cy, r) in ((106, 16, 13), (86, 12, 6), (122, 34, 6)):                   # sparkles
        I.fill([(cx, cy - r), (cx + r * 0.28, cy - r * 0.28), (cx + r, cy), (cx + r * 0.28, cy + r * 0.28),
                (cx, cy + r), (cx - r * 0.28, cy + r * 0.28), (cx - r, cy), (cx - r * 0.28, cy - r * 0.28)])


@icon("tb_disc")
def _(I):
    I.circle(64, 64, 62, n=128)


@icon("tb_ring")
def _(I):
    I.ring(64, 64, 61, 3)


@icon("tb_ring2")
def _(I):
    I.ring(64, 64, 61, 3)
    I.ring(64, 64, 53, 1.6)


argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
names = argv or ["ti_fire", "ti_aim", "ti_jump", "ti_crouch", "ti_reload", "ti_swap", "ti_grenade", "ti_side", "ti_turret", "ri_skins", "tb_disc", "tb_ring", "tb_ring2"]
# render_icons writes Icons/ri_<name>.png: names here already carry their prefix, so render each to its own path
for n in names:
    W, H, fn = ICONS[n]
    cn = "I_" + n
    c = new_coll(cn)
    I = Ico(c, W, H)
    fn(I)
    folder = "Sprites" if n.startswith("tb_") else "Icons"
    flat_render(cn, W / D, H / D, 256, "%s/%s.png" % (folder, n))
print("ZR_TOUCH", names)
