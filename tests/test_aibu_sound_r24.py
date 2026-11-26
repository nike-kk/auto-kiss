"""Source contracts only: audio, IL emission and Harmony execution need runtime UAT."""
import unittest
from test_product_independence import sources


class AibuSound(unittest.TestCase):
    def test_optional_patch_is_auto_kiss_only_and_once(self):
        for game in ('KK','KKS'):
            kiss = sources('AutoKiss', game)
            self.assertIn('AibuProviderPatch', list(kiss))
            self.assertNotIn('AibuProviderPatch', sources('AutoHSetup', game))
            bridge = kiss['StandardKissBridge']
            self.assertIn('if (!_aibuProviderPatchAttempted)', bridge)
            self.assertIn('AibuProviderPatch.TryPatch(_harmony, _log);', bridge)
            self.assertIn('_harmony.UnpatchSelf()', bridge)

    def test_exact_optional_sound_call_site_and_fail_open(self):
        for game in ('KK','KKS'):
            code = sources('AutoKiss', game)['AibuProviderPatch']
            for fragment in ('ReflectionAccess.FindLoadedType("KK_SensibleH.Caress.MoMiController")', 'AccessTools.EnumeratorMoveNext(factory)', '"MoMiCo"', '"Illusion.Game.Utils+Sound"', '"Illusion.Game.SystemSE"', '"ok_l"', 'if (match >= 0)', 'if (match < 0)', 'return codes;', 'catch (Exception ex)'):
                self.assertIn(fragment, code)
            self.assertNotIn('AudioListener', code)
            self.assertNotIn('ConfigEntry', code)

    def test_original_playback_and_stack_balance(self):
        code = sources('AutoKiss','KKS')['AibuProviderPatch']
        for fragment in ('call.ReturnType == typeof(void) ? 2 : 3', 'OpCodes.Pop', 'codes[match + length].labels.Add(skip)', 'OpCodes.Brtrue, skip', 'OpCodes.Ldsfld, handCtrl', 'codes.InsertRange(match,', 'codes[i + j].labels.Count != 0', 'codes[i + j].blocks.Count != 0'):
            self.assertIn(fragment, code)
        self.assertNotIn('.operand =', code)
        self.assertNotRegex(code, r"\.opcode\s*=(?!=)")

    def test_input_gate_remains_separate_from_sound_ownership(self):
        gate = sources('AutoKiss','KK')['KissPatchGate']
        self.assertIn('public static bool AibuContinuationActiveFor(object handCtrl)', gate)
        self.assertIn('object.ReferenceEquals(handCtrl, _continueAibuHandCtrl)', gate)
        self.assertNotIn('nameof(KissPatchGate.AibuContinuationActiveFor)', sources('AutoKiss','KK')['AibuProviderPatch'])
        bridge = sources('AutoKiss','KK')['StandardKissBridge']
        self.assertIn('_actionActive && _actionIsAutomatic && _config.UseAibuKissMode.Value', bridge)
        self.assertIn('KissPatchGate.SetAibuContinuation(null, false);', bridge)


if __name__ == '__main__': unittest.main()
