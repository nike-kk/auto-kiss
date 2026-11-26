// AutoKiss source file: InputUiGate.cs
// Purpose: Detects configuration UIs that should temporarily own cursor/keyboard input.
// Notes: Configuration Manager integration resolves the public getter at runtime; the game's Config scene is detected through SceneManager.

using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoKiss
{
    // Gives modal settings UIs priority over automatic kiss acquisition. This prevents native Aibu
    // mouth startup from relocking GameCursor while either BepInEx Configuration Manager or the
    // game's own Config scene is taking input. A short release grace bridges scene/UI transitions.
    internal sealed class InputUiGate
    {
        private const string ManagerTypeName = "ConfigurationManager.ConfigurationManager";
        private const string GameConfigSceneName = "Config";
        private const float ReleaseGraceSeconds = 0.25f;

        private UnityEngine.Object _manager;
        private Func<bool> _isDisplayingWindow;
        private float _resolveRetrySeconds;
        private float _releaseGraceSeconds;
        private string _lastImmediateReason;
        private string _releaseGraceReason;

        internal bool IsBlocked(float deltaTime, out string reason)
        {
            deltaTime = Mathf.Max(0f, deltaTime);

            string immediateReason;
            if (IsImmediatelyBlocked(deltaTime, out immediateReason))
            {
                _releaseGraceSeconds = ReleaseGraceSeconds;
                if (_lastImmediateReason != immediateReason)
                {
                    _lastImmediateReason = immediateReason;
                    _releaseGraceReason = "settings UI transition grace after " + immediateReason;
                }
                reason = immediateReason;
                return true;
            }

            _releaseGraceSeconds = Mathf.Max(0f, _releaseGraceSeconds - deltaTime);
            if (_releaseGraceSeconds > 0f)
            {
                reason = _releaseGraceReason;
                return true;
            }

            reason = "";
            return false;
        }

        private bool IsImmediatelyBlocked(float deltaTime, out string reason)
        {
            if (IsGameConfigSceneOpen())
            {
                reason = "game Config scene is open";
                return true;
            }

            if (IsConfigurationManagerOpen(deltaTime))
            {
                reason = "Configuration Manager is open";
                return true;
            }

            reason = "";
            return false;
        }

        private static bool IsGameConfigSceneOpen()
        {
            try
            {
                Scene configScene = SceneManager.GetSceneByName(GameConfigSceneName);
                if (configScene.IsValid() && configScene.isLoaded)
                {
                    return true;
                }

                Scene activeScene = SceneManager.GetActiveScene();
                return activeScene.IsValid() &&
                    String.Equals(activeScene.name, GameConfigSceneName, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private bool IsConfigurationManagerOpen(float deltaTime)
        {
            if (_manager == null || _isDisplayingWindow == null)
            {
                _resolveRetrySeconds = Mathf.Max(0f, _resolveRetrySeconds - deltaTime);
                if (_resolveRetrySeconds > 0f || !TryResolveConfigurationManager())
                {
                    return false;
                }
            }

            try
            {
                return _isDisplayingWindow();
            }
            catch
            {
                InvalidateConfigurationManager();
                return false;
            }
        }

        private bool TryResolveConfigurationManager()
        {
            InvalidateConfigurationManager();

            try
            {
                Type managerType = ReflectionAccess.FindLoadedType(ManagerTypeName);
                if (managerType == null)
                {
                    return false;
                }

                PropertyInfo displayingWindow = managerType.GetProperty(
                    "DisplayingWindow", BindingFlags.Instance | BindingFlags.Public);
                if (displayingWindow == null || displayingWindow.PropertyType != typeof(bool) ||
                    displayingWindow.GetIndexParameters().Length != 0)
                {
                    return false;
                }

                MethodInfo getter = displayingWindow.GetGetMethod();
                if (getter == null)
                {
                    return false;
                }

                UnityEngine.Object[] managers = Resources.FindObjectsOfTypeAll(managerType);
                if (managers == null || managers.Length == 0 || managers[0] == null)
                {
                    return false;
                }

                _isDisplayingWindow = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), managers[0], getter);
                _manager = managers[0];
                _resolveRetrySeconds = 0f;
                return true;
            }
            catch
            {
                InvalidateConfigurationManager();
                return false;
            }
        }

        private void InvalidateConfigurationManager()
        {
            _manager = null;
            _isDisplayingWindow = null;
            _resolveRetrySeconds = 1f;
        }
    }
}
