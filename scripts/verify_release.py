"""Verify the four release ZIPs against the source tree (Python standard library)."""
import hashlib
from pathlib import Path
import re
import zipfile


def verify(root):
    root = Path(root)
    dist = root / 'dist'
    source = (root / 'src/AutoKiss/Plugin.cs').read_text(encoding='utf-8-sig')
    version = re.search(r'public const string PluginVersion = "([0-9]+\.[0-9]+\.[0-9]+)";', source)
    if not version:
        raise ValueError('PluginVersion not found')
    expected = {
        f'{product}_v{version[1]}_{game}.zip': (
            f'BepInEx/plugins/{product}/{game}_{product}.dll',
            root / f'src/AutoKiss/bin/{product}/{game}/Release/{game}_{product}.dll')
        for product in ('AutoKiss', 'AutoHSetup') for game in ('KK', 'KKS')
    }
    checksums = {}
    for line in (dist / 'SHA256SUMS.txt').read_text(encoding='ascii').splitlines():
        match = re.fullmatch(r'([0-9a-fA-F]{64})  (.+)', line)
        if not match or match[2] in checksums:
            raise ValueError('Invalid or duplicate checksum line')
        checksums[match[2]] = match[1].lower()
    if checksums.keys() != expected.keys():
        raise ValueError('Checksum list does not contain exactly the expected four archives')
    shared = {'LICENSE': (root / 'LICENSE').read_bytes()}
    for name, (dll, built) in expected.items():
        archive = dist / name
        if not archive.is_file() or hashlib.sha256(archive.read_bytes()).hexdigest() != checksums[name]:
            raise ValueError(f'Missing archive or checksum mismatch: {name}')
        with zipfile.ZipFile(archive) as z:
            # Windows Compress-Archive may write backslashes in entry names.
            files = {}
            seen = set()
            for entry in z.infolist():
                path = entry.filename.replace('\\', '/')
                if path in seen:
                    raise ValueError(f'Duplicate entry in {name}: {path}')
                seen.add(path)
                if path.endswith('/'):
                    if not any(p.startswith(path) for p in (dll, *shared)):
                        raise ValueError(f'Unexpected directory in {name}: {path}')
                    continue
                files[path] = entry
            if files.keys() != {dll, *shared}:
                raise ValueError(f'Unexpected or missing files in {name}')
            packaged_dll = z.read(files[dll])
            if not packaged_dll:
                raise ValueError(f'Empty DLL in {name}')
            if not built.is_file() or packaged_dll != built.read_bytes():
                raise ValueError(f'DLL does not match Release build output in {name}')
            for path, data in shared.items():
                if z.read(files[path]) != data:
                    raise ValueError(f'{path} does not match source in {name}')


if __name__ == '__main__':
    verify(Path(__file__).resolve().parents[1])
    print('Four release archives verified.')
