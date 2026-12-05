using System;
using System.Collections.Generic;
using Colossal;
using Game.SceneFlow;

namespace IndustrialZones
{
    internal static class ModLocalization
    {
        private static readonly List<IDictionarySource> s_RegisteredSources = new List<IDictionarySource>();

        public static void RegisterBaseZones()
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null)
            {
                return;
            }

            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < ZoneCatalog.Definitions.Length; i++)
            {
                ZoneDefinition def = ZoneCatalog.Definitions[i];
                entries[$"Assets.NAME[{def.PrefabName}]"] = def.DisplayName;
                entries[$"Assets.DESCRIPTION[{def.PrefabName}]"] = def.Description;
            }

            var source = new DictionaryLocaleSource(entries);
            s_RegisteredSources.Add(source);

            // Register under fallback locale so non-English clients also receive clean English zone titles
            manager.AddSource(manager.fallbackLocaleId, source);
            if (!string.Equals(manager.activeLocaleId, manager.fallbackLocaleId, StringComparison.OrdinalIgnoreCase))
            {
                manager.AddSource(manager.activeLocaleId, source);
            }
        }

        public static void RegisterDynamicEntries(Dictionary<string, string> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                return;
            }

            var manager = GameManager.instance?.localizationManager;
            if (manager == null)
            {
                return;
            }

            var source = new DictionaryLocaleSource(entries);
            s_RegisteredSources.Add(source);
            manager.AddSource(manager.fallbackLocaleId, source);
            if (!string.Equals(manager.activeLocaleId, manager.fallbackLocaleId, StringComparison.OrdinalIgnoreCase))
            {
                manager.AddSource(manager.activeLocaleId, source);
            }
        }

        public static bool TryGetGameLocaleValue(string key, out string value)
        {
            value = null;
            try
            {
                var dict = GameManager.instance?.localizationManager?.activeDictionary;
                return dict != null && dict.TryGetValue(key, out value) && !string.IsNullOrEmpty(value);
            }
            catch
            {
                return false;
            }
        }

        public static void UnloadAll()
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager != null)
            {
                for (int i = 0; i < s_RegisteredSources.Count; i++)
                {
                    IDictionarySource src = s_RegisteredSources[i];
                    manager.RemoveSource(manager.fallbackLocaleId, src);
                    if (!string.Equals(manager.activeLocaleId, manager.fallbackLocaleId, StringComparison.OrdinalIgnoreCase))
                    {
                        manager.RemoveSource(manager.activeLocaleId, src);
                    }
                }
            }
            s_RegisteredSources.Clear();
        }

        private sealed class DictionaryLocaleSource : IDictionarySource
        {
            private readonly Dictionary<string, string> m_Entries;

            public DictionaryLocaleSource(Dictionary<string, string> entries)
            {
                m_Entries = entries;
            }

            public IEnumerable<KeyValuePair<string, string>> ReadEntries(
                IList<IDictionaryEntryError> errors,
                Dictionary<string, int> indexCounts)
            {
                return m_Entries;
            }

            public void Unload()
            {
            }
        }
    }
}
