"""Regenerate the original airport textures using Pillow."""
from pathlib import Path
from random import Random
from math import sin, cos, pi
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / "Assets/AirportFlow/Resources/AirportFlow"
rng = Random(421)
W, H = 1500, 900
land = Image.new("RGBA", (W, H), "#dce8d2")
d = ImageDraw.Draw(land)
for y in range(H):
    t = y / H
    d.line((0,y,W,y), fill=(int(224-17*t),int(235-16*t),int(213-19*t),255))
font_path = ROOT / "Typography/OpenSans-Bold.ttf"
def lettering(draw, at, text, size, fill):
    draw.text(at, text, fill=fill, font=ImageFont.truetype(str(font_path),size), anchor="mm")

def route(points, width, fill):
    d.line(points, fill=fill, width=width, joint="curve")
    r = width // 2
    for x, y in (points[0], points[-1]):
        d.ellipse((x-r, y-r, x+r, y+r), fill=fill)

for x in range(0, W, 60):
    for y in range(0,H,60):
        d.ellipse((x,y,x+2,y+2), fill="#c2d5b8")
for _ in range(6500):
    x, y = rng.randrange(W), rng.randrange(H)
    d.point((x, y), fill=rng.choice(("#d1e1c6", "#d4e3ce", "#e7edda", "#ebefdd")))
for y0 in (140, 740):
    route([(x, y0+int(30*sin(x/213))+int(13*cos(x/86))) for x in range(-20, W+40, 10)], 63, "#d2e1c7")
coast = [(1500, 72), (1471, 97), (1435, 141), (1417, 195), (1420, 245), (1445, 285),
         (1455, 341), (1438, 403), (1392, 449), (1364, 489), (1370, 565), (1394, 625),
         (1370, 692), (1321, 735), (1235, 753), (1171, 752), (1094, 782), (1067, 826),
         (1039, 900), (1500, 900)]
d.polygon(coast, fill="#9bc7cf")
route(coast[:-1], 20, "#eee4c3")
mask = Image.new("1", (W,H))
ImageDraw.Draw(mask).polygon(coast, fill=1)
for _ in range(1300):
    x, y = rng.randrange(W), rng.randrange(H)
    if mask.getpixel((x,y)) and x+14<W and mask.getpixel((x+14,y)):
        d.line((x, y, x+rng.randrange(4, 14), y), fill=rng.choice(("#b9d8d9", "#badadd", "#a5c9ce")))
road=[(-10, 666),(120,666),(157,699),(157,791),(189,816),(413,816),(451,790),(451,749),(570,749)]
route(road, 29, "#acb8a7")
route(road, 22, "#c3c4ae")
route(road, 2, "#e5e2ce")

def tree(x,y,sz):
    d.ellipse((x-sz+6,y-sz//3,x+sz+10,y+sz//2), fill="#a5bea0")
    d.line((x,y-4,x,y+8),fill="#83967b",width=3)
    d.ellipse((x-sz,y-2*sz,x+sz,y+2),fill=rng.choice(("#769e85","#8baa8d","#94b298","#81a58b")))
    d.arc((x-sz+4,y-2*sz+3,x+sz-2,y-3),90,235,fill="#a4bfa0",width=2)

for x,y,count in ((106,199,10),(396,105,7),(654,90,6),(1137,100,10),(1326,180,8),
                  (100,477,7),(229,566,8),(135,847,7),(360,856,9),(736,824,8),(1000,771,8),(1282,692,10),(1320,503,8)):
    for i in range(count):
        angle = i * 2.4
        tree(int(x+cos(angle)*(13+i*4)), int(y+sin(angle)*(16+i*4)), rng.randrange(8,17))

d.rounded_rectangle((493,540,1005,748),radius=19,fill="#c2cbbb",outline="#e3e6d9",width=3)
for x in (546, 906):
    d.rounded_rectangle((x-45,544,x+70,652),radius=7,outline="#dde4d6",width=2)
d.rounded_rectangle((519,635,984,745),radius=14,fill="#9caea3")
d.rounded_rectangle((508,623,976,726),radius=14,fill="#91b3b0",outline="#e2e9de",width=4)
d.rounded_rectangle((527,638,957,673),radius=6,fill="#a9c6ba")
d.line((534,705,950,705),fill="#6c9693",width=4)
for x in range(548,949,24):
    d.rectangle((x,684,x+12,700),fill="#6a9290")
d.rounded_rectangle((374,717,463,766),radius=6,fill="#a4b2a6",outline="#e3e8d9",width=3)
for x in range(386,458,11):
    d.line((x,724,x,759),fill="#dce1d5",width=2)
d.ellipse((411,651,466,678),fill="#a5b9a6")
d.polygon(((420,665),(424,624),(442,624),(449,665)),fill="#e6eadb")
d.ellipse((417,615,448,635),fill="#648783")
d.ellipse((415,610,449,621),fill="#eef1e4")
d.line((432,613,432,594),fill="#76958c",width=3)
d.rounded_rectangle((495,96,1007,227), radius=63, outline="#a8bdb1", width=2)
for x in range(540,970,19):
    d.line((x,162,x+8,162),fill="#abbdad",width=2)
for x in range(553,940,44):
    d.rounded_rectangle((x,642,x+23,668), radius=4, fill="#c3dad1", outline="#d3e4d6", width=2)
d.rounded_rectangle((661,678,816,708),radius=5,fill="#a6c4bb")
lettering(d,(739,692),"TERMINAL A",15,"#345b5a")
for x in range(1121,1450,70):
    if mask.getpixel((x,831)):
        d.arc((x,808,x+36,824),10,166,fill="#c3dfe1",width=2)
land.save(ROOT/"Field.png",optimize=True)

runway = Image.new("RGBA", (1200, 99))
r = ImageDraw.Draw(runway)
r.rounded_rectangle((7,6,1199,98),radius=17,fill="#9caea4")
r.rounded_rectangle((4,2,1192,91),radius=16,fill="#adbbb0")
r.rounded_rectangle((16,11,1182,83),radius=11,fill="#66747d")
r.rounded_rectangle((23,17,1175,77),radius=7,outline="#adbbb1",width=2)
for x in range(217,982,43):
    r.line((x,47,x+23,47), fill="#eeeede",width=3)
for x in (43,1122):
    for y in range(24,72,9):
        r.rectangle((x,y,x+31,y+3),fill="#f0f1e1")
lettering(r,(134,47),"09",28,"#fff8e8")
lettering(r,(1067,47),"27",28,"#fff8e8")
for x in (250,1062):
    for y in (73,77,81):
        r.line((x-12,y,x+12,y),fill="#e8c76a",width=1)
runway.save(ROOT/"Runway.png",optimize=True)

def plane(name, kind):
    size = 3
    sprite = Image.new("RGBA", (104*size,104*size))
    p = ImageDraw.Draw(sprite)
    colors = ["#518e9e", "#c58268", "#817da5"]
    span = [29,38,43][kind]
    fore = [63,68,69][kind]
    tail = [(18,52),(9,36),(17,36),(34,49),(34,55),(17,68),(9,68)]
    wings = [(fore,49),(48,52-span),(36,52-span),(47,49),(47,55),(36,52+span),(48,52+span),(fore,55)]
    body = [(99,52),(95,47),(86,44),(40,45),(23,47),(11,51),(11,53),(23,57),(40,59),(86,60),(95,57)]
    def poly(points, fill, outline=None):
        p.polygon([(x*size,y*size) for x,y in points],fill=fill,outline=outline,width=3)
    poly(tail,"#dce4e0","#668580")
    poly(wings,"#e4e9e2","#6c8683")
    for y in (34,64) if kind else (41,57):
        p.rounded_rectangle((56*size,y*size,(73 if kind else 68)*size,(y+7)*size),radius=6,fill="#fcf7e9",outline="#63827e",width=3)
        p.line((69*size,y*size,69*size,(y+6)*size),fill="#9aaeb2",width=3)
    if kind == 2:
        for y in (23,74):
            p.rounded_rectangle((50*size,y*size,63*size,(y+7)*size),radius=6,fill="#f5eedf",outline="#63827e",width=3)
    poly(body,"#fcf8eb","#5c7876")
    poly([(12,52),(24,47),(35,47),(28,53),(35,57),(24,57)],colors[kind])
    poly([(89,46),(94,49),(95,52),(93,55),(88,57),(87,52)],"#416775")
    p.line((38*size,55*size,84*size,55*size),fill="#c0ccc6",width=3)
    for x in range(43,83,5):
        p.ellipse((x*size,48*size,x*size+4,48*size+4),fill="#8aa6a2")
    sprite.resize((104,104),Image.Resampling.LANCZOS).save(ROOT/name,optimize=True)

for name, kind in (("Aircraft.png",0),("AircraftMedium.png",1),("AircraftLarge.png",2)):
    plane(name,kind)
shadow=Image.new("RGBA",(104,104))
ImageDraw.Draw(shadow).ellipse((12,31,92,73),fill=(43,62,56,150))
shadow.filter(ImageFilter.GaussianBlur(8)).save(ROOT/"AircraftShadow.png")
for segment in range(17):
    arc=Image.new("RGBA",(176,176))
    draw=ImageDraw.Draw(arc)
    draw.ellipse((8,8,167,167),outline=(255,255,255,54),width=5)
    if segment:
        draw.arc((8,8,167,167),-90,-90+segment*22.5,fill="white",width=9)
    arc.resize((88,88),Image.Resampling.LANCZOS).save(ROOT/f"Progress{segment:02d}.png")
icons={
 "Inspect":[[(9,6),(34,26),(23,27),(17,38),(9,6)]],
 "Taxiway":[[(9,35),(9,18),(35,18),(35,8)],[(5,29),(13,29)],[(18,14),(18,22)],[(28,14),(28,22)]],
 "Gate":[[(9,35),(9,9),(35,9),(35,35)],[(6,35),(38,35)],[(22,16),(22,35)]],
 "Remove":[[(11,13),(33,13)],[(15,13),(17,36),(29,36),(31,13)],[(19,8),(25,8)],[(21,19),(22,30)],[(26,19),(25,30)]],
 "Play":[[(16,10),(34,22),(16,34),(16,10)]],
 "Pause":[[(16,11),(16,33)],[(28,11),(28,33)]],
 "Menu":[[(10,13),(34,13)],[(10,22),(34,22)],[(10,31),(34,31)]],
 "Flight":[[(8,24),(36,24)],[(23,7),(23,36)],[(17,33),(29,33)],[(8,24),(23,17),(36,24)]],
}
for name, strokes in icons.items():
    image=Image.new("RGBA",(132,132))
    ink=ImageDraw.Draw(image)
    for stroke in strokes:
        ink.line([(x*3,y*3) for x,y in stroke],fill="white",width=8,joint="curve")
    image.resize((44,44),Image.Resampling.LANCZOS).save(ROOT/f"Icon{name}.png")
tile = Image.new("RGBA",(64,22))
p=ImageDraw.Draw(tile)
p.rectangle((0,0,63,21),fill="#b4beb3")
p.rectangle((0,3,63,18),fill="#a5aea9")
p.line((0,10,63,10),fill="#e8c76a",width=2)
tile.save(ROOT/"Taxiway.png",optimize=True)
gate=Image.new("RGBA",(57,46))
p=ImageDraw.Draw(gate)
p.rounded_rectangle((2,4,55,43),radius=7,fill="#8da09a",outline="#f2ebcd",width=2)
p.line((28,4,28,23),fill="#f1d884",width=2)
p.line((13,26,43,26),fill="#c7d3bd",width=2)
gate.save(ROOT/"Gate.png",optimize=True)
Image.new("RGBA",(4,4),"white").save(ROOT/"White.png")
rounded = Image.new("RGBA", (32, 32))
ImageDraw.Draw(rounded).rounded_rectangle((0,0,31,31),radius=10,fill="white")
rounded.save(ROOT/"Rounded.png")
# App Store artwork is full-bleed RGB. iOS supplies the outer icon mask.
icons = ROOT.parents[1] / "Art"
icons.mkdir(exist_ok=True)
runway = Image.new("RGBA", (1024, 1024))
mark = ImageDraw.Draw(runway)
mark.rounded_rectangle((329, 85, 695, 947), radius=66, fill="#7d9b83")
mark.rounded_rectangle((351, 107, 673, 925), radius=53, fill="#485d58", outline="#e5e2c8", width=8)
for y in (145, 833):
    for x in range(385, 630, 43):
        mark.rounded_rectangle((x, y, x+21, y+48), radius=4, fill="#fbf2db")
for y in range(219, 801, 98):
    mark.rounded_rectangle((505, y, 519, y+54), radius=4, fill="#e8c76a")
runway = runway.rotate(-32, resample=Image.Resampling.BICUBIC)
icon = Image.new("RGB", (1024, 1024), "#dce8d2")
mark = ImageDraw.Draw(icon)
for x in range(32, 1024, 64):
    for y in range(32, 1024, 64):
        mark.ellipse((x-2, y-2, x+2, y+2), fill="#b6ccae")
icon.paste(runway, mask=runway.getchannel("A"))
aircraft = ((512,224),(536,238),(554,278),(555,405),(751,518),(751,563),
            (555,508),(555,642),(626,691),(626,729),(512,704),(398,729),
            (398,691),(469,642),(469,508),(273,563),(273,518),(469,405),
            (470,278),(488,238))
mark.polygon([(x+14,y+21) for x,y in aircraft], fill="#354740")
mark.polygon(aircraft, fill="#fff8e9")
mark.rounded_rectangle((482,287,542,315), radius=12, fill="#789d97")
icon.save(icons/"AppIcon.png", optimize=True)

# Static, transparent launch mark for Unity's native iPhone launch storyboard.
launch = Image.new("RGBA", (512, 512))
badge = icon.crop((12,12,1012,1012)).resize((304,304), Image.Resampling.LANCZOS)
mask = Image.new("L", badge.size)
ImageDraw.Draw(mask).rounded_rectangle((0,0,303,303), radius=76, fill=255)
launch.paste(badge, (104,104), mask)
launch.save(icons/"LaunchMark.png", optimize=True)
ring = Image.new("RGBA", (88,88))
ImageDraw.Draw(ring).ellipse((2,2,85,85),outline="white",width=5)
ring.save(ROOT/"StatusRing.png")
arrow = Image.new("RGBA", (88,88))
ImageDraw.Draw(arrow).polygon(((19,10),(71,44),(19,78)),fill="white")
arrow.save(ROOT/"Direction.png")
