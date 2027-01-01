"""Культурний пак: текстури чіткі й без шуму, силуети культур різні, генерація повторюється."""
import sys
import unittest
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import shape_render  # noqa: E402
from culture.table import CULTURES, CUBES  # noqa: E402
from culture.tiles import culture_textures  # noqa: E402

SHAPES = ROOT / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "shapes" / "block" / "culture"


def luminance(image):
    return image @ np.array([0.299, 0.587, 0.114])


def silhouette(culture, piece):
    """Маска моделі з ракурсу камери: де є хоч щось, окрім тла."""
    scene = shape_render.Scene(96, 96, 34, center=(0.5, 0.75, 0.5))
    scene.shape(f"block/culture/{culture}/{piece}")
    return scene.depth > -1e8


class CultureTextureTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.tiles = {c.id: culture_textures(c) for c in CULTURES}

    def test_every_tile_is_64_pixels_with_visible_detail(self):
        for culture, tiles in self.tiles.items():
            for name, image in tiles.items():
                self.assertEqual((64, 64, 3), image.shape, f"{culture}/{name}")
                self.assertGreater(luminance(image).std(), 3.0, f"{culture}/{name} майже однотонна")

    def test_tiles_are_not_noise(self):
        """Шум це пікселі, що різко відрізняються від усіх чотирьох сусідів."""
        for culture, tiles in self.tiles.items():
            for name, image in tiles.items():
                light = luminance(image)
                steps = np.stack([np.abs(light - np.roll(light, shift, axis)) for shift in (1, -1) for axis in (0, 1)])
                self.assertLess((steps.min(0) > 24).mean(), 0.06, f"{culture}/{name}")

    def test_cultures_do_not_share_a_cube_tile(self):
        for part, _, _ in CUBES:
            for i, first in enumerate(CULTURES):
                for second in CULTURES[i + 1:]:
                    difference = np.abs(self.tiles[first.id][part] - self.tiles[second.id][part]).mean()
                    self.assertGreater(difference, 2.0, f"{part}: {first.id} і {second.id}")

    def test_same_culture_gives_the_same_picture(self):
        again = culture_textures(CULTURES[0])
        for name, image in self.tiles[CULTURES[0].id].items():
            np.testing.assert_array_equal(image, again[name])


class CultureShapeTest(unittest.TestCase):
    def test_furniture_silhouettes_differ_between_cultures(self):
        """Стілець і трон мають різнитися формою, а не лише кольором."""
        for piece in ("chair", "throne", "shelf", "finial"):
            masks = {c.id: silhouette(c.id, piece) for c in CULTURES}
            for i, first in enumerate(CULTURES):
                for second in CULTURES[i + 1:]:
                    a, b = masks[first.id], masks[second.id]
                    self.assertLess((a & b).sum() / (a | b).sum(), 0.97, f"{piece}: {first.id} і {second.id}")


if __name__ == "__main__":
    unittest.main()
