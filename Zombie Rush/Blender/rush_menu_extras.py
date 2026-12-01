"""Extra Rush kit art for the main menu redesign (2026-11-30): side tile icons and the profile banner plate.

Run:  blender -b Blender/RushUI.blend -P Blender/rush_menu_extras.py
Uses RushUI.blend's own text blocks (rush_icons for the flat icon drawing, rush_jobs for metal plates), so the new art
matches the kit. The blend is not saved. Writes into Assets/UI/Rush:
  Icons/ri_skins.png    a spray can with a paint mist (weapon skins)
  Icons/ri_hud.png      a phone with a stick and buttons on it (customize HUD)
  Icons/ri_credits.png  a film strip (credits)
  Menu/rp_banner.png    the profile banner plate: wide, chamfered, blood-scratched, rivets at the right end
"""
import math

import bpy

exec(bpy.data.texts["rush_icons"].as_string())   # Ico, icon(), render_icons, ICONS, helpers from rush_flat / rush_helpers


@icon("skins")
def _(I):
    I.box(30, 46, 74, 118, r=10)                       # can body
    I.stroke([(30, 66), (74, 66)], 4, cut=True)        # label band
    I.stroke([(30, 98), (74, 98)], 4, cut=True)
    I.box(40, 30, 64, 46, r=3)                         # shoulder
    I.box(46, 18, 58, 30, r=2)                         # nozzle
    I.box(58, 21, 66, 27)                              # nozzle tip
    for (x, y, r) in ((84, 18, 5), (96, 26, 6), (108, 16, 4), (90, 38, 4), (106, 40, 6), (118, 30, 4), (100, 54, 4), (116, 56, 3)):
        I.circle(x, y, r)                              # mist


@icon("hud")
def _(I):
    I.box(6, 26, 122, 102, r=12)                       # phone on its side
    I.box(14, 34, 114, 94, r=6, cut=True)              # screen
    I.ring(36, 74, 13, 5)                              # move stick
    I.circle(36, 74, 5)
    I.circle(92, 74, 11)                               # fire button
    I.circle(104, 50, 6)                               # small buttons
    I.circle(80, 48, 6)
    I.box(54, 40, 74, 44, r=2)                         # top bar


@icon("credits")
def _(I):
    I.box(14, 22, 114, 106, r=6)                       # film strip
    for x in range(22, 112, 16):                       # sprocket holes, top and bottom
        I.box(x, 28, x + 8, 36, cut=True, r=1)
        I.box(x, 92, x + 8, 100, cut=True, r=1)
    I.box(22, 44, 60, 84, cut=True, r=3)               # two frames
    I.box(68, 44, 106, 84, cut=True, r=3)
    I.fill([(36, 52), (36, 76), (52, 64)])             # a play mark in the first frame
    I.circle(87, 64, 9)                                # a dot in the second


done = render_icons(["skins", "hud", "credits"])
print("ZR_MENU icons", done)

exec(bpy.data.texts["rush_jobs"].as_string())       # job(), run(), plate helpers


def b_banner(c):
    plate("Banner", chamfer_rect(6.2, 1.5, (0.1, 0.42, 0.1, 0.42)), 0.12, 0.12, 0.07, mats=("RushMetalBlood", "RushRecessBlood"), coll=c)
    rivets(c, [(2.88, 0.52), (2.88, -0.52)], 0.03, 0.12)


job("M_banner", 6.4, 1.7, "Menu/rp_banner.png", b_banner)
print("ZR_MENU plates", run(["M_banner"]))
