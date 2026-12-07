"""Zombie Rush wall gun racks for the safe base hall (2026-12-06), built from code in Blender.

Run inside Blender (live, via MCP) or headless:
    blender -b --factory-startup -P Blender/build_gun_racks.py
Exports to Assets/Models/2026-11-15_BaseProps/:
  - ZR_GunRack.fbx      wall rack, 1.5 x 1.25 m: steel frame, louvred steel panel, a header plate, four rows of
                        rubber-coated hook pairs (a gun lies across each pair). Back on the wall at y = 0, sticks out
                        into the room along Unity +Z (built along Blender +Y, turned round before export), bottom at
                        z = 0, centred on x.
  - ZR_RackLock.fbx     locking bar across the rack's front with a padlock in the middle (shown while the rack's gun
                        is not open yet this match). Same origin as the rack.
  - ZR_GrenadeShelf.fbx small wall shelf on two brackets with an open army crate; the grenades are placed in Unity.
                        Back at y = 0, shelf top at z = SHELF_TOP.
Material names are the base props' (ZR_*), so Unity maps them to the same materials.
"""
import math
import os

import bpy
from mathutils import Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/"
OUT = PROJECT + "Assets/Models/2026-11-15_BaseProps/"
TILE = 2.0

RACK_W, RACK_H, RACK_D = 1.5, 1.25, 0.05
HOOK_ROWS = (0.22, 0.50, 0.78, 1.06)   # heights of the hook pairs (a gun on each)
HOOK_X = 0.42                          # hooks this far either side of the middle
HOOK_OUT = 0.11                        # how far a hook sticks out from the panel
SHELF_TOP = 0.0

MATS = {
    "ZR_DarkMetal": ((0.06, 0.065, 0.07), 0.8, 0.55),
    "ZR_SteelPlate": ((0.21, 0.22, 0.23), 0.55, 0.55),
    "ZR_ArmyGreen": ((0.09, 0.13, 0.07), 0.4, 0.7),
    "ZR_Rust": ((0.24, 0.11, 0.05), 0.6, 0.9),
    "ZR_Wire": ((0.12, 0.12, 0.12), 0.9, 0.6),
    "ZR_Wood": ((0.27, 0.16, 0.08), 0.0, 0.8),
}


def log(*a):
    print("[racks]", *a, flush=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"


def mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    col, metal, rough = MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*col, 1)
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*col, 1)
    return m


def box(name, size, loc, material, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    if bevel > 0:
        b = o.modifiers.new("bevel", "BEVEL"); b.width = bevel; b.segments = 2; b.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=b.name)
    o.data.materials.append(mat(material))
    return o


def cyl(name, r, depth, loc, rot, material, verts=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat(material))
    return o


def torus(name, R, r, loc, rot, material):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=16, minor_segments=6, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(mat(material))
    return o


def join(objs, name):
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    # built sticking out along +Y; this export turns Blender +Y into Unity -Z, so turn it round to stick out
    # along Unity +Z (into the room)
    o.rotation_euler = (0, 0, math.pi)
    bpy.ops.object.transform_apply(rotation=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0003)
    bpy.ops.uv.cube_project(cube_size=TILE, correct_aspect=True)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    return o


def export(o, name):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=OUT + name + ".fbx", use_selection=True, object_types={"MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, path_mode="STRIP",
                             embed_textures=False, add_leaf_bones=False, bake_anim=False)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    log(name, "tris", tris, "size", tuple(round(x, 3) for x in o.dimensions))


def gun_rack():
    parts = []
    t = 0.05   # frame tube
    y = RACK_D / 2
    # frame: two uprights, top and bottom rails
    for sx in (-1, 1):
        parts.append(box("Upright", (t, RACK_D, RACK_H), (sx * (RACK_W - t) / 2, y, RACK_H / 2), "ZR_DarkMetal", 0.008))
    for z in (t / 2, RACK_H - t / 2):
        parts.append(box("Rail", (RACK_W, RACK_D, t), (0, y, z), "ZR_DarkMetal", 0.008))
    # louvred steel panel: slats with small gaps, set a little back in the frame
    inner_w, inner_h = RACK_W - 2 * t, RACK_H - 2 * t - 0.14
    n = 9
    pitch = inner_h / n
    for i in range(n):
        z = t + pitch * (i + 0.5)
        parts.append(box("Slat", (inner_w, 0.012, pitch * 0.82), (0, 0.012, z), "ZR_SteelPlate", 0.003))
    # header plate across the top (the gun's name strip)
    parts.append(box("Header", (inner_w, 0.03, 0.12), (0, 0.03, RACK_H - t - 0.07), "ZR_DarkMetal", 0.006))
    for sx in (-1, 1):
        parts.append(cyl("Bolt", 0.012, 0.01, (sx * (inner_w / 2 - 0.04), 0.05, RACK_H - t - 0.07), (math.pi / 2, 0, 0), "ZR_Wire", 8))
    # hook pairs: an arm out from the panel and an upturned lip, rubber coated
    for z in HOOK_ROWS:
        for sx in (-1, 1):
            x = sx * HOOK_X
            parts.append(box("HookPlate", (0.05, 0.012, 0.07), (x, 0.03, z), "ZR_DarkMetal", 0.003))
            parts.append(cyl("HookArm", 0.011, HOOK_OUT, (x, 0.03 + HOOK_OUT / 2, z), (math.pi / 2, 0, 0), "ZR_ArmyGreen", 10))
            parts.append(cyl("HookLip", 0.011, 0.045, (x, 0.03 + HOOK_OUT, z + 0.02), (0, 0, 0), "ZR_ArmyGreen", 10))
    return join(parts, "ZR_GunRack")


def rack_lock():
    parts = []
    bar_y = 0.03 + HOOK_OUT + 0.025   # just in front of the hooks' lips
    bar_z = (HOOK_ROWS[1] + HOOK_ROWS[2]) / 2
    # end brackets on the frame and the bar across
    for sx in (-1, 1):
        x = sx * (RACK_W / 2 - 0.05)
        parts.append(box("Bracket", (0.06, bar_y, 0.08), (x, bar_y / 2, bar_z), "ZR_DarkMetal", 0.006))
    parts.append(cyl("Bar", 0.016, RACK_W - 0.06, (0, bar_y, bar_z), (0, math.pi / 2, 0), "ZR_SteelPlate", 12))
    # a second bar lower down: the guns can't be lifted off
    low_z = (HOOK_ROWS[0] + HOOK_ROWS[1]) / 2 - 0.05
    for sx in (-1, 1):
        x = sx * (RACK_W / 2 - 0.05)
        parts.append(box("Bracket", (0.06, bar_y, 0.08), (x, bar_y / 2, low_z), "ZR_DarkMetal", 0.006))
    parts.append(cyl("Bar", 0.016, RACK_W - 0.06, (0, bar_y, low_z), (0, math.pi / 2, 0), "ZR_SteelPlate", 12))
    # chain link down from the top bar to the padlock in the middle
    for i in range(3):
        rot = (0, 0, 0) if i % 2 == 0 else (0, math.pi / 2, 0)
        parts.append(torus("Link", 0.02, 0.005, (0, bar_y + 0.012, bar_z - 0.03 - i * 0.032), (math.pi / 2, 0, 0) if i % 2 == 0 else (0, 0, math.pi / 2), "ZR_Wire"))
    lock_z = bar_z - 0.16
    parts.append(box("LockBody", (0.085, 0.035, 0.075), (0, bar_y + 0.015, lock_z), "ZR_Rust", 0.01))
    parts.append(torus("Shackle", 0.028, 0.007, (0, bar_y + 0.015, lock_z + 0.045), (math.pi / 2, 0, 0), "ZR_Wire"))
    parts.append(cyl("Keyhole", 0.008, 0.004, (0, bar_y + 0.034, lock_z - 0.01), (math.pi / 2, 0, 0), "ZR_DarkMetal", 8))
    return join(parts, "ZR_RackLock")


def grenade_shelf():
    parts = []
    w, d = 0.62, 0.30
    parts.append(box("Shelf", (w, d, 0.03), (0, d / 2, SHELF_TOP - 0.015), "ZR_Wood", 0.004))
    parts.append(box("BackPlate", (w, 0.012, 0.12), (0, 0.006, SHELF_TOP - 0.07), "ZR_DarkMetal", 0.003))
    for sx in (-1, 1):
        x = sx * (w / 2 - 0.06)
        # an L bracket with a diagonal brace
        parts.append(box("BracketV", (0.025, 0.012, 0.22), (x, 0.006, SHELF_TOP - 0.13), "ZR_DarkMetal"))
        parts.append(box("BracketH", (0.025, d * 0.85, 0.012), (x, d * 0.43, SHELF_TOP - 0.036), "ZR_DarkMetal"))
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, d * 0.3, SHELF_TOP - 0.12))
        br = bpy.context.active_object
        br.scale = (0.02, 0.3, 0.012)
        br.rotation_euler = (math.radians(-38), 0, 0)
        bpy.ops.object.transform_apply(scale=True, rotation=True)
        br.data.materials.append(mat("ZR_DarkMetal"))
        parts.append(br)
    # open army crate on the shelf: floor and four walls, rope handles
    cw, cd, ch, wt = 0.46, 0.22, 0.11, 0.015
    cy = d / 2 + 0.01
    parts.append(box("CrateFloor", (cw, cd, wt), (0, cy, SHELF_TOP + wt / 2), "ZR_ArmyGreen", 0.003))
    for sx in (-1, 1):
        parts.append(box("CrateEnd", (wt, cd, ch), (sx * (cw - wt) / 2, cy, SHELF_TOP + ch / 2), "ZR_ArmyGreen", 0.003))
        parts.append(torus("Handle", 0.03, 0.005, (sx * (cw / 2 + 0.006), cy, SHELF_TOP + ch * 0.6), (0, math.pi / 2, 0), "ZR_Wire"))
    for sy in (-1, 1):
        parts.append(box("CrateSide", (cw, wt, ch), (0, cy + sy * (cd - wt) / 2, SHELF_TOP + ch / 2), "ZR_ArmyGreen", 0.003))
    # a divider down the middle of the crate
    parts.append(box("Divider", (wt * 0.6, cd - 2 * wt, ch * 0.7), (0, cy, SHELF_TOP + ch * 0.35), "ZR_ArmyGreen"))
    return join(parts, "ZR_GrenadeShelf")


def main():
    os.makedirs(OUT, exist_ok=True)
    reset()
    export(gun_rack(), "ZR_GunRack")
    reset()
    export(rack_lock(), "ZR_RackLock")
    reset()
    export(grenade_shelf(), "ZR_GrenadeShelf")


main()
