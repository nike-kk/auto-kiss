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
                "AutoKiss debug | scene={0} h={1} vr={2} state={3} enabled={4} always={5} aibuMode={6} active={7} " +
                "engine={8}/{9} gaze={10} mode={11} animation={12} world={13:0.000} optical={14:0.000} " +
                "trigger={15:0.000} metric={16} depth={17:0.000} viewport=({18:0.000},{19:0.000}) " +
                "look={20:0.0} face={21:0.0} finish={22} visual={23}/{24}",
                Safe(state.SceneName), state.IsHScene, state.IsVrScene, Safe(kiss.State),
                kiss.RuntimeEnabled, kiss.AlwaysKiss, kiss.UseAibuKissMode, kiss.ActionActive, Safe(kiss.ActiveKissEngineProvider),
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
