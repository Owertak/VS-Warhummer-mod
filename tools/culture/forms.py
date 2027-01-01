"""Силует культури: ніжки, навершя й крива арки. Деталі збираються з них, тож культури різняться формою, а не лише кольором."""
import math

from generate_shapes import Shape

from .table import Culture

MATERIAL = "block/material/"
GLOW = {"skaven": "warp_glow", "wood_elves": "spirit_glow", "vampire": "witch_glow", "chaos": "fire", "kislev": "blue_glow"}


class Parts:
    """Shape, що сам дає деталям неповторні назви."""

    def __init__(self, c: Culture):
        own = {code: f"block/culture/{c.id}/{code}" for code in
               ("wall", "wall_carved", "plinth", "planks", "wood", "metal", "door", "rug", "trim", "carved", "window", "crest", "tapestry", "blanket", "hearth", "roof", "panel")}
        extra = {"bone": "bleached_bone", "gold": "gold_plate", "iron": "black_iron", "fire": "fire", "coals": "coals", "glass": "stained_glass",
                 "glow": GLOW.get(c.id, "lamp_glass"), "leaf": "elf_moss", "ice": "ice_crystal", "white": "white_marble", "straw": "straw", "hide": "hide", "warp": "warp_vein_stone", "blood": "blood_stone", "water": "dome_blue"}
        self.c = c
        self.shape = Shape(**own, **{code: MATERIAL + name for code, name in extra.items()})
        self.count = 0

    def box(self, x1, y1, z1, x2, y2, z2, texture, **options) -> "Parts":
        self.count += 1
        self.shape.box(f"e{self.count}", (x1, y1, z1), (x2, y2, z2), texture, **options)
        return self

    def block(self, cx, y, cz, width, height, depth, texture, **options) -> "Parts":
        return self.box(cx - width / 2, y, cz - depth / 2, cx + width / 2, y + height, cz + depth / 2, texture, **options)

    def round(self, cx, y, cz, diameter, height, texture) -> "Parts":
        self.count += 1
        self.shape.disc(f"d{self.count}", (cx, y, cz), diameter, height, texture)
        return self


def leg(p: Parts, x: float, z: float, h: float, texture: str = "wood") -> None:
    """Опора заввишки h з центром (x, z). Саме ніжки найперше видають культуру."""
    kind = p.c.id
    if kind == "empire":
        p.block(x, 0, z, 2, h, 2, texture).block(x, h * 0.55, z, 3, 1.2, 3, "metal").block(x, 0, z, 2.8, 1, 2.8, texture)
    elif kind == "bretonnia":
        foot, waist = min(1.2, h * 0.25), h * 0.55
        p.round(x, 0, z, 2.4, foot, "gold").block(x, foot, z, 1.2, waist - foot, 1.2, texture).block(x, waist, z, 1.8, h - waist, 1.8, texture)
    elif kind == "dwarfs":
        p.block(x, 0, z, 3.6, h * 0.3, 3.6, "plinth").block(x, h * 0.3, z, 2.8, h * 0.7, 2.8, texture).block(x, h * 0.55, z, 3.4, 1, 3.4, "metal")
    elif kind == "kislev":
        p.round(x, 0, z, 2, h * 0.2, texture).round(x, h * 0.2, z, 3.4, h * 0.3, texture).round(x, h * 0.5, z, 1.8, h * 0.5, texture).round(x, h * 0.8, z, 2.8, 0.8, "gold")
    elif kind == "vampire":
        p.block(x, 0, z, 2.6, 0.7, 2.6, "iron").block(x, 0.7, z, 0.9, h - 0.7, 0.9, "iron").box(x - 1.6, h * 0.45, z - 0.35, x + 1.6, h * 0.45 + 0.7, z + 0.35, "iron", ry=45)
    elif kind == "wood_elves":
        lean = 9 if x < 8 else -9
        p.box(x - 0.6, 0, z - 0.6, x + 0.6, h * 0.55, z + 0.6, texture, rz=lean).box(x - 0.6, h * 0.45, z - 0.6, x + 0.6, h, z + 0.6, texture, rz=-lean)
        p.box(x - 1.5, h * 0.5, z - 0.3, x + 1.5, h * 0.5 + 0.6, z + 0.3, "leaf", ry=30, rz=lean * 2)
    elif kind == "southern":
        p.block(x, 0, z, 3, 0.9, 3, "white").round(x, 0.9, z, 2.2, h - 1.8, "white").block(x, h - 0.9, z, 3, 0.9, 3, "white")
    elif kind == "orcs":
        p.box(x - 1.2, 0, z - 1.2, x + 1.2, h, z + 1.2, texture, rz=7 if x < 8 else -11, rx=6 if z < 8 else -4)
        p.box(x - 1.7, h * 0.6, z - 1.7, x + 1.7, h * 0.6 + 1, z + 1.7, "iron", ry=20)
        p.box(x - 0.4, 0, z - 2.2, x + 0.4, 3, z - 1.4, "bone", rx=25)
    elif kind == "norsca":
        for turn in (28, -28):
            p.box(x - 0.8, -0.3 + h * 0.04, z - 0.8, x + 0.8, h, z + 0.8, texture, rx=turn if h < 9 else turn * 0.6, origin=(x, h / 2, z))
    elif kind == "skaven":
        odd = int(x + z) % 2
        p.block(x, 0, z, 1.4, h, 1.4, "metal" if odd else texture).box(x - 1.3, h * (0.25 + 0.4 * odd), z - 1.3, x + 1.3, h * (0.25 + 0.4 * odd) + 0.8, z + 1.3, "iron", ry=17, rz=8)
    else:  # chaos
        p.block(x, 0, z, 3.4, 1.4, 3.4, "iron").block(x, 1.4, z, 2.2, h - 1.4, 2.2, "plinth")
        p.box(x - 2.2, h * 0.5, z - 0.4, x + 2.2, h * 0.5 + 0.8, z + 0.4, "iron", rz=35 if x < 8 else -35)


def crest(p: Parts, x1: float, x2: float, y: float, z: float, h: float, depth: float = 2, texture: str = "wood") -> None:
    """Навершя над краєм: спинка стільця, карниз, фронтон полиці. h це висота прикраси."""
    kind, mid = p.c.id, (x1 + x2) / 2
    width = max(x2 - x1, 7)  # вужче за сім одиниць прикраси вже не складаються
    x1, x2 = mid - width / 2, mid + width / 2
    depth = max(depth, 1.6)
    zb = z + depth
    if kind == "empire":
        for i in range(3):
            p.box(x1 + i * (width - 2.6) / 2, y, z, x1 + i * (width - 2.6) / 2 + 2.6, y + h * 0.6, zb, texture)
        p.box(mid - 1.5, y, z - 0.3, mid + 1.5, y + h, zb, "gold")
    elif kind == "bretonnia":
        for x, tall in ((x1 + 0.7, 0.75), (mid, 1), (x2 - 0.7, 0.75)):
            p.block(x, y, (z + zb) / 2, 1, h * tall, 1, "gold").block(x, y + h * tall * 0.55, (z + zb) / 2, 2.6, 0.7, 1, "gold").block(x, y + h * tall, (z + zb) / 2, 0.6, 1, 0.6, "gold")
    elif kind == "dwarfs":
        for i, share in enumerate((1, 0.68, 0.36)):
            p.box(mid - width * share / 2, y + h * i / 3, z, mid + width * share / 2, y + h * (i + 1) / 3, zb, "plinth" if i % 2 else "metal")
    elif kind == "kislev":
        for x, k in ((x1 + 1.6, 0.7), (mid, 1), (x2 - 1.6, 0.7)):
            p.round(x, y, (z + zb) / 2, 1.6 * k, h * 0.2, texture).round(x, y + h * 0.2, (z + zb) / 2, 3.2 * k, h * 0.4, "gold").round(x, y + h * 0.6, (z + zb) / 2, 1.8 * k, h * 0.2, "gold")
            p.block(x, y + h * 0.8, (z + zb) / 2, 0.6, h * 0.3 * k, 0.6, "gold")
    elif kind == "vampire":
        for i in range(5):
            x = x1 + 0.6 + i * (width - 1.2) / 4
            p.box(x - 0.45, y, z + depth / 2 - 0.45, x + 0.45, y + h * (1.15 if i == 2 else 0.8 if i % 2 == 0 else 0.45), z + depth / 2 + 0.45, "iron", rz=(i - 2) * -9)
    elif kind == "wood_elves":
        for side in (-1, 1):
            p.box(mid + side * width * 0.22 - width * 0.24, y, z, mid + side * width * 0.22 + width * 0.24, y + 1.1, zb, texture, rz=side * -24)
            p.box(mid + side * width * 0.36 - 0.4, y, z + 0.3, mid + side * width * 0.36 + 0.4, y + h, zb - 0.3, texture, rz=side * -20)
            p.box(mid + side * width * 0.45 - 1, y + h * 0.75, z, mid + side * width * 0.45 + 1, y + h * 0.75 + 1.4, zb, "leaf", rz=side * 30)
    elif kind == "southern":
        p.box(x1 - 0.6, y, z - 0.6, x2 + 0.6, y + h * 0.3, zb + 0.6, "white").box(x1, y + h * 0.3, z, x2, y + h * 0.55, zb, "roof")
        p.round(mid, y + h * 0.55, (z + zb) / 2, min(5, width * 0.4), h * 0.45, "white")
    elif kind == "orcs":
        for i, (tall, lean) in enumerate(((0.7, 18), (1.1, -6), (0.5, 24), (0.9, -21))):
            x = x1 + 1 + i * (width - 2) / 3
            p.box(x - 1, y - 0.5, z, x + 1, y + h * tall, zb, texture if i % 2 else "iron", rz=lean)
        p.box(mid - 1.4, y + h * 0.35, z - 0.8, mid + 1.4, y + h * 0.35 + 2.6, z, "bone")
    elif kind == "norsca":
        for side, x in ((-1, x1), (1, x2)):
            p.box(x - 0.8, y - 0.5, z, x + 0.8, y + h, zb, texture, rz=side * -30)
            hx = x + side * h * 0.5
            p.box(hx - 1.4, y + h * 0.75, z - 0.3, hx + 1.4, y + h * 0.75 + 1.8, zb + 0.3, "carved").box(hx + side * 1.2 - 0.6, y + h * 0.75, z, hx + side * 1.2 + 0.6, y + h * 0.75 + 0.6, zb, "bone")
    elif kind == "skaven":
        p.box(x1 + 1, y, z + 0.4, x1 + 2.2, y + h, zb - 0.4, "metal").box(x1 + 1, y + h - 1.2, z + 0.4, x2 - 3, y + h, zb - 0.4, "metal")
        p.box(x2 - 4, y + h * 0.3, z, x2 - 1.5, y + h * 0.75, zb, "iron", rz=16).box(x2 - 2.2, y, z + 0.6, x2 - 1.4, y + h * 0.5, zb - 0.6, "metal", rz=-12)
        p.box(x2 - 3.6, y + h * 0.75, z + 0.5, x2 - 2.4, y + h * 0.75 + 1.2, zb - 0.5, "glow", glow=180)
    else:  # chaos
        cz = z + depth / 2
        for turn in (0, 45, 90, 135):
            p.box(mid - h * 0.55, y + h * 0.5 - 0.45, cz - 0.45, mid + h * 0.55, y + h * 0.5 + 0.45, cz + 0.45, "iron", rz=turn)
        for side, x in ((-1, x1 + 0.8), (1, x2 - 0.8)):
            p.box(x - 0.9, y, z, x + 0.9, y + h * 0.75, zb, "plinth", rz=side * -28)
        p.block(mid, y + h * 0.5 - 1.2, cz, 2.4, 2.4, depth + 0.6, "glow", glow=120)


def arch_height(c: Culture, t: float) -> float:
    """Висота склепіння 0..1 на відстані t від краю (0) до середини (1)."""
    shapes = {
        "empire": min(1.0, math.sin(t * math.pi / 2) ** 0.8),
        "bretonnia": t ** 0.45,
        "dwarfs": min(1.0, t * 2.2) * 0.75,
        "kislev": math.sin(t * math.pi / 2) ** 2 * 0.8 + (0.2 if t > 0.82 else 0),
        "vampire": t ** 0.9,
        "wood_elves": math.sqrt(t) * (0.92 + 0.08 * math.sin(t * 9)),
        "southern": math.sqrt(1 - (1 - t) ** 2),
        "orcs": (0.35 + 0.65 * t) * (1 if int(t * 5) % 2 else 0.82),
        "norsca": t,
        "skaven": (t * 0.6 + 0.2 * (int(t * 4) % 2) + 0.2) * (t > 0.05),
        "chaos": t ** 2 * 0.65 + 0.35 * (int(t * 6) % 2 == 0),
    }
    return max(0.0, min(1.0, shapes[c.id]))
