"""New player body from MPFB (MakeHuman for Blender): the "Athletic" build, bare (no skin, hair or clothes yet),
game-engine rig (53 bones, Unity Humanoid), weights limited to 4 bones per vertex for Unity and phones.

Output: Assets/Models/2026-12-01_MPFBSurvivor/MPFBSurvivor.fbx and Blender/MPFBSurvivor_Body.blend.
Run: blender -b -P Blender/mpfb_survivor_build.py   (needs the MPFB extension installed; not --factory-startup)
"""
import importlib
import os

import addon_utils
import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
OUT_DIR = os.path.join(PROJECT, "Assets", "Models", "2026-12-01_MPFBSurvivor")
FBX = os.path.join(OUT_DIR, "MPFBSurvivor.fbx")
BLEND = os.path.join(HERE, "MPFBSurvivor_Body.blend")
NAME = "MPFBSurvivor"

# body sliders (0..1), the "Athletic" build picked from MPFB_Survivor.blend
MACRO = dict(gender=1.0, age=0.5, muscle=0.8, weight=0.5, proportions=0.7, height=0.6, cupsize=0.5, firmness=0.5,
             race={"asian": 0.2, "caucasian": 0.5, "african": 0.3})
# face sliders (MakeHuman targets, 0..1), matched to the user's reference: lean rugged face, defined jaw angle,
# high cheekbones with hollow cheeks, low heavy brow, narrow eyes, straight nose, thick neck.
# mpfb_survivor_dress.py reads this too, so eyes, brows and hair fit the same head.
FACE = {
    "head-oval": 0.3, "head-square": 0.35, "head-fat-decr": 0.5, "head-age-incr": 0.35, "head-scale-vert-incr": 0.12,
    "chin-height-incr": 0.3, "chin-prominent-incr": 0.3, "chin-width-incr": 0.2, "chin-bones-incr": 0.6,
    "l-cheek-bones-incr": 0.6, "r-cheek-bones-incr": 0.6, "l-cheek-volume-decr": 0.6, "r-cheek-volume-decr": 0.6,
    "l-cheek-inner-decr": 0.3, "r-cheek-inner-decr": 0.3, "forehead-temple-decr": 0.2,
    "eyebrows-trans-down": 0.4, "eyebrows-trans-forward": 0.35, "eyebrows-angle-down": 0.1,
    "l-eye-height2-decr": 0.35, "r-eye-height2-decr": 0.35, "l-eye-push1-in": 0.2, "r-eye-push1-in": 0.2,
    "nose-scale-vert-incr": 0.2, "nose-point-width-decr": 0.1, "nose-hump-incr": 0.1,
    "mouth-upperlip-volume-decr": 0.2, "mouth-lowerlip-volume-incr": 0.1, "mouth-scale-horiz-incr": 0.1,
    "measure-neck-circ-incr": 0.7, "neck-scale-horiz-incr": 0.4,
}
RIG = "game_engine"
MAX_INFLUENCES = 4

# Twist bones (Unreal-style names), each a child of its limb bone, lying along it:
# (name, parent, head and tail as shares of the parent's length, skin ramp along the parent (from, to), twist end).
# The forearm one sits at the wrist end and takes the wrist end's skin; it follows part of the hand's twist.
# The upper-arm one sits at the shoulder end and takes the shoulder's skin; it holds back part of the arm's roll.
# The thigh one sits at the hip end the same way.
TWIST = [
    ("lowerarm_twist_01_{s}", "lowerarm_{s}", 0.5, 1.0, (0.15, 0.85), "tail"),
    ("upperarm_twist_01_{s}", "upperarm_{s}", 0.0, 0.5, (0.1, 0.7), "head"),
    ("thigh_twist_01_{s}", "thigh_{s}", 0.0, 0.5, (0.1, 0.6), "head"),
]
# Share of the driving twist each twist bone takes (Blender preview constraints; Unity's twist driver uses the same):
# forearm follows the hand's twist, upper arm and thigh cancel part of their own roll.
TWIST_FOLLOW = {"lowerarm": 0.5, "upperarm": -0.5, "thigh": -0.5}


def log(*a):
    print("[mpfb_survivor]", *a, flush=True)


addon_utils.enable("bl_ext.user_default.mpfb", default_set=True)
HS = importlib.import_module("bl_ext.user_default.mpfb.services.humanservice").HumanService
TS = importlib.import_module("bl_ext.user_default.mpfb.services.targetservice").TargetService

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)

body = HS.create_human(macro_detail_dict=MACRO)
for k, v in FACE.items():
    TS.load_target(body, TS.target_full_path(k), weight=v, name=k)
rig = HS.add_builtin_rig(body, RIG)
body.name, rig.name = NAME + "_Body", NAME
rig.data.name = NAME + "_Rig"

# bake the body shape into the mesh, then drop the helper geometry (eyes/teeth/clothes helpers) the mask hid
bpy.context.view_layer.objects.active = body
for o in bpy.context.selected_objects:
    o.select_set(False)
body.select_set(True)
if body.data.shape_keys:
    bpy.ops.object.shape_key_remove(all=True, apply_mix=True)
keep = body.vertex_groups["body"].index
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="DESELECT")
bpy.ops.object.mode_set(mode="OBJECT")
for v in body.data.vertices:
    v.select = not any(g.group == keep and g.weight > 0.5 for g in v.groups)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.delete(type="VERT")
bpy.ops.object.mode_set(mode="OBJECT")
for m in list(body.modifiers):
    if m.type == "MASK":
        body.modifiers.remove(m)

# only bone weights stay; at most 4 bones per vertex, summing to 1
bones = {b.name for b in rig.data.bones}
for g in list(body.vertex_groups):
    if g.name not in bones:
        body.vertex_groups.remove(g)


def smoothstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def add_twist_bones():
    """Adds the TWIST bones in edit mode; returns (twist, parent, parent head, parent tail, ramp, end) per bone."""
    for o in bpy.context.selected_objects:
        o.select_set(False)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    made = []
    for side in ("l", "r"):
        for name, parent, h, t, ramp, end in TWIST:
            p = eb[parent.format(s=side)]
            b = eb.new(name.format(s=side))
            b.head = p.head.lerp(p.tail, h)
            b.tail = p.head.lerp(p.tail, t)
            b.roll = p.roll
            b.parent = p
            b.use_connect = False
            b.use_deform = True
            made.append((b.name, p.name, p.head.copy(), p.tail.copy(), ramp, end))
    bpy.ops.object.mode_set(mode="OBJECT")
    return made


def split_twist_weights(made):
    """Moves part of each limb bone's skin to its twist bone: more toward the twist bone's end of the limb."""
    to_arm = rig.matrix_world.inverted() @ body.matrix_world
    for twist, parent, head, tail, (a, b), end in made:
        pg = body.vertex_groups[parent]
        tg = body.vertex_groups.new(name=twist)
        axis = tail - head
        moved = 0
        for v in body.data.vertices:
            w = next((g.weight for g in v.groups if g.group == pg.index), 0.0)
            if w <= 0.0:
                continue
            x = (to_arm @ v.co - head).dot(axis) / axis.length_squared
            s = smoothstep(a, b, x) if end == "tail" else 1.0 - smoothstep(a, b, x)
            if s <= 0.0:
                continue
            pg.add([v.index], w * (1.0 - s), "REPLACE")
            tg.add([v.index], w * s, "REPLACE")
            moved += 1
        log(f"twist {twist}: {moved} verts share {parent}'s skin")


def add_twist_preview_constraints(made):
    """Blender-only drivers so the twist shows in the preview (FBX ignores constraints; Unity drives these itself)."""
    for twist, parent, *_ in made:
        kind = parent.rsplit("_", 1)[0]
        side = parent.rsplit("_", 1)[1]
        follow = TWIST_FOLLOW[kind]
        c = rig.pose.bones[twist].constraints.new("COPY_ROTATION")
        c.name = "TwistFollow"
        c.target = rig
        c.subtarget = f"hand_{side}" if kind == "lowerarm" else parent
        c.use_x = c.use_z = False
        c.use_y = True
        c.invert_y = follow < 0
        c.target_space = c.owner_space = "LOCAL"
        c.mix_mode = "ADD"
        c.influence = abs(follow)


twist_made = add_twist_bones()
split_twist_weights(twist_made)
add_twist_preview_constraints(twist_made)
bpy.context.view_layer.objects.active = body
for o in bpy.context.selected_objects:
    o.select_set(False)
body.select_set(True)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=MAX_INFLUENCES)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.ops.object.vertex_group_clean(group_select_mode="ALL", limit=0.001)

tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
log(f"body: {len(body.data.vertices)} verts, {tris} tris, height {body.dimensions.z:.2f} m, rig {len(rig.data.bones)} bones")

os.makedirs(OUT_DIR, exist_ok=True)
for o in bpy.context.selected_objects:
    o.select_set(False)
body.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"ARMATURE", "MESH"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                         add_leaf_bones=False, armature_nodetype="NULL", mesh_smooth_type="FACE", use_mesh_modifiers=False,
                         use_armature_deform_only=True, path_mode="STRIP", bake_anim=False)
log("exported", FBX)
bpy.ops.wm.save_as_mainfile(filepath=BLEND)
log("saved", BLEND)
