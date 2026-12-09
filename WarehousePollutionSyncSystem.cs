using System;
using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace IndustrialZones
{
    /// <summary>
    /// Applies Mod.Settings warehouse ground, air, and noise pollution options to all warehouse prefab entities
    /// while caching each prefab's original PollutionData so settings can be toggled freely at runtime.
    /// </summary>
    public partial class WarehousePollutionSyncSystem : GameSystemBase
    {
        private static volatile bool s_SyncRequested = true;

        private PrefabSystem m_PrefabSystem;
        private IndustrialZoneRegistrationSystem m_RegistrationSystem;
        private EntityQuery m_WarehouseQuery;
        private EntityQuery m_UIConfigQuery;
        private readonly Dictionary<Entity, PollutionData> m_OriginalPollution = new Dictionary<Entity, PollutionData>();
        private int m_LastSyncedPrefabCount = -1;
        private (bool DisableGround, WarehousePollutionLevel Air, WarehousePollutionLevel Noise)? m_LastAppliedState;

        public static void RequestSync()
        {
            s_SyncRequested = true;
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_PrefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            m_RegistrationSystem = World.GetOrCreateSystemManaged<IndustrialZoneRegistrationSystem>();
            m_WarehouseQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<WarehouseData>(),
                    ComponentType.ReadWrite<PollutionData>(),
                    ComponentType.ReadOnly<PrefabData>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>()
                }
            });
            m_UIConfigQuery = GetEntityQuery(ComponentType.ReadOnly<UIPollutionConfigurationData>());
        }

        protected override void OnGameLoaded(Context serializationContext)
        {
            s_SyncRequested = true;
        }

        protected override void OnUpdate()
        {
            if (m_RegistrationSystem == null || !m_RegistrationSystem.IsReady)
            {
                return;
            }

            int prefabCount = m_WarehouseQuery.CalculateEntityCount();
            if (prefabCount == 0)
            {
                return;
            }

            if (!s_SyncRequested && prefabCount == m_LastSyncedPrefabCount)
            {
                return;
            }

            s_SyncRequested = false;
            m_LastSyncedPrefabCount = prefabCount;

            Setting settings = Mod.Settings;
            bool disableGround = settings != null && settings.DisableWarehouseGroundPollution;
            WarehousePollutionLevel airLevel = settings != null ? settings.WarehouseAirPollution : WarehousePollutionLevel.Default;
            WarehousePollutionLevel noiseLevel = settings != null ? settings.WarehouseNoisePollution : WarehousePollutionLevel.Default;

            TryGetUIThresholds(out UIPollutionThresholds airThresholds, out UIPollutionThresholds noiseThresholds);

            int updatedCount = 0;

            using NativeArray<Entity> prefabs = m_WarehouseQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < prefabs.Length; i++)
            {
                Entity prefab = prefabs[i];
                PollutionData current = EntityManager.GetComponentData<PollutionData>(prefab);

                if (!m_OriginalPollution.TryGetValue(prefab, out PollutionData original))
                {
                    original = current;
                    m_OriginalPollution[prefab] = original;
                }

                float targetGround = disableGround ? 0f : original.m_GroundPollution;
                float targetAir = ComputeTargetPollution(original.m_AirPollution, airLevel, airThresholds, original.m_ScaleWithRenters);
                float targetNoise = ComputeTargetPollution(original.m_NoisePollution, noiseLevel, noiseThresholds, original.m_ScaleWithRenters);

                if (math.abs(current.m_GroundPollution - targetGround) > 1e-5f ||
                    math.abs(current.m_AirPollution - targetAir) > 1e-5f ||
                    math.abs(current.m_NoisePollution - targetNoise) > 1e-5f)
                {
                    current.m_GroundPollution = targetGround;
                    current.m_AirPollution = targetAir;
                    current.m_NoisePollution = targetNoise;
                    EntityManager.SetComponentData(prefab, current);
                    updatedCount++;
                }
            }

            var appliedState = (disableGround, airLevel, noiseLevel);
            if (updatedCount > 0 || !m_LastAppliedState.HasValue || m_LastAppliedState.Value != appliedState)
            {
                m_LastAppliedState = appliedState;
                Mod.log.Info(
                    $"Synced warehouse pollution (groundOff={disableGround}, air={airLevel}, noise={noiseLevel}): updated {updatedCount} of {prefabs.Length} warehouse prefab(s).");
            }
        }

        private void TryGetUIThresholds(out UIPollutionThresholds airThresholds, out UIPollutionThresholds noiseThresholds)
        {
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
                    airThresholds = config.m_AirPollution;
                    noiseThresholds = config.m_NoisePollution;
                }
            }
            catch (Exception)
            {
                // Threshold config not ready yet; ComputeTargetPollution falls back to a proportional reduction.
            }
        }

        private static float ComputeTargetPollution(
            float originalValue,
            WarehousePollutionLevel level,
            UIPollutionThresholds thresholds,
            bool scaleWithRenters)
        {
            if (level == WarehousePollutionLevel.Zero || originalValue <= 0f)
            {
                return 0f;
            }

            if (level == WarehousePollutionLevel.Default)
            {
                return originalValue;
            }

            // Low: reduce significantly while keeping values inside the UI "Low" threshold band when available.
            float scaled = originalValue * 0.25f;
            if (thresholds != null && thresholds.m_Medium > thresholds.m_Low)
            {
                float bandTarget = thresholds.m_Low + (thresholds.m_Medium - thresholds.m_Low) * 0.35f;
                if (scaleWithRenters)
                {
                    bandTarget *= 0.1f;
                }

                float lowFloor = scaleWithRenters ? 1f : thresholds.m_Low + 1f;
                float clamped = math.clamp(scaled, lowFloor, math.max(lowFloor, bandTarget));
                return math.min(originalValue, clamped);
            }

            return scaled;
        }
    }
}
