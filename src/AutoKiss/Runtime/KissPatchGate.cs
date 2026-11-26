// AutoKiss source file: KissPatchGate.cs
// Purpose: Provides static Harmony callbacks used only while AutoKiss owns an active kiss.
// Notes: Every gate is scoped to explicit AutoKiss ownership so ordinary game input remains untouched.

using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AutoKiss
{
    // Stores the narrow Harmony patch state used while AutoKiss owns a kiss action.
    internal static class KissPatchGate
    {
        private static bool _forceKissAction;
        private static bool _continueAibuKiss;
        private static object _continueAibuHandCtrl;
        private static object _nativeAibuReleaseHandCtrl;
        private static bool _nativeAibuStart;
        private static object _nativeAibuStartHandCtrl;
        private static int _addKissObservedCount;
        private static int _dragActionHeldInputCount;
        private static int _onCollisionMouseDownReplacementCount;

        internal static bool ForceKissAction
        {
            get { return _forceKissAction; }
            set { _forceKissAction = value; }
        }

        internal static int AddKissObservedCount
        {
            get { return _addKissObservedCount; }
        }

        internal static int DragActionHeldInputCount
        {
            get { return _dragActionHeldInputCount; }
        }

        internal static int OnCollisionMouseDownReplacementCount
        {
            get { return _onCollisionMouseDownReplacementCount; }
        }

        internal static void SetAibuContinuation(object handCtrl, bool enabled)
        {
            _continueAibuHandCtrl = enabled ? handCtrl : null;
            _continueAibuKiss = enabled && handCtrl != null;
        }

        public static bool AibuContinuationActiveFor(object handCtrl)
        {
            return _continueAibuKiss && handCtrl != null &&
                object.ReferenceEquals(handCtrl, _continueAibuHandCtrl);
        }

        internal static void BeginNativeAibuStart(object handCtrl)
        {
            _nativeAibuStartHandCtrl = handCtrl;
            _nativeAibuStart = handCtrl != null;
        }

        internal static void EndNativeAibuStart()
        {
            _nativeAibuStart = false;
            _nativeAibuStartHandCtrl = null;
        }

        private static bool NativeAibuStartActiveFor(object handCtrl)
        {
            return _nativeAibuStart && handCtrl != null &&
                object.ReferenceEquals(handCtrl, _nativeAibuStartHandCtrl);
        }

        public static bool IsKissActionPrefix(ref bool __result)
        {
            if (!_forceKissAction)
            {
                return true;
            }

            __result = true;
            return false;
        }

        // Vanilla Aibu starts a mouth action through HandCtrl.OnCollision(). AutoKiss invokes that
        // native entry path directly, but only during that single call should the game observe a
        // synthetic left-button-down edge. All ordinary OnCollision input remains untouched.
        public static IEnumerable<CodeInstruction> OnCollisionTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo replacement = typeof(KissPatchGate).GetMethod(
                "GetMouseButtonDownForAibuStart",
                BindingFlags.Static | BindingFlags.Public);

            foreach (CodeInstruction instruction in instructions)
            {
                MethodInfo called = instruction.operand as MethodInfo;
                if (replacement != null && IsInputButtonMethod(called, "GetMouseButtonDown"))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = replacement;
                    _onCollisionMouseDownReplacementCount++;
                }

                yield return instruction;
            }
        }

        // Preserve the native left-button call so later transpilers can still match it.
        // Compose only its result; never replace another provider's input decision.
        public static IEnumerable<CodeInstruction> DragActionTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ComposeHeldMouseButtonCalls(instructions, true);
        }

        public static IEnumerable<CodeInstruction> KissActionTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            return ComposeHeldMouseButtonCalls(instructions, false);
        }

        private static IEnumerable<CodeInstruction> ComposeHeldMouseButtonCalls(
            IEnumerable<CodeInstruction> instructions,
            bool dragAction)
        {
            if (dragAction)
            {
                _dragActionHeldInputCount = 0;
            }

            MethodInfo composition = typeof(KissPatchGate).GetMethod(
                "ComposeAibuHeldInput",
                BindingFlags.Static | BindingFlags.Public);
            bool leftButtonArgument = false;
            int count = 0;

            foreach (CodeInstruction instruction in instructions)
            {
                MethodInfo called = instruction.operand as MethodInfo;
                bool compose = composition != null && leftButtonArgument &&
                    instruction.opcode == OpCodes.Call && instruction.labels.Count == 0 &&
                    instruction.blocks.Count == 0 && IsInputButtonMethod(called, "GetMouseButton");
                leftButtonArgument = instruction.opcode == OpCodes.Ldc_I4_0;

                yield return instruction;

                if (compose)
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, composition);
                    count++;
                }
            }

            if (dragAction)
            {
                _dragActionHeldInputCount = count;
            }
        }

        public static bool GetMouseButtonDownForAibuStart(int button, object handCtrl)
        {
            if (button == 0 && NativeAibuStartActiveFor(handCtrl))
            {
                return true;
            }

            return Input.GetMouseButtonDown(button);
        }

        internal static void BeginNativeAibuRelease(object handCtrl)
        {
            _nativeAibuReleaseHandCtrl = handCtrl;
        }

        internal static void EndNativeAibuRelease()
        {
            _nativeAibuReleaseHandCtrl = null;
        }

        public static bool ComposeAibuHeldInput(bool held, object handCtrl)
        {
            if (handCtrl != null && object.ReferenceEquals(handCtrl, _nativeAibuReleaseHandCtrl))
            {
                return Input.GetMouseButton(0);
            }
            return held || AibuContinuationActiveFor(handCtrl);
        }

        public static void AddKissPostfix()
        {
            _addKissObservedCount++;
        }

        private static bool IsInputButtonMethod(MethodInfo method, string name)
        {
            if (method == null || method.DeclaringType != typeof(Input) || method.Name != name)
            {
                return false;
            }

            ParameterInfo[] parameters = method.GetParameters();
            return parameters.Length == 1 && parameters[0].ParameterType == typeof(int) &&
                method.ReturnType == typeof(bool);
        }
    }
}
