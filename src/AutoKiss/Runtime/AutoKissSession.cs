// AutoKiss source file: AutoKissSession.cs
// Purpose: Coordinates scene discovery, target selection, distance sampling, kiss control, compatibility detection, and diagnostics.
// Notes: The session is the top-level owner of runtime objects and releases all plugin-owned state on reset/dispose.

using System;
using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Coordinates H-scene detection, camera and target resolution, proximity sampling, the kiss state machine, and optional diagnostics.
    internal sealed class AutoKissSession : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly HSceneDetector _hSceneDetector;
        private readonly FemaleResolver _femaleResolver;
        private readonly DesktopCameraResolver _cameraResolver;
        private readonly ProximityCalculator _proximityCalculator;
        private readonly InputUiGate _inputUiGate;
        private readonly HSceneFlowController _hSceneFlow;
        private readonly HSceneFlowOverlay _hSceneFlowOverlay;
        private readonly PreHSettingsPanel _preHSettingsPanel;
        private readonly CompatibilityManager _compatibility;
        private readonly ProximityKissController _kissController;
        private readonly VisualEnhancementDriver _visualDriver;
        private readonly DebugOverlay _overlay;

        private float _sceneScanTimer;
        private float _cameraScanTimer;
        private float _sampleLogTimer;
        private int _targetWarmupScansRemaining;
        private bool _isHScene;
        private bool _isVrScene;
        private string _hControllerName = "-";
        private Camera _camera;
        private int _cameraCandidateCount;
        private string _cameraCandidateSummary = "-";
        private string _cameraSelectionReason = "-";
        private FemaleTarget _target;
        private List<FemaleTarget> _targets = new List<FemaleTarget>();
        private DiagnosticSample _sample;
        private string _lastSceneName = "";
        private string _lastCameraIdentity = "";
        private string _lastTargetIdentity = "";
        private bool _overlayVisible;
        private bool _inputUiWasBlocking;
        private bool _externalInputUiWasBlocking;
        private bool _disposed;

        internal AutoKissSession(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _hSceneDetector = new HSceneDetector();
            _femaleResolver = new FemaleResolver(log);
            _cameraResolver = new DesktopCameraResolver(log);
            _proximityCalculator = new ProximityCalculator();
            _inputUiGate = new InputUiGate();
            _hSceneFlow = new HSceneFlowController(config, log);
            _hSceneFlowOverlay = new HSceneFlowOverlay(config);
            _preHSettingsPanel = new PreHSettingsPanel(config, log);
            _compatibility = new CompatibilityManager(config, log);
            _kissController = new ProximityKissController(config, log, _compatibility);
            _visualDriver = new VisualEnhancementDriver(config, log);
            _overlay = new DebugOverlay();
            _overlayVisible = config.DebugMode.Value && config.Overlay.Value;
            config.DebugMode.SettingChanged += OnDebugSettingsChanged;
            config.Overlay.SettingChanged += OnDebugSettingsChanged;
            _sample = DiagnosticSample.Empty;
        }

        // Runs the normal-frame pipeline. Expensive Unity-wide discovery is front-loaded when an
        // H scene/context first appears; stable references are validated and reused afterward.
        internal void Tick(float deltaTime)
        {
            if (_disposed)
            {
                return;
            }

            // The master switch disables every runtime feature, including shortcuts and
            // compatibility probing. Configuration Manager can still re-enable the plugin.
            if (!_config.Enabled.Value)
            {
                _kissController.Tick(false, false, DiagnosticSample.Empty, deltaTime);
                ResetRuntimeState(false);
                return;
            }

            HandleHotkeys();

            // Settings UIs own cursor/keyboard interaction. Entering either Configuration Manager
            // or the game's own Config scene releases an AutoKiss-owned action, then suppresses new
            // acquisition until the UI closes and a short transition grace has elapsed.
            string inputUiReason;
            bool externalInputUiBlocked = _inputUiGate.IsBlocked(deltaTime, out inputUiReason);
            _externalInputUiWasBlocking = externalInputUiBlocked;

            bool inGamePanelOwnsPointer = _preHSettingsPanel.IsPointerBlocking;
            if (inGamePanelOwnsPointer)
            {
                // Keep clicks intended for the in-game panel away from the game's own controls,
                // but do not treat this lightweight overlay like Configuration Manager. In
                // particular, opening or interacting with it during H must not release an active
                // AutoKiss action or disable the synthetic Aibu hold path.
                _preHSettingsPanel.SuppressUnderlyingLegacyClick();
            }

            bool inputUiBlocked = externalInputUiBlocked;
            if (inputUiBlocked && !_inputUiWasBlocking && _kissController.ActionActive)
            {
                _kissController.ForceStop("settings UI took input priority: " + inputUiReason);
            }
            _inputUiWasBlocking = inputUiBlocked;
            _kissController.SetAutomaticStartSuppressed(
                inputUiBlocked,
                inputUiBlocked ? inputUiReason + "; automatic kiss start deferred" : "");

            _sceneScanTimer -= deltaTime;
            _cameraScanTimer -= deltaTime;
            _sampleLogTimer -= deltaTime;

            bool diagnosticsNeedRuntimeData = _config.DebugMode.Value &&
                (_overlayVisible || _config.LogSamples.Value);
            bool kissNeedsRuntimeData = diagnosticsNeedRuntimeData ||
                _kissController.RuntimeEnabled || _kissController.ActionActive;
            bool needsRuntimeData = kissNeedsRuntimeData || _hSceneFlow.RuntimeEnabled;

            string sceneName = RuntimeUtil.GetActiveSceneName();
            if (!String.Equals(sceneName, _lastSceneName, StringComparison.Ordinal))
            {
                _lastSceneName = sceneName;
                _sceneScanTimer = 0f;
                _cameraScanTimer = 0f;
                _hSceneDetector.Invalidate();
                _hSceneFlow.Invalidate();
                _femaleResolver.Invalidate();
                _cameraResolver.Invalidate();
                _targets.Clear();
                _target = null;
                _lastTargetIdentity = "";
                _lastCameraIdentity = "";
                _targetWarmupScansRemaining = 0;
            }

            // With automatic kissing disabled and no active manual action/diagnostics, keep the
            // plugin resident but do no scene-wide polling at all. A manual debug kiss performs an
            // explicit one-shot H-scene check in HandleHotkeys().
            if (!needsRuntimeData)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(_isHScene, _isVrScene, _sample, deltaTime);
                return;
            }

            if (_sceneScanTimer <= 0f)
            {
                _sceneScanTimer = Mathf.Max(0.10f, _config.ScanIntervalSeconds.Value);
                RefreshSceneAndTargets(kissNeedsRuntimeData);
            }

            if (!_isHScene || _isVrScene)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(_isHScene, _isVrScene, _sample, deltaTime);
                return;
            }

            // H-scene flow automation is independent from kiss enablement. Requests wait until the
            // actual H-scene runtime is ready; any plugin-owned kiss is released before the game
            // receives a location/position change request.
            string flowRequestReason;
            // Flow automation may pause while the user is editing its settings, but that pause is
            // intentionally separate from AutoKiss input suppression above.
            bool flowInputUiBlocked = externalInputUiBlocked || inGamePanelOwnsPointer;
            HSceneFlowRequestKind flowRequest = _hSceneFlow.Tick(
                true, false, flowInputUiBlocked, deltaTime, out flowRequestReason);
            if (flowRequest != HSceneFlowRequestKind.None)
            {
                if (_kissController.ActionActive)
                {
                    _kissController.ForceStop("H-scene flow transition: " + flowRequestReason);
                }

                string flowResult;
                if (_hSceneFlow.ExecuteRequest(flowRequest, flowRequestReason, out flowResult))
                {
                    // Force prompt validation after the game's location/animation change instead
                    // of waiting for stale scan timers.
                    _sceneScanTimer = 0f;
                    _cameraScanTimer = 0f;
                    _femaleResolver.Invalidate();
                    _proximityCalculator.Reset();
                }
            }

            bool flowSuppressesKiss = _hSceneFlow.SuppressAutomaticKissStart;
            _kissController.SetAutomaticStartSuppressed(
                inputUiBlocked || flowSuppressesKiss,
                inputUiBlocked
                    ? inputUiReason + "; automatic kiss start deferred"
                    : (flowSuppressesKiss ? "H-scene flow transition is settling" : ""));

            // When only H-scene flow automation is enabled, stop here. This preserves the v0.1.2
            // performance rule: do not resolve cameras/female targets unless kiss or diagnostics
            // actually consume them.
            if (!kissNeedsRuntimeData)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(true, false, _sample, deltaTime);
                return;
            }

            _compatibility.Tick(deltaTime, _isVrScene);

            // Character discovery is performed only by the throttled scene/target refresh above.
            // If targets are temporarily missing or invalid, wait for the next refresh instead of
            // allocating a full MonoBehaviour array every frame while a character is spawning.
            bool targetsUsable = _targets != null && _targets.Count > 0 && !HasInvalidTarget(_targets);

            bool cameraTimerElapsed = _cameraScanTimer <= 0f;
            if (cameraTimerElapsed)
            {
                _cameraScanTimer = Mathf.Max(0.10f, _config.CameraRescanIntervalSeconds.Value);
                if (!RuntimeUtil.IsAliveAndActive(_camera) || _cameraResolver.NeedsRescan(_camera))
                {
                    RefreshCamera();
                }
            }

            // Proximity mode rescales targets every frame so it can follow the woman the camera
            // approaches. AlwaysKiss uses the H-scene primary female and refreshes that selection
            // only on the throttled scene/context pass above, avoiding new per-frame reflection.
            if (targetsUsable && !_kissController.AlwaysKissRuntimeEnabled)
            {
                RefreshSelectedTarget();
            }

            if (!targetsUsable || !RuntimeUtil.IsAliveAndActive(_camera) || _target == null || !_target.IsValid)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(true, false, _sample, deltaTime);
                return;
            }

            // AlwaysKiss does not consume spatial samples. Keep them available only when debug
            // diagnostics explicitly need distance/viewport data; gaze effects use camera/target
            // references directly and do not require ProximityCalculator output.
            if (_kissController.AlwaysKissRuntimeEnabled && !diagnosticsNeedRuntimeData)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(true, false, _sample, deltaTime);
                return;
            }

            _sample = _proximityCalculator.Calculate(
                _camera,
                _target,
                _config.PlayerMouthOffset,
                Mathf.Max(1f, _config.ReferenceFov.Value),
                deltaTime);

            _kissController.Tick(true, false, _sample, deltaTime);

            if (_config.DebugMode.Value && _config.LogSamples.Value && _sampleLogTimer <= 0f)
            {
                _sampleLogTimer = Mathf.Max(0.10f, _config.LogIntervalSeconds.Value);
                _log.LogInfo(DiagnosticFormatter.FormatOneLine(CreateState()));
            }
        }


        // Applies optional gaze/eye work after ordinary game animation has updated for the frame.
        internal void LateTick(float deltaTime)
        {
            if (_disposed)
            {
                return;
            }

            _visualDriver.LateTick(
                _config.Enabled.Value && _isHScene,
                _isVrScene,
                _kissController.ActionActive,
                _kissController.Compatibility,
                _camera,
                _target,
                deltaTime);
        }

        internal void DrawOverlay()
        {
            if (_disposed || !_config.Enabled.Value)
            {
                return;
            }

            // The in-game settings panel edits the same ConfigEntry values as Configuration Manager.
            // Hide it while another settings UI owns input so the two windows never compete.
            if (!_externalInputUiWasBlocking)
            {
                _preHSettingsPanel.Draw();
            }

            // Flow feedback is user-facing and independent from Debug Mode.
            _hSceneFlowOverlay.Draw(_hSceneFlow);

            if (_config.DebugMode.Value && _overlayVisible)
            {
                _overlay.Draw(CreateState());
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _config.DebugMode.SettingChanged -= OnDebugSettingsChanged;
            _config.Overlay.SettingChanged -= OnDebugSettingsChanged;
            _visualDriver.Dispose();
            _preHSettingsPanel.Dispose();
            _hSceneFlow.Dispose();
            _kissController.Dispose();
            _overlay.Dispose();
            ResetRuntimeState(false);
        }


        private void OnDebugSettingsChanged(object sender, EventArgs eventArgs)
        {
            // The overlay is a diagnostic tool and can never remain visible when Debug Mode is off.
            _overlayVisible = _config.DebugMode.Value && _config.Overlay.Value;
        }

        private void HandleHotkeys()
        {
            // Shortcut capture inside the in-game settings panel owns keyboard input for this frame.
            // This prevents the newly pressed key from also triggering an existing runtime shortcut.
            if (_preHSettingsPanel.IsCapturingShortcut)
            {
                return;
            }

            if (_config.DebugMode.Value && _config.ToggleOverlayKey.Value.IsDown())
            {
                _overlayVisible = !_overlayVisible;
                _log.LogInfo("AutoKiss diagnostic overlay: " + (_overlayVisible ? "ON" : "OFF"));
            }

            if (!_config.DebugMode.Value)
            {
                _overlayVisible = false;
            }

            if (_config.ToggleAutoKissKey.Value.IsDown())
            {
                _kissController.ToggleRuntime();
                if (_kissController.RuntimeEnabled)
                {
                    // Re-enabling should discover the current H context immediately rather than
                    // waiting for a stale scan timer left over from the disabled state.
                    _sceneScanTimer = 0f;
                    _cameraScanTimer = 0f;
                }
            }

            if (_config.ToggleAlwaysKissKey.Value.IsDown())
            {
                _config.AlwaysKiss.Value = !_config.AlwaysKiss.Value;
                _log.LogInfo("AutoKiss AlwaysKiss: " + (_config.AlwaysKiss.Value ? "ON" : "OFF"));
                if (_config.AlwaysKiss.Value)
                {
                    _sceneScanTimer = 0f;
                    _cameraScanTimer = 0f;
                }
            }

            if (_config.ToggleAibuKissModeKey.Value.IsDown())
            {
                _config.UseAibuKissMode.Value = !_config.UseAibuKissMode.Value;
                _log.LogInfo("AutoKiss dedicated Aibu kiss mode: " +
                    (_config.UseAibuKissMode.Value ? "ON" : "OFF"));
            }

            if (_config.DebugMode.Value && _config.CycleTargetKey.Value.IsDown())
            {
                _femaleResolver.CycleSelection();
            }

            if (_config.DebugMode.Value && _config.Enabled.Value && _config.ManualKissKey.Value.IsDown())
            {
                // Automatic kissing may be disabled, in which case normal scene polling is also
                // suspended. Resolve the H context once on demand before processing a manual kiss.
                HSceneDetection detection = _hSceneDetector.Detect();
                _isHScene = detection.IsHScene;
                _isVrScene = detection.IsVrScene;
                _hControllerName = detection.ControllerIdentity;
                _kissController.ToggleManual(_isHScene && !_isVrScene);
            }
        }

        // Scene and character discovery is throttled because reflection-based hierarchy scans are
        // substantially more expensive than the per-frame numerical proximity calculation.
        private void RefreshSceneAndTargets(bool resolveTargets)
        {
            HSceneDetection detection = _hSceneDetector.Detect();
            bool wasHScene = _isHScene;
            bool wasVrScene = _isVrScene;
            _isHScene = detection.IsHScene;
            _isVrScene = detection.IsVrScene;
            _hControllerName = detection.ControllerIdentity;
            if (_isHScene && !_isVrScene)
            {
                _hSceneFlow.Bind(detection.Controller);
            }
            else
            {
                _hSceneFlow.Invalidate();
            }

            bool enteredDesktopHScene = _isHScene && !_isVrScene && (!wasHScene || wasVrScene);
            if (enteredDesktopHScene)
            {
                // Two initial target scans cover characters that finish spawning shortly after the
                // H controller appears. After warm-up, valid ChaControl/Transform references persist.
                _femaleResolver.Invalidate();
                _targetWarmupScansRemaining = 2;
            }

            if (_isHScene != wasHScene || _isVrScene != wasVrScene)
            {
                if (_isVrScene)
                {
                    _log.LogInfo("AutoKiss detected VR H scene and will not run desktop actions: " + _hControllerName);
                }
                else if (_isHScene)
                {
                    _log.LogInfo("AutoKiss detected H scene: " + _hControllerName);
                }
                else
                {
                    _log.LogInfo("AutoKiss left H scene.");
                }
            }

            if (!_isHScene || _isVrScene)
            {
                ResetRuntimeState(true);
                return;
            }

            if (!resolveTargets)
            {
                return;
            }

            bool forceTargetRefresh = _targetWarmupScansRemaining > 0 ||
                _targets == null || _targets.Count == 0 || HasInvalidTarget(_targets);
            _targets = _femaleResolver.ResolveTargets(_camera, forceTargetRefresh);
            if (_targetWarmupScansRemaining > 0)
            {
                _targetWarmupScansRemaining--;
            }
            RefreshSelectedTarget();
        }

        private static bool HasInvalidTarget(List<FemaleTarget> targets)
        {
            if (targets == null || targets.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < targets.Count; i++)
            {
                FemaleTarget target = targets[i];
                if (target == null || !target.IsValid)
                {
                    return true;
                }
            }
            return false;
        }

        // Re-evaluates the selected female without performing another scene-wide character scan.
        // Proximity mode follows the most relevant mouth with hysteresis. AlwaysKiss instead
        // follows the H-scene's primary female and never lets camera-driven target changes stop the
        // game-side kiss action.
        private void RefreshSelectedTarget()
        {
            FemaleTarget selected = _kissController.AlwaysKissRuntimeEnabled
                ? _femaleResolver.SelectMainTarget(_targets, _kissController.MainFemaleChaControl)
                : _femaleResolver.SelectTarget(
                    _targets,
                    _camera,
                    _config.PlayerMouthOffset,
                    Mathf.Max(1f, _config.ReferenceFov.Value),
                    _config.UseWorldDistance.Value);

            string targetIdentity = selected == null ? "" : selected.Identity;
            bool targetChanged = !String.Equals(targetIdentity, _lastTargetIdentity, StringComparison.Ordinal);
            _target = selected;

            if (!targetChanged)
            {
                return;
            }

            bool changedFromExistingTarget = !String.IsNullOrEmpty(_lastTargetIdentity);
            _lastTargetIdentity = targetIdentity;
            _proximityCalculator.Reset();

            if (changedFromExistingTarget && !_kissController.AlwaysKissRuntimeEnabled)
            {
                _kissController.ForceStop("female target changed");
            }

            if (_target == null)
            {
                _log.LogWarning("AutoKiss could not resolve an active female mouth target.");
            }
            else
            {
                _log.LogInfo("AutoKiss target: " + _target.Identity +
                    " | mouth=" + _target.MouthSourceName +
                    " | mouthResolution=" + _target.MouthResolution +
                    " | headLocalDistance=" + _target.MouthHeadLocalDistance.ToString("0.000") +
                    " | head=" + _target.HeadSourceName);
            }

            // Camera scoring can depend on the active female target. Re-evaluate camera candidates
            // promptly after a partner switch instead of waiting for the normal rescan interval.
            _cameraScanTimer = 0f;
        }

        // Full camera resolution is event/validity driven during normal play. Diagnostics report
        // the candidates captured by the most recent real resolution rather than forcing rescans.
        private void RefreshCamera()
        {
            CameraSelection selection = _cameraResolver.Resolve(_target, _camera);
            Camera previousCamera = _camera;
            _camera = selection.Camera;
            _cameraCandidateCount = selection.CandidateCount;
            _cameraCandidateSummary = selection.CandidateSummary;
            _cameraSelectionReason = selection.SelectionReason;
            string cameraIdentity = RuntimeUtil.CameraIdentity(_camera);
            if (!String.Equals(cameraIdentity, _lastCameraIdentity, StringComparison.Ordinal))
            {
                bool changedFromExistingCamera = previousCamera != null;
                _lastCameraIdentity = cameraIdentity;
                _proximityCalculator.Reset();
                if (changedFromExistingCamera && !_kissController.AlwaysKissRuntimeEnabled)
                {
                    _kissController.ForceStop("active camera changed");
                }

                if (_camera == null)
                {
                    _log.LogWarning("AutoKiss could not resolve an active game camera. " + selection.SelectionReason);
                }
                else
                {
                    _log.LogInfo("AutoKiss camera: " + cameraIdentity + " | " + selection.SelectionReason);
                }
            }
        }

        // Centralized reset prevents stale Unity references and plugin-owned state from surviving
        // scene transitions, target changes, or master-switch changes.
        private void ResetRuntimeState(bool preserveHState)
        {
            _camera = null;
            _cameraCandidateCount = 0;
            _cameraCandidateSummary = "-";
            _cameraSelectionReason = "-";
            _target = null;
            _targets.Clear();
            _sample = DiagnosticSample.Empty;
            _lastCameraIdentity = "";
            _lastTargetIdentity = "";
            _targetWarmupScansRemaining = 0;
            _femaleResolver.Invalidate();
            _cameraResolver.Invalidate();
            _proximityCalculator.Reset();
            if (!preserveHState)
            {
                _isHScene = false;
                _isVrScene = false;
                _hControllerName = "-";
                _hSceneDetector.Invalidate();
                _hSceneFlow.Invalidate();
            }
        }

        private DiagnosticState CreateState()
        {
            DiagnosticState state = new DiagnosticState();
            state.Timestamp = DateTime.Now;
            state.SceneName = RuntimeUtil.GetActiveSceneName();
            state.IsHScene = _isHScene;
            state.IsVrScene = _isVrScene;
            state.HControllerIdentity = _hControllerName;
            state.Camera = _camera;
            state.CameraCandidateCount = _cameraCandidateCount;
            state.CameraCandidateSummary = _cameraCandidateSummary;
            state.CameraSelectionReason = _cameraSelectionReason;
            state.Target = _target;
            state.TargetCount = _targets == null ? 0 : _targets.Count;
            state.TargetDisplayIndex = _femaleResolver.SelectedDisplayIndex;
            state.Sample = _sample;
            state.PlayerMouthOffset = _config.PlayerMouthOffset;
            state.ReferenceFov = _config.ReferenceFov.Value;
            state.Kiss = _kissController.CreateState();
            state.Compatibility = _compatibility.State;
            state.Visual = _visualDriver.CreateState();
            return state;
        }


    }
}
