"""Bakes the pattern masks the gun skins are painted from, on each gun's own UVs.

Run (from the project folder), with the gun's source file:
  blender -b Blender/FP_Pistol2_Source.blend -P Blender/gun_skin_masks.py -- --gun Pistol [--size 2048] [--samples 32] [--kinds ABC]
  blender -b Blender/Gun_Rifle.blend          -P Blender/gun_skin_masks.py -- --gun Rifle  [--kinds ABCD]
  blender -b Blender/FP_Shotgun2.blend        -P Blender/gun_skin_masks.py -- --gun Shotgun   (the first-person Remington)
  blender -b Blender/Gun_Shotgun.blend        -P Blender/gun_skin_masks.py -- --gun Shotgun   (the third-person shotgun)
A run bakes the parts whose objects are in the open file (the shotgun's two models live in two files).

For each texture part of the gun (GUNS below: the pistol's Frame and Slide, the rifle's one Body sheet) it writes to
Blender/Skins/Masks/<Gun>/:
  <Part>_MaskA.png   R, G: two soft noise fields (camo shapes)   B: cell edges (cracks / veins)
  <Part>_MaskB.png   R: sharp outer edges (wear)   G: ambient occlusion (cavities)   B: fine noise (wear breakup)
  <Part>_MaskC.png   R, G, B: position across, along and up the gun, 0..1 over the whole gun (to pick regions)
  <Part>_MaskD.png   R: wood (guns with wooden furniture): whole UV islands whose colour reads as wood
  <Part>_MaskE.png   R: scratches (thin lines in three directions)   G: top-facing (dust settles)
                     B: drip streaks (noise stretched up and down: acid runs, rust runs, soot streaks)
  <Part>_MaskF.png   R: engraving swirls (distorted wave bands)   G: pitting (small round spots, distance to the nearest)
                     B: slow colour drift (big soft noise: paint that isn't one flat colour)
  <Part>_MaskH.png   R, G, B: MaskC's fine part (position x 255, after the point): with MaskC, an exact position
  <Part>_MaskG.png   R, G, B: the surface normal in the gun's own axes, 0.5 + 0.5 n (x across, y along, z up):
                     gun_skins.py uses it to project flat patterns (stencils, weave, stripes) onto the right faces
All patterns use one object's coordinates per gun (ref), so every part of a gun shares one pattern scale.
Blender/gun_skins.py turns the masks into the skin textures. The blend file is not saved.
"""
import os
import sys

import bpy
import numpy as np
from bpy_extras import mesh_utils

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MASKS = os.path.join(PROJECT, "Blender", "Skins", "Masks")
GAME = os.path.join(PROJECT, "Assets", "Models")
# parts: texture part -> objects (the meshes sharing its texture sheet), materials (only faces with these materials are
#        baked; None = all), ref (the object whose coordinates all patterns use; None = each object's own), pattern (one
#        "gun length" of pattern in the ref's units, sized so camo blobs and cracks are about as big in the game on every
#        gun), wood (the game albedo wood is read from; None = no wood)
GUNS = {
    "Pistol": dict(parts={
        "Frame": dict(objects=["Object_70"], ref=None, pattern=10.7, wood=None),
        "Slide": dict(objects=["Object_71"], ref=None, pattern=10.7, wood=None)}),
    "Rifle": dict(parts={
        "Body": dict(objects=["Rifle", "Magazine"], ref="Rifle", pattern=0.3,
                     wood=os.path.join(GAME, "2026-11-09_Guns", "Rifle", "Rifle_Albedo.png"))}),
    "Shotgun": dict(parts={
        "Remington": dict(objects=["Gun_Remington"], materials=["FP3_Remington"], ref="Gun_Remington", pattern=0.366,
                          wood=os.path.join(GAME, "2026-11-10_FPArms", "FP_Shotgun_Own", "FP3_Remington_Albedo.png")),
        "Body": dict(objects=["Shotgun", "Barrels"], ref="Shotgun", pattern=0.3,
                     wood=os.path.join(GAME, "2026-11-09_Guns", "Shotgun", "Shotgun_Albedo.png"))}),
    # not guns, skinned the same way: open them with --python-expr importing the FBX (see gun_skins.py)
    "Turret": dict(parts={
        "Body": dict(objects=["base", "canon_lvl_3", "gunpoint_L", "gunpoint_R"], ref="base", pattern=40.0, wood=None)}),   # centimetres
    "Grenade": dict(parts={
        "Body": dict(objects=["Grenade_Body"], materials=["Grenade"], ref=None, pattern=0.1, wood=None)}),
}
WOOD_ISLAND = 0.3       # an island is wood when this share of it reads as wood

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def arg(name, d):
    return type(d)(argv[argv.index(name) + 1]) if name in argv else d
GUN = arg("--gun", "Pistol")
SIZE = arg("--size", 2048)
SAMPLES = arg("--samples", 32)
OUT = os.path.join(MASKS, GUN)
# the parts whose objects are in this file
PARTS = {k: v for k, v in GUNS[GUN]["parts"].items() if all(n in bpy.data.objects for n in v["objects"])}
assert PARTS, f"none of {GUN}'s parts are in this file"
def log(*a): print("[skinmasks]", *a, flush=True)

sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = SAMPLES
sc.render.bake.margin = 24
sc.render.bake.margin_type = "EXTEND"
os.makedirs(OUT, exist_ok=True)

# per part, set by use_part(): its objects, ref object, pattern size, wood source and the box MaskC spans
objs, REF, GUN_LEN, WOOD, BOX_LO, BOX_SIZE, MATS = [], None, 1.0, None, [0, 0, 0], [1, 1, 1], None


def use_part(spec):
    global objs, REF, GUN_LEN, WOOD, BOX_LO, BOX_SIZE, MATS
    objs = [bpy.data.objects[n] for n in spec["objects"]]
    REF = bpy.data.objects[spec["ref"]] if spec.get("ref") else None
    GUN_LEN, WOOD, MATS = spec["pattern"], spec.get("wood"), spec.get("materials")
    inv = REF.matrix_world.inverted() if REF else None
    vs = [(inv @ o.matrix_world @ v.co) if REF else v.co for o in objs for v in o.data.vertices]
    BOX_LO = [min(v[i] for v in vs) for i in range(3)]
    BOX_SIZE = [max(v[i] for v in vs) - BOX_LO[i] for i in range(3)]


for o in bpy.data.objects:                       # only the part being baked renders (AO sees nothing else)
    o.hide_render = True


def wood_attribute():
    """Marks each face of the gun wood (1) or metal (0) as a face attribute 'SkinWood': whole UV islands, by the
    share of the island whose albedo reads as wood (reddish brown), so a mark never cuts across a part."""
    img = bpy.data.images.load(WOOD)
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    score = np.clip(((r - b) - 0.04) / 0.08, 0, 1) * (r > g * 1.12)
    for o in objs:
        me = o.data
        uv = me.uv_layers.active.data
        face_score = np.zeros(len(me.polygons), np.float32)
        for p in me.polygons:
            s = 0.0
            for li in p.loop_indices:
                u, v = uv[li].uv
                s += score[min(h - 1, max(0, int(v * h))), min(w - 1, max(0, int(u * w)))]
            face_score[p.index] = s / max(1, p.loop_total)
        attr = me.attributes.get("SkinWood") or me.attributes.new("SkinWood", "FLOAT_COLOR", "FACE")
        vals = np.zeros((len(me.polygons), 4), np.float32); vals[:, 3] = 1
        islands = mesh_utils.mesh_linked_uv_islands(me)
        wood = 0
        for isl in islands:
            area = np.array([me.polygons[i].area for i in isl])
            share = float((face_score[isl] * area).sum() / max(area.sum(), 1e-9))
            if share >= WOOD_ISLAND:
                vals[isl, 0] = 1.0; wood += 1
        attr.data.foreach_set("color", vals.ravel())
        log(f"{o.name}: {wood} of {len(islands)} UV islands are wood")


def node(nt, t, loc, **kw):
    n = nt.nodes.new(t); n.location = loc
    for k, v in kw.items(): setattr(n, k, v)
    return n


def scratch_channel(nt, tc, k, socket):
    """Scratches: three sets of long thin lines (cell edges of a Voronoi squashed along one direction), each set turned
    a different way and thinned out by a sparse noise, the brightest set wins. 1 on a scratch, 0 elsewhere."""
    best = None
    for i, (rot, w) in enumerate([((0.45, 0.0, 0.15), 2.0), ((-0.7, 0.1, -0.3), 5.0), ((1.3, 0.4, 0.9), 8.5)]):
        y = -400 - i * 260
        mp = node(nt, "ShaderNodeMapping", (-500, y), vector_type="POINT")
        mp.inputs["Rotation"].default_value = rot
        mp.inputs["Scale"].default_value = (1.0, 0.035, 1.0)     # cells 30x longer than wide: lines
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        vo = node(nt, "ShaderNodeTexVoronoi", (-300, y), feature="DISTANCE_TO_EDGE")
        vo.inputs["Scale"].default_value = 70.0 * k
        vo.inputs["Randomness"].default_value = 1.0
        nt.links.new(mp.outputs[0], vo.inputs["Vector"])
        line = node(nt, "ShaderNodeMapRange", (-100, y), clamp=True)
        line.inputs["From Min"].default_value = 0.012; line.inputs["From Max"].default_value = 0.0
        nt.links.new(vo.outputs["Distance"], line.inputs["Value"])
        sp = node(nt, "ShaderNodeTexNoise", (-300, y - 120), noise_dimensions="4D")
        sp.inputs["Scale"].default_value = 9.0 * k; sp.inputs["W"].default_value = w
        sp.inputs["Detail"].default_value = 2.0
        nt.links.new(tc.outputs["Object"], sp.inputs["Vector"])
        gate = node(nt, "ShaderNodeMapRange", (-100, y - 120), clamp=True)
        gate.inputs["From Min"].default_value = 0.56; gate.inputs["From Max"].default_value = 0.66
        nt.links.new(sp.outputs["Fac"], gate.inputs["Value"])
        mul = node(nt, "ShaderNodeMath", (100, y), operation="MULTIPLY", use_clamp=True)
        nt.links.new(line.outputs[0], mul.inputs[0]); nt.links.new(gate.outputs[0], mul.inputs[1])
        if best is None:
            best = mul
        else:
            mx = node(nt, "ShaderNodeMath", (300, y), operation="MAXIMUM")
            nt.links.new(best.outputs[0], mx.inputs[0]); nt.links.new(mul.outputs[0], mx.inputs[1])
            best = mx
    nt.links.new(best.outputs[0], socket)


def mask_material(kind, img):
    m = bpy.data.materials.new(f"SkinMask_{kind}")
    m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear()
    out = node(nt, "ShaderNodeOutputMaterial", (900, 0))
    emit = node(nt, "ShaderNodeEmission", (700, 0))
    nt.links.new(emit.outputs[0], out.inputs["Surface"])
    comb = node(nt, "ShaderNodeCombineColor", (500, 0))
    nt.links.new(comb.outputs[0], emit.inputs["Color"])
    tc = node(nt, "ShaderNodeTexCoord", (-700, 0))
    if REF: tc.object = REF                      # every part in one object's space
    k = 1.0 / GUN_LEN                            # pattern sizes below are in gun lengths
    if kind == "A":
        def noise(scale, w, out_i, y):
            n = node(nt, "ShaderNodeTexNoise", (-200, y), noise_dimensions="4D")
            n.inputs["Scale"].default_value = scale * k
            n.inputs["W"].default_value = w
            n.inputs["Detail"].default_value = 3.0
            n.inputs["Roughness"].default_value = 0.55
            n.inputs["Distortion"].default_value = 0.6
            nt.links.new(tc.outputs["Object"], n.inputs["Vector"])
            nt.links.new(n.outputs["Fac"], comb.inputs[out_i])
        noise(5.0, 0.3, 0, 200)
        noise(7.0, 4.1, 1, 0)
        v = node(nt, "ShaderNodeTexVoronoi", (-200, -250), feature="DISTANCE_TO_EDGE")
        v.inputs["Scale"].default_value = 12.0 * k
        v.inputs["Randomness"].default_value = 1.0
        if "Detail" in v.inputs: v.inputs["Detail"].default_value = 2.0
        warp = node(nt, "ShaderNodeTexNoise", (-500, -250))
        warp.inputs["Scale"].default_value = 6.0 * k
        mix = node(nt, "ShaderNodeMix", (-350, -250), data_type="VECTOR")
        mix.inputs["Factor"].default_value = 0.16 * GUN_LEN / 10.0
        nt.links.new(tc.outputs["Object"], mix.inputs["A"]); nt.links.new(warp.outputs["Color"], mix.inputs["B"])
        nt.links.new(mix.outputs["Result"], v.inputs["Vector"])
        nt.links.new(v.outputs["Distance"], comb.inputs[2])
    elif kind == "C":
        mp = node(nt, "ShaderNodeMapping", (-300, 0), vector_type="POINT")
        mp.inputs["Location"].default_value = [-BOX_LO[i] / BOX_SIZE[i] for i in range(3)]
        mp.inputs["Scale"].default_value = [1.0 / BOX_SIZE[i] for i in range(3)]
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        sx = node(nt, "ShaderNodeSeparateXYZ", (-100, 0))
        nt.links.new(mp.outputs[0], sx.inputs[0])
        for i in range(3): nt.links.new(sx.outputs[i], comb.inputs[i])
    elif kind == "D":
        at = node(nt, "ShaderNodeAttribute", (-200, 0), attribute_name="SkinWood")
        nt.links.new(at.outputs["Color"], emit.inputs["Color"])
    elif kind == "E":
        scratch_channel(nt, tc, k, comb.inputs[0])
        geo = node(nt, "ShaderNodeNewGeometry", (-500, -100))
        vt = node(nt, "ShaderNodeVectorTransform", (-300, -100), vector_type="NORMAL",
                  convert_from="WORLD", convert_to="OBJECT")
        nt.links.new(geo.outputs["Normal"], vt.inputs[0])
        sx = node(nt, "ShaderNodeSeparateXYZ", (-100, -100))
        nt.links.new(vt.outputs[0], sx.inputs[0])
        nt.links.new(sx.outputs[2], comb.inputs[1])          # up-facing (negative clamps to 0 in the PNG)
        mp = node(nt, "ShaderNodeMapping", (-400, -300), vector_type="POINT")
        mp.inputs["Scale"].default_value = (1.0, 1.0, 0.06)  # stretched up and down: streaks
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        dn = node(nt, "ShaderNodeTexNoise", (-200, -300))
        dn.inputs["Scale"].default_value = 26.0 * k
        dn.inputs["Detail"].default_value = 4.0
        dn.inputs["Roughness"].default_value = 0.6
        nt.links.new(mp.outputs[0], dn.inputs["Vector"])
        nt.links.new(dn.outputs["Fac"], comb.inputs[2])
    elif kind == "F":
        wv = node(nt, "ShaderNodeTexWave", (-200, 200), wave_type="RINGS", rings_direction="SPHERICAL",
                  wave_profile="SIN")
        wv.inputs["Scale"].default_value = 9.0 * k
        wv.inputs["Distortion"].default_value = 9.0
        wv.inputs["Detail"].default_value = 3.0
        wv.inputs["Detail Scale"].default_value = 1.4
        nt.links.new(tc.outputs["Object"], wv.inputs["Vector"])
        nt.links.new(wv.outputs["Fac"], comb.inputs[0])
        pv = node(nt, "ShaderNodeTexVoronoi", (-200, 0), feature="F1")
        pv.inputs["Scale"].default_value = 110.0 * k
        pv.inputs["Randomness"].default_value = 1.0
        nt.links.new(tc.outputs["Object"], pv.inputs["Vector"])
        nt.links.new(pv.outputs["Distance"], comb.inputs[1])
        cn = node(nt, "ShaderNodeTexNoise", (-200, -200))
        cn.inputs["Scale"].default_value = 2.2 * k
        cn.inputs["Detail"].default_value = 1.0
        nt.links.new(tc.outputs["Object"], cn.inputs["Vector"])
        nt.links.new(cn.outputs["Fac"], comb.inputs[2])
    elif kind == "H":
        mp = node(nt, "ShaderNodeMapping", (-500, 0), vector_type="POINT")
        mp.inputs["Location"].default_value = [-BOX_LO[i] / BOX_SIZE[i] * 255.0 for i in range(3)]
        mp.inputs["Scale"].default_value = [255.0 / BOX_SIZE[i] for i in range(3)]
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"])
        fr = node(nt, "ShaderNodeVectorMath", (-300, 0), operation="FRACTION")
        nt.links.new(mp.outputs[0], fr.inputs[0])
        nt.links.new(fr.outputs[0], emit.inputs["Color"])
    elif kind == "G":
        geo = node(nt, "ShaderNodeNewGeometry", (-700, 0))
        vt = node(nt, "ShaderNodeVectorTransform", (-500, 0), vector_type="NORMAL",
                  convert_from="WORLD", convert_to="OBJECT")
        nt.links.new(geo.outputs["Normal"], vt.inputs[0])
        half = node(nt, "ShaderNodeVectorMath", (-300, 0), operation="MULTIPLY_ADD")
        half.inputs[1].default_value = (0.5, 0.5, 0.5); half.inputs[2].default_value = (0.5, 0.5, 0.5)
        nt.links.new(vt.outputs[0], half.inputs[0])
        nt.links.new(half.outputs[0], emit.inputs["Color"])
    else:
        geo = node(nt, "ShaderNodeNewGeometry", (-500, 200))
        bev = node(nt, "ShaderNodeBevel", (-500, 50), samples=16)
        bev.inputs["Radius"].default_value = 0.0012           # metres
        dot = node(nt, "ShaderNodeVectorMath", (-300, 150), operation="DOT_PRODUCT")
        nt.links.new(bev.outputs[0], dot.inputs[0]); nt.links.new(geo.outputs["Normal"], dot.inputs[1])
        edge = node(nt, "ShaderNodeMath", (-100, 150), operation="SUBTRACT", use_clamp=True)
        edge.inputs[0].default_value = 1.0
        nt.links.new(dot.outputs["Value"], edge.inputs[1])
        gain = node(nt, "ShaderNodeMath", (100, 150), operation="MULTIPLY", use_clamp=True)
        gain.inputs[1].default_value = 6.0
        nt.links.new(edge.outputs[0], gain.inputs[0]); nt.links.new(gain.outputs[0], comb.inputs[0])
        ao = node(nt, "ShaderNodeAmbientOcclusion", (-200, -50), only_local=True, samples=16)
        ao.inputs["Distance"].default_value = 0.012
        nt.links.new(ao.outputs["AO"], comb.inputs[1])
        fn = node(nt, "ShaderNodeTexNoise", (-200, -250))
        fn.inputs["Scale"].default_value = 40.0 * k
        fn.inputs["Detail"].default_value = 6.0
        fn.inputs["Roughness"].default_value = 0.65
        nt.links.new(tc.outputs["Object"], fn.inputs["Vector"])
        nt.links.new(fn.outputs["Fac"], comb.inputs[2])
    tex = node(nt, "ShaderNodeTexImage", (700, 300), image=img)
    nt.nodes.active = tex
    return m


dump = bpy.data.images.new("SkinMask_Other", 64, 64, alpha=False)   # where faces of other materials bake (thrown away)
other = bpy.data.materials.new("SkinMask_Other"); other.use_nodes = True
_dn = other.node_tree.nodes.new("ShaderNodeTexImage"); _dn.image = dump; other.node_tree.nodes.active = _dn
for part, spec in PARTS.items():
    use_part(spec)
    kinds = arg("--kinds", "ABCD" if WOOD else "ABC")
    log(GUN, part, "box", [round(x, 3) for x in BOX_SIZE], "kinds", kinds)
    import json                                   # the box MaskC spans, for gun_skins.py's flat patterns
    with open(os.path.join(OUT, f"{part}_Box.json"), "w") as fh:
        json.dump(dict(box=BOX_SIZE, lo=BOX_LO, pattern=GUN_LEN), fh)
    if "D" in kinds and WOOD:
        wood_attribute()
    group = objs
    keep = {o: list(o.data.materials) for o in group}
    for o in group:
        for md in o.modifiers:                    # bake the rest shape: patterns stay put however the hands pose it
            if md.type == "ARMATURE": md.show_render = md.show_viewport = False
        o.hide_render = False
    for kind in kinds:
        if kind == "D" and not WOOD: continue
        img = bpy.data.images.new(f"{part}_Mask{kind}", SIZE, SIZE, alpha=False)
        img.colorspace_settings.name = "Non-Color"
        mat = mask_material(kind, img)
        for x in bpy.context.view_layer.objects: x.select_set(False)
        for o in group:                           # every object of the sheet bakes into the same image
            for i, slot in enumerate(o.material_slots):
                was = keep[o][i] if i < len(keep[o]) else None
                o.material_slots[i].material = mat if (MATS is None or (was is not None and was.name in MATS)) else other
            if not o.material_slots: o.data.materials.append(mat)
            o.hide_set(False); o.select_set(True)
        bpy.context.view_layer.objects.active = group[0]
        sc.cycles.samples = SAMPLES if kind == "B" else 4
        bpy.ops.object.bake(type="EMIT")
        path = os.path.join(OUT, f"{part}_Mask{kind}.png")
        img.filepath_raw = path; img.file_format = "PNG"; img.save()
        log("baked", path)
    for o in group:
        for i, m in enumerate(keep[o]): o.material_slots[i].material = m
        o.hide_render = True
log("done")
