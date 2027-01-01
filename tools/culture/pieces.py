"""Моделі архітектури, меблів, функціональних і власних деталей культури. Кожна функція отримує Parts."""
import math

from .forms import Parts, arch_height, crest, leg


# ---------- архітектура ----------

def _steps(p: Parts) -> None:
    p.box(0, 0, 0, 16, 7, 16, "plinth").box(0, 7, 7.5, 16, 8, 16, "trim").box(0, 7, 0, 16, 15, 8, "plinth").box(0, 15, 0, 16, 16, 8.5, "trim")


def stairs(p: Parts) -> None:
    _steps(p)


def stairs_rail(p: Parts) -> None:
    _steps(p)
    for x in (0.9, 15.1):
        for z, y in ((13, 8), (7, 16), (2, 16)):
            p.block(x, y, z, 1.2, 10 if z != 7 else 6, 1.2, "wood")
        p.box(x - 0.8, 17.5, -0.5, x + 0.8, 19, 15, "wood", rx=28, origin=(x, 18, 7))
        crest(p, x - 0.8, x + 0.8, 26, 0.8, 2.4, 1.6, "metal")


def pillar_base(p: Parts) -> None:
    p.box(0, 0, 0, 16, 4, 16, "plinth").block(8, 4, 8, 12, 3, 12, "trim")
    p.round(8, 7, 8, 10, 9, "wall")
    for x, z in ((2.2, 2.2), (13.8, 2.2), (2.2, 13.8), (13.8, 13.8)):
        crest(p, x - 2, x + 2, 4, z - 0.8, 2.6, 1.6, "metal")


def pillar_shaft(p: Parts) -> None:
    kind = p.c.id
    if kind in ("dwarfs", "chaos", "empire"):
        p.block(8, 0, 8, 9, 16, 9, "wall_carved")
        for y in (1, 13):
            p.block(8, y, 8, 11, 2, 11, "metal")
    elif kind == "wood_elves":
        # Три тонкі стовбури, що переплітаються, і листя на них.
        for x, z, lean in ((5.5, 6, 11), (10.5, 7, -11), (8, 10.5, 0)):
            p.box(x - 1.3, 0, z - 1.3, x + 1.3, 16, z + 1.3, "wood", rz=lean, rx=(z - 8) * -3)
        for x, y, z in ((4, 4, 9), (12, 10, 6), (7, 13, 12)):
            p.block(x, y, z, 3.5, 1.6, 3.5, "leaf", ry=30)
    elif kind == "norsca":
        # Колода з різьбленими поясами й косими насічками.
        p.round(8, 0, 8, 9, 16, "wood")
        for y in (1, 12.5):
            p.round(8, y, 8, 11, 2.5, "carved")
        for y, turn in ((5, 35), (8.5, -35)):
            p.box(3, y, 12.2, 13, y + 1.2, 13, "metal", rz=turn)
    elif kind == "orcs":
        # Криво складені колоди, стягнуті залізом.
        for i, (dx, lean) in enumerate(((1.5, 7), (-1.5, -9), (1, 5))):
            p.box(4.5 + dx, i * 5.3, 4.5, 11.5 + dx, i * 5.3 + 5.6, 11.5, "wood", rz=lean, ry=i * 25)
        for y in (4.5, 10):
            p.block(8, y, 8, 11, 1.4, 11, "iron", ry=17)
        p.block(12.5, 7, 8, 1.6, 5, 1.6, "bone", rz=30)
    elif kind == "skaven":
        # Труба поруч із гнилою підпоркою.
        p.round(5.5, 0, 8, 6, 16, "metal").round(5.5, 3, 8, 7.4, 1.4, "iron").round(5.5, 12, 8, 7.4, 1.4, "iron")
        p.box(10, 0, 6.5, 12.5, 16, 9.5, "wood", rz=5).box(3, 7, 7, 14, 8.2, 9, "wood", rz=22).block(5.5, 7, 12, 2, 2, 1, "glow", glow=200)
    else:
        p.round(8, 0, 8, 9 if kind != "bretonnia" else 7, 16, "wall")
        for turn in range(4):
            a = turn * math.pi / 2 + math.pi / 4
            p.block(8 + math.cos(a) * 4.6, 0, 8 + math.sin(a) * 4.6, 2, 16, 2, "trim")


def pillar_capital(p: Parts) -> None:
    p.round(8, 0, 8, 9, 6, "wall").block(8, 6, 8, 11, 3, 11, "trim").block(8, 9, 8, 14, 3, 14, "wall_carved").block(8, 12, 8, 16, 4, 16, "plinth")
    for z in (0.2, 14.2):
        crest(p, 1.5, 14.5, 6, z, 5, 1.6, "metal")


def arch(p: Parts) -> None:
    """Проріз у стіні: зубці заповнюють кути над склепінням, профіль свій у кожної культури."""
    p.box(0, 0, 4, 2.5, 16, 12, "wall").box(13.5, 0, 4, 16, 16, 12, "wall")
    for i in range(5):
        t = (i + 0.5) / 5
        bottom = 6 + arch_height(p.c, t) * 8
        for x1 in (2.5 + i * 1.1, 12.4 - i * 1.1):
            p.box(x1, bottom, 4.5, x1 + 1.1, 16, 11.5, "wall")
    p.box(0, 15, 3.5, 16, 16.4, 12.5, "trim").box(0, 5, 3.6, 2.8, 6.4, 12.4, "trim").box(13.2, 5, 3.6, 16, 6.4, 12.4, "trim")
    p.block(8, 13.2, 8, 2.6, 3, 9.4, "wall_carved")


def cornice(p: Parts) -> None:
    p.box(0, 10, 0, 16, 16, 6, "wall").box(0, 12.5, 6, 16, 16, 9, "trim")
    for x in (2, 8, 14):
        p.box(x - 1, 8, 6, x + 1, 12.5, 7.5, "plinth")
    crest(p, 0.5, 15.5, 2, 5.5, 8, 1.2, "metal")


def bracket(p: Parts) -> None:
    p.box(6, 0, 0, 10, 16, 2, "plinth").box(6, 13, 2, 10, 16, 14, "wood").box(7, 5, 2, 9, 7, 11, "wood", rx=-42, origin=(8, 6, 2))
    crest(p, 5.5, 10.5, 1, 2, 5, 2, "metal")
    p.block(8, 10.5, 13, 2, 2.5, 2, "gold")


def balustrade(p: Parts) -> None:
    p.box(0, 0, 6, 16, 2, 10, "plinth").box(0, 12, 5.5, 16, 14.5, 10.5, "trim")
    for x in (2.4, 8, 13.6):
        leg_parts = Parts(p.c)
        leg(leg_parts, x, 8, 10, "wall")
        for element in leg_parts.shape.elements:
            element["name"] = f"b{p.count}_{element['name']}"
            element["from"][1] += 2
            element["to"][1] += 2
            if "rotationOrigin" in element:
                element["rotationOrigin"][1] += 2
            p.shape.elements.append(element)
            p.count += 1


def window(p: Parts) -> None:
    p.box(2, 0, 7, 14, 16, 9, "window", fit=("north", "south"))
    p.box(0, 0, 5, 2, 16, 11, "wall").box(14, 0, 5, 16, 16, 11, "wall").box(0, 0, 4, 16, 2, 12, "trim").box(7.5, 2, 6.6, 8.5, 12, 9.4, "iron")
    for i in range(3):
        t = (i + 0.5) / 3
        bottom = 9 + arch_height(p.c, t) * 5
        for x1 in (2 + i * 2, 12 - i * 2):
            p.box(x1, bottom, 5.5, x1 + 2, 16, 10.5, "wall")


def gable(p: Parts) -> None:
    for i in range(5):
        p.box(i * 1.6, i * 2, 6, 16 - i * 1.6, i * 2 + 2, 10, "panel" if i % 2 else "wall")
    for side, x in ((1, 3.6), (-1, 12.4)):
        p.box(x - 0.9, -0.8, 5, x + 0.9, 12.8, 11, "roof", rz=side * -38.7, origin=(x, 5.5, 8))
    crest(p, 4.5, 11.5, 10, 6.8, 5.5, 2.4)


def ridge(p: Parts) -> None:
    p.box(0, 0, 3, 16, 3, 13, "roof").box(0, 3, 5.5, 16, 5, 10.5, "roof").box(0, 5, 7, 16, 6, 9, "metal")
    crest(p, 1, 15, 6, 7, 6, 2, "metal")


def finial(p: Parts) -> None:
    p.block(8, 0, 8, 7, 2, 7, "trim").block(8, 2, 8, 3, 5, 3, "metal").round(8, 7, 8, 5, 3, "gold").block(8, 10, 8, 1.2, 4, 1.2, "metal")
    crest(p, 4, 12, 11, 7.2, 5, 1.6, "metal")


# ---------- функціональні ----------

def chest(p: Parts) -> None:
    """Корпус і кришка на завісі: анімація lidopen піднімає кришку."""
    for x in (2.8, 13.2):
        for z in (4.8, 11.2):
            leg(p, x, z, 2.4)
    p.box(1.5, 2.4, 3.5, 14.5, 9, 12.5, "wood").box(3.5, 3.4, 12.4, 12.5, 8, 12.9, "carved", fit=("south",))
    for x in (1.2, 13.6):
        p.box(x, 2.4, 3.2, x + 1.2, 9, 12.8, "metal")
    lid = Parts(p.c)
    lid.box(1.3, 9, 3.3, 14.7, 11.6, 12.7, "wood").box(7, 9, 12.6, 9, 11, 13.2, "gold")
    for x in (1.1, 13.7):
        lid.box(x, 9, 3.1, x + 1.2, 11.8, 12.9, "metal")
    crest(lid, 3.5, 12.5, 11.6, 6.5, 2.6, 2, "metal")
    _hinge(p, lid, "lid", (8, 9, 3.5), {"rx": -75})


def cabinet(p: Parts) -> None:
    for x in (2.4, 13.6):
        for z in (6, 13):
            leg(p, x, z, 2.5)
    p.box(1, 2.5, 4, 15, 3.5, 15, "plinth").box(1, 3.5, 4, 15, 14.5, 5, "panel").box(1, 3.5, 5, 2, 14.5, 14, "wood").box(14, 3.5, 5, 15, 14.5, 14, "wood")
    p.box(2, 8.5, 5, 14, 9, 13.5, "planks").box(0.6, 14.5, 3.6, 15.4, 15.8, 15.2, "trim")
    crest(p, 2, 14, 15.8, 12.4, 4.5, 1.8)
    lid = Parts(p.c)
    lid.box(2, 3.5, 13.6, 14, 14.5, 14.6, "carved", fit=("south",)).block(11.5, 8, 15, 1, 2, 1, "gold")
    _hinge(p, lid, "door", (2, 9, 14), {"ry": -100})


def cask(p: Parts) -> None:
    p.box(2, 0, 3, 4, 3, 13, "wood").box(12, 0, 3, 14, 3, 13, "wood")
    for x1, x2, d in ((1.5, 4, 9), (4, 12, 10.6), (12, 14.5, 9)):
        p.box(x1, 8 - d / 2, 8 - d / 2, x2, 8 + d / 2, 8 + d / 2, "planks").box(x1, 8 - d * 0.707 / 2 - 1, 8 - d * 0.707 / 2 - 1, x2, 8 + d * 0.707 / 2 + 1, 8 + d * 0.707 / 2 + 1, "planks", rx=45)
    for x in (3, 12):
        p.box(x, 2.6, 2.6, x + 1, 13.4, 13.4, "metal", rx=0).box(x + 0.01, 2.6, 2.6, x + 0.99, 13.4, 13.4, "metal", rx=45)
    p.box(14.5, 4.5, 7.3, 16, 5.8, 8.7, "gold").box(14.4, 6.8, 6, 14.9, 10, 10, "crest", fit=("east",))
    crest(p, 4, 12, 13.3, 7, 3, 2)


def _hinge(p: Parts, moving: Parts, name: str, origin: tuple, turn: dict) -> None:
    group = p.shape.pivot(name, origin)
    for element in moving.shape.elements:
        element["name"] = f"{name}_{element['name']}"
        group.elements.append(element)
    p.shape.animate("lidopen", 8, {0: {name: {key: 0 for key in turn}}, 7: {name: turn}}, loop=False)
    p.shape.animations[-1]["onActivityStopped"] = "Rewind"


def bed_head(p: Parts) -> None:
    """Ліжко лежить уздовж X: ця половина з узголів'ям на боці x=0."""
    for z in (2, 14):
        leg(p, 2, z, 5)
    p.box(0, 4, 1, 16, 6.5, 15, "wood").box(1.5, 6.5, 1.5, 16, 8.5, 14.5, "straw").box(2.5, 8.5, 3, 6.5, 10.2, 13, "crest").box(7.5, 8.4, 1.3, 16, 9.2, 14.7, "blanket")
    back = Parts(p.c)
    back.box(1.5, 6.5, 0, 14.5, 13, 1.8, "carved")
    crest(back, 1.5, 14.5, 13, 0, 4, 1.8)
    for element in back.shape.elements:
        # Спинку змодельовано вздовж X, а стоїть вона поперек ліжка.
        element["name"] = "back_" + element["name"]
        _quarter(element)
        p.shape.elements.append(element)


def bed_feet(p: Parts) -> None:
    for z in (2, 14):
        leg(p, 14, z, 5)
    p.box(0, 4, 1, 16, 6.5, 15, "wood").box(0, 6.5, 1.5, 14.5, 8.5, 14.5, "straw").box(0, 8.4, 1.3, 14.6, 9.2, 14.7, "blanket")
    p.box(14.5, 6.5, 1, 16, 10, 15, "wood").box(14.4, 9.6, 1, 16, 10.6, 15, "metal")


def _quarter(element: dict) -> None:
    """Повертає деталь на чверть навколо вертикалі блока: вісь X стає віссю Z."""
    (x1, y1, z1), (x2, y2, z2) = element["from"], element["to"]
    element["from"], element["to"] = [z1, y1, x1], [z2, y2, x2]
    if "rotationOrigin" in element:
        x, y, z = element["rotationOrigin"]
        element["rotationOrigin"] = [z, y, x]
    rx, rz = element.pop("rotationX", 0), element.pop("rotationZ", 0)
    if rz:
        element["rotationX"] = -rz
    if rx:
        element["rotationZ"] = -rx


def hearth(p: Parts) -> None:
    p.box(0, 0, 0, 16, 2, 16, "plinth").box(0, 2, 0, 3, 11, 9, "hearth").box(13, 2, 0, 16, 11, 9, "hearth").box(3, 2, 0, 13, 11, 2, "hearth")
    p.box(0, 11, 0, 16, 13, 10, "trim").box(4, 13, 0, 12, 16, 7, "hearth")
    p.box(4, 2, 3, 12, 3.2, 7, "wood", ry=12).box(5, 2, 4, 11, 3, 8, "wood", ry=-20).box(4.5, 2, 2.5, 11.5, 2.6, 8.5, "coals", glow=160)
    for x, h in ((6, 5), (8, 7), (10, 4.5)):
        p.box(x - 1, 2.8, 4.5, x + 1, 2.8 + h, 5.5, "fire", ry=30, glow=255)
    crest(p, 2, 14, 13, 8, 4, 2, "metal")


def chandelier(p: Parts) -> None:
    for y in range(9, 16, 2):
        p.box(7.4, y, 7.7, 8.6, y + 2.2, 8.3, "iron", ry=90 if y % 4 == 1 else 0)
    p.round(8, 7, 8, 4, 2, "metal")
    arms = {"empire": 6, "dwarfs": 4, "chaos": 8, "kislev": 5, "skaven": 3, "orcs": 5, "vampire": 7, "wood_elves": 6, "southern": 8, "bretonnia": 6, "norsca": 4}[p.c.id]
    for i in range(arms):
        a = math.tau * i / arms
        x, z = 8 + math.cos(a) * 6, 8 + math.sin(a) * 6
        p.box(8, 7.4, 7.6, 14, 8.2, 8.4, "metal", ry=-math.degrees(a), origin=(8, 7.8, 8))
        p.block(x, 7, z, 2.2, 0.8, 2.2, "gold").block(x, 7.8, z, 0.9, 3, 0.9, "bone").block(x, 10.8, z, 0.8, 1.6, 0.8, "fire", glow=255)
    crest(p, 5, 11, 2.5, 7, 4.5, 2, "metal")


def wall_lamp(p: Parts) -> None:
    p.box(5, 4, 0, 11, 13, 1, "carved").box(7.4, 11, 1, 8.6, 12.2, 9, "metal").box(7.5, 5.5, 1, 8.5, 6.5, 9, "metal", rx=-38, origin=(8, 6, 1))
    p.block(8, 10.2, 8, 0.6, 1, 0.6, "iron").block(8, 4.5, 8, 5, 1, 5, "metal").block(8, 5.5, 8, 3.6, 4.2, 3.6, "glow", glow=220).block(8, 9.7, 8, 5, 0.8, 5, "metal")
    for x, z in ((6, 6), (10, 6), (6, 10), (10, 10)):
        p.block(x, 5.5, z, 0.6, 4.2, 0.6, "iron")
    crest(p, 5.5, 10.5, 13, 0, 3.2, 1.4, "metal")


# ---------- меблі ----------

def table(p: Parts) -> None:
    for x in (2.5, 13.5):
        for z in (2.5, 13.5):
            leg(p, x, z, 10)
    p.box(0, 10, 0, 16, 12, 16, "planks").box(0.4, 9, 0.4, 15.6, 10, 1.6, "carved").box(0.4, 9, 14.4, 15.6, 10, 15.6, "carved")


def chair(p: Parts) -> None:
    for x in (4, 12):
        for z in (4, 12):
            leg(p, x, z, 7)
    p.box(2.8, 7, 2.8, 13.2, 8.6, 13.2, "planks").box(3.6, 8.6, 4, 12.4, 9.4, 12.4, "blanket")
    for x in (3.4, 12.6):
        p.block(x, 8.6, 3.6, 1.4, 9, 1.4, "wood")
    p.box(4, 11, 3, 12, 16, 4.2, "carved")
    crest(p, 3, 13, 16.5, 2.8, 4, 1.6)


def bench(p: Parts) -> None:
    for x in (2.5, 13.5):
        leg(p, x, 8, 6.5)
    p.box(0, 6.5, 4.5, 16, 8.5, 11.5, "planks").box(2, 3, 7.4, 14, 4, 8.6, "wood")
    crest(p, 1, 15, 8.5, 4.5, 2.2, 1.2)


def shelf(p: Parts) -> None:
    # Боковини полиці це високі стовпи в манері культури: саме вони й навершя відрізняють полиці здалеку.
    for x in (1.5, 14.5):
        leg(p, x, 4, 18)
    p.box(1.5, 3, 0, 14.5, 18, 1.2, "panel")
    for y in (3, 8, 13, 17.2):
        p.box(1.4, y, 1.2, 14.6, y + 0.8, 7, "planks")
    books = ("blanket", "crest", "hide", "rug", "tapestry")
    for row, y in enumerate((3.8, 8.8, 13.8)):
        x = 2.0
        for i in range(8):
            width = 1 + (i * 7 + row * 3 + len(p.c.id)) % 3 * 0.35
            if x + width > 14:
                break
            p.box(x, y, 1.6, x + width, y + 2.4 + (i * 5 + row) % 3 * 0.45, 5.4, books[(i + row * 2 + len(p.c.id)) % 5])
            x += width + 0.15
    crest(p, 2, 14, 18, 2, 4.5, 2)


def desk(p: Parts) -> None:
    for x in (2.4, 13.6):
        leg(p, x, 3.5, 10)
        p.box(x - 2, 0, 9, x + 2, 10, 14, "panel").box(x - 1.4, 5, 14, x + 1.4, 6, 14.6, "gold")
    p.box(0, 10, 1.5, 16, 11.6, 14.5, "planks").box(4, 11.6, 5, 9, 11.9, 12, "bone").block(11.5, 11.6, 6, 1.8, 2, 1.8, "iron")
    p.box(11.3, 12.5, 5.6, 11.7, 17, 6, "bone", rz=-20).box(1.2, 11.6, 2.4, 15, 15, 3.6, "carved")
    crest(p, 2, 14, 15, 2.4, 3, 1.2)


def throne(p: Parts) -> None:
    p.box(0.5, 0, 1, 15.5, 2, 15, "plinth")
    for x in (3, 13):
        for z in (6, 13):
            leg(p, x, z, 7, "trim")
    p.box(2, 7, 4.5, 14, 9, 14, "wall_carved").box(3.5, 9, 5, 12.5, 10, 13.5, "blanket")
    for x in (1, 13):
        p.box(x, 9, 4.5, x + 2, 12.5, 13, "wall_carved").block(x + 1, 12.5, 12.5, 2.6, 2, 2.6, "gold")
    p.box(2, 2, 2, 14, 24, 4.5, "wall_carved").box(4, 11, 4.5, 12, 21, 5, "crest", fit=("south",))
    crest(p, 1.5, 14.5, 24, 2, 7, 2.5, "metal")


def altar(p: Parts) -> None:
    p.box(0, 0, 2, 16, 2, 14, "plinth").box(2, 2, 4, 14, 9, 12, "wall_carved").box(0.5, 9, 3, 15.5, 11, 13, "trim")
    p.box(4, 11, 3, 12, 11.4, 13.1, "tapestry").box(4, 4, 13, 12, 11.2, 13.3, "tapestry", fit=("south",))
    for x in (2, 14):
        p.block(x, 11, 8, 1.6, 0.8, 1.6, "gold").block(x, 11.8, 8, 0.8, 3.4, 0.8, "bone").block(x, 15.2, 8, 0.7, 1.5, 0.7, "fire", glow=255)
    crest(p, 4, 12, 11.4, 4, 7, 2, "metal")


def statue(p: Parts) -> None:
    """Постать на постаменті; зброя, головний убір і постава свої в кожної культури."""
    p.box(2, 0, 2, 14, 3, 14, "plinth").box(3.5, 3, 3.5, 12.5, 6, 12.5, "trim")
    kind = p.c.id
    wide = {"dwarfs": 8, "orcs": 9, "chaos": 9, "skaven": 4.5, "wood_elves": 4.5, "bretonnia": 5}.get(kind, 6)
    tall = {"dwarfs": 8, "skaven": 9, "wood_elves": 14, "bretonnia": 13}.get(kind, 12)
    for side in (-1, 1):
        p.box(8 + side * wide * 0.22 - 0.9, 6, 7, 8 + side * wide * 0.22 + 0.9, 6 + tall * 0.4, 9, "wall")
    p.block(8, 6 + tall * 0.4, 8, wide, tall * 0.4, 4, "wall").block(8, 6 + tall * 0.8, 8, 3.4, 3.4, 3.4, "wall")
    p.box(8 - wide / 2 - 1.6, 6 + tall * 0.35, 7, 8 - wide / 2, 6 + tall * 0.78, 9, "wall", rz=-12)
    p.box(8 + wide / 2, 6 + tall * 0.45, 7, 8 + wide / 2 + 1.6, 6 + tall * 0.8, 9, "wall", rz=35)
    p.box(8 + wide / 2 + 1.5, 6, 7.4, 8 + wide / 2 + 2.7, 6 + tall * 1.25, 8.6, "metal")
    p.box(8 - wide / 2 - 3, 6 + tall * 0.3, 8.8, 8 - wide / 2 + 0.5, 6 + tall * 0.7, 9.8, "crest", fit=("south",))
    crest(p, 5.5, 10.5, 6 + tall * 0.8 + 3.4, 7.2, 3.2, 1.6, "metal")


def trophy(p: Parts) -> None:
    """Настінний трофей культури."""
    p.box(3, 2, 0, 13, 14, 1.2, "wood").box(4, 3, 1.2, 12, 13, 1.8, "tapestry")
    p.block(8, 5.5, 3.2, 5, 4.5, 3.4, "bone").block(8, 4, 3.8, 3, 1.8, 2.4, "bone").block(6.8, 7.4, 4.9, 1.2, 1.2, 0.4, "iron").block(9.2, 7.4, 4.9, 1.2, 1.2, 0.4, "iron")
    for turn in (38, -38):
        p.box(1.5, 7.6, 1.8, 14.5, 8.6, 2.6, "metal", rz=turn)
    crest(p, 4, 12, 10, 2, 5, 1.8, "metal")


def carpet(p: Parts) -> None:
    p.box(0, 0, 0, 16, 0.6, 16, "rug", fit=("up",))


def hanging(p: Parts) -> None:
    p.box(0.5, 14.5, 0, 15.5, 16, 1.4, "wood").box(2, 2, 0.2, 14, 14.5, 0.8, "tapestry", fit=("south", "north"))
    for x in (0.5, 15.5):
        p.block(x, 14, 0.9, 1.4, 2.6, 1.8, "gold")
    for i in range(3):
        bottom = 2 - arch_height(p.c, (i + 0.5) / 3) * 2
        p.box(2 + i * 2, bottom, 0.25, 4 + i * 2, 2, 0.75, "blanket").box(12 - i * 2, bottom, 0.25, 14 - i * 2, 2, 0.75, "blanket")


def tableware(p: Parts) -> None:
    """Накритий кут столу: стоїть на підлозі блока над стільницею."""
    p.round(5, 0, 6, 7, 0.6, "metal").round(5, 0.6, 6, 4.5, 0.5, "hide").block(5, 1, 6, 2.6, 1.4, 2, "straw")
    p.round(11, 0, 5, 3, 0.4, "gold").block(11, 0.4, 5, 0.8, 2.2, 0.8, "gold").round(11, 2.6, 5, 3, 2.4, "gold")
    p.round(10.5, 0, 11, 4.5, 5, "carved").block(13.2, 1, 11, 0.8, 3, 1.2, "wood").round(10.5, 5, 11, 3.4, 0.8, "metal")
    p.box(2, 0, 11.5, 7, 0.4, 12.3, "metal", ry=25).block(3, 0, 3, 1.2, 2.5, 1.2, "bone").block(3, 2.5, 3, 0.6, 1.2, 0.6, "fire", glow=255)
    crest(p, 8.5, 13.5, 5.8, 10.4, 2, 1.2, "gold")


# ---------- двері ----------

def door_leaf(p: Parts, width: int, height: int) -> None:
    """Полотно на всю висоту з поворотом біля лівого краю, як у ванільних дверей: анімація opened."""
    moving = Parts(p.c)
    full = width * 16
    moving.box(0, 0, 14, full, height * 16, 16, "door", fit=("north", "south"))
    for y in (3, height * 16 - 5):
        moving.box(0, y, 13.6, full * 0.75, y + 1.4, 16.4, "metal")
    moving.block(full - 2.6, 14, 16.6, 1.6, 3, 1.2, "gold").block(full - 2.6, 14, 13.4, 1.6, 3, 1.2, "gold")
    crest(moving, full / 2 - 4, full / 2 + 4, height * 16 - 12, 15.7, 5, 1, "metal")
    group = p.shape.pivot("origin", (1, 0, 15))
    group.elements.extend(moving.shape.elements)
    p.shape.animate("opened", 2, {0: {"origin": {"ry": 90}}}, loop=False)
    p.shape.animations[-1]["onActivityStopped"] = "Rewind"


def door(p: Parts) -> None:
    door_leaf(p, 1, 2)


def gate(p: Parts) -> None:
    door_leaf(p, 2, 3)


# ---------- власні деталі культур ----------

def _plinth(p: Parts, size: float = 12, height: float = 3) -> None:
    p.block(8, 0, 8, size, height, size, "plinth")


def _basin(p: Parts, wall: str) -> None:
    p.round(8, 0, 8, 15, 2, wall)
    for z in (1.5, 14.5):
        p.box(3, 2, z - 1, 13, 6, z + 1, wall)
        p.box(z - 1, 2, 3, z + 1, 6, 13, wall)
    p.box(3, 2, 3, 13, 4.6, 13, "water")


def fountain(p: Parts) -> None:
    _basin(p, "wall")
    p.round(8, 4, 8, 3.5, 9, "trim").round(8, 13, 8, 8, 1.4, "trim").round(8, 14.4, 8, 5.5, 0.6, "water")
    p.box(7.6, 5, 11.5, 8.4, 13.5, 12.3, "water").box(3.7, 5, 7.6, 4.5, 13.5, 8.4, "water")
    crest(p, 5, 11, 15, 7, 6, 2, "metal")


def basin(p: Parts) -> None:
    _basin(p, "white")
    p.round(8, 4, 8, 4, 5, "white").round(8, 9, 8, 10, 2, "white").round(8, 11, 8, 2, 5, "white").round(8, 16, 8, 5, 1.2, "white").box(7.5, 17, 7.5, 8.5, 20, 8.5, "water")


def comet(p: Parts) -> None:
    _plinth(p, 10)
    p.block(8, 3, 8, 4, 14, 4, "white").block(8, 18, 8, 7, 7, 7, "gold", ry=45).block(8, 19, 8, 5, 5, 8.5, "gold")
    for side in (-1, 1):
        p.box(8 + side * 3 - 0.9, 22, 7.2, 8 + side * 3 + 0.9, 33, 8.8, "gold", rz=side * -38, origin=(8, 21, 8))


def sign(p: Parts) -> None:
    p.box(7, 13, 0, 9, 15, 15, "iron").box(7.4, 7, 2, 8.6, 13, 3, "iron", rx=40).box(7.6, 10, 5, 8.4, 13, 6, "iron").box(7.6, 10, 12, 8.4, 13, 13, "iron")
    p.box(7.4, 1, 3.5, 8.6, 10, 14.5, "wood").box(6.9, 5.5, 6, 9.1, 7.5, 11, "metal").box(6.9, 2.5, 7.8, 9.1, 5.5, 9.2, "metal")


def standard(p: Parts) -> None:
    _plinth(p, 7, 2)
    p.block(8, 2, 8, 1.4, 27, 1.4, "wood").box(2, 25, 7.4, 14, 26.4, 8.6, "wood").box(3, 11, 8.2, 13, 25, 8.8, "crest", fit=("south", "north"))
    crest(p, 5, 11, 29, 7.2, 5, 1.6, "gold")


def tent(p: Parts) -> None:
    for x in (1, 15):
        for z in (1, 15):
            p.block(x, 0, z, 1, 13, 1, "wood")
    p.box(1, 1, 0.6, 15, 13, 1.2, "tapestry").box(0.6, 1, 1, 1.2, 13, 15, "tapestry").box(14.8, 1, 1, 15.4, 13, 15, "tapestry")
    for i, size in enumerate((18, 14, 10, 6, 2)):
        p.block(8, 13 + i * 2, 8, size, 2, size, "blanket" if i % 2 else "crest")
    p.block(8, 23, 8, 0.8, 5, 0.8, "gold").box(8.4, 25, 7.8, 12, 28, 8.2, "crest")


def barrier(p: Parts) -> None:
    for x in (1.5, 14.5):
        p.block(x, 0, 8, 2, 12, 2, "wood").block(x, 0, 8, 2, 2, 8, "wood").block(x, 12, 8, 2.6, 2.6, 2.6, "gold")
    p.box(0, 9, 7, 16, 11, 9, "planks")
    for i in range(6):
        p.box(i * 16 / 6, 3, 7.6, (i + 1) * 16 / 6, 9, 8.4, "crest" if i % 2 else "blanket", fit=("north", "south"))


def lady(p: Parts) -> None:
    p.round(8, 0, 8, 14, 2, "water").round(8, 1, 8, 9, 2, "white")
    for i, d in enumerate((7, 6, 5, 4)):
        p.round(8, 3 + i * 3, 8, d, 3, "white")
    p.block(8, 15, 8, 5, 4, 2.6, "white").block(8, 19, 8, 3, 3.4, 3, "white").block(8, 22.4, 8, 3.6, 0.8, 3.6, "gold")
    for side in (-1, 1):
        p.box(8 + side * 3.4 - 0.7, 16, 8.5, 8 + side * 3.4 + 0.7, 21, 10, "white", rz=side * -28)
    p.round(8, 20.5, 11.5, 3, 2.4, "gold").block(8, 19, 11.5, 0.8, 1.5, 0.8, "gold")


def mantel(p: Parts) -> None:
    p.box(0, 0, 0, 3.5, 13, 5, "white").box(12.5, 0, 0, 16, 13, 5, "white").box(0, 13, 0, 16, 16, 6, "trim").box(3.5, 0, 0, 12.5, 13, 1, "hearth")
    p.box(3.5, 0, 1, 12.5, 1, 7, "plinth").box(5, 1, 2, 11, 2.4, 4, "wood", ry=15).box(7, 2, 2.5, 9, 7, 3.5, "fire", glow=255)
    p.box(5, 16, 1, 11, 23, 2, "crest", fit=("south",))


def rune_column(p: Parts) -> None:
    p.block(8, 0, 8, 14, 3, 14, "plinth").block(8, 3, 8, 9, 22, 9, "wall_carved").block(8, 25, 8, 14, 3, 14, "plinth")
    for y in (7, 14, 20):
        p.block(8, y, 8, 10, 1.4, 10, "gold").block(8, y + 2, 12.6, 2, 3, 0.4, "glow", glow=200)


def forge(p: Parts) -> None:
    p.box(0, 0, 0, 16, 7, 16, "wall").box(1, 7, 1, 15, 8, 15, "metal").box(3, 8, 3, 13, 9.4, 13, "coals", glow=220)
    p.box(5, 9, 5, 11, 13, 11, "fire", ry=20, glow=255).box(0, 13, 0, 16, 16, 8, "metal").box(4, 16, 0, 12, 24, 6, "hearth").box(0, 8, 0, 16, 13, 1.5, "hearth")


def keg(p: Parts) -> None:
    p.box(1, 0, 2, 4, 4, 14, "plinth").box(12, 0, 2, 15, 4, 14, "plinth")
    for turn in (0, 45):
        p.box(0, 3.5, 3, 16, 17.5, 17 - 4, "planks", rx=turn, origin=(8, 10.5, 8))
        for x in (1, 7, 13.6):
            p.box(x, 3.2, 2.7, x + 1.4, 17.8, 13.3, "gold", rx=turn, origin=(8, 10.5, 8))
    p.box(15.9, 7, 5, 16.4, 14, 11, "crest", fit=("east",)).box(16, 5, 7.4, 18, 6.4, 8.6, "metal")


def relief(p: Parts) -> None:
    p.box(0, 0, 0, 16, 16, 2, "plinth").box(1.5, 1.5, 2, 14.5, 14.5, 3, "metal").box(5, 3, 3, 11, 8, 4.2, "gold").box(6, 8, 3, 10, 12, 4.8, "gold")
    p.box(4.5, 11.5, 3, 11.5, 13, 4.4, "gold").box(6, 5, 4.2, 10, 8, 5, "carved").box(2.5, 4, 3, 3.8, 12, 4, "gold").box(12.2, 4, 3, 13.5, 12, 4, "gold")


def stove(p: Parts) -> None:
    p.box(0, 0, 0, 16, 10, 13, "white").box(4.5, 2, 12.8, 11.5, 7, 13.4, "hearth").box(6, 2.5, 13.2, 10, 5, 13.8, "fire", glow=255)
    p.box(0, 10, 0, 16, 11.5, 14, "trim").box(1, 11.5, 0, 11, 17, 9, "white").box(11, 11.5, 0, 15, 26, 5, "white").box(1.5, 17, 0.5, 10.5, 18.4, 8.5, "blanket")


def onion(p: Parts) -> None:
    p.round(8, 0, 8, 10, 4, "white")
    for y, d, h in ((4, 13, 3), (7, 16, 5), (12, 14, 3), (15, 10, 3), (18, 6, 3), (21, 3, 3)):
        p.round(8, y, 8, d, h, "gold")
    p.block(8, 24, 8, 0.8, 5, 0.8, "gold").box(6.5, 26.5, 7.7, 9.5, 27.3, 8.3, "gold")


def ice(p: Parts) -> None:
    for x, z, h, w, lean in ((8, 8, 22, 4.5, 0), (4.5, 6, 13, 3, 16), (11.5, 9.5, 16, 3.2, -14), (7, 12, 9, 2.4, 9), (12, 4.5, 8, 2, -22)):
        p.box(x - w / 2, 0, z - w / 2, x + w / 2, h, z + w / 2, "ice", rz=lean, ry=35, glow=90)
    p.block(8, 0, 8, 12, 1.4, 12, "white")


def icon(p: Parts) -> None:
    p.box(2, 1, 0, 14, 17, 1.5, "gold").box(3.5, 2.5, 1.5, 12.5, 15.5, 2, "crest", fit=("south",))
    p.box(1, 17, 0, 15, 18.5, 3, "wood").box(6, 18.5, 0.5, 10, 21, 2, "gold").box(2, 0, 2, 4, 1, 4, "bone").box(2.6, 1, 2.6, 3.4, 3, 3.4, "fire", glow=255)


def gargoyle(p: Parts) -> None:
    p.box(4, 0, 0, 12, 4, 6, "plinth").block(8, 4, 5, 6, 6, 6, "wall").block(8, 9, 9, 5, 5, 5, "wall").block(8, 9, 12.4, 3, 2.4, 2, "wall")
    for side in (-1, 1):
        p.box(8 + side * 6.5 - 4, 8, 3, 8 + side * 6.5 + 4, 14, 4, "wall_carved", rz=side * 28)
        p.block(8 + side * 1.8, 13.5, 9, 1, 4, 1, "bone").block(8 + side * 1.2, 11.8, 11.6, 0.9, 0.9, 0.4, "glow", glow=220)
        p.block(8 + side * 2.6, 1, 7.5, 1.6, 4, 1.6, "wall")


def grave(p: Parts) -> None:
    p.box(2, 0, 5, 14, 2, 11, "plinth").box(3.5, 2, 6.5, 12.5, 15, 9.5, "wall_carved").block(8, 15, 8, 6, 2, 3, "wall").block(8, 17, 8, 2, 6, 2, "iron").box(5, 20, 7.4, 11, 21.4, 8.6, "iron")
    p.box(3, 0, 11, 13, 1.2, 16, "hide")


def coffin(p: Parts) -> None:
    p.box(4, 0, 0, 12, 1, 16, "plinth").box(3.5, 1, 1, 12.5, 6, 11, "wood").box(5, 1, 11, 11, 6, 16, "wood").box(3.2, 6, 0.8, 12.8, 7.6, 11.2, "carved")
    p.box(4.7, 6, 11, 11.3, 7.6, 16.2, "carved").box(7.2, 7.6, 2, 8.8, 8.2, 12, "gold").box(5.5, 7.6, 4, 10.5, 8.2, 5.6, "gold").box(4, 3, 8, 12, 4, 8.6, "iron")


def candelabra(p: Parts) -> None:
    p.block(8, 0, 8, 8, 1.4, 8, "iron").block(8, 1.4, 8, 1.4, 20, 1.4, "metal").box(2, 17, 7.4, 14, 18, 8.6, "metal").box(7.4, 14, 2, 8.6, 15, 14, "metal")
    for x, z, y in ((2.5, 8, 18), (13.5, 8, 18), (8, 2.5, 15), (8, 13.5, 15), (8, 8, 21.4)):
        p.block(x, y, z, 2, 0.6, 2, "gold").block(x, y + 0.6, z, 1, 3.4, 1, "bone").block(x, y + 4, z, 0.8, 1.6, 0.8, "fire", glow=255)


def living_column(p: Parts) -> None:
    for i, (turn, lean) in enumerate(((0, 7), (55, -7), (110, 6))):
        p.box(6 + i * 0.3, 0, 6.5, 9 + i * 0.3, 17, 9.5, "wood", ry=turn, rz=lean).box(6.4, 15, 6.4 + i * 0.3, 9.4, 32, 9.4 + i * 0.3, "wood", ry=turn, rz=-lean)
    for x, y, z, s in ((4, 12, 6, 4), (12, 22, 9, 5), (6, 29, 11, 6), (10, 31, 5, 7)):
        p.block(x, y, z, s, 2.4, s, "leaf", ry=25)


def shrine(p: Parts) -> None:
    _plinth(p, 14, 2)
    p.box(3, 2, 6, 13, 7, 10, "white").block(8, 7, 8, 5, 4, 4, "bone").block(8, 5.5, 9, 3, 2, 3, "bone")
    for side in (-1, 1):
        p.box(8 + side * 3.5 - 0.5, 10, 7.5, 8 + side * 3.5 + 0.5, 21, 8.5, "bone", rz=side * -32)
        p.box(8 + side * 6 - 0.4, 15, 7.6, 8 + side * 6 + 0.4, 20, 8.4, "bone", rz=side * -70)
        p.block(8 + side * 5.5, 2, 11.5, 1.6, 3, 1.6, "glow", glow=200)


def waystone(p: Parts) -> None:
    p.block(8, 0, 8, 12, 2, 10, "leaf")
    for y, w, h in ((2, 8, 9), (11, 7, 8), (19, 5.5, 6), (25, 3.5, 4)):
        p.block(8, y, 8, w, h, w * 0.55, "white")
    for y in (6, 13, 20):
        p.block(8, y, 8 + 2.4 - y * 0.02, 1.6, 4, 0.4, "glow", glow=230)


def spirit_lamp(p: Parts) -> None:
    p.block(8, 0, 8, 5, 1.2, 5, "wood").box(7.4, 1, 7.4, 8.6, 12, 8.6, "wood", rz=8).box(7.4, 11, 7.4, 8.6, 22, 8.6, "wood", rz=-10)
    p.box(8, 21, 7.5, 13, 22.2, 8.5, "wood", rz=-15).block(12.4, 16.5, 8, 4, 4.5, 4, "glow", glow=255).block(12.4, 21, 8, 2, 1.4, 2, "leaf").block(12.4, 15.5, 8, 2, 1, 2, "gold")


def amphora(p: Parts) -> None:
    for x, z, k in ((5, 6, 1), (11.5, 9, 0.8), (6, 12, 0.6)):
        p.round(x, 0, z, 3 * k, 2 * k, "roof").round(x, 2 * k, z, 7 * k, 7 * k, "roof").round(x, 9 * k, z, 4 * k, 2 * k, "roof")
        p.round(x, 11 * k, z, 2.6 * k, 3 * k, "roof").round(x, 14 * k, z, 3.8 * k, 1 * k, "gold")
        for side in (-1, 1):
            p.block(x + side * 2.6 * k, 10 * k, z, 0.8 * k, 4 * k, 0.8 * k, "roof")


def pergola(p: Parts) -> None:
    for x in (1.5, 14.5):
        for z in (1.5, 14.5):
            p.round(x, 0, z, 2.6, 28, "white")
    for z in (1.5, 8, 14.5):
        p.box(-1, 28, z - 0.8, 17, 29.4, z + 0.8, "wood")
    for x in (3, 8, 13):
        p.box(x - 0.7, 29.4, -1, x + 0.7, 30.6, 17, "wood")
    for x, z, h in ((4, 4, 3), (11, 6, 5), (6, 11, 4), (12, 12, 3)):
        p.block(x, 30.6, z, 5, 1.4, 5, "leaf", ry=30).block(x + 1, 28 - h, z, 1.6, h, 1.6, "tapestry")


def anchor(p: Parts) -> None:
    p.block(8, 0, 8, 12, 1.4, 6, "plinth").block(8, 1.4, 8, 2, 20, 2, "iron").box(3, 17, 7, 13, 18.6, 9, "wood").block(8, 21.4, 8, 5, 4, 1.4, "iron").block(8, 22.4, 8, 2.4, 2, 1.8, "hide")
    p.box(2, 2.6, 7, 14, 4.4, 9, "iron")
    for side in (-1, 1):
        p.box(8 + side * 6 - 1, 3, 7, 8 + side * 6 + 1, 10, 9, "iron", rz=side * -30).block(8 + side * 7.6, 9, 8, 2.8, 2.8, 1.4, "iron", rz=45)


def totem(p: Parts) -> None:
    p.block(8, 0, 8, 4, 30, 4, "wood")
    for y, w, mat in ((9, 10, "rug"), (20, 12, "carved")):
        p.block(8, y, 9, w, 8, 4, mat).block(8 - w * 0.22, y + 5, 11.2, 2, 1.6, 0.6, "glow", glow=220).block(8 + w * 0.22, y + 5, 11.2, 2, 1.6, 0.6, "glow", glow=220)
        p.box(8 - w * 0.3, y + 1, 11, 8 + w * 0.3, y + 2.6, 11.6, "bone")
    for side in (-1, 1):
        p.box(8 + side * 7 - 1, 24, 8, 8 + side * 7 + 1, 34, 10, "bone", rz=side * -40)


def drum(p: Parts) -> None:
    for x, z in ((3, 3), (13, 3), (3, 13), (13, 13)):
        p.box(x - 0.8, 0, z - 0.8, x + 0.8, 9, z + 0.8, "bone", rz=(8 - x) * 1.6)
    p.round(8, 4, 8, 14, 10, "planks").round(8, 14, 8, 15, 1.4, "iron").round(8, 15.4, 8, 13, 0.6, "hide").round(8, 3, 8, 15, 1.4, "iron")
    p.box(9, 16, 6, 10.4, 17.4, 15, "bone", ry=30).block(13, 16, 13, 2.8, 2.8, 2.8, "bone")


def cage(p: Parts) -> None:
    p.block(8, 0, 8, 15, 2, 15, "wood").block(8, 20, 8, 15, 2, 15, "wood")
    for i in range(4):
        d = 1.5 + i * 4.3
        for x, z in ((d, 1.5), (d, 14.5), (1.5, d), (14.5, d)):
            p.box(x - 0.6, 2, z - 0.6, x + 0.6, 20, z + 0.6, "iron", ry=20 * i)
    p.block(7, 2, 7, 5, 4, 5, "bone").block(11, 2, 10, 3, 3, 3, "bone").box(2, 2, 10, 10, 3.4, 11.4, "bone", ry=35)
    crest(p, 2, 14, 22, 7, 6, 2, "bone")


def palisade(p: Parts) -> None:
    for i, (h, lean, mat) in enumerate(((22, 5, "wood"), (17, -8, "bone"), (25, 2, "wood"), (15, 9, "bone"), (21, -4, "wood"))):
        x = 1.8 + i * 3.1
        p.box(x - 1.4, 0, 6.5, x + 1.4, h, 9.5, mat, rz=lean).block(x - h * math.sin(math.radians(lean)) * 0.5, h - 1, 8, 1.4, 4, 1.4, "bone", rz=lean)
    p.box(0, 8, 5.6, 16, 10, 6.6, "iron", rz=4).box(5.5, 10, 9.4, 10.5, 15, 10.6, "crest", fit=("south",))


def dragon_head(p: Parts) -> None:
    p.box(6, 0, 0, 10, 14, 4, "wood", rx=30).box(6.2, 9, 5, 9.8, 22, 8.6, "carved", rx=20).box(5, 20, 7, 11, 25, 17, "carved")
    p.box(5.6, 17.6, 9, 10.4, 19.6, 17, "carved", rx=14).box(6, 19.6, 13, 10, 20.2, 16.5, "blood")
    for side in (-1, 1):
        p.box(8 + side * 2 - 0.7, 24, 6, 8 + side * 2 + 0.7, 32, 8, "bone", rx=-35).block(8 + side * 3, 22.5, 12, 0.5, 1.4, 1.4, "glow", glow=220)
        p.block(8 + side * 1.6, 19.4, 16.4, 0.7, 1.4, 0.7, "bone")


def wall_shield(p: Parts) -> None:
    for turn in (0, 45, 22.5, 67.5):
        p.box(2.5, 2.5, 0.2, 13.5, 13.5, 1.6 + turn * 0.004, "crest" if turn == 0 else "wood", rz=turn, fit=("south",) if turn == 0 else ())
    p.block(8, 6, 2.4, 4, 4, 1.6, "metal").box(0, 0, 0.4, 16, 1.2, 1.4, "metal", rz=45, origin=(8, 8, 1))


def mammoth_skull(p: Parts) -> None:
    _plinth(p, 14, 2)
    p.block(8, 2, 6, 11, 10, 9, "bone").block(8, 2, 11.5, 5, 7, 3, "bone").block(8, 12, 6, 8, 3, 7, "bone")
    for side in (-1, 1):
        p.block(8 + side * 3, 7, 10.7, 2.4, 2.4, 0.6, "iron")
        p.box(8 + side * 4.5 - 1.2, 2, 10, 8 + side * 4.5 + 1.2, 5, 18, "bone", ry=side * 20)
        p.box(8 + side * 7 - 0.9, 3, 16, 8 + side * 7 + 0.9, 12, 18, "bone", rx=-20, rz=side * -14)


def runestone(p: Parts) -> None:
    p.box(2, 0, 4, 14, 2, 12, "plinth").box(3.5, 2, 6, 12.5, 20, 10, "wall", rz=3).box(4.5, 20, 6.4, 11, 25, 9.6, "wall", rz=7).box(6, 25, 6.8, 9.5, 27, 9.2, "wall", rz=12)
    p.box(5, 5, 10, 11, 17, 10.4, "carved", fit=("south",))
    for x, y in ((4.6, 4), (11.4, 9), (4.4, 15)):
        p.block(x, y, 10.2, 1, 3, 0.4, "glow", glow=150)


def pipes(p: Parts) -> None:
    for x, z, h in ((4, 4, 16), (11.5, 5, 11), (7, 11, 8)):
        p.round(x, 0, z, 4.4, h, "metal").round(x, h * 0.5, z, 5.4, 1.4, "iron")
        p.round(x, h, z, 5, 1.2, "iron")
    p.box(4, 12, 2.8, 17, 14.4, 5.2, "metal").box(7, 5, 11, 9.4, 7.4, 17, "metal").block(11.5, 12.2, 5, 2.4, 2, 2.4, "glow", glow=200)
    p.block(7, 9.2, 11, 3.4, 0.8, 3.4, "warp", glow=120)


def warpstone(p: Parts) -> None:
    p.box(1, 0, 2, 15, 3, 14, "plinth", ry=12)
    for x, z, h, w, lean in ((8, 8, 19, 4, 5), (4.5, 7, 11, 2.8, 24), (11.5, 9, 13, 3, -20), (9, 4.5, 8, 2.2, -8), (6, 12, 7, 2, 14)):
        p.box(x - w / 2, 2, z - w / 2, x + w / 2, h, z + w / 2, "warp", rz=lean, ry=45, glow=160)


def retort(p: Parts) -> None:
    for x in (2, 14):
        for z in (5, 11):
            p.block(x, 0, z, 1.2, 8, 1.2, "iron")
    p.box(1, 8, 4, 15, 9.4, 12, "wood").round(6, 9.4, 8, 7, 5, "glass").round(6, 9.4, 8, 5.8, 3, "warp").round(6, 14.4, 8, 2.4, 3, "glass")
    p.box(6, 16, 7.4, 13, 17.2, 8.6, "metal", rz=-18).round(12.5, 9.4, 8, 3.6, 4, "glow").block(6, 6.5, 8, 2, 1.5, 2, "fire", glow=255)


def scaffold(p: Parts) -> None:
    for x, z, lean in ((1.5, 1.5, 4), (14.5, 2, -3), (2, 14, -5), (14, 14.5, 6)):
        p.box(x - 0.9, 0, z - 0.9, x + 0.9, 24, z + 0.9, "wood", rz=lean)
    p.box(0, 11, 0, 16, 12.4, 16, "planks", rz=5).box(0, 23, 1, 12, 24.4, 15, "planks", rz=-4)
    p.box(1, 3, 1, 2, 22, 2, "wood", rx=28, origin=(1.5, 12, 8)).box(13.8, 0, 14.8, 14.6, 30, 15.6, "iron", rz=22)


def monolith(p: Parts) -> None:
    p.block(8, 0, 8, 14, 3, 12, "plinth").block(8, 3, 8, 9, 22, 6, "wall_carved", rz=4).block(8, 25, 8, 6, 5, 4, "wall", rz=9)
    for i, mat in enumerate(("blood", "warp", "ice", "gold")):
        p.block(8, 6 + i * 5, 11.3, 2.6, 2.6, 0.5, mat, glow=180)
    crest(p, 4, 12, 29, 7, 7, 2, "iron")


def brazier(p: Parts) -> None:
    for x, z in ((3, 3), (13, 3), (3, 13), (13, 13)):
        p.box(x - 0.7, 0, z - 0.7, x + 0.7, 12, z + 0.7, "iron", rz=(8 - x) * 2.4, rx=(z - 8) * 2.4)
    p.round(8, 10, 8, 9, 2, "iron").round(8, 12, 8, 13, 2.4, "iron").round(8, 14.4, 8, 11, 1, "coals").box(5, 15, 5, 11, 22, 11, "fire", ry=25, glow=255)
    for i in range(4):
        a = i * math.pi / 2
        p.box(8 + math.cos(a) * 6.4 - 0.6, 13, 8 + math.sin(a) * 6.4 - 0.6, 8 + math.cos(a) * 6.4 + 0.6, 20, 8 + math.sin(a) * 6.4 + 0.6, "bone")


def chains(p: Parts) -> None:
    for x, z, n in ((4, 6, 9), (12, 10, 7), (8, 13, 5)):
        for i in range(n):
            p.box(x - 1.2, 16 - (i + 1) * 1.7, z - 0.3, x + 1.2, 16 - i * 1.7 + 0.4, z + 0.3, "iron", ry=90 * (i % 2))
        p.block(x, 16 - n * 1.7 - 2.5, z, 2.4, 2.6, 2.4, "bone" if n > 6 else "iron")
    p.box(1, 16, 5, 15, 17, 7, "iron")


def broken_altar(p: Parts) -> None:
    p.box(0, 0, 2, 16, 2, 14, "plinth").box(2, 2, 4, 7, 8, 12, "wall_carved", rz=-4).box(9, 2, 4, 14, 6, 12, "wall_carved", rz=9)
    p.box(0.5, 7, 3, 8, 9, 13, "trim", rz=-8).box(9, 4, 6, 16, 6, 14, "trim", rz=28).box(6, 2, 13, 10, 3, 16, "gold", ry=30)
    p.box(3, 9.4, 6, 6, 9.8, 10, "blood").box(6.5, 2, 6, 9.5, 2.4, 11, "blood").block(3, 9, 5, 2, 3, 2, "bone")
