"""Reward and store icons for the battle pass / GEMS store / locker, rendered in Blender (see-through PNGs).

Run: blender -b -P Blender/reward_icons.py -- [--only coins,gems] [--size 512]
Writes Blender/Season1/Icons/<name>.png:
  coins       a stack of gold coins with a star stamped on top, two loose coins leaning on it
  coins_big   a heap of three stacks (big coin rewards)
  gems_1..5   cut cyan gems: one, two, a handful, a pile, a chest-sized heap (the five gem packs)
  xpboost     a hexagon token in toxic green with a glowing "2X" on it
  lock        a dark steel padlock
  check       a green disc with a white tick
  noads       a red "AD" sign struck through
  premium     a gold crown
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(PROJECT, "Blender", "Season1", "Icons")
FONT = os.path.join(PROJECT, "Assets", "UI", "Fonts", "BlackOpsOne-Regular.ttf")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = argv[argv.index("--only") + 1].split(",") if "--only" in argv else None
SIZE = int(argv[argv.index("--size") + 1]) if "--size" in argv else 512
def log(*a): print("[icons]", *a, flush=True)


def clear():
    bpy.ops.wm.read_homefile(use_empty=True)
    sc = bpy.context.scene
    for e in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try: sc.render.engine = e; break
        except TypeError: pass
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = SIZE
    w = bpy.data.worlds.new("W"); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.25, 0.27, 0.3, 1); bg.inputs[1].default_value = 0.8
    return sc


def mat(name, color, metal=0.0, rough=0.4, emit=None, strength=0.0, transmission=0.0, ior=1.45):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if transmission:
        for k in ("Transmission Weight", "Transmission"):
            if k in b.inputs: b.inputs[k].default_value = transmission; break
        b.inputs["IOR"].default_value = ior
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = strength
    return m


GOLD = lambda: mat("Gold", (0.95, 0.62, 0.16), 1.0, 0.32)
STEEL = lambda: mat("Steel", (0.18, 0.19, 0.21), 1.0, 0.3)


def bevel(ob, w, seg=3):
    b = ob.modifiers.new("B", "BEVEL"); b.width = w; b.segments = seg; b.limit_method = "ANGLE"
    return ob


def text(body, size, depth, m, font=FONT):
    bpy.ops.object.text_add(); t = bpy.context.object
    t.data.body = body; t.data.font = bpy.data.fonts.load(font); t.data.size = size
    t.data.extrude = depth; t.data.bevel_depth = depth * 0.3; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"
    t.data.materials.append(m)
    return t


def coin(loc, rot=(0, 0, 0), m=None, star=True):
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=0.5, depth=0.12, location=loc, rotation=rot)
    c = bevel(bpy.context.object, 0.03); c.data.materials.append(m)
    if star:
        bpy.ops.mesh.primitive_cylinder_add(vertices=5, radius=0.26, depth=0.03, location=(0, 0, 0.07))
        s = bpy.context.object; s.data.materials.append(m)
        me = s.data
        for v in me.vertices:           # five points -> a star: pull every other rim vertex in (10 rim verts after subdivide)
            pass
        s.parent = c
    return c


def frame(sc, objs, pad=1.25, view=(0.55, -1.0, 0.7)):
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs if o.type in {"MESH", "FONT", "CURVE"} for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    c = (lo + hi) / 2; r = max((hi - lo).length / 2, 0.1)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = "ORTHO"; cam.data.ortho_scale = r * 2 * pad / 1.15
    d = Vector(view).normalized()
    cam.location = c + d * 10; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
    for name, off, energy in [("Key", (-3, -4, 5), 800), ("Rim", (4, 4, 3), 900), ("Fill", (4, -3, 0), 220)]:
        l = bpy.data.lights.new(name, "AREA"); l.energy = energy; l.size = 4
        o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = c + Vector(off)
        o.rotation_euler = (c - o.location).to_track_quat("-Z", "Y").to_euler()


def save(sc, name):
    os.makedirs(OUT, exist_ok=True)
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    log(name)


def stack(x, y, n, m, seed):
    rnd = random.Random(seed); obs = []
    for i in range(n):
        obs.append(coin((x + rnd.uniform(-0.03, 0.03), y + rnd.uniform(-0.03, 0.03), i * 0.125), (0, 0, rnd.uniform(0, 6.3)), m, star=(i == n - 1)))
    return obs


def coins(big=False):
    sc = clear(); g = GOLD(); obs = []
    if big:
        obs += stack(-0.55, 0.1, 6, g, 1) + stack(0.5, 0.15, 4, g, 2) + stack(0.0, -0.45, 8, g, 3)
    else:
        obs += stack(0, 0, 5, g, 1)
    obs.append(coin((0.75, -0.35, 0.3), (math.radians(70), 0, math.radians(30)), g))
    obs.append(coin((-0.7, -0.4, 0.22), (math.radians(60), 0, math.radians(-40)), g))
    frame(sc, obs)
    save(sc, "coins_big" if big else "coins")


def gem(loc, scale, m, rot=0.0):
    """A brilliant-cut gem: an eight-sided crown over a pointed pavilion."""
    import bmesh
    bm = bmesh.new(); n = 8
    table = [bm.verts.new((0.55 * math.cos(2 * math.pi * i / n), 0.55 * math.sin(2 * math.pi * i / n), 0.35)) for i in range(n)]
    girdle = [bm.verts.new((math.cos(2 * math.pi * (i + 0.5) / n), math.sin(2 * math.pi * (i + 0.5) / n), 0.0)) for i in range(n)]
    tip = bm.verts.new((0, 0, -0.85))
    bm.faces.new(table)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((table[i], girdle[i], table[j]))
        bm.faces.new((girdle[i], girdle[j], table[j]))
        bm.faces.new((girdle[j], girdle[i], tip))
    me = bpy.data.meshes.new("Gem"); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new("Gem", me); bpy.context.scene.collection.objects.link(ob)
    ob.location = loc; ob.scale = (scale, scale, scale); ob.rotation_euler = (math.radians(15), math.radians(-10), rot)
    me.materials.append(m)
    for p in me.polygons: p.use_smooth = False
    return ob


def gems(level):
    """Gem packs: classic cut diamonds standing upright (crown on top, point down), seen from the front a little from
    above; more and bigger heaps for bigger packs (1, 2, 3, 5, 8 stones)."""
    sc = clear()
    m = mat("Gem", (0.02, 0.45, 1.0), 0.35, 0.04, (0.0, 0.25, 0.9), 0.35)
    layouts = {
        1: [(0, 0, 0, 1.0)],
        2: [(-0.55, 0.2, 0.05, 0.85), (0.5, -0.1, -0.05, 0.95)],
        3: [(0, -0.2, -0.1, 1.0), (-0.85, 0.25, 0.05, 0.75), (0.85, 0.25, 0.05, 0.75)],
        5: [(0, -0.3, -0.15, 1.0), (-0.9, 0.1, -0.05, 0.8), (0.9, 0.1, -0.05, 0.8), (-0.45, 0.5, 0.5, 0.7), (0.45, 0.5, 0.5, 0.7)],
        8: [(0, -0.4, -0.2, 1.0), (-1.0, 0.0, -0.1, 0.8), (1.0, 0.0, -0.1, 0.8), (-0.5, 0.4, 0.45, 0.75), (0.5, 0.4, 0.45, 0.75),
            (0, 0.7, 0.95, 0.7), (-1.5, 0.4, 0.2, 0.6), (1.5, 0.4, 0.2, 0.6)],
    }[{1: 1, 2: 2, 3: 3, 4: 5, 5: 8}[level]]
    rnd = random.Random(level); obs = []
    for x, y, z, sz in layouts:
        g = gem((x, y, z), sz, m, 0.0)
        g.rotation_euler = (math.radians(rnd.uniform(-6, 6)), math.radians(rnd.uniform(-12, 12)), math.radians(rnd.uniform(-20, 20)))
        obs.append(g)
    frame(sc, obs, pad=1.12, view=(0.0, -1.0, 0.35))
    save(sc, f"gems_{level}")


def xpboost():
    sc = clear()
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=1.0, depth=0.22, rotation=(math.radians(90), 0, 0))
    base = bevel(bpy.context.object, 0.06); base.data.materials.append(mat("Toxic", (0.08, 0.2, 0.03), 0.6, 0.3))
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.86, depth=0.26, rotation=(math.radians(90), 0, 0))
    rim = bpy.context.object; rim.data.materials.append(mat("Glow", (0.3, 1.0, 0.1), 0, 0.4, (0.35, 1.0, 0.08), 2.0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.8, depth=0.3, rotation=(math.radians(90), 0, 0))
    face = bpy.context.object; face.data.materials.append(mat("Face", (0.02, 0.03, 0.02), 0.4, 0.35))
    t = text("2X", 0.95, 0.08, mat("Text", (0.6, 1.0, 0.2), 0, 0.3, (0.5, 1.0, 0.15), 3.0))
    t.rotation_euler = (math.radians(90), 0, 0); t.location = (0, -0.2, -0.05)
    frame(sc, [base, rim, face, t], view=(0.25, -1.0, 0.25))
    save(sc, "xpboost")


def lock():
    sc = clear(); s = STEEL()
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, 0)); body = bpy.context.object
    body.scale = (0.9, 0.35, 0.75); bevel(body, 0.08, 4); body.data.materials.append(s)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.32, minor_radius=0.08, location=(0, 0, 0.42), rotation=(math.radians(90), 0, 0))
    sh = bpy.context.object; sh.data.materials.append(mat("Chrome", (0.8, 0.8, 0.82), 1.0, 0.15))
    bpy.ops.mesh.primitive_cylinder_add(radius=0.09, depth=0.1, location=(0, -0.18, 0.05), rotation=(math.radians(90), 0, 0))
    kh = bpy.context.object; kh.data.materials.append(mat("Hole", (0.01, 0.01, 0.01), 0, 0.8))
    frame(sc, [body, sh, kh], view=(0.3, -1.0, 0.25))
    save(sc, "lock")


def check():
    sc = clear()
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=1.0, depth=0.2, rotation=(math.radians(90), 0, 0))
    d = bevel(bpy.context.object, 0.06); d.data.materials.append(mat("Green", (0.25, 0.85, 0.1), 0.2, 0.3, (0.2, 0.7, 0.05), 0.5))
    t = text("\u2713", 1.5, 0.06, mat("White", (1, 1, 1), 0, 0.3), font="C:/Windows/Fonts/seguisym.ttf")
    t.rotation_euler = (math.radians(90), 0, 0); t.location = (0, -0.15, -0.05)
    frame(sc, [d, t], view=(0.15, -1.0, 0.15))
    save(sc, "check")


def noads():
    sc = clear()
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=1.0, depth=0.18, rotation=(math.radians(90), 0, 0))
    ring = bevel(bpy.context.object, 0.05); ring.data.materials.append(mat("Red", (0.85, 0.08, 0.05), 0.3, 0.3))
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=0.82, depth=0.22, rotation=(math.radians(90), 0, 0))
    face = bpy.context.object; face.data.materials.append(mat("Face", (0.95, 0.95, 0.93), 0, 0.4))
    t = text("AD", 0.8, 0.06, mat("Ink", (0.05, 0.05, 0.05), 0, 0.5)); t.rotation_euler = (math.radians(90), 0, 0); t.location = (0, -0.15, -0.05)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.2, 0), rotation=(math.radians(90), math.radians(45), 0))
    bar = bpy.context.object; bar.scale = (1.7, 0.16, 0.08); bar.data.materials.append(ring.data.materials[0])
    frame(sc, [ring, face, t, bar], view=(0.15, -1.0, 0.15))
    save(sc, "noads")


def premium():
    sc = clear(); g = GOLD()
    bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=0.9, depth=0.35, location=(0, 0, 0))
    band = bevel(bpy.context.object, 0.04); band.data.materials.append(g)
    obs = [band]
    for i in range(5):
        a = 2 * math.pi * i / 5 + math.pi / 2
        bpy.ops.mesh.primitive_cone_add(vertices=4, radius1=0.25, depth=0.75, location=(0.82 * math.cos(a), 0.82 * math.sin(a), 0.5))
        sp = bpy.context.object; sp.data.materials.append(g); obs.append(sp)
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.1, location=(0.82 * math.cos(a), 0.82 * math.sin(a), 0.9))
        b = bpy.context.object; b.data.materials.append(mat("Ruby", (0.9, 0.05, 0.1), 0, 0.05, (0.6, 0.02, 0.05), 0.5)); obs.append(b)
    frame(sc, obs, view=(0.3, -1.0, 0.45))
    save(sc, "premium")


def battlepass():
    """The lobby's BATTLE PASS button: two military dog tags on a ball chain, a dark steel one (free track) behind a gold
    one (premium) that carries a bevelled star rimmed in glowing toxic green."""
    import mathutils
    sc = clear(); g = GOLD(); obs = []
    def tag(loc, rz, m, depth=0.09):
        bpy.ops.mesh.primitive_cube_add(size=1, location=loc); t = bpy.context.object
        t.scale = (1.0, depth, 1.55); bevel(t, 0.3, 8); t.data.materials.append(m)
        bpy.ops.mesh.primitive_cube_add(size=1, location=(loc[0], loc[1] - depth * 0.55, loc[2])); rim = bpy.context.object
        rim.scale = (0.84, 0.02, 1.36); bevel(rim, 0.24, 8)
        rim.data.materials.append(mat("Inset" + m.name, tuple(c * 0.75 for c in m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value[:3]) if "Principled BSDF" in m.node_tree.nodes else (0.2, 0.2, 0.2), 1.0, 0.45))
        bpy.ops.mesh.primitive_torus_add(major_radius=0.09, minor_radius=0.025, location=(loc[0], loc[1] - depth * 0.5, loc[2] + 0.6), rotation=(math.radians(90), 0, 0))
        hole = bpy.context.object; hole.data.materials.append(mat("Hole", (0.02, 0.02, 0.02), 0.5, 0.5))
        parts = [t, rim, hole]
        for o in parts:
            o.location = mathutils.Vector(loc) + mathutils.Euler((0, rz, 0)) .to_matrix() @ (o.location - mathutils.Vector(loc)); o.rotation_euler.y += rz
        return parts
    steel = mat("SteelTag", (0.32, 0.34, 0.37), 1.0, 0.35)
    obs += tag((0.32, 0.12, 0.05), math.radians(-14), steel)
    obs += tag((-0.18, -0.06, -0.08), math.radians(9), g)
    # a big glowing toxic-green star on the gold tag
    st = text("\u2605", 1.45, 0.08, mat("ToxicStar", (0.12, 0.75, 0.02), 0.1, 0.3, (0.15, 0.9, 0.02), 0.7), font="C:/Windows/Fonts/seguisym.ttf")
    st.rotation_euler = (math.radians(90), math.radians(9), 0); st.location = (-0.2, -0.13, -0.2); obs.append(st)
    # ball chain looping through both holes
    cm = mat("Chain", (0.75, 0.76, 0.78), 1.0, 0.25)
    for i in range(22):
        a = math.radians(-150 + i * (300 / 21))
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.04, location=(0.05 + 0.38 * math.sin(a), 0.0, 1.0 + 0.42 * math.cos(a)))
        bpy.context.object.data.materials.append(cm); obs.append(bpy.context.object)
    frame(sc, obs, pad=1.12, view=(0.15, -1.0, 0.18))
    save(sc, "battlepass")


def collection():
    """COLLECTION: three cards fanned out (rare blue, epic purple, legendary gold), gold-rimmed, a star on the front one."""
    sc = clear(); g = GOLD(); obs = []
    cols = [(0.12, 0.35, 0.9), (0.45, 0.15, 0.8), (0.95, 0.62, 0.12)]
    for i, (ang, col) in enumerate(zip((22, 0, -22), cols)):
        a = math.radians(ang)
        bpy.ops.mesh.primitive_cube_add(size=1); rim = bpy.context.object
        rim.scale = (1.05, 0.1, 1.45); bevel(rim, 0.08, 4); rim.data.materials.append(g)
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.03, 0)); face = bpy.context.object
        face.scale = (0.9, 0.1, 1.3); bevel(face, 0.06, 4)
        face.data.materials.append(mat(f"Card{i}", col, 0.4, 0.3, col, 0.25))
        for o in (rim, face):
            o.rotation_euler = (0, a, 0)
            o.location = (math.sin(a) * -0.9 + o.location.x, -0.12 * i + o.location.y, (1 - math.cos(a)) * -1.5)
            obs.append(o)
    t = text("\u2605", 1.1, 0.06, g, font="C:/Windows/Fonts/seguisym.ttf")
    t.rotation_euler = (math.radians(90), 0, math.radians(0)); t.location = (0.45, -0.45, -0.1); obs.append(t)
    frame(sc, obs, pad=1.12, view=(0.15, -1.0, 0.2))
    save(sc, "collection")


def store():
    """STORE: a shopping bag with two handles and a coin on its front."""
    sc = clear(); obs = []
    bpy.ops.mesh.primitive_cube_add(size=1); bag = bpy.context.object
    bag.scale = (1.4, 0.7, 1.5); bevel(bag, 0.08, 4); bag.data.materials.append(mat("Bag", (0.7, 0.72, 0.75), 0.1, 0.45)); obs.append(bag)
    for x in (-0.35, 0.35):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.22, minor_radius=0.045, location=(x, 0, 0.78), rotation=(math.radians(90), 0, 0))
        h = bpy.context.object; h.data.materials.append(mat("Handle", (0.5, 0.5, 0.52), 0.6, 0.3)); obs.append(h)
    c = coin((0, -0.37, -0.05), (math.radians(90), 0, 0), GOLD()); obs.append(c)
    frame(sc, obs, pad=1.15, view=(0.3, -1.0, 0.3))
    save(sc, "store")


def medal(place):
    """Leaderboard medal: a bevelled disc in gold / silver / bronze with its place number raised on it, hung from a
    red-and-white ribbon."""
    sc = clear()
    metal = {1: ((0.95, 0.62, 0.16), 0.3), 2: ((0.78, 0.8, 0.84), 0.25), 3: ((0.72, 0.4, 0.2), 0.32)}[place]
    m = mat(f"Medal{place}", metal[0], 1.0, metal[1])
    obs = []
    for side, col in ((-1, (0.75, 0.06, 0.06)), (1, (0.92, 0.92, 0.92))):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(side * 0.28, 0.08, 1.05), rotation=(0, math.radians(side * 22), 0))
        r = bpy.context.object; r.scale = (0.38, 0.05, 1.0); r.data.materials.append(mat(f"Rib{side}", col, 0.1, 0.5)); obs.append(r)
    bpy.ops.mesh.primitive_cylinder_add(vertices=64, radius=0.9, depth=0.2, rotation=(math.radians(90), 0, 0))
    d = bevel(bpy.context.object, 0.07, 4); d.data.materials.append(m); obs.append(d)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.72, minor_radius=0.04, location=(0, -0.11, 0), rotation=(math.radians(90), 0, 0))
    ring = bpy.context.object; ring.data.materials.append(m); obs.append(ring)
    dark = mat(f"MedalNum{place}", tuple(c * 0.35 for c in metal[0]), 0.9, 0.4)
    t = text(str(place), 1.0, 0.12, dark); t.rotation_euler = (math.radians(90), 0, 0); t.location = (0, -0.14, -0.05); obs.append(t)
    frame(sc, obs, pad=1.1, view=(0.18, -1.0, 0.15))
    save(sc, f"medal_{place}")


def booster(kind):
    """LOADOUT booster pictures: damage (a brass round glowing red), health (a medkit with a red cross), ammo (a steel
    magazine with brass rounds on top), scrap (a steel gear on a gold coin)."""
    sc = clear(); obs = []
    brass = mat("Brass", (0.85, 0.6, 0.25), 1.0, 0.25)
    if kind == "damage":
        bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.32, depth=1.2, location=(0, 0, 0)); c = bevel(bpy.context.object, 0.03); c.data.materials.append(brass); obs.append(c)
        bpy.ops.mesh.primitive_cone_add(vertices=48, radius1=0.32, radius2=0.04, depth=0.7, location=(0, 0, 0.95)); t = bpy.context.object
        t.data.materials.append(mat("Tip", (0.75, 0.06, 0.03), 0.5, 0.3, (0.6, 0.05, 0.02), 0.8)); obs.append(t)
        import mathutils
        rot = mathutils.Euler((0, math.radians(35), 0))
        for o in obs: o.location.rotate(rot); o.rotation_euler = rot
    elif kind == "health":
        bpy.ops.mesh.primitive_cube_add(size=1); b = bpy.context.object; b.scale = (1.6, 0.6, 1.2); bevel(b, 0.12, 4)
        b.data.materials.append(mat("Kit", (0.92, 0.92, 0.9), 0.1, 0.4)); obs.append(b)
        red = mat("Red", (0.85, 0.05, 0.05), 0.2, 0.35, (0.8, 0.05, 0.05), 0.6)
        for sx, sz in ((0.5, 0.16), (0.16, 0.5)):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.32, 0)); c = bpy.context.object; c.scale = (sx * 1.6, 0.06, sz * 1.6); c.data.materials.append(red); obs.append(c)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.3, minor_radius=0.06, location=(0, 0, 0.66), rotation=(math.radians(90), 0, 0))
        h = bpy.context.object; h.data.materials.append(mat("Handle", (0.2, 0.2, 0.22), 0.5, 0.4)); obs.append(h)
    elif kind == "ammo":
        bpy.ops.mesh.primitive_cube_add(size=1); m = bpy.context.object; m.scale = (0.7, 0.4, 1.6); bevel(m, 0.06, 3)
        m.data.materials.append(mat("Mag", (0.18, 0.19, 0.21), 1.0, 0.3)); m.rotation_euler = (0, math.radians(-12), 0); obs.append(m)
        for i in range(3):
            bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.1, depth=0.55, location=(-0.18 + 0.18 * i, 0, 0.95), rotation=(0, math.radians(80), 0))
            r = bpy.context.object; r.data.materials.append(brass); obs.append(r)
    else:
        c = coin((0, 0.1, -0.1), (math.radians(90), 0, 0), GOLD(), star=False); c.scale = (1.6, 1.6, 1.6); obs.append(c)
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=0.55, depth=0.25, location=(0, -0.2, 0.1), rotation=(math.radians(90), 0, 0))
        g = bpy.context.object; g.data.materials.append(mat("Gear", (0.6, 0.62, 0.66), 1.0, 0.3)); obs.append(g)
        for i in range(8):
            a = 2 * math.pi * i / 8
            bpy.ops.mesh.primitive_cube_add(size=1, location=(0.62 * math.cos(a), -0.2, 0.1 + 0.62 * math.sin(a)), rotation=(0, -a, 0))
            tooth = bpy.context.object; tooth.scale = (0.22, 0.25, 0.18); tooth.data.materials.append(g.data.materials[0]); obs.append(tooth)
    frame(sc, obs, pad=1.15, view=(0.25, -1.0, 0.3))
    save(sc, "booster_" + kind)


JOBS = {"coins": lambda: coins(False), "coins_big": lambda: coins(True), "xpboost": xpboost, "lock": lock, "check": check,
        "noads": noads, "premium": premium, "battlepass": battlepass,
        "collection": collection, "store": store}
for k in ("damage", "health", "ammo", "scrap"): JOBS["booster_" + k] = (lambda q: (lambda: booster(q)))(k)
for i in range(1, 4): JOBS[f"medal_{i}"] = (lambda k: (lambda: medal(k)))(i)
for i in range(1, 6): JOBS[f"gems_{i}"] = (lambda k: (lambda: gems(k)))(i)
for name, job in JOBS.items():
    if ONLY is None or name in ONLY: job()
log("done")
