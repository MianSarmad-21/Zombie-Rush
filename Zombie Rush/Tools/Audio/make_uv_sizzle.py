"""The UV perimeter's burn sound: a short hissing sizzle with crackles (a zombie's skin in the UV light).

Run:  python Tools/Audio/make_uv_sizzle.py
Writes Assets/Audio/SFX/UV_Sizzle.wav (44.1 kHz mono, 16 bit, 0.85 s). Standard library only.
"""
import math
import os
import random
import struct
import wave

RATE = 44100
LENGTH = 0.85
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Assets", "Audio", "SFX", "UV_Sizzle.wav")

random.seed(11)
n = int(RATE * LENGTH)
samples = []
prev, lp, lp2 = 0.0, 0.0, 0.0
pops = sorted(random.uniform(0.02, LENGTH * 0.8) for _ in range(26))
for i in range(n):
    t = i / RATE
    # envelope: quick flare, then a hiss that dies away
    env = min(1.0, t / 0.015) * (0.35 + 0.65 * math.exp(-t * 5.0)) * math.exp(-t * 2.2)
    white = random.uniform(-1, 1)
    hp = white - prev            # high-passed noise: the hiss
    prev = white
    lp += (hp - lp) * 0.55        # take the harshest top off
    lp2 += (white - lp2) * 0.04   # a little low body underneath
    s = lp * 0.75 + lp2 * 0.6
    # crackles: short bright clicks
    for p in pops:
        d = t - p
        if 0 <= d < 0.006:
            s += math.exp(-d * 900) * random.uniform(-1, 1) * 2.2
    samples.append(s * env)
peak = max(abs(x) for x in samples) or 1.0
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with wave.open(OUT, "wb") as w:
    w.setnchannels(1)
    w.setsampwidth(2)
    w.setframerate(RATE)
    w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x / peak * 0.9)) * 32767)) for x in samples))
print("wrote", OUT)
