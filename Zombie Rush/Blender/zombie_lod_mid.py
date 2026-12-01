"""Middle-distance model for a rigged zombie: a half-detail copy of its mesh on the same skeleton.

Run:  blender -b Blender/<Name>_Rig.blend -P Blender/zombie_lod_mid.py -- <Name> [compare_dir]
Writes <Name>_LODMid.fbx next to <Name>.fbx (in the zombie's *_<Name>_Final folder). The share of triangles
kept comes from Assets/Resources/ZombieRush/PerformanceConfig.asset (zombieMidLodRatio). Same export
settings as zombie_anim.py, no clips. Never saves the .blend.
With compare_dir it renders the full and the cut-down mesh side by side with the zombie's own albedo
texture (front, back, close-up of the head) into <compare_dir>/<Name>_LODMid_Compare.png, to check the
shape and the texture held up.
"""
import math
import os
import re
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
NAME = args[0]
COMPARE = args[1] if len(args) > 1 else None
HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)

_cfg = open(os.path.join(PROJECT, "Assets", "Resources", "ZombieRush", "PerformanceConfig.asset"), encoding="utf-8").read()
_m = re.search(r"^\s*zombieMidLodRatio:\s*([0-9.]+)", _cfg, re.M)
if not _m:
    sys.exit("ZR_LODMID FAILED: zombieMidLodRatio missing from PerformanceConfig.asset")
RATIO = float(_m.group(1))

_models = os.path.join(PROJECT, "Assets", "Models")
_found = sorted(d for d in os.listdir(_models) if d.endswith(f"_{NAME}_Final") and os.path.isdir(os.path.join(_models, d)))
if not _found:
    sys.exit(f"ZR_LODMID FAILED: no *_{NAME}_Final folder")
OUT_DIR = os.path.join(_models, _found[-1])

arm = bpy.data.objects[f"{NAME}_Rig"]
mesh = bpy.data.objects[f"{NAME}_Mesh"]

# rest pose, no action (the mesh is exported in its bind pose)
if arm.animation_data:
    arm.animation_data.action = None
for pb in arm.pose.bones:
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = (1, 0, 0, 0)
    pb.location = (0, 0, 0)


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def export(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"ARMATURE", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=False, add_leaf_bones=False, armature_nodetype="NULL",
                             mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="STRIP",
                             bake_anim=False)


mid = mesh.copy(); mid.data = mesh.data.copy(); mid.name = f"{NAME}_LODMid"
bpy.context.scene.collection.objects.link(mid)
dec = mid.modifiers.new("lodmid", "DECIMATE")
dec.decimate_type = "COLLAPSE"
dec.ratio = RATIO
dec.use_collapse_triangulate = False
bpy.context.view_layer.objects.active = mid
bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
bpy.ops.object.modifier_apply(modifier=dec.name)

full_t, mid_t = tris(mesh), tris(mid)
missing_groups = [vg.name for vg in mesh.vertex_groups if vg.name not in mid.vertex_groups]
uv_ok = len(mid.data.uv_layers) == len(mesh.data.uv_layers) and len(mid.data.uv_layers) > 0
export(os.path.join(OUT_DIR, f"{NAME}_LODMid.fbx"), [arm, mid])
print(f"ZR_LODMID {NAME}: {full_t} -> {mid_t} triangles (ratio {RATIO}), uv layers kept {uv_ok}, "
      f"vertex groups lost {len(missing_groups)}, exported {NAME}_LODMid.fbx to {OUT_DIR}")

if COMPARE:
    import numpy as np
    os.makedirs(COMPARE, exist_ok=True)
    albedo = os.path.join(OUT_DIR, f"{NAME}_Albedo_Tuned.png")
    if not os.path.exists(albedo):
        albedo = os.path.join(OUT_DIR, f"{NAME}_Albedo.png")
    img = bpy.data.images.load(albedo)
    mat = bpy.data.materials.new("compare_albedo"); mat.use_nodes = True
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    mat.node_tree.nodes.active = tex
    for o in (mesh, mid):
        o.data.materials.clear(); o.data.materials.append(mat)

    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    W, H = 360, 480
    sc.render.resolution_x, sc.render.resolution_y = W, H
    sc.render.film_transparent = False
    cam = bpy.data.objects.new("cmpcam", bpy.data.cameras.new("cmpcam"))
    sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"

    zs = [(mesh.matrix_world @ v.co).z for v in mesh.data.vertices]
    lo, hi = min(zs), max(zs)
    height = hi - lo
    shots = [  # (name, camera yaw degrees, ortho size, centre height share)
        ("front", 0, height * 1.1, 0.5),
        ("back", 180, height * 1.1, 0.5),
        ("head", 0, height * 0.3, 0.88),
    ]
    tile_path = os.path.join(COMPARE, "_tile.png")

    def shot(obj, yaw, size, share):
        for o in (mesh, mid):
            o.hide_render = o is not obj
        cz = lo + height * share
        r = math.radians(yaw)
        cam.location = (math.sin(r) * -8, math.cos(r) * -8, cz)
        cam.rotation_euler = (math.radians(90), 0, r)
        cam.data.ortho_scale = size
        sc.render.filepath = tile_path
        bpy.ops.render.render(write_still=True)
        im = bpy.data.images.load(tile_path)
        px = np.array(im.pixels[:], np.float32).reshape(H, W, 4)
        bpy.data.images.remove(im)
        return px

    rows = []
    for name, yaw, size, share in shots:
        rows.append(np.concatenate([shot(mesh, yaw, size, share), shot(mid, yaw, size, share)], axis=1))
    sheet = np.concatenate(rows[::-1], axis=0)   # image rows are bottom-up: first shot ends on top
    out = bpy.data.images.new("cmp", sheet.shape[1], sheet.shape[0], alpha=True)
    out.pixels.foreach_set(sheet.ravel())
    out.filepath_raw = os.path.join(COMPARE, f"{NAME}_LODMid_Compare.png")
    out.file_format = "PNG"
    out.save()
    os.remove(tile_path)
    print(f"ZR_LODMID compare sheet {out.filepath_raw} (left full {full_t}, right mid {mid_t})")
