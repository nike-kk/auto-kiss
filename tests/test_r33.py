import unittest
from test_product_independence import sources

class R33(unittest.TestCase):
    def test_version(self):
        for game in ('KK', 'KKS'):
            for product in ('AutoKiss', 'AutoHSetup'):
                self.assertIn('PluginVersion = "0.6.0"', sources(product, game)['Plugin'])

    def test_distance_panel(self):
        for game in ('KK', 'KKS'):
            code = sources('AutoKiss', game)['PreHSettingsPanel']
            self.assertIn('DrawDistance(_config.StartDistance, "StartDistance")', code)
            self.assertIn('DrawDistance(_config.EndDistance, "EndDistance")', code)
            self.assertIn('0.01f', code)
            self.assertIn('entry.Description.AcceptableValues.Clamp', code)
            self.assertNotIn('DrawDistance(', sources('AutoHSetup', game)['PreHSettingsPanel'])

    def test_setup_mode_labels(self):
        for game in ('KK', 'KKS'):
            setup = sources('AutoHSetup', game)
            for index, label in enumerate(('Aibu (Tease)', 'Houshi (Serv)', 'Sonyu (Insert)')):
                self.assertIn(f'case {index}: return "{label}";', setup['HPositionCatalog'])
            self.assertIn('"Aibu (Tease) -> Sonyu (Insert)"', setup['PreHSettingsPanel'])
            self.assertIn('"Sonyu (Insert) target"', setup['PreHSettingsPanel'])
            self.assertIn('"Sonyu (Insert) in "', setup['HSceneSetupOverlay'])
            self.assertIn('displayName: "Auto transition: Aibu (Tease) -> Sonyu (Insert)"', setup['Plugin'])
            self.assertIn('"SonyuTargetPositionId"', setup['Plugin'])

    def test_distance_section_heading(self):
        for game in ('KK', 'KKS'):
            code = sources('AutoKiss', game)['PreHSettingsPanel']
            self.assertIn('DrawSectionHeader("Kiss Distance (Camera-to-Mouth)");', code)
            self.assertNotIn('DrawSectionHeader("Distance");', code)
            self.assertNotIn('Kiss Distance (Camera-to-Mouth)', sources('AutoHSetup', game)['PreHSettingsPanel'])
