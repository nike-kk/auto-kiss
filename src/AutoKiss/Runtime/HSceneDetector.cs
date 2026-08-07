// AutoKiss source file: HSceneDetector.cs
// Purpose: Detects normal H scenes, rejects VR scenes, and exposes the active H-scene controller identity.
// Notes: Reflection-based detection avoids a direct Assembly-CSharp dependency and filters common false positives.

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

        internal HSceneDetection Detect()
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
            string bestHIdentity = null;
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
                    vrIdentity = Identity(behaviour, "VR controller");
                    continue;
                }

                int score = ScoreHContext(behaviour, type);
                if (score > bestHScore)
                {
                    bestHScore = score;
                    bestHIdentity = Identity(behaviour, "score=" + score);
                }
            }

            result.IsVrScene = vrIdentity != null;
            result.IsHScene = !result.IsVrScene && bestHScore >= 600;
            result.ControllerIdentity = result.IsVrScene
                ? vrIdentity
                : (result.IsHScene ? bestHIdentity : "-");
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
