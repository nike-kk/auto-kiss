"""Static contract checks; actual FreeH/additive scene behavior needs Unity UAT."""
import unittest
from test_product_independence import sources

class SetupEntryPanel(unittest.TestCase):
    def test_setup_entry_only_even_during_additive_loading(self):
        for game in ('KK', 'KKS'):
            p = sources('AutoHSetup', game)['PreHSettingsPanel']
            s = p.split('private PanelSurface GetCurrentSurface()',1)[1].split('private void UpdateSurface',1)[0]
            self.assertNotIn('return PanelSurface.HScene;', s)
            self.assertIn('return IsFreeHEntry() ? PanelSurface.FreeH : PanelSurface.None;', s)
            self.assertIn('!RuntimeUtil.IsSceneLoaded("H")', p)
            self.assertIn('!RuntimeUtil.IsSceneLoaded("HProc")', p)

    def test_shared_right_icon_anchor_and_clear_icon_column(self):
        for game in ('KK', 'KKS'):
            k = sources('AutoKiss', game)['PreHSettingsPanel']
            s = sources('AutoHSetup', game)['PreHSettingsPanel']
            for p in (k,s):
                self.assertIn('Screen.width - size - 14f', p)
                self.assertIn('GetIconRect().x - 6f',p)
                self.assertIn('GUI.DragWindow(',p)
                self.assertIn('right - _windowRect.width',p)
            self.assertIn('y += size + gap;',s)
            self.assertNotIn('y += size + gap;',k)

    def test_setup_session_hides_ui_not_startup(self):
        for game in ('KK','KKS'):
            s = sources('AutoHSetup',game)['HSceneSetupSession']
            self.assertIn('if (_isHScene) _panel.ResetSurface();',s)
            self.assertIn('if (!_isHScene && !_externalUiBlocked) _panel.Draw();',s)
            self.assertIn('_flow.Tick(true, false,',s)
            self.assertIn('_overlay.Draw(_flow);',s)
