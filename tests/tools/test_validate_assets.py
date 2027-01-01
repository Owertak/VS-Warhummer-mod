"""Перевіряє, що tools/validate_assets.py справді ловить кожен вид помилок.

    python -m unittest discover -s tests/tools
"""
import copy
import json
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent.parent
sys.path.insert(0, str(ROOT / "tools"))

import validate_assets  # noqa: E402

SHAPE = {
    "textureWidth": 16, "textureHeight": 16, "textures": {"steel": "item/steel"},
    "elements": [{"name": "blade", "from": [0, 0, 0], "to": [1, 8, 1],
                  "faces": {"north": {"texture": "#steel", "uv": [0, 0, 1, 8]}}}],
}


class ValidatorTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.mod = self.root / "src" / "Mod"
        self.assets = self.mod / "assets" / "wholdworld"
        for language in ("uk", "en"):
            self.write(self.assets / "lang" / f"{language}.json", {
                "item-sword": "x", "hello": "{0}", "playstyle-w": "W", "playstyle-desc-w": "D"})
            self.write(self.mod / "assets" / "game" / "lang" / f"worldconfig-{language}.json",
                       {"playstyle-w": "W", "playstyle-desc-w": "D"})
        self.write(self.mod / "worldconfig.json", {"playstyles": [{"code": "w", "langCode": "w"}]})
        self.write(self.assets / "itemtypes" / "sword.json", {
            "code": "sword", "shape": {"base": "item/sword"}, "guiTransform": {"scale": 1},
            "creativeinventory": {"wholdworld": ["*"]}})
        self.write(self.assets / "shapes" / "item" / "sword.json", SHAPE)
        texture = self.assets / "textures" / "item" / "steel.png"
        texture.parent.mkdir(parents=True)
        texture.write_bytes(b"")

    def write(self, path, content):
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(content if isinstance(content, str) else json.dumps(content), encoding="utf-8")

    def soundscape(self, channels):
        self.write(self.assets / "music" / "soundscapes.json", {
            "version": 1, "states": [], "calls": [], "signals": {},
            "loops": [{"kind": "Market", "file": "sounds/market", "volume": 1, "range": 50}]})
        if channels:
            (self.assets / "sounds").mkdir(exist_ok=True)
            (self.assets / "sounds" / "market.ogg").write_bytes(b"OggS" + b"\0" * 24 + b"\x01vorbis" + b"\0" * 4 + bytes([channels]) + b"\0" * 20)

    def test_missing_sound(self):
        self.soundscape(0)
        self.assert_error("немає файла sounds/market.ogg")

    def test_stereo_sound_with_a_place_in_the_world(self):
        self.soundscape(2)
        self.assert_error("має бути моно")

    def assert_error(self, fragment):
        errors, _ = validate_assets.validate(self.root)
        self.assertTrue(any(fragment in e for e in errors), f"немає '{fragment}' серед {errors}")

    def write_shape(self, change):
        shape = copy.deepcopy(SHAPE)
        change(shape)
        self.write(self.assets / "shapes" / "item" / "sword.json", shape)

    def test_valid_mod_has_no_errors(self):
        self.assertEqual([], validate_assets.validate(self.root)[0])

    def test_item_missing_from_the_mod_tab(self):
        self.write(self.assets / "itemtypes" / "sword.json", {
            "code": "sword", "shape": {"base": "item/sword"}, "guiTransform": {"scale": 1},
            "creativeinventory": {"general": ["*"]}})
        self.assert_error("немає у вкладці мода")

    def test_missing_translation(self):
        self.write(self.assets / "lang" / "en.json", {"item-sword": "x"})
        self.assert_error("en.json: немає ключа 'hello'")

    def test_different_placeholders(self):
        self.write(self.assets / "lang" / "en.json",
                   {"item-sword": "x", "hello": "{1}", "playstyle-w": "W", "playstyle-desc-w": "D"})
        self.assert_error("різні підстановки")

    def test_key_used_in_code_but_not_translated(self):
        self.write(self.mod / "A.cs", 'var a = Lang.Get("wholdworld:bye");')
        self.assert_error("ключа 'wholdworld:bye' немає в uk.json")

    def test_key_used_in_data_but_not_translated(self):
        self.write(self.mod / "data" / "a.json", [{"nameKey": "wholdworld:bye"}])
        self.assert_error("ключа 'wholdworld:bye' немає в en.json")

    def test_playstyle_without_menu_text(self):
        self.write(self.mod / "assets" / "game" / "lang" / "worldconfig-uk.json", {})
        self.assert_error("немає ключа 'playstyle-w'")

    def test_hardcoded_ui_text(self):
        self.write(self.mod / "A.cs", 'player.ShowChatMessage("Hello there");')
        self.assert_error("захардкоджений текст")

    def test_cyrillic_literal_is_an_error_but_a_comment_is_not(self):
        self.write(self.mod / "A.cs", "// Коментар\n/* \"Блок\" */")
        self.assertEqual([], validate_assets.validate(self.root)[0])
        self.write(self.mod / "A.cs", 'var a = "Привіт";')
        self.assert_error("перенесіть його в локалізацію")

    def test_windows_path(self):
        self.write(self.mod / "A.cs", 'var a = @"D:\\Games\\x";')
        self.assert_error("локальний шлях Windows")

    def test_missing_shape_file(self):
        self.write(self.assets / "itemtypes" / "sword.json", {"code": "sword", "shape": {"base": "item/axe"}})
        self.assert_error("немає файлу 'wholdworld:shapes/item/axe.json'")

    def test_missing_texture_of_one_variant(self):
        self.write(self.assets / "itemtypes" / "sword.json", {
            "code": "sword", "variantgroups": [{"code": "m", "states": ["steel", "gold"]}],
            "texture": {"base": "item/{m}"}})
        self.assert_error("textures/item/gold.png")
        self.assert_error("немає назви 'item-sword-gold'")

    def test_shape_without_elements(self):
        self.write_shape(lambda s: s.update(elements=[]))
        self.assert_error("не має списку elements")

    def test_shape_with_unknown_texture_code(self):
        self.write_shape(lambda s: s["elements"][0]["faces"]["north"].update(texture="#gold"))
        self.assert_error("невідома текстура '#gold'")

    def test_shape_with_uv_outside_the_texture(self):
        self.write_shape(lambda s: s["elements"][0]["faces"]["north"].update(uv=[0, 0, 1, 17]))
        self.assert_error("виходить за межі текстури")

    def test_inverted_element_inside_children(self):
        child = {"name": "tip", "from": [2, 0, 0], "to": [1, 1, 1], "faces": {}}
        self.write_shape(lambda s: s["elements"][0].update(children=[child]))
        self.assert_error("елемент 'tip' вивернутий")

    def write_board(self, **changes):
        self.write(self.assets / "blocktypes" / "board.json", {
            "creativeinventory": {"wholdworld": ["*-north"]}, "code": "board", "shape": {"base": "item/sword"}, "guiTransformByType": {"*-north": {}, "*": {"scale": 1}},
            "variantgroups": [{"code": "side", "loadFromProperties": "game:abstract/horizontalorientation"}], **changes})

    def write_names(self, *names):
        for language in ("uk", "en"):
            path = self.assets / "lang" / f"{language}.json"
            self.write(path, {**json.loads(path.read_text(encoding="utf-8")), **{name: "x" for name in names}})

    def test_every_side_of_an_oriented_block_needs_a_name(self):
        self.write_board(guiTransform={"scale": 1}, guiTransformByType={})
        self.write_names("block-board-north", "block-board-east", "block-board-south")
        self.assert_error("немає назви 'block-board-west' у uk.json")

    def test_wildcard_name_covers_all_sides(self):
        self.write_board(guiTransform={"scale": 1}, guiTransformByType={})
        self.write_names("block-board-*")
        self.assertEqual([], validate_assets.validate(self.root)[0])

    def test_model_without_gui_transform(self):
        self.write_board()
        self.write_names("block-board-*")
        self.assert_error("'board-north' має модель, але не має guiTransform")

    def test_unknown_variant_property(self):
        self.write_board(variantgroups=[{"code": "wood", "loadFromProperties": "game:block/wood"}])
        self.assert_error("невідома група варіантів")

    def test_recipe_with_unknown_item(self):
        self.write(self.assets / "recipes" / "grid" / "a.json", {
            "ingredientPattern": "A", "width": 1, "height": 1,
            "ingredients": {"A": {"type": "item", "code": "game:stick"}},
            "output": {"type": "item", "code": "wholdworld:axe"}})
        self.assert_error("невідомий предмет 'wholdworld:axe'")

    def test_recipe_pattern_must_match_ingredients(self):
        self.write(self.assets / "recipes" / "grid" / "a.json", {
            "ingredientPattern": "AB", "width": 2, "height": 1,
            "ingredients": {"A": {"type": "item", "code": "game:stick"}},
            "output": {"type": "item", "code": "wholdworld:sword"}})
        self.assert_error("не збігається з інгредієнтами")

    def write_smithing(self, *layers):
        self.write(self.assets / "recipes" / "smithing" / "a.json", {
            "ingredient": {"type": "item", "code": "game:ingot-iron"}, "pattern": list(layers),
            "output": {"type": "item", "code": "wholdworld:sword"}})

    def test_smithing_recipe_with_equal_layers_is_valid(self):
        self.write_smithing(["##", "#_"], ["##", "__"])
        self.assertEqual([], validate_assets.validate(self.root)[0])

    def test_smithing_layers_must_have_the_same_size(self):
        self.write_smithing(["##", "##"], ["###", "###"])
        self.assert_error("шари рецепта мають бути однаковими")

    def test_smithing_recipe_is_at_most_six_layers_high(self):
        self.write_smithing(*[["#"]] * 7)
        self.assert_error("вміщатися по висоті")

    def test_data_table_with_unknown_item(self):
        self.write(self.mod / "data" / "goods.json", [{"parts": [{"code": "wholdworld:axe"}]}])
        self.assert_error("у таблиці невідомий предмет 'wholdworld:axe'")


if __name__ == "__main__":
    unittest.main()
