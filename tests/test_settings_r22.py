"""Product-specific configuration contracts, not Unity execution tests."""
import re
import unittest
from test_product_independence import sources

class SettingsContract(unittest.TestCase):
    def test_contiguous_sections(self):
        for game in ('KK', 'KKS'):
            for product, expected in [('AutoKiss', ['01 - General','02 - Modes','03 - Finish actions','04 - Distance','05 - Detection','06 - Shortcuts','07 - Aibu','08 - Debug']), ('AutoHSetup',['01 - General','02 - H scene setup','03 - Shortcuts'])]:
                source = sources(product, game)['Plugin']
                self.assertEqual(sorted(re.findall(r'const string \w+Section = "([^"]+)";', source)), expected)

    def test_setup_has_no_debug_settings_or_code(self):
        for game in ('KK', 'KKS'):
            setup = sources('AutoHSetup', game)
            text = '\n'.join(setup.values())
            for identifier in ('DebugMode', 'DebugSection', 'LogSamples', 'SceneScanIntervalSeconds', 'OnDebugModeChanged', 'LogKksNativePointSnapshot', 'MovePointByChangeAnimPrefix'):
                self.assertNotIn(identifier, text)
            self.assertIn('_scanTimer = 0.75f;', setup['HSceneSetupSession'])
            if game == 'KKS':
                self.assertIn('OnMovePointByChangeAnimObserved(__instance)', setup['HScenePointPatchGate'])
                self.assertIn('CaptureKksNativePointState(hSceneProc);', setup['HSceneLocationBridge'])

    def test_dedicated_aibu_reports_readiness_details(self):
        source = sources('AutoKiss', 'KK')['StandardKissBridge']
        self.assertIn('AibuReadinessDetails()', source)
        for field in ('OnCollisionMouseDownReplacementCount', 'DragActionHeldInputCount', '_mouthTouchValue', '_patchedOnCollisionIdentity', '_patchedDragActionIdentity'):
            self.assertIn(field, source.split('private string AibuReadinessDetails()', 1)[1].split('private bool', 1)[0])
        self.assertIn('reason = "dedicated Aibu kiss mode start/hold patch is not available: " + AibuReadinessDetails();', source)

if __name__ == '__main__': unittest.main()
