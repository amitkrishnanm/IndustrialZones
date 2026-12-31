using System;
using System.Collections.Generic;
using System.Reflection;
using Colossal.Entities;
using Colossal.Serialization.Entities;
using Colossal.UI.Binding;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Prefabs;
using Game.Tools;
using Game.UI.InGame;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace IndustrialZones
{
    /// <summary>
    /// Applies Mod.Settings.LightManufacturingPollution per building instance via
    /// <see cref="PollutionEmitModifier"/> so Light Manufacturing sectors emit reduced
    /// pollution without mutating shared vanilla factory prefabs, and patches the
    /// building Info Panel's PollutionSection view so UI labels reflect the modifier.
    /// </summary>
    public partial class LightManufacturingPollutionSyncSystem : GameSystemBase
    {
        private static volatile bool s_SyncRequested = true;

        private IndustrialZoneRegistrationSystem m_RegistrationSystem;
        private PrefabSystem m_PrefabSystem;
        private SelectedInfoUISystem m_SelectedInfoUISystem;
        private PollutionSection m_PollutionSection;
        private EntityQuery m_BuildingQuery;
        private EntityQuery m_UIConfigQuery;
        private WarehousePollutionLevel? m_LastAppliedLevel;
        private bool m_ForceFullScan = true;
        private bool m_ProxyInstalled;

        private static readonly FieldInfo s_MiddleSectionsField =
            typeof(SelectedInfoUISystem).GetField("m_MiddleSections", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo s_SetBindingsDirtyMethod =
            typeof(SelectedInfoUISystem).GetMethod("SetBindingsDirty", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static void RequestSync()
        {
            s_SyncRequested = true;
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_RegistrationSystem = World.GetOrCreateSystemManaged<IndustrialZoneRegistrationSystem>();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_SelectedInfoUISystem = World.GetOrCreateSystemManaged<SelectedInfoUISystem>();
            m_PollutionSection = World.GetOrCreateSystemManaged<PollutionSection>();

            m_BuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<IndustrialBuildingSector>(),
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadWrite<PollutionEmitModifier>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });
            m_UIConfigQuery = GetEntityQuery(ComponentType.ReadOnly<UIPollutionConfigurationData>());
        }

        protected override void OnGameLoaded(Context serializationContext)
        {
            s_SyncRequested = true;
            m_ForceFullScan = true;
            TryInstallPollutionSectionProxy();
        }

        protected override void OnUpdate()
        {
            TryInstallPollutionSectionProxy();

            if (m_RegistrationSystem == null || !m_RegistrationSystem.IsReady || m_BuildingQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            WarehousePollutionLevel level = Mod.Settings != null
                ? Mod.Settings.LightManufacturingPollution
                : WarehousePollutionLevel.Low;

            bool fullScan = m_ForceFullScan || s_SyncRequested || !m_LastAppliedLevel.HasValue || m_LastAppliedLevel.Value != level;
            s_SyncRequested = false;
            m_ForceFullScan = false;
            m_LastAppliedLevel = level;

            TryGetUIThresholds(out UIPollutionThresholds groundThresholds, out UIPollutionThresholds airThresholds, out UIPollutionThresholds noiseThresholds);

            ComponentTypeHandle<IndustrialBuildingSector> sectorHandle = GetComponentTypeHandle<IndustrialBuildingSector>(true);
            ComponentTypeHandle<PrefabRef> prefabRefHandle = GetComponentTypeHandle<PrefabRef>(true);
            ComponentTypeHandle<PollutionEmitModifier> modifierHandle = GetComponentTypeHandle<PollutionEmitModifier>(false);
            ComponentLookup<PollutionData> pollutionLookup = GetComponentLookup<PollutionData>(true);
            uint lastVersion = LastSystemVersion;

            int updatedCount = 0;

            using (NativeArray<ArchetypeChunk> chunks = m_BuildingQuery.ToArchetypeChunkArray(Allocator.Temp))
            {
                for (int c = 0; c < chunks.Length; c++)
                {
                    ArchetypeChunk chunk = chunks[c];
                    if (!fullScan && !chunk.DidChange(ref sectorHandle, lastVersion))
                    {
                        continue;
                    }

                    NativeArray<IndustrialBuildingSector> sectors = chunk.GetNativeArray(ref sectorHandle);
                    NativeArray<PrefabRef> prefabRefs = chunk.GetNativeArray(ref prefabRefHandle);
                    NativeArray<PollutionEmitModifier> modifiers = chunk.GetNativeArray(ref modifierHandle);

                    for (int i = 0; i < chunk.Count; i++)
                    {
                        bool isLight = ZoneCatalog.TryGetDefinition(sectors[i].m_SectorId, out ZoneDefinition def) &&
                                       def.BuildingFilter == ManufacturingBuildingFilter.LightNoChimney;

                        float targetGround = 0f;
                        float targetAir = 0f;
                        float targetNoise = 0f;

                        if (isLight && level != WarehousePollutionLevel.Default)
                        {
                            if (level == WarehousePollutionLevel.Zero)
                            {
                                targetGround = -1f;
                                targetAir = -1f;
                                targetNoise = -1f;
                            }
                            else if (pollutionLookup.TryGetComponent(prefabRefs[i].m_Prefab, out PollutionData origPol))
                            {
                                targetGround = ComputeLowModifier(origPol.m_GroundPollution, groundThresholds, origPol.m_ScaleWithRenters);
                                targetAir = ComputeLowModifier(origPol.m_AirPollution, airThresholds, origPol.m_ScaleWithRenters);
                                targetNoise = ComputeLowModifier(origPol.m_NoisePollution, noiseThresholds, origPol.m_ScaleWithRenters);
                            }
                            else
                            {
                                targetGround = -0.75f;
                                targetAir = -0.75f;
                                targetNoise = -0.75f;
                            }
                        }

                        PollutionEmitModifier mod = modifiers[i];
                        if (math.abs(mod.m_GroundPollutionModifier - targetGround) > 1e-5f ||
                            math.abs(mod.m_AirPollutionModifier - targetAir) > 1e-5f ||
                            math.abs(mod.m_NoisePollutionModifier - targetNoise) > 1e-5f)
                        {
                            mod.m_GroundPollutionModifier = targetGround;
                            mod.m_AirPollutionModifier = targetAir;
                            mod.m_NoisePollutionModifier = targetNoise;
                            modifiers[i] = mod;
                            updatedCount++;
                        }
                    }
                }
            }

            if (updatedCount > 0)
            {
                if (m_PollutionSection != null && m_SelectedInfoUISystem != null && m_SelectedInfoUISystem.selectedEntity != Entity.Null)
                {
                    m_PollutionSection.RequestUpdate();
                    s_SetBindingsDirtyMethod?.Invoke(m_SelectedInfoUISystem, null);
                }

                Mod.log.Info($"Synced Light Manufacturing pollution ({level}): updated {updatedCount} building(s).");
            }
        }

        private void TryInstallPollutionSectionProxy()
        {
            if (m_ProxyInstalled || m_SelectedInfoUISystem == null || m_PollutionSection == null || s_MiddleSectionsField == null)
            {
                return;
            }

            try
            {
                if (s_MiddleSectionsField.GetValue(m_SelectedInfoUISystem) is List<ISectionSource> sections)
                {
                    for (int i = 0; i < sections.Count; i++)
                    {
                        if (sections[i] is PollutionSectionProxy)
                        {
                            m_ProxyInstalled = true;
                            return;
                        }
                        if (ReferenceEquals(sections[i], m_PollutionSection))
                        {
                            sections[i] = new PollutionSectionProxy(
                                m_PollutionSection,
                                m_SelectedInfoUISystem,
                                m_PrefabSystem,
                                EntityManager,
                                m_UIConfigQuery);
                            m_ProxyInstalled = true;
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Mod.log.Warn($"Could not attach PollutionSection UI proxy: {ex.Message}");
                m_ProxyInstalled = true;
            }
        }

        private void TryGetUIThresholds(
            out UIPollutionThresholds groundThresholds,
            out UIPollutionThresholds airThresholds,
            out UIPollutionThresholds noiseThresholds)
        {
            groundThresholds = null;
            airThresholds = null;
            noiseThresholds = null;
            if (m_PrefabSystem == null || m_UIConfigQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            try
            {
                UIPollutionConfigurationPrefab config = m_PrefabSystem.GetSingletonPrefab<UIPollutionConfigurationPrefab>(m_UIConfigQuery);
                if (config != null)
                {
                    groundThresholds = config.m_GroundPollution;
                    airThresholds = config.m_AirPollution;
                    noiseThresholds = config.m_NoisePollution;
                }
            }
            catch (Exception)
            {
                // Config not ready yet; ComputeLowModifier falls back to proportional reduction.
            }
        }

        private static float ComputeLowModifier(float originalValue, UIPollutionThresholds thresholds, bool scaleWithRenters)
        {
            if (originalValue <= 0f)
            {
                return 0f;
            }

            float target = originalValue * 0.25f;
            if (thresholds != null && thresholds.m_Medium > thresholds.m_Low)
            {
                float bandTarget = thresholds.m_Low + (thresholds.m_Medium - thresholds.m_Low) * 0.35f;
                if (scaleWithRenters)
                {
                    bandTarget *= 0.1f;
                }

                float lowFloor = scaleWithRenters ? 1f : thresholds.m_Low + 1f;
                float clamped = math.clamp(target, lowFloor, math.max(lowFloor, bandTarget));
                target = math.min(originalValue, clamped);
            }

            return math.clamp((target - originalValue) / originalValue, -1f, 0f);
        }

        /// <summary>
        /// Wraps vanilla <see cref="PollutionSection"/> in SelectedInfoUISystem.m_MiddleSections so
        /// <see cref="PollutionEmitModifier"/> on Light Manufacturing buildings is reflected in the
        /// building Info Panel while preserving the exact "Game.UI.InGame.PollutionSection" JSON type.
        /// </summary>
        private sealed class PollutionSectionProxy : ISectionSource
        {
            private static readonly FieldInfo s_DirtyField =
                typeof(InfoSectionBase).GetField("m_Dirty", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly PropertyInfo s_VisibleProp =
                typeof(InfoSectionBase).GetProperty("visible", BindingFlags.Instance | BindingFlags.Public);
            private static readonly MethodInfo s_GetPollutionMethod =
                typeof(PollutionSection).GetMethod("GetPollution", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly PropertyInfo s_GroundKeyProp =
                typeof(PollutionSection).GetProperty("groundPollutionKey", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly PropertyInfo s_AirKeyProp =
                typeof(PollutionSection).GetProperty("airPollutionKey", BindingFlags.Instance | BindingFlags.NonPublic);
            private static readonly PropertyInfo s_NoiseKeyProp =
                typeof(PollutionSection).GetProperty("noisePollutionKey", BindingFlags.Instance | BindingFlags.NonPublic);

            private readonly PollutionSection m_Inner;
            private readonly SelectedInfoUISystem m_InfoUISystem;
            private readonly PrefabSystem m_PrefabSystem;
            private readonly EntityManager m_EntityManager;
            private readonly EntityQuery m_UIConfigQuery;

            public PollutionSectionProxy(
                PollutionSection inner,
                SelectedInfoUISystem infoUISystem,
                PrefabSystem prefabSystem,
                EntityManager entityManager,
                EntityQuery uiConfigQuery)
            {
                m_Inner = inner;
                m_InfoUISystem = infoUISystem;
                m_PrefabSystem = prefabSystem;
                m_EntityManager = entityManager;
                m_UIConfigQuery = uiConfigQuery;
            }

            public void RequestUpdate()
            {
                m_Inner.RequestUpdate();
            }

            public void PerformUpdate()
            {
                bool wasDirty = s_DirtyField != null && (bool)s_DirtyField.GetValue(m_Inner);
                m_Inner.PerformUpdate();

                if (!wasDirty || s_GetPollutionMethod == null || m_UIConfigQuery.IsEmptyIgnoreFilter)
                {
                    return;
                }

                Entity selected = m_InfoUISystem.selectedEntity;
                if (selected == Entity.Null ||
                    !m_EntityManager.HasComponent<IndustrialBuildingSector>(selected) ||
                    !m_EntityManager.TryGetComponent(selected, out PollutionEmitModifier emitMod))
                {
                    return;
                }

                if (math.abs(emitMod.m_GroundPollutionModifier) <= 1e-5f &&
                    math.abs(emitMod.m_AirPollutionModifier) <= 1e-5f &&
                    math.abs(emitMod.m_NoisePollutionModifier) <= 1e-5f)
                {
                    return;
                }

                try
                {
                    var pollution = (PollutionData)s_GetPollutionMethod.Invoke(m_Inner, null);
                    emitMod.UpdatePollutionData(ref pollution);
                    pollution.m_GroundPollution = math.max(0f, pollution.m_GroundPollution);
                    pollution.m_AirPollution = math.max(0f, pollution.m_AirPollution);
                    pollution.m_NoisePollution = math.max(0f, pollution.m_NoisePollution);

                    bool isVisible = pollution.m_GroundPollution > 0f ||
                                     pollution.m_AirPollution > 0f ||
                                     pollution.m_NoisePollution > 0f;
                    s_VisibleProp?.SetValue(m_Inner, isVisible);

                    if (isVisible)
                    {
                        UIPollutionConfigurationPrefab config =
                            m_PrefabSystem.GetSingletonPrefab<UIPollutionConfigurationPrefab>(m_UIConfigQuery);
                        if (config != null)
                        {
                            s_GroundKeyProp?.SetValue(m_Inner, PollutionUIUtils.GetPollutionKey(config.m_GroundPollution, pollution.m_GroundPollution));
                            s_AirKeyProp?.SetValue(m_Inner, PollutionUIUtils.GetPollutionKey(config.m_AirPollution, pollution.m_AirPollution));
                            s_NoiseKeyProp?.SetValue(m_Inner, PollutionUIUtils.GetPollutionKey(config.m_NoisePollution, pollution.m_NoisePollution));
                        }
                    }
                }
                catch (Exception)
                {
                    // Fall back to vanilla PollutionSection values if reflection/config is unavailable.
                }
            }

            public void Write(IJsonWriter writer)
            {
                m_Inner.Write(writer);
            }
        }
    }
}
