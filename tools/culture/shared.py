"""Спільний набір: тара для луту, вуличні деталі, посуд і прості ліжка.

Кожна деталь бере матеріали однієї з культур, але силует у неї власний.
"""
import math

from .forms import Parts, leg

# ---------- тара: усе це справжні контейнери ----------

def crate(p: Parts) -> None:
    p.box(1.5, 0, 1.5, 14.5, 12, 14.5, "planks")
    for x in (1.2, 13.3):
        for z in (1.2, 13.3):
            p.box(x, 0, z, x + 1.5, 12.4, z + 1.5, "wood")
    p.box(1.8, 5, 14.4, 14.2, 6.6, 14.9, "wood", rz=34)


def crate_tall(p: Parts) -> None:
    p.box(2, 0, 2, 14, 16, 14, "planks")
    for y in (0, 7, 14.6):
        p.box(1.6, y, 1.6, 14.4, y + 1.4, 14.4, "wood")
    p.box(5, 9, 14.3, 11, 13, 14.5, "crest", fit=("south",))


def barrel(p: Parts) -> None:
    p.round(8, 0, 8, 11, 2, "planks").round(8, 2, 8, 13.5, 11, "planks").round(8, 13, 8, 11, 2.4, "planks")
    for y in (1.5, 7, 12.6):
        p.round(8, y, 8, 14.2 if y == 7 else 12.6, 1, "metal")


def powder_keg(p: Parts) -> None:
    p.round(8, 0, 8, 8, 1.5, "wood").round(8, 1.5, 8, 9.6, 7, "wood").round(8, 8.5, 8, 8, 1.5, "wood")
    for y in (1, 4.5, 8):
        p.round(8, y, 8, 10.2, 0.8, "iron")
    p.box(6, 3, 12.2, 10, 7, 12.9, "crest", fit=("south",)).box(7.6, 10, 7.6, 8.4, 12.5, 8.4, "hide", rz=30)


def sack(p: Parts) -> None:
    p.block(8, 0, 8, 10, 7, 9, "hide").block(8, 7, 8, 8, 3, 7, "hide").block(8, 10, 8, 3, 2, 3, "straw").block(8, 12, 8, 5, 1.6, 4, "hide", ry=20)


def grain_sacks(p: Parts) -> None:
    for x, y, z, turn in ((4.5, 0, 5, 12), (11.5, 0, 6, -15), (7, 0, 12, 35), (7.5, 5, 6.5, 60)):
        p.block(x, y, z, 8, 5, 6, "hide", ry=turn).block(x, y + 5, z, 2, 1, 2, "straw", ry=turn)


def wine_rack(p: Parts) -> None:
    p.box(0, 0, 2, 1.5, 15, 14, "wood").box(14.5, 0, 2, 16, 15, 14, "wood")
    for y in (0, 5, 10):
        p.box(1.5, y, 2, 14.5, y + 0.8, 14, "planks")
        for x in (4, 8, 12):
            p.block(x, y + 0.8, 8, 3, 3, 10, "leaf").block(x, y + 1.8, 14, 1.2, 1.2, 2, "gold")


def fruit_basket(p: Parts) -> None:
    p.round(8, 0, 8, 10, 2, "straw").round(8, 2, 8, 12, 4, "straw")
    for x, z in ((6, 6), (10, 7), (7, 10), (10, 10), (8, 8)):
        p.round(x, 5.5 + (x == 8) * 1.6, z, 3.2, 2.8, "blood" if (x + z) % 2 else "leaf")
    for x in (2, 14):
        p.block(x, 5, 8, 1, 6, 1.2, "straw")
    p.box(2, 10.6, 7.4, 14, 11.6, 8.6, "straw")


def strongbox(p: Parts) -> None:
    p.box(2.5, 0, 4, 13.5, 8, 12, "iron")
    for x in (3.5, 7.4, 11.3):
        p.box(x, -0.01, 3.8, x + 1.2, 8.2, 12.2, "metal")
    p.box(6.8, 3.5, 12, 9.2, 6.5, 12.8, "gold")


def treasure(p: Parts) -> None:
    p.box(2, 0, 4, 14, 6, 12, "wood").box(2, 5.8, 4, 14, 6.4, 12, "gold")
    for x, z, h in ((5, 7, 2.5), (8, 8, 3.5), (11, 7, 2), (7, 10, 1.6), (10.5, 10, 2.2)):
        p.round(x, 6, z, 3.6, h, "gold")
    p.box(2, 6.4, 1, 14, 13, 3.2, "wood", rx=-22).box(1.8, 9, 0.9, 14.2, 10, 3.4, "metal", rx=-22)


def ammo_box(p: Parts) -> None:
    p.box(1, 0, 3, 15, 5, 13, "wood").box(1, 5, 3, 15, 5.8, 13, "metal")
    for i in range(3):
        p.round(4 + i * 4, 5.8, 8, 3.4, 3.4, "iron")


def urn(p: Parts) -> None:
    p.round(8, 0, 8, 6, 1.4, "white").round(8, 1.4, 8, 3.5, 2, "white").round(8, 3.4, 8, 10, 7, "white").round(8, 10.4, 8, 6, 2.4, "white").round(8, 12.8, 8, 8.5, 1.4, "gold")


# ---------- вулиця ----------

def flowerbed(p: Parts) -> None:
    p.box(0, 0, 3, 16, 6, 13, "plinth").box(1, 5, 4, 15, 6.4, 12, "straw")
    for i in range(6):
        x = 2 + i * 2.4
        p.block(x, 6, 7 + i % 3 * 2, 0.5, 3 + i % 2, 0.5, "leaf").block(x, 9 + i % 2, 7 + i % 3 * 2, 2, 1.6, 2, ("blood", "gold", "white")[i % 3], ry=45)


def tree_tub(p: Parts) -> None:
    p.round(8, 0, 8, 10, 7, "planks").round(8, 5, 8, 11, 1.2, "metal").block(8, 7, 8, 2, 11, 2, "wood")
    for y, d in ((15, 12), (20, 14), (25, 9), (28, 5)):
        p.round(8, y, 8, d, 4, "leaf")


def hitching_post(p: Parts) -> None:
    for x in (2, 14):
        p.block(x, 0, 8, 2.4, 13, 2.4, "wood").block(x, 13, 8, 3, 1.4, 3, "iron")
    p.box(2, 10, 7.4, 14, 11.6, 8.6, "wood").box(6, 6.5, 7.2, 10, 10, 7.8, "iron").box(6.8, 7.3, 7.1, 9.2, 9.2, 7.9, "wood")


def bench_street(p: Parts) -> None:
    for x in (2, 14):
        p.box(x - 1, 0, 4, x + 1, 7, 12, "plinth").box(x - 0.6, 7, 3, x + 0.6, 16, 4.4, "iron")
    for z in (4.5, 7.5, 10.5):
        p.box(0, 7, z, 16, 8.2, z + 2.4, "planks")
    for y in (10.5, 13.5):
        p.box(0, y, 3.4, 16, y + 2.2, 4.4, "planks")


def well(p: Parts) -> None:
    p.box(1, 0, 1, 15, 8, 3.5, "wall").box(1, 0, 12.5, 15, 8, 15, "wall").box(1, 0, 3.5, 3.5, 8, 12.5, "wall").box(12.5, 0, 3.5, 15, 8, 12.5, "wall").box(3.5, 0, 3.5, 12.5, 4, 12.5, "water")
    for x in (2, 14):
        p.block(x, 8, 8, 1.6, 18, 1.6, "wood")
    p.round(8, 19, 8, 2, 1, "iron").box(2, 20, 7.4, 14, 21.2, 8.6, "wood").box(7.8, 13, 7.8, 8.2, 20, 8.2, "straw").round(8, 10, 8, 5, 3.5, "planks")
    p.box(-1, 26, 0, 9, 27.4, 16, "roof", rz=24, origin=(8, 29, 8)).box(7, 26, 0, 17, 27.4, 16, "roof", rz=-24, origin=(8, 29, 8))


def stall(p: Parts) -> None:
    for x in (1, 15):
        for z, h in ((2, 27), (14, 22)):
            p.block(x, 0, z, 1.4, h, 1.4, "wood")
    p.box(0, 9, 2, 16, 11, 14, "planks").box(0.4, 2, 13, 15.6, 9, 14, "tapestry", fit=("south",))
    for i in range(4):
        p.box(-1 + i * 4.5, 24, -1, 3.5 + i * 4.5, 25.2, 17, "crest" if i % 2 else "blanket", rx=20)
    for x, mat in ((3, "blood"), (7, "gold"), (11, "leaf")):
        p.block(x, 11, 8, 3.4, 2, 5, "straw").block(x, 13, 8, 2.6, 1.6, 4, mat)


def weapon_rack(p: Parts) -> None:
    p.box(0, 0, 2, 2, 15, 5, "wood").box(14, 0, 2, 16, 15, 5, "wood").box(0, 4, 3, 16, 5.5, 5, "planks").box(0, 12, 3, 16, 13.5, 5, "planks")
    for i, x in enumerate((3.5, 6.5, 9.5, 12.5)):
        p.box(x - 0.4, 0.5, 5.2, x + 0.4, 22 + i % 2 * 3, 6, "wood").box(x - 1.4 + (i % 2), 19 + i % 2 * 3, 5, x + 1.4, 23 + i % 2 * 3, 6.2, "metal", rz=0 if i % 2 else 45)


def anvil(p: Parts) -> None:
    p.round(8, 0, 8, 11, 6, "wood").block(8, 6, 8, 9, 1.6, 6, "iron").block(8, 7.6, 8, 5, 3, 4, "iron").block(8, 10.6, 8, 12, 3, 6, "iron").block(15, 11.4, 8, 3, 1.6, 2.6, "iron")
    p.box(3, 13.6, 6, 8, 14.4, 7, "wood", ry=30).box(2.5, 13.6, 4.6, 4.5, 15.6, 7.4, "metal", ry=30)


def cart(p: Parts) -> None:
    for z in (1, 15):
        for turn in (0, 45, 90, 135):
            p.box(2, 5, z - 0.6, 12, 6.4, z + 0.6, "wood", rz=turn)
        p.box(5.6, 4.2, z - 1, 8.4, 7.2, z + 1, "iron")
    p.box(0, 7, 2.5, 14, 8.4, 13.5, "planks")
    for z in (2.5, 12.5):
        p.box(0, 8.4, z, 14, 13, z + 1, "planks")
    p.box(0, 8.4, 3.5, 1, 13, 12.5, "planks").box(14, 7, 3.5, 24, 8, 4.5, "wood", rz=-16).box(14, 7, 11.5, 24, 8, 12.5, "wood", rz=-16)


def notice_post(p: Parts) -> None:
    for x in (3, 13):
        p.block(x, 0, 8, 1.6, 19, 1.6, "wood")
    p.box(2, 7, 7.4, 14, 17, 8.6, "planks").box(3.5, 8.5, 8.6, 8, 15, 8.9, "white").box(9, 10, 8.6, 12.5, 16, 8.9, "straw").box(1, 19, 6, 15, 20.4, 10, "roof")


def trough(p: Parts) -> None:
    p.box(0, 2, 4, 16, 3.5, 12, "planks").box(0, 3.5, 4, 16, 7, 5.4, "planks").box(0, 3.5, 10.6, 16, 7, 12, "planks").box(0, 3.5, 5.4, 1.4, 7, 10.6, "planks").box(14.6, 3.5, 5.4, 16, 7, 10.6, "planks")
    p.box(1.4, 3.5, 5.4, 14.6, 5.8, 10.6, "water")
    for x in (2, 14):
        p.block(x, 0, 8, 2, 2, 10, "wood")


# ---------- посуд і книги ----------

def plates(p: Parts) -> None:
    for i in range(5):
        p.round(8, i * 0.7, 8, 8 - i % 2 * 0.4, 0.5, "white")


def mugs(p: Parts) -> None:
    for x, z in ((5, 6), (10, 5), (8.5, 10.5)):
        p.round(x, 0, z, 3.6, 4.4, "wood").round(x, 1, z, 4, 0.6, "metal").block(x + 2.2, 1, z, 0.8, 2.6, 1, "wood").round(x, 4.4, z, 3, 0.4, "white")


def bottles(p: Parts) -> None:
    for x, z, h, mat in ((5, 5, 7, "leaf"), (9, 7, 9, "blood"), (7, 11, 6, "water"), (12, 11, 8, "leaf")):
        p.round(x, 0, z, 3, h, mat).round(x, h, z, 1.4, 2.4, mat).round(x, h + 2.4, z, 1.6, 0.8, "straw")


def candles(p: Parts) -> None:
    p.round(8, 0, 8, 10, 0.8, "metal")
    for x, z, h in ((6, 7, 6), (10, 6.5, 4), (9, 10.5, 8)):
        p.round(x, 0.8, z, 2, h, "white").block(x, h + 0.8, z, 0.8, 1.6, 0.8, "fire", glow=255)


def bread(p: Parts) -> None:
    p.box(2, 0, 4, 14, 0.8, 12, "planks").block(6, 0.8, 7, 6, 3, 4, "straw", ry=15).block(11, 0.8, 9.5, 3.5, 2.4, 3.5, "straw", ry=45).box(3, 0.8, 10.5, 9, 1.2, 11.2, "metal")


def cheese(p: Parts) -> None:
    p.round(7, 0, 7, 9, 3.5, "gold").round(11, 0, 11, 5, 3, "straw").block(12.5, 3, 5, 3, 2, 3, "gold", ry=30)


def books(p: Parts) -> None:
    y = 0.0
    for i, (w, d, turn, mat) in enumerate(((10, 7, 8, "rug"), (9, 6.5, -14, "blanket"), (9.5, 7, 22, "hide"), (7, 5.5, -5, "crest"))):
        p.block(8, y, 8, w, 1.8, d, mat, ry=turn)
        y += 1.8


def scrolls(p: Parts) -> None:
    for x, y, z, turn in ((8, 0, 5, 5), (8, 0, 8, -8), (8, 0, 11, 12), (8, 2.2, 6.5, 40), (8, 2.2, 9.5, -30)):
        p.block(x, y, z, 11, 2.2, 2.2, "white", ry=turn).block(x, y - 0.1, z, 1.4, 2.4, 2.4, "blood", ry=turn)


def potion_set(p: Parts) -> None:
    p.box(2, 0, 4, 14, 1, 12, "wood")
    for x, mat in ((4, "blood"), (8, "water"), (12, "glow")):
        p.round(x, 1, 8, 3.6, 3.4, mat).round(x, 4.4, 8, 1.6, 2, "white").round(x, 6.4, 8, 2, 0.8, "wood")


def coins(p: Parts) -> None:
    for x, z, n in ((5, 6, 6), (8.5, 7, 9), (12, 6, 3), (6.5, 10, 2), (10, 10.5, 5)):
        p.round(x, 0, z, 3, n * 0.6, "gold")


def tools_set(p: Parts) -> None:
    p.box(2, 0, 4, 13, 0.9, 5.2, "wood", ry=12).box(11.5, 0, 2.5, 14, 2, 6.5, "iron", ry=12)
    p.box(3, 0, 8, 12, 0.8, 9, "wood", ry=-8).box(1.5, 0, 7, 4, 0.6, 10, "metal", ry=-8).box(4, 0, 12, 14, 0.5, 13.6, "metal").box(2, 0, 11.8, 4.5, 1.2, 13.8, "wood")


def skulls(p: Parts) -> None:
    for x, y, z, turn in ((5, 0, 7, 20), (11, 0, 6.5, -30), (8.5, 0, 11, 5), (8, 4.5, 8, 45)):
        p.block(x, y + 1, z, 5, 3.6, 4.6, "bone", ry=turn).block(x, y, z + 0.6, 3, 1.2, 3, "bone", ry=turn)


def rubble(p: Parts) -> None:
    for i, (x, z, s, turn) in enumerate(((4, 5, 5, 20), (10, 4, 4, 55), (8, 10, 6, -12), (13, 11, 3, 40), (3, 12, 3.4, -45), (8.5, 7, 3, 10))):
        p.block(x, 0, z, s, s * 0.6, s * 0.8, "wall" if i % 2 else "plinth", ry=turn)


def firewood(p: Parts) -> None:
    for row, count in ((0, 4), (1, 3), (2, 2)):
        for i in range(count):
            p.round(3 + i * 3.4 + row * 1.7, row * 3, 8, 3, 0.1, "straw")
            p.block(3 + i * 3.4 + row * 1.7, row * 3, 8, 3, 3, 13, "wood")


# ---------- прості ліжка ----------

def _bed_frame(p: Parts, head: bool, mattress: str, cover: str, frame_height: float) -> None:
    for z in (2.5, 13.5):
        p.block(2 if head else 14, 0, z, 2, frame_height + (3 if head else 1), 2, "wood")
    x1, x2 = (1.5, 16) if head else (0, 14.5)
    p.box(x1, frame_height - 1.5, 1.5, x2, frame_height, 14.5, "planks").box(x1, frame_height, 2, x2, frame_height + 2, 14, mattress)
    p.box(8 if head else 0, frame_height + 2, 1.8, 16 if head else x2, frame_height + 2.6, 14.2, cover)
    if head:
        p.box(2.5, frame_height + 2, 3.5, 7, frame_height + 3.4, 12.5, "white")


def bed_peasant_head(p: Parts) -> None:
    _bed_frame(p, True, "straw", "hide", 3.5)


def bed_peasant_feet(p: Parts) -> None:
    _bed_frame(p, False, "straw", "hide", 3.5)


def bed_barracks_head(p: Parts) -> None:
    _bed_frame(p, True, "straw", "blanket", 5)
    for z in (1, 13.8):
        p.box(0.6, 0, z, 1.8, 16, z + 1.2, "iron")


def bed_barracks_feet(p: Parts) -> None:
    _bed_frame(p, False, "straw", "blanket", 5)
    for z in (1, 13.8):
        p.box(14.2, 0, z, 15.4, 10, z + 1.2, "iron")


def bed_noble_head(p: Parts) -> None:
    _bed_frame(p, True, "white", "tapestry", 6)
    p.box(0, 4, 1, 1.8, 18, 15, "carved")
    for z in (0.5, 14.3):
        p.box(0, 0, z, 1.4, 31, z + 1.2, "wood")
    p.box(0, 29, 0.3, 16, 31, 15.7, "crest")


def bed_noble_feet(p: Parts) -> None:
    _bed_frame(p, False, "white", "tapestry", 6)
    p.box(14.5, 4, 1, 16, 11, 15, "carved")
    for z in (0.5, 14.3):
        p.box(14.6, 0, z, 16, 31, z + 1.2, "wood")
    p.box(0, 29, 0.3, 16, 31, 15.7, "crest")


# код, uk, en, культура матеріалів, функція, слотів
LOOT = (
    ("crate", "Ящик", "Crate", "empire", crate, 16), ("crate_tall", "Високий ящик", "Tall crate", "norsca", crate_tall, 16), ("barrel", "Діжка з припасами", "Supply barrel", "bretonnia", barrel, 16),
    ("powder_keg", "Порохова діжка", "Powder keg", "empire", powder_keg, 8), ("sack", "Мішок", "Sack", "empire", sack, 8), ("grain_sacks", "Мішки зерна", "Grain sacks", "bretonnia", grain_sacks, 16),
    ("wine_rack", "Винна стійка", "Wine rack", "southern", wine_rack, 12), ("fruit_basket", "Кошик припасів", "Produce basket", "southern", fruit_basket, 8), ("strongbox", "Залізна скринька", "Strongbox", "dwarfs", strongbox, 12),
    ("treasure", "Скарбниця", "Treasure chest", "dwarfs", treasure, 20), ("ammo_box", "Ящик ядер", "Shot box", "empire", ammo_box, 8), ("urn", "Урна", "Urn", "southern", urn, 8),
)
STREET = (
    ("flowerbed", "Клумба", "Flower bed", "empire", flowerbed), ("tree_tub", "Дерево в діжці", "Potted tree", "southern", tree_tub), ("hitching_post", "Конов'язь", "Hitching post", "empire", hitching_post),
    ("bench_street", "Вулична лава", "Street bench", "bretonnia", bench_street), ("well", "Криниця", "Well", "empire", well), ("stall", "Ятка з товаром", "Market stall", "bretonnia", stall),
    ("weapon_rack", "Стійка зі зброєю", "Weapon rack", "norsca", weapon_rack), ("anvil", "Ковадло на колоді", "Anvil on a stump", "dwarfs", anvil), ("cart", "Віз", "Cart", "empire", cart),
    ("notice_post", "Стовп оголошень", "Notice post", "empire", notice_post), ("trough", "Водопійне корито", "Water trough", "empire", trough), ("firewood", "Стос дров", "Firewood stack", "norsca", firewood),
)
SMALL = (
    ("plates", "Стос тарілок", "Stack of plates", "empire", plates), ("mugs", "Кухлі", "Mugs", "dwarfs", mugs), ("bottles", "Пляшки", "Bottles", "southern", bottles),
    ("candles", "Свічки", "Candles", "vampire", candles), ("bread", "Хліб на дошці", "Bread board", "empire", bread), ("cheese", "Голови сиру", "Cheese wheels", "bretonnia", cheese),
    ("books", "Стос книг", "Pile of books", "empire", books), ("scrolls", "Сувої", "Scrolls", "wood_elves", scrolls), ("potions", "Зілля", "Potions", "wood_elves", potion_set),
    ("coins", "Монети", "Coin stacks", "dwarfs", coins), ("tools", "Інструменти", "Tools", "dwarfs", tools_set), ("skulls", "Черепи", "Skulls", "vampire", skulls), ("rubble", "Уламки", "Rubble", "chaos", rubble),
)
BEDS = (
    ("peasant", "Селянське ліжко", "Peasant bed", "empire", bed_peasant_head, bed_peasant_feet),
    ("barracks", "Казармене ліжко", "Barracks bunk", "norsca", bed_barracks_head, bed_barracks_feet),
    ("noble", "Шляхетське ліжко з балдахіном", "Noble four-poster bed", "vampire", bed_noble_head, bed_noble_feet),
)
