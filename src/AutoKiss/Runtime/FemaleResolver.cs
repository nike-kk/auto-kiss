// AutoKiss source file: FemaleResolver.cs
// Purpose: Discovers female character targets and resolves stable mouth, head, and face-orientation transforms.
// Notes: Target resolution prefers stable mouth transforms but falls back safely when a character rig differs.

using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Wraps a discovered female character and the transforms needed for mouth and face calculations.
    internal sealed class FemaleTarget
    {
        internal MonoBehaviour ChaControl;
        internal Transform Root;
        internal Transform MouthTransform;
        internal Transform HeadTransform;
        internal bool MouthUsesHeadFallback;
        internal Vector3 HeadFallbackLocalOffset;
        internal string MouthSourceName;
        internal string MouthResolution;
        internal float MouthHeadLocalDistance;
        internal string HeadSourceName;
        internal string Identity;

        internal bool IsValid
        {
            get
            {
                return RuntimeUtil.IsAliveAndActive(ChaControl) &&
                       Root != null &&
                       HeadTransform != null;
            }
        }

        internal Vector3 MouthPosition
        {
            get
            {
                if (!MouthUsesHeadFallback && MouthTransform != null)
                {
                    return MouthTransform.position;
                }

                return HeadTransform.TransformPoint(HeadFallbackLocalOffset);
            }
        }

        internal Vector3 HeadPosition
        {
            get { return HeadTransform == null ? Vector3.zero : HeadTransform.position; }
        }
    }

    // Resolves active female characters and automatically selects the most relevant mouth target.
    internal sealed class FemaleResolver
    {
        // A small hysteresis prevents the selected partner from oscillating when two mouths are
        // almost equally close to the camera. Distances are compared using the same optical/world
        // policy that drives the AutoKiss entry condition.
        private const float TargetSwitchHysteresisMeters = 0.03f;
        private const float ManualCycleHoldSeconds = 2.0f;
        private const float OutsideViewportPenalty = 100f;
        private const float BehindCameraPenalty = 10000f;

        // Mouth proximity must be based on a stable facial anchor, not a tongue object. Some
        // character rigs or head mods can move o_tang/cf_J_Tang_* far away from the visible lips,
        // which otherwise creates both missed detections and false-positive proximity triggers.
        private const float MaxStableMouthHeadLocalDistance = 0.14f;
        private static readonly Vector3 DefaultHeadMouthLocalOffset = new Vector3(0f, -0.055f, 0.085f);

        private static readonly string[] StableMouthNames =
        {
            "cf_J_MouthCavity",
            "cf_J_MouthBase"
        };

        private static readonly string[] HeadNames =
        {
            "cf_J_Head",
            "cf_J_Head_s",
            "cf_J_FaceRoot"
        };

        private readonly ManualLogSource _log;
        private readonly List<FemaleTarget> _cachedTargets = new List<FemaleTarget>();
        private int _selectedDisplayIndex;
        private string _selectedIdentity;
        private bool _cycleRequested;
        private float _manualSelectionHoldUntil;

        internal FemaleResolver(ManualLogSource log)
        {
            _log = log;
        }

        internal int SelectedDisplayIndex
        {
            get { return _selectedDisplayIndex; }
        }

        internal void CycleSelection()
        {
            _cycleRequested = true;
        }

        // Drop cached character references when the active Unity scene changes or the session
        // explicitly resets. The next ResolveTargets call performs one complete character scan.
        internal void Invalidate()
        {
            _cachedTargets.Clear();
            _selectedDisplayIndex = 0;
            _selectedIdentity = null;
            _cycleRequested = false;
            _manualSelectionHoldUntil = 0f;
        }

        // Character discovery is intentionally separate from target selection. Once the active
        // ChaControl and facial anchors are resolved, reuse them while they remain valid instead of
        // walking every MonoBehaviour and every character Transform hierarchy on a fixed timer.
        // A forced refresh is used only during H-scene warm-up or explicit invalidation.
        internal List<FemaleTarget> ResolveTargets(Camera camera, bool forceRefresh)
        {
            if (!forceRefresh && CachedTargetsAreValid())
            {
                return _cachedTargets;
            }

            List<FemaleTarget> targets = new List<FemaleTarget>();
            MonoBehaviour[] behaviours;

            try
            {
                behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            }
            catch (Exception ex)
            {
                _log.LogWarning("Female scan failed: " + ex.Message);
                return targets;
            }

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (!RuntimeUtil.IsAliveAndActive(behaviour))
                {
                    continue;
                }

                Type type;
                try
                {
                    type = behaviour.GetType();
                }
                catch
                {
                    continue;
                }

                if (!String.Equals(type.Name, "ChaControl", StringComparison.Ordinal))
                {
                    continue;
                }

                FemaleTarget target = TryBuildTarget(behaviour);
                if (target != null)
                {
                    targets.Add(target);
                }
            }

            // Keep a deterministic order for diagnostics and the manual debug-cycle shortcut.
            // Automatic selection below performs its own proximity scoring each frame.
            targets.Sort(delegate(FemaleTarget a, FemaleTarget b)
            {
                return ScoreScreenPosition(a, camera).CompareTo(ScoreScreenPosition(b, camera));
            });

            _cachedTargets.Clear();
            _cachedTargets.AddRange(targets);
            return _cachedTargets;
        }

        private bool CachedTargetsAreValid()
        {
            if (_cachedTargets.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < _cachedTargets.Count; i++)
            {
                FemaleTarget target = _cachedTargets[i];
                if (target == null || !target.IsValid)
                {
                    return false;
                }
            }

            return true;
        }

        // Selects the closest usable target when multiple female characters are present.
        // The current target is retained until another target is meaningfully better, which avoids
        // rapid A/B switching when both mouths are at almost the same apparent distance.
        internal FemaleTarget SelectTarget(
            List<FemaleTarget> targets,
            Camera camera,
            Vector3 playerMouthOffset,
            float referenceFov,
            bool useWorldDistance)
        {
            if (targets == null || targets.Count == 0)
            {
                _selectedDisplayIndex = 0;
                _selectedIdentity = null;
                _cycleRequested = false;
                _manualSelectionHoldUntil = 0f;
                return null;
            }

            int currentIndex = FindIdentityIndex(targets, _selectedIdentity);
            int index;

            if (_cycleRequested)
            {
                // Manual cycling remains available as a debug aid. Keep the selected target briefly
                // so the overlay can be inspected before normal automatic selection resumes.
                index = currentIndex < 0 ? 0 : (currentIndex + 1) % targets.Count;
                _manualSelectionHoldUntil = Time.unscaledTime + ManualCycleHoldSeconds;
            }
            else if (currentIndex >= 0 && Time.unscaledTime < _manualSelectionHoldUntil)
            {
                index = currentIndex;
            }
            else if (targets.Count == 1 || !RuntimeUtil.IsAliveAndActive(camera))
            {
                index = currentIndex >= 0 ? currentIndex : 0;
            }
            else
            {
                int bestIndex = FindBestProximityIndex(
                    targets,
                    camera,
                    playerMouthOffset,
                    referenceFov,
                    useWorldDistance);

                if (bestIndex < 0)
                {
                    index = currentIndex >= 0 ? currentIndex : 0;
                }
                else if (currentIndex < 0 || currentIndex == bestIndex)
                {
                    index = bestIndex;
                }
                else
                {
                    float currentScore = ScoreProximity(
                        targets[currentIndex],
                        camera,
                        playerMouthOffset,
                        referenceFov,
                        useWorldDistance);
                    float bestScore = ScoreProximity(
                        targets[bestIndex],
                        camera,
                        playerMouthOffset,
                        referenceFov,
                        useWorldDistance);

                    index = ShouldSwitchTarget(currentScore, bestScore)
                        ? bestIndex
                        : currentIndex;
                }
            }

            _cycleRequested = false;
            _selectedDisplayIndex = index + 1;
            _selectedIdentity = targets[index].Identity;
            return targets[index];
        }

        // AlwaysKiss must not follow whichever woman happens to be closest to the camera. Prefer
        // the H-scene's primary female when the bridge can identify her; otherwise retain the
        // current selection (or fall back deterministically to the first resolved female).
        internal FemaleTarget SelectMainTarget(List<FemaleTarget> targets, object mainFemale)
        {
            if (targets == null || targets.Count == 0)
            {
                _selectedDisplayIndex = 0;
                _selectedIdentity = null;
                _cycleRequested = false;
                _manualSelectionHoldUntil = 0f;
                return null;
            }

            int index = -1;
            if (mainFemale != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (ReferenceEquals(targets[i].ChaControl, mainFemale))
                    {
                        index = i;
                        break;
                    }
                }
            }

            if (index < 0)
            {
                int currentIndex = FindIdentityIndex(targets, _selectedIdentity);
                index = currentIndex >= 0 ? currentIndex : 0;
            }

            _cycleRequested = false;
            _manualSelectionHoldUntil = 0f;
            _selectedDisplayIndex = index + 1;
            _selectedIdentity = targets[index].Identity;
            return targets[index];
        }

        private static int FindIdentityIndex(List<FemaleTarget> targets, string identity)
        {
            if (String.IsNullOrEmpty(identity))
            {
                return -1;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                if (String.Equals(targets[i].Identity, identity, StringComparison.Ordinal))
                {
                    return i;
                }
            }
            return -1;
        }

        private static int FindBestProximityIndex(
            List<FemaleTarget> targets,
            Camera camera,
            Vector3 playerMouthOffset,
            float referenceFov,
            bool useWorldDistance)
        {
            int bestIndex = -1;
            float bestScore = Single.MaxValue;

            for (int i = 0; i < targets.Count; i++)
            {
                float score = ScoreProximity(
                    targets[i],
                    camera,
                    playerMouthOffset,
                    referenceFov,
                    useWorldDistance);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        private static bool ShouldSwitchTarget(float currentScore, float bestScore)
        {
            if (bestScore == Single.MaxValue)
            {
                return false;
            }

            if (currentScore == Single.MaxValue)
            {
                return true;
            }

            // Large viewport/behind-camera penalties should cause an immediate switch rather than
            // being subjected to the small distance hysteresis used for two otherwise valid targets.
            if (currentScore >= OutsideViewportPenalty && bestScore < OutsideViewportPenalty)
            {
                return true;
            }

            return bestScore + TargetSwitchHysteresisMeters < currentScore;
        }

        // Scores a target using the same FOV-aware optical distance used by proximity detection.
        // When world distance is enabled, the smaller valid world/optical value is used as in the
        // controller. Visible targets are strongly preferred over mouths outside the viewport.
        private static float ScoreProximity(
            FemaleTarget target,
            Camera camera,
            Vector3 playerMouthOffset,
            float referenceFov,
            bool useWorldDistance)
        {
            if (target == null || !target.IsValid || !RuntimeUtil.IsAliveAndActive(camera))
            {
                return Single.MaxValue;
            }

            Vector3 targetMouth = target.MouthPosition;
            Vector3 cameraToMouth = targetMouth - camera.transform.position;
            float cameraDepth = Vector3.Dot(cameraToMouth, camera.transform.forward);
            if (!IsUsableDistance(cameraDepth))
            {
                return BehindCameraPenalty;
            }

            float currentFov = Mathf.Clamp(camera.fieldOfView, 1f, 179f);
            float reference = Mathf.Clamp(referenceFov, 1f, 179f);
            float opticalDistance = cameraDepth *
                Mathf.Tan(currentFov * Mathf.Deg2Rad * 0.5f) /
                Mathf.Tan(reference * Mathf.Deg2Rad * 0.5f);

            Vector3 playerMouth = camera.transform.TransformPoint(playerMouthOffset);
            float worldDistance = Vector3.Distance(playerMouth, targetMouth);
            float effectiveDistance = ResolveSelectionDistance(opticalDistance, worldDistance, useWorldDistance);
            if (!IsUsableDistance(effectiveDistance))
            {
                return Single.MaxValue;
            }

            Vector3 viewport = camera.WorldToViewportPoint(targetMouth);
            bool insideViewport = viewport.z > 0f &&
                viewport.x >= 0f && viewport.x <= 1f &&
                viewport.y >= 0f && viewport.y <= 1f;

            float dx = viewport.x - 0.5f;
            float dy = viewport.y - 0.5f;
            float centerTieBreak = (dx * dx + dy * dy) * 0.001f;
            float worldTieBreak = worldDistance * 0.0001f;
            float viewportPenalty = insideViewport ? 0f : OutsideViewportPenalty;

            return viewportPenalty + effectiveDistance + centerTieBreak + worldTieBreak;
        }

        private static float ResolveSelectionDistance(float opticalDistance, float worldDistance, bool useWorldDistance)
        {
            if (!useWorldDistance)
            {
                return opticalDistance;
            }

            bool opticalValid = IsUsableDistance(opticalDistance);
            bool worldValid = IsUsableDistance(worldDistance);
            if (opticalValid && worldValid)
            {
                return Mathf.Min(opticalDistance, worldDistance);
            }

            if (worldValid)
            {
                return worldDistance;
            }

            return opticalDistance;
        }

        private static bool IsUsableDistance(float value)
        {
            return value > 0f && !Single.IsNaN(value) && !Single.IsInfinity(value);
        }

        private static FemaleTarget TryBuildTarget(MonoBehaviour chaControl)
        {
            Transform[] transforms;
            try
            {
                transforms = chaControl.GetComponentsInChildren<Transform>(true);
            }
            catch
            {
                return null;
            }

            Transform head = FindExact(transforms, HeadNames);
            if (head == null)
            {
                // Male rigs normally use cm_ names. Requiring a cf_ head also performs sex filtering.
                return null;
            }

            float mouthHeadLocalDistance;
            string mouthResolution;
            Transform mouth = FindStableMouthAnchor(
                transforms,
                head,
                out mouthHeadLocalDistance,
                out mouthResolution);

            FemaleTarget target = new FemaleTarget();
            target.ChaControl = chaControl;
            target.Root = chaControl.transform;
            target.HeadTransform = head;
            target.HeadSourceName = head.name;
            target.Identity = chaControl.gameObject.name + "#" + chaControl.GetInstanceID() + " @ " + RuntimeUtil.TransformPath(chaControl.transform);

            if (mouth != null)
            {
                target.MouthTransform = mouth;
                target.MouthUsesHeadFallback = false;
                target.HeadFallbackLocalOffset = Vector3.zero;
                target.MouthSourceName = mouth.name;
                target.MouthResolution = mouthResolution;
                target.MouthHeadLocalDistance = mouthHeadLocalDistance;
            }
            else
            {
                target.MouthTransform = null;
                target.MouthUsesHeadFallback = true;

                // If no trustworthy facial mouth transform exists, derive a deterministic point
                // from the head transform. This is preferable to accepting a displaced tongue
                // object because every viewport/distance/angle check uses the same mouth point.
                target.HeadFallbackLocalOffset = DefaultHeadMouthLocalOffset;
                target.MouthSourceName = head.name + " + head-relative fallback";
                target.MouthResolution = "head-relative fallback (no plausible stable anchor)";
                target.MouthHeadLocalDistance = DefaultHeadMouthLocalOffset.magnitude;
            }

            return target;
        }

        // Resolves only stable facial mouth transforms. Tongue transforms are deliberately excluded
        // even when their names are familiar, because their transform origins are not guaranteed to
        // coincide with the visible lips on modded or otherwise non-standard character rigs.
        private static Transform FindStableMouthAnchor(
            Transform[] transforms,
            Transform head,
            out float headLocalDistance,
            out string resolution)
        {
            headLocalDistance = 0f;
            resolution = null;

            for (int n = 0; n < StableMouthNames.Length; n++)
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    Transform candidate = transforms[i];
                    if (candidate == null ||
                        !String.Equals(candidate.name, StableMouthNames[n], StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    float distance;
                    if (IsPlausibleStableMouthAnchor(candidate, head, out distance))
                    {
                        headLocalDistance = distance;
                        resolution = "exact stable mouth anchor";
                        return candidate;
                    }
                }
            }

            // Unknown mouth-like transforms are intentionally not guessed here. Falling back to a
            // deterministic head-relative point is safer than treating an arbitrary facial control
            // or a mod-added transform as a physical lip position.
            return null;
        }

        private static bool IsPlausibleStableMouthAnchor(
            Transform candidate,
            Transform head,
            out float headLocalDistance)
        {
            headLocalDistance = 0f;
            if (candidate == null || head == null)
            {
                return false;
            }

            Vector3 localPosition;
            try
            {
                // Head-local space normalizes character/world rotation and naturally accounts for
                // transform scaling. It is therefore a better sanity check than a fixed world-space
                // distance threshold for characters with different body/head scales.
                localPosition = head.InverseTransformPoint(candidate.position);
            }
            catch
            {
                return false;
            }

            headLocalDistance = localPosition.magnitude;
            if (Single.IsNaN(headLocalDistance) || Single.IsInfinity(headLocalDistance))
            {
                return false;
            }

            return headLocalDistance <= MaxStableMouthHeadLocalDistance;
        }

        private static Transform FindExact(Transform[] transforms, string[] names)
        {
            for (int n = 0; n < names.Length; n++)
            {
                for (int i = 0; i < transforms.Length; i++)
                {
                    Transform transform = transforms[i];
                    if (transform != null && String.Equals(transform.name, names[n], StringComparison.OrdinalIgnoreCase))
                    {
                        return transform;
                    }
                }
            }

            return null;
        }

        // This score is used only to keep the discovered list deterministic for diagnostics and
        // manual cycling. Runtime automatic target selection uses ScoreProximity instead.
        private static float ScoreScreenPosition(FemaleTarget target, Camera camera)
        {
            if (target == null || !target.IsValid)
            {
                return Single.MaxValue;
            }

            if (RuntimeUtil.IsAliveAndActive(camera))
            {
                Vector3 viewport = camera.WorldToViewportPoint(target.MouthPosition);
                float dx = viewport.x - 0.5f;
                float dy = viewport.y - 0.5f;
                float centerDistance = dx * dx + dy * dy;
                float behindPenalty = viewport.z <= 0f ? BehindCameraPenalty : 0f;
                float outsidePenalty = viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f
                    ? OutsideViewportPenalty
                    : 0f;
                return behindPenalty + outsidePenalty + centerDistance + Mathf.Max(0f, viewport.z) * 0.0001f;
            }

            return target.Root.GetInstanceID();
        }
    }
}
