# Five takes on the classic modern-military shooter HUD (original designs), same layout, different treatment.
import io, os, sys

OUT = sys.argv[1]
BG = "file:///C:/Mian%20Sarmad/Unity/Zombie-Rush/Zombie%20Rush/Docs/Look/ui_bg_b.png"

V = {
 "7A_Classic": dict(fonts="Barlow+Condensed:wght@500;600;700", ui="'Barlow Condensed'", big="'Barlow Condensed'", acc="#f0c75e", ink="#f2f2ee",
   blk="", lbl="text-transform:none;letter-spacing:1px", upper=False,
   css=".big{font-weight:700}"),
 "7B_TacticalStrip": dict(fonts="Rajdhani:wght@500;600;700", ui="'Rajdhani'", big="'Rajdhani'", acc="#ffb020", ink="#ffffff",
   blk="background:linear-gradient(90deg,rgba(0,0,0,0.62),rgba(0,0,0,0));border-left:3px solid var(--acc);padding:6px 16px 6px 12px",
   lbl="text-transform:uppercase;letter-spacing:3px;font-size:12px", upper=True,
   css=".big{font-weight:700}.r .blk{background:linear-gradient(270deg,rgba(0,0,0,0.62),rgba(0,0,0,0));border-left:0;border-right:3px solid var(--acc)}"),
 "7C_FieldStencil": dict(fonts="Black+Ops+One&family=Oswald:wght@400;500;600", ui="'Oswald'", big="'Black Ops One'", acc="#a9bf6a", ink="#e8dfc4",
   blk="background:rgba(40,42,26,0.72);padding:6px 14px;box-shadow:inset 0 0 0 1px rgba(232,223,196,0.18)",
   lbl="text-transform:uppercase;letter-spacing:2px;font-size:12px;color:var(--acc)", upper=True,
   css=".big{font-weight:400}.tag{background:var(--acc);color:#1b1d10;text-shadow:none;padding:0 8px}"),
 "7D_RedEdge": dict(fonts="Oswald:wght@500;600;700", ui="'Oswald'", big="'Oswald'", acc="#e63c2e", ink="#ffffff",
   blk="border-bottom:2px solid var(--acc);padding:2px 4px 6px",
   lbl="text-transform:uppercase;letter-spacing:3px;font-size:12px;opacity:.75", upper=True,
   css=".big{font-weight:700;font-style:italic;transform:skewX(-8deg);display:inline-block}"),
 "7E_ColdBlue": dict(fonts="Saira+Condensed:wght@400;500;600;700", ui="'Saira Condensed'", big="'Saira Condensed'", acc="#6fd3ff", ink="#eef7ff",
   blk="border:1px solid rgba(238,247,255,0.28);background:rgba(6,14,22,0.35);padding:6px 12px",
   lbl="text-transform:uppercase;letter-spacing:3px;font-size:11px;color:var(--acc)", upper=True,
   css=".big{font-weight:600}"),
}

def U(s, up): return s.upper() if up else s

def page(name, v):
    up = v["upper"]
    bullets = "".join(f'<div style="width:4px;height:12px;background:{"var(--ink)" if i >= 4 else "rgba(255,255,255,0.3)"}"></div>' for i in range(30))
    wave_tag = f'<span class="tag">{U("Wave", up)} 3</span>' if name.startswith("7C") else f'<div class="lbl">{U("Wave", up)}</div><div class="big" style="font-size:48px;line-height:1">3</div>'
    return f"""<!doctype html><html lang="en"><head><meta charset="utf-8">
<link href="https://fonts.googleapis.com/css2?family={v['fonts']}&family=Bebas+Neue&display=swap" rel="stylesheet">
<style>
:root{{--acc:{v['acc']};--ink:{v['ink']}}}
body{{margin:0;font-family:{v['ui']},sans-serif;font-weight:500;color:var(--ink)}}
.stage{{position:relative;width:1280px;height:720px;overflow:hidden;background:url("{BG}") center/cover}}
.t{{text-shadow:0 1px 2px rgba(0,0,0,0.95),0 0 6px rgba(0,0,0,0.6)}}
.big{{font-family:{v['big']},sans-serif}}
.acc{{color:var(--acc)}}
.blk{{{v['blk']}}}
.lbl{{{v['lbl']}}}
.key{{display:inline-block;padding:0 5px;border:1px solid var(--ink);border-radius:2px;font-weight:700;line-height:18px;margin:0 2px}}
.tag{{display:inline-block}}
{v['css']}
</style></head><body><div class="stage">
  <div style="position:absolute;inset:0;background:radial-gradient(ellipse at 50% 50%,rgba(0,0,0,0) 58%,rgba(0,0,0,0.38) 100%)"></div>
  <div style="position:absolute;inset:0;background:linear-gradient(90deg,rgba(150,0,0,0.42),rgba(150,0,0,0) 22%)"></div>

  <div style="position:absolute;left:22px;top:18px;width:150px;height:150px;border-radius:50%;border:2px solid rgba(76,255,106,0.6);background:radial-gradient(circle,rgba(10,40,20,0.65),rgba(0,0,0,0.5));overflow:hidden">
    <div style="position:absolute;inset:0;background:conic-gradient(from 20deg,rgba(76,255,106,0.55),rgba(76,255,106,0) 70deg)"></div>
    <div style="position:absolute;left:70px;top:70px;width:10px;height:10px;border-radius:50%;background:#4cff6a"></div>
    <div style="position:absolute;left:104px;top:40px;width:6px;height:6px;border-radius:50%;background:#ff4a3d"></div>
    <div style="position:absolute;left:38px;top:96px;width:6px;height:6px;border-radius:50%;background:#ff4a3d"></div>
  </div>
  <div style="position:absolute;left:78px;top:172px;font-family:'Bebas Neue',sans-serif;color:#4cff6a;font-size:22px">45M</div>
  <div class="t blk" style="position:absolute;left:22px;top:204px;font-size:17px;line-height:1.25">
    <div class="lbl">{U("Objective", up)}</div>
    <div style="font-weight:700">{U("Hold the zone", up)}</div>
    <div style="opacity:0.8;font-size:15px">{U("Survive until wave 5", up)} · 3/5</div>
  </div>

  <div class="t" style="position:absolute;left:640px;top:10px;transform:translateX(-50%);width:460px;display:flex;justify-content:space-between;font-size:13px;opacity:0.85;-webkit-mask:linear-gradient(90deg,transparent,#000 20%,#000 80%,transparent)">
    <span>300</span><span>NW</span><span>330</span><span>345</span><span class="acc" style="font-weight:700;font-size:16px">N</span><span>15</span><span>30</span><span>NE</span><span>60</span>
  </div>
  <div style="position:absolute;left:640px;top:32px;transform:translateX(-50%);width:2px;height:8px;background:var(--acc)"></div>
  <div class="t" style="position:absolute;left:640px;top:46px;transform:translateX(-50%);text-align:center;line-height:1.1">
    {wave_tag}
    <div style="font-size:15px;opacity:0.85;margin-top:4px">{U("12 enemies remaining", up)}</div>
  </div>

  <div class="t r" style="position:absolute;right:22px;top:18px;text-align:right">
    <div class="blk" style="display:inline-block">
      <div style="display:flex;gap:18px;justify-content:flex-end;align-items:baseline">
        <div><div class="lbl">{U("Scrap", up)}</div><div class="big" style="font-size:28px;line-height:1">120</div></div>
        <div><div class="lbl">{U("Kills", up)}</div><div class="big" style="font-size:28px;line-height:1">17</div></div>
      </div>
    </div>
  </div>

  <div style="position:absolute;left:620px;top:340px;width:40px;height:40px">
    <div style="position:absolute;left:19px;top:0;width:2px;height:11px;background:var(--ink);box-shadow:0 0 2px #000"></div>
    <div style="position:absolute;left:19px;bottom:0;width:2px;height:11px;background:var(--ink);box-shadow:0 0 2px #000"></div>
    <div style="position:absolute;top:19px;left:0;height:2px;width:11px;background:var(--ink);box-shadow:0 0 2px #000"></div>
    <div style="position:absolute;top:19px;right:0;height:2px;width:11px;background:var(--ink);box-shadow:0 0 2px #000"></div>
    <div style="position:absolute;left:8px;top:13px;width:9px;height:2px;background:#fff;transform:rotate(45deg)"></div>
    <div style="position:absolute;right:8px;top:13px;width:9px;height:2px;background:#fff;transform:rotate(-45deg)"></div>
    <div style="position:absolute;left:8px;bottom:13px;width:9px;height:2px;background:#fff;transform:rotate(-45deg)"></div>
    <div style="position:absolute;right:8px;bottom:13px;width:9px;height:2px;background:#fff;transform:rotate(45deg)"></div>
  </div>
  <div class="t acc big" style="position:absolute;left:680px;top:300px;font-size:30px">+50</div>
  <div class="t" style="position:absolute;left:680px;top:336px;font-size:16px;line-height:1.2">
    <div class="acc">{U("Headshot", up)}</div><div>{U("Double kill", up)}</div>
  </div>
  <div class="t big" style="position:absolute;left:640px;top:246px;transform:translateX(-50%);font-size:28px;letter-spacing:4px;white-space:nowrap">DOUBLE KILL</div>

  <div class="t" style="position:absolute;left:640px;top:452px;transform:translateX(-50%);font-size:20px;white-space:nowrap">{U("Press and hold", up)} <span class="key">E</span> {U("to open the supply crate", up)}</div>
  <div style="position:absolute;left:640px;top:484px;transform:translateX(-50%);width:200px;height:3px;background:rgba(255,255,255,0.25)"><div style="width:62%;height:3px;background:var(--acc)"></div></div>

  <div class="t blk" style="position:absolute;left:22px;bottom:150px;font-size:16px;line-height:1.35">
    <div><b>{U("You", up)}</b> <span style="opacity:0.7">[AK-47]</span> {U("Runner", up)} <span class="acc">({U("headshot", up)})</span></div>
    <div><b>{U("Viper", up)}</b> <span style="opacity:0.7">[{U("Shotgun", up)}]</span> {U("Ghoul", up)}</div>
    <div style="opacity:0.65"><b>{U("Turret", up)}</b> {U("Wanderer", up)}</div>
    <div style="margin-top:6px" class="acc">+30 {U("rifle ammo", up)}</div>
  </div>

  <div style="position:absolute;left:22px;bottom:20px;display:flex;align-items:center;gap:12px">
    <svg width="34" height="34" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 21s-8-5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 10c0 6-8 11-8 11z" fill="#e5212b"></path></svg>
    <div style="font-family:'Bebas Neue',sans-serif;color:#fff;font-size:62px;line-height:1;text-shadow:0 2px 6px #000">100<span style="font-size:22px;opacity:.8">/100</span></div>
    <div style="display:flex;flex-direction:column;gap:6px">
      <svg width="140" height="26" viewBox="0 0 140 26" aria-hidden="true"><polyline points="0,14 40,14 48,4 56,22 62,14 140,14" fill="none" stroke="#4cff6a" stroke-width="2"></polyline></svg>
      <div style="width:140px;height:6px;background:#f2f2ee;transform:skewX(-20deg)"></div>
    </div>
  </div>

  <div class="t" style="position:absolute;left:640px;bottom:22px;transform:translateX(-50%);font-size:15px;opacity:0.85;white-space:nowrap">
    <span class="key">V</span> {U("View", up)} &nbsp; <span class="key">P</span> {U("Expand zone", up)} (400) &nbsp; <span class="key">T</span> <span class="acc">{U("Turret ready", up)}</span>
  </div>

  <div class="t r" style="position:absolute;right:22px;bottom:20px;text-align:right">
    <div class="blk">
      <div style="font-size:17px;letter-spacing:1px">AK-47 · <span class="acc">{U("Auto", up)}</span></div>
      <div style="display:flex;align-items:flex-end;justify-content:flex-end;gap:14px;margin-top:2px">
        <div style="display:flex;gap:6px;align-items:flex-end;margin-bottom:8px">
          <svg width="18" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="7" y="8" width="10" height="13" rx="5"></rect><path d="M10 8V5h4v3"></path></svg>
          <svg width="18" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="7" y="8" width="10" height="13" rx="5"></rect><path d="M10 8V5h4v3"></path></svg>
        </div>
        <div style="line-height:0.9"><span class="big" style="font-size:64px">30</span><span style="font-size:26px;opacity:0.8"> | 180</span></div>
      </div>
      <div style="display:flex;justify-content:flex-end;gap:2px;margin-top:6px">{bullets}</div>
      <div style="font-size:14px;opacity:0.6;margin-top:4px">1 {U("Pistol", up)} &nbsp; <span class="acc" style="opacity:1">2 AK-47</span> &nbsp; 3 {U("Shotgun", up)}</div>
    </div>
  </div>
</div></body></html>"""

os.makedirs(OUT, exist_ok=True)
for n, v in V.items():
    io.open(os.path.join(OUT, n + "_HUD.html"), "w", encoding="utf-8").write(page(n, v))
print("written", len(V))
