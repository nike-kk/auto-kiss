import re
import unittest
from test_product_independence import sources

class R29(unittest.TestCase):
    def test_titles(self):
        for game in ('KK', 'KKS'):
            for product in ('AutoKiss', 'AutoHSetup'):
                code = sources(product, game)['PreHSettingsPanel']
                self.assertNotIn(' - H setup', code)
                self.assertRegex(code, r'DrawWindow,\s*Plugin\.PluginName,')
    def test_debug_advanced(self):
        for game in ('KK', 'KKS'):
            code = sources('AutoKiss', game)['Plugin']
            binds = re.findall(r'Bind\(config, DebugSection,.*?\);', code, re.S)
            self.assertEqual(len(binds), 13)
            self.assertTrue(all('advanced: true' in x for x in binds))
            self.assertIn('Browsable = true', code)
            self.assertNotIn('debugOnly', code)
            self.assertNotIn('OnDebugModeChanged', code)
            self.assertNotIn('DebugSection', sources('AutoHSetup', game)['Plugin'])
