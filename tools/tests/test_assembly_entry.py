"""Source guards for COM dispatch; live Inventor tests require the XPS."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class AssemblyEntryTests(unittest.TestCase):
    def test_batch_dispatches_by_document_type(self):
        source = (ROOT / 'addin/batch/Program.cs').read_text()
        self.assertIn('[STAThread]', source)
        self.assertIn('DocumentTypeEnum.kAssemblyDocumentObject', source)
        self.assertNotIn('doc as PartDocument', source)
        self.assertIn('Documents.Open(part, false)', source)
        self.assertNotIn('OpenWithOptions', source)
        self.assertIn('operation + ": " + ex.ToString()', source)
        self.assertIn('Document.Close(SkipSave=true)', source)

    def test_export_dispatch_uses_enum(self):
        source = (ROOT / 'addin/inventor/ExportService.cs').read_text()
        self.assertIn('doc.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject', source)
        self.assertNotIn('doc is AssemblyDocument', source)

    def test_nested_constraint_context_and_flexible_refusal(self):
        source = (ROOT / 'addin/inventor/AssemblyExtractor.cs').read_text()
        self.assertIn('AssemblyPlacement.Compose(world, local)', source)
        self.assertIn('AssemblyPlacement.ConstraintWorld(record.A, world, path)', source)
        self.assertIn('AssemblyPlacement.ConstraintWorld(record.B, world, path)', source)
        self.assertIn('childFlexible = flexible || occ.Flexible', source)
        self.assertIn('if (flexible) { refusals.Add(path + "/" + constraint.Name', source)
        self.assertNotIn('constraint inside a nested subassembly has no world placement context', source)

    def test_occurrences_dispatch_before_interface_cast(self):
        source = (ROOT / 'addin/inventor/AssemblyExtractor.cs').read_text()
        self.assertNotIn('as AssemblyComponentDefinition', source)
        self.assertNotIn('as PartDocument', source)
        enum = source.index('int type = (int)occ.DefinitionDocumentType')
        guard = source.index('if (type == (int)DocumentTypeEnum.kAssemblyDocumentObject)', enum)
        cast = source.index('(AssemblyComponentDefinition)occ.Definition', guard)
        self.assertLess(enum, guard)
        self.assertLess(guard, cast)
        for operation in ('Occurrences enumeration', 'OccurrencePatterns enumeration',
                          'Constraints enumeration', 'Joints enumeration',
                          'MassProperties', 'Transformation.Cell', 'Extractor.Extract(PartDocument)'):
            self.assertIn(operation, source)
        self.assertIn('"Assembly extraction: " + operation', source)
        self.assertIn('ex.Message, ex)', source)


if __name__ == '__main__':
    unittest.main()
