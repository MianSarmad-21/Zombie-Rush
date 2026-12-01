"""The pistol grip for the helicopter door clip (clips_player.py door()), read off a grip file.

Run:  blender -b Blender/Grip_Pistol.blend -P Blender/grip_door_json.py -- [out.json]

Reads the baked third-person hold (actions Idle on Pistol_Rig and Pistol_Idle on Player_Rig, frame 1) and writes
Blender/haven_pistol_grip.json (or the path given):
  hand_to_gun: the Gun bone's frame (unscaled: origin on the grip, muzzle -Y, top +Z) in the RightHand bone's frame;
  gun_scale:   the gun rig's scale (the game's pistol import scale);
  fingers:     every RightHand finger and thumb bone's local rotation (w, x, y, z).
The game puts the intro pistol on the hand by the gun's Idle body clip, so the door clip must be rebuilt from this
file every time the pistol grip changes, or the hand and the gun no longer meet.
"""
import json
import os
import sys

import bpy
from mathutils import Matrix

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else os.path.join(PROJECT, "Blender", "haven_pistol_grip.json")

sc = bpy.context.scene
body = bpy.data.objects["Player_Rig"]
gun = bpy.data.objects["Pistol_Rig"]
gun.animation_data.action = bpy.data.actions["Idle"]
body.animation_data.action = bpy.data.actions["Pistol_Idle"]
sc.frame_set(1)
bpy.context.view_layer.update()

l, r, s = (gun.matrix_world @ gun.pose.bones["Gun"].matrix).decompose()
G = Matrix.LocRotScale(l, r, None)
H = body.matrix_world @ body.pose.bones["RightHand"].matrix
hand_to_gun = H.inverted() @ G
fingers = {}
for pb in body.pose.bones:
    if pb.name.startswith("RightHand") and pb.name != "RightHand":
        q = pb.matrix_basis.to_quaternion()
        fingers[pb.name] = [q.w, q.x, q.y, q.z]
out = {"hand_to_gun": [list(row) for row in hand_to_gun], "gun_scale": list(gun.scale), "fingers": fingers}
json.dump(out, open(OUT, "w"), indent=1)
print("ZR_DOORGRIP gun origin in hand", tuple(round(x, 4) for x in hand_to_gun.translation), "scale", tuple(round(x, 3) for x in gun.scale),
      len(fingers), "finger bones ->", OUT)
