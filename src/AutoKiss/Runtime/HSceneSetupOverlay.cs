// AutoHSetup source file: HSceneSetupOverlay.cs
// Purpose: Shows optional visual feedback for the active Aibu-to-Sonyu countdown.
// Notes: The overlay owns no timing state; HSceneSetupController remains the single source of truth.

using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneSetupOverlay
    {
        private readonly PluginConfig _config;

        internal HSceneSetupOverlay(PluginConfig config)
        {
            _config = config;
        }

        internal void Draw(HSceneSetupController flow)
        {
            if (flow == null || !_config.ShowAibuToSonyuCountdown.Value || !flow.CountdownActive)
            {
                return;
            }

            float duration = flow.CountdownDurationSeconds;
            float remaining = flow.CountdownRemainingSeconds;
            float progress = duration <= 0f ? 1f : Mathf.Clamp01(1f - remaining / duration);
            bool paused = flow.CountdownPaused;
            AibuToSonyuCountdownStyle style = _config.AibuToSonyuCountdownStyle.Value;

            float width = 280f;
            float height = style == AibuToSonyuCountdownStyle.ProgressBarAndSeconds ? 54f : 34f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, 16f, width, height);
            GUI.Box(rect, GUIContent.none);

            if (style == AibuToSonyuCountdownStyle.Seconds ||
                style == AibuToSonyuCountdownStyle.ProgressBarAndSeconds)
            {
                string text = paused
                    ? ("Sonyu (Insert) in " + remaining.ToString("0.0") + " s  [PAUSED]")
                    : ("Sonyu (Insert) in " + remaining.ToString("0.0") + " s");
                GUI.Label(new Rect(rect.x + 8f, rect.y + 5f, rect.width - 16f, 22f), text);
            }

            if (style == AibuToSonyuCountdownStyle.ProgressBar ||
                style == AibuToSonyuCountdownStyle.ProgressBarAndSeconds)
            {
                float y = style == AibuToSonyuCountdownStyle.ProgressBarAndSeconds
                    ? rect.y + 31f
                    : rect.y + 11f;
                Rect track = new Rect(rect.x + 8f, y, rect.width - 16f, 13f);
                GUI.Box(track, GUIContent.none);
                float innerWidth = Mathf.Max(0f, (track.width - 4f) * progress);
                if (innerWidth > 0f)
                {
                    GUI.Box(new Rect(track.x + 2f, track.y + 2f, innerWidth, track.height - 4f), GUIContent.none);
                }
                if (style == AibuToSonyuCountdownStyle.ProgressBar && paused)
                {
                    GUI.Label(new Rect(rect.x + 8f, rect.y - 1f, rect.width - 16f, 18f), "PAUSED");
                }
            }
        }
    }
}
