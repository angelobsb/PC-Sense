import importlib.util
import pathlib
import subprocess
import tempfile
import unittest

ROOT = pathlib.Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("version_history", ROOT / "scripts/check_version_history.py")
history = importlib.util.module_from_spec(spec)
spec.loader.exec_module(history)


class VersionHistoryTest(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="pcsense-version-history-")
        self.repo = pathlib.Path(self.temp.name)
        self.git("init", "-q")
        self.git("config", "user.name", "Version Test")
        self.git("config", "user.email", "version-test@example.invalid")
        (self.repo / "src").mkdir()
        self.base = self.commit("3.7.45")

    def tearDown(self):
        self.temp.cleanup()

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.repo), *args], check=True, capture_output=True, text=True).stdout.strip()

    def commit(self, version, state=None):
        (self.repo / "src/NitroControleLite.cs").write_text(f'[assembly: AssemblyVersion("{version}.0")]\n', encoding="utf-8")
        (self.repo / "src/NitroControleLite.manifest").write_text(f'<assembly><assemblyIdentity version="{version}.0" /></assembly>', encoding="utf-8")
        (self.repo / "PROJECT_STATE.md").write_text(f'version: {state or version}\n', encoding="utf-8")
        (self.repo / "CHANGELOG.md").write_text(f'# Historico\n\n## {version} — teste\n', encoding="utf-8")
        self.git("add", ".")
        self.git("commit", "-q", "--allow-empty", "-m", "teste")
        return self.git("rev-parse", "HEAD")

    def test_one_increment(self):
        end = self.commit("3.7.46")
        self.assertEqual(history.check(self.repo, self.base, end), 1)

    def test_all_commits_in_push(self):
        self.commit("3.7.46")
        end = self.commit("3.7.47")
        self.assertEqual(history.check(self.repo, self.base, end), 2)

    def test_repeated_version_rejected(self):
        end = self.commit("3.7.45")
        with self.assertRaises(ValueError):
            history.check(self.repo, self.base, end)

    def test_skipped_patch_rejected(self):
        end = self.commit("3.7.47")
        with self.assertRaises(ValueError):
            history.check(self.repo, self.base, end)

    def test_inconsistent_state_rejected(self):
        end = self.commit("3.7.46", state="3.7.45")
        with self.assertRaises(ValueError):
            history.check(self.repo, self.base, end)

    def test_missing_increment_in_middle_rejected(self):
        self.commit("3.7.46")
        self.commit("3.7.46")
        end = self.commit("3.7.47")
        with self.assertRaises(ValueError):
            history.check(self.repo, self.base, end)


if __name__ == "__main__":
    unittest.main()
