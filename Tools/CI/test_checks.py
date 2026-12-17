import tempfile
from pathlib import Path
import unittest
from zipfile import ZipFile

from verify_project import verify_model
import verify_result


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
