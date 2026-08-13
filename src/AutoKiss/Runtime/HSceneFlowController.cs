// AutoKiss Flow source file: HSceneFlowController.cs
// Purpose: Owns initial H-location/position flow and the delayed Aibu-to-Sonyu transition.
// Notes: A concrete H position takes priority over location. The controller first prepares a
//        compatible H point, then asks the vanilla game to change to the requested position.

using System;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal enum HSceneFlowRequestKind
    {
        None = 0,
        InitialLocation = 1,
        InitialPosition = 2,
        AibuToSonyu = 3
    }

    internal sealed class HSceneFlowController : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly HSceneTransitionBridge _transitionBridge;
        private readonly HSceneLocationBridge _locationBridge;
        private readonly HSceneAppearanceBridge _appearanceBridge;

        private object _boundController;
        private const int MaxRetryAttempts = 8;

        private bool _initialModeCaptured;
        private bool _appearanceHandled;
        private bool _initialLocationHandled;
        private bool _initialPositionHandled;
        private bool _initialPositionLocationPrepared;
        private bool _aibuTimerDecisionHandled;
        private bool _aibuTransitionHandled;
        private bool _aibuTimerRunning;
        private bool _aibuTimerPaused;
        private bool _pendingSonyuAfterLocation;
        private bool _sonyuLocationPrepared;
        private float _aibuSecondsRemaining;
        private float _aibuDurationSeconds;
        private float _transitionSettleSeconds;
        private float _flowRetrySeconds;
        private int _initialLocationAttempts;
        private int _initialPositionAttempts;
        private int _sonyuAttempts;
        private string _status = "idle";
        private bool _disposed;

        internal HSceneFlowController(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _transitionBridge = new HSceneTransitionBridge(config, log);
            _locationBridge = new HSceneLocationBridge(config, log);
            _appearanceBridge = new HSceneAppearanceBridge(config, log);
        }

        internal bool RuntimeEnabled
        {
            get
            {
                return _config.OverrideInitialHLocation.Value ||
                    _config.OverrideInitialHPosition.Value ||
                    _config.OverrideInitialFemaleClothes.Value ||
                    _config.AutoTransitionAibuToSonyu.Value;
            }
        }

        internal bool SuppressAutomaticKissStart
        {
            get { return _transitionSettleSeconds > 0f || _pendingSonyuAfterLocation; }
        }

        internal string Status
        {
            get { return _status; }
        }

        internal bool CountdownActive
        {
            get { return _aibuTimerRunning && !_aibuTransitionHandled; }
        }

        internal bool CountdownPaused
        {
            get { return CountdownActive && _aibuTimerPaused; }
        }

        internal float CountdownRemainingSeconds
        {
            get { return Mathf.Max(0f, _aibuSecondsRemaining); }
        }

        internal float CountdownDurationSeconds
        {
            get { return Mathf.Max(0f, _aibuDurationSeconds); }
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
            _transitionBridge.Bind(controller);
            _locationBridge.Bind(controller);
            _appearanceBridge.Bind(controller);
        }

        internal void Invalidate()
        {
            _boundController = null;
            ResetSceneState();
            _transitionBridge.Invalidate();
            _locationBridge.Invalidate();
            _appearanceBridge.Invalidate();
        }

        internal HSceneFlowRequestKind Tick(
            bool isHScene,
            bool isVrScene,
            bool inputUiBlocked,
            float deltaTime,
            out string requestReason)
        {
            requestReason = "";
            float step = Mathf.Max(0f, deltaTime);
            _transitionSettleSeconds = Mathf.Max(0f, _transitionSettleSeconds - step);
            _flowRetrySeconds = Mathf.Max(0f, _flowRetrySeconds - step);

            if (_disposed || !isHScene || isVrScene)
            {
                if (!isHScene || isVrScene)
                {
                    ResetSceneState();
                }
                return HSceneFlowRequestKind.None;
            }

            if (!RuntimeEnabled)
            {
                CancelCountdown("H-scene flow disabled");
                _initialLocationHandled = true;
                _initialPositionHandled = true;
                _status = "H-scene flow disabled";
                return HSceneFlowRequestKind.None;
            }

            string mode = _transitionBridge.ModeName;
            if (IsUnknownMode(mode))
            {
                _status = "waiting for initial H mode";
                return HSceneFlowRequestKind.None;
            }

            if (!_transitionBridge.IsReadyForFlow)
            {
                _status = "waiting for H-scene flow readiness";
                return HSceneFlowRequestKind.None;
            }

            if (!_appearanceHandled)
            {
                if (!_config.OverrideInitialFemaleClothes.Value)
                {
                    _appearanceHandled = true;
                }
                else if (!_appearanceBridge.IsReady)
                {
                    _status = "waiting for loaded clothing-state metadata";
                    return HSceneFlowRequestKind.None;
                }
                else if (_flowRetrySeconds > 0f)
                {
                    _status = "waiting to retry initial female clothing";
                    return HSceneFlowRequestKind.None;
                }
                else
                {
                    string appearanceReason;
                    if (!_appearanceBridge.TryApplyConfiguredAppearanceAfterLoad(out appearanceReason))
                    {
                        _status = appearanceReason;
                        _flowRetrySeconds = 0.25f;
                        return HSceneFlowRequestKind.None;
                    }

                    _appearanceHandled = true;
                    _status = appearanceReason;
                    if (_log != null)
                    {
                        _log.LogInfo("AutoKiss Flow H-scene flow: " + appearanceReason);
                    }
                }
            }

            if (!_initialModeCaptured)
            {
                _initialModeCaptured = true;
                bool hasConcreteInitialPosition = _config.OverrideInitialHPosition.Value &&
                    !String.Equals(_config.InitialHPosition.Value,
                        HPositionCatalog.GameDefaultKey, StringComparison.Ordinal);

                // When a concrete position is selected, location becomes a preference consumed by
                // the position-compatibility step. Avoid moving to an incompatible point first.
                _initialLocationHandled = !_config.OverrideInitialHLocation.Value || hasConcreteInitialPosition;
                _initialPositionHandled = !hasConcreteInitialPosition;
                _initialPositionLocationPrepared = false;
                _status = "initial mode=" + mode;
            }

            if (_transitionSettleSeconds > 0f)
            {
                _status = "H-scene flow settling (" + _transitionSettleSeconds.ToString("0.00") + " s)";
                return HSceneFlowRequestKind.None;
            }

            if (_pendingSonyuAfterLocation)
            {
                if (inputUiBlocked)
                {
                    _status = "Sonyu transition paused by settings UI after compatible-location move";
                    return HSceneFlowRequestKind.None;
                }
                if (_flowRetrySeconds > 0f)
                {
                    _status = "waiting to retry Sonyu transition";
                    return HSceneFlowRequestKind.None;
                }
                requestReason = "compatible H location prepared for Sonyu";
                return HSceneFlowRequestKind.AibuToSonyu;
            }

            if (!_initialLocationHandled)
            {
                if (!_config.OverrideInitialHLocation.Value)
                {
                    _initialLocationHandled = true;
                }
                else if (inputUiBlocked)
                {
                    _status = "initial H location paused by settings UI";
                    return HSceneFlowRequestKind.None;
                }
                else if (_flowRetrySeconds <= 0f)
                {
                    requestReason = "apply preferred initial H location";
                    return HSceneFlowRequestKind.InitialLocation;
                }
                else
                {
                    _status = "waiting to retry initial H location";
                    return HSceneFlowRequestKind.None;
                }
            }

            if (!_initialPositionHandled)
            {
                if (!_config.OverrideInitialHPosition.Value ||
                    String.Equals(_config.InitialHPosition.Value, HPositionCatalog.GameDefaultKey, StringComparison.Ordinal))
                {
                    _initialPositionHandled = true;
                }
                else if (_transitionBridge.IsPreferredInitialPosition)
                {
                    _initialPositionHandled = true;
                    _status = "configured initial H position already active";
                }
                else if (inputUiBlocked)
                {
                    _status = "initial H position paused by settings UI";
                    return HSceneFlowRequestKind.None;
                }
                else if (_flowRetrySeconds <= 0f)
                {
                    requestReason = "apply configured initial H position";
                    return HSceneFlowRequestKind.InitialPosition;
                }
                else
                {
                    _status = "waiting to retry initial H position";
                    return HSceneFlowRequestKind.None;
                }
            }

            if (!_aibuTimerDecisionHandled)
            {
                _aibuTimerDecisionHandled = true;
                if (_config.AutoTransitionAibuToSonyu.Value && _transitionBridge.IsAibuMode)
                {
                    _aibuDurationSeconds = Mathf.Max(0f, _config.AibuToSonyuDelaySeconds.Value);
                    _aibuSecondsRemaining = _aibuDurationSeconds;
                    _aibuTimerRunning = true;
                    _aibuTimerPaused = inputUiBlocked;
                    _status = "Aibu -> Sonyu in " + _aibuSecondsRemaining.ToString("0.00") + " s";
                }
                else
                {
                    _aibuTransitionHandled = true;
                }
            }

            if (!_aibuTimerRunning || _aibuTransitionHandled)
            {
                return HSceneFlowRequestKind.None;
            }

            if (!_config.AutoTransitionAibuToSonyu.Value)
            {
                CancelCountdown("Aibu -> Sonyu cancelled because automation was disabled");
                return HSceneFlowRequestKind.None;
            }

            if (!_transitionBridge.IsAibuMode)
            {
                CancelCountdown("Aibu -> Sonyu cancelled because mode changed");
                return HSceneFlowRequestKind.None;
            }

            _aibuTimerPaused = inputUiBlocked;
            if (inputUiBlocked)
            {
                _status = "Aibu -> Sonyu timer paused by settings UI at " +
                    _aibuSecondsRemaining.ToString("0.00") + " s";
                return HSceneFlowRequestKind.None;
            }

            _aibuSecondsRemaining = Mathf.Max(0f, _aibuSecondsRemaining - step);
            _status = "Aibu -> Sonyu in " + _aibuSecondsRemaining.ToString("0.00") + " s";
            if (_aibuSecondsRemaining > 0f)
            {
                return HSceneFlowRequestKind.None;
            }

            _aibuTimerRunning = false;
            _aibuTimerPaused = false;
            requestReason = "Aibu delay elapsed";
            return HSceneFlowRequestKind.AibuToSonyu;
        }

        internal bool ExecuteRequest(HSceneFlowRequestKind request, string requestReason, out string result)
        {
            result = "";
            bool success = false;
            bool completed = false;
            string detail = "";

            switch (request)
            {
                case HSceneFlowRequestKind.InitialLocation:
                    success = _locationBridge.TryApplyConfiguredLocation(out detail);
                    if (success)
                    {
                        _initialLocationHandled = true;
                        _initialLocationAttempts = 0;
                    }
                    else
                    {
                        _initialLocationAttempts++;
                        if (_initialLocationAttempts >= MaxRetryAttempts)
                        {
                            _initialLocationHandled = true;
                            detail += "; retry limit reached, continuing with the current/game-default location";
                        }
                        else
                        {
                            _flowRetrySeconds = 0.25f;
                        }
                    }
                    break;

                case HSceneFlowRequestKind.InitialPosition:
                    success = ExecuteInitialPositionRequest(out detail, out completed);
                    if (completed)
                    {
                        _initialPositionHandled = true;
                        _initialPositionAttempts = 0;
                    }
                    else if (!success)
                    {
                        _initialPositionAttempts++;
                        if (_initialPositionAttempts >= MaxRetryAttempts)
                        {
                            if (!_initialPositionLocationPrepared)
                            {
                                // A compatible-location move could not be prepared. Stop retrying
                                // location discovery and let InitialHPositionFallback decide the
                                // final position on the next request.
                                _initialPositionLocationPrepared = true;
                                _initialPositionAttempts = 0;
                                _flowRetrySeconds = 0.10f;
                                detail += "; compatible-location retry limit reached; trying InitialHPositionFallback";
                            }
                            else
                            {
                                _initialPositionHandled = true;
                                detail += "; initial-position retry limit reached";
                            }
                        }
                        else
                        {
                            _flowRetrySeconds = 0.25f;
                        }
                    }
                    else
                    {
                        _initialPositionAttempts = 0;
                    }
                    break;

                case HSceneFlowRequestKind.AibuToSonyu:
                    success = ExecuteSonyuRequest(out detail, out completed);
                    if (completed)
                    {
                        _aibuTransitionHandled = true;
                        _pendingSonyuAfterLocation = false;
                        _sonyuAttempts = 0;
                    }
                    else if (!success)
                    {
                        _sonyuAttempts++;
                        if (_sonyuAttempts >= MaxRetryAttempts)
                        {
                            if (!_sonyuLocationPrepared)
                            {
                                _sonyuLocationPrepared = true;
                                _pendingSonyuAfterLocation = true;
                                _sonyuAttempts = 0;
                                _flowRetrySeconds = 0.10f;
                                detail += "; compatible-location retry limit reached; trying SonyuPositionFallback";
                            }
                            else
                            {
                                _aibuTransitionHandled = true;
                                _pendingSonyuAfterLocation = false;
                                detail += "; Sonyu-transition retry limit reached";
                            }
                        }
                        else
                        {
                            _pendingSonyuAfterLocation = true;
                            _flowRetrySeconds = 0.25f;
                        }
                    }
                    else
                    {
                        _sonyuAttempts = 0;
                    }
                    break;

                default:
                    result = "no H-scene flow request";
                    return false;
            }

            result = requestReason + "; " + detail;
            _status = result;
            if (success)
            {
                _transitionSettleSeconds = 0.50f;
                return true;
            }

            if (_log != null)
            {
                _log.LogWarning("AutoKiss Flow H-scene flow: " + result);
            }
            return false;
        }

        private bool ExecuteInitialPositionRequest(out string detail, out bool completed)
        {
            detail = "";
            completed = false;

            if (!_initialPositionLocationPrepared)
            {
                object preferredAnimation;
                string targetReason;
                if (!_transitionBridge.TryGetPreferredInitialAnimation(out preferredAnimation, out targetReason))
                {
                    // The full catalog is loaded by IsReadyForFlow. At this point a missing concrete
                    // target is terminal for location discovery; let the configured fallback decide.
                    _initialPositionLocationPrepared = true;
                    if (_log != null)
                    {
                        _log.LogInfo("AutoKiss Flow H-scene flow: " + targetReason +
                            "; applying InitialHPositionFallback.");
                    }
                }
                else
                {
                    bool moved;
                    string locationReason;
                    bool locationReady = _locationBridge.TryEnsureCompatibleLocationForAnimation(
                        preferredAnimation,
                        _config.OverrideInitialHLocation.Value,
                        out moved,
                        out locationReason);

                    if (!locationReady)
                    {
                        detail = locationReason;
                        return false;
                    }

                    if (moved)
                    {
                        // ChangeCategory rebuilds the usable-position lists. Retry the exact
                        // position after vanilla H-point state has settled.
                        _initialPositionLocationPrepared = true;
                        detail = locationReason + "; exact initial position will be applied after settling";
                        return true;
                    }

                    _initialPositionLocationPrepared = true;
                }
            }

            bool transitioned = _transitionBridge.TryTransitionToInitialPosition(out detail);
            completed = transitioned;
            return transitioned;
        }

        private bool ExecuteSonyuRequest(out string detail, out bool completed)
        {
            detail = "";
            completed = false;

            if (!_sonyuLocationPrepared)
            {
                object preferredAnimation;
                string targetReason;
                if (!_transitionBridge.TryGetPreferredSonyuAnimation(out preferredAnimation, out targetReason))
                {
                    _sonyuLocationPrepared = true;
                    if (_log != null)
                    {
                        _log.LogInfo("AutoKiss Flow H-scene flow: " + targetReason +
                            "; applying SonyuPositionFallback.");
                    }
                }
                else
                {
                    bool moved;
                    string locationReason;
                    bool locationReady = _locationBridge.TryEnsureCompatibleLocationForAnimation(
                        preferredAnimation, false, out moved, out locationReason);
                    if (!locationReady)
                    {
                        detail = locationReason;
                        return false;
                    }

                    if (moved)
                    {
                        _sonyuLocationPrepared = true;
                        _pendingSonyuAfterLocation = true;
                        detail = locationReason + "; Sonyu position will be applied after settling";
                        return true;
                    }

                    _sonyuLocationPrepared = true;
                }
            }

            _pendingSonyuAfterLocation = false;
            string safeReason;
            if (!_transitionBridge.CanTransitionToSonyu(out safeReason))
            {
                detail = "transition skipped: " + safeReason;
                return false;
            }

            bool transitioned = _transitionBridge.TryTransitionToSonyu(out detail);
            completed = transitioned;
            return transitioned;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _transitionBridge.Dispose();
            _locationBridge.Dispose();
            _appearanceBridge.Dispose();
            _boundController = null;
        }

        private void CancelCountdown(string status)
        {
            _aibuTimerRunning = false;
            _aibuTimerPaused = false;
            _aibuTransitionHandled = true;
            _pendingSonyuAfterLocation = false;
            _sonyuLocationPrepared = false;
            _aibuSecondsRemaining = 0f;
            _status = status;
        }

        private void ResetSceneState()
        {
            _initialModeCaptured = false;
            _appearanceHandled = false;
            _initialLocationHandled = false;
            _initialPositionHandled = false;
            _initialPositionLocationPrepared = false;
            _aibuTimerDecisionHandled = false;
            _aibuTransitionHandled = false;
            _aibuTimerRunning = false;
            _aibuTimerPaused = false;
            _pendingSonyuAfterLocation = false;
            _sonyuLocationPrepared = false;
            _aibuSecondsRemaining = 0f;
            _aibuDurationSeconds = 0f;
            _transitionSettleSeconds = 0f;
            _flowRetrySeconds = 0f;
            _initialLocationAttempts = 0;
            _initialPositionAttempts = 0;
            _sonyuAttempts = 0;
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
