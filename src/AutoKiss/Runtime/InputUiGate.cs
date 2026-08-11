// AutoKiss source file: InputUiGate.cs
// Purpose: Detects configuration UIs that should temporarily own cursor/keyboard input.
// Notes: Configuration Manager integration is reflection-only; the game's Config scene is detected through SceneManager.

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
        private const string LegacyManagerTypeName = "ConfigurationManager.ConfigurationManagerPlugin";
        private const string GameConfigSceneName = "Config";
        private const float ReleaseGraceSeconds = 0.25f;

        private UnityEngine.Object _manager;
        private PropertyInfo _displayingWindowProperty;
        private float _resolveRetrySeconds;
        private float _releaseGraceSeconds;
        private string _lastImmediateReason = "settings UI is open";

        internal bool IsBlocked(float deltaTime, out string reason)
        {
            deltaTime = Mathf.Max(0f, deltaTime);

            string immediateReason;
            if (IsImmediatelyBlocked(deltaTime, out immediateReason))
            {
                _releaseGraceSeconds = ReleaseGraceSeconds;
                _lastImmediateReason = immediateReason;
                reason = immediateReason;
                return true;
            }

            _releaseGraceSeconds = Mathf.Max(0f, _releaseGraceSeconds - deltaTime);
            if (_releaseGraceSeconds > 0f)
            {
                reason = "settings UI transition grace after " + _lastImmediateReason;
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
            if (_manager == null || _displayingWindowProperty == null)
            {
                _resolveRetrySeconds = Mathf.Max(0f, _resolveRetrySeconds - deltaTime);
                if (_resolveRetrySeconds > 0f || !TryResolveConfigurationManager())
                {
                    return false;
                }
            }

            try
            {
                object value = _displayingWindowProperty.GetValue(_manager, null);
                return value is bool && (bool)value;
            }
            catch
            {
                InvalidateConfigurationManager();
                return false;
            }
        }

        private bool TryResolveConfigurationManager()
        {
            _resolveRetrySeconds = 1f;

            Type managerType = ReflectionAccess.FindLoadedType(ManagerTypeName);
            if (managerType == null)
            {
                managerType = ReflectionAccess.FindLoadedType(LegacyManagerTypeName);
            }
            if (managerType == null)
            {
                return false;
            }

            PropertyInfo displayingWindow = managerType.GetProperty(
                "DisplayingWindow",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (displayingWindow == null || displayingWindow.GetIndexParameters().Length != 0)
            {
                return false;
            }

            UnityEngine.Object[] managers;
            try
            {
                managers = Resources.FindObjectsOfTypeAll(managerType);
            }
            catch
            {
                return false;
            }

            if (managers == null || managers.Length == 0 || managers[0] == null)
            {
                return false;
            }

            _manager = managers[0];
            _displayingWindowProperty = displayingWindow;
            _resolveRetrySeconds = 0f;
            return true;
        }

        private void InvalidateConfigurationManager()
        {
            _manager = null;
            _displayingWindowProperty = null;
            _resolveRetrySeconds = 1f;
        }
    }
}
