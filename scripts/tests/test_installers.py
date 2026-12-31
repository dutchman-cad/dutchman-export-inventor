"""Installer artwork and shared layout contracts, without Inventor or a Windows desktop."""
import importlib.util
import json
import os
from pathlib import Path
import struct
import unittest
from unittest import mock
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[2]
SPEC = importlib.util.spec_from_file_location("artwork", ROOT / "scripts/installers/artwork.py")
artwork = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(artwork)


class Installer(unittest.TestCase):
    def test_missing_source_fails_before_rendering(self):
        with mock.patch.object(Path, "is_file", return_value=False), mock.patch.object(artwork.subprocess, "run") as run:
            with self.assertRaisesRegex(ValueError, "missing installer artwork"):
                artwork.render(ROOT / ".lane/unused-artwork")
            run.assert_not_called()

    def test_all_artwork_sources_are_valid_svg(self):
        for name in ("icon", "wizard", "wizard-small"):
            tree = ET.parse(ROOT / f"assets/installers/{name}.svg")
            self.assertEqual(tree.getroot().tag, "{http://www.w3.org/2000/svg}svg")

    def test_layout_only_names_our_files_and_never_exports(self):
        layout = json.loads((ROOT / "scripts/install-layout.json").read_text())
        self.assertEqual(layout["addins"], "Autodesk/Inventor {version}/Addins")
        self.assertEqual(len(layout["files"]), len(set(layout["files"])))
        for name in layout["files"]:
            self.assertEqual(Path(name).name, name)
            self.assertTrue(name.startswith("dutchman-export-inventor"))
            self.assertNotIn(Path(name).suffix, (".sc", ".json"))
        self.assertEqual(layout["stateFiles"], ["export-inventor.log", "export-inventor-new-version.json",
                                                  "export-inventor-new-version.json.lock"])

    @unittest.skipUnless(os.environ.get("CI") or (ROOT / ".lane/artwork/wizard.bmp").exists(), "rendered pictures are checked in release CI")
    def test_rendered_pictures_and_icon_have_expected_formats(self):
        output = ROOT / ".lane/artwork"
        for name, width, height in (("wizard", 164, 314), ("wizard-small", 55, 55)):
            for scale, suffix in ((1, ""), (2, "@2x")):
                data = (output / f"{name}{suffix}.bmp").read_bytes()
                self.assertEqual(data[:2], b"BM")
                self.assertEqual(struct.unpack("<ii", data[18:26]), (width * scale, height * scale))
                self.assertEqual(struct.unpack("<I", data[30:34]), (0,))
        data = (output / "installer.ico").read_bytes()
        reserved, kind, count = struct.unpack("<HHH", data[:6])
        self.assertEqual((reserved, kind), (0, 1))
        self.assertGreaterEqual(count, 4)
        for index in range(count):
            entry = struct.unpack("<BBBBHHII", data[6 + index * 16:22 + index * 16])
            size, height = entry[:2]
            length, offset = entry[-2:]
            png = data[offset:offset + length]
            self.assertEqual(png[:8], b"\x89PNG\r\n\x1a\n")
            self.assertEqual(struct.unpack(">II", png[16:24]), (size or 256, height or 256))


if __name__ == "__main__":
    unittest.main()
