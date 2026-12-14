"""Zombie Rush night sky with real 3D volume clouds, rendered in Blender Cycles as a lat-long panorama.

Run:  blender -b --factory-startup -P Blender/render_sky_clouds.py -- [--size 1024] [--samples 64] [--test] [--out Name]
  Writes Assets/Environment/Sky/Sky_<Name>_4K.exr (default Name = MoonlitClouds) in Unity's Skybox/Panoramic layout
  (the moon lands where the scene's moonlight comes from) and Docs/Look/Sky_<Name>.png (a tone-mapped look).
  --test renders small with a red marker 90 degrees to the moon's right, to check the layout (Docs/Look/Sky_Test.png).

The scene: a camera at the origin, a slab of cloud volume (noise-shaped density, flat-ish bases, billowing tops) a
kilometre and more up, a dim moon (sun lamp) lighting it from the moon's direction, a dark night world with stars,
a faint horizon glow and the moon's disc and halo. Every number is in SKY.
"""
import math
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.dirname(HERE)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []

MOON_UNITY = (0.262, 0.530, 0.807)
MOON_B = (0.0, 0.0, 1.0)                 # the same in Blender axes (set in main)       # direction toward the moon, Unity axes (the scene's moonlight comes from here)

SKY = dict(
    zenith=(0.0012, 0.0022, 0.0060), horizon=(0.010, 0.015, 0.026), below=(0.003, 0.004, 0.006),
    glow=(0.020, 0.012, 0.006), glow_height=0.06,                     # a faint warm haze low down (fires far off)
    star_scale=260.0, star_threshold=0.955, star_bright=0.5,
    moon_radius_deg=1.4, moon_color=(0.92, 0.96, 1.0), moon_bright=40.0,
    halo_color=(0.35, 0.45, 0.65), halo_tight=0.004, halo_wide=0.04, halo_power=(60.0, 6.0),
    sun_color=(0.62, 0.72, 1.0), sun_strength=0.8,                     # moonlight on the clouds
    cloud_base=1400.0, cloud_top=2300.0, cloud_extent=30000.0,
    cloud_scale=0.0009, cloud_detail=12.0, cloud_rough=0.66, cloud_lacunarity=2.1,
    cover_scale=0.00018, cover_low=0.44, cover_high=0.6, edge_sharp=14.0, moon_clear=(0.985, 0.94),
    density=0.010, anisotropy=0.55, cloud_color=(0.78, 0.82, 0.9), absorption=(0.6, 0.62, 0.66),
    volume_step=24.0, volume_max_steps=256, bounces=3,
    exposure=6.0,                                                     # preview tone-map only
)


def unity_to_blender(v):
    # Unity: x right, y up, z forward. Blender: x right, y forward, z up.
    return (v[0], v[2], v[1])


def setup_render(size, samples):
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                if any(d.type == kind for d in prefs.devices):
                    for d in prefs.devices: d.use = d.type == kind
                    sc.cycles.device = "GPU"
                    print("sky device", kind)
                    break
            except TypeError:
                continue
    except Exception as e:
        print("sky device CPU", e)
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.volume_step_rate = 1.0
    sc.cycles.volume_max_steps = SKY["volume_max_steps"]
    sc.cycles.max_bounces = SKY["bounces"] + 1
    sc.cycles.volume_bounces = SKY["bounces"]
    sc.render.resolution_x, sc.render.resolution_y = size, size // 2
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.0


def camera():
    cam_data = bpy.data.cameras.new("PanoCam")
    cam_data.type = "PANO"
    try:
        cam_data.panorama_type = "EQUIRECTANGULAR"
    except AttributeError:
        cam_data.cycles.panorama_type = "EQUIRECTANGULAR"
    cam_data.clip_start = 0.5
    cam_data.clip_end = 1.0e6                         # the clouds are kilometres away
    cam = bpy.data.objects.new("PanoCam", cam_data)
    bpy.context.collection.objects.link(cam)
    cam.location = (0, 0, 2)
    cam.rotation_euler = (math.radians(90), 0, 0)      # level, looking along +Y
    bpy.context.scene.camera = cam
    return cam


def world(moon, test):
    S = SKY
    w = bpy.data.worlds.new("NightWorld")
    bpy.context.scene.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    N = nt.nodes.new; L = nt.links.new
    out = N("ShaderNodeOutputWorld")
    tc = N("ShaderNodeTexCoord")
    dirn = tc.outputs["Generated"]          # world: the view direction
    sep = N("ShaderNodeSeparateXYZ"); L(dirn, sep.inputs[0])

    def math_node(op, a, b=None, clamp=False):
        m = N("ShaderNodeMath"); m.operation = op; m.use_clamp = clamp
        if isinstance(a, (int, float)): m.inputs[0].default_value = a
        else: L(a, m.inputs[0])
        if b is not None:
            if isinstance(b, (int, float)): m.inputs[1].default_value = b
            else: L(b, m.inputs[1])
        return m.outputs[0]

    def mix(a, b, fac):
        m = N("ShaderNodeMix"); m.data_type = "RGBA"; m.blend_type = "MIX"
        L(fac, m.inputs["Factor"])
        for i, v in ((6, a), (7, b)):
            if isinstance(v, tuple): m.inputs[i].default_value = (*v, 1)
            else: L(v, m.inputs[i])
        return m.outputs[2]

    def add(a, b):
        m = N("ShaderNodeMix"); m.data_type = "RGBA"; m.blend_type = "ADD"; m.inputs["Factor"].default_value = 1.0
        for i, v in ((6, a), (7, b)):
            if isinstance(v, tuple): m.inputs[i].default_value = (*v, 1)
            else: L(v, m.inputs[i])
        return m.outputs[2]

    def scale(c, f):
        m = N("ShaderNodeVectorMath"); m.operation = "SCALE"
        if isinstance(c, tuple): m.inputs[0].default_value = c
        else: L(c, m.inputs[0])
        if isinstance(f, (int, float)): m.inputs["Scale"].default_value = f
        else: L(f, m.inputs["Scale"])
        return m.outputs[0]

    z = sep.outputs["Z"]
    up = math_node("MAXIMUM", z, 0.0)
    t = math_node("POWER", math_node("SUBTRACT", 1.0, up), 3.0)
    base = mix(S["zenith"], S["horizon"], t)
    below = math_node("LESS_THAN", z, 0.0)
    base = mix(base, S["below"], below)
    glow = math_node("EXPONENT", math_node("DIVIDE", math_node("ABSOLUTE", z), -S["glow_height"]))
    col = add(base, scale(S["glow"], glow))
    # stars
    vor = N("ShaderNodeTexVoronoi"); vor.inputs["Scale"].default_value = S["star_scale"]; L(dirn, vor.inputs["Vector"])
    star = math_node("GREATER_THAN", math_node("SUBTRACT", 1.0, vor.outputs["Distance"]), S["star_threshold"])
    star = math_node("MULTIPLY", star, math_node("MULTIPLY", math_node("GREATER_THAN", z, 0.08), S["star_bright"]))
    col = add(col, scale((1.0, 1.0, 1.0), star))
    # moon disc and halo
    dot = N("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; L(dirn, dot.inputs[0]); dot.inputs[1].default_value = moon
    d = dot.outputs["Value"]
    cos_r = math.cos(math.radians(S["moon_radius_deg"]))
    disc = math_node("GREATER_THAN", d, cos_r)
    col = add(col, scale(S["moon_color"], math_node("MULTIPLY", disc, S["moon_bright"])))
    near = math_node("MAXIMUM", d, 0.0)
    halo = math_node("ADD", math_node("MULTIPLY", math_node("POWER", near, S["halo_power"][0] * 100), S["halo_tight"] * 100),
                     math_node("MULTIPLY", math_node("POWER", near, S["halo_power"][1] * 10), S["halo_wide"]))
    col = add(col, scale(S["halo_color"], halo))
    if test:
        # red marker 90 degrees to the moon's right (clockwise seen from above), green one 90 to its left
        mx, my, mz = moon
        right = (my, -mx, 0.0); left = (-my, mx, 0.0)
        for v, c in ((right, (40, 0, 0)), (left, (0, 40, 0))):
            dd = N("ShaderNodeVectorMath"); dd.operation = "DOT_PRODUCT"; L(dirn, dd.inputs[0])
            n = math.sqrt(v[0] ** 2 + v[1] ** 2) or 1; dd.inputs[1].default_value = (v[0] / n, v[1] / n, 0)
            col = add(col, scale(c, math_node("GREATER_THAN", dd.outputs["Value"], 0.998)))
    bg = N("ShaderNodeBackground"); L(col, bg.inputs["Color"]); bg.inputs["Strength"].default_value = 1.0
    L(bg.outputs[0], out.inputs["Surface"])


def clouds():
    S = SKY
    thick = S["cloud_top"] - S["cloud_base"]
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0, S["cloud_base"] + thick / 2))
    slab = bpy.context.active_object
    slab.name = "CloudSlab"
    slab.scale = (S["cloud_extent"], S["cloud_extent"], thick)
    m = bpy.data.materials.new("Clouds"); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear(); N = nt.nodes.new; L = nt.links.new
    out = N("ShaderNodeOutputMaterial")
    vol = N("ShaderNodeVolumePrincipled")
    vol.inputs["Color"].default_value = (*S["cloud_color"], 1)
    vol.inputs["Absorption Color"].default_value = (*S["absorption"], 1)
    vol.inputs["Anisotropy"].default_value = S["anisotropy"]
    L(vol.outputs[0], out.inputs["Volume"])
    geo = N("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]          # world metres
    sep = N("ShaderNodeSeparateXYZ"); L(pos, sep.inputs[0])

    def mn(op, a, b=None, clamp=False):
        x = N("ShaderNodeMath"); x.operation = op; x.use_clamp = clamp
        if isinstance(a, (int, float)): x.inputs[0].default_value = a
        else: L(a, x.inputs[0])
        if b is not None:
            if isinstance(b, (int, float)): x.inputs[1].default_value = b
            else: L(b, x.inputs[1])
        return x.outputs[0]

    # shape noise (billows), warped by a second noise, and a big coverage noise that opens gaps of clear sky
    warp = N("ShaderNodeTexNoise"); warp.inputs["Scale"].default_value = S["cloud_scale"] * 0.35 * 1000
    warp.inputs["Detail"].default_value = 3; L(pos, warp.inputs["Vector"])
    vm = N("ShaderNodeVectorMath"); vm.operation = "MULTIPLY_ADD"; L(warp.outputs["Color"], vm.inputs[0])
    vm.inputs[1].default_value = (600, 600, 200); L(pos, vm.inputs[2])
    shape = N("ShaderNodeTexNoise"); shape.inputs["Scale"].default_value = S["cloud_scale"] * 1000
    shape.inputs["Detail"].default_value = S["cloud_detail"]; shape.inputs["Roughness"].default_value = S["cloud_rough"]
    shape.inputs["Lacunarity"].default_value = S["cloud_lacunarity"]
    L(vm.outputs[0], shape.inputs["Vector"])
    for node in (warp, shape):
        node.noise_dimensions = "3D"
    # Generated coords would stretch with the slab: scale the world position down instead
    for node, sc in ((warp, S["cloud_scale"] * 0.35), (shape, S["cloud_scale"])):
        node.inputs["Scale"].default_value = 1.0
        sv = N("ShaderNodeVectorMath"); sv.operation = "SCALE"; sv.inputs["Scale"].default_value = sc
        src = vm.outputs[0] if node is shape else pos
        L(src, sv.inputs[0]); L(sv.outputs[0], node.inputs["Vector"])
    cover = N("ShaderNodeTexNoise"); cover.inputs["Scale"].default_value = 1.0; cover.inputs["Detail"].default_value = 2
    cs = N("ShaderNodeVectorMath"); cs.operation = "SCALE"; cs.inputs["Scale"].default_value = S["cover_scale"]
    L(pos, cs.inputs[0]); L(cs.outputs[0], cover.inputs["Vector"])
    cov = N("ShaderNodeMapRange"); L(cover.outputs["Fac"], cov.inputs["Value"])
    cov.inputs["From Min"].default_value = S["cover_low"]; cov.inputs["From Max"].default_value = S["cover_high"]
    # height profile: 0 at the base, full a little above it, thinning to 0 at the top (rounded tops, flat bases)
    hz = mn("DIVIDE", mn("SUBTRACT", sep.outputs["Z"], S["cloud_base"]), thick)
    prof = mn("MULTIPLY", mn("MINIMUM", mn("MULTIPLY", hz, 8.0), 1.0, clamp=True), mn("SUBTRACT", 1.0, mn("POWER", hz, 1.6)), clamp=True)
    # density: shape above a threshold that the coverage and the height profile raise
    # a clear patch of sky round the moon so it shows (fades in between the two cosines)
    rel = N("ShaderNodeVectorMath"); rel.operation = "NORMALIZE"
    off = N("ShaderNodeVectorMath"); off.operation = "SUBTRACT"; L(pos, off.inputs[0]); off.inputs[1].default_value = (0, 0, 2)
    L(off.outputs[0], rel.inputs[0])
    md = N("ShaderNodeVectorMath"); md.operation = "DOT_PRODUCT"; L(rel.outputs[0], md.inputs[0]); md.inputs[1].default_value = MOON_B
    clear = N("ShaderNodeMapRange"); L(md.outputs["Value"], clear.inputs["Value"])
    clear.inputs["From Min"].default_value = S["moon_clear"][1]; clear.inputs["From Max"].default_value = S["moon_clear"][0]
    clear.inputs["To Min"].default_value = 1.0; clear.inputs["To Max"].default_value = 0.0
    thr = mn("SUBTRACT", 1.0, mn("MULTIPLY", mn("MULTIPLY", prof, cov.outputs["Result"]), clear.outputs["Result"]))
    dens = mn("MAXIMUM", mn("SUBTRACT", shape.outputs["Fac"], mn("MULTIPLY", thr, 0.62)), 0.0)
    dens = mn("MULTIPLY", mn("POWER", mn("MULTIPLY", dens, S["edge_sharp"]), 1.4), S["density"] * 6.0 / S["edge_sharp"])
    L(dens, vol.inputs["Density"])
    slab.data.materials.append(m)
    m.volume_intersection_method = "ACCURATE" if hasattr(m, "volume_intersection_method") else None
    try:
        m.cycles.volume_step_size = S["volume_step"]
    except Exception:
        pass


def moon_lamp(moon):
    S = SKY
    sun = bpy.data.lights.new("Moonlight", "SUN")
    sun.energy = S["sun_strength"]; sun.color = S["sun_color"]; sun.angle = math.radians(0.6)
    o = bpy.data.objects.new("Moonlight", sun)
    bpy.context.collection.objects.link(o)
    # a sun lamp shines along its -Z: point -Z away from the moon
    from mathutils import Vector
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(Vector(moon))


def save_exr(src_img, path):
    st = bpy.context.scene.render.image_settings
    st.file_format = "OPEN_EXR"; st.color_depth = "16"; st.exr_codec = "DWAA"
    src_img.save_render(path, scene=bpy.context.scene)


def main():
    size = int(argv[argv.index("--size") + 1]) if "--size" in argv else (512 if "--test" in argv else 4096)
    samples = int(argv[argv.index("--samples") + 1]) if "--samples" in argv else (16 if "--test" in argv else 96)
    name = argv[argv.index("--out") + 1] if "--out" in argv else "MoonlitClouds"
    test = "--test" in argv
    bpy.ops.wm.read_factory_settings(use_empty=True)
    setup_render(size, samples)
    global MOON_B
    moon = unity_to_blender(MOON_UNITY)
    n = math.sqrt(sum(c * c for c in moon)); moon = tuple(c / n for c in moon)
    MOON_B = moon
    camera(); world(moon, test); moon_lamp(moon)
    if not test:
        clouds()
    tmp = os.path.join(PROJECT, "Temp", f"sky_{name}_raw.exr")
    sc = bpy.context.scene
    sc.render.image_settings.file_format = "OPEN_EXR"; sc.render.image_settings.color_depth = "32"
    sc.render.filepath = tmp
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp)
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)[::-1, :, :3]     # top row first
    if test:
        # where did the moon and the markers land?
        lum = px.sum(axis=2)
        for label, mask in (("moon", (px[..., 0] > 5) & (px[..., 1] > 5)), ("red", (px[..., 0] > 5) & (px[..., 1] < 1)), ("green", (px[..., 1] > 5) & (px[..., 0] < 1))):
            ys, xs = np.nonzero(mask)
            print(f"sky test {label}: u={xs.mean() / w:.3f} v={ys.mean() / h:.3f}" if len(xs) else f"sky test {label}: not found")
        mapped = np.clip(px * 3.0 / (1 + px * 3.0), 0, 1) ** (1 / 2.2)
        out = os.path.join(PROJECT, "Docs", "Look", "Sky_Test.png")
    else:
        # Blender's panorama sits a quarter turn from Unity's Skybox/Panoramic (u_unity = u_blender - 0.25)
        px = np.roll(px, -int(round(0.25 * w)), axis=1)
        exr = bpy.data.images.new(f"Sky_{name}", w, h, alpha=True, float_buffer=True)
        e4 = np.ones((h, w, 4), np.float32); e4[..., :3] = px[::-1]
        exr.pixels.foreach_set(e4.ravel())
        save_exr(exr, os.path.join(PROJECT, "Assets", "Environment", "Sky", f"Sky_{name}_4K.exr"))
        mapped = np.clip(px * SKY["exposure"] / (1 + px * SKY["exposure"]), 0, 1) ** (1 / 2.2)
        out = os.path.join(PROJECT, "Docs", "Look", f"Sky_{name}.png")
    prev = bpy.data.images.new("prev", w, h, alpha=True)
    p4 = np.ones((h, w, 4), np.float32); p4[..., :3] = mapped[::-1]
    prev.pixels.foreach_set(p4.ravel()); prev.filepath_raw = out; prev.file_format = "PNG"; prev.save()
    print("sky written", out)


main()
