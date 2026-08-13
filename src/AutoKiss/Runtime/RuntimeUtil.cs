// AutoKiss source file: RuntimeUtil.cs
// Purpose: Contains small Unity-safe utilities shared by scene, camera, target, and reflection code.
// Notes: Helpers avoid holding long-lived references to Unity objects that may be destroyed during scene changes.

using System;
using System.Reflection;
using System.Text;
using UnityEngine;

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

        private static MethodInfo getActiveSceneMethod;
        private static MethodInfo getSceneByNameMethod;
        private static PropertyInfo activeSceneNameProperty;
        private static PropertyInfo sceneIsLoadedProperty;
        private static PropertyInfo fallbackLoadedLevelNameProperty;
        private static bool sceneReflectionInitialized;

        internal static string GetActiveSceneName()
        {
            try
            {
                EnsureSceneReflection();

                if (getActiveSceneMethod != null)
                {
                    object activeScene = getActiveSceneMethod.Invoke(null, null);
                    if (activeScene != null)
                    {
                        if (activeSceneNameProperty == null)
                        {
                            activeSceneNameProperty = activeScene.GetType().GetProperty(
                                "name",
                                BindingFlags.Instance | BindingFlags.Public);
                        }

                        if (activeSceneNameProperty != null)
                        {
                            object name = activeSceneNameProperty.GetValue(activeScene, null);
                            if (name != null)
                            {
                                return name.ToString();
                            }
                        }
                    }
                }

                if (fallbackLoadedLevelNameProperty != null)
                {
                    object fallbackName = fallbackLoadedLevelNameProperty.GetValue(null, null);
                    if (fallbackName != null)
                    {
                        return fallbackName.ToString();
                    }
                }
            }
            catch
            {
                // Scene name is diagnostic metadata only. Failure must not stop sampling.
            }

            return "";
        }

        internal static bool IsSceneLoaded(string sceneName)
        {
            if (String.IsNullOrEmpty(sceneName))
            {
                return false;
            }

            try
            {
                EnsureSceneReflection();
                if (getSceneByNameMethod != null)
                {
                    object scene = getSceneByNameMethod.Invoke(null, new object[] { sceneName });
                    if (scene != null)
                    {
                        if (sceneIsLoadedProperty == null)
                        {
                            sceneIsLoadedProperty = scene.GetType().GetProperty(
                                "isLoaded",
                                BindingFlags.Instance | BindingFlags.Public);
                        }

                        if (sceneIsLoadedProperty != null)
                        {
                            object loaded = sceneIsLoadedProperty.GetValue(scene, null);
                            if (loaded is bool)
                            {
                                return (bool)loaded;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Loaded-scene checks are UI availability hints only.
            }

            return String.Equals(GetActiveSceneName(), sceneName, StringComparison.OrdinalIgnoreCase);
        }

        private static void EnsureSceneReflection()
        {
            if (sceneReflectionInitialized)
            {
                return;
            }

            sceneReflectionInitialized = true;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type sceneManagerType = assemblies[i].GetType(
                    "UnityEngine.SceneManagement.SceneManager",
                    false);
                if (sceneManagerType == null)
                {
                    continue;
                }

                getActiveSceneMethod = sceneManagerType.GetMethod(
                    "GetActiveScene",
                    BindingFlags.Static | BindingFlags.Public,
                    null,
                    Type.EmptyTypes,
                    null);
                getSceneByNameMethod = sceneManagerType.GetMethod(
                    "GetSceneByName",
                    BindingFlags.Static | BindingFlags.Public,
                    null,
                    new Type[] { typeof(string) },
                    null);
                if (getActiveSceneMethod != null || getSceneByNameMethod != null)
                {
                    break;
                }
            }

            // Older monolithic Unity builds expose the active scene through
            // Application.loadedLevelName instead of SceneManager. Resolve it
            // reflectively so the same binary can tolerate either layout.
            fallbackLoadedLevelNameProperty = typeof(Application).GetProperty(
                "loadedLevelName",
                BindingFlags.Static | BindingFlags.Public);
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
