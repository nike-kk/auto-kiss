// AutoKiss source file: HSceneFlowController.cs
// Purpose: Owns one-shot H-scene flow automation such as start-in-Sonyu and delayed Aibu-to-Sonyu transition.
// Notes: Timers are scoped to the initial H mode and pause while settings/UI has input priority.

using System;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneFlowController : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly HSceneTransitionBridge _bridge;

        private object _boundController;
        private bool _initialModeCaptured;
        private bool _startSonyuHandled;
        private bool _aibuTransitionHandled;
        private bool _aibuTimerRunning;
        private float _aibuSecondsRemaining;
        private float _transitionSettleSeconds;
        private string _status = "idle";
        private bool _disposed;

        internal HSceneFlowController(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _bridge = new HSceneTransitionBridge(config, log);
        }

        internal bool RuntimeEnabled
        {
            get
            {
                return _config.StartHSceneInSonyu.Value ||
                    _config.AutoTransitionAibuToSonyu.Value;
            }
        }

        internal bool SuppressAutomaticKissStart
        {
            get { return _transitionSettleSeconds > 0f; }
        }

        internal string Status
        {
            get { return _status; }
        }

        internal void Bind(object controller)
        {
            if (_disposed)
            {
                return;
            }

            if (!ReferenceEquals(controller, _boundController))
            {
                _boundController = controller;
                ResetSceneState();
            }
            _bridge.Bind(controller);
        }

        internal void Invalidate()
        {
            _boundController = null;
            ResetSceneState();
            _bridge.Invalidate();
        }

        // Returns true exactly when the session should release a plugin-owned kiss and request a
        // Sonyu transition. The actual transition is separated so cleanup always happens first.
        internal bool Tick(
            bool isHScene,
            bool isVrScene,
            bool inputUiBlocked,
            float deltaTime,
            out string requestReason)
        {
            requestReason = "";
            float step = Mathf.Max(0f, deltaTime);
            _transitionSettleSeconds = Mathf.Max(0f, _transitionSettleSeconds - step);

            if (_disposed || !isHScene || isVrScene)
            {
                if (!isHScene || isVrScene)
                {
                    ResetSceneState();
                }
                return false;
            }

            if (!RuntimeEnabled)
            {
                if (_aibuTimerRunning)
                {
                    _aibuTimerRunning = false;
                    _aibuTransitionHandled = true;
                }
                if (!_startSonyuHandled && _initialModeCaptured)
                {
                    _startSonyuHandled = true;
                }
                _status = "H-scene flow disabled";
                return false;
            }

            string mode = _bridge.ModeName;
            if (IsUnknownMode(mode))
            {
                _status = "waiting for initial H mode";
                return false;
            }

            if (!_initialModeCaptured)
            {
                _initialModeCaptured = true;
                _status = "initial mode=" + mode;

                if (_config.StartHSceneInSonyu.Value && _bridge.IsStandardOneToOneContext &&
                    (!_bridge.IsSonyuMode || !_bridge.IsPreferredSonyuPosition))
                {
                    if (inputUiBlocked)
                    {
                        _startSonyuHandled = false;
                        _status = "start-in-Sonyu paused by settings UI";
                        return false;
                    }

                    _startSonyuHandled = true;
                    requestReason = "start H scene in Sonyu";
                    return true;
                }

                _startSonyuHandled = true;
                if (_config.AutoTransitionAibuToSonyu.Value && _bridge.IsAibuMode)
                {
                    _aibuTimerRunning = true;
                    _aibuSecondsRemaining = Mathf.Max(0f, _config.AibuToSonyuDelaySeconds.Value);
                    _status = "Aibu -> Sonyu in " + _aibuSecondsRemaining.ToString("0.00") + " s";
                }
                else
                {
                    _aibuTransitionHandled = true;
                }
            }

            if (!_startSonyuHandled)
            {
                if (!_config.StartHSceneInSonyu.Value)
                {
                    _startSonyuHandled = true;
                }
                else if (_bridge.IsSonyuMode && _bridge.IsPreferredSonyuPosition)
                {
                    _startSonyuHandled = true;
                }
                else if (inputUiBlocked)
                {
                    _status = "start-in-Sonyu paused by settings UI";
                    return false;
                }
                else
                {
                    _startSonyuHandled = true;
                    requestReason = "start H scene in Sonyu after settings UI";
                    return true;
                }
            }

            if (!_aibuTimerRunning || _aibuTransitionHandled)
            {
                return false;
            }

            if (!_config.AutoTransitionAibuToSonyu.Value)
            {
                _aibuTimerRunning = false;
                _aibuTransitionHandled = true;
                _status = "Aibu -> Sonyu cancelled because automation was disabled";
                return false;
            }

            // The timer is defined only for H scenes that actually started in Aibu. Leaving Aibu
            // manually before expiry cancels the one-shot transition for this H scene.
            if (!_bridge.IsAibuMode)
            {
                _aibuTimerRunning = false;
                _aibuTransitionHandled = true;
                _status = "Aibu -> Sonyu cancelled because mode changed";
                return false;
            }

            if (inputUiBlocked)
            {
                _status = "Aibu -> Sonyu timer paused by settings UI at " +
                    _aibuSecondsRemaining.ToString("0.00") + " s";
                return false;
            }

            _aibuSecondsRemaining = Mathf.Max(0f, _aibuSecondsRemaining - step);
            _status = "Aibu -> Sonyu in " + _aibuSecondsRemaining.ToString("0.00") + " s";
            if (_aibuSecondsRemaining > 0f)
            {
                return false;
            }

            _aibuTimerRunning = false;
            _aibuTransitionHandled = true;
            requestReason = "Aibu delay elapsed";
            return true;
        }

        internal bool TryTransitionToSonyu(string requestReason, out string result)
        {
            result = "";
            string safeReason;
            if (!_bridge.CanTransitionToSonyu(out safeReason))
            {
                result = requestReason + "; transition skipped: " + safeReason;
                _status = result;
                _log.LogWarning("AutoKiss H-scene flow: " + result);
                return false;
            }

            string transitionReason;
            if (!_bridge.TryTransitionToSonyu(out transitionReason))
            {
                result = requestReason + "; " + transitionReason;
                _status = result;
                _log.LogWarning("AutoKiss H-scene flow: " + result);
                return false;
            }

            _transitionSettleSeconds = 0.50f;
            result = requestReason + "; " + transitionReason;
            _status = result;
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _bridge.Dispose();
            _boundController = null;
        }

        private void ResetSceneState()
        {
            _initialModeCaptured = false;
            _startSonyuHandled = false;
            _aibuTransitionHandled = false;
            _aibuTimerRunning = false;
            _aibuSecondsRemaining = 0f;
            _transitionSettleSeconds = 0f;
            _status = "idle";
        }

        private static bool IsUnknownMode(string mode)
        {
            if (String.IsNullOrEmpty(mode) || mode == "-")
            {
                return true;
            }
            return mode.IndexOf("none", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
