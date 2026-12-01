"""Calms the player's shoulders (HavenSurvivor, 2026-11-26): the collar and the trapezius (the slope from the neck out
to the shoulder joint) came from Meshy weighted ~75% to the collarbone bones, so whenever a clip lifts a collarbone
(every gun hold does) the jacket round the neck rose with it and the character looked shrugged, head sunk in.

    blender -b --factory-startup -P Blender/shoulder_weights_fix.py -- [--export]
    or inside Blender: exec(...); fix_shoulders(mesh_obj, rig_obj)

Inside the shoulder joint (toward the neck) and from a little below the joint upward, the Left/RightShoulder weight
fades over to UpperChest (the collarbones' parent): none moved at the joint, up to SHARE of it by INNER metres toward
the neck. The deltoid and the arm pit (at and outside the joint) are untouched, so the arm still lifts its sleeve.
--export re-exports HavenSurvivor.fbx with the settings of the earlier body weight fixes (butt_weights_fix.py).
"""
import sys

import bpy

FBX = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/Models/2026-11-25_HavenSurvivor_Final/HavenSurvivor.fbx"
INNER = 0.12      # metres from the shoulder joint toward the neck where the full share is moved
SHARE = 0.75      # share of the collarbone weight moved to UpperChest at INNER and beyond
BELOW = 0.04      # metres below the shoulder joint where the move starts (fades in over FADE)
FADE = 0.04
TARGET = "UpperChest"


def smooth(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3 - 2 * t)


def fix_shoulders(mesh, rig, report=False):
    vg = {g.name: g for g in mesh.vertex_groups}
    tgt = vg.get(TARGET)
    if tgt is None: raise RuntimeError("no " + TARGET + " group")
    moved, total = 0, 0.0
    for side, sign in (("Left", 1.0), ("Right", -1.0)):
        g = vg.get(side + "Shoulder")
        if g is None: continue
        joint = rig.matrix_world @ rig.data.bones[side + "UpperArm"].head_local
        centre_x = (rig.matrix_world @ rig.data.bones["Neck"].head_local).x
        for v in mesh.data.vertices:
            p = mesh.matrix_world @ v.co
            if (p.x - centre_x) * sign < 0: continue                 # this side only
            inward = (joint.x - p.x) * sign                          # metres from the joint toward the neck
            if inward <= 0: continue
            up = smooth((p.z - (joint.z - BELOW)) / FADE)
            k = SHARE * smooth(inward / INNER) * up
            if k < 1e-4: continue
            try: w = g.weight(v.index)
            except RuntimeError: continue
            dw = w * k
            if dw < 1e-4: continue
            g.add([v.index], w - dw, "REPLACE")
            try: tw = tgt.weight(v.index)
            except RuntimeError: tw = 0.0
            tgt.add([v.index], tw + dw, "REPLACE")
            moved += 1; total += dw
    if report: print(f"[shoulders] moved collarbone weight to {TARGET} on {moved} vertices (total {total:.1f})")
    return moved


if __name__ == "__main__" and bpy.app.background and "--" in sys.argv:
    argv = sys.argv[sys.argv.index("--") + 1:]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=FBX)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = max((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: len(o.data.vertices))
    fix_shoulders(mesh, rig, report=True)
    if "--export" in argv:
        for o in bpy.data.objects: o.select_set(o in (rig, mesh))
        bpy.context.view_layer.objects.active = rig
        bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"ARMATURE", "MESH"},
                                 add_leaf_bones=False, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                                 bake_space_transform=False, bake_anim=False, path_mode="RELATIVE")
        print("[shoulders] exported", FBX)
