"""Zombie Rush GDD, second edition, laid out after the Silent Hill 2 design document (Docs/silent-hill-design-document.
Reference.docx): same chapters and sections in the same order, boxed contents page with P numbers, no figure captions,
photo-framed characters and monsters with hits-to-kill tables, white flowcharts, numbered functional requirements,
mock up screens, maps in the level overview, bibliography with Publisher / Url lines.
usage: python build_gdd3.py [pages.json]   (pages.json = heading -> page, from Word; placeholders when missing)"""
import sys, os, json, math, io
import docx
from docx.shared import Cm, Pt, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml import OxmlElement
from docx.oxml.ns import qn
from PIL import Image

ROOT = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Docs"
OLD = ROOT + "/Zombie_Rush_GDD_2026-10-29.docx"
OUT = ROOT + "/Zombie_Rush_GDD.docx"
G = ROOT + "/GDD_Shots"; LOOK = ROOT + "/Look"
TMP = r"C:/Mian Sarmad/Unity/Zombie-Rush/Zombie Rush/Temp/GDD_embed"
os.makedirs(TMP, exist_ok=True)
PAGES = json.load(open(sys.argv[1])) if len(sys.argv) > 1 and os.path.exists(sys.argv[1]) else {}

d = docx.Document(OLD)
body = d.element.body
kids = list(body)
for el in kids[10:]:
    if el.tag != qn("w:sectPr"):
        body.remove(el)
sectPr = body[-1]

# ---- new cover background: swap the cover picture's bytes
cover_blip = kids[0].find(".//" + qn("a:blip"))
rid = cover_blip.get(qn("r:embed"))
cv = Image.open(G + "/Cover_A4.png").convert("RGB").resize((1240, 1754), Image.LANCZOS)
buf = io.BytesIO(); cv.save(buf, "PNG", optimize=True)
d.part.related_parts[rid]._blob = buf.getvalue()

paras = d.paragraphs
def set_text(p, text):
    for r in p.runs[1:]:
        r._r.getparent().remove(r._r)
    p.runs[0].text = text
set_text(paras[3], "This is the second edition of the design document, updated on 3 December 2026. Since the first edition "
         "the game has grown a great deal: a downtown street map, a helicopter intro, a lobby with player profiles, skins and "
         "a wallet, five zombie types and a boss, a power-fenced base with gates, a workbench, a turret, loot crates, grenades "
         "and new first-person guns. Every number in this edition is read from the current build, and every screenshot was "
         "taken from it. Work that is still planned is marked as planned.")
# the October key-art caption goes: the reference has no captions
body.remove(kids[9])

# ------------------------------------------------------------------ helpers
def P(style=None):
    return d.add_paragraph(style=style)

def rich(p, text, size=None):
    for i, s in enumerate(text.split("**")):
        if s:
            r = p.add_run(s); r.bold = (i % 2 == 1)
            if size: r.font.size = Pt(size)

def para(text, indent=True, after=7, align=WD_ALIGN_PARAGRAPH.JUSTIFY, left=0):
    p = P(); f = p.paragraph_format
    f.space_after = Pt(after); f.line_spacing = 1.15
    if indent: f.first_line_indent = Cm(1.27)
    if left: f.left_indent = Cm(left)
    p.alignment = align; rich(p, text); return p

def lead(label, text):
    """Reference style 'Fighting – The fighting in ...' paragraph."""
    return para(f"**{label}** – {text}")

def label(text):
    """Reference Key Features label: small, underlined, indented."""
    p = P(); p.paragraph_format.left_indent = Cm(0.6); p.paragraph_format.space_after = Pt(1); p.paragraph_format.keep_with_next = True
    r = p.add_run(text + ":"); r.underline = True; r.font.size = Pt(10)
    return p

def dash(text, left=1.2):
    p = P(); f = p.paragraph_format
    f.left_indent = Cm(left); f.first_line_indent = Cm(-0.5); f.space_after = Pt(1.5); f.line_spacing = 1.1
    p.add_run("-     "); rich(p, text); return p

def h(level, text, center=False):
    p = d.add_heading(text, level)
    if level == 1: p.paragraph_format.page_break_before = True
    if center: p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    return p

def name_heading(text):
    p = d.add_heading(text, 3); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.keep_with_next = True; p.paragraph_format.space_before = Pt(10)
    return p

def prep(path, max_w=1500):
    name = os.path.splitext(os.path.basename(path))[0] + ".jpg"
    out = os.path.join(TMP, name); im = Image.open(path).convert("RGB")
    if im.width > max_w: im = im.resize((max_w, round(im.height * max_w / im.width)), Image.LANCZOS)
    im.save(out, quality=88); return out

def img(path, width_cm, after=6):
    p = P(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.paragraph_format.space_before = Pt(4); p.paragraph_format.space_after = Pt(after)
    p.add_run().add_picture(prep(path), width=Cm(width_cm)); return p

def nob(cell):
    tcPr = cell._tc.get_or_add_tcPr(); b = OxmlElement("w:tcBorders")
    for s in ("top", "left", "bottom", "right"):
        e = OxmlElement("w:" + s); e.set(qn("w:val"), "none"); b.append(e)
    tcPr.append(b)

def cant_split(row):
    row._tr.get_or_add_trPr().append(OxmlElement("w:cantSplit"))

def img_row(paths, height_cm=None, width_cm=None):
    t = d.add_table(rows=1, cols=len(paths)); t.alignment = WD_TABLE_ALIGNMENT.CENTER; cant_split(t.rows[0])
    cw = 16.0 / len(paths)
    for c, path in zip(t.rows[0].cells, paths):
        nob(c); c.width = Cm(cw); p = c.paragraphs[0]; p.alignment = WD_ALIGN_PARAGRAPH.CENTER
        im = Image.open(path)
        w = min(cw - 0.2, height_cm * im.width / im.height) if height_cm else min(cw - 0.2, width_cm or cw)
        p.add_run().add_picture(prep(path), width=Cm(w))
    P().paragraph_format.space_after = Pt(2)

def framed_text(frame, title, text, frame_left=True, frame_w=5.6):
    """Character / monster block: photo frame on one side, centred name and text on the other."""
    t = d.add_table(rows=1, cols=2); t.alignment = WD_TABLE_ALIGNMENT.CENTER; cant_split(t.rows[0])
    cells = t.rows[0].cells
    ic, tc = (cells[0], cells[1]) if frame_left else (cells[1], cells[0])
    widths = (frame_w + 0.4, 16 - frame_w - 0.4)
    for c in cells: nob(c)
    ic.width = Cm(widths[0]); tc.width = Cm(widths[1])
    cells[0].width = Cm(widths[0] if frame_left else widths[1]); cells[1].width = Cm(widths[1] if frame_left else widths[0])
    p = ic.paragraphs[0]; p.alignment = WD_ALIGN_PARAGRAPH.CENTER; p.add_run().add_picture(prep(frame, 900), width=Cm(frame_w))
    q = tc.paragraphs[0]; q.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = q.add_run(title); r.font.name = "Trebuchet MS"; r.font.size = Pt(14); q.paragraph_format.space_after = Pt(6); q.paragraph_format.space_before = Pt(18)
    for chunk in text.split("\n"):
        x = tc.add_paragraph(); x.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY; x.paragraph_format.first_line_indent = Cm(1.0)
        x.paragraph_format.space_after = Pt(4); x.paragraph_format.line_spacing = 1.1; rich(x, chunk, 10.5)
    P().paragraph_format.space_after = Pt(2)

def borders(cell):
    tcPr = cell._tc.get_or_add_tcPr(); b = OxmlElement("w:tcBorders")
    for s in ("top", "left", "bottom", "right"):
        e = OxmlElement("w:" + s); e.set(qn("w:val"), "single"); e.set(qn("w:sz"), "6"); e.set(qn("w:color"), "000000"); b.append(e)
    tcPr.append(b)

def table(headers, rows, widths=None, size=9.5):
    """Reference tables: thin black grid, bold header row, centred cells, first column left."""
    t = d.add_table(rows=1 + len(rows), cols=len(headers)); t.alignment = WD_TABLE_ALIGNMENT.CENTER
    widths = widths or [14.0 / len(headers)] * len(headers)
    for r_i, row in enumerate([headers] + rows):
        tr = t.rows[r_i]; cant_split(tr)
        if r_i == 0: tr._tr.get_or_add_trPr().append(OxmlElement("w:tblHeader"))
        for c_i, val in enumerate(row):
            c = tr.cells[c_i]; c.width = Cm(widths[c_i]); borders(c)
            p = c.paragraphs[0]; p.paragraph_format.space_after = Pt(0)
            if r_i < len(rows): p.paragraph_format.keep_with_next = True
            p.alignment = WD_ALIGN_PARAGRAPH.LEFT if c_i == 0 else WD_ALIGN_PARAGRAPH.CENTER
            r = p.add_run(str(val)); r.font.size = Pt(size)
            if r_i == 0: r.bold = True
    P().paragraph_format.space_after = Pt(4)
    return t

def sub_label(text):   # "1 - Start Screen" style
    p = P(); p.paragraph_format.space_before = Pt(8); p.paragraph_format.space_after = Pt(2); p.paragraph_format.keep_with_next = True
    r = p.add_run(text); r.underline = True; return p

def req(code, title, text):
    p = P(); p.paragraph_format.left_indent = Cm(1.0); p.paragraph_format.space_before = Pt(4); p.paragraph_format.space_after = Pt(1)
    p.paragraph_format.keep_with_next = True; p.add_run(f"{code} – {title}")
    q = P(); q.paragraph_format.left_indent = Cm(1.0); q.paragraph_format.first_line_indent = Cm(1.27); q.paragraph_format.space_after = Pt(3)
    q.alignment = WD_ALIGN_PARAGRAPH.JUSTIFY; rich(q, text)

# ------------------------------------------------------------------ contents (boxed, like the reference)
TOC = [
    ("Game Concept", ["Introduction", "Background", "Description", "Key Features", "Genre", "Platform", "Concept Art"]),
    ("Game Mechanics", ["Core Game Play", "Game Flow", "Characters", "Monsters", "Game Play Elements", "Weapon Properties",
                        "Game Physics and Statistics", "Artificial Intelligence", "Player Controls"]),
    ("Interface", ["Flowcharts", "Functional Requirements", "Mock Up Screens"]),
    ("Art and Video", ["Overall Goals", "2D Art", "3D Art & Animation", "Cinematics"]),
    ("Sound and Music", ["Overall Goals ", "Sound Effects & Music"]),
    ("Story", ["Story Overview", "Endings"]),
    ("Level Overview", ["Location Overviews", "Zone Expansion"]),
    ("Market Analysis", ["Target Market", "Top Performers", "Feature Comparison"]),
    ("Bibliography", []),
]
def page_of(key):
    v = PAGES.get(key.strip() if key.strip() in PAGES else key)
    return f"P{v}" if v else "P0"

def toc_block():
    d.add_paragraph("Contents", style="Contents Title")
    t = d.add_table(rows=1, cols=4); t.alignment = WD_TABLE_ALIGNMENT.CENTER
    widths = [6.4, 1.5, 6.4, 1.5]
    left, right = TOC[:3], TOC[3:]
    for ci, (cell, w) in enumerate(zip(t.rows[0].cells, widths)):
        cell.width = Cm(w)
        tcPr = cell._tc.get_or_add_tcPr(); b = OxmlElement("w:tcBorders")
        for s in ("top", "left", "bottom", "right"):
            e = OxmlElement("w:" + s); e.set(qn("w:val"), "single"); e.set(qn("w:sz"), "48"); e.set(qn("w:color"), "5F5F5F"); b.append(e)
        tcPr.append(b)
        mar = OxmlElement("w:tcMar")
        for s, v in (("top", 100), ("left", 80), ("bottom", 240), ("right", 60)):
            e = OxmlElement("w:" + s); e.set(qn("w:w"), str(v)); e.set(qn("w:type"), "dxa"); mar.append(e)
        tcPr.append(mar)
        chapters = left if ci < 2 else right
        first = True
        for chap, secs in chapters:
            p = cell.paragraphs[0] if first else cell.add_paragraph(); first = False
            pf = p.paragraph_format; pf.space_before = Pt(2); pf.space_after = Pt(4); pf.line_spacing = Pt(20); pf.left_indent = Pt(3)
            r = p.add_run(chap if ci % 2 == 0 else page_of("H1:" + chap)); r.font.name = "Trebuchet MS"; r.font.size = Pt(17 if ci % 2 == 0 else 15)
            for s in secs:
                q = cell.add_paragraph(); qf = q.paragraph_format; qf.line_spacing = Pt(14.5); qf.space_after = Pt(0)
                qf.left_indent = Pt(28 if ci % 2 == 0 else 3)
                rr = q.add_run(s.strip() if ci % 2 == 0 else page_of(chap + "/" + s.strip())); rr.font.size = Pt(11)
            sp = cell.add_paragraph(); sp.paragraph_format.space_after = Pt(6); sp.paragraph_format.line_spacing = Pt(10)

toc_block()

# ------------------------------------------------------------------ numbers used below
def pm(w): return min(1.6, 1 + 0.05 * (w - 1))
def zh(w): return min(4.0, 1 + 0.12 * (w - 1))
def hits(hp, w, first_wave, boss=False):
    if w < first_wave: return ["–", "–", "–"]
    H = hp * zh(w)
    p_ = math.ceil(H / (25 * pm(w))); r_ = math.ceil(H / (20 * pm(w)))
    s_hi = math.ceil(H / (14 * 8 * pm(w))); s_lo = math.ceil(H / (14 * 5 * pm(w)))
    return [p_, r_, f"{s_hi}" if s_hi == s_lo else f"{s_hi}-{s_lo}"]
def hit_table(hp, first_wave, waves=(1, 5, 10, 20), boss=False):
    cols = [hits(hp * (9 * (1 + 0.35 * (w // 5 - 1)) if boss else 1), w, first_wave) for w in waves]
    healths = [("–" if w < first_wave else f"{hp * (9 * (1 + 0.35 * (w // 5 - 1)) if boss else 1) * zh(w):,.0f}") for w in waves]
    rows = [["Pistol"] + [c[0] for c in cols], ["Rifle (AK-47)"] + [c[1] for c in cols], ["Pump Shotgun"] + [c[2] for c in cols],
            ["Zombie health"] + healths]
    table(["Weapon"] + [f"Wave {w}" for w in waves], rows, widths=[3.6] + [2.6] * len(waves))

# ================================================================== GAME CONCEPT
h(1, "Game Concept")
h(2, "Introduction")
para("Zombie Rush is a first-person wave-survival shooter for PC and Android. The protagonist is one of the replacement "
     "fighters flown into Haven, a fortified base on a helipad in the middle of a dead city, where every night the dead climb "
     "out of the ground in growing waves.")
h(2, "Background")
para("Zombie Rush is an original game by Trinity Gaming. It takes the round-based horde mode made popular by the Zombies mode "
     "of Call of Duty and rebuilds it around a base the player can fall back to, a fight zone that grows as the run goes on, "
     "and runs short enough to play on a phone. The game is built in Unity 6 with the Universal Render Pipeline, so one "
     "project ships to both Windows and Android.")
para("The team is small, so the art pipeline is built around Blender. Zombie models start in Meshy and are cleaned, rigged, "
     "animated and baked in Blender scripts. The first-person arms and guns come from licensed Sketchfab packs refitted in "
     "Blender, and the map, base, props, icons and menu art are all made by scripts, so any asset can be rebuilt by running "
     "its script again.")
h(2, "Description")
para("Zombie Rush places the player on the helipad of a sealed city with one rule: hold the base. Each match opens with a "
     "helicopter landing on Haven. Inside the power fence the player gears up, then steps out through a gate, and the gates "
     "seal behind them. Zombies rise out of the ground all around; kills drop scrap and ammunition; supply crates turn up in "
     "the streets. When the last zombie of a wave dies the gates open for 20 seconds, just long enough to run back, resupply "
     "and spend scrap before they seal again. Every fifth wave a giant boss leads the horde and the fight zone grows outward. "
     "The run lasts until every player is down, and the only question is how many waves they survive.")
h(2, "Key Features")
for lab, text in [
    ("Endless Waves", "There is no final wave. Zombies get tougher and more numerous every wave, and a boss leads every fifth wave, so every run ends in a last stand."),
    ("Haven", "A fortified base behind a live power fence. Its gates open for 20 seconds between waves and seal for the wave, so the base is a place to resupply, not to hide."),
    ("The Horde", "Five zombie types, the Wanderer, the Runner, the acid-spitting Toxic Ghoul, the exploding Bloater and the Horror, plus The Brute, a giant that leads boss waves."),
    ("Upgrades", "Scrap from kills buys gun upgrades at the workbench, a sentry turret and supply crates during the match."),
    ("Arsenal", "A pistol, an AK-47 with a red dot sight and a pump shotgun in first person, plus frag grenades that can be cooked."),
    ("A City That Opens Up", "A downtown street grid around the base. The fight zone starts at 45 m and grows by 50 m every five waves, up to 345 m."),
    ("Solo or Squad", "Play alone or with up to three friends through Quick Match or a private squad code. Zombie count, health and spawn speed scale with the squad."),
    ("Progression", "A player profile with level, stats and portrait, coins earned in every match, and 15 gun skins in four rarities."),
    ("Controls", "Keyboard and mouse on PC; custom touch controls on Android, with a HUD editor to move and resize every button."),
]:
    label(lab); para(text, left=0.6)
h(2, "Genre")
para("Zombie Rush is a first-person shooter in the wave-survival (horde mode) genre with a light economy inside each match and "
     "a progression and cosmetics layer between matches. The rules are learned in a minute; the challenge comes from the "
     "rising pressure of each wave and from the gate timer that makes the player choose between safety and time.")
h(2, "Platform")
para("The targeted platforms are PC (Windows) and Android, both built from the same Unity project. Android will be our primary "
     "platform: it uses a Mobile quality level, touch controls and a notch-safe HUD and targets 60 frames per second. The PC "
     "build runs fullscreen at the monitor's native resolution with keyboard and mouse.")
h(2, "Concept Art")
img_row([G + "/ZombieConcepts/concept_9.png", G + "/ZombieConcepts/concept_8.png", G + "/ZombieConcepts/concept_7.png"], height_cm=6.6)
img_row([G + "/ZombieConcepts/concept_2.png", G + "/ZombieConcepts/concept_6.png"], height_cm=6.6)
img_row([G + "/ZombieConcepts/concept_3.png", G + "/ZombieConcepts/concept_4.png"], height_cm=6.6)

# ================================================================== GAME MECHANICS
h(1, "Game Mechanics")
h(2, "Core Game Play")
para("The core game play in Zombie Rush is a loop of surviving a wave, looting it and getting back into the base while the "
     "gates are open, all of which serve the player's progress to the next wave.")
lead("Fighting", "Combat is about positioning under pressure. Zombies rise out of the ground 8 to 15 m from a player who is "
     "outside the base (18 to 26 m in the first two waves, so new players have time) and head for the nearest player. Only "
     "two to four zombies can attack one player at the same moment; the rest circle and wait their turn, so a crowd is "
     "dangerous but never unfair. Head shots deal double damage with every gun, the Toxic Ghoul forces players out of cover, "
     "and the Bloater turns a careless player, or a well-aimed shot, into an explosion.")
lead("The Gates", "The base is safe only while its power fence is live, and its gates open only between waves. A player who "
     "is still inside when the gates seal overloads the generators: the fence goes dark and the zombies walk in. Hiding "
     "does not work; the base is a place to resupply in the 20 seconds between waves.")
lead("Economy", "Every kill drops scrap, which is spent inside the match on the workbench, the turret and supply crates and is "
     "lost when the match ends. Coins are paid at the end of the match and kept forever for skins.")
h(2, "Game Flow")
para("Typical game flow in Zombie Rush follows the same rhythm every match. The helicopter lands, the player gears up in the "
     "base and steps out, and from then on each wave brings three things consistently,")
dash("Zombies rising out of the ground around the players")
dash("Scrap, ammunition and supply crates to loot")
dash("A 20-second window between waves to get back in, resupply and spend")
para("Once a wave is cleared the same sequence repeats, a little harder each time. Every fifth wave is a set piece: The Brute "
     "rises with the horde and, once it is cleared, the quarantine wall moves outward and opens more of the city. The run "
     "ends when every player is down, and the results pay out score, experience and coins.")
img(G + "/14_Wave1_Fight.png", 14.5)

h(2, "Characters")
framed_text(G + "/Frames/C_Survivor.jpg", "The Survivor",
            "The player is one of the replacement fighters flown into Haven, seen in first person with black leather gloves "
            "and dark sleeves. The survivor has no special powers: 100 health that grows by 6 every wave up to 200, up to 100 "
            "armour that soaks up 66% of every hit, and whatever the base can hand out.\n"
            "The survivor walks at 4 m/s, sprints at 6.5 m/s, crouches at 2 m/s and can jump 1.2 m. A third-person body exists "
            "in the project but the game is played in first person only for now.", True)
framed_text(G + "/Frames/C_Hawk.jpg", "Hawk 4-7",
            "The pilot of the HV-47, the olive-drab helicopter that flies the replacements in. Hawk 4-7 is only ever heard on "
            "the radio during the intro, talking to Haven on the way in, and the player learns from that chatter why they "
            "were sent: Haven has been losing fighters.", False)
framed_text(G + "/Frames/C_Haven.jpg", "Haven",
            "The base itself and the voice on the radio. Haven is a concrete block on a raised yard with a helipad on the "
            "roof, run on generators that power the fence the dead cannot cross. Its gates, alarms and notices are how the "
            "game talks to the player during a match.", True)

h(2, "Monsters")
para("The tables below show how many body shots it takes to kill each zombie with each gun at different waves, without "
     "workbench upgrades and counting the player's own damage growth. The pump shotgun runs from all 8 pellets hitting at "
     "close range to 5 of 8 at medium range. “–” means the zombie does not appear yet in that wave. Head shots deal double "
     "damage, so they halve every number.")
monsters = [
    ("Wanderer", "Z_Wanderer", 110, 1,
     "The most common zombie: a pale corpse in a torn plaid shirt and jeans, one boot missing. It shuffles at 0.85 m/s at a "
     "distance and breaks into a 3.2 m/s run once it is within 12 m, so it punishes players who let it close in.\n"
     "It hits for 8 every 1.5 seconds, drops 6 to 10 scrap and is in every wave from wave 1."),
    ("Runner", "Z_Runner", 55, 2,
     "A gaunt zombie in a ripped hoodie that sprints at 4.2 m/s from as far as 30 m, faster than the player's walk. It has half "
     "the health of a Wanderer and hits softly, 6 every 1.2 seconds, but it arrives first and breaks up the player's aim.\n"
     "It drops 4 to 8 scrap and joins from wave 2."),
    ("Toxic Ghoul", "Z_Ghoul", 140, 2,
     "A rotting zombie with a glowing green throat and belly. It keeps about 10 m away and spits acid from up to 15 m every "
     "3.2 seconds: 12 damage on a direct hit and a puddle that burns for 7 a second for 7 seconds.\n"
     "When it dies its belly bursts into a toxic cloud that deals 9 a second for 6 seconds, so it should be killed at range. "
     "It drops 10 to 16 scrap and joins from wave 2."),
    ("Bloater", "Z_Bloater", 70, 2,
     "A swollen zombie with a belly full of glowing pustules. It never claws. It waddles straight at the player and, within "
     "2.6 m, swells for 1.2 seconds and bursts: 40 damage to players within 4 m and 90 to other zombies.\n"
     "Shot dead, it still bursts where it falls, which hurts the horde around it. It drops 12 to 18 scrap and joins from wave 2."),
    ("Horror", "Z_Horror", 400, 3,
     "A hulking zombie covered in boils and bone spikes, with one arm grown into a long claw. It swings high for 22 damage "
     "every 2.6 seconds and runs once it is within 10 m.\n"
     "It is the heavy of the horde from wave 3 and drops 28 to 40 scrap. Its model is also used for the boss."),
]
for i, (name, frame, hp, fw, text) in enumerate(monsters):
    framed_text(G + f"/Frames/{frame}.jpg", name, text, i % 2 == 0, frame_w=4.6)
    hit_table(hp, fw)
framed_text(G + "/Frames/Z_Brute.jpg", "The Brute",
            "Every fifth wave the notice THE BRUTE, A GIANT IS LEADING THE HORDE appears and a giant Horror rises with the "
            "wave: 1.55 times the size, 9 times the health (35% more for each boss after the first), 1.6 times the damage "
            "and 90% of the speed. A red boss bar with its name runs across the top of the screen.\n"
            "Boss waves bring 60% of the normal horde plus the boss, and The Brute drops 12 times the scrap of a Horror.", False, frame_w=4.6)
hit_table(400, 5, waves=(5, 10, 15, 20), boss=True)

h(2, "Game Play Elements")
def item(title, frames, text, h_cm=5.0):
    name_heading(title); img_row([G + f"/Frames/{f}.jpg" for f in frames], height_cm=h_cm); para(text)
item("Power Fence & Gates", ["I_Gate", "I_Switch"],
     "A live power fence runs along Haven's yard wall, with a crackling current across each gate. Zombies cannot enter while it "
     "has power and the player cannot fire inside. Beside each gate is a power switch, one inside and one outside: cutting the "
     "current lets the player through and it comes back once they are 1 m past the gate or after 5 seconds. The outside switch "
     "only works while the gates are not sealed.")
item("Gate Timer", ["I_Sealed", "I_PowerDown"],
     "The gates stay open until the first player steps out, then seal at once for wave 1. After every cleared wave they open "
     "for 20 seconds; for the last 10 an alarm sounds every second and the HUD shows GATES CLOSING. A player shut outside is "
     "locked out until the wave is cleared. Anyone still inside at the seal causes a power down: the fence goes dark, firing "
     "is allowed and zombies walk in, and a player hiding on the roof gets two zombies climbing up every 5 seconds.")
item("Workbench", ["I_Workbench", "I_WorkbenchUI"],
     "The workbench stands in the base hall. Each gun has three upgrades that last for the rest of the match: damage (5 levels, "
     "+15% each, 100 to 420 scrap a level), magazine (4 levels, +25% each, 80 to 260 scrap) and reload speed (4 levels, "
     "−12% reload time each, 60 to 210 scrap).")
item("Sentry Turret", ["I_Turret"],
     "The turret costs 250 scrap to unlock for the rest of the match, or a one-time store purchase unlocks it for good. It "
     "rises out of the ground 2.6 m in front of the player and fires at zombies within 24 m, 16 damage six times a second, "
     "for 60 seconds. It then has a 30-second cooldown, up to two can be out at once, and it cannot be placed in the base.", h_cm=5.4)
item("Supply Crates", ["I_Crate", "I_Loot"],
     "Two crates, one more for each extra player, appear in the streets 10 to 75 seconds into each wave and stay for two waves. "
     "Holding E opens one for scrap: 60 on wave 1, 15 more each wave, up to 300 (25% less in a squad). A crate holds a medkit "
     "(50 health) or armour, ammunition and, in about one crate in three, a frag grenade.")
item("Frag Grenades", ["I_Grenade"],
     "The player carries up to three grenades, found in crates. Holding G cooks the grenade on a 3.5-second fuse and shows the "
     "throw arc and landing ring; releasing throws it. The blast covers 7 m, deals 320 damage to zombies and up to 120 to a "
     "player standing in it, and walls block it.", h_cm=5.4)
item("Scrap, Coins & Gems", ["I_Scrap", "I_Coin", "I_Gem"],
     "Scrap is the currency inside a match: every kill drops it, and it is lost when the match ends. Coins are paid at the end "
     "of every match, 20 + 5 × the wave number for each wave cleared, 2 per kill and 1 per head shot, and are kept forever. "
     "Gems are the premium currency for the store; nothing gives gems yet.", h_cm=4.2)
item("Profile & Skins", ["I_Profile", "I_Skins"],
     "A match scores 50 points a kill, 25 more for a head shot and 100 × the wave number for every wave cleared, and gives "
     "experience the same way (10, 5 and 20 × wave). Level 2 needs 500 experience and each level after needs 250 more, up to "
     "level 99. Every gun has five skins bought with coins: Desert Camo (2,500), Toxic Glow (6,000), Worn Gold (10,000), and "
     "the legendary Inferno and Voltage (15,000) with embers or sparks on the gun, a muzzle burst and a kill effect.")

h(2, "Weapon Properties")
para("The player carries three guns in slots 1, 2 and 3. All of them are hitscan, deal double damage to the head and reload "
     "by themselves when the magazine runs dry. Right mouse, or the aim button, aims down the sights.")
img(G + "/Guns/Gun_Pistol.png", 8.4, after=2)
img(G + "/Guns/Gun_AK.png", 9.0, after=2)
img(G + "/Guns/Gun_Shotgun.png", 9.0)
name_heading("Firearms")
table(["Weapon", "Pistol", "Rifle (AK-47)", "Pump Shotgun"],
      [["Possible to move while holding the weapon", "Yes", "Yes", "Yes"],
       ["Possible to move while shooting", "Yes", "Yes", "Yes"],
       ["Damage per shot", "25", "20", "14 per pellet × 8"],
       ["1 shot every ... seconds", "0.17", "0.11", "0.86"],
       ["Range", "100 m", "120 m", "18 m"],
       ["Bullets or shells per magazine", "12", "30", "4"],
       ["Total quantity of ammo", "60", "180", "24"],
       ["Reload time", "1.4 s", "2.1 s", "4.48 s (shell by shell)"],
       ["Aiming", "Iron sights", "Red dot sight", "Bead sight"]],
      widths=[5.4, 2.8, 2.8, 4.0])
name_heading("Workbench Upgrades")
table(["Upgrade", "Levels", "Effect per level", "Cost per level (scrap)"],
      [["Damage", "5", "+15% damage", "100, 180, 260, 340, 420"],
       ["Magazine", "4", "+25% magazine", "80, 140, 200, 260"],
       ["Reload speed", "4", "−12% reload time", "60, 110, 160, 210"]],
      widths=[3.2, 1.8, 3.6, 5.4])
name_heading("Thrown and Placed")
table(["Item", "Frag Grenade", "Sentry Turret"],
      [["How the player gets it", "Supply crates (1 in 3)", "250 scrap, or store unlock"],
       ["Damage", "320 (zombies), 120 (player)", "16 per shot, 6 shots a second"],
       ["Range", "7 m blast", "24 m"],
       ["Limit", "3 carried", "2 out at once, 30 s cooldown"]],
      widths=[4.6, 4.7, 4.7])

h(2, "Game Physics and Statistics")
lead("Movement", "The survivor uses a character controller. Walking speed is 4 m/s, sprinting 6.5 m/s and crouching 2 m/s, "
     "and a jump reaches 1.2 m. The quarantine wall and the power fence are applied after movement every frame, so the "
     "player slides along them rather than passing through.")
lead("Combat", "Every shot or pellet is a ray cast from the centre of the camera, so what is under the crosshair is what gets "
     "hit. The head is a sphere on the zombie's skull, and a ray that crosses it first is a head shot. Spread grows while "
     "firing and moving and shrinks while aiming; each shot kicks the view and the gun, and the AK-47's red dot follows its "
     "sight glass through the kick. Zombies are pooled and pre-warmed, so none are created during play.")
lead("Armour", "Armour absorbs 66% of every hit while it lasts, so 100 armour points soak up about 150 damage.")
lead("Waves", "Zombies per wave are 5 + 2 × (wave − 1), with at most 24 alive at once (6 more per extra player). Zombie health "
     "grows 12% a wave (up to ×4), damage 6% (up to ×2.2) and speed 3% (up to ×1.3), and waves 1 and 2 move at 80% speed. "
     "The player's own damage grows 5% a wave, up to ×1.6. In a squad the zombie count, health and spawn speed scale again.")
table(["Wave", "Zombies (solo)", "Zombies (squad of 4)", "Zombie health", "Zombie damage", "Player max HP"],
      [["1", "5", "14", "×1.00", "×1.00", "100"], ["3", "9", "26", "×1.24", "×1.12", "112"],
       ["5 (boss)", "8 + boss", "23 + boss", "×1.48", "×1.24", "124"], ["10 (boss)", "14 + boss", "39 + boss", "×2.08", "×1.54", "154"],
       ["20 (boss)", "26 + boss", "73 + boss", "×3.28", "×2.14", "200"]],
      widths=[2.2, 2.4, 3.2, 2.4, 2.4, 2.4])
table(["Players", "Zombies per wave", "Zombie health", "Time between spawns"],
      [["1 (solo)", "×1.0", "×1.0", "×1.00"], ["2", "×1.6", "×1.2", "×0.80"], ["3", "×2.2", "×1.4", "×0.67"], ["4", "×2.8", "×1.6", "×0.57"]],
      widths=[3.0, 3.8, 3.4, 3.8])

h(2, "Artificial Intelligence")
para("The zombies react to one thing: the nearest living player outside the base. The AI is deliberately light so that "
     "dozens of zombies can run on a phone, and every zombie follows the same rules on a walk map (NavMesh) baked for the "
     "city. At a distance a zombie walks; inside its run distance it runs, and its path is recalculated every half second, "
     "spread across frames so a whole wave rising at once does not cause a spike.")
para("Attack slots keep fights readable: only two zombies can attack one player at once, one more every four waves up to "
     "four, and the others hold a ring around the player waiting their turn. Each type adds its own behaviour on top: the "
     "Toxic Ghoul holds range and spits, the Bloater walks in and bursts, the Horror swings high. With every player inside "
     "the base the zombies wait just outside the fence; with the power down they path to the front gate and walk in.")
para("The only time these rules change is at the end of a wave. If three or fewer zombies are left and nobody has made a "
     "kill for 25 seconds, the rest hunt the players at 1.35 times their speed, and any zombie that is stuck or far away "
     "climbs out of the ground near a player, so a wave never stalls. A zombie that barely moved in half a second walks a "
     "random way for a moment and then paths again.")

h(2, "Player Controls")
img(G + "/41_TouchHUD.png", 10.5)
t = d.add_table(rows=1, cols=2); t.alignment = WD_TABLE_ALIGNMENT.CENTER
pc = ["PC (keyboard and mouse)", "W A S D = Move", "Mouse = Look", "Left mouse = Fire", "Right mouse = Aim down sights",
      "R = Reload", "1 / 2 / 3 = Switch gun", "G (hold) = Cook / throw grenade", "T = Turret", "E = Use (workbench, crate, gate switch)",
      "Left Shift = Sprint", "Left Ctrl or C = Crouch", "Space = Jump", "Esc = Pause"]
tc = ["Android (touch)", "Left stick = Move", "Drag right side = Look", "Fire button = Fire", "Aim button = Aim (toggle)",
      "Reload button = Reload", "Swap button = Switch gun", "Grenade button = Cook / throw", "Turret button = Turret",
      "Tap the prompt = Use", "Stick to the edge = Sprint", "Crouch button = Crouch", "Jump button = Jump", "Pause button = Pause"]
for cell, lines in zip(t.rows[0].cells, (pc, tc)):
    nob(cell); cell.width = Cm(8)
    for i, l in enumerate(lines):
        p = cell.paragraphs[0] if i == 0 else cell.add_paragraph(); p.paragraph_format.space_after = Pt(0)
        r = p.add_run(l); r.font.size = Pt(10); r.underline = (i == 0); p.paragraph_format.space_after = Pt(3 if i == 0 else 0)

# ================================================================== INTERFACE
h(1, "Interface")
h(2, "Flowcharts")
para("The following are flow charts for the different screens and their individual data flow. The options screen is shared "
     "by the lobby and the pause menu, so it is only charted once.")
img(G + "/Charts/Flow_Start.png", 15.5)
img(G + "/Charts/Flow_Options.png", 13.5)
img(G + "/Charts/Flow_InGame.png", 15.5)
h(2, "Functional Requirements")
sub_label("1 – Lobby")
para("The selection on the lobby uses large tiles that work with the mouse, the keyboard or touch.", indent=True, left=0.5)
req("1:1", "Profile banner", "Top left: portrait, name, level and experience bar. Opens the profile window with waves completed, zombies killed, high score, favourite weapon and turrets deployed, and EDIT PROFILE.")
req("1:2", "Skins", "Opens the skins shop: weapon tabs, a card list, a preview, and EQUIP, UNLOCK or BUY with coins.")
req("1:3", "Settings", "Opens the options screen: quality, frame rate, look speed, invert look, controls, master, effects and music volume, and vibration.")
req("1:4", "Credits", "Rolls the required credits up the screen like film credits; the list can be dragged.")
req("1:5", "HUD", "Touch devices only: opens the HUD editor.")
req("1:6", "Wallet", "Top right: the coin and gem totals.")
req("1:7", "Start", "Bottom right: opens SOLO or SQUAD. SQUAD offers QUICK MATCH, CREATE SQUAD and JOIN with a code.")
sub_label("2 – In Game")
para("The HUD is always on screen during a match and scales with the screen, clear of phone notches.", left=0.5)
req("2:1", "Health and armour", "Top left: HP and AP bars in a metal frame, with scrap in a gold tag below.")
req("2:2", "Wave sign", "Top centre: GET READY, WAVE N, the zombies remaining and the gate status (GATES OPEN 20, GATES CLOSING, GATES SEALED, POWER DOWN).")
req("2:3", "Score and kills", "Top right: score and kills in one slim pill beside the settings and pause buttons.")
req("2:4", "Weapon panel", "Bottom left: magazine and reserve, gun name and icon, the slot list and the grenade count.")
req("2:5", "Turret", "Right side: the turret button with its price before it is bought and its cooldown after.")
req("2:6", "Crosshair", "Always on the true centre of the screen; the red dot replaces it while aiming the AK-47.")
req("2:7", "Notices", "Workbench, crate and gate prompts, side-feed notices, the boss bar, the damage flash and arrows, and kill streak call-outs.")
sub_label("3 – Pause")
req("3:1", "Resume", "Back to the match.")
req("3:2", "Restart", "A new match from the base.")
req("3:3", "Settings", "The same options screen as the lobby.")
req("3:4", "Customize HUD", "Touch devices only: drag a button to move it, tap it and use − / + to resize, RESET to restore, DONE to save.")
req("3:5", "Leave match", "Back to the lobby.")
sub_label("4 – Results")
req("4:1", "Results card", "OVERRUN with five stars (for clearing 1, 3, 5, 8 and 12 waves), wave reached, score, zombies killed, scrap found, coins earned and best wave, with TRY AGAIN and LOBBY.")
h(2, "Mock Up Screens")
img_row([G + "/01_Lobby.png", G + "/02_ModeSelect.png"], width_cm=7.8)
img_row([G + "/03_Squad.png", G + "/04_Profile.png"], width_cm=7.8)
img_row([G + "/05_Skins.png", G + "/06_Settings.png"], width_cm=7.8)
img_row([G + "/07_Credits.png", G + "/10_Base_Start.png"], width_cm=7.8)
img_row([G + "/42_HudEditor.png", G + "/40_Pause.png"], width_cm=7.8)
img_row([G + "/12_Workbench.png", G + "/43_Results.png"], width_cm=7.8)

# ================================================================== ART AND VIDEO
h(1, "Art and Video")
h(2, "Overall Goals")
para("The artistic style of Zombie Rush is grounded and grim: a ruined downtown at dusk under a heavy sky, a concrete base "
     "behind a live fence, and realistic zombies with clear silhouettes that read at a distance on a phone screen. The city is "
     "built as a believable street grid, with burnt cars, sandbags, watchtowers and fires, and the red quarantine wall that "
     "closes it in is always visible on the horizon, a reminder that there is no way out.")
para("Colour carries meaning. Cyan means power and safety: the fence current, the gate lamps, armour. Red means danger: the "
     "quarantine wall, blood, the boss bar, damage. Green means poison: the Toxic Ghoul and the Bloater. Gold and orange mean "
     "reward and action: scrap, coins, the turret, the START button. A player should be able to read the state of the game "
     "from colour alone, even on a small screen in bright light.")
para("The interface uses one hand-built kit, scratched gunmetal plates with blood marks and white neon lines, so every "
     "screen from the lobby to the results feels like equipment found in the base.")
h(2, "2D Art")
for t_ in ["The Rush UI kit: metal plates, neon lines and glows, rendered in Blender and sliced as sprites",
           "Icons for guns, grenade, scrap, coins, gems, shield, lock and power",
           "Touch button icons cut from the team's reference sheets",
           "58 player portraits, the logo and title lettering, the lobby key art",
           "Zombie concept art for five zombies and two planned ones",
           "Store icon, feature graphic and screenshots for Google Play"]:
    dash(t_)
h(2, "3D Art & Animation")
for t_ in ["The downtown grid: 104 m blocks, 20 m streets out to 480 m and a skyline ring, built by Blender and Unity scripts",
           "Haven: the base rebuilt in Blender with yard wall, helipad safety net, railings and stairs; the power fence and switches",
           "The HV-47 helicopter in olive drab with HAVEN and HV-47 stencils, cabin benches and spinning rotors",
           "Five zombies: Meshy models cleaned, rigged and given idle, walk, run, attack, hit, death and rise clips in Blender",
           "First-person arms and guns from Sketchfab packs with black leather gloves; the AK-47 red dot sight",
           "Supply crates, ammo cans, grenades, the turret and 15 gun skin finishes"]:
    dash(t_)
h(2, "Cinematics")
for t_ in ["The 27-second helicopter intro with radio subtitles, solo and squad seating",
           "Zombies breaking out of the ground; blood, impact and gore effects, all pooled",
           "Acid spit, puddles and toxic clouds; the Bloater's burst; grenade blasts with scorch marks",
           "Fence current arcs, sparks and smoke; muzzle flashes, tracers and skin effects",
           "A short gameplay trailer for the store pages (planned)"]:
    dash(t_)
img_row([LOOK + "/Intro_01.png", LOOK + "/Intro_11.png"], width_cm=7.8)

# ================================================================== SOUND AND MUSIC
h(1, "Sound and Music")
h(2, "Overall Goals")
para("The overall goal of the sound in Zombie Rush is to tell the player what is happening without looking at the HUD: where "
     "the zombies are, that the gates are about to close, that the fence is live, that a magazine is empty. Every effect plays "
     "in 3D from where it happens, so a player can turn towards a groan or the crack of a zombie breaking out of the ground.")
para("The music will build with each wave: quiet tension while the gates are open, rising when they seal, and full intensity "
     "on boss waves. The music is planned and not made yet.")
h(2, "Sound Effects & Music")
para("Each gun has its own fire sound, dry-fire click, reload and, for the shotgun, the pump. Grenades have a pin pull, the "
     "spoon, a throw swing, bounces, cook ticks that speed up as the fuse runs out and three blast variations. The base has the "
     "hum and random crackle of the fence, the zap when shocked, the switch lever and power-up, the gate alarm and the power "
     "down. Zombies groan, step, attack, react to hits and die per type, and the ground breaks when they rise.")
para("The fence, gate and power sounds are made by the team's own sound scripts; the rest are CC0 sounds. Sounds are "
     "compressed on Android so they stay small in memory and download size.")

# ================================================================== STORY
h(1, "Story")
h(2, "Story Overview")
para("The outbreak came up from below the city. The dead do not walk in through the streets; they climb out of the metro "
     "tunnels and the flooded basements, so there is never a safe side to stand on. The city has been sealed off behind a "
     "quarantine wall and left to rot.")
img(LOOK + "/Intro_03.png", 13.5)
para("Haven is the last base inside the wall: a concrete block on a helipad, run on generators that power a fence the dead "
     "cannot cross. Haven has been losing fighters. Each match begins with the helicopter Hawk 4-7 flying low over the city "
     "with replacements on board, and the radio chatter on the way in, “One passenger aboard. Your replacement.”, tells the "
     "player why they are there.")
img(LOOK + "/Intro_05.png", 13.5)
para("The helicopter lands on the roof of Haven and leaves. From then on the only job is to hold: gear up, step out, "
     "survive the wave and get back in before the gates seal. Every fifth night a giant leads the dead, and every time it "
     "falls the quarantine wall moves out and more of the city is taken back.")
h(2, "Endings")
para("Zombie Rush is endless, so a run has no final ending. It ends when every player is down and the results card shows "
     "OVERRUN with up to five stars, earned for clearing 1, 3, 5, 8 and 12 waves. What carries over between runs is the "
     "profile: level, stats, high score, coins and skins, which gives players a reason to come back for one more run.")

# ================================================================== LEVEL OVERVIEW
h(1, "Level Overview")
para("Zombie Rush has one level: a downtown district built as a street grid around Haven. The map below shows the grid and "
     "the rings the fight zone grows through, from 45 m at the start to 345 m at full size.")
img(G + "/Maps/Map_City.jpg", 14.5)
h(2, "Location Overviews")
name_heading("Downtown")
para("The district is a grid of 104 m city blocks and 20 m streets, with 12 m of asphalt and 4 m sidewalks, out to 480 m "
     "from the base; a skyline of tall towers stands beyond it at 540 to 680 m. Buildings line the blocks, and the block "
     "ground is concrete yards, gravel, dirt and parking lots, with a few plazas left as grass. The streets carry lamps, "
     "traffic lights, burnt cars, buses, barriers, sandbags, watchtowers and burning barrels.")
name_heading("Haven")
para("The base sits on a raised yard in the centre of the grid. The power fence runs along the yard wall about 20 m from the "
     "centre, with two gates, a switch inside and outside each. The hall on the ground floor holds the workbench, the weapon "
     "tables stand around the yard, and the helipad is on the roof.")
img(G + "/Maps/Map_Haven.jpg", 12.5)
name_heading("The Fight Zone")
para("Around Haven, inside the red quarantine wall, are the streets where the waves are fought: open crossings to run "
     "through, sandbag positions and wrecks for cover, and watchtowers at the corners. Zombies rise around the players wherever "
     "they are, so there is no safe corner of the zone.")
img(G + "/50_Aerial_Base.png", 13.5)
h(2, "Zone Expansion")
para("The fight zone grows on its own: 50 m after every fifth wave, announced during the wave before with ZONE EXPANDS AFTER "
     "THIS WAVE. The quarantine wall cannot be crossed.")
table(["Stage", "After wave", "Zone radius", "Area"],
      [["Start", "–", "45 m", "6,362 m²"], ["1", "5", "95 m", "28,353 m²"], ["2", "10", "145 m", "66,052 m²"],
       ["3", "15", "195 m", "119,459 m²"], ["4", "20", "245 m", "188,574 m²"], ["5", "25", "295 m", "273,397 m²"],
       ["6 (full)", "30", "345 m", "373,928 m²"]],
      widths=[3.0, 3.4, 3.6, 4.0])

# ================================================================== MARKET ANALYSIS
h(1, "Market Analysis")
h(2, "Target Market")
para("Zombie Rush will be released on Android through Google Play and on PC. The core age range is 13 to 30. On Android it is "
     "aimed at the very large audience for zombie shooters on phones, players who want a match they can finish in a few "
     "minutes with controls made for a touch screen. On PC it is aimed at players who enjoy short, replayable co-op horde "
     "modes. The violence is horror fantasy against zombies rather than people, which suits a Teen rating.")
para("Zombie Rush is free to play and earns money in ways that never sell power over other players: gun skins for coins or "
     "gems with gem packs in the store (planned), the turret unlock as a one-time store item ($1.99) that can always be "
     "earned with scrap instead, and a small banner ad in the lobby (an ad network is not connected yet).")
h(2, "Top Performers")
para("The wave-survival format has proven itself many times over. The Zombies mode of the Call of Duty series built a lasting "
     "audience on surviving rounds and spending points to open up the map. Killing Floor 2 showed how well a co-op wave "
     "shooter with an economy between waves works on PC. On mobile, Dead Trigger 2 and Into the Dead 2 showed that zombie "
     "shooting with simple controls reaches a very large audience. Zombie Rush takes the round structure and map-opening "
     "economy of these games and fits it into a format small and quick enough for a phone.")
h(2, "Feature Comparison")
para("The main comparison for Zombie Rush is the Zombies mode of Call of Duty. Both are wave-based, pay currency for kills "
     "and open up the map as the run goes on. Where Call of Duty opens doors one by one, Zombie Rush grows the whole zone "
     "outward every five waves, which is easy to read at a glance on a small screen. Killing Floor 2 gives players a trader "
     "between waves; Zombie Rush gives them a base whose gates open for only 20 seconds, which turns every break into a choice "
     "between resupplying and getting back out in time.")
para("Like both games Zombie Rush has gun upgrades inside the match (the workbench), boss waves and online co-op for up to "
     "four players, and unlike both it is built for phones as well as PC from the same project.")
img(G + "/13_Wave1_Start.png", 14.0)

# ================================================================== BIBLIOGRAPHY
h(1, "Bibliography")
def bib(title, publisher=None, url=None):
    dash(title, left=1.0)
    for k, v in (("Publisher: ", publisher), ("Url: ", url)):
        if v:
            p = P(); p.paragraph_format.left_indent = Cm(1.0); p.paragraph_format.space_after = Pt(0)
            r = p.add_run(k + v); r.font.size = Pt(10)
for args in [("Unity 6, Universal Render Pipeline, Netcode for GameObjects, Relay and Lobby", "Unity Technologies", "https://docs.unity3d.com/"),
             ("Blender", "Blender Foundation", "https://www.blender.org/"),
             ("Meshy (zombie, gun and helicopter base models)", "Meshy", "https://www.meshy.ai/"),
             ("Mixamo (early character animations)", "Adobe", "https://www.mixamo.com/"),
             ("“Pistol Animations (BLENDER)” by martinezequielgorno, CC BY 4.0", "Sketchfab", "https://sketchfab.com/"),
             ("“FPS Arms remington (shotgun)” by ccransh, CC BY 4.0", "Sketchfab", "https://sketchfab.com/"),
             ("First-person rifle arms pack by BillyTheKid (licence to be confirmed)", None, None),
             ("game-icons.net icons, CC BY 3.0 (Lorc, Delapouite, John Colburn, Zeromancer, Skoll, Guard13007, Sbed, Lord Berandas)", None, "https://game-icons.net/"),
             ("Post-apocalyptic city building pack", "Unity Asset Store", "https://assetstore.unity.com/"),
             ("Call of Duty: World at War, Nazi Zombies mode (2008)", "Treyarch / Activision", None),
             ("Killing Floor 2 (2016)", "Tripwire Interactive", None),
             ("Dead Trigger 2 (2014)", "Madfinger Games", None),
             ("Into the Dead 2 (2017)", "PikPok", None),
             ("Oliver James Cooke, “Silent Hill 2 Design Document” (layout reference for this document)", None, None)]:
    bib(*args)

body.remove(sectPr); body.append(sectPr)
d.save(OUT)
print("saved", OUT)
