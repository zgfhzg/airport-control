"""Regenerate the original airport textures using Pillow."""
from pathlib import Path
from random import Random
from math import sin, cos, pi
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / "Assets/AirportFlow/Resources/AirportFlow"
rng = Random(421)
W, H = 1500, 900
land = Image.new("RGBA", (W, H), "#bbb9a2")
d = ImageDraw.Draw(land)
for y in range(H):
    t = y / H
    d.line((0, y, W, y), fill=(int(199-20*t), int(196-17*t), int(173-15*t), 255))

font_path = ROOT / "Typography/OpenSans-Bold.ttf"
def lettering(draw, at, text, size, fill):
    draw.text(at, text, fill=fill, font=ImageFont.truetype(str(font_path), size), anchor="mm")

def route(points, width, fill):
    d.line(points, fill=fill, width=width, joint="curve")
    r = width // 2
    for x, y in (points[0], points[-1]):
        d.ellipse((x-r, y-r, x+r, y+r), fill=fill)

coast = [(1500, 72), (1471, 97), (1435, 141), (1417, 195), (1420, 245), (1445, 285),
         (1455, 341), (1438, 403), (1392, 449), (1364, 489), (1370, 565), (1394, 625),
         (1370, 692), (1321, 735), (1235, 753), (1171, 752), (1094, 782), (1067, 826),
         (1039, 900), (1500, 900)]
water = Image.new("L", (W, H))
ImageDraw.Draw(water).polygon(coast, fill=255)
sea = Image.new("RGBA", (W, H))
sea_ink = ImageDraw.Draw(sea)
for y in range(H):
    sea_ink.line((0, y, W, y), fill=(115-y//28, 154-y//36, 177-y//46, 255))
land.paste(sea, (0, 0), water)
route(coast[:-1], 30, "#d1c5a6")
route(coast[:-1], 5, "#e1d6bb")
for _ in range(1000):
    x, y = rng.randrange(W), rng.randrange(H)
    width = rng.randrange(5, 21)
    if water.getpixel((x, y)) > 0 and x + width < W and water.getpixel((x + width, y)):
        if land.getpixel((x, y))[:3] == sea.getpixel((x, y))[:3]:
            d.line((x, y, x + width, y), fill=rng.choice(("#8faebf", "#869faf", "#7999ae")))

# Low scrub and mown strips follow the perimeter. Operational pavement is
# painted afterward so that landscaping never masquerades as taxi edges.
for box in ((129, 119, 1388, 359), (225, 343, 1328, 684), (99, 639, 1020, 809)):
    d.rounded_rectangle(box, radius=38, fill="#a9ac8c", outline="#b7b79c", width=3)
for y in range(146, 338, 14):
    d.line((160, y, 1360, y), fill="#b2b395", width=1)
for y in range(713, 794, 11):
    d.line((140, y, 1040, y), fill="#aeb195", width=1)

# Broad apron with staggered concrete pours, joints and restrained wear.
apron = [(296, 352), (410, 333), (1186, 333), (1251, 366), (1265, 526),
         (1190, 602), (1043, 615), (1001, 728), (484, 755), (442, 710),
         (436, 608), (296, 570), (262, 496), (262, 402)]
apron_mask = Image.new("L", (W, H))
ImageDraw.Draw(apron_mask).polygon(apron, fill=255)
concrete = Image.new("RGBA", (W, H), "#a9aba8")
c = ImageDraw.Draw(concrete)
for y in range(324, 763, 46):
    for x in range(198 + (y // 46 % 2) * 37, 1320, 74):
        shade = rng.randint(-8, 9)
        c.rectangle((x, y, x+73, y+45), fill=(165+shade, 170+shade, 170+shade, 255))
        c.line((x, y+45, x+73, y+45), fill="#909797")
        c.line((x+73, y, x+73, y+45), fill="#959c9b")
        c.line((x, y+1, x+71, y+1), fill="#b1b5b2")
for _ in range(4400):
    x, y = rng.randrange(255, 1285), rng.randrange(332, 756)
    c.point((x, y), fill=rng.choice(("#9da4a3", "#b2b6b2", "#a3a8a7", "#a6aaaa")))
land.paste(concrete, (0, 0), apron_mask)
d.line(apron + [apron[0]], fill="#d6d0b9", width=5, joint="curve")

# Landside road and parking have white road markings. Airside guidance is
# exclusively drawn by the dynamic taxiway and stand sprites.
road = [(-20, 754), (112, 754), (183, 803), (677, 803), (736, 778), (1055, 778), (1082, 758)]
route(road, 32, "#b7ae9c")
route(road, 25, "#676e71")
for a, b in zip(road, road[1:]):
    x0, y0 = a
    dx, dy = b[0]-x0, b[1]-y0
    length = (dx*dx+dy*dy)**.5
    for i in range(4, int(length)-6, 24):
        j = min(i+10, length)
        d.line((x0+dx*i/length, y0+dy*i/length, x0+dx*j/length, y0+dy*j/length), fill="#ded9cb", width=2)

for start, end in ((240, 424), (800, 1041)):
    d.rounded_rectangle((start, 742, end, 770), radius=4, fill="#838889", outline="#c7c5b6", width=2)
    for x in range(start+9, end-8, 13):
        d.line((x, 746, x, 762), fill="#dadbd2", width=1)
        if rng.random() < .55:
            d.rounded_rectangle((x+2, 746, x+9, 758), radius=2,
                                fill=rng.choice(("#d4d7d2", "#586e80", "#886952", "#c8af86")))
            d.line((x+3, 750, x+8, 750), fill="#4c5961", width=1)

def tree(x, y, size):
    d.ellipse((x-size+6, y-size//3, x+size+11, y+size//2),
              fill="#95977d")
    d.ellipse((x-size, y-2*size, x+size, y+1),
              fill=rng.choice(("#7d8668", "#8b9273", "#949975", "#78846c")))
    d.arc((x-size+3, y-2*size+3, x+size-2, y-3), 105, 235,
          fill="#a2a58a", width=2)

for x, y, count in ((81, 337, 7), (282, 101, 6), (551, 104, 4), (1040, 115, 6),
                    (1300, 151, 5), (123, 541, 6), (135, 858, 6), (394, 870, 7),
                    (801, 856, 6), (1291, 703, 7), (1320, 589, 6)):
    for i in range(count):
        angle = i * 2.4
        tree(int(x+cos(angle)*(8+i*5)), int(y+sin(angle)*(10+i*5)), rng.randrange(7, 14))

# Terminal cladding, shadow and projecting glass concourse.
terminal = [(509, 636), (560, 611), (962, 611), (1008, 634), (1008, 713),
            (977, 734), (545, 734), (509, 711)]
d.polygon([(x+11, y+13) for x, y in terminal], fill="#828a8b")
d.polygon(terminal, fill="#cdd1d0", outline="#eef0e7", width=3)
d.polygon([(508, 657), (544, 629), (974, 629), (1007, 654), (989, 671),
           (969, 650), (554, 650), (530, 676)], fill="#526f85", outline="#728b9b", width=3)
for x in range(554, 970, 20):
    d.line((x, 632, x, 648), fill="#a9bcc7", width=2)
    if x % 40 < 20:
        d.line((x+5, 635, x+15, 635), fill="#809daf", width=2)
for x in range(563, 970, 47):
    d.line((x, 613, x, 627), fill="#b2b8bc")
    d.line((x, 676, x, 715), fill="#b6bdbe")
for x in (584, 635, 876, 927):
    d.rounded_rectangle((x+3, 671, x+27, 695), radius=3, fill="#a2a9ad")
    d.rounded_rectangle((x, 668, x+24, 691), radius=3, fill="#e0e2de", outline="#f0f0e8")
    d.line((x+4, 677, x+20, 677), fill="#9ca7ad", width=2)
    d.line((x+4, 681, x+20, 681), fill="#a9b0b1", width=1)
d.rounded_rectangle((680, 673, 855, 705), radius=4, fill="#e0e3de")
lettering(d, (769, 688), "TERMINAL A", 17, "#324958")
d.rounded_rectangle((555, 708, 970, 733), radius=4, fill="#9babb1", outline="#e0e5dc", width=2)
for x in range(568, 966, 15):
    d.line((x, 711, x, 730), fill="#586e7b", width=2)

# Control tower and a small service building sit away from taxi routing.
d.rounded_rectangle((348, 674, 465, 733), radius=5, fill="#8e9798", outline="#c7c7b9", width=2)
d.rounded_rectangle((355, 668, 458, 723), radius=5, fill="#bbbfc0", outline="#e6e5d8", width=3)
for x in range(365, 451, 16):
    d.line((x, 671, x, 720), fill="#979fa2")
d.ellipse((406, 645, 476, 678), fill="#8a9292")
d.polygon(((413, 662), (421, 619), (443, 619), (452, 662)), fill="#dddcd2", outline="#b8bcba", width=2)
d.ellipse((410, 609, 454, 634), fill="#55768d", outline="#d2d7d6", width=3)
d.ellipse((409, 601, 455, 621), fill="#d3d7d4", outline="#f5f1e7", width=2)
d.line((433, 609, 433, 581), fill="#68717a", width=3)
d.ellipse((431, 578, 435, 582), fill="#b67559")

# A few parked utility carts beside the terminal.
for x, y in ((482, 646), (482, 658), (1037, 648), (1050, 648), (1037, 663)):
    d.rounded_rectangle((x+2, y+2, x+12, y+9), radius=2, fill="#848c8d")
    d.rounded_rectangle((x, y, x+10, y+7), radius=2, fill=rng.choice(("#d4ab65", "#e5e4d9")))
    d.rectangle((x+6, y+1, x+8, y+5), fill="#627584")
land.save(ROOT/"Field.png", optimize=True)

runway = Image.new("RGBA", (1320, 100))
r = ImageDraw.Draw(runway)
r.rounded_rectangle((0, 4, 1319, 99), radius=7, fill="#777d7d")
r.rounded_rectangle((0, 1, 1319, 96), radius=7, fill="#a1a4a1")
r.rectangle((9, 9, 1310, 89), fill="#424b53")
r.line((11, 11, 1308, 11), fill="#657078", width=2)
for _ in range(2800):
    x, y = rng.randrange(12, 1308), rng.randrange(14, 85)
    shade = rng.randrange(-6, 9)
    r.point((x, y), fill=(66+shade, 75+shade, 83+shade, 255))
for center in (360, 960):
    for y in (43, 45, 54, 56):
        for _ in range(18):
            x = center + rng.randrange(-120, 120)
            r.line((x, y, x+rng.randrange(5, 50), y), fill="#374149")
for y in (16, 82):
    r.line((32, y, 1287, y), fill="#e9e4d6", width=2)
for x in range(238, 1094, 52):
    r.rectangle((x, 48, x+27, 50), fill="#f4eee2")
for x in (57, 1233):
    for y in range(23, 79, 8):
        r.rectangle((x, y, x+29, y+3), fill="#f0ece0")
for x in (159, 1138):
    for y in (29, 62):
        r.rectangle((x, y, x+23, y+6), fill="#f0ece0")
for x in (208, 1097):
    for y in (31, 65):
        r.rectangle((x, y, x+14, y+3), fill="#e7e3db")
for x in range(19, 1310, 37):
    for y in (5, 93):
        r.point((x, y), fill="#f5ecd6")
for x, number, angle in ((114, "09", -90), (1205, "27", 90)):
    digit = Image.new("RGBA", (51, 51))
    lettering(ImageDraw.Draw(digit), (25, 23), number, 29, "#f3eee5")
    runway.alpha_composite(digit.rotate(angle), (x - 25, 24))
runway.save(ROOT/"Runway.png", optimize=True)

auxiliary = runway.copy()
r = ImageDraw.Draw(auxiliary)
for x, number, angle in ((114, "09R", -90), (1205, "27L", 90)):
    r.rectangle((x-25, 20, x+25, 79), fill="#424b53")
    digit = Image.new("RGBA", (59, 59))
    lettering(ImageDraw.Draw(digit), (29, 29), number, 23, "#f3eee5")
    auxiliary.alpha_composite(digit.rotate(angle), (x-29, 20))
auxiliary.save(ROOT/"RunwayAux.png", optimize=True)

annex = Image.new("RGBA", (151, 84))
d = ImageDraw.Draw(annex)
d.rounded_rectangle((6, 11, 150, 82), radius=7, fill=(49, 61, 69, 127))
d.rounded_rectangle((1, 2, 143, 74), radius=7, fill="#d0d5d5", outline="#f2eee4", width=3)
d.rounded_rectangle((6, 22, 138, 43), radius=4, fill="#4e6c83", outline="#829baa", width=2)
for x in range(12, 133, 12):
    d.line((x, 24, x, 41), fill="#a7bbc6", width=2)
    d.line((x, 47, x, 69), fill="#adb6ba")
for x in (16, 109):
    d.rounded_rectangle((x, 51, x+18, 65), radius=2, fill="#eef1eb", outline="#a0acb2")
    d.line((x+3, 56, x+15, 56), fill="#a0acb2")
annex.save(ROOT/"TerminalAnnex.png", optimize=True)

def plane(name, kind):
    scale = 3
    sprite = Image.new("RGBA", (104*scale, 104*scale))
    p = ImageDraw.Draw(sprite)
    outline = "#5b6873"
    livery = ("#456a89", "#ac643e", "#5f547a")[kind]

    def poly(points, fill, border=None):
        p.polygon([(x*scale, y*scale) for x, y in points], fill=fill, outline=border, width=2)

    def line(points, color, width=1):
        p.line([(x*scale, y*scale) for x, y in points], fill=color, width=width*scale)

    tail_span = (13, 16, 17)[kind]
    poly([(32, 50), (16, 52-tail_span), (10, 53-tail_span), (17, 49), (17, 55),
          (10, 51+tail_span), (16, 52+tail_span), (32, 54)], "#e3e7e8", outline)
    leading = (64, 68, 70)[kind]
    tip = (28, 40, 46)[kind]
    sweep = (41, 32, 25)[kind]
    wings = [(leading, 49), (sweep+9, 52-tip), (sweep+4, 51-tip), (sweep, 53-tip),
             (48, 50), (48, 54), (sweep, 51+tip), (sweep+4, 53+tip),
             (sweep+9, 52+tip), (leading, 55)]
    poly(wings, "#e7e9e8", outline)
    for side in (-1, 1):
        line([(51, 52+side*5), (sweep+3, 52+side*(tip-3))], "#a0aeb5")
        line([(leading-1, 52+side*5), (sweep+8, 52+side*(tip-3))], "#f9f6ed")
        line([(sweep+3, 52+side*(tip-2)), (sweep+6, 52+side*(tip-3))], livery)

    engine_rows = ((40, 57), (35, 62), (32, 40, 57, 65))[kind]
    for y in engine_rows:
        outer = kind == 2 and y in (32, 65)
        x = 48 if outer else 57 if kind else 55
        length = (12, 17, 19)[kind] - (3 if outer else 0)
        p.rounded_rectangle((x*scale, y*scale, (x+length)*scale, (y+7)*scale),
                            radius=7, fill="#d5dce0", outline=outline, width=2)
        p.ellipse(((x+length-5)*scale, (y+1)*scale, (x+length-1)*scale, (y+6)*scale),
                  fill="#788792")
        line([(x+3, y+2), (x+length-5, y+2)], "#fcf9f1")

    width = (6, 7, 8)[kind]
    form = [(100, 52), (97, 48), (91, 52-width), (41, 52-width), (23, 48), (9, 51),
            (9, 53), (23, 56), (41, 52+width), (91, 52+width), (97, 56)]
    poly(form, "#faf7f1", outline)
    line([(27, 55), (41, 52+width-2), (86, 52+width-2), (95, 55)], "#bdc9d0")
    line([(38, 49), (86, 49)], "#ffffff")
    poly([(13, 52), (24, 48), (37, 47), (33, 51), (37, 56), (24, 55)], livery)
    poly([(89, 47), (94, 48), (96, 51), (91, 50)], "#263b4d")
    poly([(91, 54), (96, 53), (94, 56), (89, 57)], "#263b4d")
    for x in range(43, 87, 4):
        p.rectangle((x*scale, (53+width//3)*scale, x*scale+3, (53+width//3)*scale+2),
                    fill="#788a98")
    for x in (40, 83):
        p.rectangle((x*scale, (49-width//3)*scale, x*scale+5, (49-width//3)*scale+4),
                    outline="#aab6bc")
    sprite.resize((104, 104), Image.Resampling.LANCZOS).save(ROOT/name, optimize=True)

for name, kind in (("Aircraft.png", 0), ("AircraftMedium.png", 1), ("AircraftLarge.png", 2)):
    plane(name, kind)
with Image.open(ROOT/"AircraftMedium.png") as medium:
    shadow = Image.new("RGBA", medium.size, "#24323f")
    shadow.putalpha(medium.getchannel("A").filter(ImageFilter.GaussianBlur(3)).point(lambda a: a * .66))
    shadow.save(ROOT/"AircraftShadow.png", optimize=True)

for segment in range(17):
    arc=Image.new("RGBA",(176,176))
    draw=ImageDraw.Draw(arc)
    draw.ellipse((8,8,167,167),outline=(255,255,255,54),width=5)
    if segment:
        draw.arc((8,8,167,167),-90,-90+segment*22.5,fill="white",width=9)
    arc.resize((88,88),Image.Resampling.LANCZOS).save(ROOT/f"Progress{segment:02d}.png")
glyph_paths = {
    "Inspect": [[(10, 7), (31, 22), (22, 23), (18, 34), (10, 7)], [(23, 25), (31, 34)]],
    "Taxiway": [[(9, 35), (9, 24), (16, 17), (34, 17), (34, 9)],
                [(14, 28), (21, 21)], [(26, 13), (26, 21)]],
    "Gate": [[(8, 35), (8, 9), (29, 9), (29, 19)], [(8, 35), (16, 35)],
             [(14, 14), (22, 14)], [(16, 20), (24, 20), (35, 30), (31, 34), (20, 25), (16, 25), (16, 20)]],
    "Remove": [[(8, 13), (36, 13)], [(17, 13), (17, 8), (27, 8), (27, 13)],
               [(12, 13), (15, 35), (29, 35), (32, 13)], [(19, 19), (20, 29)], [(25, 19), (24, 29)]],
    "Pause": [[(16, 11), (16, 33)], [(28, 11), (28, 33)]],
    "Menu": [[(10, 13), (34, 13)], [(10, 22), (34, 22)], [(10, 31), (34, 31)]],
}
jet_glyph = [(22, 5), (24, 7), (24, 17), (37, 26), (37, 29), (24, 24), (24, 32),
             (30, 37), (30, 39), (22, 36), (14, 39), (14, 37), (20, 32),
             (20, 24), (7, 29), (7, 26), (20, 17), (20, 7)]
for name in (*glyph_paths, "Play", "Flight"):
    glyph = Image.new("RGBA", (176, 176))
    ink = ImageDraw.Draw(glyph)
    stroke_width = 16 if name == "Pause" else 12
    for path in glyph_paths.get(name, []):
        pixels = [(x*4, y*4) for x, y in path]
        ink.line(pixels, fill="white", width=stroke_width, joint="curve")
        radius = stroke_width // 2
        for x, y in (pixels[0], pixels[-1]):
            ink.ellipse((x-radius, y-radius, x+radius, y+radius), fill="white")
    if name == "Taxiway":
        for x, y in ((9,35), (34,9)):
            ink.ellipse((4*x-9,4*y-9,4*x+9,4*y+9),fill="white")
    if name in ("Flight", "Play"):
        polygon = jet_glyph if name == "Flight" else [(15, 9), (35, 22), (15, 35)]
        ink.polygon([(x*4, y*4) for x, y in polygon], fill="white")
    glyph.resize((44, 44), Image.Resampling.LANCZOS).save(ROOT/f"Icon{name}.png", optimize=True)
tile = Image.new("RGBA", (64, 22))
p = ImageDraw.Draw(tile)
p.rectangle((0, 0, 63, 21), fill="#8d9294")
p.rectangle((0, 2, 63, 19), fill="#656d74")
p.line((0, 3, 63, 3), fill="#899198")
p.line((0, 18, 63, 18), fill="#899198")
p.line((0, 10, 63, 10), fill="#4a4030", width=4)
p.line((0, 10, 63, 10), fill="#edc36a", width=2)
tile.save(ROOT/"Taxiway.png", optimize=True)
hold = Image.new("RGBA", (20, 12))
p = ImageDraw.Draw(hold)
for y in (2, 4):
    p.line((1, y, 18, y), fill="#f4ce73")
for y in (7, 9):
    for x in (1, 6, 11, 16):
        p.line((x, y, min(x+2, 18), y), fill="#f4ce73")
hold.save(ROOT/"RunwayHold.png", optimize=True)
gate = Image.new("RGBA", (57, 46))
p = ImageDraw.Draw(gate)
p.polygon(((1, 11), (10, 2), (46, 2), (55, 11), (55, 42), (1, 42)),
          fill="#535d67", outline="#ece3d0", width=2)
p.line((28, 2, 28, 33), fill="#efc468", width=2)
p.line((21, 22, 35, 22), fill="#efc468", width=2)
p.line((15, 35, 42, 35), fill="#faf3de", width=2)
for x in (5, 44):
    p.rectangle((x, 26, x+6, 38), outline="#dba48a")
    for y in (27, 31, 35):
        p.line((x+1, y+2, x+5, y), fill="#dba48a")
gate.save(ROOT/"Gate.png", optimize=True)
Image.new("RGBA",(4,4),"white").save(ROOT/"White.png")
rounded = Image.new("RGBA", (32, 32))
ImageDraw.Draw(rounded).rounded_rectangle((0,0,31,31),radius=10,fill="white")
rounded.save(ROOT/"Rounded.png")
# App Store artwork is full-bleed RGB. iOS supplies the outer icon mask.
app_art = ROOT.parents[1] / "Art"
app_art.mkdir(exist_ok=True)
icon_size = 2048
icon = Image.new("RGBA", (icon_size, icon_size))
ink = ImageDraw.Draw(icon)
for y in range(icon_size):
    t = y / icon_size
    ink.line((0, y, icon_size, y), fill=(int(42-19*t), int(60-21*t), int(79-27*t)))
for y in range(12, 1024, 64):
    for x in range(12, 1024, 64):
        ink.ellipse((2*x-2, 2*y-2, 2*x+2, 2*y+2), fill="#40556a")

strip = Image.new("RGBA", icon.size)
ink = ImageDraw.Draw(strip)

def box(bounds, fill, radius=0, outline=None, width=1):
    ink.rounded_rectangle(tuple(round(v*2) for v in bounds), radius=radius*2,
                          fill=fill, outline=outline, width=width*2)

def stroke(points, fill, width):
    ink.line([(x*2, y*2) for x,y in points], fill=fill, width=width*2, joint="curve")

def silhouette(points, fill):
    ink.polygon([(x*2, y*2) for x,y in points], fill=fill)

# Diagonal section of a runway and its adjacent paved exit in the runway's own frame.
box((270, -35, 733, 1060), "#202e3b", 34)
box((288, -45, 722, 1040), "#5a6a78", 25)
box((315, -55, 695, 1050), "#394958", 18)
stroke([(330,0),(330,1024)], "#9aa9b3", 6)
stroke([(681,0),(681,1024)], "#9aa9b3", 6)
for y in (127, 867):
    for x in range(357, 665, 44):
        box((x, y, x+19, y+42), "#e0e3dc", 3)
for y in range(226, 792, 83):
    box((500, y, 511, y+39), "#d6dcd7", 4)
stroke([(708,773),(766,773),(817,722),(817,517),(888,446)], "#526477", 44)
stroke([(687,773),(766,773),(817,722),(817,517),(888,446)], "#e5b96a", 13)
box((874, 432, 901, 459), "#efc979", 13)
for y in range(264, 736, 64):
    box((290, y, 297, y+7), "#abbac5", 2)
    box((711, y, 718, y+7), "#abbac5", 2)
icon.alpha_composite(strip.rotate(-32, resample=Image.Resampling.BICUBIC))

aircraft = Image.new("RGBA", icon.size)
ink = ImageDraw.Draw(aircraft)
# Wings, nacelles, and split canopy remain distinct at iPhone home-screen size.
silhouette([(467,640),(408,728),(373,731),(452,688),(560,688),(639,731),(604,728),(545,640)], "#c6d1d8")
silhouette([(494,397),(530,397),(589,454),(754,585),(758,619),(715,612),(557,552),
            (509,545),(462,552),(309,612),(266,619),(270,585),(435,454)], "#d5dfe4")
silhouette([(483,435),(461,460),(276,591),(266,619),(309,612),(462,552),(507,542)], "#f6f3e9")
silhouette([(538,435),(561,461),(748,590),(758,619),(714,612),(556,552),(511,542)], "#eceee8")
for x in (393, 596):
    box((x, 455, x+41, 544), "#8f9fac", 17)
    box((x+4, 450, x+37, 533), "#faf7ed", 15)
    box((x+11, 457, x+30, 471), "#687e8f", 7)
silhouette([(512,214),(532,224),(546,250),(553,293),(553,539),(545,613),
            (530,697),(518,744),(507,744),(495,697),(479,613),(471,539),
            (471,293),(478,250),(492,224)], "#fffaf0")
silhouette([(533,253),(545,269),(551,304),(551,535),(544,611),(529,695),
            (518,744),(514,744),(522,662),(533,584)], "#cad5de")
box((485, 261, 539, 300), "#233d55", 15)
stroke([(512,264),(512,297)], "#6c879e", 4)
stroke([(489,331),(489,402)], "#dbe2e1", 5)
silhouette([(495,682),(508,653),(521,682),(519,738),(508,750),(502,740)], "#ddac5d")

aircraft = aircraft.rotate(-32, resample=Image.Resampling.BICUBIC)
shadow = Image.new("RGBA", icon.size, "#142031")
shadow.putalpha(aircraft.getchannel("A").filter(ImageFilter.GaussianBlur(10)).point(lambda a: a * .48))
icon.alpha_composite(shadow, (21, 31))
icon.alpha_composite(aircraft)
icon = icon.convert("RGB").resize((1024, 1024), Image.Resampling.LANCZOS)
icon.save(app_art/"AppIcon.png", optimize=True)

# The landscape launch storyboard uses the same symbol on a transparent canvas.
launch = Image.new("RGBA", (512, 512))
badge = icon.resize((304, 304), Image.Resampling.LANCZOS)
mask = Image.new("L", (608, 608))
ImageDraw.Draw(mask).rounded_rectangle((0, 0, 607, 607), radius=152, fill=255)
launch.paste(badge, (104, 104), mask.resize(badge.size, Image.Resampling.LANCZOS))
launch.save(app_art/"LaunchMark.png", optimize=True)
ring = Image.new("RGBA", (88,88))
ImageDraw.Draw(ring).ellipse((2,2,85,85),outline="white",width=5)
ring.save(ROOT/"StatusRing.png")
arrow = Image.new("RGBA", (88,88))
ImageDraw.Draw(arrow).polygon(((19,10),(71,44),(19,78)),fill="white")
arrow.save(ROOT/"Direction.png")

# Rotorcraft for the advanced airfields. The top-down sprite faces right like the jets.
rotorcraft = Image.new("RGBA", (96, 96))
detail = ImageDraw.Draw(rotorcraft)
detail.line(((37, 33), (57, 33)), "#8295a4", 4)
detail.line(((37, 63), (57, 63)), "#8295a4", 4)
detail.line(((35, 30), (62, 30)), "#edf0e8", 3)
detail.line(((35, 66), (62, 66)), "#edf0e8", 3)
detail.polygon(((42, 41), (42, 55), (14, 51), (14, 45)), fill="#e6eceb", outline="#293e51", width=2)
detail.rounded_rectangle((12, 37, 19, 59), 2, fill="#d39753", outline="#293e51", width=2)
detail.rounded_rectangle((34, 35, 79, 61), 13, fill="#f4eddc", outline="#293e51", width=2)
detail.rounded_rectangle((60, 38, 76, 58), 9, fill="#527a95")
detail.line(((68, 39), (68, 57)), "#244659", 2)
detail.rounded_rectangle((34, 43, 57, 53), 5, fill="#91a9b5")
detail.line(((36, 12), (60, 84)), "#233b50", 6)
detail.line(((37, 12), (61, 83)), "#e5eef0", 3)
detail.ellipse((43, 43, 53, 53), fill="#47677b", outline="#faf9ed")
rotorcraft.resize((64, 64), Image.Resampling.LANCZOS).save(ROOT/"Helicopter.png", optimize=True)

helipad = Image.new("RGBA", (128, 128))
detail = ImageDraw.Draw(helipad)
detail.rounded_rectangle((3, 3, 124, 124), 22, fill="#9aaab0", outline="#d4ddd8", width=4)
detail.rounded_rectangle((12, 12, 115, 115), 17, fill="#385265", outline="#7294a5", width=3)
detail.ellipse((26, 26, 101, 101), outline="#e9c46f", width=5)
detail.line(((49, 44), (49, 83)), "#fff3cc", 8)
detail.line(((78, 44), (78, 83)), "#fff3cc", 8)
detail.line(((49, 64), (78, 64)), "#fff3cc", 8)
helipad.resize((76, 76), Image.Resampling.LANCZOS).save(ROOT/"Helipad.png", optimize=True)
