"""Моделі арсеналу за загонами Total War: Warhammer 3: холодна зброя, щити, стрілецька зброя, гармати.

Правила ті самі, що й у generate_shapes.py: зброя вздовж осі X, рука біля x = 1, клинок плаский у площині XZ,
однобічне лезо дивиться в бік -Z. Гармати стоять на землі y = 0, центр у (8, 8), дуло дивиться в бік +X.
"""
import math

from generate_shapes import Shape, ball, blade_run, flintlock, state, trigger

SIDES = (("left", -1), ("right", 1))


def materials(folder: str, *names: str) -> Shape:
    return Shape(**state(folder, **{name: f"material/{name}" for name in names}))


def shaft(s: Shape, start: float, end: float, thick: float, texture: str = "wood", y: float = 1) -> None:
    """Держак: дві пластини навхрест дають восьмигранний переріз."""
    for turn in (0, 45):
        s.box(f"shaft_{turn}", (start - turn * 0.0001, y - thick / 2, 8 - thick / 2),
              (end + turn * 0.0001, y + thick / 2, 8 + thick / 2), texture, rx=turn)


def rings(s: Shape, name: str, places, thick: float, texture: str, wide: float = 0.6, y: float = 1) -> None:
    for index, x in enumerate(places):
        s.box(f"{name}_{index}", (x, y - thick / 2, 8 - thick / 2), (x + wide, y + thick / 2, 8 + thick / 2), texture)


def tassel(s: Shape, x: float, length: float, first: str, second: str) -> None:
    """Стрічки під наконечником: колір держави видно здалеку."""
    for index, (turn, texture) in enumerate(((14, first), (-16, second), (4, first))):
        s.box(f"ribbon_{index}", (x - length + index * 0.6, 0.2 - index * 0.45, 7.7 + index * 0.2),
              (x, 0.4 - index * 0.45, 8.3 + index * 0.2), texture, rz=turn, origin=(x, 0.4, 8))


def comet(s: Shape, name: str, x: float, y: float, z: float, size: float) -> None:
    """Двохвоста комета Сигмара."""
    for turn in (0, 45):
        s.box(f"{name}_star_{turn}", (x - size, y, z - size), (x + size, y + 0.2, z + size), "accent", ry=turn)
    for side, sign in SIDES:
        s.box(f"{name}_tail_{side}", (x - size * 4, y + 0.02, z - size * 0.3), (x, y + 0.16, z + size * 0.3), "accent",
              ry=sign * 14, origin=(x, y, z))


# --- Рейкланд і Мідденланд: піхота та лицарі -------------------------------------------------------

def reikland_arming_sword() -> Shape:
    """Меч імперських мечників: пряма гарда, кругле яблуко з двоколірною емаллю."""
    s = materials("reikland", "steel", "silver", "leather")
    s.box("grip", (-1.6, 0.45, 7.45), (3, 1.55, 8.55), "leather")
    rings(s, "grip_wire", (-1.2, 2.2), 1.3, "accent", 0.35)
    for turn in (0, 45):
        s.box(f"pommel_{turn}", (-3.6, 0.35, 7.0), (-1.6, 1.65, 9.0), "accent", ry=turn)
    s.box("pommel_enamel", (-3.1, 0.25, 7.5), (-2.1, 1.75, 8.5), "inlay")
    s.box("guard_block", (3, 0.2, 7.0), (4, 1.8, 9.0), "accent")
    for side, sign in SIDES:
        low, high = sorted((8 + sign * 0.9, 8 + sign * 4.4))
        s.box(f"guard_{side}", (3.1, 0.6, low), (3.9, 1.4, high), "accent", ry=sign * -8, origin=(3.5, 1, 8))
        end = 8 + sign * 4.6
        s.box(f"guard_tip_{side}", (3.1, 0.45, end - 0.55), (4.6, 1.55, end + 0.55), "accent", ry=45)
    blade_run(s, "blade", [(4, 15, 2.1), (15, 19.5, 1.7), (19.5, 21.4, 1.1), (21.4, 22.4, 0.5)], "steel", "silver")
    s.box("fuller", (4.4, 0.72, 7.8), (14, 1.28, 8.2), "accent")
    return s


def reikland_spear() -> Shape:
    """Спис імперської піхоти: довге листоподібне вістря, крильця-упори, червоно-білі стрічки."""
    s = materials("reikland", "steel", "iron", "leather")
    shaft(s, -18, 26, 1.15)
    s.box("butt_spike", (-20, 0.6, 7.6), (-17.6, 1.4, 8.4), "iron")
    rings(s, "grip", (-2, 0.6, 3.2), 1.45, "leather", 1.6)
    s.box("socket", (25, 0.2, 7.2), (29, 1.8, 8.8), "iron")
    for side, sign in SIDES:
        low, high = sorted((8 + sign * 0.6, 8 + sign * 2.8))
        s.box(f"lug_{side}", (27, 0.75, low), (28, 1.25, high), "iron", ry=sign * -24, origin=(27.5, 1, 8))
    blade_run(s, "head", [(29, 30.4, 1.6), (30.4, 33.4, 2.4), (33.4, 35.4, 1.7), (35.4, 36.8, 0.9), (36.8, 37.6, 0.4)], "steel", "steel")
    tassel(s, 25, 5.5, "primary", "secondary")
    return s


def reikland_halberd() -> Shape:
    """Алебарда: сокира з увігнутим лезом, гак на обусі, гранчастий шпиль, сталеві шини на держаку."""
    s = materials("reikland", "steel", "iron", "silver", "leather")
    shaft(s, -16, 27, 1.2)
    rings(s, "grip", (-3, 0.4, 3.8), 1.5, "leather", 1.8)
    for side, sign in SIDES:
        z = 8 + sign * 0.72
        s.box(f"langet_{side}", (17, 0.7, z - 0.12), (27, 1.3, z + 0.12), "iron")
    s.box("butt_cap", (-17, 0.25, 7.25), (-15.6, 1.75, 8.75), "iron")
    s.box("socket", (24.5, 0.1, 7.1), (30.5, 1.9, 8.9), "iron")
    s.box("blade_neck", (25, 0.6, 4.4), (30, 1.4, 7.2), "steel")
    s.box("blade_body", (24, 0.72, 2.2), (31, 1.28, 4.6), "steel")
    for side, x, turn in (("low", 23.2, -14), ("mid", 25.4, 0), ("high", 28.6, 14)):
        s.box(f"blade_edge_{side}", (x, 0.86, 0.9), (x + 3.4, 1.14, 2.5), "silver", ry=turn)
    s.box("blade_slot", (26.6, 0.55, 5.2), (28.4, 1.45, 6.2), "accent")
    s.box("hook_root", (26, 0.65, 8.8), (29, 1.35, 11), "steel")
    s.box("hook", (24.6, 0.75, 10.6), (28.2, 1.25, 12), "steel", ry=24)
    s.box("hook_tip", (22.8, 0.82, 11.6), (25.2, 1.18, 12.4), "steel", ry=40)
    s.box("spike_base", (30.5, 0.4, 7.4), (33, 1.6, 8.6), "steel")
    blade_run(s, "spike", [(33, 37, 1.0), (37, 39.4, 0.6), (39.4, 40.6, 0.3)], "steel", "steel")
    tassel(s, 24.4, 5, "secondary", "primary")
    return s


def reikland_flail() -> Shape:
    """Ціп флагеланта: держак із пергаментними молитвами, два ланцюги, шипасті кулі."""
    s = materials("reikland", "iron", "leather", "parchment", "wax")
    shaft(s, -6, 14, 1.3)
    rings(s, "band", (-5.4, 12.8), 1.7, "iron", 1.0)
    s.box("wrap", (-1.4, 0.2, 7.2), (4, 1.8, 8.8), "leather")
    s.box("prayer", (5.2, -0.35, 7.1), (9.4, -0.2, 8.6), "parchment", rx=10)
    s.box("prayer_seal", (8.6, -0.5, 7.5), (9.3, -0.1, 8.2), "wax")
    s.box("ring", (13.8, 0.3, 7.3), (15.2, 1.7, 8.7), "iron", ry=45)
    for side, sign, links in (("left", -1, 4), ("right", 1, 5)):
        x, z = 15.0, 8 + sign * 0.6
        for link in range(links):
            s.box(f"chain_{side}_{link}", (x, 0.75, z - 0.25), (x + 1.3, 1.25, z + 0.25), "iron", rx=link % 2 * 90, ry=-sign * 14)
            x, z = x + 1.15, z + sign * 0.3
        center = (x + 1.4, 1, z + sign * 0.3)
        ball(s, f"head_{side}", center, 2.8, "iron")
        for axis, (dx, dy, dz) in enumerate(((1, 0, 0), (0, 1, 0), (0, 0, 1))):
            s.box(f"spike_{side}_{axis}", tuple(c - 0.3 - d * 1.9 for c, d in zip(center, (dx, dy, dz))),
                  tuple(c + 0.3 + d * 1.9 for c, d in zip(center, (dx, dy, dz))), "iron", rz=20)
    return s


def reikland_warhammer() -> Shape:
    """Молот воїна-жерця Сигмара: латунна голова з кометою, золоті грані, молитовна стрічка."""
    s = materials("reikland", "steel", "leather", "parchment", "wax", "silver")
    y = 0.75
    shaft(s, -5, 17, 1.2, y=y)
    s.box("grip", (-3.4, y - 0.75, 7.25), (3.6, y + 0.75, 8.75), "leather")
    rings(s, "band", (-5.4, 4, 12.4), 1.75, "accent", 0.8, y)
    s.box("head", (13.6, y - 1.9, 4.6), (18.4, y + 1.9, 11.4), "steel")
    for name, z in (("front", 3.4), ("back", 11.4)):
        s.box(f"face_{name}", (13.1, y - 2.3, z), (18.9, y + 2.3, z + 1.2), "accent")
        s.box(f"face_plate_{name}", (13.7, y - 1.7, z - 0.15), (18.3, y + 1.7, z + 1.35), "steel")
    s.box("head_band", (13.4, y - 2.1, 7.2), (18.6, y + 2.1, 8.8), "accent")
    comet(s, "comet_top", 16.6, y + 1.95, 8, 0.9)
    comet(s, "comet_bottom", 16.6, y - 2.15, 8, 0.9)
    s.box("crown", (18.4, y - 0.6, 7.4), (20, y + 0.6, 8.6), "accent")
    s.box("prayer", (6.6, y - 1.1, 7.4), (12.2, y - 0.95, 8.6), "parchment", rz=-8)
    s.box("prayer_seal", (11.4, y - 1.2, 7.6), (12.2, y - 0.6, 8.4), "wax")
    return s


def lance(folder: str, blood: bool) -> Shape:
    """Лицарський спис: конічне тіло, щиток для руки. Кривава версія чорна, з шипами й каменем."""
    s = materials(folder, "steel", "iron", "leather", "gem", "silver")
    s.box("grip", (-1.6, 0.4, 7.4), (3.2, 1.6, 8.6), "leather")
    body = (("butt", -9, -1.6, 2.4), ("cone_0", 4, 14, 2.6), ("cone_1", 14, 24, 2.1), ("cone_2", 24, 33, 1.6), ("cone_3", 33, 40, 1.2))
    for index, (name, start, end, thick) in enumerate(body):
        texture = ("primary", "secondary")[index % 2] if not blood else ("primary", "wood")[index % 2]
        s.bar(name, (start, 1, 8), end - start, thick, texture)
    for index, (x, thick) in enumerate(((-9.6, 2.8), (13.7, 2.8), (23.7, 2.3), (32.7, 1.8))):
        s.bar(f"band_{index}", (x, 1, 8), 0.7, thick, "accent")
    for index, (x, size) in enumerate(((3.2, 6.4), (3.9, 5.0), (4.6, 3.6))):
        s.bar(f"vamplate_{index}", (x, 1, 8), 0.7, size, "iron" if blood else "steel")
    blade_run(s, "tip", [(40, 42.4, 1.5), (42.4, 44.2, 1.0), (44.2, 45.4, 0.5)], "steel", "silver")
    if blood:
        for side, sign in SIDES:
            for index, x in enumerate((36, 38.4)):
                low, high = sorted((8 + sign * 0.4, 8 + sign * 2.2))
                s.box(f"thorn_{side}_{index}", (x, 0.8, low), (x + 0.6, 1.2, high), "accent", ry=sign * -36)
        s.box("gem", (2.9, 3.0, 7.3), (4.6, 4.4, 8.7), "gem", rx=45)
    else:
        tassel(s, 32.6, 7, "primary", "secondary")
    return s


def middenland_wolf_hammer() -> Shape:
    """Кавалерійський молот лицарів Білого Вовка: важка голова-вовк, шип, біле хутро."""
    s = materials("middenland", "steel", "iron", "leather")
    y = 0.75
    shaft(s, -8, 21, 1.25, y=y)
    s.box("grip", (-6.4, y - 0.78, 7.22), (4.4, y + 0.78, 8.78), "leather")
    rings(s, "band", (-8.6, 4.8, 12), 1.8, "iron", 0.9, y)
    s.box("head", (17, y - 1.8, 5.2), (22.4, y + 1.8, 10.4), "iron")
    # Молот б'є вовчою мордою, з другого боку гранчастий дзьоб.
    s.box("wolf_skull", (17.3, y - 1.6, 2.8), (22.1, y + 1.6, 5.3), "accent")
    s.box("wolf_muzzle", (18.3, y - 1.0, 0.8), (21.1, y + 0.9, 2.9), "accent")
    s.box("wolf_jaw", (18.6, y - 1.5, 1.2), (20.8, y - 1.0, 3.0), "iron", rx=-10)
    for side, x in (("low", 17.4), ("high", 21.2)):
        s.box(f"wolf_ear_{side}", (x, y + 1.2, 4.2), (x + 0.9, y + 2.8, 5.4), "accent", rx=-20)
        s.box(f"wolf_fang_{side}", (x + (1.2 if side == "low" else -0.8), y - 1.6, 0.9), (x + (1.6 if side == "low" else -0.4), y - 0.7, 1.4), "secondary")
    for index, (z, half) in enumerate(((10.4, 1.3), (12.0, 0.9), (13.6, 0.45))):
        s.box(f"beak_{index}", (19.7 - half, y - half * 0.7, z), (19.7 + half, y + half * 0.7, z + 1.6), "steel")
    s.box("top_spike", (22.4, y - 0.5, 7.5), (25.4, y + 0.5, 8.5), "steel")
    s.box("pelt", (14, y - 1.4, 6.6), (17, y + 1.4, 9.6), "secondary")
    s.box("pelt_tail", (9.4, y - 1.2, 9.0), (14.8, y - 0.2, 10.6), "secondary", ry=12)
    return s


# --- Сільванія: мерці фон Карштайнів ---------------------------------------------------------------

def sylvania_skeleton_sword() -> Shape:
    """Іржавий меч скелета: пощерблене лезо, шматки шкіри замість руків'я."""
    s = materials("sylvania", "rust", "bone", "leather")
    s.box("grip", (-1.2, 0.5, 7.5), (3, 1.5, 8.5), "bone")
    s.box("grip_rag", (0.2, 0.38, 7.38), (1.8, 1.62, 8.62), "leather", rx=6)
    s.box("pommel", (-2.4, 0.4, 7.2), (-1.2, 1.6, 8.8), "rust", ry=45)
    s.box("guard", (3, 0.5, 5.2), (3.9, 1.5, 10.6), "rust", ry=5)
    blade_run(s, "blade", [(3.9, 9, 1.8), (9, 12.6, 1.5), (12.6, 17, 1.7), (17, 19.4, 1.1), (19.4, 20.6, 0.5)], "rust", "rust")
    for index, (x, z) in enumerate(((7, 7.0), (11.4, 8.6), (15.6, 7.0))):
        s.box(f"nick_{index}", (x, 0.84, z), (x + 0.8, 1.16, z + 0.5), "wood", ry=38)
    return s


def sylvania_skeleton_spear() -> Shape:
    """Спис скелета: покручений держак, чорна бронза, обривок савана."""
    s = materials("sylvania", "rust", "bone", "leather")
    for index, (start, end, turn) in enumerate(((-17, -3, 1.2), (-3.4, 11, -0.8), (10.6, 25, 0.9))):
        s.box(f"haft_{index}", (start, 0.45, 7.45), (end, 1.55, 8.55), "wood", ry=turn, rx=index * 20)
    rings(s, "bone_ring", (-3.6, 10.4), 1.6, "bone", 0.8)
    s.box("socket", (23.6, 0.3, 7.3), (27, 1.7, 8.7), "rust")
    blade_run(s, "head", [(27, 29, 2.2), (29, 31.6, 1.7), (31.6, 33.4, 1.0), (33.4, 34.4, 0.4)], "rust", "rust")
    s.box("barb", (27.2, 0.8, 9.0), (28.6, 1.2, 10.6), "rust", ry=-34)
    s.box("shroud", (18.4, -0.9, 7.8), (24, 0.5, 8.0), "secondary", rz=12)
    return s


def sylvania_wight_blade() -> Shape:
    """Курганний клинок гробової варти: широке темне лезо з рунами, череп на гарді."""
    s = materials("sylvania", "steel", "iron", "bone", "gem", "leather")
    s.box("grip", (-2, 0.4, 7.4), (3, 1.6, 8.6), "leather")
    rings(s, "grip_ring", (-1.8, 0.2, 2.2), 1.4, "accent", 0.4)
    s.box("pommel", (-3.8, 0.2, 7.0), (-2, 1.8, 9.0), "iron", ry=45)
    s.box("skull", (2.8, -0.2, 6.8), (5.0, 2.2, 9.2), "bone")
    s.box("skull_jaw", (4.8, 0.1, 7.3), (5.9, 1.9, 8.7), "bone")
    for side, sign in SIDES:
        s.box(f"skull_eye_{side}", (3.8, 2.1, 8 + sign * 0.6 - 0.3), (4.4, 2.3, 8 + sign * 0.6 + 0.3), "gem", glow=80)
        low, high = sorted((8 + sign * 1.0, 8 + sign * 5.0))
        s.box(f"guard_{side}", (3.2, 0.55, low), (4.4, 1.45, high), "iron", ry=sign * 12, origin=(3.8, 1, 8))
        s.box(f"guard_horn_{side}", (4.2, 0.7, 8 + sign * 4.9 - 0.4), (6.6, 1.3, 8 + sign * 4.9 + 0.4), "iron", ry=sign * -16)
    blade_run(s, "blade", [(5.4, 9, 2.4), (9, 19, 3.0), (19, 22, 2.4), (22, 23.8, 1.4), (23.8, 24.8, 0.6)], "steel", "accent")
    for index, x in enumerate((9.6, 12.2, 14.8, 17.4)):
        s.box(f"rune_{index}", (x, 0.68, 7.6), (x + 1.3, 1.32, 8.4), "gem", ry=(35, -35)[index % 2], glow=60)
    return s


def sylvania_wight_axe() -> Shape:
    """Дворучна сокира гробової варти: два леза-півмісяці, хребет замість шпиля."""
    s = materials("sylvania", "steel", "iron", "bone", "gem", "leather")
    y = 0.75
    shaft(s, -7, 22, 1.25, y=y)
    s.box("grip", (-5, y - 0.75, 7.25), (4.6, y + 0.75, 8.75), "leather")
    rings(s, "vertebra", (6.4, 8.6, 10.8, 13), 1.9, "bone", 1.1, y)
    s.box("socket", (15, y - 1.0, 6.8), (21, y + 1.0, 9.2), "iron")
    for side, sign in SIDES:
        def across(near, far):
            return sorted((8 + sign * near, 8 + sign * far))
        for name, x1, x2, near, far, half, texture in (
                ("neck", 15.8, 20.2, 1.1, 3.0, 0.5, "steel"), ("body", 14.2, 21.8, 2.9, 5.0, 0.36, "steel"),
                ("edge", 13.2, 22.8, 4.9, 6.3, 0.18, "accent")):
            low, high = across(near, far)
            s.box(f"{name}_{side}", (x1, y - half, low), (x2, y + half, high), texture)
        for end, x, turn in (("low", 11.6, 30), ("high", 22.0, -30)):
            low, high = across(4.2, 5.6)
            s.box(f"horn_{end}_{side}", (x, y - 0.16, low), (x + 2.4, y + 0.16, high), "accent", ry=sign * turn)
        z = 8 + sign * 3.6
        s.box(f"rune_{side}", (17.2, y - 0.45, z - 0.5), (18.8, y + 0.45, z + 0.5), "gem", ry=45, glow=60)
    s.box("skull", (20.6, y - 1.1, 7.0), (23.2, y + 1.1, 9.0), "bone")
    s.box("spike", (23.2, y - 0.4, 7.6), (26, y + 0.4, 8.4), "steel")
    return s


def sylvania_wraith_scythe() -> Shape:
    """Коса примари: довге вигнуте лезо, ланцюг, рвана тканина."""
    s = materials("sylvania", "steel", "iron", "bone", "silver")
    y = 0.75
    for index, (start, end, turn) in enumerate(((-15, 0, 2), (-0.4, 13, -1), (12.6, 27, 1.5))):
        s.box(f"haft_{index}", (start, y - 0.55, 7.45), (end, y + 0.55, 8.55), "wood", ry=turn)
    rings(s, "band", (-15.6, -1, 12, 24), 1.7, "iron", 0.8, y)
    s.box("skull", (25.6, y - 1.2, 6.8), (28.4, y + 1.2, 9.2), "bone")
    # Лезо йде вбік від держака й поступово загинається до власника.
    x, z, angle = 27.0, 7.4, 82.0
    for index, width in enumerate((2.6, 2.5, 2.3, 2.0, 1.6, 1.1, 0.6)):
        pivot = (x, y, z)
        s.box(f"blade_spine_{index}", (x - 0.2, y - 0.28, z - width * 0.1), (x + 2.6, y + 0.28, z + width * 0.45), "steel", ry=angle, origin=pivot)
        s.box(f"blade_edge_{index}", (x - 0.2, y - 0.12, z - width * 0.1), (x + 2.6, y + 0.12, z + width), "silver", ry=angle, origin=pivot, glow=40)
        x, z = x + 2.4 * math.cos(math.radians(angle)), z - 2.4 * math.sin(math.radians(angle))
        angle += 10
    for index in range(4):
        s.box(f"chain_{index}", (22 - index * 1.2, y - 1.3 - index * 0.3, 7.8), (23.2 - index * 1.2, y - 0.9 - index * 0.3, 8.2), "iron", rx=index % 2 * 90)
    s.box("shroud_long", (14, y - 2.4, 7.9), (22, y - 0.4, 8.1), "secondary", rz=9)
    s.box("shroud_short", (17, y - 1.8, 8.5), (23, y - 0.3, 8.7), "primary", rz=5)
    return s


# --- Щити ------------------------------------------------------------------------------------------

def shield(folder: str) -> Shape:
    """Щит у площині XY, лицем до +Z, рука тримає його позаду біля z = 2."""
    s = materials(folder, "steel", "iron", "leather", "bone", "rust", "silver")
    s.box("strap", (-0.6, -1.2, 1.9), (0.2, 1.2, 2.6), "leather")
    s.box("handle", (3.6, -1.4, 1.6), (4.4, 1.4, 2.6), "leather")
    if folder == "reikland":  # високий щит мечників: двоколірне поле, комета
        for index, (top, bottom, half) in enumerate(((7.5, -3, 5.2), (-3, -6, 4.3), (-6, -8.4, 2.8), (-8.4, -9.8, 1.2))):
            s.box(f"field_left_{index}", (2 - half, bottom, 2.6), (2, top, 3.2), "primary")
            s.box(f"field_right_{index}", (2, bottom, 2.6), (2 + half, top, 3.2), "secondary")
        s.box("rim_top", (-3.6, 7.2, 2.5), (7.6, 8.0, 3.6), "accent")
        for side, x in (("left", -3.7), ("right", 7.0)):
            s.box(f"rim_{side}", (x, -3.2, 2.5), (x + 0.7, 7.4, 3.6), "accent")
        for side, sign in SIDES:
            s.box(f"rim_low_{side}", (2 + sign * 3.4 - 0.35, -10, 2.5), (2 + sign * 3.4 + 0.35, -2.6, 3.6), "accent", rz=sign * -31)
        for turn in (0, 45):
            s.box(f"star_{turn}", (0.8, 1.8, 3.2), (3.2, 4.2, 3.7), "accent", rz=turn)
        for side, sign in SIDES:
            s.box(f"tail_{side}", (1.6, -4.4, 3.2), (2.4, 2.4, 3.5), "accent", rz=sign * 14, origin=(2, 2.4, 3.3))
    elif folder == "middenland":  # круглий щит із вовчою головою
        for turn in range(4):
            s.box(f"field_{turn}", (2 - 6.2, -2.57, 2.6 + turn * 0.004), (2 + 6.2, 2.57, 3.2 + turn * 0.004), "primary", rz=turn * 45)
        for turn in range(8):
            s.box(f"rim_{turn}", (2 - 2.7, 5.9, 2.5), (2 + 2.7, 6.7, 3.5), "iron", rz=turn * 45, origin=(2, 0, 3))
        s.box("wolf_head", (0, -1.2, 3.2), (4, 2.4, 4.4), "secondary")
        s.box("wolf_snout", (1, -3.0, 3.2), (3, 0, 5.4), "secondary")
        s.box("wolf_nose", (1.4, -3.1, 4.8), (2.6, -2.2, 5.6), "iron")
        for side, sign in SIDES:
            s.box(f"wolf_ear_{side}", (2 + sign * 1.5 - 0.6, 1.8, 3.2), (2 + sign * 1.5 + 0.6, 4.2, 4.0), "secondary", rz=sign * -14)
            s.box(f"wolf_eye_{side}", (2 + sign * 1.1 - 0.3, 0.8, 4.3), (2 + sign * 1.1 + 0.3, 1.3, 4.5), "accent", glow=60)
    else:  # щит гробової варти: стулки труни, кажанячі крила, череп
        for index, (top, bottom, half) in enumerate(((8, 5, 3.4), (5, 1, 5.0), (1, -4, 4.2), (-4, -9, 3.0))):
            s.box(f"field_{index}", (2 - half, bottom, 2.6), (2 + half, top, 3.2), "primary" if index % 2 else "wood")
            s.box(f"rib_{index}", (2 - half - 0.3, bottom - 0.3, 2.5), (2 + half + 0.3, bottom + 0.3, 3.5), "accent")
        s.box("spine", (1.5, -9.4, 3.1), (2.5, 8.6, 3.6), "iron")
        s.box("skull", (0.4, 0.4, 3.2), (3.6, 3.8, 4.6), "bone")
        s.box("skull_jaw", (1.0, -0.8, 3.2), (3.0, 0.5, 4.2), "bone")
        for side, sign in SIDES:
            s.box(f"skull_eye_{side}", (2 + sign * 0.8 - 0.4, 1.6, 4.5), (2 + sign * 0.8 + 0.4, 2.4, 4.7), "iron")
            for finger, turn in enumerate((20, 44, 68)):
                low, high = sorted((2 + sign * 1.6, 2 + sign * 5.6))
                s.box(f"wing_{side}_{finger}", (low, 2.4, 3.2), (high, 2.9, 3.6), "accent", rz=sign * turn, origin=(2 + sign * 1.6, 2.4, 3.4))
    return s


# --- Стрілецька зброя --------------------------------------------------------------------------------

def long_stock(s: Shape, end: float, nose: str = "accent") -> None:
    """Ложе рушниці: приклад до плеча, шийка, цівка."""
    s.box("butt", (-9, -2.2, 7.2), (-3.4, 1.0, 8.8), "wood", rz=3)
    s.box("butt_comb", (-8.6, 0.8, 7.45), (-4.2, 1.5, 8.55), "wood", rz=5)
    s.box("butt_plate", (-9.5, -2.2, 7.1), (-9, 1.3, 8.9), nose, rz=3)
    s.box("wrist", (-3.8, -0.9, 7.35), (3.2, 0.9, 8.65), "wood", rz=7)
    s.box("forestock", (2.8, -0.1, 7.1), (end, 1.5, 8.9), "wood")
    s.box("stock_nose", (end, 0, 7.2), (end + 0.8, 1.5, 8.8), nose)


def reikland_crossbow() -> Shape:
    """Арбалет: сталева дуга, тятива, горіх, стремено, болт на ложі."""
    s = materials("reikland", "steel", "iron", "leather", "paper")
    s.box("butt", (-9, -1.8, 7.2), (-3.4, 0.9, 8.8), "wood", rz=3)
    s.box("butt_plate", (-9.4, -1.9, 7.1), (-9, 1.0, 8.9), "accent", rz=3)
    s.box("tiller", (-3.6, -0.7, 7.3), (17, 0.9, 8.7), "wood")
    s.box("track", (5, 0.9, 7.6), (17, 1.15, 8.4), "accent")
    for side, z in (("left", 7.2), ("right", 8.6)):
        s.box(f"inlay_{side}", (-1, -0.2, z), (10, 0.4, z + 0.2), "inlay")
    s.box("nut", (4.2, 0.7, 7.4), (5.4, 1.7, 8.6), "steel", rz=45)
    s.box("lever", (-4, -1.9, 7.8), (4.2, -1.5, 8.2), "iron", rz=-4)
    s.box("binding", (14, -0.9, 7.0), (16.4, 1.3, 9.0), "leather")
    # Дуга з трьох ланок у кожен бік, кінці відігнуті до стрільця.
    for side, sign in SIDES:
        x, z = 15.2, 8 + sign * 0.8
        for index, (length, turn, half) in enumerate(((3.6, 8, 0.6), (3.6, 20, 0.5), (3.0, 34, 0.4))):
            low, high = sorted((z, z + sign * length))
            s.box(f"prod_{side}_{index}", (x - 0.35, 0.4 - half, low), (x + 0.35, 0.4 + half, high), "steel", ry=-sign * turn, origin=(x, 0.4, z))
            x -= length * math.sin(math.radians(turn))
            z += sign * length * math.cos(math.radians(turn))
        # Тятива йде від кінця дуги до горіха.
        tip, run, reach = (x, z), x - 5.2, abs(z - 8)
        length = math.hypot(run, reach)
        s.box(f"string_{side}", (tip[0] - length, 1.2, z - 0.1), (tip[0], 1.4, z + 0.1), "paper",
              ry=-sign * math.degrees(math.atan2(reach, run)), origin=(tip[0], 1.3, z))
    for side, z in (("left", 6.9), ("right", 8.8)):
        s.box(f"stirrup_{side}", (16.6, 0.2, z), (20, 0.6, z + 0.3), "iron")
    s.box("stirrup_front", (19.7, 0.2, 6.9), (20.1, 0.6, 9.1), "iron")
    s.box("bolt_shaft", (5.4, 1.2, 7.8), (17.6, 1.6, 8.2), "wood")
    s.box("bolt_head", (17.6, 1.1, 7.65), (18.8, 1.7, 8.35), "steel")
    s.box("bolt_fletching", (5.6, 1.35, 7.2), (7.8, 1.45, 8.8), "primary")
    return s


def reikland_blunderbuss() -> Shape:
    """Мушкетон ополчення: короткий ствол розширюється розтрубом, просте ложе, ремінь."""
    s = materials("reikland", "iron", "steel", "flint", "powder", "leather")
    long_stock(s, 9.5, "iron")
    s.bar("barrel", (3.8, 2.4, 8), 7.4, 1.9, "accent")
    s.bar("breech", (3.4, 2.4, 8), 2.6, 2.3, "accent")
    for index, (x, size) in enumerate(((11.0, 2.3), (12.4, 2.8), (13.8, 3.4), (15.0, 4.0))):
        s.bar(f"bell_{index}", (x, 2.4, 8), 1.5, size, "accent")
    s.bar("bore", (16.45, 2.4, 8), 0.12, 2.9, "powder")
    s.box("band", (8.6, -0.25, 6.9), (9.4, 3.5, 9.1), "iron")
    flintlock(s, 3.4, 1.6, 8.85)
    trigger(s, 0.6, -0.2)
    return s


def reikland_repeater_pistol() -> Shape:
    """Багатозарядний пістоль: три стволи трикутником, вигнуте руків'я."""
    s = materials("reikland", "iron", "steel", "flint", "powder")
    s.box("grip_upper", (0.6, -0.7, 7.3), (3.6, 1.2, 8.7), "wood", rz=24)
    s.box("grip_middle", (-1.2, -2.2, 7.35), (1.5, -0.4, 8.65), "wood", rz=46)
    s.box("grip_lower", (-1.9, -4.0, 7.45), (0.2, -2.3, 8.55), "wood", rz=66)
    for turn in (0, 45):
        s.box(f"pommel_{turn}", (-2.2, -5.4, 7.1), (-0.4, -4.2, 8.9), "accent", ry=turn)
    s.box("frame", (3.0, 0.1, 6.9), (6.4, 3.0, 9.1), "iron")
    for index, (y, z) in enumerate(((1.0, 7.2), (1.0, 8.8), (2.5, 8.0))):
        s.bar(f"barrel_{index}", (5.8, y, z), 8.4, 1.1, "steel")
        s.bar(f"bore_{index}", (14.15, y, z), 0.1, 0.65, "powder")
    for index, x in enumerate((8, 13)):
        s.box(f"band_{index}", (x, 0.2, 6.5), (x + 0.7, 3.2, 9.5), "accent")
    s.box("sight", (12.8, 3.1, 7.85), (13.4, 3.6, 8.15), "accent")
    flintlock(s, 2.9, 1.6, 9.1, 0.85)
    trigger(s, 2.8, 0.2)
    return s


def nuln_repeater_handgun() -> Shape:
    """Багатозарядна рушниця верхових розвідників: шість стволів навколо осі, рукоятка обертання, шестерня."""
    s = materials("nuln", "iron", "steel", "flint", "powder", "leather")
    long_stock(s, 7.5)
    s.box("frame", (3.2, 0.2, 6.2), (7.6, 4.8, 9.8), "iron")
    for index in range(6):
        turn = math.radians(index * 60)
        y, z = 2.7 + 1.35 * math.sin(turn), 8 + 1.35 * math.cos(turn)
        s.bar(f"barrel_{index}", (7.4, y, z), 13.6, 1.1, "steel" if index % 2 else "accent")
        s.bar(f"bore_{index}", (20.95, y, z), 0.1, 0.6, "powder")
    for index, x in enumerate((7.6, 13.4, 19.6)):
        s.bar(f"ring_{index}", (x, 2.7, 8), 0.8, 4.4, "iron" if index == 1 else "accent")
    for turn in (0, 30, 60):
        s.box(f"cog_{turn}", (4.2, 1.6, 9.8), (6.6, 4.0, 10.1), "accent", rz=turn)
    s.box("crank_arm", (5.1, 0.4, 10.1), (5.7, 2.8, 10.4), "iron", rz=20)
    s.box("crank_grip", (5.5, 0.1, 10.2), (6.3, 0.9, 12.0), "leather")
    s.box("sight", (19.8, 4.8, 7.85), (20.3, 5.4, 8.15), "iron")
    flintlock(s, 1.4, 1.8, 6.0, 0.8)
    trigger(s, 0.2, -0.2)
    return s


def nuln_grenade_launcher() -> Shape:
    """Гранатомет розвідників: товста коротка мортирка на рушничному ложі, запасні гранати на ремені."""
    s = materials("nuln", "iron", "steel", "flint", "powder", "leather", "ember")
    long_stock(s, 8.5)
    s.bar("breech", (3.4, 2.9, 8), 4.0, 2.6, "iron")
    s.bar("tube", (7.0, 2.9, 8), 9.0, 3.8, "accent")
    s.bar("bore", (15.95, 2.9, 8), 0.12, 2.8, "powder")
    for index, x in enumerate((6.8, 10.8, 15.0)):
        s.bar(f"ring_{index}", (x, 2.9, 8), 1.0, 4.5, "iron")
    s.box("ladder", (6.4, 5.0, 7.6), (6.8, 7.6, 8.4), "accent", rz=-12)
    s.box("grip_front", (11.2, -2.2, 7.4), (12.6, 1.4, 8.6), "wood", rz=-8)
    for index, x in enumerate((-6.6, -4.0)):
        ball(s, f"spare_{index}", (x, -3.0, 8), 2.0, "iron")
        s.box(f"spare_fuse_{index}", (x - 0.15, -2.2, 7.85), (x + 0.15, -1.4, 8.15), "ember")
    flintlock(s, 2.9, 2.0, 9.0, 0.9)
    trigger(s, 0.6, -0.2)
    return s


def middenland_long_rifle() -> Shape:
    """Довга мисливська гвинтівка північних лісів: тонкий синій ствол, мідна оптика, хутро на прикладі."""
    s = materials("middenland", "iron", "steel", "flint", "powder", "leather")
    long_stock(s, 22, "iron")
    s.bar("barrel", (4, 2.2, 8), 30, 1.15, "steel")
    s.bar("breech", (3.6, 2.2, 8), 4.4, 1.6, "iron")
    s.bar("muzzle", (33.2, 2.2, 8), 1.0, 1.5, "accent")
    s.bar("bore", (34.18, 2.2, 8), 0.1, 0.6, "powder")
    for index, x in enumerate((11, 16.6, 21.2)):
        s.box(f"band_{index}", (x, -0.2, 6.98), (x + 0.6, 2.95, 9.02), "iron")
    s.bar("scope", (3.4, 4.2, 8), 9.6, 1.1, "accent")
    for index, x in enumerate((3.0, 12.6)):
        s.bar(f"scope_ring_{index}", (x, 4.2, 8), 0.9, 1.5, "iron")
    for index, x in enumerate((5.0, 10.8)):
        s.box(f"scope_mount_{index}", (x, 2.8, 7.75), (x + 0.6, 4.0, 8.25), "iron")
    s.box("pelt", (-8.4, -2.5, 7.0), (-5.2, 1.6, 9.0), "secondary", rz=4)
    s.box("wolf_plate", (-4.6, -1.2, 8.7), (-2.4, 0.6, 8.95), "accent", rz=10)
    s.box("ramrod", (8, -0.7, 7.8), (32, -0.3, 8.2), "wood")
    flintlock(s, 3.4, 1.5, 8.85)
    trigger(s, 0.6, -0.2)
    return s


# --- Гармати -----------------------------------------------------------------------------------------

def wheel(s: Shape, name: str, x: float, y: float, z: float, radius: float, wood: str = "wood") -> None:
    """Колесо зі спицями в площині XY; z це внутрішній бік."""
    segment = radius * math.tan(math.pi / 8)
    for turn in range(8):
        s.box(f"{name}_rim_{turn}", (x - segment, y + radius - 1.5, z), (x + segment, y + radius - 0.4, z + 1.6), wood, rz=turn * 45, origin=(x, y, z))
        s.box(f"{name}_tyre_{turn}", (x - segment, y + radius - 0.4, z + 0.1), (x + segment, y + radius, z + 1.5), "iron", rz=turn * 45, origin=(x, y, z))
    for turn in range(4):
        s.box(f"{name}_spoke_{turn}", (x - 0.45, y - radius + 1.2, z + 0.4), (x + 0.45, y + radius - 1.2, z + 1.2), wood, rz=turn * 45 + 22.5)
    for turn in (0, 45):
        s.box(f"{name}_hub_{turn}", (x - 1.3, y - 1.3, z - 0.3), (x + 1.3, y + 1.3, z + 1.9), "accent", rz=turn)


def carriage(s: Shape, axle: float, width: float, trail: float, cheek_top: float) -> None:
    """Лафет: вісь, дві щоки, що спускаються до сошника."""
    s.box("axle", (6.9, axle - 1.1, 8 - width - 2.4), (9.1, axle + 1.1, 8 + width + 2.4), "wood")
    slope = math.degrees(math.atan2(axle, trail))
    for side, sign in SIDES:
        z = 8 + sign * (width - 0.9)
        s.box(f"cheek_{side}", (2.4, axle - 0.6, z - 0.8), (12.4, cheek_top, z + 0.8), "wood")
        s.box(f"cheek_iron_{side}", (2.2, cheek_top, z - 0.9), (12.6, cheek_top + 0.4, z + 0.9), "iron")
        s.box(f"trail_{side}", (8 - trail, axle - 1.2, z - 0.8), (6, axle + 1.2, z + 0.8), "wood", rz=slope, origin=(6, axle, z))
        s.box(f"trail_band_{side}", (-3, axle - 1.4, z - 0.95), (-1.8, axle + 1.4, z + 0.95), "iron", rz=slope, origin=(6, axle, z))
    s.box("transom", (-6.6, axle - 6.6, 8 - width + 0.6), (-4.6, axle - 4.6, 8 + width - 0.6), "wood")
    s.box("spade", (7 - trail, 0, 8 - width), (9.4 - trail, 2.4, 8 + width), "iron")


def great_cannon() -> Shape:
    """Велика гармата Нульна: латунний ствол із левовою пащею, високі колеса, важкий лафет."""
    s = materials("nuln", "iron", "steel", "powder", "leather")
    carriage(s, 9, 4.6, 30, 15)
    for side, z in (("left", 0.2), ("right", 14.2)):
        wheel(s, side, 8, 9, z, 9)
    s.box("quoin", (-1, 12.2, 6.4), (5, 13.4, 9.6), "wood", rz=-6)
    b = s.pivot("barrel", (8, 16, 8), 5)
    for index, (x, length, size, texture) in enumerate((
            (-4, 6, 7.2, "accent"), (2, 10, 6.2, "accent"), (12, 14, 5.2, "accent"), (26, 10, 4.6, "accent"),
            (-4.8, 1.2, 8, "iron"), (1.4, 1.2, 7.4, "iron"), (11.4, 1.2, 6.6, "iron"), (25.4, 1.2, 5.8, "iron"))):
        b.bar(f"tube_{index}", (x, 16, 8), length, size, texture)
    b.bar("muzzle_flare", (35.6, 16, 8), 2.4, 6, "accent")
    b.bar("bore", (37.95, 16, 8), 0.12, 3.2, "powder")
    b.bar("cascabel", (-7, 16, 8), 2.4, 2.4, "accent")
    ball(b, "cascabel_ball", (-7.6, 16, 8), 2.6, "accent")
    b.box("trunnion", (6.9, 15, 2.8), (9.1, 17, 13.2), "iron")
    b.box("vent", (-2.6, 19.4, 7.6), (-1.6, 19.9, 8.4), "powder")
    for side, sign in SIDES:
        b.box(f"dolphin_{side}", (8, 18.6, 8 + sign * 1.6 - 0.4), (12, 20.4, 8 + sign * 1.6 + 0.4), "accent")
        b.box(f"lion_mane_{side}", (32.6, 14.4, 8 + sign * 2.7 - 0.5), (35.8, 18.4, 8 + sign * 2.7 + 0.5), "accent", ry=sign * 12)
    b.box("lion_brow", (33.4, 18.2, 6.4), (36.4, 19.4, 9.6), "accent", rz=-10)
    for turn in (0, 30, 60):
        b.box(f"cog_{turn}", (14.6, 18.55, 6.6), (17.4, 18.8, 9.4), "iron", ry=turn)
    return s


def empire_mortar() -> Shape:
    """Мортира: куций широкий ствол на колодах без коліс, залізні цапфи, ланцюг, бомби поруч."""
    s = materials("reikland", "iron", "steel", "powder", "leather", "ember")
    for side, sign in SIDES:
        z = 8 + sign * 6.4
        s.box(f"skid_{side}", (-8, 0, z - 1.4), (22, 3, z + 1.4), "wood")
        s.box(f"cheek_low_{side}", (-1, 3, z - 1.2), (17, 8, z + 1.2), "wood")
        s.box(f"cheek_high_{side}", (3, 8, z - 1.1), (13, 13, z + 1.1), "primary")
        s.box(f"cap_{side}", (4.6, 12.8, z - 1.4), (11.4, 14.6, z + 1.4), "iron")
        for index, x in enumerate((-7.2, 19.6)):
            s.box(f"skid_band_{side}_{index}", (x, -0.02, z - 1.6), (x + 1.6, 3.2, z + 1.6), "iron")
        comet(s, f"comet_{side}", 9, 14.65, z, 0.8)
    for index, x in enumerate((-5, 17)):
        s.box(f"crossbeam_{index}", (x, 0.6, 3), (x + 2.6, 2.8, 13), "wood")
    s.box("bed", (0, 2.6, 3.4), (16, 4, 12.6), "secondary")
    b = s.pivot("barrel", (8, 12.8, 8), 60)
    for index, (x, length, size, texture) in enumerate(((0, 6, 7.6, "accent"), (6, 16, 9.2, "accent"), (5.4, 1.4, 10.2, "iron"),
                                                       (13, 1.2, 10, "iron"), (20.6, 2.6, 10.8, "accent"))):
        b.bar(f"tube_{index}", (x, 12.8, 8), length, size, texture)
    b.bar("bore", (23.15, 12.8, 8), 0.12, 7.4, "powder")
    b.box("trunnion", (6.8, 11.6, 1.2), (9.2, 14.0, 14.8), "iron")
    b.box("vent", (1.6, 16.4, 7.5), (2.6, 17.0, 8.5), "powder")
    for index, (x, z) in enumerate(((-3.6, 6), (-3.6, 10.2))):
        ball(s, f"bomb_{index}", (x, 4.9, z), 3.6, "iron")
        s.box(f"bomb_fuse_{index}", (x - 0.2, 6.6, z - 0.2), (x + 0.2, 7.8, z + 0.2), "ember")
    return s


def helblaster() -> Shape:
    """Залпова гармата Хельбластер: дев'ять стволів трьома рядами, кінська упряж коліс, великі шестерні."""
    s = materials("nuln", "iron", "steel", "powder", "leather", "flint")
    carriage(s, 8, 5.4, 26, 13.6)
    for side, z in (("left", -0.6), ("right", 15.0)):
        wheel(s, side, 8, 8, z, 8)
    b = s.pivot("barrel", (8, 16, 8), 5)
    b.box("frame", (1, 12, 3.4), (9, 20.4, 12.6), "iron")
    b.box("frame_top", (0.6, 20.2, 3), (9.4, 21.2, 13), "accent")
    b.box("frame_plate", (8.8, 12.4, 3.6), (9.6, 20, 12.4), "accent")
    for row, y in enumerate((13.6, 16.2, 18.8)):
        for column, z in enumerate((5.2, 8, 10.8)):
            b.bar(f"barrel_{row}_{column}", (9.4, y, z), 21, 2.0, "steel")
            b.bar(f"bore_{row}_{column}", (30.35, y, z), 0.12, 1.1, "powder")
    for index, x in enumerate((15, 22, 28.4)):
        b.box(f"band_{index}", (x, 12.2, 3.8), (x + 1.2, 20.2, 12.2), "accent" if index % 2 else "iron")
    b.box("trunnion", (6.9, 15, 1.4), (9.1, 17, 14.6), "iron")
    for side, z in (("left", 2.8), ("right", 12.6)):
        for turn in (0, 30, 60):
            b.box(f"cog_{side}_{turn}", (2.6, 14.4, z), (6.6, 18.4, z + 0.6), "accent", rz=turn)
    b.box("crank_arm", (3.9, 12.4, 13.3), (4.9, 16.6, 13.9), "iron", rz=24)
    b.box("crank_grip", (5.3, 12.0, 13.6), (6.5, 13.2, 17), "leather")
    b.box("hopper", (2.6, 21.2, 5.4), (7.4, 23, 10.6), "wood")
    return s


def helstorm_battery() -> Shape:
    """Ракетна батарея Хельшторм: рама з жолобами на двоколісному возі, шість ракет із червоними головами."""
    s = materials("reikland", "iron", "steel", "powder", "leather", "ember", "paper")
    carriage(s, 7, 4.8, 24, 11.4)
    for side, z in (("left", 0), ("right", 14.4)):
        wheel(s, side, 8, 7, z, 7)
    for side, sign in SIDES:
        z = 8 + sign * 4.4
        s.box(f"post_{side}", (7, 11, z - 0.7), (9, 19.6, z + 0.7), "wood")
        s.box(f"brace_{side}", (1, 13, z - 0.5), (8, 14.2, z + 0.5), "wood", rz=38)
    b = s.pivot("barrel", (8, 18.4, 8), 25)
    for row, y in enumerate((17.2, 21.2)):
        b.box(f"rack_{row}", (-4, y - 0.8, 2.6), (20, y, 13.4), "wood")
        for column, z in enumerate((4.4, 8, 11.6)):
            name = f"rocket_{row}_{column}"
            b.bar(f"{name}_body", (0, y + 1.4, z), 18, 2.0, "paper" if (row + column) % 2 else "secondary")
            b.bar(f"{name}_head", (18, y + 1.4, z), 3.2, 2.6, "primary")
            b.bar(f"{name}_nose", (21.2, y + 1.4, z), 1.8, 1.4, "accent")
            b.box(f"{name}_stick", (-7, y + 0.2, z - 0.3), (6, y + 0.8, z + 0.3), "wood")
            b.box(f"{name}_fuse", (-1, y + 1.2, z - 0.2), (0.1, y + 1.6, z + 0.2), "ember")
    for column, z in enumerate((2.4, 6.0, 9.6, 13.2)):
        b.box(f"divider_{column}", (-4, 16.6, z), (20, 23.6, z + 0.5), "wood")
    for index, x in enumerate((-3, 17.6)):
        b.box(f"band_{index}", (x, 16.2, 2.2), (x + 1.0, 24.2, 13.9), "iron")
    b.box("trunnion", (7.2, 17.6, 2.4), (8.8, 19.2, 13.6), "iron")
    comet(b, "comet", 12, 24.2, 8, 1.4)
    return s


# --- Снаряди та приладдя ------------------------------------------------------------------------------

def bomb(size: float, flying: bool) -> Shape:
    """Порожнисте ядро з ґнотом. У польоті ґніт горить."""
    s = Shape(iron="material/iron", accent="state/reikland/accent", ember="material/ember", cord="material/paper")
    y = size / 2
    ball(s, "shell", (8, y, 8), size, "iron")
    s.box("collar", (8 - size * 0.16, size * 0.94, 8 - size * 0.16), (8 + size * 0.16, size * 1.08, 8 + size * 0.16), "accent")
    s.box("fuse", (7.85, size, 7.85), (8.15, size * 1.35, 8.15), "cord", rz=-12)
    if flying:
        s.box("spark", (7.6, size * 1.3, 7.6), (8.4, size * 1.5, 8.4), "ember", ry=45, glow=255)
    return s


def cannonball() -> Shape:
    s = Shape(iron="material/iron")
    ball(s, "ball", (8, 2.1, 8), 4.2, "iron")
    return s


def rocket(flying: bool) -> Shape:
    s = Shape(**state("reikland", paper="material/paper", ember="material/ember"))
    s.bar("body", (2, 1.6, 8), 9, 2.0, "paper")
    s.bar("band", (5.6, 1.6, 8), 1.0, 2.2, "secondary")
    s.bar("head", (11, 1.6, 8), 2.6, 2.8, "primary")
    s.bar("nose", (13.6, 1.6, 8), 1.4, 1.5, "accent")
    s.box("stick", (-6, 0.1, 7.7), (6, 0.7, 8.3), "wood")
    if flying:
        s.box("flame_hot", (-1.6, 1.0, 7.4), (2, 2.2, 8.6), "ember", glow=255)
        s.box("flame_tail", (-6, 1.3, 7.7), (-1.6, 1.9, 8.3), "ember", glow=180)
    return s


def crossbow_bolt(y: float) -> Shape:
    s = Shape(**state("reikland", steel="material/steel"))
    s.box("shaft", (2, y - 0.3, 7.7), (12, y + 0.3, 8.3), "wood")
    s.box("head", (12, y - 0.5, 7.5), (13.4, y + 0.5, 8.5), "steel")
    s.box("point", (13.4, y - 0.25, 7.75), (14.4, y + 0.25, 8.25), "steel")
    for turn in (0, 90):
        s.box(f"fletching_{turn}", (2.2, y - 0.08, 6.8), (5, y + 0.08, 9.2), "primary", rx=turn)
    return s


def bolt_bundle() -> Shape:
    """Предмет в інвентарі: три болти, перев'язані шкірою."""
    s = Shape(**state("reikland", steel="material/steel", leather="material/leather"))
    for index, (y, z) in enumerate(((0.7, 7.1), (0.7, 8.9), (1.9, 8.0))):
        s.box(f"shaft_{index}", (2, y - 0.3, z - 0.3), (12, y + 0.3, z + 0.3), "wood")
        s.box(f"head_{index}", (12, y - 0.45, z - 0.45), (13.8, y + 0.45, z + 0.45), "steel", rx=45)
        s.box(f"fletching_{index}", (2.2, y - 0.08, z - 0.9), (4.8, y + 0.08, z + 0.9), "primary", rx=index * 50)
    s.box("tie", (7.2, 0.2, 6.5), (8.6, 2.4, 9.5), "leather")
    return s


def flying_ball() -> Shape:
    s = Shape(lead="material/lead", ember="material/ember")
    ball(s, "ball", (8, 0.8, 8), 1.4, "lead")
    s.box("tracer", (2.6, 0.65, 7.85), (7.4, 0.95, 8.15), "ember", glow=180)
    return s


def gunners_quadrant() -> Shape:
    """Гарматний квадрант: латунна дуга з поділками, лінійка, висок на нитці."""
    s = Shape(accent="state/nuln/accent", iron="material/iron", cord="material/paper", lead="material/lead")
    s.box("rule_long", (-2, 0.6, 7.5), (13, 1.4, 8.5), "accent")
    s.box("rule_short", (2.6, -7, 7.6), (3.6, 1, 8.4), "accent")
    for index in range(7):
        angle = index * 15
        s.box(f"arc_{index}", (10.2, -0.3, 7.65), (10.9, 1.6, 8.35), "accent", rz=-angle, origin=(3.1, 1, 8))
        s.box(f"mark_{index}", (9.4, 0.6, 7.55), (10.3, 0.8, 8.45), "iron", rz=-angle, origin=(3.1, 1, 8))
    s.box("cord", (3.05, -6.4, 8.5), (3.2, 1, 8.65), "cord", rz=28, origin=(3.1, 1, 8.5))
    s.box("plumb", (6.2, -6.4, 8.3), (7.2, -5.0, 9.0), "lead", rz=28)
    s.box("pin", (2.6, 0.5, 7.3), (3.6, 1.5, 8.8), "iron", rz=45)
    return s


# --- Частини, форми для лиття, верстак і прилавок -----------------------------------------------------

def piece(source: Shape, *prefixes: str) -> Shape:
    """Частина зброї: ті самі деталі, що й у готової моделі, тож гравець упізнає їх у руці."""
    part = Shape()
    part.textures = source.textures
    part.elements = [element for element in source.every() if element["name"].startswith(prefixes) and element["faces"]]
    if not part.elements:
        raise ValueError(f"немає деталей {prefixes}")
    return part


def flintlock_mechanism() -> Shape:
    s = materials("nuln", "iron", "steel", "flint")
    flintlock(s, 5, 2, 8)
    s.box("tumbler", (6, 0.9, 7.4), (7.6, 2.2, 8), "iron")
    s.box("spring", (4.8, 1.0, 7.6), (8.6, 1.3, 8), "steel", rz=8)
    return s


def lock_plate() -> Shape:
    s = materials("nuln", "iron")
    s.box("plate", (4, 0, 6.6), (12, 0.6, 9.4), "iron")
    s.box("tail", (2, 0, 7.3), (4, 0.6, 8.7), "iron")
    s.box("arm", (10, 0.6, 7.4), (11, 2.6, 8.4), "iron", rz=16)
    return s


def pistol_barrel() -> Shape:
    s = materials("reikland", "steel", "iron", "powder")
    s.bar("barrel", (3, 1.2, 8), 10, 1.1, "steel")
    s.bar("breech", (2.6, 1.2, 8), 2.4, 1.5, "iron")
    s.bar("bore", (12.95, 1.2, 8), 0.1, 0.65, "powder")
    return s


def brass_fittings() -> Shape:
    """Гарда, яблуко та кільця, ще не прилаштовані до зброї."""
    s = materials("reikland")
    s.box("bar", (3, 0, 5), (12, 1, 6.2), "accent", ry=8)
    s.disc("cap", (5, 0, 10), 3, 1.4, "accent")
    for index, (x, z) in enumerate(((9, 9), (10.6, 11))):
        for side, (dx, dz, w, d) in enumerate(((0, 0, 2.6, 0.5), (0, 2.1, 2.6, 0.5), (0, 0.5, 0.5, 1.6), (2.1, 0.5, 0.5, 1.6))):
            s.box(f"ring_{index}_{side}", (x + dx, index * 0.3, z + dz), (x + dx + w, 0.8 + index * 0.3, z + dz + d), "accent")
    return s


def shield_rim() -> Shape:
    s = Shape(iron="material/iron")
    for turn in range(8):
        s.box(f"rim_{turn}", (8 - 2.5, 5.4, 7.5), (8 + 2.5, 6.4, 8.5), "iron", rz=turn * 45, origin=(8, 0, 8))
    s.box("boss", (6.6, -1.4, 7.6), (9.4, 1.4, 9.2), "iron", rz=45)
    s.box("strut", (2.4, -0.5, 7.7), (13.6, 0.5, 8.1), "iron")
    return s


def lone_wheel() -> Shape:
    s = Shape(**state("nuln", iron="material/iron"))
    wheel(s, "wheel", 8, 8, 7, 8)
    return s


def bare_carriage() -> Shape:
    s = materials("nuln", "iron")
    carriage(s, 9, 4.6, 30, 15)
    for side, z in (("left", 0.2), ("right", 14.2)):
        wheel(s, side, 8, 9, z, 9)
    return s


def rows(width: int, depth: int, hole) -> list[str]:
    """Рядки шару глини: # це глина, _ порожнина."""
    return ["".join("_" if hole(x + 0.5, z + 0.5) else "#" for x in range(width)) for z in range(depth)]


def tapered(length: int, *steps: tuple[int, float], middle: float = 7):
    """Порожнина ствола: (до якого X, половина ширини)."""
    def hole(x, z):
        if not 1 <= x <= length - 1:
            return False
        half = next(half for limit, half in steps if x < limit)
        return abs(z - middle) < half
    return hole


# Назва форми -> (шар з порожниною, скільки таких шарів над суцільним дном). З цих самих рядків зроблено рецепти ліплення.
MOLDS = {
    "cannon_barrel": (rows(16, 14, tapered(16, (2, 2), (6, 5), (11, 4), (13, 3), (16, 4))), 6),
    "mortar_barrel": (rows(16, 14, tapered(16, (5, 4), (6, 5), (13, 5), (16, 6))), 6),
    "bell_barrel": (rows(16, 12, tapered(16, (9, 2), (11, 3), (13, 4), (16, 5), middle=6)), 3),
    "fittings": (rows(14, 12, lambda x, z: 1 < x < 13 and (2 < z < 4 or (8 < z < 11 and (x < 4 or 6 < x < 8 or 10 < x < 12)))), 1),
    "shot": (rows(13, 13, lambda x, z: x % 3 > 1 and z % 3 > 1), 1),
}


def mold(name: str, fired: bool) -> Shape:
    layer, depth = MOLDS[name]
    s = Shape(clay="material/clay_fired" if fired else "material/clay_raw")
    left, top = (16 - len(layer[0])) / 2, (16 - len(layer)) / 2
    s.box("floor", (left, 0, top), (left + len(layer[0]), 1, top + len(layer)), "clay")
    for z, row in enumerate(layer):
        x = 0
        while x < len(row):
            if row[x] == "_":
                x += 1
                continue
            end = x
            while end < len(row) and row[end] == "#":
                end += 1
            s.box(f"wall_{z}_{x}", (left + x, 1, top + z), (left + end, 1 + depth, top + z + 1), "clay")
            x = end
    return s


def armourers_bench() -> Shape:
    """Верстак зброяра: лещата, стійка зі стволами, інструменти. Лицем на північ."""
    s = materials("nuln", "iron", "steel", "leather", "powder")
    for index, (x, z) in enumerate(((0.6, 1.4), (13.2, 1.4), (0.6, 12.4), (13.2, 12.4))):
        s.box(f"leg_{index}", (x, 0, z), (x + 2.2, 12, z + 2.2), "wood")
    s.box("shelf", (1, 3.4, 2), (15, 4.4, 14.4), "wood")
    s.box("top", (0, 12, 0.6), (16, 14, 15.4), "wood")
    s.box("apron", (0.4, 10.4, 1.0), (15.6, 12, 1.8), "accent")
    s.box("back", (0, 14, 14.2), (16, 25, 15.4), "wood")
    s.box("vise_base", (1.4, 14, 1.4), (4.6, 15.2, 5.4), "iron")
    s.box("vise_jaw_fixed", (1.2, 15.2, 3.2), (4.8, 17.4, 4.2), "iron")
    s.box("vise_jaw_moving", (1.2, 15.2, 1.2), (4.8, 17.4, 2.2), "iron")
    s.box("vise_screw", (2.7, 15.8, -1.4), (3.3, 16.4, 3.2), "steel")
    s.box("vise_handle", (1.4, 15.9, -1.6), (4.6, 16.3, -1.2), "steel", rz=20)
    s.bar("work_barrel", (3, 16.4, 2.7), 11, 1.2, "accent")
    s.box("work_rest", (12.4, 14, 1.8), (13.4, 15.9, 3.6), "wood")
    for index, (y, texture) in enumerate(((17, "steel"), (19.6, "accent"), (22.2, "steel"))):
        s.bar(f"rack_barrel_{index}", (1.6, y, 13.2), 9, 1.1, texture)
        for side, x in enumerate((2.6, 9)):
            s.box(f"rack_peg_{index}_{side}", (x, y - 1.1, 12.4), (x + 0.6, y - 0.6, 14.2), "iron")
    s.box("hammer_haft", (12.4, 16.4, 13.6), (13.0, 22, 14.1), "wood")
    s.box("hammer_head", (11.2, 21.4, 13.1), (14.2, 22.8, 14.3), "iron")
    for turn in (0, 30, 60):
        s.box(f"cog_{turn}", (6.6, 14, 8.6), (9.4, 14.5, 11.4), "accent", ry=turn)
    s.box("file", (10.4, 14, 7.4), (15, 14.4, 8.2), "steel", ry=22)
    s.box("rag", (1.2, 14, 8), (4.4, 14.2, 11.4), "primary", ry=-14)
    s.box("crate", (2, 4.4, 6), (7, 8, 12), "wood", ry=6)
    s.disc("keg", (11.4, 4.4, 9), 4.6, 4.6, "wood")
    s.disc("keg_band", (11.4, 5.6, 9), 4.9, 0.7, "iron")
    return s


def arms_stall() -> Shape:
    """Прилавок зброяра: стійка з полотнищем, терези, пістоль і меч на показ. Лицем на північ."""
    s = materials("reikland", "iron", "steel", "leather", "silver", "lead")
    s.box("body", (0, 0, 2.4), (16, 13, 14), "wood")
    s.box("top", (-0.0, 13, 1), (16, 14.4, 15.4), "wood")
    s.box("cloth", (2, 3.6, 1.7), (14, 13, 2.4), "primary")
    s.box("cloth_stripe", (6.6, 3.0, 1.6), (9.4, 13, 2.4), "secondary")
    s.box("runner", (2, 14.4, 0.9), (14, 14.6, 15.5), "primary")
    for side, x in (("left", 0), ("right", 15)):
        s.box(f"corner_{side}", (x, 0, 1.8), (x + 1, 13, 2.8), "iron")
    s.box("sword_blade", (4.4, 14.7, 4.6), (14.6, 15.0, 5.8), "steel", ry=6)
    s.box("sword_guard", (3.6, 14.6, 3.6), (4.4, 15.2, 6.8), "accent", ry=6)
    s.box("sword_grip", (1.2, 14.6, 4.9), (3.6, 15.2, 5.7), "leather", ry=6)
    s.bar("pistol_barrel", (3.4, 15.4, 9.4), 6, 1.0, "steel")
    s.box("pistol_stock", (1.6, 14.7, 8.8), (5.4, 15.6, 10), "wood", ry=10)
    s.box("scale_post", (12, 14.6, 10.4), (12.6, 20.4, 11), "accent")
    s.box("scale_beam", (12, 19.6, 7.4), (12.6, 20.1, 14), "accent", rx=5)
    for side, z, y in (("near", 7.6, 16.4), ("far", 13.6, 15.8)):
        s.disc(f"scale_pan_{side}", (12.3, y, z), 2.8, 0.4, "accent")
        s.box(f"scale_cord_{side}", (12.2, y + 0.4, z - 0.1), (12.4, 19.7, z + 0.1), "leather")
    s.disc("coins", (12.3, 16.8, 7.6), 1.6, 0.7, "silver")
    s.disc("weight", (12.3, 16.2, 13.6), 1.4, 1.0, "lead")
    s.box("ledger", (6.4, 14.6, 11), (10, 15.4, 14), "leather", ry=-10)
    return s


def parts() -> dict[str, Shape]:
    from generate_shapes import reikland_greatsword, witchhunter_silver_rapier, middenland_ulric_axe, nuln_handgun
    handgun, pistol = nuln_handgun(), reikland_repeater_pistol()
    rapier = piece(witchhunter_silver_rapier(), "ricasso", "blade")
    rapier.textures = rapier.textures | {"silver": "wholdworld:material/steel"}
    return {
        "steel_sword_blade": piece(reikland_arming_sword(), "blade_"),
        "steel_great_blade": piece(reikland_greatsword(), "blade_", "ricasso", "lug"),
        "steel_rapier_blade": rapier,
        "steel_spear_point": piece(reikland_spear(), "socket", "lug", "head"),
        "steel_halberd_head": piece(reikland_halberd(), "socket", "blade_", "hook", "spike"),
        "steel_axe_head": piece(middenland_ulric_axe(), "socket", "cheek", "blade_", "back_"),
        "steel_hammer_head": piece(reikland_warhammer(), "head", "face_"),
        "iron_flail_head": piece(reikland_flail(), "chain_right", "head_right", "spike_right"),
        "iron_shield_rim": shield_rim(),
        "steel_crossbow_prod": piece(reikland_crossbow(), "prod"),
        "iron_pistol_barrel": pistol_barrel(),
        "iron_gun_barrel": gun_barrel(),
        "steel_rifle_barrel": piece(middenland_long_rifle(), "barrel", "breech", "muzzle", "bore"),
        "iron_lock_plate": lock_plate(),
        "flintlock_mechanism": flintlock_mechanism(),
        "brass_fittings": brass_fittings(),
        "brass_bell_barrel": piece(reikland_blunderbuss(), "barrel", "breech", "bell", "bore"),
        "brass_mortar_barrel": piece(empire_mortar(), "tube", "bore", "trunnion", "vent"),
        "brass_cannon_barrel": piece(great_cannon(), "tube", "muzzle", "bore", "cascabel", "trunnion", "vent", "dolphin", "lion"),
        "gun_stock": piece(handgun, "butt", "wrist", "forestock"),
        "pistol_stock": piece(pistol, "grip_"),
        "long_shaft": piece(reikland_spear(), "shaft"),
        "wooden_wheel": lone_wheel(),
        "gun_carriage": bare_carriage(),
        "mortar_bed": piece(empire_mortar(), "skid", "cheek", "cap", "crossbeam", "bed"),
        "iron_bomb_shell": piece(bomb(4.4, flying=False), "shell"),
    }


def gun_barrel() -> Shape:
    s = materials("nuln", "steel", "iron", "powder")
    s.bar("barrel", (-3, 1.4, 8), 20, 1.3, "steel")
    s.bar("breech", (-3.4, 1.4, 8), 4.4, 1.75, "iron")
    s.bar("muzzle", (16.4, 1.4, 8), 1.2, 1.7, "steel")
    s.bar("bore", (17.55, 1.4, 8), 0.1, 0.8, "powder")
    return s


def arsenal() -> dict[str, Shape]:
    weapons = {
        "reikland_arming_sword": reikland_arming_sword(),
        "reikland_spear": reikland_spear(),
        "reikland_halberd": reikland_halberd(),
        "reikland_flail": reikland_flail(),
        "reikland_warhammer": reikland_warhammer(),
        "reikland_lance": lance("reikland", blood=False),
        "middenland_wolf_hammer": middenland_wolf_hammer(),
        "sylvania_skeleton_sword": sylvania_skeleton_sword(),
        "sylvania_skeleton_spear": sylvania_skeleton_spear(),
        "sylvania_wight_blade": sylvania_wight_blade(),
        "sylvania_wight_axe": sylvania_wight_axe(),
        "sylvania_wraith_scythe": sylvania_wraith_scythe(),
        "sylvania_blood_lance": lance("sylvania", blood=True),
        "reikland_shield": shield("reikland"),
        "middenland_shield": shield("middenland"),
        "sylvania_shield": shield("sylvania"),
        "reikland_crossbow": reikland_crossbow(),
        "reikland_blunderbuss": reikland_blunderbuss(),
        "reikland_repeater_pistol": reikland_repeater_pistol(),
        "nuln_repeater_handgun": nuln_repeater_handgun(),
        "nuln_grenade_launcher": nuln_grenade_launcher(),
        "middenland_long_rifle": middenland_long_rifle(),
        "gunners_quadrant": gunners_quadrant(),
    }
    molds = {f"block/casting_mold/{name}-{stage}": mold(name, stage == "fired") for name in MOLDS for stage in ("raw", "fired")}
    return {f"item/weapon/{code}": shape for code, shape in weapons.items()} | {f"item/part/{code}": shape for code, shape in parts().items()} | molds | {
        "block/armourers_bench": armourers_bench(),
        "block/arms_stall": arms_stall(),
        "item/ammo/crossbow_bolt": bolt_bundle(),
        "item/ammo/blackpowder_grenade": bomb(3.2, flying=False),
        "item/ammo/cannonball": cannonball(),
        "item/ammo/mortar_bomb": bomb(6, flying=False),
        "item/ammo/helstorm_rocket": rocket(flying=False),
        "entity/artillery/great_cannon": great_cannon(),
        "entity/artillery/empire_mortar": empire_mortar(),
        "entity/artillery/helblaster": helblaster(),
        "entity/artillery/helstorm_battery": helstorm_battery(),
        "entity/crossbow_bolt": crossbow_bolt(0.8),
        "entity/flying_cannonball": cannonball(),
        "entity/flying_bomb": bomb(6, flying=True),
        "entity/flying_rocket": rocket(flying=True),
        "entity/flying_ball": flying_ball(),
        "entity/flying_grenade": bomb(3.2, flying=True),
    }
