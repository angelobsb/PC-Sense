import importlib.util
import pathlib
import subprocess
import tempfile
import unittest
from unittest import mock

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

    def test_versions_are_read_once_per_commit(self):
        middle = self.commit("3.7.46")
        end = self.commit("3.7.47")
        with mock.patch.object(history, "version_at", wraps=history.version_at) as read:
            self.assertEqual(history.check(self.repo, self.base, end), 2)
        self.assertEqual([call[0][1] for call in read.call_args_list], [self.base, middle, end])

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

    def test_new_branch_checks_only_latest_commit_and_its_parent(self):
        self.commit("3.7.46")
        end = self.commit("3.7.47")
        self.assertEqual(history.check(self.repo, "0" * 40, end), 1)

    def test_first_invalid_commit_is_reported_in_order(self):
        first = self.commit("3.7.45")
        self.commit("3.7.45")
        end = self.commit("3.7.46")
        with self.assertRaises(ValueError) as error:
            history.check(self.repo, self.base, end)
        self.assertIn(first[:12], str(error.exception))


if __name__ == "__main__":
    unittest.main()
