// AutoKiss source file: ProximityKissController.cs
// Purpose: Implements automatic kiss policy for proximity-triggered and continuous AlwaysKiss modes.
// Notes: Entry, active, cooldown, and position-change behavior are kept in one state machine.

using System;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Owns the automatic kiss state machine and decides when to start, maintain, stop, or resume a kiss.
    internal sealed class ProximityKissController : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly StandardKissBridge _bridge;

        private bool _runtimeEnabled;
        private float _bridgeRefreshTimer;
        private float _candidateSeconds;
        private float _exitInvalidSeconds;
        private float _cooldownSeconds;
        private float _alwaysKissRetrySeconds;
        private string _state = "Disabled";
        private string _decision = "not in H scene";
        private string _activeAnimation = "-";
        private int _activeContextRevision;
        private int _nativeReentryContextRevision = -1;
        private int _startCount;
        private float _activeSeconds;
        private float _effectiveDistance;
        private string _distanceMetric = "optical";
        private bool _automaticStartSuppressed;
        private string _automaticStartSuppressionReason = "automatic kiss start temporarily deferred";

        internal ProximityKissController(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _bridge = new StandardKissBridge(config, log);
            _runtimeEnabled = config.AutoKissEnabled.Value;
            config.AutoKissEnabled.SettingChanged += OnConfiguredRuntimeChanged;
            config.AlwaysKiss.SettingChanged += OnAlwaysKissChanged;
            config.UseAibuKissMode.SettingChanged += OnAibuKissModeChanged;
        }

        internal bool RuntimeEnabled
        {
            get { return _runtimeEnabled; }
        }

        internal bool ActionActive
        {
            get { return _bridge.ActionActive; }
        }

        internal bool AlwaysKissRuntimeEnabled
        {
            get { return _runtimeEnabled && _config.AlwaysKiss.Value; }
        }

        internal object MainFemaleChaControl
        {
            get { return _bridge.MainFemaleChaControl; }
        }

        internal void SetAutomaticStartSuppressed(bool suppressed, string reason)
        {
            _automaticStartSuppressed = suppressed;
            if (!String.IsNullOrEmpty(reason))
            {
                _automaticStartSuppressionReason = reason;
            }
        }

        internal void ToggleRuntime()
        {
            _runtimeEnabled = !_runtimeEnabled;
            if (!_runtimeEnabled)
            {
                StopActive("auto kiss disabled by hotkey", true);
                _state = "Disabled";
                _decision = "press toggle key to enable";
            }
            else
            {
                _state = "Armed";
                _decision = "auto kiss enabled";
            }

            _log.LogInfo("AutoKiss auto kiss: " + (_runtimeEnabled ? "ON" : "OFF"));
        }

        internal void ToggleManual(bool isHScene)
        {
            if (!isHScene)
            {
                _decision = "manual kiss ignored outside H scene";
                return;
            }

            _bridge.Refresh();
            if (_bridge.ActionActive)
            {
                StopActive("manual stop", true);
                StartCooldown();
                return;
            }

            string unsafeReason;
            if (_bridge.IsUnsafe(out unsafeReason))
            {
                _state = "Blocked";
                _decision = "manual start blocked: " + unsafeReason;
                return;
            }

            string reason;
            if (_bridge.Start(false, out reason))
            {
                _activeContextRevision = _bridge.ContextRevision;
                _activeAnimation = _bridge.AnimationName;
                _activeSeconds = 0f;
                _state = "Kissing (manual)";
                _decision = reason;
                _startCount++;
            }
            else
            {
                _state = "Blocked";
                _decision = "manual start failed: " + reason;
            }
        }


        internal void ForceStop(string reason)
        {
            StopActive(reason, false);
            ResetCandidate();
            StartCooldown();
            _state = _runtimeEnabled ? "Cooldown" : "Disabled";
            _decision = reason;
        }

        // Advances the state machine for one frame. Spatial entry is evaluated before idle game-state
        // reflection; action safety is still checked before any candidate can start a kiss.
        internal void Tick(bool isHScene, bool isVrScene, DiagnosticSample sample, float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);
            bool alwaysKiss = _runtimeEnabled && _config.AlwaysKiss.Value;
            bool recoveryPendingBeforeTick = _bridge.RecoveryPending;
            bool bridgeMaintenanceTicked = _bridge.NeedsMaintenance;
            if (bridgeMaintenanceTicked)
            {
                // Do not poll HFlag/animation finish state merely because automatic proximity is
                // enabled. Idle safety state is read on demand once the spatial trigger is met.
                _bridge.Tick(deltaTime);
            }
            _bridgeRefreshTimer -= deltaTime;
            _cooldownSeconds = Mathf.Max(0f, _cooldownSeconds - deltaTime);
            _alwaysKissRetrySeconds = Mathf.Max(0f, _alwaysKissRetrySeconds - deltaTime);
            UpdateDetectionDistances(sample);

            if (!isHScene || isVrScene)
            {
                _nativeReentryContextRevision = -1;
                StopActive(isVrScene ? "VR scene detected" : "left H scene", false);
                ResetCandidate();
                _state = isVrScene ? "VR ignored" : "Waiting";
                _decision = isVrScene ? "desktop action disabled in VR" : "not in H scene";
                return;
            }

            if (!_runtimeEnabled && !_bridge.ActionActive)
            {
                ResetCandidate();
                _state = "Disabled";
                _decision = "auto kiss disabled";
                return;
            }

            if (_bridgeRefreshTimer <= 0f)
            {
                _bridgeRefreshTimer = Mathf.Max(0.10f, _config.ActionBridgeRescanSeconds.Value);

                // Validate the cached HandCtrl/HFlag pair first. A stable H-scene context does not
                // need another scene-wide MonoBehaviour allocation merely because the timer fired.
                if (_bridge.NeedsRefresh)
                {
                    bool automaticBeforeRefresh = _bridge.ActionIsAutomatic;
                    int revisionBeforeRefresh = _bridge.ContextRevision;
                    _bridge.Refresh();

                    if (automaticBeforeRefresh && !_bridge.ActionActive &&
                        !_automaticStartSuppressed &&
                        _bridge.ContextRevision != revisionBeforeRefresh &&
                        ((alwaysKiss && TryResumeAlwaysAfterContextChange()) ||
                         (!alwaysKiss && _config.ContinueAcrossPositionChanges.Value &&
                          TryResumeAfterContextChange(sample))))
                    {
                        return;
                    }
                }
            }

            if (_bridge.ActionActive)
            {
                TickActive(sample, deltaTime, alwaysKiss);
                return;
            }

            if (_cooldownSeconds > 0f)
            {
                ResetCandidate();
                _state = "Cooldown";
                _decision = "waiting for action cleanup";
                return;
            }

            // Settings UI has input priority. In particular, starting the native Aibu mouth action
            // can change GameCursor/camera input state, so defer all new automatic acquisition until
            // input UI ownership is released. Active kisses normally pass through TickActive above; the session releases them on UI entry.
            if (_automaticStartSuppressed)
            {
                ResetCandidate();
                _state = alwaysKiss ? "AlwaysKiss / paused" : "Armed / paused";
                _decision = _automaticStartSuppressionReason;
                return;
            }

            if (alwaysKiss)
            {
                // Continuous mode deliberately ignores every camera/proximity condition. The
                // game-side safety/mode gate still applies so disabled modes, finish actions, and
                // conflicting H actions retain ownership when appropriate. Blocked retries are
                // lightly throttled to avoid turning an unavailable mode/action into a reflection
                // poll on every rendered frame.
                if (_alwaysKissRetrySeconds > 0f)
                {
                    _state = "AlwaysKiss / waiting";
                    _decision = "waiting to retry game-side kiss ownership";
                    return;
                }

                string alwaysKissUnsafeReason;
                if (_bridge.IsUnsafe(bridgeMaintenanceTicked ? 0f : deltaTime, out alwaysKissUnsafeReason))
                {
                    _alwaysKissRetrySeconds = 0.10f;
                    ResetCandidate();
                    _state = "AlwaysKiss / blocked";
                    _decision = alwaysKissUnsafeReason;
                    return;
                }

                StartKiss("AlwaysKiss", true);
                return;
            }

            if (WaitForNativeReentry(sample, recoveryPendingBeforeTick))
            {
                return;
            }

            string enterReason;
            bool enter = IsEnterCondition(sample, out enterReason);

            if (!enter)
            {
                ResetCandidate();
                _state = "Armed";
                _decision = enterReason;
                return;
            }

            // Game-state reflection is relevant only after the spatial trigger is satisfied. This
            // avoids polling HFlag finish/click/mode state every frame while the camera is far away.
            string unsafeReason;
            if (_bridge.IsUnsafe(bridgeMaintenanceTicked ? 0f : deltaTime, out unsafeReason))
            {
                ResetCandidate();
                _state = "Blocked";
                _decision = unsafeReason;
                return;
            }

            _candidateSeconds += deltaTime;
            _state = "Candidate";
            _decision = _config.DebugMode.Value
                ? "hold " + _candidateSeconds.ToString("0.00") + " / " +
                    Mathf.Max(0f, _config.EnterHoldSeconds.Value).ToString("0.00") + " s"
                : "entry hold in progress";

            if (_candidateSeconds < Mathf.Max(0f, _config.EnterHoldSeconds.Value))
            {
                return;
            }

            StartKiss("entry hold complete", false);
        }

        internal KissRuntimeState CreateState()
        {
            KissRuntimeState state = new KissRuntimeState();
            state.RuntimeEnabled = _runtimeEnabled;
            state.AlwaysKiss = AlwaysKissRuntimeEnabled;
            state.UseAibuKissMode = _config.UseAibuKissMode.Value;
            state.ActionActive = _bridge.ActionActive;
            state.BridgeReady = _bridge.IsReady;
            state.State = _state;
            state.Decision = _decision;
            state.BridgeStatus = _bridge.Status;
            state.FinishGateStatus = _bridge.FinishGateStatus;
            state.FinishPolicy = _bridge.FinishPolicyName;
            state.UseWorldDistance = _config.UseWorldDistance.Value;
            state.ContinueAcrossPositionChanges = _config.ContinueAcrossPositionChanges.Value;
            state.EffectiveDistance = _effectiveDistance;
            state.DistanceMetric = _distanceMetric;
            state.ModeName = _bridge.ModeName;
            state.AnimationName = _bridge.AnimationName;
            state.CandidateSeconds = _candidateSeconds;
            state.ExitInvalidSeconds = _exitInvalidSeconds;
            state.CooldownSeconds = _cooldownSeconds;
            state.StartCount = _startCount;
            state.RecoveryPending = _bridge.RecoveryPending;
            state.RecoveryStatus = _bridge.RecoveryStatus;
            state.AibuContext = _bridge.AibuContextSummary;
            state.PreviousActionUseItem = _bridge.PreviousActionUseItem;
            return state;
        }

        public void Dispose()
        {
            _config.AutoKissEnabled.SettingChanged -= OnConfiguredRuntimeChanged;
            _config.AlwaysKiss.SettingChanged -= OnAlwaysKissChanged;
            _config.UseAibuKissMode.SettingChanged -= OnAibuKissModeChanged;
            StopActive("controller disposed", false);
            _bridge.Dispose();
        }

        private void OnConfiguredRuntimeChanged(object sender, EventArgs eventArgs)
        {
            _runtimeEnabled = _config.AutoKissEnabled.Value;
            if (!_runtimeEnabled)
            {
                StopActive("auto kiss disabled by configuration", true);
                _state = "Disabled";
                _decision = "auto kiss disabled";
            }
            else
            {
                _state = "Armed";
                _decision = "auto kiss enabled";
            }
        }

        private void OnAlwaysKissChanged(object sender, EventArgs eventArgs)
        {
            if (_config.AlwaysKiss.Value)
            {
                _nativeReentryContextRevision = -1;
                _alwaysKissRetrySeconds = 0f;
                return;
            }

            if (_bridge.ActionActive)
            {
                ForceStop("AlwaysKiss disabled; releasing current kiss ownership");
            }
        }

        private void OnAibuKissModeChanged(object sender, EventArgs eventArgs)
        {
            _nativeReentryContextRevision = -1;
            if (_config.UseAibuKissMode.Value || !_bridge.ActionActive)
            {
                return;
            }

            string mode = _bridge.ModeName ?? "";
            if (mode.IndexOf("aibu", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                ForceStop("dedicated Aibu kiss mode disabled; releasing current Aibu kiss");
            }
        }

        // Proximity kisses use wider viewport/angle limits and an exit grace period. AlwaysKiss
        // bypasses the spatial exit envelope entirely while retaining game-state safety checks.
        private void TickActive(DiagnosticSample sample, float deltaTime, bool alwaysKiss)
        {
            if (_bridge.ContextRevision != _activeContextRevision)
            {
                StopActive("H-scene context changed", false);
                if (alwaysKiss && TryResumeAlwaysAfterContextChange())
                {
                    return;
                }

                StartCooldown();
                return;
            }

            if (_bridge.ShouldYieldToFinish)
            {
                string finishReason = _bridge.FinishInterruptionReason;
                StopActiveForFinish("yielded to finish action: " + finishReason);
                StartCooldown();
                _state = "Finish action";
                _decision = "AutoKiss released for " + finishReason;
                return;
            }

            _activeSeconds += deltaTime;
            string currentAnimation = _bridge.AnimationName;
            if (_bridge.IgnoreAnimationChangeForFinish)
            {
                // In AllowFinishAndKeepKiss mode, Finish legitimately changes the H
                // animation while the plugin-owned kiss state remains active. Adopt the
                // current animation until the finish tracker has settled back to normal.
                if (!IsUnknown(currentAnimation))
                {
                    _activeAnimation = currentAnimation;
                }
            }
            else if (_activeSeconds < 0.75f)
            {
                // Let the normal mouth action transition from the previous animation into its kiss state.
                if (!IsUnknown(currentAnimation))
                {
                    _activeAnimation = currentAnimation;
                }
            }
            else if (!IsUnknown(_activeAnimation) && !IsUnknown(currentAnimation) &&
                !String.Equals(_activeAnimation, currentAnimation, StringComparison.Ordinal))
            {
                string continuationReason;
                if (alwaysKiss)
                {
                    string previousAnimation = _activeAnimation;
                    _activeAnimation = currentAnimation;
                    _activeSeconds = 0f;
                    _exitInvalidSeconds = 0f;
                    _state = "Kissing (AlwaysKiss) / position changed";
                    _decision = "continued " + previousAnimation + " -> " + currentAnimation +
                        " without spatial checks";
                    _log.LogInfo("AutoKiss continued AlwaysKiss across position/animation change: " +
                        previousAnimation + " -> " + currentAnimation);
                }
                else if (_config.ContinueAcrossPositionChanges.Value &&
                    IsPositionChangeContinuationCondition(sample, out continuationReason))
                {
                    string previousAnimation = _activeAnimation;
                    _activeAnimation = currentAnimation;
                    _activeSeconds = 0f;
                    _exitInvalidSeconds = 0f;
                    _state = "Kissing / position changed";
                    _decision = "continued " + previousAnimation + " -> " + currentAnimation +
                        ": " + continuationReason;
                    _log.LogInfo("AutoKiss continued AutoKiss across position/animation change: " +
                        previousAnimation + " -> " + currentAnimation + " | " + continuationReason);
                }
                else
                {
                    StopActive("position/animation changed", false);
                    StartCooldown();
                    return;
                }
            }

            string maintainReason;
            if (!_bridge.Maintain(out maintainReason))
            {
                StopActive(maintainReason, false);
                StartCooldown();
                return;
            }

            if (alwaysKiss)
            {
                _exitInvalidSeconds = 0f;
                _state = "Kissing (AlwaysKiss)";
                _decision = "camera/proximity conditions bypassed";
                return;
            }


            string exitReason;
            if (IsContinueCondition(sample, out exitReason))
            {
                _exitInvalidSeconds = 0f;
                _state = "Kissing";
                _decision = "inside exit envelope";
                return;
            }

            _exitInvalidSeconds += deltaTime;
            _state = "Kissing / leaving";
            _decision = _config.DebugMode.Value
                ? exitReason + " (" + _exitInvalidSeconds.ToString("0.00") + " s)"
                : exitReason;
            if (_exitInvalidSeconds >= Mathf.Max(0f, _config.ExitGraceSeconds.Value))
            {
                if (_bridge.NativeAibuActionActive)
                {
                    _nativeReentryContextRevision = _bridge.ContextRevision;
                }
                StopActive(exitReason, true);
                StartCooldown();
            }
        }

        // The native camera can return inside the entry distance on release. Require a fresh
        // outward observation after cleanup, rather than treating camera restoration as an approach.
        private bool WaitForNativeReentry(DiagnosticSample sample, bool recoveryPendingBeforeTick)
        {
            if (_nativeReentryContextRevision < 0)
            {
                return false;
            }
            if (_nativeReentryContextRevision != _bridge.ContextRevision || !_bridge.NativeAibuModeEnabled)
            {
                _nativeReentryContextRevision = -1;
                return false;
            }

            ResetCandidate();
            _state = "Armed / rearm";
            if (recoveryPendingBeforeTick || _bridge.RecoveryPending)
            {
                _decision = "waiting for native Aibu recovery";
                return true;
            }
            if (sample == null || !sample.IsValid)
            {
                _decision = "waiting for a fresh valid distance";
                return true;
            }
            string metric;
            float distance = GetTriggerDistance(sample, out metric);
            if (!IsUsableDistance(distance) || distance <= _config.StartDistance.Value)
            {
                _decision = "move outside StartDistance before approaching again";
                return true;
            }
            _nativeReentryContextRevision = -1;
            _state = "Armed";
            _decision = "fresh approach rearmed";
            return true;
        }

        // Entry is intentionally stricter than continuation: every spatial condition must remain
        // valid for EnterHoldSeconds before the first automatic start.
        private bool IsEnterCondition(DiagnosticSample sample, out string reason)
        {
            reason = "";
            if (sample == null || !sample.IsValid)
            {
                reason = "camera or mouth not resolved";
                return false;
            }

            if (sample.CameraDepth < _config.MinimumCameraDepth.Value)
            {
                reason = "mouth is behind/inside camera";
                return false;
            }

            string metric;
            float detectionDistance = GetTriggerDistance(sample, out metric);
            if (!IsUsableDistance(detectionDistance))
            {
                reason = "trigger distance unavailable";
                return false;
            }

            if (detectionDistance > _config.StartDistance.Value)
            {
                reason = _config.DebugMode.Value
                    ? metric + " trigger distance " + detectionDistance.ToString("0.000") + " > " +
                        _config.StartDistance.Value.ToString("0.000") + " m"
                    : "outside trigger distance";
                return false;
            }

            if (!sample.IsInViewport)
            {
                reason = "mouth outside viewport";
                return false;
            }

            float marginX = Mathf.Clamp(_config.ViewportMarginX.Value, 0f, 0.49f);
            float marginY = Mathf.Clamp(_config.ViewportMarginY.Value, 0f, 0.49f);
            if (sample.MouthViewport.x < marginX || sample.MouthViewport.x > 1f - marginX)
            {
                reason = "mouth outside horizontal trigger area";
                return false;
            }

            if (sample.MouthViewport.y < marginY || sample.MouthViewport.y > 1f - marginY)
            {
                reason = "mouth outside vertical trigger area";
                return false;
            }

            if (sample.LookAngle > _config.EnterLookAngle.Value)
            {
                reason = _config.DebugMode.Value
                    ? "look angle " + sample.LookAngle.ToString("0.0") + "°"
                    : "look angle outside trigger area";
                return false;
            }

            if (sample.FaceAngle > _config.EnterFaceAngle.Value)
            {
                reason = _config.DebugMode.Value
                    ? "not in front of face: " + sample.FaceAngle.ToString("0.0") + "°"
                    : "camera outside face trigger angle";
                return false;
            }

            reason = "all enter conditions satisfied";
            return true;
        }

        private bool IsContinueCondition(DiagnosticSample sample, out string reason)
        {
            reason = "";
            if (sample == null || !sample.IsValid)
            {
                reason = "lost camera or mouth";
                return false;
            }

            if (sample.CameraDepth < _config.MinimumCameraDepth.Value * 0.5f)
            {
                reason = "mouth moved behind camera";
                return false;
            }

            string metric;
            float triggerDistance = GetTriggerDistance(sample, out metric);
            if (!IsUsableDistance(triggerDistance))
            {
                reason = "trigger distance unavailable";
                return false;
            }

            if (triggerDistance > _config.EndDistance.Value)
            {
                reason = "moved beyond " + metric + " exit distance";
                return false;
            }

            float overscanX = Mathf.Clamp(_config.ActiveViewportOverscanX.Value, 0f, 1f);
            float overscanY = Mathf.Clamp(_config.ActiveViewportOverscanY.Value, 0f, 1f);
            if (sample.MouthViewport.x < -overscanX || sample.MouthViewport.x > 1f + overscanX)
            {
                reason = "mouth moved beyond horizontal viewport overscan";
                return false;
            }

            if (sample.MouthViewport.y < -overscanY || sample.MouthViewport.y > 1f + overscanY)
            {
                reason = "mouth moved beyond vertical viewport overscan";
                return false;
            }

            if (sample.LookAngle > _config.ExitLookAngle.Value)
            {
                reason = "looked away";
                return false;
            }

            if (sample.FaceAngle > _config.ExitFaceAngle.Value)
            {
                reason = "moved behind face";
                return false;
            }

            reason = "inside exit envelope";
            return true;
        }


        // Position changes may replace H-scene objects. Continuation requires the stricter start
        // envelope so a new position cannot inherit an unrelated close-range kiss.
        private bool IsPositionChangeContinuationCondition(DiagnosticSample sample, out string reason)
        {
            reason = "";
            if (sample == null || !sample.IsValid)
            {
                reason = "camera or mouth not resolved after position change";
                return false;
            }

            if (sample.CameraDepth < _config.MinimumCameraDepth.Value * 0.5f)
            {
                reason = "mouth moved behind camera after position change";
                return false;
            }

            string metric;
            float triggerDistance = GetTriggerDistance(sample, out metric);
            if (!IsUsableDistance(triggerDistance))
            {
                reason = "trigger distance unavailable after position change";
                return false;
            }

            if (triggerDistance > _config.StartDistance.Value)
            {
                reason = metric + " distance " + triggerDistance.ToString("0.000") + " > " +
                    _config.StartDistance.Value.ToString("0.000") + " m";
                return false;
            }

            float overscanX = Mathf.Clamp(_config.ActiveViewportOverscanX.Value, 0f, 1f);
            float overscanY = Mathf.Clamp(_config.ActiveViewportOverscanY.Value, 0f, 1f);
            if (sample.MouthViewport.x < -overscanX || sample.MouthViewport.x > 1f + overscanX ||
                sample.MouthViewport.y < -overscanY || sample.MouthViewport.y > 1f + overscanY)
            {
                reason = "mouth outside active viewport envelope after position change";
                return false;
            }

            if (sample.LookAngle > _config.ExitLookAngle.Value)
            {
                reason = "look angle outside active envelope after position change";
                return false;
            }

            if (sample.FaceAngle > _config.ExitFaceAngle.Value)
            {
                reason = "camera behind face after position change";
                return false;
            }

            reason = metric + " distance " + triggerDistance.ToString("0.000") +
                " <= StartDistance " + _config.StartDistance.Value.ToString("0.000") + " m";
            return true;
        }

        private bool TryResumeAfterContextChange(DiagnosticSample sample)
        {
            if (_automaticStartSuppressed)
            {
                _state = "Armed / paused";
                _decision = _automaticStartSuppressionReason;
                return false;
            }

            string continuationReason;
            if (!IsPositionChangeContinuationCondition(sample, out continuationReason))
            {
                _state = "Armed";
                _decision = "position context changed; resume skipped: " + continuationReason;
                return false;
            }

            string startReason;
            if (!_bridge.Start(true, out startReason))
            {
                _state = "Blocked";
                _decision = "position context changed; immediate resume failed: " + startReason;
                return false;
            }

            _activeContextRevision = _bridge.ContextRevision;
            _activeAnimation = _bridge.AnimationName;
            _activeSeconds = 0f;
            _candidateSeconds = 0f;
            _exitInvalidSeconds = 0f;
            _startCount++;
            _state = "Kissing / position rebound";
            _decision = "immediate resume after position context change: " + continuationReason;
            _log.LogInfo("AutoKiss immediately resumed AutoKiss after H-scene context change: " +
                continuationReason + " | " + startReason);
            return true;
        }

        private bool TryResumeAlwaysAfterContextChange()
        {
            bool started = StartKiss("AlwaysKiss immediate resume after H-scene context change", true);
            if (started)
            {
                _log.LogInfo("AutoKiss immediately resumed AlwaysKiss after H-scene context change.");
            }
            return started;
        }

        private void UpdateDetectionDistances(DiagnosticSample sample)
        {
            _effectiveDistance = GetTriggerDistance(sample, out _distanceMetric);
        }

        // Optical distance is authoritative by default. World distance is opt-in because some
        // camera mods leave the Camera transform fixed while changing perceived distance via FOV.
        private float GetTriggerDistance(DiagnosticSample sample, out string metric)
        {
            metric = "optical";
            if (sample == null || !sample.IsValid)
            {
                return 0f;
            }

            float optical = sample.OpticalDistance;
            if (!_config.UseWorldDistance.Value)
            {
                return optical;
            }

            float world = sample.WorldDistance;
            bool opticalValid = IsUsableDistance(optical);
            bool worldValid = IsUsableDistance(world);
            if (opticalValid && worldValid)
            {
                if (world <= optical)
                {
                    metric = "hybrid-min(world)";
                    return world;
                }

                metric = "hybrid-min(optical)";
                return optical;
            }

            if (worldValid)
            {
                metric = "world fallback";
                return world;
            }

            return optical;
        }

        // Starting the bridge is the only point where the state machine acquires game-side kiss
        // ownership. Failure leaves the controller armed and records the bridge reason.
        private bool StartKiss(string trigger, bool alwaysKiss)
        {
            if (_automaticStartSuppressed)
            {
                ResetCandidate();
                _state = alwaysKiss ? "AlwaysKiss / paused" : "Armed / paused";
                _decision = _automaticStartSuppressionReason;
                return false;
            }

            string startReason;
            if (_bridge.Start(true, out startReason))
            {
                _activeContextRevision = _bridge.ContextRevision;
                _activeAnimation = _bridge.AnimationName;
                _activeSeconds = 0f;
                _startCount++;
                _state = alwaysKiss ? "Kissing (AlwaysKiss)" : "Kissing";
                _decision = trigger + ": " + startReason;
                _candidateSeconds = 0f;
                _exitInvalidSeconds = 0f;
                _alwaysKissRetrySeconds = 0f;
                return true;
            }

            if (alwaysKiss)
            {
                _alwaysKissRetrySeconds = 0.10f;
            }
            _state = alwaysKiss ? "AlwaysKiss / blocked" : "Blocked";
            _decision = "start failed: " + startReason;
            ResetCandidate();
            StartCooldown();
            return false;
        }

        private static bool IsUsableDistance(float value)
        {
            return value > 0f && !Single.IsNaN(value) && !Single.IsInfinity(value);
        }

        private void StopActive(string reason, bool allowAibuRecovery)
        {
            _bridge.Stop(reason, allowAibuRecovery);
            ResetActiveTracking();
        }

        private void StopActiveForFinish(string reason)
        {
            _bridge.StopForFinish(reason);
            ResetActiveTracking();
        }

        private void ResetActiveTracking()
        {
            _candidateSeconds = 0f;
            _exitInvalidSeconds = 0f;
            _alwaysKissRetrySeconds = 0f;
            _activeAnimation = "-";
            _activeSeconds = 0f;
        }

        private void ResetCandidate()
        {
            _candidateSeconds = 0f;
            _exitInvalidSeconds = 0f;
        }

        private void StartCooldown()
        {
            _cooldownSeconds = Mathf.Max(0f, _config.CooldownSeconds.Value);
        }

        private static bool IsUnknown(string value)
        {
            return String.IsNullOrEmpty(value) || value == "-" || value == "<unreadable>";
        }
    }
}
