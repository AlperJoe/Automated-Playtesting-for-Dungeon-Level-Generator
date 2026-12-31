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

# ── One pose for every player ─────────────────────────────────────────────────
# The tool mixes the portraits of the reference players by laying them over
# each other (BlendFace), so every player stands in exactly the same pose:
# the same coat, the same hood and face, the same raised right hand, the same
# strap, and the same sunburst centred on the thing held up. Only these change:
#   - the ground: red for the high end of a scale (killer, hunter), light for
#     the low end (coward, runner), a neutral grey for the regular player;
#   - what the head wears: a helm (killer), a wide hat (hunter), a mask
#     (coward), a scarf in the wind (runner), the bare hood (regular);
#   - the thing in the raised hand: a sword, a gem, a potion, a stopwatch, a key;
#   - the badge on the chest.
# So a mix of two players reads as one person whose gear fades between them.

HX, HY = 468, 222                      # the thing held up; the sunburst's centre
NEUTRAL, NEUTRAL_D = "#BDB4A4", "#ACA290"
TEAL, TEAL_D = "#3FA592", "#2C7D6E"    # the fight scale's low end (the coward)

def neutral_ground():
    out = rays(HX, HY, 16, 0.12).replace('fill="%s"' % RED_D, 'fill="%s"' % NEUTRAL_D)
    out = out.replace('fill="%s"' % RED, 'fill="%s"' % NEUTRAL, 1)
    return out + ('<radialGradient id="ng" cx="%g" cy="%g" r="230" gradientUnits="userSpaceOnUse">'
                  '<stop offset="0" stop-color="#F4EEE2"/><stop offset="0.35" stop-color="#E2DACB" stop-opacity="0.8"/>'
                  '<stop offset="1" stop-color="#E2DACB" stop-opacity="0"/></radialGradient>'
                  '<rect width="%d" height="%d" fill="url(#ng)"/>') % (HX, HY, W, H)

def ground(kind):
    if kind == "red":
        return rays(HX, HY, 16, 0.12) + glow(HX, HY, 210)
    if kind == "light":
        return light_rays(HX, HY, 16, 0.12) + light_glow(HX, HY, 240)
    return neutral_ground()

def coat():
    return "".join([
        P([(40, 720), (95, 560), (180, 485), (300, 460), (420, 485), (500, 560), (560, 720)], INK),   # body
        P([(405, 505), (430, 380), (446, 290), (486, 296), (474, 400), (455, 515)], INK),             # raised arm
    ])

def glove():
    return P([(440, 292), (490, 288), (494, 318), (446, 324)], INK3)

def hood():
    return "".join([
        P([(300, 110), (220, 170), (196, 270), (208, 390), (250, 460), (352, 460), (398, 390), (408, 270), (380, 168)], INK),
        P([(380, 168), (408, 270), (398, 390), (384, 400), (386, 272)], INK3),
    ])

def face():
    return "".join([
        P([(276, 210), (240, 268), (252, 372), (292, 414), (352, 400), (382, 330), (372, 238), (326, 200)], INK2),  # opening
        P([(310, 270), (370, 272), (364, 338), (330, 392), (308, 372), (320, 318)], BONE),
        P([(310, 270), (320, 318), (308, 372), (292, 360), (292, 300)], BONE2),
        P([(308, 372), (330, 392), (314, 404), (292, 396)], BONE3),
        P([(262, 285), (292, 290), (290, 360), (266, 348)], SOOT),
    ])

def eyes():
    return (P([(272, 262), (298, 258), (298, 266), (272, 270)], BRASS) +
            P([(322, 258), (358, 254), (356, 263), (322, 267)], BRASS))

def collar(color=RED_DD):
    return P([(232, 450), (350, 450), (384, 490), (300, 520), (244, 500)], color)

def strap():
    return P([(150, 720), (400, 500), (428, 522), (210, 720)], BONE)

def figure(head_over="", face_over="", item="", badge="", collar_color=RED_DD, behind=""):
    """The shared figure. `behind` is drawn before the coat, `head_over` over
    the hood, `face_over` over the face, `item` in the raised hand."""
    return "".join([behind, coat(), hood(), face(), eyes(), face_over, head_over,
                    collar(collar_color), strap(), badge, item, glove()])

def svg_of(kind, body):
    return svg(ground(kind) + body)

# Badges, all on the chest at the same place.
def badge_chevrons(n):
    return chevrons(236, 556, n, 64, 30, 26)

def badge_arrows():
    out = []
    for dx in (0, 34):
        x = 238 + dx
        out.append(P([(x, 560), (x + 30, 590), (x, 620), (x + 14, 620), (x + 44, 590), (x + 14, 560)], BRASS))
    return "".join(out)

def badge_coin():
    return ('<circle cx="270" cy="592" r="34" fill="%s"/><circle cx="270" cy="592" r="24" fill="none" stroke="%s" stroke-width="6"/>'
            % (BRASS, BRASS_D))

def badge_shield():
    return P([(240, 562), (300, 562), (300, 600), (270, 628), (240, 600)], BRASS) + \
           P([(250, 572), (290, 572), (290, 598), (270, 616), (250, 598)], TEAL_D)

# Things held up, all centred on (HX, HY) above the glove.
def sword():
    return "".join([
        P([(460, 282), (476, 282), (479, 76), (468, 46), (457, 76)], BONE),
        P([(468, 46), (479, 76), (476, 282), (468, 282)], "#FFF7E2"),
        P([(424, 276), (512, 276), (512, 290), (424, 290)], BRASS),          # guard
    ])

def gem():
    cx, cy = HX, HY
    return "".join([
        P([(cx - 44, cy - 6), (cx - 26, cy - 34), (cx + 26, cy - 34), (cx + 44, cy - 6), (cx, cy + 56)], "#F7C85A"),
        P([(cx - 44, cy - 6), (cx - 26, cy - 34), (cx - 8, cy - 6)], "#FFE9A8"),
        P([(cx - 8, cy - 6), (cx - 26, cy - 34), (cx + 26, cy - 34), (cx + 8, cy - 6)], "#FFF6D6"),
        P([(cx + 8, cy - 6), (cx + 26, cy - 34), (cx + 44, cy - 6)], "#F3B84A"),
        P([(cx - 44, cy - 6), (cx - 8, cy - 6), (cx, cy + 56)], BRASS),
        P([(cx + 8, cy - 6), (cx + 44, cy - 6), (cx, cy + 56)], BRASS_D),
        P([(cx - 8, cy - 6), (cx + 8, cy - 6), (cx, cy + 56)], "#E9A93E"),
    ])

def potion():
    cx, cy = HX, HY + 10
    return "".join([
        '<rect x="%g" y="%g" width="20" height="14" fill="%s"/>' % (cx - 10, cy - 78, BRASS_D),           # cork
        P([(cx - 14, cy - 64), (cx + 14, cy - 64), (cx + 14, cy - 34), (cx - 14, cy - 34)], INK),          # neck
        '<circle cx="%g" cy="%g" r="46" fill="%s"/>' % (cx, cy + 6, INK),                                  # bottle
        '<circle cx="%g" cy="%g" r="38" fill="#CFEFF0"/>' % (cx, cy + 6),                                  # glass
        '<path d="M%g %g A38 38 0 0 0 %g %g Z" fill="%s"/>' % (cx - 37, cy + 14, cx + 37, cy + 14, TEAL),   # what is left
        P([(cx - 22, cy - 14), (cx - 12, cy - 22), (cx - 6, cy - 4), (cx - 16, cy + 2)], "#FFFFFF", 'fill-opacity="0.8"'),
    ])

def stopwatch(gone=330):
    cx, cy, r = HX, HY, 43
    o = r + 9
    b = ['<rect x="%g" y="%g" width="32" height="9" fill="%s"/>' % (cx - 16, cy - o - 24, INK),
         '<rect x="%g" y="%g" width="12" height="18" fill="%s"/>' % (cx - 6, cy - o - 16, INK)]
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
    for a0, a1 in ((-62, -28), (28, 62)):
        for rr, w in ((o + 16, 5), (o + 28, 4)):
            b.append('<path d="%s" fill="none" stroke="%s" stroke-width="%d" stroke-linecap="round"/>' % (arc(cx, cy, rr, a0, a1), INK, w))
    return "".join(b)

def key():
    cx, cy = HX, HY
    return "".join([
        '<circle cx="%g" cy="%g" r="30" fill="%s"/>' % (cx, cy - 20, BRASS),          # bow
        '<circle cx="%g" cy="%g" r="13" fill="%s"/>' % (cx, cy - 20, NEUTRAL_D),
        P([(cx - 7, cy + 6), (cx + 7, cy + 6), (cx + 7, cy + 70), (cx - 7, cy + 70)], BRASS),   # shaft into the hand
        P([(cx + 7, cy + 26), (cx + 26, cy + 26), (cx + 26, cy + 36), (cx + 7, cy + 36)], BRASS_D),   # bits
        P([(cx + 7, cy + 44), (cx + 20, cy + 44), (cx + 20, cy + 54), (cx + 7, cy + 54)], BRASS_D),
    ])

# What the head wears.
def helm():
    return "".join([
        P([(300, 110), (220, 170), (196, 270), (208, 390), (250, 460), (352, 460), (398, 390), (408, 270), (380, 168)], INK),
        P([(300, 110), (380, 168), (386, 250), (300, 250)], SOOT),                                    # top plate, lit
        P([(380, 168), (408, 270), (398, 390), (384, 400), (386, 272)], BONE3),                       # lit side
        P([(286, 114), (300, 30), (314, 114)], RED_DD),                                               # crest
        P([(300, 30), (340, 62), (314, 114)], SCARF),
        P([(300, 30), (260, 64), (286, 114)], SCARF_D),
        # T visor over the shared eyes
        P([(232, 252), (370, 248), (370, 276), (314, 278), (314, 400), (288, 400), (288, 280), (232, 282)], INK2),
        P([(272, 262), (298, 258), (298, 266), (272, 270)], BRASS),
        P([(322, 258), (358, 254), (356, 263), (322, 267)], BRASS),
        P([(318, 290), (372, 290), (360, 392), (320, 410)], BONE2),                                   # cheek plate
        P([(342, 290), (372, 290), (360, 392), (348, 400)], BONE),
    ])

def wide_hat():
    return "".join([
        P([(236, 206), (250, 122), (300, 104), (360, 118), (372, 206)], INK),                         # crown
        P([(300, 104), (360, 118), (372, 206), (342, 206), (332, 124)], SOOT),
        P([(240, 180), (368, 180), (370, 204), (238, 204)], RED_DD),                                  # band
        P([(128, 236), (232, 202), (378, 202), (424, 214), (424, 228), (378, 224), (232, 226), (138, 252)], INK),   # brim
        P([(378, 202), (424, 214), (424, 228), (378, 224)], INK3),
    ])

def mask():
    # a cloth pulled up over the mouth and nose: the coward hides
    return (P([(246, 296), (382, 290), (376, 338), (346, 396), (294, 412), (254, 370)], TEAL_D) +
            P([(318, 292), (382, 290), (376, 338), (346, 396), (322, 402)], TEAL))

def wind_scarf():
    return (P([(250, 430), (60, 392), (90, 414), (10, 424), (76, 446), (30, 468), (240, 476)], SCARF) +
            P([(250, 430), (60, 392), (90, 414), (250, 450)], SCARF_D))

def streaks():
    return "".join(P([(0, y), (x1, y), (x1 - 14, y + h), (0, y + h)], RED_DD)
                   for y, x1, h in [(232, 150, 12), (268, 118, 9), (304, 160, 14), (342, 110, 9), (372, 140, 11)])

def dial(gone=330):
    b = []
    R = 178
    for i in range(60):
        hour = i % 5 == 0
        (x0, y0), (x1, y1) = at(HX, HY, R - (22 if hour else 11), i * 6), at(HX, HY, R, i * 6)
        b.append('<line x1="%.1f" y1="%.1f" x2="%.1f" y2="%.1f" stroke="%s" stroke-opacity="%g" stroke-width="%g"/>'
                 % (x0, y0, x1, y1, INK, 0.8 if hour else 0.45, 5 if hour else 2.5))
    b.append('<path d="%s" fill="none" stroke="%s" stroke-width="12"/>' % (arc(HX, HY, R + 14, 0, gone), RED))
    return "".join(b)

# ── The five players ──────────────────────────────────────────────────────────

def regular():
    return svg_of("neutral", figure(item=key(), badge=badge_chevrons(1)))

def coward():
    return svg_of("light", figure(face_over=mask(), item=potion(), badge=badge_shield(), collar_color=TEAL_D))

def killer():
    cape = P([(90, 720), (150, 470), (450, 470), (520, 720)], SCARF_D)
    return svg_of("red", figure(head_over=helm(), item=sword(), badge=badge_chevrons(3), behind=cape))

def runner():
    return svg(ground("light") + dial() + streaks() +
               figure(item=stopwatch(), badge=badge_arrows(), behind=wind_scarf()))

def hunter():
    return svg_of("red", figure(head_over=wide_hat(), item=gem(), badge=badge_coin()))

PLAYERS = [("regular", regular), ("coward", coward), ("killer", killer), ("runner", runner), ("hunter", hunter)]

for name, f in PLAYERS:
    open("agent-%s.svg" % name, "w").write(f())
print("ok")
