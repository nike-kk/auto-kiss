// AutoHSetup source file: HPositionCatalog.cs
// Purpose: Discovers Aibu/Houshi/Sonyu animation IDs and names for the initial-position selector.
// Notes: The stable config value is "mode:id". Catalog data is cached between launches and
//        current H-point availability is kept separately as transient runtime metadata.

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
    internal sealed class HPositionInfo
    {
        internal HPositionInfo(string key, int modeIndex, int id, string name)
        {
            Key = key;
            ModeIndex = modeIndex;
            Id = id;
            Name = String.IsNullOrEmpty(name) ? ("ID " + id) : name.Trim();
        }

        internal string Key { get; private set; }
        internal int ModeIndex { get; private set; }
        internal int Id { get; private set; }
        internal string Name { get; private set; }

        internal string DisplayName
        {
            get
            {
                if (String.Equals(Key, HPositionCatalog.GameDefaultKey, StringComparison.Ordinal))
                {
                    return "Game Default";
                }
                return HPositionCatalog.ModeLabel(ModeIndex) + " / " + Name + " [ID " + Id + "]";
            }
        }
    }

    internal static class HPositionCatalog
    {
        internal const string GameDefaultKey = "game-default";

        private static readonly object Sync = new object();
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly List<string> OrderedKeys = new List<string>();
        private static readonly HashSet<string> CurrentAvailableKeys = new HashSet<string>(StringComparer.Ordinal);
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
                string fileName = "AutoHSetup.HPositions.KKS.cache";
#else
                string fileName = "AutoHSetup.HPositions.KK.cache";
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
                LogCatalogWarning(log, "cached H-position catalog could not be initialized: " +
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
                        log.LogInfo("AutoHSetup H-position catalog: loaded " + added +
                            " Aibu/Houshi/Sonyu entries from the installed game.");
                    }
                    else
                    {
                        log.LogWarning("AutoHSetup H-position catalog: no global position entries were discovered; " +
                            "the catalog will be supplemented when an H scene becomes available.");
                    }
                }
            }
            catch (TargetInvocationException ex)
            {
                Exception inner = ex.InnerException ?? ex;
                LogCatalogWarning(log, "game catalog load failed: " + inner.GetType().Name + ": " + inner.Message);
            }
            catch (Exception ex)
            {
                LogCatalogWarning(log, "game catalog load failed: " + ex.GetType().Name + ": " + ex.Message);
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
            int allCount = CaptureNormalModeLists(allLists);
            int useCount = CaptureNormalModeLists(useLists);
            CaptureCurrentAvailability(useLists);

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

        internal static HPositionInfo[] Snapshot(ManualLogSource log)
        {
            EnsureGameCatalogLoaded(log);

            List<HPositionInfo> result = new List<HPositionInfo>();
            result.Add(new HPositionInfo(GameDefaultKey, -1, -1, "Game Default"));

            List<string> keys;
            lock (Sync)
            {
                keys = new List<string>(OrderedKeys);
            }

            keys.Sort(CompareKeys);
            for (int i = 0; i < keys.Count; i++)
            {
                int modeIndex;
                int id;
                if (!TryParseKey(keys[i], out modeIndex, out id))
                {
                    continue;
                }
                string name;
                lock (Sync)
                {
                    if (!Names.TryGetValue(keys[i], out name))
                    {
                        continue;
                    }
                }
                result.Add(new HPositionInfo(keys[i], modeIndex, id, name));
            }
            return result.ToArray();
        }

        internal static string Describe(string key, ManualLogSource log)
        {
            if (String.IsNullOrEmpty(key) || String.Equals(key, GameDefaultKey, StringComparison.Ordinal))
            {
                return "Game Default";
            }

            int modeIndex;
            int id;
            if (!TryParseKey(key, out modeIndex, out id))
            {
                return "Unknown H position [" + key + "]";
            }

            EnsureGameCatalogLoaded(log);
            string name;
            lock (Sync)
            {
                if (Names.TryGetValue(key, out name))
                {
                    return ModeLabel(modeIndex) + " / " + name + " [ID " + id + "]";
                }
            }
            return ModeLabel(modeIndex) + " / Unknown position [ID " + id + "]";
        }

        internal static string MakeKey(int modeIndex, int id)
        {
            return modeIndex.ToString() + ":" + id.ToString();
        }

        internal static bool TryParseKey(string key, out int modeIndex, out int id)
        {
            modeIndex = -1;
            id = -1;
            if (String.IsNullOrEmpty(key) || String.Equals(key, GameDefaultKey, StringComparison.Ordinal))
            {
                return false;
            }

            int colon = key.IndexOf(':');
            if (colon <= 0 || colon + 1 >= key.Length)
            {
                return false;
            }
            if (!Int32.TryParse(key.Substring(0, colon), out modeIndex) ||
                !Int32.TryParse(key.Substring(colon + 1), out id))
            {
                modeIndex = -1;
                id = -1;
                return false;
            }
            return modeIndex >= 0 && modeIndex <= 2 && id >= 0;
        }

        internal static string ModeLabel(int modeIndex)
        {
            switch (modeIndex)
            {
                case 0: return "Aibu (Tease)";
                case 1: return "Houshi (Serv)";
                case 2: return "Sonyu (Insert)";
                default: return "Mode " + modeIndex;
            }
        }

        internal static bool HasConcreteEntries
        {
            get
            {
                lock (Sync)
                {
                    return Names.Count > 0;
                }
            }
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

        internal static bool TryGetCurrentAvailability(string key, out bool available)
        {
            lock (Sync)
            {
                if (!_currentAvailabilityKnown || String.IsNullOrEmpty(key) ||
                    String.Equals(key, GameDefaultKey, StringComparison.Ordinal))
                {
                    available = false;
                    return false;
                }
                available = CurrentAvailableKeys.Contains(key);
                return true;
            }
        }

        internal static void ClearCurrentAvailability()
        {
            lock (Sync)
            {
                CurrentAvailableKeys.Clear();
                _currentAvailabilityKnown = false;
            }
        }

#if KKS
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

            MethodInfo getBundles = ReflectionAccess.FindMethod(commonLib, "GetAssetBundleNameListFromPath", 1);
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
            for (int modeIndex = 0; modeIndex <= 2; modeIndex++)
            {
                string assetName = "AnimationInfo_" + modeIndex.ToString("00");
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
                        added += CaptureFromAnimationInfoDataObject(data, modeIndex);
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
            }
            return added;
        }

        private static int CaptureFromAnimationInfoDataObject(object data, int modeIndex)
        {
            if (data == null)
            {
                return 0;
            }

            IEnumerable parameters = ReflectionAccess.GetMemberValue(data, "param", "Param", "parameters") as IEnumerable;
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
                if (SetName(modeIndex, id, name))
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

            int added = 0;
            for (int modeIndex = 0; modeIndex <= 2; modeIndex++)
            {
                string assetName = "AnimationInfo_" + modeIndex.ToString("00");
                object[] args = load.GetParameters().Length == 3
                    ? new object[] { "h/list/", assetName, null }
                    : new object[] { "h/list/", assetName };
                string text = load.Invoke(null, args) as string;
                added += CaptureFromRawAnimationInfo(text, modeIndex);
            }
            return added;
        }

        private static int CaptureFromRawAnimationInfo(string text, int modeIndex)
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
                if (SetName(modeIndex, id, columns[0]))
                {
                    added++;
                }
            }
            return added;
        }
#endif

        private static int CaptureNormalModeLists(IList lists)
        {
            if (lists == null)
            {
                return 0;
            }

            int added = 0;
            for (int modeIndex = 0; modeIndex <= 2 && modeIndex < lists.Count; modeIndex++)
            {
                IList modeList = null;
                try { modeList = lists[modeIndex] as IList; }
                catch { }
                if (modeList == null)
                {
                    continue;
                }

                for (int i = 0; i < modeList.Count; i++)
                {
                    object candidate = SafeGet(modeList, i);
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
                    if (SetName(modeIndex, id, name))
                    {
                        added++;
                    }
                }
            }
            return added;
        }

        private static void CaptureCurrentAvailability(IList lists)
        {
            HashSet<string> available = new HashSet<string>(StringComparer.Ordinal);
            bool known = false;
            if (lists != null)
            {
                for (int modeIndex = 0; modeIndex <= 2 && modeIndex < lists.Count; modeIndex++)
                {
                    IList modeList = null;
                    try { modeList = lists[modeIndex] as IList; }
                    catch { }
                    if (modeList == null)
                    {
                        continue;
                    }
                    known = true;
                    for (int i = 0; i < modeList.Count; i++)
                    {
                        object candidate = SafeGet(modeList, i);
                        int id = ReadInt(candidate, "id");
                        if (id >= 0)
                        {
                            available.Add(MakeKey(modeIndex, id));
                        }
                    }
                }
            }

            lock (Sync)
            {
                CurrentAvailableKeys.Clear();
                foreach (string key in available)
                {
                    CurrentAvailableKeys.Add(key);
                }
                _currentAvailabilityKnown = known;
            }
        }

        private static bool SetName(int modeIndex, int id, string name)
        {
            if (modeIndex < 0 || modeIndex > 2 || id < 0)
            {
                return false;
            }
            string key = MakeKey(modeIndex, id);
            string normalized = String.IsNullOrEmpty(name) || name == "-" ? ("ID " + id) : name.Trim();
            lock (Sync)
            {
                string previous;
                bool isNew = !Names.TryGetValue(key, out previous);
                bool changed = isNew || !String.Equals(previous, normalized, StringComparison.Ordinal);
                Names[key] = normalized;
                if (isNew)
                {
                    OrderedKeys.Add(key);
                }
                if (changed)
                {
                    _cacheDirty = true;
                }
                return changed;
            }
        }

        private static int CompareKeys(string left, string right)
        {
            int leftMode;
            int leftId;
            int rightMode;
            int rightId;
            if (!TryParseKey(left, out leftMode, out leftId)) return 1;
            if (!TryParseKey(right, out rightMode, out rightId)) return -1;
            int modeCompare = leftMode.CompareTo(rightMode);
            if (modeCompare != 0) return modeCompare;
            return leftId.CompareTo(rightId);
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
                string key = line.Substring(0, tab);
                int modeIndex;
                int id;
                if (!TryParseKey(key, out modeIndex, out id))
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
                if (SetName(modeIndex, id, name))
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
                log.LogInfo("AutoHSetup H-position catalog: restored " + loaded +
                    " cached entries from " + Path.GetFileName(path) + ".");
            }
        }

        private static void PersistCacheIfChanged(ManualLogSource log)
        {
            string path;
            List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
            lock (Sync)
            {
                if (String.IsNullOrEmpty(_cachePath) || Names.Count == 0 || !_cacheDirty)
                {
                    return;
                }
                path = _cachePath;
                for (int i = 0; i < OrderedKeys.Count; i++)
                {
                    string key = OrderedKeys[i];
                    string name;
                    if (Names.TryGetValue(key, out name))
                    {
                        entries.Add(new KeyValuePair<string, string>(key, name));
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
                    writer.WriteLine("# AutoHSetup H-position catalog cache v1");
                    for (int i = 0; i < entries.Count; i++)
                    {
                        KeyValuePair<string, string> entry = entries[i];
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
                    log.LogInfo("AutoHSetup H-position catalog: cached " + entries.Count +
                        " entries for future launches.");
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
                log.LogWarning("AutoHSetup H-position catalog: " + message);
            }
        }
    }

    internal static class HPositionSelector
    {
        private const int PageSize = 10;
        private static bool _expanded;
        private static int _page;

        internal static void Draw(ConfigEntryBase entry, ManualLogSource log)
        {
            ConfigEntry<string> target = entry as ConfigEntry<string>;
            if (target == null)
            {
                return;
            }

            HPositionCatalog.EnsureGameCatalogLoaded(log);
            bool opening = false;
            string current = HPositionCatalog.Describe(target.Value, log);

            if (GUILayout.Button((_expanded ? "▲ " : "▼ ") + current, GUILayout.ExpandWidth(true)))
            {
                _expanded = !_expanded;
                opening = _expanded;
            }

            if (!_expanded)
            {
                return;
            }

            HPositionInfo[] positions = HPositionCatalog.Snapshot(log);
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
                HPositionInfo position = positions[i];
                string prefix = String.Equals(position.Key, target.Value, StringComparison.Ordinal) ? "[x] " : "";
                bool availableNow;
                if (HPositionCatalog.TryGetCurrentAvailability(position.Key, out availableNow))
                {
                    prefix += availableNow ? "[+] " : "[-] ";
                }
                if (GUILayout.Button(prefix + position.DisplayName, GUILayout.ExpandWidth(true)))
                {
                    target.Value = position.Key;
                    _expanded = false;
                    break;
                }
            }

            if (_expanded && positions.Length <= 1 && !HPositionCatalog.GameCatalogLoaded)
            {
                GUILayout.Label("Position catalog is not available yet. Enter an H scene once to discover it; AutoHSetup will cache the catalog for future launches.");
            }

            if (_expanded && HPositionCatalog.CurrentAvailabilityKnown)
            {
                GUILayout.Label("Current H point: [+] available, [-] unavailable here. Unavailable selections use InitialHPositionFallback.");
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

        private static int FindPage(HPositionInfo[] positions, string key)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                if (String.Equals(positions[i].Key, key, StringComparison.Ordinal))
                {
                    return i / PageSize;
                }
            }
            return 0;
        }
    }
}
