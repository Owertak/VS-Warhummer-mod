"""Збирає асет-пак: моделі, blocktypes, назви й текстури культур.

Один blocktype на деталь із групою variant `culture`, тож нова культура не множить файли.
Усе, що відрізняється між культурами, лежить у таблицях *ByType.
"""
import json

import settlement_blocks as sb
from generate_shapes import Shape, only_used

from . import pieces, shared
from .forms import Parts
from .table import ARCHITECTURE, BY_ID, CUBES, CULTURES, FURNITURE, FUNCTIONAL, SIGNATURE

ASSETS = sb.ASSETS
IDS = [c.id for c in CULTURES]
TAB = {"general": None, "decorative": None, "wholdworld": None}
WOOD_CUBES = ("planks", "beam", "panel", "ceiling", "wall_brace")
FULL = (0, 0, 0, 16, 16, 16)
# Деталі, що кріпляться до стіни чи мають лице: гравець повертає їх під час встановлення.
FACED = {"arch", "cornice", "bracket", "balustrade", "window", "gable", "ridge", "stairs", "stairs_rail", "hearth", "wall_lamp", "chair", "bench", "shelf", "desk", "throne", "altar",
         "statue", "trophy", "hanging", "table", "tableware", "sign", "standard", "tent", "barrier", "lady", "mantel", "keg", "relief", "stove", "icon", "gargoyle", "grave", "coffin",
         "shrine", "waystone", "anchor", "totem", "cage", "palisade", "dragon_head", "wall_shield", "mammoth_skull", "runestone", "pipes", "scaffold", "forge", "monolith", "chains",
         "broken_altar", "spirit_lamp", "wine_rack", "bench_street", "stall", "weapon_rack", "cart", "notice_post", "trough", "anvil"}
# Моделі пака дивляться на південь, а HorizontalOrientable називає варіант за поглядом гравця:
# варіант north має лишати модель як є, щоб вона дивилася на гравця й спиною торкалася стіни.
TOWARD_PLAYER = {"north": 0, "west": 90, "south": 180, "east": 270}
LIGHT = {"hearth": sb.FIRE_LIGHT, "chandelier": [4, 3, 18], "wall_lamp": [4, 3, 15], "altar": [5, 4, 9], "forge": sb.FIRE_LIGHT, "brazier": sb.FIRE_LIGHT, "candelabra": [5, 4, 13],
         "spirit_lamp": sb.SPIRIT_LIGHT, "stove": sb.WARM_LIGHT, "warpstone": sb.WARP_LIGHT, "mantel": sb.FIRE_LIGHT, "icon": [5, 4, 8], "candles": [4, 3, 11], "retort": [20, 6, 8]}
CULTURE_GLOW = {"skaven": sb.WARP_LIGHT, "wood_elves": sb.SPIRIT_LIGHT, "vampire": sb.WITCH_LIGHT, "chaos": sb.RUNE_LIGHT}


def model(culture: str, builder) -> Shape:
    parts = Parts(BY_ID[culture])
    builder(parts)
    return only_used(parts.shape)


def shapes() -> dict[str, Shape]:
    out = {}
    for c in CULTURES:
        for code, _, _ in (*ARCHITECTURE, *FUNCTIONAL, *FURNITURE, *SIGNATURE[c.id]):
            builders = {"bed_head": pieces.bed_head, "bed_feet": pieces.bed_feet} if code == "bed" else {code: getattr(pieces, code)}
            for name, builder in builders.items():
                out[f"block/culture/{c.id}/{name}"] = model(c.id, builder)
    for code, _, _, culture, builder, _ in shared.LOOT:
        out[f"block/culture/shared/{code}"] = model(culture, builder)
    for code, _, _, culture, builder in (*shared.STREET, *shared.SMALL):
        out[f"block/culture/shared/{code}"] = model(culture, builder)
    for code, _, _, culture, head, feet in shared.BEDS:
        out[f"block/culture/shared/bed_{code}_head"] = model(culture, head)
        out[f"block/culture/shared/bed_{code}_feet"] = model(culture, feet)
    return out


def bounds(shape: Shape) -> tuple:
    """Коробка зіткнень за самою моделлю, не вища за один блок і не ширша за нього."""
    low, high = sb.extent(shape.elements)
    low = [max(0, min(14, round(v, 1))) for v in low]
    high = [max(low[i] + 1, min(16, round(v, 1))) for i, v in enumerate(high)]
    return (*low, *high)


def common(code: str, material: str, resistance: float, groups: list) -> dict:
    return {"code": code, "variantgroups": groups, "blockmaterial": material, "resistance": resistance, "sounds": sb.sounds(material)}


def creative(*patterns: str) -> dict:
    return {tab: list(patterns) for tab in TAB}


def group(code: str, states: list[str]) -> dict:
    return {"code": code, "states": states}


def cube(code: str) -> dict:
    wood = code in WOOD_CUBES
    out = common(f"cu_{code}", "Wood" if wood else "Stone", 3 if wood else 5, [group("culture", IDS)])
    out |= {"creativeinventory": creative("*"), "drawtype": "Cube", "replaceable": 200, "lightAbsorption": 99,
            "texturesByType": {f"*-{i}": {"all": {"base": f"wholdworld:block/culture/{i}/{code}"}} for i in IDS}}
    return out


def shaped(code: str, ids: list[str], models: dict[str, Shape], material: str = "Stone") -> dict:
    """Деталь із власною моделлю на кожну культуру."""
    faced = code in FACED
    out = common(f"cu_{code}", material, 3 if material == "Wood" else 4, [group("culture", ids)] + ([sb.SIDE] if faced else []))
    out |= sb.NON_SOLID
    out["creativeinventory"] = creative("*-north" if faced else "*")
    turns = sb.RISING if code in ("stairs", "stairs_rail") else TOWARD_PLAYER
    shapes_by, boxes_by = {}, {}
    for i in ids:
        path = f"block/culture/{i}/{code}"
        built = models[path]
        boxes = sb.STEP_BOXES if code in ("stairs", "stairs_rail") else [(0, 0, 4, 2.5, 16, 12), (13.5, 0, 4, 16, 16, 12), (2.5, 14, 4, 13.5, 16, 12)] if code == "arch" else [bounds(built)]
        if faced:
            for side, angle in turns.items():
                shapes_by[f"*-{i}-{side}"] = {"base": f"wholdworld:{path}", "rotateY": angle}
                boxes_by[f"*-{i}-{side}"] = [sb.box(*b, angle) for b in boxes]
        else:
            shapes_by[f"*-{i}"] = {"base": f"wholdworld:{path}"}
            boxes_by[f"*-{i}"] = [sb.box(*b) for b in boxes]
    if faced:
        out["behaviors"] = [{"name": "HorizontalOrientable", "properties": {"dropBlockFace": "north"}}]
    out |= {"shapeByType": shapes_by, "collisionSelectionBoxesByType": boxes_by,
            "guiTransformByType": {f"*-{i}*" if not faced else f"*-{i}-*": sb.icon([models[f"block/culture/{i}/{code}"]]) for i in ids}}
    light = LIGHT.get(code)
    if light:
        out["lightHsvByType"] = {f"*-{i}*": CULTURE_GLOW.get(i, light) if code in ("wall_lamp", "altar") else light for i in ids}
    if code in ("hearth", "brazier", "forge", "mantel"):
        out["particleProperties"] = sb.particles("fire", 0.45 if code != "brazier" else 1.1)
    return out


def door(code: str, width: int, height: int, models: dict) -> dict:
    out = common(f"cu_{code}", "Wood", 4, [group("culture", IDS)])
    out |= {
        "class": "BlockGeneric", "entityClass": "Generic", "behaviors": [{"name": "Lockable"}, {"name": "Door"}, {"name": "BlockEntityInteract"}], "entityBehaviors": [{"name": "Door"}],
        "creativeinventory": creative("*"), "renderPass": "OpaqueNoCull", "faceCullMode": "NeverCull", "sideAo": {"all": False}, "sidesolid": {"all": False}, "sideopaque": {"all": False},
        "lightAbsorption": 0, "replaceable": 500,
        "attributes": {"width": width, "height": height, "openSound": "sounds/block/largedoor-open" if width > 1 else "sounds/block/door", "closeSound": "sounds/block/largedoor-close" if width > 1 else "sounds/block/door",
                       "easingSpeed": 2 if width > 1 else 10, "handbook": {"groupBy": [f"cu_{code}-*"]}},
        "shapeByType": {f"*-{i}": {"base": f"wholdworld:block/culture/{i}/{code}"} for i in IDS},
        "collisionSelectionBox": {"x1": 0, "y1": 0, "z1": 0.875, "x2": 1, "y2": 1, "z2": 1},
        "guiTransform": {"translation": {"x": 0, "y": 0, "z": 0}, "rotation": {"x": -22.6, "y": -45.3, "z": 0}, "origin": {"x": width / 2, "y": height / 2, "z": 0.94}, "scale": round(1.9 / height, 2)},
    }
    return out


def container(code: str, groups: list, entries: list[tuple[str, str, int]]) -> dict:
    """Справжній контейнер гри, як ванільна скриня. entries: шаблон варіанта, модель, кількість комірок.

    Поворот зберігає сама скриня (meshAngle), а не варіант side: тому всі shapeByType без повороту.
    У творчому інвентарі стоять стосики з типом на варіанті east, бо саме його гра віддає після ламання.
    """
    kind, owner = "cu", groups[0]["code"]
    out = common(code, "Wood", 2.5, groups + [sb.SIDE])
    out |= sb.NON_SOLID
    stacks = [{"type": "block", "code": f"wholdworld:{code}-{state}-east", "attributes": {"type": kind}} for state in groups[0]["states"]]
    out |= {
        "class": "BlockGenericTypedContainer", "entityClass": "GenericTypedContainer", "behaviors": [{"name": "Lockable"}, {"name": "Container"}], "entityBehaviors": [{"name": "Animatable"}],
        "creativeinventory": {},
        "creativeinventoryStacksByType": {f"*-{groups[0]['states'][0]}-east": [{"tabs": list(TAB), "stacks": stacks}]},
        "attributesByType": {f"{pattern}-*": {
            "inventoryClassName": "chest", "defaultType": kind, "types": [kind], "quantitySlots": {kind: slots}, "quantityColumns": {kind: 4}, "dialogTitleLangCode": {kind: "wholdworld:cu-container-title"},
            "storageType": {kind: 189}, "drop": {kind: True}, "retrieveOnly": {kind: False}, "rotatatableInterval": {kind: "22.5degnot45deg"}, "shape": {kind: f"wholdworld:{path}"},
            # Без другого ключа всі культури ділили б одну модель в інвентарі.
            "variantByGroup": "side", "variantByGroupInventory": owner,
        } for pattern, path, slots in entries},
        "shapeByType": {f"{pattern}-*": {"base": f"wholdworld:{path}"} for pattern, path, _ in entries},
    }
    return out


def container_details(out: dict, entries: list[tuple[str, str, int]], models: dict) -> dict:
    out["collisionSelectionBoxesByType"] = {f"{pattern}-*": [sb.box(*bounds(models[path]))] for pattern, path, _ in entries}
    out["guiTransformByType"] = {f"{pattern}-*": sb.icon([models[path]]) for pattern, path, _ in entries}
    # Ключі текстур контейнера: "<тип>-<код у моделі>", інакше рушій не покладе їх в атлас.
    out["texturesByType"] = {f"{pattern}-*": {key: {"base": path_} for code, path_ in models[path].textures.items() for key in (code, f"cu-{code}")} for pattern, path, _ in entries}
    return out


def bed(code: str, groups: list, entries: list[tuple[str, str, str]], models: dict, efficiency: float) -> dict:
    """entries: шаблон варіанта, модель узголів'я, модель ніг."""
    out = common(code, "Wood", 2, groups + [group("part", ["head", "feet"]), sb.SIDE])
    out |= sb.NON_SOLID
    turns = {"north": 90, "east": 0, "south": 270, "west": 180}
    out |= {
        "class": "BlockBed", "entityClassByType": {"*-head-*": "Bed"}, "creativeinventory": creative("*-head-north"), "attributes": {"sleepEfficiency": efficiency},
        "shapeByType": {f"{pattern}-{part}-{side}": {"base": f"wholdworld:{path}", "rotateY": angle}
                        for pattern, head, feet in entries for part, path in (("head", head), ("feet", feet)) for side, angle in turns.items()},
        "collisionSelectionBox": {"x1": 0, "y1": 0, "z1": 0, "x2": 1, "y2": 0.55, "z2": 1},
        "guiTransformByType": {f"{pattern}-*": sb.icon([models[head]]) for pattern, head, _ in entries},
    }
    return out


def blocktypes(models: dict[str, Shape]) -> dict[str, dict]:
    out = {f"cu_{code}": cube(code) for code, _, _ in CUBES}
    for code, _, _ in ARCHITECTURE:
        out[f"cu_{code}"] = shaped(code, IDS, models, "Wood" if code == "bracket" else "Stone")
    for code, _, _ in FURNITURE:
        if code == "carpet":
            out["cu_carpet"] = shaped(code, IDS, models, "Cloth")
        else:
            out[f"cu_{code}"] = shaped(code, IDS, models, "Stone" if code in ("altar", "statue", "throne") else "Wood")
    for c in CULTURES:
        for code, _, _ in SIGNATURE[c.id]:
            out[f"cu_{code}"] = shaped(code, [c.id], models, "Stone")
    for code in ("hearth", "chandelier", "wall_lamp"):
        out[f"cu_{code}"] = shaped(code, IDS, models, "Stone" if code == "hearth" else "Metal")
    out["cu_door"] = door("door", 1, 2, models)
    out["cu_gate"] = door("gate", 2, 3, models)
    for code, slots in (("chest", 16), ("cabinet", 20), ("cask", 12)):
        entries = [(f"*-{i}", f"block/culture/{i}/{code}", slots) for i in IDS]
        out[f"cu_{code}"] = container_details(container(f"cu_{code}", [group("culture", IDS)], entries), entries, models)
    loot = [(f"*-{code}", f"block/culture/shared/{code}", slots) for code, _, _, _, _, slots in shared.LOOT]
    out["cu_loot"] = container_details(container("cu_loot", [group("kind", [row[0] for row in shared.LOOT])], loot), loot, models)
    out["cu_bed"] = bed("cu_bed", [group("culture", IDS)], [(f"*-{i}", f"block/culture/{i}/bed_head", f"block/culture/{i}/bed_feet") for i in IDS], models, 0.75)
    out["cu_cot"] = bed("cu_cot", [group("kind", [row[0] for row in shared.BEDS])],
                        [(f"*-{code}", f"block/culture/shared/bed_{code}_head", f"block/culture/shared/bed_{code}_feet") for code, *_ in shared.BEDS], models, 0.6)
    for name, rows, material in (("cu_street", shared.STREET, "Wood"), ("cu_small", shared.SMALL, "Wood")):
        out |= {f"{name}_{row[0]}": street(name, row, models, material) for row in rows}
    return out


def street(prefix: str, row: tuple, models: dict, material: str) -> dict:
    code, path = row[0], f"block/culture/shared/{row[0]}"
    faced = code in FACED
    out = common(f"{prefix}_{code}", material, 2, [sb.SIDE] if faced else [])
    if not faced:
        del out["variantgroups"]
    out |= sb.NON_SOLID
    out["creativeinventory"] = creative("*-north" if faced else "*")
    box = bounds(models[path])
    if faced:
        out["behaviors"] = [{"name": "HorizontalOrientable", "properties": {"dropBlockFace": "north"}}]
        out["shapeByType"] = {f"*-{side}": {"base": f"wholdworld:{path}", "rotateY": angle} for side, angle in TOWARD_PLAYER.items()}
        out["collisionSelectionBoxesByType"] = {f"*-{side}": [sb.box(*box, angle)] for side, angle in TOWARD_PLAYER.items()}
    else:
        out["shape"] = {"base": f"wholdworld:{path}"}
        out["collisionSelectionBoxes"] = [sb.box(*box)]
    out["guiTransform"] = sb.icon([models[path]])
    if code in LIGHT:
        out["lightHsv"] = LIGHT[code]
    return out


def names() -> dict[str, tuple[str, str]]:
    """Ключі локалізації всіх блоків пака: (українська, англійська)."""
    out = {"cu-container-title": ("Вміст", "Contents")}

    def add(code: str, variant: str, sided: bool, uk: str, en: str) -> None:
        key = f"block-{code}-{variant}" if variant else f"block-{code}"
        out[key + ("-*" if sided else "")] = (uk, en)

    for c in CULTURES:
        label = lambda uk, en: (f"{uk} ({c.uk})", f"{en} ({c.en})")
        for code, uk, en in CUBES:
            add(f"cu_{code}", c.id, False, *label(uk, en))
        for code, uk, en in (*ARCHITECTURE, *FURNITURE, *SIGNATURE[c.id], *FUNCTIONAL):
            if code in ("chest", "cabinet", "cask"):
                add(f"cu_{code}", c.id, True, *label(uk, en))
                out[f"block-cu-cu_{code}-{c.id}-*"] = label(uk, en)
            else:
                add(f"cu_{code}", c.id, code in FACED or code == "bed", *label(uk, en))
    for code, uk, en, *_ in shared.LOOT:
        add("cu_loot", code, True, uk, en)
        out[f"block-cu-cu_loot-{code}-*"] = (uk, en)
    for code, uk, en, *_ in shared.BEDS:
        add("cu_cot", code, True, uk, en)
    for prefix, rows in (("cu_street", shared.STREET), ("cu_small", shared.SMALL)):
        for code, uk, en, *_ in rows:
            add(f"{prefix}_{code}", "", code in FACED, uk, en)
    return out


def save_blocktypes(models: dict[str, Shape]) -> int:
    folder = ASSETS / "blocktypes" / "culture"
    folder.mkdir(parents=True, exist_ok=True)
    data = blocktypes(models)
    for old in folder.glob("*.json"):
        if old.stem not in data:
            old.unlink()
    for name, block in data.items():
        (folder / f"{name}.json").write_text(json.dumps(block, ensure_ascii=False, indent=1) + "\n", encoding="utf-8")
    return len(data)


def save_names() -> int:
    """Оновлює ключі пака в uk.json та en.json, решту не чіпає."""
    table = names()
    for index, language in enumerate(("uk", "en")):
        path = ASSETS / "lang" / f"{language}.json"
        current = json.loads(path.read_text(encoding="utf-8"))
        kept = {k: v for k, v in current.items() if not k.startswith(("block-cu_", "block-cu-", "cu-"))}
        kept |= {k: v[index] for k, v in table.items()}
        path.write_text(json.dumps(kept, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    return len(table)


def save_textures(folder) -> int:
    import numpy as np
    from PIL import Image

    from .tiles import culture_textures

    wanted = set()
    for c in CULTURES:
        for name, image in culture_textures(c).items():
            target = folder / "block" / "culture" / c.id / f"{name}.png"
            target.parent.mkdir(parents=True, exist_ok=True)
            Image.fromarray(np.clip(image + 0.5, 0, 255).astype("uint8"), "RGB").save(target, optimize=True)
            wanted.add(target)
    for old in (folder / "block" / "culture").rglob("*.png"):
        if old not in wanted:
            old.unlink()
    return len(wanted)
