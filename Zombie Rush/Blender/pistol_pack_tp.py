"""Third-person pistol = the first-person pack pistol: puts the pack gun's meshes on our Pistol_Rig, so both views show
the same gun and both use the same two materials (FP2_GunFrame, FP2_GunSlide), and gun skins swap the same way.

Run (from the project folder):
  blender -b Blender/Gun_Pistol.blend -P Blender/pistol_pack_tp.py -- [--check] [--save] [--export]

  --check   only measure: the pack grip against our grip (HandR) and the old gun's outline; nothing written
  --save    saves Blender/Gun_Pistol.blend with the new meshes (the clips, rig and preview body stay)
  --export  writes Assets/Models/2026-11-09_Guns/Pistol/Pistol.fbx (rig + clips Idle/Fire/Reload/Draw + new meshes)

Where the pack gun goes: exactly where Blender/fp_pistol2_build.py lines our rig up with it in first person (our
Muzzle on the pack muzzle, Pistol_Rig at the 1.25 import scale), so the hidden camera gun and the arms' gun still match.
Parts by the pack's own skin weights: Weapon_55 + Shot_52 -> Gun bone, Slide_53 -> Slide, Mag_51 -> Mag.
Mesh objects are named <Part>_PackFrame / <Part>_PackSlide; GunSetupTools gives them the FP_Pistol_Own materials.
The old Meshy pistol meshes (Pistol, Slide, Magazine, MagBody) are removed.
After --export: rerun the grips (Blender/swap_gun.py into Grip_Pistol.blend, grip_pistol.py, grip_pistol_seated.py)
if --check shows the grip moved, then the Unity "guns" marker.
"""
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
PACK = os.path.join(HERE, "FP_Pistol2_Source.blend")
OUT = os.path.join(PROJECT, "Assets", "Models", "2026-11-09_Guns", "Pistol", "Pistol.fbx")
GUN_SCALE = 1.25                      # Pistol.fbx import scale in Unity (as fp_pistol2_build.py)
PACK_SCALE = 0.76                     # pack units -> metres (fp_pistol2_build.py SCALE)
PACK_PARTS = {"Object_70": "PackFrame", "Object_71": "PackSlide"}
BONE_OF = {"Weapon_55": "Gun", "Shot_52": "Gun", "Slide_53": "Slide", "Mag_51": "Mag"}
OBJ_NAME = {"Gun": "Pistol", "Slide": "Slide", "Mag": "Magazine"}
OLD = ("Pistol", "Slide", "Magazine", "MagBody")
GUN_CLIPS = ("Idle", "Fire", "Reload", "Draw")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
CHECK, SAVE, EXPORT = "--check" in argv, "--save" in argv, "--export" in argv
def log(*a): print("[packtp]", *a, flush=True)

sc = bpy.context.scene
prig = bpy.data.objects["Pistol_Rig"]
if prig.animation_data: prig.animation_data.action = None
for pb in prig.pose.bones: pb.matrix_basis = Matrix()
bpy.context.view_layer.update()
mz = prig.data.bones["Muzzle"].head_local.copy()

# ------------------------------------------------------------------ the pack, as fp_pistol2_build.py sees it (Idle, first frame)
before_obj, before_act = set(bpy.data.objects), set(bpy.data.actions)
with bpy.data.libraries.load(PACK, link=False) as (src, dst):
    dst.objects = list(src.objects)                    # the whole hierarchy, so the armature keeps its parents' transforms
for o in dst.objects:
    if o is not None and o.name not in sc.collection.objects: sc.collection.objects.link(o)
new_objs = [o for o in bpy.data.objects if o not in before_obj]
new_acts = [a for a in bpy.data.actions if a not in before_act]
parm = next(o for o in new_objs if o.type == "ARMATURE")
idle = next(a for a in new_acts if a.name.split(".")[0] == "Idle")
parm.animation_data.action = idle
sc.frame_set(0)
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
W = parm.matrix_world @ parm.pose.bones["Weapon_55"].matrix
Wr = W.to_3x3().normalized()
fwd, up = (Wr @ Vector((0, 0, 1))).normalized(), (Wr @ Vector((0, 1, 0))).normalized()
up = (up - fwd * up.dot(fwd)).normalized()
right = fwd.cross(up)

meshes = {}
for name, tag in PACK_PARTS.items():
    o = next(x for x in new_objs if x.name.split(".")[0] == name)
    e = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(e, preserve_all_data_layers=True, depsgraph=dg)
    me.transform(o.matrix_world)
    gi = {g.index: g.name for g in o.vertex_groups}
    owner = [BONE_OF.get(gi[max(v.groups, key=lambda g: g.weight).group], "Gun") if v.groups else "Gun" for v in o.data.vertices]
    meshes[tag] = (me, owner, o.data.materials[0].name)
slide_pts = [meshes["PackSlide"][0].vertices[i].co.copy() for i, b in enumerate(meshes["PackSlide"][1]) if b == "Slide"]
front = max(p.dot(fwd) for p in slide_pts)
muzzle = sum((p for p in slide_pts if p.dot(fwd) > front - 0.004), Vector())
muzzle /= sum(1 for p in slide_pts if p.dot(fwd) > front - 0.004)

Rg = Matrix((-right, -fwd, up)).transposed()          # rig axes: -X right, -Y muzzle, +Z top
K = GUN_SCALE / PACK_SCALE                            # the first-person file shrinks the pack by PACK_SCALE first
M = Matrix.Translation(muzzle - Rg @ (K * mz)) @ Rg.to_4x4() @ Matrix.Scale(K, 4)
to_rig = M.inverted()                                 # pack world -> Pistol_Rig armature space

# ------------------------------------------------------------------ split into (part, material) objects in rig space
pieces = {}
for tag, (me, owner, _mat) in meshes.items():
    me.transform(to_rig)
    for part in ("Gun", "Slide", "Mag"):
        bm = bmesh.new(); bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        drop = [f for f in bm.faces if max(set(owner[v.index] for v in f.verts), key=[owner[v.index] for v in f.verts].count) != part]
        bmesh.ops.delete(bm, geom=drop, context="FACES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        if bm.verts.layers.deform.active is not None: bm.verts.layers.deform.remove(bm.verts.layers.deform.active)
        if len(bm.faces) == 0: bm.free(); continue
        m2 = bpy.data.meshes.new(f"{OBJ_NAME[part]}_{tag}")
        bm.to_mesh(m2); bm.free()
        pieces[(part, tag)] = m2
        log(f"{OBJ_NAME[part]}_{tag}: {len(m2.polygons)} faces")


def rig_pts(m):
    return np.array([v.co[:] for v in m.vertices])


# ------------------------------------------------------------------ check: grip and outline against the old gun
old_gun = bpy.data.objects.get("Pistol")
inv_prig = prig.matrix_world.inverted()


def outline(pts, label):
    lo, hi = pts.min(0), pts.max(0)
    g = []
    for z in (0.0, -0.025, -0.05, -0.075):                # grip slices from HandR's height (rig z = 0) down
        band = pts[(np.abs(pts[:, 2] - z) < 0.006) & (pts[:, 1] > -0.06)]   # behind the trigger guard
        if len(band):
            g.append(f"z{z:+.3f}: back {band[:, 1].max():+.3f} front {band[:, 1].min():+.3f} wide {band[:, 0].max() - band[:, 0].min():.3f}")
    g = " | ".join(g)
    log(f"{label}: x {lo[0]:+.3f}..{hi[0]:+.3f}  y {lo[1]:+.3f}..{hi[1]:+.3f}  z {lo[2]:+.3f}..{hi[2]:+.3f}  | {g}")


pack_all = np.vstack([rig_pts(m) for m in pieces.values()])
outline(pack_all, "pack gun (rig space)")
if old_gun is not None:
    olds = [bpy.data.objects[n] for n in OLD if n in bpy.data.objects]
    old_all = np.vstack([np.array([(inv_prig @ o.matrix_world @ v.co)[:] for v in o.data.vertices]) for o in olds])
    outline(old_all, "old gun  (rig space)")
log("Pistol_Rig matrix_world", [tuple(round(x, 3) for x in r) for r in prig.matrix_world])
log(f"muzzle bone at rig {tuple(round(x, 4) for x in mz)}; HandR at rig origin")

# the pack's own objects are not needed any more
for o in new_objs: bpy.data.objects.remove(o, do_unlink=True)
for a in new_acts: bpy.data.actions.remove(a)
for tag, (me, _o, _m) in meshes.items(): bpy.data.meshes.remove(me)
if CHECK:
    log("check only: nothing written"); raise SystemExit(0)

# ------------------------------------------------------------------ swap: remove the old meshes, parent the new ones
for n in OLD:
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
mats = {}
for (part, tag), m2 in pieces.items():
    mname = "FP2_GunFrame" if tag == "PackFrame" else "FP2_GunSlide"
    mats.setdefault(mname, bpy.data.materials.get(mname) or bpy.data.materials.new(mname))
    m2.materials.clear(); m2.materials.append(mats[mname])
    ob = bpy.data.objects.new(f"{OBJ_NAME[part]}_{tag}", m2); sc.collection.objects.link(ob)
    ob.matrix_world = prig.matrix_world                  # mesh already in rig space
    bpy.context.view_layer.update()
    mw = ob.matrix_world.copy()
    ob.parent = prig; ob.parent_type = "BONE"; ob.parent_bone = part
    bpy.context.view_layer.update(); ob.matrix_world = mw
bpy.context.view_layer.update()
log("swapped:", sorted(o.name for o in bpy.data.objects if o.parent == prig))
try:
    bpy.data.orphans_purge(do_recursive=True)
except Exception as e:
    log("purge skipped:", e)
if SAVE:
    bpy.ops.wm.save_mainfile(); log("saved", bpy.data.filepath)

if EXPORT:
    # only the gun goes in the file: its rig, its meshes and its four clips (the preview body and its Body_* clips stay out)
    keep = [prig] + [o for o in bpy.data.objects if o.parent == prig and o.type == "MESH"]
    for a in list(bpy.data.actions):
        if a.name not in GUN_CLIPS: bpy.data.actions.remove(a)
    root_at = prig.location.copy(); prig.location = (0, 0, 0)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in keep: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = prig
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=False, add_leaf_bones=False, armature_nodetype="NULL", mesh_smooth_type="FACE",
                             use_mesh_modifiers=False, path_mode="STRIP", bake_anim=True, bake_anim_use_all_actions=True,
                             bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0)
    log("exported", OUT, "clips", sorted(a.name for a in bpy.data.actions))
