// AutoKiss Flow source file: HScenePointPatchGate.cs
// Purpose: Routes KKS HSceneProc H-point lifecycle callbacks to the active H-scene location bridge.
// Notes: The game remains the source of truth for closeHpointData and MovePointByChangeAnim; callbacks only observe it.

namespace AutoKiss
{
    internal static class HScenePointPatchGate
    {
#if KKS
        internal static HSceneLocationBridge Observer;

        public static void GetCloseCategoryPostfix(object __instance)
        {
            HSceneLocationBridge observer = Observer;
            if (observer == null)
            {
                return;
            }

            try
            {
                observer.OnGetCloseCategoryObserved(__instance);
            }
            catch
            {
                // H-point diagnostics must never break the base game's H-scene setup.
            }
        }

        public static void MovePointByChangeAnimPrefix(object __instance, object[] __args)
        {
            HSceneLocationBridge observer = Observer;
            if (observer == null)
            {
                return;
            }

            try
            {
                observer.OnMovePointByChangeAnimObserved(__instance, __args, true);
            }
            catch
            {
                // Observation only.
            }
        }

        public static void MovePointByChangeAnimPostfix(object __instance, object[] __args)
        {
            HSceneLocationBridge observer = Observer;
            if (observer == null)
            {
                return;
            }

            try
            {
                observer.OnMovePointByChangeAnimObserved(__instance, __args, false);
            }
            catch
            {
                // Observation only.
            }
        }
#endif
    }
}
