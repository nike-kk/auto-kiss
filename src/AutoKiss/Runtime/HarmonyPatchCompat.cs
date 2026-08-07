// AutoKiss source file: HarmonyPatchCompat.cs
// Purpose: Invokes Harmony or HarmonyX patch APIs through reflection so one source tree can support KK and KKS.
// Notes: Harmony API differences are hidden here instead of being scattered through gameplay code.

using System;
using System.Reflection;
using HarmonyLib;

namespace AutoKiss
{
    // Calls Harmony.Patch through reflection so the same source can build against both
    // the five-argument Harmony API and the six-argument HarmonyX API used by newer packs.
    internal static class HarmonyPatchCompat
    {
        internal static void Patch(
            Harmony harmony,
            MethodBase original,
            HarmonyMethod prefix,
            HarmonyMethod postfix,
            HarmonyMethod transpiler,
            HarmonyMethod finalizer,
            HarmonyMethod ilManipulator)
        {
            if (harmony == null)
            {
                throw new ArgumentNullException("harmony");
            }
            if (original == null)
            {
                throw new ArgumentNullException("original");
            }

            // HarmonyX adds an IL-manipulator parameter. Older Harmony releases expose
            // five or four parameters. Select the newest compatible overload at runtime.
            int[] supportedCounts = { 6, 5, 4 };
            MethodInfo[] methods = typeof(Harmony).GetMethods(BindingFlags.Instance | BindingFlags.Public);
            for (int c = 0; c < supportedCounts.Length; c++)
            {
                int count = supportedCounts[c];
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo candidate = methods[i];
                    if (!String.Equals(candidate.Name, "Patch", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    ParameterInfo[] parameters = candidate.GetParameters();
                    if (parameters.Length != count || !typeof(MethodBase).IsAssignableFrom(parameters[0].ParameterType))
                    {
                        continue;
                    }

                    bool compatible = true;
                    for (int p = 1; p < parameters.Length; p++)
                    {
                        if (!typeof(HarmonyMethod).IsAssignableFrom(parameters[p].ParameterType))
                        {
                            compatible = false;
                            break;
                        }
                    }
                    if (!compatible)
                    {
                        continue;
                    }

                    object[] arguments = BuildArguments(count, original, prefix, postfix, transpiler, finalizer, ilManipulator);
                    try
                    {
                        candidate.Invoke(harmony, arguments);
                        return;
                    }
                    catch (TargetInvocationException ex)
                    {
                        throw ex.InnerException ?? ex;
                    }
                }
            }

            throw new MissingMethodException("No compatible Harmony.Patch overload was found.");
        }

        private static object[] BuildArguments(
            int count,
            MethodBase original,
            HarmonyMethod prefix,
            HarmonyMethod postfix,
            HarmonyMethod transpiler,
            HarmonyMethod finalizer,
            HarmonyMethod ilManipulator)
        {
            object[] values = { original, prefix, postfix, transpiler, finalizer, ilManipulator };
            object[] result = new object[count];
            Array.Copy(values, result, count);
            return result;
        }
    }
}
