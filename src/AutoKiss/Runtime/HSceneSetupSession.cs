// Owns startup automation only. No dependency on the independent AutoKiss product.
using System;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AutoKiss
{
    internal sealed class HSceneSetupSession : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly HSceneDetector _detector = new HSceneDetector();
        private readonly InputUiGate _inputGate = new InputUiGate();
        private readonly PreHSettingsPanel _panel;
        private readonly HSceneSetupController _flow;
        private readonly HSceneSetupOverlay _overlay;
        private bool _activeSceneChanged = true;
        private bool _topologyChanged;
        private bool _isHScene;
        private bool _wasFreeHEntry;
        private bool _isVrScene;
        private bool _externalUiBlocked;
        private bool _disabled;
        private bool _disposed;
        private float _scanTimer;
        private string _sceneName = "";

        internal HSceneSetupSession(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _panel = new PreHSettingsPanel(config, log);
            _flow = new HSceneSetupController(config, log);
            _overlay = new HSceneSetupOverlay(config);
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        internal void Tick(float deltaTime)
        {
            if (_disposed) return;
            if (!_config.Enabled.Value)
            {
                if (!_disabled)
                {
                    ResetScene();
                    _panel.ResetSurface();
                    _disabled = true;
                    _wasFreeHEntry = false;
                }
                return;
            }
            _disabled = false;

            string sceneName = RuntimeUtil.GetActiveSceneName();
            bool sceneChanged = _activeSceneChanged || !String.Equals(sceneName, _sceneName, StringComparison.Ordinal);
            bool topologyChanged = _topologyChanged;
            if (sceneChanged)
            {
                _activeSceneChanged = false;
                _topologyChanged = false;
                _sceneName = sceneName;
                // A map becoming active inside the same H scene is not a new startup.
                _detector.Invalidate();
                _scanTimer = 0f;
            }
            if (_topologyChanged)
            {
                _topologyChanged = false;
                _detector.Invalidate();
                _scanTimer = 0f;
            }

            bool freeHEntry = PreHSettingsPanel.IsFreeHEntry();
            if (freeHEntry != _wasFreeHEntry)
            {
                _wasFreeHEntry = freeHEntry;
                _scanTimer = 0f;
            }
            if (sceneChanged || topologyChanged)
            {
                _log.LogInfo("AutoHSetup FreeH entry surface: " + freeHEntry +
                    " | active scene=" + sceneName +
                    " | FreeH=" + RuntimeUtil.IsSceneLoaded("FreeH") +
                    " | H=" + RuntimeUtil.IsSceneLoaded("H") +
                    " | HProc=" + RuntimeUtil.IsSceneLoaded("HProc"));
            }

            _scanTimer -= Mathf.Max(0f, deltaTime);
            // A preview may look like an H controller to the broad detector. Do not bind or run
            // startup against a preview on the authoritative entry surface.
            if (freeHEntry)
            {
                if (_isHScene || _isVrScene) ResetScene();
                _scanTimer = 0f;
            }
            // Detect VR and scene context even if startup features are off, but never scan per frame.
            else if (_scanTimer <= 0f)
            {
                _scanTimer = 0.75f;
                HSceneDetection detection = _detector.Detect();
                bool wasHScene = _isHScene;
                _isHScene = detection.IsHScene;
                _isVrScene = detection.IsVrScene;
                if (_isHScene && !_isVrScene)
                    _flow.Bind(detection.Controller);
                else if (wasHScene)
                    _flow.Invalidate();
            }

            if (_isVrScene)
            {
                _panel.ResetSurface();
                return;
            }

            string inputReason;
            _externalUiBlocked = _inputGate.IsBlocked(deltaTime, out inputReason);
            if (_isHScene) _panel.ResetSurface();
            else _panel.RefreshSurface();
            if (_externalUiBlocked)
                _panel.CancelShortcutCapture();
            else if (!_panel.IsCapturingShortcut)
                _panel.TryToggleFromShortcut();

            bool pointerBlocked = !_externalUiBlocked && _panel.IsPointerBlocking;
            if (pointerBlocked) _panel.SuppressUnderlyingLegacyClick();
            if (!_isHScene) return;

            string reason;
            HSceneSetupRequestKind request = _flow.Tick(true, false,
                _externalUiBlocked || pointerBlocked, deltaTime, out reason);
            if (request != HSceneSetupRequestKind.None)
            {
                string result;
                if (_flow.ExecuteRequest(request, reason, out result))
                    _scanTimer = 0f;
            }
        }

        internal void DrawOverlay()
        {
            if (_disposed || !_config.Enabled.Value || _isVrScene) return;
            if (!_isHScene && !_externalUiBlocked) _panel.Draw();
            _overlay.Draw(_flow);
        }

        private void OnActiveSceneChanged(Scene previous, Scene next) { _activeSceneChanged = true; }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) { _topologyChanged = true; }
        private void OnSceneUnloaded(Scene scene) { _topologyChanged = true; }

        private void ResetScene()
        {
            _detector.Invalidate();
            _flow.Invalidate();
            _scanTimer = 0f;
            _isHScene = false;
            _isVrScene = false;
            _externalUiBlocked = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            _panel.Dispose();
            _flow.Dispose();
        }
    }
}
