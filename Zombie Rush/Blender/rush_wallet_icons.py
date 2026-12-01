"""Wallet icons (2026-11-30): the lasting currencies, coins and gems, for the lobby balance, the skins window, the buy
button and the results screen.

Run:  blender -b Blender/RushUI.blend -P Blender/rush_wallet_icons.py
Uses RushUI.blend's flat icon drawing. Writes white-on-clear PNGs (tinted in Unity: coins gold, gems cyan) and a
blurred _glow copy of each into Assets/UI/Rush/Icons/:
  ri_coin   a thick coin: rim ring, a star struck in the middle
  ri_gem    a cut gem: flat table, crown and pointed pavilion with facet lines
The blend is not saved.
"""
import math

import bpy

exec(bpy.data.texts["rush_icons"].as_string())


def star(cx, cy, r_out, r_in, n=5, rot_deg=-90):
    pts = []
    for i in range(2 * n):
        r = r_out if i % 2 == 0 else r_in
        a = math.radians(rot_deg + i * 180 / n)
        pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


@icon("coin")
def _(I):
    I.circle(64, 64, 56, n=96)
    I.ring(64, 64, 44, 5, cut=True)
    I.fill(star(64, 66, 28, 12), cut=True)


@icon("gem")
def _(I):
    I.fill([(36, 22), (92, 22), (118, 50), (64, 116), (10, 50)])
    for a, b in (((10, 50), (118, 50)), ((36, 22), (48, 50)), ((92, 22), (80, 50)), ((64, 22), (48, 50)), ((64, 22), (80, 50)),
                 ((48, 50), (64, 116)), ((80, 50), (64, 116))):
        I.stroke([a, b], 3.5, cut=True)


print("ZR_WALLET", render_icons(["coin", "gem"], glow=("coin", "gem")))
