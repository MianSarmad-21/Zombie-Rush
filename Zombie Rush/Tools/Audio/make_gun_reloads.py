"""Builds one reload sound per gun from the GunPack parts (mag out, mag in, slide / shells, pump), timed to the
gun's reload length read from Assets/Data/Weapon_<Gun>.asset. Output: 44.1 kHz mono 16-bit WAVs next to the pack,
Assets/Audio/SFX/Weapons/GunPack/Reload_<Gun>.wav. Rerun after changing a gun's reloadTime.

Run from the project root: python -I Tools/Audio/make_gun_reloads.py
"""
import array
import os
import re
import wave

PACK = "Assets/Audio/SFX/Weapons/GunPack"
DATA = "Assets/Data"
RATE = 44100
GAIN = 0.9          # headroom when parts overlap
TAIL = 0.3          # seconds kept after the reload ends so the last part rings out

# gun -> list of (pack file, start as a share of the reload time)
PLAN = {
    "Rifle": [("Ak47Sounds/Ak47Unload.wav", 0.08), ("Ak47Sounds/Ak47Load.wav", 0.50), ("Ak47Sounds/Ak47Slideback.wav", 0.72)],
    "Pistol": [("Pistol1Sounds/Pistol1RemoveMag.wav", 0.08), ("Pistol1Sounds/Pistol1InsertMag.wav", 0.48),
               ("Pistol1Sounds/Pistol1ReleaseSlide.wav", 0.78)],
    # 4 shells, then the pump
    "Shotgun": [("Shotgun1Sounds/ShotgunLoadShell.wav", 0.14), ("Shotgun1Sounds/ShotgunLoadShell.wav", 0.31),
                ("Shotgun1Sounds/ShotgunLoadShell.wav", 0.48), ("Shotgun1Sounds/ShotgunLoadShell.wav", 0.65),
                ("Shotgun1Sounds/ShotgunRechamber.wav", 0.80)],
}


def read_mono(path):
    """Samples as floats in -1..1 at RATE, channels averaged (linear resample)."""
    with wave.open(path) as w:
        sr, ch, sw, n = w.getframerate(), w.getnchannels(), w.getsampwidth(), w.getnframes()
        raw = w.readframes(n)
    if sw != 2:
        raise ValueError(f"{path}: {8 * sw}-bit, expected 16-bit")
    s = array.array("h", raw)
    mono = [sum(s[i + c] for c in range(ch)) / (ch * 32768.0) for i in range(0, len(s), ch)]
    if sr == RATE:
        return mono
    step = sr / RATE
    out, pos = [], 0.0
    while pos < len(mono) - 1:
        i = int(pos)
        f = pos - i
        out.append(mono[i] * (1 - f) + mono[i + 1] * f)
        pos += step
    return out


def reload_time(gun):
    text = open(os.path.join(DATA, f"Weapon_{gun}.asset"), encoding="utf-8").read()
    return float(re.search(r"^\s*reloadTime:\s*([\d.]+)", text, re.M).group(1))


def build(gun, parts):
    t = reload_time(gun)
    clips = [(read_mono(os.path.join(PACK, f)), at * t) for f, at in parts]
    total = max(int((at + len(c) / RATE) * RATE) for c, at in clips)
    total = max(total, int((t + TAIL) * RATE))
    mix = [0.0] * total
    for c, at in clips:
        o = int(at * RATE)
        for i, v in enumerate(c):
            mix[o + i] += v
    peak = max(1e-6, max(abs(v) for v in mix))
    k = min(1.0, GAIN / peak)
    pcm = array.array("h", (int(max(-1.0, min(1.0, v * k)) * 32767) for v in mix))
    out = os.path.join(PACK, f"Reload_{gun}.wav")
    with wave.open(out, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(pcm.tobytes())
    print(f"{out}: {total / RATE:.2f} s for a {t:.2f} s reload, parts at " +
          ", ".join(f"{at * t:.2f}" for _, at in parts))


def pump_delay():
    text = open(os.path.join(DATA, "WeaponHoldConfig.asset"), encoding="utf-8").read()
    return float(re.search(r"^\s*pumpDelay:\s*([\d.]+)", text, re.M).group(1))


def build_pump_shot():
    """Shotgun shot with the pump rack after it, starting at WeaponHoldConfig.pumpDelay (the gun pumps after every shot)."""
    shot = read_mono(os.path.join(PACK, "Shotgun1Sounds/ShotgunShot.wav"))
    rack = read_mono(os.path.join(PACK, "Shotgun1Sounds/ShotgunRechamber.wav"))
    at = int(pump_delay() * RATE)
    mix = shot + [0.0] * max(0, at + len(rack) - len(shot))
    for i, v in enumerate(rack):
        mix[at + i] += v
    peak = max(1e-6, max(abs(v) for v in mix))
    k = min(1.0, GAIN / peak)
    out = os.path.join(PACK, "Fire_Shotgun.wav")
    with wave.open(out, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(array.array("h", (int(max(-1.0, min(1.0, v * k)) * 32767) for v in mix)).tobytes())
    print(f"{out}: {len(mix) / RATE:.2f} s, pump at {at / RATE:.2f} s")


for g, p in PLAN.items():
    build(g, p)
build_pump_shot()
