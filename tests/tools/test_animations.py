"""Анімовані форми: кадри посилаються на справжні частини моделі, коло замикається без ривка."""
import json
import unittest
from pathlib import Path

SHAPES = Path(__file__).resolve().parents[2] / "src" / "WarhammerOldWorld" / "assets" / "wholdworld" / "shapes" / "block" / "settlement"
MAX_JOINTS = 36  # рушій дозволяє щонайменше стільки рухомих частин


def names(elements):
    for element in elements:
        yield element["name"]
        yield from names(element.get("children", []))


class AnimatedShapeTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        documents = {path.stem: json.loads(path.read_text(encoding="utf-8")) for path in SHAPES.glob("*.json")}
        cls.shapes = {name: shape for name, shape in documents.items() if "animations" in shape}

    def test_expected_machines_move(self):
        self.assertLessEqual({"windmill_sails", "water_wheel", "harbour_crane", "city_flag", "portcullis_moving"}, self.shapes.keys())

    def test_key_frames_are_valid_for_the_engine(self):
        for name, shape in self.shapes.items():
            known = set(names(shape["elements"]))
            for animation in shape["animations"]:
                frames = [key["frame"] for key in animation["keyframes"]]
                self.assertEqual(sorted(set(frames)), frames, name)
                self.assertLess(frames[-1], animation["quantityframes"], name)
                moved = {part for key in animation["keyframes"] for part in key["elements"]}
                self.assertLessEqual(moved, known, name)
                self.assertLessEqual(len(moved), MAX_JOINTS, name)

    def test_loops_close_without_a_jump(self):
        for name, shape in self.shapes.items():
            for animation in (a for a in shape["animations"] if a["onAnimationEnd"] == "Repeat"):
                first, last = animation["keyframes"][0], animation["keyframes"][-1]
                for part, pose in first["elements"].items():
                    for axis in "XYZ":
                        turn = (pose[f"rotation{axis}"] - last["elements"][part][f"rotation{axis}"] + 180) % 360 - 180
                        self.assertLessEqual(abs(turn), 90, f"{name}/{part}")


if __name__ == "__main__":
    unittest.main()
