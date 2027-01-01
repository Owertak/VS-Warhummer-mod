import contextlib
import io
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "tools"))
import build_mods  # noqa: E402


class DeployTests(unittest.TestCase):
    def setUp(self):
        self.root = Path(tempfile.mkdtemp())
        self.archive = self.root / "wholdworld_9.9.9.zip"
        self.archive.write_bytes(b"new mod")

    def run_deploy(self, env):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            target = build_mods.deploy(self.archive, env)
        return target, out.getvalue()

    def test_explicit_folder_wins_and_old_versions_are_removed(self):
        mods = self.root / "mods"
        mods.mkdir()
        (mods / "wholdworld_0.3.1.zip").write_bytes(b"old")
        (mods / "othermod.zip").write_bytes(b"keep")
        target, said = self.run_deploy({"VS_MODS_DIR": str(mods), "APPDATA": str(self.root)})
        self.assertEqual(sorted(p.name for p in mods.iterdir()), ["othermod.zip", "wholdworld_9.9.9.zip"])
        self.assertEqual(target.read_bytes(), b"new mod")
        self.assertIn("[DEPLOYED]", said)

    def test_appdata_then_portable_install_are_searched(self):
        portable = self.root / "game" / "VintagestoryData" / "Mods"
        portable.mkdir(parents=True)
        env = {"APPDATA": str(self.root / "nowhere"), "VS_INSTALL_DIR": str(self.root / "game")}
        self.assertEqual(build_mods.mods_folder(env), portable)
        roaming = self.root / "roaming" / "VintagestoryData" / "Mods"
        roaming.mkdir(parents=True)
        self.assertEqual(build_mods.mods_folder(env | {"APPDATA": str(self.root / "roaming")}), roaming)

    def test_without_a_game_folder_it_skips_softly(self):
        target, said = self.run_deploy({})
        self.assertIsNone(target)
        self.assertIn("[SKIPPED]", said)


if __name__ == "__main__":
    unittest.main()
