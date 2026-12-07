"""Poster cover from the portrait key art: title in the sky, credits over a dark fade."""
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
SCR = r"C:/Users/Sarmad/AppData/Local/Temp/claude/s/060322676549/scratchpad/gdd"
G = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Docs/GDD_Shots"
UI = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Assets/UI/Rush"
F = "C:/Windows/Fonts/"
def font(sz, n="trebuc.ttf"): return ImageFont.truetype(F + n, sz)

W, H = 2480, 3508
art = Image.open(G + "/Gemini_Cover.png").convert("RGB").resize((W, H), Image.LANCZOS)
a = np.asarray(art).astype("float32")
y = np.linspace(0, 1, H)[:, None, None]
top = np.clip(1 - y / 0.30, 0, 1) ** 1.6 * 0.7          # darken the sky behind the title
bot = np.clip((y - 0.80) / 0.17, 0, 1) ** 1.2 * 0.93    # dark fade for the credits
x = np.linspace(-1, 1, W)[None, :, None]; yy = np.linspace(-1, 1, H)[:, None, None]
vig = 1 - 0.38 * np.clip(x ** 2 + (yy * 0.8) ** 2, 0, 1)
a = a * (1 - top) * (1 - bot) * vig
a += np.random.default_rng(3).normal(0, 1.5, a.shape)    # film grain
img = Image.fromarray(np.clip(a, 0, 255).astype("uint8"))

d = ImageDraw.Draw(img)
def spaced(text, f, yy, fill, gap):
    total = sum(d.textlength(c, font=f) for c in text) + gap * (len(text) - 1); xx = (W - total) / 2
    for ch in text:
        d.text((xx, yy), ch, font=f, fill=fill); xx += d.textlength(ch, font=f) + gap
    return total

t = Image.open(UI + "/Menu/rt_title.png").convert("RGBA"); t.thumbnail((2050, 1000), Image.LANCZOS)
ty = 170
glow = Image.new("RGBA", img.size, (0, 0, 0, 0)); glow.paste((255, 90, 30, 150), ((W - t.width) // 2, ty), t.getchannel("A"))
img = Image.alpha_composite(img.convert("RGBA"), glow.filter(ImageFilter.GaussianBlur(40))).convert("RGB")
img.paste(t, ((W - t.width) // 2, ty), t)
d = ImageDraw.Draw(img)
yy = ty + t.height + 50
d.line([(W / 2 - 700, yy), (W / 2 + 700, yy)], fill=(190, 40, 30), width=5)
spaced("DESIGN DOCUMENT", font(132), yy + 50, (236, 234, 230), 26)
d.line([(W / 2 - 700, yy + 250), (W / 2 + 700, yy + 250)], fill=(190, 40, 30), width=5)

spaced("MIAN SARMAD UR REHMAN  ·  SYED ZAIN UL ABIDEEN  ·  MUHAMMAD SHAYAN", font(50), 3090, (200, 200, 200), 5)
spaced("TRINITY GAMING", font(84, "trebucbd.ttf"), 3190, (236, 236, 236), 22)
spaced("WAVE SURVIVAL  ·  SOLO & SQUAD CO-OP  ·  PC & MOBILE", font(42), 3335, (150, 150, 150), 7)
img.save(G + "/Cover_A4.png")

# page 2: the wide key art, lightly graded the same way
w = Image.open(G + "/Gemini_Wide.png").convert("RGB")
wa = np.asarray(w).astype("float32"); Hh, Ww = wa.shape[:2]
xx = np.linspace(-1, 1, Ww)[None, :, None]; yv = np.linspace(-1, 1, Hh)[:, None, None]
wa *= 1.0
Image.fromarray(np.clip(wa, 0, 255).astype("uint8")).save(G + "/KeyArt_Wide.jpg", quality=92)
print("cover done")
