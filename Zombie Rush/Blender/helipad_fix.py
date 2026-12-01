"""Helipad clean-up and railing (2026-11-28), applied on top of FortressHaven.fbx (made by fortress_base.py).

Run inside Blender (live, via MCP) or headless:
    blender -b --factory-startup -P Blender/helipad_fix.py
Re-run it after fortress_base.py --write, which rebuilds FortressHaven.fbx without these fixes.

1. Removes Meshy leftovers round the helipad from the Fortress mesh: thin diagonal blades and spikes hanging from
   under the pad deck, slanted one-sided sheets just under the pad edge and a loose cable (from below they read as
   floating glass panels). Judged per loose piece: <= 24 faces, near the pad, long and narrow along a diagonal axis,
   and open or paper thin. Walls, pipes, posts and stair rails are kept.
2. Evens out the deck round the pad: Meshy's roof slabs stuck out 1 to 5 m depending on the side; they are cut
   back to an octagon (LEDGE_R) and HelipadLedge, an even concrete octagon ring with a clean fascia, sits under the
   pad edge out to that octagon.
3. Adds HelipadNet: a helipad safety net round the ledge: steel outrigger arms from under its edge, braced from
   below, carrying a diamond wire mesh shelf (Helipad_Net.png, alpha) that runs 1.6 m out into the air, rising a
   little and turned up at the rim. Open where the steel stairs come up. Materials Helipad_Frame (plain steel) + Helipad_Net.
4. Removes Meshy's lumpy olive props (drums, crates, bags) from the terraces, saving their spots for Unity, which
   puts real props there (FortressHaven.prefab > BaseDressing).
5. Closes the holes in the terrace floor over the hall with RoomCap (concrete, Ext_Concrete).
6. Makes the see-through walls solid: one-sided wall panels facing inward get a flipped copy (double_side_walls).
7. Rebuilds the yard walls: strips Meshy's broken yard walls, low stone walls and panels (open sky above them) and
   builds YardWall, one clean mitered wall round the yard edge (stone base, concrete body, coping) with gate pillars.
8. Exports FortressHaven.fbx again with fortress_base.py's export settings (object rotations applied first, so the
   Unity-side transforms stay at zero). A backup of the previous FBX goes to Backups/<date>_FortressHaven/.
The Unity prefab Assets/Prefabs/Base/FortressHaven.prefab has a HelipadNet child (MeshFilter, MeshRenderer with
Helipad_Frame + Helipad_Net (URP Lit, alpha clip, both faces), MeshCollider) pointing at the HelipadNet mesh, and a HelipadLedge child (Ext_Concrete, MeshCollider).
"""
import math
import os
import shutil

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/"
FBX = PROJECT + "Assets/Models/2026-11-17_FortressHaven/FortressHaven.fbx"
BACKUP = PROJECT + "Backups/2026-11-28_FortressHaven/FortressHaven.fbx"

PAD_C = Vector((-2.11, -5.98, 0))   # pad centre, Blender world (fortress_base.py helipad_spot)
PAD_TOP = 11.72                     # pad slab top
PAD_R = 7.0                         # octagon inradius (fortress_base.PAD_R); its corners are at 22.5 + 45 i degrees
STAIR_GAP = (-0.6, 2.4)             # no net here: side 0 (+X), metres along it from its middle; the stairs come up
LEDGE_R = 7.2                       # the uneven roof slabs are cut back to this octagon (inradius): just past the pad edge
LEDGE_TOP = -0.2                    # fascia ring under the pad edge: top, metres vs the pad top
LEDGE_T = 0.35                      # fascia thickness
NET_R = PAD_R + 0.02                # the net hangs from the pad's own edge (inradius)
NET_PROFILE = [(0.0, -0.08), (1.45, 0.02), (1.65, 0.3)]  # (metres out from the pad edge, height vs the pad top):
                                                         # nearly flat, rising a little, turned up at the rim
ARM_STEP = 1.2                      # outrigger arm spacing along the edge, metres
ARM_W, ARM_H = 0.14, 0.05           # arms: wide flat steel sections
ARM_BRACKET = 0.7                   # triangular bracket under each arm reaches this far out
NET_TILE = 0.45                     # one net texture tile covers this many metres
NET_CELLS, NET_WIRE = 6, 0.13       # diamonds per tile, wire thickness (share of a diamond): thick enough to read at a distance
NET_PNG = PROJECT + "Assets/Models/2026-11-17_FortressHaven/Helipad_Net.png"
SPOTS_JSON = PROJECT + "Assets/Models/2026-11-17_FortressHaven/FortressHaven_PropSpots.json"
WALL_SCAN_ELEV = (0, 15, 35, 55)    # view heights (degrees above level) the wall scan looks from
YARD_TOP = 4.3                      # yard walls: loose pieces whose top is below this, with open sky above
YARD_WALL_INSET = 0.35              # new yard wall centre line, metres in from the slab edge
YARD_WALL_T = 0.5                   # its thickness
YARD_WALL_STONE = 0.9               # stone base up to here (from 1 m below the yard floor)
YARD_WALL_H = 2.3                   # concrete body up to here; coping on top
YARD_WALL_SIMPLIFY = 0.35           # outline straightened to within this, metres
YARD_WALL_JUMP = 0.8                # the edge moving in or out more than this between two degrees breaks the wall
GRATING_WALL_AREA = 0.8             # Ext_Steel wall faces bigger than this (m2) become concrete
LOW_ROOF_MAX = 2.6                  # flat roofs over the yard lower than this (head height) are removed
YARD_FLOOR_TOP = -0.015             # YardFloor top: just under the yard floor (0), fills its holes
GROUND_TRIM_TOP = 0.4               # base ground below this, outside the yard wall, is cut away
GROUND_TRIM_MARGIN = 0.2            # ...past the wall's outline by more than this (metres)
YARD_WALL_MIN_RUN = 1.5             # wall stubs shorter than this are left out
GATE_Y = (-3.1, 1.75)               # gate openings (Blender y) on the +x and -x sides of the yard wall
EXT_TILES = dict(Stone=1.5, ConcreteDark=3.0, Concrete=3.0, Ground=3.2)   # metres per texture tile (fortress_base.EXT_TILE)
CAP_TOP = 5.12                      # hall roof cap top: just under the terrace floor over the hall (5.16)
# back walk (the strip of yard behind the hall, north side): fix_back_walk()
BRACE = ((-1.64, 7.33, 8.33), (0.97, 9.10, 5.81))   # Meshy's stray diagonal brace from the upper ledge to the hall roof
BRACE_R = 0.15                                      # faces within this of that line go
STUB_BOX = ((0.8, 9.2, 0.5), (7.4, 9.7, 4.4))        # small steel brackets sticking out of the hall's back wall
STUB_MAX = 0.6                                      # ...pieces no bigger than this (m)
ROOF_RAIL_BOX = ((0.7, 8.9, 5.1), (7.0, 9.35, 5.95))  # Meshy's low broken rail on the hall roof's back edge
ROOF_RAIL = dict(x=(0.95, 6.86), y=9.13, z=5.17)    # the new railing there
RAIL_H, RAIL_STEP, RAIL_POST, RAIL_BAR = 1.0, 1.4, 0.05, 0.04   # railing height, post spacing, post and bar size
BACK_SKIN = dict(y=9.315, x=(-11.55, 9.86), z=(0.0, 4.46))      # outside face over the hall room's back wall
WALK_LANDING = dict(x=(-1.55, 0.9), y=(12.45, 13.65), top=2.25, t=0.2)   # landing under the stair's foot
WALK_FLIGHT = dict(steps=12, run=0.27, y=(12.5, 13.6))  # second flight from the landing east down to the yard
WALK_STRINGER = (0.06, 0.24)                            # stringer width and depth


def log(*a):
    print("[helipad]", *a, flush=True)


def load():
    sc = bpy.data.scenes.get("ZR_Helipad") or bpy.data.scenes.new("ZR_Helipad")
    if bpy.context.window is not None: bpy.context.window.scene = sc
    for o in list(sc.objects): bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=FBX)
    return sc


def is_junk(P, fs):
    c = P.mean(0)
    if c[2] < 7.5 or c[2] > 11.7 or np.linalg.norm(c[:2] - np.array(PAD_C[:2])) > 13.5: return False
    w, V = np.linalg.eigh(np.cov((P - c).T) + 1e-9 * np.eye(3)); ext = (P - c) @ V
    L, W, T = np.ptp(ext[:, 2]), np.ptp(ext[:, 1]), np.ptp(ext[:, 0]); dz = abs(V[2, 2])
    open_ = any(e.is_boundary for q in fs for e in q.edges)
    blade = L > 0.7 and W < 0.45 * L and 0.2 < dz < 0.97 and (open_ or W < 0.25 or T < 0.1)
    # slanted one-sided sheets and a stray cable right under the pad edge
    nrm = sum(((q.normal * q.calc_area()) for q in fs), Vector())
    nz = abs(nrm.normalized().z) if nrm.length > 0 else 0
    sheet = len(fs) <= 12 and open_ and 0.15 < nz < 0.93 and P[:, 2].max() > 9.8
    cable = len(fs) <= 4 and L > 3 and W < 0.2 and T < 0.2
    return blade or sheet or cable


def clean_fortress():
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data)
    world = bm.copy(); world.transform(f.matrix_world); world.faces.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    seen, kill = set(), set()
    for f0 in world.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        if len(fs) > 24: continue
        P = np.array([list(v.co) for v in {v for q in fs for v in q.verts}])
        if len(P) >= 3 and is_junk(P, fs): kill.update(q.index for q in fs)
    world.free()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(kill)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("removed", len(kill), "faces of Meshy leftovers round the pad")


def net_texture(size=512, cells=8, wire=0.07):
    """Diamond wire mesh (cable net) with alpha: `cells` diamonds across the tile, wires `wire` of a cell thick."""
    y, x = np.mgrid[0:size, 0:size] / size * cells
    a = np.abs(((x + y) % 1.0) - 0.5); b = np.abs(((x - y) % 1.0) - 0.5)
    d = np.minimum(0.5 - a, 0.5 - b)                         # distance to the nearest wire, in cells
    alpha = np.clip((wire - d) / (wire * 0.35), 0, 1)
    shade = 0.55 + 0.45 * np.clip(1 - d / wire, 0, 1)         # round wire: lighter on its crown
    img = np.zeros((size, size, 4), np.float32)
    img[..., 0], img[..., 1], img[..., 2] = 0.78 * shade, 0.79 * shade, 0.80 * shade   # stainless steel
    img[..., 3] = alpha
    im = bpy.data.images.get("Helipad_Net") or bpy.data.images.new("Helipad_Net", size, size, alpha=True)
    im.pixels.foreach_set(img.ravel())
    im.filepath_raw = NET_PNG; im.file_format = "PNG"
    try: im.save(filepath=NET_PNG)
    except TypeError: im.save()
    log("net texture", NET_PNG)


def trim_platform():
    """Cuts the roof slabs round the pad back to an even octagon (LEDGE_R): Meshy's slabs stuck out 1 to 5 m
    depending on the side. Only thin slab pieces at pad-deck height are cut (walls and boxes below or beside stay)."""
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data); bm.transform(f.matrix_world); bm.faces.ensure_lookup_table()
    tag = bm.faces.layers.int.get("zr_trim") or bm.faces.layers.int.new("zr_trim")
    seen, n_slab = set(), 0
    for f0 in bm.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        P = np.array([list(v.co) for v in {v for q in fs for v in q.verts}])
        c = P.mean(0)
        if (P[:, 2].min() > 10.6 and P[:, 2].max() < 11.7 and np.ptp(P[:, 2]) < 0.75 and np.ptp(P[:, :2], 0).max() > 4
                and np.linalg.norm(c[:2] - np.array(PAD_C[:2])) < 12):
            for q in fs: q[tag] = 1
            n_slab += 1
    for i in range(8):
        n = Vector((math.cos(math.radians(45 * i)), math.sin(math.radians(45 * i)), 0))
        geom = [q for q in bm.faces if q[tag]]
        geom = list({e for q in geom for e in q.edges}) + list({v for q in geom for v in q.verts}) + geom
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=PAD_C + n * LEDGE_R, plane_no=n, clear_outer=True)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.transform(f.matrix_world.inverted())
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("trimmed", n_slab, "roof slabs to the", LEDGE_R, "m octagon")


def build_ledge():
    """An even helideck ledge: an octagon ring slab from under the pad out to LEDGE_R, top LEDGE_TOP, with a clean
    fascia all round (covers what is left of the uneven roof under it)."""
    old = bpy.data.objects.get("HelipadLedge")
    if old: bpy.data.objects.remove(old, do_unlink=True)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    r_in, r_out = PAD_R - 0.4, LEDGE_R
    top, bot = PAD_TOP + LEDGE_TOP, PAD_TOP + LEDGE_TOP - LEDGE_T
    k = 1 / math.cos(math.radians(22.5))
    def ring(r, z): return [bm.verts.new(PAD_C + Vector((math.cos(math.radians(22.5 + 45 * i)), math.sin(math.radians(22.5 + 45 * i)), 0)) * r * k + Vector((0, 0, z))) for i in range(8)]
    ti, to, bo, bi = ring(r_in, top), ring(r_out, top), ring(r_out, bot), ring(r_in, bot)
    for i in range(8):
        j = (i + 1) % 8
        for quad in ((ti[i], to[i], to[j], ti[j]), (to[i], bo[i], bo[j], to[j]), (bo[i], bi[i], bi[j], bo[j]), (bi[i], ti[i], ti[j], bi[j])):
            bm.faces.new(quad)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:   # UVs: concrete tiles of 2 m
        n = f.normal
        for l in f.loops:
            p = l.vert.co
            l[uvl].uv = (p.x * 0.5, p.y * 0.5) if abs(n.z) > 0.7 else ((p.x + p.y) * 0.5, p.z * 0.5)
    me = bpy.data.meshes.new("HelipadLedge"); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new("HelipadLedge", me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(bpy.data.materials["Ext_Concrete"])
    log("ledge", len(me.polygons), "faces")


def build_net():
    """Helipad safety net round the pad's own edge (like a rooftop helideck): wide flat steel outrigger arms with a
    triangular bracket under each, round tubes along the inner edge, the fold and the rim, and a fine stainless wire
    mesh (Helipad_Net.png, alpha) that runs out nearly flat and turns up at the rim (NET_PROFILE). Open where the
    stairs come up (STAIR_GAP, along side 0)."""
    for name in ("HelipadRail", "HelipadNet"):
        old = bpy.data.objects.get(name)
        if old: bpy.data.objects.remove(old, do_unlink=True)
    net_texture(cells=NET_CELLS, wire=NET_WIRE)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    tan = math.tan(math.radians(22.5))

    def P(i, u, d, z):
        """Side i (faces 45 i deg), u in -1..1 along it, d metres out from the pad edge, height z vs the pad top."""
        n = Vector((math.cos(math.radians(45 * i)), math.sin(math.radians(45 * i)), 0))
        t = Vector((-n.y, n.x, 0))
        r = NET_R + d
        q = PAD_C + n * r + t * (u * r * tan)
        return Vector((q.x, q.y, PAD_TOP + z))

    def frame(x):
        z = Vector((0, 0, 1)) if abs(x.z) < 0.99 else Vector((1, 0, 0))
        y = z.cross(x).normalized()
        return y, x.cross(y).normalized()

    def box(a, b, w, h):
        """Rectangular steel section from a to b: w across, h tall."""
        dv = b - a
        if dv.length < 1e-4: return
        y, z = frame(dv.normalized())
        cs = [y * sy * w / 2 + z * sz * h / 2 for sy, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        v0 = [bm.verts.new(a + c) for c in cs]; v1 = [bm.verts.new(b + c) for c in cs]
        for k in range(4): bm.faces.new((v0[k], v0[(k + 1) % 4], v1[(k + 1) % 4], v1[k]))
        bm.faces.new(v0[::-1]); bm.faces.new(v1)

    def tube(pts, r, sides=8):
        """Round tube through a polyline (no end caps where it continues)."""
        rings = []
        for k, p in enumerate(pts):
            a = pts[max(0, k - 1)]; b = pts[min(len(pts) - 1, k + 1)]
            y, z = frame((b - a).normalized())
            rings.append([bm.verts.new(p + (y * math.cos(2 * math.pi * s / sides) + z * math.sin(2 * math.pi * s / sides)) * r) for s in range(sides)])
        for r0, r1 in zip(rings, rings[1:]):
            for s in range(sides): bm.faces.new((r0[s], r0[(s + 1) % sides], r1[(s + 1) % sides], r1[s]))
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])

    def gusset(i, u):
        """Triangular bracket plate under an arm: against the pad edge, out under the arm."""
        th = 0.03
        a, b, c = P(i, u, -0.05, NET_PROFILE[0][1] - 0.06), P(i, u, ARM_BRACKET, NET_PROFILE[0][1] - 0.06), P(i, u, -0.05, NET_PROFILE[0][1] - 0.55)
        n = (b - a).cross(c - a).normalized() * th / 2
        f0 = [bm.verts.new(p + n) for p in (a, b, c)]; f1 = [bm.verts.new(p - n) for p in (a, b, c)]
        bm.faces.new(f0); bm.faces.new(f1[::-1])
        for k in range(3): bm.faces.new((f0[k], f1[k], f1[(k + 1) % 3], f0[(k + 1) % 3]))

    prof = NET_PROFILE
    half = NET_R * tan
    gap = (STAIR_GAP[0] / half, STAIR_GAP[1] / half)
    net_faces = []
    lines = {0: [], 1: [], 2: []}      # tube polylines per profile point, per span
    for i in range(8):
        spans = [(-1.0, gap[0]), (gap[1], 1.0)] if i == 0 else [(-1.0, 1.0)]
        for u0, u1 in spans:
            for s in range(len(prof) - 1):
                (da, za), (db, zb) = prof[s], prof[s + 1]
                quad = [P(i, u0, da, za), P(i, u1, da, za), P(i, u1, db, zb), P(i, u0, db, zb)]
                f = bm.faces.new([bm.verts.new(v) for v in quad]); net_faces.append(f)
                va = sum(math.hypot(prof[j + 1][0] - prof[j][0], prof[j + 1][1] - prof[j][1]) for j in range(s))
                vb = va + math.hypot(db - da, zb - za)
                for l, (uu, vv) in zip(f.loops, ((u0, va), (u1, va), (u1, vb), (u0, vb))):
                    l[uvl].uv = (uu * half / NET_TILE, vv / NET_TILE)
            for k, (d, z) in enumerate(prof):
                tube([P(i, u0, d, z), P(i, u1, d, z)], (0.035, 0.022, 0.03)[k])
            n_arm = max(1, round((u1 - u0) * half / ARM_STEP))
            for a_ in range(n_arm + 1):
                u = u0 + (u1 - u0) * a_ / n_arm
                if a_ == n_arm and u1 >= 1.0: continue      # the corner arm is drawn by the next side
                pts = [P(i, u, -0.3, prof[0][1] - 0.06)] + [P(i, u, d, z - 0.045) for d, z in prof]
                for p0, p1 in zip(pts, pts[1:]): box(p0, p1, ARM_W, ARM_H)
                gusset(i, u)
    nets = set(net_faces)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f not in nets])
    for f in bm.faces:
        if f in nets:
            f.material_index = 1
            if f.normal.z < 0: f.normal_flip()
            continue
        n = f.normal
        for l in f.loops:
            p = l.vert.co
            l[uvl].uv = (p.x * 0.5, p.y * 0.5) if abs(n.z) > 0.7 else ((p.y * 0.5, p.z * 0.5) if abs(n.x) > abs(n.y) else (p.x * 0.5, p.z * 0.5))
    me = bpy.data.meshes.new("HelipadNet"); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new("HelipadNet", me); bpy.context.scene.collection.objects.link(o)
    # the frame gets its own plain brushed steel: Ext_Steel is the stairs' see-through grating
    frame_m = bpy.data.materials.get("Helipad_Frame") or bpy.data.materials.new("Helipad_Frame")
    frame_m.diffuse_color = (0.55, 0.56, 0.57, 1)
    me.materials.append(frame_m)
    netm = bpy.data.materials.get("Helipad_Net") or bpy.data.materials.new("Helipad_Net")
    netm.use_nodes = True
    bsdf = next(n for n in netm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next((n for n in netm.node_tree.nodes if n.type == "TEX_IMAGE"), None) or netm.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images["Helipad_Net"]
    netm.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    netm.node_tree.links.new(tex.outputs["Alpha"], bsdf.inputs["Alpha"])
    me.materials.append(netm)
    log("net", sum(len(p.vertices) - 2 for p in me.polygons), "triangles")


def build_room_cap():
    """Closes the holes in the terrace floor over the hall: Meshy's deck had no floor over two corners of the room
    box, so from above you looked through the hall's ceiling (one-sided, facing down) into the hall. RoomCap is a
    concrete slab over the whole room footprint, its top just under the terrace floor (hidden where the floor is
    there), with edge faces down to the hall's wall tops. No underside: the hall ceiling is right below it."""
    old = bpy.data.objects.get("RoomCap")
    if old: bpy.data.objects.remove(old, do_unlink=True)
    room = bpy.data.objects["Room"]
    pts = [room.matrix_world @ Vector(c) for c in room.bound_box]
    x0, x1 = min(p.x for p in pts), max(p.x for p in pts)
    y0, y1 = min(p.y for p in pts), max(p.y for p in pts)
    z0, z1 = max(p.z for p in pts) + 0.01, CAP_TOP
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    v = [bm.verts.new((x, y, z)) for z in (z0, z1) for (x, y) in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
    bm.faces.new((v[4], v[5], v[6], v[7]))                    # top
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((v[i], v[j], v[4 + j], v[4 + i]))         # sides
    bm.normal_update()                                         # wound so the top faces up and the sides face out
    for f in bm.faces:
        n = f.normal
        for l in f.loops:
            p = l.vert.co
            l[uvl].uv = (p.x * 0.5, p.y * 0.5) if abs(n.z) > 0.5 else ((p.x + p.y) * 0.5, p.z * 0.5)
    me = bpy.data.meshes.new("RoomCap"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("RoomCap", me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(bpy.data.materials["Ext_Concrete"])
    log("room cap", round(x1 - x0, 1), "x", round(y1 - y0, 1), "m, top", z1)


def strip_olive_props():
    """Removes Meshy's lumpy olive props (drums, crates, bags) from the terraces; their spots are saved to
    FortressHaven_PropSpots.json (Unity-local) and the Unity prefab places real props there (BaseDressing)."""
    import json
    f = bpy.data.objects["Fortress"]
    mats = [m.name for m in f.data.materials]
    if "Ext_Olive" not in mats: return
    oi = mats.index("Ext_Olive")
    bm = bmesh.new(); bm.from_mesh(f.data)
    world = bm.copy(); world.transform(f.matrix_world); world.faces.ensure_lookup_table(); bm.faces.ensure_lookup_table()
    seen, kill, spots = set(), set(), []
    for f0 in world.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        if sum(1 for q in fs if q.material_index == oi) < 0.6 * len(fs): continue
        P = np.array([list(v.co) for v in {v for q in fs for v in q.verts}]); ext = np.ptp(P, 0)
        if ext.max() > 2.4 or ext.min() < 0.12 or P[:, 2].min() < 2.0 or len(fs) < 12: continue
        xy = P[:, :2] - P[:, :2].mean(0)
        w, V = np.linalg.eigh(np.cov(xy.T) + 1e-9 * np.eye(2)); ax = V[:, 1]; proj = xy @ V
        c = (P[:, :2].min(0) + P[:, :2].max(0)) / 2
        a = math.atan2(ax[1], ax[0])
        spots.append(dict(pos=[-float(c[0]), float(P[:, 2].min()), -float(c[1])], L=float(np.ptp(proj[:, 1])), W=float(np.ptp(proj[:, 0])),
                          H=float(ext[2]), yaw=math.degrees(math.atan2(-math.cos(a), -math.sin(a)))))
        kill.update(q.index for q in fs)
    world.free()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(kill)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    json.dump(dict(note="Where the Meshy olive props stood on FortressHaven (Unity-local metres), written by Blender/helipad_fix.py.",
                   spots=spots), open(SPOTS_JSON, "w"), indent=1)
    log("removed", len(spots), "olive props")


def double_side_walls():
    """Makes the see-through walls solid. Meshy's model has one-sided wall panels facing inward, which Unity culls
    from outside (you see straight through the building). Rays are cast at the base from every side and from
    four heights of view; every face hit from behind, grown over its flat connected panel, gets a flipped copy
    (same material and UVs)."""
    from mathutils.bvhtree import BVHTree
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    W = bm.copy(); W.transform(f.matrix_world); W.faces.ensure_lookup_table()
    t = BVHTree.FromBMesh(W)
    back = set()
    for elev in WALL_SCAN_ELEV:
        for ai in range(0, 360, 3):
            a = math.radians(ai); e = math.radians(elev)
            d = Vector((-math.cos(a) * math.cos(e), -math.sin(a) * math.cos(e), -math.sin(e)))
            side = Vector((-d.y, d.x, 0)).normalized()
            for hz in range(0, 26):
                for off in (-9, -4.5, 0, 4.5, 9):
                    o = Vector((0, 0, 0.3 + hz * 0.5)) + side * off - d * 40
                    loc, nor, idx, dist = t.ray_cast(o, d, 80)
                    if idx is None or nor.dot(d) <= 0.15: continue
                    if any(n.dot(d) < -0.15 for _, n, _, _ in t.find_nearest_range(loc, 0.003)): continue   # has a twin already
                    back.add(idx)
    grow = set(back); stack = list(back)
    while stack:
        i = stack.pop(); n0 = W.faces[i].normal
        for e in W.faces[i].edges:
            for g in e.link_faces:
                if g.index not in grow and g.normal.dot(n0) > math.cos(math.radians(12)):
                    grow.add(g.index); stack.append(g.index)
    W.free()
    uv = bm.loops.layers.uv.active
    originals = [bm.faces[i] for i in sorted(grow)]
    added = 0
    for fc in originals:
        vs = [bm.verts.new(v.co) for v in fc.verts]
        try: nf = bm.faces.new(vs[::-1])
        except ValueError: continue
        nf.material_index = fc.material_index; nf.smooth = fc.smooth
        if uv:
            for l_new, l_old in zip(nf.loops, list(fc.loops)[::-1]): l_new[uv].uv = l_old[uv].uv
        added += 1
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("made", added, "one-sided wall faces two-sided")


def strip_yard_walls():
    """Removes Meshy's yard walls: every loose piece at yard level (top below YARD_TOP) that stands up (mostly
    vertical faces) and has open sky above it. Floors stay; the building's own walls stay (a roof or terrace is above
    them). The yard's low stone walls, the broken outer wall and the green panels go; build_yard_wall replaces them."""
    from mathutils.bvhtree import BVHTree
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    W = bm.copy(); W.transform(f.matrix_world); W.faces.ensure_lookup_table()
    t = BVHTree.FromBMesh(W)
    seen, kill, n = set(), set(), 0
    for f0 in W.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        zs = [v.co.z for q in fs for v in q.verts]
        zmin, zmax = min(zs), max(zs)
        if zmax > YARD_TOP or zmin > 2.6: continue
        area = sum(q.calc_area() for q in fs)
        if area <= 0: continue
        vf = sum(q.calc_area() for q in fs if abs(q.normal.z) < 0.35) / area
        if vf < 0.4 and zmax - zmin < 0.6: continue            # a floor or slab
        if zmax < 0.25: continue                                # the slab's own edge
        # open sky? sample face centres, biggest first
        samples = sorted(fs, key=lambda q: -q.calc_area())[:12]
        covered = 0
        for q in samples:
            c = q.calc_center_median()
            loc, _, _, _ = t.ray_cast(Vector((c.x, c.y, 40)), Vector((0, 0, -1)), 80)
            if loc is not None and loc.z > zmax + 0.5: covered += 1
        if covered > len(samples) // 2: continue
        kill.update(q.index for q in fs); n += 1
    W.free()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(kill)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("stripped", n, "yard wall pieces,", len(kill), "faces")


def strip_yard_leftovers():
    """Second yard pass: the green panels standing round the yard (any olive piece below YARD_TOP + 0.3, more than
    10.5 m from the centre) and low chunks in the outer ring whose own top is open to the sky."""
    from mathutils.bvhtree import BVHTree
    f = bpy.data.objects["Fortress"]
    mats = [m.name for m in f.data.materials]; oi = mats.index("Ext_Olive") if "Ext_Olive" in mats else -1
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    W = bm.copy(); W.transform(f.matrix_world); W.faces.ensure_lookup_table()
    t = BVHTree.FromBMesh(W)
    seen, kill = set(), set()
    for f0 in W.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        P = np.array([list(v.co) for v in {v for q in fs for v in q.verts}]); c = P.mean(0); zmax = P[:, 2].max()
        if zmax > YARD_TOP + 0.3 or zmax < 0.3: continue
        r = np.linalg.norm(c[:2]); area = sum(q.calc_area() for q in fs)
        if area <= 0: continue
        if oi >= 0 and r > 10.5 and len(fs) <= 80 and sum(q.calc_area() for q in fs if q.material_index == oi) > 0.6 * area:
            kill.update(q.index for q in fs); continue
        if r < 11.0: continue
        vf = sum(q.calc_area() for q in fs if abs(q.normal.z) < 0.35) / area
        if vf < 0.3 and np.ptp(P[:, 2]) < 0.6: continue
        loc, _, _, _ = t.ray_cast(Vector((c[0], c[1], 40)), Vector((0, 0, -1)), 80)
        if loc is not None and loc.z <= zmax + 0.3: kill.update(q.index for q in fs)
    W.free()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(kill)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("yard leftovers:", len(kill), "faces")


def yard_outline():
    """The yard's outer edge as rays from the centre see it: per degree, the last point still on the base slab.
    Returns [(point, building_against_edge)]."""
    from mathutils.bvhtree import BVHTree
    f = bpy.data.objects["Fortress"]
    W = bmesh.new(); W.from_mesh(f.data); W.transform(f.matrix_world)
    t = BVHTree.FromBMesh(W)
    rs, bld = [], []
    for k in range(360):
        a = math.radians(k); d = Vector((math.cos(a), math.sin(a), 0))
        r, last, tops = 6.0, 6.0, []
        while r < 24:
            loc, _, _, _ = t.ray_cast(d * r + Vector((0, 0, 40)), Vector((0, 0, -1)), 80)
            z = loc.z if loc is not None else -99
            if z > -0.6: last = r
            tops.append((r, z)); r += 0.1
        rs.append(last)
        bld.append(any(z > 3.0 for rr, z in tops if last - 1.2 <= rr <= last))
    for k in range(360):     # a real building wall: something solid at body height right at the edge
        a = math.radians(k); d = Vector((math.cos(a), math.sin(a), 0))
        hit = 0
        for z in (0.6, 1.2, 1.8):
            loc, _, _, dist = t.ray_cast(Vector((0, 0, z)) + d * max(0.0, rs[k] - 1.5), d, 2.0)
            hit += loc is not None
        bld[k] = hit >= 2
    W.free()
    rs = [sorted(rs[(k + j) % 360] for j in range(-3, 4))[3] for k in range(360)]     # median: drop spikes
    return [(Vector((math.cos(math.radians(k)), math.sin(math.radians(k)), 0)) * (rs[k] - YARD_WALL_INSET), bld[k]) for k in range(360)]


def _straighten(ring):
    """Replaces the traced edge (bumpy: Meshy's slab edge) by its convex outline, so the wall runs in straight
    lines with clean corners; each degree keeps its own building flag."""
    from mathutils.geometry import convex_hull_2d, intersect_line_line_2d
    pts2 = [(p.x, p.y) for p, _ in ring]
    hull = [Vector(pts2[i]) for i in convex_hull_2d(pts2)]
    out = []
    for k, (p, b) in enumerate(ring):
        d = Vector((math.cos(math.radians(k)), math.sin(math.radians(k))))
        far = d * 60.0; best = None
        for i in range(len(hull)):
            hit = intersect_line_line_2d(Vector((0, 0)), far, hull[i], hull[(i + 1) % len(hull)])
            if hit is not None and (best is None or hit.length > best.length): best = hit
        out.append((Vector((best.x, best.y, 0)) if best is not None else p, b))
    return out


def _simplify(pts, tol):
    """Douglas-Peucker on an open polyline of Vectors."""
    if len(pts) < 3: return pts
    a, b = pts[0], pts[-1]; ab = b - a; L = ab.length
    best, bi = -1.0, 0
    for i in range(1, len(pts) - 1):
        d = (pts[i] - a).cross(ab).length / L if L > 1e-6 else (pts[i] - a).length
        if d > best: best, bi = d, i
    if best <= tol: return [a, b]
    return _simplify(pts[:bi + 1], tol)[:-1] + _simplify(pts[bi:], tol)


def build_yard_wall():
    """One clean wall round the yard edge (YardWall): stone base from below the slab edge, concrete body, a slightly
    wider concrete coping; mitered corners. Open at the two gates (with pillars) and where the building itself forms
    the edge."""
    old = bpy.data.objects.get("YardWall")
    if old: bpy.data.objects.remove(old, do_unlink=True)
    ring = _straighten(yard_outline())
    def in_gate(p): return abs(p.x) > 12.0 and GATE_Y[0] - 0.2 < p.y < GATE_Y[1] + 0.2
    # runs of consecutive outline points that need a wall
    ok = [not b and not in_gate(p) for p, b in ring]
    # the edge jumping in or out (a corner of the building) breaks the wall instead of bridging it diagonally
    jump = [abs(ring[k][0].length - ring[k - 1][0].length) > YARD_WALL_JUMP for k in range(360)]
    if all(ok) and not any(jump): starts = [0]
    else: starts = [k for k in range(360) if ok[k] and (not ok[k - 1] or jump[k])]
    runs = []
    for s in starts:
        run = [ring[s][0]]; k = s + 1
        while ok[k % 360] and not jump[k % 360] and len(run) < 360:
            run.append(ring[k % 360][0]); k += 1
        poly = _simplify(run + ([run[0]] if len(run) == 360 else []), YARD_WALL_SIMPLIFY)
        if sum((poly[i + 1] - poly[i]).length for i in range(len(poly) - 1)) >= YARD_WALL_MIN_RUN: runs.append(poly)
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    mats = ["Ext_Stone", "Ext_ConcreteDark", "Ext_Concrete"]

    def offset(poly, d):
        out = []
        for i, p in enumerate(poly):
            a = poly[max(0, i - 1)]; b = poly[min(len(poly) - 1, i + 1)]
            if i == 0: t0 = t1 = (b - p).normalized()
            elif i == len(poly) - 1: t0 = t1 = (p - a).normalized()
            else: t0, t1 = (p - a).normalized(), (b - p).normalized()
            n0 = Vector((-t0.y, t0.x, 0)); n1 = Vector((-t1.y, t1.x, 0))
            m = (n0 + n1); m = m.normalized() if m.length > 1e-6 else n0
            out.append(p + m * (d / max(0.35, m.dot(n0))))
        return out

    def band(poly, half, z0, z1, mi, tile, caps=True):
        """A wall band along `poly` (centre line), `half` thick each side, from z0 to z1."""
        L = offset(poly, half); R = offset(poly, -half)
        acc = [0.0]
        for i in range(1, len(poly)): acc.append(acc[-1] + (poly[i] - poly[i - 1]).length)
        def V(p, z): return bm.verts.new((p.x, p.y, z))
        def face(vs, uvs):
            vs, uvs = vs[::-1], uvs[::-1]          # outward winding: Unity culls back faces
            fc = bm.faces.new(vs); fc.material_index = mi
            for l, uv in zip(fc.loops, uvs): l[uvl].uv = (uv[0] / tile, uv[1] / tile)
        for i in range(len(poly) - 1):
            u0, u1 = acc[i], acc[i + 1]
            face([V(L[i], z0), V(L[i + 1], z0), V(L[i + 1], z1), V(L[i], z1)], [(u0, z0), (u1, z0), (u1, z1), (u0, z1)])
            face([V(R[i + 1], z0), V(R[i], z0), V(R[i], z1), V(R[i + 1], z1)], [(u1, z0), (u0, z0), (u0, z1), (u1, z1)])
            face([V(L[i], z1), V(L[i + 1], z1), V(R[i + 1], z1), V(R[i], z1)],
                 [(L[i].x, L[i].y), (L[i + 1].x, L[i + 1].y), (R[i + 1].x, R[i + 1].y), (R[i].x, R[i].y)])
        if caps and (poly[0] - poly[-1]).length > 1e-3:
            for i, s in ((0, 1), (len(poly) - 1, -1)):
                vs = [V(R[i], z0), V(L[i], z0), V(L[i], z1), V(R[i], z1)]
                if s < 0: vs = vs[::-1]
                face(vs, [(0, z0), (2 * half, z0), (2 * half, z1), (0, z1)])

    T = YARD_WALL_T / 2
    for poly in runs:
        band(poly, T, -1.0, YARD_WALL_STONE, 0, EXT_TILES["Stone"])
        band(poly, T - 0.02, YARD_WALL_STONE, YARD_WALL_H, 1, EXT_TILES["ConcreteDark"])
        band(poly, T + 0.06, YARD_WALL_H, YARD_WALL_H + 0.14, 2, EXT_TILES["Concrete"])
    # gate pillars: both sides of each gate opening, on the outline where it meets the gate
    for side in (-1, 1):
        for y in GATE_Y:
            p = min((q for q, _ in ring if q.x * side > 0), key=lambda q: abs(q.y - y))
            c = Vector((p.x, y + (-0.45 if y == GATE_Y[0] else 0.45), (YARD_WALL_H - 0.1) / 2))
            bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation(c) @ Matrix.Diagonal((0.9, 0.9, YARD_WALL_H + 1.9, 1.0)))
    me = bpy.data.meshes.new("YardWall"); bm.normal_update()
    # pillar cubes: concrete, box UVs
    for fc in bm.faces:
        uvs = [l[uvl].uv.copy() for l in fc.loops]
        if all(u.length == 0 for u in uvs):
            fc.material_index = 1
            n = fc.normal
            for l in fc.loops:
                p = l.vert.co
                l[uvl].uv = ((p.x, p.y) if abs(n.z) > 0.7 else ((p.y, p.z) if abs(n.x) > abs(n.y) else (p.x, p.z)))
                l[uvl].uv = (l[uvl].uv[0] / EXT_TILES["ConcreteDark"], l[uvl].uv[1] / EXT_TILES["ConcreteDark"])
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = False
    o = bpy.data.objects.new("YardWall", me); bpy.context.scene.collection.objects.link(o)
    for m in mats: me.materials.append(bpy.data.materials[m])
    log("yard wall:", len(runs), "runs,", round(sum(sum((p[i + 1] - p[i]).length for i in range(len(p) - 1)) for p in runs), 1), "m")


def trim_outer_ground():
    """Cuts the base's own ground slab back to the yard wall: Meshy's slab (stone flags, ragged edge, 8 cm above the
    street lot) stuck out past the wall. Every face below GROUND_TRIM_TOP whose centre lies outside the yard wall's
    outline (its convex hull, grown by GROUND_TRIM_MARGIN) goes; the wall's stone base reaches 1 m down, so it meets
    the lot cleanly."""
    from mathutils.geometry import convex_hull_2d
    yw = bpy.data.objects.get("YardWall")
    if yw is None: return
    pts = [(yw.matrix_world @ v.co).to_2d() for v in yw.data.vertices]
    hull = [pts[i] for i in convex_hull_2d([tuple(p) for p in pts])]
    def inside(p):
        for i in range(len(hull)):
            a, b = hull[i], hull[(i + 1) % len(hull)]
            e = b - a; n = Vector((e.y, -e.x)).normalized()      # outward for a counter-clockwise hull
            if (p - a).dot(n) > GROUND_TRIM_MARGIN: return False
        return True
    f = bpy.data.objects["Fortress"]; M = f.matrix_world
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    kill = [q for q in bm.faces if (lambda c: c.z < GROUND_TRIM_TOP and not inside(c.to_2d()))(M @ q.calc_center_median())]
    n = len(kill)
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("trimmed", n, "ground faces outside the yard wall")


def fix_grating_walls():
    """Large wall faces textured with Ext_Steel (the see-through stair grating) read as dark, half-transparent
    triangles; they get Ext_ConcreteDark. Small steel parts (posts, rails, beams) keep their steel."""
    f = bpy.data.objects["Fortress"]; mats = [m.name for m in f.data.materials]
    if "Ext_Steel" not in mats or "Ext_ConcreteDark" not in mats: return
    si, ci = mats.index("Ext_Steel"), mats.index("Ext_ConcreteDark")
    n = 0
    for p in f.data.polygons:
        if p.material_index == si and abs(p.normal.z) < 0.4 and p.area > GRATING_WALL_AREA:
            p.material_index = ci; n += 1
    f.data.update()
    log("repainted", n, "grating wall faces as concrete")


def strip_low_roofs():
    """Removes Meshy's low flat roof slabs over the yard (bottom between 1.4 and LOW_ROOF_MAX, thin, large: a 2 m
    "porch roof" on the north side, below head height) and lone tall posts standing in the yard."""
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    W = bm.copy(); W.transform(f.matrix_world); W.faces.ensure_lookup_table()
    seen, kill, n = set(), set(), 0
    for f0 in W.faces:
        if f0.index in seen: continue
        stack, fs = [f0], []
        seen.add(f0.index)
        while stack:
            q = stack.pop(); fs.append(q)
            for e in q.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); stack.append(g)
        P = np.array([list(v.co) for v in {v for q in fs for v in q.verts}]); ext = np.ptp(P, 0)
        roof = 1.4 < P[:, 2].min() < LOW_ROOF_MAX and ext[2] < 0.6 and ext[0] * ext[1] > 6.0
        post = len(fs) <= 80 and max(ext[0], ext[1]) < 0.3 and ext[2] > 3.0 and P[:, 2].min() < 0.3 and np.linalg.norm(P[:, :2].mean(0)) > 13.0
        if roof or post:
            kill.update(q.index for q in fs); n += 1
    W.free()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in sorted(kill)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("removed", n, "low roof slabs and lone posts")


def build_yard_floor():
    """YardFloor: one flat slab inside the yard wall (its convex hull, pulled in by half the wall), top just under the
    yard floor, so no hole in Meshy's floor ever shows the old slab or the terrain below."""
    from mathutils.geometry import convex_hull_2d
    old = bpy.data.objects.get("YardFloor")
    if old: bpy.data.objects.remove(old, do_unlink=True)
    yw = bpy.data.objects.get("YardWall")
    if yw is None: return
    pts = [(yw.matrix_world @ v.co).to_2d() for v in yw.data.vertices]
    hull = [pts[i] for i in convex_hull_2d([tuple(p) for p in pts])]
    c = sum(hull, Vector((0, 0))) / len(hull)
    ring = [p + (c - p).normalized() * (YARD_WALL_T / 2 + 0.05) for p in hull]
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap")
    top = [bm.verts.new((p.x, p.y, YARD_FLOOR_TOP)) for p in ring]
    fc = bm.faces.new(top)
    if fc.normal.z < 0: fc.normal_flip()
    for l in fc.loops: l[uvl].uv = (l.vert.co.x / EXT_TILES["Ground"], l.vert.co.y / EXT_TILES["Ground"])
    me = bpy.data.meshes.new("YardFloor"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("YardFloor", me); bpy.context.scene.collection.objects.link(o)
    me.materials.append(bpy.data.materials["Ext_Ground"])
    log("yard floor", len(ring), "corners")


def double_side_all():
    """Every face of the Fortress gets a back face (flipped copy, same material and UVs) unless it already has
    one: Meshy's walls, ledges and slabs are one-sided all over, so from many angles (outside, terraces, under
    decks) Unity culled them and walls looked see-through or slabs floated."""
    from mathutils.kdtree import KDTree
    f = bpy.data.objects["Fortress"]
    bm = bmesh.new(); bm.from_mesh(f.data); bm.faces.ensure_lookup_table()
    kd = KDTree(len(bm.faces))
    for q in bm.faces: kd.insert(q.calc_center_median(), q.index)
    kd.balance()
    uv = bm.loops.layers.uv.active
    todo = [q for q in bm.faces if not any(bm.faces[i].normal.dot(q.normal) < -0.9
                                           for (_, i, _) in kd.find_range(q.calc_center_median(), 0.002) if i != q.index)]
    added = 0
    for q in todo:
        vs = [bm.verts.new(v.co) for v in q.verts]
        try: nf = bm.faces.new(vs[::-1])
        except ValueError: continue
        nf.material_index = q.material_index; nf.smooth = q.smooth
        if uv:
            for ln, lo in zip(nf.loops, list(q.loops)[::-1]): ln[uv].uv = lo[uv].uv
        added += 1
    bm.to_mesh(f.data); bm.free(); f.data.update()
    log("gave", added, "faces a back face")


def fix_back_walk():
    """The strip of yard behind the hall (north side): Meshy's stair from the hall roof stopped 2.3 m above the
    ground, a stray diagonal brace hung from the upper ledge, steel brackets stuck out of the wall, the roof edge had
    four short posts and one rail at knee height, and the hall room's inside wall texture (teal band) showed outside.
    Removes the brace, brackets and old rail; adds (into the Fortress mesh, so the Unity prefab needs no new parts) a
    1 m railing on the roof edge, a concrete face over the room's back wall, and a landing with a second flight and
    railings that takes the stair down to the yard."""
    f = bpy.data.objects["Fortress"]; me = f.data
    mi = {m.name: i for i, m in enumerate(me.materials)}
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    A, B = Vector(BRACE[0]), Vector(BRACE[1]); ab = B - A
    def near_brace(p):
        t = max(0.0, min(1.0, (p - A).dot(ab) / ab.length_squared)); return (p - (A + ab * t)).length < BRACE_R
    def inside(p, box): return all(box[0][k] <= p[k] <= box[1][k] for k in range(3))
    kill = []
    for q in bm.faces:
        P = [v.co for v in q.verts]
        ext = max((max(p[k] for p in P) - min(p[k] for p in P)) for k in range(3))
        steel = q.material_index == mi["Ext_Steel"]
        if all(near_brace(p) for p in P) and ext > 1.0: kill.append(q)
        elif steel and ext <= STUB_MAX and all(inside(p, STUB_BOX) for p in P): kill.append(q)
        elif steel and all(inside(p, ROOF_RAIL_BOX) for p in P): kill.append(q)
    n_kill = len(kill)
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")

    def box(lo, hi, mat, tile=1.0):
        """Axis-aligned box, faces out, box-mapped UVs (metres / tile)."""
        (x0, y0, z0), (x1, y1, z1) = lo, hi
        c = [bm.verts.new(p) for p in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0),
                                        (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
        for ids in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
            fc = bm.faces.new([c[i] for i in ids]); fc.material_index = mi[mat]
            n = fc.normal
            for l in fc.loops:
                p = l.vert.co
                l[uv].uv = ((p.x, p.y) if abs(n.z) > 0.5 else (p.y, p.z) if abs(n.x) > 0.5 else (p.x, p.z))
                l[uv].uv = (l[uv].uv[0] / tile, l[uv].uv[1] / tile)
    def beam(a, b, w, d, mat):
        """A straight bar from a to b, w wide (horizontal, across) and d deep."""
        a, b = Vector(a), Vector(b); ax = (b - a).normalized()
        side = ax.cross(Vector((0, 0, 1))); side = side.normalized() if side.length > 1e-6 else Vector((1, 0, 0))
        up = side.cross(ax).normalized()
        vs = []
        for p in (a, b):
            for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                vs.append(bm.verts.new(p + side * (w / 2 * sx) + up * (d / 2 * sz)))
        for ids in ((0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
            fc = bm.faces.new([vs[i] for i in ids]); fc.material_index = mi[mat]
            for k, l in enumerate(fc.loops): l[uv].uv = ((k in (1, 2)) * 0.25, (k in (2, 3)) * 0.25)
    def railing(a, b, z0_a, z0_b):
        """Posts every RAIL_STEP with a top bar and a mid bar, from a to b (x, y); base heights z0_a to z0_b."""
        a, b = Vector(a), Vector(b); L = (b - a).length; n = max(1, round(L / RAIL_STEP))
        pts = [(a.lerp(b, i / n), z0_a + (z0_b - z0_a) * i / n) for i in range(n + 1)]
        for p, z in pts:
            box((p.x - RAIL_POST / 2, p.y - RAIL_POST / 2, z), (p.x + RAIL_POST / 2, p.y + RAIL_POST / 2, z + RAIL_H), "Ext_Rust", 0.5)
        for h in (RAIL_H, RAIL_H * 0.5):
            beam((a.x, a.y, z0_a + h), (b.x, b.y, z0_b + h), RAIL_BAR, RAIL_BAR, "Ext_Rust")

    # roof edge railing
    r = ROOF_RAIL
    railing((r["x"][0], r["y"]), (r["x"][1], r["y"]), r["z"], r["z"])
    # concrete face over the hall room's back wall (faces out, +y)
    s = BACK_SKIN; t = EXT_TILES["Concrete"]
    vs = [bm.verts.new(p) for p in ((s["x"][0], s["y"], s["z"][0]), (s["x"][1], s["y"], s["z"][0]),
                                     (s["x"][1], s["y"], s["z"][1]), (s["x"][0], s["y"], s["z"][1]))]
    fc = bm.faces.new(vs[::-1]); fc.material_index = mi["Ext_Concrete"]
    if fc.normal.y < 0: fc.normal_flip()
    for l in fc.loops: l[uv].uv = (l.vert.co.x / t, l.vert.co.z / t)
    # landing under the stair's foot, on four posts
    L_ = WALK_LANDING; (lx0, lx1), (ly0, ly1), top = L_["x"], L_["y"], L_["top"]
    box((lx0, ly0, top - L_["t"]), (lx1, ly1, top), "Ext_ConcreteDark", EXT_TILES["ConcreteDark"])
    for px in (lx0 + 0.35, lx1 - 0.12):
        for py in (ly0 + 0.12, ly1 - 0.12):
            box((px - 0.08, py - 0.08, 0.0), (px + 0.08, py + 0.08, top - L_["t"]), "Ext_Rust", 0.5)
    # second flight: east from the landing down to the yard floor
    F = WALK_FLIGHT; n = F["steps"]; rise = top / n; (fy0, fy1) = F["y"]
    for k in range(1, n):
        x0 = lx1 + (k - 1) * F["run"]; z1 = top - k * rise
        box((x0, fy0, z1 - 0.06), (x0 + F["run"] + 0.02, fy1, z1), "Ext_ConcreteDark", EXT_TILES["ConcreteDark"])
    x_end = lx1 + (n - 1) * F["run"]
    sw, sd = WALK_STRINGER
    for y in (fy0 - sw / 2, fy1 + sw / 2):
        beam((lx1, y, top - sd / 2), (x_end, y, sd / 2), sw, sd, "Ext_Rust")
    # railings: both sides of the flight, the landing's open north and west edges
    railing((lx1, fy0 - sw), (x_end, fy0 - sw), top, 0.0)
    railing((lx1, fy1 + sw), (x_end, fy1 + sw), top, 0.0)
    railing((lx0 + 0.03, ly1 - 0.03), (lx1, ly1 - 0.03), top, top)
    railing((lx0 + 0.03, ly0 + 0.25), (lx0 + 0.03, ly1 - 0.03), top, top)
    bm.normal_update()
    bm.to_mesh(me); bm.free(); me.update()
    log(f"back walk: removed {n_kill} faces (brace, wall brackets, old roof rail); added roof railing, back wall face,"
        f" landing at {top} m and a {n}-step flight to x {x_end:.2f}")


def export():
    os.makedirs(os.path.dirname(BACKUP), exist_ok=True)
    if not os.path.exists(BACKUP): shutil.copy2(FBX, BACKUP)
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        if any(abs(r) > 1e-6 for r in o.rotation_euler): o.select_set(True)
    bpy.context.view_layer.objects.active = bpy.data.objects["Fortress"]
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)   # the import added a 90 deg X turn
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             path_mode="STRIP", embed_textures=False, mesh_smooth_type="FACE")
    log("exported", FBX)


def main():
    load()
    clean_fortress()
    strip_olive_props()
    build_room_cap()
    trim_platform()
    strip_yard_walls()
    strip_yard_leftovers()
    strip_low_roofs()
    fix_grating_walls()
    build_yard_wall()
    trim_outer_ground()
    build_yard_floor()
    double_side_walls()
    double_side_all()
    fix_back_walk()
    build_ledge()
    build_net()
    export()


if __name__ == "__main__":
    main()
