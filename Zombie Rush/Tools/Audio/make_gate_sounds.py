"""Base gate sounds: the closing alarm (one klaxon whoop, played once a second in the last seconds) and the UV
power failing (a hum that sags and dies with electric crackles).

Run:  python Tools/Audio/make_gate_sounds.py
Writes Assets/Audio/SFX/Gate_Alarm.wav (0.6 s) and Assets/Audio/SFX/UV_PowerDown.wav (2.2 s), 44.1 kHz mono 16 bit.
Standard library only.
"""
import math
import os
import random
import struct
import wave

RATE = 44100
SFX = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Assets", "Audio", "SFX")


def write(name, samples, level=0.9):
    peak = max(abs(x) for x in samples) or 1.0
    os.makedirs(SFX, exist_ok=True)
    path = os.path.join(SFX, name)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x / peak * level)) * 32767)) for x in samples))
    print("wrote", path)


def alarm():
    """A klaxon whoop: a buzzy square-ish tone sweeping up, with a hard start and a short tail."""
    length = 0.6
    n = int(RATE * length)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = 520 + 380 * min(1.0, t / 0.45)          # sweep up
        phase += 2 * math.pi * f / RATE
        s = math.tanh(math.sin(phase) * 3.0)         # clipped sine: buzzy horn
        s += 0.35 * math.tanh(math.sin(phase * 2.01) * 2.0)
        env = min(1.0, t / 0.01) * (1.0 if t < 0.48 else math.exp(-(t - 0.48) * 30))
        out.append(s * env)
    write("Gate_Alarm.wav", out, 0.75)


def power_down():
    """Mains hum sagging in pitch and dying, with crackles and a last thunk of the breakers."""
    random.seed(23)
    length = 2.2
    n = int(RATE * length)
    out, phase = [], 0.0
    pops = sorted(random.uniform(0.05, 1.6) for _ in range(30))
    for i in range(n):
        t = i / RATE
        k = min(1.0, t / 1.7)
        f = 120 * (1.0 - 0.75 * k * k)               # hum sags
        phase += 2 * math.pi * f / RATE
        hum = math.sin(phase) + 0.5 * math.sin(phase * 2) + 0.3 * math.sin(phase * 3) + 0.2 * math.sin(phase * 5)
        env = min(1.0, t / 0.02) * max(0.0, 1.0 - k) ** 1.4
        s = hum * env * 0.6
        for p in pops:
            d = t - p
            if 0 <= d < 0.008:
                s += math.exp(-d * 700) * random.uniform(-1, 1) * 1.6
        d = t - 1.75                                  # breakers: a dull thunk
        if d >= 0:
            s += math.sin(2 * math.pi * 55 * d) * math.exp(-d * 14) * 1.2
        out.append(s)
    write("UV_PowerDown.wav", out, 0.85)


alarm()
power_down()
