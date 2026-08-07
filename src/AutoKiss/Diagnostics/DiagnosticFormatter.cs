// AutoKiss source file: DiagnosticFormatter.cs
// Purpose: Converts the current diagnostic state into a compact single-line BepInEx log message.
// Notes: Formatting is intentionally side-effect free so diagnostics cannot change runtime state.

using System.Globalization;

namespace AutoKiss
{
    // Formats compact diagnostic log entries without writing diagnostic files.
    internal static class DiagnosticFormatter
    {
        internal static string FormatOneLine(DiagnosticState state)
        {
            DiagnosticSample sample = state.Sample ?? DiagnosticSample.Empty;
            KissRuntimeState kiss = state.Kiss ?? KissRuntimeState.Empty;
            CompatibilityState compatibility = state.Compatibility ?? kiss.Compatibility ?? CompatibilityState.Empty;
            VisualEnhancementState visual = state.Visual ?? VisualEnhancementState.Empty;

            return string.Format(CultureInfo.InvariantCulture,
                "AutoKiss debug | scene={0} h={1} vr={2} state={3} enabled={4} active={5} " +
                "engine={6}/{7} gaze={8} mode={9} animation={10} world={11:0.000} optical={12:0.000} " +
                "trigger={13:0.000} metric={14} depth={15:0.000} viewport=({16:0.000},{17:0.000}) " +
                "look={18:0.0} face={19:0.0} finish={20} visual={21}/{22}",
                Safe(state.SceneName), state.IsHScene, state.IsVrScene, Safe(kiss.State),
                kiss.RuntimeEnabled, kiss.ActionActive, Safe(kiss.ActiveKissEngineProvider),
                compatibility.KissEngineProvider, compatibility.GazeProvider, Safe(kiss.ModeName),
                Safe(kiss.AnimationName), sample.WorldDistance, sample.OpticalDistance,
                kiss.EffectiveDistance, Safe(kiss.DistanceMetric), sample.CameraDepth,
                sample.MouthViewport.x, sample.MouthViewport.y, sample.LookAngle,
                sample.FaceAngle, Safe(kiss.FinishGateStatus), visual.Active, Safe(visual.Provider));
        }

        private static string Safe(string value)
        {
            return string.IsNullOrEmpty(value) ? "-" : value.Replace('\n', ' ').Replace('\r', ' ');
        }
    }
}
