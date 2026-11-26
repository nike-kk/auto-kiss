// AutoKiss source file: RuntimeUtil.cs
// Purpose: Contains small Unity-safe utilities shared by scene, camera, target, and reflection code.
// Notes: Helpers avoid holding long-lived references to Unity objects that may be destroyed during scene changes.

using System;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoKiss
{
    // Provides small Unity and reflection-safe helpers shared by runtime components.
    internal static class RuntimeUtil
    {
        internal static bool IsAliveAndActive(Component component)
        {
            if (component == null)
            {
                return false;
            }

            try
            {
                Behaviour behaviour = component as Behaviour;
                if (behaviour != null && !behaviour.enabled)
                {
                    return false;
                }

                return component.gameObject != null && component.gameObject.activeInHierarchy;
            }
            catch
            {
                return false;
            }
        }

        internal static string GetActiveSceneName()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                return scene.IsValid() ? scene.name ?? "" : "";
            }
            catch
            {
                // Scene metadata must not stop sampling.
                return "";
            }
        }

        internal static bool IsSceneLoaded(string sceneName)
        {
            if (String.IsNullOrEmpty(sceneName))
            {
                return false;
            }

            try
            {
                Scene scene = SceneManager.GetSceneByName(sceneName);
                return scene.IsValid() && scene.isLoaded;
            }
            catch
            {
                // Loaded-scene checks are UI availability hints only.
                return String.Equals(GetActiveSceneName(), sceneName, StringComparison.OrdinalIgnoreCase);
            }
        }

        internal static string TransformPath(Transform transform)
        {
            if (transform == null)
            {
                return "-";
            }

            try
            {
                StringBuilder builder = new StringBuilder(transform.name);
                Transform current = transform.parent;
                int guard = 0;
                while (current != null && guard++ < 64)
                {
                    builder.Insert(0, current.name + "/");
                    current = current.parent;
                }
                return builder.ToString();
            }
            catch
            {
                return "<destroyed>";
            }
        }

        internal static string CameraIdentity(Camera camera)
        {
            if (camera == null)
            {
                return "";
            }

            try
            {
                return camera.name + " #" + camera.GetInstanceID() + " @ " + TransformPath(camera.transform);
            }
            catch (Exception)
            {
                return "<destroyed camera>";
            }
        }
    }
}
