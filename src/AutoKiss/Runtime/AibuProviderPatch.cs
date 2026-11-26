// Optional, narrowly scoped provider arbitration and notification suppression during automatic ownership.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;

namespace AutoKiss
{
    internal static class AibuProviderPatch
    {
        private static bool _matched;
        private static object _owner;
        private static object _nativeOwner;
        private static FieldInfo _providerHandCtrl;

        internal static void SetOwner(object handCtrl)
        {
            _owner = handCtrl;
            _nativeOwner = null;
        }

        internal static void SetNativeOwner(object handCtrl)
        {
            _nativeOwner = handCtrl;
        }

        // StartMoMi is the autonomous Update entry, not the manual/provider-wide lifecycle.
        public static bool AllowAutonomousStart()
        {
            if (_nativeOwner == null || _providerHandCtrl == null)
            {
                return true;
            }
            return !object.ReferenceEquals(_nativeOwner, _providerHandCtrl.GetValue(null));
        }

        private static void TryPatchAutonomousStart(Harmony harmony, ManualLogSource log, Type controller)
        {
            try
            {
                Type provider = controller.Assembly.GetType("KK_SensibleH.SensibleH", false);
                FieldInfo handCtrl = provider == null ? null : provider.GetField("handCtrl",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                MethodInfo start = controller.GetMethod("StartMoMi",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, Type.EmptyTypes, null);
                if (handCtrl == null || !handCtrl.IsStatic || handCtrl.FieldType.FullName != "HandCtrl" ||
                    start == null || start.IsStatic || start.ReturnType != typeof(void))
                {
                    log.LogInfo("AutoKiss provider start guard: unsupported target; provider unchanged.");
                    return;
                }
                _providerHandCtrl = handCtrl;
                harmony.Patch(start, new HarmonyMethod(typeof(AibuProviderPatch), nameof(AllowAutonomousStart)),
                    null, null, null, null);
                log.LogInfo("AutoKiss provider start guard: ready.");
            }
            catch (Exception ex)
            {
                _providerHandCtrl = null;
                log.LogInfo("AutoKiss provider start guard: unavailable; " + ex.Message);
            }
        }

        public static bool OwnsNotificationFor(object handCtrl)
        {
            return handCtrl != null && object.ReferenceEquals(handCtrl, _owner);
        }

        internal static void TryPatch(Harmony harmony, ManualLogSource log)
        {
            Type controller = ReflectionAccess.FindLoadedType("KK_SensibleH.Caress.MoMiController");
            if (controller == null)
            {
                return;
            }

            TryPatchAutonomousStart(harmony, log, controller);

            try
            {
                MethodInfo factory = controller.GetMethod("MoMiCo",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(bool) }, null);
                MethodInfo iterator = factory == null ? null : AccessTools.EnumeratorMoveNext(factory);
                if (iterator == null)
                {
                    log.LogInfo("AutoKiss notification SE guard: iterator not found; audio unchanged.");
                    return;
                }

                _matched = false;
                harmony.Patch(iterator, null, null,
                    new HarmonyMethod(typeof(AibuProviderPatch), nameof(Transpiler)), null, null);
                log.LogInfo(_matched
                    ? "AutoKiss notification SE guard: ready (one call site)."
                    : "AutoKiss notification SE guard: unsupported call site; audio unchanged.");
            }
            catch (Exception ex)
            {
                log.LogInfo("AutoKiss notification SE guard: unavailable; " + ex.Message);
            }
        }

        // Preserve the original sound call and, for KKS, its discarded return value.
        // Jump over only this complete, stack-neutral instruction sequence while owned.
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator, MethodBase original)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            _matched = false;
            Type provider = original.DeclaringType.Assembly.GetType("KK_SensibleH.SensibleH", false);
            FieldInfo handCtrl = provider == null ? null : provider.GetField("handCtrl",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (handCtrl == null || handCtrl.FieldType.FullName != "HandCtrl")
            {
                return codes;
            }

            int match = -1;
            int length = 0;
            for (int i = 0; i + 2 < codes.Count; i++)
            {
                MethodInfo call = codes[i + 1].operand as MethodInfo;
                int id = codes[i].opcode == OpCodes.Ldc_I4_2 ? 2 :
                    codes[i].opcode == OpCodes.Ldc_I4_6 ? 6 : -1;
                if (id < 0 || codes[i + 1].opcode != OpCodes.Call || !IsStartSound(call, id))
                {
                    continue;
                }

                int span = call.ReturnType == typeof(void) ? 2 : 3;
                if (i + span >= codes.Count || (span == 3 && codes[i + 2].opcode != OpCodes.Pop) ||
                    codes[i + span].blocks.Count != 0)
                {
                    return codes;
                }
                for (int j = 0; j < span; j++)
                {
                    if (codes[i + j].labels.Count != 0 || codes[i + j].blocks.Count != 0)
                    {
                        return codes;
                    }
                }
                if (match >= 0)
                {
                    return codes;
                }
                match = i;
                length = span;
            }
            if (match < 0)
            {
                return codes;
            }

            MethodInfo owned = typeof(AibuProviderPatch).GetMethod(nameof(OwnsNotificationFor));
            Label skip = generator.DefineLabel();
            codes[match + length].labels.Add(skip);
            codes.InsertRange(match, new[]
            {
                new CodeInstruction(OpCodes.Ldsfld, handCtrl),
                new CodeInstruction(OpCodes.Call, owned),
                new CodeInstruction(OpCodes.Brtrue, skip)
            });
            _matched = true;
            return codes;
        }

        private static bool IsStartSound(MethodInfo call, int id)
        {
            if (call == null || !call.IsStatic || call.Name != "Play" ||
                call.DeclaringType.FullName != "Illusion.Game.Utils+Sound" ||
                (call.ReturnType != typeof(void) && call.ReturnType.FullName != "UnityEngine.AudioSource"))
            {
                return false;
            }
            ParameterInfo[] parameters = call.GetParameters();
            return parameters.Length == 1 && parameters[0].ParameterType.IsEnum &&
                parameters[0].ParameterType.FullName == "Illusion.Game.SystemSE" &&
                Enum.GetName(parameters[0].ParameterType, id) == "ok_l";
        }
    }
}
