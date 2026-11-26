"""Lifecycle source contracts; not executed C# or acoustic tests."""
import unittest
from test_product_independence import sources


def body(code, signature):
    start = code.index(signature)
    start = code.index('{', start)
    depth = 1
    for i in range(start + 1, len(code)):
        depth += (code[i] == '{') - (code[i] == '}')
        if depth == 0:
            return code[start + 1:i]
    raise AssertionError(signature)


class NotificationOwnership(unittest.TestCase):
    def test_sound_has_exact_context_owner_not_input_gate(self):
        for game in ('KK', 'KKS'):
            sound = sources('AutoKiss', game)['AibuProviderPatch']
            self.assertIn('private static object _owner;', sound)
            self.assertIn('nameof(OwnsNotificationFor)', sound)
            self.assertIn('handCtrl != null && object.ReferenceEquals(handCtrl, _owner)', sound)
            self.assertNotIn('AibuContinuationActiveFor', sound)
            self.assertNotIn('Time.', body(sound, 'public static bool OwnsNotificationFor(object handCtrl)'))
            self.assertNotIn('Time.', body(sound, 'internal static void SetOwner('))

    def test_start_ownership_precedes_native_action_and_releases_on_failure(self):
        for game in ('KK', 'KKS'):
            code = sources('AutoKiss', game)['StandardKissBridge']
            start = body(code, 'internal bool Start(bool automatic')
            self.assertIn('AibuProviderPatch.SetOwner(automatic ? _handCtrl : null);', start)
            self.assertLess(start.index('AibuProviderPatch.SetOwner(automatic ? _handCtrl : null);'), start.index('SetClick(_mouthClickValue)'))
            self.assertIn('finally', start)
            self.assertRegex(start, r'if \(!_actionActive\)\s*\{\s*AibuProviderPatch.SetOwner\(null\);')

    def test_stop_retains_owner_only_through_scheduled_recovery(self):
        code = sources('AutoKiss', 'KKS')['StandardKissBridge']
        stop = body(code, 'internal void Stop(string reason')
        self.assertRegex(stop, r'finally\s*\{\s*if \(!_recoveryPending\)\s*\{\s*AibuProviderPatch.SetOwner\(null\);')
        self.assertIn('_recoveryPending = true;', stop)
        tick = body(code, 'internal void Tick(float deltaTime)')
        self.assertRegex(tick, r'try\s*\{\s*RestoreAibuContext\(\);\s*\}\s*finally\s*\{\s*AibuProviderPatch.SetOwner\(null\);')

    def test_abort_finish_cancel_disposal_clear_owner(self):
        code = sources('AutoKiss', 'KK')['StandardKissBridge']
        finish = body(code, 'internal void StopForFinish(string reason)')
        self.assertRegex(finish, r'finally\s*\{\s*AibuProviderPatch.SetOwner\(null\);')
        cancel = body(code, 'internal void CancelRecovery(string reason)')
        self.assertRegex(cancel, r'if \(!_actionActive\)\s*\{\s*AibuProviderPatch.SetOwner\(null\);')
        dispose = body(code, 'public void Dispose()')
        self.assertIn('Stop("plugin disposed", false);', dispose)
        self.assertIn('CancelRecovery("plugin disposed");', dispose)
        refresh = body(code, 'internal void Refresh()')
        self.assertIn('Stop("H-scene action context changed", false);', refresh)
        self.assertIn('CancelRecovery("H-scene context changed");', refresh)

if __name__ == '__main__': unittest.main()
