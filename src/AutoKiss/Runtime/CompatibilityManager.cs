// AutoKiss source file: CompatibilityManager.cs
// Purpose: Reads optional-plugin state for diagnostics only.
// Notes: Optional diagnostics are discovered through reflection so they are never required at compile time.

using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    // Reads external-plugin state without controlling either plugin.
    internal sealed class CompatibilityManager
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private CompatibilityState _state = new CompatibilityState();
        private float _scanTimer;
        private string _lastSignature = "";
        private Type[] _cyuNoVrTypes = new Type[0];
        private bool _cyuNoVrTypesResolved;
        private Type _cyuNoVrLoaderType;
        private Type _cyuNoVrType;
        private object _cyuNoVrEnabledEntry;
        private bool _cyuNoVrConfigSearchCompleted;

        internal CompatibilityManager(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
        }

        internal CompatibilityState State
        {
            // Publish the current diagnostic snapshot without allocating a clone.
            get { return _state; }
        }

        internal void Tick(float deltaTime)
        {
            _scanTimer -= Mathf.Max(0f, deltaTime);
            if (_scanTimer <= 0f)
            {
                _scanTimer = Mathf.Max(0.25f, _config.CompatibilityScanSeconds.Value);
                Refresh();
            }
        }

        private void Refresh()
        {
            ResolveOptionalTypes();
            CompatibilityState next = new CompatibilityState();
            DetectCyuNoVR(next);
            next.Warning = BuildWarning(next);

            string signature = BuildSignature(next);
            if (!String.Equals(signature, _lastSignature, StringComparison.Ordinal))
            {
                _lastSignature = signature;
                _log.LogInfo("AutoKiss compatibility state: CyuNoVR=" + next.CyuNoVRState);
            }
            if (next.Warning != "none" && !String.Equals(next.Warning, _state.Warning, StringComparison.Ordinal))
            {
                _log.LogWarning(next.Warning);
            }

            _state = next;
        }

        // CyuNoVR is diagnostic-only in AutoKiss. Its ConfigEntry discovery can require scanning
        // plugin fields/properties and Unity objects, so perform that discovery once and retain the
        // ConfigEntry object for cheap Value reads on later compatibility polls.
        private void DetectCyuNoVR(CompatibilityState result)
        {
            Type loaderType = _cyuNoVrLoaderType;
            Type cyuType = _cyuNoVrType;
            result.CyuNoVRInstalled = loaderType != null || cyuType != null;
            if (!result.CyuNoVRInstalled)
            {
                return;
            }

            bool enabled;
            if (TryReadNamedBool(loaderType, "Enabled", out enabled) ||
                TryReadNamedBool(cyuType, "Enabled", out enabled))
            {
                SetCyuNoVrState(result, enabled);
                return;
            }

            if (_cyuNoVrEnabledEntry != null &&
                TryReadConfigEntryBool(_cyuNoVrEnabledEntry, "Settings", "Enabled", out enabled))
            {
                SetCyuNoVrState(result, enabled);
                return;
            }

            if (!_cyuNoVrConfigSearchCompleted)
            {
                EnsureCyuNoVrTypes(loaderType, cyuType);
                object matchedEntry;
                if (TryReadConfigBoolFromTypes(
                    _cyuNoVrTypes, "Settings", "Enabled", out enabled, out matchedEntry))
                {
                    _cyuNoVrEnabledEntry = matchedEntry;
                    _cyuNoVrConfigSearchCompleted = true;
                    SetCyuNoVrState(result, enabled);
                    return;
                }
                _cyuNoVrConfigSearchCompleted = true;
            }

            result.CyuNoVREnabledKnown = false;
            result.CyuNoVRState = "installed; Enabled state unresolved";
        }

        private static void SetCyuNoVrState(CompatibilityState result, bool enabled)
        {
            result.CyuNoVREnabledKnown = true;
            result.CyuNoVRState = enabled ? "installed and enabled" : "installed but disabled";
        }

        // Positive type results are retained by this manager; ReflectionAccess also negative-caches
        // missing types until an AssemblyLoad event, so absent optional plugins no longer trigger
        // repeated walks of every loaded assembly.
        private void ResolveOptionalTypes()
        {
            if (_cyuNoVrLoaderType == null)
            {
                _cyuNoVrLoaderType = ReflectionAccess.FindLoadedType("Bero.CyuNoVR.CyuLoaderNoVR");
            }
            if (_cyuNoVrType == null)
            {
                _cyuNoVrType = ReflectionAccess.FindLoadedType("Bero.CyuNoVR.Cyu");
            }
        }

        // Warnings never change either plugin's settings or runtime state.
        private static string BuildWarning(CompatibilityState result)
        {
            if (result.CyuNoVRInstalled && !result.CyuNoVREnabledKnown)
            {
                return "CyuNoVR is installed but its Enabled setting could not be read";
            }
            return "none";
        }

        private static string BuildSignature(CompatibilityState value)
        {
            return value.CyuNoVRState + "|" + value.Warning;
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

        private static bool TryReadConfigBoolFromTypes(
            Type[] types,
            string expectedSection,
            string expectedKey,
            out bool value,
            out object matchedEntry)
        {
            value = false;
            matchedEntry = null;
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

                if (TryReadConfigBoolFromMembers(
                    type, null, true, expectedSection, expectedKey, out value, out matchedEntry))
                {
                    return true;
                }

                object instance = FindUnityObject(type);
                if (instance != null && TryReadConfigBoolFromMembers(
                    type, instance, false, expectedSection, expectedKey, out value, out matchedEntry))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryReadConfigBoolFromMembers(
            Type type,
            object instance,
            bool isStatic,
            string expectedSection,
            string expectedKey,
            out bool value,
            out object matchedEntry)
        {
            value = false;
            matchedEntry = null;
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
                    matchedEntry = candidate;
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
                    matchedEntry = candidate;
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
