"""The AK's red dot sight, taken from the user's Meshy "Scoped Kalashnikov" (Downloads/Guns_2026-11-29_ScopedAK) and put
on the game's own AK (Gun_Rifle.blend), so the approved AK and its first-person hold stay as they are.

Steps:
  1. import the Meshy gun, cut out the sight (box over the top cover), drop loose bits of the gun that came with it;
  2. open the sight: the glass Meshy made solid and the junk inside the tube are removed; a clean dark sleeve lines the
     bore, coated front glass, clear rear glass and the glowing dot go in;
  3. bake its look from the 4K gun texture onto its own 1024 maps (Blender/Textures/MeshySight);
  4. scale it with the gun (Meshy AK length -> ours) and mount it on our AK's top cover, its tube right over the game's
     Muzzle line, in our rig's rest pose (parented to the Gun bone);
  5. --export: Assets/Models/2026-11-09_Guns/Rifle/RedDot.fbx (in the Rifle mesh's own space) + RedDot.json (sight line
     height over the Muzzle bone, the barrel's tilt from the Gun bone, material settings, texture names) + the maps.

exec() in a live Blender whose scene holds Rifle_Rig and Rifle (Gun_Rifle.blend's objects), or:
  blender -b Blender/Gun_Rifle.blend -P Blender/meshy_sight_build.py -- [--export]
"""
import bpy, bmesh, math, os, sys, json, shutil
import numpy as np
from mathutils import Vector, Matrix

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
SRC = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-29_ScopedAK/model/Meshy_AI_Scoped_Kalashnikov_20261129_texture_fbx/Meshy_AI_Scoped_Kalashnikov_20261129_texture.fbx"
OUT_DIR = PROJECT + "/Assets/Models/2026-11-09_Guns/Rifle"
TEX_DIR = PROJECT + "/Blender/Textures/MeshySight/"
# in the Meshy gun (muzzle toward -X, up +Z, right +Y), metres
CUT_X = (-0.050, 0.100)      # the sight's span along the gun
CUT_Z = 0.1040               # just above the Meshy top cover: the mount's foot
BIT_TOP = 0.112              # loose islands that stay lower than this are gun parts, not sight
AXIS_YZ = (-0.0045, 0.134)   # the tube's axis (measured from the end rings)
LENS_R = 0.0125              # solid glass Meshy made: end-facing faces inside this radius
BORE_R = 0.0135              # anything nearer the axis than this inside the tube is junk
WALL_KEEP_R = 0.0155         # ...and non-end-facing faces inside this radius too
TUBE_X = (-0.004, 0.086)     # bezel to bezel
GLASS_X = (0.006, 0.080)     # front (coated) and rear (clear) glass
SLEEVE_R = (0.0138, 0.0150)  # the dark bore lining
GLASS_R = 0.0140
CAP_R = 0.0198              # end caps reach out under the Meshy bezel (inside ~0.0175-0.021)
CAP_X = (0.0045, 0.0785)     # tucked just inside the front and rear bezels
DOT_R = 0.0010
MESHY_LEN = 0.954            # the Meshy gun's length; ours is measured
MOUNT_BACK = 0.565           # tube centre this far back from our muzzle tip (over the top cover's rear)
BAKE = 1024
SIGHT_FORWARD = -0.08        # WeaponData.sightForward: the eye about 25 cm behind the rear glass (shouldered): the tube reads as a thin ring
GLASS_RGB, GLASS_ALPHA = (0.86, 0.92, 0.92), 0.05     # barely there: the view through a red dot is clear (the HUD draws the dot)
DOT_RGB, DOT_GLOW = (1.0, 0.06, 0.04), 6.0
SLEEVE_RGB = (0.012, 0.012, 0.013)    # matte black inside, as a real sight
SEG = 40

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def log(*a): print("[meshysight]", *a, flush=True)
sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE" and o.name.startswith("Rifle_Rig"))
gun = next(o for o in sc.objects if o.type == "MESH" and o.name == "Rifle")
pose_was = rig.data.pose_position
rig.data.pose_position = "REST"; bpy.context.view_layer.update()

# ------------------------------------------------------------------ 1. cut the sight out of the Meshy gun
for n in ("MeshySight", "RedDot"):
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=SRC)
imported = [o for o in bpy.data.objects if o not in before]
src = next(o for o in imported if o.type == "MESH")
cy, cz = AXIS_YZ
bm = bmesh.new(); bm.from_mesh(src.data); bm.transform(src.matrix_world)
keep = {f for f in bm.faces if all(CUT_X[0] <= v.co.x <= CUT_X[1] and v.co.z >= CUT_Z for v in f.verts)}
bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in keep], context="FACES")
def islands():
    seen, out = set(), []
    for f in bm.faces:
        if f in seen: continue
        stack, isl = [f], []; seen.add(f)
        while stack:
            g = stack.pop(); isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen: seen.add(h); stack.append(h)
        out.append(isl)
    return out
bits = [g for isl in islands() if max(v.co.z for g2 in isl for v in g2.verts) < BIT_TOP for g in isl]
bmesh.ops.delete(bm, geom=bits, context="FACES")
# ------------------------------------------------------------------ 2. open it
def r_of(f): c = f.calc_center_median(); return math.hypot(c.y - cy, c.z - cz)
def inside_tube(f, pad=0.006): return TUBE_X[0] - pad < f.calc_center_median().x < TUBE_X[1] + pad
lens = [f for f in bm.faces if abs(f.normal.x) > 0.8 and r_of(f) < LENS_R and inside_tube(f)]
bmesh.ops.delete(bm, geom=lens, context="FACES")
junk = [f for f in bm.faces if inside_tube(f) and (r_of(f) < BORE_R or (r_of(f) < WALL_KEEP_R and abs(f.normal.x) < 0.9))]
bmesh.ops.delete(bm, geom=junk, context="FACES")
shards = [f for f in bm.faces if GLASS_X[0] - 0.003 < f.calc_center_median().x < GLASS_X[1] + 0.003 and r_of(f) < 0.0160]
bmesh.ops.delete(bm, geom=shards, context="FACES")
# long thin slivers stretched across an opening: their centre sits near the rim, but an edge passes near the axis
def edge_near_axis(f):
    best = 1.0
    for e in f.edges:
        a = Vector((e.verts[0].co.y - cy, e.verts[0].co.z - cz)); b = Vector((e.verts[1].co.y - cy, e.verts[1].co.z - cz))
        d = b - a; t = 0.0 if d.length_squared < 1e-12 else max(0.0, min(1.0, -a.dot(d) / d.length_squared))
        best = min(best, (a + d * t).length)
    return best
slivers = [f for f in bm.faces if inside_tube(f, 0.010) and edge_near_axis(f) < GLASS_R * 0.9]
bmesh.ops.delete(bm, geom=slivers, context="FACES")
shards += slivers
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
log(f"cut: {len(bm.faces)} faces kept; removed {len(bits)} gun bits, {len(lens)} solid glass, {len(junk) + len(shards)} junk")
src_mat = src.data.materials[0]
for o in imported: bpy.data.objects.remove(o, do_unlink=True)

def mat(name, rgb, alpha=1.0, emit=None, rough=0.5):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Alpha"].default_value = alpha
    if emit: b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = 8.0
    return m
for m_ in [m_ for m_ in bpy.data.materials if m_.name.startswith("MS_") and m_.users == 0]: bpy.data.materials.remove(m_)
if "MS_Body" in bpy.data.materials: bpy.data.materials["MS_Body"].name = "MS_Body_old"
body = src_mat.copy(); body.name = "MS_Body"     # exact names: Unity maps its materials by them
mats = [body, mat("MS_Sleeve", SLEEVE_RGB), mat("MS_Glass", GLASS_RGB, GLASS_ALPHA, rough=0.05), mat("MS_Dot", DOT_RGB, emit=DOT_RGB)]
for f in bm.faces: f.material_index = 0
def ring(rad, x): return [bm.verts.new((x, cy + rad * math.cos(2 * math.pi * i / SEG), cz + rad * math.sin(2 * math.pi * i / SEG))) for i in range(SEG)]
r_in, r_out = SLEEVE_R
i0, i1, o0, o1 = ring(r_in, TUBE_X[0]), ring(r_in, TUBE_X[1]), ring(r_out, TUBE_X[0]), ring(r_out, TUBE_X[1])
for k in range(SEG):
    n = (k + 1) % SEG
    # outer skin only: it closes the tube seen from outside, while from the eye (looking through) its faces point away
    # and are not drawn, so aiming shows an open window framed by the two bezels instead of a tunnel
    f = bm.faces.new((o0[k], o0[n], o1[n], o1[k])); f.material_index = 1; f.smooth = True
    f = bm.faces.new((i0[k], i1[k], i1[n], i0[n])); f.material_index = 1; f.smooth = True   # inner wall: the tube reads solid at the hip
for x in GLASS_X:
    f = bm.faces.new(ring(GLASS_R, x)); f.material_index = 2
# end caps: solid rings from the tube out to the Meshy shell at both ends, so nothing shows through between them
for x, toward_eye in ((CAP_X[1], True), (CAP_X[0], False)):
    ci, co = ring(SLEEVE_R[0], x), ring(CAP_R, x)
    for k in range(SEG):
        n = (k + 1) % SEG
        quad = (co[k], co[n], ci[n], ci[k]) if toward_eye else (co[k], ci[k], ci[n], co[n])
        f = bm.faces.new(quad); f.material_index = 1
# a clean front lip facing the eye: the window's inner frame (the Meshy bezel there has gaps once the slivers go)
lip_x = GLASS_X[0] - 0.0015
li, lo = ring(GLASS_R - 0.0004, lip_x), ring(SLEEVE_R[1] + 0.0012, lip_x)
for k in range(SEG):
    n = (k + 1) % SEG
    f = bm.faces.new((lo[k], lo[n], li[n], li[k])); f.material_index = 1     # wound to face +x: back toward the eye
# no dot in the model: the HUD draws a crisp one at the aim point (RedDotReticleUI)
me = bpy.data.meshes.new("MeshySight"); bm.to_mesh(me); bm.free()
for m in mats: me.materials.append(m)
ob = bpy.data.objects.new("MeshySight", me); sc.collection.objects.link(ob)

# ------------------------------------------------------------------ 3. its own maps
src_uv = me.uv_layers[0].name
me.uv_layers.new(name="SightUV"); me.uv_layers.active = me.uv_layers["SightUV"]
for o in bpy.context.view_layer.objects: o.select_set(False)
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01); bpy.ops.object.mode_set(mode="OBJECT")
nt = body.node_tree
uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = src_uv
for n in [n for n in nt.nodes if n.type == "TEX_IMAGE"]: nt.links.new(uvn.outputs["UV"], n.inputs["Vector"])
bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"); outn = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
os.makedirs(TEX_DIR, exist_ok=True)
eng = sc.render.engine
try: sc.render.engine = "CYCLES"
except TypeError: pass
sc.cycles.samples = 4
def bake(name, kind, socket=None, noncolor=False):
    img = bpy.data.images.get(name) or bpy.data.images.new(name, BAKE, BAKE, alpha=False)
    img.colorspace_settings.name = "Non-Color" if noncolor else "sRGB"
    added = []
    for m in me.materials:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img; m.node_tree.nodes.active = t; added.append((m, t))
    keep_s = outn.inputs["Surface"].links[0].from_socket; em = None
    if kind == "EMIT":
        em = nt.nodes.new("ShaderNodeEmission")
        if bsdf.inputs[socket].is_linked: nt.links.new(bsdf.inputs[socket].links[0].from_socket, em.inputs["Color"])
        nt.links.new(em.outputs["Emission"], outn.inputs["Surface"])
    bpy.ops.object.bake(type=kind, normal_space="TANGENT", margin=8, use_clear=True)
    if em: nt.links.new(keep_s, outn.inputs["Surface"]); nt.nodes.remove(em)
    for m, t in added: m.node_tree.nodes.remove(t)
    img.filepath_raw = TEX_DIR + name + ".png"; img.file_format = "PNG"; img.save()
    return img
imgs = {k: bake(f"MeshySight_{k}", kind, sock, nc) for k, kind, sock, nc in
        (("Albedo", "EMIT", "Base Color", False), ("Metallic", "EMIT", "Metallic", True), ("Roughness", "EMIT", "Roughness", True), ("Normal", "NORMAL", None, True))}
sc.render.engine = eng
# Unity's metallic map: metal in RGB, smoothness (1 - roughness) in alpha
def px(img): return np.array(img.pixels[:], np.float32).reshape(img.size[1], img.size[0], 4)
ms = px(imgs["Metallic"]).copy(); ms[..., 3] = 1.0 - px(imgs["Roughness"])[..., 0]
msi = bpy.data.images.get("MeshySight_MetalSmooth") or bpy.data.images.new("MeshySight_MetalSmooth", BAKE, BAKE, alpha=True)
msi.colorspace_settings.name = "Non-Color"; msi.pixels.foreach_set(ms.ravel())
msi.filepath_raw = TEX_DIR + "MeshySight_MetalSmooth.png"; msi.file_format = "PNG"; msi.save()
# the preview material reads the baked maps on the new UVs
for n in [n for n in nt.nodes if n.type in ("TEX_IMAGE", "UVMAP", "NORMAL_MAP")]: nt.nodes.remove(n)
def tex(k):
    n = nt.nodes.new("ShaderNodeTexImage"); n.image = imgs[k]; return n
nt.links.new(tex("Albedo").outputs["Color"], bsdf.inputs["Base Color"])
nt.links.new(tex("Metallic").outputs["Color"], bsdf.inputs["Metallic"])
nt.links.new(tex("Roughness").outputs["Color"], bsdf.inputs["Roughness"])
nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(tex("Normal").outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
me.uv_layers.remove(me.uv_layers[src_uv])
log("baked", ", ".join(imgs), "into", TEX_DIR)

# ------------------------------------------------------------------ 4. onto our AK
dg = bpy.context.evaluated_depsgraph_get(); ge = gun.evaluated_get(dg); gm = ge.to_mesh()
V = np.array([(ge.matrix_world @ v.co)[:] for v in gm.vertices]); ge.to_mesh_clear()
mzw = rig.matrix_world @ rig.data.bones["Muzzle"].head_local
c = V.mean(0); _, _, vt = np.linalg.svd(V - c, full_matrices=False)
f = Vector(vt[0]); f = f if f.dot(mzw - Vector(c)) > 0 else -f
Gb = (rig.matrix_world @ rig.data.bones["Gun"].matrix_local).to_3x3().normalized()
up = (Gb @ Vector((0, 0, 1))); up = (up - f * up.dot(f)).normalized()
r = f.cross(up).normalized()
P = (V - np.array(mzw)) @ np.array(f)
tip = Vector(V[P > P.max() - 0.004].mean(0))
B = Matrix((r, f, up)).transposed().to_4x4(); B.translation = tip
L = np.array([(B.inverted() @ Vector(v))[:] for v in V])
ours_len = float(L[:, 1].max() - L[:, 1].min())
band = L[(L[:, 1] > -MOUNT_BACK - 0.04) & (L[:, 1] < -MOUNT_BACK + 0.04)]
base_top = float(band[:, 2].max())
# the top cover's own centre line (its top surface, side to side): the sight sits square on the gun
topv = band[band[:, 2] > base_top - 0.006]
cover_x = float((topv[:, 0].min() + topv[:, 0].max()) / 2)
mzb = B.inverted() @ mzw
k = ours_len / MESHY_LEN
xmid = 0.5 * (min(v.co.x for v in me.vertices) + max(v.co.x for v in me.vertices))
# Meshy (x back, y right, z up) -> barrel frame (x right, y toward the muzzle, z up)
T = (Matrix.Translation((cover_x, -MOUNT_BACK, base_top)) @ Matrix.Scale(k, 4) @
     Matrix(((0, 1, 0, -cy), (-1, 0, 0, xmid), (0, 0, 1, -CUT_Z), (0, 0, 0, 1))))
me.transform(T)
ob.matrix_world = B
bpy.context.view_layer.update()
Mw = ob.matrix_world.copy()
ob.parent = rig; ob.parent_type = "BONE"; ob.parent_bone = "Gun"; bpy.context.view_layer.update(); ob.matrix_world = Mw
sight_h = (cz - CUT_Z) * k + base_top - mzb.z
fb = Gb.inverted() @ f
barrel_pitch = math.degrees(math.atan2(fb.z, -fb.y))
log(f"on our AK: scale {k:.3f}, top cover {base_top:.3f} centre x {cover_x:+.4f} (muzzle bone x {mzb.x:+.4f}), sight line {sight_h:.3f} over the Muzzle bone, barrel tilt {barrel_pitch:+.2f} deg")

spec = {"sightHeight": round(sight_h, 4), "sightPitch": round(-barrel_pitch, 2), "sightForward": SIGHT_FORWARD, "sightBack": MOUNT_BACK,
        "albedo": "MeshySight_Albedo.png", "normal": "MeshySight_Normal.png", "metalSmooth": "MeshySight_MetalSmooth.png",
        "bodyMaterial": "MS_Body", "sleeveMaterial": "MS_Sleeve",
        "glassMaterial": "MS_Glass", "dotMaterial": "MS_Dot",
        "sleeve": list(SLEEVE_RGB), "glass": list(GLASS_RGB), "glassAlpha": GLASS_ALPHA, "dot": list(DOT_RGB), "dotGlow": DOT_GLOW}
if "--export" in argv:
    tmp = ob.copy(); tmp.data = ob.data.copy(); sc.collection.objects.link(tmp)
    tmp.parent = None; tmp.data.transform(gun.matrix_world.inverted() @ Mw); tmp.matrix_world = Matrix.Identity(4)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    tmp.select_set(True); bpy.context.view_layer.objects.active = tmp
    out = os.path.join(OUT_DIR, "RedDot.fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, path_mode="STRIP")
    bpy.data.objects.remove(tmp, do_unlink=True)
    for k_ in ("albedo", "normal", "metalSmooth"): shutil.copyfile(TEX_DIR + spec[k_], os.path.join(OUT_DIR, spec[k_]))
    with open(os.path.join(OUT_DIR, "RedDot.json"), "w") as fh: json.dump(spec, fh, indent=1)
    log("exported", out)
rig.data.pose_position = pose_was; bpy.context.view_layer.update()
