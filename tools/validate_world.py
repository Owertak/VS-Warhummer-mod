"""Перевірки карти світу: атлас, плани міст і сіл, матеріали та карти висот.

Викликає tools/validate_assets.py. Кожна перевірка це генератор: віддає файл і опис помилки.
Нова перевірка потребує лише функції з @check, решта підхопить її сама.
"""
import json
import math
import struct
from collections import Counter
from itertools import combinations
from pathlib import Path

TEXTURE_SIZE = (64, 64)
# Сторінка атласу блоків у грі 1.22.8 за замовчуванням має 4096x2048. Усі текстури моду мусять улізти
# в одну таку сторінку з запасом на відступи: кожна зайва сторінка ділить меш чанка й додає викликів малювання.
ATLAS_PAGE_PIXELS = 4096 * 2048
TEXTURE_PADDING = 2
MAX_BLOCK_TEXTURE_PIXELS = ATLAS_PAGE_PIXELS * 9 // 10
# Предмети Етапу 1 мають іконки 16x16, блоки й матеріали завжди 32x32.
TEXTURE_FOLDERS = ("block", "material", "state")
SIDES = ("north", "east", "south", "west")
TUNNEL_DEPTH = (15, 55)
VILLAGE_DISTANCE = (200, 800)
FLAGSHIP_LANDMARKS = 2
CHECKS = []


def check(label: str):
    def register(function):
        CHECKS.append((label, function))
        return function
    return register


def png_size(path: Path) -> tuple[int, int] | None:
    data = path.read_bytes()[:24]
    return struct.unpack(">II", data[16:24]) if len(data) == 24 and data.startswith(b"\x89PNG\r\n\x1a\n") else None


class Continent:
    def __init__(self, folder: Path, documents: dict):
        self.folder = folder
        self.atlas_path = folder / "atlas.json"
        self.atlas = documents.get(self.atlas_path) or {}
        self.manifest = documents.get(folder / "manifest.json") or {}
        self.rivers_path = folder / "rivers_splines.json"
        self.rivers = (documents.get(self.rivers_path) or {}).get("rivers", [])
        self.plans = {p: d for p, d in documents.items() if p.parent == folder / "cities"}
        self.by_id = {d.get("id"): d for d in self.plans.values()}
        self.cities = {c["id"]: c for c in self.atlas.get("cities", [])}
        self.villages = self.atlas.get("villages", [])


class World:
    """Усе, що лежить у worldgen/, разом із кодами блоків мода."""

    def __init__(self, worldgen: Path, documents: dict, codes: set[str], lang: dict[str, dict]):
        self.worldgen, self.codes, self.lang = worldgen, codes, lang
        self.registry_path = worldgen / "continents" / "continents_registry.json"
        self.registry = documents.get(self.registry_path) or {}
        self.continents = [Continent(worldgen / c["folder"], documents)
                           for c in self.registry.get("continents", []) if c.get("isEnabled") and c.get("folder")]
        shared = worldgen / "settlements"
        self.shared = shared
        self.styles, self.houses, self.prefabs, self.figures = (
            {d["id"]: d for d in documents.get(shared / f"{name}.json") or []} for name in ("styles", "houses", "prefabs", "figures"))
        self.villages = {p: d for p, d in documents.items() if p.parent == shared / "villages"}
        self.common = self.styles.get("common", {}).get("blocks", {})
        self.textures = [p for folder in TEXTURE_FOLDERS for p in sorted((worldgen.parent / "textures" / folder).rglob("*.png"))]

    def plans(self):
        yield from self.villages.items()
        for continent in self.continents:
            yield from continent.plans.items()

    def part_lists(self):
        for path, plan in self.plans():
            for landmark in plan.get("landmarks", []):
                yield path, landmark["id"], landmark.get("parts", [])
        for prefab in self.prefabs.values():
            yield self.shared / "prefabs.json", prefab["id"], prefab["parts"]


def positions(continent: Continent, size: float):
    """Центри поселень у блоках для карти зі стороною size."""
    for city in continent.cities.values():
        yield city["id"], city["at"][0] * size, city["at"][1] * size, continent.by_id.get(city["id"], {}).get("radius", 0)
    for village in continent.villages:
        parent = continent.cities.get(village["parent"])
        if parent:
            angle = math.radians(village["bearing"])
            yield (village["id"], parent["at"][0] * size + math.sin(angle) * village["distance"],
                   parent["at"][1] * size - math.cos(angle) * village["distance"], None)


# --- текстури ------------------------------------------------------------------------------------
@check("текстура читається як PNG")
def textures_are_png(world):
    yield from ((p, "це не PNG") for p in world.textures if png_size(p) is None)


@check("текстура має 64x64")
def textures_are_64(world):
    for path in world.textures:
        size = png_size(path)
        if size and size != TEXTURE_SIZE:
            yield path, f"розмір {size[0]}x{size[1]}, а має бути 64x64"


def total_block_texture_pixels(textures) -> int:
    """TotalBlockTexturePixels: площа всіх текстур блоків разом із відступами в атласі."""
    sizes = (png_size(path) for path in textures)
    return sum((size[0] + TEXTURE_PADDING) * (size[1] + TEXTURE_PADDING) for size in sizes if size)


@check("текстури блоків уміщаються в безпечний атлас")
def textures_fit_the_atlas(world):
    total = total_block_texture_pixels(world.textures)
    if total > MAX_BLOCK_TEXTURE_PIXELS:
        yield world.shared.parent.parent / "textures", f"TotalBlockTexturePixels {total} більше за безпечні {MAX_BLOCK_TEXTURE_PIXELS}"


# --- континенти ----------------------------------------------------------------------------------
@check("континенти не накладаються")
def continents_do_not_overlap(world):
    for a, b in combinations(world.registry.get("continents", []), 2):
        p, q = a["worldBounds"], b["worldBounds"]
        if p["minX"] < q["maxX"] and q["minX"] < p["maxX"] and p["minZ"] < q["maxZ"] and q["minZ"] < p["maxZ"]:
            yield world.registry_path, f"'{a['continentId']}' накладається на '{b['continentId']}'"


@check("увімкнений континент має карту й атлас")
def continent_is_complete(world):
    for entry in world.registry.get("continents", []):
        if entry.get("isEnabled") and not entry.get("folder"):
            yield world.registry_path, f"'{entry['continentId']}' увімкнено, але без folder"
    for continent in world.continents:
        if not continent.atlas or not continent.manifest:
            yield world.registry_path, f"у теці '{continent.folder.name}' немає atlas.json або manifest.json"


@check("три карти континенту однакові за розміром")
def rasters_match(world):
    for continent in world.continents:
        files = [continent.folder / continent.manifest.get(k, "?") for k in ("elevation", "hydrology", "biomesStrata")]
        sizes = {png_size(f) if f.exists() else None for f in files}
        if None in sizes or len(sizes) != 1:
            yield continent.folder / "manifest.json", f"карти мають бути PNG одного розміру, а не {sizes}"


# --- атлас ---------------------------------------------------------------------------------------
@check("коди поселень не повторюються")
def ids_are_unique(world):
    for c in world.continents:
        for key, count in Counter([*(x["id"] for x in c.atlas.get("cities", [])), *(v["id"] for v in c.villages)]).items():
            if count > 1:
                yield c.atlas_path, f"поселення '{key}' записано {count} рази"


@check("провінції мають край, породи та клімат")
def provinces_are_valid(world):
    for c in world.continents:
        regions = {r["id"] for r in c.atlas.get("regions", [])}
        for p in c.atlas.get("provinces", []):
            if p["region"] not in regions:
                yield c.atlas_path, f"провінція '{p['id']}' у невідомому краї '{p['region']}'"
            if not p.get("strata") or not p.get("seeds"):
                yield c.atlas_path, f"провінція '{p['id']}' без порід або опорних точок"


@check("місто лежить у відомій провінції")
def cities_have_province(world):
    for c in world.continents:
        provinces = {p["id"] for p in c.atlas.get("provinces", [])}
        for city in c.cities.values():
            if city["province"] not in provinces:
                yield c.atlas_path, f"місто '{city['id']}' у невідомій провінції '{city['province']}'"


@check("усе лежить у межах карти")
def points_are_on_the_map(world):
    for c in world.continents:
        for city in c.cities.values():
            if not all(0 < v < 1 for v in city["at"]):
                yield c.atlas_path, f"місто '{city['id']}' за межами карти"


@check("стиль поселення існує")
def styles_exist(world):
    for c in world.continents:
        for place in [*c.cities.values(), *c.villages]:
            if place["styleId"] not in world.styles:
                yield c.atlas_path, f"'{place['id']}' має невідомий стиль '{place['styleId']}'"


@check("село має місто-господаря")
def villages_have_parent(world):
    for c in world.continents:
        for v in c.villages:
            if v["parent"] not in c.cities:
                yield c.atlas_path, f"село '{v['id']}' без міста: '{v['parent']}'"


@check("тип села має план")
def archetypes_exist(world):
    known = {d.get("id") for d in world.villages.values()}
    for c in world.continents:
        for v in c.villages:
            if v["archetype"] not in known:
                yield c.atlas_path, f"село '{v['id']}' невідомого типу '{v['archetype']}'"


@check("біля міста від двох до чотирьох сіл")
def cities_have_villages(world):
    for c in world.continents:
        count = Counter(v["parent"] for v in c.villages)
        for city in c.cities:
            if not 2 <= count[city] <= 4:
                yield c.atlas_path, f"біля '{city}' сіл: {count[city]}, а має бути від 2 до 4"


@check("до села можна дійти дорогою від міста")
def villages_are_near(world):
    for c in world.continents:
        for v in c.villages:
            if not VILLAGE_DISTANCE[0] <= v["distance"] <= VILLAGE_DISTANCE[1]:
                yield c.atlas_path, f"село '{v['id']}' за {v['distance']} блоків від міста, дозволено {VILLAGE_DISTANCE}"


@check("тракт з'єднує два відомі поселення, і хоча б одне з них місто")
def roads_lead_somewhere(world):
    for c in world.continents:
        for r in c.atlas.get("roads", []):
            ends, villages = (r["from"], r["to"]), {v["id"] for v in c.villages}
            if any(e not in c.cities and e not in villages for e in ends) or not any(e in c.cities for e in ends) or ends[0] == ends[1]:
                yield c.atlas_path, f"тракт {r['from']}-{r['to']} веде в нікуди"


@check("річка впадає у відому річку й заходить лише в порти")
def rivers_are_valid(world):
    for c in world.continents:
        rivers = {r["id"] for r in c.rivers}
        for r in c.rivers:
            if r.get("into") and r["into"] not in rivers:
                yield c.rivers_path, f"річка '{r['id']}' впадає в невідому '{r['into']}'"
            for point in (p[1:] for p in r["points"] if isinstance(p, str)):
                if not c.cities.get(point, {}).get("portSide"):
                    yield c.rivers_path, f"річка '{r['id']}' заходить у '{point}', а це не порт"


@check("ходи скавенів лежать у Підземній Імперії")
def tunnels_are_deep(world):
    for c in world.continents:
        for t in c.atlas.get("tunnels", []):
            if not TUNNEL_DEPTH[0] <= t["y"] <= TUNNEL_DEPTH[1]:
                yield c.atlas_path, f"хід '{t['id']}' на висоті {t['y']}, а має бути від 15 до 55"
            for point in set(t["points"]) - set(c.cities):
                yield c.atlas_path, f"хід '{t['id']}' веде до невідомого '{point}'"


@check("поселення не накладаються на жодному розмірі карти")
def settlements_do_not_collide(world):
    radius = {d.get("id"): d.get("radius", 0) for d in world.villages.values()}
    for c in world.continents:
        archetypes = {v["id"]: v["archetype"] for v in c.villages}
        for name, size in c.atlas.get("sizes", {}).items():
            places = [(i, x, z, radius.get(archetypes.get(i), 0) if r is None else r) for i, x, z, r in positions(c, size)]
            for a, b in combinations(places, 2):
                if math.hypot(a[1] - b[1], a[2] - b[2]) < a[3] + b[3]:
                    yield c.atlas_path, f"{name}: '{a[0]}' накладається на '{b[0]}'"


# --- плани міст ----------------------------------------------------------------------------------
@check("кожне місто має власний план")
def cities_have_plans(world):
    for c in world.continents:
        for city in set(c.cities) - set(c.by_id):
            yield c.atlas_path, f"немає cities/{city}.json"
        for path, plan in c.plans.items():
            if plan.get("id") != path.stem or path.stem not in c.cities:
                yield path, "назва файлу, id плану й код міста в атласі мають збігатися"


def layout_signature(plan: dict) -> str:
    """План без назв і кольорів: перейменована копія дає той самий відбиток."""
    landmarks = [[mark["at"], len(mark.get("parts", []))] for mark in plan.get("landmarks", [])]
    shape = {k: plan.get(k) for k in ("layoutType", "radius", "walls", "streets", "ground")}
    districts = [[d.get("pattern"), d["points"]] for d in plan.get("districts", [])]
    return json.dumps([shape, districts, landmarks], sort_keys=True)


@check("немає двох міст з однаковим плануванням")
def layouts_are_unique(world):
    seen = {}
    for c in world.continents:
        for path, plan in c.plans.items():
            twin = seen.setdefault(layout_signature(plan), path)
            if twin != path:
                yield path, f"планування таке саме, як у {twin.name}"


@check("флагман має щонайменше дві власні пам'ятки")
def flagships_have_landmarks(world):
    for c in world.continents:
        for city in (x for x in c.cities.values() if x.get("flagship")):
            named = [mark for mark in c.by_id.get(city["id"], {}).get("landmarks", []) if mark.get("nameKey")]
            if len(named) < FLAGSHIP_LANDMARKS:
                yield c.atlas_path, f"флагман '{city['id']}' має пам'яток: {len(named)}"


@check("місто має власні текстури")
def looks_are_unique(world):
    seen = {}
    for c in world.continents:
        for path, plan in c.plans.items():
            if not plan.get("textures"):
                yield path, "немає textures"
                continue
            twin = seen.setdefault(json.dumps(plan["textures"], sort_keys=True), path)
            if twin != path:
                yield path, f"кольори й візерунки такі самі, як у {twin.name}"


@check("порт має місце для верфі")
def ports_have_shipyards(world):
    anchored = {p["id"] for p in world.prefabs.values() if any(x.get("id") == "ShipyardAnchor" for x in p["parts"])}
    for c in world.continents:
        for city in (x for x in c.cities.values() if x.get("portSide")):
            plan = c.by_id.get(city["id"], {})
            quay = any(h.get("anchors", 1) > 0 for h in plan.get("harbours", []))
            parts = [p for mark in plan.get("landmarks", []) for p in mark.get("parts", [])]
            if not quay and not any(p.get("id") in {"ShipyardAnchor", *anchored} for p in parts):
                yield c.atlas_path, f"порт '{city['id']}' без ShipyardAnchor"


@check("збірки, фігури й будинки з планів існують")
def references_exist(world):
    tables = {"Prefab": world.prefabs, "Figure": world.figures, "House": world.houses}
    for path, owner, parts in world.part_lists():
        for part in parts:
            table = tables.get(part["kind"])
            if table is not None and part.get("id") and part["id"] not in table:
                yield path, f"'{owner}' посилається на невідоме {part['kind']} '{part['id']}'"
    for path, plan in world.plans():
        for house in filter(None, [plan.get("house"), *(d.get("house") for d in plan.get("districts", []))]):
            if house not in world.houses:
                yield path, f"невідомий тип будинку '{house}'"


@check("ролі матеріалів є в кожному стилі")
def roles_exist(world):
    def known(role):
        return not role or role == "air" or ":" in role or any(
            role.removesuffix("_slope") in blocks or role in blocks for blocks in (world.common, *(s["blocks"] for s in world.styles.values())))
    for path, owner, parts in world.part_lists():
        for part in parts:
            for role in (part.get("block"), part.get("trim")):
                if not known(role):
                    yield path, f"'{owner}': жоден стиль не має матеріалу '{role}'"


@check("блоки стилів існують для кожного міста")
def style_blocks_exist(world):
    path = world.shared / "styles.json"
    for c in world.continents:
        for city in c.cities.values():
            blocks = {**world.common, **world.styles.get(city["styleId"], {}).get("blocks", {})}
            for role, code in blocks.items():
                if not code.startswith("wholdworld:"):
                    continue
                code = code.replace("{city}", city["id"])
                for i, side in enumerate(SIDES):
                    real = code.replace("{side}", side).replace("{opposite}", SIDES[i ^ 2]).replace("{axis}", ("ns", "we")[i % 2])
                    if real not in world.codes:
                        yield path, f"матеріал '{role}' міста '{city['id']}': немає блока '{real}'"


@check("кожна назва на карті є обома мовами")
def names_are_translated(world):
    def keys(node):
        if isinstance(node, dict):
            for field, value in node.items():
                if field == "nameKey" and isinstance(value, str):
                    yield value
                else:
                    yield from keys(value)
        elif isinstance(node, list):
            for value in node:
                yield from keys(value)
    for c in world.continents:
        for path, document in ((c.atlas_path, c.atlas), *c.plans.items()):
            for key in set(keys(document)):
                for language, table in world.lang.items():
                    if key.removeprefix("wholdworld:") not in table:
                        yield path, f"назви '{key}' немає в {language}.json"


def validate_world(assets: Path, documents: dict, codes: set[str], lang: dict[str, dict], report) -> int:
    """Запускає всі перевірки. Повертає їх кількість або нуль, якщо карти в модулі немає."""
    worldgen = assets / "worldgen"
    if not (worldgen / "continents").is_dir():
        return 0
    world = World(worldgen, documents, codes, lang)
    for label, function in CHECKS:
        try:
            for path, message in function(world):
                report.error(path, message)
        except KeyError as missing:
            report.error(worldgen, f"у якомусь записі немає обов'язкового поля {missing} (перевірка «{label}»)")
    return len(CHECKS)
