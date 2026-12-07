import sys, numpy as np
from PIL import Image, ImageFilter, ImageDraw, ImageEnhance
def bg(w, h):
    y, x = np.mgrid[0:h, 0:w]
    r = np.sqrt(((x - w/2)/(w/2))**2 + ((y - h*0.48)/(h/2))**2)
    v = np.clip(1 - r/1.25, 0, 1)
    base = 19 + 15 * v**1.4
    img = np.stack([base, base*1.04, base*1.01], -1)
    img += np.random.default_rng(1).normal(0, 1.2, img.shape)
    return Image.fromarray(np.clip(img, 0, 255).astype('uint8'), 'RGB')
def place(src, out, w, h, fill, shadow, gain=1.0):
    im = Image.open(src).convert('RGBA'); im = im.crop(im.getbbox())
    if gain != 1.0:
        rgb = ImageEnhance.Brightness(im.convert('RGB')).enhance(gain); rgb.putalpha(im.getchannel('A')); im = rgb
    s = min(w*fill[0]/im.width, h*fill[1]/im.height); im = im.resize((int(im.width*s), int(im.height*s)), Image.LANCZOS)
    canvas = bg(w, h).convert('RGBA')
    x = (w - im.width)//2; y = (h - im.height)//2 if not shadow else int(h*0.93) - im.height
    if shadow:
        sh = Image.new('RGBA', (w, h), (0,0,0,0)); d = ImageDraw.Draw(sh)
        cx, cy = w//2, int(h*0.93); d.ellipse([cx-im.width*0.45, cy-h*0.018, cx+im.width*0.45, cy+h*0.018], fill=(0,0,0,170))
        canvas = Image.alpha_composite(canvas, sh.filter(ImageFilter.GaussianBlur(h*0.012)))
    else:
        glow = Image.new('RGBA', (w, h), (0,0,0,0)); a = im.getchannel('A').point(lambda p: 90 if p > 10 else 0)
        g = Image.new('RGBA', im.size, (0,0,0,0)); g.putalpha(a); glow.paste(g, (x, y+int(h*0.02)), g)
        canvas = Image.alpha_composite(canvas, glow.filter(ImageFilter.GaussianBlur(h*0.02)))
    canvas.alpha_composite(im, (x, y))
    canvas.convert('RGB').save(out)
G = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Docs/GDD_Shots"
place('gdd/pistol_raw3.png', G + '/Guns/Gun_Pistol.png', 1536, 900, (0.62, 0.78), False)
place('gdd/shotgun_raw2.png', G + '/Guns/Gun_Shotgun.png', 1536, 900, (0.86, 0.6), False)
for z, gain in [('wanderer',1.0),('runner',1.0),('ghoul',0.95),('bloater',0.92),('horror',0.85)]:
    place(f'gdd/z_{z}.png', G + f'/Zombies/Zombie_{z.capitalize()}.png', 1000, 1300, (0.8, 0.84), True, gain)
print('ok')
