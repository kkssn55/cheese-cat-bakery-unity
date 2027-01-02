"""Test UI rechecks without a network connection or access to a runner's credentials."""
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path


@unittest.skipUnless(sys.platform.startswith("linux"), "Linux-only Actions capture job")
class PublishedScreens(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        tools = self.root / "Tools" / "CI"
        tools.mkdir(parents=True)
        script = "Tools/CI/compare_runs.sh"
        shutil.copyfile(Path(__file__).with_name("compare_runs.sh"), self.root / script)
        self.command = ["bash", script]
        # Each archive has a short last part. A fake gh accepts only the same
        # two runs, names and numeric artifact IDs used in this local fixture.
        fake = self.root / "gh"
        fake.write_text("""#!/usr/bin/env bash
set -euo pipefail
test "$1" = api
case "$2" in
    repos/owner/game/actions/runs/10)
        printf '%040d\\t.github/workflows/ci.yml\\n' 1 ;;
    repos/owner/game/actions/runs/20)
        printf '%040d\\t.github/workflows/ios-launch.yml\\n' "${REVISION:-1}" ;;
    repos/owner/game/actions/runs/10/artifacts\\?per_page=100)
        [[ "$4" = *'"reference-interface"'* ]]
        printf '103\\tsha256:%s\\t17\\n' "$(printf 'reference gallery' | sha256sum | cut -c1-64)" ;;
    repos/owner/game/actions/runs/20/artifacts\\?per_page=100)
        if [[ "$4" = *'"ios-tablet-interface"'* ]]; then
            printf '205\\tsha256:%s\\t14\\n' "$(printf 'tablet gallery' | sha256sum | cut -c1-64)"
        else
            [[ "$4" = *'"ios-interface"'* ]]
            printf '204\\tsha256:%s\\t13\\n' "$(printf 'phone gallery' | sha256sum | cut -c1-64)"
        fi ;;
    repos/owner/game/actions/artifacts/103/zip)
        printf 'reference gallery' ;;
    repos/owner/game/actions/artifacts/204/zip)
        printf '%s' "${PHONE:-phone gallery}" ;;
    repos/owner/game/actions/artifacts/205/zip)
        printf 'tablet gallery' ;;
    *) exit 3 ;;
esac
""")
        fake.chmod(0o700)
        (tools / "compare_interface.py").write_text(
            'import sys\nfrom pathlib import Path\n'
            'assert Path(sys.argv[1]).read_bytes() == b"reference gallery"\n'
            'tablet = Path(sys.argv[2]).name == "ios-tablet-interface.zip"\n'
            'assert Path(sys.argv[2]).read_bytes() == (b"tablet gallery" if tablet else b"phone gallery")\n'
            'assert sys.argv[4:] == ["--phone-size", "2360x1640" if tablet else "2622x1206"]\n'
            'Path(sys.argv[3]).write_text("all frames")\n')

    def check(self, runs="10,20", *device, **env):
        return subprocess.run([*self.command, runs, "pair", *device], cwd=self.root, capture_output=True,
                              env={"GITHUB_REPOSITORY": "owner/game", "PATH": str(self.root) + ":" + os.environ["PATH"],
                                   **env}, text=True, timeout=10)

    def test_reassembles_each_archive_byte_for_byte_and_exports_its_origin(self):
        result = self.check()
        self.assertEqual(result.returncode, 0, result.stderr)
        root = self.root / "pair"
        hashes = (root / "report/parts.sha256").read_text().splitlines()
        self.assertEqual(len(hashes), 5)
        for line in hashes:
            digest, name = line.split()
            self.assertEqual(hashlib.sha256((root / name).read_bytes()).hexdigest(), digest)
        for name, count, reference in (("reference", 2, b"reference gallery"), ("ios", 3, b"phone gallery")):
            parts = sorted(root.glob(f"{name}-interface.zip.?"))
            self.assertEqual(len(parts), count)
            self.assertEqual(b"".join(p.read_bytes() for p in parts), reference)
        self.assertEqual((root / "report/metrics.tsv").read_text(), "all frames")
        sources = (root / "report/sources.tsv").read_text().splitlines()
        self.assertEqual([s.split("\t")[2] for s in sources], ["artifact", "103", "204"])
        self.assertNotEqual(self.check().returncode, 0)

    def test_tablet_uses_its_own_archive_digest_and_pixel_size(self):
        result = self.check("10,20", "ios-tablet-interface")
        self.assertEqual(result.returncode, 0, result.stderr)
        folder = self.root / "pair"
        parts = sorted(folder.glob("ios-tablet-interface.zip.?"))
        self.assertEqual(len(parts), 3)
        self.assertEqual(b"".join(p.read_bytes() for p in parts), b"tablet gallery")
        self.assertFalse((folder / "ios-interface.zip").exists())
        self.assertIn("\t205\tios-tablet-interface\t14\n", (folder / "report/sources.tsv").read_text())

    def test_unknown_gallery_is_rejected_before_creating_output(self):
        result = self.check("10,20", "ios-launch-ipad-a16")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Unknown iOS gallery", result.stderr)
        self.assertFalse((self.root / "pair").exists())

    def test_invalid_run_parameters_never_start_a_download(self):
        for runs in ("0,1", "10,-20", "10,20,30", "10,20\n", "10,20;false"):
            with self.subTest(runs=runs):
                self.assertNotEqual(self.check(runs).returncode, 0)
                self.assertFalse((self.root / "pair").exists())

    def test_runs_on_different_commits_do_not_match(self):
        result = self.check(REVISION="2")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("different commits", result.stderr)
        self.assertFalse((self.root / "pair/report/metrics.tsv").exists())

    def test_same_size_changed_payload_is_rejected_before_reporting(self):
        result = self.check(PHONE="other gallery")
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("ios-interface.zip: FAILED", result.stdout)
        self.assertFalse((self.root / "pair/report/metrics.tsv").exists())
