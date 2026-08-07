// AutoKiss source file: KissPatchGate.cs
// Purpose: Provides static Harmony callbacks that force IsKissAction only while AutoKiss owns an active kiss.
// Notes: The gate only forces kiss state while AutoKiss explicitly owns the current action.

namespace AutoKiss
{
    // Stores the narrow Harmony patch state used while AutoKiss owns a kiss action.
    internal static class KissPatchGate
    {
        private static bool _forceKissAction;
        private static int _addKissObservedCount;

        internal static bool ForceKissAction
        {
            get { return _forceKissAction; }
            set { _forceKissAction = value; }
        }

        internal static int AddKissObservedCount
        {
            get { return _addKissObservedCount; }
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

        public static void AddKissPostfix()
        {
            _addKissObservedCount++;
        }
    }
}
