"""Repository, documentation and package contracts; no Windows build execution."""
from collections import Counter
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / 'docs'
SCRIPTS = ROOT / 'scripts'
READMES = (ROOT / 'README.md', DOCS / 'README.ja.md', DOCS / 'README.zh-CN.md')
LANGUAGES = ('', '.ja', '.zh-CN')


def read(path):
    return path.read_text(encoding='utf-8-sig')


def structure(text):
    """Markdown line roles, including fenced code and table columns."""
    roles = []
    fenced = False
    for line in text.splitlines():
        if line.startswith('```'):
            fenced = not fenced
            roles.append(line)
        elif fenced:
            roles.append(('code', line))
        elif not line.strip():
            roles.append('blank')
        elif line.startswith('|'):
            roles.append(('table', line.count('|')))
        elif line.startswith('#'):
            roles.append(line.split(' ', 1)[0])
        elif line.startswith('- '):
            roles.append('bullet')
        elif re.match(r'^\d+\. ', line):
            roles.append('numbered')
        else:
            roles.append('prose')
    return roles


class RepositoryRelease(unittest.TestCase):
    def test_no_bundled_manual(self):
        self.assertFalse(list(ROOT.rglob('AutoKiss_Manual.html')))
        script = read(SCRIPTS / 'build.ps1')
        self.assertNotIn('AutoKiss_Manual.html', script)
        self.assertIn("(Join-Path $targetDistRoot 'LICENSE')", script)
        self.assertNotRegex(script, r'Copy-Item[^\n]+README')

    def test_readme_and_configuration(self):
        plugin = read(ROOT / 'src/AutoKiss/Plugin.cs')
        keys = set(re.findall(r'Bind\(config,\s*\w+,\s*"(\w+)"', plugin))
        self.assertTrue(keys)
        for lang in LANGUAGES:
            config = read(DOCS / f'CONFIGURATION{lang}.md')
            self.assertFalse(keys - set(re.findall(r'`(\w+)`', config)))
        for path in READMES:
            text = read(path)
            for term in ('AutoKiss', 'AutoHSetup', '0.6.0', 'StartDistance', 'EndDistance',
                         'AlwaysKiss', 'Aibu (Tease)', 'Houshi (Serv)', 'Sonyu (Insert)',
                         'v0.5.0', 'com.autokiss.kk.standalone.cfg', 'scripts/build.cmd'):
                self.assertIn(term, text, path)
            for product in ('AutoKiss', 'AutoHSetup'):
                for game in ('KK', 'KKS'):
                    self.assertIn(f'{game}_{product}.dll', text)

    def test_documentation_has_one_entrypoint_per_audience(self):
        self.assertEqual({p.name for p in ROOT.glob('*.md')}, {'README.md'})
        self.assertEqual({p.name for p in DOCS.glob('*.md')}, {
            'README.ja.md', 'README.zh-CN.md',
            *(f'{base}{lang}.md' for base in ('CONFIGURATION', 'DEVELOPMENT') for lang in LANGUAGES),
        })
        for lang in LANGUAGES:
            developer = read(DOCS / f'DEVELOPMENT{lang}.md')
            for term in ('git var GIT_AUTHOR_IDENT', 'git var GIT_COMMITTER_IDENT',
                         'git log --all', 'scripts/verify_release.py', 'SHA256SUMS.txt'):
                self.assertIn(term, developer)

    def test_public_markdown_links_and_no_internal_ledgers(self):
        self.assertFalse(list(DOCS.glob('SELF_REVIEW_*.md')))
        self.assertFalse((DOCS / 'NEXT_RELEASE.md').exists())
        for path in [*ROOT.glob('*.md'), *DOCS.rglob('*.md')]:
            text = read(path)
            self.assertNotIn('AutoKiss_Manual.html', text, str(path))
            self.assertNotIn('CHANGELOG.md', text, str(path))
            for dest in re.findall(r'\[[^\]\n]+\]\(([^)\s]+)\)', text):
                if dest.startswith(('http://', 'https://', '#')):
                    continue
                self.assertTrue((path.parent / dest.split('#', 1)[0]).exists(), (path, dest))

    def test_scripts_are_colocated_and_root_independent(self):
        names = {'build.cmd', 'build.ps1', 'build-all.cmd', 'build-all.ps1', 'verify_release.py'}
        self.assertEqual({p.name for p in SCRIPTS.iterdir() if p.is_file()}, names)
        self.assertFalse(list(ROOT.glob('*.cmd')) + list(ROOT.glob('*.ps1')))
        self.assertFalse((ROOT / 'tests/verify_release.py').exists())
        for name in ('build.ps1', 'build-all.ps1'):
            self.assertIn('$root = Split-Path -Parent $PSScriptRoot', read(SCRIPTS / name))
        self.assertIn("$buildScript = Join-Path $PSScriptRoot 'build.ps1'", read(SCRIPTS / 'build-all.ps1'))
        for name in ('build.cmd', 'build-all.cmd'):
            self.assertIn('%~dp0..\\.dependencies\\', read(SCRIPTS / name))
        self.assertIn('Path(__file__).resolve().parents[1]', read(SCRIPTS / 'verify_release.py'))

    def test_translation_structure_and_literals(self):
        source = read(READMES[0])
        for path in READMES[1:]:
            self.assertEqual(structure(source), structure(read(path)), path)
        for base in ('CONFIGURATION', 'DEVELOPMENT'):
            source = read(DOCS / f'{base}.md')
            for lang in LANGUAGES[1:]:
                path = DOCS / f'{base}{lang}.md'
                translated = read(path)
                self.assertEqual(structure(source), structure(translated), path)
                for index, (a, b) in enumerate(zip(source.splitlines(), translated.splitlines()), 1):
                    self.assertEqual(Counter(re.findall(r'`([^`]+)`', a)),
                                     Counter(re.findall(r'`([^`]+)`', b)), (path, index))
                    if a.startswith('| `'):
                        columns = 3 if a.count('|') == 4 else 2
                        self.assertEqual(a.split('|')[:columns], b.split('|')[:columns], (path, index))
