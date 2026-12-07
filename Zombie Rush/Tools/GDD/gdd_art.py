"""Art for the reference-style GDD: maps, cover, photo frames, white flowcharts."""
import math, random, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance, ImageOps

G = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Docs/GDD_Shots"
SCR = r"C:/Users/Sarmad/AppData/Local/Temp/claude/s/060322676549/scratchpad/gdd"
LOOK = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Docs/Look"
UI = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/UI/Rush"
F = "C:/Windows/Fonts/"
def font(sz, name="trebuc.ttf"):
    for n in (name, "trebuc.ttf", "arial.ttf"):
        try: return ImageFont.truetype(F + n, sz)
        except Exception: pass
    return ImageFont.load_default()
os.makedirs(G + "/Frames", exist_ok=True); os.makedirs(G + "/Maps", exist_ok=True); os.makedirs(G + "/Charts", exist_ok=True)
rng = np.random.default_rng(7)

# ------------------------------------------------------------------ maps (grey paper, like the reference)
def paper(w, h):
    base = 196 + rng.normal(0, 7, (h, w))
    blot = Image.fromarray(np.clip(rng.normal(0, 30, (h // 16, w // 16)), -60, 60).astype("float32"), "F").resize((w, h), Image.BICUBIC)
    a = base + np.asarray(blot) * 0.35
    rgb = np.stack([a * 0.98, a * 0.97, a * 0.93], -1)
    return Image.fromarray(np.clip(rgb, 0, 255).astype("uint8"), "RGB")

def map_style(raw, out, labels, rings=(), ring_px=None, centre=None, arrows=True, title=None):
    im = Image.open(raw).convert("L")
    im = ImageOps.autocontrast(im, cutoff=1)
    im = ImageEnhance.Contrast(im).enhance(0.9)
    W, H = im.size
    pap = paper(W, H)
    # multiply the map onto the paper (dark lines show, flat areas become paper)
    m = np.asarray(im).astype("float32") / 255.0
    p = np.asarray(pap).astype("float32")
    mix = p * (0.38 + 0.62 * m[..., None])
    out_im = Image.fromarray(np.clip(mix, 0, 255).astype("uint8"), "RGB")
    d = ImageDraw.Draw(out_im, "RGBA")
    # zone rings
    for r_m, lab in rings:
        r = r_m * ring_px; cx, cy = centre
        for k in range(0, 360, 4):   # dashed circle
            a0, a1 = math.radians(k), math.radians(k + 2.4)
            d.line([(cx + r * math.cos(a0), cy + r * math.sin(a0)), (cx + r * math.cos(a1), cy + r * math.sin(a1))], fill=(200, 30, 30, 230), width=7)
        if lab:
            ang = math.radians(-90 + 360 * rings.index((r_m, lab)) / max(1, len(rings)) * 0.45 - 20)
            tx, ty = cx + r * math.cos(ang), cy + r * math.sin(ang)
            f = font(40, "trebucbd.ttf"); tw = d.textlength(lab, font=f)
            d.rectangle([tx + 6, ty - 26, tx + 18 + tw, ty + 24], fill=(210, 205, 195, 220))
            d.text((tx + 12, ty - 24), lab, font=f, fill=(170, 20, 20))
    # labels in blue, like the reference's notes
    for (x, y), text, anchor in labels:
        f = font(44, "trebucbd.ttf")
        d.ellipse([x - 12, y - 12, x + 12, y + 12], fill=(40, 60, 200, 255))
        lines = text.split("|"); lh = 50
        tw = max(d.textlength(t, font=f) for t in lines)
        ox = {"r": 26, "l": -26 - tw, "c": -tw / 2}[anchor]; oy = -lh * len(lines) / 2 if anchor != "c" else 22
        d.rectangle([x + ox - 8, y + oy - 4, x + ox + tw + 8, y + oy + lh * len(lines) + 4], fill=(214, 210, 200, 225))
        for i, t in enumerate(lines):
            d.text((x + ox, y + oy + i * lh), t, font=f, fill=(35, 55, 190))
    # compass, top right
    cx, cy, R = W - 170, 190, 95
    d.ellipse([cx - R, cy - R, cx + R, cy + R], outline=(40, 40, 40), width=5)
    d.polygon([(cx, cy - R - 10), (cx - 26, cy), (cx, cy - 18), (cx + 26, cy)], fill=(30, 30, 30))
    d.polygon([(cx, cy + R - 10), (cx - 18, cy), (cx, cy + 14), (cx + 18, cy)], fill=(120, 120, 120))
    d.text((cx - 16, cy - R - 70), "N", font=font(56, "trebucbd.ttf"), fill=(30, 30, 30))
    if title:
        f = font(72, "trebucbd.ttf"); d.text((60, 50), title, font=f, fill=(60, 60, 60))
    if arrows:   # purple edge arrows
        col = (95, 60, 140, 235); s = 70
        for (x, y, ang) in [(W / 2, 40, -90), (W / 2, H - 40, 90), (40, H / 2, 180), (W - 40, H / 2, 0)]:
            a = math.radians(ang)
            pts = [(x + s * math.cos(a), y + s * math.sin(a)), (x + s * 0.8 * math.cos(a + 2.3), y + s * 0.8 * math.sin(a + 2.3)), (x + s * 0.8 * math.cos(a - 2.3), y + s * 0.8 * math.sin(a - 2.3))]
            d.polygon(pts, fill=col)
    out_im = out_im.resize((1600, 1600), Image.LANCZOS)
    out_im.save(out, quality=90)

C = (790.5, 837.8)
def city_px(wx, wz):   # Map_City_raw: half 400 m over 2048 px
    k = 2048 / 800.0; return (1024 + (wx - C[0]) * k, 1024 - (wz - C[1]) * k)
def haven_px(wx, wz):  # Map_Haven_raw: half 32 m over 2048 px
    k = 2048 / 64.0; return (1024 + (wx - C[0]) * k, 1024 - (wz - C[1]) * k)

map_style(G + "/Map_City_raw.png", G + "/Maps/Map_City.jpg",
          [(city_px(790.5, 837.8), "HAVEN", "r"), (city_px(790.5 + 124, 837.8 - 124), "City block|104 m, 20 m streets", "r")],
          rings=[(45, "45 m start"), (95, "95 m"), (145, "145 m"), (195, "195 m"), (245, "245 m"), (295, "295 m"), (345, "345 m full")],
          ring_px=2048 / 800.0, centre=city_px(*C), title="Downtown grid")
map_style(G + "/Map_Haven_raw.png", G + "/Maps/Map_Haven.jpg",
          [(haven_px(790.5, 838.5), "Helipad (roof)|hall + workbench below", "c"),
           (haven_px(802.0, 824.4), "Gate A|switches in + out", "r"), (haven_px(780.0, 849.7), "Gate B|switches in + out", "l"),
           (haven_px(782.4, 833.3), "Weapon table", "l"), (haven_px(801.1, 839.5), "Weapon table", "r"),
           (haven_px(786.9, 828.0), "Weapon table", "l"), (haven_px(796.5, 844.7), "Weapon table", "r")],
          rings=[(20.6, "Power fence")], ring_px=2048 / 64.0, centre=haven_px(*C), title="Haven")

# ------------------------------------------------------------------ photo frames (the reference's polaroids)
def framed(src, out, crop=None, size=(900, 900), tilt=None, bg=(14, 14, 14)):
    im = Image.open(src).convert("RGB")
    if crop: im = im.crop(crop)
    im = ImageOps.fit(im, size, Image.LANCZOS)
    b = int(size[0] * 0.06); bb = int(size[1] * 0.16)
    card = Image.new("RGB", (size[0] + 2 * b, size[1] + b + bb), (246, 244, 238))
    tex = Image.fromarray(np.clip(246 + rng.normal(0, 3, (card.height, card.width)), 0, 255).astype("uint8"), "L").convert("RGB")
    card = Image.blend(card, tex, 0.5)
    card.paste(im, (b, b))
    dd = ImageDraw.Draw(card); dd.rectangle([b - 1, b - 1, b + size[0], b + size[1]], outline=(200, 196, 188), width=2)
    tilt = tilt if tilt is not None else rng.uniform(-4, 4)
    card = card.convert("RGBA").rotate(tilt, resample=Image.BICUBIC, expand=True)
    pad = 60
    canvas = Image.new("RGBA", (card.width + 2 * pad, card.height + 2 * pad), (255, 255, 255, 0))
    sh = Image.new("RGBA", canvas.size, (0, 0, 0, 0)); sh.paste((0, 0, 0, 120), (pad + 14, pad + 18), card.getchannel("A"))
    canvas = Image.alpha_composite(canvas, sh.filter(ImageFilter.GaussianBlur(16)))
    canvas.alpha_composite(card, (pad, pad))
    white = Image.new("RGB", canvas.size, (255, 255, 255)); white.paste(canvas, mask=canvas.getchannel("A"))
    white.save(out, quality=92)

Z = G + "/Zombies/"
for n, t in [("Wanderer", -3), ("Runner", 2.5), ("Ghoul", -2), ("Bloater", 3), ("Horror", -2.5)]:
    framed(Z + f"Zombie_{n}.png", G + f"/Frames/Z_{n}.jpg", crop=(60, 40, 940, 1260), size=(720, 1000), tilt=t)
framed(G + "/27_Boss_b.png", G + "/Frames/Z_Brute.jpg", crop=(620, 230, 1080, 680), size=(720, 720), tilt=2)
framed(LOOK + "/Intro_05.png", G + "/Frames/C_Survivor.jpg", crop=(760, 150, 1260, 650), size=(800, 800), tilt=-3)
framed(LOOK + "/Intro_01.png", G + "/Frames/C_Hawk.jpg", crop=(700, 160, 1400, 720), size=(800, 640), tilt=2.5)
framed(LOOK + "/Fence_High.png", G + "/Frames/C_Haven.jpg", crop=(220, 60, 1060, 700), size=(800, 640), tilt=-2)
items = {
    "I_Gate": (LOOK + "/Fence_GateInside.png", None), "I_Switch": (LOOK + "/Fence_SwitchInside.png", (260, 120, 1020, 720)),
    "I_Workbench": (G + "/11_Workbench_Prompt.png", (560, 320, 1360, 720)), "I_WorkbenchUI": (G + "/12_Workbench.png", (480, 80, 1440, 760)),
    "I_Turret": (G + "/30_Turret_c.png", (520, 380, 1000, 740)), "I_Crate": (G + "/31_Chest_Prompt_b.png", (740, 360, 1180, 680)),
    "I_Loot": (G + "/32_Chest_Open.png", (520, 360, 1260, 700)), "I_Grenade": (G + "/33_Grenade_Cook.png", (560, 260, 1900, 840)),
    "I_PowerDown": (LOOK + "/Play_Gates_4_powerdown.png", (300, 60, 1620, 700)), "I_Sealed": (G + "/13_Wave1_Start.png", (600, 20, 1320, 320)),
    "I_Skins": (G + "/05_Skins.png", (280, 120, 1640, 840)), "I_Profile": (G + "/04_Profile.png", (1120, 100, 1720, 820)),
}
for k, (src, cr) in items.items():
    framed(src, G + f"/Frames/{k}.jpg", crop=cr, size=(820, 620))
for ic, name in [("ri_scrap", "I_Scrap"), ("ri_coin", "I_Coin"), ("ri_gem", "I_Gem")]:
    src = UI + f"/Icons/{ic}.png"
    tile = Image.new("RGB", (700, 700), (16, 16, 18)); i = Image.open(src).convert("RGBA"); i.thumbnail((440, 440))
    tile.paste(i, ((700 - i.width) // 2, (700 - i.height) // 2), i); tile.save(SCR + f"/{name}_tile.png")
    framed(SCR + f"/{name}_tile.png", G + f"/Frames/{name}.jpg", size=(620, 620))

# ------------------------------------------------------------------ cover (black page, torn strip of faces)
W, H = 2480, 3508
cover = Image.new("RGB", (W, H), (8, 8, 9))
faces = [SCR + f"/face_{n}.png" for n in ("wanderer", "ghoul", "horror", "bloater", "runner")]
strip_h = 760; strip = Image.new("RGB", (W + 400, strip_h), (10, 10, 10))
fw = (W + 400) // len(faces)
for i, fp in enumerate(faces):
    f = Image.open(fp).convert("RGB"); f = ImageOps.fit(f, (fw + 160, strip_h), Image.LANCZOS, centering=(0.5, 0.42))
    g = ImageOps.grayscale(f); g = ImageEnhance.Contrast(g).enhance(1.35)
    tinted = ImageOps.colorize(g, black=(6, 10, 12), mid=(96, 112, 116), white=(236, 240, 236))
    # keep a little blood red from the original
    r = np.asarray(f).astype("float32"); t = np.asarray(tinted).astype("float32")
    red = np.clip((r[..., 0] - r[..., 1]) / 80.0, 0, 1)[..., None]
    mix = t * (1 - red * 0.7) + np.array([150, 20, 18]) * red * 0.7
    f2 = Image.fromarray(np.clip(mix, 0, 255).astype("uint8"))
    m = Image.new("L", f2.size, 255)
    ramp = np.ones(f2.size[::-1], "float32"); edge = 160
    ramp[:, :edge] *= np.linspace(0, 1, edge)[None, :]; ramp[:, -edge:] *= np.linspace(1, 0, edge)[None, :]
    m = Image.fromarray((ramp * 255).astype("uint8"))
    strip.paste(f2, (i * fw - 80, 0), m)
# torn edges
mask = Image.new("L", strip.size, 0); md = ImageDraw.Draw(mask)
def torn(y0, amp):
    n = strip.width // 6 + 2; y = np.zeros(n)
    for octave, a in [(160, 1.0), (40, 0.45), (12, 0.22), (4, 0.12)]:
        k = n // octave + 2; ctrl = rng.uniform(-1, 1, k)
        y += a * np.interp(np.arange(n), np.linspace(0, n - 1, k), ctrl)
    return [(i * 6, y0 + amp * v) for i, v in enumerate(y)]
top = torn(80, 46); bot = torn(strip_h - 80, 46)
md.polygon(top + list(reversed(bot)), fill=255)
mask = mask.filter(ImageFilter.GaussianBlur(1.0))
edge_light = Image.new("RGB", strip.size, (150, 148, 142))
em = mask.filter(ImageFilter.MaxFilter(5)); edge_mask = Image.fromarray(np.clip(np.asarray(em).astype(int) - np.asarray(mask).astype(int), 0, 255).astype("uint8"))
strip_rgba = strip.convert("RGBA"); strip_rgba.putalpha(mask)
sy = 1980
cover.paste(edge_light.crop((200, 0, 200 + W, strip_h)), (0, sy), edge_mask.crop((200, 0, 200 + W, strip_h)))
cover.paste(strip_rgba.crop((200, 0, 200 + W, strip_h)), (0, sy), strip_rgba.crop((200, 0, 200 + W, strip_h)))
# title from the game's own title art
t = Image.open(UI + "/Menu/rt_title.png").convert("RGBA"); t.thumbnail((1900, 900), Image.LANCZOS)
cover.paste(t, ((W - t.width) // 2, 1080), t)
d = ImageDraw.Draw(cover)
def spaced(text, f, y, fill, gap):
    total = sum(d.textlength(c, font=f) for c in text) + gap * (len(text) - 1); x = (W - total) / 2
    for ch in text:
        d.text((x, y), ch, font=f, fill=fill); x += d.textlength(ch, font=f) + gap
spaced("DESIGN DOCUMENT", font(118), 1080 + t.height + 40, (222, 222, 220), 22)
spaced("MIAN SARMAD UR REHMAN  ·  SYED ZAIN UL ABIDEEN  ·  MUHAMMAD SHAYAN", font(46), 3020, (170, 170, 170), 4)
spaced("TRINITY GAMING", font(70, "trebucbd.ttf"), 3110, (205, 205, 205), 18)
spaced("SECOND EDITION  ·  DECEMBER 2026", font(40), 3230, (120, 120, 120), 6)
cover.save(G + "/Cover_A4.png")

# ------------------------------------------------------------------ white flowcharts (the reference's style)
def flow(path, W, H, title, nodes, edges):
    im = Image.new("RGB", (W, H), "white"); d = ImageDraw.Draw(im)
    tf = font(34, "trebucbd.ttf"); tw = d.textlength(title, font=tf)
    d.text(((W - tw) / 2, 18), title, font=tf, fill=(0, 0, 0)); d.line([((W - tw) / 2, 58), ((W + tw) / 2, 58)], fill=(0, 0, 0), width=2)
    pos = {}
    f = font(19)
    for k, (x, y, text, shape) in nodes.items():
        lines = text.split("|"); w = max(d.textlength(l, font=f) for l in lines) + 30; h = 26 * len(lines) + 20
        if shape == "d":
            w, h = w + 30, h + 26
            d.polygon([(x, y - h / 2), (x + w / 2, y), (x, y + h / 2), (x - w / 2, y)], fill="white", outline=(0, 0, 0), width=2)
        else:
            d.rectangle([x - w / 2, y - h / 2, x + w / 2, y + h / 2], fill="white", outline=(0, 0, 0), width=2)
        for i, l in enumerate(lines):
            lw = d.textlength(l, font=f); d.text((x - lw / 2, y - 13 * len(lines) + i * 26), l, font=f, fill=(0, 0, 0))
        pos[k] = (x, y, w, h)
    def side(k, s):
        x, y, w, h = pos[k]; return {"t": (x, y - h / 2), "b": (x, y + h / 2), "l": (x - w / 2, y), "r": (x + w / 2, y)}[s]
    for a, sa, b, sb, col in edges:
        p0, p1 = side(a, sa), side(b, sb)
        if sa in "tb": pts = [p0, (p0[0], (p0[1] + p1[1]) / 2), (p1[0], (p0[1] + p1[1]) / 2), p1]
        else: pts = [p0, ((p0[0] + p1[0]) / 2, p0[1]), ((p0[0] + p1[0]) / 2, p1[1]), p1]
        c = (210, 30, 30) if col == "r" else (0, 0, 0)
        d.line(pts, fill=c, width=2)
        ang = math.atan2(pts[-1][1] - pts[-2][1], pts[-1][0] - pts[-2][0]); x2, y2 = p1
        d.polygon([(x2, y2), (x2 - 11 * math.cos(ang - 0.4), y2 - 11 * math.sin(ang - 0.4)), (x2 - 11 * math.cos(ang + 0.4), y2 - 11 * math.sin(ang + 0.4))], fill=c)
    im.save(path)

flow(G + "/Charts/Flow_Start.png", 1400, 1000, "Start Screen Flow Chart",
     {"boot": (700, 110, "Boot: logo + loading", "b"), "name": (700, 220, "Has a profile name?", "d"),
      "wel": (400, 330, "Welcome: name|+ portrait", "b"), "lob": (700, 440, "Lobby", "b"),
      "start": (250, 560, "START", "d"), "skins": (520, 560, "SKINS", "d"), "set": (760, 560, "SETTINGS", "d"),
      "cred": (990, 560, "CREDITS", "d"), "hud": (1210, 560, "HUD|(touch only)", "d"),
      "solo": (150, 690, "SOLO", "d"), "squad": (360, 690, "SQUAD", "d"),
      "quick": (230, 810, "Quick Match", "b"), "create": (430, 810, "Create Squad", "b"), "join": (630, 810, "Join by code", "b"),
      "load": (150, 930, "Loading > Intro > Match", "b"), "shop": (520, 690, "Skins shop", "b"), "opt": (760, 690, "Options screen", "b"),
      "roll": (990, 690, "Credits roll", "b"), "edit": (1210, 690, "HUD editor", "b")},
     [("boot", "b", "name", "t", ""), ("name", "l", "wel", "t", ""), ("wel", "b", "lob", "l", ""), ("name", "b", "lob", "t", ""),
      ("lob", "b", "start", "t", ""), ("lob", "b", "skins", "t", ""), ("lob", "b", "set", "t", ""), ("lob", "b", "cred", "t", ""), ("lob", "b", "hud", "t", ""),
      ("start", "b", "solo", "t", ""), ("start", "b", "squad", "t", ""), ("squad", "b", "quick", "t", ""), ("squad", "b", "create", "t", ""), ("squad", "b", "join", "t", ""),
      ("solo", "b", "load", "t", ""), ("skins", "b", "shop", "t", ""), ("set", "b", "opt", "t", ""), ("cred", "b", "roll", "t", ""), ("hud", "b", "edit", "t", "")])

opt_nodes = {"opt": (130, 110, "Options Screen", "b")}
groups = [("Graphics", [("Quality", "Mobile|PC"), ("Frame rate", "30 / 60 FPS (phone)|30 / 60 / 120 / VSync (PC)")]),
          ("Controls", [("Look speed", "Slider"), ("Invert look", "Off|On"), ("Controls", "Auto|Touch|Keyboard & mouse")]),
          ("Audio", [("Master", "0 - 10"), ("Effects", "0 - 10"), ("Music", "0 - 10")]),
          ("Feedback", [("Vibration", "Off|On")])]
edges = []; y = 210
for gname, opts in groups:
    gk = "g_" + gname; opt_nodes[gk] = (300, y, gname, "b"); edges.append(("opt", "b", gk, "l", "r"))
    for oname, vals in opts:
        ok = gk + oname; opt_nodes[ok] = (560, y, oname, "b"); edges.append((gk, "r", ok, "l", "r"))
        vk = ok + "v"; opt_nodes[vk] = (900, y, vals, "d"); edges.append((ok, "r", vk, "l", ""))
        y += 40 + 26 * len(vals.split("|")) + 20
    y += 20
flow(G + "/Charts/Flow_Options.png", 1150, y + 40, "Options Screen Flow Chart", opt_nodes, edges)

flow(G + "/Charts/Flow_InGame.png", 1400, 900, "In Game Menu Flow Chart",
     {"press": (700, 110, "Press Esc / pause button", "b"), "menu": (700, 220, "Pause menu", "b"),
      "res": (180, 350, "Resume", "d"), "rst": (440, 350, "Restart", "d"), "set": (700, 350, "Settings", "d"), "hud": (960, 350, "Customize HUD|(touch only)", "d"), "lv": (1230, 350, "Leave match", "d"),
      "back": (180, 480, "Back to the match", "b"), "new": (440, 480, "New match from|the base", "b"), "opt": (700, 480, "Options screen", "b"),
      "edit": (960, 480, "Drag / resize buttons", "b"), "lob": (1230, 480, "Lobby", "b"),
      "done": (960, 610, "DONE saves?|RESET restores", "d"), "save": (960, 760, "Back to the pause menu", "b"),
      "over": (300, 650, "Every player down", "b"), "card": (300, 760, "Results card:|TRY AGAIN or LOBBY", "b")},
     [("press", "b", "menu", "t", ""), ("menu", "b", "res", "t", ""), ("menu", "b", "rst", "t", ""), ("menu", "b", "set", "t", ""), ("menu", "b", "hud", "t", ""), ("menu", "b", "lv", "t", ""),
      ("res", "b", "back", "t", ""), ("rst", "b", "new", "t", ""), ("set", "b", "opt", "t", ""), ("hud", "b", "edit", "t", ""), ("lv", "b", "lob", "t", ""),
      ("edit", "b", "done", "t", ""), ("done", "b", "save", "t", ""), ("over", "b", "card", "t", "")])
print("art done")
