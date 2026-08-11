// AutoKiss source file: DesktopCameraResolver.cs
// Purpose: Finds and stabilizes the non-VR gameplay camera used for proximity calculations.
// Notes: Camera identity is determined primarily from camera role and hierarchy, not from whether
// the current female mouth happens to be visible. This prevents temporary look-away movement from
// causing AutoKiss to switch to a UI or auxiliary camera.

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
        internal string SelectionReason = "-";
    }

    // Ranks live Unity cameras and selects the camera that most likely represents the player view.
    internal sealed class DesktopCameraResolver
    {
        // A challenger must beat the currently selected gameplay camera by this margin before
        // AutoKiss changes cameras. This avoids camera churn when only viewport visibility changes.
        private const float CameraSwitchMargin = 250f;

        private sealed class ScoredCamera
        {
            internal Camera Camera;
            internal float Score;
            internal string Path;
        }

        private readonly ManualLogSource _log;
        private int _lastMainCameraInstanceId = Int32.MinValue;

        internal DesktopCameraResolver(ManualLogSource log)
        {
            _log = log;
        }

        // Forget the last camera-role observation after a Unity scene transition.
        internal void Invalidate()
        {
            _lastMainCameraInstanceId = Int32.MinValue;
        }

        // Normal operation does not need Camera.allCameras on a fixed timer. Re-scan only if the
        // selected camera is no longer usable or Unity's eligible MainCamera identity has changed.
        internal bool NeedsRescan(Camera currentCamera)
        {
            if (!RuntimeUtil.IsAliveAndActive(currentCamera))
            {
                return true;
            }

            string currentPath = RuntimeUtil.TransformPath(currentCamera.transform);
            if (IsClearlyNonGameplayCamera(currentCamera, currentPath))
            {
                return true;
            }

            Camera main = GetEligibleMainCamera();
            int mainId = CameraInstanceId(main);
            return _lastMainCameraInstanceId == Int32.MinValue ||
                mainId != _lastMainCameraInstanceId;
        }

        // Resolve the best gameplay camera while preferring a still-valid current camera unless a
        // structurally stronger candidate appears (for example, a newly activated MainCamera).
        internal CameraSelection Resolve(FemaleTarget target, Camera currentCamera)
        {
            List<Camera> candidates = new List<Camera>();

            Camera main = GetEligibleMainCamera();
            _lastMainCameraInstanceId = CameraInstanceId(main);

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
                AddCandidate(candidates, all[i]);
            }

            // Camera.main and the previously selected camera are added explicitly because camera
            // mods can alter the camera list while the H-scene hierarchy is being reconfigured.
            AddCandidate(candidates, main);
            AddCandidate(candidates, currentCamera);

            List<ScoredCamera> scored = new List<ScoredCamera>();
            for (int i = 0; i < candidates.Count; i++)
            {
                Camera camera = candidates[i];
                string path = RuntimeUtil.TransformPath(camera.transform);
                if (IsClearlyNonGameplayCamera(camera, path))
                {
                    continue;
                }

                ScoredCamera item = new ScoredCamera();
                item.Camera = camera;
                item.Path = path;
                item.Score = Score(camera, path, main, target);
                scored.Add(item);
            }

            scored.Sort(delegate(ScoredCamera a, ScoredCamera b)
            {
                return b.Score.CompareTo(a.Score);
            });

            CameraSelection selection = new CameraSelection();
            selection.CandidateCount = scored.Count;
            selection.CandidateSummary = BuildSummary(scored);

            if (scored.Count == 0)
            {
                selection.Camera = null;
                selection.SelectionReason = "no eligible gameplay camera";
                return selection;
            }

            ScoredCamera best = scored[0];
            ScoredCamera current = FindCamera(scored, currentCamera);

            // Mouth visibility is intentionally only a small tie-breaker in Score(). If the current
            // gameplay camera remains alive, require a meaningful structural advantage before
            // switching to a different candidate.
            if (current != null && best.Camera != current.Camera &&
                best.Score < current.Score + CameraSwitchMargin)
            {
                selection.Camera = current.Camera;
                selection.SelectionReason = "retained current camera; challenger margin=" +
                    (best.Score - current.Score).ToString("0.0", CultureInfo.InvariantCulture);
                return selection;
            }

            selection.Camera = best.Camera;
            selection.SelectionReason = current == null
                ? "selected highest-scoring gameplay camera"
                : (best.Camera == current.Camera
                    ? "current camera remains highest-scoring"
                    : "switched to stronger gameplay camera; margin=" +
                        (best.Score - current.Score).ToString("0.0", CultureInfo.InvariantCulture));
            return selection;
        }


        private static Camera GetEligibleMainCamera()
        {
            Camera main = null;
            try
            {
                main = Camera.main;
            }
            catch
            {
                // Some camera mods can temporarily leave MainCamera unresolved.
            }

            if (!RuntimeUtil.IsAliveAndActive(main))
            {
                return null;
            }

            string path = RuntimeUtil.TransformPath(main.transform);
            return IsClearlyNonGameplayCamera(main, path) ? null : main;
        }

        private static int CameraInstanceId(Camera camera)
        {
            if (camera == null)
            {
                return 0;
            }

            try { return camera.GetInstanceID(); }
            catch { return 0; }
        }

        private static void AddCandidate(List<Camera> candidates, Camera camera)
        {
            if (!RuntimeUtil.IsAliveAndActive(camera) || candidates.Contains(camera))
            {
                return;
            }

            candidates.Add(camera);
        }

        private static ScoredCamera FindCamera(List<ScoredCamera> scored, Camera camera)
        {
            if (camera == null)
            {
                return null;
            }

            int instanceId;
            try
            {
                instanceId = camera.GetInstanceID();
            }
            catch
            {
                return null;
            }

            for (int i = 0; i < scored.Count; i++)
            {
                Camera candidate = scored[i].Camera;
                if (candidate != null && candidate.GetInstanceID() == instanceId)
                {
                    return scored[i];
                }
            }

            return null;
        }

        private static string BuildSummary(List<ScoredCamera> scored)
        {
            if (scored == null || scored.Count == 0)
            {
                return "none";
            }

            StringBuilder builder = new StringBuilder(640);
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
                builder.Append(String.IsNullOrEmpty(item.Path) ? "<unknown>" : item.Path);
                builder.Append('=');
                builder.Append(item.Score.ToString("0.0", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        // Reject cameras whose hierarchy clearly identifies them as UI rather than gameplay. The
        // full transform path is required here: a common UI camera is simply named "Camera" but
        // lives below a "Canvas" object, so checking camera.name alone is insufficient.
        private static bool IsClearlyNonGameplayCamera(Camera camera, string path)
        {
            string lowerName = camera.name == null ? "" : camera.name.ToLowerInvariant();
            string lowerPath = String.IsNullOrEmpty(path) ? "" : path.ToLowerInvariant();

            if (HasPathSegment(lowerPath, "canvas") ||
                HasPathSegment(lowerPath, "ui") ||
                HasPathSegment(lowerPath, "gui") ||
                HasPathSegment(lowerPath, "eventsystem"))
            {
                return true;
            }

            if (lowerName.IndexOf("uicamera") >= 0 ||
                lowerName.IndexOf("ui camera") >= 0 ||
                lowerName.IndexOf("canvas") >= 0)
            {
                return true;
            }

            return false;
        }

        private static bool HasPathSegment(string lowerPath, string segment)
        {
            if (String.IsNullOrEmpty(lowerPath) || String.IsNullOrEmpty(segment))
            {
                return false;
            }

            if (String.Equals(lowerPath, segment, StringComparison.Ordinal) ||
                lowerPath.StartsWith(segment + "/", StringComparison.Ordinal) ||
                lowerPath.EndsWith("/" + segment, StringComparison.Ordinal))
            {
                return true;
            }

            return lowerPath.IndexOf("/" + segment + "/") >= 0;
        }

        // Score camera role and hierarchy heavily; score current target visibility only lightly.
        // A player looking away from the woman's mouth must not make AutoKiss reinterpret another
        // live Unity camera as the player view.
        private static float Score(Camera camera, string path, Camera main, FemaleTarget target)
        {
            float score = 0f;
            string lowerName = camera.name == null ? "" : camera.name.ToLowerInvariant();
            string lowerPath = String.IsNullOrEmpty(path) ? "" : path.ToLowerInvariant();

            if (camera == main)
            {
                score += 1000f;
            }

            // The normal screen camera renders directly to the display. RenderTexture cameras are
            // commonly mirrors, previews, or auxiliary effects and should not win ordinary ties.
            if (camera.targetTexture == null)
            {
                score += 300f;
            }
            else
            {
                score -= 1200f;
            }

            // KK/KKS H-scene cameras normally live below HScene/CameraBase. Camera mods often place
            // their active camera under the same hierarchy, so path identity is a strong signal.
            if (lowerPath.IndexOf("hscene/camerabase") >= 0)
            {
                score += 1400f;
            }
            else if (HasPathSegment(lowerPath, "camerabase"))
            {
                score += 800f;
            }
            else if (HasPathSegment(lowerPath, "hscene"))
            {
                score += 300f;
            }

            if (lowerName.IndexOf("main") >= 0)
            {
                score += 100f;
            }

            // Back/auxiliary cameras can be active with no target texture. Penalize rather than
            // hard-reject them so unusual camera mods still have a fallback if no better view exists.
            if (lowerName.IndexOf("backcamera") >= 0 || lowerName.IndexOf("back camera") >= 0)
            {
                score -= 700f;
            }

            // Camera.depth is useful as a weak ordering hint, but some game cameras use extreme
            // values. Clamp it so depth cannot overpower actual camera-role evidence.
            score += Mathf.Clamp(camera.depth, -100f, 100f);

            // Target visibility is deliberately a small tie-breaker only. The old implementation
            // awarded up to roughly 1000 points here, which allowed Canvas/Camera to replace the
            // real H-scene camera merely because the player temporarily looked away from the mouth.
            if (target != null && target.IsValid)
            {
                Vector3 viewport = camera.WorldToViewportPoint(target.MouthPosition);
                if (viewport.z > 0f)
                {
                    score += 20f;

                    bool visible = viewport.x >= 0f && viewport.x <= 1f &&
                        viewport.y >= 0f && viewport.y <= 1f;
                    if (visible)
                    {
                        score += 40f;
                    }

                    float dx = viewport.x - 0.5f;
                    float dy = viewport.y - 0.5f;
                    float centerPenalty = (dx * dx + dy * dy) * 10f;
                    score -= Mathf.Min(centerPenalty, 20f);
                }
                else
                {
                    score -= 20f;
                }
            }

            return score;
        }
    }
}
