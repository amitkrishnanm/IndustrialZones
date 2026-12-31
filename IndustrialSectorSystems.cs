using System;
using System.Collections.Generic;
using Colossal.Collections;
using Colossal.Entities;
using Colossal.Mathematics;
using Colossal.Serialization.Entities;
using Game;
using Game.Areas;
using Game.Buildings;
using Game.City;
using Game.Common;
using Game.Companies;
using Game.Economy;
using Game.Net;
using Game.Objects;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Game.Zones;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace IndustrialZones
{
    /// <summary>
    /// Stores the specialization sector ID (1..10) per cell on a vanilla <see cref="Block"/>.
    /// Safely skipped by CS2 deserialization if the mod is uninstalled.
    /// </summary>
    public struct IndustrialSectorCell : IBufferElementData, ISerializable
    {
        public byte m_SectorId;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(m_SectorId);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out m_SectorId);
        }
    }

    /// <summary>
    /// Tracks the enforced industrial sector ID (1..10) for a vanilla spawnable industrial building.
    /// Safely skipped by CS2 deserialization if the mod is uninstalled.
    /// </summary>
    public struct IndustrialBuildingSector : IComponentData, ISerializable
    {
        public byte m_SectorId;

        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(m_SectorId);
        }

        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out m_SectorId);
        }
    }

    internal struct PendingBuildingSpawn
    {
        public Entity BuildingPrefab;
        public Transform Transform;
        public int RandomSeed;
    }

    internal static class PendingBuildingSpawnQueue
    {
        public static readonly List<PendingBuildingSpawn> Items = new List<PendingBuildingSpawn>();
    }

    /// <summary>
    /// Intercepts custom industrial zone paints on real blocks before <see cref="CellCheckSystem"/> runs,
    /// records the specialization sector ID per cell in <see cref="IndustrialSectorCell"/>, and immediately
    /// converts the underlying <see cref="Cell.m_Zone"/> and <see cref="VacantLot.m_Type"/> to vanilla Industrial.
    /// </summary>
    public partial class IndustrialZonePaintSystem : GameSystemBase
    {
        private IndustrialZoneRegistrationSystem _regSystem;
        private EntityQuery _blockQuery;

        protected override void OnCreate()
        {
            base.OnCreate();
            _regSystem = World.GetOrCreateSystemManaged<IndustrialZoneRegistrationSystem>();
            _blockQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Block>(),
                    ComponentType.ReadWrite<Cell>()
                },
                Any = new[]
                {
                    ComponentType.ReadOnly<Updated>(),
                    ComponentType.ReadOnly<Created>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });
            RequireForUpdate(_blockQuery);
        }

        protected override void OnUpdate()
        {
            if (_regSystem == null || _regSystem.VanillaIndustrialZoneEntity == Entity.Null)
            {
                return;
            }

            ZoneType vanillaZoneType = _regSystem.VanillaIndustrialZoneType;
            using NativeArray<Entity> blocks = _blockQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < blocks.Length; i++)
            {
                Entity blockEntity = blocks[i];
                DynamicBuffer<Cell> cells = EntityManager.GetBuffer<Cell>(blockEntity);
                bool hasCustomCell = false;
                for (int c = 0; c < cells.Length; c++)
                {
                    if (_regSystem.TryGetSectorId(cells[c].m_Zone, out _))
                    {
                        hasCustomCell = true;
                        break;
                    }
                }

                bool hasSectorBuffer = EntityManager.HasBuffer<IndustrialSectorCell>(blockEntity);
                if (!hasCustomCell && !hasSectorBuffer)
                {
                    continue;
                }

                DynamicBuffer<IndustrialSectorCell> sectorCells = hasSectorBuffer
                    ? EntityManager.GetBuffer<IndustrialSectorCell>(blockEntity)
                    : EntityManager.AddBuffer<IndustrialSectorCell>(blockEntity);

                // Adding the buffer may invalidate our earlier buffer handle on structural change.
                if (!hasSectorBuffer)
                {
                    cells = EntityManager.GetBuffer<Cell>(blockEntity);
                }

                if (sectorCells.Length != cells.Length)
                {
                    int prevLen = sectorCells.Length;
                    sectorCells.ResizeUninitialized(cells.Length);
                    for (int k = prevLen; k < cells.Length; k++)
                    {
                        sectorCells[k] = default;
                    }
                }

                for (int c = 0; c < cells.Length; c++)
                {
                    Cell cell = cells[c];
                    if (_regSystem.TryGetSectorId(cell.m_Zone, out byte sectorId))
                    {
                        sectorCells[c] = new IndustrialSectorCell { m_SectorId = sectorId };
                        cell.m_Zone = vanillaZoneType;
                        cells[c] = cell;
                    }
                    else if (!cell.m_Zone.Equals(vanillaZoneType))
                    {
                        sectorCells[c] = default;
                    }
                }

                if (EntityManager.HasBuffer<VacantLot>(blockEntity))
                {
                    DynamicBuffer<VacantLot> vacantLots = EntityManager.GetBuffer<VacantLot>(blockEntity);
                    for (int v = 0; v < vacantLots.Length; v++)
                    {
                        VacantLot lot = vacantLots[v];
                        if (_regSystem.TryGetSectorId(lot.m_Type, out _))
                        {
                            lot.m_Type = vanillaZoneType;
                            vacantLots[v] = lot;
                        }
                    }
                }
            }
        }
    }

    internal static class IndustrialSectorHelpers
    {
        private struct SectorSampleIterator : INativeQuadTreeIterator<Entity, Bounds2>
        {
            public Bounds2 Bounds;
            public int2 LotSize;
            public float2 StartPosition;
            public float2 Right;
            public float2 Forward;
            public ComponentLookup<Block> BlockLookup;
            public ComponentLookup<ValidArea> ValidAreaLookup;
            public BufferLookup<Cell> CellLookup;
            public BufferLookup<IndustrialSectorCell> SectorCellLookup;
            public FixedList512Bytes<int> SectorVotes; // Indices 1..N -> count for sectorId 1..N

            public bool Intersect(Bounds2 bounds)
            {
                return MathUtils.Intersect(bounds, Bounds);
            }

            public void Iterate(Bounds2 bounds, Entity blockEntity)
            {
                if (!MathUtils.Intersect(bounds, Bounds) ||
                    !SectorCellLookup.HasBuffer(blockEntity) ||
                    !BlockLookup.HasComponent(blockEntity) ||
                    !ValidAreaLookup.HasComponent(blockEntity) ||
                    !CellLookup.HasBuffer(blockEntity))
                {
                    return;
                }

                Block block = BlockLookup[blockEntity];
                ValidArea validArea = ValidAreaLookup[blockEntity];
                DynamicBuffer<Cell> cells = CellLookup[blockEntity];
                DynamicBuffer<IndustrialSectorCell> sectorCells = SectorCellLookup[blockEntity];
                if (sectorCells.Length != cells.Length)
                {
                    return;
                }

                float2 rowPos = StartPosition;
                for (int y = 0; y < LotSize.y; y++)
                {
                    float2 pos = rowPos;
                    for (int x = 0; x < LotSize.x; x++)
                    {
                        int2 cellIdx = ZoneUtils.GetCellIndex(block, pos);
                        if (math.all((cellIdx >= validArea.m_Area.xz) & (cellIdx < validArea.m_Area.yw)))
                        {
                            int idx = cellIdx.y * block.m_Size.x + cellIdx.x;
                            if (idx >= 0 && idx < cells.Length && (cells[idx].m_State & CellFlags.Visible) != CellFlags.None)
                            {
                                byte sid = sectorCells[idx].m_SectorId;
                                if (sid >= 1 && sid < SectorVotes.Length)
                                {
                                    SectorVotes[sid] = SectorVotes[sid] + 1;
                                }
                            }
                        }

                        pos -= Right;
                    }

                    rowPos -= Forward;
                }
            }
        }

        public static byte SampleMajoritySector(
            NativeQuadTree<Entity, Bounds2> searchTree,
            Transform transform,
            int2 lotSize,
            ref ComponentLookup<Block> blockLookup,
            ref ComponentLookup<ValidArea> validAreaLookup,
            ref BufferLookup<Cell> cellLookup,
            ref BufferLookup<IndustrialSectorCell> sectorLookup)
        {
            float2 right = math.rotate(transform.m_Rotation, new float3(8f, 0f, 0f)).xz;
            float2 forward = math.rotate(transform.m_Rotation, new float3(0f, 0f, 8f)).xz;
            float2 halfW = right * (lotSize.x * 0.5f - 0.5f);
            float2 halfD = forward * (lotSize.y * 0.5f - 0.5f);
            float2 extent = math.abs(halfD) + math.abs(halfW) + new float2(0.5f, 0.5f);

            SectorSampleIterator iterator = new SectorSampleIterator
            {
                Bounds = new Bounds2(transform.m_Position.xz - extent, transform.m_Position.xz + extent),
                LotSize = lotSize,
                StartPosition = transform.m_Position.xz + halfD + halfW,
                Right = right,
                Forward = forward,
                BlockLookup = blockLookup,
                ValidAreaLookup = validAreaLookup,
                CellLookup = cellLookup,
                SectorCellLookup = sectorLookup
            };
            for (int v = 0; v <= ZoneCatalog.Definitions.Length; v++)
            {
                iterator.SectorVotes.Add(0);
            }

            searchTree.Iterate(ref iterator);

            byte bestSector = 0;
            int bestCount = 0;
            for (byte s = 1; s <= ZoneCatalog.Definitions.Length && s < iterator.SectorVotes.Length; s++)
            {
                int count = iterator.SectorVotes[s];
                if (count > bestCount)
                {
                    bestCount = count;
                    bestSector = s;
                }
            }

            return bestSector;
        }

        private static readonly Dictionary<Entity, bool> s_HasChimneyCache = new Dictionary<Entity, bool>();
        private static readonly Dictionary<Entity, bool> s_ChimneySubObjectPrefabCache = new Dictionary<Entity, bool>();

        public static void ClearPrefabCaches()
        {
            s_HasChimneyCache.Clear();
            s_ChimneySubObjectPrefabCache.Clear();
        }

        public static bool HasChimneySubObject(EntityManager em, PrefabSystem prefabSystem, Entity prefab)
        {
            if (s_HasChimneyCache.TryGetValue(prefab, out bool cached))
            {
                return cached;
            }

            bool hasChimney = false;
            if (em.HasBuffer<Game.Prefabs.SubObject>(prefab))
            {
                DynamicBuffer<Game.Prefabs.SubObject> subObjs = em.GetBuffer<Game.Prefabs.SubObject>(prefab, true);
                for (int i = 0; i < subObjs.Length; i++)
                {
                    Entity subPrefab = subObjs[i].m_Prefab;
                    if (subPrefab == Entity.Null)
                    {
                        continue;
                    }

                    if (!s_ChimneySubObjectPrefabCache.TryGetValue(subPrefab, out bool isChimneySub))
                    {
                        string subName = prefabSystem != null ? prefabSystem.GetPrefabName(subPrefab) : null;
                        isChimneySub = !string.IsNullOrEmpty(subName) &&
                                       subName.IndexOf("Chimney", StringComparison.OrdinalIgnoreCase) >= 0;
                        s_ChimneySubObjectPrefabCache[subPrefab] = isChimneySub;
                    }

                    if (isChimneySub)
                    {
                        hasChimney = true;
                        break;
                    }
                }
            }

            s_HasChimneyCache[prefab] = hasChimney;
            return hasChimney;
        }

        public static bool IsResourceAndTypeCompatible(EntityManager em, Entity prefab, ZoneDefinition def)
        {
            bool isWarehouse = em.HasComponent<WarehouseData>(prefab);
            if (!em.HasComponent<BuildingPropertyData>(prefab))
            {
                return false;
            }

            BuildingPropertyData bProp = em.GetComponentData<BuildingPropertyData>(prefab);
            if (def.IsWarehouseOnly)
            {
                return isWarehouse && (bProp.m_AllowedStored & def.AllowedMask) != Resource.NoResource;
            }

            if (isWarehouse)
            {
                return false;
            }

            return (bProp.m_AllowedManufactured & def.AllowedMask) != Resource.NoResource;
        }

        public static bool MatchesBuildingFilter(EntityManager em, PrefabSystem prefabSystem, Entity prefab, ZoneDefinition def)
        {
            switch (def.BuildingFilter)
            {
                case ManufacturingBuildingFilter.LightNoChimney:
                    return !HasChimneySubObject(em, prefabSystem, prefab);
                case ManufacturingBuildingFilter.HeavyChimneyOnly:
                    return HasChimneySubObject(em, prefabSystem, prefab);
                default:
                    return true;
            }
        }

        public static bool IsBuildingCompatible(EntityManager em, PrefabSystem prefabSystem, Entity prefab, ZoneDefinition def)
        {
            return IsResourceAndTypeCompatible(em, prefab, def) &&
                   MatchesBuildingFilter(em, prefabSystem, prefab, def);
        }

        public static EntityQueryDesc GetIndustrialPrefabQueryDesc()
        {
            return new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<BuildingData>(),
                    ComponentType.ReadOnly<SpawnableBuildingData>(),
                    ComponentType.ReadOnly<BuildingPropertyData>(),
                    ComponentType.ReadOnly<BuildingSpawnGroupData>(),
                    ComponentType.ReadOnly<ObjectData>(),
                    ComponentType.ReadOnly<ObjectGeometryData>(),
                    ComponentType.ReadOnly<PrefabData>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<SignatureBuildingData>(),
                    ComponentType.ReadOnly<PlaceholderBuildingData>(),
                    ComponentType.ReadOnly<PlaceableZonedBuildingData>(),
                    ComponentType.ReadOnly<Deleted>()
                }
            };
        }

        public static bool TryPickReplacementPrefab(
            EntityManager em,
            PrefabSystem prefabSystem,
            EntityQuery industrialPrefabQuery,
            Entity vanillaZone,
            Entity origPrefab,
            BuildingData origBData,
            SpawnableBuildingData origSpawnData,
            ZoneDefinition def,
            uint pickSeed,
            out Entity pickedPrefab,
            out BuildingData pickedBData)
        {
            pickedPrefab = Entity.Null;
            pickedBData = default;

            using NativeArray<Entity> allPrefabs = industrialPrefabQuery.ToEntityArray(Allocator.Temp);
            List<(Entity Prefab, BuildingData BData, int Score)> candidates =
                new List<(Entity, BuildingData, int)>();

            CollectCompatibleCandidates(em, prefabSystem, allPrefabs, vanillaZone, origPrefab, origBData, origSpawnData, def, strictFilter: true, candidates);

            if (candidates.Count == 0 && def.BuildingFilter != ManufacturingBuildingFilter.Any)
            {
                // If no strict chimney/no-chimney prefab exists for this footprint (e.g. 2x2 Heavy),
                // keep origPrefab if it already satisfies resource & warehouse constraints.
                if (origPrefab != Entity.Null && IsResourceAndTypeCompatible(em, origPrefab, def))
                {
                    return false;
                }

                CollectCompatibleCandidates(em, prefabSystem, allPrefabs, vanillaZone, origPrefab, origBData, origSpawnData, def, strictFilter: false, candidates);
            }

            if (candidates.Count == 0)
            {
                return false;
            }

            int bestScore = int.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Score > bestScore)
                {
                    bestScore = candidates[i].Score;
                }
            }

            List<(Entity Prefab, BuildingData BData)> topTier = new List<(Entity, BuildingData)>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Score == bestScore)
                {
                    topTier.Add((candidates[i].Prefab, candidates[i].BData));
                }
            }

            int pickIdx = (int)(pickSeed % (uint)topTier.Count);
            pickedPrefab = topTier[pickIdx].Prefab;
            pickedBData = topTier[pickIdx].BData;
            return true;
        }

        private static void CollectCompatibleCandidates(
            EntityManager em,
            PrefabSystem prefabSystem,
            NativeArray<Entity> allPrefabs,
            Entity vanillaZone,
            Entity origPrefab,
            BuildingData origBData,
            SpawnableBuildingData origSpawnData,
            ZoneDefinition def,
            bool strictFilter,
            List<(Entity Prefab, BuildingData BData, int Score)> candidates)
        {
            const Game.Prefabs.BuildingFlags cornerMask =
                Game.Prefabs.BuildingFlags.LeftAccess | Game.Prefabs.BuildingFlags.RightAccess | Game.Prefabs.BuildingFlags.BackAccess;
            Game.Prefabs.BuildingFlags origAccess = origBData.m_Flags & cornerMask;

            for (int i = 0; i < allPrefabs.Length; i++)
            {
                Entity p = allPrefabs[i];
                if (p == origPrefab || !em.IsComponentEnabled<PrefabData>(p))
                {
                    continue;
                }

                SpawnableBuildingData sp = em.GetComponentData<SpawnableBuildingData>(p);
                if (sp.m_ZonePrefab != vanillaZone)
                {
                    continue;
                }

                bool compatible = strictFilter
                    ? IsBuildingCompatible(em, prefabSystem, p, def)
                    : IsResourceAndTypeCompatible(em, p, def);
                if (!compatible)
                {
                    continue;
                }

                BuildingData bd = em.GetComponentData<BuildingData>(p);
                if (bd.m_LotSize.x > origBData.m_LotSize.x || bd.m_LotSize.y > origBData.m_LotSize.y)
                {
                    continue;
                }

                int areaDiff = (origBData.m_LotSize.x * origBData.m_LotSize.y) - (bd.m_LotSize.x * bd.m_LotSize.y);
                int score = 0;
                if (bd.m_LotSize.Equals(origBData.m_LotSize))
                {
                    score += 10000;
                }
                else
                {
                    score += math.max(0, 5000 - areaDiff * 150);
                }

                if (sp.m_Level == origSpawnData.m_Level)
                {
                    score += 1000;
                }
                else
                {
                    score -= math.abs(sp.m_Level - origSpawnData.m_Level) * 100;
                }

                if ((bd.m_Flags & cornerMask) == origAccess)
                {
                    score += 200;
                }

                candidates.Add((p, bd, score));
            }
        }

        public static Transform AdjustReplacementTransform(Transform transform, int2 origLotSize, int2 repLotSize)
        {
            if (!repLotSize.Equals(origLotSize))
            {
                float dz = (origLotSize.y - repLotSize.y) * 4f;
                transform.m_Position += math.rotate(transform.m_Rotation, new float3(0f, 0f, dz));
            }
            return transform;
        }
    }

    /// <summary>
    /// Intercepts incompatible ZoneSpawnSystem building definitions and spawns queued replacement vanilla
    /// industrial buildings at the start of <see cref="SystemUpdatePhase.Modification1"/> before
    /// <see cref="GenerateObjectsSystem"/>, <see cref="GenerateAreasSystem"/>, and <see cref="GenerateNodesSystem"/>
    /// instantiate entities into the world or search trees.
    /// </summary>
    public partial class IndustrialBuildingSpawnSystem : GameSystemBase
    {
        private EntityArchetype _definitionArchetype;
        private IndustrialZoneRegistrationSystem _regSystem;
        private PrefabSystem _prefabSystem;
        private Game.Zones.SearchSystem _zoneSearchSystem;
        private CityConfigurationSystem _cityConfigSystem;
        private TerrainSystem _terrainSystem;
        private EntityQuery _buildingConfigQuery;
        private EntityQuery _pendingSpawnDefQuery;
        private EntityQuery _pendingSubDefQuery;
        private EntityQuery _industrialPrefabQuery;
        private uint _spawnCounter;

        protected override void OnCreate()
        {
            base.OnCreate();
            _definitionArchetype = EntityManager.CreateArchetype(
                ComponentType.ReadWrite<CreationDefinition>(),
                ComponentType.ReadWrite<ObjectDefinition>(),
                ComponentType.ReadWrite<Updated>(),
                ComponentType.ReadWrite<Deleted>());
            _regSystem = World.GetOrCreateSystemManaged<IndustrialZoneRegistrationSystem>();
            _prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            _zoneSearchSystem = World.GetOrCreateSystemManaged<Game.Zones.SearchSystem>();
            _cityConfigSystem = World.GetOrCreateSystemManaged<CityConfigurationSystem>();
            _terrainSystem = World.GetOrCreateSystemManaged<TerrainSystem>();
            _buildingConfigQuery = GetEntityQuery(ComponentType.ReadOnly<BuildingConfigurationData>());
            // ZoneSpawnSystem creates definitions with Deleted already attached so ModificationEnd cleans them up.
            _pendingSpawnDefQuery = GetEntityQuery(
                ComponentType.ReadOnly<CreationDefinition>(),
                ComponentType.ReadOnly<ObjectDefinition>(),
                ComponentType.ReadOnly<Updated>());
            _pendingSubDefQuery = GetEntityQuery(
                ComponentType.ReadOnly<CreationDefinition>(),
                ComponentType.ReadOnly<OwnerDefinition>(),
                ComponentType.ReadOnly<Updated>());
            _industrialPrefabQuery = GetEntityQuery(IndustrialSectorHelpers.GetIndustrialPrefabQueryDesc());
        }

        protected override void OnStopRunning()
        {
            PendingBuildingSpawnQueue.Items.Clear();
            base.OnStopRunning();
        }

        protected override void OnDestroy()
        {
            PendingBuildingSpawnQueue.Items.Clear();
            base.OnDestroy();
        }

        protected override void OnUpdate()
        {
            InterceptZoneSpawnDefinitions();

            if (PendingBuildingSpawnQueue.Items.Count == 0)
            {
                return;
            }

            BuildingConfigurationData buildingConfig = _buildingConfigQuery.IsEmptyIgnoreFilter
                ? default
                : _buildingConfigQuery.GetSingleton<BuildingConfigurationData>();

            bool leftHandTraffic = _cityConfigSystem != null && _cityConfigSystem.leftHandTraffic;
            TerrainHeightData terrainHeightData = _terrainSystem != null ? _terrainSystem.GetHeightData() : default;
            bool hasTerrain = _terrainSystem != null && terrainHeightData.isCreated;

            for (int i = 0; i < PendingBuildingSpawnQueue.Items.Count; i++)
            {
                PendingBuildingSpawn pending = PendingBuildingSpawnQueue.Items[i];
                if (!EntityManager.Exists(pending.BuildingPrefab) ||
                    !EntityManager.HasComponent<BuildingData>(pending.BuildingPrefab) ||
                    !EntityManager.HasComponent<ObjectData>(pending.BuildingPrefab))
                {
                    continue;
                }

                SpawnBuildingDefinition(pending, buildingConfig, leftHandTraffic, hasTerrain, ref terrainHeightData);
            }

            PendingBuildingSpawnQueue.Items.Clear();
        }

        private void InterceptZoneSpawnDefinitions()
        {
            if (_regSystem == null ||
                _regSystem.VanillaIndustrialZoneEntity == Entity.Null ||
                _pendingSpawnDefQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            NativeQuadTree<Entity, Bounds2> searchTree = _zoneSearchSystem.GetSearchTree(true, out JobHandle treeDeps);
            treeDeps.Complete();

            ComponentLookup<Block> blockLookup = GetComponentLookup<Block>(true);
            ComponentLookup<ValidArea> validAreaLookup = GetComponentLookup<ValidArea>(true);
            BufferLookup<Cell> cellLookup = GetBufferLookup<Cell>(true);
            BufferLookup<IndustrialSectorCell> sectorLookup = GetBufferLookup<IndustrialSectorCell>(true);

            List<(Entity DefEntity, OwnerDefinition OldOwner, PendingBuildingSpawn Replacement)> replacements = null;

            using NativeArray<Entity> defEntities = _pendingSpawnDefQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < defEntities.Length; i++)
            {
                Entity defEntity = defEntities[i];
                CreationDefinition creationDef = EntityManager.GetComponentData<CreationDefinition>(defEntity);
                if (creationDef.m_Original != Entity.Null ||
                    creationDef.m_Attached != Entity.Null ||
                    (creationDef.m_Flags & (CreationFlags.Permanent | CreationFlags.Construction)) !=
                    (CreationFlags.Permanent | CreationFlags.Construction))
                {
                    continue;
                }

                Entity origPrefab = creationDef.m_Prefab;
                if (origPrefab == Entity.Null ||
                    EntityManager.HasComponent<SignatureBuildingData>(origPrefab) ||
                    EntityManager.HasComponent<PlaceholderBuildingData>(origPrefab) ||
                    EntityManager.HasComponent<PlaceableZonedBuildingData>(origPrefab) ||
                    !EntityManager.HasComponent<SpawnableBuildingData>(origPrefab) ||
                    !EntityManager.HasComponent<BuildingData>(origPrefab))
                {
                    continue;
                }

                SpawnableBuildingData spawnData = EntityManager.GetComponentData<SpawnableBuildingData>(origPrefab);
                if (spawnData.m_ZonePrefab != _regSystem.VanillaIndustrialZoneEntity)
                {
                    continue;
                }

                BuildingData bData = EntityManager.GetComponentData<BuildingData>(origPrefab);
                ObjectDefinition objDef = EntityManager.GetComponentData<ObjectDefinition>(defEntity);
                Transform transform = new Transform(objDef.m_Position, objDef.m_Rotation);

                byte sectorId = IndustrialSectorHelpers.SampleMajoritySector(
                    searchTree,
                    transform,
                    bData.m_LotSize,
                    ref blockLookup,
                    ref validAreaLookup,
                    ref cellLookup,
                    ref sectorLookup);

                if (sectorId == 0 || !ZoneCatalog.TryGetDefinition(sectorId, out ZoneDefinition def))
                {
                    continue;
                }

                if (IndustrialSectorHelpers.IsBuildingCompatible(EntityManager, _prefabSystem, origPrefab, def))
                {
                    continue;
                }

                _spawnCounter++;
                if (IndustrialSectorHelpers.TryPickReplacementPrefab(
                        EntityManager,
                        _prefabSystem,
                        _industrialPrefabQuery,
                        _regSystem.VanillaIndustrialZoneEntity,
                        origPrefab,
                        bData,
                        spawnData,
                        def,
                        _spawnCounter,
                        out Entity replacementPrefab,
                        out BuildingData repBData))
                {
                    Transform repTransform = IndustrialSectorHelpers.AdjustReplacementTransform(transform, bData.m_LotSize, repBData.m_LotSize);
                    replacements ??= new List<(Entity, OwnerDefinition, PendingBuildingSpawn)>();
                    replacements.Add((
                        defEntity,
                        new OwnerDefinition
                        {
                            m_Prefab = origPrefab,
                            m_Position = objDef.m_Position,
                            m_Rotation = objDef.m_Rotation
                        },
                        new PendingBuildingSpawn
                        {
                            BuildingPrefab = replacementPrefab,
                            Transform = repTransform,
                            RandomSeed = creationDef.m_RandomSeed != 0
                                ? creationDef.m_RandomSeed
                                : (int)(defEntity.Index + _spawnCounter * 7919)
                        }));
                }
            }

            if (replacements == null || replacements.Count == 0)
            {
                return;
            }

            // Remove child SubArea/SubNet definitions emitted for the replaced prefab before Generate* systems run.
            if (!_pendingSubDefQuery.IsEmptyIgnoreFilter)
            {
                using NativeArray<Entity> subDefs = _pendingSubDefQuery.ToEntityArray(Allocator.Temp);
                for (int i = 0; i < subDefs.Length; i++)
                {
                    Entity subEntity = subDefs[i];
                    OwnerDefinition subOwner = EntityManager.GetComponentData<OwnerDefinition>(subEntity);
                    for (int r = 0; r < replacements.Count; r++)
                    {
                        OwnerDefinition oldOwner = replacements[r].OldOwner;
                        if (subOwner.m_Prefab == oldOwner.m_Prefab &&
                            subOwner.m_Position.Equals(oldOwner.m_Position) &&
                            subOwner.m_Rotation.Equals(oldOwner.m_Rotation))
                        {
                            EntityManager.DestroyEntity(subEntity);
                            break;
                        }
                    }
                }
            }

            for (int r = 0; r < replacements.Count; r++)
            {
                if (EntityManager.Exists(replacements[r].DefEntity))
                {
                    EntityManager.DestroyEntity(replacements[r].DefEntity);
                }
                PendingBuildingSpawnQueue.Items.Add(replacements[r].Replacement);
            }
        }

        private void SpawnBuildingDefinition(
            PendingBuildingSpawn pending,
            BuildingConfigurationData buildingConfig,
            bool leftHandTraffic,
            bool hasTerrain,
            ref TerrainHeightData terrainHeightData)
        {
            Entity prefab = pending.BuildingPrefab;
            BuildingData prefabBuildingData = EntityManager.GetComponentData<BuildingData>(prefab);
            PlaceableObjectData placeableData = EntityManager.HasComponent<PlaceableObjectData>(prefab)
                ? EntityManager.GetComponentData<PlaceableObjectData>(prefab)
                : default;

            Transform transform = pending.Transform;
            if (hasTerrain)
            {
                float3 frontPos = BuildingUtils.CalculateFrontPosition(transform, prefabBuildingData.m_LotSize.y);
                transform.m_Position.y = TerrainUtils.SampleHeight(ref terrainHeightData, frontPos);
                if ((placeableData.m_Flags & (Game.Objects.PlacementFlags.Shoreline | Game.Objects.PlacementFlags.Floating)) == 0)
                {
                    transform.m_Position.y += placeableData.m_PlacementOffset.y;
                }
            }

            uint seed = pending.RandomSeed != 0 ? (uint)pending.RandomSeed : (uint)(prefab.Index + 12345);
            Unity.Mathematics.Random random = Unity.Mathematics.Random.CreateFromIndex(seed);

            Entity defEntity = EntityManager.CreateEntity(_definitionArchetype);
            EntityManager.SetComponentData(defEntity, new CreationDefinition
            {
                m_Prefab = prefab,
                m_Flags = CreationFlags.Permanent | CreationFlags.Construction,
                m_RandomSeed = random.NextInt()
            });
            EntityManager.SetComponentData(defEntity, new ObjectDefinition
            {
                m_ParentMesh = -1,
                m_Position = transform.m_Position,
                m_Rotation = transform.m_Rotation,
                m_LocalPosition = transform.m_Position,
                m_LocalRotation = transform.m_Rotation,
                m_Probability = 100,
                m_PrefabSubIndex = -1,
                m_Scale = new float3(1f, 1f, 1f)
            });

            OwnerDefinition ownerDef = new OwnerDefinition
            {
                m_Prefab = prefab,
                m_Position = transform.m_Position,
                m_Rotation = transform.m_Rotation
            };

            if (EntityManager.HasBuffer<Game.Prefabs.SubArea>(prefab) &&
                EntityManager.HasBuffer<SubAreaNode>(prefab))
            {
                SpawnSubAreas(ownerDef, prefab, prefabBuildingData, buildingConfig, ref random);
            }

            if (EntityManager.HasBuffer<Game.Prefabs.SubNet>(prefab))
            {
                SpawnSubNets(ownerDef, prefab, leftHandTraffic);
            }
        }

        private void SpawnSubAreas(
            OwnerDefinition ownerDef,
            Entity prefab,
            BuildingData prefabBuildingData,
            BuildingConfigurationData buildingConfig,
            ref Unity.Mathematics.Random random)
        {
            using NativeArray<Game.Prefabs.SubArea> subAreas =
                EntityManager.GetBuffer<Game.Prefabs.SubArea>(prefab).ToNativeArray(Allocator.Temp);
            using NativeArray<SubAreaNode> subAreaNodes =
                EntityManager.GetBuffer<SubAreaNode>(prefab).ToNativeArray(Allocator.Temp);

            NativeParallelHashMap<Entity, int> selectedSpawnables = default;
            bool createdSurface = false;

            try
            {
                ComponentLookup<SpawnableObjectData> spawnableLookup =
                    GetComponentLookup<SpawnableObjectData>(true);

                for (int i = 0; i < subAreas.Length; i++)
                {
                    Game.Prefabs.SubArea subArea = subAreas[i];
                    if (!EntityManager.HasComponent<AreaGeometryData>(subArea.m_Prefab))
                    {
                        continue;
                    }

                    AreaGeometryData areaGeom = EntityManager.GetComponentData<AreaGeometryData>(subArea.m_Prefab);
                    if (areaGeom.m_Type == Game.Areas.AreaType.Surface)
                    {
                        if (createdSurface || buildingConfig.m_ConstructionSurface == Entity.Null)
                        {
                            continue;
                        }
                        subArea.m_Prefab = buildingConfig.m_ConstructionSurface;
                        createdSurface = true;
                    }

                    int areaSeed;
                    if (EntityManager.HasBuffer<PlaceholderObjectElement>(subArea.m_Prefab))
                    {
                        if (!selectedSpawnables.IsCreated)
                        {
                            selectedSpawnables = new NativeParallelHashMap<Entity, int>(10, Allocator.Temp);
                        }

                        DynamicBuffer<PlaceholderObjectElement> placeholders =
                            EntityManager.GetBuffer<PlaceholderObjectElement>(subArea.m_Prefab);
                        if (!AreaUtils.SelectAreaPrefab(
                                placeholders,
                                spawnableLookup,
                                selectedSpawnables,
                                ref random,
                                out subArea.m_Prefab,
                                out areaSeed) ||
                            !EntityManager.HasComponent<AreaGeometryData>(subArea.m_Prefab))
                        {
                            continue;
                        }

                        areaGeom = EntityManager.GetComponentData<AreaGeometryData>(subArea.m_Prefab);
                    }
                    else
                    {
                        areaSeed = random.NextInt();
                    }

                    if (areaGeom.m_Type != Game.Areas.AreaType.Surface &&
                        (subArea.m_NodeRange.x < 0 ||
                         subArea.m_NodeRange.y <= subArea.m_NodeRange.x ||
                         subArea.m_NodeRange.y > subAreaNodes.Length))
                    {
                        continue;
                    }

                    Entity e = EntityManager.CreateEntity();
                    EntityManager.AddComponentData(e, new CreationDefinition
                    {
                        m_Prefab = subArea.m_Prefab,
                        m_RandomSeed = areaSeed,
                        m_Flags = CreationFlags.Permanent
                    });
                    EntityManager.AddComponentData(e, default(Updated));
                    EntityManager.AddComponentData(e, ownerDef);
                    DynamicBuffer<Game.Areas.Node> nodes = EntityManager.AddBuffer<Game.Areas.Node>(e);

                    if (areaGeom.m_Type == Game.Areas.AreaType.Surface)
                    {
                        Quad3 quad = BuildingUtils.CalculateCorners(
                            new Transform(ownerDef.m_Position, ownerDef.m_Rotation),
                            prefabBuildingData.m_LotSize);
                        nodes.ResizeUninitialized(5);
                        nodes[0] = new Game.Areas.Node(quad.a, float.MinValue);
                        nodes[1] = new Game.Areas.Node(quad.b, float.MinValue);
                        nodes[2] = new Game.Areas.Node(quad.c, float.MinValue);
                        nodes[3] = new Game.Areas.Node(quad.d, float.MinValue);
                        nodes[4] = new Game.Areas.Node(quad.a, float.MinValue);
                        continue;
                    }

                    int count = subArea.m_NodeRange.y - subArea.m_NodeRange.x + 1;
                    nodes.ResizeUninitialized(count);
                    int nodeIdx = GetFirstNodeIndex(subAreaNodes, subArea.m_NodeRange);
                    for (int n = 0; n < count; n++)
                    {
                        SubAreaNode src = subAreaNodes[nodeIdx];
                        float3 worldPos = ObjectUtils.LocalToWorld(
                            ownerDef.m_Position,
                            ownerDef.m_Rotation,
                            src.m_Position);
                        float elevation = math.select(float.MinValue, src.m_Position.y, src.m_ParentMesh >= 0);
                        nodes[n] = new Game.Areas.Node(worldPos, elevation);
                        nodeIdx++;
                        if (nodeIdx >= subArea.m_NodeRange.y)
                        {
                            nodeIdx = subArea.m_NodeRange.x;
                        }
                    }
                }
            }
            finally
            {
                if (selectedSpawnables.IsCreated)
                {
                    selectedSpawnables.Dispose();
                }
            }
        }

        private static int GetFirstNodeIndex(NativeArray<SubAreaNode> nodes, int2 range)
        {
            int result = range.x;
            float bestDist = float.MaxValue;
            for (int i = range.x; i < range.y; i++)
            {
                int nextIdx = (i + 1 == range.y) ? range.x : i + 1;
                float dist = MathUtils.Distance(new Line2.Segment(nodes[i].m_Position.xz, nodes[nextIdx].m_Position.xz), default(float2), out _);
                if (dist < bestDist)
                {
                    result = i;
                    bestDist = dist;
                }
            }
            return result;
        }

        private void SpawnSubNets(OwnerDefinition ownerDef, Entity prefab, bool leftHandTraffic)
        {
            DynamicBuffer<Game.Prefabs.SubNet> subNetBuffer = EntityManager.GetBuffer<Game.Prefabs.SubNet>(prefab);
            using NativeArray<Game.Prefabs.SubNet> subNetsCopy = subNetBuffer.ToNativeArray(Allocator.Temp);
            NativeList<float4> nodePositions = new NativeList<float4>(subNetsCopy.Length * 2, Allocator.Temp);
            try
            {
                for (int i = 0; i < subNetsCopy.Length; i++)
                {
                    Game.Prefabs.SubNet sn = subNetsCopy[i];
                    if (sn.m_NodeIndex.x >= 0)
                    {
                        while (nodePositions.Length <= sn.m_NodeIndex.x)
                        {
                            nodePositions.Add(default);
                        }
                        nodePositions[sn.m_NodeIndex.x] += new float4(sn.m_Curve.a, 1f);
                    }

                    if (sn.m_NodeIndex.y >= 0)
                    {
                        while (nodePositions.Length <= sn.m_NodeIndex.y)
                        {
                            nodePositions.Add(default);
                        }
                        nodePositions[sn.m_NodeIndex.y] += new float4(sn.m_Curve.d, 1f);
                    }
                }

                for (int i = 0; i < nodePositions.Length; i++)
                {
                    nodePositions[i] /= math.max(1f, nodePositions[i].w);
                }

                for (int k = 0; k < subNetsCopy.Length; k++)
                {
                    ComponentLookup<NetGeometryData> netGeomLookup = GetComponentLookup<NetGeometryData>(true);
                    DynamicBuffer<Game.Prefabs.SubNet> liveBuf = EntityManager.GetBuffer<Game.Prefabs.SubNet>(prefab);
                    Game.Prefabs.SubNet sn = NetUtils.GetSubNet(liveBuf, k, leftHandTraffic, ref netGeomLookup);
                    if (sn.m_Prefab == Entity.Null || !EntityManager.HasComponent<NetData>(sn.m_Prefab))
                    {
                        continue;
                    }

                    Entity e = EntityManager.CreateEntity();
                    EntityManager.AddComponentData(e, new CreationDefinition
                    {
                        m_Prefab = sn.m_Prefab,
                        m_Flags = CreationFlags.Permanent
                    });
                    EntityManager.AddComponentData(e, default(Updated));
                    EntityManager.AddComponentData(e, ownerDef);

                    Bezier4x3 worldCurve = ObjectUtils.LocalToWorld(ownerDef.m_Position, ownerDef.m_Rotation, sn.m_Curve);
                    NetCourse course = new NetCourse
                    {
                        m_Curve = worldCurve,
                        m_Length = MathUtils.Length(worldCurve),
                        m_FixedIndex = -1
                    };

                    course.m_StartPosition.m_Position = sn.m_NodeIndex.x >= 0
                        ? ObjectUtils.LocalToWorld(ownerDef.m_Position, ownerDef.m_Rotation, nodePositions[sn.m_NodeIndex.x].xyz)
                        : worldCurve.a;
                    course.m_StartPosition.m_Rotation = NetUtils.GetNodeRotation(MathUtils.StartTangent(worldCurve), ownerDef.m_Rotation);
                    course.m_StartPosition.m_CourseDelta = 0f;
                    course.m_StartPosition.m_Elevation = sn.m_Curve.a.y;
                    course.m_StartPosition.m_ParentMesh = sn.m_ParentMesh.x;
                    course.m_StartPosition.m_Flags |= CoursePosFlags.IsFirst | CoursePosFlags.DisableMerge;

                    course.m_EndPosition.m_Position = sn.m_NodeIndex.y >= 0
                        ? ObjectUtils.LocalToWorld(ownerDef.m_Position, ownerDef.m_Rotation, nodePositions[sn.m_NodeIndex.y].xyz)
                        : worldCurve.d;
                    course.m_EndPosition.m_Rotation = NetUtils.GetNodeRotation(MathUtils.EndTangent(worldCurve), ownerDef.m_Rotation);
                    course.m_EndPosition.m_CourseDelta = 1f;
                    course.m_EndPosition.m_Elevation = sn.m_Curve.d.y;
                    course.m_EndPosition.m_ParentMesh = sn.m_ParentMesh.y;
                    course.m_EndPosition.m_Flags |= CoursePosFlags.IsLast | CoursePosFlags.DisableMerge;

                    if (course.m_StartPosition.m_Position.Equals(course.m_EndPosition.m_Position))
                    {
                        course.m_StartPosition.m_Flags |= CoursePosFlags.IsLast;
                        course.m_EndPosition.m_Flags |= CoursePosFlags.IsFirst;
                    }

                    EntityManager.AddComponentData(e, course);
                    if (sn.m_Upgrades != default)
                    {
                        EntityManager.AddComponentData(e, new Upgraded { m_Flags = sn.m_Upgrades });
                    }
                }
            }
            finally
            {
                nodePositions.Dispose();
            }
        }
    }

    /// <summary>
    /// Validates newly created vanilla industrial buildings in <see cref="SystemUpdatePhase.Modification2"/>
    /// (after <see cref="GenerateObjectsSystem"/> and before <see cref="Game.Objects.SubObjectSystem"/> /
    /// <see cref="Game.Objects.SearchSystem"/>) against underlying <see cref="IndustrialSectorCell"/> annotations.
    /// Compatible buildings receive <see cref="IndustrialBuildingSector"/>; incompatible buildings and any
    /// attached sub-elements are safely marked <see cref="Deleted"/> and replaced on the next
    /// <see cref="SystemUpdatePhase.Modification1"/>.
    /// </summary>
    public partial class IndustrialBuildingCheckSystem : GameSystemBase
    {
        private IndustrialZoneRegistrationSystem _regSystem;
        private PrefabSystem _prefabSystem;
        private Game.Zones.SearchSystem _zoneSearchSystem;
        private EntityQuery _createdBuildingQuery;
        private EntityQuery _industrialPrefabQuery;
        private uint _spawnCounter;

        protected override void OnCreate()
        {
            base.OnCreate();
            IndustrialSectorHelpers.ClearPrefabCaches();
            _regSystem = World.GetOrCreateSystemManaged<IndustrialZoneRegistrationSystem>();
            _prefabSystem = World.GetOrCreateSystemManaged<PrefabSystem>();
            _zoneSearchSystem = World.GetOrCreateSystemManaged<Game.Zones.SearchSystem>();
            _createdBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Created>(),
                    ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadOnly<Transform>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });
            _industrialPrefabQuery = GetEntityQuery(IndustrialSectorHelpers.GetIndustrialPrefabQueryDesc());

            RequireForUpdate(_createdBuildingQuery);
        }

        protected override void OnUpdate()
        {
            if (_regSystem == null || _regSystem.VanillaIndustrialZoneEntity == Entity.Null)
            {
                return;
            }

            NativeQuadTree<Entity, Bounds2> searchTree = _zoneSearchSystem.GetSearchTree(true, out JobHandle treeDeps);
            treeDeps.Complete();

            ComponentLookup<Block> blockLookup = GetComponentLookup<Block>(true);
            ComponentLookup<ValidArea> validAreaLookup = GetComponentLookup<ValidArea>(true);
            BufferLookup<Cell> cellLookup = GetBufferLookup<Cell>(true);
            BufferLookup<IndustrialSectorCell> sectorLookup = GetBufferLookup<IndustrialSectorCell>(true);

            using NativeArray<Entity> createdBuildings = _createdBuildingQuery.ToEntityArray(Allocator.Temp);
            for (int i = 0; i < createdBuildings.Length; i++)
            {
                Entity building = createdBuildings[i];
                PrefabRef prefabRef = EntityManager.GetComponentData<PrefabRef>(building);
                Entity prefab = prefabRef.m_Prefab;
                if (prefab == Entity.Null ||
                    EntityManager.HasComponent<SignatureBuildingData>(prefab) ||
                    EntityManager.HasComponent<PlaceholderBuildingData>(prefab) ||
                    EntityManager.HasComponent<PlaceableZonedBuildingData>(prefab) ||
                    !EntityManager.HasComponent<SpawnableBuildingData>(prefab) ||
                    !EntityManager.HasComponent<BuildingData>(prefab))
                {
                    continue;
                }

                SpawnableBuildingData spawnData = EntityManager.GetComponentData<SpawnableBuildingData>(prefab);
                if (spawnData.m_ZonePrefab != _regSystem.VanillaIndustrialZoneEntity)
                {
                    continue;
                }

                BuildingData bData = EntityManager.GetComponentData<BuildingData>(prefab);
                Transform transform = EntityManager.GetComponentData<Transform>(building);

                byte sectorId = IndustrialSectorHelpers.SampleMajoritySector(
                    searchTree,
                    transform,
                    bData.m_LotSize,
                    ref blockLookup,
                    ref validAreaLookup,
                    ref cellLookup,
                    ref sectorLookup);

                if (sectorId == 0 || !ZoneCatalog.TryGetDefinition(sectorId, out ZoneDefinition def))
                {
                    continue;
                }

                if (IndustrialSectorHelpers.IsBuildingCompatible(EntityManager, _prefabSystem, prefab, def))
                {
                    if (!EntityManager.HasComponent<IndustrialBuildingSector>(building))
                    {
                        EntityManager.AddComponentData(building, new IndustrialBuildingSector { m_SectorId = sectorId });
                    }
                    continue;
                }

                _spawnCounter++;
                if (IndustrialSectorHelpers.TryPickReplacementPrefab(
                        EntityManager,
                        _prefabSystem,
                        _industrialPrefabQuery,
                        _regSystem.VanillaIndustrialZoneEntity,
                        prefab,
                        bData,
                        spawnData,
                        def,
                        _spawnCounter,
                        out Entity replacementPrefab,
                        out BuildingData repBData))
                {
                    Transform repTransform = IndustrialSectorHelpers.AdjustReplacementTransform(transform, bData.m_LotSize, repBData.m_LotSize);

                    MarkBuildingAndSubElementsDeleted(building);
                    PendingBuildingSpawnQueue.Items.Add(new PendingBuildingSpawn
                    {
                        BuildingPrefab = replacementPrefab,
                        Transform = repTransform,
                        RandomSeed = (int)(building.Index + _spawnCounter * 7919)
                    });
                }
                else if (IndustrialSectorHelpers.IsResourceAndTypeCompatible(EntityManager, prefab, def))
                {
                    if (!EntityManager.HasComponent<IndustrialBuildingSector>(building))
                    {
                        EntityManager.AddComponentData(building, new IndustrialBuildingSector { m_SectorId = sectorId });
                    }
                }
            }
        }

        private void MarkBuildingAndSubElementsDeleted(Entity root)
        {
            if (!EntityManager.Exists(root))
            {
                return;
            }

            var toDelete = new List<Entity> { root };
            var seen = new HashSet<Entity> { root };

            for (int i = 0; i < toDelete.Count; i++)
            {
                Entity current = toDelete[i];

                if (EntityManager.HasBuffer<Game.Objects.SubObject>(current))
                {
                    using NativeArray<Game.Objects.SubObject> subObjs =
                        EntityManager.GetBuffer<Game.Objects.SubObject>(current).ToNativeArray(Allocator.Temp);
                    for (int j = 0; j < subObjs.Length; j++)
                    {
                        Entity child = subObjs[j].m_SubObject;
                        if (EntityManager.Exists(child) && seen.Add(child))
                        {
                            toDelete.Add(child);
                        }
                    }
                }

                if (EntityManager.HasBuffer<Game.Areas.SubArea>(current))
                {
                    using NativeArray<Game.Areas.SubArea> subAreas =
                        EntityManager.GetBuffer<Game.Areas.SubArea>(current).ToNativeArray(Allocator.Temp);
                    for (int j = 0; j < subAreas.Length; j++)
                    {
                        Entity area = subAreas[j].m_Area;
                        if (EntityManager.Exists(area) && seen.Add(area))
                        {
                            toDelete.Add(area);
                        }
                    }
                }

                if (EntityManager.HasBuffer<Game.Net.SubNet>(current))
                {
                    using NativeArray<Game.Net.SubNet> subNets =
                        EntityManager.GetBuffer<Game.Net.SubNet>(current).ToNativeArray(Allocator.Temp);
                    for (int j = 0; j < subNets.Length; j++)
                    {
                        Entity net = subNets[j].m_SubNet;
                        if (EntityManager.Exists(net) && seen.Add(net))
                        {
                            toDelete.Add(net);
                        }
                    }
                }

                if (EntityManager.HasBuffer<Game.Net.SubLane>(current))
                {
                    using NativeArray<Game.Net.SubLane> subLanes =
                        EntityManager.GetBuffer<Game.Net.SubLane>(current).ToNativeArray(Allocator.Temp);
                    for (int j = 0; j < subLanes.Length; j++)
                    {
                        Entity lane = subLanes[j].m_SubLane;
                        if (EntityManager.Exists(lane) && seen.Add(lane))
                        {
                            toDelete.Add(lane);
                        }
                    }
                }

                if (EntityManager.HasBuffer<Renter>(current))
                {
                    DynamicBuffer<Renter> renters = EntityManager.GetBuffer<Renter>(current);
                    for (int j = renters.Length - 1; j >= 0; j--)
                    {
                        Entity renter = renters[j].m_Renter;
                        if (EntityManager.Exists(renter) &&
                            EntityManager.HasComponent<CompanyData>(renter) &&
                            seen.Add(renter))
                        {
                            toDelete.Add(renter);
                        }
                    }
                    renters.Clear();
                }
            }

            for (int i = 0; i < toDelete.Count; i++)
            {
                Entity e = toDelete[i];
                if (EntityManager.HasComponent<PropertyRenter>(e))
                {
                    EntityManager.RemoveComponent<PropertyRenter>(e);
                }
                if (!EntityManager.HasComponent<Deleted>(e))
                {
                    EntityManager.AddComponentData(e, default(Deleted));
                }
            }
        }
    }

    /// <summary>
    /// Enforces zoned sector rules on company renters inside <see cref="IndustrialBuildingSector"/> buildings
    /// right before <see cref="PropertyProcessingSystem"/> processes rent actions.
    /// Evicts incompatible companies and immediately spawns & rents matching vanilla companies.
    /// </summary>
    public partial class IndustrialSectorEnforcementSystem : GameSystemBase
    {
        private struct PendingEviction
        {
            public Entity Building;
            public Entity Renter;
        }

        private struct PendingReplacement
        {
            public Entity Building;
            public ZoneDefinition Definition;
            public BuildingPropertyData BuildingProperty;
        }

        private struct CachedCompanyPrefab
        {
            public Entity Prefab;
            public EntityArchetype Archetype;
            public Resource OutputResource;
            public Resource StoredResources;
            public int ResourceIndex;
        }

        private PropertyProcessingSystem _propertyProcessingSystem;
        private IndustrialDemandSystem _industrialDemandSystem;
        private ResourceSystem _resourceSystem;
        private EntityQuery _sectorBuildingQuery;
        private EntityQuery _industrialCompanyPrefabQuery;
        private EntityQuery _storageCompanyPrefabQuery;
        private uint _rngState = 1337u;
        private bool _forceFullScan = true;
        private bool _prefabCacheBuilt;

        private readonly List<PendingEviction> _pendingEvictions = new List<PendingEviction>();
        private readonly List<PendingReplacement> _pendingReplacements = new List<PendingReplacement>();
        private readonly List<CachedCompanyPrefab> _cachedIndustrialPrefabs = new List<CachedCompanyPrefab>();
        private readonly List<CachedCompanyPrefab> _cachedStoragePrefabs = new List<CachedCompanyPrefab>();
        private readonly List<(Entity Prefab, EntityArchetype Arch, int Weight)> _matchesScratch = new List<(Entity, EntityArchetype, int)>();
        private readonly List<(Entity Prefab, EntityArchetype Arch, int Weight)> _fallbackMatchesScratch = new List<(Entity, EntityArchetype, int)>();

        protected override void OnCreate()
        {
            base.OnCreate();
            _propertyProcessingSystem = World.GetOrCreateSystemManaged<PropertyProcessingSystem>();
            _industrialDemandSystem = World.GetOrCreateSystemManaged<IndustrialDemandSystem>();
            _resourceSystem = World.GetOrCreateSystemManaged<ResourceSystem>();

            _sectorBuildingQuery = GetEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<IndustrialBuildingSector>(),
                    ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Renter>(),
                    ComponentType.ReadOnly<PrefabRef>()
                },
                None = new[]
                {
                    ComponentType.ReadOnly<Deleted>(),
                    ComponentType.ReadOnly<Temp>()
                }
            });

            _industrialCompanyPrefabQuery = GetEntityQuery(
                ComponentType.ReadOnly<ArchetypeData>(),
                ComponentType.ReadOnly<IndustrialCompanyData>(),
                ComponentType.ReadOnly<IndustrialProcessData>(),
                ComponentType.ReadOnly<PrefabData>(),
                ComponentType.Exclude<StorageCompanyData>(),
                ComponentType.Exclude<Deleted>());

            _storageCompanyPrefabQuery = GetEntityQuery(
                ComponentType.ReadOnly<ArchetypeData>(),
                ComponentType.ReadOnly<IndustrialCompanyData>(),
                ComponentType.ReadOnly<IndustrialProcessData>(),
                ComponentType.ReadOnly<StorageCompanyData>(),
                ComponentType.ReadOnly<PrefabData>(),
                ComponentType.Exclude<Deleted>());

            RequireForUpdate(_sectorBuildingQuery);
        }

        protected override void OnGameLoaded(Context serializationContext)
        {
            base.OnGameLoaded(serializationContext);
            _forceFullScan = true;
            _prefabCacheBuilt = false;
            _cachedIndustrialPrefabs.Clear();
            _cachedStoragePrefabs.Clear();
        }

        protected override void OnUpdate()
        {
            if (_propertyProcessingSystem == null || !_propertyProcessingSystem.Enabled)
            {
                return;
            }

            _pendingEvictions.Clear();
            _pendingReplacements.Clear();

            ComponentTypeHandle<IndustrialBuildingSector> sectorTypeHandle = GetComponentTypeHandle<IndustrialBuildingSector>(true);
            ComponentTypeHandle<PrefabRef> buildingPrefabTypeHandle = GetComponentTypeHandle<PrefabRef>(true);
            BufferTypeHandle<Renter> renterTypeHandle = GetBufferTypeHandle<Renter>(true);
            EntityTypeHandle entityTypeHandle = GetEntityTypeHandle();
            uint lastVersion = LastSystemVersion;
            bool forceFullScan = _forceFullScan;
            _forceFullScan = false;

            bool lookupsInitialized = false;
            ComponentLookup<BuildingPropertyData> buildingPropLookup = default;
            ComponentLookup<CompanyData> companyLookup = default;
            ComponentLookup<Game.Companies.StorageCompany> storageCompanyLookup = default;
            ComponentLookup<Game.Companies.ExtractorCompany> extractorCompanyLookup = default;
            ComponentLookup<PrefabRef> prefabRefLookup = default;
            ComponentLookup<StorageCompanyData> storageDataLookup = default;
            ComponentLookup<IndustrialProcessData> processDataLookup = default;

            using (NativeArray<ArchetypeChunk> chunks = _sectorBuildingQuery.ToArchetypeChunkArray(Allocator.Temp))
            {
                for (int c = 0; c < chunks.Length; c++)
                {
                    ArchetypeChunk chunk = chunks[c];
                    if (!forceFullScan &&
                        !chunk.DidChange(ref renterTypeHandle, lastVersion) &&
                        !chunk.DidChange(ref sectorTypeHandle, lastVersion) &&
                        !chunk.DidChange(ref buildingPrefabTypeHandle, lastVersion))
                    {
                        continue;
                    }

                    if (!lookupsInitialized)
                    {
                        buildingPropLookup = GetComponentLookup<BuildingPropertyData>(true);
                        companyLookup = GetComponentLookup<CompanyData>(true);
                        storageCompanyLookup = GetComponentLookup<Game.Companies.StorageCompany>(true);
                        extractorCompanyLookup = GetComponentLookup<Game.Companies.ExtractorCompany>(true);
                        prefabRefLookup = GetComponentLookup<PrefabRef>(true);
                        storageDataLookup = GetComponentLookup<StorageCompanyData>(true);
                        processDataLookup = GetComponentLookup<IndustrialProcessData>(true);
                        lookupsInitialized = true;
                    }

                    NativeArray<Entity> entities = chunk.GetNativeArray(entityTypeHandle);
                    NativeArray<IndustrialBuildingSector> sectors = chunk.GetNativeArray(ref sectorTypeHandle);
                    NativeArray<PrefabRef> prefabRefs = chunk.GetNativeArray(ref buildingPrefabTypeHandle);
                    BufferAccessor<Renter> renterAccessor = chunk.GetBufferAccessor(ref renterTypeHandle);

                    for (int i = 0; i < chunk.Count; i++)
                    {
                        if (!ZoneCatalog.TryGetDefinition(sectors[i].m_SectorId, out ZoneDefinition def))
                        {
                            continue;
                        }

                        Entity buildingPrefab = prefabRefs[i].m_Prefab;
                        if (buildingPrefab == Entity.Null || !buildingPropLookup.TryGetComponent(buildingPrefab, out BuildingPropertyData bProp))
                        {
                            continue;
                        }

                        DynamicBuffer<Renter> renters = renterAccessor[i];
                        if (renters.Length == 0)
                        {
                            continue;
                        }

                        Entity building = entities[i];
                        bool evictedAny = false;
                        bool hasValidCompany = false;

                        for (int r = renters.Length - 1; r >= 0; r--)
                        {
                            Entity renter = renters[r].m_Renter;
                            if (!companyLookup.HasComponent(renter))
                            {
                                continue;
                            }

                            if (IsCompanyCompatible(
                                    renter,
                                    def,
                                    ref storageCompanyLookup,
                                    ref extractorCompanyLookup,
                                    ref prefabRefLookup,
                                    ref storageDataLookup,
                                    ref processDataLookup))
                            {
                                hasValidCompany = true;
                                continue;
                            }

                            _pendingEvictions.Add(new PendingEviction
                            {
                                Building = building,
                                Renter = renter
                            });
                            evictedAny = true;
                        }

                        if (evictedAny && !hasValidCompany)
                        {
                            _pendingReplacements.Add(new PendingReplacement
                            {
                                Building = building,
                                Definition = def,
                                BuildingProperty = bProp
                            });
                        }
                    }
                }
            }

            if (_pendingEvictions.Count == 0)
            {
                return;
            }

            for (int i = 0; i < _pendingEvictions.Count; i++)
            {
                PendingEviction ev = _pendingEvictions[i];
                if (EntityManager.Exists(ev.Building) && EntityManager.HasBuffer<Renter>(ev.Building))
                {
                    DynamicBuffer<Renter> renters = EntityManager.GetBuffer<Renter>(ev.Building);
                    for (int r = renters.Length - 1; r >= 0; r--)
                    {
                        if (renters[r].m_Renter == ev.Renter)
                        {
                            renters.RemoveAt(r);
                            break;
                        }
                    }
                }

                if (EntityManager.Exists(ev.Renter))
                {
                    if (EntityManager.HasComponent<PropertyRenter>(ev.Renter))
                    {
                        EntityManager.RemoveComponent<PropertyRenter>(ev.Renter);
                    }
                    if (!EntityManager.HasComponent<Deleted>(ev.Renter))
                    {
                        EntityManager.AddComponentData(ev.Renter, default(Deleted));
                    }
                }
            }

            if (_pendingReplacements.Count == 0)
            {
                return;
            }

            NativeArray<int> indDemands = _industrialDemandSystem.GetResourceDemands(out JobHandle d1);
            NativeArray<int> storageDemands = _industrialDemandSystem.GetStorageCompanyDemands(out JobHandle d2);
            d1.Complete();
            d2.Complete();

            NativeQueue<RentAction> rentQueue = _propertyProcessingSystem.GetRentActionQueue(out JobHandle rDeps);
            rDeps.Complete();

            ResourcePrefabs resourcePrefabs = _resourceSystem.GetPrefabs();
            EnsureCompanyPrefabCache(resourcePrefabs);

            for (int i = 0; i < _pendingReplacements.Count; i++)
            {
                PendingReplacement req = _pendingReplacements[i];
                if (!EntityManager.Exists(req.Building))
                {
                    continue;
                }

                Entity replacementCompany = CreateMatchingCompany(req.Definition, req.BuildingProperty, indDemands, storageDemands);
                if (replacementCompany != Entity.Null)
                {
                    rentQueue.Enqueue(new RentAction
                    {
                        m_Property = req.Building,
                        m_Renter = replacementCompany,
                        m_Flags = req.Definition.IsWarehouseOnly ? RentActionFlags.Storage : default
                    });
                }
            }
        }

        private static bool IsCompanyCompatible(
            Entity companyEntity,
            ZoneDefinition def,
            ref ComponentLookup<Game.Companies.StorageCompany> storageCompanyLookup,
            ref ComponentLookup<Game.Companies.ExtractorCompany> extractorCompanyLookup,
            ref ComponentLookup<PrefabRef> prefabRefLookup,
            ref ComponentLookup<StorageCompanyData> storageDataLookup,
            ref ComponentLookup<IndustrialProcessData> processDataLookup)
        {
            if (!prefabRefLookup.TryGetComponent(companyEntity, out PrefabRef cPrefabRef) || cPrefabRef.m_Prefab == Entity.Null)
            {
                return false;
            }

            Entity companyPrefab = cPrefabRef.m_Prefab;
            bool isStorage = storageCompanyLookup.HasComponent(companyEntity);

            if (def.IsWarehouseOnly)
            {
                if (!isStorage)
                {
                    return false;
                }

                if (storageDataLookup.TryGetComponent(companyPrefab, out StorageCompanyData st) &&
                    (st.m_StoredResources & def.AllowedMask) != Resource.NoResource)
                {
                    return true;
                }

                return processDataLookup.TryGetComponent(companyPrefab, out IndustrialProcessData storageProcess) &&
                       (storageProcess.m_Output.m_Resource & def.AllowedMask) != Resource.NoResource;
            }

            if (isStorage || extractorCompanyLookup.HasComponent(companyEntity))
            {
                return false;
            }

            return processDataLookup.TryGetComponent(companyPrefab, out IndustrialProcessData process) &&
                   (process.m_Output.m_Resource & def.AllowedMask) != Resource.NoResource;
        }

        private void EnsureCompanyPrefabCache(ResourcePrefabs resourcePrefabs)
        {
            if (_prefabCacheBuilt)
            {
                return;
            }

            _cachedIndustrialPrefabs.Clear();
            _cachedStoragePrefabs.Clear();

            using (NativeArray<Entity> indPrefabs = _industrialCompanyPrefabQuery.ToEntityArray(Allocator.Temp))
            {
                for (int i = 0; i < indPrefabs.Length; i++)
                {
                    Entity prefab = indPrefabs[i];
                    IndustrialProcessData process = EntityManager.GetComponentData<IndustrialProcessData>(prefab);
                    Resource outputRes = process.m_Output.m_Resource;
                    if (outputRes == Resource.NoResource)
                    {
                        continue;
                    }

                    Entity resPrefab = resourcePrefabs[outputRes];
                    if (resPrefab != Entity.Null &&
                        EntityManager.HasComponent<ResourceData>(resPrefab) &&
                        EntityManager.GetComponentData<ResourceData>(resPrefab).m_IsMaterial)
                    {
                        continue;
                    }

                    _cachedIndustrialPrefabs.Add(new CachedCompanyPrefab
                    {
                        Prefab = prefab,
                        Archetype = EntityManager.GetComponentData<ArchetypeData>(prefab).m_Archetype,
                        OutputResource = outputRes,
                        StoredResources = Resource.NoResource,
                        ResourceIndex = EconomyUtils.GetResourceIndex(outputRes)
                    });
                }
            }

            using (NativeArray<Entity> stPrefabs = _storageCompanyPrefabQuery.ToEntityArray(Allocator.Temp))
            {
                for (int i = 0; i < stPrefabs.Length; i++)
                {
                    Entity prefab = stPrefabs[i];
                    IndustrialProcessData process = EntityManager.GetComponentData<IndustrialProcessData>(prefab);
                    Resource outputRes = process.m_Output.m_Resource;
                    StorageCompanyData st = EntityManager.GetComponentData<StorageCompanyData>(prefab);
                    if (outputRes == Resource.NoResource || st.m_StoredResources == Resource.NoResource)
                    {
                        continue;
                    }

                    _cachedStoragePrefabs.Add(new CachedCompanyPrefab
                    {
                        Prefab = prefab,
                        Archetype = EntityManager.GetComponentData<ArchetypeData>(prefab).m_Archetype,
                        OutputResource = outputRes,
                        StoredResources = st.m_StoredResources,
                        ResourceIndex = EconomyUtils.GetResourceIndex(outputRes)
                    });
                }
            }

            _prefabCacheBuilt = true;
        }

        private Entity CreateMatchingCompany(
            ZoneDefinition def,
            BuildingPropertyData bProp,
            NativeArray<int> indDemands,
            NativeArray<int> storageDemands)
        {
            List<CachedCompanyPrefab> sourcePrefabs = def.IsWarehouseOnly ? _cachedStoragePrefabs : _cachedIndustrialPrefabs;
            NativeArray<int> demands = def.IsWarehouseOnly ? storageDemands : indDemands;
            Resource bAllowed = def.IsWarehouseOnly ? bProp.m_AllowedStored : bProp.m_AllowedManufactured;

            _matchesScratch.Clear();
            _fallbackMatchesScratch.Clear();

            for (int i = 0; i < sourcePrefabs.Count; i++)
            {
                CachedCompanyPrefab entry = sourcePrefabs[i];
                if (!EntityManager.IsComponentEnabled<PrefabData>(entry.Prefab))
                {
                    continue;
                }

                if (!def.IsWarehouseOnly)
                {
                    if ((entry.OutputResource & def.AllowedMask) == Resource.NoResource)
                    {
                        continue;
                    }
                }
                else if ((entry.StoredResources & def.AllowedMask) == Resource.NoResource &&
                         (entry.OutputResource & def.AllowedMask) == Resource.NoResource)
                {
                    continue;
                }

                int weight = (entry.ResourceIndex >= 0 && entry.ResourceIndex < demands.Length)
                    ? math.max(1, demands[entry.ResourceIndex])
                    : 1;

                if (bAllowed == Resource.NoResource || (entry.OutputResource & bAllowed) != Resource.NoResource)
                {
                    _matchesScratch.Add((entry.Prefab, entry.Archetype, weight));
                }
                else
                {
                    _fallbackMatchesScratch.Add((entry.Prefab, entry.Archetype, weight));
                }
            }

            List<(Entity Prefab, EntityArchetype Arch, int Weight)> pool =
                _matchesScratch.Count > 0 ? _matchesScratch : _fallbackMatchesScratch;
            if (pool.Count == 0)
            {
                return Entity.Null;
            }

            int totalWeight = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                totalWeight += pool[i].Weight;
            }

            _rngState = _rngState * 1664525u + 1013904223u;
            int roll = (int)(_rngState % (uint)math.max(1, totalWeight));
            int cumulative = 0;
            (Entity Prefab, EntityArchetype Arch, int Weight) chosen = pool[0];

            for (int i = 0; i < pool.Count; i++)
            {
                cumulative += pool[i].Weight;
                if (roll < cumulative)
                {
                    chosen = pool[i];
                    break;
                }
            }

            Entity company = EntityManager.CreateEntity(chosen.Arch);
            EntityManager.SetComponentData(company, new PrefabRef { m_Prefab = chosen.Prefab });
            return company;
        }
    }
}
