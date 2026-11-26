// AutoHSetup source file: SonyuPositionCatalog.cs
// Purpose: Discovers Sonyu position IDs/names and draws the dynamic Configuration Manager selector.
// Notes: KK stores H animation lists as text assets, while KKS stores AnimationInfoData assets.
//        The catalog is loaded lazily once and HSceneProc data supplements it when available.

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace AutoKiss
{
    internal sealed class SonyuPositionInfo
    {
        internal SonyuPositionInfo(int id, string name)
        {
            Id = id;
            Name = String.IsNullOrEmpty(name) ? ("ID " + id) : name.Trim();
        }

        internal int Id { get; private set; }
        internal string Name { get; private set; }

        internal string DisplayName
        {
            get
            {
                if (Id == SonyuPositionCatalog.FirstAvailableId)
                {
                    return "First Available";
                }
                if (Id == SonyuPositionCatalog.MissionaryAutoId)
                {
                    return "Missionary / 正常位 (Auto)";
                }
                return Name + " [ID " + Id + "]";
            }
        }
    }

    internal static class SonyuPositionCatalog
    {
        // Negative values are AutoKiss-only selectors and can never collide with vanilla animation IDs.
        internal const int FirstAvailableId = -1;
        internal const int MissionaryAutoId = -2;

        private static readonly object Sync = new object();
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static readonly List<int> OrderedIds = new List<int>();
        private static readonly HashSet<int> CurrentAvailableIds = new HashSet<int>();
        private static bool _currentAvailabilityKnown;
        private static string _cachePath;
        private static bool _cacheInitialized;
        private static bool _cacheDirty;
        private static bool _gameCatalogLoaded;
        private static int _gameCatalogAttemptCount;
        private static float _nextGameCatalogAttemptAt;


        internal static void InitializeCache(string configFilePath, ManualLogSource log)
        {
            lock (Sync)
            {
                if (_cacheInitialized)
                {
                    return;
                }
                _cacheInitialized = true;
            }

            try
            {
                string directory = String.IsNullOrEmpty(configFilePath)
                    ? null
                    : Path.GetDirectoryName(configFilePath);
                if (String.IsNullOrEmpty(directory))
                {
                    return;
                }
#if KKS
                string fileName = "AutoHSetup.SonyuPositions.KKS.cache";
#else
                string fileName = "AutoHSetup.SonyuPositions.KK.cache";
#endif
                string path = Path.Combine(directory, fileName);
                lock (Sync)
                {
                    _cachePath = path;
                }
                LoadCache(path, log);
            }
            catch (Exception ex)
            {
                LogCatalogWarning(log, "cached position catalog could not be initialized: " +
                    ex.GetType().Name + ": " + ex.Message);
            }
        }

        internal static void EnsureGameCatalogLoaded(ManualLogSource log)
        {
            lock (Sync)
            {
                if (_gameCatalogLoaded || _gameCatalogAttemptCount >= 2 ||
                    Time.realtimeSinceStartup < _nextGameCatalogAttemptAt)
                {
                    return;
                }

                // Permit one delayed retry for an unusually early Configuration Manager open,
                // but never turn a missing catalog into recurring asset-bundle scans.
                _gameCatalogAttemptCount++;
                _nextGameCatalogAttemptAt = Time.realtimeSinceStartup + 5.0f;
            }

            try
            {
#if KKS
                int added = CaptureFromKksAnimationInfoData(log);
#else
                int added = CaptureFromKkAnimationInfoText(log);
#endif
                lock (Sync)
                {
                    _gameCatalogLoaded = added > 0 || Names.Count > 0;
                }
                if (added > 0)
                {
                    PersistCacheIfChanged(log);
                }

                if (log != null)
                {
                    if (added > 0)
                    {
                        log.LogInfo("AutoHSetup Sonyu catalog: loaded " + added +
                            " position IDs from the installed game's AnimationInfo_02 data.");
                    }
                    else
                    {
                        log.LogWarning("AutoHSetup Sonyu catalog: no AnimationInfo_02 position IDs were discovered; " +
                            "the catalog will be supplemented when an H scene becomes available.");
                    }
                }
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                LogCatalogWarning(log, "AnimationInfo_02 load failed: " + inner.GetType().Name + ": " + inner.Message);
            }
            catch (Exception ex)
            {
                LogCatalogWarning(log, "AnimationInfo_02 load failed: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        internal static void CaptureFromHSceneProc(object hSceneProc)
        {
            if (hSceneProc == null)
            {
                return;
            }

            IList allLists = ReflectionAccess.GetMemberValue(hSceneProc, "lstAnimInfo", "animationLists") as IList;
            IList useLists = ReflectionAccess.GetMemberValue(hSceneProc, "lstUseAnimInfo", "useAnimationLists") as IList;
            int allCount = CaptureListAtSonyuIndex(allLists);
            int useCount = CaptureListAtSonyuIndex(useLists);
            CaptureCurrentAvailability(useLists);

            // lstAnimInfo is the complete game-side catalog after HSceneProc has built its lists.
            // Once it is available, further global asset scans are unnecessary.
            if (allCount > 0)
            {
                lock (Sync)
                {
                    _gameCatalogLoaded = true;
                }
            }
            if (allCount > 0 || useCount > 0)
            {
                PersistCacheIfChanged(null);
            }
        }

        internal static SonyuPositionInfo[] Snapshot(ManualLogSource log)
        {
            EnsureGameCatalogLoaded(log);

            List<SonyuPositionInfo> result = new List<SonyuPositionInfo>();
            result.Add(new SonyuPositionInfo(MissionaryAutoId, "Missionary / 正常位 (Auto)"));
            result.Add(new SonyuPositionInfo(FirstAvailableId, "First Available"));

            List<int> ids;
            lock (Sync)
            {
                ids = new List<int>(OrderedIds);
            }

            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                string name;
                lock (Sync)
                {
                    if (!Names.TryGetValue(id, out name))
                    {
                        continue;
                    }
                }
                result.Add(new SonyuPositionInfo(id, name));
            }
            return result.ToArray();
        }

        internal static string Describe(int id, ManualLogSource log)
        {
            if (id == FirstAvailableId)
            {
                return "First Available";
            }
            if (id == MissionaryAutoId)
            {
                return "Missionary / 正常位 (Auto)";
            }

            EnsureGameCatalogLoaded(log);
            string name;
            lock (Sync)
            {
                if (Names.TryGetValue(id, out name))
                {
                    return name + " [ID " + id + "]";
                }
            }
            return "Unknown Sonyu position [ID " + id + "]";
        }

        internal static bool IsMissionaryName(string name)
        {
            if (String.IsNullOrEmpty(name))
            {
                return false;
            }
            return name.IndexOf("正常位", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Missionary", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal static bool GameCatalogLoaded
        {
            get
            {
                lock (Sync)
                {
                    return _gameCatalogLoaded;
                }
            }
        }

        internal static bool CurrentAvailabilityKnown
        {
            get
            {
                lock (Sync)
                {
                    return _currentAvailabilityKnown;
                }
            }
        }

        internal static bool TryGetCurrentAvailability(int id, out bool available)
        {
            lock (Sync)
            {
                if (!_currentAvailabilityKnown || id < 0)
                {
                    available = false;
                    return false;
                }
                available = CurrentAvailableIds.Contains(id);
                return true;
            }
        }

        internal static void ClearCurrentAvailability()
        {
            lock (Sync)
            {
                CurrentAvailableIds.Clear();
                _currentAvailabilityKnown = false;
            }
        }

#if KKS
        // KKS no longer stores AnimationInfo_02 as a tab-separated TextAsset. It uses
        // AnimationInfoData assets. This mirrors the vanilla/modding-tool load path without adding
        // a compile-time Assembly-CSharp dependency to AutoKiss.
        private static int CaptureFromKksAnimationInfoData(ManualLogSource log)
        {
            Type commonLib = ReflectionAccess.FindLoadedType("CommonLib");
            Type assetBundleCheck = ReflectionAccess.FindLoadedType("AssetBundleCheck");
            Type hFlag = ReflectionAccess.FindLoadedType("HFlag");
            Type animationInfoData = ReflectionAccess.FindLoadedType("AnimationInfoData");
            Type assetBundleManager = ReflectionAccess.FindLoadedType("AssetBundleManager");
            if (commonLib == null || assetBundleCheck == null || animationInfoData == null)
            {
                LogCatalogWarning(log, "KKS animation catalog types were not resolved.");
                return 0;
            }

            MethodInfo getBundles = ReflectionAccess.FindMethod(
                commonLib, "GetAssetBundleNameListFromPath", 1);
            MethodInfo isFile = ReflectionAccess.FindMethod(assetBundleCheck, "IsFile", 2);
            MethodInfo bundleCheck = ReflectionAccess.FindMethod(hFlag, "BundleCheck", 2);
            MethodInfo unload = ReflectionAccess.FindMethod(assetBundleManager, "UnloadAssetBundle", 2);
            MethodInfo loadGeneric = FindGenericStaticMethod(commonLib, "LoadAsset", 3);
            if (getBundles == null || isFile == null || loadGeneric == null)
            {
                LogCatalogWarning(log, "KKS AnimationInfoData loader methods were not resolved.");
                return 0;
            }

            MethodInfo load = loadGeneric.MakeGenericMethod(animationInfoData);
            IList bundleValues = getBundles.Invoke(null, new object[] { "h/list/" }) as IList;
            if (bundleValues == null || bundleValues.Count == 0)
            {
                return 0;
            }

            List<string> bundles = new List<string>();
            for (int i = 0; i < bundleValues.Count; i++)
            {
                string value = bundleValues[i] as string;
                if (!String.IsNullOrEmpty(value))
                {
                    bundles.Add(value);
                }
            }
            bundles.Sort();

            bool simulation = false;
            object simulationValue = ReflectionAccess.GetStaticMemberValue(assetBundleCheck, "IsSimulation");
            if (simulationValue != null)
            {
                try { simulation = Convert.ToBoolean(simulationValue); }
                catch { }
            }

            int added = 0;
            const string assetName = "AnimationInfo_02";
            for (int i = 0; i < bundles.Count; i++)
            {
                string bundle = bundles[i];
                bool exists;
                try { exists = Convert.ToBoolean(isFile.Invoke(null, new object[] { bundle, assetName })); }
                catch { continue; }
                if (!exists)
                {
                    continue;
                }

                if (!simulation && bundleCheck != null)
                {
                    bool permitted;
                    try { permitted = Convert.ToBoolean(bundleCheck.Invoke(null, new object[] { bundle, assetName })); }
                    catch { permitted = true; }
                    if (!permitted)
                    {
                        continue;
                    }
                }

                object data = null;
                try
                {
                    data = load.Invoke(null, new object[] { bundle, assetName, false });
                    added += CaptureFromAnimationInfoDataObject(data);
                }
                finally
                {
                    if (unload != null)
                    {
                        try { unload.Invoke(null, new object[] { bundle, true }); }
                        catch { }
                    }
                }
            }
            return added;
        }

        private static int CaptureFromAnimationInfoDataObject(object data)
        {
            if (data == null)
            {
                return 0;
            }

            IEnumerable parameters = ReflectionAccess.GetMemberValue(
                data, "param", "Param", "parameters") as IEnumerable;
            if (parameters == null)
            {
                return 0;
            }

            int added = 0;
            foreach (object parameter in parameters)
            {
                if (parameter == null)
                {
                    continue;
                }
                int id = ReadInt(parameter, "id");
                if (id < 0)
                {
                    continue;
                }
                string name = ReflectionAccess.NameOf(
                    ReflectionAccess.GetMemberValue(parameter, "nameAnimation", "name", "Name"));
                if (SetName(id, name))
                {
                    added++;
                }
            }
            return added;
        }
#else
        private static int CaptureFromKkAnimationInfoText(ManualLogSource log)
        {
            Type globalMethod = ReflectionAccess.FindLoadedType("GlobalMethod");
            MethodInfo load = ReflectionAccess.FindMethod(globalMethod, "LoadAllListText", 3);
            if (load == null)
            {
                load = ReflectionAccess.FindMethod(globalMethod, "LoadAllListText", 2);
            }
            if (load == null)
            {
                LogCatalogWarning(log, "GlobalMethod.LoadAllListText was not resolved.");
                return 0;
            }

            object[] args = load.GetParameters().Length == 3
                ? new object[] { "h/list/", "AnimationInfo_02", null }
                : new object[] { "h/list/", "AnimationInfo_02" };
            string text = load.Invoke(null, args) as string;
            return CaptureFromRawAnimationInfo(text);
        }

        private static int CaptureFromRawAnimationInfo(string text)
        {
            if (String.IsNullOrEmpty(text))
            {
                return 0;
            }

            int added = 0;
            string[] rows = text.Split('\n');
            for (int i = 0; i < rows.Length; i++)
            {
                string row = rows[i];
                if (String.IsNullOrEmpty(row))
                {
                    continue;
                }
                string[] columns = row.TrimEnd('\r').Split('\t');
                if (columns.Length < 2)
                {
                    continue;
                }

                int id;
                if (!Int32.TryParse(columns[1], out id))
                {
                    continue;
                }
                string name = columns[0];
                if (SetName(id, name))
                {
                    added++;
                }
            }
            return added;
        }
#endif

        private static int CaptureListAtSonyuIndex(IList lists)
        {
            if (lists == null || lists.Count <= 2)
            {
                return 0;
            }

            IList sonyu = null;
            try { sonyu = lists[2] as IList; }
            catch { }
            if (sonyu == null)
            {
                return 0;
            }

            int added = 0;
            for (int i = 0; i < sonyu.Count; i++)
            {
                object candidate = null;
                try { candidate = sonyu[i]; }
                catch { }
                if (candidate == null)
                {
                    continue;
                }

                int id = ReadInt(candidate, "id");
                if (id < 0)
                {
                    continue;
                }
                string name = ReflectionAccess.NameOf(
                    ReflectionAccess.GetMemberValue(candidate, "nameAnimation", "name", "Name"));
                if (SetName(id, name))
                {
                    added++;
                }
            }
            return added;
        }

        private static bool SetName(int id, string name)
        {
            if (id < 0)
            {
                return false;
            }
            string normalized = String.IsNullOrEmpty(name) || name == "-" ? ("ID " + id) : name.Trim();
            lock (Sync)
            {
                string previous;
                bool isNew = !Names.TryGetValue(id, out previous);
                bool changed = isNew || !String.Equals(previous, normalized, StringComparison.Ordinal);
                Names[id] = normalized;
                if (isNew)
                {
                    OrderedIds.Add(id);
                }
                if (changed)
                {
                    _cacheDirty = true;
                }
                return changed;
            }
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

        private static void CaptureCurrentAvailability(IList lists)
        {
            HashSet<int> available = new HashSet<int>();
            bool known = false;
            if (lists != null && lists.Count > 2)
            {
                IList sonyu = null;
                try { sonyu = lists[2] as IList; }
                catch { }
                if (sonyu != null)
                {
                    known = true;
                    for (int i = 0; i < sonyu.Count; i++)
                    {
                        object candidate = null;
                        try { candidate = sonyu[i]; }
                        catch { }
                        int id = ReadInt(candidate, "id");
                        if (id >= 0)
                        {
                            available.Add(id);
                        }
                    }
                }
            }

            lock (Sync)
            {
                CurrentAvailableIds.Clear();
                foreach (int id in available)
                {
                    CurrentAvailableIds.Add(id);
                }
                _currentAvailabilityKnown = known;
            }
        }

        private static void LoadCache(string path, ManualLogSource log)
        {
            if (String.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return;
            }

            int loaded = 0;
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (String.IsNullOrEmpty(line) || line[0] == '#')
                {
                    continue;
                }
                int tab = line.IndexOf('\t');
                if (tab <= 0 || tab + 1 >= line.Length)
                {
                    continue;
                }
                int id;
                if (!Int32.TryParse(line.Substring(0, tab), out id) || id < 0)
                {
                    continue;
                }
                string name;
                try
                {
                    byte[] bytes = Convert.FromBase64String(line.Substring(tab + 1));
                    name = Encoding.UTF8.GetString(bytes);
                }
                catch
                {
                    continue;
                }
                if (SetName(id, name))
                {
                    loaded++;
                }
            }

            lock (Sync)
            {
                _cacheDirty = false;
                if (Names.Count > 0)
                {
                    _gameCatalogLoaded = true;
                }
            }
            if (loaded > 0 && log != null)
            {
                log.LogInfo("AutoHSetup Sonyu catalog: restored " + loaded +
                    " cached position IDs from " + Path.GetFileName(path) + ".");
            }
        }

        private static void PersistCacheIfChanged(ManualLogSource log)
        {
            string path;
            List<KeyValuePair<int, string>> entries = new List<KeyValuePair<int, string>>();
            lock (Sync)
            {
                if (String.IsNullOrEmpty(_cachePath) || Names.Count == 0 || !_cacheDirty)
                {
                    return;
                }
                path = _cachePath;
                for (int i = 0; i < OrderedIds.Count; i++)
                {
                    int id = OrderedIds[i];
                    string name;
                    if (Names.TryGetValue(id, out name))
                    {
                        entries.Add(new KeyValuePair<int, string>(id, name));
                    }
                }
            }

            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!String.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                using (StreamWriter writer = new StreamWriter(path, false, new UTF8Encoding(false)))
                {
                    writer.WriteLine("# AutoHSetup Sonyu position catalog cache v1");
                    for (int i = 0; i < entries.Count; i++)
                    {
                        KeyValuePair<int, string> entry = entries[i];
                        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(entry.Value ?? ""));
                        writer.WriteLine(entry.Key + "\t" + encoded);
                    }
                }
                lock (Sync)
                {
                    _cacheDirty = false;
                }
                if (log != null)
                {
                    log.LogInfo("AutoHSetup Sonyu catalog: cached " + entries.Count +
                        " position IDs for future launches.");
                }
            }
            catch (Exception ex)
            {
                LogCatalogWarning(log, "position catalog cache write failed: " +
                    ex.GetType().Name + ": " + ex.Message);
            }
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

        private static void LogCatalogWarning(ManualLogSource log, string message)
        {
            if (log != null)
            {
                log.LogWarning("AutoHSetup Sonyu catalog: " + message);
            }
        }
    }

    // Configuration Manager has no native dynamic enum type, so the selected stable integer ID is
    // drawn as a compact paged chooser. Without Configuration Manager the raw integer config still
    // works and remains portable across translations.
    internal static class SonyuPositionSelector
    {
        private const int PageSize = 10;
        private static bool _expanded;
        private static int _page;

        internal static void Draw(ConfigEntryBase entry, ManualLogSource log)
        {
            ConfigEntry<int> target = entry as ConfigEntry<int>;
            if (target == null)
            {
                return;
            }

            SonyuPositionCatalog.EnsureGameCatalogLoaded(log);
            bool opening = false;
            string current = SonyuPositionCatalog.Describe(target.Value, log);

            if (GUILayout.Button((_expanded ? "▲ " : "▼ ") + current, GUILayout.ExpandWidth(true)))
            {
                _expanded = !_expanded;
                opening = _expanded;
            }

            if (!_expanded)
            {
                return;
            }

            SonyuPositionInfo[] positions = SonyuPositionCatalog.Snapshot(log);
            if (opening)
            {
                _page = FindPage(positions, target.Value);
            }

            int pageCount = Math.Max(1, (positions.Length + PageSize - 1) / PageSize);
            _page = Mathf.Clamp(_page, 0, pageCount - 1);
            int start = _page * PageSize;
            int end = Math.Min(positions.Length, start + PageSize);

            GUILayout.BeginVertical(GUI.skin.box);
            for (int i = start; i < end; i++)
            {
                SonyuPositionInfo position = positions[i];
                string prefix = position.Id == target.Value ? "[x] " : "";
                bool availableNow;
                if (SonyuPositionCatalog.TryGetCurrentAvailability(position.Id, out availableNow))
                {
                    prefix += availableNow ? "[+] " : "[-] ";
                }
                if (GUILayout.Button(prefix + position.DisplayName, GUILayout.ExpandWidth(true)))
                {
                    target.Value = position.Id;
                    _expanded = false;
                    break;
                }
            }

            if (_expanded && positions.Length <= 2 && !SonyuPositionCatalog.GameCatalogLoaded)
            {
                GUILayout.Label("Position catalog is not available yet. Enter an H scene once to discover it; AutoHSetup will cache the catalog for future launches.");
            }

            if (_expanded && SonyuPositionCatalog.CurrentAvailabilityKnown)
            {
                GUILayout.Label("Current H point: [+] available, [-] unavailable here. Unavailable selections use SonyuPositionFallback.");
            }

            if (_expanded && pageCount > 1)
            {
                bool outerEnabled = GUI.enabled;
                GUILayout.BeginHorizontal();
                GUI.enabled = outerEnabled && _page > 0;
                if (GUILayout.Button("< Previous"))
                {
                    _page--;
                }
                GUI.enabled = outerEnabled;
                GUILayout.Label((_page + 1) + " / " + pageCount, GUILayout.Width(52f));
                GUI.enabled = outerEnabled && _page + 1 < pageCount;
                if (GUILayout.Button("Next >"))
                {
                    _page++;
                }
                GUI.enabled = outerEnabled;
                GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }

        private static int FindPage(SonyuPositionInfo[] positions, int id)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                if (positions[i].Id == id)
                {
                    return i / PageSize;
                }
            }
            return 0;
        }
    }
}
