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

            return string.Format(CultureInfo.InvariantCulture,
                "AutoKiss debug | scene={0} h={1} vr={2} state={3} enabled={4} always={5} aibuMode={6} active={7} " +
                "mode={8} animation={9} world={10:0.000} optical={11:0.000} " +
                "trigger={12:0.000} metric={13} depth={14:0.000} viewport=({15:0.000},{16:0.000}) " +
                "look={17:0.0} face={18:0.0} finish={19}",
                Safe(state.SceneName), state.IsHScene, state.IsVrScene, Safe(kiss.State),
                kiss.RuntimeEnabled, kiss.AlwaysKiss, kiss.UseAibuKissMode, kiss.ActionActive, Safe(kiss.ModeName),
                Safe(kiss.AnimationName), sample.WorldDistance, sample.OpticalDistance,
                kiss.EffectiveDistance, Safe(kiss.DistanceMetric), sample.CameraDepth,
                sample.MouthViewport.x, sample.MouthViewport.y, sample.LookAngle,
                sample.FaceAngle, Safe(kiss.FinishGateStatus));
        }

        private static string Safe(string value)
        {
            return string.IsNullOrEmpty(value) ? "-" : value.Replace('\n', ' ').Replace('\r', ' ');
        }
    }
}
