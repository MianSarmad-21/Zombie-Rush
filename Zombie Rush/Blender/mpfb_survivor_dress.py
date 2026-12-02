"""Dresses the MPFB survivor body: skin, eyes, hair and clothes from the MakeHuman asset packs, as separate meshes on
the body's rig. Reads Blender/MPFBSurvivor_Body.blend (never changes it) and the MACRO sliders in mpfb_survivor_build.py,
so it can simply be run again when the body or rig is rebuilt.

Output: Blender/MPFBSurvivor_Dressed.blend and Blender/MPFBSurvivor_Dressed_Textures/*.png (2K at most).
Run: blender -b -P Blender/mpfb_survivor_dress.py   (needs the MPFB extension; assets in Unity/Downloads)
Options after --:  nobake  (grey, for fit checks)   piece=Jacket,Trousers  (bake only these, reuse other textures)
"""
import ast
import importlib
import math
import os
import sys

import addon_utils
import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
ASSETS = os.path.join(os.path.dirname(os.path.dirname(PROJECT)), "Downloads", "MPFB_Assets_2026-12-01", "extracted")
BODY_BLEND = os.path.join(HERE, "MPFBSurvivor_Body.blend")
OUT_BLEND = os.path.join(HERE, "MPFBSurvivor_Dressed.blend")
TEX = os.path.join(HERE, "MPFBSurvivor_Dressed_Textures")
MAX_INFLUENCES = 4
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
BAKE = "nobake" not in ARGS
ONLY = next((set(a[6:].split(",")) for a in ARGS if a.startswith("piece=")), None)

# the look (user reference 2026-12-01): rugged operator, textured crop with a skin fade, even stubble, tanned skin,
# navy work jacket, dark cargo trousers, brown boots, black gloves
SHAVEN = False         # False: stubble on jaw, chin and lip
STUBBLE = 0.25         # even beard shadow under the stubble dots, 0..1
SKIN_TINT = (0.82, 0.70, 0.60)   # multiplies the skin texture (tan)
GRIME = 0.2            # dirt on the skin, 0..1
BROW_DARKEN = (0.05, 0.038, 0.03)  # eyebrow colour
# hair: "crop" = painted skin fade + layered textured top (crop_hair), "buzz" = painted only, "mesh" = short02 hair mesh
HAIR_CUT = "crop"
BUZZ_DENSITY = (0.55, 0.9)   # buzz: hair cover on the sides, on top
# crop: heights are metres below the top of the head. ridge = where the top hair starts (front, side, back),
# fade_bottom = where the fade reaches bare skin (temple, side, nape); top/back = hair height at the front and back
CROP = dict(ridge=(0.047, 0.063, 0.092), fade_bottom=(0.075, 0.140, 0.210), top=0.030, back=0.012,
            layers=4, cuts=(0.36, 0.44, 0.52, 0.60), size=1024, subdivide=0,
            colour=((0.008, 0.006, 0.004), (0.034, 0.024, 0.016)))
VEST_ON = False
CAMO = None            # woodland camo blobs [(colour, noise scale, threshold), ...] over the uniform, or None


def log(*a):
    print("[dress]", *a, flush=True)


# ---------------------------------------------------------------- scene
bpy.ops.wm.open_mainfile(filepath=BODY_BLEND)
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
if not addon_utils.check("bl_ext.user_default.mpfb")[1]:
    addon_utils.enable("bl_ext.user_default.mpfb", default_set=True)
MPFB = "bl_ext.user_default.mpfb."
HS = importlib.import_module(MPFB + "services.humanservice").HumanService
CS = importlib.import_module(MPFB + "services.clothesservice").ClothesService
Mhclo = importlib.import_module(MPFB + "entities.clothes.mhclo").Mhclo

src = ast.parse(open(os.path.join(HERE, "mpfb_survivor_build.py"), encoding="utf8").read())
def build_setting(name):
    return next(eval(compile(ast.Expression(n.value), name, "eval"), {"dict": dict}) for n in src.body
                if isinstance(n, ast.Assign) and getattr(n.targets[0], "id", "") == name)


MACRO = build_setting("MACRO")
FACE = build_setting("FACE")
TS = importlib.import_module(MPFB + "services.targetservice").TargetService
body = bpy.data.objects["MPFBSurvivor_Body"]
rig = bpy.data.objects["MPFBSurvivor"]
rig.data.pose_position = "REST"
BONES = {b.name for b in rig.data.bones if b.use_deform}

# the same human with its helper geometry: clothes are tied to those helper vertices
human = HS.create_human(macro_detail_dict=MACRO)
for k, v in FACE.items():
    TS.load_target(human, TS.target_full_path(k), weight=v, name=k)
key = human.shape_key_add(name="mix", from_mix=True)
diff = max((key.data[i].co - v.co).length for i, v in enumerate(body.data.vertices))
H_CO = [v.co.copy() for v in key.data]
human.shape_key_remove(key)
log(f"body matches the MPFB human to {diff * 1000:.3f} mm, {len(body.data.vertices)} verts")
assert diff < 0.002, "the body no longer matches MACRO and FACE: refit needs a look"

body_bvh = BVHTree.FromPolygons([v.co for v in body.data.vertices], [p.vertices for p in body.data.polygons])


# ---------------------------------------------------------------- weights
def weights_of(obj):
    names = {g.index: g.name for g in obj.vertex_groups if g.name in BONES}
    return [{names[g.group]: g.weight for g in v.groups if g.group in names and g.weight > 0} for v in obj.data.vertices]


def mix(parts):
    out = {}
    for w, d in parts:
        for k, x in d.items():
            out[k] = out.get(k, 0.0) + w * x
    return out


def poly_weights(co, verts, at):
    """Inverse-distance weights of a point on a face."""
    ds = [max((co[i] - at).length, 1e-6) ** -2 for i in verts]
    s = sum(ds)
    return [(d / s, i) for d, i in zip(ds, verts)]


BODY_W = weights_of(body)
BODY_CO = [v.co.copy() for v in body.data.vertices]
BODY_P = [list(p.vertices) for p in body.data.polygons]
HUMAN_W = list(BODY_W)
for i in range(len(BODY_W), len(H_CO)):
    loc, _, f, _ = body_bvh.find_nearest(H_CO[i])
    HUMAN_W.append(mix([(w, BODY_W[j]) for w, j in poly_weights(BODY_CO, BODY_P[f], loc)]))


def set_weights(obj, ws):
    obj.vertex_groups.clear()
    groups = {}
    for i, d in enumerate(ws):
        top = sorted(((w, n) for n, w in d.items() if w > 0.001), reverse=True)[:MAX_INFLUENCES]
        s = sum(w for w, _ in top) or 1.0
        for w, n in top:
            if n not in groups:
                groups[n] = obj.vertex_groups.new(name=n)
            groups[n].add([i], w / s, "REPLACE")


def smooth_weights(obj, ws, rounds):
    nb = [[] for _ in ws]
    for e in obj.data.edges:
        a, b = e.vertices
        nb[a].append(b)
        nb[b].append(a)
    for _ in range(rounds):
        ws = [mix([(0.5, ws[i])] + [(0.5 / len(nb[i]), ws[j]) for j in nb[i]]) if nb[i] else ws[i] for i in range(len(ws))]
    return ws


# ---------------------------------------------------------------- shape helpers
def get_co(obj):
    a = np.empty(len(obj.data.vertices) * 3)
    obj.data.vertices.foreach_get("co", a)
    return a.reshape(-1, 3)


def set_co(obj, a):
    obj.data.vertices.foreach_set("co", a.ravel())
    obj.data.update()


def smooth_field(obj, d, rounds):
    e = np.empty(len(obj.data.edges) * 2, dtype=np.int64)
    obj.data.edges.foreach_get("vertices", e)
    e = e.reshape(-1, 2)
    n = np.bincount(e.ravel(), minlength=len(d)).astype(float)
    n[n == 0] = 1
    for _ in range(rounds):
        s = np.zeros_like(d)
        np.add.at(s, e[:, 0], d[e[:, 1]])
        np.add.at(s, e[:, 1], d[e[:, 0]])
        d = 0.5 * d + 0.5 * s / n[:, None]
    return d


def smooth_space(co, d, radius):
    """Averages a displacement over everything nearby, so stacked layers (pocket, flap, cloth) move together."""
    kd = KDTree(len(co))
    for i, c in enumerate(co):
        kd.insert(c, i)
    kd.balance()
    out = np.empty_like(d)
    for i, c in enumerate(co):
        near = kd.find_range(c, radius)
        w = np.array([1.0 - r[2] / radius + 1e-3 for r in near])
        out[i] = (d[[r[1] for r in near]] * w[:, None]).sum(0) / w.sum()
    return out


def push_out(obj, bvh, floor, where=None, rounds=2):
    """Moves vertices that sit inside a surface (or closer to it than `floor`) outward."""
    for _ in range(rounds):
        co = get_co(obj)
        d = np.zeros_like(co)
        for i, c in enumerate(co):
            if where and not where(c):
                continue
            p = Vector(c)
            loc, nrm, f, dist = bvh.find_nearest(p)
            if loc is None:
                continue
            side = (p - loc).dot(nrm)
            if dist < 0.06 and side < floor:
                d[i] = nrm * (floor - side)
        soft = smooth_field(obj, d, 2)
        moved = np.abs(d).sum(1) > 0
        soft[moved] = d[moved]
        set_co(obj, co + soft)


def slim(obj, gap, keep, rounds=10, floor=0.005, space=0.0):
    """Pulls loose cloth toward the body: past `gap` metres only `keep` (number or f(co)) of the looseness stays."""
    co = get_co(obj)
    new = co.copy()
    for i, c in enumerate(co):
        p = Vector(c)
        loc, nrm, f, dist = body_bvh.find_nearest(p)
        k = keep(c) if callable(keep) else keep
        if dist > gap and (p - loc).dot(nrm) > 0:
            new[i] = loc + (p - loc) / dist * (gap + (dist - gap) * k)
    d = smooth_space(co, new - co, space) if space else smooth_field(obj, new - co, rounds)
    set_co(obj, co + d)
    push_out(obj, body_bvh, floor)


def islands(obj):
    par = list(range(len(obj.data.vertices)))

    def find(x):
        while par[x] != x:
            par[x] = par[par[x]]
            x = par[x]
        return x
    for e in obj.data.edges:
        a, b = find(e.vertices[0]), find(e.vertices[1])
        par[a] = b
    out = {}
    for i in range(len(par)):
        out.setdefault(find(i), []).append(i)
    return list(out.values())


def delete_verts(obj, ids):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in ids], context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def only(obj, *more):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in (obj,) + more:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = obj


def bvh_of(obj):
    return BVHTree.FromPolygons([v.co for v in obj.data.vertices], [p.vertices for p in obj.data.polygons])


# ---------------------------------------------------------------- loading
def asset(path):
    return os.path.join(ASSETS, *path.split("/"))


def load(name, path):
    m = Mhclo()
    m.load(asset(path))
    o = m.load_mesh(bpy.context)
    CS.fit_clothes_to_human(o, human, m)
    o.parent = None
    o.matrix_world.identity()
    o.name = o.data.name = name
    o["asset"] = path
    for p in o.data.polygons:
        p.use_smooth = True
    for n in ("sharp_edge", "sharp_face", "custom_normal"):
        if n in o.data.attributes:
            o.data.attributes.remove(o.data.attributes[n])
    ws = []
    for i in range(len(o.data.vertices)):
        v = m.verts[i]
        s = sum(v["weights"]) or 1.0
        ws.append(mix([(w / s, HUMAN_W[j]) for w, j in zip(v["weights"], v["verts"])]))
    return o, ws, [i for i in m.delverts if i < len(BODY_CO)]


def reduce_to(high, name, target):
    low = high.copy()
    low.data = high.data.copy()
    low.name = low.data.name = name
    bpy.context.scene.collection.objects.link(low)
    for _ in range(3):
        t = tris(low)
        if t <= target * 1.03:
            break
        only(low)
        mod = low.modifiers.new("dec", "DECIMATE")
        mod.ratio = target / t
        mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    return low


def reduce_split(high, name, target, flap=100):
    """Like reduce_to, but pocket flaps (islands under `flap` vertices) stay as they are, pockets lose half and the
    main cloth takes the rest of the cut, so pockets keep clean edges."""
    isl = sorted(islands(high), key=len, reverse=True)
    parts = []
    for tag, keep in (("main", isl[:1]), ("pocket", [i for i in isl[1:] if len(i) >= flap]),
                      ("flap", [i for i in isl[1:] if len(i) < flap])):
        if not keep:
            continue
        o = high.copy()
        o.data = high.data.copy()
        bpy.context.scene.collection.objects.link(o)
        inside = {i for k in keep for i in k}
        delete_verts(o, [i for i in range(len(o.data.vertices)) if i not in inside])
        parts.append((tag, o))
    used = 0
    out = []
    for tag, o in reversed(parts):
        if tag == "flap":
            low = o
        else:
            low = reduce_to(o, name + "_" + tag, tris(o) * 0.5 if tag == "pocket" else target - used)
            bpy.data.objects.remove(o, do_unlink=True)
        used += tris(low)
        out.append(low)
    main = out[-1]
    only(main, *out[:-1])
    bpy.ops.object.join()
    main.name = main.data.name = name
    return main


def carry_weights(high, ws, low, rounds=2):
    bvh = bvh_of(high)
    co = [v.co for v in high.data.vertices]
    ps = [list(p.vertices) for p in high.data.polygons]
    out = []
    for v in low.data.vertices:
        loc, _, f, _ = bvh.find_nearest(v.co)
        out.append(mix([(w, ws[j]) for w, j in poly_weights(co, ps[f], loc)]))
    set_weights(low, smooth_weights(low, out, rounds))


def finish(obj):
    for p in obj.data.polygons:
        p.use_smooth = True
    obj.parent = rig
    obj.matrix_parent_inverse = rig.matrix_world.inverted()
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = rig


def repack(obj, margin=0.004, smart=False):
    only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    if smart:
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=margin)
    else:
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.uv.average_islands_scale()
        bpy.ops.uv.pack_islands(shape_method="CONCAVE", margin=margin, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")


# ---------------------------------------------------------------- materials and baking
def principled(nt):
    return next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")


def new_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    return m


class Graph:
    """Tiny helper for node graphs."""

    def __init__(self, mat):
        self.nt = mat.node_tree
        self.geo = self.node("ShaderNodeNewGeometry")

    def node(self, kind, **kw):
        n = self.nt.nodes.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def put(self, sock, v):
        if hasattr(v, "is_output"):
            self.nt.links.new(v, sock)
        elif isinstance(v, (tuple, list)):
            sock.default_value = (*v, 1.0) if len(v) == 3 and sock.type == "RGBA" else v
        else:
            sock.default_value = v

    def noise(self, scale, detail=4.0, rough=0.6, stretch=None):
        n = self.node("ShaderNodeTexNoise")
        pos = self.geo.outputs["Position"]
        if stretch:
            m = self.node("ShaderNodeMapping")
            self.put(m.inputs["Vector"], pos)
            m.inputs["Scale"].default_value = stretch
            pos = m.outputs[0]
        self.put(n.inputs["Vector"], pos)
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n.outputs[0]

    def ramp(self, x, lo, hi, a=0.0, b=1.0):
        n = self.node("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        for s, v in zip(("Value", "From Min", "From Max", "To Min", "To Max"), (x, lo, hi, a, b)):
            self.put(n.inputs[s], v)
        return n.outputs[0]

    def math(self, op, a, b=0.0):
        n = self.node("ShaderNodeMath", operation=op)
        self.put(n.inputs[0], a)
        self.put(n.inputs[1], b)
        return n.outputs[0]

    def mixc(self, f, a, b, blend="MIX"):
        n = self.node("ShaderNodeMix", data_type="RGBA", blend_type=blend)
        rgba = [s for s in n.inputs if s.type == "RGBA"]
        self.put(next(s for s in n.inputs if s.type == "VALUE"), f)
        self.put(rgba[0], a)
        self.put(rgba[1], b)
        return next(s for s in n.outputs if s.type == "RGBA")

    def ao(self, dist):
        n = self.node("ShaderNodeAmbientOcclusion", samples=16)
        n.inputs["Distance"].default_value = dist
        return next(s for s in n.outputs if s.type == "VALUE")

    def z(self):
        n = self.node("ShaderNodeSeparateXYZ")
        self.put(n.inputs[0], self.geo.outputs["Position"])
        return n.outputs["Z"]


def worn(name, base, dark, dirt, rough, weave=900.0, mud=(0.0, 0.0), leather=False, texture=None, camo=None):
    """Worn cloth or leather: patchy dye, camo blobs, grime in folds, pale worn edges, mud toward the bottom, grain."""
    m = new_mat(name + "_src")
    g = Graph(m)
    p = principled(g.nt)
    c = g.mixc(g.ramp(g.noise(5.0, 6.0), 0.35, 0.68), dark, base)
    for colour, scale, edge in camo or []:
        c = g.mixc(g.ramp(g.noise(scale, 3.0, 0.55), edge, edge + 0.025), c, colour)
    if texture:
        t = g.node("ShaderNodeTexImage")
        t.image = texture
        c = g.mixc(0.85, c, t.outputs["Color"], "MULTIPLY")
    c = g.mixc(g.math("MULTIPLY", g.ramp(g.noise(55.0, 3.0), 0.4, 0.75), 0.35), c, tuple(x * 1.35 for x in base))
    wear = g.ramp(g.geo.outputs["Pointiness"], 0.51, 0.575)
    c = g.mixc(g.math("MULTIPLY", wear, 0.45), c, tuple(min(1.0, x * 2.2 + 0.02) for x in base))
    ao = g.ao(0.035)
    grime = g.math("MULTIPLY", g.ramp(ao, 0.9, 0.35), 0.75)
    c = g.mixc(grime, c, tuple(x * 0.25 for x in dark))
    patch = g.math("MULTIPLY", g.ramp(g.noise(9.0, 8.0, 0.7), 0.48, 0.68), 0.75)
    c = g.mixc(patch, c, dirt)
    if mud[1] > mud[0]:
        up = g.ramp(g.math("ADD", g.z(), g.math("MULTIPLY", g.noise(16.0, 6.0), 0.12)), mud[0], mud[1], 0.75, 0.0)
        c = g.mixc(up, c, tuple(x * 1.1 for x in dirt))
    em = g.node("ShaderNodeEmission")
    g.put(em.inputs["Color"], c)
    rg = g.math("ADD", rough, g.math("MULTIPLY", g.ramp(g.noise(12.0, 6.0), 0.3, 0.7), 0.12))
    if leather:
        rg = g.math("SUBTRACT", rg, g.math("MULTIPLY", wear, 0.12))
    bump = g.node("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.6
    bump.inputs["Distance"].default_value = 0.002
    g.put(bump.inputs["Height"], g.math("ADD", g.math("MULTIPLY", g.noise(weave, 1.0), 0.5),
                                        g.noise(38.0, 5.0, 0.6, None if leather else (1.0, 1.0, 0.45))))
    g.put(p.inputs["Normal"], bump.outputs[0])
    em2 = g.node("ShaderNodeEmission")
    g.put(em2.inputs["Color"], rg)
    out = next(n for n in g.nt.nodes if n.type == "OUTPUT_MATERIAL")
    m["nodes"] = "|".join((em.name, em2.name, p.name, out.name))
    return m


def set_out(m, which):
    em, em2, p, out = m["nodes"].split("|")
    n = m.node_tree.nodes
    m.node_tree.links.new(n[{"color": em, "rough": em2, "normal": p}[which]].outputs[0], n[out].inputs["Surface"])


def image(name, size, colour):
    im = bpy.data.images.get(name) or bpy.data.images.new(name, size, size)
    im.colorspace_settings.name = "sRGB" if colour else "Non-Color"
    im.filepath_raw = os.path.join(TEX, name + ".png")
    im.file_format = "PNG"
    return im


def game_mat(name, maps, alpha=False, rough=0.8):
    """The final, plain PBR material: image textures only."""
    m = new_mat("Mat_" + name)
    nt = m.node_tree
    p = principled(nt)
    p.inputs["Roughness"].default_value = rough
    for i, (kind, im) in enumerate(maps.items()):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = im
        t.location = (-700, 300 - 300 * i)
        if kind == "color":
            nt.links.new(t.outputs["Color"], p.inputs["Base Color"])
            if alpha:
                nt.links.new(t.outputs["Alpha"], p.inputs["Alpha"])
        elif kind == "rough":
            nt.links.new(t.outputs["Color"], p.inputs["Roughness"])
        elif kind == "normal":
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(t.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs[0], p.inputs["Normal"])
    return m


def bake(low, high, source, size, prefix, cage=0.012):
    """Bakes colour, roughness and normal of `source` on `high` (or on the mesh itself) into low's UVs."""
    maps = {k: image(f"{prefix}_{n}", size, k == "color") for k, n in
            (("color", "Color"), ("rough", "Roughness"), ("normal", "Normal"))}
    if not BAKE or (ONLY and low.name not in ONLY):
        for k, im in maps.items():
            if BAKE and os.path.exists(im.filepath_raw):
                im.source = "FILE"
                im.reload()
            else:
                im.generated_color = (0.5, 0.5, 1, 1) if k == "normal" else (0.3, 0.3, 0.28, 1)
        low.data.materials.clear()
        low.data.materials.append(game_mat(prefix, maps))
        return
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.render.bake.use_clear = True
    other = high is not None
    low.data.materials.clear()
    if other:
        high.data.materials.clear()
        high.data.materials.append(source)
        holder = new_mat("bake_target")
        low.data.materials.append(holder)
    else:
        holder = source
        low.data.materials.append(source)
    tn = holder.node_tree.nodes.new("ShaderNodeTexImage")
    os.makedirs(TEX, exist_ok=True)
    for k, im in maps.items():
        set_out(source, k)
        tn.image = im
        holder.node_tree.nodes.active = tn
        s.cycles.samples = 8 if k == "color" else 4
        if other:
            only(low, high)
        else:
            only(low)
        bpy.ops.object.bake(type="NORMAL" if k == "normal" else "EMIT", use_selected_to_active=other,
                            cage_extrusion=cage, max_ray_distance=cage * 2.5 if other else 0.0, margin=12)
        im.save()
        log("baked", im.name, size)
    low.data.materials.clear()
    low.data.materials.append(game_mat(prefix, maps))


# ---------------------------------------------------------------- clothes
def lerp_by(z, a, b, va, vb):
    t = min(1.0, max(0.0, (z - a) / (b - a)))
    t = t * t * (3 - 2 * t)
    return va + (vb - va) * t


done = []


def piece(name, path, target, shape, recipe, size=2048, min_size=0.0, smart=False, cage=0.012, drop=None, split=False):
    if not os.path.exists(asset(path)):
        log("MISSING", path)
        return None
    high, ws, dels = load(name + "_High", path)
    shape(high)
    if drop:
        set_weights(high, ws)
        delete_verts(high, drop(high))
        ws = weights_of(high)
    src_mesh = high
    if min_size:
        src_mesh = high.copy()
        src_mesh.data = high.data.copy()
        bpy.context.scene.collection.objects.link(src_mesh)
        co = get_co(src_mesh)
        delete_verts(src_mesh, [i for isl in islands(src_mesh) if np.ptp(co[isl], axis=0).max() < min_size for i in isl])
    low = (reduce_split if split else reduce_to)(src_mesh, name, target)
    if src_mesh is not high:
        bpy.data.objects.remove(src_mesh, do_unlink=True)
    carry_weights(high, ws, low)
    finish(low)
    if recipe:
        repack(low, smart=smart)
        bake(low, high, recipe, size, name, cage)
    log(f"PIECE {name}: {tris(low)} tris (source {tris(high)}), {len(low.data.vertices)} verts")
    if dels:
        g = body.vertex_groups.new(name="Delete." + name)
        g.add(dels, 1.0, "REPLACE")
        mod = body.modifiers.new("Delete." + name, "MASK")
        mod.vertex_group = g.name
        mod.invert_vertex_group = True
    done.append(low)
    high.hide_set(True)
    return low


def shape_jacket(o):
    slim(o, 0.012, lambda c: 0.42 - 0.2 * lerp_by(c[2], 1.36, 1.46, 0.0, 1.0) * lerp_by(abs(c[0]), 0.12, 0.2, 0.0, 1.0), 14, 0.005, 0.04)
    co = get_co(o)
    m = (co[:, 2] < 1.1) & (np.abs(co[:, 0]) < 0.34)
    co[m, 2] = 1.1 - (1.1 - co[m, 2]) * (1.1 - 0.895) / (1.1 - 0.84)
    set_co(o, co)
    push_out(o, body_bvh, 0.005)


def trouser_keep(c):
    if c[2] < 0.7:
        return lerp_by(c[2], 0.30, 0.46, 0.05, 0.16)
    return 0.16


def trouser_drop(o):
    """The cuffs inside the boots, and the two seat patches: slimmed, they bridge the legs like a web."""
    co = get_co(o)
    seat = [i for isl in islands(o) if len(isl) < 1000 and np.ptp(co[isl], axis=0)[2] > 0.25
            and abs(co[isl][:, 0].mean()) < 0.06 for i in isl]
    return sorted(set(seat) | {i for i in range(len(co)) if co[i, 2] < 0.20})


def shape_trousers(o):
    slim(o, 0.010, trouser_keep, 12, 0.004, 0.018)
    # inside the boots the cloth lies flat on the leg
    co = get_co(o)
    for i, c in enumerate(co):
        if c[2] < 0.42:
            loc, nrm, _, _ = body_bvh.find_nearest(Vector(c))
            co[i] = Vector(c).lerp(loc + nrm * 0.004, lerp_by(c[2], 0.33, 0.42, 1.0, 0.0))
    set_co(o, co)


def shape_boots(o):
    """Widens the shaft where it sits tight on the leg; both walls of the leather move together."""
    co = get_co(o)
    d = np.zeros_like(co)
    for i, c in enumerate(co):
        if c[2] > 0.14:
            loc, nrm, _, dist = body_bvh.find_nearest(Vector(c))
            side = (Vector(c) - loc).dot(nrm)
            d[i] = nrm * max(0.0, 0.013 - side) * lerp_by(c[2], 0.14, 0.20, 0.0, 1.0)
    set_co(o, co + smooth_space(co, d, 0.03) * 1.2)


def shape_gloves(o):
    push_out(o, body_bvh, 0.0015)


OLIVE = dict(base=(0.050, 0.054, 0.034), dark=(0.022, 0.025, 0.018), dirt=(0.062, 0.045, 0.028))
BROWN = dict(base=(0.090, 0.062, 0.038), dark=(0.042, 0.029, 0.019), dirt=(0.034, 0.025, 0.017))
BLACK = dict(base=(0.026, 0.024, 0.022), dark=(0.012, 0.011, 0.010), dirt=(0.050, 0.038, 0.026))
VEST = dict(base=(0.060, 0.055, 0.040), dark=(0.028, 0.027, 0.020), dirt=(0.045, 0.034, 0.022))
GLOVE = dict(base=(0.020, 0.020, 0.020), dark=(0.010, 0.010, 0.010), dirt=(0.040, 0.032, 0.024))
NAVY = dict(base=(0.026, 0.032, 0.046), dark=(0.010, 0.013, 0.020), dirt=(0.036, 0.034, 0.030))   # work jacket
DENIM = dict(base=(0.040, 0.031, 0.029), dark=(0.015, 0.012, 0.012), dirt=(0.060, 0.044, 0.030))  # dark brown-grey cargo trousers
LEATHER = dict(base=(0.075, 0.045, 0.026), dark=(0.030, 0.018, 0.011), dirt=(0.050, 0.038, 0.026))  # brown boots

# ---------------------------------------------------------------- head (before the clothes hide parts of the body)
def asset_image(path, size, name, darken=None, gamma=1.0):
    """A copy of an asset texture at `size` pixels at most, saved next to the other game textures."""
    im = bpy.data.images.load(asset(path), check_existing=False)
    w, h = im.size
    if max(w, h) > size:
        im.scale(int(w * size / max(w, h)), int(h * size / max(w, h)))
    if darken:
        px = np.empty(len(im.pixels), dtype=np.float32)
        im.pixels.foreach_get(px)
        px = px.reshape(-1, 4)
        lum = px[:, :3].mean(1, keepdims=True)
        mid = lum[px[:, 3] > 0.5].mean()
        px[:, :3] = np.clip((lum / mid) ** gamma * np.array(darken), 0, 1)
        im.pixels.foreach_set(px.ravel())
    im.name = name
    os.makedirs(TEX, exist_ok=True)
    im.filepath_raw = os.path.join(TEX, name + ".png")
    im.file_format = "PNG"
    im.save()
    return im


def head_piece(name, path, tex, size=1024, target=None, alpha=True, rough=0.6, normal=None, bumpy=1.0, shine=0.5, **kw):
    if not os.path.exists(asset(path)) or not os.path.exists(asset(tex)):
        log("MISSING", path, tex)
        return None
    o, ws, _ = load(name, path)
    if target:
        low = reduce_to(o, name + "_low", target)
        carry_weights(o, ws, low, 0)
        bpy.data.objects.remove(o, do_unlink=True)
        o = low
        o.name = o.data.name = name
    else:
        set_weights(o, ws)
    finish(o)
    maps = {"color": asset_image(tex, size, name + "_Color", **kw)}
    if normal and os.path.exists(asset(normal)):
        n = asset_image(normal, size, name + "_Normal")
        n.colorspace_settings.name = "Non-Color"
        maps["normal"] = n
    o.data.materials.clear()
    m = game_mat(name, maps, alpha=alpha, rough=rough)
    for n in m.node_tree.nodes:
        if n.type == "NORMAL_MAP":
            n.inputs["Strength"].default_value = bumpy
    spec = principled(m.node_tree).inputs.get("Specular IOR Level")
    if spec:
        spec.default_value = shine
    o.data.materials.append(m)
    log(f"PIECE {name}: {tris(o)} tris")
    done.append(o)
    return o


hair = head_piece("Hair", "hair/short02/short02.mhclo", "hair/short02/short02_diffuse.png", target=1500,
                  normal="hair/short02/short02_normal.png", rough=0.8, darken=(0.165, 0.135, 0.115), gamma=1.9, size=2048, bumpy=0.35, shine=0.2)
head_piece("Eyes", "eyes/low-poly/low-poly.mhclo", "eyes/materials/brown_eye.png", size=512, alpha=False, rough=0.15)
head_piece("Eyebrows", "eyebrows/eyebrow001/eyebrow001.mhclo", "eyebrows/eyebrow001/eyebrow001.png", size=512,
           darken=BROW_DARKEN, gamma=1.2)
head_piece("Eyelashes", "eyelashes/eyelashes02/eyelashes02.mhclo", "eyelashes/eyelashes02/eyelashes02.png", size=512)


# ---------------------------------------------------------------- crop haircut
HEAD_TOP = max(v.co.z for v in body.data.vertices)
HEAD_C = Vector((0.0, -0.05, HEAD_TOP - 0.095))     # middle of the skull


def head_turn(c):
    """0 at the forehead, 1 over the ears, 2 at the back of the head."""
    return abs(math.atan2(c.x, -(c.y - HEAD_C.y))) / (math.pi / 2)


def by_turn(c, front, side, back):
    a = head_turn(c)
    return front + (side - front) * a if a < 1.0 else side + (back - side) * (a - 1.0)


def crop_ridge(c):
    return HEAD_TOP - by_turn(c, *CROP["ridge"])


def crop_fade(c):
    """Hair cover of the painted fade: near full under the top hair, thinning to bare skin at fade_bottom."""
    bottom = HEAD_TOP - by_turn(c, *CROP["fade_bottom"])
    return lerp_by(c.z, bottom, crop_ridge(c), 0.0, 1.0)


def cut_alpha(m, cut):
    """Alpha clip in Blender's preview (Unity's material sets its own clip threshold)."""
    nt = m.node_tree
    p = principled(nt)
    link = next((l for l in nt.links if l.to_socket == p.inputs["Alpha"]), None)
    if link is None:
        return
    gt = nt.nodes.new("ShaderNodeMath")
    gt.operation = "GREATER_THAN"
    gt.inputs[1].default_value = cut
    nt.links.new(link.from_socket, gt.inputs[0])
    nt.links.new(gt.outputs[0], p.inputs["Alpha"])
    try:
        m.surface_render_method = "DITHERED"
    except (AttributeError, TypeError):
        pass


def crop_hair():
    """Short textured top: CROP["layers"] shells over the scalp, each cut from one strand texture at a higher
    threshold, so the hair thins toward its tips. Its edge fades into the painted skin fade."""
    bm = bmesh.new()
    bm.from_mesh(body.data)
    keep = {f for f in bm.faces if all(v.co.z > crop_ridge(v.co) - 0.03 for v in f.verts)}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    if CROP["subdivide"]:
        bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=CROP["subdivide"], use_grid_fill=True)
    bm.normal_update()
    base = [(v.co.copy(), v.normal.copy()) for v in bm.verts]
    me = bpy.data.meshes.new("Hair")
    bm.to_mesh(me)
    bm.free()
    for n in ("sharp_edge", "sharp_face", "custom_normal"):
        if n in me.attributes:
            me.attributes.remove(me.attributes[n])
    # one shared UV map, straight down from above, so every layer reads the same spot of the texture
    lo = Vector((min(c.x for c, _ in base), min(c.y for c, _ in base)))
    span = max(max(c.x for c, _ in base) - lo.x, max(c.y for c, _ in base) - lo.y)
    for u in list(me.uv_layers):
        me.uv_layers.remove(u)
    uv = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        c = base[loop.vertex_index][0]
        uv.data[loop.index].uv = ((c.x - lo.x) / span, (c.y - lo.y) / span)
    mask = me.attributes.new("HairMask", "FLOAT", "POINT")
    for i, (c, _) in enumerate(base):
        mask.data[i].value = lerp_by(c.z, crop_ridge(c) - 0.008, crop_ridge(c) + 0.012, 0.0, 1.0)
    src = bpy.data.objects.new("Hair_Bake", me)
    bpy.context.scene.collection.objects.link(src)
    for v, (c, n) in zip(me.vertices, base):
        v.co = c + n * 0.0015

    m = new_mat("Hair_src")
    g = Graph(m)
    p = principled(g.nt)
    strands = g.noise(260.0, 2.0, 0.5, (1.0, 0.22, 1.0))
    clumps = g.noise(60.0, 3.0)
    val = g.math("ADD", g.math("MULTIPLY", strands, 0.75), g.math("MULTIPLY", clumps, 0.25))
    hm = g.node("ShaderNodeAttribute", attribute_name="HairMask")
    val = g.math("MULTIPLY", val, hm.outputs["Fac"])
    em = g.node("ShaderNodeEmission")
    g.put(em.inputs["Color"], g.mixc(g.ramp(val, 0.3, 0.75), *CROP["colour"]))
    em2 = g.node("ShaderNodeEmission")
    g.put(em2.inputs["Color"], val)
    bump = g.node("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.5
    bump.inputs["Distance"].default_value = 0.002
    g.put(bump.inputs["Height"], strands)
    g.put(p.inputs["Normal"], bump.outputs[0])
    out = next(n for n in g.nt.nodes if n.type == "OUTPUT_MATERIAL")
    m["nodes"] = "|".join((em.name, em2.name, p.name, out.name))
    bake(src, None, m, CROP["size"], "HairCrop")
    # the strand height (baked in the "roughness" pass) becomes the alpha of an RGBA colour map
    rgb, hgt = bpy.data.images["HairCrop_Color"], bpy.data.images["HairCrop_Roughness"]
    col = rgb
    if BAKE:
        w, h = rgb.size
        a = np.empty(w * h * 4, dtype=np.float32)
        rgb.pixels.foreach_get(a)
        t = np.empty(w * h * 4, dtype=np.float32)
        hgt.pixels.foreach_get(t)
        a = a.reshape(-1, 4)
        a[:, 3] = t.reshape(-1, 4)[:, 0]
        path = rgb.filepath_raw
        rgb.name = "HairCrop_Color_rgb"
        col = bpy.data.images.new("HairCrop_Color", w, h, alpha=True)
        col.alpha_mode = "STRAIGHT"
        col.pixels.foreach_set(a.ravel())
        col.filepath_raw = path
        col.file_format = "PNG"
        col.save()
        bpy.data.images.remove(rgb)
    maps = {"color": col, "normal": bpy.data.images["HairCrop_Normal"]}
    groups = [gr.name for gr in sorted(body.vertex_groups, key=lambda gr: gr.index)]
    for k in range(1, CROP["layers"] + 1):
        lm = me.copy()
        lm.name = f"Hair_{k}"
        for v, (c, n) in zip(lm.vertices, base):
            tall = CROP["top"] + (CROP["back"] - CROP["top"]) * lerp_by(c.y, HEAD_C.y, HEAD_C.y + 0.1, 0.0, 1.0)
            grow = lerp_by(c.z, crop_ridge(c) - 0.006, crop_ridge(c) + 0.04, 0.0, 1.0)
            v.co = c + n * (0.0015 + tall * grow * k / CROP["layers"])
        lm.attributes.remove(lm.attributes["HairMask"])
        o = bpy.data.objects.new(lm.name, lm)
        bpy.context.scene.collection.objects.link(o)
        for name in groups:
            o.vertex_groups.new(name=name)
        finish(o)
        lm.materials.clear()
        gm = game_mat(f"Hair_{k}", maps, alpha=True, rough=0.55)
        cut_alpha(gm, CROP["cuts"][k - 1])
        lm.materials.append(gm)
        o["alpha_cut"] = CROP["cuts"][k - 1]       # Unity: alpha clip threshold for this layer
        done.append(o)
        log(f"PIECE {o.name}: {tris(o)} tris, alpha cut {CROP['cuts'][k - 1]}")
    bpy.data.objects.remove(src, do_unlink=True)


def skin():
    """Skin (stubble unless SHAVEN), the scalp under the hair (buzz-cut dots when BUZZ_CUT) and grime, baked into the body UVs."""
    tex = asset("skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png")
    if not os.path.exists(tex):
        log("MISSING", tex)
        return
    hb = bvh_of(hair) if hair else None
    att = body.data.attributes.new("DressMask", "FLOAT_COLOR", "POINT")
    for v, d in zip(body.data.vertices, att.data):
        x, y, z = v.co
        front = lerp_by(-y, 0.0, 0.045, 0.0, 1.0)
        top = 1.700 + 0.022 * lerp_by(abs(x), 0.025, 0.065, 0.0, 1.0)   # beard line: up from the lip to the sideburn
        jaw = lerp_by(z, 1.585, 1.63, 0.0, 1.0) * lerp_by(z, top - 0.02, top + 0.004, 1.0, 0.0) * front
        lips = max(0.0, 1.0 - (((x / 0.030) ** 2 + ((z - 1.678) / 0.013) ** 2) ** 0.5) ** 3) if y < -0.1 else 0.0
        scalp = 0.0
        if hb and z > 1.64:
            # only skin the hair really covers: straight out from the skin there is hair
            hit = hb.ray_cast(v.co + v.normal * 0.0005, v.normal, 0.03)
            deep = min((hb.find_nearest(v.co)[3]), 0.02)
            scalp = 1.0 if hit[0] is not None or deep < 0.0015 else 0.0
            scalp *= lerp_by(z, 1.805, 1.825, 0.0, 1.0) if y < -0.06 else 1.0   # the fringe hangs free of the forehead
        if HAIR_CUT == "crop":
            scalp *= crop_fade(v.co)
        d.color = (jaw * (1 - min(1.0, lips)), scalp, 0.0, 1.0)
    m = new_mat("Skin_src")
    g = Graph(m)
    p = principled(g.nt)
    t = g.node("ShaderNodeTexImage")
    t.image = bpy.data.images.load(tex)
    a = g.node("ShaderNodeAttribute", attribute_name="DressMask")
    sep = g.node("ShaderNodeSeparateColor")
    g.put(sep.inputs[0], a.outputs["Color"])
    c = g.mixc(1.0, t.outputs["Color"], SKIN_TINT, "MULTIPLY")
    grime = g.math("MULTIPLY", g.ramp(g.noise(7.0, 8.0, 0.7), 0.50, 0.75), GRIME)
    c = g.mixc(grime, c, (0.10, 0.065, 0.045))
    hairs = g.ramp(g.noise(1050.0, 1.0), 0.32, 0.66, 0.50, 0.92)
    if not SHAVEN:
        c = g.mixc(g.math("MULTIPLY", sep.outputs[0], STUBBLE), c, (0.050, 0.040, 0.034))
        c = g.mixc(g.math("MULTIPLY", sep.outputs[0], hairs), c, (0.030, 0.023, 0.019))
    if HAIR_CUT == "crop":
        # skin fade: dark hair dots, as dense as the fade mask says
        dots = g.ramp(g.noise(1400.0, 1.0), 0.30, 0.62, 0.75, 1.0)
        c = g.mixc(g.math("MULTIPLY", sep.outputs[1], dots), c, (0.011, 0.009, 0.008))
    elif HAIR_CUT == "buzz":
        # short dark hair dots over the scalp, thinner on the sides
        dots = g.ramp(g.noise(1400.0, 1.0), 0.30, 0.62, 0.55, 1.0)
        cover = g.ramp(g.z(), 1.70, 1.80, *BUZZ_DENSITY)
        c = g.mixc(g.math("MULTIPLY", g.math("MULTIPLY", sep.outputs[1], cover), dots), c, (0.018, 0.014, 0.011))
    else:
        c = g.mixc(g.math("MULTIPLY", sep.outputs[1], 0.92), c, (0.022, 0.018, 0.015))
    em = g.node("ShaderNodeEmission")
    g.put(em.inputs["Color"], c)
    em2 = g.node("ShaderNodeEmission")
    g.put(em2.inputs["Color"], g.math("ADD", 0.50, g.math("MULTIPLY", g.ramp(g.noise(20.0, 5.0), 0.3, 0.7), 0.14)))
    bump = g.node("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.30
    bump.inputs["Distance"].default_value = 0.001
    bw = g.node("ShaderNodeRGBToBW")
    g.put(bw.inputs[0], t.outputs["Color"])
    g.put(bump.inputs["Height"], g.math("ADD", g.math("MULTIPLY", bw.outputs[0], 0.8),
                                        g.math("MULTIPLY", g.noise(900.0, 2.0), 0.35)))
    g.put(p.inputs["Normal"], bump.outputs[0])
    out = next(n for n in g.nt.nodes if n.type == "OUTPUT_MATERIAL")
    m["nodes"] = "|".join((em.name, em2.name, p.name, out.name))
    bake(body, None, m, 2048, "Skin")
    body.data.attributes.remove(body.data.attributes["DressMask"])


skin()
if HAIR_CUT != "mesh" and hair:
    done.remove(hair)
    bpy.data.objects.remove(hair, do_unlink=True)
if HAIR_CUT == "crop":
    crop_hair()

piece("Trousers", "clothes/elvs_emt_uniform_pants_male/elvs_emt_uniform_pants_male.mhclo", 2500, shape_trousers,
      worn("Trousers", rough=0.8, mud=(0.2, 0.4), camo=CAMO, **DENIM), min_size=0.05,
      drop=trouser_drop)
jacket = piece("Jacket", "clothes/elvs_emt_uniform_jacket_male/elvs_emt_uniform_jacket_male.mhclo", 4900, shape_jacket,
               worn("Jacket", rough=0.78, mud=(0.80, 1.0), camo=CAMO, **NAVY), min_size=0.09, split=True)
piece("Boots", "clothes/mindfront_shoes_biker_boots_male/mindfront_shoes_biker_boots_male.mhclo", 2300, shape_boots,
      worn("Boots", rough=0.55, weave=400.0, mud=(0.0, 0.15), leather=True, **LEATHER), min_size=0.03)
piece("Gloves", "clothes/toigo_gloves_short/toigo_gloves_short.mhclo", 1200, shape_gloves,
      worn("Gloves", rough=0.62, leather=True, weave=500.0, **GLOVE), size=1024, cage=0.004)
jacket_kd = KDTree(len(jacket.data.vertices))
jacket_out = []
for v in jacket.data.vertices:
    loc, _, _, dist = body_bvh.find_nearest(v.co)
    jacket_kd.insert(loc, v.index)
    jacket_out.append(dist)
jacket_kd.balance()


def shape_vest(o):
    """Lifts every layer of the vest by the jacket's thickness at that spot, so pouches keep their shape."""
    co = get_co(o)
    d = np.zeros_like(co)
    for i, c in enumerate(co):
        loc, nrm, _, _ = body_bvh.find_nearest(Vector(c))
        thick = [jacket_out[j] for _, j, _ in jacket_kd.find_range(loc, 0.045)]
        if thick:
            d[i] = nrm * max(0.0, float(np.percentile(thick, 97)) - 0.002)
    set_co(o, co + smooth_field(o, d, 25))


vest = piece("Vest", "clothes/mindfront_tactical_vest_male/mindfront_tactical_vest_male.mhclo", 2500, shape_vest,
             worn("Vest", rough=0.8, **VEST), min_size=0.06, smart=True, cage=0.022)

for o in list(bpy.data.objects):
    if o.name.endswith("_High"):
        bpy.data.objects.remove(o, do_unlink=True)
bpy.data.objects.remove(human, do_unlink=True)

bpy.context.view_layer.update()
ev = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
log("body tris left under the clothes:", sum(len(p.vertices) - 2 for p in ev.data.polygons), "of", tris(body))
for o in done:
    mx = max(len([g for g in v.groups if g.weight > 0]) for v in o.data.vertices)
    er = max(abs(1 - sum(g.weight for g in v.groups)) for v in o.data.vertices)
    log(f"WEIGHTS {o.name}: at most {mx} bones, sum error {er:.4f}")
clothes = [o for o in done if o.name in ("Hair", "Jacket", "Trousers", "Boots", "Gloves", "Vest")]
log("clothes and hair:", sum(tris(o) for o in clothes), "tris;", sum(tris(o) for o in clothes if o.name != "Vest"), "without the vest")
if vest and not VEST_ON:
    vest.hide_set(True)      # optional piece
    vest.hide_render = True
rig.data.pose_position = "POSE"


def show_in_colour():
    """The file opens in Material Preview (Solid view shows plain grey) with its textures packed inside."""
    used = {n.image for o in bpy.data.objects if o.type == "MESH" for m in o.data.materials if m
            for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image}
    for im in used:
        if not im.packed_file:
            im.pack()
    for m in {m for o in bpy.data.objects if o.type == "MESH" for m in o.data.materials if m}:
        # Solid view with Color: Texture uses the active image node: make that the colour map
        c = next((n for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image.name.endswith("_Color")), None)
        if c:
            m.node_tree.nodes.active = c
    for screen in bpy.data.screens:
        for area in screen.areas:
            for sp in area.spaces:
                if sp.type == "VIEW_3D":
                    sp.shading.type = "MATERIAL"
                    sp.shading.color_type = "TEXTURE"
    return len(used)


log("textures packed:", show_in_colour())
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
log("saved", OUT_BLEND)
