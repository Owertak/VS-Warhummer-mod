#!/usr/bin/env python3
"""Малює стратегічну карту на K: пергамент 4096×4096, герби міст і знаки 64×64.

    python tools/generate_strategic_map.py          усе (близько хвилини)
    python tools/generate_strategic_map.py icons    лише герби й знаки

Карта складається з восьми шарів: пергамент, батиметрія, берегова штриховка, барви земель, тінь рельєфу з AO,
гравюри гір, лісів і боліт, річки з берегами, рамка з Розою Вітрів. Тексту на ній немає: підписи малює гра мовою гравця.
Генератор детермінований і читає ті самі elevation.png, hydrology.png та biomes_strata.png, що й світ.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

import settlement_textures as paint

ROOT = Path(__file__).resolve().parent.parent
ASSETS = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld"
WORLD = ASSETS / "worldgen" / "oldworld"
GUI = ASSETS / "textures" / "gui"
SIZE = 4096
ICON = 64
FINE = 8  # знаки малюються у вісім разів більшими й зменшуються: краї виходять рівні

INK = np.array([58, 36, 20], np.float32)
PAPER = np.array([226, 205, 160], np.float32)
SEA = np.array([150, 168, 160], np.float32)
DEEP = np.array([92, 116, 120], np.float32)
GOLD, IRON = (214, 170, 84), (78, 66, 58)


# ---------- Знаки 64×64 ----------

# Власні малюнки карти в тій самій сітці 32×32, що й герби: c коло, p багатокутник, l лінія, мінус вирізає.
GLYPHS = {
    "village": "p 4 16 11 9 18 16;p 6 16 16 16 16 25 6 25;p 15 19 22 12 29 19;p 17 19 27 19 27 26 17 26;-p 9 19 12 19 12 25 9 25;-p 20 21 23 21 23 26 20 26",
    "castle": "p 5 9 7 9 7 11 9 11 9 9 11 9 11 14 21 14 21 9 23 9 23 11 25 11 25 9 27 9 27 27 5 27;-p 13 20 16 17 19 20 19 27 13 27",
    "ruin": "p 5 27 5 12 8 9 10 14 12 13 12 27;p 15 27 15 20 18 18 20 22 22 21 22 27;p 24 27 24 9 27 12 28 27;-p 7 16 9 16 9 20 7 20",
    "camp": "p 16 6 27 26 5 26;-p 16 15 20 26 12 26;l 2 14 4 17 9;l 2 18 4 15 9",
    "inn": "p 7 12 21 12 21 27 7 27;l 3 21 15 26 15 26 23 21 23;c 9 11 3;c 14 9 4;c 19 11 3;-l 2 11 16 11 24;-l 2 17 16 17 24",
    "tower": "p 9 6 12 6 12 8 15 8 15 6 17 6 17 8 20 8 20 6 23 6 23 12 21 14 21 27 11 27 11 14 9 12;-p 14 21 18 21 18 27 14 27;-p 15 14 17 14 17 18 15 18",
    "shrine": "p 16 5 27 14 25 14 25 27 7 27 7 14 5 14;-p 12 27 12 18 16 14 20 18 20 27;l 2 16 17 16 25;l 2 13 20 19 20",
    "hatch": "c 16 17 11;-c 16 17 8;l 2 10 13 22 13;l 2 9 18 23 18;l 2 13 9 13 25;l 2 19 9 19 25",
    "bridge": paint.MOTIFS["bridge"],
    "wild": "p 16 5 23 15 20 15 26 23 18 23 18 28 14 28 14 23 6 23 12 15 9 15",
    "wood": "p 11 5 17 14 14 14 19 22 13 22 13 27 9 27 9 22 3 22 8 14 5 14;p 22 9 27 17 25 17 29 24 24 24 24 28 20 28 20 24 18 24 21 20 18 14",
    "unknown": "l 5 10 11 12 7 17 6 21 9 20 14 16 17 16 20;c 16 26 2.6",
    "player": "c 16 9 5;p 7 27 9 17 13 15 19 15 23 17 25 27",
    "waypoint": "l 3 10 4 10 29;p 11 5 27 9 11 17",
    "scroll": "p 8 7 24 7 24 25 8 25;c 8 8 3;c 24 24 3;-l 1.5 11 12 21 12;-l 1.5 11 16 21 16;-l 1.5 11 20 18 20",
    "caravan": "p 5 12 9 7 22 7 26 12 26 19 5 19;c 10 22 4.5;c 22 22 4.5;-c 10 22 2;-c 22 22 2;-l 1.5 12 8 12 18;-l 1.5 19 8 19 18",
    "coach": "p 9 8 22 8 25 13 23 20 9 20;-p 12 11 15 11 15 15 12 15;-p 17 11 20 11 20 15 17 15;c 10 23 4;c 22 23 4;-c 10 23 1.8;-c 22 23 1.8;l 2 4 14 9 15",
    "pilgrims": "c 11 9 3.5;p 6 27 8 14 14 14 16 27;c 21 11 3;p 17 27 18 16 24 16 26 27;l 2 27 7 27 28;l 2 24 10 30 10",
    "gold": "p 7 22 10 15 22 15 25 22;p 10 14 12 8 20 8 22 14;c 8 25 2;c 16 25 2;c 24 25 2",
    "refugees": "c 10 11 3;p 6 26 7 15 13 15 14 26;c 20 13 2.6;p 17 26 17 17 23 17 24 26;p 22 14 29 15 28 21 23 20",
    "raiders": "l 3 6 26 24 6;l 3 26 26 8 6;p 20 4 28 4 27 12;p 12 4 4 4 5 12;c 16 21 4",
    "star": "l 2.5 16 3 16 29;l 2.5 3 16 29 16;l 2.5 7 7 25 25;l 2.5 25 7 7 25;c 16 16 5;p 16 1 19 6 13 6;p 16 31 19 26 13 26;p 1 16 6 13 6 19;p 31 16 26 13 26 19",
    "fleur": paint.MOTIFS["lily"],
    "plague": paint.CHAOS["nurgle"][1],
    "comet": "p 22 4 24 10 30 10 25 14 27 20 22 16 17 20 19 14 14 10 20 10;p 18 15 3 29 12 15;p 20 18 10 30 16 17",
    "monument": "p 13 24 14 8 16 4 18 8 19 24;p 8 24 24 24 26 28 6 28;-l 1.5 16 10 16 20",
    "ogre": "c 16 11 6;p 5 27 7 17 12 15 20 15 25 17 27 27;-c 13.5 10 1.2;-c 18.5 10 1.2;-l 2 12 14 20 14;c 16 23 3",
    "goat": "p 12 12 20 12 19 22 16 27 13 22;l 3 13 12 7 4;l 3 19 12 25 4;l 2 7 4 4 9;l 2 25 4 28 9;-c 14 16 1.1;-c 18 16 1.1",
    "mug": "p 7 10 21 10 20 27 8 27;l 3 21 14 26 15 25 22 20 23;c 9 9 3.5;c 14 7 4;c 19 9 3.5",
    "sword": "p 16 3 18 7 18 19 14 19 14 7;p 9 19 23 19 23 21.5 9 21.5;p 14.8 21 17.2 21 17.2 27 14.8 27;c 16 28 2",
    "grail": paint.MOTIFS["chalice"],
    "spider": "c 16 18 5;c 16 11 3;l 1.7 12 16 5 10;l 1.7 11 18 4 17;l 1.7 12 21 5 26;l 1.7 20 16 27 10;l 1.7 21 18 28 17;l 1.7 20 21 27 26;l 1.7 13 14 9 6;l 1.7 19 14 23 6",
    "spiral": "c 16 16 12;-c 16 16 9.5;c 18 17 8;-c 18 17 5.6;c 16.5 16 3.6",
    "moon": "c 15 16 11;-c 20 13 9",
    "tree": "p 15 29 15 18 8 12 10 11 15 15 15 6 17 6 17 13 23 8 24 10 17 18 17 29;c 9 10 3;c 16 5 3;c 24 8 3;l 2 11 29 21 29",
}
# Колір кола: мирне місце, небезпека, подія, загін.
TONES = {
    "calm": ((206, 180, 128), (62, 40, 24)), "danger": ((70, 34, 30), (232, 206, 160)), "event": ((138, 24, 20), (248, 224, 168)),
    "march": ((52, 74, 88), (240, 224, 184)), "friend": ((44, 92, 62), (246, 236, 200)), "site": ((60, 42, 78), (240, 212, 130)),
}
ICON_TONES = {
    **dict.fromkeys(("village", "castle", "inn", "tower", "shrine", "bridge", "wild", "wood", "scroll", "monument"), "calm"),
    **dict.fromkeys(("ruin", "camp", "hatch", "raiders"), "danger"),
    **dict.fromkeys(("caravan", "coach", "pilgrims", "gold", "refugees"), "march"),
    **dict.fromkeys(("player", "waypoint"), "friend"),
    "unknown": "calm", "sword": "danger",
}


def glyph(name: str) -> Image.Image:
    """Маска малюнка на полотні ICON×FINE."""
    scale = ICON * FINE / 32
    image = Image.new("L", (ICON * FINE, ICON * FINE))
    draw = ImageDraw.Draw(image)
    for command in (GLYPHS.get(name) or paint.MOTIFS[name]).split(";"):
        fill = 0 if command.startswith("-") else 255
        kind, *values = command.lstrip("-").split()
        v = [float(value) for value in values]
        if kind == "c":
            draw.ellipse([(v[0] - v[2]) * scale, (v[1] - v[2]) * scale, (v[0] + v[2]) * scale, (v[1] + v[2]) * scale], fill=fill)
        elif kind == "p":
            draw.polygon([value * scale for value in v], fill=fill)
        else:
            draw.line([value * scale for value in v[1:]], fill=fill, width=int(v[0] * scale), joint="curve")
    return image


def rgb(color) -> np.ndarray:
    return np.array(color if not isinstance(color, str) else [int(color[i:i + 2], 16) for i in (1, 3, 5)], np.float32)


def outline(kind: str) -> Image.Image:
    """Обрис щита: кожен народ тримає свій."""
    side = ICON * FINE
    image = Image.new("L", (side, side))
    draw = ImageDraw.Draw(image)
    s = side / 64
    if kind == "round":
        draw.ellipse([5 * s, 5 * s, 59 * s, 59 * s], fill=255)
    elif kind == "octagon":
        draw.polygon([v * s for v in (21, 4, 43, 4, 60, 21, 60, 43, 43, 60, 21, 60, 4, 43, 4, 21)], fill=255)
    elif kind == "triangle":
        draw.polygon([v * s for v in (4, 8, 32, 13, 60, 8, 52, 34, 32, 61, 12, 34)], fill=255)
    elif kind == "square":
        draw.rounded_rectangle([7 * s, 7 * s, 57 * s, 57 * s], 9 * s, fill=255)
    elif kind == "jagged":
        draw.polygon([v * s for v in (6, 10, 16, 5, 24, 11, 32, 3, 40, 11, 48, 5, 58, 10, 55, 36, 44, 47, 40, 55, 32, 62, 24, 53, 18, 49, 8, 35)], fill=255)
    else:
        bottom = 62 if kind == "heater" else 63
        waist = {"heater": 36, "kite": 24}[kind]
        right = [(57 - (25 if kind == "heater" else 25) * ((t / 20) ** (2.3 if kind == "heater" else 1.5)), waist + (bottom - waist) * t / 20) for t in range(21)]
        points = [(7, 5), (57, 5), *right, *[(64 - x, y) for x, y in reversed(right)]]
        draw.polygon([(x * s, y * s) for x, y in points], fill=255)
    return image


def relief(mask: np.ndarray, strength: float = 1.0) -> np.ndarray:
    """Світло згори ліворуч на краях маски."""
    soft = ndimage.gaussian_filter(mask, FINE * 0.8)
    return np.clip((np.roll(soft, (-FINE // 2, -FINE // 2), (0, 1)) - np.roll(soft, (FINE // 2, FINE // 2), (0, 1))) * strength, -1, 1)


def emboss(image: np.ndarray, mask: np.ndarray, color, depth: float = 0.35) -> np.ndarray:
    """Кладе опуклий малюнок із тінню."""
    shadow = ndimage.gaussian_filter(np.roll(mask, (FINE, FINE), (0, 1)), FINE)
    image = image * (1 - 0.45 * np.clip(shadow - mask, 0, 1))[..., None]
    face = rgb(color) * (1 + depth * relief(mask))[..., None]
    return image * (1 - mask[..., None]) + face * mask[..., None]


def finish(color: np.ndarray, alpha: np.ndarray) -> Image.Image:
    rgba = np.dstack([np.clip(color, 0, 255), np.clip(alpha, 0, 1) * 255]).astype(np.uint8)
    # Зменшуємо з урахуванням прозорості, інакше край потемніє.
    return Image.fromarray(rgba).convert("RGBa").resize((ICON, ICON), Image.Resampling.LANCZOS).convert("RGBA")


def shield(field, mark, name: str, kind: str, gold: bool, half=None, second=None) -> Image.Image:
    """half: колір другої половини розтятого щита; second: колір фігури «<motif>_second» поверх головної."""
    body = np.asarray(outline(kind), np.float32) / 255
    inner = ndimage.binary_erosion(body > 0.5, iterations=int(FINE * 3.4)).astype(np.float32)
    side = ICON * FINE
    y, x = np.mgrid[0:side, 0:side] / side
    grain = paint.noise(f"shield-{name}-{field}", 9)
    grain = np.asarray(Image.fromarray((grain * 255).astype(np.uint8)).resize((side, side), Image.Resampling.BICUBIC), np.float32) / 255
    rim = rgb(GOLD if gold else IRON) * (1.0 + 0.5 * relief(body - inner, 1.3) + 0.12 * (0.5 - y))[..., None]
    cloth = rgb(field) if half is None else np.where((x > 0.5)[..., None], rgb(half), rgb(field))
    face = cloth * (0.98 + 0.22 * (0.5 - y) + 0.14 * np.sin(x * math.pi) - 0.1 + 0.16 * (grain - 0.5))[..., None]
    image = rim * (1 - inner[..., None]) + face * inner[..., None]
    image *= (1 - 0.5 * np.clip(ndimage.gaussian_filter(1 - inner, FINE * 1.2) * inner, 0, 1))[..., None]
    for figure, color in ((name, mark), *([(name + "_second", second)] if second else [])):
        charge = glyph(figure).resize((int(side * 0.66), int(side * 0.66)), Image.Resampling.LANCZOS)
        canvas = Image.new("L", (side, side))
        canvas.paste(charge, ((side - charge.width) // 2, int(side * (0.13 if kind in ("heater", "kite", "triangle") else 0.17))))
        image = emboss(image, np.asarray(canvas, np.float32) / 255 * inner, color)
    return finish(image, body)


def token(name: str, tone: str) -> Image.Image:
    """Кругла печатка: подія, загін, місце."""
    field, mark = TONES[tone]
    side = ICON * FINE
    y, x = (np.mgrid[0:side, 0:side] + 0.5) / side - 0.5
    radius = np.hypot(x, y)
    body, inner = (radius < 0.47).astype(np.float32), (radius < 0.405).astype(np.float32)
    grain = ndimage.gaussian_filter(np.random.default_rng(sum(map(ord, name))).random((side, side)), FINE * 1.6)
    grain = (grain - grain.mean()) / grain.std()
    image = rgb(GOLD if tone in ("event", "site") else IRON) * (1 + 0.5 * relief(body - inner, 1.3) - 0.25 * y)[..., None]
    image = image * (1 - inner[..., None]) + rgb(field) * (1.02 - 0.3 * y + 0.035 * grain)[..., None] * inner[..., None]
    image *= (1 - 0.5 * np.clip(ndimage.gaussian_filter(1 - inner, FINE) * inner, 0, 1))[..., None]
    drawing = glyph(name).resize((int(side * 0.7), int(side * 0.7)), Image.Resampling.LANCZOS)
    canvas = Image.new("L", (side, side))
    canvas.paste(drawing, ((side - drawing.width) // 2, (side - drawing.height) // 2))
    return finish(emboss(image, np.asarray(canvas, np.float32) / 255 * inner, mark), body)


def halo() -> Image.Image:
    y, x = (np.mgrid[0:ICON, 0:ICON] + 0.5) / ICON * 2 - 1
    radius = np.hypot(x, y)
    alpha = np.exp(-((radius - 0.72) / 0.13) ** 2) * 0.95 + np.clip(0.8 - radius, 0, 1) * 0.35
    alpha *= np.clip((1 - radius) * 8, 0, 1)
    return Image.fromarray(np.dstack([np.full_like(alpha, 232), 74 + 70 * alpha, 40 * np.ones_like(alpha), alpha * 255]).astype(np.uint8))


SHIELDS = {"norsca": "round", "dwarf": "octagon", "skaven": "triangle", "greenskin": "jagged", "orc": "jagged", "wood_elf": "kite", "athel": "kite", "eonir": "kite", "chaos": "round", "kislev": "kite"}


# Силуети менших міст на полі 32×32: замок, форт, карак, порт і звичайне місто.
TOWNS = {
    "castle": "p 5 27 5 12 8 12 8 15 10 15 10 12 12 12 12 27;p 20 27 20 12 22 12 22 15 24 15 24 12 27 12 27 27;p 11 27 11 17 13 17 13 19 15 19 15 17 17 17 17 19 19 19 19 17 21 17 21 27;p 14 11 16 5 18 11;l 1.5 16 5 16 17",
    "fort": "p 4 13 10 13 10 10 13 10 13 13 19 13 19 10 22 10 22 13 28 13 25 27 7 27",
    "karak": "p 3 27 13 7 16 12 19 7 29 27;-p 13 27 13 20 16 17 19 20 19 27",
    "port": "c 16 8 3;-c 16 8 1;l 2.6 16 10 16 26;l 2.4 11 14 21 14;l 2.6 7 19 9 24 16 27 23 24 25 19",
    "town": "p 5 27 5 17 10 12 15 17 15 27;p 17 27 17 12 22 6 27 12 27 27;-p 9 21 11 21 11 27 9 27",
}


GLYPHS.update({f"town_{kind}": path for kind, path in TOWNS.items()})


def town_kind(city: dict) -> str:
    layout = city["layoutType"]
    if "dwarfs" in city["styleId"]:
        return "karak"
    if city.get("portSide") or "Harbour" in layout or "Cliff" in layout and "southern" in city["styleId"]:
        return "port"
    if any(word in layout for word in ("Fort", "Redoubt", "Bastion", "Crag", "Star", "Camp", "Hold")):
        return "fort"
    if any(word in layout for word in ("Castle", "Court", "Keep", "Citadel", "Abbey", "Crown", "Mere")):
        return "castle"
    return "town"


def town(field: str, mark: str, kind: str) -> Image.Image:
    """Менше місто: квадратний щиток кольору держави з обрисом того, чим воно є."""
    return shield(field, mark, f"town_{kind}", "square", False)


def save_icons() -> int:
    folder = GUI / "map"
    folder.mkdir(parents=True, exist_ok=True)
    atlas = json.loads((WORLD / "atlas.json").read_text(encoding="utf-8"))
    jobs = {}
    for city in atlas["cities"]:
        look = json.loads((WORLD / "cities" / f"{city['id']}.json").read_text(encoding="utf-8"))["textures"]
        kind = next((shape for word, shape in SHIELDS.items() if word in city["styleId"]), "heater")
        if city["flagship"]:
            jobs[f"crest-{city['id']}"] = (shield, look["banner"][0], look["banner"][1], look["motif"], kind, city["tier"] >= 3, *look["banner"][2:])
        else:
            jobs[f"crest-{city['id']}"] = (town, look["banner"][0], look["banner"][1], town_kind(city))
    data = ROOT / "src" / "WarhammerOldWorld" / "data"
    for event in json.loads((data / "world_events.json").read_text(encoding="utf-8")):
        jobs[event["icon"]] = (token, event["icon"], "event")
    for name, tone in ICON_TONES.items():
        jobs[name] = (token, name, tone)
    for site in json.loads((WORLD / "special_world_sites.json").read_text(encoding="utf-8"))["sites"]:
        jobs[f"site-{site['icon']}"] = (token, site["icon"], "site")
    for name, (draw, *arguments) in jobs.items():
        draw(*arguments).save(folder / f"{name}.png")
    halo().save(folder / "halo.png")
    for old in folder.glob("*.png"):
        if old.stem not in jobs and old.stem != "halo":
            old.unlink()
    return len(jobs) + 1


# ---------- Пергамент ----------

def smooth(edge0: float, edge1: float, value):
    t = np.clip((value - edge0) / (edge1 - edge0), 0, 1)
    return t * t * (3 - 2 * t)


def clouds(cells: int, seed: int) -> np.ndarray:
    """Плавний шум 0..1 на всю карту."""
    small = np.random.default_rng(seed).random((cells + 3, cells + 3)).astype(np.float32)
    return np.clip(ndimage.zoom(small, (SIZE + 8) / (cells + 3) * 1.02, order=3, prefilter=True)[4:SIZE + 4, 4:SIZE + 4], 0, 1)


def blur(image: np.ndarray, radius: float) -> np.ndarray:
    """Широке розмиття рахується на зменшеній картинці: різниці не видно, а швидше вдесятеро."""
    step = max(1, int(radius // 4))
    if step == 1:
        return ndimage.gaussian_filter(image, radius)
    small = image[:SIZE // step * step, :SIZE // step * step].reshape(SIZE // step, step, SIZE // step, step).mean((1, 3))
    return np.asarray(Image.fromarray(ndimage.gaussian_filter(small, radius / step).astype(np.float32)).resize((SIZE, SIZE), Image.Resampling.BICUBIC))


def blend(image: np.ndarray, color, amount: np.ndarray) -> np.ndarray:
    amount = np.asarray(amount, np.float32)[..., None]
    return image * (1 - amount) + np.asarray(color, np.float32) * amount


def multiply(image: np.ndarray, amount: np.ndarray) -> np.ndarray:
    return image * np.asarray(amount, np.float32)[..., None]


def parchment() -> np.ndarray:
    tone = clouds(7, 1) * 0.5 + clouds(23, 2) * 0.3 + clouds(90, 3) * 0.2
    fibre = ndimage.gaussian_filter(np.random.default_rng(4).random((SIZE, SIZE)).astype(np.float32), (0.7, 3.2)) - 0.5
    paper = PAPER * (0.90 + 0.20 * tone + 0.42 * fibre)[..., None]
    stain = smooth(0.60, 0.72, clouds(16, 5)) * (1 - smooth(0.72, 0.86, clouds(16, 5)))
    return blend(paper, (176, 140, 88), stain * 0.20)


def seas(image: np.ndarray, sea: np.ndarray, away: np.ndarray, height: np.ndarray) -> np.ndarray:
    """Батиметрія ступенями, як на старих гравюрах, і лінії прибою, що рідшають від берега."""
    depth = np.clip(-height / 34, 0, 1)
    steps = np.floor(depth * 5) / 5 * 0.65 + depth * 0.35
    water = SEA * (1 - steps[..., None]) + DEEP * steps[..., None]
    wash = image * 0.42 + water * 0.62
    image = np.where(sea[..., None], wash, image)
    offset, gap, strength = 4.0, 5.0, 0.62
    for _ in range(7):
        line = np.clip(1.15 - np.abs(away - offset), 0, 1)
        image = blend(image, INK * 0.9 + 30, line * sea * strength)
        offset, gap, strength = offset + gap, gap * 1.3, strength * 0.74
    # Коротка горизонтальна штриховка впритул до берега, місцями обірвана.
    rows = (np.arange(SIZE)[:, None] % 5 == 0)
    reach = 9 + 14 * clouds(200, 6)
    image = blend(image, INK, rows * sea * (away < reach) * 0.42)
    edges = np.abs(np.diff(np.floor(depth * 5), axis=1, prepend=0)) + np.abs(np.diff(np.floor(depth * 5), axis=0, prepend=0))
    return blend(image, INK, (edges > 0) * sea * 0.13)


# Ельфійські ліси на карті зеленіші за імперські: їхню межу видно з першого погляду.
ENCHANTED = {"athel_loren", "laurelorn"}


def lands(image: np.ndarray, land: np.ndarray, strata: np.ndarray, marsh: np.ndarray) -> np.ndarray:
    """Барви провінцій за кліматом: сніг, степ, ліс, пустка, гниле болото."""
    atlas = json.loads((WORLD / "atlas.json").read_text(encoding="utf-8"))
    regions = {region["id"]: region for region in atlas["regions"]}
    table = np.zeros((256, 3), np.float32)
    for index, province in enumerate(atlas["provinces"]):
        region = regions[province["region"]]
        climate = {**region["climate"], **province.get("climate", {})}
        heat, rain = climate["temperature"], climate.get("rainfall", 0.5)
        color = np.array([200, 186, 136], np.float32)
        color += (np.array([206, 166, 104]) - color) * smooth(12, 24, heat) * (1 - 0.5 * rain)
        color += (np.array([158, 172, 118]) - color) * smooth(0.45, 0.95, rain) * (1 - smooth(18, 28, heat)) * 0.8
        color += (np.array([222, 220, 212]) - color) * smooth(3, -9, heat)
        if region["id"] in ENCHANTED:
            color += (np.array([104, 158, 112]) - color) * 0.72
        if region["corruptionRate"] > 0:
            color += (np.array([142, 120, 116]) - color) * min(0.75, 0.45 + region["corruptionRate"] * 0.2)
        table[index] = color
    tint = table[strata[..., 0]]
    # Межі провінцій розпливаються, наче акварель.
    tint = np.dstack([blur(tint[..., i], 16) for i in range(3)])
    forest = blur(strata[..., 1].astype(np.float32) / 255, 3)
    tint = tint * (1 - 0.34 * forest[..., None]) + np.array([86, 104, 58]) * 0.34 * forest[..., None]
    tint = blend(tint, (116, 122, 84), np.clip(marsh, 0, 1) * 0.6)
    wash = (0.50 + 0.18 * clouds(40, 8)) * land
    return blend(image, 0, wash * 0) * (1 - wash[..., None]) + (image / PAPER) * tint * 1.06 * wash[..., None]


def shading(height: np.ndarray, land: np.ndarray) -> np.ndarray:
    """Світло з північного заходу на трьох масштабах і затінені долини."""
    surface = np.maximum(height, 0)
    light = np.zeros_like(surface)
    for radius, weight in ((1.2, 0.55), (4, 1.3), (12, 2.4)):
        level = blur(surface, radius)
        light += weight * (np.roll(level, (-1, -1), (0, 1)) - np.roll(level, (1, 1), (0, 1)))
    hollow = surface - blur(surface, 22)
    shade = 1 + np.clip(light / 36, -0.34, 0.20) + np.clip(hollow / 190, -0.16, 0.08)
    return np.where(land, shade, 1)


def stamps(kind: str) -> list[tuple[np.ndarray, np.ndarray]]:
    """Штампи гравера: (чорнило, папір, що закриває лінії позаду)."""
    random = np.random.default_rng({"peak": 11, "crag": 12, "pine": 13, "oak": 14, "marsh": 15, "dead": 16}[kind])
    result = []
    for _ in range(14):
        w, h = {"peak": (66, 56), "crag": (38, 28), "pine": (9, 15), "oak": (12, 12), "marsh": (20, 9), "dead": (11, 15)}[kind]
        f = 6
        ink, body = Image.new("L", (w * f, h * f)), Image.new("L", (w * f, h * f))
        di, db = ImageDraw.Draw(ink), ImageDraw.Draw(body)
        jitter = lambda amount: float(random.uniform(-amount, amount))
        if kind in ("peak", "crag"):
            top = (w * (0.5 + jitter(0.08)), h * (0.06 + abs(jitter(0.08))))
            left = [(w * 0.03, h * 0.97)] + [(top[0] * t + w * 0.03 * (1 - t) + jitter(w * 0.035), h * 0.97 + (top[1] - h * 0.97) * t ** 0.9) for t in (0.3, 0.55, 0.8)]
            right = [(w * 0.97 * (1 - t) + top[0] * t + jitter(w * 0.035), h * 0.97 + (top[1] - h * 0.97) * t ** 0.9) for t in (0.78, 0.5, 0.25)] + [(w * 0.97, h * 0.97)]
            scaled = lambda points: [(x * f, y * f) for x, y in points]
            db.polygon(scaled([*left, top, *right]), fill=255)
            di.line(scaled([*left, top, *right]), fill=255, width=int(f * 1.25), joint="curve")
            # Тіньовий схил: косі штрихи від хребта вниз праворуч.
            ridge = [(top[0], top[1]), (top[0] + w * 0.03 + jitter(1), h * 0.34), (top[0] - w * 0.04 + jitter(1), h * 0.58), (top[0] + w * 0.03, h * 0.86)]
            di.line(scaled(ridge), fill=210, width=int(f * 0.8), joint="curve")
            count = 11 if kind == "peak" else 6
            for i in range(count):
                t = (i + 0.6) / count
                y = top[1] + (h * 0.88 - top[1]) * t
                x = np.interp(y, [p[1] for p in ridge], [p[0] for p in ridge])
                edge = top[0] + (w * 0.97 - top[0]) * (y - top[1]) / (h * 0.91)
                length = (edge - x) * random.uniform(0.55, 0.92)
                di.line(scaled([(x, y), (x + length, y + length * 0.42)]), fill=190, width=int(f * 0.62))
            for i in range(3):
                x = left[1][0] + (top[0] - left[1][0]) * (i + 0.6) / 4
                di.line(scaled([(x + 1, h * (0.78 - i * 0.12)), (x + w * 0.05, h * (0.92 - i * 0.1))]), fill=110, width=int(f * 0.5))
        elif kind == "pine":
            x = w / 2
            di.line([x * f, h * 0.8 * f, x * f, h * f], fill=255, width=f)
            for i, (y, half) in enumerate(((0.05, 0.22), (0.27, 0.34), (0.5, 0.45))):
                points = [(x + jitter(0.3), h * y), (x + w * half, h * (y + 0.34)), (x - w * half, h * (y + 0.34))]
                db.polygon([(a * f, b * f) for a, b in points], fill=255)
                di.polygon([(a * f, b * f) for a, b in points], outline=255, width=int(f * 0.8))
                di.polygon([(x * f, h * (y + 0.06) * f), ((x + w * half) * f, h * (y + 0.34) * f), (x * f, h * (y + 0.34) * f)], fill=185)
        elif kind == "oak":
            x = w / 2
            di.line([x * f, h * 0.65 * f, x * f, h * f], fill=255, width=int(f * 1.1))
            for cx, cy, r in ((0.3, 0.48, 0.25), (0.7, 0.48, 0.25), (0.5, 0.3, 0.28)):
                box = [(w * (cx - r) + jitter(0.3)) * f, h * (cy - r) * f, w * (cx + r) * f, h * (cy + r) * f]
                db.ellipse(box, fill=255)
                di.ellipse(box, outline=235, width=int(f * 0.75))
            db.rectangle([w * 0.3 * f, h * 0.35 * f, w * 0.7 * f, h * 0.62 * f], fill=255)
            di.rectangle([w * 0.32 * f, h * 0.36 * f, w * 0.68 * f, h * 0.55 * f], fill=0)
            di.chord([w * 0.38 * f, h * 0.28 * f, w * 0.92 * f, h * 0.72 * f], -50, 95, fill=170)
        elif kind == "dead":
            x = w / 2
            for a, b in (((x, h), (x + jitter(1), h * 0.3)), ((x, h * 0.6), (w * 0.12, h * 0.25)), ((x, h * 0.5), (w * 0.9, h * 0.15)), ((x, h * 0.3), (w * 0.35, h * 0.02))):
                di.line([a[0] * f, a[1] * f, b[0] * f, b[1] * f], fill=255, width=f)
        else:
            for row, (y, x0, x1) in enumerate(((0.55, 0.15, 0.85), (0.78, 0.0, 0.6), (0.96, 0.3, 1.0))):
                di.line([w * x0 * f, h * y * f, w * x1 * f, h * y * f], fill=220, width=int(f * 0.8))
            for i in range(3):
                x = w * (0.32 + 0.16 * i) + jitter(1)
                di.line([x * f, h * 0.52 * f, (x + (i - 1) * 1.8) * f, h * 0.06 * f], fill=255, width=int(f * 0.8))
        down = lambda image: np.asarray(image.resize((w, h), Image.Resampling.LANCZOS), np.float32) / 255
        result.append((down(ink), down(body)))
    return result


def scatter(density: np.ndarray, step: int, seed: int) -> list[tuple[int, int]]:
    """Точки рідкою сіткою зі зсувом: рівномірно, але без рядів."""
    random = np.random.default_rng(seed)
    cells = SIZE // step
    gy, gx = np.mgrid[0:cells, 0:cells]
    x = ((gx + 0.5 * (gy % 2) + random.uniform(0.1, 0.9, gx.shape)) * step).astype(int) % SIZE
    y = ((gy + random.uniform(0.1, 0.9, gy.shape)) * step).astype(int).clip(0, SIZE - 1)
    keep = random.random(gx.shape) < density[y, x]
    return list(zip(x[keep].tolist(), y[keep].tolist()))


def engrave(image: np.ndarray, height: np.ndarray, land: np.ndarray, strata: np.ndarray, marsh: np.ndarray, water: np.ndarray, keep_clear: np.ndarray) -> np.ndarray:
    mountain = blur(strata[..., 2].astype(np.float32) / 255, 3)
    forest = blur(strata[..., 1].astype(np.float32) / 255, 4)
    gloom = blur(strata[..., 3].astype(np.float32) / 255, 8)
    dry = land & ~water & (ndimage.distance_transform_edt(land) > 7)
    free = np.where(dry, 1 - keep_clear, 0)
    high = smooth(55, 120, blur(height, 5)) * smooth(0.35, 0.6, mountain)
    low = smooth(0.25, 0.5, mountain) * (1 - high)
    bog = smooth(0.25, 0.55, blur(marsh, 3))
    cold = np.zeros_like(forest)
    cold[:] = smooth(0.34, 0.20, np.arange(SIZE) / SIZE)[:, None]
    woods = smooth(0.34, 0.62, forest) * (1 - high) * (1 - low * 0.8) * (1 - bog)
    marks = []
    for kind, density, step, seed in (
            ("peak", high * 0.97 * free, 33, 21), ("crag", low * 0.55 * free, 27, 22), ("marsh", bog * 0.8 * free, 19, 23),
            ("pine", woods * np.clip(cold + 0.35 + 0.4 * (clouds(60, 31) - 0.5), 0, 1) * free, 10, 24),
            ("oak", woods * np.clip(0.75 - cold, 0, 1) * (1 - gloom * 0.5) * free, 11, 25), ("dead", woods * smooth(0.45, 0.8, gloom) * 0.5 * free, 15, 26)):
        marks += [(y, x, kind) for x, y in scatter(density, step, seed)]
    library = {kind: stamps(kind) for kind in ("peak", "crag", "pine", "oak", "marsh", "dead")}
    random = np.random.default_rng(27)
    under = image.copy()
    for y, x, kind in sorted(marks):
        ink, body = library[kind][random.integers(14)]
        h, w = ink.shape
        x0, y0 = x - w // 2, y - h + 2
        if x0 < 0 or y0 < 0 or x0 + w > SIZE or y0 + h > SIZE:
            continue
        place = image[y0:y0 + h, x0:x0 + w]
        # Папір усередині гори чистий і трохи світліший: лінії сусідів позаду не просвічують.
        clean = np.minimum(under[y0:y0 + h, x0:x0 + w] * 1.10, 250)
        lit = clean if kind != "pine" and kind != "oak" else clean * np.array([0.86, 0.93, 0.78])
        place[:] = place * (1 - body[..., None]) + lit * body[..., None]
        place[:] = place * (1 - ink[..., None] * 0.82) + INK * ink[..., None] * 0.82
    print(f"  гравюри: {len(marks)}")
    return image


def curve(points: list[tuple[float, float]], steps: int = 6) -> list[tuple[float, float]]:
    """Catmull-Rom, як і русла у світі: без зламів на поворотах."""
    p = np.array([points[0], *points, points[-1]], float)
    out = []
    for a, b, c, d in zip(p, p[1:], p[2:], p[3:]):
        for t in np.arange(steps) / steps:
            out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t ** 2 + (3 * b - a - 3 * c + d) * t ** 3)))
    return [*out, tuple(p[-1])]


def rivers(image: np.ndarray, land: np.ndarray, lake: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Річки за тими самими точками, що й русла у світі. Повертає ще й смугу, де не стоять дерева."""
    spline = json.loads((WORLD / "rivers_splines.json").read_text(encoding="utf-8"))["rivers"]
    atlas = json.loads((WORLD / "atlas.json").read_text(encoding="utf-8"))
    at = {city["id"]: city["at"] for city in atlas["cities"]}
    fine = 2
    bank, water = Image.new("L", (SIZE * fine, SIZE * fine)), Image.new("L", (SIZE * fine, SIZE * fine))
    lines = {}
    for river in spline:
        points = [at.get(p[1:], None) if isinstance(p, str) else p for p in river["points"]]
        lines[river["id"]] = [(p[0] * SIZE * fine, p[1] * SIZE * fine) for p in points if p]
    for river in spline:
        line = lines[river["id"]]
        if river["into"]:
            # Притока закінчується за кілька пікселів від головної річки: з'єднуємо ближчий кінець.
            gap, end, mouth = min((math.dist(line[end], other), end, other) for end in (0, -1) for other in curve(lines[river["into"]]))
            line = [mouth, *line] if end == 0 else [*line, mouth]
        line = curve(line)
        for picture, extra in ((bank, 2.4), (water, 0)):
            draw = ImageDraw.Draw(picture)
            count = len(line) - 1
            for i, (a, b) in enumerate(zip(line, line[1:])):
                width = (1.8 + 2.4 * min(1, i / max(6, count * 0.8))) * fine * (1.0 if river["kind"] == "River" else 0.7) + extra
                draw.line([*a, *b], fill=255, width=round(width))
                draw.ellipse([b[0] - width / 2, b[1] - width / 2, b[0] + width / 2, b[1] + width / 2], fill=255)
    down = lambda picture: np.asarray(picture.resize((SIZE, SIZE), Image.Resampling.BOX), np.float32) / 255
    bank, water = down(bank) * land, down(water) * land
    image = blend(image, INK, np.clip(bank - water, 0, 1) * 0.8)
    image = blend(image, (104, 134, 140), water * 0.95)
    shore = ndimage.binary_dilation(lake) & ~lake
    image = blend(image, (136, 158, 154), lake * 0.85)
    image = blend(image, INK, shore * 0.8)
    return image, np.clip(ndimage.maximum_filter(bank, 7) + ndimage.binary_dilation(lake, iterations=4), 0, 1)


def compass(image: np.ndarray, at: tuple[int, int], radius: int) -> np.ndarray:
    """Роза Вітрів без літер і легкі румби, що розходяться морем."""
    fine = 4
    side = radius * 2 + 40
    ink, gold = Image.new("L", (side * fine, side * fine)), Image.new("L", (side * fine, side * fine))
    di, dg = ImageDraw.Draw(ink), ImageDraw.Draw(gold)
    c = side * fine / 2
    ring = lambda r, width: di.ellipse([c - r * fine, c - r * fine, c + r * fine, c + r * fine], outline=255, width=int(width * fine))
    for r, width in ((radius * 0.72, 1.6), (radius * 0.66, 0.9), (radius * 0.30, 1.2)):
        ring(r, width)
    for i in range(72):
        a = i * math.pi / 36
        r0, r1 = radius * 0.66, radius * (0.72 if i % 2 else 0.695)
        di.line([c + math.sin(a) * r0 * fine, c - math.cos(a) * r0 * fine, c + math.sin(a) * r1 * fine, c - math.cos(a) * r1 * fine], fill=255, width=fine)
    for turn, length, half in ((math.pi / 8, 0.46, 0.06), (math.pi / 4, 0.64, 0.10), (0, 0.98, 0.135)):
        for i in range(4 if turn != math.pi / 8 else 8):
            a = turn + i * (math.pi / 2 if turn != math.pi / 8 else math.pi / 4)
            tip = (c + math.sin(a) * radius * length * fine, c - math.cos(a) * radius * length * fine)
            for sign in (-1, 1):
                b = a + sign * math.pi / 4
                side_point = (c + math.sin(b) * radius * half * 1.5 * fine, c - math.cos(b) * radius * half * 1.5 * fine)
                polygon = [c, c, *tip, *side_point]
                dg.polygon(polygon, fill=255)
                di.polygon(polygon, fill=0)
                if sign > 0:
                    di.polygon(polygon, fill=215)
                di.line([*side_point, *tip, c, c], fill=255, width=int(fine * 1.3))
    # Північ позначено короною з трьох зубців замість літери.
    n = c - radius * 1.0 * fine
    di.polygon([c - 9 * fine, n + 2 * fine, c - 9 * fine, n - 9 * fine, c - 4 * fine, n - 4 * fine, c, n - 12 * fine, c + 4 * fine, n - 4 * fine, c + 9 * fine, n - 9 * fine, c + 9 * fine, n + 2 * fine], fill=255)
    down = lambda picture: np.asarray(picture.resize((side, side), Image.Resampling.LANCZOS), np.float32) / 255
    x0, y0 = at[0] - side // 2, at[1] - side // 2
    place = image[y0:y0 + side, x0:x0 + side]
    place[:] = blend(place, (226, 196, 130), down(gold) * 0.92)
    place[:] = blend(place, INK, down(ink) * 0.9)
    return image


def rhumbs(image: np.ndarray, sea: np.ndarray, at: tuple[int, int]) -> np.ndarray:
    lines = Image.new("L", (SIZE, SIZE))
    draw = ImageDraw.Draw(lines)
    for i in range(32):
        a = i * math.pi / 16
        draw.line([at[0], at[1], at[0] + math.sin(a) * SIZE * 1.5, at[1] - math.cos(a) * SIZE * 1.5], fill=255 if i % 4 == 0 else 140, width=1)
    return blend(image, INK, np.asarray(lines, np.float32) / 255 * sea * 0.20)


def ships(image: np.ndarray, away: np.ndarray, sea: np.ndarray) -> np.ndarray:
    """Вітрильники й морські змії в порожньому морі, як у старих картографів."""
    spots = ((0.175, 0.385, "ship"), (0.145, 0.665, "serpent"), (0.52, 0.055, "serpent"), (0.055, 0.545, "ship"), (0.36, 0.955, "ship"), (0.06, 0.205, "ship"))
    for u, v, kind in spots:
        x, y, f, w, h = int(u * SIZE), int(v * SIZE), 5, 92, 72
        if x - w // 2 < 40 or y + h // 2 > SIZE - 40 or away[y, x] < 70 or not sea[y, x]:
            continue
        ink, body = Image.new("L", (w * f, h * f)), Image.new("L", (w * f, h * f))
        di, db = ImageDraw.Draw(ink), ImageDraw.Draw(body)
        p = lambda *values: [value * f for value in values]
        if kind == "ship":
            hull = p(14, 48, 22, 62, 66, 62, 80, 44, 70, 50, 24, 50)
            db.polygon(hull, fill=255)
            di.polygon(hull, outline=255, width=2 * f)
            for line in ((20, 54, 72, 54), (24, 58, 68, 58)):
                di.line(p(*line), fill=170, width=f)
            for mast, top, half in ((32, 16, 10), (48, 8, 13), (63, 20, 8)):
                di.line(p(mast, top - 4, mast, 50), fill=255, width=int(1.4 * f))
                di.polygon(p(mast, top - 4, mast - 9, top - 1, mast, top + 1), fill=230)
                for y0, grow in ((top + 2, 0.8), (top + 16, 1.0)):
                    sail = p(mast - half * grow, y0, mast + half * grow, y0, mast + half * grow + 3, y0 + 12, mast - half * grow + 1, y0 + 12)
                    db.polygon(sail, fill=255)
                    di.polygon(sail, outline=255, width=int(1.3 * f))
                    for i in range(3):
                        sx = mast + half * grow * (0.35 + 0.2 * i)
                        di.line(p(sx, y0 + 2, sx + 2, y0 + 11), fill=150, width=int(0.8 * f))
        else:
            for cx, r in ((22, 11), (44, 9), (62, 7)):
                db.ellipse(p(cx - r, 56 - r, cx + r, 56 + r), fill=255)
                di.arc(p(cx - r, 56 - r, cx + r, 56 + r), 180, 360, fill=255, width=int(5 * f))
                for i in range(5):
                    a = math.pi * (1.1 + 0.2 * i)
                    di.line(p(cx + math.cos(a) * r, 56 + math.sin(a) * r, cx + math.cos(a) * (r + 4), 56 + math.sin(a) * (r + 4)), fill=220, width=f)
            di.line(p(13, 52, 9, 38, 14, 28, 22, 25), fill=255, width=int(5 * f), joint="curve")
            di.polygon(p(18, 20, 31, 24, 30, 27, 20, 30), fill=255)
            di.line(p(22, 20, 17, 12), fill=255, width=int(1.5 * f))
        for i, half in enumerate((34, 26, 18)):
            di.line(p(46 - half, 63 + i * 3, 46 + half, 63 + i * 3), fill=150, width=f)
        w, h = w * 2, h * 2
        down = lambda picture: np.asarray(picture.resize((w, h), Image.Resampling.LANCZOS), np.float32) / 255
        place = image[y - h // 2:y + h // 2, x - w // 2:x + w // 2]
        place[:] = blend(place, (220, 204, 164), down(body) * 0.85)
        place[:] = blend(place, INK, down(ink) * 0.85)
    return image


def frame(image: np.ndarray) -> np.ndarray:
    """Потемнілі краї аркуша й рамка з поділками."""
    y, x = np.mgrid[0:SIZE, 0:SIZE]
    rim = np.minimum(np.minimum(x, SIZE - 1 - x), np.minimum(y, SIZE - 1 - y)).astype(np.float32)
    image = multiply(image, 1 - 0.34 * np.exp(-rim / 90) - 0.10 * np.exp(-rim / 320))
    along = np.where(np.minimum(x, SIZE - 1 - x) < np.minimum(y, SIZE - 1 - y), y, x)
    for low, high in ((26, 28), (36, 37.5), (44, 46)):
        image = blend(image, INK, ((rim >= low) & (rim < high)) * 0.85)
    return blend(image, INK, ((rim >= 28) & (rim < 36) & (along // 64 % 2 == 0)) * 0.8)


def paint_map() -> Image.Image:
    Image.MAX_IMAGE_PIXELS = None
    height = (np.asarray(Image.open(WORLD / "elevation.png"), np.float32) - 12800) / 128
    strata = np.asarray(Image.open(WORLD / "biomes_strata.png"))
    hydrology = np.asarray(Image.open(WORLD / "hydrology.png"))
    water = hydrology[..., 2]
    sea = water > 190
    lake = (water > 64) & ~sea
    land = ~sea
    marsh = hydrology[..., 1].astype(np.float32) / 255 * land
    away = ndimage.distance_transform_edt(sea).astype(np.float32)
    rose = (int(SIZE * 0.085), int(SIZE * 0.845))

    image = parchment()
    image = seas(image, sea, away, height)
    image = rhumbs(image, sea, rose)
    image = lands(image, land, strata, marsh)
    image = multiply(image, shading(height, land))
    coast = np.clip(1.9 - ndimage.distance_transform_edt(land), 0, 1) * land
    image = blend(image, INK, coast * 0.95)
    image, clear = rivers(image, land, lake)
    image = engrave(image, height, land, strata, marsh, lake, clear)
    image = ships(image, away, sea)
    image = compass(image, rose, 215)
    image = frame(image)
    return Image.fromarray(np.clip(image, 0, 255).astype(np.uint8))


def main() -> int:
    wanted = sys.argv[1:] or ["icons", "map"]
    if unknown := set(wanted) - {"icons", "map"}:
        print(f"Невідомо: {', '.join(unknown)}. Є icons і map.", file=sys.stderr)
        return 2
    if "icons" in wanted:
        print(f"Знаків карти: {save_icons()}")
    if "map" in wanted:
        GUI.mkdir(parents=True, exist_ok=True)
        paint_map().save(GUI / "oldworld_strategic_map.png", optimize=False, compress_level=7)
        print("Карту 4096×4096 намальовано")
    return 0


if __name__ == "__main__":
    sys.exit(main())
