"""Zombie Rush safe-base hall furniture (2026-12-06), built from code in Blender.

Run headless:
    blender -b --factory-startup -P Blender/build_base_interior.py
Exports to Assets/Models/2026-11-15_BaseProps/ (Unity: Zombie Rush/Level/Base Hall Interior places them):
  - ZR_LockerBank.fbx   three steel lockers, 1.2 x 0.5 x 1.9 m, vent slits, handles, a name card each
  - ZR_ArmyCot.fbx      folding army cot with a canvas bed, folded blanket and pillow, 1.95 x 0.72 m
  - ZR_FieldTable.fbx   folding field table 1.5 x 0.75 m, plywood top, steel legs
  - ZR_FieldRadio.fbx   field radio set on the table: case, dials, handset, whip antenna
  - ZR_FoldChair.fbx    folding steel chair
  - ZR_MapBoard.fbx     wall board 1.6 x 1.0 m: plywood frame, pinned map sheets, red pins and string
  - ZR_MedCabinet.fbx   white wall cabinet with a red cross, 0.6 x 0.7 m
Floor props stand on the ground at the origin; wall props (map board, med cabinet) have their back at y = 0 and
their bottom at z = 0. Every prop faces Unity +Z (built facing Blender +Y and turned round before export, since
this export turns Blender +Y into Unity -Z). Material names are the base and city props' ZR_* (mapped in Unity).
"""
import math
import os

import bpy

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/"
OUT = PROJECT + "Assets/Models/2026-11-15_BaseProps/"
TILE = 2.0

MATS = {
    "ZR_GreenMetal": ((0.12, 0.17, 0.12), 0.6, 0.55),
    "ZR_DarkMetal": ((0.06, 0.065, 0.07), 0.8, 0.55),
    "ZR_SteelPlate": ((0.21, 0.22, 0.23), 0.55, 0.55),
    "ZR_Canvas": ((0.17, 0.18, 0.11), 0.0, 0.95),
    "ZR_CanvasDark": ((0.08, 0.09, 0.06), 0.0, 0.95),
    "ZR_ArmyGreen": ((0.09, 0.13, 0.07), 0.4, 0.7),
    "ZR_Plywood": ((0.45, 0.35, 0.22), 0.0, 0.85),
    "ZR_Wood": ((0.27, 0.16, 0.08), 0.0, 0.8),
    "ZR_MedWhite": ((0.8, 0.8, 0.78), 0.1, 0.5),
    "ZR_MedRed": ((0.6, 0.05, 0.04), 0.1, 0.5),
    "ZR_FadedPaint_Cream": ((0.7, 0.66, 0.55), 0.0, 0.9),
    "ZR_SignalRed": ((0.7, 0.05, 0.03), 0.2, 0.5),
    "ZR_Wire": ((0.12, 0.12, 0.12), 0.9, 0.6),
}


def log(*a):
    print("[interior]", *a, flush=True)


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


def box(size, loc, material, bevel=0.0, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True, rotation=True)
    if bevel > 0:
        b = o.modifiers.new("bevel", "BEVEL"); b.width = bevel; b.segments = 2; b.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=b.name)
    o.data.materials.append(mat(material))
    return o


def cyl(r, depth, loc, rot, material, verts=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.data.materials.append(mat(material))
    return o


def tube(a, b, r, material, verts=8):
    """A tube from point a to point b."""
    from mathutils import Vector
    a, b = Vector(a), Vector(b)
    d = b - a
    o = cyl(r, d.length, (a + b) / 2, (0, 0, 0), material, verts)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply(rotation=True)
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
    o.rotation_euler = (0, 0, math.pi)   # face Unity +Z (this export turns Blender +Y into Unity -Z)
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


# ---------------------------------------------------------------- props (front = Blender +Y)

def locker_bank():
    p = []
    w, d, h, n = 0.4, 0.5, 1.9, 3
    for i in range(n):
        x = (i - (n - 1) / 2) * w
        p.append(box((w - 0.01, d, h), (x, 0, h / 2 + 0.06), "ZR_GreenMetal", 0.006))
        door_y = d / 2 + 0.006
        p.append(box((w - 0.05, 0.012, h - 0.08), (x, door_y, h / 2 + 0.06), "ZR_GreenMetal", 0.004))
        for k in range(5):   # vent slits, top and bottom
            for zt in (h - 0.12 - k * 0.035, 0.32 + k * 0.035):
                p.append(box((w * 0.5, 0.008, 0.012), (x, door_y + 0.008, zt), "ZR_DarkMetal"))
        p.append(box((0.025, 0.03, 0.16), (x + w * 0.32, door_y + 0.02, h * 0.55), "ZR_SteelPlate", 0.005))   # handle
        p.append(box((0.11, 0.006, 0.06), (x, door_y + 0.009, h * 0.82), "ZR_FadedPaint_Cream"))           # name card
    p.append(box((n * w + 0.02, d + 0.02, 0.06), (0, 0, 0.03), "ZR_DarkMetal"))   # plinth
    return join(p, "ZR_LockerBank")


def army_cot():
    p = []
    L, W, H = 1.95, 0.72, 0.42
    for sx in (-1, 1):   # side rails along the length (Blender x = length)
        p.append(tube((-L / 2, sx * W / 2, H), (L / 2, sx * W / 2, H), 0.016, "ZR_DarkMetal"))
    for ex in (-1, 1):   # end bars
        p.append(tube((ex * L / 2, -W / 2, H), (ex * L / 2, W / 2, H), 0.016, "ZR_DarkMetal"))
    for lx in (-L / 2 + 0.08, 0, L / 2 - 0.08):   # X legs
        p.append(tube((lx, -W / 2, H), (lx, W / 2, 0.01), 0.013, "ZR_DarkMetal"))
        p.append(tube((lx, W / 2, H), (lx, -W / 2, 0.01), 0.013, "ZR_DarkMetal"))
    p.append(box((L - 0.04, W - 0.03, 0.02), (0, 0, H + 0.005), "ZR_Canvas", 0.01))     # canvas bed
    p.append(box((0.55, W - 0.12, 0.09), (L / 2 - 0.42, 0, H + 0.06), "ZR_CanvasDark", 0.03))   # folded blanket
    p.append(box((0.3, 0.45, 0.09), (-L / 2 + 0.22, 0, H + 0.06), "ZR_Canvas", 0.04))    # pillow
    return join(p, "ZR_ArmyCot")


def field_table():
    p = []
    L, W, H = 1.5, 0.75, 0.76
    p.append(box((L, W, 0.03), (0, 0, H - 0.015), "ZR_Plywood", 0.006))
    p.append(box((L - 0.06, W - 0.06, 0.05), (0, 0, H - 0.05), "ZR_DarkMetal"))   # apron
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(tube((sx * (L / 2 - 0.08), sy * (W / 2 - 0.06), H - 0.06), (sx * (L / 2 - 0.05), sy * (W / 2 - 0.04), 0.0), 0.016, "ZR_DarkMetal"))
        p.append(tube((sx * (L / 2 - 0.07), -W / 2 + 0.06, 0.15), (sx * (L / 2 - 0.07), W / 2 - 0.06, 0.15), 0.01, "ZR_DarkMetal"))
    return join(p, "ZR_FieldTable")


def field_radio():
    p = []
    p.append(box((0.42, 0.26, 0.24), (0, 0, 0.12), "ZR_ArmyGreen", 0.012))
    p.append(box((0.36, 0.01, 0.17), (0, 0.13, 0.13), "ZR_DarkMetal", 0.004))   # face panel
    for i, x in enumerate((-0.12, -0.04, 0.04)):
        p.append(cyl(0.018, 0.025, (x, 0.145, 0.17), (math.pi / 2, 0, 0), "ZR_SteelPlate", 12))   # dials
    p.append(box((0.09, 0.008, 0.05), (0.12, 0.137, 0.17), "ZR_FadedPaint_Cream"))   # dial window
    p.append(box((0.05, 0.012, 0.012), (0.12, 0.142, 0.08), "ZR_SignalRed"))         # power light
    p.append(box((0.07, 0.05, 0.16), (0.27, 0.0, 0.05), "ZR_DarkMetal", 0.015))    # handset lying beside
    p.append(cyl(0.006, 0.9, (-0.17, -0.08, 0.24 + 0.45), (0, 0, 0), "ZR_Wire", 6))  # whip antenna
    p.append(cyl(0.02, 0.04, (-0.17, -0.08, 0.26), (0, 0, 0), "ZR_DarkMetal", 10))
    for sx in (-1, 1):   # carry handles
        p.append(tube((sx * 0.21, -0.06, 0.2), (sx * 0.21, 0.06, 0.2), 0.008, "ZR_DarkMetal"))
    return join(p, "ZR_FieldRadio")


def fold_chair():
    p = []
    s, h = 0.42, 0.45
    p.append(box((s, s, 0.025), (0, 0, h), "ZR_Plywood", 0.005))
    p.append(box((s, 0.02, 0.22), (0, -s / 2 - 0.01, h + 0.32), "ZR_Plywood", 0.005))   # back rest
    for sx in (-1, 1):
        p.append(tube((sx * s / 2, -s / 2 - 0.02, 0.0), (sx * s / 2, -s / 2 - 0.02, h + 0.45), 0.012, "ZR_DarkMetal"))
        p.append(tube((sx * s / 2, s / 2, 0.0), (sx * s / 2, -s / 2 + 0.02, h), 0.012, "ZR_DarkMetal"))
    return join(p, "ZR_FoldChair")


def map_board():
    p = []
    W, H, D = 1.6, 1.0, 0.04
    p.append(box((W, D, H), (0, D / 2, H / 2), "ZR_Wood", 0.008))                    # frame
    p.append(box((W - 0.08, 0.01, H - 0.08), (0, D + 0.003, H / 2), "ZR_Plywood"))   # board face
    sheets = [(-0.45, 0.6, 0.55, 0.4), (0.15, 0.55, 0.6, 0.45), (-0.5, 0.2, 0.4, 0.28), (0.45, 0.22, 0.35, 0.3), (0.0, 0.18, 0.3, 0.22)]
    for i, (x, z, sw, sh) in enumerate(sheets):
        p.append(box((sw, 0.004, sh), (x, D + 0.01 + i * 0.001, z), "ZR_FadedPaint_Cream"))
        p.append(cyl(0.012, 0.02, (x, D + 0.02 + i * 0.001, z + sh / 2 - 0.03), (math.pi / 2, 0, 0), "ZR_SignalRed", 8))
    # red string between pins of the big map
    pins = [(-0.62, 0.7), (-0.3, 0.52), (0.05, 0.68), (0.32, 0.45)]
    for a, b in zip(pins, pins[1:]):
        p.append(tube((a[0], D + 0.022, a[1]), (b[0], D + 0.022, b[1]), 0.003, "ZR_SignalRed", 5))
    for x, z in pins:
        p.append(cyl(0.011, 0.02, (x, D + 0.024, z), (math.pi / 2, 0, 0), "ZR_SignalRed", 8))
    # a red cross mark and grid lines on the big map
    for k in range(4):
        p.append(box((0.5, 0.002, 0.004), (-0.45, D + 0.014, 0.45 + k * 0.1), "ZR_DarkMetal"))
        p.append(box((0.004, 0.002, 0.36), (-0.65 + k * 0.13, D + 0.014, 0.6), "ZR_DarkMetal"))
    for ang in (45, -45):
        p.append(box((0.08, 0.003, 0.012), (0.2, D + 0.016, 0.62), "ZR_SignalRed", rot=(0, math.radians(ang), 0)))
    return join(p, "ZR_MapBoard")


def med_cabinet():
    p = []
    W, H, D = 0.6, 0.7, 0.2
    p.append(box((W, D, H), (0, D / 2, H / 2), "ZR_MedWhite", 0.01))
    p.append(box((W - 0.04, 0.012, H - 0.04), (0, D + 0.006, H / 2), "ZR_MedWhite", 0.004))   # door
    p.append(box((0.24, 0.006, 0.07), (0, D + 0.014, H * 0.55), "ZR_MedRed"))
    p.append(box((0.07, 0.006, 0.24), (0, D + 0.014, H * 0.55), "ZR_MedRed"))
    p.append(box((0.02, 0.03, 0.1), (W / 2 - 0.06, D + 0.02, H * 0.5), "ZR_SteelPlate", 0.004))   # latch
    return join(p, "ZR_MedCabinet")


def main():
    os.makedirs(OUT, exist_ok=True)
    for fn, name in ((locker_bank, "ZR_LockerBank"), (army_cot, "ZR_ArmyCot"), (field_table, "ZR_FieldTable"),
                     (field_radio, "ZR_FieldRadio"), (fold_chair, "ZR_FoldChair"), (map_board, "ZR_MapBoard"),
                     (med_cabinet, "ZR_MedCabinet")):
        reset()
        export(fn(), name)


main()
