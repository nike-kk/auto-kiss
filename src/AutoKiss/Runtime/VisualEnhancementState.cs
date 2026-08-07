// AutoKiss source file: VisualEnhancementState.cs
// Purpose: Stores the current ownership and capability status of optional gaze and eye enhancements.
// Notes: Capability and ownership flags make it clear which visual properties AutoKiss may safely restore.

namespace AutoKiss
{
    // Diagnostic view of visual-enhancement ownership, availability, and current blend intensity.
    internal sealed class VisualEnhancementState
    {
        internal static readonly VisualEnhancementState Empty = new VisualEnhancementState();

        internal bool Enabled;
        internal bool Active;
        internal bool OwnedByAutoKiss;
        internal string Provider = "AutoKiss";
        internal string Status = "idle";
        internal string TargetIdentity = "-";
        internal float Intensity;
        internal bool NeckLookAvailable;
        internal bool EyeLookAvailable;
        internal bool EyeOpennessOwned;
    }
}
