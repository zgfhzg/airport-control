"""Draw the geographic runways and generate their shared Unity map projection."""
import csv
import math
from pathlib import Path
from random import Random

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets/AirportFlow/Resources/AirportFlow"
SITE_DATA = {
    # Main runway, departure runway, apron anchor, illustrated terminals.
    "ICN": ("15L", "16L", (37.4605, 126.4474), [(37.4499, 126.4504), (37.4685, 126.4338), (37.4566, 126.4485)]),
    "KIX": ("06R", "06L", (34.4355, 135.2480), [(34.4339, 135.2442), (34.4492, 135.2324)]),
    "FUK": ("16L", "16R", (33.5851, 130.4527), [(33.5975, 130.4490), (33.5845, 130.4428)]),
    "HND": ("16L", "04", (35.5504, 139.7864), [(35.5487, 139.7845), (35.5514, 139.7907), (35.5444, 139.7688)]),
    "AMS": ("18C", "18R", (52.3125, 4.7531), [(52.3107, 4.7663), (52.3087, 4.7658), (52.3144, 4.7598)]),
    "LHR": ("09R", "09L", (51.4697, -.4557), [(51.4717, -.4543), (51.4728, -.4882), (51.4590, -.4459)]),
    "SFO": ("10L", "1R", (37.6209, -122.3845),
            [(37.6211, -122.3877), (37.6148, -122.3884), (37.6215, -122.3797)]),
    "HKG": ("07R", "07L", (22.3069, 113.9192),
            [(22.3137, 113.9350), (22.3092, 113.9228), (22.3163, 113.9261)]),
    "CDG": ("08L", "09R", (49.0061, 2.5640),
            [(49.0141, 2.5477), (49.0044, 2.5718), (49.0091, 2.5781)]),
}
CODE_TO_SITE = dict(zip(SITE_DATA, ("Incheon", "Kansai", "Fukuoka", "Haneda", "Schiphol", "Heathrow",
                                       "SanFrancisco", "HongKong", "CharlesDeGaulle")))
PIXELS = 60


def geography(code, rows):
    main, aux, apron, terminals = SITE_DATA[code]
    lat0, lon0 = apron

    def metres(lat, lon):
        return ((lon-lon0)*111195*math.cos(math.radians(lat0)), (lat-lat0)*111195)

    strips = {}
    for row in rows:
        a = metres(float(row["le_latitude_deg"]), float(row["le_longitude_deg"]))
        b = metres(float(row["he_latitude_deg"]), float(row["he_longitude_deg"]))
        strips[row["le_ident"]] = (row["he_ident"], a, b)
    coordinates = [point for _, a, b in strips.values() for point in (a, b)]
    coordinates += [metres(*point) for point in terminals]
    x1, x2 = min(p[0] for p in coordinates), max(p[0] for p in coordinates)
    y1, y2 = min(p[1] for p in coordinates), max(p[1] for p in coordinates)
    scale = max((x2-x1)/20, (y2-y1)/10.6)
    center = ((x1+x2)/2, (y1+y2)/2)

    def world(p):
        return ((p[0]-center[0])/scale+12, (p[1]-center[1])/scale+7)

    return {key: (recip, world(a), world(b)) for key, (recip, a, b) in strips.items()}, world((0, 0)), [world(metres(*p)) for p in terminals], scale


def px(position):
    return ((position[0]+.5)*PIXELS, (14.5-position[1])*PIXELS)


def runway_label(ident):
    return "0" + ident if not ident[1:2].isdigit() else ident


def convex_hull(points):
    points = sorted(set(points))
    def half(sequence):
        result = []
        for x, y in sequence:
            while len(result) >= 2:
                ax, ay = result[-2]
                bx, by = result[-1]
                if (bx-ax)*(y-ay) - (by-ay)*(x-ax) > 0:
                    break
                result.pop()
            result.append((x, y))
        return result[:-1]
    return half(points) + half(reversed(points))


def island_boundary(lines, terminals=(), padding=55):
    points = []
    for _, a, b in lines:
        ax, ay = px(a)
        bx, by = px(b)
        length = math.hypot(bx-ax, by-ay)
        ux, uy = (bx-ax)/length, (by-ay)/length
        for x, y in ((ax-ux*padding, ay-uy*padding), (bx+ux*padding, by+uy*padding)):
            for side in (-1, 1):
                points.append((x-side*uy*padding, y+side*ux*padding))
    for position in terminals:
        x, y = px(position)
        points.extend((x+dx, y+dy) for dx in (-65, 65) for dy in (-42, 42))
    return convex_hull(points)


def draw_field(code, strips, terminals):
    rng = Random(code)
    coastal = code in ("ICN", "KIX", "HND", "SFO", "HKG")
    bg = Image.new("RGBA", (1500, 900), "#749bad" if coastal else "#c1beaa")
    draw = ImageDraw.Draw(bg)
    for _ in range(2800):
        x, y = rng.randrange(1500), rng.randrange(900)
        hues = ("#7ba1b2", "#88acba", "#7297aa") if coastal else ("#b4b49e", "#c8c4ad", "#b4b69d")
        draw.line((x, y, x+rng.randrange(4, 24), y), fill=rng.choice(hues))
    if coastal:
        if code == "KIX":
            groups = [island_boundary([strips["06R"]], terminals[:1], 58),
                      island_boundary([strips["06L"]], terminals[1:], 52)]
            bridge = [px(point) for point in terminals]
            draw.line(bridge, fill="#d8cbb0", width=26)
            draw.line(bridge, fill="#a4b0b3", width=13)
        elif code == "SFO":
            shoreline = island_boundary(strips.values(), terminals, 57)
            shoreline = convex_hull(shoreline + [(0, 280), (0, 900), (730, 900)])
            groups = [shoreline]
        elif code == "HND":
            groups = [island_boundary([line for key, line in strips.items() if key != "05"], terminals, 62),
                      island_boundary([strips["05"]], padding=37)]
            draw.line((px(strips["05"][1]), px(terminals[0])), fill="#aab2aa", width=16)
        else:
            groups = [island_boundary(strips.values(), terminals, 64)]
        for island in groups:
            draw.polygon(island, fill="#b4b69f", outline="#ddd0ac", width=8)
            for i in range(len(island)):
                a, b = island[i], island[(i+1) % len(island)]
                draw.line((a, b), fill="#c9c7b0", width=2)
    else:
        airfield = Image.new("L", bg.size, 0)
        ImageDraw.Draw(airfield).polygon(island_boundary(strips.values(), terminals, 80), fill=255)
        surroundings = bg.copy()
        detail = ImageDraw.Draw(surroundings)
        if code in ("AMS", "CDG"):
            shades = ("#a6ac93", "#b1b39b", "#bbc0a6", "#bfc0a9")
            for y in range(-20, 900, 66):
                for x in range(-140, 1510, 102):
                    detail.polygon(((x, y), (x+97, y+9), (x+123, y+65), (x+27, y+60)),
                                   fill=rng.choice(shades))
                    detail.line(((x+99, y), (x+126, y+66)), fill="#839da0", width=2)
        else:
            step = 24 if code == "FUK" else 48
            for y in range(0, 900, step):
                for x in range(0, 1500, step):
                    shade = rng.choice(("#9ca6a8", "#a8acaa", "#b8b6a6", "#acaca2"))
                    detail.rounded_rectangle((x+3, y+3, x+step-5, y+step-6), 2, fill=shade)
                    detail.line((x+4, y+step-4, x+step-6, y+step-4), fill="#a29f93")
        bg.paste(surroundings, (0, 0), Image.eval(airfield, lambda v: 255-v))
        draw.polygon(island_boundary(strips.values(), terminals, 80), outline="#969f8e", width=3)
    for line in strips.values():
        draw.polygon(island_boundary([line], padding=22), fill="#a4aa97", outline="#b7b9a5", width=2)
    font = ImageFont.truetype(str(ASSETS/"Typography/OpenSans-Bold.ttf"), 12)
    for i, terminal in enumerate(terminals):
        x, y = px(terminal)
        w = (68, 55, 40)[i]
        draw.rounded_rectangle((x-w, y-28, x+w, y+28), 8, fill="#a8b1b2", outline="#ccceb9", width=3)
        for stride in range(int(x-w)+8, int(x+w)-7, 12):
            draw.line((stride, y-24, stride, y+24), fill="#a0aaa9")
        outline = [(x-w+10, y-11), (x+w-10, y-11), (x+w-7, y+9), (x+w-17, y+14),
                   (x+18, y+14), (x+18, y+21), (x-19, y+21), (x-19, y+14), (x-w+10, y+14)]
        draw.polygon(outline, fill="#d4dedb", outline="#eeeee3", width=2)
        draw.line((x-w+15, y+7, x+w-15, y+7), width=4, fill="#7495a8")
        draw.text((x, y-2), code + " T" + str(i+1), anchor="mm", font=font, fill="#334a59")
    for key, (other, a, b) in strips.items():
        start, end = px(a), px(b)
        draw.line((start, end), fill="#cfc9ad", width=21)
        draw.line((start, end), fill="#667680", width=15)
        length = math.dist(start, end)
        unit = ((end[0]-start[0])/length, (end[1]-start[1])/length)
        for i in range(15, round(length)-20, 18):
            draw.line(((start[0]+i*unit[0], start[1]+i*unit[1]),
                       (start[0]+(i+7)*unit[0], start[1]+(i+7)*unit[1])), width=2, fill="#e2e5d9")
        for ident, (x, y) in ((key, start), (other, end)):
            draw.rounded_rectangle((x-14, y-8, x+14, y+8), 3, fill="#3c515f")
            draw.text((x, y), runway_label(ident), anchor="mm", font=font, fill="#f3ead5")
    bg.save(ASSETS/("FieldGeo"+code+".png"), optimize=True)


def generate():
    rows = list(csv.DictReader((ROOT/"Checks/Data/world-runways.csv").open()))
    cases = []
    for code, (main, aux, _, _) in SITE_DATA.items():
        strips, apron, terminals, scale = geography(code, [row for row in rows if row["airport"] == code])
        draw_field(code, strips, terminals)
        other, a, b = strips[main]
        ax, ay = (a[0]+b[0])/2, (a[1]+b[1])/2
        if (b[0]-a[0])*(apron[1]-ay) - (b[1]-a[1])*(apron[0]-ax) > 0:
            a, b, main, other = b, a, other, main
        remote, c, d = strips[aux]
        if math.dist(apron, c) > math.dist(apron, d):
            c, d, aux, remote = d, c, remote, aux
        args = [a, b, c, d, apron]
        points = ", ".join("new AirfieldPoint(%.4ff, %.4ff)" % point for point in args)
        cases.append('            AirportSite.%s => new AirportGeography("FieldGeo%s", "%s/%s", "%s", %.3ff,\n                %s),' %
                     (CODE_TO_SITE[code], code, runway_label(main), runway_label(other), runway_label(aux), scale, points))
    target = ROOT/"Assets/AirportFlow/Runtime/AirportGeographyData.cs"
    target.write_text("// Generated by Checks/make_geographic_airports.py.\nnamespace AirportFlow\n{\n    internal sealed partial class AirportGeography\n    {\n        private static AirportGeography Create(AirportSite site) => site switch\n        {\n" +
                      "\n".join(cases) + "\n            _ => null\n        };\n    }\n}\n", encoding="utf8")


if __name__ == "__main__":
    generate()
