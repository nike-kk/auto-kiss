// AutoKiss source file: DesktopCameraResolver.cs
// Purpose: Finds and scores the most likely non-VR gameplay camera for proximity calculations.
// Notes: Candidate cameras are rescored because camera mods may replace or reconfigure the active camera at runtime.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Describes the selected camera and the scored candidates considered during resolution.
    internal sealed class CameraSelection
    {
        internal Camera Camera;
        internal int CandidateCount;
        internal string CandidateSummary = "-";
    }

    // Ranks live Unity cameras and selects the camera that most likely represents the player view.
    internal sealed class DesktopCameraResolver
    {
        private sealed class ScoredCamera
        {
            internal Camera Camera;
            internal float Score;
        }

        private readonly ManualLogSource _log;
        private int _lastSelectedInstanceId;

        internal DesktopCameraResolver(ManualLogSource log)
        {
            _log = log;
        }

        internal CameraSelection Resolve(FemaleTarget target)
        {
            List<Camera> candidates = new List<Camera>();

            Camera main = null;
            try
            {
                main = Camera.main;
            }
            catch
            {
                // Some camera mods can temporarily leave MainCamera unresolved.
            }

            Camera[] all;
            try
            {
                all = Camera.allCameras;
            }
            catch (Exception ex)
            {
                _log.LogWarning("Camera scan failed: " + ex.Message);
                all = new Camera[0];
            }

            for (int i = 0; i < all.Length; i++)
            {
                Camera camera = all[i];
                if (!RuntimeUtil.IsAliveAndActive(camera))
                {
                    continue;
                }

                if (!candidates.Contains(camera))
                {
                    candidates.Add(camera);
                }
            }

            if (RuntimeUtil.IsAliveAndActive(main) && !candidates.Contains(main))
            {
                candidates.Add(main);
            }

            List<ScoredCamera> scored = new List<ScoredCamera>();
            for (int i = 0; i < candidates.Count; i++)
            {
                ScoredCamera item = new ScoredCamera();
                item.Camera = candidates[i];
                item.Score = Score(candidates[i], main, target);
                if (candidates[i].GetInstanceID() == _lastSelectedInstanceId)
                {
                    item.Score += 40f;
                }
                scored.Add(item);
            }

            scored.Sort(delegate(ScoredCamera a, ScoredCamera b)
            {
                return b.Score.CompareTo(a.Score);
            });

            CameraSelection selection = new CameraSelection();
            selection.CandidateCount = scored.Count;
            selection.Camera = scored.Count == 0 ? null : scored[0].Camera;
            _lastSelectedInstanceId = selection.Camera == null ? 0 : selection.Camera.GetInstanceID();
            selection.CandidateSummary = BuildSummary(scored);
            return selection;
        }

        private static string BuildSummary(List<ScoredCamera> scored)
        {
            if (scored == null || scored.Count == 0)
            {
                return "none";
            }

            StringBuilder builder = new StringBuilder(320);
            int count = Mathf.Min(4, scored.Count);
            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    builder.Append(" | ");
                }

                ScoredCamera item = scored[i];
                builder.Append(i + 1);
                builder.Append(':');
                builder.Append(item.Camera == null ? "<destroyed>" : item.Camera.name);
                builder.Append('=');
                builder.Append(item.Score.ToString("0.0", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        private static float Score(Camera camera, Camera main, FemaleTarget target)
        {
            float score = 0f;

            if (camera == main)
            {
                score += 1000f;
            }

            if (camera.targetTexture == null)
            {
                score += 300f;
            }
            else
            {
                score -= 1000f;
            }

            string lowerName = camera.name.ToLowerInvariant();
            if (lowerName.Contains("main"))
            {
                score += 100f;
            }
            if (lowerName.Contains("ui") || lowerName.Contains("canvas"))
            {
                score -= 500f;
            }

            score += camera.depth;

            if (target != null && target.IsValid)
            {
                Vector3 viewport = camera.WorldToViewportPoint(target.MouthPosition);
                if (viewport.z > 0f)
                {
                    score += 500f;
                    float dx = viewport.x - 0.5f;
                    float dy = viewport.y - 0.5f;
                    score -= (dx * dx + dy * dy) * 250f;

                    if (viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f)
                    {
                        score += 500f;
                    }
                }
                else
                {
                    score -= 500f;
                }
            }

            return score;
        }
    }
}
