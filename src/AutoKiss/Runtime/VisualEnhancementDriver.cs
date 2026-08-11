// AutoKiss source file: VisualEnhancementDriver.cs
// Purpose: Applies ownership-safe neck, gaze, blink, and eye-openness adjustments during a plugin-owned kiss.
// Notes: Only neck/eye state owned by AutoKiss is modified and restored; tongue and mouth-shape effects are out of scope.

using System;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Applies ownership-safe neck, gaze, blink, and eye-openness adjustments during an AutoKiss action.
    internal sealed class VisualEnhancementDriver : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;

        private FemaleTarget _target;
        private Camera _camera;
        private string _targetIdentity = "";
        private string _featureSignature = "";
        private bool _active;
        private bool _ownsNeck;
        private bool _ownsEyeLook;
        private bool _ownsEyeOpenness;
        private bool _ownsBlink;
        private string _provider = "AutoKiss";
        private string _status = "idle";
        private float _elapsed;
        private float _intensity;

        private object _neckLookController;
        private object _eyeLookController;
        private object _originalNeckTarget;
        private object _originalEyeTarget;
        private GameObject _neckTargetObject;
        private GameObject _eyeTargetObject;

        private object _eyesController;
        private object _eyebrowController;
        private bool _hasOriginalEyesOpenMax;
        private bool _hasOriginalEyesOpenMin;
        private bool _hasOriginalEyebrowOpenMax;
        private bool _hasOriginalEyebrowOpenMin;
        private float _originalEyesOpenMax;
        private float _originalEyesOpenMin;
        private float _originalEyebrowOpenMax;
        private float _originalEyebrowOpenMin;

        internal VisualEnhancementDriver(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
        }

        internal void LateTick(
            bool isHScene,
            bool isVrScene,
            bool kissActive,
            CompatibilityState compatibility,
            Camera camera,
            FemaleTarget target,
            float deltaTime)
        {
            deltaTime = Mathf.Max(0f, deltaTime);

            // The overwhelmingly common path is an inactive kiss. Exit before compatibility
            // formatting or feature-signature work so a loaded-but-idle plugin allocates nothing
            // here each frame (important when AutoKissEnabled is off).
            if (!isHScene || isVrScene || !kissActive)
            {
                EndSession(!isHScene ? "outside H scene" : isVrScene ? "VR scene" : "kiss inactive");
                return;
            }

            CompatibilityState compat = compatibility ?? CompatibilityState.Empty;
            bool ownsGaze = compat.GazeProvider == EffectiveGazeProvider.AutoKiss;
            _provider = compat.GazeProvider == EffectiveGazeProvider.SensibleH ? "SensibleH" : "AutoKiss";

            if (!_config.EnhancementsEnabled.Value)
            {
                EndSession("visual enhancements disabled");
                _status = "disabled by configuration";
                return;
            }

            if (!ownsGaze)
            {
                EndSession("gaze ownership delegated to " + _provider);
                _status = "delegated to " + _provider + ": " + compat.GazeProviderReason;
                return;
            }

            if (!RuntimeUtil.IsAliveAndActive(camera) || target == null || !target.IsValid)
            {
                EndSession("camera or female target unavailable");
                _status = "waiting for camera and female target";
                return;
            }

            string signature = BuildFeatureSignature();
            if (!_active || !String.Equals(_targetIdentity, target.Identity, StringComparison.Ordinal) ||
                _camera != camera || !String.Equals(_featureSignature, signature, StringComparison.Ordinal))
            {
                BeginSession(camera, target, signature);
            }

            if (!_active)
            {
                return;
            }

            _elapsed += deltaTime;
            float engageSeconds = Mathf.Max(0.01f, _config.EnhancementEngageSeconds.Value);
            _intensity = Mathf.MoveTowards(_intensity, 1f, deltaTime / engageSeconds);

            try
            {
                UpdateLookTargets();
                ApplyEyeAndGaze();
                _status = BuildStatus();
            }
            catch (Exception ex)
            {
                _log.LogWarning("AutoKiss visual enhancement update failed: " + ex);
                EndSession("visual enhancement exception: " + ex.GetType().Name);
                _status = "disabled after exception: " + ex.GetType().Name + ": " + ex.Message;
            }
        }

        internal VisualEnhancementState CreateState()
        {
            VisualEnhancementState state = new VisualEnhancementState();
            state.Enabled = _config.EnhancementsEnabled.Value;
            state.Active = _active;
            state.OwnedByAutoKiss = _active && (_ownsNeck || _ownsEyeLook || _ownsEyeOpenness || _ownsBlink);
            state.Provider = _provider;
            state.Status = _status;
            state.TargetIdentity = String.IsNullOrEmpty(_targetIdentity) ? "-" : _targetIdentity;
            state.Intensity = _intensity;
            state.NeckLookAvailable = _neckLookController != null;
            state.EyeLookAvailable = _eyeLookController != null;
            state.EyeOpennessOwned = _ownsEyeOpenness || _ownsBlink;
            return state;
        }

        public void Dispose()
        {
            EndSession("driver disposed");
            DestroyHelperObjects();
        }

        // Capture original values before changing any controller. Ownership flags are set only
        // after a change succeeds, which makes later restoration safe under partial compatibility.
        private void BeginSession(Camera camera, FemaleTarget target, string signature)
        {
            EndSession("rebinding visual enhancements");

            _camera = camera;
            _target = target;
            _targetIdentity = target.Identity;
            _featureSignature = signature;
            _elapsed = 0f;
            _intensity = 0f;

            ResolveLookControllers();
            ResolveEyeControllers();
            CreateLookTargets();

            _active = true;
            _status = BuildStatus();
            _log.LogInfo("AutoKiss visual enhancement session started: " + _status +
                " | target=" + _targetIdentity);
        }

        private void EndSession(string reason)
        {
            if (!_active && _neckTargetObject == null && _eyeTargetObject == null &&
                !_ownsNeck && !_ownsEyeLook && !_ownsEyeOpenness && !_ownsBlink)
            {
                if (!String.IsNullOrEmpty(reason) && reason != "kiss inactive")
                {
                    _status = reason;
                }
                return;
            }

            RestoreOwnedEyesAndGaze();
            DestroyHelperObjects();

            if (_active)
            {
                _log.LogInfo("AutoKiss visual enhancement session ended: " + reason);
            }

            _active = false;
            _elapsed = 0f;
            _intensity = 0f;
            _camera = null;
            _target = null;
            _targetIdentity = "";
            _featureSignature = "";
            _neckLookController = null;
            _eyeLookController = null;
            _originalNeckTarget = null;
            _originalEyeTarget = null;
            _eyesController = null;
            _eyebrowController = null;
            _ownsNeck = false;
            _ownsEyeLook = false;
            _ownsEyeOpenness = false;
            _ownsBlink = false;
            _status = String.IsNullOrEmpty(reason) ? "idle" : reason;
        }

        private void ResolveLookControllers()
        {
            if (_target == null || _target.ChaControl == null)
            {
                return;
            }

            object cha = _target.ChaControl;
            if (_config.EnableNeckLook.Value)
            {
                _neckLookController = ReflectionAccess.GetMemberValue(cha, "neckLookCtrl", "neckLookController");
                _originalNeckTarget = ReflectionAccess.GetMemberValue(_neckLookController, "target");
            }

            if (_config.EnableEyeLook.Value)
            {
                _eyeLookController = ReflectionAccess.GetMemberValue(cha, "eyeLookCtrl", "eyesLookCtrl", "eyeLookController");
                _originalEyeTarget = ReflectionAccess.GetMemberValue(_eyeLookController, "target");
            }
        }

        private void ResolveEyeControllers()
        {
            if (_target == null || _target.ChaControl == null || !_config.ControlEyeOpenness.Value)
            {
                return;
            }

            object cha = _target.ChaControl;
            _eyesController = ReflectionAccess.GetMemberValue(cha, "eyesCtrl", "eyeCtrl");
            _eyebrowController = ReflectionAccess.GetMemberValue(cha, "eyebrowCtrl", "eyebrowsCtrl");

            _hasOriginalEyesOpenMax = TryReadFloat(_eyesController, out _originalEyesOpenMax, "OpenMax", "openMax");
            _hasOriginalEyesOpenMin = TryReadFloat(_eyesController, out _originalEyesOpenMin, "OpenMin", "openMin");
            _hasOriginalEyebrowOpenMax = TryReadFloat(_eyebrowController, out _originalEyebrowOpenMax, "OpenMax", "openMax");
            _hasOriginalEyebrowOpenMin = TryReadFloat(_eyebrowController, out _originalEyebrowOpenMin, "OpenMin", "openMin");
        }

        private void CreateLookTargets()
        {
            if (_neckLookController != null)
            {
                _neckTargetObject = CreateHiddenObject("AutoKiss_NeckTarget");
            }

            if (_eyeLookController != null)
            {
                _eyeTargetObject = CreateHiddenObject("AutoKiss_EyeTarget");
            }
        }

        private void UpdateLookTargets()
        {
            if (_camera == null)
            {
                return;
            }

            if (_neckTargetObject != null)
            {
                Vector3 neckOffset = new Vector3(0f, _config.NeckTargetYOffset.Value,
                    _config.NeckTargetForwardOffset.Value);
                _neckTargetObject.transform.position = _camera.transform.TransformPoint(neckOffset);
                _neckTargetObject.transform.rotation = _camera.transform.rotation;
            }

            if (_eyeTargetObject != null)
            {
                float horizontal = Mathf.Max(0f, _config.EyeTargetHorizontalRange.Value);
                float vertical = Mathf.Max(0f, _config.EyeTargetVerticalRange.Value);
                Vector3 eyeOffset = new Vector3(
                    Mathf.Sin(_elapsed * 0.73f) * horizontal,
                    Mathf.Sin(_elapsed * 0.47f + 1.2f) * vertical,
                    _config.EyeTargetForwardOffset.Value);
                _eyeTargetObject.transform.position = _camera.transform.TransformPoint(eyeOffset);
                _eyeTargetObject.transform.rotation = _camera.transform.rotation;
            }
        }

        private void ApplyEyeAndGaze()
        {
            if (_target == null || _target.ChaControl == null)
            {
                return;
            }

            object cha = _target.ChaControl;
            if (_neckLookController != null && _neckTargetObject != null)
            {
                InvokeCompatible(cha, "ChangeLookNeckPtn", 1, 1f);
                if (ReflectionAccess.SetMemberValue(_neckLookController, _neckTargetObject.transform, "target"))
                {
                    _ownsNeck = true;
                }
            }

            if (_eyeLookController != null && _eyeTargetObject != null)
            {
                InvokeCompatible(cha, "ChangeLookEyesPtn", 1);
                if (ReflectionAccess.SetMemberValue(_eyeLookController, _eyeTargetObject.transform, "target"))
                {
                    _ownsEyeLook = true;
                }
            }

            if (_config.ControlEyeOpenness.Value)
            {
                float openness = Mathf.Clamp01(_config.EyeOpenness.Value);
                if (InvokeCompatible(cha, "ChangeEyesBlinkFlag", false))
                {
                    _ownsBlink = true;
                }
                bool eyeMax = InvokeCompatible(cha, "ChangeEyesOpenMax", openness);
                bool browMax = InvokeCompatible(cha, "ChangeEyebrowOpenMax", openness);
                bool eyeMin = ReflectionAccess.SetMemberValue(_eyesController, 0f, "OpenMin", "openMin");
                bool browMin = ReflectionAccess.SetMemberValue(_eyebrowController, 0f, "OpenMin", "openMin");
                _ownsEyeOpenness = _ownsEyeOpenness || eyeMax || browMax || eyeMin || browMin;
            }
        }

        // Restore only values for which this driver acquired ownership. SensibleH-owned or
        // unavailable properties are never overwritten during cleanup.
        private void RestoreOwnedEyesAndGaze()
        {
            if (_target == null || _target.ChaControl == null)
            {
                return;
            }

            object cha = _target.ChaControl;
            if (_ownsNeck && _neckLookController != null)
            {
                if (!ReflectionAccess.SetMemberValue(_neckLookController, _originalNeckTarget, "target") || _originalNeckTarget == null)
                {
                    InvokeCompatible(cha, "ChangeLookNeckPtn", 0, 1f);
                }
            }

            if (_ownsEyeLook && _eyeLookController != null)
            {
                if (!ReflectionAccess.SetMemberValue(_eyeLookController, _originalEyeTarget, "target") || _originalEyeTarget == null)
                {
                    InvokeCompatible(cha, "ChangeLookEyesPtn", 0);
                }
            }

            if (_ownsEyeOpenness)
            {
                InvokeCompatible(cha, "ChangeEyesOpenMax", _hasOriginalEyesOpenMax ? _originalEyesOpenMax : 1f);
                InvokeCompatible(cha, "ChangeEyebrowOpenMax", _hasOriginalEyebrowOpenMax ? _originalEyebrowOpenMax : 1f);
                if (_hasOriginalEyesOpenMin)
                {
                    ReflectionAccess.SetMemberValue(_eyesController, _originalEyesOpenMin, "OpenMin", "openMin");
                }
                if (_hasOriginalEyebrowOpenMin)
                {
                    ReflectionAccess.SetMemberValue(_eyebrowController, _originalEyebrowOpenMin, "OpenMin", "openMin");
                }
            }

            if (_ownsBlink)
            {
                InvokeCompatible(cha, "ChangeEyesBlinkFlag", true);
            }
        }

        private void DestroyHelperObjects()
        {
            if (_neckTargetObject != null)
            {
                UnityEngine.Object.Destroy(_neckTargetObject);
                _neckTargetObject = null;
            }
            if (_eyeTargetObject != null)
            {
                UnityEngine.Object.Destroy(_eyeTargetObject);
                _eyeTargetObject = null;
            }
        }

        private string BuildStatus()
        {
            return "active" +
                " | provider=" + _provider +
                " | neck=" + (_neckLookController == null ? "no" : "yes") +
                " | eyes=" + (_eyeLookController == null ? "no" : "yes") +
                " | opennessOwned=" + (_ownsEyeOpenness || _ownsBlink);
        }

        private string BuildFeatureSignature()
        {
            return _config.EnableNeckLook.Value + "|" +
                _config.EnableEyeLook.Value + "|" +
                _config.ControlEyeOpenness.Value + "|" +
                _config.GazeProvider.Value;
        }

        private static GameObject CreateHiddenObject(string name)
        {
            GameObject obj = new GameObject(name);
            obj.hideFlags = HideFlags.HideAndDontSave;
            return obj;
        }

        private static bool TryReadFloat(object target, out float value, params string[] names)
        {
            value = 0f;
            object raw = ReflectionAccess.GetMemberValue(target, names);
            if (raw == null)
            {
                return false;
            }

            try
            {
                value = Convert.ToSingle(raw);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool InvokeCompatible(object target, string name, params object[] arguments)
        {
            if (target == null || String.IsNullOrEmpty(name))
            {
                return false;
            }

            MethodInfo[] methods;
            try { methods = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); }
            catch { return false; }

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                if (!String.Equals(method.Name, name, StringComparison.Ordinal))
                {
                    continue;
                }

                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != arguments.Length)
                {
                    continue;
                }

                object[] converted = new object[arguments.Length];
                bool valid = true;
                for (int p = 0; p < parameters.Length; p++)
                {
                    if (!TryConvertArgument(arguments[p], parameters[p].ParameterType, out converted[p]))
                    {
                        valid = false;
                        break;
                    }
                }

                if (!valid)
                {
                    continue;
                }

                try
                {
                    method.Invoke(target, converted);
                    return true;
                }
                catch { }
            }

            return false;
        }

        private static bool TryConvertArgument(object value, Type targetType, out object converted)
        {
            converted = null;
            if (targetType == null)
            {
                return false;
            }

            if (value == null)
            {
                if (!targetType.IsValueType || Nullable.GetUnderlyingType(targetType) != null)
                {
                    converted = null;
                    return true;
                }
                return false;
            }

            Type valueType = value.GetType();
            if (targetType.IsAssignableFrom(valueType))
            {
                converted = value;
                return true;
            }

            try
            {
                if (targetType.IsEnum)
                {
                    converted = Enum.ToObject(targetType, Convert.ToInt32(value));
                    return true;
                }

                converted = Convert.ChangeType(value, targetType);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
