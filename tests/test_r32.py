"""Static rearm contracts, not a Unity simulation."""
import unittest
from test_product_independence import sources
from test_aibu_sound_r25 import body

class NativeRearm(unittest.TestCase):
    def test_only_actual_native_spatial_exit_sets_rearm(self):
        for game in ('KK', 'KKS'):
            src = sources('AutoKiss', game)
            bridge = src['StandardKissBridge']
            self.assertIn('_actionActive && _actionIsAutomatic && _nativeAibuAction', body(bridge, 'internal bool NativeAibuActionActive'))
            ctrl = src['ProximityKissController']
            active = body(ctrl, 'private void TickActive(')
            self.assertRegex(active, r'if \(_bridge.NativeAibuActionActive\)\s*\{\s*_nativeReentryContextRevision = _bridge.ContextRevision;\s*\}\s*StopActive\(exitReason, true\);')
            self.assertEqual(ctrl.count('_nativeReentryContextRevision = _bridge.ContextRevision;'), 1)
    def test_rearm_gate_before_proximity_entry_after_cleanup(self):
        for game in ('KK', 'KKS'):
            ctrl = sources('AutoKiss', game)['ProximityKissController']
            tick = body(ctrl, 'internal void Tick(')
            self.assertLess(tick.index('bool recoveryPendingBeforeTick = _bridge.RecoveryPending;'), tick.index('_bridge.Tick(deltaTime);'))
            self.assertLess(tick.index('if (_cooldownSeconds > 0f)'), tick.index('if (WaitForNativeReentry('))
            self.assertLess(tick.index('if (alwaysKiss)'), tick.index('if (WaitForNativeReentry('))
            self.assertLess(tick.index('if (WaitForNativeReentry('), tick.index('bool enter = IsEnterCondition('))
            gate = body(ctrl, 'private bool WaitForNativeReentry(')
            for token in ('recoveryPendingBeforeTick || _bridge.RecoveryPending', 'sample == null || !sample.IsValid', 'GetTriggerDistance(sample, out metric)', '!IsUsableDistance(distance)', 'distance <= _config.StartDistance.Value', 'ResetCandidate()', 'return true;', '_nativeReentryContextRevision = -1;'):
                self.assertIn(token, gate)
    def test_scope_does_not_block_other_modes_or_manual(self):
        for game in ('KK', 'KKS'):
            src = sources('AutoKiss', game)
            ctrl = src['ProximityKissController']
            gate = body(ctrl, 'private bool WaitForNativeReentry(')
            self.assertIn('_nativeReentryContextRevision != _bridge.ContextRevision',gate)
            self.assertIn('!_bridge.NativeAibuModeEnabled',gate)
            self.assertIn('_config.UseAibuKissMode.Value && IsAibuMode(ModeName)',body(src['StandardKissBridge'],'internal bool NativeAibuModeEnabled'))
            self.assertNotIn('WaitForNativeReentry',body(ctrl,'internal void ToggleManual('))
            self.assertIn('_nativeReentryContextRevision = -1;',body(ctrl,'private void OnAlwaysKissChanged('))
            self.assertIn('_nativeReentryContextRevision = -1;',body(ctrl,'private void OnAibuKissModeChanged('))
            self.assertRegex(body(ctrl,'internal void Tick('),r'if \(!isHScene \|\| isVrScene\)\s*\{\s*_nativeReentryContextRevision = -1;')
