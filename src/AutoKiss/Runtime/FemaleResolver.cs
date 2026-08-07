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

    // Resolves active female characters and stable mouth/head transforms used by proximity detection.
    internal sealed class FemaleResolver
    {
        private static readonly string[] MouthNames =
        {
            "o_tang",
            "cf_J_MouthCavity",
            "cf_J_Tang_01",
            "cf_J_Tang_02",
            "cf_J_MouthBase"
        };

        private static readonly string[] HeadNames =
        {
            "cf_J_Head",
            "cf_J_Head_s",
            "cf_J_FaceRoot"
        };

        private readonly ManualLogSource _log;
        private int _selectedDisplayIndex;
        private string _selectedIdentity;
        private bool _cycleRequested;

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

        internal List<FemaleTarget> ResolveTargets(Camera camera)
        {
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

            targets.Sort(delegate(FemaleTarget a, FemaleTarget b)
            {
                return ScoreTarget(a, camera).CompareTo(ScoreTarget(b, camera));
            });

            return targets;
        }

        internal FemaleTarget SelectTarget(List<FemaleTarget> targets)
        {
            if (targets == null || targets.Count == 0)
            {
                _selectedDisplayIndex = 0;
                _selectedIdentity = null;
                _cycleRequested = false;
                return null;
            }

            int index = FindIdentityIndex(targets, _selectedIdentity);
            if (index < 0)
            {
                index = 0;
            }
            else if (_cycleRequested)
            {
                index = (index + 1) % targets.Count;
            }

            _cycleRequested = false;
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

            Transform mouth = FindExact(transforms, MouthNames);
            if (mouth == null)
            {
                mouth = FindFuzzyMouth(transforms);
            }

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
            }
            else
            {
                target.MouthTransform = null;
                target.MouthUsesHeadFallback = true;
                // Koikatsu female head local axes vary with animation; this is diagnostic-only.
                // The overlay clearly identifies when this fallback is being used.
                target.HeadFallbackLocalOffset = new Vector3(0f, -0.055f, 0.085f);
                target.MouthSourceName = head.name + " + fallback(0,-0.055,0.085)";
            }

            return target;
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

        private static Transform FindFuzzyMouth(Transform[] transforms)
        {
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform transform = transforms[i];
                if (transform == null)
                {
                    continue;
                }

                string lower = transform.name.ToLowerInvariant();
                if (lower.StartsWith("cf_", StringComparison.Ordinal) &&
                    (lower.Contains("mouth") || lower.Contains("tang")))
                {
                    return transform;
                }
            }

            return null;
        }

        private static float ScoreTarget(FemaleTarget target, Camera camera)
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
                float behindPenalty = viewport.z <= 0f ? 10000f : 0f;
                float outsidePenalty = viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f ? 100f : 0f;
                return behindPenalty + outsidePenalty + centerDistance + Mathf.Max(0f, viewport.z) * 0.0001f;
            }

            return target.Root.GetInstanceID();
        }
    }
}
