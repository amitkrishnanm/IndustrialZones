using System;
using System.Collections.Generic;
using Game.Economy;
using UnityEngine;

namespace IndustrialZones
{
    internal enum ZoneTier
    {
        General,
        Category,
        Item
    }

    internal enum ManufacturingBuildingFilter
    {
        Any,
        LightNoChimney,
        HeavyChimneyOnly
    }

    internal sealed class ZoneDefinition
    {
        public string PrefabName { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string IconUri { get; }
        public Color FillColor { get; }
        public Color EdgeColor { get; }
        public int PriorityOffset { get; }
        public bool IsWarehouseOnly { get; }
        public ZoneTier Tier { get; }
        public ManufacturingBuildingFilter BuildingFilter { get; }
        public ResourceInEditor[] AllowedResources { get; }
        public Resource AllowedMask { get; }

        public ZoneDefinition(
            string prefabName,
            string displayName,
            string description,
            string iconFileName,
            Color fillColor,
            Color edgeColor,
            int priorityOffset,
            bool isWarehouseOnly,
            ZoneTier tier,
            ResourceInEditor[] allowedResources,
            ManufacturingBuildingFilter buildingFilter = ManufacturingBuildingFilter.Any)
        {
            PrefabName = prefabName;
            DisplayName = displayName;
            Description = description;
            IconUri = $"coui://industrialzones/{iconFileName}";
            FillColor = fillColor;
            EdgeColor = edgeColor;
            PriorityOffset = priorityOffset;
            IsWarehouseOnly = isWarehouseOnly;
            Tier = tier;
            BuildingFilter = buildingFilter;
            AllowedResources = allowedResources;
            AllowedMask = ComputeMask(allowedResources);
        }

        private static Resource ComputeMask(ResourceInEditor[] resources)
        {
            Resource mask = Resource.NoResource;
            if (resources == null)
                return mask;

            for (int i = 0; i < resources.Length; i++)
            {
                mask |= EconomyUtils.GetResource(resources[i]);
            }
            return mask;
        }
    }

    internal static class ZoneCatalog
    {
        private static readonly Color AgriFill = new Color(0.49f, 0.63f, 0.16f, 0.65f);
        private static readonly Color AgriEdge = new Color(0.85f, 0.98f, 0.62f, 0.90f);
        private static readonly Color ForestryFill = new Color(0.16f, 0.48f, 0.27f, 0.65f);
        private static readonly Color ForestryEdge = new Color(0.53f, 0.94f, 0.67f, 0.90f);
        private static readonly Color OilFill = new Color(0.42f, 0.24f, 0.51f, 0.65f);
        private static readonly Color OilEdge = new Color(0.85f, 0.71f, 1.00f, 0.90f);
        private static readonly Color OreFill = new Color(0.65f, 0.29f, 0.22f, 0.65f);
        private static readonly Color OreEdge = new Color(0.99f, 0.65f, 0.65f, 0.90f);

        // NOTE: Never include Extractor raw-material bits (Grain, Vegetables, Livestock, Cotton, Fish,
        // Wood, Oil, Ore, Coal, Stone) in m_AllowedManufactured — CS2's BuildingProperties attaches
        // ExtractorProperty whenever any extractor bit is set, which excludes the building from
        // IndustrialFindPropertySystem.m_FreePropertyQuery and leaves it permanently "Available for rent".
        public static readonly ResourceInEditor[] AllManufacturingResources =
        {
            ResourceInEditor.Food,
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Beverages,
            ResourceInEditor.Meals,
            ResourceInEditor.Textiles,
            ResourceInEditor.Timber,
            ResourceInEditor.Paper,
            ResourceInEditor.Furniture,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Electronics,
            ResourceInEditor.Minerals,
            ResourceInEditor.Concrete,
            ResourceInEditor.Steel,
            ResourceInEditor.Metals,
            ResourceInEditor.Machinery,
            ResourceInEditor.Vehicles,
        };

        public static readonly ResourceInEditor[] LightManufacturingResources =
        {
            ResourceInEditor.Food,
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Beverages,
            ResourceInEditor.Meals,
            ResourceInEditor.Textiles,
            ResourceInEditor.Furniture,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Electronics,
        };

        public static readonly ResourceInEditor[] HeavyManufacturingResources =
        {
            ResourceInEditor.Timber,
            ResourceInEditor.Paper,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Minerals,
            ResourceInEditor.Concrete,
            ResourceInEditor.Steel,
            ResourceInEditor.Metals,
            ResourceInEditor.Machinery,
            ResourceInEditor.Vehicles,
        };

        public static readonly ResourceInEditor[] AllStorageResources =
        {
            ResourceInEditor.Grain,
            ResourceInEditor.Livestock,
            ResourceInEditor.Vegetables,
            ResourceInEditor.Cotton,
            ResourceInEditor.Fish,
            ResourceInEditor.Food,
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Beverages,
            ResourceInEditor.Meals,
            ResourceInEditor.Textiles,
            ResourceInEditor.Wood,
            ResourceInEditor.Timber,
            ResourceInEditor.Paper,
            ResourceInEditor.Furniture,
            ResourceInEditor.Oil,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Electronics,
            ResourceInEditor.Ore,
            ResourceInEditor.Coal,
            ResourceInEditor.Stone,
            ResourceInEditor.Minerals,
            ResourceInEditor.Concrete,
            ResourceInEditor.Steel,
            ResourceInEditor.Metals,
            ResourceInEditor.Machinery,
            ResourceInEditor.Vehicles,
        };

        public static readonly ResourceInEditor[] AgricultureResources =
        {
            ResourceInEditor.Food,
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Beverages,
            ResourceInEditor.Meals,
            ResourceInEditor.Textiles,
        };

        public static readonly ResourceInEditor[] ForestryResources =
        {
            ResourceInEditor.Timber,
            ResourceInEditor.Paper,
            ResourceInEditor.Furniture,
        };

        public static readonly ResourceInEditor[] OilResources =
        {
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Electronics,
        };

        public static readonly ResourceInEditor[] OreResources =
        {
            ResourceInEditor.Minerals,
            ResourceInEditor.Concrete,
            ResourceInEditor.Steel,
            ResourceInEditor.Metals,
            ResourceInEditor.Machinery,
            ResourceInEditor.Vehicles,
        };

        public static readonly ResourceInEditor[] AgricultureWarehouseResources =
        {
            ResourceInEditor.Grain,
            ResourceInEditor.Livestock,
            ResourceInEditor.Vegetables,
            ResourceInEditor.Cotton,
            ResourceInEditor.Fish,
            ResourceInEditor.Food,
            ResourceInEditor.ConvenienceFood,
            ResourceInEditor.Beverages,
            ResourceInEditor.Meals,
            ResourceInEditor.Textiles,
        };

        public static readonly ResourceInEditor[] ForestryWarehouseResources =
        {
            ResourceInEditor.Wood,
            ResourceInEditor.Timber,
            ResourceInEditor.Paper,
            ResourceInEditor.Furniture,
        };

        public static readonly ResourceInEditor[] OilWarehouseResources =
        {
            ResourceInEditor.Oil,
            ResourceInEditor.Petrochemicals,
            ResourceInEditor.Chemicals,
            ResourceInEditor.Pharmaceuticals,
            ResourceInEditor.Plastics,
            ResourceInEditor.Electronics,
        };

        public static readonly ResourceInEditor[] OreWarehouseResources =
        {
            ResourceInEditor.Ore,
            ResourceInEditor.Coal,
            ResourceInEditor.Stone,
            ResourceInEditor.Minerals,
            ResourceInEditor.Concrete,
            ResourceInEditor.Steel,
            ResourceInEditor.Metals,
            ResourceInEditor.Machinery,
            ResourceInEditor.Vehicles,
        };

        public static readonly ZoneDefinition[] Definitions = BuildDefinitions();

        private static ZoneDefinition[] BuildDefinitions()
        {
            var list = new List<ZoneDefinition>(60)
            {
                // Indices 0..9 preserve SectorIds 1..10 for save compatibility
                new ZoneDefinition(
                    prefabName: "IndustrialZones_Manufacturing",
                    displayName: "Industrial (Manufacturing)",
                    description: "Zones manufacturing factories only. Warehouses and storage facilities will not spawn here.",
                    iconFileName: "Manufacturing.svg",
                    fillColor: new Color(0.85f, 0.42f, 0.15f, 0.65f),
                    edgeColor: new Color(0.97f, 0.72f, 0.47f, 0.90f),
                    priorityOffset: 10,
                    isWarehouseOnly: false,
                    tier: ZoneTier.General,
                    allowedResources: AllManufacturingResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Warehouses",
                    displayName: "Industrial (Warehouses)",
                    description: "Zones warehouses and freight storage only. Manufacturing factories will not spawn here.",
                    iconFileName: "Warehouses.svg",
                    fillColor: new Color(0.26f, 0.45f, 0.66f, 0.65f),
                    edgeColor: new Color(0.58f, 0.77f, 0.99f, 0.90f),
                    priorityOffset: 20,
                    isWarehouseOnly: true,
                    tier: ZoneTier.General,
                    allowedResources: AllStorageResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Agriculture",
                    displayName: "Agriculture Manufacturing",
                    description: "Zones manufacturing factories only for Food, Convenience Food, Beverages, Meals, and Textiles.",
                    iconFileName: "Agriculture.svg",
                    fillColor: AgriFill,
                    edgeColor: AgriEdge,
                    priorityOffset: 30,
                    isWarehouseOnly: false,
                    tier: ZoneTier.Category,
                    allowedResources: AgricultureResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Forestry",
                    displayName: "Forestry Manufacturing",
                    description: "Zones manufacturing factories only for Timber, Paper, and Furniture.",
                    iconFileName: "Forestry.svg",
                    fillColor: ForestryFill,
                    edgeColor: ForestryEdge,
                    priorityOffset: 40,
                    isWarehouseOnly: false,
                    tier: ZoneTier.Category,
                    allowedResources: ForestryResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Oil",
                    displayName: "Oil & Chemical Manufacturing",
                    description: "Zones manufacturing factories only for Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics.",
                    iconFileName: "Oil.svg",
                    fillColor: OilFill,
                    edgeColor: OilEdge,
                    priorityOffset: 50,
                    isWarehouseOnly: false,
                    tier: ZoneTier.Category,
                    allowedResources: OilResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Ore",
                    displayName: "Ore & Metal Manufacturing",
                    description: "Zones manufacturing factories only for Minerals, Concrete, Steel, Metals, Machinery, and Vehicles.",
                    iconFileName: "Ore.svg",
                    fillColor: OreFill,
                    edgeColor: OreEdge,
                    priorityOffset: 60,
                    isWarehouseOnly: false,
                    tier: ZoneTier.Category,
                    allowedResources: OreResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Warehouses_Agriculture",
                    displayName: "Agriculture Warehouses",
                    description: "Zones warehouses and freight storage only for Grain, Livestock, Vegetables, Cotton, Fish, Food, Convenience Food, Beverages, Meals, and Textiles.",
                    iconFileName: "AgricultureWarehouses.svg",
                    fillColor: AgriFill,
                    edgeColor: AgriEdge,
                    priorityOffset: 70,
                    isWarehouseOnly: true,
                    tier: ZoneTier.Category,
                    allowedResources: AgricultureWarehouseResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Warehouses_Forestry",
                    displayName: "Forestry Warehouses",
                    description: "Zones warehouses and freight storage only for Wood, Timber, Paper, and Furniture.",
                    iconFileName: "ForestryWarehouses.svg",
                    fillColor: ForestryFill,
                    edgeColor: ForestryEdge,
                    priorityOffset: 80,
                    isWarehouseOnly: true,
                    tier: ZoneTier.Category,
                    allowedResources: ForestryWarehouseResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Warehouses_Oil",
                    displayName: "Oil & Chemical Warehouses",
                    description: "Zones warehouses and freight storage only for Oil, Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics.",
                    iconFileName: "OilWarehouses.svg",
                    fillColor: OilFill,
                    edgeColor: OilEdge,
                    priorityOffset: 90,
                    isWarehouseOnly: true,
                    tier: ZoneTier.Category,
                    allowedResources: OilWarehouseResources),

                new ZoneDefinition(
                    prefabName: "IndustrialZones_Warehouses_Ore",
                    displayName: "Ore & Metal Warehouses",
                    description: "Zones warehouses and freight storage only for Ore, Coal, Stone, Minerals, Concrete, Steel, Metals, Machinery, and Vehicles.",
                    iconFileName: "OreWarehouses.svg",
                    fillColor: OreFill,
                    edgeColor: OreEdge,
                    priorityOffset: 100,
                    isWarehouseOnly: true,
                    tier: ZoneTier.Category,
                    allowedResources: OreWarehouseResources),
            };

            // SectorIds 11..29: per-item Manufacturing zones
            for (int i = 0; i < AllManufacturingResources.Length; i++)
            {
                ResourceInEditor res = AllManufacturingResources[i];
                string resLabel = FormatResourceLabel(res);
                GetSectorColors(res, out Color fill, out Color edge);
                list.Add(new ZoneDefinition(
                    prefabName: $"IndustrialZones_Mfg_{res}",
                    displayName: $"{resLabel} Manufacturing",
                    description: $"Zones manufacturing factories only for {resLabel}. Warehouses will not spawn here.",
                    iconFileName: $"Item_Mfg_{res}.svg",
                    fillColor: fill,
                    edgeColor: edge,
                    priorityOffset: 110 + i * 10,
                    isWarehouseOnly: false,
                    tier: ZoneTier.Item,
                    allowedResources: new[] { res }));
            }

            // SectorIds 30..58: per-item Warehouse zones
            for (int i = 0; i < AllStorageResources.Length; i++)
            {
                ResourceInEditor res = AllStorageResources[i];
                string resLabel = FormatResourceLabel(res);
                GetSectorColors(res, out Color fill, out Color edge);
                list.Add(new ZoneDefinition(
                    prefabName: $"IndustrialZones_Wh_{res}",
                    displayName: $"{resLabel} Warehouse",
                    description: $"Zones warehouses and freight storage only for {resLabel}. Manufacturing factories will not spawn here.",
                    iconFileName: $"Item_Wh_{res}.svg",
                    fillColor: fill,
                    edgeColor: edge,
                    priorityOffset: 310 + i * 10,
                    isWarehouseOnly: true,
                    tier: ZoneTier.Item,
                    allowedResources: new[] { res }));
            }

            // SectorIds 59..60: Light & Heavy Manufacturing (appended to preserve SectorIds 1..58 for save compatibility)
            list.Add(new ZoneDefinition(
                prefabName: "IndustrialZones_LightManufacturing",
                displayName: "Light Manufacturing",
                description: "Zones clean, low-pollution light manufacturing factories without chimneys (Food, Convenience Food, Beverages, Meals, Textiles, Furniture, Pharmaceuticals, and Electronics).",
                iconFileName: "LightManufacturing.svg",
                fillColor: new Color(0.16f, 0.56f, 0.49f, 0.65f),
                edgeColor: new Color(0.56f, 0.90f, 0.84f, 0.90f),
                priorityOffset: 15,
                isWarehouseOnly: false,
                tier: ZoneTier.General,
                allowedResources: LightManufacturingResources,
                buildingFilter: ManufacturingBuildingFilter.LightNoChimney));

            list.Add(new ZoneDefinition(
                prefabName: "IndustrialZones_HeavyManufacturing",
                displayName: "Heavy Manufacturing",
                description: "Zones heavy smokestack manufacturing factories (Timber, Paper, Petrochemicals, Chemicals, Plastics, Minerals, Concrete, Steel, Metals, Machinery, and Vehicles).",
                iconFileName: "HeavyManufacturing.svg",
                fillColor: new Color(0.66f, 0.24f, 0.09f, 0.65f),
                edgeColor: new Color(0.96f, 0.64f, 0.47f, 0.90f),
                priorityOffset: 18,
                isWarehouseOnly: false,
                tier: ZoneTier.General,
                allowedResources: HeavyManufacturingResources,
                buildingFilter: ManufacturingBuildingFilter.HeavyChimneyOnly));

            return list.ToArray();
        }

        private static string FormatResourceLabel(ResourceInEditor res)
        {
            return res == ResourceInEditor.ConvenienceFood ? "Convenience Food" : res.ToString();
        }

        private static void GetSectorColors(ResourceInEditor res, out Color fill, out Color edge)
        {
            switch (res)
            {
                case ResourceInEditor.Grain:
                case ResourceInEditor.Livestock:
                case ResourceInEditor.Vegetables:
                case ResourceInEditor.Cotton:
                case ResourceInEditor.Fish:
                case ResourceInEditor.Food:
                case ResourceInEditor.ConvenienceFood:
                case ResourceInEditor.Beverages:
                case ResourceInEditor.Meals:
                case ResourceInEditor.Textiles:
                    fill = AgriFill;
                    edge = AgriEdge;
                    break;

                case ResourceInEditor.Wood:
                case ResourceInEditor.Timber:
                case ResourceInEditor.Paper:
                case ResourceInEditor.Furniture:
                    fill = ForestryFill;
                    edge = ForestryEdge;
                    break;

                case ResourceInEditor.Oil:
                case ResourceInEditor.Petrochemicals:
                case ResourceInEditor.Chemicals:
                case ResourceInEditor.Pharmaceuticals:
                case ResourceInEditor.Plastics:
                case ResourceInEditor.Electronics:
                    fill = OilFill;
                    edge = OilEdge;
                    break;

                default:
                    fill = OreFill;
                    edge = OreEdge;
                    break;
            }
        }

        public static bool ShouldShowInToolbar(ZoneDefinition def, Setting settings)
        {
            if (settings == null)
            {
                return def.Tier != ZoneTier.Item;
            }

            if (def.IsWarehouseOnly)
            {
                switch (settings.WarehouseMode)
                {
                    case ZoneGroupDisplayMode.Hidden:
                        return false;
                    case ZoneGroupDisplayMode.GeneralOnly:
                        return def.Tier == ZoneTier.General;
                    case ZoneGroupDisplayMode.ByCategory:
                        return def.Tier == ZoneTier.Category ||
                               (def.Tier == ZoneTier.General && settings.IncludeGeneralBrushes);
                    case ZoneGroupDisplayMode.ByItem:
                        return def.Tier == ZoneTier.Item ||
                               (def.Tier == ZoneTier.General && settings.IncludeGeneralBrushes);
                    default:
                        return def.Tier != ZoneTier.Item;
                }
            }

            ManufacturingDisplayMode mfgMode = settings.ManufacturingMode;
            if (mfgMode == ManufacturingDisplayMode.Hidden)
            {
                return false;
            }

            if (def.BuildingFilter != ManufacturingBuildingFilter.Any)
            {
                return mfgMode == ManufacturingDisplayMode.LightAndHeavy || settings.IncludeLightHeavyManufacturing;
            }

            switch (mfgMode)
            {
                case ManufacturingDisplayMode.GeneralOnly:
                    return def.Tier == ZoneTier.General;
                case ManufacturingDisplayMode.LightAndHeavy:
                    return def.Tier == ZoneTier.General && settings.IncludeGeneralBrushes;
                case ManufacturingDisplayMode.ByCategory:
                    return def.Tier == ZoneTier.Category ||
                           (def.Tier == ZoneTier.General && settings.IncludeGeneralBrushes);
                case ManufacturingDisplayMode.ByItem:
                    return def.Tier == ZoneTier.Item ||
                           (def.Tier == ZoneTier.General && settings.IncludeGeneralBrushes);
                default:
                    return def.Tier != ZoneTier.Item;
            }
        }

        private static readonly HashSet<string> s_CustomZoneNames = BuildCustomZoneNames();

        private static HashSet<string> BuildCustomZoneNames()
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < Definitions.Length; i++)
            {
                names.Add(Definitions[i].PrefabName);
            }
            return names;
        }

        public static bool IsCustomZoneName(string name)
        {
            return !string.IsNullOrEmpty(name) && s_CustomZoneNames.Contains(name);
        }

        public static bool TryGetDefinition(byte sectorId, out ZoneDefinition def)
        {
            int idx = sectorId - 1;
            if (idx >= 0 && idx < Definitions.Length)
            {
                def = Definitions[idx];
                return true;
            }
            def = null;
            return false;
        }

        public static ResourceInEditor[] MaskToEditorArray(Resource mask)
        {
            if (mask == Resource.NoResource)
                return Array.Empty<ResourceInEditor>();

            var list = new List<ResourceInEditor>();
            for (int i = 0; i < AllStorageResources.Length; i++)
            {
                ResourceInEditor editorRes = AllStorageResources[i];
                if ((mask & EconomyUtils.GetResource(editorRes)) != Resource.NoResource)
                {
                    list.Add(editorRes);
                }
            }
            return list.ToArray();
        }
    }
}
