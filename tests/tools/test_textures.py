"""Текстури поселень: розмір, варіанти без швів, однаковий результат щоразу."""
import json
import sys
import unittest
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import settlement_textures as paint  # noqa: E402

CITIES = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "worldgen" / "oldworld" / "cities"


class SettlementTextureTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.city = json.loads((CITIES / "altdorf.json").read_text(encoding="utf-8"))
        cls.parts = paint.city_textures(cls.city)

    def test_every_part_is_64_pixels(self):
        self.assertEqual({(64, 64, 3)}, {image.shape for image in self.parts.values()})

    def test_mass_parts_have_at_least_three_looks(self):
        for part in ("wall", "roof", "paving", "lane", "facade"):
            looks = [image for name, image in self.parts.items() if name == part or name.startswith(part + "_")]
            self.assertGreaterEqual(len(looks), 3, part)
            for i, first in enumerate(looks):
                for second in looks[i + 1:]:
                    self.assertGreater(np.abs(first - second).mean(), 1.0, part)

    def test_alternates_join_without_a_seam(self):
        for part, count in paint.ALTERNATES.items():
            for i in range(1, count + 1):
                base, spare = self.parts[part], self.parts[f"{part}_{i}"]
                for edge in (np.s_[0], np.s_[-1], np.s_[:, 0], np.s_[:, -1]):
                    np.testing.assert_allclose(base[edge], spare[edge], atol=1e-6, err_msg=f"{part}_{i}")

    def test_same_city_gives_the_same_picture(self):
        again = paint.city_textures(self.city)
        for name, image in self.parts.items():
            np.testing.assert_array_equal(image, again[name])


if __name__ == "__main__":
    unittest.main()
