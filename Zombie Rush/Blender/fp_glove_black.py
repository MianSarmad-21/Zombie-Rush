"""The rifle's first-person gloves (G36 hand pack, Blender/fp_pack_rifle.py) in the pistol's black leather look: the pack's
glove map recoloured to black with its own light and shade, and its normal map (Textures/Pack_Glove_Normal2K.png from
Blender/fp_glove_maps.py) given the same stitch relief and leather grain as the pistol (Blender/glove_leather.py).
Writes Textures/Pack_Glove_Black_Albedo.png and Pack_Glove_Black_Normal.png at SIZE. The sleeves use the pistol's tiled
black cloth (Textures/FP2_Sleeve_*.png, Blender/fp_sleeve_cloth.py). GunSetupTools.PackMaterials reads these.
Run: blender -b -P Blender/fp_glove_black.py
"""
import bpy, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import glove_leather

PROJECT = "C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush"
TEX = PROJECT + "/Assets/Models/2026-11-10_FPArms/Textures"
SRC = "C:/Mian Sarmad/Unity/Downloads/Guns_2026-11-28/GameAssets/FPH/g36-with-hands-and-animation/textures/glove_2_col.png"
SIZE = 2048
DETAIL = dict(recolor=True, normal_gain=1.6, detail=4.0, grain_amt=0.35)

def load(path, size):
    im = bpy.data.images.load(path, check_existing=False)
    if tuple(im.size) != (size, size): im.scale(size, size)
    a = np.array(im.pixels[:], np.float32).reshape(size, size, 4); bpy.data.images.remove(im)
    return a

def save(a, path, color):
    im = bpy.data.images.new(os.path.basename(path), a.shape[1], a.shape[0], alpha=True)
    im.colorspace_settings.name = "sRGB" if color else "Non-Color"
    im.pixels.foreach_set(np.ascontiguousarray(a, np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save(); bpy.data.images.remove(im)

col = load(SRC, SIZE); nrm = load(TEX + "/Pack_Glove_Normal2K.png", SIZE)
col[..., :3], nrm[..., :3] = glove_leather.leather(col[..., :3], nrm[..., :3], **DETAIL)
col[..., 3] = 1.0; nrm[..., 3] = 1.0
save(col, TEX + "/Pack_Glove_Black_Albedo.png", True)
save(nrm, TEX + "/Pack_Glove_Black_Normal.png", False)
print("[gloveblack] wrote Pack_Glove_Black_Albedo.png and Pack_Glove_Black_Normal.png", flush=True)
