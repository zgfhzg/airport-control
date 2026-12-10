"""Draw the six original, airport-inspired backgrounds for the Unity world."""
from pathlib import Path
from random import Random
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1] / "Assets/AirportFlow/Resources/AirportFlow"
SIZE = (1500, 900)
FONT = ROOT / "Typography/OpenSans-Bold.ttf"

# All backgrounds share the model's projection: (x + .5, 14.5 - y) * 60.
def field(code, runway_land, apron, buildings, setting):
    rng = Random(code)
    coast = setting in ("tidal", "island", "bay")
    background = Image.new("RGBA", SIZE, "#7598ad" if coast else "#bdb9a2")
    d = ImageDraw.Draw(background)
    if coast:
        for y in range(SIZE[1]):
            d.line((0, y, SIZE[0], y), fill=(111-y//32, 151-y//35, 174-y//44))
        for _ in range(1250):
            x, y = rng.randrange(1500), rng.randrange(900)
            d.line((x, y, x+rng.randrange(4, 22), y), fill=rng.choice(("#83a8b9", "#8baebc", "#7397ac")))
        if setting in ("island", "bay"):
            # The shoreline approaches carry roads, never painted aircraft routes.
            for y in (387, 396, 415):
                d.line((1260, y, 1499, y-40), fill="#c7bfb0", width=5)

    land_fill = {
        "tidal": "#b9b79d", "island": "#aaa98e", "urban": "#b9b8a4",
        "bay": "#b4b39a", "polder": "#b5b695", "suburban": "#b7b69e"
    }[setting]
    d.polygon(runway_land, fill=land_fill, outline="#d6cbb6", width=6)

    if setting == "polder":
        for x in range(35, 1490, 92):
            shade = rng.choice(("#b2b596", "#a4ab8b", "#aab196", "#bfc1a0"))
            d.polygon(((x, 22), (x+77, 12), (x+126, 160), (x+46, 175)), fill=shade)
            d.line((x+78, 5, x+130, 171), fill="#82998e", width=3)
            d.polygon(((x, 692), (x+77, 680), (x+129, 900), (x+55, 900)), fill=shade)
            d.line((x+78, 674, x+132, 898), fill="#82998e", width=3)
        d.line((808, 698, 853, 900), fill="#789caa", width=28)
        d.line((786, 710, 832, 898), fill="#d0c4aa", width=3)

    if setting in ("urban", "suburban"):
        # Low-contrast building footprints wrap around the airside perimeter.
        if setting == "urban":
            areas = ((14, 353, 246, 861), (1244, 339, 1494, 863), (250, 742, 1240, 892), (10, 15, 1490, 172))
            parcel = (46, 36)
        else:
            areas = ((12, 16, 1488, 163), (15, 361, 218, 868), (1240, 365, 1487, 866), (278, 759, 1240, 892))
            parcel = (74, 53)
        for l, t, r, b in areas:
            for y in range(t, b - parcel[1], parcel[1]):
                d.line((l, y, r, y), fill="#92928a", width=5)
                for x in range(l, r - parcel[0], parcel[0]):
                    d.line((x, y, x, y+parcel[1]), fill="#94958c", width=4)
                    for offset in (6, parcel[0]//2+4):
                        w = rng.randrange(9, parcel[0]//2-3)
                        h = rng.randrange(9, parcel[1]-10)
                        d.rectangle((x+offset+3, y+8, x+offset+w+3, y+8+h), fill="#8f9087")
                        d.rectangle((x+offset, y+5, x+offset+w, y+5+h),
                                    fill=rng.choice(("#8b99a1", "#c2b198", "#c8c8bb", "#a7a299", "#b7a59b")))

    if setting == "tidal":
        for x,y in ((50,569),(121,700),(1350,520),(1285,705)):
            for offset in range(0, 67, 7):
                d.arc((x-offset, y-offset//2, x+offset+53, y+offset//2+50), 3, 167, fill="#8caaae", width=1)
    if setting in ("bay","island"):
        for x, y in ((1258, 575), (1366, 504)):
            d.polygon(((x, y), (x+77, y-18), (x+84, y+6), (x+7, y+26)), fill="#a0a5a2")
            for i in range(4):
                d.line((x+12+i*16, y+13-i*4, x+17+i*16, y+23-i*4), fill="#e0d7c4", width=1)

    d.rounded_rectangle((110, 183, 1435, 322), radius=15, fill="#a2a58b", outline="#c2bfaa", width=3)
    d.line((132, 322, 1396, 322), fill="#929783", width=2)

    # Subtle concrete joints define the apron without adding fake taxi routes.
    mask = Image.new("L", SIZE)
    m = ImageDraw.Draw(mask)
    m.polygon(apron, fill=255)
    panels = Image.new("RGBA", SIZE, "#aab0b0")
    p = ImageDraw.Draw(panels)
    for row, y in enumerate(range(330, 781, 42)):
        for x in range(130 - (row % 2)*41, 1353, 82):
            shade = rng.randrange(-7, 8)
            p.rectangle((x, y, x+81, y+41), fill=(164+shade, 171+shade, 172+shade))
            p.line((x, y+41, x+81, y+41), fill="#959e9e")
            p.line((x+81, y, x+81, y+41), fill="#959e9e")
    background.paste(panels, (0, 0), mask)
    d.line(apron + [apron[0]], fill="#d1c9b6", width=4, joint="curve")

    for bx, by, w, h in buildings:
        roof = [(bx+10, by), (bx+w-10, by), (bx+w, by+11), (bx+w, by+h-10),
                (bx+w-10, by+h), (bx+10, by+h), (bx, by+h-10), (bx, by+11)]
        d.polygon([(x+8, y+9) for x, y in roof], fill="#838d90")
        d.polygon(roof, fill="#d2d7d6", outline="#e9e9db", width=3)
        d.rounded_rectangle((bx+7, by+12, bx+w-7, by+27), radius=4, fill="#536f85")
        for x in range(bx+15, bx+w-8, 14):
            d.line((x, by+13, x, by+25), fill="#8ca7b6")
        for x in range(bx+22, bx+w-10, 38):
            d.line((x, by+33, x, by+h-5), fill="#b3bdbf")
        if w >= 230:
            d.rounded_rectangle((bx+w//2-44, by+33, bx+w//2+44, by+h-6), radius=4, fill="#e4e6e0")
            d.text((bx+w//2, by+(33+h-6)//2), code, anchor="mm", font=ImageFont.truetype(str(FONT),18), fill="#314d60")

    background.save(ROOT/("Field"+code+".png"), optimize=True)

field("ICN",
      [(0,0),(1500,0),(1500,405),(1412,515),(1342,658),(1150,774),(1010,865),(0,900)],
      [(259,332),(1265,332),(1282,467),(1191,595),(1038,690),(438,718),(263,565)],
      [(462,627,570,76),(543,708,388,41)], "tidal")
field("KIX",
      [(36,167),(1364,117),(1462,242),(1418,515),(1285,616),(1119,715),
       (452,752),(236,601),(113,504),(29,320)],
      [(278,330),(1261,330),(1246,503),(1145,614),(483,660),(340,544),(284,482)],
      [(514,633,620,61),(602,699,130,39),(902,688,118,35)], "island")
field("FUK",
      [(0,0),(1500,0),(1500,900),(0,900)],
      [(278,325),(1239,325),(1271,494),(1147,567),(459,579),(298,526)],
      [(649,588,390,64),(499,648,151,45),(733,657,234,51)], "urban")
field("HND",
      [(0,0),(1499,0),(1499,239),(1442,400),(1388,538),(1220,604),(1139,711),
       (1070,820),(878,879),(0,900)],
      [(270,318),(1247,320),(1315,389),(1276,541),(1142,583),(891,622),(566,589),(287,515)],
      [(481,597,270,59),(825,624,366,64),(499,676,191,45)], "bay")
field("AMS",
      [(0,0),(1500,0),(1500,900),(0,900)],
      [(265,319),(1238,319),(1256,546),(1171,627),(965,665),(897,614),(732,616),
       (687,715),(431,732),(305,586)],
      [(442,721,289,67),(917,638,264,69)], "polder")
field("LHR",
      [(0,0),(1500,0),(1500,900),(0,900)],
      [(269,332),(1246,332),(1280,538),(1194,657),(865,676),(837,581),
       (610,581),(566,681),(320,659),(260,538)],
      [(336,630,255,73),(846,651,392,69),(495,715,135,45)], "suburban")
