# Builds the five "advanced" HUD mockups from one shooter layout + a theme each, as plain HTML for headless rendering.
import io, os, sys

OUT = sys.argv[1]
BG = "file:///C:/Mian%20Sarmad/Unity/Zombie-Rush/Zombie%20Rush/Docs/Look/ui_bg_b.png"

THEMES = {
 "1_NightVision": dict(fonts="Bebas+Neue&family=Share+Tech+Mono&family=Rajdhani:wght@600;700",
   ui="'Share Tech Mono', monospace", num="'Rajdhani', sans-serif", head="'Bebas Neue', sans-serif",
   acc="#7cff8a", acc2="#ffb347", ink="#e9ffe9", dim="rgba(124,255,138,0.55)", pbg="rgba(3,16,9,0.62)",
   pborder="1px solid rgba(124,255,138,0.32)", skew="0deg", tagbg="rgba(124,255,138,0.16)", tagink="#e9ffe9",
   extra="""
.panel{background-image:linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc)),linear-gradient(var(--acc),var(--acc));
background-size:12px 2px,2px 12px,12px 2px,2px 12px,12px 2px,2px 12px,12px 2px,2px 12px;
background-position:0 0,0 0,100% 0,100% 0,0 100%,0 100%,100% 100%,100% 100%;background-repeat:no-repeat}
.scan{position:absolute;inset:0;background:repeating-linear-gradient(0deg,rgba(0,0,0,0.10) 0 1px,transparent 1px 3px);pointer-events:none}
.glow{text-shadow:0 0 10px rgba(124,255,138,0.55)}
"""),
 "2_CleanOps": dict(fonts="Barlow+Condensed:wght@500;600;700&family=Bebas+Neue",
   ui="'Barlow Condensed', sans-serif", num="'Barlow Condensed', sans-serif", head="'Barlow Condensed', sans-serif",
   acc="#ffb020", acc2="#ff5a3c", ink="#ffffff", dim="rgba(255,255,255,0.6)", pbg="linear-gradient(180deg,rgba(14,16,18,0.55),rgba(14,16,18,0.35))",
   pborder="1px solid rgba(255,255,255,0.12)", skew="0deg", tagbg="#f4f4f0", tagink="#111",
   extra="""
body{font-weight:600}
.panel{border-radius:4px;backdrop-filter:blur(2px);box-shadow:0 6px 18px rgba(0,0,0,0.35)}
.glow{text-shadow:0 1px 3px rgba(0,0,0,0.9)}
.scan{display:none}
"""),
 "3_HazardStencil": dict(fonts="Black+Ops+One&family=Oswald:wght@500;600&family=Bebas+Neue",
   ui="'Oswald', sans-serif", num="'Black Ops One', sans-serif", head="'Black Ops One', sans-serif",
   acc="#ffc72c", acc2="#ff7a1a", ink="#f2efe6", dim="rgba(242,239,230,0.6)", pbg="rgba(14,14,11,0.86)",
   pborder="0", skew="0deg", tagbg="#ffc72c", tagink="#111",
   extra="""
.panel{clip-path:polygon(0 0,calc(100% - 12px) 0,100% 12px,100% 100%,12px 100%,0 calc(100% - 12px));border-top:4px solid var(--acc)}
.stripe{background:repeating-linear-gradient(-45deg,var(--acc) 0 8px,#111 8px 16px)}
.glow{text-shadow:2px 2px 0 #111}
.scan{display:none}
"""),
 "4_Toxic": dict(fonts="Teko:wght@400;500;600&family=Bebas+Neue",
   ui="'Teko', sans-serif", num="'Teko', sans-serif", head="'Teko', sans-serif",
   acc="#b6ff3b", acc2="#ff3bd4", ink="#f2ffe6", dim="rgba(242,255,230,0.6)", pbg="linear-gradient(100deg,rgba(10,18,6,0.85),rgba(10,18,6,0.55))",
   pborder="0", skew="-12deg", tagbg="#b6ff3b", tagink="#0b1206",
   extra="""
body{font-size:120%}
.panel{transform:skewX(var(--skew));border-left:4px solid var(--acc)}
.panel>*{transform:skewX(12deg)}
.glow{text-shadow:0 0 14px rgba(182,255,59,0.5),2px 2px 0 #0b1206}
.scan{display:none}
"""),
 "5_AmberRadio": dict(fonts="VT323&family=Bebas+Neue",
   ui="'VT323', monospace", num="'VT323', monospace", head="'VT323', monospace",
   acc="#ffb547", acc2="#ff5f3d", ink="#ffd99a", dim="rgba(255,181,71,0.6)", pbg="rgba(22,11,0,0.68)",
   pborder="1px solid rgba(255,181,71,0.7)", skew="0deg", tagbg="#ffb547", tagink="#1a0e00",
   extra="""
body{font-size:125%}
.panel{box-shadow:inset 0 0 18px rgba(255,140,0,0.18)}
.glow{text-shadow:0 0 7px rgba(255,181,71,0.7)}
.scan{position:absolute;inset:0;background:repeating-linear-gradient(0deg,rgba(0,0,0,0.22) 0 1px,transparent 1px 3px);pointer-events:none}
"""),
 "6_ModernOps": dict(fonts="Rajdhani:wght@500;600;700&family=Bebas+Neue",
   ui="'Rajdhani', sans-serif", num="'Rajdhani', sans-serif", head="'Rajdhani', sans-serif",
   acc="#f4f4ef", acc2="#f2c14e", ink="#ffffff", dim="rgba(255,255,255,0.58)", pbg="linear-gradient(90deg,rgba(0,0,0,0.5),rgba(0,0,0,0.18) 70%,rgba(0,0,0,0))",
   pborder="0", skew="0deg", tagbg="rgba(255,255,255,0.9)", tagink="#111",
   extra="""
body{font-weight:600}
.panel{border-left:2px solid rgba(255,255,255,0.75)}
.num{font-weight:700}
.head{font-weight:700;letter-spacing:6px}
.glow{text-shadow:0 1px 4px rgba(0,0,0,0.9)}
.scan{display:none}
.key{border-radius:2px;font-weight:700}
"""),
}

RIFLE ='<svg width="118" height="34" viewBox="0 0 120 36" aria-hidden="true"><path d="M2 15h38l4-4h32l2 3h30v5H86l-4 4h-9l-4 10h-9l3-10H48l-7 6H28l5-6H2z" fill="currentColor"></path></svg>'
NUT = '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" aria-hidden="true"><polygon points="12,2 21,7 21,17 12,22 3,17 3,7"></polygon><circle cx="12" cy="12" r="3.5"></circle></svg>'
SKULL = '<svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" aria-hidden="true"><path d="M12 3a8 8 0 0 0-8 8v3l2 2v4h12v-4l2-2v-3a8 8 0 0 0-8-8z"></path><circle cx="9" cy="12" r="1.6"></circle><circle cx="15" cy="12" r="1.6"></circle></svg>'
HEAD = '<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" aria-hidden="true"><circle cx="12" cy="12" r="8"></circle><circle cx="12" cy="12" r="2"></circle><path d="M12 1v5M12 18v5M1 12h5M18 12h5"></path></svg>'
GUN = '<svg width="30" height="11" viewBox="0 0 120 36" aria-hidden="true"><path d="M2 15h38l4-4h32l2 3h30v5H86l-4 4h-9l-4 10h-9l3-10H48l-7 6H28l5-6H2z" fill="currentColor"></path></svg>'
TUR = '<svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" aria-hidden="true"><path d="M4 21h16l-3-5H7zM8 16v-5h8v5M16 12l6-2"></path></svg>'
GREN = '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="7" y="8" width="10" height="13" rx="5"></rect><path d="M10 8V5h4v3M14 5l4-2"></path></svg>'
TURB = '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><path d="M4 21h16l-3-5H7zM8 16v-5h8v5M16 12l6-2"></path></svg>'
POISON = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" aria-hidden="true"><path d="M12 3c3 5 6 8 6 12a6 6 0 0 1-12 0c0-4 3-7 6-12z"></path></svg>'

KEPT = """
  <div style="position:absolute;left:22px;top:18px;width:150px;height:150px;border-radius:50%;border:2px solid rgba(76,255,106,0.6);background:radial-gradient(circle,rgba(10,40,20,0.65),rgba(0,0,0,0.5));overflow:hidden">
    <div style="position:absolute;inset:0;background:conic-gradient(from 20deg,rgba(76,255,106,0.55),rgba(76,255,106,0) 70deg)"></div>
    <div style="position:absolute;left:70px;top:70px;width:10px;height:10px;border-radius:50%;background:#4cff6a"></div>
    <div style="position:absolute;left:104px;top:40px;width:6px;height:6px;border-radius:50%;background:#ff4a3d"></div>
    <div style="position:absolute;left:38px;top:96px;width:6px;height:6px;border-radius:50%;background:#ff4a3d"></div>
  </div>
  <div style="position:absolute;left:78px;top:172px;font-family:'Bebas Neue',sans-serif;color:#4cff6a;font-size:22px">45M</div>
"""
KEPT_HEALTH = """
      <div style="display:flex;align-items:center;gap:12px">
        <svg width="34" height="34" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 21s-8-5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 10c0 6-8 11-8 11z" fill="#e5212b"></path></svg>
        <div style="font-family:'Bebas Neue',sans-serif;color:#fff;font-size:62px;line-height:1;text-shadow:0 2px 6px #000">100<span style="font-size:22px;opacity:.8">/100</span></div>
        <div style="display:flex;flex-direction:column;gap:6px">
          <svg width="140" height="26" viewBox="0 0 140 26" aria-hidden="true"><polyline points="0,14 40,14 48,4 56,22 62,14 140,14" fill="none" stroke="#4cff6a" stroke-width="2"></polyline></svg>
          <div style="width:140px;height:6px;background:#f2f2ee;transform:skewX(-20deg)"></div>
        </div>
      </div>
"""


def segs(n, lit, w, h, on, off, gap=2):
    return "".join(f'<div style="width:{w}px;height:{h}px;background:{on if i < lit else off}"></div>' for i in range(n)).join(
        [f'<div style="display:flex;gap:{gap}px">', '</div>'])


def page(name, t):
    off = "rgba(255,255,255,0.14)"
    compass = "".join(
        f'<div style="width:46px;text-align:center;{"color:var(--ink);font-size:15px" if lab in ("N","NE","NW") else "font-size:11px;opacity:.7"}">{lab}</div>'
        for lab in ["285", "300", "NW", "330", "345", "N", "15", "30", "NE", "60", "75"])
    stripe_top = '<div class="stripe" style="height:6px;margin:-1px -1px 6px"></div>' if name.startswith("3") else ""
    return f"""<!doctype html><html lang="en"><head><meta charset="utf-8">
<link href="https://fonts.googleapis.com/css2?family={t['fonts']}&display=swap" rel="stylesheet">
<style>
:root{{--acc:{t['acc']};--acc2:{t['acc2']};--ink:{t['ink']};--dim:{t['dim']};--skew:{t['skew']}}}
body{{margin:0;font-family:{t['ui']};color:var(--acc)}}
.stage{{position:relative;width:1280px;height:720px;overflow:hidden;background:url("{BG}") center/cover}}
.panel{{background:{t['pbg']};border:{t['pborder']}}}
.num{{font-family:{t['num']}}}
.head{{font-family:{t['head']}}}
.ink{{color:var(--ink)}}
.dim{{color:var(--dim)}}
.key{{display:inline-block;min-width:16px;text-align:center;padding:0 5px;background:{t['tagbg']};color:{t['tagink']};font-size:12px;line-height:18px;text-shadow:none}}
.stripe{{background:repeating-linear-gradient(-45deg,var(--acc) 0 8px,#111 8px 16px)}}
{t['extra']}
</style></head><body><div class="stage">
<div style="position:absolute;inset:0;background:radial-gradient(ellipse at center,rgba(0,0,0,0) 55%,rgba(0,0,0,0.45) 100%)"></div>
<div class="scan"></div>
{KEPT}
  <div class="panel" style="position:absolute;left:22px;top:204px;width:236px;padding:8px 12px">
    <div style="font-size:11px;letter-spacing:3px" class="dim">OBJECTIVE · SECTOR 7</div>
    <div class="ink" style="font-size:15px;margin:2px 0 6px">Hold the zone until wave 5</div>
    {segs(5, 3, 40, 4, "var(--acc)", off, 4)}
  </div>
  <div style="position:absolute;left:22px;top:282px;display:flex;flex-direction:column;gap:5px;width:180px">
    <div style="font-size:11px;letter-spacing:3px" class="dim">SQUAD</div>
    <div style="display:flex;align-items:center;gap:8px;font-size:13px"><span class="key">2</span><span class="ink" style="flex:1">VIPER</span>{segs(5, 4, 9, 4, "#5ee08a", off)}</div>
    <div style="display:flex;align-items:center;gap:8px;font-size:13px"><span class="key">3</span><span class="ink" style="flex:1">GHOST</span>{segs(5, 2, 9, 4, "var(--acc2)", off)}</div>
    <div style="display:flex;align-items:center;gap:8px;font-size:13px;opacity:.55"><span class="key">4</span><span style="flex:1">ROOK · DOWN</span>{segs(5, 0, 9, 4, "#ff4a3d", off)}</div>
  </div>

  <div style="position:absolute;left:640px;top:10px;transform:translateX(-50%);width:506px">
    <div style="position:relative;display:flex;justify-content:center;padding:3px 0;border-bottom:1px solid var(--dim);-webkit-mask:linear-gradient(90deg,transparent,#000 18%,#000 82%,transparent)" class="glow">{compass}</div>
    <div style="position:absolute;left:250px;top:24px;width:0;height:0;border-left:6px solid transparent;border-right:6px solid transparent;border-bottom:7px solid var(--ink)"></div>
  </div>
  <div class="panel" style="position:absolute;left:640px;top:46px;transform:translateX(-50%);width:290px;padding:6px 14px 8px">
    {stripe_top}
    <div style="display:flex;align-items:center;justify-content:space-between">
      <div><div style="font-size:11px;letter-spacing:3px" class="dim">WAVE</div><div class="num ink glow" style="font-size:46px;line-height:.9">03</div></div>
      <div style="text-align:right;font-size:13px"><div class="ink">12 / 20 LEFT</div><div class="dim">NEXT · RUNNERS</div><div style="color:var(--acc2)">01:42</div></div>
    </div>
    <div style="margin-top:6px">{segs(20, 12, 11, 5, "var(--acc)", off)}</div>
  </div>

  <div style="position:absolute;right:22px;top:18px;display:flex;flex-direction:column;align-items:flex-end;gap:8px">
    <div class="panel" style="display:flex;align-items:center;gap:14px;padding:6px 12px;font-size:17px">
      <span style="display:flex;align-items:center;gap:5px">{NUT}<span class="ink num">120</span></span>
      <span style="display:flex;align-items:center;gap:5px">{SKULL}<span class="ink num">17</span></span>
      <span style="display:flex;align-items:center;gap:5px">{HEAD}<span class="ink num">6</span></span>
      <span style="background:var(--acc2);color:#140800;padding:0 6px;font-size:13px;text-shadow:none">STREAK x2</span>
    </div>
    <div style="display:flex;flex-direction:column;align-items:flex-end;gap:3px;font-size:13px">
      <div class="panel" style="display:flex;align-items:center;gap:7px;padding:2px 8px"><span class="ink">YOU</span>{GUN}<span style="color:var(--acc2)">{HEAD}</span><span>RUNNER</span></div>
      <div class="panel" style="display:flex;align-items:center;gap:7px;padding:2px 8px"><span class="ink">VIPER</span>{GUN}<span>GHOUL</span></div>
      <div class="panel" style="display:flex;align-items:center;gap:7px;padding:2px 8px;opacity:.6"><span class="ink">TURRET</span>{TUR}<span>WANDERER</span></div>
    </div>
  </div>

  <div style="position:absolute;left:1035px;top:338px;text-align:center;font-size:12px">
    <div class="ink glow" style="color:#ff6a5a">RUNNER · LV3</div>
    <div style="width:84px;height:5px;background:rgba(0,0,0,.6);margin:2px auto"><div style="width:65%;height:5px;background:#ff4a3d"></div></div>
    <div style="width:0;height:0;margin:0 auto;border-left:6px solid transparent;border-right:6px solid transparent;border-top:8px solid #ff4a3d"></div>
  </div>
  <div style="position:absolute;left:858px;top:300px;text-align:center;font-size:12px" class="glow">
    <div style="width:18px;height:18px;margin:0 auto;border:2px solid var(--ink);transform:rotate(45deg)"></div>
    <div class="ink" style="margin-top:4px">CRATE</div><div>24M</div>
  </div>

  <div class="head ink glow" style="position:absolute;left:640px;top:250px;transform:translateX(-50%);font-size:44px;letter-spacing:4px;white-space:nowrap">DOUBLE KILL</div>
  <div style="position:absolute;left:640px;top:296px;transform:translateX(-50%);font-size:14px;letter-spacing:2px;color:var(--acc2)">+25 SCRAP · STREAK x2</div>
  <div style="position:absolute;left:560px;top:280px;width:160px;height:160px;border-radius:50%;border:5px solid transparent;border-left-color:rgba(255,50,40,0.85);filter:blur(.5px)"></div>
  <div style="position:absolute;left:616px;top:336px;width:48px;height:48px">
    <div style="position:absolute;left:23px;top:0;width:2px;height:13px;background:var(--ink)"></div>
    <div style="position:absolute;left:23px;bottom:0;width:2px;height:13px;background:var(--ink)"></div>
    <div style="position:absolute;top:23px;left:0;height:2px;width:13px;background:var(--ink)"></div>
    <div style="position:absolute;top:23px;right:0;height:2px;width:13px;background:var(--ink)"></div>
    <div style="position:absolute;left:22px;top:22px;width:4px;height:4px;border-radius:50%;background:var(--acc)"></div>
    <div style="position:absolute;left:2px;top:8px;width:12px;height:2px;background:#ff5a4a;transform:rotate(45deg)"></div>
    <div style="position:absolute;right:2px;top:8px;width:12px;height:2px;background:#ff5a4a;transform:rotate(-45deg)"></div>
    <div style="position:absolute;left:2px;bottom:8px;width:12px;height:2px;background:#ff5a4a;transform:rotate(-45deg)"></div>
    <div style="position:absolute;right:2px;bottom:8px;width:12px;height:2px;background:#ff5a4a;transform:rotate(45deg)"></div>
  </div>
  <div class="num glow" style="position:absolute;left:676px;top:318px;font-size:22px;color:#ffd24a">120</div>
  <div class="num glow" style="position:absolute;left:700px;top:342px;font-size:16px" >42</div>
  <div style="position:absolute;left:690px;top:384px;font-size:13px;line-height:1.35">
    <div class="ink">+30 RIFLE AMMO</div><div>+10 SCRAP</div>
  </div>

  <div class="panel" style="position:absolute;left:22px;bottom:20px;padding:10px 14px 10px">
    {KEPT_HEALTH}
    <div style="display:flex;align-items:center;gap:10px;margin-top:6px;font-size:12px">
      <span class="dim" style="letter-spacing:2px">ARMOR</span>
      {segs(3, 2, 62, 6, "#5ec8ff", off, 4)}
      <span style="display:flex;align-items:center;gap:3px;color:#a6ff3b">{POISON}4s</span>
    </div>
  </div>

  <div class="panel" style="position:absolute;left:640px;bottom:96px;transform:translateX(-50%);width:300px;padding:7px 12px">
    <div style="display:flex;align-items:center;gap:10px;font-size:15px"><span class="key" style="font-size:14px;line-height:22px;min-width:20px">E</span><span class="ink" style="flex:1">OPEN SUPPLY CRATE</span><span class="dim">HOLD</span></div>
    <div style="margin-top:6px;height:4px;background:{off}"><div style="width:62%;height:4px;background:var(--acc)"></div></div>
  </div>
  <div style="position:absolute;left:640px;bottom:22px;transform:translateX(-50%);display:flex;gap:16px;font-size:13px;white-space:nowrap">
    <span><span class="key">V</span> VIEW</span><span><span class="key">P</span> EXPAND · 400</span><span><span class="key">R</span> RELOAD</span><span><span class="key">ESC</span> MENU</span>
  </div>

  <div style="position:absolute;right:22px;bottom:20px;display:flex;align-items:flex-end;gap:10px">
    <div style="display:flex;flex-direction:column;gap:8px">
      <div class="panel" style="position:relative;width:58px;height:58px;display:flex;flex-direction:column;align-items:center;justify-content:center;font-size:11px">
        <span class="key" style="position:absolute;left:-6px;top:-6px">G</span>{GREN}<span class="ink">x2</span></div>
      <div class="panel" style="position:relative;width:58px;height:58px;display:flex;align-items:center;justify-content:center">
        <div style="position:absolute;inset:6px;border-radius:50%;background:conic-gradient(var(--acc2) 0 65%,rgba(255,255,255,0.12) 65% 100%);-webkit-mask:radial-gradient(circle,transparent 17px,#000 18px)"></div>
        <span class="key" style="position:absolute;left:-6px;top:-6px">T</span><span style="color:var(--acc2)">{TURB}</span></div>
    </div>
    <div class="panel" style="width:300px;padding:8px 14px 10px">
      <div style="display:flex;gap:6px;font-size:12px;margin-bottom:4px">
        <span class="dim">1 PISTOL</span><span class="ink" style="border-bottom:2px solid var(--acc)">2 AK-47</span><span class="dim">3 SHOTGUN</span>
      </div>
      <div style="display:flex;align-items:center;justify-content:space-between">
        <span class="ink" style="opacity:.85">{RIFLE}</span>
        <div style="text-align:right;font-size:12px"><div class="ink">AUTO</div><div class="dim">7.62 MM</div></div>
      </div>
      <div style="display:flex;align-items:baseline;gap:8px">
        <span class="num ink glow" style="font-size:64px;line-height:.95">30</span>
        <span class="num" style="font-size:22px">/ 180</span>
      </div>
      {segs(30, 26, 6, 11, "var(--acc)", off, 2)}
    </div>
  </div>
</div></body></html>"""


os.makedirs(OUT, exist_ok=True)
for name, t in THEMES.items():
    io.open(os.path.join(OUT, name + "_HUD_Advanced.html"), "w", encoding="utf-8").write(page(name, t))
print("written", len(THEMES))
