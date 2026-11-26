"""Source contracts for R27; not Unity execution or acoustic tests."""
import unittest
from test_product_independence import sources
from test_aibu_sound_r25 import body

class R27(unittest.TestCase):
    def test_config_order_and_heading(self):
        for game in ('KK','KKS'):
            for product in ('AutoKiss','AutoHSetup'):
                code=sources(product,game)['Plugin']
                self.assertIn('Category = key == "Enabled" ? String.Empty : section',code)
                self.assertLess(code.index('Enabled = Bind('),code.index('OpenPanelOnFreeH = Bind('))
            code=sources('AutoKiss',game)['Plugin']
            ordered=['EnableInSonyu = Bind(', 'FinishDuringAutoKiss = Bind(', 'UseWorldDistance = Bind(', 'MinimumCameraDepth = Bind(', 'RestoreAibuContext = Bind(']
            self.assertEqual([code.index(x) for x in ordered],sorted(code.index(x) for x in ordered))
            self.assertLess(code.index('ShowPanelIcon = Bind('),code.index('DebugMode = Bind('))
            self.assertRegex(code,r'"ShowPanelIcon", true,\s*"[^"\n]+", 960\);')
            self.assertRegex(code,r'"DebugMode", false,\s*"[^"\n]+", 950\);')

    def test_advanced_entries_not_in_panel(self):
        for game in ('KK','KKS'):
            compiled=sources('AutoKiss',game); code=compiled['Plugin']
            for key in ('UseAibuKissMode','ToggleAibuKissModeKey'):
                binding=code.split(key+' = Bind(',1)[1].split(';',1)[0]
                self.assertIn('advanced: true',binding)
                self.assertNotIn('_config.'+key,compiled['PreHSettingsPanel'])
            self.assertIn('IsAdvanced = advanced',code)

    def test_freeh_entry_authoritative_and_reset(self):
        for game in ('KK','KKS'):
            compiled=sources('AutoHSetup',game)
            panel=compiled['PreHSettingsPanel']; session=compiled['HSceneSetupSession']
            entry=body(panel,'internal static bool IsFreeHEntry()')
            for fragment in ('RuntimeUtil.IsSceneLoaded("FreeH")','!RuntimeUtil.IsSceneLoaded("H")','!RuntimeUtil.IsSceneLoaded("HProc")'):
                self.assertIn(fragment,entry)
            self.assertIn('return IsFreeHEntry() ? PanelSurface.FreeH : PanelSurface.None;',panel)
            tick=body(session,'internal void Tick(float deltaTime)')
            self.assertIn('bool freeHEntry = PreHSettingsPanel.IsFreeHEntry();',tick)
            self.assertIn('if (freeHEntry)',tick)
            self.assertIn('ResetScene();',tick.split('if (freeHEntry)',1)[1].split('else',1)[0])
            self.assertIn('else if (_scanTimer <= 0f)',tick)
            self.assertIn('AutoHSetup FreeH entry surface',session)

    def test_native_maintenance_not_generic_retrigger(self):
        for game in ('KK','KKS'):
            code=sources('AutoKiss',game)['StandardKissBridge']
            m=body(code,'internal bool Maintain(out string reason)')
            self.assertLess(m.index('UpdateAibuContinuationGate();'),m.index('if (_nativeAibuAction && ShouldUseAibuKissMode && HasNativeAibuKissAction())'))
            self.assertLess(m.index('if (_nativeAibuAction && ShouldUseAibuKissMode && HasNativeAibuKissAction())'),m.index('SetClick(_mouthClickValue)'))
            self.assertRegex(m,r'if \(_nativeAibuAction && ShouldUseAibuKissMode && HasNativeAibuKissAction\(\)\)\s*\{[^{}]*return true;')
            self.assertIn('InvokeNoArgs(_dragStartMethod, _hFlag);',m)
            self.assertIn('if (!HasNativeAibuKissAction())',body(code,'private bool TryStartNativeAibuKiss(out string reason)'))
            self.assertIn('_nativeAibuAction = nativeAibuStarted;',body(code,'internal bool Start(bool automatic'))
            self.assertIn('_nativeAibuAction = false;',body(code,'internal void Stop(string reason'))
            self.assertIn('_nativeAibuAction = false;',body(code,'internal void StopForFinish(string reason)'))
