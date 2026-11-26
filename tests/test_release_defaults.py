"""Fresh-install defaults and legacy configuration identity (static contracts)."""
import re
import unittest
from test_product_independence import sources

class ReleaseDefaults(unittest.TestCase):
    def test_requested_defaults_for_both_games(self):
        for game in ('KK', 'KKS'):
            for product, expected in (
                ('AutoKiss', {'AutoKissEnabled':'true', 'AlwaysKiss':'false', 'FinishDuringAutoKiss':'FinishDuringAutoKissBehavior.AllowFinishAndStopKiss', 'EnableInAibu':'true', 'EnableInHoushi':'false', 'EnableInSonyu':'true'}),
                ('AutoHSetup', {'OverrideInitialHLocation':'true', 'InitialHLocationCategory':'HPointCategoryCatalog.DefaultUiValue', 'InitialHLocationNumber':'HPointCategoryCatalog.DefaultNumberUiValue', 'OverrideInitialHPosition':'false', 'OverrideInitialFemaleClothes':'true', 'InitialFemaleClothesPreset':'InitialFemaleClothesPresets.Half1', 'AutoTransitionAibuToSonyu':'true', 'ShowAibuToSonyuCountdown':'true'})):
                with self.subTest(product=product, game=game):
                    src = sources(product, game)
                    actual = dict(re.findall(r'Bind\(config,\s*\w+,\s*"(\w+)",\s*([^,\s]+)', src['Plugin']))
                    self.assertEqual({key:actual[key] for key in expected}, expected)
                    if product == 'AutoHSetup':
                        self.assertIn('DefaultUiValue = "Laying";', src['HPointCategoryCatalog'])
                        self.assertIn('DefaultNumberUiValue = "00";', src['HPointCategoryCatalog'])
                        self.assertIn('Half1 = "Half 1";', src['Plugin'])

    def test_config_identity_independent(self):
        for game in ('KK', 'KKS'):
            for product, guid in [('AutoKiss', f'com.autokiss.{game.lower()}.standalone'), ('AutoHSetup', f'com.autohsetup.{game.lower()}')]:
                self.assertIn(f'PluginGuid = "{guid}";', sources(product, game)['Plugin'])
