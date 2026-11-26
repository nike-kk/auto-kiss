// Read-only compatibility diagnostics; never consumed by execution logic.
namespace AutoKiss
{
    internal sealed class CompatibilityState
    {
        internal static readonly CompatibilityState Empty = new CompatibilityState();
        internal bool CyuNoVRInstalled;
        internal bool CyuNoVREnabledKnown;
        internal string CyuNoVRState = "not installed";
        internal string Warning = "none";
    }
}
