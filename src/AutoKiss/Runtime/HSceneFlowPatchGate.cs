// AutoKiss source file: HSceneFlowPatchGate.cs
// Purpose: Provides the narrow Harmony callback used to steer the game's initial H animation selection toward Sonyu.
// Notes: The patch only changes the normal, unspecified initial selection and delegates every decision to HSceneTransitionBridge.

namespace AutoKiss
{
    internal static class HSceneFlowPatchGate
    {
        internal static HSceneTransitionBridge Observer;

        // Harmony's __0/__1 aliases address original parameters by index, avoiding a dependency on
        // parameter names that may differ between KK and KKS builds.
        public static void LoadAnimationListInfoPrefix(object __instance, int __0, ref int __1)
        {
            HSceneTransitionBridge observer = Observer;
            if (observer == null)
            {
                return;
            }

            int replacement;
            if (observer.TryOverrideInitialAppointAction(__instance, __0, __1, out replacement))
            {
                __1 = replacement;
            }
        }
    }
}
