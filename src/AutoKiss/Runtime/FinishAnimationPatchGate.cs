// AutoKiss source file: FinishAnimationPatchGate.cs
// Purpose: Provides the static hand-off between Harmony SetPlay patches and the active finish-action tracker.
// Notes: Static callbacks are deliberately narrow; policy and state remain owned by StandardKissBridge.

namespace AutoKiss
{
    // Static Harmony callback router for HActionBase.SetPlay-like methods.
    // A prefix is required so the configured suppression policy can reject
    // finish transitions before the game changes animation state.
    // Routes observed H-animation transitions to the active finish-state tracker.
    internal static class FinishAnimationPatchGate
    {
        internal static StandardKissBridge Observer;

        public static bool SetPlayPrefix(object __instance, object[] __args)
        {
            StandardKissBridge observer = Observer;
            if (observer == null)
            {
                return true;
            }

            string nextAnimation = GetNextAnimation(__args);
            if (nextAnimation == null)
            {
                return true;
            }

            try
            {
                return observer.ShouldRunSetPlay(__instance, nextAnimation);
            }
            catch
            {
                // Never break the base game because diagnostic interception failed.
                return true;
            }
        }

        public static void SetPlayPostfix(object __instance, object[] __args)
        {
            StandardKissBridge observer = Observer;
            if (observer == null)
            {
                return;
            }

            string nextAnimation = GetNextAnimation(__args);
            if (nextAnimation == null)
            {
                return;
            }

            try
            {
                observer.OnSetPlayObserved(__instance, nextAnimation);
            }
            catch
            {
                // Harmony callbacks must not propagate into the H-scene loop.
            }
        }

        private static string GetNextAnimation(object[] args)
        {
            if (args == null)
            {
                return null;
            }

            for (int i = 0; i < args.Length; i++)
            {
                string value = args[i] as string;
                if (!string.IsNullOrEmpty(value))
                {
                    return value;
                }
            }

            return null;
        }
    }
}
