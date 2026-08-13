// AutoKiss source file: DebugOverlay.cs
// Purpose: Renders the optional in-game diagnostics overlay used to inspect scene, distance, provider, and state-machine data.
// Notes: Rendering is debug-only and never participates in kiss decisions.

using System.Globalization;
using System.Text;
using UnityEngine;

namespace AutoKiss
{
    // Renders the optional diagnostic overlay when Debug Mode is enabled.
    internal sealed class DebugOverlay
    {
        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _headerStyle;
        private Texture2D _background;

        internal void Draw(DiagnosticState state)
        {
            EnsureStyles();

            float width = Mathf.Min(790f, Screen.width - 24f);
            float height = state.IsHScene ? 990f : 270f;
            Rect rect = new Rect(12f, 12f, width, Mathf.Min(height, Screen.height - 24f));
            GUI.Box(rect, GUIContent.none, _boxStyle);

            GUILayout.BeginArea(new Rect(rect.x + 12f, rect.y + 8f, rect.width - 24f, rect.height - 16f));
            GUILayout.Label("AutoKiss Flow v0.5.0 — diagnostics", _headerStyle);
            GUILayout.Label("AlwaysKiss defaults to K; other shortcuts are unassigned. Configure diagnostic keys in Debug Mode.", _labelStyle);
            GUILayout.Label("SensibleH activity and ownership are resolved at runtime. AutoKiss does not control tongue or FrenchKiss effects.", _labelStyle);

            KissRuntimeState kiss = state.Kiss ?? KissRuntimeState.Empty;
            GUILayout.Space(4f);
            GUILayout.Label("State: " + Safe(kiss.State) + " | Auto=" + kiss.RuntimeEnabled +
                " | Always=" + kiss.AlwaysKiss + " | AibuMode=" + kiss.UseAibuKissMode + " | Active=" + kiss.ActionActive +
                " | Bridge=" + kiss.BridgeReady, _labelStyle);
            GUILayout.Label("Decision: " + Safe(kiss.Decision), _labelStyle);

            if (!state.IsHScene)
            {
                GUILayout.Space(4f);
                GUILayout.Label(state.IsVrScene
                    ? "A VR H scene was detected. AutoKiss intentionally ignores VR scenes."
                    : "Waiting for a normal (non-VR) H scene...", _labelStyle);
                GUILayout.Label("Scene: " + Safe(state.SceneName), _labelStyle);
                GUILayout.Label("Controller: " + Safe(state.HControllerIdentity), _labelStyle);
                GUILayout.EndArea();
                return;
            }

            GUILayout.Space(5f);
            GUILayout.Label(BuildText(state), _labelStyle);
            GUILayout.EndArea();
        }

        internal void Dispose()
        {
            if (_background != null)
            {
                UnityEngine.Object.Destroy(_background);
                _background = null;
            }
            _boxStyle = null;
            _labelStyle = null;
            _headerStyle = null;
        }

        private string BuildText(DiagnosticState state)
        {
            StringBuilder builder = new StringBuilder(3100);
            DiagnosticSample sample = state.Sample ?? DiagnosticSample.Empty;
            KissRuntimeState kiss = state.Kiss ?? KissRuntimeState.Empty;
            CompatibilityState compat = state.Compatibility ?? kiss.Compatibility ?? CompatibilityState.Empty;
            VisualEnhancementState visual = state.Visual ?? VisualEnhancementState.Empty;
            Camera camera = state.Camera;

            Line(builder, "Scene", Safe(state.SceneName));
            Line(builder, "H controller", Safe(state.HControllerIdentity));
            Line(builder, "Action bridge", Safe(kiss.BridgeStatus));
            Line(builder, "Active kiss engine", Safe(kiss.ActiveKissEngineProvider));
            Line(builder, "Resolved kiss engine", compat.KissEngineProvider + " | " + Safe(compat.KissEngineProviderReason));
            Line(builder, "Resolved gaze provider", compat.GazeProvider + " | " + Safe(compat.GazeProviderReason));
            Line(builder, "SensibleH", Safe(compat.SensibleHState));
            Line(builder, "SensibleH capabilities", "kiss=" + compat.SensibleHKissAvailable +
                " eyeNeck=" + compat.SensibleHEyeNeckEnabled + " french=" + Safe(compat.SensibleHFrenchKissState));
            Line(builder, "CyuNoVR", Safe(compat.CyuNoVRState));
            Line(builder, "Compatibility warning", Safe(compat.Warning));
            Line(builder, "Finish policy", Safe(kiss.FinishPolicy));
            Line(builder, "Finish gate", Safe(kiss.FinishGateStatus));
            Line(builder, "AlwaysKiss", kiss.AlwaysKiss.ToString());
            Line(builder, "Use Aibu kiss mode", kiss.UseAibuKissMode.ToString());
            Line(builder, "Continue position changes", kiss.ContinueAcrossPositionChanges.ToString());
            Line(builder, "Mode / animation", Safe(kiss.ModeName) + " / " + Safe(kiss.AnimationName));
            Line(builder, "Kiss state", Safe(kiss.State) + "  starts=" + kiss.StartCount);
            Line(builder, "Kiss decision", Safe(kiss.Decision));
            Line(builder, "Aibu recovery", (kiss.RecoveryPending ? "pending | " : "") + Safe(kiss.RecoveryStatus));
            Line(builder, "Captured Aibu", Safe(kiss.AibuContext) + "  priorIndex=" + kiss.PreviousActionUseItem);
            Line(builder, "Timers cand/exit/cool", F(kiss.CandidateSeconds) + " / " +
                F(kiss.ExitInvalidSeconds) + " / " + F(kiss.CooldownSeconds) + " s");
            Line(builder, "Visual enhancements", (visual.Active ? "active" : "inactive") +
                " enabled=" + visual.Enabled + " provider=" + Safe(visual.Provider));
            Line(builder, "Visual ownership", "AutoKiss=" + visual.OwnedByAutoKiss +
                " neck=" + visual.NeckLookAvailable + " eyes=" + visual.EyeLookAvailable +
                " openness=" + visual.EyeOpennessOwned + " intensity=" + F(visual.Intensity));
            Line(builder, "Visual status", Safe(visual.Status));

            Line(builder, "Camera", camera == null ? "NOT RESOLVED" : RuntimeUtil.CameraIdentity(camera));
            Line(builder, "Camera candidates", state.CameraCandidateCount + "  " + Safe(state.CameraCandidateSummary));
            Line(builder, "Camera selection", Safe(state.CameraSelectionReason));
            if (camera != null)
            {
                Line(builder, "Camera path", RuntimeUtil.TransformPath(camera.transform));
                Line(builder, "FOV / near / depth", F(camera.fieldOfView) + " / " + F(camera.nearClipPlane) + " / " + F(camera.depth));
                Line(builder, "Camera position", V(camera.transform.position));
            }

            Line(builder, "Female target", state.Target == null
                ? "NOT RESOLVED"
                : state.TargetDisplayIndex + "/" + state.TargetCount + "  " + state.Target.Identity);
            if (state.Target != null)
            {
                Line(builder, "Mouth / head source", state.Target.MouthSourceName + " / " + state.Target.HeadSourceName);
                Line(builder, "Mouth anchor", Safe(state.Target.MouthResolution) +
                    "  head-local distance=" + F(state.Target.MouthHeadLocalDistance));
            }

            Line(builder, "Player mouth offset", V(state.PlayerMouthOffset));
            Line(builder, "Player mouth world", V(sample.PlayerMouthPosition));
            Line(builder, "Female mouth world", V(sample.TargetMouthPosition));
            Line(builder, "Female head world", V(sample.TargetHeadPosition));
            Line(builder, "World distance", F(sample.WorldDistance) + " m  enabled=" + kiss.UseWorldDistance);
            Line(builder, "Optical distance", F(sample.OpticalDistance) + " m  (ref FOV " + F(state.ReferenceFov) + ")");
            Line(builder, "Trigger distance", F(kiss.EffectiveDistance) + " m  (" + Safe(kiss.DistanceMetric) + ")");
            Line(builder, "Camera depth", F(sample.CameraDepth) + " m");
            Line(builder, "Viewport xyz", V(sample.MouthViewport) + "  visible=" + sample.IsInViewport);
            Line(builder, "Look / face angle", F(sample.LookAngle) + "° / " + F(sample.FaceAngle) + "°");
            Line(builder, "Optical approach speed", F(sample.ApproachSpeed) + " m/s  " + sample.Trend);
            Line(builder, "Camera / FOV rate", F(sample.CameraMoveSpeed) + " m/s / " + F(sample.FovRate) + " °/s");
            Line(builder, "Recent zoom mode", Safe(sample.RecentZoomMode));

            return builder.ToString();
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null)
            {
                return;
            }

            _background = new Texture2D(1, 1, TextureFormat.ARGB32, false);
            _background.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.84f));
            _background.Apply();

            _boxStyle = new GUIStyle(GUI.skin.box);
            _boxStyle.normal.background = _background;

            _labelStyle = new GUIStyle(GUI.skin.label);
            _labelStyle.fontSize = 13;
            _labelStyle.normal.textColor = Color.white;
            _labelStyle.wordWrap = false;

            _headerStyle = new GUIStyle(_labelStyle);
            _headerStyle.fontSize = 16;
            _headerStyle.fontStyle = FontStyle.Bold;
        }

        private static void Line(StringBuilder builder, string key, string value)
        {
            builder.Append(key.PadRight(25));
            builder.Append(": ");
            builder.AppendLine(value ?? "-");
        }

        private static string V(Vector3 value)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.000}, {1:0.000}, {2:0.000})", value.x, value.y, value.z);
        }

        private static string F(float value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static string Safe(string value)
        {
            return string.IsNullOrEmpty(value) ? "-" : value;
        }
    }
}
