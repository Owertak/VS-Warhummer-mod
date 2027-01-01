#!/usr/bin/env python3
"""Процедурний генератор 3D-моделей мода у форматі Vintage Story JSON Shape.

Кожна модель складена з окремих кубоїдів. Довжини задано в одиницях моделі: 16 одиниць = 1 блок.
Зброя лежить уздовж осі X, руків'я біля x = 0..3, z = 8, тож підходить до точки кріплення руки гравця.
Клинки пласкі в площині XZ, вогнепальна зброя стоїть вертикально: +Y це верх ствола.
Настінні блоки прикріплені до площини z = 0, тобто до північної стіни.
Держави розрізняє геометрія, а кольори приходять із текстур, які робить generate_textures.py.
"""
import json
import math
import sys
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
OUTPUT = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "shapes"
DOMAIN = "wholdworld"
TEXTURE_SPAN = 16  # textureWidth і textureHeight
FACES = {"north": (0, 1), "east": (2, 1), "south": (0, 1), "west": (2, 1), "up": (0, 2), "down": (0, 2)}
# Матеріали з волокном або шліфуванням уздовж X: на вертикальних гранях їх треба повернути.
OCTAGON_SIDE = math.tan(math.pi / 8)  # сторона правильного восьмикутника відносно його ширини
GRAINED = ("wood", "accent", "steel", "iron", "silver", "lead")

Point = tuple[float, float, float]


class Shape:
    """Збирає елементи моделі та сам рахує UV за розміром кожної грані."""

    def __init__(self, **textures: str):
        self.textures = {code: f"{DOMAIN}:{path}" for code, path in textures.items()}
        self.elements: list[dict] = []
        self.animations: list[dict] = []

    def box(self, name: str, start: Point, end: Point, texture: str, *, rx: float = 0, ry: float = 0, rz: float = 0,
            origin: Point | None = None, fit: tuple[str, ...] = (), glow: int = 0) -> "Shape":
        """Кубоїд. fit перелічує грані, на які текстуру розтягнуто повністю (герби, пергамент)."""
        if texture not in self.textures:
            raise ValueError(f"{name}: немає текстури {texture}")
        if any(low >= high for low, high in zip(start, end)):
            raise ValueError(f"{name}: порожній кубоїд {start} {end}")
        size = [high - low for low, high in zip(start, end)]
        element = {"name": name, "from": rounded(start), "to": rounded(end)}
        if rx or ry or rz:
            center = tuple((low + high) / 2 for low, high in zip(start, end))
            element["rotationOrigin"] = rounded(origin or center)
            element |= {f"rotation{axis}": round(angle, 2) for axis, angle in (("X", rx), ("Y", ry), ("Z", rz)) if angle}
        element["faces"] = {side: self.face(name, side, size[u], size[v], texture, side in fit, glow)
                            for side, (u, v) in FACES.items()}
        self.elements.append(element)
        return self

    def face(self, name: str, side: str, width: float, height: float, texture: str, fit: bool, glow: int) -> dict:
        face: dict = {"texture": f"#{texture}"}
        if fit:
            face["uv"] = [0, 0, TEXTURE_SPAN, TEXTURE_SPAN]
        else:
            turned = texture in GRAINED and height > width
            u, v = (height, width) if turned else (width, height)
            u, v = max(0.1, min(TEXTURE_SPAN, u)), max(0.1, min(TEXTURE_SPAN, v))
            # Зсув за назвою елемента, щоб сусідні деталі не повторювали той самий шматок текстури.
            seed = zlib.crc32(f"{name}/{side}".encode())
            left = seed % 97 / 96 * (TEXTURE_SPAN - u)
            top = seed // 97 % 89 / 88 * (TEXTURE_SPAN - v)
            face["uv"] = rounded((left, top, left + u, top + v))
            if turned:
                face["rotation"] = 90
        if glow:
            face["glow"] = glow
        return face

    def bar(self, name: str, center: Point, length: float, thick: float, texture: str) -> "Shape":
        """Восьмигранний брус уздовж X із чотирьох пластин, кожна повернута на 45 градусів."""
        x, y, z = center
        wide, narrow = thick / 2, thick / 2 * OCTAGON_SIDE
        for turn in range(4):
            nudge = turn * 0.004  # торці пластин не мерехтять один крізь одного
            self.box(f"{name}_{turn}", (x - nudge, y - narrow, z - wide), (x + length + nudge, y + narrow, z + wide),
                     texture, rx=turn * 45)
        return self

    def disc(self, name: str, center: Point, diameter: float, height: float, texture: str, fit: tuple[str, ...] = ()) -> "Shape":
        """Восьмигранний диск у площині XZ, складений так само."""
        x, y, z = center
        wide, narrow = diameter / 2, diameter / 2 * OCTAGON_SIDE
        for turn in range(4):
            nudge = turn * 0.004
            self.box(f"{name}_{turn}", (x - wide, y, z - narrow), (x + wide, y + height - nudge, z + narrow),
                     texture, ry=turn * 45, fit=fit)
        return self

    def pivot(self, name: str, origin: Point, rz: float = 0) -> "Shape":
        """Рухома частина: її деталі мають звичайні координати моделі, а код гри повертає всю групу навколо origin."""
        group = Shape()
        group.textures = self.textures
        element = {"name": name, "from": [0, 0, 0], "to": [0, 0, 0], "rotationOrigin": rounded(origin)}
        if rz:
            element["rotationZ"] = rz
        self.elements.append(element | {"faces": {}, "children": group.elements})
        return group

    def animate(self, code: str, frames: int, keys: dict[int, dict[str, dict]], *, loop: bool = True) -> "Shape":
        """Рух для рушія гри, 30 кадрів на секунду. keys: кадр -> {назва частини: {"ry": кут, "y": зсув}}.

        Оберти лежать на найкоротшому шляху, тому коло з чвертей крутиться без ривка на стику.
        """
        def pose(part: dict) -> dict:
            out = {}
            if any(key in part for key in ("rx", "ry", "rz")):
                out |= {f"rotation{axis}": float(part.get(f"r{axis.lower()}", 0)) for axis in "XYZ"} | {f"rotShortestDistance{axis}": True for axis in "XYZ"}
            if any(key in part for key in "xyz"):
                out |= {f"offset{axis}": float(part.get(axis.lower(), 0)) for axis in "XYZ"}
            return out
        self.animations.append({
            "name": code, "code": code, "quantityframes": frames, "onActivityStopped": "Stop", "onAnimationEnd": "Repeat" if loop else "Hold",
            "keyframes": [{"frame": frame, "elements": {name: pose(part) for name, part in parts.items()}} for frame, parts in keys.items()]})
        return self

    def every(self):
        """Усі елементи разом із вкладеними."""
        def walk(elements):
            for element in elements:
                yield element
                yield from walk(element.get("children", []))
        return walk(self.elements)

    def build(self) -> dict:
        names = [element["name"] for element in self.every()]
        if len(names) != len(set(names)):
            raise ValueError("назви елементів повторюються")
        return {
            "editor": {"allAngles": True, "entityTextureMode": False},
            "textureWidth": TEXTURE_SPAN,
            "textureHeight": TEXTURE_SPAN,
            "textures": self.textures,
            "elements": self.elements,
        } | ({"animations": self.animations} if self.animations else {})


def rounded(values) -> list[float]:
    return [round(value, 3) for value in values]


def state(folder: str, **extra: str) -> dict[str, str]:
    """Текстури держави плюс потрібні спільні матеріали."""
    own = {code: f"state/{folder}/{code}" for code in ("wood", "accent", "primary", "secondary", "inlay", "banner")}
    return own | extra


def only_used(shape: Shape) -> Shape:
    used = {face["texture"][1:] for element in shape.every() for face in element["faces"].values()}
    shape.textures = {code: path for code, path in shape.textures.items() if code in used}
    return shape


# --- Вогнепальна зброя ---------------------------------------------------------------------------

def flintlock(shape: Shape, x: float, y: float, z: float, scale: float = 1) -> None:
    """Кремінний замок на правому боці: полиця, курок із кременем, кресало."""
    def part(name, start, end, texture, **turn):
        move = lambda p: (x + p[0] * scale, y + p[1] * scale, z + p[2] * scale)
        shape.box(name, move(start), move(end), texture, **turn)

    part("lock_plate", (0, -1.1, 0), (3.8, 0.3, 0.3), "iron")
    part("lock_pan", (2.5, 0.1, 0.1), (3.7, 0.45, 1.0), "accent")
    part("hammer_neck", (0.6, -0.2, 0.3), (1.1, 1.9, 0.75), "iron", rz=18)
    part("hammer_jaw_low", (0.3, 1.5, 0.25), (1.8, 1.8, 0.85), "iron")
    part("hammer_jaw_high", (0.3, 2.15, 0.25), (1.7, 2.4, 0.85), "iron")
    part("hammer_screw", (0.7, 2.4, 0.4), (1.0, 2.95, 0.7), "accent")
    part("hammer_flint", (1.0, 1.8, 0.3), (2.3, 2.15, 0.8), "flint")
    part("frizzen", (3.2, 0.4, 0.2), (3.5, 2.0, 0.95), "steel", rz=-14)
    part("frizzen_spring", (3.6, -0.5, 0.05), (4.9, -0.25, 0.35), "iron", rz=-8)


def trigger(shape: Shape, x: float, y: float) -> None:
    shape.box("trigger", (x + 1.2, y - 1.0, 7.85), (x + 1.5, y, 8.15), "iron", rz=12)
    shape.box("guard_front", (x + 3.0, y - 1.3, 7.7), (x + 3.3, y, 8.3), "accent")
    shape.box("guard_bow", (x, y - 1.5, 7.7), (x + 3.3, y - 1.25, 8.3), "accent")
    shape.box("guard_rear", (x - 0.2, y - 1.4, 7.7), (x + 0.1, y, 8.3), "accent", rz=-14)


def nuln_handgun() -> Shape:
    """Довга рушниця: латунний восьмигранний ствол з обручами, темне важке ложе, шомпол."""
    s = Shape(**state("nuln", iron="material/iron", steel="material/steel", flint="material/flint", bore="material/powder"))
    s.box("butt", (-9, -2.2, 7.2), (-3.4, 1.0, 8.8), "wood", rz=3)
    s.box("butt_comb", (-8.6, 0.8, 7.45), (-4.2, 1.5, 8.55), "wood", rz=5)
    s.box("butt_plate", (-9.5, -2.2, 7.1), (-9, 1.3, 8.9), "accent", rz=3)
    s.box("wrist", (-3.8, -0.9, 7.35), (3.2, 0.9, 8.65), "wood", rz=7)
    s.box("forestock", (2.8, -0.1, 7.1), (19.5, 1.5, 8.9), "wood")
    s.box("stock_nose", (19.5, 0, 7.2), (20.4, 1.5, 8.8), "accent")
    s.bar("barrel", (4, 2.3, 8), 22.4, 1.4, "accent")
    s.bar("breech", (3.6, 2.3, 8), 4.6, 1.85, "accent")
    s.bar("muzzle", (25.6, 2.3, 8), 1.4, 1.85, "accent")
    s.box("bore", (26.95, 1.9, 7.6), (27.05, 2.7, 8.4), "bore")
    for index, x in enumerate((10.2, 14.4, 18.4)):
        s.box(f"band_{index}", (x, -0.25, 6.95), (x + 0.7, 3.2, 9.05), "iron")
    s.box("ramrod", (9, -0.75, 7.75), (26.2, -0.3, 8.25), "secondary")
    s.box("ramrod_tip", (25.6, -0.85, 7.65), (26.8, -0.2, 8.35), "accent")
    s.box("ramrod_pipe", (21.5, -0.95, 7.55), (22.6, 1.5, 8.45), "accent")
    s.box("sight_front", (24.6, 3.0, 7.85), (25.2, 3.6, 8.15), "iron")
    s.box("sight_rear", (8.4, 3.0, 7.5), (8.8, 3.6, 8.5), "iron")
    # Шестерня Нульна на прикладі з обох боків.
    for side, z in (("left", 7.05), ("right", 8.75)):
        for turn in (0, 30, 60):
            s.box(f"cog_{side}_{turn}", (-7.2, -1.5, z), (-5.2, 0.5, z + 0.2), "accent", rz=turn)
        s.box(f"cog_hub_{side}", (-6.6, -0.9, z - 0.1), (-5.8, -0.1, z + 0.3), "iron")
    flintlock(s, 3.6, 1.6, 8.85)
    trigger(s, 0.6, -0.2)
    return s


def reikland_flintlock_pistol() -> Shape:
    """Кавалерійський пістоль: короткий ствол, вигнуте руків'я з яблуком, червоно-біла інкрустація."""
    s = Shape(**state("reikland", iron="material/iron", steel="material/steel", flint="material/flint", bore="material/powder"))
    s.box("grip_upper", (0.6, -0.7, 7.3), (3.6, 1.2, 8.7), "wood", rz=24)
    s.box("grip_middle", (-1.2, -2.2, 7.35), (1.5, -0.4, 8.65), "wood", rz=46)
    s.box("grip_lower", (-1.9, -4.0, 7.45), (0.2, -2.3, 8.55), "wood", rz=66)
    s.box("pommel_ring", (-2.0, -4.5, 7.3), (-0.4, -4.0, 8.7), "accent", rz=-14)
    for turn in (0, 45):
        s.box(f"pommel_{turn}", (-2.2, -5.7, 7.1), (-0.4, -4.3, 8.9), "accent", ry=turn)
    s.box("stock", (3.0, 0.2, 7.2), (11.4, 1.5, 8.8), "wood")
    s.box("stock_nose", (11.4, 0.4, 7.4), (12.2, 1.5, 8.6), "accent")
    s.bar("barrel", (3.6, 2.1, 8), 10.6, 1.05, "steel")
    s.bar("breech", (3.4, 2.1, 8), 2.6, 1.35, "steel")
    s.bar("muzzle", (13.6, 2.1, 8), 0.9, 1.4, "accent")
    s.box("bore", (14.45, 1.8, 7.7), (14.55, 2.4, 8.3), "bore")
    for side, z in (("left", 7.08), ("right", 8.72)):
        s.box(f"inlay_{side}", (7.8 if side == "right" else 3.6, 0.5, z), (11.0, 1.2, z + 0.2), "inlay")
    s.box("barrel_band", (9.6, 0.1, 7.1), (10.1, 2.8, 8.9), "accent")
    s.box("ramrod", (6.2, -0.25, 7.8), (13.4, 0.15, 8.2), "wood")
    s.box("ramrod_tip", (13.0, -0.35, 7.7), (13.7, 0.25, 8.3), "accent")
    s.box("sight", (13.0, 2.6, 7.9), (13.4, 3.0, 8.1), "accent")
    flintlock(s, 3.4, 1.4, 8.8, 0.85)
    trigger(s, 2.8, 0.3)
    return s


# --- Холодна зброя -------------------------------------------------------------------------------

def blade_run(s: Shape, name: str, steps: list[tuple[float, float, float]], texture: str, edge: str, y: float = 1) -> None:
    """Прямий клинок зі сходинок (x1, x2, ширина): товстий хребет і тонше лезо."""
    for index, (start, end, width) in enumerate(steps):
        s.box(f"{name}_edge_{index}", (start, y - 0.12, 8 - width / 2), (end, y + 0.12, 8 + width / 2), edge)
        s.box(f"{name}_spine_{index}", (start, y - 0.25, 8 - width / 3.4), (end - 0.1, y + 0.25, 8 + width / 3.4), texture)


def reikland_greatsword() -> Shape:
    """Дворучний меч великих мечників: довге руків'я, широка гарда, рікасо з парируючими виступами."""
    s = Shape(**state("reikland", steel="material/steel", silver="material/silver", leather="material/leather"))
    s.box("grip", (-6, 0.4, 7.4), (3, 1.6, 8.6), "leather")
    for index, x in enumerate((-5.6, -1.8, 2.2)):
        s.box(f"grip_ring_{index}", (x, 0.25, 7.25), (x + 0.5, 1.75, 8.75), "accent")
    # Яблуко-комета: зірка й два хвости.
    s.box("comet_core", (-8.4, 0.2, 7.0), (-6.4, 1.8, 9.0), "accent", ry=45)
    s.box("comet_star", (-8.5, 0.45, 7.1), (-6.7, 1.55, 8.9), "silver")
    for side, sign in (("left", -1), ("right", 1)):
        z = 8 + sign * 0.8
        s.box(f"comet_tail_{side}", (-11.4, 0.7, z - 0.35), (-8, 1.3, z + 0.35), "accent", ry=sign * 16, origin=(-8, 1, z))
    s.box("guard_block", (3, 0, 6.9), (4.6, 2, 9.1), "accent")
    for side, sign in (("left", -1), ("right", 1)):
        low, high = sorted((8 + sign * 1.1, 8 + sign * 6.4))
        s.box(f"guard_{side}", (3.3, 0.5, low), (4.3, 1.5, high), "accent", ry=sign * 7, origin=(3.8, 1, 8))
        end = 8 + sign * 6.7
        s.box(f"guard_scroll_{side}", (3.6, 0.35, end - 0.75), (5.1, 1.65, end + 0.75), "accent", ry=45)
        ring = 8 + sign * 2.6
        s.box(f"guard_ring_{side}", (4.4, 0.8, ring - 1.2), (5.0, 1.2, ring + 1.2), "accent", ry=-sign * 24)
    s.box("ricasso", (4.6, 0.65, 7.2), (9.4, 1.35, 8.8), "steel")
    s.box("ricasso_wrap", (5.4, 0.55, 7.1), (8.4, 1.45, 8.9), "inlay")
    for side, sign in (("left", -1), ("right", 1)):
        low, high = sorted((8 + sign * 0.8, 8 + sign * 3.1))
        s.box(f"lug_{side}", (9.0, 0.75, low), (10.2, 1.25, high), "steel", ry=-sign * 26, origin=(9.6, 1, 8 + sign * 0.8))
    blade_run(s, "blade", [(9.4, 21, 2.5), (21, 26, 2.2), (26, 28.4, 1.7), (28.4, 29.8, 1.0), (29.8, 30.6, 0.5)],
              "steel", "silver")
    s.box("fuller", (10, 0.72, 7.75), (22, 1.28, 8.25), "accent")
    return s


def middenland_ulric_axe() -> Shape:
    """Сокира Ульріка: важке несиметричне лезо з бородою, шип на обусі, вовча гарда з хутром."""
    s = Shape(**state("middenland", steel="material/steel", iron="material/iron", leather="material/leather"))
    y = 0.75
    s.box("haft", (-3, y - 0.55, 7.4), (18.6, y + 0.55, 8.6), "wood")
    s.box("haft_wrap", (-1, y - 0.68, 7.28), (4.4, y + 0.68, 8.72), "leather")
    s.box("haft_cap", (-3.8, y - 0.8, 7.2), (-2.6, y + 0.8, 8.8), "accent")
    s.box("socket", (12.4, y - 0.95, 6.9), (17.6, y + 0.95, 9.1), "iron")
    s.box("cheek", (12.6, y - 0.5, 4.6), (17.2, y + 0.5, 7.0), "steel")
    s.box("blade_body", (10.8, y - 0.36, 2.2), (18.4, y + 0.36, 4.7), "steel")
    s.box("blade_edge", (9.6, y - 0.2, 0.6), (19.6, y + 0.2, 2.3), "accent")
    s.box("blade_beard", (7.2, y - 0.2, 0.8), (10.6, y + 0.2, 2.9), "accent", ry=-20, origin=(10.6, y, 1.6))
    s.box("blade_beard_tip", (6.0, y - 0.14, 1.5), (8.2, y + 0.14, 2.8), "accent", ry=-40)
    s.box("blade_horn", (19.2, y - 0.18, 0.7), (21.2, y + 0.18, 1.9), "accent", ry=24, origin=(19.2, y, 1.3))
    s.box("back_block", (13.6, y - 0.6, 9.0), (16.4, y + 0.6, 10.4), "iron")
    for index, (z, half) in enumerate(((10.4, 0.95), (11.8, 0.65), (13.1, 0.35))):
        s.box(f"back_spike_{index}", (15 - half, y - half * 0.55, z), (15 + half, y + half * 0.55, z + 1.4), "steel")
    # Вовча голова дивиться в бік леза, за нею комір із хутра.
    s.box("wolf_head", (9.2, y - 1.1, 6.6), (12.2, y + 1.1, 9.2), "accent")
    s.box("wolf_snout", (9.7, y - 0.65, 4.9), (11.5, y + 0.5, 6.7), "accent")
    s.box("wolf_nose", (10.2, y + 0.2, 4.7), (11.0, y + 0.65, 5.3), "iron")
    for side, x in (("low", 9.2), ("high", 11.4)):
        s.box(f"wolf_ear_{side}", (x, y + 0.9, 7.6), (x + 0.8, y + 2.1, 8.6), "accent", rx=-18)
        s.box(f"wolf_fang_{side}", (x + 0.45, y - 1.0, 5.1), (x + 0.75, y - 0.55, 5.5), "secondary")
    s.box("pelt_collar", (7.4, y - 1.15, 6.7), (9.3, y + 1.15, 9.3), "secondary")
    s.box("pelt_strip_long", (6.6, y - 1.3, 9.0), (8.4, y + 0.4, 12.2), "secondary", ry=14)
    s.box("pelt_strip_short", (8.4, y - 1.2, 9.0), (9.6, y + 0.2, 11.0), "primary", ry=-8)
    return s


def witchhunter_silver_rapier() -> Shape:
    """Рапіра мисливця на відьом: тонкий срібний клинок, плетена гарда, печатка чистоти."""
    s = Shape(**state("reikland", silver="material/silver", iron="material/iron", leather="material/leather",
                      parchment="material/parchment", wax="material/wax"))
    s.box("grip", (-0.6, 0.45, 7.5), (3, 1.55, 8.5), "leather")
    s.box("grip_wire", (0.9, 0.38, 7.43), (1.3, 1.62, 8.57), "silver")
    for turn in (0, 45):
        s.box(f"pommel_{turn}", (-2.2, 0.3, 7.3), (-0.6, 1.7, 8.7), "iron", ry=turn)
    s.box("guard_block", (3, 0.3, 7.2), (4, 1.7, 8.8), "iron")
    s.box("quillon_near", (3.2, 0.75, 4.0), (3.7, 1.25, 7.3), "iron", ry=10, origin=(3.4, 1, 7.3))
    s.box("quillon_far", (3.2, 0.75, 8.7), (3.7, 1.25, 12.0), "iron", ry=10, origin=(3.4, 1, 8.7))
    # Дужка захищає пальці з боку -Z і спускається до яблука.
    s.box("knuckle_front", (1.4, 0.8, 5.3), (3.6, 1.2, 5.7), "iron", ry=-24)
    s.box("knuckle_bow", (-0.9, 0.8, 4.9), (1.8, 1.2, 5.3), "iron", ry=10)
    s.box("knuckle_rear", (-1.9, 0.8, 5.1), (-1.5, 1.2, 7.6), "iron", ry=-18)
    # Плетені кільця обіймають рікасо з чотирьох боків.
    for name, y1, y2, z1, z2 in (("top", 1.9, 2.2, 6.4, 9.6), ("bottom", -0.2, 0.1, 6.4, 9.6)):
        s.box(f"sweep_{name}", (4.6, y1, z1), (5.0, y2, z2), "iron", ry=24)
    for name, z, turn in (("near", 6.1, -22), ("far", 9.6, 22)):
        s.box(f"sweep_{name}", (3.8, 0.8, z), (6.6, 1.2, z + 0.35), "iron", ry=turn)
        s.box(f"sweep_{name}_post", (4.6, 0, z), (5.0, 2.0, z + 0.35), "iron")
    s.box("ricasso", (4, 0.7, 7.45), (6.4, 1.3, 8.55), "silver")
    blade_run(s, "blade", [(6.4, 18, 0.95), (18, 25, 0.75), (25, 28.4, 0.5), (28.4, 29.6, 0.26)], "silver", "silver")
    s.box("seal_wax", (3.1, 0.2, 10.4), (4.1, 0.7, 11.4), "wax")
    s.box("seal_strip", (1.0, 0.35, 10.6), (3.4, 0.45, 11.2), "parchment", ry=12)
    return s


def sylvania_vampire_blade() -> Shape:
    """Клинок фон Карштайнів: вигнуте готичне лезо з шипами, гарда з кажанячих крил, кривавий камінь."""
    s = Shape(**state("sylvania", steel="material/steel", iron="material/iron", leather="material/leather", gem="material/gem"))
    s.box("grip", (-1, 0.45, 7.45), (3, 1.55, 8.55), "wood")
    for index, x in enumerate((-0.6, 0.8, 2.2)):
        s.box(f"grip_wrap_{index}", (x, 0.35, 7.35), (x + 0.45, 1.65, 8.65), "secondary")
    s.box("pommel", (-2.4, 0.3, 7.3), (-1, 1.7, 8.7), "accent", ry=45)
    for side, sign in (("left", -1), ("right", 1)):
        z = 8 + sign * 0.8
        s.box(f"pommel_claw_{side}", (-4.0, 0.8, z - 0.2), (-2.0, 1.2, z + 0.2), "accent", ry=-sign * 20)
    s.box("guard_block", (3, 0.1, 6.8), (4.8, 1.9, 9.2), "iron")
    s.box("guard_gem", (3.4, -0.1, 7.5), (4.4, 2.1, 8.5), "gem", ry=45)
    # Крила: три пальці з кожного боку та перетинка між ними.
    for side, sign in (("left", -1), ("right", 1)):
        for index, (reach, turn) in enumerate(((5.8, -6), (5.0, 20), (3.8, 46))):
            low, high = sorted((8 + sign * 0.9, 8 + sign * (0.9 + reach)))
            s.box(f"wing_{side}_{index}", (3.55, 0.75, low), (4.05, 1.25, high), "accent",
                  ry=sign * turn, origin=(3.8, 1, 8 + sign * 0.9))
        low, high = sorted((8 + sign * 1.0, 8 + sign * 4.6))
        s.box(f"wing_{side}_web", (3.2, 0.9, low), (4.8, 1.1, high), "primary", ry=sign * 16, origin=(3.8, 1, 8 + sign))
        tip = 8 + sign * 6.9
        s.box(f"wing_{side}_spike", (2.3, 0.8, tip - 0.2), (4.0, 1.2, tip + 0.2), "accent", ry=sign * 30)
    # Клинок з дев'яти ланок, кожна повернута трохи більше за попередню.
    x, z, angle, length = 4.8, 8.0, 0.0, 2.5
    for index in range(9):
        width = (2.1, 1.9, 1.75, 1.75, 1.85, 1.8, 1.5, 1.05, 0.5)[index]
        pivot = (x, 1, z)
        s.box(f"blade_edge_{index}", (x - 0.15, 0.88, z - width / 2), (x + length, 1.12, z + width / 2), "accent",
              ry=angle, origin=pivot)
        s.box(f"blade_spine_{index}", (x - 0.1, 0.74, z - width / 4), (x + length - 0.1, 1.26, z + width / 4),
              "secondary" if index < 6 else "steel", ry=angle, origin=pivot)
        if index in (1, 3, 5):
            s.box(f"blade_thorn_{index}", (x + 0.8, 0.86, z + width / 2 - 0.3), (x + 1.3, 1.14, z + width / 2 + 1.0),
                  "accent", ry=angle, origin=pivot)
        radians = math.radians(angle)
        x += length * math.cos(radians)
        z -= length * math.sin(radians)
        angle += (0, -4, -6, -3, 4, 8, 10, 10, 0)[index]
    return s


# --- Порох, кулі, монети -------------------------------------------------------------------------

def blackpowder() -> Shape:
    """Шкіряний капшук, із розкритої горловини видно порох."""
    s = Shape(leather="material/leather", powder="material/powder", cord="material/paper")
    s.disc("bag_base", (8, 0, 8), 6.4, 2.2, "leather")
    s.disc("bag_body", (8, 2.0, 8), 5.4, 2.0, "leather")
    s.disc("bag_neck", (8, 3.9, 8), 2.8, 0.7, "cord")
    s.disc("bag_mouth", (8, 4.6, 8), 3.8, 0.8, "leather")
    s.disc("powder_fill", (8, 5.0, 8), 3.0, 0.65, "powder")
    s.box("cord_end", (10.4, 1.6, 7.7), (10.8, 4.2, 8.1), "cord", rz=16)
    s.box("powder_spill", (4.0, 0, 9.6), (6.2, 0.35, 11.4), "powder", ry=24)
    return s


def ball(s: Shape, name: str, center: Point, size: float, texture: str) -> None:
    x, y, z = center
    half = size / 2
    s.disc(name, (x, y - half * 0.7, z), size, size * 0.7, texture)
    core = half * 0.68
    s.box(f"{name}_core", (x - core, y - half, z - core), (x + core, y + half, z + core), texture)


def lead_shot() -> Shape:
    s = Shape(lead="material/lead")
    for index, center in enumerate(((6.4, 1.2, 7.0), (9.2, 1.2, 6.8), (7.9, 1.2, 9.4), (7.8, 3.0, 7.8), (11, 1.2, 9.6))):
        ball(s, f"ball_{index}", center, 2.4, "lead")
    return s


def paper_cartridge() -> Shape:
    """Паперова гільза: скручений хвіст з одного боку, куля з іншого, перев'язана ниткою."""
    s = Shape(paper="material/paper", lead="material/lead", cord="material/leather")
    s.bar("tube", (4, 1.3, 8), 7, 2.0, "paper")
    s.box("twist_inner", (2.6, 0.8, 7.3), (4.1, 1.8, 8.7), "paper", rx=20)
    s.box("twist_tail", (1.0, 1.0, 6.9), (2.8, 1.5, 9.1), "paper", rx=35)
    s.bar("shot", (10.9, 1.3, 8), 1.2, 1.5, "lead")
    for index, x in enumerate((4.3, 9.4)):
        s.bar(f"cord_{index}", (x, 1.3, 8), 0.4, 2.2, "cord")
    return s


def silvered_ingot() -> Shape:
    """Злиток заліза, вкритий сріблом: знизу видно темний метал."""
    s = Shape(silver="material/silver", iron="material/iron")
    s.box("base", (3, 0, 5.6), (13, 0.7, 10.4), "iron")
    s.box("body", (3.2, 0.7, 5.8), (12.8, 1.7, 10.2), "silver")
    s.box("top", (3.7, 1.7, 6.3), (12.3, 2.5, 9.7), "silver")
    s.box("stamp", (6.8, 2.5, 7.1), (9.2, 2.62, 8.9), "iron", ry=45)
    return s


def coins(face: str, count: int) -> Shape:
    """Монета лицем догори й маленька стопка поруч."""
    s = Shape(coin=f"item/{face}")
    s.disc("rim", (8, 0, 8), 5.6, 0.5, "coin")
    s.box("face", (5.9, 0.02, 5.9), (10.1, 0.62, 10.1), "coin", fit=("up", "down"))
    for index in range(count):
        shift = (index % 2) * 0.35
        s.disc(f"stack_{index}", (12.2 + shift, index * 0.52, 10.6 - shift), 3.6, 0.5, "coin")
    return s


def blackpowder_shot() -> Shape:
    """Куля в польоті зі світлим слідом позаду."""
    s = Shape(lead="material/lead", ember="material/ember")
    ball(s, "ball", (8, 0.8, 8), 1.0, "lead")
    s.box("tracer_hot", (4.6, 0.6, 7.8), (7.6, 1.0, 8.2), "ember", glow=200)
    s.box("tracer_tail", (0.5, 0.7, 7.9), (4.6, 0.9, 8.1), "ember", glow=120)
    return s


# --- Блоки ---------------------------------------------------------------------------------------

def contract_board() -> Shape:
    """Дошка контрактів заввишки два блоки: стовпи, дощате поле, дашок із ґонту, грамоти з печатками."""
    s = Shape(**state("reikland", dark="state/nuln/wood", iron="material/iron", parchment="material/parchment",
                      wax="material/wax"))
    for side, x in (("left", 0.8), ("right", 13.4)):
        s.box(f"post_{side}", (x, 0, 7), (x + 1.8, 28, 8.8), "dark")
        s.box(f"post_foot_{side}", (x - 0.4, 0, 4.4), (x + 2.2, 1.2, 11.4), "dark")
        s.box(f"post_brace_{side}", (x + 0.4, 0.8, 8.4), (x + 1.4, 6.4, 9.4), "dark", rx=-32, origin=(x, 0.8, 9))
    for index, y in enumerate((9, 12.4, 15.8, 19.2)):
        s.box(f"plank_{index}", (0.4 + index % 2 * 0.3, y, 6.6), (15.4 + index % 2 * 0.2, y + 3.25, 7.4), "wood")
    s.box("frame_bottom", (0.2, 8.2, 6.3), (15.8, 9.1, 7.7), "dark")
    s.box("frame_top", (0.2, 22.4, 6.3), (15.8, 23.4, 7.7), "dark")
    s.box("shelf", (1.6, 7.2, 4.6), (14.4, 7.8, 7.4), "wood")
    notes = ((2.0, 16.4, 6.2, 21.8, 4), (6.9, 17.4, 10.4, 21.9, -5), (11.0, 15.6, 14.0, 20.6, 3),
             (2.6, 10.2, 5.8, 14.9, -6), (6.6, 9.7, 11.6, 16.2, 2), (12.1, 9.9, 14.4, 13.4, -3))
    for index, (x1, y1, x2, y2, turn) in enumerate(notes):
        z = 6.42 - index % 3 * 0.05
        s.box(f"parchment_{index}", (x1, y1, z), (x2, y2, z + 0.1), "parchment", rz=turn, fit=("north", "south"))
        s.box(f"nail_{index}", ((x1 + x2) / 2 - 0.2, y2 - 0.7, z - 0.25), ((x1 + x2) / 2 + 0.2, y2 - 0.3, z + 0.1), "iron")
        if index != 2:
            s.box(f"seal_{index}", (x2 - 1.4, y1 + 0.3, z - 0.2), (x2 - 0.4, y1 + 1.3, z), "wax", rz=45)
    # Дашок: два схили по три ряди ґонту, гребінь і фронтони.
    for side, sign in (("front", -1), ("back", 1)):
        for row in range(3):
            near, far = 7.2 + sign * (row * 1.9 - 0.2), 7.2 + sign * (row * 1.9 + 2.3)
            low, high = sorted((near, far))
            top = 30.4 - row * 1.35
            s.box(f"shingle_{side}_{row}", (-1.4, top - 0.7, low), (17.4, top, high), "primary" if row % 2 else "dark",
                  rx=sign * 34)
    s.box("ridge", (-1.8, 30.1, 6.6), (17.8, 31.1, 7.8), "wood")
    for side, x in (("left", 0.9), ("right", 14.1)):
        s.box(f"gable_{side}", (x, 26.6, 5.2), (x + 1.0, 27.6, 9.2), "dark")
        s.box(f"gable_post_{side}", (x, 27.4, 6.4), (x + 1.0, 30.2, 8.0), "dark")
    s.box("crest", (7.1, 24.0, 5.9), (8.9, 25.8, 6.5), "accent", rz=45)
    s.box("crest_board", (5.6, 23.4, 6.4), (10.4, 26.8, 7.2), "secondary")
    return s


def tavern_sign(folder: str) -> Shape:
    """Кована консоль від стіни й вивіска на ланцюгах. Силует вивіски в кожної держави свій."""
    s = Shape(**state(folder, iron="material/iron", foam="material/paper"))
    s.box("wall_plate", (6.8, 4, 0), (9.2, 15, 0.6), "iron")
    for index, y in enumerate((5, 13.6)):
        s.box(f"wall_bolt_{index}", (7.5, y, 0.5), (8.5, y + 0.8, 1.0), "accent")
    s.box("arm", (7.5, 12.8, 0.5), (8.5, 13.7, 14.4), "iron")
    s.box("arm_tip", (7.3, 12.6, 14.2), (8.7, 13.9, 15.6), "accent", rx=45)
    s.box("brace", (7.65, 8.8, 0.4), (8.35, 9.5, 6.6), "iron", rx=-42, origin=(8, 9.1, 0.6))
    s.box("scroll_upper", (7.7, 13.6, 2.6), (8.3, 14.1, 6.4), "iron", rx=-22)
    s.box("scroll_curl", (7.7, 14.5, 6.0), (8.3, 15.6, 7.1), "iron", rx=45)
    for index, z in enumerate((4.6, 12.0)):
        for link in range(2):
            low = 11.2 + link * 0.85
            wide = 0.28 if link % 2 else 0.12
            s.box(f"chain_{index}_{link}", (8 - wide, low, z - 0.4 + wide), (8 + wide, low + 0.95, z + 0.4 - wide), "iron")

    if folder == "reikland":  # геральдичний щит, що звужується донизу
        for index, (y1, y2, inset) in enumerate(((6.0, 11.2, 0), (3.6, 6.0, 0.7), (2.0, 3.6, 1.9), (0.9, 2.0, 3.2))):
            s.box(f"board_{index}", (7.6, y1, 3.6 + inset), (8.4, y2, 13.0 - inset), "primary")
        s.box("trim_top", (7.4, 10.8, 3.4), (8.6, 11.5, 13.2), "accent")
        s.box("stripe", (7.5, 2.6, 5.2), (8.5, 10.8, 6.0), "secondary")
        s.box("stripe_far", (7.5, 2.6, 10.6), (8.5, 10.8, 11.4), "secondary")
    elif folder == "nuln":  # шестерня: восьмикутник із зубцями
        for turn in range(4):
            s.box(f"board_{turn}", (7.6 - turn * 0.01, 4.45, 4.8), (8.4 + turn * 0.01, 7.35, 11.8), "primary", rx=turn * 45)
        for tooth in range(8):
            s.box(f"tooth_{tooth}", (7.5, 9.5, 7.6), (8.5, 11.0, 9.0), "accent", rx=tooth * 45, origin=(8, 5.9, 8.3))
    else:  # груба дошка з вовчими вухами й бахромою хутра
        s.box("board", (7.5, 3.4, 3.4), (8.5, 9.6, 13.2), "wood")
        for side, z, turn in (("near", 4.0, 14), ("far", 10.4, -14)):
            s.box(f"ear_{side}", (7.55, 9.0, z), (8.45, 11.9, z + 2.2), "wood", rx=turn)
        for index in range(5):
            s.box(f"pelt_{index}", (7.4, 2.0 - index % 2 * 0.8, 3.6 + index * 1.9), (8.6, 3.7, 5.3 + index * 1.9), "secondary")

    # Кухоль з піною, опуклий з обох боків вивіски.
    for side, x1, x2 in (("east", 8.4, 9.1), ("west", 6.9, 7.6)):
        s.box(f"mug_{side}", (x1, 4.4, 6.9), (x2, 8.0, 9.6), "accent")
        s.box(f"mug_foam_{side}", (x1 - 0.05, 7.8, 6.7), (x2 + 0.05, 8.9, 9.8), "foam")
        s.box(f"mug_hoop_{side}", (x1 - 0.06, 5.4, 6.8), (x2 + 0.06, 5.9, 9.7), "iron")
        s.box(f"mug_handle_{side}", (x1 + 0.15, 5.0, 9.6), (x2 - 0.15, 7.4, 10.7), "accent")
    return s


def cloth_strip(s: Shape, name: str, x1: float, x2: float, top: float, bottom: float, z: float, texture: str,
                fit: bool = False) -> None:
    s.box(name, (x1, bottom, z), (x2, top, z + 0.35), texture, fit=("north", "south") if fit else ())


def banner_cloth(s: Shape, folder: str, top: float, z: float) -> None:
    """Полотнище: крій і навершя в кожної держави свої. top це висота поперечини."""
    s.box("crossbar", (0.6, top, z - 0.3), (15.4, top + 0.9, z + 0.6), "wood")
    if folder == "reikland":  # ластівчин хвіст і двохвоста комета
        cloth_strip(s, "field", 2, 14, top + 0.2, top - 15, z, "banner", fit=True)
        for side, x in (("left", 2), ("right", 9)):
            cloth_strip(s, f"tail_{side}", x, x + 5, top - 15, top - 19, z, "primary" if side == "left" else "secondary")
            cloth_strip(s, f"tail_{side}_tip", x + (0 if side == "left" else 2.4), x + (2.6 if side == "left" else 5),
                        top - 19, top - 21.5, z, "primary" if side == "left" else "secondary")
        s.box("comet", (6.9, top + 1.6, z - 0.4), (9.1, top + 3.8, z + 0.7), "accent", rz=45)
        for side, sign in (("left", -1), ("right", 1)):
            s.box(f"comet_tail_{side}", (7.7, top + 0.4, z - 0.1), (8.3, top + 2.6, z + 0.4), "accent",
                  rz=sign * 24, origin=(8, top + 2.6, z))
    elif folder == "nuln":  # прямий штандарт із латунною бахромою та шестернею
        cloth_strip(s, "field", 2, 14, top + 0.2, top - 16, z, "banner", fit=True)
        s.box("weight_bar", (1.6, top - 16.8, z - 0.3), (14.4, top - 15.9, z + 0.6), "accent")
        for index in range(6):
            s.box(f"fringe_{index}", (2.1 + index * 2, top - 18.6, z - 0.1), (3.5 + index * 2, top - 16.8, z + 0.4), "accent")
        for turn in (0, 30, 60):
            s.box(f"cog_{turn}", (6.4, top + 0.9, z - 0.3), (9.6, top + 4.1, z + 0.6), "accent", rz=turn)
        s.box("cog_hub", (7.3, top + 1.8, z - 0.6), (8.7, top + 3.2, z + 0.9), "iron")
    elif folder == "middenland":  # клиновидне полотнище й вовча шкура на поперечині
        cloth_strip(s, "field", 2, 14, top + 0.2, top - 13, z, "banner", fit=True)
        for index, (inset, drop) in enumerate(((1.4, 13), (2.9, 15.4), (4.4, 17.8))):
            cloth_strip(s, f"wedge_{index}", 2 + inset, 14 - inset, top - drop, top - drop - 2.4, z, "primary")
        for index in range(5):
            s.box(f"pelt_{index}", (1.2 + index * 2.8, top - 1.6 - index % 2 * 0.9, z - 0.5),
                  (3.8 + index * 2.8, top + 1.2, z + 0.8), "secondary")
        s.box("wolf_skull", (6.6, top + 0.8, z - 0.9), (9.4, top + 3.2, z + 0.9), "accent")
        s.box("wolf_snout", (7.2, top + 0.5, z - 2.4), (8.8, top + 1.9, z - 0.8), "accent")
        for side, x in (("left", 6.6), ("right", 8.5)):
            s.box(f"wolf_ear_{side}", (x, top + 3.0, z - 0.2), (x + 0.9, top + 4.4, z + 0.5), "accent")
    else:  # подерті язики тканини, поперечина з крилами кажана
        cloth_strip(s, "field", 2.4, 13.6, top + 0.2, top - 13, z, "banner", fit=True)
        for index, (x, width, drop) in enumerate(((2.4, 1.9, 7.4), (4.6, 1.5, 3.6), (6.4, 2.2, 9.2), (9.0, 1.4, 4.8), (10.9, 2.7, 6.6))):
            cloth_strip(s, f"rag_{index}", x, x + width, top - 13, top - 13 - drop, z, "secondary" if index % 2 else "primary")
        for side, sign in (("left", -1), ("right", 1)):
            for index, (reach, turn) in enumerate(((7.6, 22), (6.0, 44))):
                low, high = sorted((8 + sign * 0.8, 8 + sign * reach))
                s.box(f"wing_{side}_{index}", (low, top + 1.2, z), (high, top + 1.8, z + 0.4), "accent",
                      rz=sign * turn, origin=(8, top + 1.2, z))
            s.box(f"barb_{side}", (8 + sign * 7.6 - 0.3, top - 1.6, z - 0.1), (8 + sign * 7.6 + 0.3, top + 1.6, z + 0.4), "accent")
        s.box("bat_head", (7.2, top + 0.8, z - 0.5), (8.8, top + 2.6, z + 0.8), "accent", rz=45)


def heraldic_banner(folder: str, placement: str) -> Shape:
    s = Shape(**state(folder, iron="material/iron"))
    if placement == "wall":
        for side, x in (("left", 3), ("right", 11.8)):
            s.box(f"bracket_{side}", (x, 11.9, 0), (x + 1.2, 12.8, 1.1), "iron")
        banner_cloth(s, folder, 12, 0.9)
    else:
        s.box("pole", (7.4, 0, 8.4), (8.6, 29.5, 9.6), "wood")
        for turn in (0, 45):
            s.box(f"foot_{turn}", (4.6, 0, 5.6), (11.4, 0.9, 12.4), "wood", ry=turn)
        s.box("pole_ring", (7.1, 5, 8.1), (8.9, 5.8, 9.9), "accent")
        banner_cloth(s, folder, 26, 7.7)
    return s


def imperial_lantern(placement: str) -> Shape:
    """Восьмигранний ліхтар з латунними ребрами, дахом-короною та теплим вогником."""
    s = Shape(**state("reikland", iron="material/iron", ember="material/ember"))
    base, axis = {"ground": (0, 8), "ceiling": (3.2, 8), "wall": (3.0, 6.4)}[placement]
    s.disc("base", (8, base, axis), 6.4, 0.9, "iron")
    s.disc("base_rim", (8, base + 0.9, axis), 5.4, 0.5, "accent")
    s.box("candle", (7.2, base + 1.3, axis - 0.8), (8.8, base + 3.6, axis + 0.8), "secondary")
    s.box("flame", (7.5, base + 3.6, axis - 0.5), (8.5, base + 5.6, axis + 0.5), "ember", ry=45, glow=255)
    for index, (dx, dz) in enumerate(((-2.4, -2.4), (2.0, -2.4), (-2.4, 2.0), (2.0, 2.0))):
        s.box(f"rib_{index}", (8 + dx, base + 1.3, axis + dz), (8.4 + dx, base + 7.0, axis + dz + 0.4), "accent")
    for name, low, high in (("north", (-2.0, -2.35), (2.0, -2.2)), ("south", (-2.0, 2.2), (2.0, 2.35))):
        s.box(f"grid_{name}", (8 + low[0], base + 4.0, axis + low[1]), (8 + high[0], base + 4.3, axis + high[1]), "iron")
    for name, x in (("west", -2.35), ("east", 2.2)):
        s.box(f"grid_{name}", (8 + x, base + 4.0, axis - 2.0), (8.15 + x, base + 4.3, axis + 2.0), "iron")
    s.disc("roof_rim", (8, base + 7.0, axis), 6.2, 0.6, "accent")
    s.disc("roof_low", (8, base + 7.6, axis), 4.8, 0.9, "iron")
    s.disc("roof_high", (8, base + 8.5, axis), 3.0, 0.9, "iron")
    s.box("roof_comet", (7.4, base + 9.4, axis - 0.6), (8.6, base + 10.4, axis + 0.6), "accent", ry=45)
    top = base + 10.4
    if placement == "ground":
        s.box("handle", (6.6, top, axis - 0.2), (9.4, top + 0.4, axis + 0.2), "iron")
    elif placement == "ceiling":
        s.box("chain", (7.8, top, axis - 0.35), (8.2, 16, axis + 0.35), "iron")
        s.disc("ceiling_plate", (8, 15.4, axis), 3.0, 0.6, "iron")
    else:
        s.box("arm", (7.6, top, 0.4), (8.4, top + 0.7, axis + 0.5), "iron")
        s.box("arm_brace", (7.75, top - 3.2, 0.3), (8.25, top - 2.7, 4.2), "iron", rx=-40, origin=(8, top - 3, 0.4))
        s.box("wall_plate", (6.9, top - 4.4, 0), (9.1, top + 1.6, 0.5), "iron")
    return s


def shapes() -> dict[str, Shape]:
    result = {
        "item/weapon/nuln_handgun": nuln_handgun(),
        "item/weapon/reikland_flintlock_pistol": reikland_flintlock_pistol(),
        "item/weapon/reikland_greatsword": reikland_greatsword(),
        "item/weapon/middenland_ulric_axe": middenland_ulric_axe(),
        "item/weapon/witchhunter_silver_rapier": witchhunter_silver_rapier(),
        "item/weapon/sylvania_vampire_blade": sylvania_vampire_blade(),
        "item/resource/blackpowder": blackpowder(),
        "item/resource/lead_shot": lead_shot(),
        "item/resource/paper_cartridge": paper_cartridge(),
        "item/resource/silvered_ingot": silvered_ingot(),
        "item/coin/gold_crown": coins("gold_crown", 4),
        "item/coin/silver_shilling": coins("silver_shilling", 2),
        "entity/blackpowder_shot": blackpowder_shot(),
        "block/contract_board": contract_board(),
    }
    for folder in ("reikland", "nuln", "middenland"):
        result[f"block/tavern_sign/{folder}"] = tavern_sign(folder)
    for folder in ("reikland", "nuln", "middenland", "sylvania"):
        for placement in ("wall", "standing"):
            result[f"block/heraldic_banner/{folder}-{placement}"] = heraldic_banner(folder, placement)
    for placement in ("ground", "ceiling", "wall"):
        result[f"block/imperial_lantern/{placement}"] = imperial_lantern(placement)

    from arsenal_shapes import arsenal  # тут, бо арсенал сам бере Shape із цього файлу
    result |= arsenal()
    return result


def main() -> int:
    import settlement_blocks  # тут, бо цей модуль сам бере звідси Shape
    from culture import pack

    culture = pack.shapes()

    generated = shapes() | settlement_blocks.shapes() | culture
    for name, shape in generated.items():
        target = OUTPUT / f"{name}.json"
        target.parent.mkdir(parents=True, exist_ok=True)
        text = json.dumps(only_used(shape).build(), ensure_ascii=False, separators=(",", ":"))
        # Один елемент на рядок: файл компактний, а git показує, яка саме деталь змінилася.
        text = text.replace('{"name":', '\n{"name":').replace('],"elements":', '],\n"elements":')
        target.write_text(text + "\n", encoding="utf-8", newline="\n")
    print(f"Згенеровано родин блоків поселень: {settlement_blocks.save_blocktypes()}")
    print(f"Культурний пак: blocktypes {pack.save_blocktypes(culture)}, назв {pack.save_names()}")
    print(f"Згенеровано моделей: {len(generated)}, кубоїдів: {sum(len(list(s.every())) for s in generated.values())}")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
