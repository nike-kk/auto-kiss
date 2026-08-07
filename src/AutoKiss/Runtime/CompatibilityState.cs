// AutoKiss source file: CompatibilityState.cs
// Purpose: Defines immutable-style runtime data describing optional-plugin availability, provider resolution, and compatibility warnings.
// Notes: Provider resolution results are represented separately from detection logic to simplify diagnostics.

namespace AutoKiss
{
    // Effective game-side kiss engine selected after compatibility checks.
    internal enum EffectiveKissEngineProvider
    {
        AutoKiss = 0,
        SensibleH = 1
    }

    // Effective owner of neck, gaze, blink, and eye-openness changes.
    internal enum EffectiveGazeProvider
    {
        AutoKiss = 0,
        SensibleH = 1
    }

    // Snapshot of optional-plugin detection and the providers selected for the current runtime context.
    internal sealed class CompatibilityState
    {
        internal static readonly CompatibilityState Empty = new CompatibilityState();

        internal int Revision;
        internal bool SensibleHInstalled;
        internal bool SensibleHOperational;
        internal bool SensibleHKissAvailable;
        internal bool SensibleHEyeNeckEnabled;
        internal string SensibleHState = "not installed";
        internal string SensibleHFrenchKissState = "unknown";

        internal bool CyuNoVRInstalled;
        internal bool CyuNoVREnabledKnown;
        internal bool CyuNoVREnabled;
        internal string CyuNoVRState = "not installed";

        internal EffectiveKissEngineProvider KissEngineProvider = EffectiveKissEngineProvider.AutoKiss;
        internal EffectiveGazeProvider GazeProvider = EffectiveGazeProvider.AutoKiss;
        internal bool AllowSensibleHFallback;
        internal string KissEngineProviderReason = "Auto preference resolved to the built-in AutoKiss engine";
        internal string GazeProviderReason = "default AutoKiss gaze";
        internal string Warning = "none";

        internal CompatibilityState Clone()
        {
            return (CompatibilityState)MemberwiseClone();
        }
    }
}
