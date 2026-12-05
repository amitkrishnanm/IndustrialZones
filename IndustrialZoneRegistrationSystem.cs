using System;
using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Economy;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using AreaType = Game.Zones.AreaType;

namespace IndustrialZones
{
    /// <summary>
    /// Runs in PrefabUpdate before PrefabInitializeSystem so our custom ZonePrefabs and cloned
    /// industrial/warehouse BuildingPrefabs go through vanilla CS2 initialization cleanly, including
    /// UI registration in Zones -> Industrial, ZoneSystem color assignment, and BuildingSpawnGroupData.
    /// </summary>
    public partial class IndustrialZoneRegistrationSystem : GameSystemBase
    {
        private PrefabSystem m_PrefabSystem;
        private EntityQuery m_CreatedZoneQuery;
        private EntityQuery m_AllZoneQuery;
        private EntityQuery m_CreatedBuildingQuery;
        private EntityQuery m_AllBuildingQuery;

        private ZonePrefab m_TemplateZone;
        private readonly Dictionary<string, ZonePrefab> m_CustomZones = new Dictionary<string, ZonePrefab>(StringComparer.Ordinal);
        private readonly HashSet<PrefabBase> m_ProcessedSourceBuildings = new HashSet<PrefabBase>();
        private readonly HashSet<PrefabBase> m_CustomClonePrefabs = new HashSet<PrefabBase>();
        private bool m_NeedsInitialBuildingBackfill;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();

            m_CreatedZoneQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<ZoneData>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                },
            });

            m_AllZoneQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<ZoneData>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                },
            });

            m_CreatedBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<BuildingData>(),
                    ComponentType.ReadOnly<SpawnableBuildingData>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<SignatureBuildingData>(),
                },
            });

            m_AllBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<PrefabData>(),
                    ComponentType.ReadOnly<BuildingData>(),
                    ComponentType.ReadOnly<SpawnableBuildingData>(),
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<SignatureBuildingData>(),
                },
            });
        }

        protected override void OnUpdate()
        {
            bool hasCreatedZones = !m_CreatedZoneQuery.IsEmptyIgnoreFilter;
            bool hasCreatedBuildings = !m_CreatedBuildingQuery.IsEmptyIgnoreFilter;

            if (!hasCreatedZones && !hasCreatedBuildings && !m_NeedsInitialBuildingBackfill)
            {
                return;
            }

            if (m_CustomZones.Count == 0)
            {
                TryCreateCustomZones();
                if (m_CustomZones.Count == 0)
                {
                    return;
                }
                m_NeedsInitialBuildingBackfill = true;
            }

            int addedClones = 0;
            var newBuildingLabels = new Dictionary<string, string>(StringComparer.Ordinal);

            if (m_NeedsInitialBuildingBackfill)
            {
                m_NeedsInitialBuildingBackfill = false;
                addedClones += ProcessBuildingQuery(m_AllBuildingQuery, newBuildingLabels);
            }
            else if (hasCreatedBuildings)
            {
                addedClones += ProcessBuildingQuery(m_CreatedBuildingQuery, newBuildingLabels);
            }

            if (newBuildingLabels.Count > 0)
            {
                ModLocalization.RegisterDynamicEntries(newBuildingLabels);
            }

            if (addedClones > 0)
            {
                Mod.log.Info($"Registered {addedClones} cloned industrial/warehouse building prefabs across {m_CustomZones.Count} custom zones.");
            }
        }

        private void TryCreateCustomZones()
        {
            ZonePrefab template = FindTemplateIndustrialZone();
            if (template == null)
            {
                return;
            }

            m_TemplateZone = template;

            int basePriority = 30;
            if (template.TryGet<UIObject>(out var templateUi))
            {
                basePriority = templateUi.m_Priority;
            }

            for (int i = 0; i < ZoneCatalog.Definitions.Length; i++)
            {
                ZoneDefinition def = ZoneCatalog.Definitions[i];
                if (m_CustomZones.ContainsKey(def.PrefabName))
                {
                    continue;
                }

                ZonePrefab clonedZone = (ZonePrefab)template.Clone(def.PrefabName);
                clonedZone.Remove<ObsoleteIdentifiers>();
                clonedZone.m_AreaType = AreaType.Industrial;
                clonedZone.m_Office = false;
                clonedZone.m_Color = def.FillColor;
                clonedZone.m_Edge = def.EdgeColor;

                // Keep ZonePrefab unlock progression matching vanilla Industrial (UIObject group & Unlockable preserved)
                ZoneProperties zoneProps = clonedZone.AddOrGetComponent<ZoneProperties>();
                zoneProps.m_AllowedInput = null;
                zoneProps.m_AllowedSold = Array.Empty<ResourceInEditor>();
                if (def.IsWarehouseOnly)
                {
                    zoneProps.m_AllowedManufactured = Array.Empty<ResourceInEditor>();
                    zoneProps.m_AllowedStored = def.AllowedResources;
                }
                else
                {
                    zoneProps.m_AllowedManufactured = def.AllowedResources;
                    zoneProps.m_AllowedStored = Array.Empty<ResourceInEditor>();
                }

                UIObject uiObj = clonedZone.AddOrGetComponent<UIObject>();
                if (templateUi != null)
                {
                    uiObj.m_Group = templateUi.m_Group;
                }
                uiObj.m_Priority = basePriority + def.PriorityOffset;
                uiObj.m_Icon = def.IconUri;
                uiObj.m_IsDebugObject = false;

                m_CustomClonePrefabs.Add(clonedZone);
                if (m_PrefabSystem.AddPrefab(clonedZone))
                {
                    m_CustomZones[def.PrefabName] = clonedZone;
                    Mod.log.Info($"Registered custom zone prefab '{def.PrefabName}' ({def.DisplayName}).");
                }
                else
                {
                    Mod.log.Warn($"Failed to register custom zone prefab '{def.PrefabName}'.");
                }
            }
        }

        private ZonePrefab FindTemplateIndustrialZone()
        {
            using NativeArray<PrefabData> zonePrefabs = m_AllZoneQuery.ToComponentDataArray<PrefabData>(Allocator.Temp);
            ZonePrefab bestMatch = null;

            for (int i = 0; i < zonePrefabs.Length; i++)
            {
                if (!m_PrefabSystem.TryGetPrefab<ZonePrefab>(zonePrefabs[i], out var zonePrefab) ||
                    zonePrefab == null ||
                    zonePrefab.m_AreaType != AreaType.Industrial ||
                    zonePrefab.m_Office ||
                    ZoneCatalog.IsCustomZoneName(zonePrefab.name))
                {
                    continue;
                }

                bool hasUiGroup = zonePrefab.TryGet<UIObject>(out var uiObj) && uiObj.m_Group != null;
                bool hasMfg = zonePrefab.TryGet<ZoneProperties>(out var zProps) &&
                              EconomyUtils.GetResources(zProps.m_AllowedManufactured, Resource.NoResource) != Resource.NoResource;

                if (hasUiGroup && hasMfg)
                {
                    // Prefer vanilla "Industrial Manufacturing" by exact name if present
                    if (string.Equals(zonePrefab.name, "Industrial Manufacturing", StringComparison.OrdinalIgnoreCase))
                    {
                        return zonePrefab;
                    }
                    if (bestMatch == null)
                    {
                        bestMatch = zonePrefab;
                    }
                }
            }

            return bestMatch;
        }

        private int ProcessBuildingQuery(EntityQuery query, Dictionary<string, string> buildingLabels)
        {
            if (query.IsEmptyIgnoreFilter)
            {
                return 0;
            }

            int clonesAdded = 0;
            using NativeArray<PrefabData> prefabDataArray = query.ToComponentDataArray<PrefabData>(Allocator.Temp);

            for (int i = 0; i < prefabDataArray.Length; i++)
            {
                if (!m_PrefabSystem.TryGetPrefab<BuildingPrefab>(prefabDataArray[i], out var buildingPrefab) || buildingPrefab == null)
                {
                    continue;
                }

                if (m_CustomClonePrefabs.Contains(buildingPrefab) || !m_ProcessedSourceBuildings.Add(buildingPrefab))
                {
                    continue;
                }

                if (buildingPrefab.Has<PlaceholderBuilding>() || buildingPrefab.Has<SignatureBuilding>())
                {
                    continue;
                }

                if (!buildingPrefab.TryGet<SpawnableBuilding>(out var spawnable) || spawnable.m_ZoneType == null)
                {
                    continue;
                }

                ZonePrefab sourceZone = spawnable.m_ZoneType;
                if (sourceZone.m_AreaType != AreaType.Industrial ||
                    sourceZone.m_Office ||
                    ZoneCatalog.IsCustomZoneName(sourceZone.name))
                {
                    continue;
                }

                if (!TryClassifyBuilding(buildingPrefab, sourceZone, out bool isWarehouse, out Resource allowedMfg, out Resource allowedStored))
                {
                    continue;
                }

                for (int d = 0; d < ZoneCatalog.Definitions.Length; d++)
                {
                    ZoneDefinition def = ZoneCatalog.Definitions[d];
                    if (!m_CustomZones.TryGetValue(def.PrefabName, out var targetZone) || targetZone == null)
                    {
                        continue;
                    }

                    if (def.IsWarehouseOnly)
                    {
                        if (!isWarehouse)
                        {
                            continue;
                        }

                        Resource storedOverlap = allowedStored & def.AllowedMask;
                        if (storedOverlap == Resource.NoResource)
                        {
                            continue;
                        }

                        if (TryCloneBuildingForZone(buildingPrefab, targetZone, isWarehouseZone: true, Resource.NoResource, storedOverlap, out var clonedName))
                        {
                            clonesAdded++;
                            RecordBuildingLocalization(buildingPrefab.name, clonedName, buildingLabels);
                        }
                    }
                    else
                    {
                        if (isWarehouse)
                        {
                            continue;
                        }

                        Resource mfgOverlap = allowedMfg & def.AllowedMask;
                        if (mfgOverlap == Resource.NoResource)
                        {
                            continue;
                        }

                        if (TryCloneBuildingForZone(buildingPrefab, targetZone, isWarehouseZone: false, mfgOverlap, Resource.NoResource, out var clonedName))
                        {
                            clonesAdded++;
                            RecordBuildingLocalization(buildingPrefab.name, clonedName, buildingLabels);
                        }
                    }
                }
            }

            return clonesAdded;
        }

        private static bool TryClassifyBuilding(
            BuildingPrefab buildingPrefab,
            ZonePrefab sourceZone,
            out bool isWarehouse,
            out Resource allowedMfg,
            out Resource allowedStored)
        {
            if (buildingPrefab.TryGet<BuildingProperties>(out var bProps))
            {
                allowedMfg = EconomyUtils.GetResources(bProps.m_AllowedManufactured, Resource.NoResource);
                allowedStored = EconomyUtils.GetResources(bProps.m_AllowedStored, Resource.NoResource);
            }
            else if (sourceZone.TryGet<ZoneProperties>(out var zProps))
            {
                allowedMfg = EconomyUtils.GetResources(zProps.m_AllowedManufactured, Resource.NoResource);
                allowedStored = EconomyUtils.GetResources(zProps.m_AllowedStored, Resource.NoResource);
            }
            else
            {
                allowedMfg = Resource.NoResource;
                allowedStored = Resource.NoResource;
            }

            isWarehouse = allowedStored != Resource.NoResource;
            return isWarehouse || allowedMfg != Resource.NoResource;
        }

        private bool TryCloneBuildingForZone(
            BuildingPrefab sourceBuilding,
            ZonePrefab targetZone,
            bool isWarehouseZone,
            Resource mfgOverlap,
            Resource storedOverlap,
            out string clonedName)
        {
            clonedName = $"{targetZone.name}__{sourceBuilding.name}";

            BuildingPrefab clonedBuilding = (BuildingPrefab)sourceBuilding.Clone(clonedName);
            clonedBuilding.Remove<ObsoleteIdentifiers>();
            if (!clonedBuilding.TryGet<SpawnableBuilding>(out var clonedSpawnable))
            {
                return false;
            }

            clonedSpawnable.m_ZoneType = targetZone;

            // Ensure BuildingProperties does not re-enable warehouses in manufacturing zones or leaked resources in sector zones
            if (isWarehouseZone)
            {
                BuildingProperties props = clonedBuilding.AddOrGetComponent<BuildingProperties>();
                props.m_AllowedManufactured = Array.Empty<ResourceInEditor>();
                props.m_AllowedStored = ZoneCatalog.MaskToEditorArray(storedOverlap);
                props.m_AllowedSold = Array.Empty<ResourceInEditor>();
                if (props.m_SpaceMultiplier <= 0f && targetZone.TryGet<ZoneProperties>(out var zProps))
                {
                    props.m_SpaceMultiplier = zProps.m_SpaceMultiplier;
                }
            }
            else if (clonedBuilding.TryGet<BuildingProperties>(out var existingBProps))
            {
                existingBProps.m_AllowedStored = Array.Empty<ResourceInEditor>();
                existingBProps.m_AllowedManufactured = ZoneCatalog.MaskToEditorArray(mfgOverlap);
            }

            m_CustomClonePrefabs.Add(clonedBuilding);
            if (!m_PrefabSystem.AddPrefab(clonedBuilding))
            {
                m_CustomClonePrefabs.Remove(clonedBuilding);
                return false;
            }

            return true;
        }

        private static void RecordBuildingLocalization(
            string sourcePrefabName,
            string clonedPrefabName,
            Dictionary<string, string> buildingLabels)
        {
            string sourceKey = $"Assets.NAME[{sourcePrefabName}]";
            string clonedKey = $"Assets.NAME[{clonedPrefabName}]";
            string resolvedName = ModLocalization.TryGetGameLocaleValue(sourceKey, out string localized)
                ? localized
                : sourcePrefabName;
            buildingLabels[clonedKey] = resolvedName;

            string sourceDescKey = $"Assets.DESCRIPTION[{sourcePrefabName}]";
            string clonedDescKey = $"Assets.DESCRIPTION[{clonedPrefabName}]";
            if (ModLocalization.TryGetGameLocaleValue(sourceDescKey, out string localizedDesc))
            {
                buildingLabels[clonedDescKey] = localizedDesc;
            }
        }
    }
}
