"""R28 source contracts: actual Harmony execution and audible output require UAT."""
import unittest
from test_product_independence import sources

class R28(unittest.TestCase):
    def test_recovery_advanced_and_section_registration(self):
        for game in ('KK','KKS'):
            code=sources('AutoKiss',game)['Plugin']
            self.assertIn('ShortcutsSection = "06 - Shortcuts"',code)
            self.assertIn('AibuSection = "07 - Aibu"',code)
            self.assertLess(code.index('ToggleAibuKissModeKey = Bind('),code.index('RestoreAibuContext = Bind('))
            for key in ('RestoreAibuContext','RestartAibuItem','BlockExistingMouthAction','AibuRestoreDelaySeconds'):
                binding=code.split(key+' = Bind(',1)[1].split(';',1)[0]
                self.assertIn('advanced: true',binding)
            self.assertIn('ShortcutsSection = "03 - Shortcuts"',sources('AutoHSetup',game)['Plugin'])
