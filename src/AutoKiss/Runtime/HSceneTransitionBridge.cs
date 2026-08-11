// AutoKiss source file: HSceneTransitionBridge.cs
// Purpose: Resolves safe Sonyu animation candidates and asks the vanilla H-scene controller to change to them.
// Notes: Reflection is cached per HSceneProc. No per-frame scene-wide scans are performed.

using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneTransitionBridge : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;
        private readonly Harmony _harmony;

        private object _hSceneProc;
        private object _hFlag;
        private IList _femaleList;
        private IList _categories;
        private IList _useAnimationLists;
        private MethodInfo _changeAnimatorMethod;
        private MethodInfo _loadAnimationListInfoMethod;
        private string _boundIdentity = "-";
        private string _patchStatus = "unresolved";
        private bool _disposed;

        internal HSceneTransitionBridge(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
            _harmony = new Harmony(Plugin.PluginGuid + ".hsceneflow");
            HSceneFlowPatchGate.Observer = this;
            TryPatchInitialSelection();
        }

        internal string Status
        {
            get { return _boundIdentity + "; startPatch=" + _patchStatus; }
        }

        internal string ModeName
        {
            get
            {
                object mode = ReflectionAccess.GetMemberValue(_hFlag, "mode");
                return ReflectionAccess.NameOf(mode);
            }
        }

        internal bool IsSonyuMode
        {
            get { return ContainsModeName(ModeName, "sonyu"); }
        }

        internal bool IsAibuMode
        {
            get { return ContainsModeName(ModeName, "aibu"); }
        }

        internal bool IsPreferredSonyuPosition
        {
            get
            {
                RefreshCachedMembers();
                if (_hSceneProc == null || _hFlag == null || !IsSonyuMode)
                {
                    return false;
                }

                object target = ResolveSonyuTarget(_hSceneProc, true, true);
                object current = ReflectionAccess.GetMemberValue(
                    _hFlag, "nowAnimationInfo", "currentAnimationInfo");
                if (target == null || current == null)
                {
                    return false;
                }
                if (ReferenceEquals(target, current))
                {
                    return true;
                }

                int targetId = ReadInt(target, "id");
                int currentId = ReadInt(current, "id");
                return targetId >= 0 && targetId == currentId;
            }
        }

        internal bool IsStandardOneToOneContext
        {
            get
            {
                RefreshCachedMembers();
                return _hSceneProc != null && _femaleList != null && _femaleList.Count == 1 &&
                    !ContainsSpecialCategory(_categories) && ResolveSonyuList() != null;
            }
        }

        internal void Bind(object controller)
        {
            if (_disposed)
            {
                return;
            }

            object resolved = ResolveHSceneProc(controller);
            if (ReferenceEquals(resolved, _hSceneProc) && _hSceneProc != null)
            {
                RefreshCachedMembers();
                return;
            }

            _hSceneProc = resolved;
            _hFlag = null;
            _femaleList = null;
            _categories = null;
            _useAnimationLists = null;
            _changeAnimatorMethod = null;
            _boundIdentity = BuildIdentity(_hSceneProc);
            RefreshCachedMembers();

            if (_hSceneProc != null)
            {
                // Capture once when a new HSceneProc becomes available. This seeds/persists the
                // position catalog even when H-scene flow automation itself is disabled.
                SonyuPositionCatalog.CaptureFromHSceneProc(_hSceneProc);
                _log.LogInfo("AutoKiss H-scene transition bridge bound: " + Status);
            }
        }

        internal void Invalidate()
        {
            _hSceneProc = null;
            _hFlag = null;
            _femaleList = null;
            _categories = null;
            _useAnimationLists = null;
            _changeAnimatorMethod = null;
            _boundIdentity = "-";
            SonyuPositionCatalog.ClearCurrentAvailability();
        }

        // Initial normal H startup calls LoadAnimationListInfo(-1, -1). KK exposes a direct
        // appointAction for its Sonyu ID 4. KKS uses a different animation-data model and its
        // numeric IDs are not assumed to match KK, so KKS always applies the selected target after
        // H initialization through the normal animation-change path.
        internal bool TryOverrideInitialAppointAction(
            object instance,
            int category,
            int appointAction,
            out int replacement)
        {
            replacement = appointAction;
            if (_disposed || !_config.Enabled.Value || !_config.StartHSceneInSonyu.Value || instance == null ||
                category != -1 || appointAction != -1)
            {
                return false;
            }

            if (!String.Equals(instance.GetType().Name, "HSceneProc", StringComparison.Ordinal))
            {
                return false;
            }

            IList females = ReflectionAccess.GetMemberValue(instance, "lstFemale", "females") as IList;
            IList categories = ReflectionAccess.GetMemberValue(instance, "categorys", "categories") as IList;
            if (females == null || females.Count != 1 || ContainsSpecialCategory(categories))
            {
                return false;
            }

#if KKS
            return false;
#else
            object target = ResolveSonyuTarget(instance, true, false);
            if (target == null || ReadInt(target, "id") != 4)
            {
                return false;
            }

            replacement = 4;
            return true;
#endif
        }

        internal bool CanTransitionToSonyu(out string reason)
        {
            reason = "";
            RefreshCachedMembers();
            if (_hSceneProc == null || _hFlag == null)
            {
                reason = "HSceneProc/HFlag not resolved";
                return false;
            }
            if (_femaleList == null || _femaleList.Count != 1 || ContainsSpecialCategory(_categories))
            {
                reason = "Sonyu automation is limited to normal one-to-one H scenes";
                return false;
            }
            if (ResolveSonyuTarget(_hSceneProc, true, true) == null)
            {
                reason = "no usable Sonyu animation is available in the current H context";
                return false;
            }
            return true;
        }

        // Queue the same animation-selection state consumed by HSceneProc.Update. This keeps the
        // actual ChangeAnimator call inside the game's normal update path; direct reflection invoke
        // is retained only as a fail-soft fallback for variants that do not expose those fields.
        internal bool TryTransitionToSonyu(out string reason)
        {
            reason = "";
            RefreshCachedMembers();
            if (!CanTransitionToSonyu(out reason))
            {
                return false;
            }

            object preferredTarget = ResolveSonyuTarget(_hSceneProc, true, false);
            object target = ResolveSonyuTarget(_hSceneProc, true, true);
            if (target == null)
            {
                reason = "Sonyu target resolution failed";
                return false;
            }

            bool fallbackUsed = preferredTarget == null &&
                _config.SonyuPositionFallback.Value == SonyuPositionFallback.FirstAvailableSonyu;
            string label = DescribeAnimation(target);
            string fallbackPrefix = fallbackUsed
                ? ("preferred " + SonyuPositionCatalog.Describe(_config.SonyuTargetPosition.Value, _log) +
                    " is unavailable at the current H point; fallback selected ")
                : "";
            object click = ReflectionAccess.GetMemberValue(_hFlag, "click");
            Type clickType = click == null ? ReflectionAccess.GetMemberType(_hFlag.GetType(), "click") : click.GetType();
            object actionChange = ReflectionAccess.FindEnumValue(clickType, "actionChange", "action_change");
            if (actionChange != null)
            {
                ReflectionAccess.SetMemberValue(_hFlag, actionChange, "click");
            }

            bool selected = ReflectionAccess.SetMemberValue(
                _hFlag, target, "selectAnimationListInfo", "selectAnimationInfo");
            if (selected)
            {
                ReflectionAccess.SetMemberValue(_hFlag, false, "voiceWait");
                reason = fallbackPrefix + "queued vanilla Sonyu position change: " + label;
                _log.LogInfo("AutoKiss " + reason);
                return true;
            }

            if (_changeAnimatorMethod == null)
            {
                reason = "HSceneProc.ChangeAnimator not resolved";
                return false;
            }

            try
            {
                _changeAnimatorMethod.Invoke(_hSceneProc, new object[] { target, false });
                reason = fallbackPrefix + "invoked vanilla Sonyu position change: " + label;
                _log.LogInfo("AutoKiss " + reason);
                return true;
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                reason = "Sonyu transition failed: " + inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            catch (Exception ex)
            {
                reason = "Sonyu transition failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        internal string DescribePreferredSonyuTarget()
        {
            object target = ResolveSonyuTarget(_hSceneProc, true, true);
            return target == null ? "unresolved" : DescribeAnimation(target);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (ReferenceEquals(HSceneFlowPatchGate.Observer, this))
            {
                HSceneFlowPatchGate.Observer = null;
            }
            try { _harmony.UnpatchSelf(); }
            catch { }
            Invalidate();
        }

        private void TryPatchInitialSelection()
        {
            try
            {
                Type type = ReflectionAccess.FindLoadedType("HSceneProc");
                if (type == null)
                {
                    _patchStatus = "HSceneProc type unresolved";
                    return;
                }

                _loadAnimationListInfoMethod = ReflectionAccess.FindMethod(type, "LoadAnimationListInfo", 2);
                if (_loadAnimationListInfoMethod == null)
                {
                    _patchStatus = "LoadAnimationListInfo unresolved";
                    return;
                }

                HarmonyMethod prefix = new HarmonyMethod(
                    typeof(HSceneFlowPatchGate), "LoadAnimationListInfoPrefix");
                HarmonyPatchCompat.Patch(
                    _harmony, _loadAnimationListInfoMethod, prefix, null, null, null, null);
                _patchStatus = "ready";
            }
            catch (Exception ex)
            {
                _patchStatus = "patch failed: " + ex.GetType().Name;
                _log.LogWarning("AutoKiss H-scene initial Sonyu patch failed: " + ex);
            }
        }

        private void RefreshCachedMembers()
        {
            if (_hSceneProc == null)
            {
                return;
            }

            _hFlag = ReflectionAccess.GetMemberValue(_hSceneProc, "flags", "flag", "hFlag");
            _femaleList = ReflectionAccess.GetMemberValue(_hSceneProc, "lstFemale", "females") as IList;
            _categories = ReflectionAccess.GetMemberValue(_hSceneProc, "categorys", "categories") as IList;
            _useAnimationLists = ReflectionAccess.GetMemberValue(
                _hSceneProc, "lstUseAnimInfo", "useAnimationLists") as IList;
            if (_changeAnimatorMethod == null)
            {
                _changeAnimatorMethod = ReflectionAccess.FindMethod(
                    _hSceneProc.GetType(), "ChangeAnimator", 2);
            }
        }

        private IList ResolveSonyuList()
        {
            if (_useAnimationLists == null || _useAnimationLists.Count <= 2)
            {
                return null;
            }
            try { return _useAnimationLists[2] as IList; }
            catch { return null; }
        }

        private object ResolveSonyuTarget(
            object hSceneProc,
            bool respectTargetPreference,
            bool allowConfiguredFallback)
        {
            if (hSceneProc == null)
            {
                return null;
            }

            // This path runs only when a flow target is actually being resolved. It supplements
            // the lazily loaded global catalog without adding per-frame H-scene list traversal.
            SonyuPositionCatalog.CaptureFromHSceneProc(hSceneProc);

            IList lists = ReflectionAccess.GetMemberValue(
                hSceneProc, "lstUseAnimInfo", "useAnimationLists") as IList;
            if (lists == null || lists.Count <= 2)
            {
                return null;
            }

            IList sonyu;
            try { sonyu = lists[2] as IList; }
            catch { sonyu = null; }
            if (sonyu == null || sonyu.Count == 0)
            {
                return null;
            }

            if (!respectTargetPreference ||
                _config.SonyuTargetPosition.Value == SonyuPositionCatalog.FirstAvailableId)
            {
                return FirstNonNull(sonyu);
            }

            object selected;
            if (_config.SonyuTargetPosition.Value == SonyuPositionCatalog.MissionaryAutoId)
            {
                selected = FindMissionaryByName(sonyu);
            }
            else
            {
                selected = FindById(sonyu, _config.SonyuTargetPosition.Value);
            }
            if (selected != null)
            {
                return selected;
            }

            if (allowConfiguredFallback &&
                _config.SonyuPositionFallback.Value == SonyuPositionFallback.FirstAvailableSonyu)
            {
                return FirstNonNull(sonyu);
            }

            return null;
        }

        private static object FindMissionaryByName(IList sonyu)
        {
            for (int i = 0; i < sonyu.Count; i++)
            {
                object candidate = SafeGet(sonyu, i);
                string name = ReflectionAccess.NameOf(
                    ReflectionAccess.GetMemberValue(candidate, "nameAnimation", "name", "Name"));
                if (SonyuPositionCatalog.IsMissionaryName(name))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static object FindById(IList sonyu, int id)
        {
            for (int i = 0; i < sonyu.Count; i++)
            {
                object candidate = SafeGet(sonyu, i);
                if (ReadInt(candidate, "id") == id)
                {
                    return candidate;
                }
            }
            return null;
        }

        private object ResolveHSceneProc(object controller)
        {
            if (controller != null && String.Equals(
                controller.GetType().Name, "HSceneProc", StringComparison.Ordinal))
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

        private static object FirstNonNull(IList list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                object value = SafeGet(list, i);
                if (value != null)
                {
                    return value;
                }
            }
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

        private static int ReadInt(object target, string name)
        {
            object value = ReflectionAccess.GetMemberValue(target, name);
            if (value == null)
            {
                return -1;
            }
            try { return Convert.ToInt32(value); }
            catch { return -1; }
        }

        private static string DescribeAnimation(object target)
        {
            if (target == null)
            {
                return "-";
            }
            string name = ReflectionAccess.NameOf(
                ReflectionAccess.GetMemberValue(target, "nameAnimation", "name", "Name"));
            int id = ReadInt(target, "id");
            object mode = ReflectionAccess.GetMemberValue(target, "mode");
            return "id=" + id + ", name=" + name + ", mode=" + ReflectionAccess.NameOf(mode);
        }

        private static bool ContainsModeName(string value, string token)
        {
            return !String.IsNullOrEmpty(value) &&
                value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool ContainsSpecialCategory(IList categories)
        {
            if (categories == null)
            {
                return false;
            }
            for (int i = 0; i < categories.Count; i++)
            {
                object value = SafeGet(categories, i);
                int category;
                try { category = Convert.ToInt32(value); }
                catch { continue; }
                if (category >= 1000)
                {
                    return true;
                }
            }
            return false;
        }

        private static string BuildIdentity(object value)
        {
            UnityEngine.Object unityObject = value as UnityEngine.Object;
            if (unityObject == null)
            {
                return "-";
            }
            return value.GetType().FullName + "#" + unityObject.GetInstanceID();
        }
    }
}
