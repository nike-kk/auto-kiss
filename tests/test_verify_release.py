"""Executable release-verifier tests; use synthetic archives, not built DLLs."""
import hashlib
from pathlib import Path
import tempfile
import unittest
import warnings
import zipfile
from scripts.verify_release import verify


class ReleaseVerification(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.dist = self.root / 'dist'
        self.dist.mkdir()
        (self.root / 'LICENSE').write_bytes(b'license')
        (self.root / 'src/AutoKiss').mkdir(parents=True)
        (self.root / 'src/AutoKiss/Plugin.cs').write_text('public const string PluginVersion = "1.2.3";')
        self.archives = []
        for product in ('AutoKiss', 'AutoHSetup'):
            for game in ('KK', 'KKS'):
                archive = self.dist / f'{product}_v1.2.3_{game}.zip'
                dll = f'BepInEx/plugins/{product}/{game}_{product}.dll'
                self.archives.append((archive, dll))
                built = self.root / f'src/AutoKiss/bin/{product}/{game}/Release/{game}_{product}.dll'
                built.parent.mkdir(parents=True)
                built.write_bytes(dll.encode('ascii'))
                with zipfile.ZipFile(archive, 'w') as z:
                    z.writestr(dll, built.read_bytes())
                    z.writestr('LICENSE', b'license')
        self.checksums()

    def checksums(self):
        (self.dist / 'SHA256SUMS.txt').write_text(''.join(
            f'{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}\n'
            for p, _ in self.archives if p.exists()))

    def rewrite(self, files):
        with zipfile.ZipFile(self.archives[0][0], 'w') as z:
            for name, data in files:
                z.writestr(name, data)
        self.checksums()

    def test_valid_matrix(self):
        verify(self.root)

    def test_missing_archive(self):
        self.archives[0][0].unlink()
        with self.assertRaises(ValueError):
            verify(self.root)

    def test_invalid_checksum(self):
        with self.archives[0][0].open('ab') as f:
            f.write(b'changed')
        with self.assertRaises(ValueError):
            verify(self.root)

    def test_invalid_archive_contents(self):
        dll = self.archives[0][1]
        valid = [(dll, dll.encode('ascii')), ('LICENSE', b'license')]
        for files in (valid + [('extra.cfg', b'extra')], valid[:-1],
                      [(dll, b''), *valid[1:]], valid + [('AutoKiss_Manual.html', b'obsolete')],
                      [valid[0], ('LICENSE', b'wrong')], valid + [valid[1]],
                      [('BepInEx/plugins/wrong.dll', b'dll'), *valid[1:]]):
            with self.subTest(files=files), warnings.catch_warnings():
                warnings.simplefilter('ignore', UserWarning)
                self.rewrite(files)
                with self.assertRaises(ValueError):
                    verify(self.root)

    def test_duplicate_checksum_line(self):
        p = self.dist / 'SHA256SUMS.txt'
        p.write_text(p.read_text() + p.read_text().splitlines()[0] + '\n')
        with self.assertRaises(ValueError):
            verify(self.root)

    def test_wrong_packaged_dll_with_valid_checksums(self):
        dll = self.archives[0][1]
        self.rewrite([(dll, self.archives[2][1].encode('ascii')), ('LICENSE', b'license')])
        with self.assertRaisesRegex(ValueError, 'DLL.*build output'):
            verify(self.root)

    def test_missing_built_dll(self):
        (self.root / 'src/AutoKiss/bin/AutoKiss/KK/Release/KK_AutoKiss.dll').unlink()
        with self.assertRaisesRegex(ValueError, 'build output'):
            verify(self.root)

    def test_changed_built_dll(self):
        (self.root / 'src/AutoKiss/bin/AutoKiss/KK/Release/KK_AutoKiss.dll').write_bytes(b'changed')
        with self.assertRaisesRegex(ValueError, 'DLL.*build output'):
            verify(self.root)
