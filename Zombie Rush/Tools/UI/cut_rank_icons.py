"""Cuts the 16 rank badges out of the user's rank sheet (Docs/Art/rank_icons_sheet.png, 1376 x 768) into
Assets/UI/Rush/Icons/Ranks/rank_<tier>_<step>.png (rank_legend.png), 256 x 256, transparent background.

The sheet's background is a dark blue-grey gradient: each badge's alpha comes from how far a pixel's colour is from
the background colour around it (median of the crop's border), so glows keep a soft edge; colours are then
un-mixed from the background. The sheet's "12." number labels and text are outside the crop boxes or masked.
The sheet has Diamond III twice: the first (row 3, left) is used.
Run:  python Tools/UI/cut_rank_icons.py
"""
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SHEET = os.path.join(ROOT, "Docs", "Art", "rank_icons_sheet.png")
OUT = os.path.join(ROOT, "Assets", "UI", "Rush", "Icons", "Ranks")
SIZE = 256

# name, crop box (x0, y0, x1, y1) on the sheet, and the sheet's number label to mask (x0, y0, x1, y1) or None
ICONS = [
    ("rank_bronze_3",   (70, 40, 245, 212),  (55, 40, 92, 72)),
    ("rank_bronze_2",   (285, 40, 460, 212), (272, 40, 308, 72)),
    ("rank_bronze_1",   (500, 40, 675, 212), (487, 40, 522, 72)),
    ("rank_silver_3",   (712, 40, 890, 212), (700, 40, 735, 72)),
    ("rank_silver_2",   (928, 40, 1105, 212), (915, 40, 950, 72)),
    ("rank_silver_1",   (1135, 40, 1330, 212), (1128, 40, 1165, 72)),
    ("rank_gold_3",     (70, 262, 245, 458),  (55, 280, 92, 315)),
    ("rank_gold_2",     (285, 262, 460, 458), (272, 280, 308, 315)),
    ("rank_gold_1",     (488, 262, 690, 458), (485, 280, 518, 315)),
    ("rank_platinum_3", (712, 262, 890, 458), (697, 280, 735, 315)),
    ("rank_platinum_2", (928, 262, 1105, 458), (910, 280, 950, 315)),
    ("rank_platinum_1", (1120, 262, 1340, 458), (1118, 280, 1160, 315)),
    ("rank_diamond_3",  (72, 515, 245, 708),  (40, 522, 85, 556)),
    ("rank_diamond_2",  (505, 515, 670, 708), (482, 522, 525, 556)),
    ("rank_diamond_1",  (708, 512, 900, 708), (695, 522, 735, 556)),
    ("rank_legend",     (1110, 505, 1350, 712), (1085, 522, 1130, 556)),
]

LOW, HIGH = 14.0, 60.0   # colour distance from the background: fully clear below LOW, fully solid above HIGH


def cut(sheet, box, mask_box):
    crop = sheet[box[1]:box[3], box[0]:box[2]].astype(np.float32)
    rgb = crop[..., :3]
    h, w = rgb.shape[:2]
    border = np.concatenate([rgb[0], rgb[-1], rgb[:, 0], rgb[:, -1]])
    bg = np.median(border, axis=0)
    # the background is a gradient: estimate it per row/column from the crop's edges for a closer match
    left, right = np.median(rgb[:, :6], axis=1), np.median(rgb[:, -6:], axis=1)
    # an edge pixel that isn't background (a number label, a wing tip) would bend the estimate: use the crop's
    # overall background colour on those rows instead
    for edge in (left, right):
        off = np.sqrt(((edge - bg) ** 2).sum(axis=1)) > 8.0
        edge[off] = bg
    tx = np.linspace(0.0, 1.0, w)[None, :, None]
    bg_map = left[:, None, :] * (1 - tx) + right[:, None, :] * tx
    bg_map = 0.5 * bg_map + 0.5 * bg
    dist = np.sqrt(((rgb - bg_map) ** 2).sum(axis=2))
    alpha = np.clip((dist - LOW) / (HIGH - LOW), 0.0, 1.0)
    if mask_box is not None:
        mx0, my0, mx1, my1 = mask_box
        x0, y0 = max(0, mx0 - box[0]), max(0, my0 - box[1])
        x1, y1 = min(w, mx1 - box[0]), min(h, my1 - box[1])
        if x1 > x0 and y1 > y0:
            alpha[y0:y1, x0:x1] = 0.0
    # un-mix the background out of soft edges: colour = (pixel - bg * (1 - a)) / a
    a3 = np.maximum(alpha[..., None], 1e-3)
    fg = np.clip((rgb - bg_map * (1 - alpha[..., None])) / a3, 0, 255)
    out = np.dstack([fg, alpha * 255]).astype(np.uint8)
    img = Image.fromarray(out, "RGBA")
    bbox = img.getbbox()
    if bbox:
        img = img.crop(bbox)
    # square, centred, a small margin, then the final size
    side = int(max(img.size) * 1.08)
    sq = Image.new("RGBA", (side, side), (0, 0, 0, 0))
    sq.paste(img, ((side - img.size[0]) // 2, (side - img.size[1]) // 2), img)
    return sq.resize((SIZE, SIZE), Image.LANCZOS)


def main():
    os.makedirs(OUT, exist_ok=True)
    sheet = np.array(Image.open(SHEET).convert("RGBA"))
    for name, box, mask in ICONS:
        cut(sheet, box, mask).save(os.path.join(OUT, name + ".png"))
        print("saved", name)


main()
