"""Перевіряє, що tools/validate_world.py справді ловить кожен вид помилок карти.

Беремо справжню карту мода, псуємо одну річ і чекаємо саме на ту помилку.
"""
import copy
import struct
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(ROOT / "tools"))

import validate_assets  # noqa: E402
import validate_world  # noqa: E402

ASSETS = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld"
CONTINENT = ASSETS / "worldgen" / "oldworld"
ATLAS = CONTINENT / "atlas.json"
SHARED = ASSETS / "worldgen" / "settlements"
CHECKS = dict(validate_world.CHECKS)


class WorldValidatorTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        report = validate_assets.Report(ROOT)
        documents = validate_assets.load_json(ROOT, report)
        tables = validate_assets.check_lang(ROOT, documents, report)
        _, cls.codes = validate_assets.check_types(documents, tables, validate_assets.AssetIndex(ROOT, None), report)
        cls.lang = tables["wholdworld"]
        cls.documents = {p: d for p, d in documents.items() if "worldgen" in p.parts}

    def setUp(self):
        self.docs = copy.copy(self.documents)

    def edit(self, path):
        """Документ, який можна псувати, не чіпаючи спільного."""
        self.docs[path] = copy.deepcopy(self.docs[path])
        return self.docs[path]

    def city(self, code):
        return next(c for c in self.edit(ATLAS)["cities"] if c["id"] == code)

    def village(self):
        return self.edit(ATLAS)["villages"][0]

    def plan(self, code):
        return self.edit(CONTINENT / "cities" / f"{code}.json")

    def assert_found(self, label, fragment, **changes):
        world = validate_world.World(ASSETS / "worldgen", self.docs, changes.get("codes", self.codes), changes.get("lang", self.lang))
        messages = [m for _, m in CHECKS[label](world)]
        self.assertTrue(any(fragment in m for m in messages), f"немає '{fragment}' серед {messages[:5]}")

    def test_missing_field_is_reported_instead_of_crashing(self):
        del self.village()["styleId"]
        report = validate_assets.Report(ROOT)
        validate_world.validate_world(ASSETS, self.docs, self.codes, self.lang, report)
        self.assertTrue(any("styleId" in e for e in report.errors), report.errors)

    def test_real_world_passes_every_check(self):
        world = validate_world.World(ASSETS / "worldgen", self.docs, self.codes, self.lang)
        self.assertEqual({}, {label: found for label, f in CHECKS.items() if (found := list(f(world)))})

    def test_there_are_at_least_thirty_kinds_of_checks(self):
        self.assertGreaterEqual(len(validate_assets.ASSET_CHECKS) + len(CHECKS), 30)

    def test_texture_of_wrong_size_or_format(self):
        with tempfile.TemporaryDirectory() as folder:
            block = Path(folder) / "textures" / "block"
            block.mkdir(parents=True)
            (block / "small.png").write_bytes(b"\x89PNG\r\n\x1a\n" + b"\0" * 8 + struct.pack(">II", 16, 16))
            (block / "broken.png").write_bytes(b"not a picture")
            world = validate_world.World(Path(folder) / "worldgen", {}, set(), {})
            self.assertEqual(["розмір 16x16, а має бути 64x64"], [m for _, m in CHECKS["текстура має 64x64"](world)])
            self.assertEqual(["broken.png"], [p.name for p, _ in CHECKS["текстура читається як PNG"](world)])

    def test_too_many_texture_pixels_for_the_atlas(self):
        with tempfile.TemporaryDirectory() as folder:
            block = Path(folder) / "textures" / "block"
            block.mkdir(parents=True)
            header = b"\x89PNG\r\n\x1a\n" + b"\0" * 8
            (block / "fits.png").write_bytes(header + struct.pack(">II", 64, 64))
            rule = CHECKS["текстури блоків уміщаються в безпечний атлас"]
            self.assertEqual([], list(rule(validate_world.World(Path(folder) / "worldgen", {}, set(), {}))))
            (block / "huge.png").write_bytes(header + struct.pack(">II", 4096, 2048))
            self.assertIn("TotalBlockTexturePixels", list(rule(validate_world.World(Path(folder) / "worldgen", {}, set(), {})))[0][1])

    def test_real_textures_leave_room_in_the_atlas(self):
        world = validate_world.World(ASSETS / "worldgen", self.docs, self.codes, self.lang)
        total = validate_world.total_block_texture_pixels(world.textures)
        self.assertGreater(total, 1500 * 64 * 64)
        self.assertLessEqual(total, validate_world.MAX_BLOCK_TEXTURE_PIXELS)

    def test_overlapping_continents(self):
        registry = self.edit(ASSETS / "worldgen" / "continents" / "continents_registry.json")
        registry["continents"][1]["worldBounds"] = registry["continents"][0]["worldBounds"]
        self.assert_found("континенти не накладаються", "ulthuan")

    def test_enabled_continent_without_folder(self):
        self.edit(ASSETS / "worldgen" / "continents" / "continents_registry.json")["continents"][1]["isEnabled"] = True
        self.assert_found("увімкнений континент має карту й атлас", "ulthuan")

    def test_missing_raster(self):
        self.edit(CONTINENT / "manifest.json")["hydrology"] = "no_such_map.png"
        self.assert_found("три карти континенту однакові за розміром", "одного розміру")

    def test_duplicate_settlement(self):
        self.village()["id"] = "altdorf"
        self.assert_found("коди поселень не повторюються", "altdorf")

    def test_province_in_unknown_region(self):
        self.edit(ATLAS)["provinces"][0]["region"] = "atlantis"
        self.assert_found("провінції мають край, породи та клімат", "atlantis")

    def test_city_in_unknown_province(self):
        self.city("nuln")["province"] = "atlantis"
        self.assert_found("місто лежить у відомій провінції", "nuln")

    def test_city_outside_the_map(self):
        self.city("nuln")["at"] = [1.2, 0.5]
        self.assert_found("усе лежить у межах карти", "nuln")

    def test_unknown_style(self):
        self.city("nuln")["styleId"] = "roman"
        self.assert_found("стиль поселення існує", "roman")

    def test_village_without_parent(self):
        self.village()["parent"] = "nowhere"
        self.assert_found("село має місто-господаря", "nowhere")

    def test_village_of_unknown_type(self):
        self.village()["archetype"] = "Spaceport"
        self.assert_found("тип села має план", "Spaceport")

    def test_city_without_villages(self):
        atlas = self.edit(ATLAS)
        atlas["villages"] = [v for v in atlas["villages"] if v["parent"] != "nuln"]
        self.assert_found("біля міста від двох до чотирьох сіл", "'nuln' сіл: 0")

    def test_village_too_far_away(self):
        self.village()["distance"] = 5000
        self.assert_found("до села можна дійти дорогою від міста", "5000")

    def test_road_to_nowhere(self):
        self.edit(ATLAS)["roads"].append({"from": "altdorf", "to": "rome"})
        self.assert_found("тракт з'єднує два відомі поселення, і хоча б одне з них місто", "altdorf-rome")

    def test_road_between_two_villages_is_not_a_highway(self):
        villages = self.edit(ATLAS)["villages"]
        ends = villages[0]["id"], villages[-1]["id"]
        self.edit(ATLAS)["roads"].append({"from": ends[0], "to": ends[1]})
        self.assert_found("тракт з'єднує два відомі поселення, і хоча б одне з них місто", "-".join(ends))

    def test_river_through_a_city_without_port(self):
        self.city("nuln").pop("portSide")
        self.assert_found("річка впадає у відому річку й заходить лише в порти", "nuln")

    def test_shallow_skaven_tunnel(self):
        self.edit(ATLAS)["tunnels"][0]["y"] = 90
        self.assert_found("ходи скавенів лежать у Підземній Імперії", "90")

    def test_colliding_cities(self):
        self.city("nuln")["at"] = next(c["at"] for c in self.docs[ATLAS]["cities"] if c["id"] == "altdorf")
        self.assert_found("поселення не накладаються на жодному розмірі карти", "'altdorf' накладається на 'nuln'")

    def test_city_without_plan(self):
        del self.docs[CONTINENT / "cities" / "nuln.json"]
        self.assert_found("кожне місто має власний план", "cities/nuln.json")

    def test_copied_layout_is_caught_under_a_new_name(self):
        copied = copy.deepcopy(self.docs[CONTINENT / "cities" / "altdorf.json"])
        self.docs[CONTINENT / "cities" / "nuln.json"] = copied | {"id": "nuln"}
        self.assert_found("немає двох міст з однаковим плануванням", "таке саме")
        self.assert_found("місто має власні текстури", "такі самі")

    def test_flagship_without_landmarks(self):
        self.plan("altdorf")["landmarks"] = []
        self.assert_found("флагман має щонайменше дві власні пам'ятки", "altdorf")

    def test_port_without_shipyard(self):
        plan = self.plan("magritta")
        plan["harbours"], plan["landmarks"] = [], []
        self.assert_found("порт має місце для верфі", "magritta")

    def test_unknown_prefab_and_house(self):
        plan = self.plan("altdorf")
        plan["landmarks"][0]["parts"].append({"kind": "Prefab", "id": "ufo"})
        self.assert_found("збірки, фігури й будинки з планів існують", "ufo")
        plan["house"] = "igloo"
        self.assert_found("збірки, фігури й будинки з планів існують", "igloo")

    def test_unknown_material(self):
        self.plan("altdorf")["landmarks"][0]["parts"].append({"kind": "Box", "block": "cheese"})
        self.assert_found("ролі матеріалів є в кожному стилі", "cheese")

    def test_block_missing_for_one_city(self):
        self.assert_found("блоки стилів існують для кожного міста", "city_block-wall-nuln", codes=self.codes - {"wholdworld:city_block-wall-nuln"})

    def test_untranslated_name(self):
        english = {k: v for k, v in self.lang["en"].items() if k != "settlement-altdorf"}
        self.assert_found("кожна назва на карті є обома мовами", "en.json", lang={"uk": self.lang["uk"], "en": english})


if __name__ == "__main__":
    unittest.main()
