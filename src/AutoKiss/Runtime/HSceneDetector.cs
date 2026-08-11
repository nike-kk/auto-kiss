// AutoKiss source file: HSceneDetector.cs
// Purpose: Detects normal H scenes, rejects VR scenes, and exposes the active H-scene controller identity.
// Notes: Successful controller discovery is cached so the expensive scene-wide MonoBehaviour scan
// is repeated only when the cached controller becomes invalid or the session explicitly invalidates it.

using System;
using UnityEngine;

namespace AutoKiss
{
    // Result of one H-scene scan, including normal/VR status and the chosen controller object.
    internal sealed class HSceneDetection
    {
        internal bool IsHScene;
        internal bool IsVrScene;
        internal string ControllerIdentity = "-";
        internal MonoBehaviour Controller;
    }

    // Finds the active normal H-scene controller without taking a compile-time dependency on game assemblies.
    internal sealed class HSceneDetector
    {
        private static readonly string[] ExactControllerNames =
        {
            "HSceneProc",
            "HScene",
            "HProc"
        };

        private static readonly string[] VrControllerNames =
        {
            "VRHScene",
            "VRHSceneProc",
            "VRHSceneController"
        };

        private MonoBehaviour _cachedController;
        private bool _cachedIsVr;
        private string _cachedIdentity = "-";

        // Scene changes invalidate all cached Unity references. A subsequent Detect() performs one
        // complete scan and then reuses the resolved controller while it remains alive and active.
        internal void Invalidate()
        {
            _cachedController = null;
            _cachedIsVr = false;
            _cachedIdentity = "-";
        }

        internal HSceneDetection Detect()
        {
            if (RuntimeUtil.IsAliveAndActive(_cachedController))
            {
                return CreateCachedResult();
            }

            Invalidate();
            return ScanScene();
        }

        private HSceneDetection ScanScene()
        {
            HSceneDetection result = new HSceneDetection();

            MonoBehaviour[] behaviours;
            try
            {
                behaviours = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            }
            catch
            {
                return result;
            }

            int bestHScore = Int32.MinValue;
            MonoBehaviour bestHController = null;
            string bestHIdentity = null;
            MonoBehaviour vrController = null;
            string vrIdentity = null;

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour behaviour = behaviours[i];
                if (!RuntimeUtil.IsAliveAndActive(behaviour))
                {
                    continue;
                }

                Type type;
                try { type = behaviour.GetType(); }
                catch { continue; }

                string typeName = type.Name;
                if (IsVrControllerName(typeName))
                {
                    if (vrController == null)
                    {
                        vrController = behaviour;
                        vrIdentity = Identity(behaviour, "VR controller");
                    }
                    continue;
                }

                int score = ScoreHContext(behaviour, type);
                if (score > bestHScore)
                {
                    bestHScore = score;
                    bestHController = behaviour;
                    bestHIdentity = Identity(behaviour, "score=" + score);
                }
            }

            result.IsVrScene = vrController != null;
            result.IsHScene = !result.IsVrScene && bestHScore >= 600;
            result.ControllerIdentity = result.IsVrScene
                ? vrIdentity
                : (result.IsHScene ? bestHIdentity : "-");
            result.Controller = result.IsVrScene ? vrController : (result.IsHScene ? bestHController : null);

            if (result.IsVrScene)
            {
                _cachedController = vrController;
                _cachedIsVr = true;
                _cachedIdentity = result.ControllerIdentity;
            }
            else if (result.IsHScene)
            {
                _cachedController = bestHController;
                _cachedIsVr = false;
                _cachedIdentity = result.ControllerIdentity;
            }

            return result;
        }

        private HSceneDetection CreateCachedResult()
        {
            HSceneDetection result = new HSceneDetection();
            result.IsVrScene = _cachedIsVr;
            result.IsHScene = !_cachedIsVr;
            result.ControllerIdentity = _cachedIdentity;
            result.Controller = _cachedController;
            return result;
        }

        private static int ScoreHContext(MonoBehaviour behaviour, Type type)
        {
            string typeName = type.Name;
            string fullName = type.FullName ?? typeName;
            int score = 0;

            if (String.Equals(typeName, "HandCtrl", StringComparison.Ordinal))
            {
                score += 900;
                object flags = ReflectionAccess.GetMemberValue(behaviour, "flags", "flag", "hFlag");
                if (flags != null && String.Equals(flags.GetType().Name, "HFlag", StringComparison.Ordinal))
                {
                    score += 300;
                }
            }

            if (String.Equals(typeName, "HFlag", StringComparison.Ordinal))
            {
                score += 1000;
            }

            for (int i = 0; i < ExactControllerNames.Length; i++)
            {
                if (String.Equals(typeName, ExactControllerNames[i], StringComparison.Ordinal))
                {
                    score += 800;
                    break;
                }
            }

            if (typeName.StartsWith("HScene", StringComparison.Ordinal) &&
                !typeName.StartsWith("VRHScene", StringComparison.Ordinal))
            {
                score += 250;
            }

            if (ReflectionAccess.HasMember(type, "flags", "flag", "hFlag"))
            {
                object flags = ReflectionAccess.GetMemberValue(behaviour, "flags", "flag", "hFlag");
                if (flags != null && String.Equals(flags.GetType().Name, "HFlag", StringComparison.Ordinal))
                {
                    score += 600;
                }
            }

            string lower = fullName.ToLowerInvariant();
            if (lower.Contains("plugin") || lower.Contains("option") || lower.Contains("manager"))
            {
                score -= 500;
            }
            if (lower.Contains("lockon"))
            {
                score -= 300;
            }

            return score;
        }

        private static string Identity(MonoBehaviour behaviour, string suffix)
        {
            Type type = behaviour.GetType();
            return type.FullName + "#" + behaviour.GetInstanceID() +
                   " @ " + RuntimeUtil.TransformPath(behaviour.transform) +
                   " (" + suffix + ")";
        }

        private static bool IsVrControllerName(string typeName)
        {
            for (int i = 0; i < VrControllerNames.Length; i++)
            {
                if (String.Equals(typeName, VrControllerNames[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return typeName.StartsWith("VRHScene", StringComparison.Ordinal);
        }
    }
}
