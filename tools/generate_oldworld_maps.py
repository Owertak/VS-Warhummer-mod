#!/usr/bin/env python3
"""Малює карти Старого Світу з atlas.json: висоти, воду та біоми.

    python tools/generate_oldworld_maps.py        потрібні numpy, scipy і Pillow

Результат лежить поруч з atlas.json:
  elevation.png      16 біт, висота над рівнем моря в блоках: (значення - 12800) / 128
  hydrology.png      R близькість судноплавної річки, G болото, B водойма (0 суходіл, 128 озеро, 255 море)
  biomes_strata.png  R номер провінції в atlas.json, G густота лісу, B гористість, A туман і похмурість

Тут лише великі форми: береги, хребти, перевали, долини. Русла, скелі та дрібний рельєф C# рахує точно,
у блоках, бо їхня ширина не залежить від масштабу карти. Генератор детермінований.
"""
import json
import math
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
FOLDER = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "worldgen" / "oldworld"
SIZE = 4096
HEIGHT_ZERO, HEIGHT_STEP = 12800, 128
# Карта малюється для пресета GrandOldWorld: один піксель це 68 блоків.
GRAND = 280000
POOL = ThreadPoolExecutor()
COAST_FILE = ROOT / "tools" / "oldworld_coast.json"

# Берегові контури з мапи Old World у Total War: Warhammer 3, розсунуті разом із містами на 21-25 тисяч блоків.
# Лежать у tools/oldworld_coast.json частками карти: lands це полігони суходолу, islands центр і радіуси.


# relief: пагорби (амплітуда, рівень низовини)
RELIEF = {"Hills": (15, 7), "ForestHills": (22, 10), "Basin": (9, 5), "Alpine": (24, 16), "Swamp": (2.5, 1.5),
          "Steppe": (9, 8), "Mesa": (18, 13), "Broken": (24, 11)}


def load_atlas() -> dict:
    atlas = json.loads((FOLDER / "atlas.json").read_text(encoding="utf-8"))
    atlas["rivers"] = json.loads((FOLDER / "rivers_splines.json").read_text(encoding="utf-8"))["rivers"]
    return atlas


def smooth(edge0: float, edge1: float, value):
    t = np.clip((value - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def perlin(u, v, frequency: float, seed: int):
    """Градієнтний шум у діапазоні приблизно -1..1. Рахується смугами на всіх ядрах."""
    angles = np.random.default_rng(seed).uniform(0, 2 * math.pi, (257, 257))
    gx, gy = np.cos(angles).astype(np.float32), np.sin(angles).astype(np.float32)
    result = np.empty(u.shape, np.float32)

    def band(rows):
        x, y = u[rows] * frequency + 40, v[rows] * frequency + 40
        x0, y0 = np.floor(x).astype(np.int32), np.floor(y).astype(np.int32)
        fx, fy = (x - x0).astype(np.float32), (y - y0).astype(np.float32)

        def corner(dx, dy):
            at = ((y0 + dy) % 257, (x0 + dx) % 257)
            return gx[at] * (fx - dx) + gy[at] * (fy - dy)
        sx, sy = (t * t * t * (t * (t * 6 - 15) + 10) for t in (fx, fy))
        top = corner(0, 0) * (1 - sx) + corner(1, 0) * sx
        bottom = corner(0, 1) * (1 - sx) + corner(1, 1) * sx
        result[rows] = (top * (1 - sy) + bottom * sy) * 1.55

    list(POOL.map(band, [slice(i, i + 128) for i in range(0, u.shape[0], 128)]))
    return result


def fbm(u, v, frequency: float, seed: int, octaves: int = 5, gain: float = .5):
    total, amplitude, norm = 0, 1, 0
    for i in range(octaves):
        total = total + amplitude * perlin(u, v, frequency * 2 ** i, seed + i)
        norm += amplitude
        amplitude *= gain
    return total / norm


def ridged(u, v, frequency: float, seed: int, octaves: int = 5):
    """Ridged multifractal: гострі гребені з відрогами, 0..1."""
    total, amplitude, norm, weight = 0, 1, 0, 1
    for i in range(octaves):
        signal = (1 - np.abs(perlin(u, v, frequency * 2.05 ** i, seed + i))) ** 2 * weight
        weight = np.clip(signal * 1.8, 0, 1)
        total = total + signal * amplitude
        norm += amplitude
        amplitude *= .5
    return total / norm


def catmull_rom(points, steps: int = 6):
    """Та сама крива, що в HydrologyEngine.Smooth."""
    p = [points[0], *points, points[-1]]
    result = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        for s in range(steps):
            t = s / steps
            result.append(tuple(.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t * t
                                      + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t ** 3) for k in (0, 1)))
    return [*result, tuple(points[-1])]


def distance_to_lines(lines) -> np.ndarray:
    """Відстань у частках карти до найближчої з ламаних."""
    mask = Image.new("L", (SIZE, SIZE), 0)
    draw = ImageDraw.Draw(mask)
    for line in lines:
        draw.line([(x * SIZE, y * SIZE) for x, y in line], fill=255, width=1)
    return ndimage.distance_transform_edt(np.asarray(mask) == 0) / SIZE


def river_line(river: dict, cities: dict) -> list:
    sides = {"West": (-1, 0), "East": (1, 0), "North": (0, -1), "South": (0, 1)}
    points = []
    for point in river["points"]:
        if isinstance(point, str):
            city = cities[point[1:]]
            dx, dy = sides[city["portSide"]]
            offset = city["portOffset"] / GRAND
            points.append((city["at"][0] + dx * offset, city["at"][1] + dy * offset))
        else:
            points.append(tuple(point))
    return catmull_rom(points)


def land_distance(u, v) -> np.ndarray:
    """Відстань до берега зі знаком: додатна на суходолі."""
    mask = Image.new("L", (SIZE * 2, SIZE * 2), 0)
    draw = ImageDraw.Draw(mask)
    coast = json.loads(COAST_FILE.read_text(encoding="utf-8"))
    for contour in coast["lands"]:
        draw.polygon([(x * SIZE * 2, y * SIZE * 2) for x, y in contour], fill=255)
    for x, y, rx, ry in coast["islands"]:
        draw.ellipse([(x - rx) * SIZE * 2, (y - ry) * SIZE * 2, (x + rx) * SIZE * 2, (y + ry) * SIZE * 2], fill=255)
    land = np.asarray(mask.resize((SIZE, SIZE), Image.BILINEAR)) > 127
    signed = (ndimage.distance_transform_edt(land) - ndimage.distance_transform_edt(~land)) / SIZE
    # Порізаний берег: зсуваємо координати шумом, а не саму лінію, тому бухти виходять різного розміру.
    wx, wy = fbm(u, v, 18, 11, 6, .55) * .008, fbm(u, v, 18, 31, 6, .55) * .008
    return ndimage.map_coordinates(signed, [(v + wy) * SIZE, (u + wx) * SIZE], order=1, mode="nearest")


def province_map(atlas: dict, u, v) -> np.ndarray:
    seeds, owner = [], []
    for index, province in enumerate(atlas["provinces"]):
        for seed in province["seeds"]:
            seeds.append(seed)
            owner.append(index)
    wu, wv = u + fbm(u, v, 22, 71, 4) * .009, v + fbm(u, v, 22, 91, 4) * .009
    best, index = np.full(u.shape, 9., np.float32), np.zeros(u.shape, np.int16)
    for (x, y), who in zip(seeds, owner):
        # Сама точка провінції шумом не зсувається, інакше столиця могла б опинитись у сусідів.
        d = np.minimum((wu - x) ** 2 + (wv - y) ** 2, ((u - x) ** 2 + (v - y) ** 2) * 1.4 + 0)
        closer = d < best
        best, index = np.where(closer, d, best), np.where(closer, who, index)
    return index


def build(atlas: dict) -> dict[str, np.ndarray]:
    axis = ((np.arange(SIZE) + .5) / SIZE).astype(np.float32)
    u, v = np.meshgrid(axis, axis)
    cities = {c["id"]: c for c in atlas["cities"]}
    regions = {r["id"]: r for r in atlas["regions"]}
    provinces = atlas["provinces"]
    coast = land_distance(u, v)
    province = province_map(atlas, u, v)

    def field(getter, blur=9) -> np.ndarray:
        table = np.array([getter(p, regions[p["region"]]) for p in provinces], float)
        return ndimage.gaussian_filter(table[province], blur)

    amplitude = field(lambda p, r: RELIEF[r["relief"]][0], 14)
    level = field(lambda p, r: RELIEF[r["relief"]][1], 14)
    hills = fbm(u, v, 34, 101, 6)
    rolling = fbm(u, v, 9, 131, 3)
    inland = smooth(0, .02, coast)
    height = 1.2 + (level + rolling * 6 + np.maximum(hills + .25, -.12) * amplitude) * inland

    # Хребти.
    rugged = np.zeros_like(u)
    spine = ridged(u + fbm(u, v, 30, 151, 3) * .006, v + fbm(u, v, 30, 161, 3) * .006, 26, 171, 6)
    for chain in atlas["mountains"]:
        d = distance_to_lines([catmull_rom(chain["line"])]) + fbm(u, v, 20, 181, 4) * chain["width"] * .22
        body = smooth(chain["width"], chain["width"] * .12, d)
        foothill = smooth(chain["width"] * 1.7, chain["width"] * .8, d)
        rise = chain["height"] * body * (.42 + .72 * spine) + foothill * 14 * (.6 + hills)
        height = np.maximum(height, height * .4 + rise)
        rugged = np.maximum(rugged, body)

    # Скелясті узбережжя: Норска обривається просто в море, біля Барак-Варра стоїть стіна.
    by_id = {p["id"]: i for i, p in enumerate(provinces)}
    norsca = ndimage.gaussian_filter((province == by_id["norsca"]).astype(float), 5)
    height += norsca * smooth(.001, .006, coast) * (26 + 16 * spine)
    rugged = np.maximum(rugged, norsca * .75)
    gulf = ndimage.gaussian_filter((province == by_id["black_gulf"]).astype(float), 5)
    height += gulf * smooth(.0005, .004, coast) * (34 + 20 * spine)
    rugged = np.maximum(rugged, gulf * .8)
    # Сартоза: базальтові стовпи обриваються в море, а верх острова майже рівний.
    pirate = ndimage.gaussian_filter((province == by_id["sartosa"]).astype(float), 3)
    height += pirate * smooth(.0002, .0024, coast) * (13 + 5 * spine)
    rugged = np.maximum(rugged, pirate * .3)
    for name, lift in (("chaos_wastes", 26), ("hell_pit", 18), ("troll_country", 10)):
        mask = ndimage.gaussian_filter((province == by_id[name]).astype(float), 8)
        cracks = 1 - np.abs(fbm(u, v, 24, 201, 4)) * 3
        height += mask * inland * (spine * lift - smooth(.80, .97, cracks) * 12)
        rugged = np.maximum(rugged, mask * .55)

    # Столові гори й каньйони Безплідних земель: тераси зі скошеними краями.
    bad = ndimage.gaussian_filter((province == by_id["badlands"]).astype(float), 10)
    mesa = fbm(u, v, 22, 221, 6)
    terraces = smooth(.02, .09, mesa) * 17 + smooth(.24, .30, mesa) * 16 + smooth(.42, .47, mesa) * 12
    canyon = smooth(.04, .008, np.abs(fbm(u, v, 11, 241, 5))) * 17
    height += bad * inland * (terraces - canyon * .8)
    rugged = np.maximum(rugged, bad * .35)

    # Сільванія: улоговина з темним лісистим вінцем.
    centre = np.mean([x["at"] for x in atlas["cities"] if x["province"].startswith("sylvania")], axis=0)
    basin = np.hypot((u - centre[0]) / .078, (v - centre[1]) / .088)
    height = np.where(basin < 1.35, height + 15 * smooth(.72, .98, basin) * smooth(1.35, 1.05, basin) * (1 + hills)
                      - 3 * smooth(.8, .3, basin) * inland, height)

    # Атель-Лорен: зелена улоговина, захищена гірським вінцем.
    oak = cities["oak_of_ages"]["at"]
    bowl = np.hypot((u - oak[0] + .006) / .047, (v - oak[1] + .010) / .047) + fbm(u, v, 30, 401, 3) * .12
    height = np.where(bowl < 1.3, height * smooth(.55, 1.05, bowl) + (6 + hills * 5) * smooth(1.05, .55, bowl)
                      + 16 * smooth(.75, 1.0, bowl) * smooth(1.3, 1.08, bowl), height)
    rugged *= smooth(.6, 1.0, bowl)

    # Альбіон: туманне нагір'я з обривистим узбережжям.
    albion = ndimage.gaussian_filter((province == by_id["albion"]).astype(np.float32), 5)
    height += albion * smooth(.0004, .003, coast) * (12 + 22 * spine)
    rugged = np.maximum(rugged, albion * .4)

    # Болота майже плоскі.
    swamp = np.zeros_like(u)
    for wet in atlas["wetlands"]:
        d = np.hypot(u - wet["at"][0], v - wet["at"][1]) / wet["radius"] + fbm(u, v, 40, 261, 3) * .25
        swamp = np.maximum(swamp, smooth(1, .55, d))
    height = height * (1 - swamp * .93) + swamp * (.6 + fbm(u, v, 170, 281, 3) * 2.6) * (coast > 0)

    # Перевали: дно на заданій висоті, далі стрімкі стіни.
    for path in atlas["passes"]:
        d = distance_to_lines([catmull_rom(path["line"])]) + np.abs(fbm(u, v, 60, 301, 3)) * .0012
        wall = smooth(.0012, .0075, d)
        floor = path["floor"] + 30 + 3 * hills  # ущелину до дна ріже VectorPassCarver у блоках
        height = np.where(height > floor, floor + (height - floor) * wall, height)
        rugged *= .35 + .65 * smooth(0, .003, d)

    # Річкові долини.
    lines = {r["id"]: river_line(r, cities) for r in atlas["rivers"]}
    water = distance_to_lines(lines.values())
    valley = 2.2 + 26 * (np.maximum(water - .0012, 0) / .013) ** 1.35
    plains = distance_to_lines([lines[r["id"]] for r in atlas["rivers"] if r["kind"] != "Fjord"])
    gorge = 2.2 + 90 * (np.maximum(water - .0008, 0) / .008) ** 1.1
    height = np.where(plains <= water + 1e-9, np.minimum(height, valley + rugged * gorge), np.minimum(height, gorge))

    lake = np.zeros_like(u)
    for basin_lake in atlas["lakes"]:
        d = np.hypot(u - basin_lake["at"][0], v - basin_lake["at"][1]) / basin_lake["radius"] + fbm(u, v, 60, 321, 4) * .3
        height = np.where(d < 1.6, np.minimum(height, 2 + 40 * np.maximum(d - 1, 0) ** 1.3), height)
        height = np.where(d < 1, -basin_lake["depth"] * smooth(1, .5, d) - .8, height)
        lake = np.maximum(lake, (d < 1).astype(float))

    # Море: мілина біля берега, глибина далі.
    depth = -1.2 - 7 * smooth(0, .004, -coast) - 24 * smooth(.004, .06, -coast) + hills * 2.5
    shore = np.maximum(height, .8)
    height = np.where(coast < 0, np.minimum(depth, -1.2), np.where(lake > 0, height, np.where(swamp > .3, height, shore)))
    # М'яке стиснення замість зрізу: гострі вершини лишаються гострими й улазять у світ заввишки 256.
    height = np.where(height > 78, 78 + 42 * np.tanh((height - 78) / 52), height)
    height = np.clip(height, -48, 120)

    forest = field(lambda p, r: {**r["climate"], **p["climate"]}["forest"], 7)
    forest = np.clip(forest * (1.0 + 1.5 * fbm(u, v, 40, 341, 4)), 0, 1) * smooth(80, 45, height) * (coast > 0) * (1 - .6 * swamp)
    gloom = field(lambda p, r: {**r["climate"], **p["climate"]}["fog"], 9)
    return {"height": height, "coast": coast, "province": province, "forest": forest, "rugged": np.clip(rugged, 0, 1),
            "gloom": np.clip(gloom + swamp * .3, 0, 1), "river": np.clip(1 - water / .004, 0, 1), "swamp": swamp, "lake": lake}


def byte(values) -> np.ndarray:
    return np.clip(np.round(values * 255), 0, 255).astype(np.uint8)


def save(maps: dict[str, np.ndarray]) -> None:
    # Крок 1/16 блока: на око й на ходу рівно, а файл утричі менший.
    elevation = (np.round(maps["height"] * 16) * (HEIGHT_STEP // 16) + HEIGHT_ZERO).astype(np.uint16)
    Image.fromarray(elevation).save(FOLDER / "elevation.png", optimize=True)
    body = np.where(maps["coast"] < 0, 255, np.where(maps["lake"] > 0, 128, 0)).astype(np.uint8)
    Image.fromarray(np.dstack([byte(maps["river"]), byte(maps["swamp"]), body])).save(FOLDER / "hydrology.png", optimize=True)
    # Крок 8 замість 1: на око різниці немає, а файл утричі менший.
    coarse = lambda values: (byte(values) // 8 * 8).astype(np.uint8)
    Image.fromarray(np.dstack([maps["province"].astype(np.uint8), coarse(maps["forest"]), coarse(maps["rugged"]),
                               coarse(maps["gloom"])]), "RGBA").save(FOLDER / "biomes_strata.png", optimize=True)


def main() -> int:
    maps = build(load_atlas())
    save(maps)
    sizes = ", ".join(f"{p.name} {p.stat().st_size // 1024} КБ" for p in sorted(FOLDER.glob("*.png")))
    print(f"Карти {SIZE}x{SIZE}: {sizes}. Висоти від {maps['height'].min():.0f} до {maps['height'].max():.0f} блоків")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
