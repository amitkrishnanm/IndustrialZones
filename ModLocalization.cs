using System;
using System.Collections.Generic;
using Colossal;
using Colossal.Localization;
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

            RegisterSource(manager, entries);
        }

        public static void RegisterSettings(Setting setting)
        {
            var manager = GameManager.instance?.localizationManager;
            if (manager == null || setting == null)
            {
                return;
            }

            var entries = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [setting.GetSettingsLocaleID()] = "Better Industrial Zoning",
                [setting.GetOptionTabLocaleID(Setting.kSection)] = "General",
                [setting.GetOptionGroupLocaleID(Setting.kToolbarGroup)] = "Toolbar Display",
                [setting.GetOptionGroupLocaleID(Setting.kFilterGroup)] = "Visible Zone Types",
                [setting.GetOptionGroupLocaleID(Setting.kSimulationGroup)] = "Simulation",

                [setting.GetOptionLabelLocaleID(nameof(Setting.ManufacturingMode))] = "Manufacturing Zones",
                [setting.GetOptionDescLocaleID(nameof(Setting.ManufacturingMode))] =
                    "Choose how Manufacturing brushes appear in the Industrial zoning toolbar: Hidden, General Only, Light & Heavy Manufacturing, By Category, or Specific Items (1 by 1). Can be mixed independently with Warehouse Zones.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.WarehouseMode))] = "Warehouse Zones",
                [setting.GetOptionDescLocaleID(nameof(Setting.WarehouseMode))] =
                    "Choose how Warehouse / storage brushes appear in the Industrial zoning toolbar: Hidden, General Only, By Category, or Specific Items (1 by 1). Can be mixed independently with Manufacturing Zones.",

                [setting.GetEnumValueLocaleID(ManufacturingDisplayMode.Hidden)] = "Hidden",
                [setting.GetEnumValueLocaleID(ManufacturingDisplayMode.GeneralOnly)] = "General Only",
                [setting.GetEnumValueLocaleID(ManufacturingDisplayMode.LightAndHeavy)] = "Light & Heavy Manufacturing",
                [setting.GetEnumValueLocaleID(ManufacturingDisplayMode.ByCategory)] = "By Category (Sectors)",
                [setting.GetEnumValueLocaleID(ManufacturingDisplayMode.ByItem)] = "Specific Items (1 by 1)",

                [setting.GetEnumValueLocaleID(ZoneGroupDisplayMode.Hidden)] = "Hidden",
                [setting.GetEnumValueLocaleID(ZoneGroupDisplayMode.GeneralOnly)] = "General Only",
                [setting.GetEnumValueLocaleID(ZoneGroupDisplayMode.ByCategory)] = "By Category (Sectors)",
                [setting.GetEnumValueLocaleID(ZoneGroupDisplayMode.ByItem)] = "Specific Items (1 by 1)",

                [setting.GetOptionLabelLocaleID(nameof(Setting.IncludeGeneralBrushes))] = "Include General Brushes in Other Modes",
                [setting.GetOptionDescLocaleID(nameof(Setting.IncludeGeneralBrushes))] =
                    "When Manufacturing or Warehouse Zones is set to Light & Heavy, By Category, or Specific Items (1 by 1), also keep the generic Industrial (Manufacturing) / Industrial (Warehouses) brush visible.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.IncludeLightHeavyManufacturing))] = "Include Light & Heavy Manufacturing",
                [setting.GetOptionDescLocaleID(nameof(Setting.IncludeLightHeavyManufacturing))] =
                    "Keep Light Manufacturing (chimney-free, low pollution, clean goods) and Heavy Manufacturing (smokestack, heavy/chemical goods) visible in General, By Category, and Specific Items modes.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.DisableWarehouseGroundPollution))] = "Disable Ground Pollution on Warehouses",
                [setting.GetOptionDescLocaleID(nameof(Setting.DisableWarehouseGroundPollution))] =
                    "Sets ground pollution output to zero for all warehouse buildings (both existing and newly built). Existing ground pollution in the soil fades out over time.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.WarehouseAirPollution))] = "Warehouse Air Pollution",
                [setting.GetOptionDescLocaleID(nameof(Setting.WarehouseAirPollution))] =
                    "Choose air pollution output for all warehouse buildings (both existing and newly built): Default (Vanilla), Low, or Zero.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.WarehouseNoisePollution))] = "Warehouse Noise Pollution",
                [setting.GetOptionDescLocaleID(nameof(Setting.WarehouseNoisePollution))] =
                    "Choose noise pollution output for all warehouse buildings (both existing and newly built): Default (Vanilla), Low, or Zero.",

                [setting.GetOptionLabelLocaleID(nameof(Setting.LightManufacturingPollution))] = "Light Manufacturing Pollution",
                [setting.GetOptionDescLocaleID(nameof(Setting.LightManufacturingPollution))] =
                    "Choose ground, air, and noise pollution output for Light Manufacturing buildings: Default (Vanilla), Low (kept within the Low pollution band), or Zero (no pollution).",

                [setting.GetEnumValueLocaleID(WarehousePollutionLevel.Default)] = "Default (Vanilla)",
                [setting.GetEnumValueLocaleID(WarehousePollutionLevel.Low)] = "Low",
                [setting.GetEnumValueLocaleID(WarehousePollutionLevel.Zero)] = "Zero"
            };

            RegisterSource(manager, entries);
        }

        private static void RegisterSource(LocalizationManager manager, Dictionary<string, string> entries)
        {
            var source = new DictionaryLocaleSource(entries);
            s_RegisteredSources.Add(source);

            // Register under fallback locale so non-English clients also receive clean English strings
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
