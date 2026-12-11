"""Interop source guards; geometry and mass agreement require Inventor replay."""
from pathlib import Path
import unittest

SOURCE = (Path(__file__).resolve().parents[2] / 'addin/inventor/Extractor.cs').read_text()
PROFILE = SOURCE[SOURCE.index('        private IList<Region> ReadProfile(Profile profile, out SketchBuilder sketch, out PlanarSketch planar,'):SOURCE.index('        private string Operation')]
REVOLVE = SOURCE[SOURCE.index('        private JObj ReadRevolve'):SOURCE.index('        private JObj ReadFillet')]


class RevolveReadTests(unittest.TestCase):
    def test_profile_uses_selected_indexed_paths_and_curve_discriminator(self):
        self.assertIn('ProfilePath path = profile[i]', PROFILE)
        self.assertIn('ProfileEntity pe = path[j]', PROFILE)
        self.assertEqual(PROFILE.count('pe.Curve;'), 1)
        self.assertIn('if (curve == null)', PROFILE)
        for kind, cast in [('kLineSegmentCurve2d', '(LineSegment2d)curve'),
                           ('kCircularArcCurve2d', '(Arc2d)curve'),
                           ('kCircleCurve2d', '(Circle2d)curve')]:
            self.assertIn(kind, PROFILE)
            self.assertIn(cast, PROFILE)
        self.assertNotIn('pe.Curve as', PROFILE)
        self.assertNotIn('StartSketchPoint.Geometry', PROFILE)
        self.assertIn('loop.Pieces.Add', PROFILE)

    def test_axis_uses_geometry_and_checks_sketch(self):
        self.assertIn('axis.Geometry', REVOLVE)
        self.assertIn('axisSketch.Name != sk.Name', REVOLVE)
        self.assertNotIn('StartSketchPoint.Geometry', REVOLVE)

    def test_extents_are_typed_and_secondary_type_checked_first(self):
        self.assertNotIn('PathCompatibility.Read', REVOLVE)
        self.assertNotIn('Extent2', REVOLVE)
        self.assertIn('(AngleExtent)f.Extent', REVOLVE)
        self.assertLess(REVOLVE.index('f.ExtentTwoType !='), REVOLVE.index('(AngleExtent)f.ExtentTwo'))
        for direction in ['kPositiveExtentDirection', 'kNegativeExtentDirection', 'kSymmetricExtentDirection']:
            self.assertIn(direction, REVOLVE)
        self.assertIn('extent.Angle', REVOLVE)
        self.assertIn('extentTwo.Angle', REVOLVE)


if __name__ == '__main__':
    unittest.main()
