import importlib.util
import pathlib
import unittest

path = pathlib.Path(__file__).resolve().parents[2] / "scripts/ci-release-version.py"
spec = importlib.util.spec_from_file_location("release_version", path)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

class VersionTests(unittest.TestCase):
    def test_first_release(self):
        self.assertEqual(module.version_for(["merge", "anchor"], "anchor"), "1.1.1")
    def test_next_commit(self):
        self.assertEqual(module.version_for(["next", "merge", "anchor"], "anchor"), "1.1.2")
    def test_missing_anchor(self):
        with self.assertRaises(ValueError):
            module.version_for(["unrelated"], "anchor")
    def test_overflow(self):
        with self.assertRaises(ValueError):
            module.version_for(["next", "merge", "anchor"], "anchor", (1, 1, 65534))

if __name__ == "__main__":
    unittest.main()
