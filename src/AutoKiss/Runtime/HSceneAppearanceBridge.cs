// AutoKiss Flow source file: HSceneAppearanceBridge.cs
// Purpose: Applies the configured initial clothing preset to the fully created primary H-scene female.
// Notes: Clothing is applied after the actual ChaControl and its clothing-state metadata are loaded.
//        Coordinate/card data is never modified.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneAppearanceBridge : IDisposable
    {
        private const int ClothesSlotCount = 9;

        private static readonly string[] SlotNames =
        {
            "Top", "Bottom", "Bra", "Shorts", "Gloves", "Pantyhose", "Socks",
            "IndoorShoes", "OutdoorShoes"
        };

        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private object _hSceneProc;
        private bool _disposed;

        internal HSceneAppearanceBridge(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
        }

        internal bool ShouldApplyInitialAppearance
        {
            get
            {
                return !_disposed && _config.Enabled.Value &&
                    _config.OverrideInitialFemaleClothes.Value;
            }
        }

        internal void Bind(object controller)
        {
            if (_disposed)
            {
                return;
            }
            _hSceneProc = ResolveHSceneProc(controller);
        }

        internal void Invalidate()
        {
            _hSceneProc = null;
        }

        internal bool IsReady
        {
            get
            {
                object chaCtrl = ResolvePrimaryHSceneChaControl(_hSceneProc);
                if (chaCtrl == null)
                {
                    return false;
                }
                IDictionary stateTypes = ReflectionAccess.GetMemberValue(chaCtrl, "dictStateType") as IDictionary;
                return stateTypes != null;
            }
        }

        internal bool TryApplyConfiguredAppearanceAfterLoad(out string reason)
        {
            reason = "";
            if (!ShouldApplyInitialAppearance)
            {
                reason = "initial female clothing override is disabled";
                return true;
            }
            if (_hSceneProc == null)
            {
                reason = "initial female clothing is waiting for HSceneProc";
                return false;
            }
            if (!IsEligibleOneToOneScene(_hSceneProc))
            {
                reason = "initial female clothing override is limited to normal one-to-one H scenes";
                return true;
            }

            string preset = _config.InitialFemaleClothesPreset.Value ?? InitialFemaleClothesPresets.GameDefault;
            if (String.Equals(preset, InitialFemaleClothesPresets.GameDefault, StringComparison.Ordinal))
            {
                reason = "initial female clothing kept game defaults";
                return true;
            }

            object chaCtrl = ResolvePrimaryHSceneChaControl(_hSceneProc);
            if (chaCtrl == null)
            {
                reason = "initial female clothing is waiting for the created H-scene ChaControl";
                return false;
            }

            IDictionary stateTypes = ReflectionAccess.GetMemberValue(chaCtrl, "dictStateType") as IDictionary;
            if (stateTypes == null)
            {
                reason = "initial female clothing is waiting for loaded clothing-state metadata";
                return false;
            }

            MethodInfo setState = ReflectionAccess.FindMethod(chaCtrl.GetType(), "SetClothesState", 3) ??
                ReflectionAccess.FindMethod(chaCtrl.GetType(), "SetClothesState", 2);
            if (setState == null)
            {
                reason = "ChaControl.SetClothesState was not resolved";
                return false;
            }

            InitialFemaleClothesState[] requests = BuildRequestedStates(preset);
            List<string> diagnostics = _config.DebugMode.Value ? new List<string>() : null;
            int applied = 0;
            int normalized = 0;
            int skipped = 0;

            for (int slot = 0; slot < ClothesSlotCount; slot++)
            {
                InitialFemaleClothesState request = requests[slot];
                if (request == InitialFemaleClothesState.GameDefault)
                {
                    if (diagnostics != null)
                    {
                        diagnostics.Add(SlotNames[slot] + ": GameDefault");
                    }
                    continue;
                }

                int requested = (int)request;
                string available;
                int resolved = ResolveSupportedClothesState(chaCtrl, slot, requested, out available);
                if (resolved < 0)
                {
                    skipped++;
                    if (diagnostics != null)
                    {
                        diagnostics.Add(SlotNames[slot] + ": requested=" + requested +
                            " available=" + available + " skipped(no item/state)");
                    }
                    continue;
                }
                if (resolved != requested)
                {
                    normalized++;
                }

                string applyError;
                if (!TrySetClothesState(chaCtrl, setState, slot, resolved, out applyError))
                {
                    reason = "failed to apply initial female clothing at " + SlotNames[slot] +
                        ": " + applyError;
                    return false;
                }

                int observedState;
                if (!TryReadCurrentClothesState(chaCtrl, slot, out observedState) || observedState != resolved)
                {
                    reason = "initial female clothing state was not observed after SetClothesState at " +
                        SlotNames[slot] + ": requestedApplied=" + resolved +
                        ", observed=" + (observedState < 0 ? "unavailable" : observedState.ToString());
                    return false;
                }

                SyncHSceneClothesState(_hSceneProc, slot, resolved);
                applied++;
                if (diagnostics != null)
                {
                    diagnostics.Add(SlotNames[slot] + ": requested=" + requested +
                        " available=" + available + " applied=" + resolved);
                }
            }

            reason = "applied initial female clothing after H character load: preset=" + preset +
                ", appliedSlots=" + applied +
                (normalized > 0 ? (", normalizedUnsupportedStates=" + normalized) : "") +
                (skipped > 0 ? (", skippedEmptySlots=" + skipped) : "");

            if (diagnostics != null && _log != null)
            {
                _log.LogInfo("AutoKiss Flow initial clothes diagnostic:\n  " +
                    String.Join("\n  ", diagnostics.ToArray()));
            }
            return true;
        }

        private InitialFemaleClothesState[] BuildRequestedStates(string preset)
        {
            InitialFemaleClothesState uniform;
            if (String.Equals(preset, InitialFemaleClothesPresets.Dressed, StringComparison.Ordinal))
            {
                uniform = InitialFemaleClothesState.State0;
            }
            else if (String.Equals(preset, InitialFemaleClothesPresets.Half1, StringComparison.Ordinal))
            {
                uniform = InitialFemaleClothesState.State1;
            }
            else if (String.Equals(preset, InitialFemaleClothesPresets.Half2, StringComparison.Ordinal))
            {
                uniform = InitialFemaleClothesState.State2;
            }
            else if (String.Equals(preset, InitialFemaleClothesPresets.Undressed, StringComparison.Ordinal))
            {
                uniform = InitialFemaleClothesState.State3;
            }
            else if (String.Equals(preset, InitialFemaleClothesPresets.Custom, StringComparison.Ordinal))
            {
                return GetConfiguredCustomStates();
            }
            else
            {
                uniform = InitialFemaleClothesState.GameDefault;
            }

            InitialFemaleClothesState[] result = new InitialFemaleClothesState[ClothesSlotCount];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = uniform;
            }
            return result;
        }

        // Prefer the smallest supported state >= requested. If none exists, use the largest
        // supported state. Empty slots/state dictionaries return -1 and are left untouched.
        private static int ResolveSupportedClothesState(
            object chaCtrl, int slot, int requested, out string availableText)
        {
            availableText = "[]";
            IDictionary outer = ReflectionAccess.GetMemberValue(chaCtrl, "dictStateType") as IDictionary;
            if (outer == null || !outer.Contains(slot))
            {
                return -1;
            }

            IDictionary states = outer[slot] as IDictionary;
            if (states == null || states.Count == 0)
            {
                return -1;
            }

            List<int> values = new List<int>();
            foreach (DictionaryEntry entry in states)
            {
                try { values.Add(Convert.ToInt32(entry.Key)); }
                catch { }
            }
            if (values.Count == 0)
            {
                return -1;
            }
            values.Sort();
            availableText = "[" + String.Join(",", values.ConvertAll(
                delegate(int value) { return value.ToString(); }).ToArray()) + "]";

            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] >= requested)
                {
                    return values[i];
                }
            }
            return values[values.Count - 1];
        }

        private static bool TrySetClothesState(
            object chaCtrl, MethodInfo method, int slot, int state, out string error)
        {
            error = "";
            try
            {
                ParameterInfo[] parameters = method.GetParameters();
                object slotValue = ConvertForParameter(slot, parameters[0].ParameterType);
                object stateValue = ConvertForParameter(state, parameters[1].ParameterType);
                if (parameters.Length == 3)
                {
                    // false requests the exact already-normalized state rather than asking the game
                    // to search forward for another state.
                    method.Invoke(chaCtrl, new object[] { slotValue, stateValue, false });
                }
                else
                {
                    method.Invoke(chaCtrl, new object[] { slotValue, stateValue });
                }
                return true;
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                error = inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        private static bool TryReadCurrentClothesState(object chaCtrl, int slot, out int state)
        {
            state = -1;
            object fileStatus = ReflectionAccess.GetMemberValue(chaCtrl, "fileStatus", "status");
            IList states = ReflectionAccess.GetMemberValue(fileStatus, "clothesState", "clothingState") as IList;
            if (states == null || slot < 0 || slot >= states.Count)
            {
                return false;
            }
            try
            {
                state = Convert.ToInt32(states[slot]);
                return true;
            }
            catch
            {
                state = -1;
                return false;
            }
        }

        private static object ConvertForParameter(int value, Type type)
        {
            if (type == typeof(byte)) return (byte)value;
            if (type == typeof(sbyte)) return (sbyte)value;
            if (type == typeof(short)) return (short)value;
            if (type == typeof(ushort)) return (ushort)value;
            if (type == typeof(int)) return value;
            if (type.IsEnum) return Enum.ToObject(type, value);
            return Convert.ChangeType(value, type);
        }

        private static void SyncHSceneClothesState(object hSceneProc, int slot, int state)
        {
            IList outer = ReflectionAccess.GetMemberValue(hSceneProc, "clothStates", "clothesStates") as IList;
            IList primary = SafeGet(outer, 0) as IList;
            if (primary == null || slot < 0 || slot >= primary.Count)
            {
                return;
            }
            try
            {
                object current = primary[slot];
                if (current is byte)
                {
                    primary[slot] = (byte)state;
                }
                else if (current is sbyte)
                {
                    primary[slot] = (sbyte)state;
                }
                else
                {
                    primary[slot] = state;
                }
            }
            catch { }
        }

        private InitialFemaleClothesState[] GetConfiguredCustomStates()
        {
            return new[]
            {
                _config.CustomInitialFemaleTopState.Value,
                _config.CustomInitialFemaleBottomState.Value,
                _config.CustomInitialFemaleBraState.Value,
                _config.CustomInitialFemaleShortsState.Value,
                _config.CustomInitialFemaleGlovesState.Value,
                _config.CustomInitialFemalePantyhoseState.Value,
                _config.CustomInitialFemaleSocksState.Value,
                _config.CustomInitialFemaleIndoorShoesState.Value,
                _config.CustomInitialFemaleOutdoorShoesState.Value
            };
        }

        private static object ResolvePrimaryHSceneChaControl(object hSceneProc)
        {
            IList females = ReflectionAccess.GetMemberValue(hSceneProc, "lstFemale", "females") as IList;
            return SafeGet(females, 0);
        }

        private static bool IsEligibleOneToOneScene(object hSceneProc)
        {
            IList categories = ReflectionAccess.GetMemberValue(hSceneProc, "categorys", "categories") as IList;
            if (ContainsSpecialCategory(categories))
            {
                return false;
            }
            IList females = ReflectionAccess.GetMemberValue(hSceneProc, "lstFemale", "females") as IList;
            return females != null && females.Count == 1;
        }

        private static bool ContainsSpecialCategory(IList categories)
        {
            if (categories == null)
            {
                return false;
            }
            for (int i = 0; i < categories.Count; i++)
            {
                object raw = SafeGet(categories, i);
                try
                {
                    if (raw != null && Convert.ToInt32(raw) >= 1000)
                    {
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static object ResolveHSceneProc(object controller)
        {
            if (controller != null && String.Equals(controller.GetType().Name, "HSceneProc", StringComparison.Ordinal))
            {
                return controller;
            }

            Type type = ReflectionAccess.FindLoadedType("HSceneProc");
            if (type == null)
            {
                return null;
            }
            try
            {
                UnityEngine.Object[] candidates = Resources.FindObjectsOfTypeAll(type);
                for (int i = 0; i < candidates.Length; i++)
                {
                    MonoBehaviour behaviour = candidates[i] as MonoBehaviour;
                    if (RuntimeUtil.IsAliveAndActive(behaviour))
                    {
                        return behaviour;
                    }
                }
            }
            catch { }
            return null;
        }

        private static object SafeGet(IList list, int index)
        {
            if (list == null || index < 0 || index >= list.Count)
            {
                return null;
            }
            try { return list[index]; }
            catch { return null; }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _hSceneProc = null;
        }
    }
}
