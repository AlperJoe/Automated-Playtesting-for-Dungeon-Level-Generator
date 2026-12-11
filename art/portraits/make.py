import math
W, H = 600, 720
INK, INK2, INK3 = "#141018", "#0D0A10", "#221C25"
SOOT = "#2A232B"
BONE, BONE2, BONE3 = "#EDE3CF", "#C9BDA3", "#9C907A"
RED, RED_D, RED_DD = "#C9352B", "#A72A21", "#8E211B"
SCARF, SCARF_D = "#7E1C17", "#5E1411"
BRASS, BRASS_D = "#D9A441", "#A97A26"

def P(points, fill, extra=""):
    return '<polygon points="%s" fill="%s" %s/>' % (" ".join("%g,%g" % p for p in points), fill, extra)

def rays(cx, cy, n=16, phase=0.0):
    out = ['<rect width="%d" height="%d" fill="%s"/>' % (W, H, RED)]
    R = 1400
    for i in range(n):
        a0 = phase + (2 * math.pi / n) * i
        a1 = a0 + (2 * math.pi / n) * 0.5
        pts = [(cx, cy), (cx + R * math.cos(a0), cy + R * math.sin(a0)), (cx + R * math.cos(a1), cy + R * math.sin(a1))]
        out.append(P(pts, RED_D))
    return "\n".join(out)

def glow(cx, cy, r=190):
    return ('<radialGradient id="g" cx="%g" cy="%g" r="%g" gradientUnits="userSpaceOnUse">'
            '<stop offset="0" stop-color="#FBE3A0" stop-opacity="0.95"/>'
            '<stop offset="0.18" stop-color="#F3B357" stop-opacity="0.85"/>'
            '<stop offset="0.55" stop-color="#E07B3A" stop-opacity="0.35"/>'
            '<stop offset="1" stop-color="#C9352B" stop-opacity="0"/></radialGradient>'
            '<rect width="%d" height="%d" fill="url(#g)"/>') % (cx, cy, r, W, H)

# The low end of each scale stands on a light ground (Otto, the coward, and
# Rosa, the runner), and the high end on red.
LIGHT, LIGHT_D = "#E8DCC3", "#D8C7A3"

def light_rays(cx, cy, n=16, phase=0.0):
    out = rays(cx, cy, n, phase).replace('fill="%s"' % RED_D, 'fill="%s"' % LIGHT_D)
    return out.replace('fill="%s"' % RED, 'fill="%s"' % LIGHT, 1)

def light_glow(cx, cy, r=240):
    return ('<radialGradient id="lg" cx="%g" cy="%g" r="%g" gradientUnits="userSpaceOnUse">'
            '<stop offset="0" stop-color="#FCEDC7"/>'
            '<stop offset="0.28" stop-color="#F2D496" stop-opacity="0.95"/>'
            '<stop offset="0.6" stop-color="#E9C27A" stop-opacity="0.35"/>'
            '<stop offset="1" stop-color="#E9C27A" stop-opacity="0"/></radialGradient>'
            '<rect width="%d" height="%d" fill="url(#lg)"/>') % (cx, cy, r, W, H)

def at(cx, cy, r, deg):
    """The point at radius r and deg degrees clockwise from 12 o'clock."""
    a = math.radians(deg - 90)
    return cx + r * math.cos(a), cy + r * math.sin(a)

def arc(cx, cy, r, a0, a1):
    (x0, y0), (x1, y1) = at(cx, cy, r, a0), at(cx, cy, r, a1)
    return 'M%.1f %.1f A%g %g 0 %d 1 %.1f %.1f' % (x0, y0, r, r, 1 if (a1 - a0) % 360 > 180 else 0, x1, y1)

def svg(body):
    return '<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d">%s</svg>' % (W, H, W, H, body)

def chevrons(x, y, n=2, w=70, h=34, gap=30, color=BRASS):
    out = []
    for i in range(n):
        yy = y + i * gap
        out.append(P([(x, yy + h * 0.55), (x + w / 2, yy), (x + w, yy + h * 0.55), (x + w, yy + h), (x + w / 2, yy + h * 0.45), (x, yy + h)], color))
    return "".join(out)

# ── Runner: upright like the others, a raised stopwatch, a scarf in the wind.
# Time is almost up: the stopwatch and the large dial behind her have run
# down to the last twelfth.
def runner():
    cx, cy, r = 490, 226, 43
    gone = 330                                   # degrees of the dial run down
    b = [light_rays(cx, cy, 16, 0.12), light_glow(cx, cy, 240)]
    # the large dial: 60 ticks, and a red band for the time already gone
    R = 178
    for i in range(60):
        hour = i % 5 == 0
        (x0, y0), (x1, y1) = at(cx, cy, R - (22 if hour else 11), i * 6), at(cx, cy, R, i * 6)
        b.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-opacity="%g" stroke-width="%g"/>'
                 % (x0, y0, x1, y1, INK, 0.8 if hour else 0.45, 5 if hour else 2.5))
    b.append('<path d="%s" fill="none" stroke="%s" stroke-width="12"/>' % (arc(cx, cy, R + 14, 0, gone), RED))
    (x0, y0), (x1, y1) = at(cx, cy, R - 30, 0), at(cx, cy, R + 30, 0)
    b.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="6"/>' % (x0, y0, x1, y1, INK))
    # speed streaks behind
    for y, x1, h in [(232, 170, 12), (268, 128, 9), (304, 182, 14), (342, 120, 9), (372, 150, 11)]:
        b.append(P([(0, y), (x1, y), (x1 - 14, y + h), (0, y + h)], RED_DD))
    g = []
    # scarf streaming back (behind the body)
    g.append(P([(250, 430), (60, 392), (90, 414), (10, 424), (76, 446), (30, 468), (240, 476)], SCARF))
    g.append(P([(250, 430), (60, 392), (90, 414), (250, 450)], SCARF_D))
    # body: a coat, the same stance as the Scout
    g.append(P([(40, 720), (95, 560), (180, 485), (300, 462), (420, 485), (500, 560), (560, 720)], INK))
    # raised arm to the watch
    g.append(P([(405, 505), (432, 380), (460, 290), (500, 296), (478, 400), (455, 515)], INK))
    g.append(P([(456, 286), (504, 282), (508, 312), (462, 318)], INK3))   # glove
    # hood
    g.append(P([(300, 110), (220, 170), (196, 270), (208, 390), (250, 460), (352, 460), (398, 390), (408, 270), (380, 168)], INK))
    g.append(P([(380, 168), (408, 270), (398, 390), (384, 400), (386, 272)], INK3))
    # face opening
    g.append(P([(276, 210), (240, 268), (252, 372), (292, 414), (352, 400), (382, 330), (372, 238), (326, 200)], INK2))
    # face planes, looking ahead
    g.append(P([(310, 270), (370, 272), (364, 338), (330, 392), (308, 372), (320, 318)], BONE))
    g.append(P([(310, 270), (320, 318), (308, 372), (292, 360), (292, 300)], BONE2))
    g.append(P([(308, 372), (330, 392), (314, 404), (292, 396)], BONE3))
    g.append(P([(262, 285), (292, 290), (290, 360), (266, 348)], SOOT))
    # eyes
    g.append(P([(272, 262), (298, 258), (298, 266), (272, 270)], BRASS))
    g.append(P([(322, 258), (358, 254), (356, 263), (322, 267)], BRASS))
    # collar
    g.append(P([(232, 450), (350, 450), (384, 490), (300, 520), (244, 500)], RED_DD))
    # strap
    g.append(P([(150, 720), (400, 500), (428, 522), (210, 720)], BONE))
    # double arrow insignia (pointing ahead)
    for dx in (0, 34):
        x = 236 + dx
        g.append(P([(x, 560), (x + 30, 590), (x, 620), (x + 14, 620), (x + 44, 590), (x + 14, 560)], BRASS))
    b.append("".join(g))
    # stopwatch in the raised hand: crown, two buttons, a red sector for the time gone
    o = r + 9
    b.append('<rect x="%g" y="%g" width="32" height="9" fill="%s"/>' % (cx - 16, cy - o - 24, INK))
    b.append('<rect x="%g" y="%g" width="12" height="18" fill="%s"/>' % (cx - 6, cy - o - 16, INK))
    for a in (-42, 42):
        x, y = at(cx, cy, o + 4, a)
        b.append('<rect x="%.1f" y="%.1f" width="12" height="10" fill="%s" transform="rotate(%d %.1f %.1f)"/>' % (x - 6, y - 5, INK, a, x, y))
    b.append('<circle cx="%g" cy="%g" r="%g" fill="%s"/>' % (cx, cy, o, INK))
    b.append('<circle cx="%g" cy="%g" r="%g" fill="%s"/>' % (cx, cy, r, "#FBEFC8"))
    (x0, y0), (x1, y1) = at(cx, cy, r - 6, 0), at(cx, cy, r - 6, gone)
    b.append('<path d="M%g %g L%.1f %.1f A%g %g 0 1 1 %.1f %.1f Z" fill="%s"/>' % (cx, cy, x0, y0, r - 6, r - 6, x1, y1, RED))
    for i in range(12):
        (x0, y0), (x1, y1) = at(cx, cy, r - 6, i * 30), at(cx, cy, r - 1, i * 30)
        b.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="3"/>' % (x0, y0, x1, y1, INK))
    x1, y1 = at(cx, cy, r - 4, gone)
    b.append('<line x1="%g" y1="%g" x2="%.1f" y2="%.1f" stroke="%s" stroke-width="5" stroke-linecap="round"/>' % (cx, cy, x1, y1, INK))
    b.append('<circle cx="%g" cy="%g" r="6" fill="%s"/>' % (cx, cy, INK))
    # it rings: short arcs on both sides
    for a0, a1 in ((-62, -28), (28, 62)):
        for rr, w in ((o + 16, 5), (o + 28, 4)):
            b.append('<path d="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (arc(cx, cy, rr, a0, a1), INK, w))
    return svg("".join(b))

# ── Killer: crested helm with a T-visor, a raised sword ───────────────────────
def killer():
    b = [rays(455, 120, 18, 0.05), glow(455, 130, 220)]
    g = []
    # cape behind
    g.append(P([(90, 720), (150, 470), (450, 470), (520, 720)], SCARF_D))
    # body with pauldrons
    g.append(P([(40, 720), (90, 560), (170, 480), (300, 455), (430, 480), (505, 560), (560, 720)], INK))
    g.append(P([(90, 560), (130, 470), (235, 450), (215, 540)], INK3))           # left pauldron
    g.append(P([(130, 470), (235, 450), (238, 466), (140, 486)], BONE3))          # its edge
    g.append(P([(505, 560), (470, 470), (365, 450), (385, 540)], SOOT))           # right pauldron
    g.append(P([(470, 470), (365, 450), (362, 466), (460, 486)], BONE2))
    # sword arm, raised
    g.append(P([(400, 500), (420, 380), (436, 300), (474, 306), (466, 400), (452, 510)], INK))
    # sword: blade up, guard, grip
    g.append(P([(447, 290), (463, 290), (466, 80), (455, 52), (444, 80)], BONE))
    g.append(P([(455, 52), (466, 80), (463, 290), (455, 290)], "#FFF7E2"))
    g.append(P([(412, 290), (498, 290), (498, 304), (412, 304)], BRASS))
    g.append(P([(447, 304), (463, 304), (463, 330), (447, 330)], INK3))
    g.append(P([(436, 300), (476, 296), (480, 330), (440, 334)], INK))          # fist
    # helm
    g.append(P([(300, 150), (215, 195), (192, 300), (205, 420), (250, 462), (350, 462), (395, 420), (408, 300), (385, 195)], INK))
    g.append(P([(385, 195), (408, 300), (395, 420), (372, 436), (382, 300)], BONE3))   # lit side
    g.append(P([(300, 150), (385, 195), (382, 300), (300, 300)], SOOT))
    # crest
    g.append(P([(286, 152), (300, 60), (314, 152)], RED_DD))
    g.append(P([(300, 60), (340, 90), (314, 152)], SCARF))
    g.append(P([(300, 60), (260, 92), (286, 152)], SCARF_D))
    # T visor slit with brass eyes
    g.append(P([(232, 292), (370, 292), (370, 320), (314, 320), (314, 410), (288, 410), (288, 320), (232, 320)], INK2))
    g.append(P([(244, 298), (284, 298), (284, 310), (244, 310)], BRASS))
    g.append(P([(318, 298), (360, 298), (360, 310), (318, 310)], BRASS))
    # cheek plate highlight
    g.append(P([(314, 330), (372, 330), (360, 410), (320, 430)], BONE2))
    g.append(P([(340, 330), (372, 330), (360, 410), (348, 420)], BONE))
    # strap and chevrons
    g.append(P([(150, 720), (390, 500), (420, 520), (210, 720)], BONE))
    g.append(chevrons(230, 560, 3, 64, 30, 26))
    b.append("".join(g))
    return svg("".join(b))

# ── Hunter: wide-brim hat, raises a glowing gem, satchel strap ────────────────
def hunter():
    b = [rays(470, 220, 16, 0.2), glow(468, 222, 210)]
    g = []
    # body
    g.append(P([(40, 720), (95, 560), (180, 485), (300, 460), (420, 485), (500, 560), (560, 720)], INK))
    # raised arm to the gem
    g.append(P([(405, 505), (430, 380), (446, 290), (486, 296), (474, 400), (455, 515)], INK))
    g.append(P([(440, 292), (490, 288), (494, 318), (446, 324)], INK3))
    # gem: a cut stone
    cx, cy = 468, 222
    gem_top = [(cx - 44, cy - 6), (cx - 26, cy - 34), (cx + 26, cy - 34), (cx + 44, cy - 6)]
    g.append(P(gem_top + [(cx, cy + 56)], "#F7C85A"))
    g.append(P([(cx - 44, cy - 6), (cx - 26, cy - 34), (cx - 8, cy - 6)], "#FFE9A8"))
    g.append(P([(cx - 8, cy - 6), (cx - 26, cy - 34), (cx + 26, cy - 34), (cx + 8, cy - 6)], "#FFF6D6"))
    g.append(P([(cx + 8, cy - 6), (cx + 26, cy - 34), (cx + 44, cy - 6)], "#F3B84A"))
    g.append(P([(cx - 44, cy - 6), (cx - 8, cy - 6), (cx, cy + 56)], BRASS))
    g.append(P([(cx + 8, cy - 6), (cx + 44, cy - 6), (cx, cy + 56)], BRASS_D))
    g.append(P([(cx - 8, cy - 6), (cx + 8, cy - 6), (cx, cy + 56)], "#E9A93E"))
    # hood/collar under the hat
    g.append(P([(215, 300), (195, 420), (235, 475), (370, 475), (405, 420), (390, 300)], INK))
    # face
    g.append(P([(250, 270), (238, 360), (270, 420), (330, 428), (370, 380), (372, 280)], INK2))
    g.append(P([(306, 300), (366, 300), (360, 372), (330, 410), (306, 392), (316, 340)], BONE))
    g.append(P([(306, 300), (316, 340), (306, 392), (290, 384), (290, 320)], BONE2))
    g.append(P([(306, 392), (330, 410), (312, 424), (292, 414)], BONE3))
    g.append(P([(258, 300), (288, 304), (288, 380), (262, 366)], SOOT))
    # eyes in the hat's shadow
    g.append(P([(266, 292), (294, 288), (294, 297), (266, 301)], BRASS))
    g.append(P([(318, 288), (356, 284), (355, 293), (318, 297)], BRASS))
    # hat: crown and wide brim
    g.append(P([(232, 270), (248, 170), (300, 150), (362, 168), (372, 270)], INK))
    g.append(P([(300, 150), (362, 168), (372, 270), (340, 270), (330, 172)], SOOT))
    g.append(P([(238, 236), (370, 236), (372, 262), (234, 262)], RED_DD))        # band
    g.append(P([(130, 288), (230, 256), (380, 256), (470, 276), (470, 290), (380, 282), (230, 282), (140, 300)], INK))
    g.append(P([(380, 256), (470, 276), (470, 290), (380, 282)], INK3))
    # neckerchief
    g.append(P([(245, 455), (360, 455), (330, 505), (300, 520), (270, 505)], RED_DD))
    # satchel strap and a brass coin
    g.append(P([(470, 720), (230, 480), (200, 500), (410, 720)], BONE))
    g.append('<circle cx="285" cy="600" r="34" fill="%s"/><circle cx="285" cy="600" r="24" fill="none" stroke="%s" stroke-width="6"/>' % (BRASS, BRASS_D))
    b.append("".join(g))
    return svg("".join(b))

for name, f in [("runner", runner), ("killer", killer), ("hunter", hunter)]:
    open("agent-%s.svg" % name, "w").write(f())
print("ok")
