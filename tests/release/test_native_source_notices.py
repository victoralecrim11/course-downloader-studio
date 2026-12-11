import hashlib
import pathlib
import unittest
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
SOURCE = ROOT / "docs/licenses/libgifcodec-d06d2a6-source.zip"

class NativeSourceNotices(unittest.TestCase):
    def test_exact_source_archive(self):
        self.assertEqual(hashlib.sha256(SOURCE.read_bytes()).hexdigest(),
            "01d038618bccc6f6e7fc6fcc97bd601e2c0c97ea5a8e1a517202f53842f7b510")
        with zipfile.ZipFile(SOURCE) as archive:
            self.assertIsNone(archive.testzip())
            files = {n for n in archive.namelist() if not n.endswith("/")}
            self.assertEqual(files, {"libgifcodec/" + name for name in (
                "LICENSE.md", "README.chromium", "README.md", "SkGifCodec.h",
                "SkGifImageReader.cpp", "SkGifImageReader.h", "SkLibGifCodec.cpp",
                "SkLibGifCodec.h", "libgifcodec.gni")})
            self.assertIn(b"MPL 1.1", archive.read("libgifcodec/SkGifImageReader.cpp"))
    def test_full_license_and_attribution(self):
        self.assertIn("MOZILLA PUBLIC LICENSE", (ROOT / "docs/licenses/MPL-1.1.txt").read_text().upper())
        self.assertIn("work of the FreeType Team", (ROOT / "docs/licenses/NATIVE-SOURCES.md").read_text())
if __name__ == "__main__":
    unittest.main()
