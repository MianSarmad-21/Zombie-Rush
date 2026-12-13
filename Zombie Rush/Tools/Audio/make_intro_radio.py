"""The intro cutscene's sounds. Standard library only, mono 16 bit.

Run (from the project folder, after Tools/Audio/intro_voices.ps1):  python Tools/Audio/make_intro_radio.py
Reads the raw voice takes from Temp/IntroVoices/raw and writes Assets/Resources/ZombieRush/Cutscene/:
  Voice/<id>.wav    each radio line through a radio: narrow band (400 Hz to 3 kHz), driven a little, a hiss under
                    it, eased in and out (no key click and no release burst: both came out as a sharp "tik")
  Intro_Wind.wav    4 s seamless loop: wind rushing past an open helicopter door, with slow gusts
  Intro_NvOn.wav    0.8 s: night-vision goggles powering up, a soft rising whine (no click: it read as a "tak")
Prints each file's length: the intro's line timings (IntroConfig.lines) must leave room for them.
"""
import math
import os
import random
import struct
import wave

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RAW = os.path.join(ROOT, "Temp", "IntroVoices", "raw")
OUT = os.path.join(ROOT, "Assets", "Resources", "ZombieRush", "Cutscene")
RATE = 22050


def read(path):
    with wave.open(path, "rb") as w:
        ch, width, rate, n = w.getnchannels(), w.getsampwidth(), w.getframerate(), w.getnframes()
        data = w.readframes(n)
    if width != 2:
        raise ValueError(f"{path}: expected 16 bit, got {width * 8}")
    s = struct.unpack("<%dh" % (len(data) // 2), data)
    s = [s[i * ch] / 32768.0 for i in range(len(s) // ch)]   # first channel
    return s, rate


def write(path, samples, rate, gain=0.9):
    peak = max(abs(x) for x in samples) or 1.0
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x / peak * gain)) * 32767)) for x in samples))
    print(f"wrote {os.path.relpath(path, ROOT)}  {len(samples) / rate:.2f} s")


def resample(s, src, dst):
    if src == dst:
        return s
    n = int(len(s) * dst / src)
    out = []
    for i in range(n):
        x = i * src / dst
        k = int(x)
        f = x - k
        a = s[k] if k < len(s) else 0.0
        b = s[k + 1] if k + 1 < len(s) else 0.0
        out.append(a + (b - a) * f)
    return out


def biquad(s, rate, kind, freq, q=0.707):
    """RBJ cookbook low/high pass."""
    w0 = 2 * math.pi * freq / rate
    cw, sw = math.cos(w0), math.sin(w0)
    alpha = sw / (2 * q)
    if kind == "lp":
        b0, b1, b2 = (1 - cw) / 2, 1 - cw, (1 - cw) / 2
    else:
        b0, b1, b2 = (1 + cw) / 2, -(1 + cw), (1 + cw) / 2
    a0, a1, a2 = 1 + alpha, -2 * cw, 1 - alpha
    b0, b1, b2, a1, a2 = b0 / a0, b1 / a0, b2 / a0, a1 / a0, a2 / a0
    out, x1, x2, y1, y2 = [], 0.0, 0.0, 0.0, 0.0
    for x in s:
        y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2
        x2, x1, y2, y1 = x1, x, y1, y
        out.append(y)
    return out


def trim(s, rate, floor=0.01, pad=0.03):
    """Cuts the silence the voice engine leaves before and after the words."""
    idx = [i for i, x in enumerate(s) if abs(x) > floor]
    if not idx:
        return s
    a = max(0, idx[0] - int(pad * rate))
    b = min(len(s), idx[-1] + int(pad * rate))
    return s[a:b]


def radio(s, rate, rng):
    s = trim(s, rate)
    for _ in range(2):
        s = biquad(s, rate, "hp", 400)
        s = biquad(s, rate, "lp", 3000)
    peak = max(abs(x) for x in s) or 1.0
    drive = 2.6
    s = [math.tanh(x / peak * drive) / math.tanh(drive) for x in s]
    # hiss: band-limited noise under the words; the whole take fades in and out (a hard start or end, or a burst
    # of release noise, comes out as a sharp "tik" between the lines)
    lead = int(0.04 * rate)
    tail = int(0.12 * rate)
    s = [0.0] * lead + s + [0.0] * tail
    hiss = [rng.uniform(-1, 1) for _ in s]
    hiss = biquad(biquad(hiss, rate, "hp", 1200), rate, "lp", 5000)
    n = len(s)
    fade = int(0.04 * rate)
    out = []
    for i, x in enumerate(s):
        k = min(1.0, i / fade, (n - 1 - i) / fade)
        k = k * k * (3 - 2 * k)
        out.append((x + hiss[i] * 0.05) * k)
    return out


def wind(rate, rng, seconds=4.0):
    n = int(seconds * rate)
    fade = int(0.5 * rate)
    noise = [rng.uniform(-1, 1) for _ in range(n + fade)]
    low = biquad(biquad(noise, rate, "lp", 700), rate, "hp", 60)
    hi = biquad(biquad(noise, rate, "hp", 1800), rate, "lp", 4200)
    s = []
    for i in range(n + fade):
        t = i / rate
        gust = 0.65 + 0.35 * math.sin(2 * math.pi * t / seconds) * math.sin(2 * math.pi * 2 * t / seconds + 1.0)
        s.append(low[i] * gust + hi[i] * 0.18 * gust * gust)
    # fold the extra tail over the start: a seamless loop
    for i in range(fade):
        k = i / fade
        s[i] = s[i] * k + s[n + i] * (1 - k)
    return s[:n]


def nv_on(rate, rng, seconds=0.8):
    n = int(seconds * rate)
    s, ph = [], 0.0
    for i in range(n):
        t = i / rate
        f = 2200 + 6200 * (1 - math.exp(-t * 4.0))           # rises fast, then settles high
        ph += 2 * math.pi * f / rate
        env = min(1.0, t / 0.12) ** 2 * (1.0 if t < seconds - 0.25 else (seconds - t) / 0.25)
        s.append((math.sin(ph) * 0.35 + math.sin(2 * ph) * 0.08) * env)
    return s


def main():
    rng = random.Random(47)
    if not os.path.isdir(RAW):
        raise SystemExit(f"No raw takes in {RAW}: run Tools/Audio/intro_voices.ps1 first.")
    for name in sorted(os.listdir(RAW)):
        if not name.endswith(".wav"):
            continue
        s, rate = read(os.path.join(RAW, name))
        s = resample(s, rate, RATE)
        write(os.path.join(OUT, "Voice", name), radio(s, RATE, rng), RATE)
    write(os.path.join(OUT, "Intro_Wind.wav"), wind(RATE, rng), RATE, gain=0.8)
    write(os.path.join(OUT, "Intro_NvOn.wav"), nv_on(RATE, rng), RATE, gain=0.7)


if __name__ == "__main__":
    main()
