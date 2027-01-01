#!/usr/bin/env python3
"""Малює чотири аркуші прев'ю Етапу 2 у docs/previews/.

    python tools/generate_previews.py             усі аркуші
    python tools/generate_previews.py textures    лише один: textures, architecture, relief, cities

Міста й рельєф рахує той самий C#-код, що й у грі (tools/PreviewExport), тому потрібен .NET 10 SDK.
Картинки не потрапляють у мод, у ZIP їх немає.
"""
import json
import re
import struct
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import settlement_blocks
from generate_oldworld_maps import river_line
from shape_render import Scene

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld"
WORLDGEN = ASSETS / "worldgen"
CONTINENT = WORLDGEN / "oldworld"
EXPORTER = ROOT / "tools" / "PreviewExport"
OUTPUT = ROOT / "docs" / "previews"

PAPER, INK, MUTED, PANEL = (24, 26, 31), (236, 230, 214), (165, 160, 148), (36, 39, 46)
GOLD = (224, 184, 92)
ATLAS = json.loads((CONTINENT / "atlas.json").read_text(encoding="utf-8"))
NAMES = json.loads((ASSETS / "lang" / "uk.json").read_text(encoding="utf-8"))
CITIES = {c["id"]: c for c in ATLAS["cities"]}
PARTS = ("wall", "trim", "base", "facade", "frame", "loophole", "roof", "floor", "paving", "lane", "window", "banner")
# Ракурс: чверть оберту й за потреби висота, на якій зрізати скелю над печерою.
VIEWS = {"barak_varr": "barak_varr@0@24"}
VILLAGES = ("reikland_mill_village", "fjord_longhouses", "dryad_grove", "miragliano_villa",
            "drakenhof_hamlet", "mammoth_hunters", "couronne_manor", "iron_claw_camp")
# Повздовжній розріз: Великий Океан, Бретонія, Сірі гори, Рейкланд, Фаушлаг, Сільванія, Край Світу.
PROFILE = ((0.06, 0.52), "@couronne", "@parravon", "@ubersreik", "@altdorf", "@middenheim", "@talabheim", "@drakenhof", "@karaz_a_karak")


def name(key: str) -> str:
    return NAMES[key.removeprefix("wholdworld:")]


@lru_cache(None)
def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    for file in (("DejaVuSans-Bold.ttf", "arialbd.ttf") if bold else ("DejaVuSans.ttf", "arial.ttf")):
        try:
            return ImageFont.truetype(file, size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def sheet(width: int, height: int, title: str, subtitle: str) -> tuple[Image.Image, ImageDraw.ImageDraw]:
    image = Image.new("RGB", (width, height), PAPER)
    draw = ImageDraw.Draw(image)
    draw.text((40, 26), title, INK, font(40, True))
    draw.text((42, 80), subtitle, MUTED, font(20))
    return image, draw


def halo(draw, at, text: str, fill, size: int, bold: bool = False, anchor: str = "lm") -> None:
    draw.text(at, text, fill, font(size, bold), anchor=anchor, stroke_width=max(2, size // 8), stroke_fill=(18, 20, 24))


# --- C#-експортер ----------------------------------------------------------------------------------
def palette() -> dict[str, list[int]]:
    """Колір блока для ізометрії: середній колір його текстури, решта з PreviewExport/colors.json."""
    def average(path: str) -> list[int]:
        picture = ASSETS / "textures" / "block" / f"{path}.png"
        if path.startswith("city/") and not picture.exists():
            # Мале місто позичає пересічні картинки в сусіда.
            _, town, part = path.split("/")
            donor = json.loads((WORLDGEN / "oldworld" / "cities" / f"{town}.json").read_text(encoding="utf-8"))["textures"]["donor"]
            picture = ASSETS / "textures" / "block" / "city" / donor / f"{part}.png"
        pixels = np.asarray(Image.open(picture).convert("RGBA")).reshape(-1, 4)
        return [int(v) for v in pixels[pixels[:, 3] > 0][:, :3].mean(axis=0)]

    table = json.loads((EXPORTER / "colors.json").read_text(encoding="utf-8"))
    colors = {key: [int(value[i:i + 2], 16) for i in (1, 3, 5)] for key, value in table.items()}
    families = {"city_roof": "roof", "city_step": "paving", "city_slab": "paving", "city_merlon": "wall", "city_window": "window",
                "city_banner": "banner", "city_pillar": "trim", "city_rail": "base"}
    for city in CITIES:
        colors |= {f"city_block-{part}-{city}": average(f"city/{city}/{part}") for part in PARTS[:10]}
        colors |= {f"{family}|{city}": average(f"city/{city}/{part}") for family, part in families.items()}
    return colors


def export(folder: Path, command: str, *arguments: str) -> None:
    subprocess.run(["dotnet", str(EXPORTER / "bin" / "Release" / "net10.0" / "PreviewExport.dll"), str(WORLDGEN), str(folder / "colors.json"), str(folder),
                    command, *arguments], check=True, stdout=subprocess.DEVNULL)


def build_exporter(folder: Path) -> None:
    subprocess.run(["dotnet", "build", str(EXPORTER), "-c", "Release", "--nologo", "-v", "q"], check=True, stdout=subprocess.DEVNULL)
    (folder / "colors.json").write_text(json.dumps(palette()), encoding="utf-8")


def pictures(folder: Path, places: list[str], workers: int = 4) -> dict[str, Image.Image]:
    """Ізометрія поселень. Місця ділимо між кількома процесами."""
    views = [VIEWS.get(p, p) for p in places]
    with ThreadPoolExecutor(workers) as pool:
        list(pool.map(lambda part: export(folder, "city", *part), [views[i::workers] for i in range(workers) if views[i::workers]]))
    return {place: read_picture(folder / f"{place}.rgb") for place in places}


def read_picture(path: Path) -> Image.Image:
    data = path.read_bytes()
    return Image.frombytes("RGB", struct.unpack("<ii", data[:8]), data[8:])


def fit(picture: Image.Image, width: int, height: int, zoom: float = 1.0) -> Image.Image:
    """Вписує картинку в рамку, прибравши порожнє небо навколо."""
    pixels = np.asarray(picture).astype(int)
    filled = np.abs(pixels - pixels[0, 0]).sum(axis=2) > 12
    rows, columns = np.flatnonzero(filled.any(axis=1)), np.flatnonzero(filled.any(axis=0))
    cut = picture.crop((columns[0], rows[0], columns[-1] + 1, rows[-1] + 1))
    scale = min(width / cut.width, height / cut.height) * zoom
    cut = cut.resize((round(cut.width * scale), round(cut.height * scale)), Image.LANCZOS)
    frame = Image.new("RGB", (width, height), tuple(int(v) for v in pixels[0, 0]))
    frame.paste(cut, ((width - cut.width) // 2, (height - cut.height) // 2))
    return frame


# --- аркуш 1: текстури -----------------------------------------------------------------------------
def texture_sheet(_: Path) -> Image.Image:
    size, gap, label, row = 64, 4, 190, 76
    column = label + len(PARTS) * (size + gap) + 30
    states: dict[str, list[str]] = {}
    for city in ATLAS["cities"]:
        states.setdefault(city["styleId"], []).append(city["id"])
    columns: list[list] = [[], []]
    for style, ids in sorted(states.items(), key=lambda s: -len(s[1])):
        min(columns, key=lambda c: sum(46 + row * len(i) for _, i in c)).append((style, ids))
    materials = sorted(p.stem for p in (ASSETS / "textures" / "block" / "material").glob("*.png"))
    per_line = (2 * column - 40) // (size + 58)
    top = 175 + max(sum(46 + row * len(i) for _, i in c) for c in columns)
    image, draw = sheet(2 * column + 60, top + 60 + -(-len(materials) // per_line) * 96 + 20, "Текстури 32×32",
                        f"{len(CITIES)} міст по {len(PARTS)} власних текстур і {len(materials)} спільних матеріалів. Усе намальовано кодом.")

    def tile(path: str, x: int, y: int) -> None:
        texture = Image.open(ASSETS / "textures" / "block" / f"{path}.png").convert("RGBA")
        tinted = Image.new("RGBA", texture.size, PANEL + (255,))
        tinted.alpha_composite(texture)
        image.paste(tinted.convert("RGB").resize((size, size), Image.NEAREST), (x, y))

    titles = ("мур", "оздоба", "цоколь", "фасад", "каркас", "бійниця", "дах", "підлога", "бруківка", "провулок", "вікно", "прапор")
    for i, blocks in enumerate(columns):
        x, y = 40 + i * column, 150
        for j, title in enumerate(titles):
            draw.text((x + label + j * (size + gap) + size / 2, 134), title, MUTED, font(13), anchor="mm")
        for style, ids in blocks:
            region = next(r for r in ATLAS["regions"] if r["styleId"] == style)
            draw.text((x, y + 8), name(region["nameKey"]), GOLD, font(22, True))
            y += 46
            for city in ids:
                draw.text((x, y + size / 2), name(CITIES[city]["nameKey"]), INK, font(16), anchor="lm")
                for j, part in enumerate(PARTS):
                    tile(f"city/{city}/{part}", x + label + j * (size + gap), y)
                y += row
    draw.text((40, top), "Матеріали пам'яток", GOLD, font(22, True))
    for i, material in enumerate(materials):
        x, y = 40 + i % per_line * (size + 58), top + 44 + i // per_line * 96
        tile(f"material/{material}", x, y)
        draw.text((x + size / 2, y + size + 10), material.replace("_", " ")[:17], MUTED, font(11), anchor="mm")
    return image


# --- карта -----------------------------------------------------------------------------------------
STOPS = ((-48, (22, 42, 72)), (-10, (46, 86, 118)), (-0.5, (92, 138, 156)), (0, (118, 146, 92)), (16, (142, 156, 100)), (40, (150, 134, 100)),
         (70, (132, 120, 112)), (95, (206, 206, 208)), (122, (255, 255, 255)))


def heights(folder: Path) -> np.ndarray:
    data = np.fromfile(folder / "world.bin", dtype="<f4")
    side = int(len(data) ** 0.5)
    return data.reshape(side, side)


def shade(height: np.ndarray, side: int, tint: np.ndarray | None = None) -> Image.Image:
    high = np.asarray(Image.fromarray(height).resize((side, side), Image.BICUBIC))
    # Тіні рахуємо зі зглаженого рельєфу, інакше дрібний шум забиває гори.
    gy, gx = np.gradient(high)
    light = np.clip(0.92 - (gx + gy) * 0.055, 0.35, 1.45)
    color = np.dstack([np.interp(high, [s[0] for s in STOPS], [s[1][k] for s in STOPS]) for k in range(3)])
    land = high > 0
    if tint is not None:
        color = np.where(land[..., None], color * 0.45 + tint * 0.55, color)
    color = np.where(land[..., None], color * light[..., None], color)
    coast = land ^ (np.roll(land, 1, 0) & np.roll(land, -1, 0) & np.roll(land, 1, 1) & np.roll(land, -1, 1))
    color[coast & land] = color[coast & land] * 0.45
    return Image.fromarray(np.clip(color, 0, 255).astype(np.uint8))


def draw_lines(draw, folder: Path, side: int, scale: float) -> None:
    for river in ATLAS["rivers"]:
        if river["kind"] != "Fairway":
            draw.line([(u * side, v * side) for u, v in river_line(river, CITIES)], (74, 128, 166), max(2, round(river["width"] / 9 * scale)), joint="curve")
    for line in (folder / "roads.txt").read_text().splitlines():
        width, *points = line.split()
        path = [tuple(float(v) * side for v in p.split(",")) for p in points]
        if int(width) > 4 and len(path) > 1:
            draw.line(path, (92, 66, 40), max(1, round(2 * scale)), joint="curve")


class Labels:
    """Розставляє підписи так, щоб вони не лізли один на одного."""

    def __init__(self, draw, side: int):
        self.draw, self.side, self.taken = draw, side, []

    def block(self, box) -> None:
        self.taken.append(box)

    def put(self, x: float, y: float, text: str, size: int, fill, bold=False, gap: int = 9, force=False) -> bool:
        w, h = self.draw.textlength(text, font(size, bold)), size
        spots = [(x + gap, y - h / 2), (x - gap - w, y - h / 2), (x - w / 2, y - gap - h), (x - w / 2, y + gap),
                 (x + gap, y - h - 3), (x + gap, y + 3), (x - gap - w, y - h - 3), (x - gap - w, y + 3)]
        if gap == 0:
            spots = [(x - w / 2, y - h / 2 + d) for d in (0, -h, h, -2 * h, 2 * h, -3 * h, 3 * h)]
        for left, up in spots:
            box = (left - 2, up - 1, left + w + 2, up + h + 2)
            inside = box[0] > 4 and box[1] > 4 and box[2] < self.side - 4 and box[3] < self.side - 4
            if inside and not any(box[0] < t[2] and t[0] < box[2] and box[1] < t[3] and t[1] < box[3] for t in self.taken):
                break
        else:
            if not force:
                return False
            left, up = spots[0]
            box = (left, up, left + w, up + h)
        halo(self.draw, (left, up + h / 2), text, fill, size, bold)
        self.block(box)
        return True


def centroids() -> dict[str, tuple[float, float]]:
    """Де підписати край: посеред його міст, а розкиданий по карті край біля столиці."""
    region = {p["id"]: p["region"] for p in ATLAS["provinces"]}
    groups: dict[str, list] = {}
    for city in ATLAS["cities"]:
        groups.setdefault(region[city["province"]], []).append(city)
    centers = {}
    for key, cities in groups.items():
        points = np.array([c["at"] for c in cities])
        capital = max(cities, key=lambda c: (c["flagship"], c["tier"]))
        centers[key] = tuple(points.mean(axis=0) if points.std(axis=0).max() < 0.1 else capital["at"])
    return centers


def label_map(draw, side: int, scale: float, *, passes: bool) -> None:
    labels = Labels(draw, side)
    dots = {}
    for city in sorted(ATLAS["cities"], key=lambda c: (-c["flagship"], -c["tier"])):
        x, y, r = city["at"][0] * side, city["at"][1] * side, (7 if city["flagship"] else 4.5) * scale
        draw.ellipse((x - r, y - r, x + r, y + r), (196, 44, 38) if city["flagship"] else (240, 226, 190), (20, 18, 16), 2)
        dots[city["id"]] = (x, y)
        labels.block((x - r, y - r, x + r, y + r))
    centers = centroids()
    for region in ATLAS["regions"]:
        if region["id"] in centers:
            u, v = centers[region["id"]]
            labels.put(u * side, v * side - 34 * scale, name(region["nameKey"]).upper(), round(17 * scale), GOLD, True, gap=0, force=True)
    for sea in ATLAS["seas"]:
        labels.put(sea["at"][0] * side, sea["at"][1] * side, name(sea["nameKey"]), round(20 * scale), (170, 206, 226), gap=0)
    for city in sorted(ATLAS["cities"], key=lambda c: (-c["flagship"], -c["tier"])):
        labels.put(*dots[city["id"]], name(city["nameKey"]), round((16 if city["flagship"] else 13) * scale), INK, city["flagship"], gap=round(10 * scale), force=True)
    if passes:
        for way in ATLAS["passes"]:
            line = [(u * side, v * side) for u, v in way["line"]]
            draw.line(line, (255, 214, 120), max(2, round(3 * scale)))
            x, y = line[len(line) // 2]
            labels.put(x, y, name(way["nameKey"]), round(13 * scale), (255, 214, 120), gap=round(12 * scale), force=True)
        for ridge in ATLAS["mountains"]:
            x, y = (v * side for v in ridge["line"][len(ridge["line"]) // 3])
            labels.put(x, y, name(ridge["nameKey"]), round(14 * scale), (222, 222, 228), gap=0)


# --- аркуш 2: карта держав і будівлі ----------------------------------------------------------------
REGION_COLORS = ("#b0483f", "#8d6bb0", "#4f7fb8", "#5d5a66", "#c8923c", "#5f9a4e", "#9db7cc", "#d2b34e", "#3f8f6d", "#cf7a48", "#8b3a50", "#8c7a3a")


def architecture_sheet(folder: Path) -> Image.Image:
    side = 1500
    image, draw = sheet(side + 1500, side + 640, "Держави й архітектура Старого Світу",
                        f"Карта: {len(ATLAS['regions'])} країв, {len(CITIES)} міст, {len(ATLAS['villages'])} сіл. Праворуч села, унизу блоки з власними формами.")
    provinces = np.asarray(Image.open(CONTINENT / "biomes_strata.png").convert("RGBA"))[..., 0]
    regions = [r["id"] for r in ATLAS["regions"]]
    colors = np.array([[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in REGION_COLORS], float)
    lookup = np.zeros((256, 3))
    for i, province in enumerate(ATLAS["provinces"]):
        lookup[i] = colors[regions.index(province["region"]) % len(colors)]
    tint = np.asarray(Image.fromarray(lookup[provinces].astype(np.uint8)).resize((side, side), Image.NEAREST)).astype(float)
    chart = shade(heights(folder), side, tint)
    pen = ImageDraw.Draw(chart)
    draw_lines(pen, folder, side, 0.8)
    label_map(pen, side, 0.95, passes=False)
    image.paste(chart, (40, 130))

    width, height = 690, 366
    for i, (place, picture) in enumerate(pictures(folder, list(VILLAGES)).items()):
        x, y = side + 80 + i % 2 * (width + 20), 130 + i // 2 * (height + 12)
        image.paste(fit(picture, width, height, 1.35), (x, y))
        village = next(v for v in ATLAS["villages"] if v["id"] == place)
        halo(draw, (x + 12, y + 20), name(village["nameKey"]), INK, 20, True)
        halo(draw, (x + 12, y + 44), "біля: " + name(CITIES[village["parent"]]["nameKey"]), INK, 14)

    shapes = sorted(key for key in settlement_blocks.shapes() if "/city_" not in key)
    cell, per_line = 116, (image.width - 80) // 116
    draw.text((40, side + 150), f"Спеціальні блоки: {len(shapes)} власних форм", GOLD, font(24, True))
    for i, key in enumerate(shapes):
        x, y = 40 + i % per_line * cell, side + 196 + i // per_line * (cell + 20)
        image.paste(Scene(cell - 6, cell - 6, 62).shape(key).image().convert("RGB"), (x, y))
        draw.text((x + cell / 2 - 3, y + cell + 2), re.sub(r"^.*settlement/", "", key).replace("_", " ").replace("/", " ")[:19], MUTED, font(10), anchor="mm")
    return image


# --- аркуш 3: рельєф --------------------------------------------------------------------------------
def relief_sheet(folder: Path) -> Image.Image:
    side, chart_height = 2300, 420
    height = heights(folder)
    image, draw = sheet(side + 80, side + chart_height + 330, "Рельєф Старого Світу й Норски",
                        "Тіні рельєфу, узбережжя, річки, тракти й перевали. Жовті лінії це гірські проходи, червоні точки це столиці.")
    chart = shade(height, side)
    pen = ImageDraw.Draw(chart)
    draw_lines(pen, folder, side, 1.2)
    label_map(pen, side, 1.35, passes=True)
    image.paste(chart, (40, 130))

    points = [tuple(CITIES[p[1:]]["at"]) if isinstance(p, str) else p for p in PROFILE]
    steps = np.array([np.hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(points, points[1:])])
    along = np.concatenate([[0], np.cumsum(steps)])
    where = np.linspace(0, along[-1], side)
    u, v = (np.interp(where, along, [p[k] for p in points]) for k in (0, 1))
    n = len(height)
    line = height[np.clip((v * n).astype(int), 0, n - 1), np.clip((u * n).astype(int), 0, n - 1)]
    top, base = side + 200, side + 200 + chart_height * 0.76
    unit = (base - top) / 135
    draw.text((40, side + 146), "Профіль висот: Великий Океан, Бретонія, Сірі гори, Рейкланд, Фаушлаг, Сільванія, гори Краю Світу", GOLD, font(22, True))
    for level in (0, 40, 80, 120):
        y = base - level * unit
        draw.line((40, y, 40 + side, y), (62, 66, 76), 1)
        draw.text((46, y - 11), f"{level:+d}" if level else "рівень моря", MUTED, font(14), anchor="lm")
    for i, h in enumerate(line):
        x, y = 40 + i, base - h * unit
        if h < 0:
            draw.line((x, base, x, y), (58, 100, 132))
        draw.line((x, y, x, base + 48 * unit), tuple(int(np.interp(h, [s[0] for s in STOPS], [s[1][k] for s in STOPS])) for k in range(3)) if h > 0 else (70, 66, 62))
    for point, at in zip(PROFILE[1:], along[1:]):
        x = 40 + at / along[-1] * side
        i = min(side - 1, int(x - 40))
        y = base - max(0, float(line[max(0, i - 6):i + 7].max())) * unit
        draw.line((x, y - 26, x, y), INK, 2)
        halo(draw, (min(x, side - 60), y - 38), name(CITIES[point[1:]]["nameKey"]), INK, 17, True, "mm")
    return image


# --- аркуш 4: столиці ------------------------------------------------------------------------------
def city_sheet(folder: Path) -> Image.Image:
    flagships = [c for c in ATLAS["cities"] if c["flagship"]]
    width, height, per_line = 900, 640, 4
    image, draw = sheet(per_line * (width + 16) + 64, -(-len(flagships) // per_line) * (height + 76) + 140, "Шістнадцять столиць",
                        "Ті самі креслення, які гра ставить у світі. Під назвою міста його власні пам'ятки.")
    for i, (place, picture) in enumerate(pictures(folder, [c["id"] for c in flagships]).items()):
        x, y = 40 + i % per_line * (width + 16), 130 + i // per_line * (height + 76)
        image.paste(fit(picture, width, height, 1.18), (x, y))
        plan = json.loads((CONTINENT / "cities" / f"{place}.json").read_text(encoding="utf-8"))
        halo(draw, (x + 16, y + 30), name(CITIES[place]["nameKey"]), INK, 32, True)
        marks = list(dict.fromkeys(name(mark["nameKey"]) for mark in plan["landmarks"] if mark.get("nameKey")))
        text = ""
        for mark in marks:
            longer = f"{text}, {mark}" if text else mark
            if draw.textlength(longer, font(17)) > width - 10:
                break
            text = longer
        draw.text((x + 4, y + height + 22), text, MUTED, font(17), anchor="lm")
    return image


SHEETS = {
    "textures": ("stage2_textures_32x32.png", texture_sheet),
    "architecture": ("stage2_architecture_and_map.png", architecture_sheet),
    "relief": ("stage2_relief_topography.png", relief_sheet),
    "cities": ("stage2_unique_cities_showcase.png", city_sheet),
}


def main() -> int:
    import sprint_previews  # він сам бере звідси рамки й підписи, тому не на початку файла

    sheets = SHEETS | sprint_previews.SHEETS
    wanted = sys.argv[1:] or list(sheets)
    unknown = set(wanted) - set(sheets)
    if unknown:
        raise SystemExit(f"Невідомий аркуш: {', '.join(unknown)}. Є: {', '.join(sheets)}")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temporary:
        folder = Path(temporary)
        if set(wanted) != {"textures"}:
            build_exporter(folder)
        if {"relief", "architecture"} & set(wanted):
            export(folder, "world")
        for key in wanted:
            file, make = sheets[key]
            picture = make(folder)
            # 256 кольорів утричі легші, а на око різниці немає. Карті ж палітра губить рідкі барви гербів.
            if not key.startswith("map"):
                picture = picture.quantize(256, dither=Image.Dither.FLOYDSTEINBERG)
            picture.save(OUTPUT / file, optimize=True)
            print(f"docs/previews/{file}: {picture.width}x{picture.height}")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
