using System;
using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Economy;
using Game.Prefabs;
using Game.Zones;
using Unity.Collections;
using Unity.Entities;
using AreaType = Game.Zones.AreaType;

namespace IndustrialZones
{
    /// <summary>
    /// Registers the 6 specialized industrial ZonePrefab brushes inside the Zones -> Industrial toolbar.
    /// Does not clone BuildingPrefabs: all placed zones and spawned buildings remain 100% vanilla prefabs
    /// so saved cities remain completely safe even if the mod is later unsubscribed.
    /// </summary>
    public partial class IndustrialZoneRegistrationSystem : GameSystemBase
    {
        private PrefabSystem m_PrefabSystem;
        private EntityQuery m_CreatedZoneQuery;
        private EntityQuery m_AllZoneQuery;

        private ZonePrefab m_TemplateZone;
        private readonly Dictionary<string, ZonePrefab> m_CustomZones = new Dictionary<string, ZonePrefab>(StringComparer.Ordinal);
        private readonly Dictionary<ushort, byte> m_ZoneIndexToSectorId = new Dictionary<ushort, byte>();

        public ZoneType VanillaIndustrialZoneType { get; private set; }
        public Entity VanillaIndustrialZoneEntity { get; private set; }
        public bool IsReady { get; private set; }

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
        }

        protected override void OnUpdate()
        {
            if (m_CustomZones.Count == 0 && (!m_CreatedZoneQuery.IsEmptyIgnoreFilter || !m_AllZoneQuery.IsEmptyIgnoreFilter))
            {
                TryCreateCustomZones();
            }

            if (m_CustomZones.Count > 0 && !IsReady)
            {
                RefreshZoneTypeCache();
            }
        }

        public bool TryGetSectorId(ZoneType zoneType, out byte sectorId)
        {
            if (!IsReady && m_CustomZones.Count > 0)
            {
                RefreshZoneTypeCache();
            }
            return m_ZoneIndexToSectorId.TryGetValue(zoneType.m_Index, out sectorId);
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
                // Keep vanilla Industrial fill & edge colors
                clonedZone.m_Color = template.m_Color;
                clonedZone.m_Edge = template.m_Edge;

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

                if (m_PrefabSystem.AddPrefab(clonedZone))
                {
                    m_CustomZones[def.PrefabName] = clonedZone;
                    Mod.log.Info($"Registered custom UI zone brush '{def.PrefabName}' ({def.DisplayName}).");
                }
                else
                {
                    Mod.log.Warn($"Failed to register custom zone brush '{def.PrefabName}'.");
                }
            }
        }

        private void RefreshZoneTypeCache()
        {
            if (m_TemplateZone == null)
                return;

            Entity vanillaEnt = m_PrefabSystem.GetEntity(m_TemplateZone);
            if (vanillaEnt == Entity.Null || !EntityManager.HasComponent<ZoneData>(vanillaEnt))
                return;

            ZoneData vanillaData = EntityManager.GetComponentData<ZoneData>(vanillaEnt);
            if (vanillaData.m_ZoneType.Equals(ZoneType.None))
                return;

            VanillaIndustrialZoneEntity = vanillaEnt;
            VanillaIndustrialZoneType = vanillaData.m_ZoneType;

            m_ZoneIndexToSectorId.Clear();
            bool allResolved = true;
            for (int i = 0; i < ZoneCatalog.Definitions.Length; i++)
            {
                ZoneDefinition def = ZoneCatalog.Definitions[i];
                if (!m_CustomZones.TryGetValue(def.PrefabName, out var customZone))
                {
                    allResolved = false;
                    continue;
                }

                Entity customEnt = m_PrefabSystem.GetEntity(customZone);
                if (customEnt == Entity.Null || !EntityManager.HasComponent<ZoneData>(customEnt))
                {
                    allResolved = false;
                    continue;
                }

                ZoneData zData = EntityManager.GetComponentData<ZoneData>(customEnt);
                if (zData.m_ZoneType.Equals(ZoneType.None))
                {
                    allResolved = false;
                    continue;
                }

                m_ZoneIndexToSectorId[zData.m_ZoneType.m_Index] = (byte)(i + 1);
            }

            if (allResolved && m_ZoneIndexToSectorId.Count > 0)
            {
                IsReady = true;
                Mod.log.Info($"Cached {m_ZoneIndexToSectorId.Count} custom zone types mapped cleanly to vanilla Industrial Manufacturing (index {VanillaIndustrialZoneType.m_Index}).");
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
    }
}

