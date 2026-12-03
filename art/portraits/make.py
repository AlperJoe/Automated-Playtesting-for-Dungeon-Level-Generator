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

def svg(body):
    return '<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d">%s</svg>' % (W, H, W, H, body)

def chevrons(x, y, n=2, w=70, h=34, gap=30, color=BRASS):
    out = []
    for i in range(n):
        yy = y + i * gap
        out.append(P([(x, yy + h * 0.55), (x + w / 2, yy), (x + w, yy + h * 0.55), (x + w, yy + h), (x + w / 2, yy + h * 0.45), (x, yy + h)], color))
    return "".join(out)

# ── Runner: leans forward, scarf streaming back, a raised stopwatch ──────────
def runner():
    b = [rays(537, 262, 16, 0.12), glow(537, 262, 230)]
    # speed streaks behind
    for y, x0, x1 in [(250, 0, 150), (300, 0, 110), (350, 0, 170)]:
        b.append(P([(x0, y), (x1, y), (x1 - 18, y + 14), (x0, y + 14)], RED_DD))
    g = []
    # scarf streaming back (behind the body)
    g.append(P([(250, 330), (40, 300), (70, 322), (0, 330), (60, 352), (20, 372), (240, 388)], SCARF))
    g.append(P([(250, 330), (40, 300), (70, 322), (250, 352)], SCARF_D))
    # body: coat leaning forward
    g.append(P([(150, 720), (190, 520), (250, 430), (330, 410), (420, 450), (470, 560), (520, 720)], INK))
    # raised forward arm to the watch
    g.append(P([(380, 440), (430, 360), (452, 290), (488, 300), (470, 380), (430, 470)], INK))
    g.append(P([(448, 300), (492, 290), (500, 318), (458, 328)], INK3))   # glove
    # hood (leaning)
    g.append(P([(300, 120), (230, 175), (205, 270), (220, 380), (262, 440), (360, 440), (410, 370), (420, 255), (380, 160)], INK))
    g.append(P([(380, 160), (420, 255), (410, 370), (396, 380), (398, 262)], INK3))
    # face opening
    g.append(P([(285, 215), (250, 270), (262, 372), (300, 412), (360, 398), (392, 330), (380, 240), (335, 205)], INK2))
    # face planes, looking right
    g.append(P([(318, 272), (378, 274), (372, 340), (338, 392), (316, 372), (328, 318)], BONE))
    g.append(P([(318, 272), (328, 318), (316, 372), (300, 360), (300, 300)], BONE2))
    g.append(P([(316, 372), (338, 392), (322, 404), (300, 396)], BONE3))
    g.append(P([(270, 285), (300, 290), (298, 360), (274, 348)], SOOT))
    # eyes
    g.append(P([(282, 262), (306, 258), (306, 266), (282, 270)], BRASS))
    g.append(P([(330, 258), (366, 254), (364, 263), (330, 267)], BRASS))
    # collar
    g.append(P([(240, 430), (350, 430), (380, 470), (300, 500), (250, 480)], RED_DD))
    # strap
    g.append(P([(190, 720), (420, 470), (448, 494), (250, 720)], BONE))
    # double arrow insignia (pointing forward)
    for dx in (0, 34):
        x = 300 + dx
        g.append(P([(x, 560), (x + 30, 590), (x, 620), (x + 14, 620), (x + 44, 590), (x + 14, 560)], BRASS))
    # stopwatch in the raised hand (turns with the body)
    cx, cy, r = 472, 236, 42
    b.append('<rect x="%g" y="%g" width="16" height="16" fill="%s"/>' % (cx - 8, cy - r - 20, INK))
    b.append('<rect x="%g" y="%g" width="30" height="8" fill="%s"/>' % (cx - 15, cy - r - 28, INK))
    b.append('<circle cx="%g" cy="%g" r="%g" fill="%s"/>' % (cx, cy, r + 8, INK))
    b.append('<circle cx="%g" cy="%g" r="%g" fill="%s"/>' % (cx, cy, r, "#FBEFC8"))
    b.append('<circle cx="%g" cy="%g" r="%g" fill="none" stroke="%s" stroke-width="5"/>' % (cx, cy, r - 9, BRASS))
    b.append(P([(cx - 3, cy), (cx + 3, cy), (cx + 2, cy - 32), (cx - 2, cy - 32)], INK))
    b.append(P([(cx, cy - 3), (cx, cy + 3), (cx + 24, cy + 14), (cx + 26, cy + 10)], RED_DD))
    b.append('<circle cx="%g" cy="%g" r="5" fill="%s"/>' % (cx, cy, INK))
    g.extend(b[5:])
    del b[5:]
    b.append('<g transform="rotate(8 330 720)">%s</g>' % "".join(g))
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
