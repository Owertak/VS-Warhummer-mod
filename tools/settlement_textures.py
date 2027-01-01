"""Текстури поселень 64×64: мури, дахи, бруківка, фахверк, вікна й прапори кожного міста та спільні матеріали.

Вигляд міста цілком описує розділ textures у його cities/<id>.json: візерунок і два кольори на кожну частину,
герб і частки моху, сніжку, кіптяви й золота. Нове місто не потребує змін у цьому файлі.
Кожна текстура безшовна: шум і мурування замикаються на краях. Масові частини міста мають ще по два-три варіанти,
які відрізняються від основи лише посередині, тому стики збігаються в будь-якому порядку.
"""
import json
import math
import re
import zlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from settlement_blocks import ALTERNATES, OWN_PARTS, texture_owner

SIZE = 64  # сторона картинки в пікселях
FIELD = 32  # сторона в одиницях малюнка: візерунки описано в них, а піксель це пів одиниці
STEP = FIELD / SIZE


class Grid(np.ndarray):
    """Координати з кроком пів одиниці. «u == 3» означає смужку завширшки одну одиницю."""

    def __eq__(self, other):
        return np.floor(np.asarray(self)) == other

    __hash__ = None


PX, PY = np.meshgrid(np.arange(SIZE), np.arange(SIZE))
X, Y = (PX * STEP).view(Grid), (PY * STEP).view(Grid)
MOSS, SNOW, SOOT, GOLD = (88, 108, 58), (232, 238, 242), (34, 30, 30), (206, 164, 72)
PARTS = ("wall", "trim", "paving", "lane", "facade", "frame", "base", "floor", "loophole", "roof")
WORLDGEN = Path(__file__).resolve().parent.parent / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "worldgen"


def rng(seed: str) -> np.random.Generator:
    return np.random.default_rng(zlib.crc32(seed.encode()))


def rgb(value) -> np.ndarray:
    if isinstance(value, str):
        value = [int(value[i:i + 2], 16) for i in (1, 3, 5)]
    return np.array(value, float)


def noise(seed: str, cells: int) -> np.ndarray:
    """Плавний шум 0..1, що замикається на краях."""
    grid = rng(seed).random((cells, cells))
    fx, fy = PX * cells / SIZE, PY * cells / SIZE
    x0, y0 = fx.astype(int), fy.astype(int)
    tx, ty = fx - x0, fy - y0
    tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
    x1, y1 = (x0 + 1) % cells, (y0 + 1) % cells
    top = grid[y0, x0] * (1 - tx) + grid[y0, x1] * tx
    low = grid[y1, x0] * (1 - tx) + grid[y1, x1] * tx
    return top * (1 - ty) + low * ty


def rough(seed: str) -> np.ndarray:
    """Кілька шарів шуму навколо нуля: великі плями, дрібне зерно й окремі пікселі."""
    return (noise(seed + "a", 4) - 0.5) * 0.9 + (noise(seed + "b", 9) - 0.5) * 0.6 + (noise(seed + "c", 32) - 0.5) * 0.35 + (noise(seed + "d", 64) - 0.5) * 0.25


def solid(color) -> np.ndarray:
    return np.ones((SIZE, SIZE, 1)) * rgb(color)


def lit(image: np.ndarray, light) -> np.ndarray:
    light = np.asarray(light, float)
    return image * (light[..., None] if light.ndim == 2 else light)


def blend(image: np.ndarray, color, share) -> np.ndarray:
    share = np.clip(np.asarray(share, float), 0, 1)
    share = share[..., None] if share.ndim == 2 else share
    return image * (1 - share) + rgb(color) * share


# ---------- Мурування ----------

def courses(seed: str, heights: list[int], widths: tuple[int, int], shift: bool = True):
    """Ряди каменів. Повертає номер каменя й відстані до його країв: ліворуч, згори, праворуч, знизу."""
    random = rng(seed)
    ids = np.zeros((SIZE, SIZE), int)
    edges = np.zeros((4, SIZE, SIZE))
    y = number = 0
    for row, height in enumerate(heights):
        cuts, total = [], 0
        while total < FIELD:
            step = int(random.integers(widths[0], widths[1] + 1))
            if FIELD - total - step < widths[0]:
                step = FIELD - total
            cuts.append((total, step))
            total += step
        offset = int(random.integers(0, FIELD)) if shift else 0
        for start, step in cuts:
            number += 1
            across = np.arange(round(step / STEP))
            columns = (round((start + offset) / STEP) + across) % SIZE
            for down in range(round(height / STEP)):
                line = round(y / STEP) + down
                ids[line, columns] = number
                edges[:, line, columns] = across * STEP, np.full(len(across), down * STEP), step - STEP - across * STEP, np.full(len(across), height - STEP - down * STEP)
        y += height
    return ids, edges


def stones(seed: str, main, joint, heights, widths, *, relief=0.16, vary=0.13, grain=0.2, chips=0.1, gap=1.0, shift=True) -> np.ndarray:
    """Тесане каміння: шов із затіненням, світла верхня грань, темна нижня, вищерблені кути."""
    ids, (left, top, right, low) = courses(seed, heights, widths, shift)
    random = rng(seed + "s")
    tone = 1 + (random.random(ids.max() + 1) - 0.5) * 2 * vary
    warm = (random.random(ids.max() + 1) - 0.5) * 0.06
    image = lit(solid(main), tone[ids] * (1 + rough(seed) * grain))
    image[..., 0] *= 1 + warm[ids]
    image[..., 2] *= 1 - warm[ids]
    image = lit(image, 1 + relief * ((top <= 1) | (left <= 1)) - relief * 1.2 * ((low <= 1.0 + gap) | (right <= 1.0 + gap)))
    edge = np.minimum(np.minimum(left, top), np.minimum(right, low))
    corner = np.minimum(left, right) + np.minimum(top, low)
    seam = (right < gap) | (low < gap) | (corner < 2) & (noise(seed + "k", 16) < 0.5 + chips) | (edge < 1 + gap) & (noise(seed + "h", 13) < chips * 1.1)
    image = blend(image, rgb(joint) * 0.62, seam * 0.92)
    return lit(image, 1 - 0.09 * (edge < 3))


def pebbles(seed: str, main, joint, count: int, *, gap=0.16, relief=0.22, vary=0.16, grain=0.16, squash=1.0) -> np.ndarray:
    """Кругле або рване каміння: клітинки Вороного, що замикаються на краях."""
    random = rng(seed)
    side = max(2, round(math.sqrt(count)))
    points = np.array([((i % side + 0.5 + (random.random() - 0.5) * 0.75) / side * SIZE, (i // side + 0.5 + (random.random() - 0.5) * 0.75) / side * SIZE) for i in range(side * side)])
    dx = (PX[..., None] - points[:, 0] + SIZE / 2) % SIZE - SIZE / 2
    dy = ((PY[..., None] - points[:, 1] + SIZE / 2) % SIZE - SIZE / 2) * squash
    distance = np.hypot(dx, dy)
    order = np.argsort(distance, axis=-1)
    first, second = (np.take_along_axis(distance, order[..., k:k + 1], -1)[..., 0] for k in (0, 1))
    ids = order[..., 0]
    near_x, near_y = (np.take_along_axis(d, order[..., :1], -1)[..., 0] for d in (dx, dy))
    cell = SIZE / side
    tone = 1 + (random.random(len(points)) - 0.5) * 2 * vary
    image = lit(solid(main), tone[ids] * (1 + rough(seed) * grain))
    image = lit(image, 1 - relief * np.clip((near_x + near_y) / cell, -0.8, 0.8))
    wall = (second - first) / cell
    return blend(image, rgb(joint) * 0.6, np.clip((gap * 1.7 - wall) / gap, 0, 1) * 0.92)


def boards(seed: str, main, joint, width: int, *, upright=False, nails=True, vary=0.14, round_=0.0) -> np.ndarray:
    """Дошки або колоди: волокна вздовж, сучки, темний шов."""
    random = rng(seed)
    count = FIELD // width
    along, across = (Y, X) if upright else (X, Y)
    far, near = (PY, PX) if upright else (PX, PY)
    index = np.asarray(across // width).astype(int)
    inside = across % width
    grain = np.stack([np.roll(noise(seed + str(i), 16)[i % SIZE], int(random.integers(SIZE))) for i in range(SIZE)])
    fibre = grain[near, far] * 0.6 + rng(seed + "f").random(SIZE)[near] * 0.6 + noise(seed + "w", 6) * 0.3
    tone = 1 + (random.random(count) - 0.5) * 2 * vary
    image = lit(solid(main), tone[index] * (0.86 + 0.2 * fibre))
    if round_:
        image = lit(image, 1 + round_ * np.cos((inside + 0.5) / width * math.pi * 1.25 - 0.55) - round_ * 0.45)
    image = lit(image, 1 + 0.12 * (inside == 0) - 0.12 * (inside == width - 2))
    image = blend(image, rgb(joint) * 0.55, (inside == width - 1) * 0.85)
    for i in range(count):
        if random.random() < 0.55:
            kx, ky = int(random.integers(FIELD)), i * width + width // 2
            d = np.hypot(((along - kx + 16) % 32 - 16) / 1.7, across - ky)
            image = blend(image, rgb(joint) * 0.7, np.clip(1.8 - d, 0, 1) * 0.7)
        end = int(random.integers(FIELD))
        if not round_:
            image = blend(image, rgb(joint) * 0.55, (index == i) * (along == end) * 0.7)
            if nails:
                for shift in (-2, 2):
                    image = blend(image, (52, 46, 42), (inside == width // 2 - 1) * (index == i) * (along == (end + shift) % FIELD) * 0.8)
    return image


def scales(seed: str, main, joint, width: int, height: int, *, rounded=False, vary=0.15, grain=0.18) -> np.ndarray:
    """Черепиця, ґонт, сланець: ряди зі зсувом, під кожним рядом тінь."""
    row = np.asarray(Y // height).astype(int)
    x = ((X + (row % 2) * (width // 2)) % FIELD).view(Grid)
    column, u, v = np.asarray(x // width).astype(int), x % width, Y % height
    ids = row * (FIELD // width) + column
    tone = 1 + (rng(seed).random(ids.max() + 1) - 0.5) * 2 * vary
    image = lit(solid(main), tone[ids] * (1 + rough(seed) * grain))
    image = lit(image, 0.84 + 0.3 * v / height)
    image = lit(image, 1 - 0.3 * (v == 0) + 0.1 * (v == height - 2))
    if rounded:
        center = np.abs(u - (width - 1) / 2) / (width / 2)
        image = lit(image, 1.13 - 0.36 * center ** 2)
        drop = v > height - 1 - 2.2 * center ** 2.5
        image = blend(image, rgb(joint) * 0.55, drop * 0.75)
    ragged = rng(seed + "r").integers(0, 2, ids.max() + 1)[ids]
    return blend(image, rgb(joint) * 0.55, np.clip((u == width - 1) * 0.65 + (v >= height - 1 + (ragged == 0) * 1) * 0.7 + (v == height - 1) * 0.35, 0, 0.8))


def cracks(image: np.ndarray, seed: str, count: int, color, strength=0.7) -> np.ndarray:
    random = rng(seed)
    mask = np.zeros((SIZE, SIZE))
    for _ in range(count):
        x, y, angle = random.random() * SIZE, random.random() * SIZE, random.random() * 6.28
        for _ in range(int(random.integers(16, 40))):
            mask[int(y) % SIZE, int(x) % SIZE] = 1
            angle += (random.random() - 0.5) * 0.9
            x, y = x + math.cos(angle), y + math.sin(angle)
    light = np.roll(mask, 1, 0) * (1 - mask)
    return blend(lit(image, 1 + 0.13 * light), color, mask * strength)


def riveted(seed: str, main, dark, *, plate=16, rivet=None) -> np.ndarray:
    u, v = X % plate, Y % plate
    ids = np.asarray((Y // plate) * 4 + X // plate).astype(int)
    image = lit(solid(main), (1 + (rng(seed).random(32) - 0.5) * 0.16)[ids] * (1 + rough(seed) * 0.16))
    image = lit(image, 1.08 - 0.12 * v / plate + 0.12 * ((u == 0) | (v == 0)) - 0.2 * ((u == plate - 2) | (v == plate - 2)))
    image = blend(image, rgb(dark) * 0.5, ((u == plate - 1) | (v == plate - 1)) * 0.9)
    for px in (2, plate - 5):
        for py in (2, plate - 5):
            image = blend(image, rgb(rivet if rivet is not None else main) * 1.35, (u == px) * (v == py) * 0.95)
            image = blend(image, rgb(dark) * 0.5, ((u == px + 1) * (v == py + 1) + (u == px) * (v == py + 1) * 0.5) * 0.8)
    return image


def rune(seed: str, index: int = 0) -> np.ndarray:
    """Маска гномської руни 12×16 посеред каменя."""
    signs = ("M10 8V24M10 8L20 14L10 18", "M16 8V24M10 14L16 8L22 14", "M10 8V24M22 8V24M10 12L22 20", "M10 8L22 24M22 8L10 24", "M16 8V24M10 12L16 16L22 12M10 20H22", "M11 8V24M11 16H21M21 8V24")
    image = Image.new("L", (FIELD * 4, FIELD * 4))
    draw = ImageDraw.Draw(image)
    for stroke in signs[(zlib.crc32(seed.encode()) + index) % len(signs)].split("M")[1:]:
        draw.line([(x * 4, y * 4) for x, y in path_points(stroke)], fill=255, width=9, joint="curve")
    return np.asarray(image.resize((SIZE, SIZE), Image.Resampling.BOX), float) / 255


def path_points(stroke: str) -> list[tuple[int, int]]:
    points: list[tuple[int, int]] = []
    for command, a, b in re.findall(r"([LVH]?)(\d+)(?: (\d+))?", stroke):
        x, y = points[-1] if points else (0, 0)
        points.append((x, int(a)) if command == "V" else (int(a), y) if command == "H" else (int(a), int(b)))
    return points


def carve(image: np.ndarray, mask: np.ndarray, color=None, depth=0.45) -> np.ndarray:
    """Різьблення: темна заглибина, світлий край знизу праворуч. Колір заповнює її металом чи світлом."""
    glow = np.clip(np.roll(np.roll(mask, 1, 0), 1, 1) - mask, 0, 1)
    shadow = np.clip(np.roll(np.roll(mask, -1, 0), -1, 1) - mask, 0, 1)
    image = lit(image, 1 + 0.22 * glow - 0.2 * shadow)
    return blend(image, color, mask * 0.9) if color is not None else lit(image, 1 - depth * mask)


# ---------- Візерунки, які називають файли міст ----------

def pattern(kind: str, seed: str, main, joint) -> np.ndarray:
    m, j = rgb(main), rgb(joint)
    match kind:
        case "ashlar":
            return stones(seed, m, j, [8, 8, 8, 8], (10, 16))
        case "granite":
            image = stones(seed, m, j, [11, 10, 11], (13, 19), vary=0.08)
            specks = rng(seed + "p").random((SIZE, SIZE))
            return blend(blend(image, m * 1.4, (specks > 0.94) * 0.6), j * 0.6, (specks < 0.05) * 0.6)
        case "rubble":
            return pebbles(seed, m, j, 16, gap=0.13, squash=1.35, vary=0.2)
        case "brick":
            return stones(seed, m, blend(solid(j), (196, 184, 164), 0.45)[0, 0], [4] * 8, (7, 9), relief=0.1, vary=0.2, chips=0.05)
        case "mudbrick":
            return stones(seed, m, j, [6, 5, 5, 6, 5, 5], (9, 13), relief=0.07, vary=0.09, chips=0.25, grain=0.3)
        case "bevel":
            image = stones(seed, m, j, [16, 16], (16, 16), relief=0.3, vary=0.06, chips=0.02, gap=1)
            u, v = (X + 16 * (Y // 16 % 2) * 0) % 16, Y % 16
            inner = (u == 3) | (v == 3) | (u == 11) | (v == 11)
            return lit(image, 1 - 0.14 * (inner & (u >= 3) & (u <= 11) & (v >= 3) & (v <= 11)))
        case "ruin":
            image = stones(seed, m, j, [9, 7, 9, 7], (8, 15), vary=0.2, chips=0.3, relief=0.2)
            return cracks(image, seed + "c", 3, j * 0.4)
        case "gothic":
            image = stones(seed, m, j, [16, 16], (5, 8), vary=0.13, relief=0.2, chips=0.04)
            return lit(image, 1 - 0.18 * (Y % 16 > 12) + 0.12 * (Y % 16 == 0))
        case "sandstone":
            image = stones(seed, m, j, [11, 10, 11], (12, 18), vary=0.07, relief=0.1, chips=0.12)
            strata = np.sin((Y + noise(seed + "t", 4) * 5) * 1.6)
            return lit(image, 1 + 0.05 * strata)
        case "marble":
            image = stones(seed, m, j, [16, 16], (16, 16), vary=0.03, relief=0.06, chips=0.0, grain=0.07)
            vein = np.abs(np.sin((X + Y * 0.7) * math.pi / 16 + noise(seed + "v", 4) * 6))
            return blend(image, j, (vein < 0.12) * 0.5)
        case "basalt":
            image = pebbles(seed, m, j, 16, gap=0.12, squash=0.45, relief=0.3, vary=0.18)
            return lit(image, 1 + 0.1 * ((Y + 3 * (X // 6)) % 13 == 0))
        case "obsidian":
            image = pebbles(seed, m, j, 9, gap=0.06, relief=0.55, vary=0.3, grain=0.05)
            return blend(image, (186, 180, 210), (noise(seed + "g", 8) > 0.86) * 0.35)
        case "plate":
            return riveted(seed, m, j)
        case "copper":
            image = lit(solid(m), 1 + rough(seed) * 0.3 + 0.16 * (X % 8 == 0) - 0.25 * (X % 8 == 7))
            return blend(image, j, np.clip(noise(seed + "d", 7) * 1.6 - 0.9, 0, 0.6))
        case "log":
            return boards(seed, m, j, 8, round_=0.34, nails=False)
        case "plank" | "planks":
            return boards(seed, m, j, 8 if kind == "planks" else 5 + 3, vary=0.18)
        case "carved":
            image = boards(seed, m, j, 16, vary=0.05, nails=False)
            wave = np.abs((Y % 16) - 8 - 4 * np.sin(X * math.pi / 8))
            return carve(image, np.clip(1.4 - wave, 0, 1) * 0.8, j * 0.8)
        case "bark":
            ridge = np.sin(X * math.pi / 4 + noise(seed + "r", 5) * 5)
            return lit(solid(m), 0.92 + 0.28 * ridge * (0.6 + noise(seed + "q", 8)) + rough(seed) * 0.2)
        case "plaster":
            image = lit(solid(m), 1 + rough(seed) * 0.11)
            image = blend(image, j, np.clip(noise(seed + "d", 5) - 0.72, 0, 1) * 1.6)
            return cracks(image, seed + "c", 1, j * 0.75, 0.45)
        case "plasterstone":
            under = pebbles(seed + "u", rgb(j) * 1.1, rgb(j) * 0.7, 25)
            hole = noise(seed + "h", 4) + rough(seed) * 0.15
            image = lit(solid(m), 1 + rough(seed) * 0.12)
            image = np.where((hole > 0.68)[..., None], under, image)
            return lit(image, 1 - 0.22 * ((hole > 0.62) & (hole <= 0.68)))
        case "shingle":
            return scales(seed, m, j, 4, 8, vary=0.24)
        case "slate":
            return scales(seed, m, j, 8, 8, vary=0.13, grain=0.12)
        case "tile":
            return scales(seed, m, j, 8, 8, rounded=True, vary=0.14)
        case "thatch":
            straw = rng(seed).random((SIZE, SIZE)) * 0.35 + noise(seed + "x", 16) * 0.3
            streak = np.stack([np.roll(straw[:, x], x % 9) for x in range(SIZE)], 1)
            image = lit(solid(m), 0.74 + (streak + np.roll(streak, 1, 0) + np.roll(streak, 2, 0) + np.roll(streak, 3, 0)) / 4 * 1.0)
            return blend(image, j * 0.6, ((Y + rng(seed + "e").integers(0, 3, SIZE)[PX]) % 16 == 15) * 0.7)
        case "leaf":
            return scales(seed, m, j, 8, 4, rounded=True, vary=0.24)
        case "hide":
            image = lit(solid(m), 1 + rough(seed) * 0.35)
            image = blend(image, j, (noise(seed + "p", 4) > 0.66) * 0.6)
            stitch = (X % 16 == 0) | (X % 16 == 1) & (Y % 4 < 2) | (X % 16 == 15) & (Y % 4 < 2)
            return blend(image, (214, 198, 160), stitch * 0.55)
        case "cobble":
            return pebbles(seed, m, j, 25, gap=0.2, relief=0.3)
        case "slab":
            return stones(seed, m, j, [16, 16], (14, 18), vary=0.09, relief=0.08, chips=0.12, grain=0.16)
        case "gravel":
            return pebbles(seed, m, j, 81, gap=0.22, relief=0.25, vary=0.25)
        case "mud":
            image = lit(solid(m), 1 + rough(seed) * 0.35)
            return blend(image, j, np.clip(noise(seed + "p", 5) * 2 - 1.1, 0, 1) * 0.8)
        case "ash":
            image = lit(solid(m), 1 + rough(seed) * 0.3)
            return cracks(image, seed + "c", 4, j * 0.5)
        case "moss":
            image = lit(solid(m), 1 + rough(seed) * 0.5)
            tufts = rng(seed + "t").random((SIZE, SIZE))
            return blend(blend(image, m * 1.35, (tufts > 0.86) * 0.7), j * 0.7, (tufts < 0.14) * 0.7)
        case "bone":
            image = lit(solid(m), 1 + rough(seed) * 0.14 + 0.12 * np.sin(X * math.pi / 4))
            return cracks(blend(image, j, (X % 8 == 7) * 0.7), seed + "c", 3, j * 0.6, 0.6)
    raise ValueError(f"{seed}: невідомий візерунок {kind}")


# ---------- Герби ----------
# Рядок малюнка: c x y r коло, p полігон, l товщина ламана. Знак мінус вирізає. Поле 32×32 одиниці, центр 16,16.
MOTIFS = {
    "anchor": "c 16 7 3;-c 16 7 1.5;l 3 16 9 16 26;l 2 10 13 22 13;l 3 7 19 10 25 16 27 22 25 25 19;p 5 17 11 18 6 23;p 27 17 21 18 26 23",
    "anvil": "p 5 10 26 10 26 14 20 17 20 21 24 25 8 25 12 21 12 17 5 14",
    "arrow": "p 16 4 23 13 9 13;l 3 16 12 16 27;l 2 11 22 16 26 21 22;l 2 11 18 16 22 21 18",
    "axe": "l 3 14 6 18 28;p 16 7 26 5 28 13 24 18 17 15",
    "axes": "l 2 7 27 23 7;l 2 25 27 9 7;p 21 5 29 7 28 16 20 11;p 11 5 3 7 4 16 12 11",
    "bat": "p 16 10 19 7 20 12 29 9 26 21 22 18 19 23 16 20 13 23 10 18 6 21 3 9 12 12 13 7",
    "bear": "p 6 14 10 9 14 9 20 12 26 11 28 17 26 27 22 27 21 21 14 21 13 27 9 27 9 20;c 9 11 4;c 7 7 1.5;c 12 7 1.5",
    "bow": "l 2 10 5 18 10 21 16 18 22 10 27;l 1 10 5 10 27;l 2 5 16 27 16;p 28 16 23 13 23 19",
    "bridge": "p 4 12 28 12 28 24 23 24 21 18 18 17 16 24 14 17 11 18 9 24 4 24;l 2 4 10 28 10;p 13 6 19 6 19 10 13 10",
    "bull": "c 16 18 6;p 11 20 21 20 19 27 13 27;l 3 10 14 5 11 5 5;l 3 22 14 27 11 27 5;-c 13 17 1;-c 19 17 1",
    "chalice": "p 9 6 23 6 21 14 18 17 18 23 23 27 9 27 14 23 14 17 11 14",
    "cog": "c 16 16 9;l 4 16 4 16 28;l 4 4 16 28 16;l 4 8 8 24 24;l 4 24 8 8 24;-c 16 16 4.5",
    "dragon": "p 5 13 12 8 20 7 27 11 22 13 27 16 20 18 21 26 13 21 8 24 10 18 5 17;p 14 8 18 2 20 8;-c 12 12 1.2",
    "eightstar": "l 2 16 3 16 29;l 2 3 16 29 16;l 2 7 7 25 25;l 2 25 7 7 25;c 16 16 5;-c 16 16 2.5;p 16 1 19 6 13 6;p 16 31 19 26 13 26;p 1 16 6 13 6 19;p 31 16 26 13 26 19",
    "eye": "p 3 16 10 9 22 9 29 16 22 23 10 23;-c 16 16 5.5;c 16 16 3;l 2 16 2 16 7;l 2 6 5 9 9;l 2 26 5 23 9",
    "flame": "p 16 3 20 11 24 14 23 23 16 29 9 23 8 15 12 17 12 9;-p 16 16 19 22 16 26 13 22",
    "gate": "p 6 6 10 6 10 9 14 9 14 6 18 6 18 9 22 9 22 6 26 6 26 27 6 27;-p 12 27 12 18 16 14 20 18 20 27",
    "grapes": "c 11 13 3;c 16 13 3;c 21 13 3;c 13 18 3;c 19 18 3;c 16 23 3;l 2 16 11 17 4;p 17 5 25 4 23 10",
    "grapes_ship": "p 5 20 27 20 23 26 9 26;l 2 16 4 16 20;c 13 9 2.2;c 19 9 2.2;c 11 13 2.2;c 21 13 2.2;c 13 16 2.2;c 19 16 2.2",
    "greatsword": "p 16 2 18.5 6 18.5 20 13.5 20 13.5 6;l 3 8 21 24 21;l 3 16 21 16 28;c 16 29 2",
    "griffon": "p 7 9 12 5 15 9 14 13 19 12 27 5 26 14 22 19 24 27 20 27 18 21 13 21 12 27 8 27 10 17 5 14;-c 11 9 1",
    "hammer": "p 7 5 25 5 25 14 7 14;l 4 16 14 16 28",
    "hammer_leaf": "p 9 5 23 5 23 12 9 12;l 3 16 12 16 28;p 16 22 24 15 26 21;p 16 25 8 18 6 24",
    "heron": "l 2 13 27 13 20;l 2 18 27 17 20;p 8 14 20 14 26 19 18 22 11 20;l 2 11 15 8 9 12 5;p 11 3 3 6 12 7",
    "horn": "p 4 12 9 10 16 16 26 6 29 14 18 25 9 22;-c 26 10 2;l 2 9 20 9 27;l 2 18 23 18 28",
    "horns": "l 4 13 24 6 18 6 5;l 4 19 24 26 18 26 5;c 16 24 5",
    "jollyroger": "c 16 11 7;p 12 15 20 15 19 20 13 20;-c 13 11 1.8;-c 19 11 1.8;-p 16 14 17.5 17 14.5 17;l 3 6 21 26 29;l 3 26 21 6 29",
    "keep": "p 8 5 12 5 12 8 14 8 14 5 18 5 18 8 20 8 20 5 24 5 24 12 22 14 22 27 10 27 10 14 8 12;-p 14 27 14 20 18 20 18 27;-c 16 15 1.5",
    "leafspear": "p 16 6 21 9 25 14 24 19 20 24 16 27 12 24 8 19 7 14 11 9;-l 4.4 16 6 16 27;l 2 16 2 16 31;p 16 0 19 5 16 9 13 5;-l 1 18 21 23 16;-l 1 14 21 9 16;-l 1 18 15 22 11;-l 1 14 15 10 11",
    "leafspear_second": "l 2.4 16 4 16 31;p 16 -2 19.6 5 16 9.5 12.4 5",
    "lily": "p 16 3 20 10 18 17 14 17 12 10;p 7 9 13 13 14 19 9 18 5 14;p 25 9 19 13 18 19 23 18 27 14;l 3 9 20 23 20;p 14 21 18 21 19 28 16 25 13 28",
    "lion": "c 11 9 5;p 9 11 18 13 24 12 25 18 22 21 24 27 20 27 17 21 13 21 14 27 10 27;l 2 24 14 28 9 26 5;l 2 12 15 5 17;-c 10 8 1",
    "lionspear": "c 14 11 5;p 11 14 20 15 23 22 21 27 11 27;l 2 26 3 26 29;p 26 2 29 8 23 8;-c 13 10 1",
    "mill": "l 4 7 7 25 25;l 4 25 7 7 25;c 16 16 3;-l 1 7 7 25 25;-l 1 25 7 7 25",
    "mutant": "c 11 10 5;c 21 11 4;p 8 15 25 15 27 27 5 27;-c 10 9 1.4;-c 13 11 1.4;-c 21 10 1.4;-l 1 11 21 21 21",
    "oak": "c 16 10 7;c 9 14 5;c 23 14 5;l 4 16 14 16 26;l 2 16 25 8 28;l 2 16 25 24 28",
    "peaks": "p 3 26 9 12 13 20 16 6 20 19 23 12 29 26;-p 16 9 18 14 14 14",
    "pegasus": "p 6 8 11 5 15 12 22 14 26 20 24 28 21 28 20 21 13 20 12 28 9 28 10 15 6 12;p 13 13 21 2 28 5 24 13",
    "pick": "l 3 5 12 11 7 21 7 27 12;l 3 16 7 16 28",
    "quartered": "p 5 5 16 5 16 16 5 16;p 16 16 27 16 27 27 16 27;c 21.5 10.5 3;-c 10.5 21.5 0.1;l 2 7 22 14 22",
    "rat": "l 2 9 3 11 11;l 2 23 3 21 11;l 2 9 3 5 8;l 2 23 3 27 8;p 9 12 23 12 19 26 16 29 13 26;-c 13 16 1.5;-c 19 16 1.5",
    "raven": "p 3 11 9 7 14 9 26 13 29 20 20 18 18 22 12 20 9 14;l 2 14 20 14 27;l 2 17 20 18 27;-c 9 10 1",
    "sheep": "c 14 15 6;c 20 16 6;c 9 11 3.5;l 2 13 20 13 27;l 2 21 20 21 27",
    "shieldwall": "c 9 12 5.5;c 23 12 5.5;c 16 21 6.5;-c 9 12 1.7;-c 23 12 1.7;-c 16 21 2",
    "ship": "p 4 19 28 19 24 27 9 27;l 2 16 3 16 19;p 17 5 26 15 17 16;p 15 6 7 15 15 16",
    "silverfish": "p 4 16 11 9 20 10 24 15 29 9 29 23 24 17 20 22 11 23;-c 10 14 1.4;-l 1 15 11 15 21",
    "skull": "c 16 12 9;p 11 18 21 18 20 27 12 27;-c 12 12 2.6;-c 20 12 2.6;-p 16 15 18 19 14 19;-l 1 14 23 14 27;-l 1 18 23 18 27",
    "skullthrone": "p 7 4 11 4 11 16 21 16 21 4 25 4 25 28 21 28 21 22 11 22 11 28 7 28;c 16 9 4;-c 14.5 9 1;-c 17.5 9 1",
    "stag": "p 13 14 19 14 18 24 16 28 14 24;l 2 14 14 9 9 9 3;l 2 18 14 23 9 23 3;l 2 10 9 5 7;l 2 22 9 27 7;-c 14.5 18 0.8;-c 17.5 18 0.8",
    "stag_crown": "p 13 16 19 16 18 25 16 28 14 25;l 2 14 15 8 10 7 4;l 2 18 15 24 10 25 4;l 2 9 11 4 10;l 2 23 11 28 10;p 11 12 11 6 14 9 16 4 18 9 21 6 21 12",
    "sun": "c 16 16 6;l 2 16 3 16 29;l 2 3 16 29 16;l 2 7 7 25 25;l 2 25 7 7 25;-c 16 16 3;c 16 16 1.5",
    "swan": "p 8 18 20 14 27 11 26 21 20 25 11 25;l 3 10 20 9 12 13 8 10 5;p 11 4 5 6 11 8",
    "thorn": "l 3 6 27 12 18 20 16 26 5;p 11 20 5 17 13 16;p 17 17 19 24 22 15;p 22 12 29 13 24 8;p 16 17 13 9 19 15",
    "trident": "l 3 16 5 16 28;l 3 8 6 8 13 12 16 20 16 24 13 24 6;p 16 2 19 8 13 8;p 8 3 11 8 5 8;p 24 3 27 8 21 8",
    "tusks": "l 4 12 26 6 18 8 6;l 4 20 26 26 18 24 6;c 16 20 5;-c 14 19 1.2;-c 18 19 1.2",
    "viper": "l 3 10 27 21 25 22 20 11 18 10 12 20 9;p 18 5 27 8 19 13;l 1 26 8 30 6;-c 21 8 1",
    "wagon": "p 5 9 27 9 25 18 7 18;c 11 22 4.5;c 21 22 4.5;-c 11 22 2;-c 21 22 2;l 2 25 16 30 14",
    "watch": "p 11 12 21 12 20 27 12 27;p 9 8 23 8 23 12 9 12;p 16 2 19 8 13 8;-p 14 27 14 22 18 22 18 27;l 2 3 6 7 8;l 2 29 6 25 8",
    "wolf": "p 6 3 12 9 20 9 26 3 25 15 20 23 16 29 12 23 7 15;-c 12 14 1.6;-c 20 14 1.6;-p 14 23 18 23 16 26",
}


def motif(name: str) -> np.ndarray:
    scale = 6
    image = Image.new("L", (FIELD * scale, FIELD * scale))
    draw = ImageDraw.Draw(image)
    for command in MOTIFS[name].split(";"):
        fill = 0 if command.startswith("-") else 255
        kind, *values = command.lstrip("-").split()
        v = [float(value) * scale for value in values]
        if kind == "c":
            draw.ellipse([v[0] - v[2], v[1] - v[2], v[0] + v[2], v[1] + v[2]], fill=fill)
        elif kind == "p":
            draw.polygon(v, fill=fill)
        else:
            draw.line(v[1:], fill=fill, width=int(v[0]), joint="curve")
    return np.asarray(image.resize((SIZE, SIZE), Image.Resampling.BOX), float) / 255


# ---------- Мазок пензля ----------

def smear(image: np.ndarray, seed: str, length: int) -> np.ndarray:
    """Розтягує колір уздовж плавного поля напрямів: видно мазки, а не цифровий шум."""
    angle = noise(seed + "flow", 4) * math.pi * 2
    dx, dy = np.cos(angle), np.sin(angle)
    total = image.copy()
    for step in range(1, length + 1):
        total = total + image[np.round(PY + dy * step).astype(int) % SIZE, np.round(PX + dx * step).astype(int) % SIZE]
    return total / (length + 1)


def painted(image: np.ndarray, seed: str) -> np.ndarray:
    """Мальований вигляд: мазки, тепле світло й холодні тіні, підкреслені грані."""
    strokes = smear(image, seed, 3)
    light = image.mean(-1)
    soft = sum(np.roll(np.roll(light, dx, 1), dy, 0) for dx in (-2, 0, 2) for dy in (-2, 0, 2)) / 9
    # Грані лишаємо чіткими, пласкі місця змазуємо.
    edge = np.clip(np.abs(light - soft) / 14, 0, 1)[..., None]
    out = strokes * (1 - edge) + image * edge
    lift = np.clip((light - light.mean()) / 70, -1, 1)[..., None]
    out = out * (1 + np.maximum(lift, 0) * np.array([0.10, 0.05, -0.05]) - np.minimum(lift, 0) * np.array([-0.10, -0.03, 0.12]))
    out = out * (1 + np.clip((light - soft) / 100, -0.14, 0.2)[..., None])
    out = np.where(out > 205, 205 + (out - 205) * 0.5, out)  # білий камінь не вибілюється до плями
    return blend(out, np.repeat(out.mean(-1, keepdims=True), 3, 2), 0.1)


def alternate(image: np.ndarray, seed: str, joint: np.ndarray, part: str) -> np.ndarray:
    """Варіант тієї самої стіни чи даху. По краях він точнісінько як основа."""
    rim = np.minimum(np.minimum(PX, SIZE - 1 - PX), np.minimum(PY, SIZE - 1 - PY))
    inside = np.clip((rim - 3) / 11, 0, 1)
    tone = (noise(seed + "tone", 5) - 0.5) * 0.34
    out = lit(image, 1 + tone * inside)
    stain = np.clip(noise(seed + "stain", 4) * 2.2 - 1.25, 0, 1) * inside
    if part in ("wall", "facade"):
        # Потьоки дощу й вибите каміння.
        drip = np.clip(noise(seed + "drip", 13)[2][None, :] * 1.8 - 1.0, 0, 1) * np.clip(1.1 - PY / SIZE, 0, 1)
        out = blend(out, joint * 0.5, drip * inside * 0.45)
        out = blend(out, joint * 0.42, (noise(seed + "hole", 9) > 0.86) * inside * 0.8)
        out = np.where((inside > 0.5)[..., None], cracks(out, seed + "crack", 2, joint * 0.35, 0.65), out)
    elif part == "roof":
        # Новіші й побляклі латки, темні провали на місці втрачених плиток.
        out = blend(out, out.mean((0, 1)) * 1.22, stain * 0.5)
        out = blend(out, joint * 0.35, (noise(seed + "gone", 8) > 0.88) * inside * 0.85)
    else:
        out = blend(out, (92, 80, 58), stain * 0.55)
        out = blend(out, MOSS, (noise(seed + "grass", 16) > 0.84) * inside * 0.5)
    return out


# ---------- Шари негоди ----------

def weather(image: np.ndarray, seed: str, look: dict, part: str) -> np.ndarray:
    dark = 1 - image.mean(-1) / max(1, image.mean())
    if amount := look.get("moss", 0):
        if part in ("wall", "base", "roof", "paving", "lane", "loophole"):
            spread = noise(seed + "moss", 5) * 0.7 + noise(seed + "moss2", 13) * 0.3 + np.clip(dark, -0.2, 0.5) * 0.5
            image = blend(image, rgb(MOSS) * (0.8 + 0.4 * noise(seed + "m3", 32)[..., None]), np.clip((spread - 0.92 + amount * 0.55) * 5, 0, 0.75))
    if amount := look.get("soot", 0):
        image = blend(image, SOOT, np.clip(noise(seed + "soot", 4) * 0.8 + 0.1, 0, 1) * amount * 0.5)
    if amount := look.get("snow", 0):
        if part in ("roof", "wall", "base", "frame", "paving", "lane", "loophole"):
            edge = np.clip(image.mean(-1) - np.roll(image, 1, 0).mean(-1), 0, 60) / 60
            drift = noise(seed + "snow", 6) * 0.6 + edge * 0.8
            image = blend(image, SNOW, np.clip((drift - 0.95 + amount * (0.62 if part == "roof" else 0.42)) * 4, 0, 0.9))
    return image


def crushed(color, light: float) -> np.ndarray:
    return np.clip(rgb(color) * light, 0, 255)


def city_textures(city: dict) -> dict[str, np.ndarray]:
    """Дванадцять текстур міста й варіанти масових частин: муру, даху, бруківки, фасаду, провулка."""
    look, name = city["textures"], city["id"]
    seed = lambda part: f"{name}/{part}"
    draw = lambda part, key: pattern(look[key][0], seed(part), look[key][1], look[key][2])
    timber = rgb(look["timber"])
    out = {"wall": draw("wall", "wall"), "paving": draw("paving", "paving"), "base": draw("base", "base"), "roof": draw("roof", "roof"), "facade": draw("facade", "house")}

    kind, main, joint = look["wall"]
    band = stones(seed("trim"), crushed(main, 1.13), joint, [5, 22, 5], (32, 32), vary=0.02, relief=0.2, chips=0.03, shift=False) if kind not in ("bark", "log", "plate") else draw("trim", "wall") * 1.1
    crest = motif(look["motif"])
    small = np.zeros((SIZE, SIZE))
    small[12:52, 12:52] = np.asarray(Image.fromarray((crest * 255).astype("uint8")).resize((40, 40), Image.Resampling.BOX), float) / 255
    out["trim"] = carve(band, small, GOLD if look.get("gold", 0) >= 0.3 else None, 0.42)
    if look.get("gold", 0):
        out["trim"] = blend(out["trim"], GOLD, ((Y == 3) | (Y == 28)) * 0.85)

    lane = pattern("gravel" if look["paving"][0] in ("slab", "cobble", "gravel") else look["paving"][0], seed("lane"), crushed(look["paving"][1], 0.9), look["paving"][2])
    out["lane"] = blend(lane, crushed(look["paving"][2], 0.85), np.clip(noise(seed("dirt"), 4) - 0.55, 0, 1) * 1.4)

    beams = boards(seed("frame"), timber, crushed(look["timber"], 0.6), 16, nails=False, vary=0.05, upright=True)
    beam = (X < 6) | (X > 25) | (Y < 5) | (Y > 27)
    brace = np.abs(X - Y) < 3.2
    shape = beam | brace
    out["frame"] = np.where(shape[..., None], beams, out["facade"])
    out["frame"] = lit(out["frame"], 1 - 0.3 * (~shape & (np.roll(shape, 2, 0) | np.roll(shape, 2, 1))) + 0.14 * (shape & ~np.roll(shape, 1, 1)))
    out["floor"] = boards(seed("floor"), crushed(look["timber"], 1.0) * 0.45 + np.array([88, 66, 42]) * 0.75, crushed(look["timber"], 0.6), 8)

    slit = (np.abs(X - 15.5) < 2.2) & (Y > 5) & (Y < 27) | (np.abs(Y - 13.5) < 1.6) & (np.abs(X - 15.5) < 5.5)
    rim = (np.abs(X - 15.5) < 4.5) & (Y > 3) & (Y < 29) | (np.abs(Y - 13.5) < 3.8) & (np.abs(X - 15.5) < 7.8)
    out["loophole"] = blend(np.where((rim & ~slit)[..., None], crushed(main, 1.12) * (1 + rough(seed("rim"))[..., None] * 0.12), out["wall"]), (16, 14, 15), slit * 0.96)

    out = {part: weather(image, seed(part), look, part) for part, image in out.items()}
    out = {part: painted(image, seed(part)) for part, image in out.items()}
    if look.get("donor"):
        banner = look["banner"]
        flag_image = flag(seed("banner"), banner[0], banner[1], crest, banner[2] if len(banner) > 2 else None)
        return {part: flag_image if part == "banner" else out[part] for part in OWN_PARTS}
    joints = {"facade": look.get("infill", look["wall"])[2], "lane": look["paving"][2]}
    for part, count in ALTERNATES.items():
        out |= {f"{part}_{i}": alternate(out[part], f"{seed(part)}_{i}", rgb(joints[part] if part in joints else look[part][2]), part) for i in range(1, count + 1)}
    out["window"] = window(seed("window"), look["window"][0], look["window"][1])
    banner = look["banner"]
    out["banner"] = flag(seed("banner"), banner[0], banner[1], crest, banner[2] if len(banner) > 2 else None)
    return out


def window(seed: str, frame, glass) -> np.ndarray:
    """Ромбічні шибки у свинцевій сітці. Тепле світло дужче посередині."""
    a, b = (X + Y) % 8, (X - Y) % 8
    pane = np.asarray(((X + Y) // 8) * 5 + ((X - Y) // 8 + 8)).astype(int)
    tone = rng(seed).random(128)[pane % 128]
    image = lit(solid(glass), 0.7 + 0.36 * tone + 0.16 * (1 - np.hypot(X - 15.5, Y - 15.5) / 22))
    image = blend(image, (255, 250, 230), ((a == 2) & (b > 3)) * 0.35)
    image = blend(image, (44, 42, 44), ((a == 0) | (b == 0)) * 0.85)
    border = (X < 2) | (X > 29) | (Y < 2) | (Y > 29)
    return np.where(border[..., None], lit(solid(frame), 1 + rough(seed) * 0.2), image)


def flag(seed: str, field, mark, crest: np.ndarray, half=None) -> np.ndarray:
    """half: колір другої половини полотнища, якщо прапор розтятий навпіл."""
    weave = 1 + ((PX + PY) % 2 - 0.5) * 0.05 + rough(seed) * 0.12 + 0.09 * np.sin(X * math.pi / 5.3)
    image = lit(solid(field) if half is None else np.where((X > 15.5)[..., None], solid(half), solid(field)), weave)
    border = (X < 2) | (X > 29) | (Y < 2) | (Y > 29)
    image = blend(image, rgb(mark) * weave[..., None], border * 0.9)
    shadow = np.clip(np.roll(np.roll(crest, 1, 0), 1, 1) - crest, 0, 1)
    return blend(lit(image, 1 - 0.3 * shadow), rgb(mark) * (weave[..., None] * 1.02), crest * 0.96)


# ---------- Спільні матеріали ----------

def cloth(seed: str, color) -> np.ndarray:
    fold = 0.12 * np.sin(X * math.pi / 4 + noise(seed, 4) * 2)
    return lit(solid(color), 1 + fold + ((X + 2 * Y) % 4 == 0) * 0.05 - ((X * 2 + Y) % 5 == 0) * 0.05 + rough(seed) * 0.12)


def glow(seed: str, core, rim, cells=6) -> np.ndarray:
    heat = np.clip(noise(seed, cells) * 0.75 + noise(seed + "2", 13) * 0.35, 0, 1)
    return blend(solid(rim), core, np.clip(heat * 1.7 - 0.4, 0, 1))


def veins(image: np.ndarray, seed: str, color, width=0.09, cells=4) -> np.ndarray:
    ridge = np.abs(noise(seed, cells) - 0.5) + np.abs(noise(seed + "2", cells * 2) - 0.5) * 0.35
    return blend(blend(image, rgb(color) * 0.45, np.clip((width * 2.4 - ridge) / width, 0, 1) * 0.6), color, np.clip((width - ridge) / width * 2, 0, 1))


def signs(image: np.ndarray, seed: str, color) -> np.ndarray:
    mask = rune(seed)
    halo = sum(np.roll(np.roll(mask, dx, 1), dy, 0) for dx in (-1, 0, 1) for dy in (-1, 0, 1)) / 9
    return blend(blend(image, rgb(color) * 0.6, np.clip(halo, 0, 0.75)), color, mask)


CHAOS = {
    "khorne": ("#d0261a", "l 3 7 5 13 15;l 3 25 5 19 15;l 3 8 16 24 16;l 3 11 16 11 27;l 3 21 16 21 27;l 2 11 22 21 22"),
    "nurgle": ("#8fb03a", "c 16 9 4;c 9 21 4;c 23 21 4;-c 16 9 1.7;-c 9 21 1.7;-c 23 21 1.7;l 2 16 13 12 18;l 2 16 13 20 18;l 2 13 21 19 21"),
    "tzeentch": ("#3fa0f0", "l 3 10 27 13 19 21 16 20 8 13 7;p 11 3 17 7 11 11;c 22 24 2.5;l 2 8 14 12 15"),
    "slaanesh": ("#d65cc0", "c 16 20 6;-c 16 20 3.5;l 2 16 14 16 4;l 2 10 8 22 8;p 22 5 27 8 22 11"),
}


def chaos_sign(god: str) -> np.ndarray:
    MOTIFS[f"#{god}"] = CHAOS[god][1]
    return motif(f"#{god}")


def materials() -> dict[str, np.ndarray]:
    p = pattern
    iron, bronze = "#55585e", "#a37a3a"
    out = {
        "patina_copper": p("copper", "patina", "#639a88", "#8a6a48"), "gold_plate": riveted("gold", "#cfa03c", "#7a5520", plate=16, rivet="#e8c878"),
        "riveted_iron": riveted("iron", iron, "#2c2e33"), "riveted_brass": riveted("brass", "#9c7434", "#4e3614", rivet="#c9a05a"),
        "rusty_iron": blend(riveted("rust", "#6b5448", "#33241c"), "#94502a", np.clip(noise("rust1", 6) * 2 - 0.8, 0, 0.85)),
        "white_marble": p("marble", "white", "#e6e4de", "#a9aab0"), "cream_marble": p("marble", "cream", "#e4d6b6", "#b8a27c"),
        "obsidian": p("obsidian", "obs", "#2d2936", "#131118"), "bleached_bone": p("bone", "bone", "#d9d0b6", "#9a8c6c"),
        "black_ice": veins(p("obsidian", "ice", "#5f86a0", "#2f4a62"), "icev", "#bfe0ee", 0.05), "blood_stone": veins(p("slab", "blood", "#5a2624", "#2a1212"), "bloodv", "#a01c18", 0.1),
        "ember_ground": veins(p("basalt", "ember", "#3a2c2a", "#1c1414"), "emberv", "#ff8a2a", 0.13), "furrow": lit(p("mud", "furrow", "#6e4f34", "#4a3422"), 1 + 0.28 * np.sin(Y * math.pi / 4)),
        "dark_slate": p("slate", "dslate", "#3d424e", "#23262e"), "dome_blue": p("slate", "dblue", "#2f5296", "#d0a040"), "dome_leaf": p("leaf", "dleaf", "#6c9a42", "#cda94c"), "dome_terracotta": p("tile", "dterra", "#c56c3e", "#7e3f24"),
        "chaos_rune_obsidian": signs(p("obsidian", "chaos", "#2c2530", "#140f16"), "chaosr", "#ff5030"), "frost_logs": weather(p("log", "frost", "#5d4c3e", "#33281f"), "frost", {"snow": 0.9}, "wall"),
        "hide": p("hide", "hide", "#93704c", "#5e4329"), "hide_red": p("hide", "hider", "#97402a", "#5a2216"), "elf_bark": p("bark", "bark", "#76736a", "#45433c"),
        "elf_wood": p("carved", "elfwood", "#d8c290", "#b08a3e"), "elf_moss": veins(p("moss", "elfmoss", "#4d8444", "#2f5a30"), "mossv", "#a6f0d0", 0.05),
        "warp_vein_stone": veins(p("ruin", "warp", "#4a4c46", "#25261f"), "warpv", "#6cff7a", 0.11), "skaven_planks": weather(p("planks", "skav", "#6b563c", "#33271a"), "skav", {"soot": 0.6}, "wall"),
        # Дерево, метал, тканина й вогонь для власних форм.
        "oak": boards("oak", "#8a6842", "#4a3420", 8), "dark_oak": boards("doak", "#5b432d", "#2c2016", 8), "crate_wood": boards("crate", "#a37e4e", "#5a4026", 8), "black_iron": lit(solid("#34363b"), 1 + rough("biron") * 0.5),
        "bronze": lit(solid(bronze), 1 + rough("bronze") * 0.4 + 0.1 * np.sin(Y / 3)), "grey_stone": p("slab", "gstone", "#8f8c84", "#5b5953"), "dwarf_stone": p("bevel", "dstone", "#837a6e", "#4b443b"), "rope": lit(solid("#a78a5a"), 1 + 0.3 * np.sin((X + Y) * math.pi / 2)),
        "leather": lit(solid("#6a4a30"), 1 + rough("leather") * 0.35), "straw": p("thatch", "straw", "#c9a64e", "#7f6428"), "crop": p("thatch", "crop", "#cdb256", "#7f8a34"), "clay_brick": p("brick", "cbrick", "#8c5442", "#5c4a40"),
        "fire": blend(glow("fire", "#fff2a0", "#f0741c"), "#ffd050", np.clip(1 - np.abs(X - 15.5) / 9, 0, 1) * (Y / 31) * 0.7), "coals": veins(p("gravel", "coals", "#3a2b26", "#1a1210"), "coalsv", "#ff8c30", 0.16),
        "lamp_glass": window("lamp", "#4a3a28", "#ffd884"), "rune_glow": signs(p("slab", "runeg", "#6f675c", "#443d34"), "runeg", "#8fd6ff"), "rune_amber": glow("amber", "#ffe6a0", "#e09a34"), "warp_glow": glow("warpg", "#d8ffd0", "#2fbf4a"),
        "witch_glow": glow("witch", "#dcffd8", "#48b060"), "spirit_glow": glow("spirit", "#f0fff8", "#58c8b0"), "stained_glass": window("stained", "#38343a", "#c8a24a"), "ice_crystal": veins(lit(solid("#a8d6ea"), 1 + rough("icec") * 0.3), "icecv", "#f2fbff", 0.08),
        "snow_cap": lit(solid("#eef3f6"), 1 + rough("snowc") * 0.07), "marble_column": lit(solid("#e6dcc4"), 1 + 0.13 * np.sin(X * math.pi / 2) + rough("mcol") * 0.08), "terracotta": p("tile", "terra", "#c86f40", "#84442a"),
        "blue_glow": glow("blueg", "#e8f6ff", "#3f8ae0"), "canvas": cloth("canvas", "#d8ccac"), "torn_black": cloth("torn", "#2a2530"),
    }
    for name, color in {"red": "#a02b2b", "blue": "#32588f", "green": "#41733f", "white": "#e2dccb", "purple": "#613a76", "yellow": "#cfa23a"}.items():
        out[f"cloth_{name}"] = cloth(f"cloth_{name}", color)
    for name, (light, dark) in {"red": ("#e6dcc4", "#a8322c"), "blue": ("#e6dcc4", "#345c96"), "green": ("#e6dcc4", "#47773f"), "gold": ("#efe4c6", "#cc9a30")}.items():
        out[f"awning_{name}"] = np.where((X // 8 % 2 == 0)[..., None], cloth("aw" + name, light), cloth("aw" + name, dark))
    for god, (color, _) in CHAOS.items():
        stone = p("obsidian", "mono" + god, "#2f2833", "#141017")
        sign = chaos_sign(god)
        halo = sum(np.roll(np.roll(sign, dx, 1), dy, 0) for dx in (-1, 0, 1) for dy in (-1, 0, 1)) / 9
        out[f"chaos_{god}"] = blend(blend(stone, rgb(color) * 0.5, np.clip(halo, 0, 0.7)), color, sign)
    for name, (field, mark, sign) in {"rat": ("#3a2a22", "#a8d060", "rat"), "round_shield_a": ("#8f2f26", "#e2d2a8", "sun"), "round_shield_b": ("#35506e", "#e2d2a8", "wolf"), "round_shield_c": ("#6f5a2c", "#2a2420", "axe"), "orc": ("#8e2a20", "#e8dfc6", "tusks"), "skull": ("#8a8578", "#e4dcc4", "skull"), "anchor": ("#4a5c66", "#e0b860", "anchor")}.items():
        out[f"sign_{name}"] = flag("sign" + name, field, mark, motif(sign))
    return out


def textures() -> dict[str, np.ndarray]:
    out = {f"block/material/{name}": image if name.startswith("sign_") or "glow" in name else painted(image, name) for name, image in materials().items()}
    for path in sorted([*WORLDGEN.glob("*/cities/*.json"), *WORLDGEN.glob("*/sites/*.json")]):
        city = json.loads(path.read_text(encoding="utf-8"))
        if "textures" in city:
            out |= {f"block/city/{city['id']}/{part}": image for part, image in city_textures(city).items()
                    if texture_owner(part.rsplit("_", 1)[0] if part[-1].isdigit() else part, city["id"]) == city["id"]}
    return out


def save_all(folder: Path) -> int:
    """Пише всі текстури поселень. Старі текстури міст, яких уже немає в даних, прибирає."""
    images = textures()
    wanted = {folder / f"{name}.png" for name in images}
    for own in ("city", "material"):
        for old in (folder / "block" / own).rglob("*.png"):
            if old not in wanted:
                old.unlink()
    for name, image in images.items():
        target = folder / f"{name}.png"
        target.parent.mkdir(parents=True, exist_ok=True)
        Image.fromarray(np.clip(image + 0.5, 0, 255).astype("uint8"), "RGB").save(target, optimize=True)
    return len(images)
