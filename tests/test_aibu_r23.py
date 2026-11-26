"""Source contracts for provider-independent held-input composition.

These checks do not execute Harmony or Unity; see docs/DEVELOPMENT.md for the runtime gate.
"""
import unittest
from test_product_independence import sources


class HeldInputComposition(unittest.TestCase):
    def test_held_transpilers_run_early_and_native_start_is_unchanged(self):
        for game in ('KK', 'KKS'):
            bridge = sources('AutoKiss', game)['StandardKissBridge']
            for name in ('DragActionTranspiler', 'KissActionTranspiler'):
                block = bridge.split('"' + name + '"', 1)[1].split('_harmony.Patch(', 1)[0]
                self.assertIn('transpiler.priority = HarmonyLib.Priority.First;', block)
            native = bridge.split('"OnCollisionTranspiler"', 1)[1].split('_harmony.Patch(', 1)[0]
            self.assertNotIn('priority', native)

    def test_preserve_input_call_and_augment_only_known_left_button(self):
        gate = sources('AutoKiss', 'KK')['KissPatchGate']
        method = gate.split('private static IEnumerable<CodeInstruction> ComposeHeldMouseButtonCalls(', 1)[1].split('public static bool GetMouseButtonDownForAibuStart', 1)[0]
        self.assertNotIn('instruction.operand =', method)
        self.assertNotIn('instruction.opcode = OpCodes.Call;', method)
        self.assertIn('leftButtonArgument = instruction.opcode == OpCodes.Ldc_I4_0;', method)
        self.assertLess(method.index('bool compose ='), method.index('yield return instruction;'))
        self.assertIn('instruction.labels.Count == 0', method)
        self.assertIn('instruction.blocks.Count == 0', method)
        self.assertIn('IsInputButtonMethod(called, "GetMouseButton")', method)
        self.assertLess(method.index('yield return instruction;'), method.index('yield return new CodeInstruction(OpCodes.Ldarg_0);'))
        self.assertIn('yield return new CodeInstruction(OpCodes.Call, composition);', method)
        self.assertNotIn('GetMouseButtonForAibuAction', gate)

    def test_composition_preserves_provider_result_and_ownership(self):
        gate = sources('AutoKiss', 'KK')['KissPatchGate']
        self.assertIn('public static bool ComposeAibuHeldInput(bool held, object handCtrl)', gate)
        self.assertIn('return held || AibuContinuationActiveFor(handCtrl);', gate)
        self.assertIn('object.ReferenceEquals(handCtrl, _continueAibuHandCtrl)', gate)
        self.assertIn('ComposeHeldMouseButtonCalls(instructions, true)', gate)
        self.assertIn('ComposeHeldMouseButtonCalls(instructions, false)', gate)

    def test_counts_reflect_current_transpilation_and_gate_remains(self):
        compiled = sources('AutoKiss', 'KKS')
        gate = compiled['KissPatchGate']
        method = gate.split('private static IEnumerable<CodeInstruction> ComposeHeldMouseButtonCalls(', 1)[1].split('public static bool GetMouseButtonDownForAibuStart', 1)[0]
        self.assertLess(method.index('_dragActionHeldInputCount = 0;'), method.index('foreach (CodeInstruction instruction in instructions)'))
        self.assertIn('count++;', method)
        self.assertGreater(method.index('_dragActionHeldInputCount = count;'), method.index('foreach (CodeInstruction instruction in instructions)'))
        self.assertNotIn('KissActionMouseButtonReplacementCount', gate)
        self.assertIn('KissPatchGate.DragActionHeldInputCount > 0', compiled['StandardKissBridge'])


if __name__ == '__main__':
    unittest.main()
