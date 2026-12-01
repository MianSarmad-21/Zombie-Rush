"""Pump shotgun clips (Meshy "Shadowline Shotgun", 2026-11-29). exec()'d by gun_build.py; G(right, up, forward) in metres.
Bones: Gun, Pump (the fore-end: slides back PUMP m and forward), ShellEject (the spent shell, out of the ejection port on the
right), ShellLoad (a fresh shell: rides the left hand, then is pushed forward into the loading port under the receiver),
HandL (on the pump, follows it), HandR, Muzzle. The old double-barrel clips: Backups/2026-11-29_ShotgunDoubleBarrel.

Fire (0.9 s): kick, then the left hand racks the pump back (the spent shell flies out to the right) and forward.
Reload (3.2 s): the gun rolls to show its belly, the left hand feeds SHELLS shells one by one from the belt into the
loading port, goes back to the pump and racks it.
"""
HANDL = REST["HandL"].copy()
PUMP = L["PumpTravel"].length            # metres the pump travels
POUCH = G(-0.20, -0.26, -0.06)           # the left hand's shell pouch on the belt (root space)
PORT = L["Port"]
SHELLS = 4
FEED0, FEED1 = 0.08, 0.80                # the loading cycles fill this part of the reload


def pump_at(gp, back):
    """Pump slid back by `back` (0..1 of its travel); the left hand rides it."""
    gp.rel("Pump", (0, 0, -PUMP * back))
    gp.set("HandL", gp.at("Pump", HANDL), gp.gun_rot())


def hide(gp, *names):
    for n in names:
        if n == "ShellLoad":
            gp.set(n, REST[n], scale=0.001)
        else:
            gp.rel(n, scale=0.001)


def idle(t, gp):
    a = 2 * math.pi * t
    gp.set("Gun", G(0.002 * math.sin(a), 0.003 * math.sin(2 * a), 0), turn(0.6 * math.sin(2 * a + 0.4), 0.45 * math.sin(a), 0.35 * math.sin(a + 1.2)))
    pump_at(gp, 0.0)
    hide(gp, "ShellEject", "ShellLoad")


def fire(t, gp):
    # 0.00-0.12 the kick: shoved back into the shoulder, muzzle climbs; recovers by 0.40
    # 0.30-0.46 pump racked back (spent shell kicked out at 0.40); 0.46-0.60 pump forward; settle
    k = ease(seg(t, 0, 0.10)) * (1 - ease(seg(t, 0.10, 0.45)))
    rack = ease(seg(t, 0.30, 0.46)) * (1 - ease(seg(t, 0.46, 0.60)))
    gp.set("Gun", G(0.004 * k, 0.012 * k - 0.004 * rack, -0.06 * k - 0.01 * rack), turn(13 * k - 1.5 * rack, 1.2 * k, 3 * k + 2 * rack))
    pump_at(gp, rack)
    if 0.40 <= t < 0.85:                    # spent shell: out of the port, up and to the right, tumbling
        u = seg(t, 0.40, 0.85)
        gp.rel("ShellEject", (0.45 * u, 0.30 * u - 1.2 * u * u, -0.10 * u), turn(380 * u, 120 * u, 200 * u), scale=1.0 if t < 0.83 else 0.001)
    else:
        hide(gp, "ShellEject")
    hide(gp, "ShellLoad")


def reload(t, gp):
    # 0.00-0.08 the gun rolls (top to the right) and comes up a little: the loading port faces the left hand
    # FEED0-FEED1: SHELLS cycles of: hand down to the belt pouch, shell up under the port, thumbed in forward
    # 0.80-0.86 hand back on the pump; 0.86-0.90 pump back; 0.90-0.94 pump forward (chambers a shell); 0.94-1.00 settle
    tilt = ease(seg(t, 0.0, 0.08)) * (1 - ease(seg(t, 0.82, 0.90)))
    cyc = (FEED1 - FEED0) / SHELLS
    k = int((t - FEED0) / cyc) if FEED0 <= t < FEED1 else -1
    u = (t - FEED0 - k * cyc) / cyc if k >= 0 else 0.0
    push = bell(u, 0.82, 0.07) if k >= 0 else 0.0
    gp.set("Gun", G(-0.02 * tilt, 0.035 * tilt + 0.004 * push, 0.02 * tilt - 0.006 * push), turn(4 * tilt, 6 * tilt, 38 * tilt))
    gr = gp.gun_rot()
    rack = ease(seg(t, 0.86, 0.90)) * (1 - ease(seg(t, 0.90, 0.94)))
    gp.rel("Pump", (0, 0, -PUMP * rack))
    pump = gp.at("Pump", HANDL)
    under = gp.at("Gun", PORT) + gr @ G(0.0, -0.055, -0.07)     # the hand below and behind the port, shell lined up
    inport = gp.at("Gun", PORT) + gr @ G(0.0, -0.045, -0.015)   # thumb pushing it home
    if k < 0:
        hand = pump if t >= FEED1 + 0.06 or t < FEED0 else pump
        if FEED1 <= t < FEED1 + 0.06:       # back up from the last shell to the pump
            hand = inport.lerp(pump, ease(seg(t, FEED1, FEED1 + 0.06)))
        if t < FEED0:
            hand = pump
    else:
        start = pump if k == 0 else inport
        hand = path(u, [(0.00, start), (0.30, POUCH + G(0, 0.03, 0.02)), (0.40, POUCH), (0.62, under + G(0, -0.04, -0.03)),
                        (0.74, under), (0.86, inport), (1.00, inport + G(0, -0.01, -0.02))])
    # the hand cups the shell from below near the port, flat on the pump otherwise
    cup = (ease(seg(u, 0.45, 0.65)) * (1 - ease(seg(u, 0.92, 1.0)))) if k >= 0 else 0.0
    out = ease(seg(t, FEED0, FEED0 + 0.04)) * (1 - ease(seg(t, FEED1, FEED1 + 0.06)))
    gp.set("HandL", hand, gr @ turn(-10 * cup, 0, -25 * out - 35 * cup))
    # the fresh shell: from the pouch in the hand, then slid forward into the port and gone
    if k >= 0 and 0.38 <= u < 0.90:
        if u < 0.74:
            pos = hand + gr @ G(0.0, 0.03, 0.02)
        else:
            w = ease(seg(u, 0.74, 0.88))
            pos = (under + gr @ G(0.0, 0.03, 0.02)).lerp(gp.at("Gun", PORT) + gr @ G(0, 0, 0.03), w)
        gp.set("ShellLoad", pos, gr, scale=1.0 if u < 0.88 else 0.001)
    else:
        hide(gp, "ShellLoad")
    hide(gp, "ShellEject")


def draw(t, gp):
    u = 1 - ease(t)
    settle = math.sin(math.pi * seg(t, 0.6, 1.0)) * 0.12
    gp.set("Gun", G(0.08 * u, -0.25 * u + 0.005 * settle, -0.15 * u), turn(-45 * u + 2 * settle, 25 * u, 20 * u))
    gp.rel("Pump")
    reach = ease(seg(t, 0.3, 0.85))
    gp.set("HandL", gp.at("Pump", HANDL) + G(-0.12, -0.10, -0.15) * (1 - reach), gp.gun_rot())
    hide(gp, "ShellEject", "ShellLoad")


CLIPS = [("Idle", 72, idle, True), ("Fire", 27, fire, False), ("Reload", 96, reload, False), ("Draw", 14, draw, False)]
