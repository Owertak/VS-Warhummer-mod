"""Блоки поселень: моделі й blocktypes для міських родин, матеріалів і понад 55 власних форм.

Міські родини мають по варіанту на кожне місто, а його текстури лежать у textures/block/city/<id>/.
Список міст береться з cities/*.json, тож нове місто дістає всі свої блоки без правок тут.

Усі моделі дивляться на південь. Настінні притулені до площини z = 0, схили й сходи підіймаються на північ.
"""
import functools
import json
import math
from pathlib import Path

from generate_shapes import Shape, only_used

ASSETS = Path(__file__).resolve().parent.parent / "src" / "WarhammerOldWorld" / "assets" / "wholdworld"
MATERIAL = "block/material/"
GUN_KINDS = ["great_cannon", "empire_mortar", "helblaster", "helstorm_battery"]
FACING = {"north": 180, "east": 90, "south": 0, "west": 270}
RISING = {"north": 0, "west": 90, "south": 180, "east": 270}
# Скільки варіантів є в кожної масової частини міста, крім основи.
ALTERNATES = {"wall": 3, "roof": 2, "paving": 2, "facade": 2, "lane": 2}
WORLDGEN = Path(__file__).resolve().parent.parent / "src/WarhammerOldWorld/assets/wholdworld/worldgen"
# Що лишається власним у міста з позиченими картинками: саме це видно здалеку.
OWN_PARTS = ("wall", "roof", "banner")
# Вулиці, підлоги й цоколі в містах однієї культури спільні: атлас блоків потрібен під культурні набори.
SHARED_PARTS = ("lane", "floor", "base")
WALL_PARTS = ("wall", "trim", "paving", "lane", "facade", "frame", "base", "floor", "loophole", "roof")
WOODEN = ("facade", "frame", "floor")
MATERIALS = {
    "Metal": ("patina_copper", "gold_plate", "riveted_iron", "riveted_brass", "rusty_iron"),
    "Stone": ("white_marble", "cream_marble", "obsidian", "bleached_bone", "blood_stone", "ember_ground", "dark_slate", "dome_blue", "dome_leaf", "dome_terracotta", "chaos_rune_obsidian", "warp_vein_stone"),
    "Wood": ("frost_logs", "elf_bark", "elf_wood", "skaven_planks"),
    "Cloth": ("cloth_red", "cloth_blue", "cloth_green", "cloth_white", "cloth_purple", "cloth_yellow", "hide", "hide_red"),
    "Soil": ("furrow", "elf_moss"),
    "Ice": ("black_ice",),
}
GLOWING = {"ember_ground": 90, "chaos_rune_obsidian": 48, "warp_vein_stone": 64, "elf_moss": 14}
SOUNDS = {"Metal": "game:block/anvil", "Wood": "game:block/planks", "Cloth": "game:block/cloth", "Soil": "game:block/dirt", "Ice": "game:block/glass", "Plant": "game:block/plant", "Glass": "game:block/glass"}
FIRE_LIGHT, WARM_LIGHT, WARP_LIGHT, SPIRIT_LIGHT, RUNE_LIGHT, WITCH_LIGHT = [4, 5, 19], [6, 4, 16], [20, 6, 14], [27, 4, 14], [7, 5, 15], [18, 4, 12]


def look(*names: str) -> Shape:
    """Зайве потім прибирає only_used, тож залізо й кістку для дрібних деталей маємо завжди."""
    return Shape(**{name: MATERIAL + name for name in (*names, "black_iron", "bleached_bone")})


def city_look(*parts: str) -> Shape:
    """Модель міського блока: справжні текстури підставляє blocktype, тут лише запасні."""
    return Shape(**{part: f"block/city/altdorf/{part}" for part in parts})


def flames(s: Shape, x: float, y: float, z: float, size: float, texture: str = "fire") -> Shape:
    for i, (turn, scale) in enumerate(((45, 1), (0, 0.72), (22, 0.45))):
        half, height = size * scale / 2, size * (0.75 + 0.35 * i)
        s.box(f"flame{i}_{x}_{z}", (x - half, y, z - half), (x + half, y + height, z + half), texture, ry=turn, glow=255)
    return s


def bowl(s: Shape, y: float, width: float, metal: str) -> Shape:
    s.disc("bowl_low", (8, y, 8), width * 0.6, 1.2, metal).disc("bowl", (8, y + 1.2, 8), width * 0.85, 1.6, metal).disc("bowl_rim", (8, y + 2.8, 8), width, 1.2, metal)
    return s.disc("coals", (8, y + 3.4, 8), width * 0.8, 1, "coals")


def legs(s: Shape, spread: float, top: float, metal: str, count: int = 4) -> Shape:
    for i in range(count):
        a = 2 * math.pi * i / count + math.pi / count
        x, z = 8 + math.cos(a) * spread, 8 + math.sin(a) * spread
        s.box(f"leg{i}", (x - 0.6, 0, z - 0.6), (x + 0.6, top, z + 0.6), metal, ry=-math.degrees(a))
        s.box(f"foot{i}", (x - 1, 0, z - 1), (x + 1, 0.8, z + 1), metal, ry=-math.degrees(a))
    return s


def lantern(s: Shape, y: float, glass: str, metal: str, width: float = 5, height: float = 6) -> Shape:
    a, b, m = 8 - width / 2, 8 + width / 2, 0.7
    s.box("lamp_floor", (a - m, y, a - m), (b + m, y + 1, b + m), metal).box("lamp_glass", (a, y + 1, a), (b, y + height, b), glass, fit=("north", "south", "east", "west"), glow=200)
    for i, (x, z) in enumerate(((a, a), (b, a), (a, b), (b, b))):
        s.box(f"lamp_post{i}", (x - m / 2, y + 1, z - m / 2), (x + m / 2, y + height, z + m / 2), metal)
    s.box("lamp_roof", (a - 1, y + height, a - 1), (b + 1, y + height + 1, b + 1), metal).box("lamp_cone", (a + 0.6, y + height + 1, a + 0.6), (b - 0.6, y + height + 2.2, b - 0.6), metal)
    return s


def skull(s: Shape, tag: str, x: float, y: float, z: float, k: float = 1, texture: str = "bleached_bone", dark: str = "black_iron") -> Shape:
    s.box(f"{tag}_cranium", (x - 2 * k, y + 1.2 * k, z - 2 * k), (x + 2 * k, y + 4.6 * k, z + 1.8 * k), texture)
    s.box(f"{tag}_jaw", (x - 1.3 * k, y, z - 0.6 * k), (x + 1.3 * k, y + 1.4 * k, z + 1.7 * k), texture)
    for i in (-1, 1):
        s.box(f"{tag}_eye{i}", (x + i * k - 0.55 * k, y + 2.1 * k, z + 1.6 * k), (x + i * k + 0.55 * k, y + 3.3 * k, z + 1.95 * k), dark)
    return s


# ---------- Міські родини ----------

def city_roof() -> Shape:
    s = city_look("roof", "facade")
    for i in range(4):
        s.box(f"fill{i}", (0, i * 4, 0), (16, i * 4 + 4, 15 - i * 4), "facade")
    # Похила плита лежить точно на діагоналі блока, нижній край трохи звисає.
    s.box("slope", (0, 7.0, -3.2), (16, 9.2, 19.2), "roof", rx=45, origin=(8, 8, 8))
    return s.box("course_a", (0, 9.2, 13.2), (16, 9.8, 19.4), "roof", rx=45, origin=(8, 8, 8)).box("course_b", (0, 9.2, 2.4), (16, 9.8, 7.6), "roof", rx=45, origin=(8, 8, 8))


def city_step() -> Shape:
    s = city_look("paving", "base")
    s.box("low", (0, 0, 0), (16, 7, 16), "base").box("low_tread", (0, 7, 7.5), (16, 8, 16), "paving").box("high", (0, 7, 0), (16, 15, 8), "base")
    return s.box("high_tread", (0, 15, 0), (16, 16, 8.5), "paving")


def city_slab() -> Shape:
    return city_look("paving", "base").box("body", (0, 0, 0), (16, 6.5, 16), "base").box("tread", (0, 6.5, 0), (16, 8, 16), "paving")


def city_merlon() -> Shape:
    s = city_look("wall", "trim").box("body", (0.5, 0, 0.5), (15.5, 12, 15.5), "wall").box("cap", (0, 12, 0), (16, 13.6, 16), "trim")
    return s.box("cap_mid", (2, 13.6, 2), (14, 14.8, 14), "trim").box("cap_top", (4.5, 14.8, 4.5), (11.5, 16, 11.5), "trim")


def city_window() -> Shape:
    s = city_look("window", "frame", "trim")
    s.box("left", (0, 0, 3), (2, 16, 13), "frame").box("right", (14, 0, 3), (16, 16, 13), "frame").box("head", (2, 14, 3), (14, 16, 13), "frame").box("sill", (2, 0, 2), (14, 2, 14), "trim")
    s.box("glass", (2, 2, 7.2), (14, 14, 8.8), "window", fit=("north", "south"), glow=70)
    return s.box("mullion", (7.4, 2, 6.6), (8.6, 14, 9.4), "frame").box("transom", (2, 8.8, 6.7), (14, 9.8, 9.3), "frame")


def city_banner() -> Shape:
    s = Shape(banner="block/city/altdorf/banner", black_iron=MATERIAL + "black_iron", bronze=MATERIAL + "bronze")
    s.box("rod", (0.5, 14.2, 1), (15.5, 15.2, 2), "black_iron").box("knob_l", (-0.3, 13.9, 0.7), (0.7, 15.5, 2.3), "bronze").box("knob_r", (15.3, 13.9, 0.7), (16.3, 15.5, 2.3), "bronze")
    s.box("hook_l", (3, 14.4, 0), (3.8, 15, 1), "black_iron").box("hook_r", (12.2, 14.4, 0), (13, 15, 1), "black_iron")
    s.box("cloth", (1.5, 1.8, 1.2), (14.5, 14.6, 1.8), "banner", fit=("north", "south"))
    for i, (x, low) in enumerate(((1.5, 0.6), (5.8, 0), (10.2, 0.6))):
        s.box(f"tail{i}", (x + 0.3, low, 1.25), (x + 4, 1.8, 1.75), "banner")
    return s


def city_pillar() -> Shape:
    s = city_look("trim", "base").box("foot", (2, 0, 2), (14, 2, 14), "base").disc("shaft", (8, 2, 8), 9, 12, "trim")
    return s.box("neck", (3, 13, 3), (13, 14, 13), "trim").box("capital", (2, 14, 2), (14, 16, 14), "base")


def city_rail() -> Shape:
    return city_look("trim", "wall").box("body", (1, 0, 1), (15, 9, 15), "wall").box("cap", (0, 9, 0), (16, 11, 16), "trim").box("ridge", (3, 11, 3), (13, 12, 13), "trim")


# ---------- Спільне: вулиця, ремесло, порт ----------

def plank_door() -> dict[str, Shape]:
    out = {}
    for part in ("down", "up"):
        s = look("dark_oak", "oak", "black_iron", "bronze", "lamp_glass")
        for i in range(4):
            s.box(f"board{i}", (i * 4 + 0.05, 0, 14.2), (i * 4 + 3.95, 16, 15.8), "dark_oak" if i % 2 else "oak")
        for i, y in enumerate((3, 11)):
            s.box(f"strap{i}", (0.2, y, 13.9), (13, y + 1.4, 16.1), "black_iron")
        if part == "down":
            s.box("kick", (0, 0, 13.95), (16, 2, 16.05), "black_iron").box("ring", (12.4, 13.6, 13.3), (14, 15.4, 16.7), "bronze")
        else:
            s.box("eye_frame", (5, 5, 13.9), (11, 10.6, 16.1), "black_iron").box("eye", (6, 6, 13.8), (10, 9.6, 16.2), "lamp_glass", glow=60).box("lintel", (0, 14.6, 13.9), (16, 16, 16.1), "black_iron")
        out[part] = s
    return out


def street_lamp() -> Shape:
    s = look("black_iron", "lamp_glass", "grey_stone")
    s.box("plinth", (5, 0, 5), (11, 2, 11), "grey_stone").box("post", (7, 2, 7), (9, 8, 9), "black_iron").box("arm", (6, 7, 6), (10, 8, 10), "black_iron")
    return lantern(s, 8, "lamp_glass", "black_iron", 5, 5.6)


def crate() -> Shape:
    s = look("crate_wood", "dark_oak", "black_iron").box("body", (1.4, 0.4, 1.4), (14.6, 13.4, 14.6), "crate_wood")
    for i, (x, z) in enumerate(((0.8, 0.8), (13, 0.8), (0.8, 13), (13, 13))):
        s.box(f"edge{i}", (x, 0, z), (x + 2.2, 14, z + 2.2), "dark_oak")
    s.box("lid_a", (0.8, 12.6, 0.8), (15.2, 14, 3), "dark_oak").box("lid_b", (0.8, 12.6, 13), (15.2, 14, 15.2), "dark_oak").box("brace", (0.9, 6, 7), (15.1, 7.6, 9), "dark_oak", rz=38)
    return s.box("lock", (7, 9, 14.6), (9, 11.6, 15.3), "black_iron")


def barrel() -> Shape:
    s = look("oak", "dark_oak", "black_iron").disc("low", (8, 0, 8), 11, 4, "oak").disc("belly", (8, 4, 8), 13, 8, "oak").disc("top", (8, 12, 8), 11, 3.6, "oak")
    return s.disc("hoop_a", (8, 2.6, 8), 12.2, 1.2, "black_iron").disc("hoop_b", (8, 12, 8), 12.2, 1.2, "black_iron").disc("lid", (8, 14.6, 8), 9, 0.6, "dark_oak").box("bung", (7.2, 15, 7.2), (8.8, 16, 8.8), "dark_oak")


def chimney(top: bool) -> Shape:
    s = look("clay_brick", "grey_stone", "coals", "terracotta").box("stack", (2, 0, 2), (14, 11 if top else 16, 14), "clay_brick")
    if not top:
        return s.box("band", (1.6, 7, 1.6), (14.4, 8.2, 14.4), "grey_stone")
    s.box("cap", (1, 11, 1), (15, 12.6, 15), "grey_stone")
    for i, x in enumerate((3.2, 8.8)):
        s.box(f"pot{i}", (x, 12.6, 6), (x + 4, 16, 10), "terracotta").box(f"soot{i}", (x + 0.8, 15.8, 6.8), (x + 3.2, 16.1, 9.2), "coals", glow=60)
    return s


def pier_post() -> Shape:
    s = look("dark_oak", "rope", "black_iron").disc("pole", (8, 0, 8), 7, 14, "dark_oak").disc("rope_a", (8, 7, 8), 8.2, 1.2, "rope").disc("rope_b", (8, 8.6, 8), 8, 1.2, "rope")
    return s.disc("cap", (8, 14, 8), 7.8, 1.2, "black_iron").box("spill", (10.6, 3, 7), (12, 9, 9), "rope", rz=-8)


def bollard() -> Shape:
    s = look("black_iron", "rope", "grey_stone").box("slab", (3, 0, 3), (13, 1.6, 13), "grey_stone").disc("body", (8, 1.6, 8), 5.4, 7, "black_iron").disc("head", (8, 8.6, 8), 8, 2, "black_iron")
    return s.box("horn", (2, 6, 7), (14, 7.6, 9), "black_iron").disc("rope", (8, 3, 8), 7, 1.4, "rope").box("tail", (8, 1.6, 10), (14, 2.6, 11.4), "rope", ry=22)


def milestone() -> Shape:
    s = look("grey_stone", "rune_glow", "elf_moss").box("foot", (3, 0, 4), (13, 2, 12), "grey_stone").box("body", (4, 2, 5), (12, 12, 11), "grey_stone").box("shoulder", (5, 12, 5.4), (11, 14, 10.6), "grey_stone")
    return s.box("top", (6.4, 14, 6), (9.6, 15, 10), "grey_stone").box("plate", (5.4, 5, 10.9), (10.6, 10.6, 11.4), "grey_stone", fit=("south",)).box("moss", (3.6, 1.8, 4.6), (7, 3.4, 11.4), "elf_moss")


def signpost() -> Shape:
    s = look("dark_oak", "oak", "black_iron", "grey_stone").box("stone", (5, 0, 5), (11, 2, 11), "grey_stone").box("post", (7, 2, 7), (9, 16, 9), "dark_oak").box("cap", (6.4, 15.2, 6.4), (9.6, 16, 9.6), "black_iron")
    for i, (y, turn, reach) in enumerate(((11.6, 12, 13), (8.2, 100, 12), (4.8, 205, 11))):
        s.box(f"board{i}", (8, y, 7.4), (8 + reach - 3, y + 2.8, 8.6), "oak", ry=turn, origin=(8, y, 8)).box(f"tip{i}", (8 + reach - 3, y + 0.7, 7.4), (8 + reach - 1.4, y + 2.1, 8.6), "oak", ry=turn, origin=(8, y, 8))
        s.box(f"nail{i}", (10, y + 1, 7.2), (10.7, y + 1.7, 8.8), "black_iron", ry=turn, origin=(8, y, 8))
    return s


def spike() -> Shape:
    s = look("black_iron").box("socket", (5, 0, 5), (11, 2, 11), "black_iron")
    for i, (w, y, h) in enumerate(((4, 2, 5), (2.8, 7, 4), (1.6, 11, 3), (0.8, 14, 2))):
        s.box(f"shaft{i}", (8 - w / 2, y, 8 - w / 2), (8 + w / 2, y + h, 8 + w / 2), "black_iron", ry=45)
    return s


def shipyard_anchor() -> Shape:
    s = look("black_iron", "bronze", "sign_anchor", "dark_oak", "rope").disc("buoy", (8, 0, 8), 13, 5, "dark_oak").disc("hoop", (8, 1.6, 8), 13.8, 1.6, "black_iron").disc("deck", (8, 5, 8), 11, 1, "bronze")
    s.box("mast", (7.2, 6, 7.2), (8.8, 16, 8.8), "dark_oak").box("plate", (4, 7.5, 8.8), (12, 14.5, 9.4), "sign_anchor", fit=("south", "north")).box("ring", (6, 15, 7.4), (10, 16, 8.6), "bronze")
    return s.box("shank", (7.4, 1, 13), (8.6, 7, 14), "bronze").box("arm", (4.6, 1, 13), (11.4, 2.2, 14), "bronze")


def field_crop() -> Shape:
    s = look("crop", "furrow").box("soil", (0, 0, 0), (16, 1, 16), "furrow")
    for i in range(12):
        x, z = 1.6 + (i % 4) * 4.1, 2.2 + (i // 4) * 5.2
        height = 8 + (i * 7 % 5)
        s.box(f"stem{i}", (x, 1, z), (x + 1, height, z + 1), "crop", rz=(i * 5 % 9) - 4, rx=(i * 3 % 7) - 3).box(f"ear{i}", (x - 0.5, height - 0.6, z - 0.5), (x + 1.5, height + 2.6, z + 1.5), "crop", ry=30)
    return s


def iron_brazier() -> Shape:
    return flames(bowl(legs(look("black_iron", "coals", "fire"), 4.6, 6, "black_iron"), 6, 11, "black_iron"), 8, 10.2, 8, 5)


def wolf_brazier() -> Shape:
    s = bowl(look("grey_stone", "black_iron", "coals", "fire", "rune_amber").box("base", (3, 0, 3), (13, 3, 13), "grey_stone").box("neck", (4.5, 3, 4.5), (11.5, 7, 11.5), "grey_stone"), 7, 12, "black_iron")
    s.box("muzzle", (6, 3.4, 11.5), (10, 6, 15.4), "grey_stone").box("brow", (5, 5.6, 11), (11, 8, 13.4), "grey_stone")
    for i in (-1, 1):
        s.box(f"ear{i}", (8 + i * 2.6 - 0.9, 7.6, 11), (8 + i * 2.6 + 0.9, 10.6, 12.6), "grey_stone", rz=-i * 12).box(f"eye{i}", (8 + i * 1.7 - 0.5, 6.3, 13.2), (8 + i * 1.7 + 0.5, 7.1, 13.7), "rune_amber", glow=200)
        s.box(f"fang{i}", (8 + i * 1.2 - 0.3, 2.4, 14.4), (8 + i * 1.2 + 0.3, 3.6, 15), "black_iron")
    return flames(s, 8, 11.4, 8, 5)


def eternal_flame() -> Shape:
    s = look("grey_stone", "gold_plate", "coals", "fire").disc("dish", (8, 0, 8), 14, 2, "grey_stone").disc("rim", (8, 2, 8), 14, 1, "gold_plate").disc("coals", (8, 2.6, 8), 11, 1, "coals")
    flames(s, 8, 3.4, 8, 8)
    for i, (x, z) in enumerate(((4, 5), (12, 6), (6, 12))):
        s.box(f"tongue{i}", (x - 1.2, 3.4, z - 1.2), (x + 1.2, 8.5 + i, z + 1.2), "fire", ry=20 * i + 10, glow=255)
    return s


def market_stall(color: str) -> Shape:
    s = look("oak", "dark_oak", f"awning_{color}", "crate_wood", "terracotta", "dome_leaf", "straw")
    for i, (x, z) in enumerate(((0.4, 0.4), (14.2, 0.4), (0.4, 14.2), (14.2, 14.2))):
        s.box(f"post{i}", (x, 0, z), (x + 1.4, 14, z + 1.4), "dark_oak")
    s.box("counter", (0.2, 6, 4), (15.8, 7.2, 15), "oak").box("front", (0.6, 0, 13.4), (15.4, 6, 14.2), "oak").box("awning", (-0.6, 13.4, -0.4), (16.6, 14.2, 17.4), f"awning_{color}", rx=9, origin=(8, 14, 8))
    for i in range(4):
        s.box(f"flap{i}", (i * 4.3 - 0.4, 10.4 - i % 2 * 0.6, 16.4), (i * 4.3 + 3.8, 12.6, 16.9), f"awning_{color}")
    s.box("tray_a", (1.4, 7.2, 5), (7, 8.4, 12), "crate_wood").box("fruit_a", (2, 8, 5.6), (6.4, 9.4, 11.4), "terracotta").box("tray_b", (8.6, 7.2, 5), (14.4, 8.4, 12), "crate_wood")
    return s.box("fruit_b", (9.2, 8, 5.6), (13.8, 9.2, 8.6), "dome_leaf").box("bread", (9.4, 8, 9.2), (13.6, 9.8, 11.4), "straw")


def steam_pipe(axis: str) -> Shape:
    s = look("riveted_brass", "black_iron", "bronze")
    if axis == "ud":
        s.disc("tube", (8, 0, 8), 7, 16, "riveted_brass").disc("flange_a", (8, 0, 8), 10, 1.6, "black_iron").disc("flange_b", (8, 14.4, 8), 10, 1.6, "black_iron")
        return s.box("valve", (7.2, 6.4, 11), (8.8, 9.6, 14), "bronze").box("wheel", (5.4, 7.2, 13.6), (10.6, 8.8, 14.4), "bronze")
    s.bar("tube", (0, 8, 8), 16, 7, "riveted_brass").bar("flange_a", (0, 8, 8), 1.6, 10, "black_iron").bar("flange_b", (14.4, 8, 8), 1.6, 10, "black_iron")
    return s.box("valve", (7.2, 11, 7.2), (8.8, 14, 8.8), "bronze").box("wheel", (5.4, 13.6, 7.2), (10.6, 14.4, 8.8), "bronze").box("strut", (6.6, 0, 6.6), (9.4, 5, 9.4), "black_iron")


def port_crane() -> Shape:
    s = look("dark_oak", "oak", "black_iron", "rope", "crate_wood").box("base", (2, 0, 2), (14, 2, 14), "dark_oak").box("mast", (6, 2, 5), (10, 16, 9), "oak").disc("drum", (8, 4, 4), 6, 4, "dark_oak")
    s.box("jib", (7, 13, 4), (9, 15, 18), "oak", rx=-14, origin=(8, 14, 6)).box("strut", (7.3, 8, 8), (8.7, 9.4, 17), "dark_oak", rx=-42, origin=(8, 8, 8)).box("wheel", (6.4, 14.8, 16.4), (9.6, 17.6, 17.6), "black_iron")
    return s.box("line", (7.8, 5, 17), (8.2, 15, 17.4), "rope").box("load", (5.8, 0.8, 15), (10.2, 5, 19.4), "crate_wood").box("collar", (5.6, 10, 4.6), (10.4, 11, 9.4), "black_iron")


def hay_cart() -> Shape:
    s = look("oak", "dark_oak", "black_iron", "straw").box("bed", (2.4, 5, 0), (13.6, 6.2, 13), "oak").box("side_l", (2.4, 6.2, 0), (3.4, 9.4, 13), "dark_oak").box("side_r", (12.6, 6.2, 0), (13.6, 9.4, 13), "dark_oak")
    s.box("axle", (0.6, 3.6, 5.2), (15.4, 4.8, 6.6), "black_iron")
    for i, x in enumerate((0.4, 14.2)):
        for turn in range(4):
            s.box(f"wheel{i}_{turn}", (x, 0.2, 4.4 + 0.1 * turn), (x + 1.4, 8.2, 7.4 - 0.1 * turn), "dark_oak", rx=45 * turn, origin=(x + 0.7, 4.2, 5.9))
        s.box(f"hub{i}", (x - 0.3, 3.4, 5.1), (x + 1.7, 5, 6.7), "black_iron")
    s.box("hay", (3.4, 6.2, 0.6), (12.6, 11, 12.4), "straw").box("hay_top", (4.6, 11, 2), (11.4, 13.4, 10.6), "straw", ry=8)
    return s.box("shaft_l", (4, 4.6, 13), (5, 5.8, 18), "oak", rx=12, origin=(4.5, 5, 13)).box("shaft_r", (11, 4.6, 13), (12, 5.8, 18), "oak", rx=12, origin=(11.5, 5, 13))


def great_cannon() -> Shape:
    s = look("dark_oak", "black_iron", "bronze")
    for i, (z, width, length) in enumerate(((-1, 6.4, 3), (2, 6, 6), (8, 5.2, 6), (14, 4.6, 4), (18, 5.8, 1.6))):
        for turn in range(4):
            side = width * math.tan(math.pi / 8) / 2
            s.box(f"barrel{i}_{turn}", (8 - width / 2, 9 - side, z + turn * 0.004), (8 + width / 2, 9 + side, z + length), "bronze", rz=45 * turn, origin=(8, 9, 8))
    s.box("bore", (6.9, 7.9, 19.2), (9.1, 10.1, 19.7), "black_iron").box("knob", (7, 8, -2.6), (9, 10, -1), "bronze").box("cheek_l", (3.4, 3, 0), (5, 8.4, 12), "dark_oak").box("cheek_r", (11, 3, 0), (12.6, 8.4, 12), "dark_oak")
    s.box("trail", (5.4, 1, -5), (10.6, 3.6, 4), "dark_oak").box("axle", (1, 3.8, 7), (15, 5.2, 8.6), "black_iron")
    for i, x in enumerate((0.4, 13.8)):
        for turn in range(4):
            s.box(f"wheel{i}_{turn}", (x, 0.2, 6), (x + 1.8, 9, 9.6), "dark_oak", rx=45 * turn, origin=(x + 0.9, 4.6, 7.8))
        s.box(f"hub{i}", (x - 0.4, 3.5, 6.7), (x + 2.2, 5.7, 8.9), "black_iron")
    return s


def comet_monument() -> Shape:
    s = look("grey_stone", "gold_plate", "white_marble").box("step", (1, 0, 1), (15, 2, 15), "grey_stone").box("plinth", (4, 2, 4), (12, 6, 12), "white_marble")
    s.disc("core", (8, 9, 8), 5, 3, "gold_plate").box("tail_mid", (7.2, 11, 7.2), (8.8, 16, 8.8), "gold_plate").box("tail_l", (4.6, 10.6, 7.4), (6, 15, 8.6), "gold_plate", rz=22).box("tail_r", (10, 10.6, 7.4), (11.4, 15, 8.6), "gold_plate", rz=-22)
    return s.box("ray_l", (3, 9.6, 7.4), (6, 10.8, 8.6), "gold_plate").box("ray_r", (10, 9.6, 7.4), (13, 10.8, 8.6), "gold_plate").box("ray_d", (7.2, 6, 7.2), (8.8, 9, 8.8), "gold_plate")


def pamphlet_board() -> Shape:
    """Дошка листівок: вузька, заввишки два блоки, з дашком, розшуками й новинами в кілька шарів."""
    s = look("dark_oak", "oak", "black_iron", "grey_stone")
    s.textures |= {"parchment": "wholdworld:material/parchment", "wax": "wholdworld:material/wax"}
    s.box("plinth", (2, 0, 5), (14, 2, 11), "grey_stone").box("post_l", (1.6, 2, 7), (3.2, 27, 9), "dark_oak").box("post_r", (12.8, 2, 7), (14.4, 27, 9), "dark_oak")
    for i in range(4):
        s.box(f"plank{i}", (1.2, 8 + i * 4, 7.4), (14.8, 11.9 + i * 4, 8.6), "oak")
    s.box("rail_low", (0.8, 7, 7), (15.2, 8, 9.2), "dark_oak").box("rail_top", (0.8, 24, 7), (15.2, 25, 9.2), "dark_oak")
    sheets = ((1.8, 15.4, 7.4, 23.4, 4), (8.2, 16.6, 13.8, 23.6, -5), (2.4, 8.6, 6.2, 14.8, -7), (6.8, 8.4, 10.6, 15.8, 3), (10.8, 9.4, 14.2, 15.2, 6), (5.6, 13.2, 9.8, 18.4, -3))
    for i, (x1, y1, x2, y2, turn) in enumerate(sheets):
        z = 8.62 + i * 0.06
        s.box(f"sheet{i}", (x1, y1, z), (x2, y2, z + 0.05), "parchment", rz=turn, fit=("north", "south")).box(f"nail{i}", ((x1 + x2) / 2 - 0.25, y2 - 0.9, z), ((x1 + x2) / 2 + 0.25, y2 - 0.4, z + 0.4), "black_iron")
        if i % 2 == 0:
            s.box(f"seal{i}", (x2 - 1.7, y1 + 0.5, z), (x2 - 0.5, y1 + 1.7, z + 0.2), "wax", rz=45)
    s.box("roof_front", (-0.6, 26, 7), (16.6, 27, 13), "dark_oak", rx=28, origin=(8, 27, 8)).box("roof_back", (-0.6, 26, 3), (16.6, 27, 9), "dark_oak", rx=-28, origin=(8, 27, 8))
    return s.box("ridge", (-1, 26.8, 7.2), (17, 28, 8.8), "oak").box("hook", (14.4, 20, 8), (17, 20.8, 8.8), "black_iron").box("bell", (15.8, 17.6, 7.4), (17.6, 20, 9.2), "black_iron")


def sewer_grate() -> Shape:
    s = look("grey_stone", "black_iron", "rusty_iron")
    for name, start, end in (("n", (0, 0, 0), (16, 16, 2.4)), ("s", (0, 0, 13.6), (16, 16, 16)), ("w", (0, 0, 2.4), (2.4, 16, 13.6)), ("e", (13.6, 0, 2.4), (16, 16, 13.6))):
        s.box(f"rim_{name}", start, end, "grey_stone")
    for i in range(4):
        s.box(f"bar{i}", (3.4 + i * 2.7, 13.6, 2.4), (4.6 + i * 2.7, 15.2, 13.6), "rusty_iron")
    return s.box("cross", (2.4, 13, 7.2), (13.6, 14.6, 8.8), "black_iron").box("hinge", (5, 14.8, 1.8), (11, 15.8, 3), "black_iron").box("dark", (2.4, 0, 2.4), (13.6, 1, 13.6), "black_iron")


def mine_rail() -> Shape:
    """Вузькоколійка врівень із бруківкою: баласт, шпали й дві залізні рейки."""
    s = look("grey_stone", "dark_oak", "rusty_iron", "black_iron").box("ballast", (0, 0, 0), (16, 14, 16), "grey_stone")
    for i in range(3):
        s.box(f"sleeper{i}", (1, 13.4, 1.2 + i * 5.4), (15, 15, 3.8 + i * 5.4), "dark_oak")
    for i, x in enumerate((3, 11.4)):
        s.box(f"rail{i}", (x, 15, 0), (x + 1.6, 16.4, 16), "rusty_iron").box(f"head{i}", (x - 0.2, 16.4, 0), (x + 1.8, 17, 16), "black_iron")
    return s


def stained_glass() -> Shape:
    """Скляна стіна собору: одна картина у свинцевій сітці на весь блок, уночі світиться зсередини."""
    s = look("stained_glass", "black_iron", "grey_stone").box("glass", (0, 0, 7.2), (16, 16, 8.8), "stained_glass", fit=("north", "south"), glow=110)
    for i, x in enumerate((0, 7.6, 15.2)):
        s.box(f"lead{i}", (x, 0, 6.9), (x + 0.8, 16, 9.1), "black_iron")
    return s.box("bar_a", (0, 5, 6.95), (16, 5.7, 9.05), "black_iron").box("bar_b", (0, 10.6, 6.95), (16, 11.3, 9.05), "black_iron")


def stagecoach() -> Shape:
    """Поштовий диліжанс на дві коробки завдовжки: кузов, віконця, козли, скрині на даху й чотири колеса."""
    s = look("dark_oak", "oak", "black_iron", "gold_plate", "lamp_glass", "cloth_red", "crate_wood", "rope")
    s.box("chassis", (4, 6, -14), (12, 7.6, 29), "dark_oak").box("cabin", (0.6, 8, -8), (15.4, 22, 15), "cloth_red").box("belly", (1.6, 6.8, -6.4), (14.4, 8, 13.4), "dark_oak")
    s.box("roof", (-0.4, 22, -9.4), (16.4, 23.4, 16.4), "dark_oak").box("trim_low", (0.2, 12.4, -8.3), (15.8, 13.4, 15.3), "gold_plate").box("trim_top", (0.2, 20.8, -8.3), (15.8, 21.6, 15.3), "gold_plate")
    for side, x in (("l", 0.3), ("r", 15.1)):
        s.box(f"door_{side}", (x, 8.6, 0), (x + 0.6, 21, 7), "dark_oak").box(f"pane_{side}", (x - 0.1, 14.4, 1), (x + 0.7, 20, 6), "lamp_glass", glow=70).box(f"step_{side}", (-1.6 if side == "l" else 15.4, 5, 1), (0.6 if side == "l" else 17.6, 5.8, 6), "black_iron")
        for i, z in enumerate((-6.6, 9.2)):
            s.box(f"window_{side}{i}", (x - 0.05, 14.4, z), (x + 0.65, 19.6, z + 4.2), "lamp_glass", glow=70)
        for end, z, r in (("back", -7, 6.4), ("front", 20, 5)):
            wx = -1.8 if side == "l" else 16
            for turn in range(4):
                s.box(f"rim_{side}{end}{turn}", (wx + turn * 0.01, 0.4, z - r * 0.42), (wx + 1.8 - turn * 0.01, 0.4 + 2 * r, z + r * 0.42), "dark_oak", rx=45 * turn, origin=(wx + 0.9, 0.4 + r, z))
            s.box(f"hub_{side}{end}", (wx - 0.4, r - 0.8, z - 1.2), (wx + 2.2, r + 1.6, z + 1.2), "gold_plate")
    s.box("axle_b", (-1, 5.8, -7.8), (17, 7.2, -6.2), "black_iron").box("axle_f", (-1, 4.6, 19.2), (17, 6, 20.8), "black_iron")
    s.box("box_floor", (1.4, 11, 15), (14.6, 12, 23), "oak").box("box_seat", (1.4, 12, 15.4), (14.6, 15, 19), "dark_oak").box("box_back", (1.4, 15, 15.2), (14.6, 20, 16.4), "cloth_red").box("foot", (2, 8, 22), (14, 12.6, 23), "oak", rx=-20)
    s.box("trunk_a", (2, 23.4, -7), (9, 28, 0), "crate_wood").box("trunk_b", (7, 23.4, 1.4), (14, 27, 7.6), "oak").box("roll", (2, 23.4, 9), (14, 26, 12), "rope").box("rail_l", (0, 25, -9), (0.8, 25.8, 16), "black_iron").box("rail_r", (15.2, 25, -9), (16, 25.8, 16), "black_iron")
    for i, x in enumerate((0.6, 13.8)):
        s.box(f"lamp{i}", (x, 15, 15.2), (x + 1.8, 18.4, 17), "lamp_glass", glow=200).box(f"lamp_cap{i}", (x - 0.3, 18.4, 14.9), (x + 2.1, 19.2, 17.3), "black_iron")
    s.box("horn", (6.4, 16.4, -8.9), (9.6, 19.6, -8.2), "gold_plate", rz=45)
    return s.box("shaft_l", (3.6, 5.4, 22), (4.8, 6.6, 31), "oak", rx=6, origin=(4, 6, 22)).box("shaft_r", (11.2, 5.4, 22), (12.4, 6.6, 31), "oak", rx=6, origin=(12, 6, 22))


# ---------- Гноми ----------

def rune_column() -> Shape:
    s = look("dwarf_stone", "rune_glow", "riveted_brass").box("foot", (1, 0, 1), (15, 2, 15), "dwarf_stone").box("shaft", (3, 2, 3), (13, 14, 13), "dwarf_stone").box("capital", (1, 14, 1), (15, 16, 15), "dwarf_stone")
    for side, start, end in (("south", (4, 3, 13), (12, 13, 13.5)), ("north", (4, 3, 2.5), (12, 13, 3)), ("east", (13, 3, 4), (13.5, 13, 12)), ("west", (2.5, 3, 4), (3, 13, 12))):
        s.box(f"rune_{side}", start, end, "rune_glow", fit=(side,), glow=90)
    return s.box("band_a", (2.6, 2, 2.6), (13.4, 3, 13.4), "riveted_brass").box("band_b", (2.6, 13, 2.6), (13.4, 14, 13.4), "riveted_brass")


def ancestor_head() -> Shape:
    s = look("dwarf_stone", "bronze", "rune_amber").box("block", (1, 0, 0), (15, 16, 4), "dwarf_stone").box("face", (3.4, 6, 4), (12.6, 13, 8), "dwarf_stone").box("helm", (2.6, 11.6, 3.6), (13.4, 15.4, 8.6), "bronze").box("crest", (7, 13, 4), (9, 16, 9.4), "bronze")
    s.box("nose", (6.8, 7, 8), (9.2, 11, 10), "dwarf_stone").box("beard", (3, 1.6, 4), (13, 7, 8.4), "bronze").box("beard_mid", (5.6, 0, 4.4), (10.4, 3, 9), "bronze").box("moustache", (4, 6, 8), (12, 7.6, 9.4), "bronze")
    for i in (-1, 1):
        s.box(f"eye{i}", (8 + i * 2.5 - 0.8, 9.6, 7.8), (8 + i * 2.5 + 0.8, 10.8, 8.3), "rune_amber", glow=160).box(f"braid{i}", (8 + i * 4.4 - 0.9, 0.6, 5), (8 + i * 4.4 + 0.9, 6, 9.2), "bronze")
        s.box(f"horn{i}", (8 + i * 5.8 - 0.9, 12.6, 5), (8 + i * 5.8 + 0.9, 16, 7), "dwarf_stone", rz=-i * 18)
    return s


def dwarf_rune_lamp() -> Shape:
    s = look("riveted_brass", "rune_amber", "black_iron", "dwarf_stone").box("base", (3, 0, 3), (13, 2, 13), "dwarf_stone").disc("ring", (8, 2, 8), 9, 1.4, "riveted_brass").disc("core", (8, 3.4, 8), 6, 8, "rune_amber")
    for i, (x, z) in enumerate(((3.6, 3.6), (11, 3.6), (3.6, 11), (11, 11))):
        s.box(f"cage{i}", (x, 2, z), (x + 1.4, 12, z + 1.4), "black_iron")
    for element in s.elements:
        if element["name"].startswith("core"):
            for face in element["faces"].values():
                face["glow"] = 230
    return s.disc("cap", (8, 11.4, 8), 10, 1.6, "riveted_brass").box("top", (6, 13, 6), (10, 15, 10), "riveted_brass").box("knob", (7.2, 15, 7.2), (8.8, 16, 8.8), "black_iron")


# ---------- Сільванія ----------

def witchfire_lantern() -> Shape:
    s = look("black_iron", "witch_glow", "bleached_bone").box("base", (5.5, 0, 5.5), (10.5, 1.4, 10.5), "black_iron").box("stem", (7.2, 1.4, 7.2), (8.8, 5, 8.8), "black_iron")
    s.box("glow", (5.8, 6, 5.8), (10.2, 11.6, 10.2), "witch_glow", ry=45, glow=230).box("hood", (4.8, 11.4, 4.8), (11.2, 12.6, 11.2), "black_iron").box("spire", (6.8, 12.6, 6.8), (9.2, 14.6, 9.2), "black_iron").box("tip", (7.5, 14.6, 7.5), (8.5, 16, 8.5), "black_iron")
    for i, (x, z) in enumerate(((5, 5), (10, 5), (5, 10), (10, 10))):
        s.box(f"claw{i}", (x, 4.6, z), (x + 1, 11.6, z + 1), "black_iron")
    return skull(s, "skull", 8, 1.2, 10.6, 0.6)


def gargoyle() -> Shape:
    s = look("grey_stone", "witch_glow").box("ledge", (2, 0, 0), (14, 3, 10), "grey_stone").box("body", (5, 3, 2), (11, 9, 8), "grey_stone", rx=16).box("head", (5.6, 8, 6.6), (10.4, 12, 11), "grey_stone").box("snout", (6.4, 7.6, 10.6), (9.6, 9.8, 13.4), "grey_stone").box("jaw", (6.6, 6.4, 10), (9.4, 7.4, 12.6), "grey_stone", rx=12)
    for i in (-1, 1):
        s.box(f"horn{i}", (8 + i * 2 - 0.6, 11.4, 6.6), (8 + i * 2 + 0.6, 15.4, 7.8), "grey_stone", rz=-i * 20).box(f"eye{i}", (8 + i * 1.4 - 0.45, 10, 10.8), (8 + i * 1.4 + 0.45, 10.8, 11.3), "witch_glow", glow=150)
        s.box(f"wing{i}", (8 + i * 5.2 - 0.6, 5, 0.6), (8 + i * 5.2 + 0.6, 15, 6.4), "grey_stone", rz=-i * 22).box(f"wing_tip{i}", (8 + i * 7 - 0.5, 10, 0.8), (8 + i * 7 + 0.5, 15.6, 4), "grey_stone", rz=-i * 34)
        s.box(f"claw{i}", (8 + i * 2.4 - 1, 2.8, 7), (8 + i * 2.4 + 1, 5, 11), "grey_stone")
    return s


def gravestone(kind: str) -> Shape:
    s = look("grey_stone", "elf_moss", "furrow").box("mound", (3, 0, 4), (13, 1.4, 16), "furrow")
    if kind == "cross":
        s.box("foot", (4.6, 0, 1.4), (11.4, 2, 5), "grey_stone").box("upright", (6.8, 2, 2.2), (9.2, 14, 4.2), "grey_stone").box("arms", (3.4, 8.6, 2.3), (12.6, 11, 4.1), "grey_stone").box("moss", (3.4, 10.9, 2.4), (6, 11.5, 4), "elf_moss")
        return s.box("ring", (5.4, 7.4, 2.8), (10.6, 12.4, 3.6), "grey_stone", rz=45)
    s.box("slab", (3.4, 0, 1.6), (12.6, 10, 4), "grey_stone", rx=-5, rz=3).box("head", (4.8, 9.8, 1.8), (11.2, 12, 3.8), "grey_stone", rx=-5, rz=3)
    return s.box("text", (5, 4, 3.9), (11, 8.6, 4.3), "grey_stone", rx=-5, rz=3).box("moss", (3.2, 0.6, 1.4), (7, 3, 4.4), "elf_moss", rz=3)


def cemetery_fence() -> Shape:
    s = look("black_iron").box("rail_a", (0, 3, 7.4), (16, 4, 8.6), "black_iron").box("rail_b", (0, 10, 7.4), (16, 11, 8.6), "black_iron")
    for i in range(5):
        x, h = 1.2 + i * 3.4, 13.6 if i % 2 else 12
        s.box(f"bar{i}", (x - 0.4, 0, 7.6), (x + 0.4, h, 8.4), "black_iron").box(f"tip{i}", (x - 0.75, h, 7.3), (x + 0.75, h + 1.5, 8.7), "black_iron", rz=45)
    return s


def gothic_window() -> Shape:
    s = look("grey_stone", "stained_glass", "black_iron").box("left", (0, 0, 3), (2.4, 16, 13), "grey_stone").box("right", (13.6, 0, 3), (16, 16, 13), "grey_stone").box("sill", (2.4, 0, 2.4), (13.6, 1.6, 13.6), "grey_stone")
    s.box("glass", (2.4, 1.6, 7.3), (13.6, 15, 8.7), "stained_glass", fit=("north", "south"), glow=80).box("head", (2.4, 14.4, 3), (13.6, 16, 13), "grey_stone")
    s.box("arch_l", (1.4, 11, 3.4), (3.4, 17, 12.6), "grey_stone", rz=-42).box("arch_r", (12.6, 11, 3.4), (14.6, 17, 12.6), "grey_stone", rz=42)
    return s.box("mullion", (7.4, 1.6, 6.8), (8.6, 14.4, 9.2), "grey_stone").box("bar_a", (2.4, 5.6, 7), (13.6, 6.2, 9), "black_iron").box("bar_b", (2.4, 9.8, 7), (13.6, 10.4, 9), "black_iron")


def gibbet() -> Shape:
    s = look("black_iron", "bleached_bone", "rusty_iron").box("chain", (7.6, 13, 7.6), (8.4, 16, 8.4), "black_iron").disc("top", (8, 12, 8), 6, 1, "rusty_iron").disc("mid", (8, 6.4, 8), 8.6, 0.8, "rusty_iron").disc("floor", (8, 1, 8), 7, 1, "rusty_iron")
    for i in range(6):
        a = math.pi / 3 * i
        s.box(f"rib{i}", (8 + math.cos(a) * 3.7 - 0.35, 1.6, 8 + math.sin(a) * 3.7 - 0.35), (8 + math.cos(a) * 3.7 + 0.35, 12.4, 8 + math.sin(a) * 3.7 + 0.35), "black_iron")
    return skull(s, "skull", 8, 7.4, 8, 0.8).box("spine", (7.4, 2, 7.2), (8.6, 7.4, 8.4), "bleached_bone").box("ribs", (5.8, 4.6, 6.8), (10.2, 6.4, 9.2), "bleached_bone").box("thigh", (5.8, 2, 8), (10, 3, 9.6), "bleached_bone", ry=20)


def skull_frieze() -> Shape:
    s = look("grey_stone", "bleached_bone", "black_iron").box("panel", (0, 1, 0), (16, 15, 2), "grey_stone").box("ledge_a", (0, 0, 0), (16, 2, 4), "grey_stone").box("ledge_b", (0, 14, 0), (16, 16, 4), "grey_stone")
    return skull(skull(skull(s, "mid", 8, 4, 3.4, 1.35), "left", 2.6, 4.6, 3, 0.95), "right", 13.4, 4.6, 3, 0.95)


def portcullis() -> Shape:
    s = look("rusty_iron", "black_iron")
    for i in range(4):
        s.box(f"bar{i}", (1.2 + i * 4, 0, 7), (2.8 + i * 4, 16, 9), "rusty_iron").box(f"stripe{i}", (0, 1.4 + i * 4, 7.3), (16, 2.6 + i * 4, 8.7), "black_iron")
        s.box(f"rivet{i}", (1.4 + i * 4, 5.4 + (i % 2) * 4, 6.6), (2.6 + i * 4, 6.6 + (i % 2) * 4, 9.4), "black_iron")
    return s


def portcullis_moving() -> Shape:
    """Решітка в русі: десять ланок сховано в мурі над проходом, вони виїжджають униз."""
    s = look("rusty_iron", "black_iron")
    grate = s.pivot("grate", (8, 0, 8))
    for i in range(4):
        x = 1.2 + i * 4
        for row in range(10):
            grate.box(f"bar{i}_{row}", (x, 16 * row, 7), (x + 1.6, 16 * (row + 1), 9), "rusty_iron")
        grate.box(f"tip{i}", (x + 0.3, -1.6, 7.3), (x + 1.3, 0, 8.7), "black_iron")
    for row in range(40):
        grate.box(f"stripe{row}", (0, 1.4 + row * 4, 7.3), (16, 2.6 + row * 4, 8.7), "black_iron")
    for drop in range(1, 13):
        s.animate(f"lower{drop}", 90, {0: {"grate": {"y": 0}}, 70: {"grate": {"y": -16 * drop + 2}}, 76: {"grate": {"y": -16 * drop}}}, loop=False)
        s.animate(f"raise{drop}", 90, {0: {"grate": {"y": -16 * drop}}, 89: {"grate": {"y": 0}}}, loop=False)
    return s


# ---------- Рухомі механізми ----------

QUARTERS = {0: 0, 30: 90, 60: 180, 90: 270}


def windmill_sails() -> Shape:
    """Чотири крила з ґратами й полотном, розмах сімнадцять блоків. Вісь дивиться на південь."""
    s = look("oak", "dark_oak", "canvas", "black_iron")
    s.box("axle", (6.4, 6.4, -6), (9.6, 9.6, 8), "dark_oak")
    rotor = s.pivot("rotor", (8, 8, 8))
    rotor.box("hub", (4, 4, 7), (12, 12, 12), "dark_oak").box("cap", (5.6, 5.6, 12), (10.4, 10.4, 13.4), "black_iron")
    for arm in range(4):
        sail = rotor.pivot(f"arm{arm}", (8, 8, 8), rz=90 * arm)
        for part in range(8):
            low = 12 + part * 15
            sail.box(f"spar{arm}_{part}", (7, low, 8.4), (9, low + 15, 10.4), "oak")
            if part:
                sail.box(f"lath{arm}_{part}", (2, low, 8.8), (26, low + 1, 9.8), "dark_oak")
            if 0 < part < 8:
                sail.box(f"cloth{arm}_{part}", (9, low + 0.6, 9.2), (25, low + 15, 9.6), "canvas")
        for i, x in enumerate((16.4, 25)):
            for part in range(1, 8):
                sail.box(f"rail{arm}_{i}_{part}", (x, 12 + part * 15, 8.9), (x + 1, 27 + part * 15, 9.9), "oak")
        sail.box(f"tip{arm}", (2, 131, 8.8), (26, 132.4, 9.8), "dark_oak")
    return s.animate("turn", 120, {frame: {"rotor": {"rz": angle}} for frame, angle in QUARTERS.items()})


def water_wheel() -> Shape:
    """Колесо з лопатями, сім блоків упоперек. Вісь дивиться на південь."""
    s = look("oak", "dark_oak", "black_iron", "elf_moss")
    s.box("axle", (6, 6, -6), (10, 10, 22), "dark_oak")
    rotor = s.pivot("rotor", (8, 8, 8))
    rotor.box("hub", (3.4, 3.4, 1), (12.6, 12.6, 15), "dark_oak").box("band", (3, 3, 6), (13, 13, 10), "black_iron")
    for arm in range(12):
        spoke = rotor.pivot(f"spoke{arm}", (8, 8, 8), rz=30 * arm)
        for i, z in enumerate((1.4, 12.6)):
            spoke.box(f"beam{arm}_{i}", (7, 12, z), (9, 54, z + 2), "oak")
            spoke.box(f"rim{arm}_{i}", (-6, 50, z + 0.2), (22, 53, z + 1.8), "dark_oak")
        spoke.box(f"paddle{arm}", (7.2, 44, 1), (8.8, 58, 15), "elf_moss" if arm % 4 == 1 else "oak")
    return s.animate("turn", 120, {frame: {"rotor": {"rz": angle}} for frame, angle in QUARTERS.items()})


def harbour_crane() -> Shape:
    """Портовий кран: вежа стоїть, стріла з вантажем повільно ходить між кораблем і причалом."""
    s = look("oak", "dark_oak", "black_iron", "rope", "crate_wood")
    s.box("sole", (-8, 0, -8), (24, 4, 24), "dark_oak")
    for row in range(6):
        s.box(f"mast{row}", (4, 4 + row * 16, 4), (12, 20 + row * 16, 12), "oak")
    for i, (x, z) in enumerate(((-7, -7), (20, -7), (-7, 20), (20, 20))):
        s.box(f"leg{i}", (x, 4, z), (x + 3, 44, z + 3), "dark_oak", rz=-14 if x < 0 else 14, rx=14 if z < 0 else -14, origin=(x + 1.5, 4, z + 1.5))
    s.disc("ring", (8, 96, 8), 20, 3, "black_iron")
    jib = s.pivot("jib", (8, 100, 8))
    jib.box("cabin", (-2, 99, -12), (18, 118, 12), "crate_wood").box("cabin_roof", (-4, 118, -14), (20, 121, 14), "dark_oak").disc("drum", (8, 121, 2), 10, 6, "dark_oak")
    for part in range(8):
        jib.box(f"boom{part}", (6, 104 + part * 6, 10 + part * 15), (10, 109 + part * 6, 26 + part * 15), "oak", rx=-21)
    jib.box("stay", (7.4, 126, 6), (8.6, 127.2, 128), "rope", rx=-11, origin=(8, 126, 6)).box("wheel", (5, 148, 126), (11, 156, 134), "black_iron")
    load = jib.pivot("load", (8, 150, 130))
    for part in range(6):
        load.box(f"line{part}", (7.5, 60 + part * 15, 129.5), (8.5, 75 + part * 15, 130.5), "rope")
    load.box("hook", (6.8, 56, 129), (9.2, 60, 131), "black_iron").box("crate", (0, 40, 122), (16, 56, 138), "crate_wood")
    load.box("sling_a", (-0.4, 47, 129), (16.4, 57, 131), "rope").box("sling_b", (7, 47, 121.6), (9, 57, 138.4), "rope")
    sway = lambda angle: {"rx": angle, "rz": angle * 0.6}
    return s.animate("slew", 900, {
        0: {"jib": {"ry": -38}, "load": sway(0)}, 120: {"jib": {"ry": -38}, "load": sway(1)}, 240: {"jib": {"ry": 0}, "load": sway(-4)}, 360: {"jib": {"ry": 38}, "load": sway(3)},
        480: {"jib": {"ry": 38}, "load": sway(-1)}, 570: {"jib": {"ry": 38}, "load": sway(0)}, 690: {"jib": {"ry": 0}, "load": sway(4)}, 810: {"jib": {"ry": -38}, "load": sway(-3)}})


FLAG_PARTS = 6


def city_flag() -> Shape:
    """Прапор на щоглі. Полотнище з шести ланок, кожна гойдається слідом за попередньою."""
    s = Shape(banner="block/city/altdorf/banner", oak=MATERIAL + "oak", bronze=MATERIAL + "bronze", black_iron=MATERIAL + "black_iron")
    for part in range(4):
        s.box(f"pole{part}", (7.2, part * 16, 7.2), (8.8, part * 16 + 16, 8.8), "oak")
    s.box("knob", (6.4, 64, 6.4), (9.6, 67, 9.6), "bronze").box("socket", (6, 0, 6), (10, 3, 10), "black_iron")
    width, holder = 7.0, s
    for part in range(FLAG_PARTS):
        left = 8.8 + part * width
        holder = holder.pivot(f"cloth{part}", (left, 48, 8))
        holder.box(f"field{part}", (left, 34, 7.75), (left + width + 0.05, 62, 8.25), "banner")
        faces, step = holder.elements[-1]["faces"], 16 / FLAG_PARTS
        # Герб один на все полотнище, зі зворотного боку він дзеркальний, як на справжньому прапорі.
        faces["south"]["uv"] = [round(part * step, 3), 0, round((part + 1) * step, 3), 16]
        faces["north"]["uv"] = [round((part + 1) * step, 3), 0, round(part * step, 3), 16]
    keys = {frame: {f"cloth{part}": {"ry": round((4 + part * 2.4) * math.sin(frame / 80 * math.tau - part * 0.95), 2)} for part in range(FLAG_PARTS)} for frame in range(0, 80, 10)}
    return s.animate("wave", 80, keys)


# ---------- Скавени й орки ----------

def warpstone_cluster() -> Shape:
    s = look("warp_glow", "warp_vein_stone").disc("rock", (8, 0, 8), 11, 2.4, "warp_vein_stone")
    for i, (x, z, w, h, rx, rz) in enumerate(((8, 8, 4, 14, 4, 3), (4.6, 6, 2.6, 9, -14, 20), (11.6, 6.6, 2.8, 10, -10, -18), (6.6, 11.6, 2.4, 7, 22, 8), (10.6, 11.2, 2, 6, 20, -14))):
        s.box(f"shard{i}", (x - w / 2, 0, z - w / 2), (x + w / 2, h * 0.75, z + w / 2), "warp_glow", rx=rx, rz=rz, origin=(x, 0, z), glow=200)
        s.box(f"point{i}", (x - w / 3.4, h * 0.75, z - w / 3.4), (x + w / 3.4, h, z + w / 3.4), "warp_glow", rx=rx, rz=rz, origin=(x, 0, z), glow=230)
    return s


def warp_condenser() -> Shape:
    s = look("rusty_iron", "bronze", "warp_glow", "black_iron").box("base", (2, 0, 2), (14, 2.4, 14), "rusty_iron").disc("coil_a", (8, 2.4, 8), 9, 2, "bronze").disc("stem", (8, 4, 8), 4, 7, "warp_glow").disc("coil_b", (8, 6, 8), 8, 1.4, "bronze").disc("coil_c", (8, 9, 8), 7, 1.4, "bronze")
    for element in s.elements:
        if element["name"].startswith("stem"):
            for face in element["faces"].values():
                face["glow"] = 220
    return s.box("head", (5.4, 10.6, 5.4), (10.6, 13, 10.6), "rusty_iron").box("prong_l", (4, 12, 7.4), (5.2, 16, 8.6), "black_iron", rz=14).box("prong_r", (10.8, 12, 7.4), (12, 16, 8.6), "black_iron", rz=-14).box("spark", (7, 13, 7), (9, 15, 9), "warp_glow", ry=45, glow=255)


def skaven_rune_sign() -> Shape:
    s = look("skaven_planks", "sign_rat", "rope", "bleached_bone").box("post", (7, 0, 0), (9, 16, 2), "skaven_planks", rz=3).box("plate", (2, 4, 2), (14, 15, 3), "sign_rat", rz=-5, fit=("south",)).box("lash_a", (6.4, 13, -0.2), (9.6, 14, 3.4), "rope").box("lash_b", (6.4, 5, -0.2), (9.6, 6, 3.4), "rope")
    return skull(s, "skull", 8, 0.6, 2.4, 0.75)


def skaven_scaffold() -> Shape:
    s = look("skaven_planks", "rope", "rusty_iron")
    for i, (x, z) in enumerate(((0.6, 0.6), (13.4, 0.8), (0.8, 13.4), (13.2, 13.2))):
        s.box(f"pole{i}", (x, 0, z), (x + 2, 16, z + 2), "skaven_planks", rz=(i % 3 - 1) * 2).box(f"lash{i}", (x - 0.3, 12, z - 0.3), (x + 2.3, 13.4, z + 2.3), "rope")
    s.box("floor_a", (0, 14, 0), (16, 15, 7.4), "skaven_planks").box("floor_b", (0.4, 14.3, 8), (15.6, 15.4, 15.8), "skaven_planks", ry=2)
    return s.box("brace_a", (1, 7, 0.8), (15, 8.4, 2), "skaven_planks", rz=38).box("brace_b", (1, 7, 14), (15, 8.4, 15.2), "skaven_planks", rz=-34).box("nail", (7, 15, 3), (8, 15.8, 4), "rusty_iron")


def disguised_hatch() -> Shape:
    s = look("elf_moss", "skaven_planks", "rusty_iron", "furrow").box("frame", (0, 0, 0), (16, 1.6, 16), "furrow").box("lid", (1.4, 1, 1.4), (14.6, 2.4, 14.6), "skaven_planks").box("moss_a", (0.6, 1.6, 0.6), (9, 3, 10), "elf_moss").box("moss_b", (8, 1.6, 7), (15.4, 2.8, 15.4), "elf_moss", ry=6)
    return s.box("ring", (10.4, 2.2, 3.4), (13, 3.4, 6), "rusty_iron")


def bone_pile() -> Shape:
    s = look("bleached_bone", "black_iron")
    for i, (x, z, turn, y) in enumerate(((3, 4, 20, 0), (6, 10, 75, 0), (9, 5, 130, 0.8), (4, 8, 160, 1.4), (8, 11, 40, 1.6))):
        s.box(f"bone{i}", (x - 2, y, z - 0.6), (x + 5, y + 1.2, z + 0.6), "bleached_bone", ry=turn, rz=i * 2 - 4).box(f"joint{i}", (x + 4.4, y - 0.1, z - 1), (x + 5.8, y + 1.5, z + 1), "bleached_bone", ry=turn, rz=i * 2 - 4, origin=(x + 1.5, y + 0.6, z))
    return skull(skull(s, "skull_a", 5.6, 1.6, 6.6, 0.9), "skull_b", 11, 0.6, 10.6, 0.8)


def orc_totem() -> Shape:
    s = look("dark_oak", "sign_orc", "bleached_bone", "hide_red", "rope", "black_iron").box("post", (6.6, 0, 4.6), (9.4, 16, 7.4), "dark_oak").box("face", (2, 5, 7.2), (14, 15, 8.4), "sign_orc", fit=("south",)).box("cross", (0, 13.6, 5), (16, 15.2, 7), "dark_oak")
    for i in (-1, 1):
        s.box(f"tusk{i}", (8 + i * 4.6 - 0.8, 4.4, 8), (8 + i * 4.6 + 0.8, 9.4, 9.8), "bleached_bone", rz=i * 16).box(f"rag{i}", (8 + i * 6.8 - 1, 8, 5.6), (8 + i * 6.8 + 1, 13.6, 6.4), "hide_red").box(f"cord{i}", (8 + i * 3 - 0.3, 0.6, 7.4), (8 + i * 3 + 0.3, 5, 8), "rope")
    return skull(s, "skull", 8, 0.8, 8.4, 0.95)


def orc_palisade() -> Shape:
    s = look("dark_oak", "rope", "black_iron", "bleached_bone")
    for i, (x, h, rz, rx) in enumerate(((2, 13, 4, -5), (6, 15, -3, 6), (10, 12.4, 5, -3), (14, 14.4, -5, 5))):
        s.box(f"stake{i}", (x - 1.7, 0, 6.2), (x + 1.7, h - 3, 9.8), "dark_oak", rz=rz, rx=rx, origin=(x, 0, 8)).box(f"point{i}", (x - 1, h - 3, 7), (x + 1, h - 1, 9), "dark_oak", rz=rz, rx=rx, origin=(x, 0, 8)).box(f"tip{i}", (x - 0.5, h - 1, 7.5), (x + 0.5, h + 1, 8.5), "black_iron", rz=rz, rx=rx, origin=(x, 0, 8))
    return s.box("lash_a", (0, 4, 5.8), (16, 5.2, 10.2), "rope").box("lash_b", (0, 9, 6), (16, 10, 10), "rope")


# ---------- Норска ----------

def dragon_gable() -> Shape:
    s = look("frost_logs", "dark_oak", "rune_amber", "bleached_bone").box("beam", (6, 0, 0), (10, 5, 8), "frost_logs").box("neck_a", (6.2, 3, 5), (9.8, 9, 9.4), "dark_oak", rx=24).box("neck_b", (6.4, 8, 7.4), (9.6, 13, 11), "dark_oak", rx=8)
    s.box("head", (5.8, 11.4, 8.6), (10.2, 15, 14), "dark_oak").box("snout", (6.4, 11.8, 13.6), (9.6, 13.8, 17.6), "dark_oak").box("jaw", (6.6, 10, 12), (9.4, 11, 16.6), "dark_oak", rx=14)
    for i in (-1, 1):
        s.box(f"eye{i}", (8 + i * 2.1 - 0.4, 13.2, 11), (8 + i * 2.1 + 0.4, 14.2, 12.2), "rune_amber", glow=140).box(f"horn{i}", (8 + i * 1.7 - 0.5, 14.4, 6), (8 + i * 1.7 + 0.5, 15.6, 10), "bleached_bone", rx=-24).box(f"fang{i}", (8 + i * 1.2 - 0.3, 10.8, 16), (8 + i * 1.2 + 0.3, 12, 16.7), "bleached_bone")
    for i in range(3):
        s.box(f"mane{i}", (7.4, 4.6 + i * 3.2, 3.6 + i * 1.8), (8.6, 7.4 + i * 3.2, 6 + i * 1.8), "frost_logs", rx=-30)
    return s


def mammoth_rib() -> Shape:
    s = look("bleached_bone", "rope", "hide", "dark_oak")
    for tag, z in (("a", 5.6), ("b", 10.4)):
        for i in (-1, 1):
            s.box(f"low{tag}{i}", (8 + i * 6.6 - 1, 0, z - 1), (8 + i * 6.6 + 1, 7, z + 1), "bleached_bone", rz=-i * 4).box(f"mid{tag}{i}", (8 + i * 5.7 - 0.9, 6.4, z - 0.9), (8 + i * 5.7 + 0.9, 12, z + 0.9), "bleached_bone", rz=i * 20)
            s.box(f"top{tag}{i}", (8 + i * 3 - 2.6, 12.2, z - 0.8), (8 + i * 3 + 2.6, 13.8, z + 0.8), "bleached_bone", rz=-i * 32)
        s.box(f"tie{tag}", (6.8, 13.4, z - 1), (9.2, 15.4, z + 1), "rope")
    return s.box("ridge", (7.2, 14, 0), (8.8, 15.6, 16), "dark_oak").box("hide", (3, 11.6, 6.4), (13, 12.2, 9.6), "hide")


def chaos_monolith(god: str) -> Shape:
    texture = f"chaos_{god}"
    s = look(texture, "obsidian", "black_iron", "bleached_bone").box("foot", (1, 0, 1), (15, 2.4, 15), "obsidian", ry=6).box("body", (3, 2.4, 3), (13, 13, 13), texture, fit=("north", "south", "east", "west"), glow=110).box("top", (4.6, 13, 4.6), (11.4, 14.6, 11.4), "obsidian", ry=12).box("tip", (6.4, 14.6, 6.4), (9.6, 16, 9.6), "obsidian", ry=30)
    for i, (x, z) in enumerate(((2, 2), (14, 2), (2, 14), (14, 14))):
        s.box(f"spike{i}", (x - 0.7, 2, z - 0.7), (x + 0.7, 7 + i % 2 * 1.5, z + 0.7), "black_iron", rx=(8 - z) * 1.6, rz=(x - 8) * 1.6)
    return s


def shield_wall() -> Shape:
    s = look("sign_round_shield_a", "sign_round_shield_b", "sign_round_shield_c", "bronze", "dark_oak", "black_iron", "hide").box("rail", (0, 11.4, 0), (16, 12.8, 1.4), "dark_oak")
    for i, (x, y, name) in enumerate(((4, 6.6, "a"), (12, 6.8, "b"), (8, 5.4, "c"))):
        z = 1.2 + (i == 2) * 1.2
        s.box(f"shield{i}", (x - 4.2, y - 4.2, z), (x + 4.2, y + 4.2, z + 0.9), f"sign_round_shield_{name}", fit=("south",)).box(f"round{i}", (x - 3.9, y - 3.9, z - 0.1), (x + 3.9, y + 3.9, z + 0.7), "dark_oak", rz=45).box(f"boss{i}", (x - 1.1, y - 1.1, z + 0.8), (x + 1.1, y + 1.1, z + 1.8), "bronze", rz=45)
    return s.box("spear", (7.5, 0.6, 0.3), (8.3, 15, 1.1), "dark_oak", rz=32).box("spear_tip", (7.2, 14, 0.2), (8.6, 16.4, 1.2), "black_iron", rz=32, origin=(7.9, 7.8, 0.7)).box("fur", (0, 12.4, 0.2), (16, 14, 2.2), "hide")


def fjord_brazier() -> Shape:
    s = look("black_iron", "coals", "fire", "snow_cap", "bleached_bone", "dark_oak")
    for i in range(3):
        a = 2 * math.pi * i / 3
        s.box(f"pole{i}", (7.2, 0, 7.2), (8.8, 11, 8.8), "dark_oak", rz=math.cos(a) * 24, rx=-math.sin(a) * 24, origin=(8, 7, 8))
    s = bowl(s, 6.4, 11, "black_iron")
    for i in range(6):
        a = math.pi / 3 * i
        s.box(f"spike{i}", (8 + math.cos(a) * 5.4 - 0.5, 8.4, 8 + math.sin(a) * 5.4 - 0.5), (8 + math.cos(a) * 5.4 + 0.5, 12.6, 8 + math.sin(a) * 5.4 + 0.5), "black_iron", rz=-math.cos(a) * 16, rx=math.sin(a) * 16)
    return flames(s, 8, 10.6, 8, 5.4).disc("snow", (8, 0, 8), 13, 0.8, "snow_cap")


# ---------- Атель-Лорен ----------

def waystone() -> Shape:
    s = look("white_marble", "spirit_glow", "elf_moss").disc("base", (8, 0, 8), 14, 1.6, "elf_moss").box("low", (3.4, 1.4, 4.4), (12.6, 7, 11.6), "white_marble", rz=-2).box("mid", (4.2, 7, 5), (11.8, 12.4, 11), "white_marble", rz=2).box("top", (5.4, 12.4, 5.8), (10.4, 16, 10.2), "white_marble", rz=7)
    # Спіраль із брусків на південному й північному боці.
    turns = ((5.6, 9.6, 10.4, 10.4), (9.6, 5, 10.4, 10.4), (5.6, 5, 10.4, 5.8), (5.6, 5, 6.4, 8.4), (5.6, 7.6, 8.8, 8.4), (8, 6.6, 8.8, 8.4))
    for side, z in (("s", 11.5), ("n", 4.1)):
        for i, (x1, y1, x2, y2) in enumerate(turns):
            s.box(f"spiral_{side}{i}", (x1, y1, z), (x2, y2, z + 0.5), "spirit_glow", glow=220)
    return s.box("moss", (3, 1.4, 4), (7.4, 3.6, 12), "elf_moss")


def canopy_bridge() -> Shape:
    s = look("elf_wood", "elf_moss", "rope", "spirit_glow")
    for i in range(2):
        z = 7.2 + i * 1.6 - 1.6
        s.box(f"rail{i}", (0, 9.6 + i * 1.4, z), (16, 10.8 + i * 1.4, z + 1.8), "elf_wood")
    for i, x in enumerate((1.4, 8, 14.6)):
        s.box(f"stem{i}", (x - 0.8, 0, 6.6), (x + 0.8, 11, 8.2), "elf_wood", rz=(i - 1) * 6)
    s.box("curve_a", (1, 4.4, 7), (8, 5.6, 8), "elf_wood", rz=36).box("curve_b", (8, 4.4, 7), (15, 5.6, 8), "elf_wood", rz=-36).box("vine_a", (0, 12, 6.2), (16, 12.8, 8.8), "elf_moss")
    return s.box("vine_b", (4, 6.6, 6.2), (5.4, 12, 7), "elf_moss").box("vine_c", (11, 8, 8.2), (12.2, 12, 9), "elf_moss").box("bud", (7.4, 11.6, 6.4), (8.6, 13.4, 7.6), "spirit_glow", ry=45, glow=200)


def spirit_lantern() -> Shape:
    s = look("elf_wood", "spirit_glow", "elf_moss", "gold_plate").box("root", (6, 0, 6), (10, 1.6, 10), "elf_moss").box("stem_a", (7.3, 1, 7.3), (8.7, 6, 8.7), "elf_wood", rz=8).box("glow", (5.8, 6.4, 5.8), (10.2, 11.4, 10.2), "spirit_glow", ry=45, glow=240)
    for i in range(4):
        a = math.pi / 2 * i
        s.box(f"petal{i}", (8 + math.cos(a) * 3.2 - 0.9, 5, 8 + math.sin(a) * 3.2 - 0.9), (8 + math.cos(a) * 3.2 + 0.9, 12.6, 8 + math.sin(a) * 3.2 + 0.9), "elf_wood", rz=math.cos(a) * 12, rx=-math.sin(a) * 12)
    return s.box("cap", (6.6, 12, 6.6), (9.4, 13.6, 9.4), "gold_plate").box("tip", (7.4, 13.6, 7.4), (8.6, 16, 8.6), "gold_plate").box("leaf_a", (3.4, 11.4, 7.4), (6.6, 12.2, 8.6), "elf_moss", rz=24).box("leaf_b", (9.4, 11.4, 7.4), (12.6, 12.2, 8.6), "elf_moss", rz=-24)


def vaul_anvil() -> Shape:
    s = look("grey_stone", "black_iron", "coals", "gold_plate", "spirit_glow", "fire").box("altar", (1, 0, 2), (15, 4, 14), "grey_stone").box("waist", (5, 4, 5.4), (11, 8, 10.6), "black_iron").box("top", (2, 8, 4), (14, 12, 12), "black_iron").box("horn_l", (-1, 8.8, 6), (2, 11.4, 10), "black_iron").box("horn_r", (14, 9, 6.6), (17, 11, 9.4), "black_iron")
    for i, x in enumerate((3, 7, 11)):
        s.box(f"rune{i}", (x, 9, 11.9), (x + 2, 11, 12.3), "coals", glow=220).box(f"altar_rune{i}", (x, 1, 13.9), (x + 2, 3, 14.3), "spirit_glow", glow=180)
    return s.box("trim", (1.8, 11.4, 3.8), (14.2, 12, 12.2), "gold_plate").box("ingot", (6, 12, 7), (10, 13, 9), "fire", ry=14, glow=240).box("hammer_h", (4, 13, 9.6), (11, 13.8, 10.4), "gold_plate", ry=20).box("hammer", (10, 12.2, 8), (12.4, 14.6, 12), "black_iron", ry=20)


# ---------- Південь ----------

def southern_roof() -> Shape:
    s = look("terracotta", "cream_marble")
    for i in range(4):
        s.box(f"fill{i}", (0, i * 4, 0), (16, i * 4 + 4, 15 - i * 4), "cream_marble")
    s.box("slope", (0, 7, -3.2), (16, 8.8, 19.2), "terracotta", rx=45, origin=(8, 8, 8))
    for i in range(4):
        s.box(f"tile{i}", (i * 4 + 0.7, 8.8, -3.2), (i * 4 + 2.9, 10, 19.4), "terracotta", rx=45, origin=(8, 8, 8))
    return s


def southern_column() -> Shape:
    s = look("marble_column", "cream_marble", "gold_plate").box("foot", (2, 0, 2), (14, 1.6, 14), "cream_marble").disc("torus", (8, 1.6, 8), 11, 1.2, "cream_marble").disc("shaft", (8, 2.8, 8), 8.6, 10.4, "marble_column")
    return s.disc("ring", (8, 13, 8), 10, 0.8, "gold_plate").box("capital", (2.6, 13.8, 2.6), (13.4, 14.8, 13.4), "cream_marble").box("abacus", (1.6, 14.8, 1.6), (14.4, 16, 14.4), "cream_marble")


def bell_arch() -> Shape:
    s = look("cream_marble", "clay_brick", "bronze", "dark_oak").box("left", (0, 0, 2), (3, 16, 14), "clay_brick").box("right", (13, 0, 2), (16, 16, 14), "clay_brick").box("lintel", (3, 14, 2), (13, 16, 14), "clay_brick").box("key", (6.6, 13, 1.6), (9.4, 16, 14.4), "cream_marble")
    s.box("curve_l", (2.4, 11.4, 2.4), (6, 14.4, 13.6), "cream_marble", rz=40).box("curve_r", (10, 11.4, 2.4), (13.6, 14.4, 13.6), "cream_marble", rz=-40)
    return s.box("yoke", (3, 12, 7.2), (13, 13, 8.8), "dark_oak").disc("bell", (8, 6.4, 8), 5.4, 4, "bronze").disc("lip", (8, 5, 8), 7, 1.6, "bronze").box("crown", (7, 10.4, 7), (9, 12, 9), "bronze").box("tongue", (7.5, 3.8, 7.5), (8.5, 6, 8.5), "dark_oak")


def pirate_lantern() -> Shape:
    s = look("dark_oak", "black_iron", "lamp_glass", "bleached_bone", "cloth_purple", "rope").box("post", (7, 0, 2), (9, 16, 4), "dark_oak").box("arm", (7.2, 14, 4), (8.8, 15.2, 11), "dark_oak").box("rope", (7.7, 12.6, 8.6), (8.3, 14, 9.2), "rope")
    s.box("lid", (5.4, 11.6, 6.4), (10.6, 12.8, 11.6), "black_iron").box("glass", (6, 6.4, 7), (10, 11.6, 11), "lamp_glass", fit=("north", "south", "east", "west"), glow=210).box("floor", (5.4, 5.4, 6.4), (10.6, 6.4, 11.6), "black_iron").box("rag", (4.8, 8, 2.6), (7, 15, 3.2), "cloth_purple", rz=-5)
    return skull(s, "skull", 8, 0.4, 4.6, 0.8)


# ---------- Кіслев, Бретонія, загальні прикраси ----------

def onion_finial() -> Shape:
    s = look("gold_plate", "ice_crystal").disc("neck", (8, 0, 8), 4, 2, "gold_plate")
    for i, (y, w, h) in enumerate(((2, 6, 1.6), (3.6, 7.6, 2.4), (6, 6, 1.6), (7.6, 4, 1.4), (9, 2, 1.6))):
        s.disc(f"bulb{i}", (8, y, 8), w, h, "gold_plate")
    return s.box("rod", (7.6, 10.4, 7.6), (8.4, 16, 8.4), "gold_plate").box("cross", (5.6, 13, 7.6), (10.4, 13.8, 8.4), "gold_plate").box("star", (7, 11.4, 7), (9, 13, 9), "ice_crystal", ry=45, glow=60)


def ice_ornament() -> Shape:
    s = look("ice_crystal", "snow_cap", "white_marble").disc("base", (8, 0, 8), 9, 2, "white_marble").disc("snow", (8, 2, 8), 8, 0.8, "snow_cap")
    for i, (x, z, w, h, rz, rx) in enumerate(((8, 8, 3, 16, 0, 0), (5.4, 8, 2, 11, 18, 0), (10.6, 8, 2, 11, -18, 0), (8, 5.4, 2, 9, 0, -18), (8, 10.6, 2, 9, 0, 18))):
        s.box(f"spire{i}", (x - w / 2, 2, z - w / 2), (x + w / 2, h, z + w / 2), "ice_crystal", rz=rz, rx=rx, ry=45 if i == 0 else 0, origin=(x, 2, z), glow=36)
    return s


def lily_finial() -> Shape:
    s = look("gold_plate", "cloth_blue").box("rod", (7.4, 0, 7.4), (8.6, 6, 8.6), "gold_plate").disc("knob", (8, 1, 8), 4, 1.6, "gold_plate").box("mid", (7, 6, 7.4), (9, 14, 8.6), "gold_plate").box("mid_tip", (7.3, 13, 7.5), (8.7, 14.4, 8.5), "gold_plate", rz=45).box("tie", (5, 7, 7), (11, 8.4, 9), "gold_plate")
    for i in (-1, 1):
        s.box(f"petal{i}", (8 + i * 2.4 - 0.7, 7.6, 7.4), (8 + i * 2.4 + 0.7, 12, 8.6), "gold_plate", rz=-i * 24).box(f"curl{i}", (8 + i * 4.4 - 0.7, 9.6, 7.4), (8 + i * 4.4 + 0.7, 11.8, 8.6), "gold_plate", rz=i * 30).box(f"foot{i}", (8 + i * 1.8 - 0.5, 4.4, 7.5), (8 + i * 1.8 + 0.5, 7, 8.5), "gold_plate", rz=-i * 24)
    return s.box("pennant", (8.6, 1.6, 7.8), (14, 5, 8.2), "cloth_blue")


def bronze_bell() -> Shape:
    s = look("bronze", "dark_oak", "black_iron").box("yoke", (1, 13.6, 7), (15, 15.6, 9), "dark_oak")
    for i, (y, w, h) in enumerate(((2, 11.4, 1.6), (3.6, 9.6, 3.4), (7, 8, 3), (10, 6, 1.6))):
        s.disc(f"bell{i}", (8, y, 8), w, h, "bronze")
    return s.box("crown", (6.8, 11.6, 6.8), (9.2, 13.6, 9.2), "black_iron").box("tongue", (7.4, 0.6, 7.4), (8.6, 4, 8.6), "black_iron")


# ---------- Збірка blocktypes ----------

def box(x1, y1, z1, x2, y2, z2, turn: int = 0) -> dict:
    out = {k: round(v / 16, 4) for k, v in dict(x1=x1, y1=y1, z1=z1, x2=x2, y2=y2, z2=z2).items()}
    return out | ({"rotateY": turn} if turn else {})


def particles(kind: str, height: float) -> list[dict]:
    smoke = {
        "hsvaColor": [{"avg": 0, "var": 0}, {"avg": 0, "var": 0}, {"avg": 60, "var": 25}, {"avg": 150, "var": 30}], "opacityEvolve": {"transform": "quadratic", "factor": -16}, "gravityEffect": {"avg": -0.02, "var": 0},
        "posOffset": [{"avg": 0, "var": 0.12}, {"avg": height, "var": 0}, {"avg": 0, "var": 0.12}], "velocity": [{"avg": 0, "var": 0.05}, {"avg": 0.35, "var": 0.1}, {"avg": 0, "var": 0.05}],
        "quantity": {"avg": 0.12}, "size": {"avg": 0.6, "var": 0.2}, "sizeEvolve": {"transform": "linear", "factor": 1.4}, "lifeLength": {"avg": 4}, "particleModel": "Quad", "windAffectednes": 0.8,
    }
    if kind == "smoke":
        return [smoke]
    if kind == "foundry":
        # Ливарня: густий чорний дим високо вгору і снопи іскор.
        soot = smoke | {"hsvaColor": [{"avg": 0, "var": 0}, {"avg": 0, "var": 0}, {"avg": 25, "var": 18}, {"avg": 190, "var": 30}], "quantity": {"avg": 0.3}, "size": {"avg": 1.2, "var": 0.4},
                        "velocity": [{"avg": 0, "var": 0.1}, {"avg": 0.9, "var": 0.25}, {"avg": 0, "var": 0.1}], "lifeLength": {"avg": 7}}
        sparks = {"hsvaColor": [{"avg": 22, "var": 10}, {"avg": 230, "var": 25}, {"avg": 255, "var": 0}, {"avg": 255, "var": 0}], "gravityEffect": {"avg": 0.12, "var": 0.1},
                  "posOffset": [{"avg": 0, "var": 0.25}, {"avg": height, "var": 0}, {"avg": 0, "var": 0.25}], "velocity": [{"avg": 0, "var": 0.6}, {"avg": 1.6, "var": 0.6}, {"avg": 0, "var": 0.6}],
                  "quantity": {"avg": 0.12}, "size": {"avg": 0.25, "var": 0.1}, "lifeLength": {"avg": 1.8}, "vertexFlags": 200, "windAffectednes": 0.5}
        return [soot, sparks]
    ember = {
        "hsvaColor": [{"avg": 20, "var": 15}, {"avg": 255, "var": 40}, {"avg": 255, "var": 40}, {"avg": 255, "var": 0}], "gravityEffect": {"avg": -0.06, "var": 0.2},
        "posOffset": [{"avg": 0, "var": 0.18}, {"avg": height, "var": 0}, {"avg": 0, "var": 0.18}], "velocity": [{"avg": 0, "var": 0.15}, {"avg": 0.5, "var": 0.15}, {"avg": 0, "var": 0.15}],
        "quantity": {"avg": 0.05}, "size": {"avg": 0.4, "var": 0}, "sizeEvolve": {"transform": "quadratic", "factor": -0.7}, "lifeLength": {"avg": 1.5}, "vertexFlags": 128, "windAffectednes": 0.2,
    }
    return [ember, smoke | {"quantity": {"avg": 0.05}}]


def drifting(color, spread: float, height: float, *, rise: float, count: float, size: float, life: float, glow: int) -> list[dict]:
    """Повільні світні порошинки чи димка. color: відтінок, насиченість, яскравість, видимість від 0 до 255."""
    hue, saturation, value, alpha = color
    return [{
        "hsvaColor": [{"avg": hue, "var": 6}, {"avg": saturation, "var": 30}, {"avg": value, "var": 30}, {"avg": alpha, "var": alpha / 4}], "opacityEvolve": {"transform": "quadratic", "factor": -12},
        "gravityEffect": {"avg": 0, "var": 0}, "posOffset": [{"avg": 0, "var": spread}, {"avg": height, "var": spread / 2}, {"avg": 0, "var": spread}],
        "velocity": [{"avg": 0, "var": 0.12}, {"avg": rise, "var": 0.06}, {"avg": 0, "var": 0.12}], "quantity": {"avg": count}, "size": {"avg": size, "var": size / 3},
        "lifeLength": {"avg": life}, "particleModel": "Quad", "vertexFlags": glow, "windAffectednes": 0.25, "selfPropelled": False}]


WARP_HAZE = drifting((85, 210, 190, 90), 0.9, 0.3, rise=0.05, count=0.07, size=0.9, life=5, glow=90)
WITCH_MIST = drifting((78, 120, 200, 70), 0.5, 0.2, rise=-0.06, count=0.05, size=0.8, life=4, glow=70)
GOLD_DUST = drifting((32, 190, 255, 220), 2.2, 1.2, rise=-0.05, count=0.05, size=0.18, life=7, glow=160)
COLD_SPARKS = drifting((142, 110, 255, 200), 0.3, 0.5, rise=0.35, count=0.06, size=0.2, life=2.5, glow=160)


def sounds(material: str) -> dict:
    """Для каменю гра має власні звуки ламання, решті матеріалів їх треба назвати."""
    walk = {"Stone": "game:walk/stone", "Metal": "game:walk/stone", "Ice": "game:walk/stone", "Wood": "game:walk/wood"}.get(material)
    out = {key: SOUNDS[material] for key in ("place", "break", "hit")} if material in SOUNDS else {}
    return out | ({"walk": walk} if walk else {})


def base(code: str, material: str, resistance: float, *, groups=None, creative=None, light=None, extra=None) -> dict:
    out = {"code": code}
    if groups:
        out["variantgroups"] = groups
    out |= {"blockmaterial": material, "resistance": resistance, "sounds": sounds(material)}
    if light:
        out["lightHsv"] = light
    out["creativeinventory"] = {tab: creative or ["*"] for tab in ("general", "decorative", "wholdworld")}
    return out | (extra or {})


NON_SOLID = {"sidesolid": {"all": False}, "sideopaque": {"all": False}, "lightAbsorption": 0, "faceCullMode": "NeverCull"}
SIDE = {"code": "side", "loadFromProperties": "game:abstract/horizontalorientation"}


def shaped(code: str, material: str, resistance: float, boxes, *, kinds=None, turn=None, axis=None, light=None, extra=None, walk=False) -> dict:
    """Блок із власною формою. boxes: одна коробка або список, у південному положенні моделі."""
    groups = [{"code": "kind", "states": kinds}] if kinds else []
    if turn:
        groups.append(SIDE)
    if axis:
        groups.append({"code": "axis", "states": list(axis)})
    path = f"block/settlement/{code}" + ("/{kind}" if kinds else "")
    out = base(code, material, resistance, groups=groups, light=light, creative=["*-south" if turn is FACING else "*-north"] if turn else [f"*-{next(iter(axis))}"] if axis else None)
    if turn:
        out["behaviors"] = [{"name": "HorizontalOrientable", "properties": {"dropBlockFace": "north"}}]
    turns = turn or axis
    out |= {"shapeByType": {f"*-{side}": {"base": path, "rotateY": angle} for side, angle in turns.items()}} if turns else {"shape": {"base": path}}
    out |= NON_SOLID
    boxes = [boxes] if boxes and isinstance(boxes[0], (int, float)) else boxes
    if turns:
        table = {f"*-{side}": [box(*b, angle) for b in boxes] for side, angle in turns.items()}
        out["selectionBoxesByType" if walk else "collisionSelectionBoxesByType"] = table
    else:
        out["selectionBoxes" if walk else "collisionSelectionBoxes"] = [box(*b) for b in boxes]
    if walk:
        out["collisionbox"] = None
    return out | (extra or {})


def garrison_guns() -> dict:
    """Гармати гарнізону: ті самі моделі, що й у справжніх гармат. Ствол моделі дивиться на схід."""
    turns = {"north": 90, "east": 0, "south": 270, "west": 180}
    out = base("garrison_gun", "Metal", 6, groups=[{"code": "kind", "states": GUN_KINDS}, SIDE], creative=["*-north"])
    return out | NON_SOLID | {
        "class": "BlockGarrisonGun",
        "behaviors": [{"name": "HorizontalOrientable", "properties": {"drop": {"type": "item", "code": "wholdworld:{kind}"}}}],
        "shapeByType": {f"*-{side}": {"base": "entity/artillery/{kind}", "rotateY": angle} for side, angle in turns.items()},
        "collisionSelectionBoxesByType": {f"*-{side}": [box(-4, 0, 0, 20, 16, 16, angle)] for side, angle in turns.items()},
        "guiTransform": {"translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": -22.6, "y": -45.3, "z": 0}, "origin": {"x": 0.5, "y": 0.6, "z": 0.5}, "scale": 0.5}}


def city_family(code: str, cities: list[str], parts: tuple[str, ...], material: str, boxes, *, turn=None, axis=None, walk=False, extra=None) -> dict:
    groups = ([SIDE] if turn else []) + ([{"code": "axis", "states": list(axis)}] if axis else []) + [{"code": "city", "states": cities}]
    out = base(code, material, 4, groups=groups)
    out["creativeinventory"] = {tab: [f"*-{'north' if turn else 'ns'}-*" if turn or axis else "*"] for tab in ("construction", "wholdworld")}
    if turn:
        out["behaviors"] = [{"name": "HorizontalOrientable", "properties": {"dropBlockFace": "north"}}]
    turns, path = turn or axis, f"block/settlement/{code}"
    out |= {"shapeByType": {f"*-{side}-*": {"base": path, "rotateY": angle} for side, angle in turns.items()}} if turns else {"shape": {"base": path}}
    out["texturesByType"] = {f"*-{town}": {part: city_texture(part, town) for part in parts} for town in cities}
    out |= NON_SOLID
    if turns:
        out["selectionBoxesByType" if walk else "collisionSelectionBoxesByType"] = {f"*-{side}-*": [box(*b, angle) for b in boxes] for side, angle in turns.items()}
    else:
        out["collisionSelectionBoxes"] = [box(*b) for b in boxes]
    if walk:
        out["collisionbox"] = None
    out["attributes"] = {"handbook": {"groupBy": [f"{code}-*"]}}
    return out | (extra or {})


RISE_BOXES = [(0, 0, 0, 16, 5, 16), (0, 5, 0, 16, 10.5, 10.5), (0, 10.5, 0, 16, 16, 5)]
STEP_BOXES = [(0, 0, 0, 16, 8, 16), (0, 8, 0, 16, 16, 8)]
AXIS_NORMAL, AXIS_ALONG = {"ns": 0, "we": 90}, {"we": 0, "ns": 90}
PANE = [(0, 0, 4, 16, 16, 12)]


def closed_sides(turn: dict[str, int], suffix: str) -> dict:
    """Низ і висока сторона схилу глухі, як у ванільних сходів: дощ і світло крізь дах не проходять."""
    return {"sideSolidOpaqueAoByType": {f"*-{side}{suffix}": {"all": False, "down": True, side: True} for side in turn}, "sidesolid": None, "sideopaque": None, "lightAbsorption": 99}


@functools.cache
def city_owners() -> tuple[dict[str, str], dict[str, str]]:
    """Донори малих міст і місто кожної культури, чиї вулиці, підлоги й цоколі малюються для всіх."""
    styles, borrowed, first = {}, {}, {}
    atlas = {}
    for path in sorted(WORLDGEN.glob("*/atlas.json")):
        data = json.loads(path.read_text(encoding="utf-8"))
        atlas |= {c["id"]: c["styleId"] for c in data.get("cities", [])}
    for path in sorted([*WORLDGEN.glob("*/cities/*.json"), *WORLDGEN.glob("*/sites/*.json")]):
        city = json.loads(path.read_text(encoding="utf-8"))
        if "textures" not in city:
            continue
        style = atlas.get(city["id"])
        styles[city["id"]] = style
        if city["textures"].get("donor"):
            borrowed[city["id"]] = city["textures"]["donor"]
        elif style:
            first.setdefault(style, city["id"])
    return borrowed, {town: first[style] for town, style in styles.items() if style in first}


def texture_owner(part: str, town: str) -> str:
    """Чия картинка показує цю частину міста. Той самий вибір роблять генератор блоків, текстур і прев'ю."""
    borrowed, shared = city_owners()
    if town in borrowed and part not in OWN_PARTS:
        return texture_owner(part, borrowed[town])
    return shared.get(town, town) if part in SHARED_PARTS else town


def city_texture(part: str, town: str) -> dict:
    """Масова частина міста має варіанти: довга стіна чи дах не повторює одну картинку."""
    owner = texture_owner(part, town)
    path = f"block/city/{owner}/{part}"
    borrowed, _ = city_owners()
    # Мале місто не має власних варіантів своїх частин.
    count = 0 if owner in borrowed else ALTERNATES.get(part, 0)
    spare = [{"base": f"{path}_{i}"} for i in range(1, count + 1)]
    return {"base": path} | ({"alternates": spare} if spare else {})


def city_blocks(cities: list[str]) -> dict[str, dict]:
    cube = base("city_block", "Stone", 5, groups=[{"code": "part", "states": list(WALL_PARTS)}, {"code": "city", "states": cities}])
    cube["creativeinventory"] = {"construction": ["*"], "wholdworld": ["*"]}
    cube |= {
        "blockmaterialByType": {f"*-{part}-*": "Wood" for part in WOODEN} | {"*": "Stone"}, "resistanceByType": {f"*-{part}-*": 3 for part in WOODEN} | {"*": 5},
        "soundsByType": {f"*-{part}-*": sounds("Wood") for part in WOODEN} | {"*": sounds("Stone")},
        "shape": {"base": "game:block/basic/cube"}, "drawtype": "Cube", "replaceable": 200, "lightAbsorption": 99, "texturesByType": {f"*-{part}-{town}": {"all": city_texture(part, town)} for town in cities for part in WALL_PARTS}, "attributes": {"handbook": {"groupBy": [f"city_block-{part}-*" for part in WALL_PARTS]}},
    }
    for key in ("blockmaterial", "resistance", "sounds"):
        cube.pop(key)
    return {
        "city_block": cube,
        "city_roof": city_family("city_roof", cities, ("roof", "facade"), "Stone", RISE_BOXES, turn=RISING, extra=closed_sides(RISING, "-*")),
        "city_step": city_family("city_step", cities, ("paving", "base"), "Stone", STEP_BOXES, turn=RISING, extra=closed_sides(RISING, "-*")),
        "city_slab": city_family("city_slab", cities, ("paving", "base"), "Stone", [(0, 0, 0, 16, 8, 16)], extra={"sideSolidOpaqueAo": {"all": False, "down": True}, "sidesolid": None, "sideopaque": None, "lightAbsorption": 99}),
        "city_merlon": city_family("city_merlon", cities, ("wall", "trim"), "Stone", [(0, 0, 0, 16, 14, 16)]),
        "city_window": city_family("city_window", cities, ("window", "frame", "trim"), "Wood", PANE, axis=AXIS_NORMAL),
        "city_banner": city_family("city_banner", cities, ("banner",), "Cloth", [(1, 0, 0, 15, 16, 2.4)], turn=FACING, walk=True),
        "city_flag": city_family("city_flag", cities, ("banner",), "Wood", [(6, 0, 6, 10, 16, 10)], turn=FACING, extra={"entityClass": "BEAnimatedDecor", "attributes": {"animation": {"code": "wave", "speed": 1, "wind": 0.6}, "handbook": {"groupBy": ["city_flag-*"]}}}),
        "city_pillar": city_family("city_pillar", cities, ("trim", "base"), "Stone", [(2, 0, 2, 14, 16, 14)]),
        "city_rail": city_family("city_rail", cities, ("trim", "wall"), "Stone", [(0, 0, 0, 16, 12, 16)]),
    }


def material_blocks() -> dict:
    kinds = {kind: material for material, names in MATERIALS.items() for kind in names}
    out = base("material_block", "Stone", 5, groups=[{"code": "kind", "states": list(kinds)}])
    for key in ("blockmaterial", "sounds"):
        out.pop(key)
    return out | {
        "blockmaterialByType": {f"*-{kind}": material for kind, material in kinds.items()}, "soundsByType": {f"*-{kind}": sounds(material) for kind, material in kinds.items()},
        "shape": {"base": "game:block/basic/cube"}, "drawtype": "Cube", "replaceable": 200, "lightAbsorption": 99, "textures": {"all": {"base": "block/material/{kind}"}},
        "vertexFlagsByType": {f"*-{kind}": {"glowLevel": level} for kind, level in GLOWING.items()},
    }


def door_block() -> dict:
    spin = {"north": 0, "west": 90, "south": 180, "east": 270}
    opened = {"left": 90, "right": 270}
    turns = {f"*-{side}-*-{state}-{knob}": (angle + (opened[knob] if state == "opened" else 0)) % 360 for side, angle in spin.items() for state in ("closed", "opened") for knob in ("left", "right")}
    shapes = {}
    for part in ("down", "up"):
        for key, angle in turns.items():
            shapes[key.replace("-*-", f"-{part}-", 1)] = {"base": f"block/settlement/plank_door/{part}", "rotateY": angle}
    out = base("plank_door", "Wood", 3, creative=["*-north-down-closed-left"], groups=[{"loadFromProperties": "game:abstract/horizontalorientation"}, {"code": "part", "states": ["down", "up"]}, {"code": "state", "states": ["closed", "opened"]}, {"code": "knobOrientation", "states": ["left", "right"]}])
    boxes = {key: box(0, 0, 14, 16, 16, 16, angle) for key, angle in turns.items()}
    return out | {"class": "BlockDoor", "behaviors": [{"name": "Lockable"}], "shapeByType": shapes, "attributes": {"triggerSound": "game:sounds/block/door", "handbook": {"groupBy": ["plank_door-*"]}}, "collisionSelectionBoxByType": boxes} | NON_SOLID


def unique_blocks() -> tuple[dict[str, dict], dict[str, Shape]]:
    """Власні форми. Повертає blocktypes і моделі, адресовані шляхом у block/settlement/."""
    blocks: dict[str, dict] = {"plank_door": door_block()}
    models: dict[str, Shape] = {f"plank_door/{part}": shape for part, shape in plank_door().items()}

    def add(code: str, model, material: str, resistance: float, boxes, *, kinds=None, fire=None, smoke=None, **options):
        extra = options.pop("extra", {}) or {}
        if fire:
            extra |= {"particleProperties": particles("fire", fire)}
        if smoke:
            extra |= {"particlePropertiesByType": {smoke[0]: particles("smoke", smoke[1])}}
        blocks[code] = shaped(code, material, resistance, boxes, kinds=kinds, extra=extra, **options)
        for kind in kinds or [None]:
            models[f"{code}/{kind}" if kind else code] = model(kind) if kind else model()

    small, post = (4, 0, 4, 12, 16, 12), (3, 0, 3, 13, 13, 13)
    add("street_lamp", lambda kind: street_lamp(), "Metal", 2, small, kinds=["oil"], light=WARM_LIGHT)
    add("cargo_crate", crate, "Wood", 2, (1, 0, 1, 15, 14, 15))
    add("powder_barrel", barrel, "Wood", 2, (1.5, 0, 1.5, 14.5, 16, 14.5))
    add("smoking_chimney", lambda kind: chimney(kind != "shaft"), "Stone", 4, (1, 0, 1, 15, 16, 15), kinds=["shaft", "top", "foundry"], smoke=("*-top", 0.6))
    blocks["smoking_chimney"]["particlePropertiesByType"]["*-foundry"] = particles("foundry", 0.8)
    add("pier_post", pier_post, "Wood", 3, (4, 0, 4, 12, 15, 12))
    add("port_bollard", bollard, "Metal", 3, (3, 0, 3, 13, 10.6, 13))
    add("milestone", milestone, "Stone", 4, (3, 0, 4, 13, 15, 12), extra={"class": "BlockWaySign"})
    add("road_signpost", signpost, "Wood", 2, (6, 0, 6, 10, 16, 10), extra={"class": "BlockWaySign"})
    add("iron_spike", spike, "Metal", 3, (5, 0, 5, 11, 16, 11))
    add("shipyard_anchor", shipyard_anchor, "Wood", 4, (1.5, 0, 1.5, 14.5, 16, 14.5))
    add("field_crop", field_crop, "Plant", 0.5, (0, 0, 0, 16, 12, 16), walk=True)
    add("iron_brazier", iron_brazier, "Metal", 3, (2.5, 0, 2.5, 13.5, 11, 13.5), light=FIRE_LIGHT, fire=0.35)
    add("wolf_brazier", wolf_brazier, "Stone", 4, (2, 0, 2, 14, 12, 14), turn=FACING, light=FIRE_LIGHT, fire=0.4)
    add("eternal_flame", eternal_flame, "Stone", 4, (1, 0, 1, 15, 4, 15), light=[4, 5, 22], fire=0.3)
    blocks["eternal_flame"]["particleProperties"] += COLD_SPARKS  # Вічний Вогонь Ульріка горить холодом
    add("market_stall", market_stall, "Wood", 2, [(0, 0, 3, 16, 9, 15), (0, 13, 0, 16, 15, 16)], kinds=["red", "blue", "green", "gold"])
    add("steam_pipe", steam_pipe, "Metal", 4, (3, 3, 3, 13, 13, 13), kinds=["ud", "we", "ns"])
    blocks["steam_pipe"] |= {"shapeByType": {"*-ud": {"base": "block/settlement/steam_pipe/ud"}, "*-we": {"base": "block/settlement/steam_pipe/we"}, "*-ns": {"base": "block/settlement/steam_pipe/we", "rotateY": 90}},
                             "collisionSelectionBoxesByType": {"*-ud": [box(3, 0, 3, 13, 16, 13)], "*-we": [box(0, 3, 3, 16, 13, 13)], "*-ns": [box(3, 3, 0, 13, 13, 16)]}}
    blocks["steam_pipe"].pop("shape"), blocks["steam_pipe"].pop("collisionSelectionBoxes"), models.pop("steam_pipe/ns")
    add("port_crane", port_crane, "Wood", 3, (2, 0, 2, 14, 16, 14), turn=FACING)
    add("hay_cart", hay_cart, "Wood", 2, (0.4, 0, 0, 15.6, 12, 14), turn=FACING)
    add("great_cannon", great_cannon, "Metal", 6, (0.4, 0, 0, 15.6, 12, 16), turn=FACING)
    blocks["garrison_gun"] = garrison_guns()
    add("pamphlet_board", pamphlet_board, "Wood", 2.5, (0, 0, 5, 16, 28, 11), turn=FACING, extra={"class": "BlockPamphletBoard"})
    add("sewer_grate", sewer_grate, "Metal", 5, (0, 0, 0, 16, 16, 16))
    add("mine_rail", mine_rail, "Metal", 5, (0, 0, 0, 16, 16, 16), axis=AXIS_NORMAL)
    add("stained_glass", stained_glass, "Glass", 2, (0, 0, 6.8, 16, 16, 9.2), axis=AXIS_NORMAL, light=[8, 3, 7])
    add("stagecoach", stagecoach, "Wood", 4, [(0, 6, -14, 16, 24, 23), (0, 24, -8, 16, 28, 12)], turn=FACING)
    add("comet_monument", comet_monument, "Stone", 5, (1, 0, 1, 15, 16, 15))
    add("rune_column", rune_column, "Stone", 6, (1, 0, 1, 15, 16, 15), light=[27, 4, 6])
    add("dwarf_ancestor_head", ancestor_head, "Stone", 6, (1, 0, 0, 15, 16, 9), turn=FACING)
    add("dwarf_rune_lamp", dwarf_rune_lamp, "Metal", 3, (3, 0, 3, 13, 16, 13), light=RUNE_LIGHT)
    add("witchfire_lantern", witchfire_lantern, "Metal", 2, (4.5, 0, 4.5, 11.5, 16, 11.5), light=WITCH_LIGHT, extra={"particleProperties": WITCH_MIST})
    add("gargoyle", gargoyle, "Stone", 5, (2, 0, 0, 14, 14, 13), turn=FACING)
    add("gravestone", gravestone, "Stone", 4, (3, 0, 1.4, 13, 13, 5), kinds=["cross", "slab"], turn=FACING)
    add("cemetery_fence", cemetery_fence, "Metal", 3, (0, 0, 7, 16, 14, 9), axis=AXIS_NORMAL)
    add("gothic_arch_window", gothic_window, "Stone", 3, PANE, axis=AXIS_NORMAL)
    add("gibbet", gibbet, "Metal", 3, (4, 1, 4, 12, 16, 12))
    add("skull_frieze", skull_frieze, "Stone", 5, (0, 0, 0, 16, 16, 5), turn=FACING)
    gate = {"class": "BlockPortcullis"}
    add("portcullis", portcullis, "Metal", 7, (0, 0, 6.5, 16, 16, 9.5), axis=AXIS_NORMAL, extra=gate | {"entityClass": "BEPortcullis"})
    add("portcullis_bars", portcullis, "Metal", 7, (0, 0, 6.5, 16, 16, 9.5), axis=AXIS_NORMAL, extra=gate | {"drops": []})
    models["portcullis_moving"] = portcullis_moving()
    moving = lambda code, speed=1.0, wind=0.0: {"entityClass": "BEAnimatedDecor", "attributes": {"animation": {"code": code, "speed": speed, "wind": wind}}}
    add("windmill_sails", windmill_sails, "Wood", 3, (3, 3, 0, 13, 13, 13), turn=FACING, extra=moving("turn", 0.35, 0.8))
    add("water_wheel", water_wheel, "Wood", 3, (3, 3, 0, 13, 13, 16), turn=FACING, extra=moving("turn", 0.3))
    add("harbour_crane", harbour_crane, "Wood", 4, [(-8, 0, -8, 24, 4, 24), (4, 4, 4, 12, 16, 12)], turn=FACING, extra=moving("slew"))
    add("warpstone_cluster", warpstone_cluster, "Stone", 5, (3, 0, 3, 13, 14, 13), light=WARP_LIGHT, extra={"particleProperties": WARP_HAZE})
    add("warp_condenser", warp_condenser, "Metal", 5, (2, 0, 2, 14, 16, 14), light=WARP_LIGHT, extra={"particleProperties": WARP_HAZE})
    add("skaven_rune_sign", skaven_rune_sign, "Wood", 2, (2, 0, 0, 14, 16, 4), turn=FACING, walk=True)
    add("skaven_scaffold", skaven_scaffold, "Wood", 2, [(0, 13.6, 0, 16, 15.4, 16), (0, 0, 0, 3, 14, 3), (13, 0, 13, 16, 14, 16)])
    add("disguised_hatch", disguised_hatch, "Wood", 2, (0, 0, 0, 16, 3, 16), walk=True, extra={"climbable": True})
    add("bone_pile", bone_pile, "Stone", 1, (1, 0, 1, 15, 4, 15), walk=True)
    add("orc_totem", orc_totem, "Wood", 3, (2, 0, 4, 14, 16, 9), turn=FACING)
    add("orc_spike_palisade", orc_palisade, "Wood", 4, (0, 0, 5, 16, 16, 11))
    add("norsca_dragon_gable", dragon_gable, "Wood", 3, (5, 0, 0, 11, 16, 16), turn=FACING)
    add("norsca_mammoth_rib_arch", mammoth_rib, "Stone", 4, [(0, 0, 4, 3, 12, 12), (13, 0, 4, 16, 12, 12), (3, 12, 4, 13, 16, 12)], turn=FACING)
    add("norsca_chaos_monolith", chaos_monolith, "Stone", 8, (1, 0, 1, 15, 16, 15), kinds=["khorne", "nurgle", "tzeentch", "slaanesh"], extra={"lightHsvByType": {"*-khorne": [0, 7, 11], "*-nurgle": [14, 6, 10], "*-tzeentch": [35, 6, 11], "*-slaanesh": [52, 5, 11]}})
    add("norsca_shield_wall", shield_wall, "Wood", 3, (0, 0, 0, 16, 15, 4), turn=FACING)
    add("norsca_fjord_brazier", fjord_brazier, "Metal", 3, (2, 0, 2, 14, 11, 14), light=FIRE_LIGHT, fire=0.4)
    add("woodelf_waystone", waystone, "Stone", 6, (3, 0, 4, 13, 16, 12), light=SPIRIT_LIGHT, extra={"particleProperties": GOLD_DUST})
    add("woodelf_canopy_bridge", canopy_bridge, "Wood", 3, (0, 0, 5.6, 16, 13, 9.6), axis=AXIS_ALONG)
    add("woodelf_spirit_lantern", spirit_lantern, "Wood", 2, (4, 0, 4, 12, 16, 12), light=SPIRIT_LIGHT, extra={"particleProperties": GOLD_DUST})
    add("vaul_anvil", vaul_anvil, "Metal", 8, (0, 0, 2, 16, 13, 14), light=[5, 5, 12])
    add("southern_terracotta_roof", southern_roof, "Stone", 4, RISE_BOXES, turn=RISING, extra=closed_sides(RISING, ""))
    add("southern_marble_column", southern_column, "Stone", 5, (2, 0, 2, 14, 16, 14))
    add("southern_bell_tower_arch", bell_arch, "Stone", 5, [(0, 0, 2, 3, 16, 14), (13, 0, 2, 16, 16, 14), (3, 13, 2, 13, 16, 14)], axis=AXIS_NORMAL)
    add("sartosa_pirate_lantern", pirate_lantern, "Wood", 2, (5, 0, 2, 11, 16, 12), light=WARM_LIGHT)
    add("kislev_onion_finial", onion_finial, "Metal", 3, (5, 0, 5, 11, 16, 11))
    add("kislev_ice_ornament", ice_ornament, "Ice", 2, (3.5, 0, 3.5, 12.5, 15, 12.5), light=[33, 3, 6])
    add("bretonnia_lily_finial", lily_finial, "Metal", 3, (3, 0, 6, 13, 14, 10))
    add("bronze_bell", bronze_bell, "Metal", 4, (2, 1, 2, 14, 16, 14))
    return blocks, models


def city_ids() -> list[str]:
    """Міста й особливі місця з власними текстурами."""
    worldgen = ASSETS / "worldgen"
    return sorted(path.stem for folder in ("cities", "sites") for path in worldgen.glob(f"*/{folder}/*.json") if '"textures"' in path.read_text(encoding="utf-8"))


def shapes() -> dict[str, Shape]:
    families = {"city_roof": city_roof, "city_step": city_step, "city_slab": city_slab, "city_merlon": city_merlon, "city_window": city_window, "city_banner": city_banner, "city_flag": city_flag, "city_pillar": city_pillar, "city_rail": city_rail}
    out = {f"block/settlement/{name}": function() for name, function in families.items()}
    out |= {f"block/settlement/{name}": shape for name, shape in unique_blocks()[1].items()}
    return {name: only_used(shape) for name, shape in out.items()}


def extent(elements: list[dict]) -> tuple[list[float], list[float]]:
    """Найменший і найбільший кут моделі. Повороти дрібних деталей на іконку майже не впливають."""
    return ([min(e["from"][i] for e in elements) for i in range(3)], [max(e["to"][i] for e in elements) for i in range(3)])


def icon(models: list[Shape]) -> dict:
    """Як показати блок у клітинці інвентаря: високі моделі зменшуємо, дрібні збільшуємо, центр завжди посередині."""
    low, high = extent([e for model in models for e in model.elements] or [{"from": [0, 0, 0], "to": [16, 16, 16]}])
    size = max(high[1] - low[1], (high[0] - low[0] + high[2] - low[2]) / 2, 8)
    return {
        "translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": -22.6, "y": -45.3, "z": 0},
        "origin": {axis: round((low[i] + high[i]) / 32, 3) for i, axis in enumerate("xyz")}, "scale": round(16 / size, 2)}


def blocktypes() -> dict[str, dict]:
    blocks = city_blocks(city_ids()) | {"material_block": material_blocks()} | unique_blocks()[0]
    models = shapes()
    for name, block in blocks.items():
        if "shape" in block or "shapeByType" in block:
            path = f"block/settlement/{name}"
            block["guiTransform"] = icon([m for key, m in models.items() if key == path or key.startswith(path + "/")])
    return blocks


def save_blocktypes() -> int:
    """Пише blocktypes/settlement/*.json. Старі файли цієї теки прибирає."""
    folder = ASSETS / "blocktypes" / "settlement"
    folder.mkdir(parents=True, exist_ok=True)
    data = blocktypes()
    for old in folder.glob("*.json"):
        if old.stem not in data:
            old.unlink()
    for name, block in data.items():
        block = {key: value for key, value in block.items() if value is not None or key == "collisionbox"}
        (folder / f"{name}.json").write_text(json.dumps(block, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    return len(data)
