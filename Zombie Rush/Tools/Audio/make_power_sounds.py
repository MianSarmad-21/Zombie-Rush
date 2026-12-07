"""The base's electric fence sounds. Standard library only, 44.1 kHz mono 16 bit.

Run:  python Tools/Audio/make_power_sounds.py
Writes Assets/Audio/SFX/:
  Fence_Zap.wav      0.55 s  a hard electric snap with a buzzing tail (zombie or player hits the current)
  Fence_Hum.wav      2.0 s   the live gate current: mains hum with a fizz and soft crackles; loops seamlessly
  Fence_Switch.wav   0.4 s   the gate switch lever: a heavy clunk and a relay click
  Fence_PowerUp.wav  0.9 s   the current coming back: a rising whine into a snap
"""
import math
import os
import random
import struct
import wave

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Assets", "Audio", "SFX")


def write(name, samples, gain=0.9):
    peak = max(abs(x) for x in samples) or 1.0
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x / peak * gain)) * 32767)) for x in samples))
    print("wrote", path)


def buzz(t, f):
    """A harsh mains buzz: a clipped sine with its odd harmonics."""
    s = math.sin(2 * math.pi * f * t)
    return max(-0.6, min(0.6, s * 1.8)) + 0.35 * math.sin(2 * math.pi * f * 3 * t) + 0.18 * math.sin(2 * math.pi * f * 5 * t)


# ---- zap
random.seed(3)
n = int(RATE * 0.55)
out = []
prev = lp = 0.0
crack = sorted(random.uniform(0.0, 0.3) for _ in range(30))
for i in range(n):
    t = i / RATE
    env = min(1.0, t / 0.002) * math.exp(-t * 7.0)
    white = random.uniform(-1, 1)
    hp = white - prev
    prev = white
    lp += (hp - lp) * 0.6
    s = lp * 0.8 * math.exp(-t * 14) + buzz(t, 120 + 40 * math.exp(-t * 10)) * 0.55
    for c in crack:
        d = t - c
        if 0 <= d < 0.004:
            s += math.exp(-d * 1400) * random.uniform(-1, 1) * 2.5
    out.append(s * env)
write("Fence_Zap.wav", out)

# ---- hum loop (whole cycles of 50 Hz and its partners in 2 s, noise faded in at both ends of a crossfade)
random.seed(8)
L = 2.0
n = int(RATE * L)
noise = [random.uniform(-1, 1) for _ in range(n)]
out = []
lp = 0.0
fizz = []
for i in range(n):
    lp += (noise[i] - lp) * 0.3
    fizz.append(noise[i] - lp)
crack = [random.uniform(0.05, L - 0.05) for _ in range(9)]
for i in range(n):
    t = i / RATE
    s = buzz(t, 50.0) * 0.5 + 0.25 * math.sin(2 * math.pi * 100 * t) + 0.08 * math.sin(2 * math.pi * 150 * t)
    wob = 0.75 + 0.25 * math.sin(2 * math.pi * 1.5 * t)          # 3 whole wobbles in 2 s
    s = s * wob
    # fizz crossfaded with its own other end so the loop seam is clean
    k = i / n
    f = fizz[i] * (1 - k) + fizz[(i + n // 2) % n] * k
    s += f * 0.18 * (0.6 + 0.4 * math.sin(2 * math.pi * 2.5 * t) ** 2)
    for c in crack:
        d = t - c
        if 0 <= d < 0.005:
            s += math.exp(-d * 1100) * noise[(i * 7) % n] * 1.4
    out.append(s)
write("Fence_Hum.wav", out, gain=0.7)

# ---- switch clunk
random.seed(2)
n = int(RATE * 0.4)
out = []
lp = 0.0
for i in range(n):
    t = i / RATE
    white = random.uniform(-1, 1)
    lp += (white - lp) * 0.08
    thud = (math.sin(2 * math.pi * 85 * t) * 0.9 + lp * 1.5) * math.exp(-t * 28) * min(1.0, t / 0.002)
    clank = math.sin(2 * math.pi * 1650 * t) * math.exp(-t * 60) * 0.35 + math.sin(2 * math.pi * 2430 * t) * math.exp(-t * 75) * 0.2
    d = t - 0.12   # relay click
    click = (random.uniform(-1, 1) * math.exp(-d * 900) * 0.9) if 0 <= d < 0.01 else 0.0
    out.append(thud + clank + click)
write("Fence_Switch.wav", out)

# ---- power up
random.seed(4)
n = int(RATE * 0.9)
out = []
phase = 0.0
prev = lp = 0.0
for i in range(n):
    t = i / RATE
    f = 60 + 900 * (t / 0.75) ** 2 if t < 0.75 else 120
    phase += 2 * math.pi * f / RATE
    rise = min(1.0, t / 0.75)
    s = math.sin(phase) * 0.35 * rise if t < 0.75 else 0.0
    white = random.uniform(-1, 1)
    hp = white - prev
    prev = white
    lp += (hp - lp) * 0.6
    if t >= 0.75:   # the snap as it goes live
        d = t - 0.75
        s += (lp * 1.2 + buzz(d, 120) * 0.6) * math.exp(-d * 18)
    else:
        s += lp * 0.06 * rise
    out.append(s)
write("Fence_PowerUp.wav", out)
