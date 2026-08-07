// AutoKiss source file: CompatibilityManager.cs
// Purpose: Detects optional plugins at runtime and resolves which component owns kiss execution and gaze control.
// Notes: Optional integrations are discovered through reflection so they are never required at compile time.

using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Detects operational external plugins and resolves kiss-engine and gaze ownership.
    internal sealed class CompatibilityManager
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private CompatibilityState _state = new CompatibilityState();
        private float _scanTimer;
        private string _lastSignature = "";
        private Type[] _cyuNoVrTypes = new Type[0];
        private bool _cyuNoVrTypesResolved;

        internal CompatibilityManager(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            Refresh(false);
        }

        internal CompatibilityState State
        {
            get { return _state.Clone(); }
        }

        internal int Revision
        {
            get { return _state.Revision; }
        }



        internal object FindSensibleHKissInstance()
        {
            if (!_state.SensibleHOperational || !_state.SensibleHKissAvailable)
            {
                return null;
            }

            Type kissType = ReflectionAccess.FindLoadedType("KK_SensibleH.Caress.Kiss");
            return ReflectionAccess.GetStaticMemberValue(kissType, "Instance");
        }

        internal void Tick(float deltaTime, bool isVrScene)
        {
            _scanTimer -= Mathf.Max(0f, deltaTime);
            if (_scanTimer <= 0f)
            {
                _scanTimer = Mathf.Max(0.25f, _config.CompatibilityScanSeconds.Value);
                Refresh(isVrScene);
            }
        }

        internal void Refresh(bool isVrScene)
        {
            CompatibilityState next = new CompatibilityState();
            DetectSensibleH(next, isVrScene);
            DetectCyuNoVR(next);
            ResolveProviders(next);
            next.Warning = BuildWarning(next);

            string signature = BuildSignature(next);
            if (!String.Equals(signature, _lastSignature, StringComparison.Ordinal))
            {
                next.Revision = _state.Revision + 1;
                _lastSignature = signature;
                _log.LogInfo("AutoKiss compatibility state: " +
                    "SensibleH=" + next.SensibleHState +
                    " | kissEngineProvider=" + next.KissEngineProvider +
                    " | gazeProvider=" + next.GazeProvider +
                    " | CyuNoVR=" + next.CyuNoVRState +
                    " | warning=" + next.Warning);
            }
            else
            {
                next.Revision = _state.Revision;
            }

            _state = next;
        }

        // SensibleH installation alone is insufficient. Operational state depends on its mode,
        // current VR context, and the availability of its kiss and EyeNeck runtime components.
        private void DetectSensibleH(CompatibilityState result, bool isVrScene)
        {
            Type sensibleType = ReflectionAccess.FindLoadedType("KK_SensibleH.SensibleH");
            Type controllerType = ReflectionAccess.FindLoadedType("KK_SensibleH.SensibleHController");
            Type kissType = ReflectionAccess.FindLoadedType("KK_SensibleH.Caress.Kiss");

            result.SensibleHInstalled = sensibleType != null || controllerType != null || kissType != null;
            if (!result.SensibleHInstalled)
            {
                return;
            }

            bool operational;
            object exactOperational = ReflectionAccess.GetStaticMemberValue(controllerType, "IsEnabled");
            if (exactOperational is bool)
            {
                operational = (bool)exactOperational;
                result.SensibleHState = operational ? "operational (controller IsEnabled)" : "installed but inactive (controller IsEnabled=false)";
            }
            else
            {
                object enabledEntry = ReflectionAccess.GetStaticMemberValue(sensibleType, "ConfigEnabled");
                object enabledValue = ReflectionAccess.GetMemberValue(enabledEntry, "Value");
                string stateName = ReflectionAccess.NameOf(enabledValue);
                string lower = stateName.ToLowerInvariant();
                if (lower == "enable" || lower == "enabled")
                {
                    operational = true;
                }
                else if (lower == "vronly" || lower == "vr_only")
                {
                    operational = isVrScene;
                }
                else
                {
                    operational = false;
                }

                result.SensibleHState = "installed; Enable=" + stateName +
                    (operational ? " (operational)" : " (inactive here)");
            }

            result.SensibleHOperational = operational;

            object kissInstance = ReflectionAccess.GetStaticMemberValue(kissType, "Instance");
            result.SensibleHKissAvailable = kissInstance != null &&
                ReflectionAccess.FindMethod(kissInstance.GetType(), "Cyu", 1) != null;

            object eyeNeckEntry = ReflectionAccess.GetStaticMemberValue(sensibleType, "EyeNeckControl");
            object eyeNeckValue = ReflectionAccess.GetMemberValue(eyeNeckEntry, "Value");
            result.SensibleHEyeNeckEnabled = eyeNeckValue is bool && (bool)eyeNeckValue;

            object frenchEntry = ReflectionAccess.GetStaticMemberValue(sensibleType, "FrenchKiss");
            object frenchValue = ReflectionAccess.GetMemberValue(frenchEntry, "Value");
            result.SensibleHFrenchKissState = frenchValue == null ? "unknown" : ReflectionAccess.NameOf(frenchValue);
        }

        // CyuNoVR is diagnostic-only in AutoKiss. Reading its Enabled value lets the overlay
        // distinguish an installed-but-disabled plugin from an active external tongue controller.
        private void DetectCyuNoVR(CompatibilityState result)
        {
            Type loaderType = ReflectionAccess.FindLoadedType("Bero.CyuNoVR.CyuLoaderNoVR");
            Type cyuType = ReflectionAccess.FindLoadedType("Bero.CyuNoVR.Cyu");
            result.CyuNoVRInstalled = loaderType != null || cyuType != null;
            if (!result.CyuNoVRInstalled)
            {
                return;
            }

            EnsureCyuNoVrTypes(loaderType, cyuType);

            bool enabled;
            if (TryReadNamedBool(loaderType, "Enabled", out enabled) ||
                TryReadNamedBool(cyuType, "Enabled", out enabled) ||
                TryReadConfigBoolFromTypes(_cyuNoVrTypes, "Settings", "Enabled", out enabled))
            {
                result.CyuNoVREnabledKnown = true;
                result.CyuNoVREnabled = enabled;
                result.CyuNoVRState = enabled ? "installed and enabled" : "installed but disabled";
            }
            else
            {
                result.CyuNoVREnabledKnown = false;
                result.CyuNoVREnabled = false;
                result.CyuNoVRState = "installed; Enabled state unresolved";
            }
        }

        // Resolve kiss and gaze independently. AutoKiss always keeps proximity and finish-policy
        // ownership even when an optional component performs the final game-side kiss action.
        private void ResolveProviders(CompatibilityState result)
        {
            // Auto preference keeps the built-in engine primary so the plugin is self-contained and
            // its finish/position-change policies stay deterministic across installations.
            if (_config.KissEngineProvider.Value == KissEngineProviderPreference.SensibleH)
            {
                if (result.SensibleHOperational && result.SensibleHKissAvailable)
                {
                    result.KissEngineProvider = EffectiveKissEngineProvider.SensibleH;
                    result.KissEngineProviderReason = "explicit SensibleH engine";
                }
                else
                {
                    result.KissEngineProvider = EffectiveKissEngineProvider.AutoKiss;
                    result.KissEngineProviderReason = "SensibleH requested but unavailable; AutoKiss fallback";
                }
            }
            else if (_config.KissEngineProvider.Value == KissEngineProviderPreference.Auto)
            {
                result.KissEngineProvider = EffectiveKissEngineProvider.AutoKiss;
                result.AllowSensibleHFallback = result.SensibleHOperational && result.SensibleHKissAvailable;
                result.KissEngineProviderReason = result.AllowSensibleHFallback
                    ? "Auto selected AutoKiss with SensibleH fallback available"
                    : "Auto selected AutoKiss";
            }
            else
            {
                result.KissEngineProvider = EffectiveKissEngineProvider.AutoKiss;
                result.KissEngineProviderReason = "explicit AutoKiss engine";
            }

            // Gaze ownership differs from kiss-engine ownership: yielding to SensibleH
            // in Auto mode avoids two plugins writing the same neck and eye state.
            if (_config.GazeProvider.Value == GazeProviderPreference.SensibleH)
            {
                if (result.SensibleHOperational && result.SensibleHEyeNeckEnabled)
                {
                    result.GazeProvider = EffectiveGazeProvider.SensibleH;
                    result.GazeProviderReason = "explicit SensibleH eye/neck provider";
                }
                else
                {
                    result.GazeProvider = EffectiveGazeProvider.AutoKiss;
                    result.GazeProviderReason = "SensibleH gaze requested but unavailable; AutoKiss fallback";
                }
            }
            else if (_config.GazeProvider.Value == GazeProviderPreference.AutoKiss)
            {
                result.GazeProvider = EffectiveGazeProvider.AutoKiss;
                result.GazeProviderReason = "explicit AutoKiss gaze";
            }
            else if (result.SensibleHOperational && result.SensibleHEyeNeckEnabled)
            {
                result.GazeProvider = EffectiveGazeProvider.SensibleH;
                result.GazeProviderReason = "Auto yielded eye/neck ownership to SensibleH";
            }
            else
            {
                result.GazeProvider = EffectiveGazeProvider.AutoKiss;
                result.GazeProviderReason = "Auto selected AutoKiss gaze";
            }
        }

        // Warnings are informational and never mutate another plugin's configuration or patches.
        private string BuildWarning(CompatibilityState result)
        {
            string warning = "none";

            if (_config.KissEngineProvider.Value == KissEngineProviderPreference.SensibleH &&
                (!result.SensibleHOperational || !result.SensibleHKissAvailable))
            {
                warning = AppendWarning(warning, "SensibleH kiss engine was requested but is not operational");
            }

            if (_config.GazeProvider.Value == GazeProviderPreference.SensibleH &&
                (!result.SensibleHOperational || !result.SensibleHEyeNeckEnabled))
            {
                warning = AppendWarning(warning, "SensibleH gaze provider was requested but is not operational with EyeNeck control enabled");
            }

            if (_config.GazeProvider.Value == GazeProviderPreference.AutoKiss &&
                result.SensibleHOperational && result.SensibleHEyeNeckEnabled)
            {
                warning = AppendWarning(warning, "AutoKiss and SensibleH are both configured to control eyes/neck");
            }

            if (result.CyuNoVRInstalled && !result.CyuNoVREnabledKnown)
            {
                warning = AppendWarning(warning, "CyuNoVR is installed but its Enabled setting could not be read");
            }

            bool sensibleFrenchEnabled = result.SensibleHOperational &&
                !String.Equals(result.SensibleHFrenchKissState, "Disabled", StringComparison.OrdinalIgnoreCase) &&
                !String.Equals(result.SensibleHFrenchKissState, "Disable", StringComparison.OrdinalIgnoreCase);
            if (result.CyuNoVREnabledKnown && result.CyuNoVREnabled && sensibleFrenchEnabled)
            {
                warning = AppendWarning(warning,
                    "CyuNoVR and SensibleH tongue/FrenchKiss features may conflict; AutoKiss does not mediate conflicts between external plugins");
            }

            return warning;
        }

        private static string AppendWarning(string existing, string value)
        {
            return String.IsNullOrEmpty(existing) || existing == "none" ? value : existing + " | " + value;
        }

        private static string BuildSignature(CompatibilityState value)
        {
            return value.SensibleHInstalled + "|" + value.SensibleHOperational + "|" +
                value.SensibleHKissAvailable + "|" + value.SensibleHEyeNeckEnabled + "|" +
                value.SensibleHFrenchKissState + "|" + value.CyuNoVRInstalled + "|" +
                value.CyuNoVREnabledKnown + "|" + value.CyuNoVREnabled + "|" +
                value.KissEngineProvider + "|" + value.AllowSensibleHFallback + "|" + value.GazeProvider + "|" + value.Warning;
        }

        private static bool TryReadNamedBool(Type type, string name, out bool value)
        {
            value = false;
            if (type == null)
            {
                return false;
            }

            object raw = ReflectionAccess.GetStaticMemberValue(type, name);
            if (raw is bool)
            {
                value = (bool)raw;
                return true;
            }

            object entryValue = ReflectionAccess.GetMemberValue(raw, "Value");
            if (entryValue is bool)
            {
                value = (bool)entryValue;
                return true;
            }

            return false;
        }

        private void EnsureCyuNoVrTypes(Type loaderType, Type cyuType)
        {
            if (_cyuNoVrTypesResolved)
            {
                return;
            }

            _cyuNoVrTypesResolved = true;
            ArrayList candidates = new ArrayList();
            AddUniqueType(candidates, loaderType);
            AddUniqueType(candidates, cyuType);

            Assembly[] assemblies;
            try { assemblies = AppDomain.CurrentDomain.GetAssemblies(); }
            catch { assemblies = new Assembly[0]; }

            for (int a = 0; a < assemblies.Length; a++)
            {
                string assemblyName;
                try { assemblyName = assemblies[a].GetName().Name; }
                catch { assemblyName = ""; }
                if (String.IsNullOrEmpty(assemblyName) ||
                    assemblyName.IndexOf("CyuNoVR", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                Type[] types;
                try { types = assemblies[a].GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types; }
                catch { continue; }

                if (types == null)
                {
                    continue;
                }

                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type != null && !String.IsNullOrEmpty(type.Namespace) &&
                        type.Namespace.StartsWith("Bero.CyuNoVR", StringComparison.Ordinal))
                    {
                        AddUniqueType(candidates, type);
                    }
                }
            }

            _cyuNoVrTypes = (Type[])candidates.ToArray(typeof(Type));
        }

        private static void AddUniqueType(ArrayList values, Type type)
        {
            if (type != null && !values.Contains(type))
            {
                values.Add(type);
            }
        }

        private static bool TryReadConfigBoolFromTypes(Type[] types, string expectedSection, string expectedKey, out bool value)
        {
            value = false;
            if (types == null)
            {
                return false;
            }

            for (int t = 0; t < types.Length; t++)
            {
                Type type = types[t];
                if (type == null)
                {
                    continue;
                }

                if (TryReadConfigBoolFromMembers(type, null, true, expectedSection, expectedKey, out value))
                {
                    return true;
                }

                object instance = FindUnityObject(type);
                if (instance != null && TryReadConfigBoolFromMembers(type, instance, false, expectedSection, expectedKey, out value))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryReadConfigBoolFromMembers(Type type, object instance, bool isStatic, string expectedSection, string expectedKey, out bool value)
        {
            value = false;
            BindingFlags flags = (isStatic ? BindingFlags.Static : BindingFlags.Instance) |
                BindingFlags.Public | BindingFlags.NonPublic;

            FieldInfo[] fields;
            try { fields = type.GetFields(flags); }
            catch { fields = new FieldInfo[0]; }
            for (int i = 0; i < fields.Length; i++)
            {
                object candidate;
                try { candidate = fields[i].GetValue(instance); }
                catch { continue; }
                if (TryReadConfigEntryBool(candidate, expectedSection, expectedKey, out value))
                {
                    return true;
                }
            }

            PropertyInfo[] properties;
            try { properties = type.GetProperties(flags); }
            catch { properties = new PropertyInfo[0]; }
            for (int i = 0; i < properties.Length; i++)
            {
                if (properties[i].GetIndexParameters().Length != 0)
                {
                    continue;
                }
                object candidate;
                try { candidate = properties[i].GetValue(instance, null); }
                catch { continue; }
                if (TryReadConfigEntryBool(candidate, expectedSection, expectedKey, out value))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryReadConfigEntryBool(object candidate, string expectedSection, string expectedKey, out bool value)
        {
            value = false;
            if (candidate == null)
            {
                return false;
            }

            object definition = ReflectionAccess.GetMemberValue(candidate, "Definition");
            string section = Convert.ToString(ReflectionAccess.GetMemberValue(definition, "Section"));
            string key = Convert.ToString(ReflectionAccess.GetMemberValue(definition, "Key"));
            if (!String.Equals(section, expectedSection, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals(key, expectedKey, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            object raw = ReflectionAccess.GetMemberValue(candidate, "Value");
            if (raw is bool)
            {
                value = (bool)raw;
                return true;
            }

            bool parsed;
            if (Boolean.TryParse(Convert.ToString(raw), out parsed))
            {
                value = parsed;
                return true;
            }

            return false;
        }

        private static object FindUnityObject(Type type)
        {
            if (type == null || !typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                return null;
            }

            try
            {
                UnityEngine.Object[] objects = Resources.FindObjectsOfTypeAll(type);
                return objects == null || objects.Length == 0 ? null : objects[0];
            }
            catch
            {
                return null;
            }
        }
    }
}
