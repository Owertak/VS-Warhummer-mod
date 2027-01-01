#!/usr/bin/env python3
"""Процедурний генератор усіх текстур мода.

Текстури держав фарбуються лише кольорами з src/WarhammerOldWorld/data/state_profiles.json.
Текстури держав пише стандартна бібліотека, а матеріали 64×64 для міст (settlement_textures.py) потребують numpy і Pillow.
Результат детермінований: повторний запуск дає ті самі байти.
"""
import json
import math
import random
import struct
import sys
import zlib
from pathlib import Path

import settlement_textures

ROOT = Path(__file__).resolve().parent.parent
MOD = ROOT / "src" / "WarhammerOldWorld"
OUTPUT = MOD / "assets" / "wholdworld" / "textures"
PROFILES = MOD / "data" / "state_profiles.json"
ICON_SIZE = 16
SIZE = 64  # чотири пікселі на одиницю моделі
FIELD = 32  # малюнки описані в полі 32×32, піксель це пів одиниці
GRAIN = 7  # найбільше відхилення яскравості пікселя

RGB = tuple[int, int, int]
Pixel = tuple[int, int, int, int]
CLEAR: Pixel = (0, 0, 0, 0)

# Приглушена палітра Vintage Story: символ пікселя -> RGB. Крапка це прозорість.
PALETTE = {
    "k": (46, 36, 28),     # темний контур
    "l": (92, 66, 44),     # шкіра
    "L": (122, 90, 60),    # шкіра на світлі
    "b": (120, 88, 48),    # бронза в тіні
    "B": (158, 120, 68),   # бронза
    "H": (194, 160, 104),  # бронза на світлі
    "g": (92, 104, 100),   # скло в тіні
    "G": (138, 150, 142),  # скло
    "W": (184, 190, 178),  # відблиск скла
    "r": (70, 20, 22),     # кров у тіні
    "R": (104, 30, 30),    # кров
    "P": (134, 48, 42),    # кров на світлі
    "c": (112, 88, 62),    # корок
    "C": (146, 118, 84),   # корок на світлі
}

ICONS = {
    "item/sigmar_talisman": """
.....lLLLLl.....
...lL......Ll...
..l..........l..
..l..........l..
...l........l...
....l......l....
.....lk..kl.....
..kkkkkBBkkkkk..
..kHHHHHHHHBbk..
..kHBBBBBBBBbk..
..kBBbbBBbbbbk..
..kkkkkBbkkkkk..
......kHbk......
......kBbk......
......kBbk......
......kkkk......
""",
    "item/cursed_blood_vial": """
......kkkk......
......kCck......
......kCck......
.....kkkkkk.....
......kWgk......
......kGgk......
.....kWGggk.....
....kWG..ggk....
....kWPRRrgk....
...kWPRRRRrgk...
...kGPRRRRrgk...
...kGRRPRRrgk...
...kGRRRRrrgk...
....kGRRrrgk....
.....kggggk.....
......kkkk......
""",
}



def parse_hex(value: str) -> RGB:
    return tuple(int(value[i:i + 2], 16) for i in (1, 3, 5))


def shade(color: RGB, amount: float) -> RGB:
    """Світліше або темніше на amount одиниць яскравості."""
    return tuple(max(0, min(255, round(channel + amount))) for channel in color)


def mix(a: RGB, b: RGB, share: float) -> RGB:
    return tuple(round(x + (y - x) * share) for x, y in zip(a, b))


def paint(function, seed: str, size: int = SIZE) -> list[list[Pixel]]:
    """function(x, y, rng) повертає RGB або None для прозорого пікселя."""
    rng = random.Random(seed)
    rows = []
    for y in range(size):
        row = []
        for x in range(size):
            color = function(x * FIELD / size, y * FIELD / size, rng) if size == SIZE else function(x, y, rng)
            row.append(CLEAR if color is None else (*color, 255))
        rows.append(row)
    return rows


# --- Матеріали -----------------------------------------------------------------------------------

def wood(base: RGB, seed: str):
    """Волокна вздовж X, рідкі сучки, темні стики дощок через кожні 16 пікселів."""
    rng = random.Random(seed + "-fibre")
    fibre = [rng.uniform(-14, 10) for _ in range(SIZE)]
    knots = [(rng.randrange(FIELD), rng.randrange(FIELD)) for _ in range(2)]

    def pixel(x, y, noise):
        tone = fibre[round(y * 2 + 3 * math.sin(x / 5)) % SIZE] + noise.uniform(-4, 4)
        if any((x - kx) ** 2 / 4 + (y - ky) ** 2 < 3 for kx, ky in knots):
            tone -= 20
        if y % 16 >= 15:
            tone -= 18
        return shade(base, tone)
    return pixel


def metal(base: RGB, seed: str, wear: float = 0.03):
    """Шліфований метал: дрібні смуги вздовж X і поодинокі подряпини."""
    rng = random.Random(seed + "-brush")
    brush = [rng.uniform(-7, 7) for _ in range(SIZE)]

    def pixel(x, y, noise):
        tone = brush[int(y * 2)] + 6 * math.sin((x + y) / 6) + noise.uniform(-3, 3)
        if noise.random() < wear:
            tone += noise.choice((-22, 20))
        return shade(base, tone)
    return pixel


def cloth(base: RGB, seed: str):
    def pixel(x, y, noise):
        return shade(base, (4 if int(x * 2 + y * 2) % 2 else -4) + 5 * math.sin(x / 3) + noise.uniform(-3, 3))
    return pixel


def leather(base: RGB, seed: str):
    def pixel(x, y, noise):
        wrap = -16 if (x + y // 4) % 6 < 1 else 0
        return shade(base, wrap + noise.uniform(-7, 7))
    return pixel


def grains(base: RGB, seed: str):
    def pixel(x, y, noise):
        return shade(base, noise.choice((-16, -8, 0, 0, 10, 22)))
    return pixel


def parchment(base: RGB, seed: str):
    """Пергамент із рядками тексту. Літер немає, тож перекладати нічого."""
    ink = (74, 58, 44)

    def pixel(x, y, noise):
        edge = min(x, y, FIELD - 0.5 - x, FIELD - 0.5 - y)
        color = shade(base, noise.uniform(-5, 5) - (12 if edge < 1 else 0))
        written = 4 <= x < 28 - int(y) * 7 % 9 and 6 <= y < 24 and y % 3 < 1
        return mix(color, ink, 0.75) if written and noise.random() < 0.78 else color
    return pixel


def coin(base: RGB, seed: str):
    """Карбована монета: обідок, двохвоста комета в центрі."""
    def pixel(x, y, noise):
        dx, dy = x - 15.75, y - 15.75
        radius = math.hypot(dx, dy)
        tone = noise.uniform(-4, 4) + (dx + dy) * -0.5
        if 13 < radius < 15:
            tone += 20
        elif 11.5 < radius <= 13:
            tone -= 22
        elif comet(x, y):
            tone += 26
        return shade(base, tone)
    return pixel


# --- Герби держав --------------------------------------------------------------------------------

def comet(x: float, y: float) -> bool:
    """Двохвоста комета Сігмара."""
    dx, dy = x - 15.75, y - 11.5
    star = abs(dx) + abs(dy) < 4.5 or (abs(dx) < 1 and abs(dy) < 7) or (abs(dy) < 1 and abs(dx) < 7)
    tails = 0 < dy < 14 and abs(abs(dx) - 1.5 - dy * 0.28) < 1.3
    return star or tails


def cog(x: float, y: float) -> bool:
    """Шестерня Нульна."""
    dx, dy = x - 15.75, y - 15.75
    radius, angle = math.hypot(dx, dy), math.atan2(dy, dx)
    tooth = math.cos(angle * 8) > 0.1
    return 3.5 < radius < (11.5 if tooth else 8.8)


def inside(rows: list[str], x: float, y: float) -> bool:
    """Чи лежить точка в малюнку 16×16. Межа згладжена, тому сходинок не видно."""
    u, v = x / 2 - 0.375, y / 2 - 0.375
    column, row = math.floor(u), math.floor(v)
    share = 0.0
    for dx, wx in ((0, 1 - (u - column)), (1, u - column)):
        for dy, wy in ((0, 1 - (v - row)), (1, v - row)):
            if 0 <= row + dy < 16 and 0 <= column + dx < 16 and rows[row + dy][column + dx] == "#":
                share += wx * wy
    return share >= 0.5


WOLF = """
..#..........#..
..##........##..
..###......###..
..####....####..
..############..
.##############.
.###..####..###.
.####..##..####.
..############..
...##########...
....########....
.....######.....
......#..#......
......####......
.......##.......
................
""".split()


def wolf(x: float, y: float) -> bool:
    """Голова вовка Ульріка."""
    return inside(WOLF, x, y)


BAT = """
................
................
.#............#.
.##..#....#..##.
.###.##..##.###.
.##############.
.##############.
..############..
..#.########.#..
.....######.....
......####......
......#..#......
.......##.......
................
................
................
""".split()


def bat(x: float, y: float) -> bool:
    """Кажан фон Карштайнів."""
    return inside(BAT, x, y)


EMBLEMS = {"TwinTailedComet": comet, "BrassCogworks": cog, "UlricWolf": wolf, "VampiricBatGothic": bat}


def banner(profile: dict, seed: str):
    """Поле прапора: спосіб поділу кольорів і герб у кожної держави свої."""
    primary, secondary = parse_hex(profile["primaryHex"]), parse_hex(profile["secondaryHex"])
    accent = parse_hex(profile["metalAccentHex"])
    emblem = EMBLEMS[profile["weaponMotif"]]
    fields = {
        "TwinTailedComet": lambda x, y: primary if x < 16 else secondary,               # дві вертикальні половини
        "BrassCogworks": lambda x, y: secondary if y < 4 or y >= 28 else primary,       # смуги зверху і знизу
        "UlricWolf": lambda x, y: secondary if abs(x - 15.5) + abs(y - 14) > 21 else primary,  # скошені кути
        "VampiricBatGothic": lambda x, y: secondary if x < 2 or x >= 30 else primary,   # криваві бічні смуги
    }
    field = fields[profile["weaponMotif"]]

    def pixel(x, y, noise):
        color = field(x, y)
        if emblem(x, y):
            # Комета лягає на обидва кольори поля, тому для неї потрібен метал; решті герб дає другий колір.
            color = accent if profile["weaponMotif"] in ("TwinTailedComet", "BrassCogworks") else secondary
            if color == accent and not all(emblem(x + dx, y + dy) for dx, dy in ((1, 0), (-1, 0))
                                           if 0 <= x + dx < FIELD):
                color = shade(accent, -34)
        return shade(color, (3 if int(x * 2 + y * 2) % 2 else -3) + 4 * math.sin(x / 4) + noise.uniform(-3, 3))
    return pixel


def inlay(profile: dict, seed: str):
    """Смугаста інкрустація з двох кольорів держави."""
    primary, secondary = parse_hex(profile["primaryHex"]), parse_hex(profile["secondaryHex"])

    def pixel(x, y, noise):
        return shade(primary if x // 4 % 2 else secondary, noise.uniform(-5, 5))
    return pixel


# --- Список текстур ------------------------------------------------------------------------------

STEEL, IRON, SILVER = (140, 143, 145), (84, 82, 80), (176, 180, 182)
LEATHER, PARCHMENT, LEAD = (84, 60, 42), (196, 178, 142), (98, 100, 106)

# Держави, чиї предмети вже є в моді. Назва папки -> StateId.
STATES = {
    "reikland": "empire_reikland",
    "nuln": "empire_nuln",
    "middenland": "empire_middenland",
    "sylvania": "sylvania_von_carstein",
}


def textures() -> dict[str, list[list[Pixel]]]:
    result = {name: render_icon(art, Path(name).stem) for name, art in ICONS.items()}

    materials = {
        "material/steel": metal(STEEL, "steel"),
        "material/iron": metal(IRON, "iron", wear=0.08),
        "material/silver": metal(SILVER, "silver", wear=0.015),
        "material/leather": leather(LEATHER, "leather"),
        "material/parchment": parchment(PARCHMENT, "parchment"),
        "material/paper": cloth(PARCHMENT, "paper"),
        "material/wax": cloth((118, 34, 32), "wax"),
        "material/lead": metal(LEAD, "lead", wear=0.06),
        "material/flint": grains((74, 72, 70), "flint"),
        "material/powder": grains((44, 43, 44), "powder"),
        "material/rust": metal((104, 78, 58), "rust", wear=0.12),
        "material/clay_raw": cloth((134, 104, 82), "clay_raw"),
        "material/clay_fired": grains((150, 84, 58), "clay_fired"),
        "material/bone": cloth((176, 164, 136), "bone"),
        "material/ember": grains((214, 164, 92), "ember"),
        "material/gem": cloth((104, 30, 34), "gem"),
        "item/gold_crown": coin((176, 142, 74), "gold_crown"),
        "item/silver_shilling": coin((158, 160, 160), "silver_shilling"),
    }
    profiles = {p["stateId"]: p for p in json.loads(PROFILES.read_text(encoding="utf-8"))}
    for folder, state_id in STATES.items():
        profile = profiles[state_id]
        materials |= {
            f"state/{folder}/wood": wood(parse_hex(profile["woodToneHex"]), folder),
            f"state/{folder}/accent": metal(parse_hex(profile["metalAccentHex"]), folder),
            f"state/{folder}/primary": cloth(parse_hex(profile["primaryHex"]), folder),
            f"state/{folder}/secondary": cloth(parse_hex(profile["secondaryHex"]), folder),
            f"state/{folder}/inlay": inlay(profile, folder),
            f"state/{folder}/banner": banner(profile, folder),
        }
    return result | {name: paint(material, name) for name, material in materials.items()}


def render_icon(art: str, seed: str) -> list[list[Pixel]]:
    rows = art.split()
    if len(rows) != ICON_SIZE or any(len(row) != ICON_SIZE for row in rows):
        raise ValueError(f"{seed}: малюнок має бути {ICON_SIZE}x{ICON_SIZE}")
    rng = random.Random(seed)
    pixels = []
    for row in rows:
        line = []
        for symbol in row:
            if symbol == ".":
                line.append((0, 0, 0, 0))
                continue
            grain = rng.randint(-GRAIN, GRAIN)
            line.append((*(max(0, min(255, channel + grain)) for channel in PALETTE[symbol]), 255))
        pixels.append(line)
    return pixels


def encode_png(pixels: list[list[Pixel]]) -> bytes:
    def chunk(kind: bytes, data: bytes) -> bytes:
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", len(pixels[0]), len(pixels), 8, 6, 0, 0, 0)  # 8 біт, RGBA
    raw = b"".join(b"\0" + bytes(channel for pixel in row for channel in pixel) for row in pixels)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")


def main() -> int:
    generated = textures()
    for name, pixels in generated.items():
        target = OUTPUT / f"{name}.png"
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(encode_png(pixels))
    settlement = settlement_textures.save_all(OUTPUT)
    from culture import pack

    print(f"Згенеровано текстур: {len(generated)}, для поселень: {settlement}, культурних: {pack.save_textures(OUTPUT)}")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
