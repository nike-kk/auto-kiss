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
        private readonly CompatibilityManager _compatibility;
        private readonly ProximityKissController _kissController;
        private readonly VisualEnhancementDriver _visualDriver;
        private readonly DebugOverlay _overlay;

        private float _sceneScanTimer;
        private float _cameraScanTimer;
        private float _sampleLogTimer;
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
        private bool _disposed;

        internal AutoKissSession(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _hSceneDetector = new HSceneDetector();
            _femaleResolver = new FemaleResolver(log);
            _cameraResolver = new DesktopCameraResolver(log);
            _proximityCalculator = new ProximityCalculator();
            _compatibility = new CompatibilityManager(config, log);
            _kissController = new ProximityKissController(config, log, _compatibility);
            _visualDriver = new VisualEnhancementDriver(config, log);
            _overlay = new DebugOverlay();
            _overlayVisible = config.DebugMode.Value && config.Overlay.Value;
            config.DebugMode.SettingChanged += OnDebugSettingsChanged;
            config.Overlay.SettingChanged += OnDebugSettingsChanged;
            _sample = DiagnosticSample.Empty;
        }

        // Runs the normal-frame pipeline: discover context, sample proximity, update compatibility,
        // and advance the kiss state machine.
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
            _compatibility.Tick(deltaTime, _isVrScene);

            _sceneScanTimer -= deltaTime;
            _cameraScanTimer -= deltaTime;
            _sampleLogTimer -= deltaTime;

            string sceneName = RuntimeUtil.GetActiveSceneName();
            if (!String.Equals(sceneName, _lastSceneName, StringComparison.Ordinal))
            {
                _lastSceneName = sceneName;
                _sceneScanTimer = 0f;
                _cameraScanTimer = 0f;
            }

            if (_sceneScanTimer <= 0f)
            {
                _sceneScanTimer = Mathf.Max(0.10f, _config.ScanIntervalSeconds.Value);
                RefreshSceneAndTargets();
            }

            if (!_isHScene || _isVrScene)
            {
                _sample = DiagnosticSample.Empty;
                _kissController.Tick(_isHScene, _isVrScene, _sample, deltaTime);
                return;
            }

            if (_cameraScanTimer <= 0f || !RuntimeUtil.IsAliveAndActive(_camera))
            {
                _cameraScanTimer = Mathf.Max(0.10f, _config.CameraRescanIntervalSeconds.Value);
                RefreshCamera();
            }

            // The expensive character scan is periodic, but the already-discovered female targets
            // are rescored every frame. This lets multi-partner scenes follow the woman whose mouth
            // the camera is actually approaching instead of keeping the first resolved character.
            RefreshSelectedTarget();

            if (!RuntimeUtil.IsAliveAndActive(_camera) || _target == null || !_target.IsValid)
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

            KissRuntimeState kiss = _kissController.CreateState();
            _visualDriver.LateTick(
                _config.Enabled.Value && _isHScene,
                _isVrScene,
                kiss.ActionActive,
                kiss.Compatibility,
                _camera,
                _target,
                deltaTime);
        }

        internal void DrawOverlay()
        {
            if (_disposed || !_config.Enabled.Value || !_config.DebugMode.Value || !_overlayVisible)
            {
                return;
            }

            _overlay.Draw(CreateState());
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
            }

            if (_config.DebugMode.Value && _config.CycleTargetKey.Value.IsDown())
            {
                _femaleResolver.CycleSelection();
                _sceneScanTimer = 0f;
            }

            if (_config.DebugMode.Value && _config.Enabled.Value && _config.ManualKissKey.Value.IsDown())
            {
                _kissController.ToggleManual(_isHScene && !_isVrScene);
            }
        }

        // Scene and character discovery is throttled because reflection-based hierarchy scans are
        // substantially more expensive than the per-frame numerical proximity calculation.
        private void RefreshSceneAndTargets()
        {
            HSceneDetection detection = _hSceneDetector.Detect();
            bool wasHScene = _isHScene;
            bool wasVrScene = _isVrScene;
            _isHScene = detection.IsHScene;
            _isVrScene = detection.IsVrScene;
            _hControllerName = detection.ControllerIdentity;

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

            _targets = _femaleResolver.ResolveTargets(_camera);
            RefreshSelectedTarget();
        }

        // Re-evaluates the selected female without performing another scene-wide character scan.
        // When multiple women are present, FemaleResolver applies proximity scoring plus a small
        // hysteresis. A genuine target change releases the previous plugin-owned kiss before the
        // normal state machine can arm against the newly selected mouth.
        private void RefreshSelectedTarget()
        {
            FemaleTarget selected = _femaleResolver.SelectTarget(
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

            if (changedFromExistingTarget)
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

        // Camera mods may replace or enable cameras at runtime, so the selected camera is rescored
        // periodically instead of being cached for the entire H scene.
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
                if (changedFromExistingCamera)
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
            _proximityCalculator.Reset();
            if (!preserveHState)
            {
                _isHScene = false;
                _isVrScene = false;
                _hControllerName = "-";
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
