using System;
using System.Collections.Generic;
using Game.Economy;
using UnityEngine;

namespace IndustrialZones
{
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
            ResourceInEditor[] allowedResources)
        {
            PrefabName = prefabName;
            DisplayName = displayName;
            Description = description;
            IconUri = $"coui://industrialzones/{iconFileName}";
            FillColor = fillColor;
            EdgeColor = edgeColor;
            PriorityOffset = priorityOffset;
            IsWarehouseOnly = isWarehouseOnly;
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

        public static readonly ZoneDefinition[] Definitions =
        {
            new ZoneDefinition(
                prefabName: "IndustrialZones_Manufacturing",
                displayName: "Industrial (Manufacturing)",
                description: "Zones manufacturing factories only. Warehouses and storage facilities will not spawn here.",
                iconFileName: "Manufacturing.svg",
                fillColor: new Color(0.85f, 0.42f, 0.15f, 0.65f),
                edgeColor: new Color(0.97f, 0.72f, 0.47f, 0.90f),
                priorityOffset: 10,
                isWarehouseOnly: false,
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
                allowedResources: AllStorageResources),

            new ZoneDefinition(
                prefabName: "IndustrialZones_Agriculture",
                displayName: "Agriculture Manufacturing",
                description: "Zones manufacturing factories only for Food, Convenience Food, Beverages, Meals, and Textiles.",
                iconFileName: "Agriculture.svg",
                fillColor: new Color(0.49f, 0.63f, 0.16f, 0.65f),
                edgeColor: new Color(0.85f, 0.98f, 0.62f, 0.90f),
                priorityOffset: 30,
                isWarehouseOnly: false,
                allowedResources: AgricultureResources),

            new ZoneDefinition(
                prefabName: "IndustrialZones_Forestry",
                displayName: "Forestry Manufacturing",
                description: "Zones manufacturing factories only for Timber, Paper, and Furniture.",
                iconFileName: "Forestry.svg",
                fillColor: new Color(0.16f, 0.48f, 0.27f, 0.65f),
                edgeColor: new Color(0.53f, 0.94f, 0.67f, 0.90f),
                priorityOffset: 40,
                isWarehouseOnly: false,
                allowedResources: ForestryResources),

            new ZoneDefinition(
                prefabName: "IndustrialZones_Oil",
                displayName: "Oil & Chemical Manufacturing",
                description: "Zones manufacturing factories only for Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics.",
                iconFileName: "Oil.svg",
                fillColor: new Color(0.42f, 0.24f, 0.51f, 0.65f),
                edgeColor: new Color(0.85f, 0.71f, 1.00f, 0.90f),
                priorityOffset: 50,
                isWarehouseOnly: false,
                allowedResources: OilResources),

            new ZoneDefinition(
                prefabName: "IndustrialZones_Ore",
                displayName: "Ore & Metal Manufacturing",
                description: "Zones manufacturing factories only for Minerals, Concrete, Steel, Metals, Machinery, and Vehicles.",
                iconFileName: "Ore.svg",
                fillColor: new Color(0.65f, 0.29f, 0.22f, 0.65f),
                edgeColor: new Color(0.99f, 0.65f, 0.65f, 0.90f),
                priorityOffset: 60,
                isWarehouseOnly: false,
                allowedResources: OreResources),
        };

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
