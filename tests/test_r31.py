"""Static contracts for scoped provider arbitration and game-native release; no Unity execution."""
import unittest
from test_product_independence import sources
from test_aibu_sound_r25 import body

class R31(unittest.TestCase):
    def test_provider_start_guard_is_separate_and_scoped(self):
        for game in ('KK','KKS'):
            src=sources('AutoKiss',game)
            code=src.get('AibuProviderPatch',src.get('AibuStartSoundPatch'))
            self.assertIn('"StartMoMi"',code)
            self.assertIn('nameof(AllowAutonomousStart)',code)
            guard=body(code,'public static bool AllowAutonomousStart()')
            self.assertIn('object.ReferenceEquals(_nativeOwner, _providerHandCtrl.GetValue(null))',guard)
            self.assertIn('_nativeOwner == null',guard)
            self.assertNotIn('WeakReference',code)
            self.assertNotIn('IteratorCompleted',code)
            self.assertNotIn('StopAllCoroutines',code)
            self.assertNotIn('"Halt"',code)
    def test_normal_exit_releases_only_owned_native_action_before_restore(self):
        for game in ('KK','KKS'):
            code=sources('AutoKiss',game)['StandardKissBridge']
            stop=body(code,'internal void Stop(string reason')
            self.assertIn('bool releaseNative = _nativeAibuAction && _actionIsAutomatic;',stop)
            self.assertLess(stop.index('KissPatchGate.SetAibuContinuation(null, false);'),stop.index('ReleaseNativeAibuAction()'))
            self.assertLess(stop.index('ReleaseNativeAibuAction()'),stop.index('if (recoveryAllowed)'))
            self.assertIn('recoveryAllowed = recoveryAllowed && nativeReleased;',stop)
            release=body(code,'private bool ReleaseNativeAibuAction()')
            for x in ('IsBoundContextCurrent()', 'IsAibuMode(ModeName)', 'HasNativeAibuKissAction()', 'IsAibuContinuationPatchReady', 'rawKiss is bool', '"ctrl"', '"drag"', 'Input.GetMouseButton(0)', 'KissPatchGate.BeginNativeAibuRelease(_handCtrl)', 'InvokeNoArgs(_dragActionMethod, _handCtrl)', 'finally', 'KissPatchGate.EndNativeAibuRelease()', 'IsNativeAibuReleaseComplete()'):
                self.assertIn(x,release)
            self.assertNotIn('ReleaseNativeAibuAction()',body(code,'internal void StopForFinish('))
            self.assertLess(release.index('rawKiss is bool'),release.index('InvokeNoArgs(_dragActionMethod, _handCtrl)'))
            complete=body(code,'private bool IsNativeAibuReleaseComplete()')
            self.assertIn('!HasNativeAibuKissAction()',complete)
            self.assertIn('ReflectionAccess.GetMemberValue(_hFlag, "drag")',complete)
            self.assertIn('rawDrag is bool && !(bool)rawDrag',complete)
    def test_release_scope_does_not_override_real_input(self):
        for game in ('KK','KKS'):
            code=sources('AutoKiss',game)['KissPatchGate']
            held=body(code,'public static bool ComposeAibuHeldInput(')
            self.assertIn('object.ReferenceEquals(handCtrl, _nativeAibuReleaseHandCtrl)',held)
            self.assertIn('return Input.GetMouseButton(0);',held)
            self.assertIn('return held || AibuContinuationActiveFor(handCtrl);',held)
            self.assertIn('_nativeAibuReleaseHandCtrl = null;',body(code,'internal static void EndNativeAibuRelease()'))
    def test_provider_native_owner_acquisition_and_generic_boundary(self):
        for game in ('KK','KKS'):
            code=sources('AutoKiss',game)['StandardKissBridge']
            start=body(code,'internal bool Start(bool automatic')
            self.assertLess(start.index('SetNativeOwner(automatic ? _handCtrl : null)'), start.index('TryStartNativeAibuKiss(out nativeAibuReason)'))
            self.assertIn('SetNativeOwner(null)',start)
            self.assertIn('_nativeAibuAction',body(code,'private bool ShouldUseAibuKissMode'))
            self.assertIn('SetNativeOwner(null)',body(code,'internal void Stop(string reason'))
            self.assertIn('SetOwner(null)',body(code,'internal void StopForFinish('))

    def test_remove_temporary_diagnostic_not_runtime_debug(self):
        for game in ('KK', 'KKS'):
            src = sources('AutoKiss', game)
            code = src['AibuProviderPatch']
            for obsolete in ('ObserveSystemSound','TryPatchDiagnostics','TraceEvent','ClearDiagnostics','TraceLimit','_debugEnabled','SE trace:','StackTrace'):
                self.assertNotIn(obsolete, code)
            bridge = src['StandardKissBridge']
            self.assertIn('AibuProviderPatch.TryPatch(_harmony, _log);', bridge)
            self.assertNotIn('ClearDiagnostics', bridge)
            self.assertIn('DebugMode = Bind(', src['Plugin'])
