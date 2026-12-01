"""The AK's red dot sight, modelled here from primitives (no outside assets): a low clamp mount on the top cover,
an enclosed tube with a flared front hood, tinted front glass and clear rear glass, elevation / windage turrets,
a battery cap and the emissive dot.

Everything is built in the rifle's barrel frame (x right, y toward the muzzle, z up, origin at the muzzle tip), measured
from the Rifle mesh, so it sits on the gun whatever pose Gun_Rifle.blend is in. The object is parented to the rig's
Gun bone (it rides the gun in every clip).

Outputs (--export): Assets/Models/2026-11-09_Guns/Rifle/RedDot.fbx, in the Rifle mesh object's space (Unity places it
on the Gun bone through the rifle's bind pose), and RedDot.json (sight line height over the bore and distance back
from the muzzle, for WeaponData's iron-sight line-up).

Run: blender -b Blender/Gun_Rifle.blend -P Blender/reddot_build.py -- [--export] [--render DIR]
     or exec() it in a live Blender where the scene holds Rifle_Rig and Rifle.
"""
import bpy, bmesh, math, os, sys, json
import numpy as np
from mathutils import Vector, Matrix

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
OUT_DIR = PROJECT + "/Assets/Models/2026-11-09_Guns/Rifle"
MOUNT_BACK = 0.565        # sight centre this far back from the muzzle tip along the barrel (m): over the top cover's rear
BASE_TOP = 0.084          # top of the top cover there, above the bore line (m): measured, the mount sits on it
TUBE_R = 0.0165           # tube outer radius
TUBE_LEN = 0.062          # tube length
OPTIC_UP = 0.030          # optical axis above the mount base
HOOD_FLARE = 0.0025       # front hood radius growth
LENS_R = 0.0128           # glass radius
DOT_R = 0.0011            # the dot (on the front glass, seen through the rear)
SEG = 40                  # round detail
BODY_RGB = (0.035, 0.036, 0.038)    # matte black anodised
EDGE_RGB = (0.16, 0.16, 0.17)       # worn edges
COAT_RGB = (0.30, 0.55, 0.45)       # front coating tint (seen from the front)
DOT_RGB = (1.0, 0.06, 0.04)
GLASS_ALPHA = 0.22                  # how much of the coated glass shows (the game draws it see-through)
DOT_GLOW = 6.0                      # the dot's emission strength in the game

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def log(*a): print("[reddot]", *a, flush=True)
sc = bpy.context.scene
rig = next(o for o in sc.objects if o.type == "ARMATURE" and o.name.startswith("Rifle_Rig"))
gun = next(o for o in sc.objects if o.type == "MESH" and o.name == "Rifle")
# measured and built in the rig's rest pose (the bind pose Unity places it with); the bone parent carries it into any pose
_pose_was = rig.data.pose_position
rig.data.pose_position = "REST"
bpy.context.view_layer.update()

# ------------------------------------------------------------------ barrel frame from the mesh
dg = bpy.context.evaluated_depsgraph_get(); ge = gun.evaluated_get(dg); me = ge.to_mesh()
V = np.array([(ge.matrix_world @ v.co)[:] for v in me.vertices]); ge.to_mesh_clear()
mzw = rig.matrix_world @ rig.data.bones["Muzzle"].head_local
c = V.mean(0); _, _, vt = np.linalg.svd(V - c, full_matrices=False)
f = Vector(vt[0]); f = f if f.dot(mzw - Vector(c)) > 0 else -f
up = Vector((0, 0, 1)); up = (up - f * up.dot(f)).normalized()
G = rig.matrix_world @ rig.data.bones["Gun"].matrix_local
gu = (G.to_3x3() @ Vector((0, 0, 1))).normalized()                  # the gun bone's top: up must agree with it
if up.dot(gu) < 0: up = -up
r = f.cross(up).normalized(); up = r.cross(f).normalized()
P = (V - np.array(mzw)) @ np.array(f)
tip = Vector(V[P > P.max() - 0.004].mean(0))
B = Matrix((r, f, up)).transposed().to_4x4(); B.translation = tip
L = np.array([(B.inverted() @ Vector(v))[:] for v in V])
band = L[(L[:, 1] > -MOUNT_BACK - 0.04) & (L[:, 1] < -MOUNT_BACK + 0.04)]
mzb = B.inverted() @ (rig.matrix_world @ rig.data.bones["Muzzle"].head_local)
xc = float(mzb.x)          # right over the game's Muzzle line: the dot then lands on the screen centre when aiming
if len(band): BASE_TOP = float(band[:, 2].max())                                     # the mount sits on the measured top cover
log(f"barrel frame: tip {tuple(round(x, 3) for x in tip)}, top cover at the mount {BASE_TOP:.3f}, centre x {xc:+.3f}")

# ------------------------------------------------------------------ materials (preview; Unity makes its own from RedDot.json)
def mat(name, rgb, metal=0.6, rough=0.45, emit=None, alpha=1.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = 8.0
    if alpha < 1.0:
        b.inputs["Alpha"].default_value = alpha
        try: m.surface_render_method = "BLENDED"
        except Exception: pass
    return m
M_BODY = mat("RD_Body", BODY_RGB, 0.55, 0.55)
M_EDGE = mat("RD_Edge", EDGE_RGB, 0.8, 0.35)
M_GLASS = mat("RD_Glass", COAT_RGB, 0.0, 0.05, alpha=0.25)
M_DOT = mat("RD_Dot", DOT_RGB, 0.0, 0.3, emit=DOT_RGB)

# ------------------------------------------------------------------ geometry, in the barrel frame (y forward, z up)
bm = bmesh.new()
mat_index = {}
def put(mesh_fn, m, axis=None, **kw):
    """Adds a primitive to the shared bmesh with material m; faces facing along `axis` (caps) stay flat, the rest smooth."""
    before = set(bm.faces)
    mesh_fn(bm, **kw)
    idx = mat_index.setdefault(m.name, len(mat_index))
    for fc in set(bm.faces) - before:
        fc.material_index = idx
        fc.smooth = axis is not None and abs(fc.normal.normalized().dot(Vector(axis))) < 0.5
def pipe_y(bm, r_out, r_in, y0, y1, z, x=0.0, flare=0.0, seg=SEG):
    """A hollow tube along y: outer wall (its front end flared by `flare`), inner wall, end rings."""
    def ring(rad, y):
        return [bm.verts.new((x + rad * math.cos(2 * math.pi * i / seg), y, z + rad * math.sin(2 * math.pi * i / seg))) for i in range(seg)]
    o0, o1 = ring(r_out, y0), ring(r_out + flare, y1)
    i0, i1 = ring(r_in, y0), ring(r_in + flare, y1)
    # windings set so every face points out of the material (y0 is the rear end, y1 the front)
    for k in range(seg):
        n = (k + 1) % seg
        bm.faces.new((o0[k], o1[k], o1[n], o0[n]))     # outer wall, facing out
        bm.faces.new((i0[k], i0[n], i1[n], i1[k]))     # inner wall, facing the bore of the tube
        bm.faces.new((o0[k], o0[n], i0[n], i0[k]))     # rear ring, facing back
        bm.faces.new((o1[k], i1[k], i1[n], o1[n]))     # front ring, facing forward
def box(bm, size, at):
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=r["verts"]); bmesh.ops.translate(bm, vec=Vector(at), verts=r["verts"])
def tube_along_y(bm, r1, r2, y0, y1, z, x=0.0, seg=SEG):
    r = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=abs(y1 - y0))
    bmesh.ops.rotate(bm, verts=r["verts"], cent=Vector(), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))   # z axis -> +y
    bmesh.ops.translate(bm, vec=Vector((x, (y0 + y1) / 2, z)), verts=r["verts"])
def cyl_z(bm, rad, h, at, seg=24):
    r = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=rad, radius2=rad, depth=h)
    bmesh.ops.translate(bm, vec=Vector(at), verts=r["verts"])
def cyl_x(bm, rad, h, at, seg=24):
    r = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=rad, radius2=rad, depth=h)
    bmesh.ops.rotate(bm, verts=r["verts"], cent=Vector(), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    bmesh.ops.translate(bm, vec=Vector(at), verts=r["verts"])

y0 = -MOUNT_BACK - TUBE_LEN / 2; y1 = -MOUNT_BACK + TUBE_LEN / 2
zo = BASE_TOP + OPTIC_UP          # optical axis height over the bore line
# mount: clamp base on the top cover with cross ribs, a saddle up to the tube, a clamp knob on the left
put(box, M_BODY, size=(0.030, 0.070, 0.008), at=(xc, -MOUNT_BACK, BASE_TOP + 0.004))
for k in range(5):
    put(box, M_BODY, size=(0.032, 0.005, 0.004), at=(xc, -MOUNT_BACK - 0.028 + k * 0.014, BASE_TOP + 0.009))
put(box, M_BODY, size=(0.020, 0.040, zo - TUBE_R - BASE_TOP), at=(xc, -MOUNT_BACK, (BASE_TOP + 0.008 + zo - TUBE_R + 0.002) / 2))
put(cyl_x, M_EDGE, axis=(1, 0, 0), rad=0.0060, h=0.010, at=(xc - 0.020, -MOUNT_BACK - 0.012, BASE_TOP + 0.005))
# the tube (hollow): main body with a flared front hood, a raised rear eyepiece ring
put(pipe_y, M_BODY, axis=(0, 1, 0), r_out=TUBE_R, r_in=LENS_R + 0.0008, y0=y0 + 0.005, y1=y1 - 0.014, z=zo, x=xc)
put(pipe_y, M_BODY, axis=(0, 1, 0), r_out=TUBE_R, r_in=LENS_R + 0.0008, y0=y1 - 0.014, y1=y1, z=zo, x=xc, flare=HOOD_FLARE)
put(pipe_y, M_EDGE, axis=(0, 1, 0), r_out=TUBE_R + 0.0012, r_in=LENS_R + 0.0008, y0=y0, y1=y0 + 0.005, z=zo, x=xc)
# turrets: elevation on top, windage on the right (flat machined caps), battery cap on the left
put(cyl_z, M_BODY, axis=(0, 0, 1), rad=0.0080, h=0.010, at=(xc, -MOUNT_BACK - 0.004, zo + TUBE_R + 0.003))
put(cyl_z, M_EDGE, axis=(0, 0, 1), rad=0.0066, h=0.0025, at=(xc, -MOUNT_BACK - 0.004, zo + TUBE_R + 0.0092))
put(cyl_x, M_BODY, axis=(1, 0, 0), rad=0.0080, h=0.010, at=(xc + TUBE_R + 0.003, -MOUNT_BACK - 0.004, zo))
put(cyl_x, M_EDGE, axis=(1, 0, 0), rad=0.0066, h=0.0025, at=(xc + TUBE_R + 0.0092, -MOUNT_BACK - 0.004, zo))
put(cyl_x, M_BODY, axis=(1, 0, 0), rad=0.0092, h=0.012, at=(xc - TUBE_R - 0.004, -MOUNT_BACK + 0.009, zo))
# glass: front (coated) and rear (clear), set into the tube
def disc_y(bm, rad, y, z, x=0.0, seg=SEG):
    r = bmesh.ops.create_circle(bm, cap_ends=True, segments=seg, radius=rad)
    bmesh.ops.rotate(bm, verts=r["verts"], cent=Vector(), matrix=Matrix.Rotation(math.radians(-90), 3, "X"))
    bmesh.ops.translate(bm, vec=Vector((x, y, z)), verts=r["verts"])
put(disc_y, M_GLASS, rad=LENS_R, y=y1 - 0.010, z=zo, x=xc)
put(disc_y, M_GLASS, rad=LENS_R, y=y0 + 0.004, z=zo, x=xc)
# the dot, just behind the front glass, facing the eye
put(disc_y, M_DOT, rad=DOT_R, y=y1 - 0.0105, z=zo, x=xc, seg=16)

old = bpy.data.objects.get("RedDot")
if old: bpy.data.objects.remove(old, do_unlink=True)
mesh = bpy.data.meshes.new("RedDot")
bm.to_mesh(mesh); bm.free()
for name, i in sorted(mat_index.items(), key=lambda kv: kv[1]): mesh.materials.append(bpy.data.materials[name])
ob = bpy.data.objects.new("RedDot", mesh); sc.collection.objects.link(ob)
ob.matrix_world = B
# ride the Gun bone
bpy.context.view_layer.update()
Mw = ob.matrix_world.copy()
ob.parent = rig; ob.parent_type = "BONE"; ob.parent_bone = "Gun"
bpy.context.view_layer.update(); ob.matrix_world = Mw
log(f"red dot: {len(mesh.polygons)} faces, optical axis {zo:.3f} above the bore, {MOUNT_BACK:.3f} back from the muzzle")
# the game lines the gun up by its Muzzle bone: the sight line's height over that point
log(f"Muzzle bone in the barrel frame {tuple(round(x, 4) for x in mzb)}")
# the game turns the gun so its Gun bone axis (-Y) runs along the view; the barrel (and the sight line) is tilted from it
Gb = (rig.matrix_world @ rig.data.bones["Gun"].matrix_local).to_3x3().normalized()
fb = Gb.inverted() @ f
barrel_pitch = math.degrees(math.atan2(fb.z, -fb.y))
log(f"barrel tilt from the Gun bone axis: {barrel_pitch:+.2f} deg (muzzle up)")

spec = {"sightHeight": round(zo - mzb.z, 4), "sightSide": round(xc - mzb.x, 4), "sightBack": MOUNT_BACK,
        "sightPitch": round(-barrel_pitch, 2),
        "dotBack": round(MOUNT_BACK - (TUBE_LEN / 2 - 0.0105) + mzb.y, 4),
        "body": list(BODY_RGB), "edge": list(EDGE_RGB), "glass": list(COAT_RGB), "glassAlpha": GLASS_ALPHA,
        "dot": list(DOT_RGB), "dotGlow": DOT_GLOW}

if "--export" in argv:
    # in the Rifle mesh object's own space: Unity puts it on the Gun bone through the rifle's bind pose
    # vertices baked into the Rifle mesh object's own space, no object transform: Unity's rifle bind pose places it
    tmp = ob.copy(); tmp.data = ob.data.copy(); sc.collection.objects.link(tmp)
    tmp.parent = None
    tmp.data.transform(gun.matrix_world.inverted() @ Mw)
    tmp.matrix_world = Matrix.Identity(4)
    for o in bpy.context.view_layer.objects: o.select_set(False)
    tmp.select_set(True); bpy.context.view_layer.objects.active = tmp
    out = os.path.join(OUT_DIR, "RedDot.fbx")
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=False, path_mode="STRIP")
    bpy.data.objects.remove(tmp, do_unlink=True)
    with open(os.path.join(OUT_DIR, "RedDot.json"), "w") as fh: json.dump(spec, fh, indent=1)
    log("exported", out, spec)
rig.data.pose_position = _pose_was
bpy.context.view_layer.update()
