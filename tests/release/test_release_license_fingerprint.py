import importlib.util
import pathlib
import tempfile
import unittest

path = pathlib.Path(__file__).resolve().parents[2] / "scripts/release-license-fingerprint.py"
spec = importlib.util.spec_from_file_location("fingerprint", path)
module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(module)

class FingerprintTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = pathlib.Path(self.temp.name)
        self.old_root, self.old_policy = module.ROOT, module.POLICY
        module.ROOT = self.root
        module.POLICY = ("example.csproj", "LICENSE")
        self.win = self.root / "windows"
        self.linux = self.root / "linux"
        for directory in (self.win, self.linux):
            directory.mkdir()
            (directory / "inventory.json").write_text("[]")
        (self.root / "example.csproj").write_text("<Version>1.1.1</Version>")
        (self.root / "LICENSE").write_text("Synthetic license evidence")
    def tearDown(self):
        module.ROOT, module.POLICY = self.old_root, self.old_policy
        self.temp.cleanup()
    def value(self):
        return module.fingerprint(self.win, self.linux)
    def test_patch_does_not_require_new_approval(self):
        before = self.value()
        (self.root / "example.csproj").write_text("<Version>1.1.2</Version>")
        self.assertEqual(before, self.value())
    def test_dependency_change_requires_review(self):
        before = self.value()
        (self.linux / "inventory.json").write_text('[{"version":"2"}]')
        self.assertNotEqual(before, self.value())
    def test_notice_change_requires_review(self):
        before = self.value()
        (self.root / "LICENSE").write_text("Changed notice")
        self.assertNotEqual(before, self.value())
    def test_missing_inventory_rejected(self):
        (self.win / "inventory.json").unlink()
        with self.assertRaises(ValueError):
            self.value()

if __name__ == "__main__":
    unittest.main()
