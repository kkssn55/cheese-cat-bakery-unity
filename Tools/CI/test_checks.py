import csv
import tempfile
from pathlib import Path
import unittest
from zipfile import ZipFile

from verify_project import ROOT, verify_model, verify_source_sizes
import verify_result


class UiBatchTests(unittest.TestCase):
    def setUp(self):
        manifest = ROOT / 'manifest'
        with (manifest / 'migration.tsv').open(encoding='utf-8', newline='') as src:
            self.rows = list(csv.DictReader(src, delimiter='\t'))[:-2]
        self.names = [s for s in (manifest / 'ui-b1.txt').read_text(encoding='utf-8').splitlines()
                      if s and not s.startswith('#')]
        self.first = next(r for r in self.rows if r['source'] == self.names[0])

    def test_only_21_shipped_images(self):
        verify_source_sizes(self.rows, self.names)
        for changed in (self.names[:-1], self.names + ['www/assets/img/interface/button.webp'],
                        self.names[1:] + [self.names[-1]]):
            with self.assertRaises(ValueError):
                verify_source_sizes(self.rows, changed)

    def test_other_source_or_target_does_not_pass(self):
        for key, value in [('git_blob', '1' * 40), ('target', 'Assets/Art/Interface/interface/dialog.png'),
                           ('bytes', '0')]:
            with self.subTest(key=key):
                original = self.first[key]
                self.first[key] = value
                with self.assertRaises(ValueError):
                    verify_source_sizes(self.rows, self.names)
                self.first[key] = original

    def test_unrelated_inventory_is_still_pinned(self):
        outside = next(r for r in self.rows if r['source'] not in self.names)
        outside['bytes'] = str(int(outside['bytes']) + 1)
        with self.assertRaises(ValueError):
            verify_source_sizes(self.rows, self.names)


class ResultTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)

    def test_split_apk_aab(self):
        for kind, manifest in [('apk', 'AndroidManifest.xml'), ('aab', 'base/manifest/AndroidManifest.xml')]:
            with self.subTest(kind=kind):
                file = self.root / ('CheeseCatBakery.' + kind)
                with ZipFile(file, 'w') as out:
                    out.writestr(manifest, 'test')
                    out.writestr('lib/arm64-v8a/libunity.so', 'test')
                self.assertEqual(verify_result.android(self.root, kind), file.stat().st_size)

    def test_aab_cannot_pass_as_apk(self):
        with ZipFile(self.root / 'app.apk', 'w') as out:
            out.writestr('base/manifest/AndroidManifest.xml', 'test')
            out.writestr('base/lib/arm64-v8a/libunity.so', 'test')
        with self.assertRaises((ValueError, KeyError)):
            verify_result.android(self.root, 'apk')

    def test_no_apk_fails(self):
        with self.assertRaises(ValueError):
            verify_result.android(self.root, 'apk')

    def test_empty_xcode_fails(self):
        project = self.root / 'Unity-iPhone.xcodeproj/project.pbxproj'
        project.parent.mkdir()
        project.touch()
        with self.assertRaises(ValueError):
            verify_result.ios(self.root)

    def test_no_tests_not_green(self):
        result = self.root / 'editmode-results.xml'
        result.write_text('<test-run result="Passed" total="0" passed="0"/>')
        with self.assertRaises(ValueError):
            verify_result.tests(self.root)

    def test_skipped_tests_not_green(self):
        result = self.root / 'editmode-results.xml'
        result.write_text('<test-run result="Passed" total="2" passed="1">'
                          '<test-case result="Passed" fullname="CheeseCat.Boot"/>'
                          '<test-case result="Skipped" fullname="CheeseCat.Art"/></test-run>')
        with self.assertRaises(ValueError):
            verify_result.tests(self.root)

    def test_actual_test_required(self):
        result = self.root / 'editmode-results.xml'
        result.write_text('<test-run result="Passed" total="1" passed="1">'
                          '<test-case result="Passed" fullname="CheeseCat.Boot"/></test-run>')
        self.assertEqual(verify_result.tests(self.root), 1)

    def test_lfs_pointer_must_match_and_is_not_a_model(self):
        row = {'sha256': 'a' * 64, 'bytes': '123', 'target': 'sample.glb'}
        pointer = ('version https://git-lfs.github.com/spec/v1\noid sha256:' +
                   row['sha256'] + '\nsize 123\n').encode()
        self.assertFalse(verify_model(pointer, row, True))
        with self.assertRaises(ValueError):
            verify_model(pointer, row, False)
        with self.assertRaises(ValueError):
            verify_model(pointer, dict(row, bytes='124'), True)
