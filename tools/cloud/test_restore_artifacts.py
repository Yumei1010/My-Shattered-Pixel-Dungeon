import hashlib
import stat
import tempfile
import unittest
import zipfile
from pathlib import Path
from unittest.mock import patch

import restore_artifacts as evidence


class RestoreTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.repo = self.root / "repo"
        self.repo.mkdir()
        self.dest = self.repo / "artifacts/p5"
        self.files = {"Steam-Sewers-01/index.html": b"steam", "Steam-Sewers-01/frames/0001.jpg": b"frame",
                      "Audit-01/viewer/index.html": b"audit", "P5-07-R9.zip": b"fixture"}
        digest = hashlib.sha256(b"fixture").hexdigest()
        self.enterContext(patch.object(evidence, "R9_SHA256", digest))

    def archive(self, extra=None):
        path = self.root / "migration.zip"
        with zipfile.ZipFile(path, "w") as archive:
            for name, data in self.files.items():
                archive.writestr("game/artifacts/p5/" + name, data)
            if extra:
                archive.writestr(extra, b"ignored")
        return path

    def test_zip_and_directory_are_repeatable_and_selective(self):
        self.files["other/stuff"] = b"skip"
        added = evidence.restore(self.archive("game/config.txt"), self.repo)
        self.assertCountEqual(added, evidence.ITEMS)
        self.assertCountEqual([p.name for p in self.dest.iterdir()], evidence.ITEMS)
        self.assertEqual((self.dest / "Steam-Sewers-01/frames/0001.jpg").read_bytes(), b"frame")
        self.assertEqual(evidence.restore(self.repo, self.repo), [])
        (self.dest / evidence.R9).unlink()
        self.assertEqual(evidence.restore(self.archive(), self.repo), [evidence.R9])

    def test_validation_precedes_installation(self):
        for invalid in ("Steam-Sewers-01/index.html", "Audit-01/viewer/index.html", evidence.R9):
            with self.subTest(invalid=invalid), patch.dict(self.files, {invalid: b""}):
                with self.assertRaises(ValueError):
                    evidence.restore(self.archive(), self.repo)
                self.assertFalse(self.dest.exists())

    def test_late_conflict_preserves_prior_files(self):
        self.dest.mkdir(parents=True)
        old = self.dest / evidence.R9
        old.write_bytes(b"old")
        with self.assertRaisesRegex(ValueError, "differs"):
            evidence.restore(self.archive(), self.repo)
        self.assertEqual(list(self.dest.iterdir()), [old])
        self.assertEqual(old.read_bytes(), b"old")

    def test_archive_rejects_traversal_symlinks_and_mixed_roots(self):
        link = zipfile.ZipInfo("game/artifacts/p5/Steam-Sewers-01/link")
        link.external_attr = (stat.S_IFLNK | 0o777) << 16
        for bad in (link, "game/artifacts/p5/Audit-01/../../outside", "other/artifacts/p5/Audit-01/a"):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                evidence.restore(self.archive(bad), self.repo)
        self.assertFalse(self.dest.exists())

    def test_directory_and_destination_symlinks_rejected(self):
        folder = self.root / "input"
        folder.mkdir()
        (folder / evidence.STEAM).symlink_to(self.repo)
        with self.assertRaisesRegex(ValueError, "symlink"):
            evidence.restore(folder, self.repo)
        (self.repo / "artifacts").symlink_to(folder)
        with self.assertRaisesRegex(ValueError, "symlink"):
            evidence.restore(self.archive(), self.repo)
        self.assertFalse((folder / "p5").exists())


if __name__ == "__main__":
    unittest.main()
