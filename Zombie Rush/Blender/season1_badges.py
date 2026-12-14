"""Season 1 (Toxic Outbreak) badges and banners, rendered in Blender from the game-icons.net emblems.

Run (from the project folder):
  blender -b -P Blender/season1_badges.py -- [--only badge.gasmask,banner.breach] [--size 512]
Writes Blender/Season1/Badges/<id>.png (square, see-through) and Blender/Season1/Banners/<id>.png (1024 x 256).

A badge is a bevelled metal medal in its rarity's metal (steel, blue steel, purple anodised, gold) with a dark inset
face, a glowing green rim and the emblem raised out of it. A banner is a wide dark plate in the theme's colours
with its emblem large on the left, a title in Black Ops One and a hazard detail (tape, stripes, glow).
Emblems: Docs/Branding/Generator/svg (game-icons.net, CC BY 3.0, credited in Credits.asset).
"""
import math
import os
import sys

import bpy
from mathutils import Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SVG = os.path.join(PROJECT, "Docs", "Branding", "Generator", "svg")
OUT = os.path.join(PROJECT, "Blender", "Season1")
FONT = os.path.join(PROJECT, "Assets", "UI", "Fonts", "BlackOpsOne-Regular.ttf")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = argv[argv.index("--only") + 1].split(",") if "--only" in argv else None
SIZE = int(argv[argv.index("--size") + 1]) if "--size" in argv else 512
ART_ONLY = "--art" in argv          # banners without their title, for behind the profile card (<id>_art.png)

# id: (emblem svg, rarity, shape)
BADGES = {
    "badge.gasmask": ("lorc_gas-mask", "Common", "circle"),
    "badge.toxicdrop": ("lorc_drop", "Common", "circle"),
    "badge.biohazard": ("lorc_biohazard", "Rare", "hex"),
    "badge.risen": ("raise-zombie", "Rare", "hex"),
    "badge.braineater": ("lorc_brain", "Epic", "shield"),
    "badge.shambler": ("lorc_hand", "Epic", "shield"),
    "badge.skullcrack": ("lorc_skull-crack", "Legendary", "star"),
    "badge.patientzero": ("broken-skull", "Legendary", "star"),
}
# id: (emblem, title, base colour, accent colour, detail)
BANNERS = {
    "banner.quarantine": ("lorc_gas-mask", "QUARANTINE ZONE", (0.025, 0.025, 0.02), (0.96, 0.78, 0.05), "tape"),
    "banner.toxicwaste": ("lorc_drop", "TOXIC WASTE", (0.02, 0.05, 0.02), (0.5, 1.0, 0.12), "glow"),
    "banner.breach": ("lorc_biohazard", "CONTAINMENT BREACH", (0.04, 0.005, 0.005), (1.0, 0.12, 0.06), "stripes"),
    "banner.hazmat": ("lorc_gas-mask", "HAZMAT SQUAD", (0.9, 0.66, 0.03), (0.03, 0.03, 0.03), "stripes"),
    "banner.horde": ("raise-zombie", "THE HORDE RISES", (0.03, 0.04, 0.05), (0.5, 1.0, 0.12), "glow"),
    "banner.patientzero": ("death-skull", "PATIENT ZERO", (0.07, 0.01, 0.04), (0.6, 1.0, 0.15), "glow"),
}
METALS = {  # base colour, metallic, roughness
    "Common": ((0.62, 0.63, 0.65), 1.0, 0.35),
    "Rare": ((0.30, 0.52, 0.85), 1.0, 0.3),
    "Epic": ((0.55, 0.25, 0.85), 0.9, 0.3),
    "Legendary": ((1.0, 0.74, 0.28), 1.0, 0.22),
}
GREEN = (0.25, 1.0, 0.04, 1.0)
def log(*a): print("[season1]", *a, flush=True)


def clear():
    bpy.ops.wm.read_homefile(use_empty=True)
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        try: sc.render.engine = "BLENDER_EEVEE"
        except TypeError as e: log("engine", e)
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    w = bpy.data.worlds.new("World"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.08, 0.09, 0.1, 1); bg.inputs[1].default_value = 0.6
    return sc


def material(name, color, metal=0.0, rough=0.5, emit=None, strength=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color[:3], 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit[:3], 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


def emblem(svg, size, depth, mat):
    """The emblem as a flat-faced solid `size` wide, centred on the origin, facing -Y (towards the camera)."""
    before = set(bpy.data.objects)
    bpy.ops.import_curve.svg(filepath=os.path.join(SVG, svg + ".svg"))
    curves = [o for o in bpy.data.objects if o not in before and o.type == "CURVE"]
    # game-icons files carry a full-size background square: drop every spline that is a plain 4-corner square as
    # big as the whole drawing
    lo = [min(pt.co[i] for o in curves for sp in o.data.splines for pt in sp.bezier_points) for i in (0, 1)]
    hi = [max(pt.co[i] for o in curves for sp in o.data.splines for pt in sp.bezier_points) for i in (0, 1)]
    full = max(hi[0] - lo[0], hi[1] - lo[1])
    for o in list(curves):
        for sp in list(o.data.splines):
            pts = sp.bezier_points
            if len(pts) <= 5:
                w = max(p.co[0] for p in pts) - min(p.co[0] for p in pts)
                h = max(p.co[1] for p in pts) - min(p.co[1] for p in pts)
                if w > full * 0.95 and h > full * 0.95: o.data.splines.remove(sp)
        if len(o.data.splines) == 0:
            bpy.data.objects.remove(o); curves.remove(o)
    for o in curves:
        o.data.extrude = depth; o.data.bevel_depth = depth * 0.12; o.data.dimensions = "2D"
    bpy.context.view_layer.update()
    for o in bpy.data.objects: o.select_set(False)
    for o in curves: o.select_set(True)
    bpy.context.view_layer.objects.active = curves[0]
    bpy.ops.object.convert(target="MESH")
    if len(curves) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
    ob.location = (0, 0, 0)
    s = size / max(ob.dimensions.x, ob.dimensions.y)
    ob.scale = (s, s, s)
    ob.rotation_euler = (math.radians(90), 0, 0)
    ob.data.materials.clear(); ob.data.materials.append(mat)
    for p in ob.data.polygons: p.use_smooth = False
    return ob


def plate(shape, radius, depth, mat):
    if shape == "circle":
        bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=radius, depth=depth)
    elif shape == "hex":
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=radius, depth=depth)
    elif shape == "star":
        bpy.ops.mesh.primitive_cylinder_add(vertices=16, radius=radius, depth=depth)
        me = bpy.context.object.data
        for i, v in enumerate(me.vertices):
            ang = math.atan2(v.co.y, v.co.x)
            k = 1.0 if round((ang / (2 * math.pi / 16))) % 2 == 0 else 0.78
            v.co.x *= k; v.co.y *= k
    else:  # shield
        bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=radius, depth=depth)
        me = bpy.context.object.data
        for v in me.vertices:
            if v.co.y < 0: v.co.y *= 1.0 + 0.35 * (-v.co.y / radius) ** 2; v.co.x *= 1 - 0.25 * (-v.co.y / radius)
    ob = bpy.context.object
    ob.rotation_euler = (math.radians(90), 0, 0)
    if shape == "hex": ob.rotation_euler = (math.radians(90), math.radians(30), 0)
    bev = ob.modifiers.new("Bevel", "BEVEL"); bev.width = depth * 0.35; bev.segments = 4
    ob.data.materials.append(mat)
    return ob


def lights(sc, target=Vector((0, 0, 0))):
    for name, loc, energy, size in [("Key", (-2.5, -4, 3.5), 900, 3), ("Rim", (3, 2.5, 2.5), 700, 2), ("Fill", (2.5, -4, -1), 250, 4)]:
        l = bpy.data.lights.new(name, "AREA"); l.energy = energy; l.size = size
        o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
        o.rotation_euler = (target - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


def camera(sc, ortho, res):
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = ortho
    cam.location = (0, -10, 0); cam.rotation_euler = (math.radians(90), 0, 0)
    sc.render.resolution_x, sc.render.resolution_y = res


def badge(bid, svg, rarity, shape):
    sc = clear()
    col, met, rough = METALS[rarity]
    rim = plate(shape, 1.0, 0.22, material("Rim", col, met, rough))
    face = plate(shape, 0.8, 0.26, material("Face", (0.025, 0.03, 0.028), 0.3, 0.6))
    glow = plate(shape, 0.84, 0.24, material("Glow", (0.1, 0.3, 0.02), 0, 0.5, GREEN, 1.6))
    e = emblem(svg, 1.0, 0.08, material("Emblem", col, met, rough * 0.8))
    e.location.y = -0.16
    lights(sc)
    camera(sc, 2.35, (SIZE, SIZE))
    out = os.path.join(OUT, "Badges", bid + ".png"); os.makedirs(os.path.dirname(out), exist_ok=True)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    log("badge", out)


def banner(bid, svg, title, base, accent, detail):
    sc = clear()
    sc.render.film_transparent = False
    W, H = 8.0, 2.0
    bpy.ops.mesh.primitive_plane_add(size=1)
    bg = bpy.context.object; bg.scale = (W, H, 1); bg.rotation_euler = (math.radians(90), 0, 0); bg.location.y = 0.3
    m = material("BG", base, 0.2, 0.7)
    nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 6; nz.inputs["Detail"].default_value = 8
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (base[0] * 0.5, base[1] * 0.5, base[2] * 0.5, 1)
    ramp.color_ramp.elements[1].color = (min(1, base[0] * 1.5 + 0.02), min(1, base[1] * 1.5 + 0.02), min(1, base[2] * 1.5 + 0.02), 1)
    nt.links.new(nz.outputs["Fac"], ramp.inputs[0]); nt.links.new(ramp.outputs[0], b.inputs["Base Color"])
    bg.data.materials.append(m)
    acc = material("Accent", accent, 0.2, 0.45, accent if detail == "glow" else None, 4.0 if detail == "glow" else 0)
    if detail == "stripes":                       # hazard stripes along the bottom edge
        for i in range(-12, 13):
            bpy.ops.mesh.primitive_plane_add(size=1)
            s = bpy.context.object; s.scale = (0.22, 0.5, 1); s.rotation_euler = (math.radians(90), math.radians(35), 0)
            s.location = (i * 0.36, 0.25, -H / 2 + 0.12); s.data.materials.append(acc)
    elif detail == "tape":                        # quarantine tape across the plate
        for y, ang in [(0.78, 3), (-0.8, -3)]:
            bpy.ops.object.text_add(); t = bpy.context.object
            t.data.body = "QUARANTINE  •  DO NOT ENTER  •  QUARANTINE  •  DO NOT ENTER"
            t.data.font = bpy.data.fonts.load(FONT); t.data.size = 0.22; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"
            t.rotation_euler = (math.radians(90), math.radians(ang), 0); t.location = (0.5, 0.18, y)
            t.data.materials.append(material("Ink", (0.02, 0.02, 0.02), 0, 0.6))
            bpy.ops.mesh.primitive_plane_add(size=1); tp = bpy.context.object
            tp.scale = (W * 1.1, 0.34, 1); tp.rotation_euler = (math.radians(90), math.radians(ang), 0); tp.location = (0.5, 0.22, y)
            tp.data.materials.append(acc)
    else:                                         # a soft glow in the plate behind the emblem
        nt = m.node_tree; bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        mp = nt.nodes.new("ShaderNodeMapping"); mp.vector_type = "POINT"
        mp.inputs["Location"].default_value = (2.75 / W, 0.0, 0.0); mp.inputs["Scale"].default_value = (W / 3.2, H / 3.2, 1)
        tc3 = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(tc3.outputs["Object"], mp.inputs["Vector"])
        grad = nt.nodes.new("ShaderNodeTexGradient"); grad.gradient_type = "SPHERICAL"
        nt.links.new(mp.outputs[0], grad.inputs["Vector"])
        pw = nt.nodes.new("ShaderNodeMath"); pw.operation = "POWER"; pw.inputs[1].default_value = 2.0
        nt.links.new(grad.outputs["Fac"], pw.inputs[0])
        bsdf.inputs["Emission Color"].default_value = (*accent, 1)
        nt.links.new(pw.outputs[0], bsdf.inputs["Emission Strength"])
    e = emblem(svg, 1.6, 0.1, material("Emblem", accent, 0.6, 0.35, accent if detail == "glow" else None, 0.35 if detail == "glow" else 0))
    e.location = (-2.75, 0.0, 0.0)
    if ART_ONLY: e.location = (-0.2, 0.0, 0.0); e.scale = (e.scale[0] * 1.3, e.scale[1] * 1.3, e.scale[2] * 1.3)
    bpy.ops.object.text_add(); t = bpy.context.object
    if ART_ONLY: t.hide_render = True
    t.data.body = title; t.data.font = bpy.data.fonts.load(FONT); t.data.size = 0.62
    t.data.align_x = "LEFT"; t.data.align_y = "CENTER"; t.data.extrude = 0.04
    t.rotation_euler = (math.radians(90), 0, 0); t.location = (-1.65, 0.0, 0.05)
    tcol = (0.97, 0.95, 0.9) if sum(base) < 1.2 else (0.03, 0.03, 0.03)
    t.data.materials.append(material("Title", tcol, 0.0, 0.4))
    bpy.context.view_layer.update()
    if t.dimensions.x > W - 2.0:
        k = (W - 2.0) / t.dimensions.x; t.scale = (k, k, k)
    lights(sc)
    camera(sc, W, (1024, 256))
    out = os.path.join(OUT, "Banners", bid + ("_art" if ART_ONLY else "") + ".png"); os.makedirs(os.path.dirname(out), exist_ok=True)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    log("banner", out)


def banner_art(bid, svg, title, base, accent, detail):
    """Profile-card banner (no title): two-tone diagonal bands in the theme colours, light rays bursting from behind a
    big glowing emblem on the right, floating sparks and a thin gold border. Writes <id>_art.png."""
    import random
    rnd = random.Random(bid)
    sc = clear(); sc.render.film_transparent = False
    W, H = 8.0, 2.0
    dark = tuple(c * 0.35 for c in base) if sum(base) > 0.3 else base
    def plane(name, sx, sz, loc, rot, col, emit=0.0):
        bpy.ops.mesh.primitive_plane_add(size=1); o = bpy.context.object; o.name = name
        o.scale = (sx, sz, 1); o.rotation_euler = (math.radians(90), rot, 0); o.location = loc
        o.data.materials.append(material(name, col, 0.1, 0.6, col if emit else None, emit)); return o
    plane("Back", W * 1.2, H * 1.4, (0, 0.6, 0), 0, tuple(c * 0.5 for c in dark))
    plane("BandA", 4.6, 6.0, (2.0, 0.5, 0), math.radians(-24), tuple(c * 0.22 for c in accent), 0.08)
    plane("BandB", 0.5, 6.0, (-0.25, 0.45, 0), math.radians(-24), tuple(c * 0.45 for c in accent), 0.25)
    plane("BandC", 0.07, 6.0, (-0.62, 0.45, 0), math.radians(-24), (1, 0.8, 0.35), 0.8)
    for k, (rad, em) in enumerate([(1.45, 0.08), (1.15, 0.14), (0.85, 0.22)]):     # soft round glow behind the emblem
        bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=rad, depth=0.01, location=(2.5, 0.3 - k * 0.02, 0), rotation=(math.radians(90), 0, 0))
        bpy.context.object.data.materials.append(material(f"Glow{k}", tuple(c * 0.3 for c in accent), 0, 0.8, accent, em))
    e = emblem(svg, 1.6, 0.14, material("Emblem", accent, 0.8, 0.28, accent, 0.25)); e.location = (2.5, 0.0, 0.0)
    for i in range(16):                                    # a few sparks
        bpy.ops.mesh.primitive_uv_sphere_add(radius=rnd.uniform(0.012, 0.028), location=(rnd.uniform(-1.0, 3.8), -0.1, rnd.uniform(-0.9, 0.9)))
        bpy.context.object.data.materials.append(material(f"Spark{i}", (1, 0.85, 0.45), 0, 0.3, (1, 0.75, 0.3), 2.0))
    g = material("Gold", (1.0, 0.72, 0.28), 1.0, 0.25)
    for z in (-H / 2 + 0.03, H / 2 - 0.03):              # thin gold border
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.15, z)); b = bpy.context.object; b.scale = (W, 0.02, 0.05); b.data.materials.append(g)
    for x in (-W / 2 + 0.03, W / 2 - 0.03):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(x, -0.15, 0)); b = bpy.context.object; b.scale = (0.05, 0.02, H); b.data.materials.append(g)
    lights(sc)
    camera(sc, W, (1024, 256))
    out = os.path.join(OUT, "Banners", bid + "_art.png"); os.makedirs(os.path.dirname(out), exist_ok=True)
    sc.render.filepath = out
    bpy.ops.render.render(write_still=True)
    log("banner art", out)


for bid, spec in BADGES.items():
    if (ONLY is None or bid in ONLY) and not ART_ONLY: badge(bid, *spec)
for bid, spec in BANNERS.items():
    if ONLY is None or bid in ONLY: (banner_art if ART_ONLY else banner)(bid, *spec)
log("done")
