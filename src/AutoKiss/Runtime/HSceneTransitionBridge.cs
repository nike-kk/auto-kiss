// AutoKiss Flow source file: HSceneTransitionBridge.cs
// Purpose: Resolves initial H-position and delayed Sonyu candidates and asks vanilla HSceneProc to change to them.
// Notes: Reflection is cached per HSceneProc. Runtime animation changes are queued through HFlag.selectAnimationListInfo.

using System;
using System.Collections;
using System.Reflection;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneTransitionBridge : IDisposable
    {
        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;

        private object _hSceneProc;
        private object _hFlag;
        private IList _femaleList;
        private IList _categories;
        private IList _useAnimationLists;
        private IList _allAnimationLists;
        private MethodInfo _changeAnimatorMethod;
        private string _boundIdentity = "-";
        private bool _disposed;

        internal HSceneTransitionBridge(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
        }

        internal string Status
        {
            get { return _boundIdentity; }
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

        internal bool IsStandardOneToOneContext
        {
            get
            {
                RefreshCachedMembers();
                return _hSceneProc != null && _femaleList != null && _femaleList.Count == 1 &&
                    !ContainsSpecialCategory(_categories) && _useAnimationLists != null;
            }
        }

        // H-scene flow requests are deferred until the actual H characters, animation catalogs,
        // HFlag, and current animation are all initialized. This avoids treating an early null as a
        // permanent failure during scene startup.
        internal bool IsReadyForFlow
        {
            get
            {
                RefreshCachedMembers();
                if (_hSceneProc == null || _hFlag == null || _femaleList == null ||
                    _femaleList.Count == 0 || _useAnimationLists == null || _allAnimationLists == null)
                {
                    return false;
                }

                object current = ReflectionAccess.GetMemberValue(
                    _hFlag, "nowAnimationInfo", "currentAnimationInfo");
                if (current == null)
                {
                    return false;
                }

                string mode = ModeName;
                return !String.IsNullOrEmpty(mode) && mode != "-" &&
                    mode.IndexOf("none", StringComparison.OrdinalIgnoreCase) < 0;
            }
        }

        internal bool IsPreferredInitialPosition
        {
            get
            {
                RefreshCachedMembers();
                if (_hFlag == null || String.Equals(_config.InitialHPosition.Value,
                    HPositionCatalog.GameDefaultKey, StringComparison.Ordinal))
                {
                    return true;
                }

                int modeIndex;
                int id;
                if (!HPositionCatalog.TryParseKey(_config.InitialHPosition.Value, out modeIndex, out id))
                {
                    return false;
                }

                object current = ReflectionAccess.GetMemberValue(_hFlag, "nowAnimationInfo", "currentAnimationInfo");
                if (current == null)
                {
                    return false;
                }
                return ReadModeIndex(current) == modeIndex && ReadInt(current, "id") == id;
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
            _allAnimationLists = null;
            _changeAnimatorMethod = null;
            _boundIdentity = BuildIdentity(_hSceneProc);
            RefreshCachedMembers();

            if (_hSceneProc != null)
            {
                SonyuPositionCatalog.CaptureFromHSceneProc(_hSceneProc);
                HPositionCatalog.CaptureFromHSceneProc(_hSceneProc);
                if (_log != null)
                {
                    _log.LogInfo("AutoKiss Flow H-scene transition bridge bound: " + Status);
                }
            }
        }

        internal void Invalidate()
        {
            _hSceneProc = null;
            _hFlag = null;
            _femaleList = null;
            _categories = null;
            _useAnimationLists = null;
            _allAnimationLists = null;
            _changeAnimatorMethod = null;
            _boundIdentity = "-";
            SonyuPositionCatalog.ClearCurrentAvailability();
            HPositionCatalog.ClearCurrentAvailability();
        }


        // Resolves the configured initial position from the full game list, independent of the
        // current H point. The location bridge uses the candidate's category list to find a
        // compatible H point before the position is requested from the current-use list.
        internal bool TryGetPreferredInitialAnimation(out object animation, out string reason)
        {
            animation = null;
            reason = "";
            RefreshCachedMembers();
            if (_hSceneProc == null || _allAnimationLists == null)
            {
                reason = "full H-position catalog is not available in the active H scene";
                return false;
            }

            int modeIndex;
            int id;
            if (!HPositionCatalog.TryParseKey(_config.InitialHPosition.Value, out modeIndex, out id))
            {
                reason = "configured initial H position is Game Default or invalid";
                return false;
            }

            IList list = ResolveAllModeList(modeIndex);
            animation = FindById(list, id);
            if (animation == null)
            {
                reason = "configured initial H position was not found in the full installed-game list";
                return false;
            }
            reason = "resolved preferred initial H position " + DescribeAnimation(animation);
            return true;
        }

        // Resolves the preferred delayed Sonyu target from the full list. This deliberately does
        // not apply SonyuPositionFallback: fallback is a last resort only after compatible-point
        // discovery has failed.
        internal bool TryGetPreferredSonyuAnimation(out object animation, out string reason)
        {
            animation = null;
            reason = "";
            RefreshCachedMembers();
            if (_hSceneProc == null || _allAnimationLists == null)
            {
                reason = "full Sonyu catalog is not available in the active H scene";
                return false;
            }

            IList sonyu = ResolveAllModeList(2);
            if (sonyu == null || sonyu.Count == 0)
            {
                reason = "no Sonyu positions exist in the full active-game list";
                return false;
            }

            if (_config.SonyuTargetPosition.Value == SonyuPositionCatalog.FirstAvailableId)
            {
                animation = FirstNonNull(sonyu);
            }
            else if (_config.SonyuTargetPosition.Value == SonyuPositionCatalog.MissionaryAutoId)
            {
                animation = FindMissionaryByName(sonyu);
            }
            else
            {
                animation = FindById(sonyu, _config.SonyuTargetPosition.Value);
            }

            if (animation == null)
            {
                reason = "preferred Sonyu target was not found in the full installed-game list";
                return false;
            }
            reason = "resolved preferred Sonyu target " + DescribeAnimation(animation);
            return true;
        }

        internal bool TryTransitionToInitialPosition(out string reason)
        {
            reason = "";
            RefreshCachedMembers();
            if (_hSceneProc == null || _hFlag == null)
            {
                reason = "initial H position unavailable: HSceneProc/HFlag not resolved";
                return false;
            }
            if (!IsStandardOneToOneContext)
            {
                reason = "initial H position override is limited to normal one-to-one H scenes";
                return false;
            }
            if (String.Equals(_config.InitialHPosition.Value, HPositionCatalog.GameDefaultKey, StringComparison.Ordinal))
            {
                reason = "initial H position kept game default";
                return true;
            }

#if KKS
            // KKS has a native MovePointByChangeAnim path. Queue the preferred animation from the
            // full installed-game list even when it is unavailable at the current H point; the
            // game's action-change flow can then relocate to a compatible H point itself.
            object nativePreferred;
            string nativeReason;
            if (TryGetPreferredInitialAnimation(out nativePreferred, out nativeReason) && nativePreferred != null)
            {
                return QueueAnimationChange(nativePreferred,
                    "selected initial H position through KKS native point resolution: " +
                    DescribeAnimation(nativePreferred), out reason);
            }
#endif

            bool fallbackUsed;
            object target = ResolveInitialTarget(true, out fallbackUsed);
            if (target == null)
            {
                if (_config.InitialHPositionFallback.Value == InitialHPositionFallback.GameDefault)
                {
                    reason = "preferred initial H position " +
                        HPositionCatalog.Describe(_config.InitialHPosition.Value, _log) +
                        " is unavailable; kept game default";
                    return true;
                }
                reason = "no usable initial H position is available in the requested mode";
                return false;
            }

            string label = DescribeAnimation(target);
            string prefix = fallbackUsed
                ? ("preferred " + HPositionCatalog.Describe(_config.InitialHPosition.Value, _log) +
                    " is unavailable at the current H point; fallback selected ")
                : "selected initial H position ";
            return QueueAnimationChange(target, prefix + label, out reason);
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
#if KKS
            object nativePreferred;
            string nativeReason;
            if (TryGetPreferredSonyuAnimation(out nativePreferred, out nativeReason) && nativePreferred != null)
            {
                return true;
            }
#endif
            if (ResolveSonyuTarget(true, true) == null)
            {
                reason = "no usable Sonyu animation is available in the current H context";
                return false;
            }
            return true;
        }

        internal bool TryTransitionToSonyu(out string reason)
        {
            reason = "";
            RefreshCachedMembers();
            if (!CanTransitionToSonyu(out reason))
            {
                return false;
            }

#if KKS
            object nativePreferred;
            string nativeReason;
            if (TryGetPreferredSonyuAnimation(out nativePreferred, out nativeReason) && nativePreferred != null)
            {
                return QueueAnimationChange(nativePreferred,
                    "selected Sonyu position through KKS native point resolution: " +
                    DescribeAnimation(nativePreferred), out reason);
            }
#endif

            object preferredTarget = ResolveSonyuTarget(true, false);
            object target = ResolveSonyuTarget(true, true);
            if (target == null)
            {
                reason = "Sonyu target resolution failed";
                return false;
            }

            bool fallbackUsed = preferredTarget == null &&
                _config.SonyuPositionFallback.Value == SonyuPositionFallback.FirstAvailableSonyu;
            string label = DescribeAnimation(target);
            string prefix = fallbackUsed
                ? ("preferred " + SonyuPositionCatalog.Describe(_config.SonyuTargetPosition.Value, _log) +
                    " is unavailable at the current H point; fallback selected ")
                : "selected Sonyu position ";
            return QueueAnimationChange(target, prefix + label, out reason);
        }

        internal string DescribePreferredSonyuTarget()
        {
            object target = ResolveSonyuTarget(true, true);
            return target == null ? "unresolved" : DescribeAnimation(target);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Invalidate();
        }

        private bool QueueAnimationChange(object target, string description, out string reason)
        {
            reason = "";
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
                reason = "queued vanilla position change: " + description;
                if (_log != null)
                {
                    _log.LogInfo("AutoKiss Flow " + reason);
                }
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
                reason = "invoked vanilla position change: " + description;
                if (_log != null)
                {
                    _log.LogInfo("AutoKiss Flow " + reason);
                }
                return true;
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                reason = "position transition failed: " + inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            catch (Exception ex)
            {
                reason = "position transition failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        private object ResolveInitialTarget(bool allowConfiguredFallback, out bool fallbackUsed)
        {
            fallbackUsed = false;
            if (_hSceneProc == null)
            {
                return null;
            }

            HPositionCatalog.CaptureFromHSceneProc(_hSceneProc);
            int modeIndex;
            int id;
            if (!HPositionCatalog.TryParseKey(_config.InitialHPosition.Value, out modeIndex, out id))
            {
                return null;
            }

            IList list = ResolveModeList(modeIndex);
            if (list == null || list.Count == 0)
            {
                return null;
            }

            object selected = FindById(list, id);
            if (selected != null)
            {
                return selected;
            }

            if (allowConfiguredFallback &&
                _config.InitialHPositionFallback.Value == InitialHPositionFallback.FirstAvailableSameMode)
            {
                fallbackUsed = true;
                return FirstNonNull(list);
            }
            return null;
        }

        private object ResolveSonyuTarget(bool respectTargetPreference, bool allowConfiguredFallback)
        {
            if (_hSceneProc == null)
            {
                return null;
            }

            SonyuPositionCatalog.CaptureFromHSceneProc(_hSceneProc);
            IList sonyu = ResolveModeList(2);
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

        private void RefreshCachedMembers()
        {
            if (_hSceneProc == null)
            {
                return;
            }
            _hFlag = ReflectionAccess.GetMemberValue(_hSceneProc, "flags", "flag", "hFlag");
            _femaleList = ReflectionAccess.GetMemberValue(_hSceneProc, "lstFemale", "females") as IList;
            _categories = ReflectionAccess.GetMemberValue(_hSceneProc, "categorys", "categories") as IList;
            _useAnimationLists = ReflectionAccess.GetMemberValue(_hSceneProc, "lstUseAnimInfo", "useAnimationLists") as IList;
            _allAnimationLists = ReflectionAccess.GetMemberValue(_hSceneProc, "lstAnimInfo", "animationLists") as IList;
            if (_changeAnimatorMethod == null)
            {
                _changeAnimatorMethod = ReflectionAccess.FindMethod(_hSceneProc.GetType(), "ChangeAnimator", 2);
            }
        }

        private IList ResolveModeList(int modeIndex)
        {
            if (_useAnimationLists == null || modeIndex < 0 || modeIndex >= _useAnimationLists.Count)
            {
                return null;
            }
            try { return _useAnimationLists[modeIndex] as IList; }
            catch { return null; }
        }

        private IList ResolveAllModeList(int modeIndex)
        {
            if (_allAnimationLists == null || modeIndex < 0 || modeIndex >= _allAnimationLists.Count)
            {
                return null;
            }
            try { return _allAnimationLists[modeIndex] as IList; }
            catch { return null; }
        }

        private static object FindMissionaryByName(IList sonyu)
        {
            if (sonyu == null)
            {
                return null;
            }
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

        private static object FindById(IList list, int id)
        {
            if (list == null)
            {
                return null;
            }
            for (int i = 0; i < list.Count; i++)
            {
                object candidate = SafeGet(list, i);
                if (ReadInt(candidate, "id") == id)
                {
                    return candidate;
                }
            }
            return null;
        }

        private object ResolveHSceneProc(object controller)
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

        private static int ReadModeIndex(object target)
        {
            object mode = ReflectionAccess.GetMemberValue(target, "mode");
            if (mode == null)
            {
                return -1;
            }
            try { return Convert.ToInt32(mode); }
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
