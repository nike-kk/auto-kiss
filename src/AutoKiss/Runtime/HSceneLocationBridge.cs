// AutoKiss Flow source file: HSceneLocationBridge.cs
// Purpose: Resolves H points on the active map and moves the H scene through vanilla HSceneProc.ChangeCategory.
// Notes: InitialHLocationCategory selects the vanilla semantic HPointToggle category while
//        InitialHLocationNumber selects a zero-based physical point within that category. A concrete
//        H position still takes priority when location and position are incompatible.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class HSceneLocationBridge : IDisposable
    {
        private sealed class PointCandidate
        {
            internal object Point;
            internal int Category;
            internal Vector3 Position;
            internal string Label;
            internal int NativeIndex;
        }

        private readonly PluginConfig _config;
        private readonly ManualLogSource _log;

        private object _hSceneProc;
        private object _map;
        private IList _femaleList;
        private IList _categories;
        private IList _allAnimationLists;
        private MethodInfo _changeCategoryMethod;
#if KKS
        private readonly Harmony _harmony;
        private MethodInfo _getCloseCategoryMethod;
        private MethodInfo _movePointByChangeAnimMethod;
        private bool _kksPatchesInstalled;
        private IList _liveCloseHPoints;
        private string _liveCurrentPointName = "-";
        private Vector3 _liveCurrentPointPosition = Vector3.zero;
        private bool _liveSnapshotLogged;
#endif
        private string _boundIdentity = "-";
        private bool _disposed;

        internal HSceneLocationBridge(PluginConfig config, ManualLogSource log)
        {
            _config = config;
            _log = log;
#if KKS
            _harmony = new Harmony(Plugin.PluginGuid + ".hscenepoints");
            HScenePointPatchGate.Observer = this;
            EnsureKksNativePatches();
#endif
        }

        internal string Status
        {
            get { return _boundIdentity; }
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
            _map = null;
            _femaleList = null;
            _categories = null;
            _allAnimationLists = null;
            _changeCategoryMethod = null;
#if KKS
            _liveCloseHPoints = null;
            _liveCurrentPointName = "-";
            _liveCurrentPointPosition = Vector3.zero;
            _liveSnapshotLogged = false;
            EnsureKksNativePatches();
#endif
            _boundIdentity = BuildIdentity(_hSceneProc);
            RefreshCachedMembers();
        }

        internal void Invalidate()
        {
            _hSceneProc = null;
            _map = null;
            _femaleList = null;
            _categories = null;
            _allAnimationLists = null;
            _changeCategoryMethod = null;
#if KKS
            _liveCloseHPoints = null;
            _liveCurrentPointName = "-";
            _liveCurrentPointPosition = Vector3.zero;
            _liveSnapshotLogged = false;
#endif
            _boundIdentity = "-";
        }

        internal bool TryApplyConfiguredLocation(out string reason)
        {
#if KKS
            return TryApplyConfiguredLocationKks(out reason);
#else
            reason = "";
            RefreshCachedMembers();
            if (!CanMove(out reason))
            {
                return false;
            }

            GameObject root = null;
            try
            {
                root = LoadHPointRoot();
                if (root == null)
                {
                    reason = "H-point data is not available yet for the current map";
                    return false;
                }

                Type hPointType = ResolveHPointType();
                if (hPointType == null)
                {
                    reason = "HPointData type was not resolved";
                    return false;
                }

                Component[] components = root.GetComponentsInChildren<Component>(true);
                HashSet<int> omittedPointIds = CollectOmittedPointIds(components);
                PointCandidate selected;
                bool fallbackUsed;
                string selectionDetail;
                if (!TryResolveConfiguredPoint(components, omittedPointIds, hPointType,
                    null, out selected, out fallbackUsed, out selectionDetail))
                {
                    reason = selectionDetail;
                    return false;
                }

                if (selected == null)
                {
                    reason = selectionDetail;
                    return true;
                }

                string moveDetail;
                if (!TryMoveToPoint(selected, out moveDetail))
                {
                    reason = moveDetail;
                    return false;
                }

                reason = (fallbackUsed ? "location fallback selected " : "selected preferred initial H location ") +
                    selected.Label + "; " + moveDetail;
                LogInfo(reason);
                return true;
            }
            catch (Exception ex)
            {
                reason = "initial H location resolution failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                DestroyRoot(root);
            }
        #endif
        }

        // Ensures the given animation can run at the H point used for the next transition.
        // When preferConfiguredLocation is true, InitialHLocation is tried first. If that point is
        // incompatible, the nearest compatible point on the current map wins.
        internal bool TryEnsureCompatibleLocationForAnimation(
            object animation,
            bool preferConfiguredLocation,
            out bool moved,
            out string reason)
        {
#if KKS
            return TryEnsureCompatibleLocationForAnimationKks(animation, preferConfiguredLocation, out moved, out reason);
#else
            moved = false;
            reason = "";
            RefreshCachedMembers();
            if (animation == null)
            {
                reason = "no preferred H-position animation was resolved for location compatibility";
                return false;
            }
            if (!CanMove(out reason))
            {
                return false;
            }

            HashSet<int> animationCategories = GetAnimationCategories(animation);
            if (animationCategories.Count == 0)
            {
                reason = "selected H position exposes no usable H-point categories";
                return false;
            }

            // For a delayed transition, staying at the current compatible point is always preferable.
            // For the initial flow, an explicitly configured InitialHLocation is tried first.
            if (!preferConfiguredLocation && CurrentCategoriesOverlap(animationCategories))
            {
                reason = "current H location already supports " + DescribeAnimation(animation);
                return true;
            }

            GameObject root = null;
            try
            {
                root = LoadHPointRoot();
                if (root == null)
                {
                    if (CurrentCategoriesOverlap(animationCategories))
                    {
                        reason = "current H location supports the selected position; map H-point data was not required";
                        return true;
                    }
                    reason = "no H-point data was found for the current map";
                    return false;
                }

                Type hPointType = ResolveHPointType();
                if (hPointType == null)
                {
                    reason = "HPointData type was not resolved";
                    return false;
                }

                Component[] components = root.GetComponentsInChildren<Component>(true);
                HashSet<int> omittedPointIds = CollectOmittedPointIds(components);

                if (preferConfiguredLocation && _config.OverrideInitialHLocation.Value)
                {
                    PointCandidate preferred;
                    bool fallbackUsed;
                    string preferredDetail;
                    if (TryResolveConfiguredPoint(components, omittedPointIds, hPointType,
                        animationCategories, out preferred, out fallbackUsed, out preferredDetail) &&
                        preferred != null)
                    {
                        string moveDetail;
                        if (TryMoveToPoint(preferred, out moveDetail))
                        {
                            moved = true;
                            reason = "preferred InitialHLocation is compatible with " +
                                DescribeAnimation(animation) + "; " + moveDetail;
                            LogInfo(reason);
                            return true;
                        }
                    }
                }

                if (CurrentCategoriesOverlap(animationCategories))
                {
                    reason = "preferred InitialHLocation is incompatible/unavailable, but the current H location already supports " +
                        DescribeAnimation(animation);
                    return true;
                }

                List<PointCandidate> candidates = CollectCompatiblePoints(
                    components, omittedPointIds, hPointType, animationCategories);
                if (candidates.Count == 0)
                {
                    reason = "no compatible H point on the current map can provide " + DescribeAnimation(animation);
                    return false;
                }

                Vector3 origin = ResolveCurrentHPosition();
                PointCandidate nearest = FindNearest(candidates, origin);
                if (nearest == null)
                {
                    reason = "compatible H points were found but nearest-point selection failed";
                    return false;
                }

                string nearestMoveDetail;
                if (!TryMoveToPoint(nearest, out nearestMoveDetail))
                {
                    reason = nearestMoveDetail;
                    return false;
                }

                moved = true;
                reason = "moved to nearest compatible H point for " + DescribeAnimation(animation) +
                    ": " + nearest.Label + "; " + nearestMoveDetail;
                LogInfo(reason);
                return true;
            }
            catch (Exception ex)
            {
                reason = "compatible H-location resolution failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
            finally
            {
                DestroyRoot(root);
            }
        #endif
        }

#if KKS
        private void EnsureKksNativePatches()
        {
            if (_kksPatchesInstalled || _harmony == null)
            {
                return;
            }

            Type hSceneType = ReflectionAccess.FindLoadedType("HSceneProc");
            if (hSceneType == null)
            {
                return;
            }

            try
            {
                _getCloseCategoryMethod = ReflectionAccess.FindMethod(hSceneType, "GetCloseCategory", 0);
                if (_getCloseCategoryMethod != null)
                {
                    HarmonyMethod postfix = new HarmonyMethod(typeof(HScenePointPatchGate), "GetCloseCategoryPostfix");
                    HarmonyPatchCompat.Patch(_harmony, _getCloseCategoryMethod, null, postfix, null, null, null);
                }

                _movePointByChangeAnimMethod = FindAnyInstanceMethod(hSceneType, "MovePointByChangeAnim");
                if (_movePointByChangeAnimMethod != null)
                {
                    HarmonyMethod prefix = new HarmonyMethod(typeof(HScenePointPatchGate), "MovePointByChangeAnimPrefix");
                    HarmonyMethod postfix = new HarmonyMethod(typeof(HScenePointPatchGate), "MovePointByChangeAnimPostfix");
                    HarmonyPatchCompat.Patch(_harmony, _movePointByChangeAnimMethod, prefix, postfix, null, null, null);
                }

                _kksPatchesInstalled = _getCloseCategoryMethod != null;
                if (_log != null)
                {
                    _log.LogInfo("AutoKiss Flow KKS H-point hooks: GetCloseCategory=" +
                        (_getCloseCategoryMethod == null ? "missing" : "ready") +
                        ", MovePointByChangeAnim=" +
                        (_movePointByChangeAnimMethod == null ? "missing" : "ready"));
                }
            }
            catch (Exception ex)
            {
                if (_log != null)
                {
                    _log.LogWarning("AutoKiss Flow KKS H-point hook setup failed: " +
                        ex.GetType().Name + ": " + ex.Message);
                }
            }
        }

        internal void OnGetCloseCategoryObserved(object hSceneProc)
        {
            if (_disposed || hSceneProc == null)
            {
                return;
            }

            if (_hSceneProc == null || ReferenceEquals(_hSceneProc, hSceneProc))
            {
                if (_hSceneProc == null)
                {
                    _hSceneProc = hSceneProc;
                    _boundIdentity = BuildIdentity(_hSceneProc);
                }
                CaptureKksNativePointState(hSceneProc);
                RefreshCachedMembers();
                LogKksNativePointSnapshot("GetCloseCategory");
            }
        }

        internal void OnMovePointByChangeAnimObserved(object hSceneProc, object[] args, bool prefix)
        {
            if (_disposed || hSceneProc == null || (_hSceneProc != null && !ReferenceEquals(_hSceneProc, hSceneProc)))
            {
                return;
            }

            if (!prefix)
            {
                CaptureKksNativePointState(hSceneProc);
                RefreshCachedMembers();
            }

            if (_config.DebugMode.Value && _config.LogSamples.Value && _log != null)
            {
                string argText = "";
                if (args != null)
                {
                    for (int i = 0; i < args.Length; i++)
                    {
                        if (i > 0) argText += ", ";
                        object arg = args[i];
                        argText += arg == null ? "null" : arg.GetType().Name + "=" + ReflectionAccess.NameOf(arg);
                    }
                }
                _log.LogInfo("AutoKiss Flow KKS native MovePointByChangeAnim " +
                    (prefix ? "begin" : "end") + ": args=[" + argText +
                    "], currentPoint=" + _liveCurrentPointName +
                    ", currentPosition=" + _liveCurrentPointPosition.ToString("F3"));
            }
        }

        private bool TryApplyConfiguredLocationKks(out string reason)
        {
            reason = "";
            RefreshCachedMembers();
            if (!CanMove(out reason))
            {
                return false;
            }

            IList livePoints;
            if (!TryGetKksNativeClosePoints(out livePoints, out reason))
            {
                return false;
            }

            PointCandidate selected;
            bool fallbackUsed;
            string selectionDetail;
            if (!TryResolveConfiguredPointKks(livePoints, null, out selected, out fallbackUsed, out selectionDetail))
            {
                reason = selectionDetail;
                return false;
            }

            if (selected == null)
            {
                reason = selectionDetail;
                return true;
            }

            string moveDetail;
            if (!TryMoveToPoint(selected, out moveDetail))
            {
                reason = moveDetail;
                return false;
            }

            reason = (fallbackUsed ? "location fallback selected " : "selected preferred initial H location ") +
                selected.Label + "; " + moveDetail;
            LogInfo(reason);
            return true;
        }

        private bool TryEnsureCompatibleLocationForAnimationKks(
            object animation,
            bool preferConfiguredLocation,
            out bool moved,
            out string reason)
        {
            moved = false;
            reason = "";
            RefreshCachedMembers();
            if (animation == null)
            {
                reason = "no preferred H-position animation was resolved for location compatibility";
                return false;
            }
            if (!CanMove(out reason))
            {
                return false;
            }

            HashSet<int> animationCategories = GetAnimationCategories(animation);
            if (animationCategories.Count == 0)
            {
                reason = "selected H position exposes no usable H-point categories";
                return false;
            }

            if (!preferConfiguredLocation && CurrentCategoriesOverlap(animationCategories))
            {
                reason = "current H location already supports " + DescribeAnimation(animation);
                return true;
            }

            IList livePoints;
            string pointReason;
            if (!TryGetKksNativeClosePoints(out livePoints, out pointReason))
            {
                if (CurrentCategoriesOverlap(animationCategories))
                {
                    reason = "current H location supports the selected position; native closeHpointData was not required";
                    return true;
                }
                reason = pointReason;
                return false;
            }

            if (preferConfiguredLocation && _config.OverrideInitialHLocation.Value)
            {
                PointCandidate preferred;
                bool fallbackUsed;
                string preferredDetail;
                if (TryResolveConfiguredPointKks(livePoints, animationCategories,
                    out preferred, out fallbackUsed, out preferredDetail) && preferred != null)
                {
                    string moveDetail;
                    if (TryMoveToPoint(preferred, out moveDetail))
                    {
                        moved = true;
                        reason = "preferred InitialHLocation is compatible with " +
                            DescribeAnimation(animation) + "; " + moveDetail;
                        LogInfo(reason);
                        return true;
                    }
                }
            }

            if (CurrentCategoriesOverlap(animationCategories))
            {
                reason = "current H location already supports " + DescribeAnimation(animation);
                return true;
            }

            List<PointCandidate> candidates = CollectCompatiblePointsKks(livePoints, animationCategories);
            if (candidates.Count == 0)
            {
                reason = "KKS native closeHpointData contains no compatible H point for " + DescribeAnimation(animation);
                return false;
            }

            PointCandidate nearest = FindNearest(candidates, ResolveCurrentHPosition());
            if (nearest == null)
            {
                reason = "compatible KKS H points were found but nearest-point selection failed";
                return false;
            }

            string nearestMoveDetail;
            if (!TryMoveToPoint(nearest, out nearestMoveDetail))
            {
                reason = nearestMoveDetail;
                return false;
            }

            moved = true;
            reason = "moved through KKS native H-point data to nearest compatible point for " +
                DescribeAnimation(animation) + ": " + nearest.Label + "; " + nearestMoveDetail;
            LogInfo(reason);
            return true;
        }

        private bool TryGetKksNativeClosePoints(out IList points, out string reason)
        {
            points = null;
            reason = "";
            EnsureKksNativePatches();
            CaptureKksNativePointState(_hSceneProc);
            if (_liveCloseHPoints != null && _liveCloseHPoints.Count > 0)
            {
                points = _liveCloseHPoints;
                LogKksNativePointSnapshot("live field");
                return true;
            }

            // Do not invoke GetCloseCategory ourselves: KKS owns when this list is rebuilt.
            // The narrow Harmony observer captures future native rebuilds without duplicating or
            // perturbing the game's H-point selection state.

            int mapNo = ReadInt(_map, "no");
            if (String.IsNullOrEmpty(reason))
            {
                reason = "KKS native closeHpointData is empty/unavailable for map " + mapNo +
                    " (currentPoint=" + _liveCurrentPointName + ")";
            }
            return false;
        }

        private void CaptureKksNativePointState(object hSceneProc)
        {
            if (hSceneProc == null)
            {
                return;
            }

            IList points = ReflectionAccess.GetMemberValue(hSceneProc, "closeHpointData") as IList;
            if (points != null)
            {
                _liveCloseHPoints = points;
            }

            object currentName = ReflectionAccess.GetMemberValue(hSceneProc, "nowHpointData");
            if (currentName != null)
            {
                _liveCurrentPointName = ReflectionAccess.NameOf(currentName);
            }

            object currentPosition = ReflectionAccess.GetMemberValue(hSceneProc, "nowHpointDataPos");
            if (currentPosition is Vector3)
            {
                _liveCurrentPointPosition = (Vector3)currentPosition;
            }
        }

        private bool TryResolveConfiguredPointKks(
            IList livePoints,
            HashSet<int> requiredAnimationCategories,
            out PointCandidate selected,
            out bool fallbackUsed,
            out string reason)
        {
            selected = null;
            fallbackUsed = false;
            reason = "";

            int categoryId;
            int pointOrdinal;
            string categoryLabel;
            string numberLabel;
            if (!TryResolveConfiguredLocation(
                out categoryId, out categoryLabel, out pointOrdinal, out numberLabel, out reason))
            {
                return false;
            }

            // KKS GetCloseCategory is the authoritative physical H-point list. HPointToggle resolves
            // only the semantic category (寝/立ち/壁/etc.). The two-digit HPointMove number is the
            // zero-based ordinal within the points that remain after applying that category.
            List<PointCandidate> categoryPoints = new List<PointCandidate>();
            for (int i = 0; i < livePoints.Count; i++)
            {
                object point = SafeGet(livePoints, i);
                if (point == null || !ContainsCategory(point, categoryId))
                {
                    continue;
                }

                PointCandidate candidate = new PointCandidate();
                candidate.Point = point;
                candidate.Category = categoryId;
                candidate.Position = GetPointWorldPosition(point);
                candidate.NativeIndex = i;
                candidate.Label = categoryLabel + " / " +
                    categoryPoints.Count.ToString("00") +
                    " (native[" + i.ToString("00") + "] " + ReadUnityName(point) + ")";
                categoryPoints.Add(candidate);
            }

            if (_config.DebugMode.Value && _config.LogSamples.Value)
            {
                LogDebug("KKS InitialHLocation request: category=" + categoryLabel +
                    ", number=" + numberLabel +
                    ", nativeClosePoints=" + livePoints.Count +
                    ", pointsInCategory=" + categoryPoints.Count +
                    ", currentPoint=" + _liveCurrentPointName);
            }

            if (pointOrdinal < 0 || pointOrdinal >= categoryPoints.Count)
            {
                reason = categoryPoints.Count == 0
                    ? ("KKS native H-point list has no points in " + categoryLabel)
                    : ("KKS native H-point list has no " + categoryLabel +
                        " point numbered " + numberLabel +
                        "; available category-relative numbers are 00-" +
                        (categoryPoints.Count - 1).ToString("00"));
                return false;
            }

            selected = categoryPoints[pointOrdinal];
            if (requiredAnimationCategories != null && requiredAnimationCategories.Count > 0)
            {
                int moveCategory = FindSharedCategory(selected.Point, requiredAnimationCategories);
                if (moveCategory < 0)
                {
                    reason = "KKS " + categoryLabel + " point " + numberLabel +
                        " cannot provide the selected H position; position preference may relocate instead";
                    selected = null;
                    return false;
                }
                selected.Category = moveCategory;
            }

            if (_config.DebugMode.Value && _config.LogSamples.Value)
            {
                LogDebug("KKS InitialHLocation selected: category=" + categoryLabel +
                    ", number=" + numberLabel + ", target=" + selected.Label);
            }
            return true;
        }

        private List<PointCandidate> CollectCompatiblePointsKks(IList livePoints, HashSet<int> animationCategories)
        {
            List<PointCandidate> result = new List<PointCandidate>();
            if (livePoints == null)
            {
                return result;
            }

            for (int i = 0; i < livePoints.Count; i++)
            {
                object point = SafeGet(livePoints, i);
                if (point == null)
                {
                    continue;
                }
                int sharedCategory = FindSharedCategory(point, animationCategories);
                if (sharedCategory < 0)
                {
                    continue;
                }

                PointCandidate candidate = new PointCandidate();
                candidate.Point = point;
                candidate.Category = sharedCategory;
                candidate.Position = GetPointWorldPosition(point);
                candidate.NativeIndex = i;
                candidate.Label = HPointCategoryCatalog.Describe(sharedCategory) +
                    " (native[" + i.ToString("00") + "] " + ReadUnityName(point) + ")";
                result.Add(candidate);
            }
            return result;
        }

        private void LogKksNativePointSnapshot(string source)
        {
            if (_liveSnapshotLogged || !_config.DebugMode.Value || !_config.LogSamples.Value || _log == null ||
                _liveCloseHPoints == null || _liveCloseHPoints.Count == 0)
            {
                return;
            }

            _liveSnapshotLogged = true;
            int mapNo = ReadInt(_map, "no");
            _log.LogInfo("AutoKiss Flow KKS H-point snapshot: source=" + source +
                ", map=" + mapNo +
                ", currentPoint=" + _liveCurrentPointName +
                ", currentPosition=" + _liveCurrentPointPosition.ToString("F3") +
                ", closeHpointData=" + _liveCloseHPoints.Count);

            int limit = Math.Min(40, _liveCloseHPoints.Count);
            for (int i = 0; i < limit; i++)
            {
                object point = SafeGet(_liveCloseHPoints, i);
                _log.LogInfo("  HPoint native[" + i.ToString("00") + "] name=" +
                    ReadUnityName(point) + " categories=[" + FormatPointCategories(point) +
                    "] position=" + GetPointWorldPosition(point).ToString("F3"));
            }
        }

        private static string FormatPointCategories(object point)
        {
            IList categories = ReflectionAccess.GetMemberValue(point, "category", "_categorys") as IList;
            if (categories == null || categories.Count == 0)
            {
                return "";
            }

            string result = "";
            for (int i = 0; i < categories.Count; i++)
            {
                if (i > 0) result += ",";
                object entry = SafeGet(categories, i);
                object raw = ReflectionAccess.GetMemberValue(entry, "category");
                if (raw == null) raw = entry;
                result += ReflectionAccess.NameOf(raw);
            }
            return result;
        }

        private static MethodInfo FindAnyInstanceMethod(Type type, string name)
        {
            if (type == null || String.IsNullOrEmpty(name))
            {
                return null;
            }

            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            MethodInfo[] methods;
            try { methods = type.GetMethods(Flags); }
            catch { return null; }
            for (int i = 0; i < methods.Length; i++)
            {
                if (String.Equals(methods[i].Name, name, StringComparison.Ordinal))
                {
                    return methods[i];
                }
            }
            return null;
        }
#endif

        private bool TryResolveConfiguredPoint(
            Component[] components,
            HashSet<int> omittedPointIds,
            Type hPointType,
            HashSet<int> requiredAnimationCategories,
            out PointCandidate selected,
            out bool fallbackUsed,
            out string reason)
        {
            selected = null;
            fallbackUsed = false;
            reason = "";

            int categoryId;
            int pointOrdinal;
            string categoryLabel;
            string numberLabel;
            if (!TryResolveConfiguredLocation(
                out categoryId, out categoryLabel, out pointOrdinal, out numberLabel, out reason))
            {
                return false;
            }

            List<PointCandidate> categoryPoints = new List<PointCandidate>();
            for (int i = 0; i < components.Length; i++)
            {
                object point = components[i];
                Component pointComponent = point as Component;
                if (point == null || !hPointType.IsInstanceOfType(point) || pointComponent == null ||
                    omittedPointIds.Contains(pointComponent.gameObject.GetInstanceID()) ||
                    !ContainsCategory(point, categoryId) ||
                    !IsExperienceAvailable(point) || !CategoryHasAnyNormalAnimation(categoryId))
                {
                    continue;
                }

                PointCandidate candidate = new PointCandidate();
                candidate.Point = point;
                candidate.Category = categoryId;
                candidate.Position = GetPointWorldPosition(point);
                candidate.NativeIndex = i;
                candidate.Label = categoryLabel + " / " +
                    categoryPoints.Count.ToString("00") +
                    " (native[" + i.ToString("00") + "] " + ReadUnityName(point) + ")";
                categoryPoints.Add(candidate);
            }

            if (_config.DebugMode.Value && _config.LogSamples.Value)
            {
                LogDebug("Initial H location request: category=" + categoryLabel +
                    ", number=" + numberLabel + ", pointsInCategory=" + categoryPoints.Count);
            }

            if (pointOrdinal < 0 || pointOrdinal >= categoryPoints.Count)
            {
                reason = categoryPoints.Count == 0
                    ? ("no " + categoryLabel + " H points exist on this map")
                    : ("no " + categoryLabel + " H point numbered " + numberLabel +
                        " exists on this map; available category-relative numbers are 00-" +
                        (categoryPoints.Count - 1).ToString("00"));
                return false;
            }

            selected = categoryPoints[pointOrdinal];
            if (requiredAnimationCategories != null && requiredAnimationCategories.Count > 0)
            {
                int moveCategory = FindSharedCategory(selected.Point, requiredAnimationCategories);
                if (moveCategory < 0)
                {
                    reason = categoryLabel + " point " + numberLabel +
                        " cannot provide the selected H position; position preference may relocate instead";
                    selected = null;
                    return false;
                }
                selected.Category = moveCategory;
            }

            if (_config.DebugMode.Value && _config.LogSamples.Value)
            {
                LogDebug("Initial H location selected: category=" + categoryLabel +
                    ", number=" + numberLabel + ", target=" + selected.Label);
            }
            return true;
        }

        private List<PointCandidate> CollectCompatiblePoints(
            Component[] components,
            HashSet<int> omittedPointIds,
            Type hPointType,
            HashSet<int> animationCategories)
        {
            List<PointCandidate> result = new List<PointCandidate>();
            for (int i = 0; i < components.Length; i++)
            {
                object point = components[i];
                Component component = point as Component;
                if (point == null || component == null || !hPointType.IsInstanceOfType(point) ||
                    omittedPointIds.Contains(component.gameObject.GetInstanceID()) ||
                    !IsExperienceAvailable(point))
                {
                    continue;
                }

                int sharedCategory = FindSharedCategory(point, animationCategories);
                if (sharedCategory < 0 || !CategoryHasAnyNormalAnimation(sharedCategory))
                {
                    continue;
                }

                PointCandidate candidate = new PointCandidate();
                candidate.Point = point;
                candidate.Category = sharedCategory;
                candidate.Position = GetPointWorldPosition(point);
                candidate.Label = HPointCategoryCatalog.Describe(sharedCategory) +
                    " (" + ReadUnityName(point) + ")";
                result.Add(candidate);
            }
            return result;
        }

        private bool TryMoveToPoint(PointCandidate selected, out string reason)
        {
            reason = "";
            if (selected == null || selected.Point == null)
            {
                reason = "selected H point was null";
                return false;
            }
            if (_changeCategoryMethod == null || _hSceneProc == null)
            {
                reason = "HSceneProc.ChangeCategory was not resolved";
                return false;
            }

            PreparePointBackup(selected.Point);
            string contextReason;
            if (!PrepareVanillaChangeCategoryContext(out contextReason))
            {
                reason = contextReason;
                return false;
            }

            Vector3 beforePosition = ResolveCurrentHPosition();
            try
            {
                _changeCategoryMethod.Invoke(_hSceneProc, new object[] { selected.Point, selected.Category });
                RefreshCachedMembers();
                Vector3 afterPosition = ResolveCurrentHPosition();
                float requestedMoveSqr = (selected.Position - beforePosition).sqrMagnitude;
                float actualMoveSqr = (afterPosition - beforePosition).sqrMagnitude;

                // ChangeCategory can return without throwing even when a direct non-UI invocation
                // did not actually relocate the H characters. Do not mark that as completed: a
                // retry after more of the H runtime has settled is safer than silently accepting
                // the original point. Very small requested moves are treated as already-at-target.
                if (requestedMoveSqr > 0.01f && actualMoveSqr < 0.0004f)
                {
                    reason = "vanilla ChangeCategory returned without moving to " + selected.Label;
                    if (_config.DebugMode.Value)
                    {
                        LogDebug("H-point move not observed: target=" + selected.Label +
                            ", targetPosition=" + selected.Position.ToString("F3") +
                            ", before=" + beforePosition.ToString("F3") +
                            ", after=" + afterPosition.ToString("F3"));
                    }
                    return false;
                }

                reason = "vanilla ChangeCategory applied " + selected.Label;
                if (_config.DebugMode.Value)
                {
                    LogDebug("H-point move: target=" + selected.Label +
                        ", targetPosition=" + selected.Position.ToString("F3") +
                        ", before=" + beforePosition.ToString("F3") +
                        ", after=" + afterPosition.ToString("F3"));
                }
                return true;
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                reason = "H-location change failed: " + inner.GetType().Name + ": " + inner.Message;
                return false;
            }
            catch (Exception ex)
            {
                reason = "H-location change failed: " + ex.GetType().Name + ": " + ex.Message;
                return false;
            }
        }

        // HSceneProc.ChangeCategory is normally called after the vanilla HPointMove scene has saved
        // current visibility state. Calling it directly without that setup can fail immediately in
        // ReturnVisibleForHPointMove(). Recreate only the required visibility snapshot; the H scene
        // itself is already fully loaded when AutoKiss Flow invokes this path.
        private bool PrepareVanillaChangeCategoryContext(out string reason)
        {
            reason = "";
            if (_hSceneProc == null || _femaleList == null || _femaleList.Count == 0)
            {
                reason = "H-location change is waiting for loaded H-scene characters";
                return false;
            }

            IList oldFemaleVisible = ReflectionAccess.GetMemberValue(
                _hSceneProc, "lstOldFemaleVisible", "oldFemaleVisible") as IList;
            if (oldFemaleVisible == null)
            {
                reason = "HSceneProc.lstOldFemaleVisible was not resolved";
                return false;
            }

            try
            {
                for (int i = 0; i < _femaleList.Count; i++)
                {
                    object female = SafeGet(_femaleList, i);
                    object visible = ReflectionAccess.GetMemberValue(female, "visibleAll", "VisibleAll");
                    bool currentVisible = visible == null ? true : Convert.ToBoolean(visible);
                    if (i < oldFemaleVisible.Count)
                    {
                        oldFemaleVisible[i] = currentVisible;
                    }
                    else
                    {
                        oldFemaleVisible.Add(currentVisible);
                    }
                }
            }
            catch (Exception ex)
            {
                reason = "could not prepare vanilla female visibility snapshot: " +
                    ex.GetType().Name + ": " + ex.Message;
                return false;
            }

            // KK/KKS keep the male visibility snapshot in a list as well. ReturnVisibleForHPointMove
            // accesses it through SafeProc, so failure to resolve it is non-fatal, but populate it
            // when present to preserve vanilla behavior.
            IList oldMaleVisible = ReflectionAccess.GetMemberValue(
                _hSceneProc, "lstOldMaleVisible", "oldMaleVisible") as IList;
            if (oldMaleVisible != null)
            {
                object male = ReflectionAccess.GetMemberValue(_hSceneProc, "male");
                object visible = ReflectionAccess.GetMemberValue(male, "visibleAll", "VisibleAll");
                bool currentVisible = visible == null ? true : Convert.ToBoolean(visible);
                try
                {
                    if (oldMaleVisible.Count == 0)
                    {
                        oldMaleVisible.Add(currentVisible);
                    }
                    else
                    {
                        oldMaleVisible[0] = currentVisible;
                    }
                }
                catch { }
            }

            return true;
        }

        private bool CanMove(out string reason)
        {
            reason = "";
            if (_hSceneProc == null || _map == null || _changeCategoryMethod == null)
            {
                reason = "H location unavailable: HSceneProc/map/ChangeCategory not resolved";
                return false;
            }
            if (_femaleList == null || _femaleList.Count != 1 || ContainsSpecialCategory(_categories))
            {
                reason = "H-location automation is limited to normal one-to-one H scenes";
                return false;
            }
            return true;
        }

        private bool TryResolveConfiguredLocation(
            out int categoryId,
            out string categoryLabel,
            out int pointOrdinal,
            out string numberLabel,
            out string reason)
        {
            categoryId = -1;
            pointOrdinal = -1;
            categoryLabel = _config.InitialHLocationCategory.Value ?? "";
            numberLabel = _config.InitialHLocationNumber.Value ?? "";
            reason = "";

            if (!HPointCategoryCatalog.TryResolve(
                _config.InitialHLocationCategory.Value, _log, out categoryId, out categoryLabel))
            {
                reason = "InitialHLocationCategory could not be resolved: " +
                    _config.InitialHLocationCategory.Value;
                return false;
            }

            string rawNumber = (_config.InitialHLocationNumber.Value ?? "").Trim();
            if (!Int32.TryParse(rawNumber, out pointOrdinal) || pointOrdinal < 0 || pointOrdinal > 29)
            {
                reason = "InitialHLocationNumber must be a point number from 00 through 29: " +
                    _config.InitialHLocationNumber.Value;
                return false;
            }
            numberLabel = pointOrdinal.ToString("00");
            return true;
        }

        private bool CurrentCategoryContains(int categoryId)
        {
            if (_categories == null)
            {
                return false;
            }
            for (int i = 0; i < _categories.Count; i++)
            {
                object raw = SafeGet(_categories, i);
                object value = ReflectionAccess.GetMemberValue(raw, "category");
                if (value == null) value = raw;
                try
                {
                    if (Convert.ToInt32(value) == categoryId)
                    {
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private bool CurrentCategoriesOverlap(HashSet<int> targetCategories)
        {
            if (_categories == null || targetCategories == null || targetCategories.Count == 0)
            {
                return false;
            }
            for (int i = 0; i < _categories.Count; i++)
            {
                int category;
                try { category = Convert.ToInt32(SafeGet(_categories, i)); }
                catch { continue; }
                if (targetCategories.Contains(category))
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<int> GetAnimationCategories(object animation)
        {
            HashSet<int> result = new HashSet<int>();
            IList categories = ReflectionAccess.GetMemberValue(animation, "lstCategory", "categories") as IList;
            if (categories == null)
            {
                return result;
            }

            for (int i = 0; i < categories.Count; i++)
            {
                object entry = SafeGet(categories, i);
                object raw = ReflectionAccess.GetMemberValue(entry, "category");
                int value;
                try { value = Convert.ToInt32(raw); }
                catch { continue; }
                if (value >= 0)
                {
                    result.Add(value);
                }
            }
            return result;
        }

        private static int FindSharedCategory(object point, HashSet<int> targetCategories)
        {
            IList pointCategories = ReflectionAccess.GetMemberValue(point, "category", "_categorys") as IList;
            if (pointCategories == null || targetCategories == null)
            {
                return -1;
            }
            for (int i = 0; i < pointCategories.Count; i++)
            {
                int value;
                try { value = Convert.ToInt32(SafeGet(pointCategories, i)); }
                catch { continue; }
                if (targetCategories.Contains(value))
                {
                    return value;
                }
            }
            return -1;
        }

        private Vector3 ResolveCurrentHPosition()
        {
            Component female = SafeGet(_femaleList, 0) as Component;
            if (female != null)
            {
                return female.transform.position;
            }
            object init = ReflectionAccess.GetMemberValue(_hSceneProc, "initPos");
            if (init is Vector3)
            {
                return (Vector3)init;
            }
            return Vector3.zero;
        }

        private static PointCandidate FindNearest(List<PointCandidate> candidates, Vector3 origin)
        {
            PointCandidate best = null;
            float bestDistance = Single.MaxValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                PointCandidate candidate = candidates[i];
                float distance = (candidate.Position - origin).sqrMagnitude;
                if (best == null || distance < bestDistance)
                {
                    best = candidate;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static Vector3 GetPointWorldPosition(object point)
        {
            Component component = point as Component;
            if (component == null)
            {
                return Vector3.zero;
            }

            MethodInfo moveOffset = ReflectionAccess.FindMethod(point.GetType(), "MoveOffset", 0);
            MethodInfo resetPosition = ReflectionAccess.FindMethod(point.GetType(), "ResetPosition", 0);
            if (moveOffset == null || resetPosition == null)
            {
                return component.transform.position;
            }

            PreparePointBackup(point);
            try
            {
                moveOffset.Invoke(point, null);
                return component.transform.position;
            }
            catch
            {
                return component.transform.position;
            }
            finally
            {
                try { resetPosition.Invoke(point, null); }
                catch { }
            }
        }

        private void RefreshCachedMembers()
        {
            if (_hSceneProc == null)
            {
                return;
            }
            _map = ReflectionAccess.GetMemberValue(_hSceneProc, "map");
            _femaleList = ReflectionAccess.GetMemberValue(_hSceneProc, "lstFemale", "females") as IList;
            _categories = ReflectionAccess.GetMemberValue(_hSceneProc, "categorys", "categories") as IList;
            _allAnimationLists = ReflectionAccess.GetMemberValue(_hSceneProc, "lstAnimInfo", "animationLists") as IList;
            if (_changeCategoryMethod == null)
            {
                _changeCategoryMethod = ReflectionAccess.FindMethod(_hSceneProc.GetType(), "ChangeCategory", 2);
            }
#if KKS
            EnsureKksNativePatches();
            CaptureKksNativePointState(_hSceneProc);
#endif
        }

        private GameObject LoadHPointRoot()
        {
            int mapNo = ReadInt(_map, "no");
            if (mapNo < 0)
            {
                return null;
            }

            Type globalMethod = ReflectionAccess.FindLoadedType("GlobalMethod");
            MethodInfo loadGeneric = FindGenericStaticMethod(globalMethod, "LoadAllFolder", 2);
            if (loadGeneric == null)
            {
                return null;
            }

            MethodInfo load = loadGeneric.MakeGenericMethod(typeof(GameObject));
            IList values = load.Invoke(null, new object[] { "h/common/", "HPoint_" + mapNo }) as IList;
            if (values == null || values.Count == 0)
            {
                return null;
            }

            GameObject prefab = values[values.Count - 1] as GameObject;
            if (prefab == null)
            {
                return null;
            }
            return UnityEngine.Object.Instantiate(prefab) as GameObject;
        }

        private bool CategoryHasAnyNormalAnimation(int categoryId)
        {
            if (_allAnimationLists == null)
            {
                return true;
            }
            for (int modeIndex = 0; modeIndex <= 2 && modeIndex < _allAnimationLists.Count; modeIndex++)
            {
                IList list = SafeGet(_allAnimationLists, modeIndex) as IList;
                if (list == null)
                {
                    continue;
                }
                for (int i = 0; i < list.Count; i++)
                {
                    object animation = SafeGet(list, i);
                    IList categories = ReflectionAccess.GetMemberValue(animation, "lstCategory", "categories") as IList;
                    if (ContainsCategoryValue(categories, categoryId))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool IsExperienceAvailable(object point)
        {
            int requirement = ReadInt(point, "Experience");
            if (requirement <= 0)
            {
                return true;
            }

            object flags = ReflectionAccess.GetMemberValue(_hSceneProc, "flags", "flag", "hFlag");
            IList heroines = ReflectionAccess.GetMemberValue(flags, "lstHeroine", "heroines") as IList;
            object heroine = SafeGet(heroines, 0);
            object experience = ReflectionAccess.GetMemberValue(heroine, "HExperience", "hExperience");
            if (experience == null)
            {
                return true;
            }
            try { return Convert.ToInt32(experience) > 0; }
            catch { return true; }
        }

        private static bool ContainsCategory(object point, int categoryId)
        {
            IList categories = ReflectionAccess.GetMemberValue(point, "category", "_categorys") as IList;
            return ContainsCategoryValue(categories, categoryId);
        }

        private static bool ContainsCategoryValue(IList categories, int categoryId)
        {
            if (categories == null)
            {
                return false;
            }
            for (int i = 0; i < categories.Count; i++)
            {
                object entry = SafeGet(categories, i);
                object raw = ReflectionAccess.GetMemberValue(entry, "category");
                if (raw == null)
                {
                    raw = entry;
                }
                int value;
                try { value = Convert.ToInt32(raw); }
                catch { continue; }
                if (value == categoryId)
                {
                    return true;
                }
            }
            return false;
        }

        private static HashSet<int> CollectOmittedPointIds(Component[] components)
        {
            HashSet<int> result = new HashSet<int>();
            if (components == null)
            {
                return result;
            }

            for (int i = 0; i < components.Length; i++)
            {
                Component component = components[i];
                if (component == null || !String.Equals(component.GetType().Name,
                    "HPointOmitObject", StringComparison.Ordinal))
                {
                    continue;
                }

                IList omitted = ReflectionAccess.GetMemberValue(component, "list") as IList;
                if (omitted == null)
                {
                    continue;
                }
                for (int j = 0; j < omitted.Count; j++)
                {
                    GameObject point = SafeGet(omitted, j) as GameObject;
                    if (point != null)
                    {
                        result.Add(point.GetInstanceID());
                    }
                }
            }
            return result;
        }

        private static void PreparePointBackup(object point)
        {
            Component component = point as Component;
            if (component == null)
            {
                return;
            }
            ReflectionAccess.SetMemberValue(point, component.transform.position, "backupPos");
            ReflectionAccess.SetMemberValue(point, component.transform.eulerAngles, "backupAngle");
        }


        private static string DescribeAnimation(object animation)
        {
            string name = ReflectionAccess.NameOf(
                ReflectionAccess.GetMemberValue(animation, "nameAnimation", "name", "Name"));
            int id = ReadInt(animation, "id");
            object mode = ReflectionAccess.GetMemberValue(animation, "mode");
            return ReflectionAccess.NameOf(mode) + " / " + name + " [ID " + id + "]";
        }

        private static string ReadUnityName(object target)
        {
            UnityEngine.Object unityObject = target as UnityEngine.Object;
            return unityObject == null ? "-" : unityObject.name;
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

        private static Type ResolveHPointType()
        {
            return ReflectionAccess.FindLoadedType("H.HPointData") ?? ReflectionAccess.FindLoadedType("HPointData");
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

        private static object SafeGet(IList list, int index)
        {
            if (list == null || index < 0 || index >= list.Count)
            {
                return null;
            }
            try { return list[index]; }
            catch { return null; }
        }

        private static bool ContainsSpecialCategory(IList categories)
        {
            if (categories == null)
            {
                return false;
            }
            for (int i = 0; i < categories.Count; i++)
            {
                int category;
                try { category = Convert.ToInt32(SafeGet(categories, i)); }
                catch { continue; }
                if (category >= 1000)
                {
                    return true;
                }
            }
            return false;
        }

        private static MethodInfo FindGenericStaticMethod(Type type, string name, int parameterCount)
        {
            if (type == null)
            {
                return null;
            }
            const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (Type current = type; current != null; current = current.BaseType)
            {
                MethodInfo[] methods;
                try { methods = current.GetMethods(Flags); }
                catch { continue; }
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    if (String.Equals(method.Name, name, StringComparison.Ordinal) &&
                        method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1 &&
                        method.GetParameters().Length == parameterCount)
                    {
                        return method;
                    }
                }
            }
            return null;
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

        private void LogDebug(string message)
        {
            if (_log != null && _config.DebugMode.Value)
            {
                _log.LogInfo("AutoKiss Flow H-scene flow diagnostic: " + message);
            }
        }

        private void LogInfo(string message)
        {
            if (_log != null)
            {
                _log.LogInfo("AutoKiss Flow H-scene flow: " + message);
            }
        }

        private static void DestroyRoot(GameObject root)
        {
            if (root == null)
            {
                return;
            }
            try { UnityEngine.Object.Destroy(root); }
            catch { }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
#if KKS
            if (ReferenceEquals(HScenePointPatchGate.Observer, this))
            {
                HScenePointPatchGate.Observer = null;
            }
            try { if (_harmony != null) _harmony.UnpatchSelf(); }
            catch { }
#endif
            Invalidate();
        }
    }
}
