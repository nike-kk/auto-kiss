// AutoKiss source file: KissRuntimeState.cs
// Purpose: Stores the read-only status snapshot produced by the proximity controller for diagnostics and visual effects.
// Notes: This snapshot is read-only from the perspective of diagnostics and visual helpers.

namespace AutoKiss
{
    // Diagnostic view of the current automatic-kiss state machine and game-side kiss bridge.
    internal sealed class KissRuntimeState
    {
        internal static readonly KissRuntimeState Empty = new KissRuntimeState();

        internal bool RuntimeEnabled;
        internal bool AlwaysKiss;
        internal bool UseAibuKissMode;
        internal bool ActionActive;
        internal bool BridgeReady;
        internal string ActiveKissEngineProvider = "AutoKiss";
        internal CompatibilityState Compatibility = CompatibilityState.Empty;
        internal string State = "Disabled";
        internal string Decision = "-";
        internal string BridgeStatus = "not resolved";
        internal string FinishGateStatus = "none";
        internal string FinishPolicy = "AllowFinishAndStopKiss";
        internal bool UseWorldDistance;
        internal bool ContinueAcrossPositionChanges;
        internal float EffectiveDistance;
        internal string DistanceMetric = "optical";
        internal string ModeName = "-";
        internal string AnimationName = "-";
        internal float CandidateSeconds;
        internal float ExitInvalidSeconds;
        internal float CooldownSeconds;
        internal int StartCount;
        internal bool RecoveryPending;
        internal string RecoveryStatus = "idle";
        internal string AibuContext = "-";
        internal int PreviousActionUseItem = -1;
    }
}
