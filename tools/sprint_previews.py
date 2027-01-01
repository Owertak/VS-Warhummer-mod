"""Аркуші спринту 1: карта на K, коридор між столицями, плани мегастолиць. Запускає їх generate_previews.py."""
from __future__ import annotations

import json
import struct
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from generate_previews import ASSETS, ATLAS, CITIES, EXPORTER, GOLD, INK, MUTED, NAMES, PANEL, WORLDGEN, Labels, fit, font, halo, name, pictures, sheet

GUI = ASSETS / "textures" / "gui"
PARCHMENT = GUI / "oldworld_strategic_map.png"
CORRIDOR = ("altdorf", "middenheim")


def run(folder: Path, *arguments: str) -> None:
    program = EXPORTER / "bin" / "Release" / "net10.0" / "PreviewExport.dll"
    subprocess.run(["dotnet", str(program), str(WORLDGEN), str(folder / "colors.json"), str(folder), *arguments], check=True, stdout=subprocess.DEVNULL)


def map_picture(folder: Path, place: str, zoom: float, width: int, height: int) -> tuple[Image.Image, dict]:
    """Карта на K: пергамент, шар підписів від справжнього MapPainter і знаки після місяця симуляції."""
    run(folder, "map", place, str(zoom), str(width), str(height))
    scene = json.loads((folder / "map.json").read_text(encoding="utf-8"))
    x, y = scene["center"]
    parchment = Image.open(PARCHMENT).convert("RGB")
    box = (x - width / 2 / zoom, y - height / 2 / zoom, x + width / 2 / zoom, y + height / 2 / zoom)
    if zoom < 1:
        # Зменшення без згладжування дрібнить штрихи гір.
        parchment = parchment.resize((round(4096 * zoom),) * 2, Image.LANCZOS)
        box = tuple(v * zoom for v in box)
    picture = parchment.transform((width, height), Image.EXTENT, box, Image.BICUBIC).convert("RGBA")
    picture.alpha_composite(Image.open(folder / "overlay.png").convert("RGBA"))
    for icon in scene["icons"]:
        size = round(icon["size"])
        layer = Image.new("RGBA", picture.size)
        if icon["pulses"]:
            layer.paste(Image.open(GUI / "map" / "halo.png").convert("RGBA").resize((size * 2, size * 2)), (round(icon["x"] - size), round(icon["y"] - size)))
            picture.alpha_composite(layer)
            layer = Image.new("RGBA", picture.size)
        sign = Image.open(GUI / "map" / f"{icon['icon']}.png").convert("RGBA").resize((size, size), Image.LANCZOS)
        layer.paste(sign, (round(icon["x"] - size / 2), round(icon["y"] - size / 2)))
        picture.alpha_composite(layer)
    arrow = Image.open(folder / "arrow.png").convert("RGBA")
    at = tuple(round(v - 17) for v in scene["player"])
    if 0 <= at[0] < width - 34 and 0 <= at[1] < height - 34:
        picture.alpha_composite(arrow, at)
    return picture.convert("RGB"), scene


def wrap(draw, text: str, width: int, size: int) -> list[str]:
    lines, line = [], ""
    for word in text.split():
        longer = f"{line} {word}".strip()
        if draw.textlength(longer, font(size)) > width and line:
            lines.append(line)
            longer = word
        line = longer
    return [*lines, line]


def clean_map(_: Path) -> Image.Image:
    side = 2048
    image, draw = sheet(side + 80, side + 250, "Стратегічна карта Старого Світу",
                        "Пергамент 4096×4096 із гри, зменшений удвічі. Світ 280 000 × 280 000 блоків, один піксель карти це 68 блоків. Знаки й підписи накладено поверх: на самій картинці тексту немає.")
    chart = Image.open(PARCHMENT).convert("RGB").resize((side, side), Image.LANCZOS)
    pen = ImageDraw.Draw(chart)
    special = json.loads((WORLDGEN / "oldworld" / "special_world_sites.json").read_text(encoding="utf-8"))["sites"]
    signs = [(c["at"], f"crest-{c['id']}", name(c["nameKey"]), 40) for c in CITIES.values() if c["flagship"]] + [(s["at"], f"site-{s['icon']}", name(s["nameKey"]), 32) for s in special]
    signs += [(w["at"], "wood", name(w["nameKey"]), 32) for w in ATLAS["woods"]]
    labels = Labels(pen, side)
    for (u, v), icon, _, size in signs:
        x, y = round(u * side), round(v * side)
        sign = Image.open(GUI / "map" / f"{icon}.png").convert("RGBA").resize((size, size), Image.LANCZOS)
        chart.paste(sign, (x - size // 2, y - size // 2), sign)
        labels.block((x - size / 2, y - size / 2, x + size / 2, y + size / 2))
    for (u, v), _, title, size in signs:
        labels.put(u * side, v * side, title, 19 if size == 40 else 15, (255, 246, 220) if size == 40 else (255, 206, 130), size == 40, gap=size // 2 + 2, force=True)
    image.paste(chart, (40, 130))
    step = side * 50000 / 280000
    y = side + 190
    draw.line((40, y, 40 + step, y), GOLD, 4)
    for x in (40, 40 + step):
        draw.line((x, y - 8, x, y + 8), GOLD, 4)
    draw.text((56 + step, y), "50 000 блоків", INK, font(20), anchor="lm")
    return image


def ui_map(folder: Path) -> Image.Image:
    """Вікно карти 1920×1080 за розмірами GuiDialogStrategicMap. Кнопки тут спрощені, сама карта справжня."""
    width, height, side, gap, top, button = 1872, 1032, 290, 10, 42, 28
    image = Image.new("RGB", (1920, 1080), (58, 66, 58))
    draw = ImageDraw.Draw(image)
    left = up = 24
    draw.rectangle((left, up, left + width, up + height), (64, 53, 41), (30, 24, 18), 3)
    draw.text((left + 14, up + 17), NAMES["map-title"], INK, font(18, True), anchor="lm")
    draw.text((left + width - 20, up + 17), "×", INK, font(24), anchor="mm")
    map_width, map_height = width - side - 3 * gap, height - top - gap
    picture, scene = map_picture(folder, "tor_lithanel", 1.6, map_width, map_height)
    image.paste(picture, (left + gap, up + top))
    x, y, half = left + map_width + 2 * gap, up + top, (side - gap) // 2
    for i, key in enumerate(("map-button-me", "map-button-all", "map-button-corruption", "map-button-clear")):
        bx, by = x + i % 2 * (half + gap), y + i // 2 * (button + gap)
        draw.rounded_rectangle((bx, by, bx + half, by + button), 4, (96, 78, 58), (38, 30, 22), 2)
        draw.text((bx + half / 2, by + button / 2), NAMES[key], INK, font(13), anchor="mm")
    y += 2 * (button + gap)
    number = lambda value: f"{round(value):,}".replace(",", " ")
    info = NAMES["map-waypoint-info"].format(number(scene["distance"]), round(scene["walking"]), round(scene["riding"]), round(scene["barge"]))
    for line in info.split("\n"):
        draw.text((x, y), line, INK, font(15))
        y += 21
    y = up + top + 2 * (button + gap) + 92
    draw.text((x, y), NAMES["chronicle-title"], GOLD, font(18, True))
    y += 30
    bottom = up + height - gap
    draw.rectangle((x, y, x + side - 4, bottom), (44, 36, 28))
    y += 8
    for entry in scene["chronicle"]:
        lines = wrap(draw, entry["text"], side - 24, 14)
        if y + 22 + 18 * len(lines) > bottom - 4:
            break
        draw.text((x + 8, y), NAMES["chronicle-day"].format(round(entry["day"])), GOLD, font(13, True))
        for i, line in enumerate(lines):
            draw.text((x + 8, y + 19 + i * 18), line, INK, font(14))
        y += 28 + 18 * len(lines)
    return image


def corridor(folder: Path) -> Image.Image:
    side = 1560
    picture, scene = map_picture(folder, "+".join(CORRIDOR), 3.6, side, side)
    title = " ↔ ".join(name(CITIES[c]["nameKey"]) for c in CORRIDOR)
    near = sorted((s for s in scene["spots"] if s["off"] < 3500), key=lambda s: s["y"])
    villages = [s for s in near if s["kind"] == "Wayside"]
    posts = [s for s in near if s["kind"] == "Post"]
    span = f"{scene['span']:,.0f}".replace(",", " ")
    image, draw = sheet(side + 1020, side + 180, f"Коридор {title}",
                        f"{span} блоків навпростець. Уздовж шляху {len(villages)} сіл і замків та {len(posts)} заїздів, веж і застав. Праворуч те, що там справді збудовано.")
    image.paste(picture, (40, 130))
    inns = [s for s in posts if "Заїзд" in s["name"]]
    chosen = [*villages[:: max(1, len(villages) // 3)][:3], *inns[:1], *[s for s in posts if s not in inns][:: max(1, len(posts) // 3)][:2]]
    width, height = 470, 490
    shots = pictures(folder, [s["id"] for s in chosen], 2)
    for i, (spot, shot) in enumerate(zip(chosen, shots.values())):
        x, y = side + 64 + i % 2 * (width + 12), 130 + i // 2 * (height + 44)
        image.paste(fit(shot, width, height, 1.25), (x, y))
        halo(draw, (x + 12, y + 22), f"{i + 1}. {spot['name']}", INK, 20, True)
        px, py = 40 + spot["x"], 130 + spot["y"]
        draw.ellipse((px - 15, py - 15, px + 15, py + 15), (150, 30, 24), (250, 240, 214), 2)
        draw.text((px, py), str(i + 1), (255, 255, 255), font(18, True), anchor="mm")
    return image


def plan_picture(path: Path) -> Image.Image:
    data = path.read_bytes()
    width, height = struct.unpack("<ii", data[:8])
    return Image.frombytes("RGB", (width, height), data[8:])


def megacities(folder: Path) -> Image.Image:
    """Плани згори в одному масштабі та текстури з їхніми варіантами."""
    cities = ("altdorf", "middenheim", "nuln", "kislev", "couronne", "karaz_a_karak", "drakenhof", "marienburg")
    for i in range(0, 8, 4):
        run(folder, "top", *cities[i:i + 4])
    size, per_line = 620, 4
    image, draw = sheet(per_line * (size + 16) + 64, 1960, "Мегастолиці й текстури 64×64",
                        "Плани згори намальовано з тих самих креслень, що стоять у світі. Нижче текстури: праворуч від кожної її варіанти, щоб стіна не була шахівницею.")
    for i, city in enumerate(cities):
        x, y = 40 + i % per_line * (size + 16), 130 + i // per_line * (size + 52)
        plan = plan_picture(folder / f"{city}.top")
        blocks = plan.width
        image.paste(plan.resize((size, size), Image.LANCZOS), (x, y))
        halo(draw, (x + 14, y + 26), name(CITIES[city]["nameKey"]), INK, 26, True)
        draw.text((x + 4, y + size + 18), f"{blocks} × {blocks} блоків разом з околицею", MUTED, font(16), anchor="lm")
    top = 130 + 2 * (size + 52) + 20
    tile = 64
    parts = ("wall", "roof", "paving", "facade")
    titles = {"wall": "мур", "roof": "дах", "paving": "бруківка", "facade": "фасад"}
    for row, city in enumerate(cities):
        x0, y = 40 + row % 2 * 1290, top + 40 + row // 2 * (tile + 46)
        draw.text((x0, y + tile / 2), name(CITIES[city]["nameKey"]), INK, font(17), anchor="lm")
        x = x0 + 130
        for part in parts:
            files = sorted((ASSETS / "textures" / "block" / "city" / city).glob(f"{part}*.png"))
            files = [f for f in files if f.stem == part or f.stem[len(part) + 1:].isdigit()]
            draw.text((x, y - 12), titles[part], MUTED, font(13), anchor="lm")
            for file in files:
                back = Image.new("RGBA", (tile, tile), PANEL + (255,))
                back.alpha_composite(Image.open(file).convert("RGBA"))
                image.paste(back.convert("RGB"), (x, y))
                x += tile
            x += 14
    return image


SHEETS = {
    "map": ("sprint1_strategic_map_clean.png", clean_map),
    "map_ui": ("sprint1_strategic_map_ui.png", ui_map),
    "corridor": ("sprint1_corridor_23k_zoom.png", corridor),
    "megacities": ("sprint1_megacities_and_textures64.png", megacities),
}
