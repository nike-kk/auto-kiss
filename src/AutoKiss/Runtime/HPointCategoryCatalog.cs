// AutoKiss source file: HPointCategoryCatalog.cs
// Purpose: Resolves user-friendly H-point category names such as Standing or Laying to vanilla category IDs.
// Notes: The source of truth for semantic categories is the game's HPointToggle list. The separate two-digit location number is a physical-point ordinal and is not resolved here.

using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;

namespace AutoKiss
{
    internal static class HPointCategoryCatalog
    {
        internal const string DefaultUiValue = "Standing";
        internal const string DefaultNumberUiValue = "00";

        // HPointMove uses semantic categories such as 寝/立ち/壁 to filter the available physical
        // H points. AutoKiss Flow exposes those categories here and keeps the displayed two-digit
        // point ordinal as a separate selector.
        internal static readonly string[] NamedUiValues = new string[]
        {
            "Laying",
            "Standing",
            "Seated",
            "Backless chair",
            "Couch",
            "Backless couch",
            "Classroom Desk",
            "Desk",
            "Wall",
            "Pool",
            "Desk Sitting",
            "Desk Squatting",
            "Bookshelf Caress",
            "Under Desk Caress",
            "Pool Titjob",
            "Pool Doggy",
            "Fence Doggy",
            "Fence Lifting",
            "Hanging",
            "Bondage Cowgirl"
        };

        internal static readonly string[] NumberUiValues = BuildNumberUiValues();

        private static string[] BuildNumberUiValues()
        {
            string[] result = new string[30];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = i.ToString("00");
            }
            return result;
        }

        private const int MaxLoadAttempts = 12;
        private static readonly TimeSpan LoadRetryDelay = TimeSpan.FromSeconds(0.25);
        private static readonly object Sync = new object();
        private static readonly Dictionary<int, string> Names = new Dictionary<int, string>();
        private static bool _loaded;
        private static int _loadAttempts;
        private static DateTime _lastLoadAttemptUtc = DateTime.MinValue;

        internal static bool TryResolve(string token, ManualLogSource log, out int categoryId, out string label)
        {
            categoryId = -1;
            label = token ?? "";
            if (String.IsNullOrEmpty(token))
            {
                return false;
            }

            string trimmed = token.Trim();

            // Resolve semantic HPointMove category labels from the game's HPointToggle table.
            // The separate 00-29 physical-point ordinal never enters this resolver.
            EnsureLoaded(log);
            lock (Sync)
            {
                foreach (KeyValuePair<int, string> entry in Names)
                {
                    if (Matches(entry.Value, trimmed))
                    {
                        categoryId = entry.Key;
                        label = entry.Value + " [category " + entry.Key + "]";
                        return true;
                    }
                }
            }

            // Low-level numeric IDs remain available only through an explicit "category:<id>"
            // token; ordinary two-digit values belong to the separate physical-point selector.
            const string CategoryPrefix = "category:";
            if (trimmed.StartsWith(CategoryPrefix, StringComparison.OrdinalIgnoreCase))
            {
                int numeric;
                if (Int32.TryParse(trimmed.Substring(CategoryPrefix.Length).Trim(), out numeric))
                {
                    categoryId = numeric;
                    label = Describe(numeric);
                    return true;
                }
            }

            if (IsTwoDigitDisplayLabel(trimmed))
            {
                return false;
            }

            // Fall back to the known base table only when the game's HPointToggle list is not yet
            // available. This keeps first-scene startup usable without making the hard-coded IDs
            // the primary source of truth.
            return TryResolveBuiltIn(trimmed, out categoryId, out label);
        }

        internal static string Describe(int categoryId)
        {
            lock (Sync)
            {
                string name;
                if (Names.TryGetValue(categoryId, out name))
                {
                    return name + " [category " + categoryId + "]";
                }
            }
            return "category " + categoryId;
        }


        private static bool TryResolveBuiltIn(string token, out int categoryId, out string label)
        {
            categoryId = -1;
            label = token ?? "";
            string[] names = new string[]
            {
                "寝", "立ち", "椅子", "背もたれ無し椅子", "長椅子",
                "背もたれ無し長椅子", "教室机", "机", "壁", "プール内立ち",
                "机座り愛撫", "机しゃがみ愛撫", "本棚愛撫", "机下愛撫",
                "プールパイズリ", "プールバック", "フェンス後背位",
                "フェンス掴まり駅弁", "吊るし", "男縛り騎乗位"
            };

            for (int i = 0; i < names.Length; i++)
            {
                if (Matches(names[i], token))
                {
                    categoryId = i;
                    label = names[i] + " [category " + i + "]";
                    return true;
                }
            }
            return false;
        }

        private static void EnsureLoaded(ManualLogSource log)
        {
            lock (Sync)
            {
                if (_loaded || _loadAttempts >= MaxLoadAttempts)
                {
                    return;
                }
                DateTime now = DateTime.UtcNow;
                if (_loadAttempts > 0 && now - _lastLoadAttemptUtc < LoadRetryDelay)
                {
                    return;
                }
                _loadAttempts++;
                _lastLoadAttemptUtc = now;
            }

            try
            {
                Type globalMethod = ReflectionAccess.FindLoadedType("GlobalMethod");
                MethodInfo load = ReflectionAccess.FindMethod(globalMethod, "LoadAllListText", 3);
                if (load == null)
                {
                    load = ReflectionAccess.FindMethod(globalMethod, "LoadAllListText", 2);
                }
                if (load == null)
                {
                    return;
                }

                object[] args = load.GetParameters().Length == 3
                    ? new object[] { "h/list/", "HPointToggle", null }
                    : new object[] { "h/list/", "HPointToggle" };
                string text = load.Invoke(null, args) as string;
                if (String.IsNullOrEmpty(text))
                {
                    return;
                }

                Dictionary<int, string> loadedNames = new Dictionary<int, string>();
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
                    if (!Int32.TryParse(columns[0], out id))
                    {
                        continue;
                    }
                    loadedNames[id] = columns[1].Trim();
                }

                if (loadedNames.Count == 0)
                {
                    return;
                }

                lock (Sync)
                {
                    Names.Clear();
                    foreach (KeyValuePair<int, string> entry in loadedNames)
                    {
                        Names[entry.Key] = entry.Value;
                    }
                    _loaded = true;
                }
                if (log != null)
                {
                    log.LogInfo("AutoKiss Flow H-point category catalog: loaded " +
                        loadedNames.Count + " HPointToggle labels from the running game.");
                }
            }
            catch (Exception ex)
            {
                if (log != null)
                {
                    log.LogWarning("AutoKiss Flow H-point category catalog could not be loaded: " +
                        ex.GetType().Name + ": " + ex.Message);
                }
            }
        }

        private static bool IsTwoDigitDisplayLabel(string value)
        {
            return value != null && value.Length == 2 &&
                value[0] >= '0' && value[0] <= '9' &&
                value[1] >= '0' && value[1] <= '9';
        }

        private static bool Matches(string gameName, string token)
        {
            if (String.IsNullOrEmpty(gameName) || String.IsNullOrEmpty(token))
            {
                return false;
            }
            if (String.Equals(gameName.Trim(), token.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string normalized = token.Trim().Replace(" ", "").Replace("-", "").Replace("_", "");
            string alias = EnglishAlias(gameName);
            if (!String.IsNullOrEmpty(alias))
            {
                string normalizedAlias = alias.Replace(" ", "").Replace("-", "").Replace("_", "");
                if (String.Equals(normalizedAlias, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            if (String.Equals(gameName, "寝", StringComparison.Ordinal) &&
                (String.Equals(normalized, "lying", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(normalized, "laying", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }
            return false;
        }

        private static string EnglishAlias(string japanese)
        {
            if (japanese == "寝") return "Laying";
            if (japanese == "立ち") return "Standing";
            if (japanese == "椅子") return "Seated";
            if (japanese == "背もたれ無し椅子") return "Backless chair";
            if (japanese == "長椅子") return "Couch";
            if (japanese == "背もたれ無し長椅子") return "Backless couch";
            if (japanese == "教室机") return "Classroom Desk";
            if (japanese == "机") return "Desk";
            if (japanese == "壁") return "Wall";
            if (japanese == "プール内立ち") return "Pool";
            if (japanese == "机座り愛撫") return "Desk Sitting";
            if (japanese == "机しゃがみ愛撫") return "Desk Squatting";
            if (japanese == "本棚愛撫") return "Bookshelf Caress";
            if (japanese == "机下愛撫") return "Under Desk Caress";
            if (japanese == "プールパイズリ") return "Pool Titjob";
            if (japanese == "プールバック") return "Pool Doggy";
            if (japanese == "フェンス後背位") return "Fence Doggy";
            if (japanese == "フェンス掴まり駅弁") return "Fence Lifting";
            if (japanese == "吊るし") return "Hanging";
            if (japanese == "男縛り騎乗位") return "Bondage Cowgirl";
            return null;
        }
    }
}
