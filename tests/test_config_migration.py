"""Static contracts for the one-time v0.5.0 AutoKiss import; runtime UAT is separate."""
import re
import unittest
from test_product_independence import sources

# Independent v0.5.0 source schema, restricted to entries retained by AutoKiss.
LEGACY = {
    'GeneralSection': ('01 - General', 'Enabled AutoKissEnabled AlwaysKiss UseAibuKissMode DebugMode'),
    'ModesSection': ('02 - Modes', 'EnableInAibu EnableInHoushi EnableInSonyu'),
    'FinishSection': ('04 - Finish actions', 'FinishDuringAutoKiss FinishRequestConfirmSeconds FinishReturnStableSeconds'),
    'DistanceSection': ('05 - Distance', 'UseWorldDistance StartDistance EndDistance ReferenceFov'),
    'DetectionSection': ('06 - Detection', 'MinimumCameraDepth EnterHoldSeconds ExitGraceSeconds CooldownSeconds ContinueAcrossPositionChanges ViewportMarginX ViewportMarginY ActiveViewportOverscanX ActiveViewportOverscanY EnterLookAngle EnterFaceAngle ExitLookAngle ExitFaceAngle'),
    'AibuSection': ('07 - Aibu', 'RestoreAibuContext RestartAibuItem BlockExistingMouthAction RestoreDelaySeconds'),
    'ShortcutsSection': ('10 - Shortcuts', 'ToggleAutoKissKey ToggleAlwaysKissKey ToggleAibuKissModeKey'),
    'DebugSection': ('11 - Debug', 'ToggleOverlayKey CycleTargetKey ManualKissKey Overlay LogSamples LogIntervalSeconds SceneScanIntervalSeconds CameraRescanIntervalSeconds ActionBridgeRescanSeconds CompatibilityScanSeconds PlayerMouthOffsetX PlayerMouthOffsetY PlayerMouthOffsetZ'),
}

class ConfigMigration(unittest.TestCase):
    def test_first_launch_read_only_and_product_scope(self):
        for game in ('KK', 'KKS'):
            with self.subTest(game=game):
                src = sources('AutoKiss', game)['Plugin']
                setup = sources('AutoHSetup', game)['Plugin']
                self.assertIn('if (File.Exists(config.ConfigFilePath)) return null;', src)
                self.assertIn(f'"com.autokiss.{game.lower()}.cfg"', src)
                self.assertIn('new ConfigFile(path, false)', src)
                self.assertIn('legacy.SaveOnConfigSet = false;', src)
                self.assertLess(src.index('_legacyConfig = ReadLegacyConfig(config, log);'), src.index('Enabled = Bind('))
                self.assertIn('config.SaveOnConfigSet = false;', src)
                self.assertIn('_legacyConfig = null;', src)
                self.assertIn('config.Save();', src)
                self.assertNotRegex(src, r'\b(?:legacy|_legacyConfig)\.Save\(')
                self.assertNotIn('File.Delete(', src)
                self.assertNotIn('ReadLegacyConfig', setup)
                self.assertNotIn('_legacyConfig', setup)

    def test_exact_mapping_covers_retained_keys(self):
        for game in ('KK', 'KKS'):
            src = sources('AutoKiss', game)['Plugin']
            bindings = {(section, key) for section, key in re.findall(r'Bind\(config,\s*(\w+),\s*"(\w+)"', src)}
            expected = {(section,key) for section, (_, keys) in LEGACY.items() for key in keys.split()}
            self.assertEqual(bindings - expected, {('GeneralSection','OpenPanelOnFreeH'), ('GeneralSection','ShowPanelIcon'), ('ShortcutsSection','TogglePanelKey')})
            self.assertFalse(expected - bindings)
            for section, (old, _) in LEGACY.items():
                self.assertIn(f'case {section}: return "{old}";', src)
            self.assertIn('key == "OpenPanelOnFreeH" || key == "ShowPanelIcon"', src)
            self.assertIn('legacyKey = "ShowPreHSettingsPanel";', src)
            self.assertIn('legacySection = "03 - H scene flow";', src)
            self.assertIn('key != "TogglePanelKey"', src)
            self.assertIn('entry.Value = _legacyConfig.Bind(legacySection, legacyKey, defaultValue,', src)
            self.assertIn('new ConfigDescription(description, acceptableValues, attributes)', src)
