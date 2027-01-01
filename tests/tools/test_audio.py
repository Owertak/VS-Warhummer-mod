"""Звуки мода та імпортер приватної музики."""
import json
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import import_music_pack  # noqa: E402

ASSETS = ROOT / "src/WarhammerOldWorld/assets/wholdworld"
CONFIG = json.loads((ASSETS / "music/soundscapes.json").read_text(encoding="utf-8"))
FFMPEG = shutil.which("ffmpeg")


def samples(path):
    import numpy as np
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4")


@unittest.skipUnless(FFMPEG, "потрібен ffmpeg")
class GeneratedSoundTest(unittest.TestCase):
    def test_loops_have_no_click_at_the_seam(self):
        import numpy as np
        for loop in CONFIG["loops"]:
            data = samples(ASSETS / f"{loop['file']}.ogg")
            seam, usual = abs(data[0] - data[-1]), np.percentile(np.abs(np.diff(data)), 99.9)
            self.assertLess(seam, max(usual * 3, 0.02), loop["file"])

    def test_nothing_is_silent_or_clipped(self):
        import numpy as np
        for path in [*(ASSETS / "sounds").rglob("*.ogg"), *(ASSETS / "music").glob("wh_battle_*.ogg")]:
            peak = np.abs(samples(path)).max()
            self.assertTrue(0.02 < peak <= 1.1, f"{path.name}: {peak}")

    def test_battle_music_grows_into_a_climax(self):
        import numpy as np
        data = samples(ASSETS / "music/wh_battle_1.ogg")
        quarter = len(data) // 4
        self.assertGreater(np.sqrt(np.mean(data[2 * quarter:3 * quarter] ** 2)), np.sqrt(np.mean(data[:quarter] ** 2)) * 1.1)


class ImporterTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.inbox, self.music = Path(folder.name) / "in", Path(folder.name) / "music"
        self.music.mkdir()
        shutil.copy(ASSETS / "music/soundscapes.json", self.music)

    def themes(self, state):
        config = json.loads((self.music / "soundscapes.json").read_text(encoding="utf-8"))
        return next(s["themes"] for s in config["states"] if s["state"] == state)

    def test_first_run_only_creates_folders(self):
        before = (self.music / "soundscapes.json").read_bytes()
        self.assertEqual(0, import_music_pack.run(self.inbox, self.music, False))
        self.assertTrue((self.inbox / "Skirmish").is_dir() and (self.inbox / "kislev").is_dir())
        self.assertEqual(before, (self.music / "soundscapes.json").read_bytes())

    def test_names_are_safe_for_linux_and_do_not_collide(self):
        a, b = (import_music_pack.file_name(Path(n), "Skirmish", "default") for n in ("Битва 1.mp3", "Битва 2.mp3"))
        self.assertNotEqual(a, b)
        self.assertRegex(a, r"^[a-z0-9_]+$")

    def test_writer_keeps_the_table(self):
        import_music_pack.write(self.music / "copy.json", CONFIG)
        self.assertEqual(CONFIG, json.loads((self.music / "copy.json").read_text(encoding="utf-8")))

    @unittest.skipUnless(FFMPEG, "потрібен ffmpeg")
    def test_track_is_levelled_and_registered(self):
        import_music_pack.run(self.inbox, self.music, False)
        quiet = ["ffmpeg", "-v", "error", "-f", "lavfi", "-i", "sine=f=330:d=6", "-af", "volume=-20dB"]
        subprocess.run([*quiet, str(self.inbox / "kislev/Гімн Кислева.wav")], check=True)
        (self.inbox / "FieldAndVillage/kislev").mkdir()
        subprocess.run([*quiet, str(self.inbox / "FieldAndVillage/kislev/steppe.flac")], check=True)
        (self.inbox / "Skirmish/broken.mp3").write_bytes(b"not music")
        self.assertEqual(1, import_music_pack.run(self.inbox, self.music, False))

        capital, field = self.themes("FactionCapital"), self.themes("FieldAndVillage")
        self.assertRegex(capital["kislev"][0], "^music/import_")
        self.assertEqual(["music/wh_capital_bretonnia"], capital["bretonnia"])
        self.assertEqual(1, len(field["kislev"]))
        self.assertEqual(["music/wh_skirmish_1", "music/wh_skirmish_2"], self.themes("Skirmish")["default"])
        level = float(import_music_pack.measure(self.music / (Path(capital["kislev"][0]).name + ".ogg"))["input_i"])
        self.assertAlmostEqual(import_music_pack.LOUDNESS, level, delta=1)

        import_music_pack.run(self.inbox, self.music, False)
        self.assertEqual(capital, self.themes("FactionCapital"), "повторний запуск не множить записи")


if __name__ == "__main__":
    unittest.main()
