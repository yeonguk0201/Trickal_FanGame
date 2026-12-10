using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace TrickalFanGame.Room
{
    [Flags]
    public enum SpawnPointPlacementRole
    {
        None = 0,
        MeleePressure = 1 << 0,
        RearFiring = 1 << 1,
        ChargeLane = 1 << 2,
        AllCombat = MeleePressure | RearFiring | ChargeLane,
        // Layout-Fly (2026-11-28): a point only flying enemies (쥬비, 대왕쥬비) take. It never combines with the
        // combat roles, and it may sit where feet cannot reach (a pit island), since its enemy flies out.
        Flight = 1 << 3,
    }

    [Serializable]
    public struct RoomTemplateDoor
    {
        [SerializeField] private RoomDoorDirection direction;
        [SerializeField] private Vector2 slotPosition;
        [SerializeField] private Vector2 safeEntryPosition;
        // Ell-0: the shape cell (anchor offset) whose side holds this door; (0, 0) for a single-cell room.
        [SerializeField] private Vector2Int cell;

        public RoomTemplateDoor(
            RoomDoorDirection configuredDirection,
            Vector2 configuredSlotPosition,
            Vector2 configuredSafeEntryPosition)
            : this(Vector2Int.zero, configuredDirection, configuredSlotPosition, configuredSafeEntryPosition)
        {
        }

        public RoomTemplateDoor(
            Vector2Int configuredCell,
            RoomDoorDirection configuredDirection,
            Vector2 configuredSlotPosition,
            Vector2 configuredSafeEntryPosition)
        {
            cell = configuredCell;
            direction = configuredDirection;
            slotPosition = configuredSlotPosition;
            safeEntryPosition = configuredSafeEntryPosition;
        }

        public RoomGridPosition Cell => new(cell.x, cell.y);
        public RoomDoorKey Key => new(Cell, direction);
        public RoomDoorDirection Direction => direction;
        public Vector2 SlotPosition => slotPosition;
        public Vector2 SafeEntryPosition => safeEntryPosition;
    }

    // A chest authored into a Layout (T7). It stands in the room from the first build instead of rolling on clear.
    [Serializable]
    public struct RoomTemplateChest
    {
        [SerializeField] private string chestId;
        [SerializeField] private ChestKind kind;
        [SerializeField] private Vector2 localPosition;

        public RoomTemplateChest(string configuredChestId, ChestKind configuredKind, Vector2 configuredLocalPosition)
        {
            chestId = configuredChestId;
            kind = configuredKind;
            localPosition = configuredLocalPosition;
        }

        public string ChestId => chestId;
        public ChestKind Kind => kind;
        public Vector2 LocalPosition => localPosition;
    }

    // Layout-Wave-2 (2026-11-25): what a fixed wave entry makes of its enemies. Random keeps the floor's elite and
    // champion rolls; the others override them (Normal blocks both). Append only: stored in room templates.
    public enum RoomLayoutVariant
    {
        Random = 0,
        Normal = 1,
        Elite = 2,
        // A champion whose death property is picked from the slot's seed, as a rolled champion's is.
        Champion = 3,
        ChampionPuddle = 4,
        ChampionShots = 5,
        ChampionBlast = 6,
        ChampionUndying = 7,
    }

    // One entry of a fixed Layout wave: its enemies, the SpawnPoints they may use (0-based; empty means any
    // role-compatible point) and the variant they take.
    [Serializable]
    public struct RoomLayoutWaveEntry
    {
        [SerializeField] private EncounterSpawnRule rule;
        [SerializeField] private int[] spawnPoints;
        [SerializeField] private RoomLayoutVariant variant;

        public RoomLayoutWaveEntry(EncounterSpawnRule configuredRule, int[] configuredSpawnPoints = null,
            RoomLayoutVariant configuredVariant = RoomLayoutVariant.Random)
        {
            rule = configuredRule;
            spawnPoints = configuredSpawnPoints != null ? (int[])configuredSpawnPoints.Clone() : Array.Empty<int>();
            variant = configuredVariant;
        }

        public EncounterSpawnRule Rule => rule;
        public IReadOnlyList<int> SpawnPoints => spawnPoints ?? Array.Empty<int>();
        public bool IsPinned => SpawnPoints.Count > 0;
        public RoomLayoutVariant Variant => variant;
    }

    // Layout-Wave (2026-11-24): one wave a room Layout fixes. An auto wave takes the wave of the Encounter the room
    // rolls (the old rule); a fixed wave places its own entries. A room without layout waves keeps the old rule
    // entirely.
    [Serializable]
    public struct RoomLayoutWave
    {
        [SerializeField] private bool auto;
        [SerializeField] private RoomLayoutWaveEntry[] entries;

        public RoomLayoutWave(bool configuredAuto, EncounterSpawnRule[] configuredSpawnRules)
            : this(configuredAuto, configuredSpawnRules?.Select(rule => new RoomLayoutWaveEntry(rule)).ToArray())
        {
        }

        public RoomLayoutWave(bool configuredAuto, RoomLayoutWaveEntry[] configuredEntries)
        {
            auto = configuredAuto;
            entries = configuredAuto
                ? Array.Empty<RoomLayoutWaveEntry>()
                : configuredEntries ?? Array.Empty<RoomLayoutWaveEntry>();
        }

        public static RoomLayoutWave Auto => new(true, (RoomLayoutWaveEntry[])null);
        public bool IsAuto => auto;
        public IReadOnlyList<RoomLayoutWaveEntry> Entries => entries ?? Array.Empty<RoomLayoutWaveEntry>();
        public IReadOnlyList<EncounterSpawnRule> SpawnRules => Entries.Select(entry => entry.Rule).ToArray();
        public int FixedEnemyCount => auto ? 0 : Entries.Sum(entry => entry.Rule.Count);
    }

    [CreateAssetMenu(fileName = "RoomTemplate", menuName = "Trickal Fan Game/Room Template")]
    public sealed class RoomTemplateDefinition : ScriptableObject
    {
        [SerializeField] private string templateId;
        [SerializeField] private RoomProfile profile;
        [SerializeField] private GameObject roomPrefab;
        [SerializeField] private RoomType[] allowedRoomTypes = Array.Empty<RoomType>();
        [SerializeField, Min(1)] private int minimumFloor = 1;
        [SerializeField, Min(1)] private int maximumFloor = 99;
        [SerializeField] private RoomTemplateDoor[] doorSlots = Array.Empty<RoomTemplateDoor>();
        [SerializeField] private Vector2[] spawnPoints = Array.Empty<Vector2>();
        [SerializeField] private SpawnPointPlacementRole[] spawnPointRoles =
            Array.Empty<SpawnPointPlacementRole>();
        // Added to the resolved Encounter threat to form the room difficulty score (obstacles, later traps).
        [SerializeField] private int layoutDifficultyModifier;
        // Relative chance among the compatible candidates of a room. Rooms that give more than an ordinary room
        // (authored chests, many resource obstacles) use a lower weight.
        [SerializeField, Min(1)] private int selectionWeight = DefaultSelectionWeight;
        [SerializeField] private RoomTemplateChest[] authoredChests = Array.Empty<RoomTemplateChest>();
        [SerializeField] private RoomLayoutWave[] layoutWaves = Array.Empty<RoomLayoutWave>();
        // Layout-Roles (2026-11-26): a room Layout may set its SpawnPoints' roles freely and keep enemies out of its
        // Encounter waves. Such a room fights only the Encounters that still fit; the importer requires at least one.
        [SerializeField] private bool customSpawnPointRoles;
        [SerializeField] private EncounterEnemyRole[] excludedEnemies = Array.Empty<EncounterEnemyRole>();
        // Layout-Empty (2026-11-28): a room Layout with no enemies ("waves: none"). It takes an ordinary combat room's
        // place, rolls no Encounter, starts cleared like the start room (no clear reward) and needs no SpawnPoint.
        [SerializeField] private bool combatFree;
        // Clear-Chest (2026-11-30): a combat room marked "clearChest: none" places no clear chest.
        [SerializeField] private bool noClearChest;
        // Layout-Only (2026-11-30): a code-built room kept for the start, reward and shop rooms (and the verifiers
        // that build it) but no longer drawn for an intermediate room, which uses the room Layout files only.
        [SerializeField] private bool retiredFromIntermediateRooms;
        // Boss-Room-0 (2026-11-30): a boss room of this template's floors always uses an exclusive boss template (no
        // shared room such as basic-standard), and is placed before the floor's other rooms so it always fits.
        [SerializeField] private bool exclusiveBossRoom;
        // Ell-0: the floor-grid cells the room covers. A multi-cell template has one door slot per outer cell side.
        [SerializeField] private RoomShapeKind shape;

        public const int DefaultSelectionWeight = 100;
        public const int MaximumLayoutWaves = 6;
        // The spacing a fixed Layout wave keeps from the player's entry and the door when no Encounter gives one.
        public const float DefaultMinimumPlayerDistance = 1.5f;
        public const float DefaultMinimumDoorDistance = 2f;

        public string TemplateId => templateId;
        public RoomProfile Profile => profile;
        public GameObject RoomPrefabAsset => roomPrefab;
        public IReadOnlyList<RoomType> AllowedRoomTypes => allowedRoomTypes;
        public int MinimumFloor => minimumFloor;
        public int MaximumFloor => maximumFloor;
        public IReadOnlyList<RoomTemplateDoor> DoorSlots => doorSlots;
        public IReadOnlyList<Vector2> SpawnPoints => spawnPoints;
        public IReadOnlyList<SpawnPointPlacementRole> SpawnPointRoles => spawnPointRoles;
        public int LayoutDifficultyModifier => layoutDifficultyModifier;
        public int SelectionWeight => Mathf.Max(1, selectionWeight);
        public IReadOnlyList<RoomTemplateChest> AuthoredChests => authoredChests ?? Array.Empty<RoomTemplateChest>();
        public IReadOnlyList<RoomLayoutWave> LayoutWaves => layoutWaves ?? Array.Empty<RoomLayoutWave>();
        public bool HasLayoutWaves => LayoutWaves.Count > 0;
        // Layout-Fixed (2026-11-28): every wave is written out, so the room fights exactly those enemies and rolls no
        // Encounter. Its floors are the author's call ('floors:'), not an Encounter score.
        public bool HasOnlyFixedWaves => HasLayoutWaves && LayoutWaves.All(wave => !wave.IsAuto);
        public bool HasCustomSpawnPointRoles => customSpawnPointRoles;
        public IReadOnlyList<EncounterEnemyRole> ExcludedEnemies => excludedEnemies ?? Array.Empty<EncounterEnemyRole>();
        // Rooms that narrow their Encounters skip the ones that cannot be placed instead of failing generation.
        public bool RestrictsEncounters => customSpawnPointRoles || ExcludedEnemies.Count > 0;
        public bool ExcludesEnemy(EncounterEnemyRole role) => excludedEnemies != null && Array.IndexOf(excludedEnemies, role) >= 0;
        public bool IsCombatFree => combatFree;

        public void ConfigureCombatFree(bool configuredCombatFree)
        {
            combatFree = configuredCombatFree;
        }

        public bool IsRetiredFromIntermediateRooms => retiredFromIntermediateRooms;
        public bool IsExclusiveBossRoom => exclusiveBossRoom;
        public RoomShapeKind Shape => shape;

        public void ConfigureShape(RoomShapeKind configuredShape)
        {
            shape = configuredShape;
        }

        public bool TryGetDoor(RoomDoorKey key, out RoomTemplateDoor door)
        {
            if (doorSlots != null)
                foreach (RoomTemplateDoor candidate in doorSlots)
                    if (candidate.Key.Equals(key)) { door = candidate; return true; }
            door = default;
            return false;
        }

        public void ConfigureExclusiveBossRoom(bool exclusive)
        {
            exclusiveBossRoom = exclusive;
        }

        public void ConfigureRetiredFromIntermediateRooms(bool retired)
        {
            retiredFromIntermediateRooms = retired;
        }

        // A combat room places a clear chest unless its Layout says "clearChest: none"; a room without enemies never.
        public bool GivesClearChest => !combatFree && !noClearChest;

        public void ConfigureNoClearChest(bool configuredNoClearChest)
        {
            noClearChest = configuredNoClearChest;
        }

        public void ConfigureLayoutDifficultyModifier(int modifier)
        {
            layoutDifficultyModifier = modifier;
        }

        public void ConfigureSelectionWeight(int weight)
        {
            selectionWeight = Mathf.Max(1, weight);
        }

        public void ConfigureAuthoredChests(RoomTemplateChest[] chests)
        {
            authoredChests = chests != null ? (RoomTemplateChest[])chests.Clone() : Array.Empty<RoomTemplateChest>();
        }

        // Layout-Roles: roles replace the SpawnPoint roles when given (one per SpawnPoint).
        public void ConfigureEncounterRestrictions(SpawnPointPlacementRole[] roles, EncounterEnemyRole[] excluded)
        {
            customSpawnPointRoles = roles != null;
            if (roles != null) spawnPointRoles = (SpawnPointPlacementRole[])roles.Clone();
            excludedEnemies = excluded != null ? excluded.Distinct().ToArray() : Array.Empty<EncounterEnemyRole>();
        }

        public void ConfigureLayoutWaves(RoomLayoutWave[] waves)
        {
            layoutWaves = waves != null ? (RoomLayoutWave[])waves.Clone() : Array.Empty<RoomLayoutWave>();
        }

        // Layout-Wave: the room's waves once the Encounter is chosen. Auto waves reuse the Encounter's resolved
        // waves (cycling when the Layout asks for more waves than it has); fixed waves are placed with the
        // Encounter's safety distances and the same SpawnPoint, door and floor rules as any Encounter wave.
        public bool TryApplyLayoutWaves(EncounterDefinition encounter, IReadOnlyList<ResolvedEncounterSpawn[]> encounterWaves,
            int floorNumber, IReadOnlyList<GeneratedRoomConnection> connections, int selectionSeed,
            out ResolvedEncounterSpawn[][] waves, out string error) =>
            TryApplyLayoutWaves(encounter, encounterWaves, floorNumber, connections, selectionSeed, out waves, out _,
                out error);

        // Layout-Wave-2: variants holds, per placed enemy, the variant its entry fixes (Random for auto waves).
        public bool TryApplyLayoutWaves(EncounterDefinition encounter, IReadOnlyList<ResolvedEncounterSpawn[]> encounterWaves,
            int floorNumber, IReadOnlyList<GeneratedRoomConnection> connections, int selectionSeed,
            out ResolvedEncounterSpawn[][] waves, out RoomLayoutVariant[][] variants, out string error)
        {
            if (!HasLayoutWaves)
            {
                waves = encounterWaves?.ToArray() ?? Array.Empty<ResolvedEncounterSpawn[]>();
                variants = null;
                error = null;
                return true;
            }

            waves = new ResolvedEncounterSpawn[LayoutWaves.Count][];
            variants = new RoomLayoutVariant[LayoutWaves.Count][];
            for (int index = 0; index < waves.Length; index++)
            {
                RoomLayoutWave wave = LayoutWaves[index];
                if (wave.IsAuto)
                {
                    if (encounterWaves == null || encounterWaves.Count == 0)
                    {
                        error = $"Room template '{templateId}' wave {index + 1} is auto but no Encounter wave exists.";
                        return false;
                    }

                    waves[index] = (ResolvedEncounterSpawn[])encounterWaves[index % encounterWaves.Count].Clone();
                    variants[index] = new RoomLayoutVariant[waves[index].Length];
                    continue;
                }

                float playerDistance = encounter != null
                    ? encounter.MinimumPlayerDistance
                    : DefaultMinimumPlayerDistance;
                float doorDistance = encounter != null ? encounter.MinimumDoorDistance : DefaultMinimumDoorDistance;
                if (!TryResolveLayoutWave(index, floorNumber, connections, selectionSeed, playerDistance, doorDistance,
                        out waves[index], out variants[index], out error))
                    return false;
            }

            error = null;
            return true;
        }

        // One fixed Layout wave placed on the room. Entries with SpawnPoints go first so the free entries never take
        // a point an entry is pinned to; the order is fixed, so the same seed places the same enemies.
        public bool TryResolveLayoutWave(int waveIndex, int floorNumber,
            IReadOnlyList<GeneratedRoomConnection> connections, int selectionSeed, float minimumPlayerDistance,
            float minimumDoorDistance, out ResolvedEncounterSpawn[] spawns, out RoomLayoutVariant[] variants,
            out string error)
        {
            spawns = Array.Empty<ResolvedEncounterSpawn>();
            variants = Array.Empty<RoomLayoutVariant>();
            if (waveIndex < 0 || waveIndex >= LayoutWaves.Count || LayoutWaves[waveIndex].IsAuto)
            {
                error = $"Room template '{templateId}' has no fixed layout wave {waveIndex + 1}.";
                return false;
            }

            RoomLayoutWaveEntry[] ordered = LayoutWaves[waveIndex].Entries
                .OrderBy(entry => entry.IsPinned ? 0 : 1).ToArray();
            if (!EncounterDefinition.TryResolveRules($"layout {templateId}", waveIndex + 1,
                    ordered.Select(entry => entry.Rule).ToArray(), this, floorNumber, connections, waveIndex,
                    selectionSeed, minimumPlayerDistance, minimumDoorDistance,
                    ordered.Select(entry => entry.SpawnPoints).ToArray(), false, out spawns, out error))
                return false;
            variants = ordered.SelectMany(entry => Enumerable.Repeat(entry.Variant, entry.Rule.Count)).ToArray();
            return true;
        }

        public static string SpawnPointId(int index) => $"spawn-{index + 1:00}";

        public bool SupportsEnemyRole(int spawnPointIndex, EncounterEnemyRole enemyRole)
        {
            if (spawnPointRoles == null || spawnPointIndex < 0 || spawnPointIndex >= spawnPointRoles.Length)
            {
                return false;
            }

            // Layout-Fly: a flight point takes a flying enemy whatever its usual role, and nothing else.
            if (spawnPointRoles[spawnPointIndex] == SpawnPointPlacementRole.Flight) return Flies(enemyRole);
            SpawnPointPlacementRole required = RequiredPlacementRole(enemyRole);
            return required == SpawnPointPlacementRole.None ||
                   (spawnPointRoles[spawnPointIndex] & required) == required;
        }

        // The enemies whose body flies over pits (EnemyFlight on JyubiEnemy and JyubiKing).
        public static bool Flies(EncounterEnemyRole enemyRole) =>
            enemyRole is EncounterEnemyRole.Jyubi or EncounterEnemyRole.JyubiKing;

        private bool TryValidateLayoutWaves(out string error)
        {
            if (LayoutWaves.Count > MaximumLayoutWaves)
            {
                error = $"Room template '{templateId}' has {LayoutWaves.Count} layout waves; at most {MaximumLayoutWaves}.";
                return false;
            }

            if (ExcludedEnemies.Any(role => role == EncounterEnemyRole.Boss ||
                                            !Enum.IsDefined(typeof(EncounterEnemyRole), role)))
            {
                error = $"Room template '{templateId}' excludes an invalid enemy.";
                return false;
            }

            for (int index = 0; index < LayoutWaves.Count; index++)
            {
                RoomLayoutWave wave = LayoutWaves[index];
                if (wave.IsAuto) continue;
                if (wave.SpawnRules.Count == 0)
                {
                    error = $"Room template '{templateId}' layout wave {index + 1} fixes no enemy.";
                    return false;
                }

                foreach (RoomLayoutWaveEntry entry in wave.Entries)
                {
                    EncounterSpawnRule rule = entry.Rule;
                    HashSet<EncounterEnemyRole> roles = new();
                    if (rule.Count < 1 || !string.Equals(rule.SpawnGroupId, "all", StringComparison.Ordinal) ||
                        rule.Candidates.Any(candidate => candidate.Weight < 1 ||
                                                         candidate.EnemyRole == EncounterEnemyRole.Boss ||
                                                         !Enum.IsDefined(typeof(EncounterEnemyRole), candidate.EnemyRole) ||
                                                         !roles.Add(candidate.EnemyRole)))
                    {
                        error = $"Room template '{templateId}' layout wave {index + 1} has an invalid enemy entry.";
                        return false;
                    }

                    // Layout-Wave-2: pinned SpawnPoints exist, repeat no point and hold the entry's enemies.
                    if (entry.IsPinned &&
                        (entry.SpawnPoints.Any(point => point < 0 || point >= SpawnPoints.Count) ||
                         entry.SpawnPoints.Distinct().Count() != entry.SpawnPoints.Count ||
                         entry.SpawnPoints.Count < rule.Count))
                    {
                        error = $"Room template '{templateId}' layout wave {index + 1} pins {rule.Count} enemies to " +
                                $"SpawnPoints [{string.Join(", ", entry.SpawnPoints.Select(point => point + 1))}] " +
                                $"of {SpawnPoints.Count}.";
                        return false;
                    }

                    if (!Enum.IsDefined(typeof(RoomLayoutVariant), entry.Variant) ||
                        !rule.Candidates.All(candidate => LayoutVariantAllows(entry.Variant, candidate.EnemyRole)))
                    {
                        error = $"Room template '{templateId}' layout wave {index + 1} gives {entry.Variant} to an " +
                                "enemy that cannot take it.";
                        return false;
                    }
                }
            }

            error = null;
            return true;
        }

        // Layout-Wave-2: 쥬비 never becomes an elite or champion, and 자폭형 never takes the death blast.
        public static bool LayoutVariantAllows(RoomLayoutVariant variant, EncounterEnemyRole role) => variant switch
        {
            RoomLayoutVariant.Random or RoomLayoutVariant.Normal => true,
            RoomLayoutVariant.ChampionBlast => EnemyVariantRules.IsEligible(role) &&
                                               role != EncounterEnemyRole.SelfDestruct,
            _ => EnemyVariantRules.IsEligible(role),
        };

        public static SpawnPointPlacementRole RequiredPlacementRole(EncounterEnemyRole enemyRole)
        {
            return enemyRole switch
            {
                EncounterEnemyRole.Chaser => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.FastChaser => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.Jyubi => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.FourWayShooter => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.SplittingChaser => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.SelfDestruct => SpawnPointPlacementRole.MeleePressure,
                // Enemy-13: 잠복형 closes in under the floor, so it starts on a melee point.
                EncounterEnemyRole.Ambusher => SpawnPointPlacementRole.MeleePressure,
                // Attribute-0: the ribbon, the leaper and the healer close in; the two throwers stay at the back.
                EncounterEnemyRole.RibbonLasher => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.Leaper => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.BurrowHealer => SpawnPointPlacementRole.MeleePressure,
                EncounterEnemyRole.FanShooter => SpawnPointPlacementRole.RearFiring,
                EncounterEnemyRole.BoomerangThrower => SpawnPointPlacementRole.RearFiring,
                EncounterEnemyRole.Ranged => SpawnPointPlacementRole.RearFiring,
                EncounterEnemyRole.Sniper => SpawnPointPlacementRole.RearFiring,
                // Enemy-11: 대왕쥬비 keeps its distance, so it starts on a far rear point like the shooters.
                EncounterEnemyRole.JyubiKing => SpawnPointPlacementRole.RearFiring,
                // Enemy-12: 곡사형 throws from the back like the shooters.
                EncounterEnemyRole.Lobber => SpawnPointPlacementRole.RearFiring,
                EncounterEnemyRole.Charging => SpawnPointPlacementRole.ChargeLane,
                // Bosses use dedicated room templates and are not selected through the normal Spawn-1 contract.
                EncounterEnemyRole.Boss => SpawnPointPlacementRole.None,
                _ => SpawnPointPlacementRole.None,
            };
        }

        public bool TryResolveSpawnReference(
            string spawnPointId,
            string spawnGroupId,
            int count,
            out int[] indices,
            out string error)
        {
            indices = Array.Empty<int>();
            if (count < 1)
            {
                error = "A spawn reference requires a positive count.";
                return false;
            }

            bool usesPoint = !string.IsNullOrWhiteSpace(spawnPointId);
            bool usesGroup = !string.IsNullOrWhiteSpace(spawnGroupId);
            if (usesPoint == usesGroup)
            {
                error = "A spawn reference must use exactly one SpawnPoint ID or SpawnGroup ID.";
                return false;
            }

            if (usesPoint)
            {
                if (count != 1)
                {
                    error = $"SpawnPoint '{spawnPointId}' can host exactly one enemy per wave.";
                    return false;
                }

                for (int index = 0; index < spawnPoints.Length; index++)
                {
                    if (string.Equals(spawnPointId, SpawnPointId(index), StringComparison.Ordinal))
                    {
                        indices = new[] { index };
                        error = null;
                        return true;
                    }
                }

                error = $"Room template '{templateId}' has no SpawnPoint ID '{spawnPointId}'.";
                return false;
            }

            if (!string.Equals(spawnGroupId, "all", StringComparison.Ordinal))
            {
                error = $"Room template '{templateId}' has no SpawnGroup ID '{spawnGroupId}'.";
                return false;
            }

            if (count > spawnPoints.Length)
            {
                error = $"SpawnGroup 'all' has {spawnPoints.Length} points but requires {count}.";
                return false;
            }

            indices = new int[count];
            for (int index = 0; index < count; index++) indices[index] = index;
            error = null;
            return true;
        }

        public bool SupportsRoomType(RoomType roomType)
        {
            if (allowedRoomTypes == null)
            {
                return false;
            }

            foreach (RoomType allowedRoomType in allowedRoomTypes)
            {
                if (allowedRoomType == roomType)
                {
                    return true;
                }
            }

            return false;
        }

        public bool SupportsFloor(int floorNumber) =>
            floorNumber >= minimumFloor && floorNumber <= maximumFloor;

        public bool SupportsConnections(IReadOnlyList<GeneratedRoomConnection> connections)
        {
            if (connections == null || doorSlots == null)
            {
                return false;
            }

            foreach (GeneratedRoomConnection connection in connections)
            {
                if (!TryGetDoor(connection.DoorKey, out _))
                {
                    return false;
                }
            }

            return true;
        }

        public void Configure(
            string configuredTemplateId,
            RoomProfile configuredProfile,
            GameObject configuredRoomPrefab,
            RoomType[] configuredAllowedRoomTypes,
            RoomTemplateDoor[] configuredDoorSlots,
            Vector2[] configuredSpawnPoints,
            int configuredMinimumFloor = 1,
            int configuredMaximumFloor = 99,
            SpawnPointPlacementRole[] configuredSpawnPointRoles = null)
        {
            templateId = configuredTemplateId;
            profile = configuredProfile;
            roomPrefab = configuredRoomPrefab;
            allowedRoomTypes = configuredAllowedRoomTypes ?? Array.Empty<RoomType>();
            minimumFloor = configuredMinimumFloor;
            maximumFloor = configuredMaximumFloor;
            doorSlots = configuredDoorSlots ?? Array.Empty<RoomTemplateDoor>();
            spawnPoints = configuredSpawnPoints ?? Array.Empty<Vector2>();
            spawnPointRoles = configuredSpawnPointRoles != null
                ? (SpawnPointPlacementRole[])configuredSpawnPointRoles.Clone()
                : BuildDefaultSpawnPointRoles(spawnPoints);
        }

        public bool TryValidate(out string error)
        {
            if (!StableRoomId.TryValidate(templateId, "Room template", out error))
            {
                return false;
            }

            if (!TryValidateLayoutWaves(out error)) return false;

            if (profile == null)
            {
                error = $"Room template '{templateId}' has a missing profile.";
                return false;
            }

            if (!profile.TryValidate(out error))
            {
                error = $"Room template '{templateId}' has an invalid profile. {error}";
                return false;
            }

            RoomPrefab prefab = roomPrefab != null ? roomPrefab.GetComponent<RoomPrefab>() : null;
            if (prefab == null)
            {
                error = $"Room template '{templateId}' has a missing RoomPrefab.";
                return false;
            }

            if (!prefab.TryValidate(out error))
            {
                error = $"Room template '{templateId}' has an invalid RoomPrefab. {error}";
                return false;
            }

            if (allowedRoomTypes == null || allowedRoomTypes.Length == 0)
            {
                error = $"Room template '{templateId}' needs at least one allowed RoomType.";
                return false;
            }

            if (minimumFloor < 1 || maximumFloor < minimumFloor)
            {
                error = $"Room template '{templateId}' has an invalid floor range.";
                return false;
            }

            if (exclusiveBossRoom && (allowedRoomTypes.Length != 1 || allowedRoomTypes[0] != RoomType.Boss))
            {
                error = $"Room template '{templateId}' is an exclusive boss room but allows other RoomTypes.";
                return false;
            }

            HashSet<RoomType> uniqueTypes = new();
            foreach (RoomType roomType in allowedRoomTypes)
            {
                if (!uniqueTypes.Add(roomType))
                {
                    error = $"Room template '{templateId}' duplicates allowed RoomType {roomType}.";
                    return false;
                }
            }

            // Ell-0: one door slot per outer side of the shape's cells (four for a single-cell room).
            if (!RoomShapes.IsDefined(shape) || prefab.Shape != shape || profile.Shape != shape)
            {
                error = $"Room template '{templateId}' shape {shape} does not match its Prefab shape {prefab.Shape} or profile shape {profile.Shape}.";
                return false;
            }

            if (shape != RoomShapeKind.Single &&
                (allowedRoomTypes.Length != 1 || allowedRoomTypes[0] != RoomType.Normal || exclusiveBossRoom))
            {
                error = $"Room template '{templateId}' covers several cells, so it must be a Normal-only room.";
                return false;
            }

            IReadOnlyList<RoomDoorKey> outerDoors = RoomShapes.OuterDoors(shape);
            if (doorSlots == null || doorSlots.Length != outerDoors.Count)
            {
                error = $"Room template '{templateId}' requires exactly {outerDoors.Count} door slots for shape {shape}.";
                return false;
            }

            HashSet<RoomDoorKey> uniqueDoors = new();
            foreach (RoomTemplateDoor door in doorSlots)
            {
                if (!uniqueDoors.Add(door.Key) || !RoomShapes.IsOuterDoor(shape, door.Key))
                {
                    error = $"Room template '{templateId}' duplicates or misplaces its {door.Key} door contract.";
                    return false;
                }

                RoomDoorSlot prefabSlot = prefab.FindSlot(door.Key);
                if (prefabSlot == null ||
                    !Approximately(ToLocal(prefab.transform, prefabSlot.transform), door.SlotPosition) ||
                    !Approximately(ToLocal(prefab.transform, prefabSlot.EntryPoint), door.SafeEntryPosition) ||
                    !profile.MovementBounds.Contains(door.SafeEntryPosition))
                {
                    error = $"Room template '{templateId}' {door.Direction} door or safe entry does not match its Prefab/profile.";
                    return false;
                }
            }

            if (combatFree && noClearChest)
            {
                error = $"Room template '{templateId}' has no enemies, so it cannot also mark no clear chest.";
                return false;
            }

            if (combatFree && (!SupportsRoomType(RoomType.Normal) || allowedRoomTypes.Length != 1 ||
                                LayoutWaves.Count > 0 || customSpawnPointRoles || ExcludedEnemies.Count > 0))
            {
                error = $"Room template '{templateId}' has no enemies, so it must be a Normal-only room without " +
                        "waves, SpawnPoint roles or excluded enemies.";
                return false;
            }

            // Layout-Empty: a room without enemies may have no SpawnPoint at all.
            if (spawnPoints == null || (spawnPoints.Length == 0 && !combatFree) ||
                spawnPoints.Length != prefab.Controller.SpawnPoints.Count)
            {
                error = $"Room template '{templateId}' SpawnPoint count does not match its Prefab.";
                return false;
            }

            HashSet<Vector2> uniqueSpawns = new();
            if (spawnPointRoles == null || spawnPointRoles.Length != spawnPoints.Length)
            {
                error = $"Room template '{templateId}' SpawnPoint role count does not match its SpawnPoints.";
                return false;
            }

            SpawnPointPlacementRole declaredRoles = SpawnPointPlacementRole.None;
            for (int index = 0; index < spawnPoints.Length; index++)
            {
                Vector2 point = spawnPoints[index];
                SpawnPointPlacementRole placementRole = spawnPointRoles[index];
                if (placementRole != SpawnPointPlacementRole.Flight &&
                    (placementRole == SpawnPointPlacementRole.None ||
                     (placementRole & ~SpawnPointPlacementRole.AllCombat) != 0))
                {
                    error = $"Room template '{templateId}' SpawnPoint {index + 1} has an invalid placement role.";
                    return false;
                }

                declaredRoles |= placementRole;
                if (!uniqueSpawns.Add(point) || !profile.EncounterBounds.Contains(point) ||
                    !Approximately(ToLocal(prefab.transform, prefab.Controller.SpawnPoints[index]), point))
                {
                    error = $"Room template '{templateId}' has an invalid or mismatched SpawnPoint {index + 1}.";
                    return false;
                }

                foreach (RoomTemplateDoor door in doorSlots)
                {
                    if (RoomTemplateGeometry.IsInsideRequiredDoorPassage(door, point))
                    {
                        error = $"Room template '{templateId}' SpawnPoint {index + 1} overlaps the " +
                                $"{door.Direction} required door passage.";
                        return false;
                    }
                }
            }

            // Layout-Roles: a room with its own roles may leave a role out; its Encounters are narrowed instead.
            if (SupportsRoomType(RoomType.Normal) && !customSpawnPointRoles && !combatFree &&
                (declaredRoles & SpawnPointPlacementRole.AllCombat) != SpawnPointPlacementRole.AllCombat)
            {
                error = $"Room template '{templateId}' needs melee-pressure, rear-firing, and charge-lane SpawnPoints.";
                return false;
            }

            if (selectionWeight < 1)
            {
                error = $"Room template '{templateId}' needs a positive selection weight.";
                return false;
            }

            HashSet<string> chestIds = new(StringComparer.Ordinal);
            foreach (RoomTemplateChest chest in AuthoredChests)
            {
                if (!StableRoomId.TryValidate(chest.ChestId, "Authored chest", out error))
                {
                    error = $"Room template '{templateId}' has an invalid authored chest. {error}";
                    return false;
                }

                if (!chestIds.Add(chest.ChestId) || !Enum.IsDefined(typeof(ChestKind), chest.Kind) ||
                    !profile.MovementBounds.Contains(chest.LocalPosition))
                {
                    error = $"Room template '{templateId}' authored chest '{chest.ChestId}' is duplicated, has an " +
                            "undefined kind, or sits outside the movement bounds.";
                    return false;
                }
            }

            BoxCollider2D encounter = prefab.Controller.GetComponent<BoxCollider2D>();
            Vector2 encounterCenter = encounter != null
                ? ToLocal(prefab.transform, encounter.transform.TransformPoint(encounter.offset))
                : Vector2.zero;
            Vector2 encounterSize = encounter != null
                ? Vector2.Scale(encounter.size, encounter.transform.lossyScale)
                : Vector2.zero;
            if (encounter == null || !Approximately(encounterCenter, profile.EncounterBounds.center) ||
                !Approximately(encounterSize, profile.EncounterBounds.size) ||
                !Approximately(ToLocal(prefab.transform, prefab.Node.CameraAnchor), profile.CameraBounds.center))
            {
                error = $"Room template '{templateId}' Encounter or camera anchor does not match its profile.";
                return false;
            }

            error = null;
            return true;
        }

        // Obstacle Layout checks run once per catalog validation, not per Encounter resolution, because they
        // flood-fill the room and sample sightlines.
        public bool TryValidateLayout(out string error)
        {
            if (profile == null || roomPrefab == null)
            {
                error = $"Room template '{templateId}' needs a profile and Prefab before its Layout can be validated.";
                return false;
            }

            if (!RoomObstacleLayout.TryCollectFootprints(roomPrefab, out List<RoomObstacleFootprint> footprints,
                    out error))
            {
                error = $"Room template '{templateId}' has an invalid obstacle Layout. {error}";
                return false;
            }

            // The checks depend only on the values read here, so an unchanged Layout reuses its last result. The
            // Prefab is still read on every call, so an edited Layout is checked again.
            List<RoomObstacleFootprint> floorTraps = RoomObstacleLayout.CollectFloorTraps(roomPrefab);
            string key = LayoutResultKey(footprints, floorTraps);
            if (!LayoutResults.TryGetValue(key, out error))
            {
                if (RoomObstacleLayout.TryValidate(templateId, profile.MovementBounds, profile.EncounterBounds,
                        doorSlots, spawnPoints, footprints, spawnPointRoles, out error))
                {
                    RoomObstacleLayout.TryValidateFloorTraps(templateId, profile.MovementBounds, doorSlots,
                        spawnPoints, footprints, floorTraps, out error);
                }

                if (LayoutResults.Count >= MaximumLayoutResults) LayoutResults.Clear();
                LayoutResults.Add(key, error);
            }

            if (error != null)
            {
                error = $"Room template '{templateId}' has an invalid obstacle Layout. {error}";
                return false;
            }

            return true;
        }

        private const int MaximumLayoutResults = 1024;
        // Layout check error by the exact values the check read; null for a valid Layout.
        private static readonly Dictionary<string, string> LayoutResults = new(StringComparer.Ordinal);

        private string LayoutResultKey(List<RoomObstacleFootprint> footprints, List<RoomObstacleFootprint> floorTraps)
        {
            StringBuilder key = new(512);
            AppendKey(key, templateId);
            AppendKey(key, profile.MovementBounds);
            AppendKey(key, profile.EncounterBounds);
            key.Append(doorSlots != null ? doorSlots.Length : -1).Append('|');
            if (doorSlots != null)
            {
                foreach (RoomTemplateDoor door in doorSlots)
                {
                    key.Append((int)door.Direction).Append(',').Append(door.Cell.X).Append(',').Append(door.Cell.Y).Append(',');
                    AppendKey(key, door.SlotPosition);
                    AppendKey(key, door.SafeEntryPosition);
                }
            }

            key.Append(spawnPoints != null ? spawnPoints.Length : -1).Append('|');
            if (spawnPoints != null)
            {
                foreach (Vector2 point in spawnPoints) AppendKey(key, point);
            // Authored-Spawns: sight coverage depends on which points take rear firing.
            if (spawnPointRoles != null)
                foreach (SpawnPointPlacementRole role in spawnPointRoles) key.Append((int)role).Append(',');
            }

            AppendKey(key, footprints);
            AppendKey(key, floorTraps);
            return key.ToString();
        }

        private static void AppendKey(StringBuilder key, List<RoomObstacleFootprint> footprints)
        {
            key.Append(footprints.Count).Append('|');
            foreach (RoomObstacleFootprint footprint in footprints)
            {
                AppendKey(key, footprint.ObstacleId);
                AppendKey(key, footprint.Bounds);
                key.Append(footprint.IsDestructible ? '1' : '0').Append(footprint.IsPit ? '1' : '0');
            }
        }

        private static void AppendKey(StringBuilder key, string text) =>
            key.Append(text != null ? text.Length : -1).Append(':').Append(text).Append('|');

        private static void AppendKey(StringBuilder key, Rect rect)
        {
            AppendKey(key, rect.position);
            AppendKey(key, rect.size);
        }

        // Exact float bits, so two Layouts share a result only when every value is identical.
        private static void AppendKey(StringBuilder key, Vector2 value) =>
            key.Append(BitConverter.SingleToInt32Bits(value.x)).Append(',')
                .Append(BitConverter.SingleToInt32Bits(value.y)).Append(',');

        private static Vector2 ToLocal(Transform root, Transform child) => root.InverseTransformPoint(child.position);

        private static Vector2 ToLocal(Transform root, Vector3 worldPosition) =>
            root.InverseTransformPoint(worldPosition);

        private static bool Approximately(Vector2 first, Vector2 second) =>
            (first - second).sqrMagnitude < 0.0001f;

        public static SpawnPointPlacementRole[] BuildDefaultSpawnPointRoles(IReadOnlyList<Vector2> points)
        {
            if (points == null || points.Count == 0)
            {
                return Array.Empty<SpawnPointPlacementRole>();
            }

            SpawnPointPlacementRole[] roles = new SpawnPointPlacementRole[points.Count];
            for (int index = 0; index < points.Count; index++)
            {
                roles[index] = SpawnPointPlacementRole.RearFiring;
            }

            // Existing authored templates use three ordered points. The first two form the pressure pair used by
            // two-melee waves, while the last point is the charge lane. Every point remains a valid ranged anchor,
            // preserving the established three-enemy crossfire Encounter.
            int pressureCount = Math.Min(2, points.Count);
            for (int index = 0; index < pressureCount; index++)
            {
                roles[index] |= SpawnPointPlacementRole.MeleePressure;
            }

            roles[points.Count - 1] |= SpawnPointPlacementRole.ChargeLane;
            return roles;
        }
    }

    public static class RoomTemplateGeometry
    {
        public static Rect RequiredDoorPassageBounds(RoomTemplateDoor door)
        {
            float halfWidth = RoomLayout.DoorOpeningLength * 0.5f;
            Vector2 minimum = Vector2.Min(door.SlotPosition, door.SafeEntryPosition);
            Vector2 maximum = Vector2.Max(door.SlotPosition, door.SafeEntryPosition);
            if (door.Direction == RoomDoorDirection.Left || door.Direction == RoomDoorDirection.Right)
            {
                minimum.y -= halfWidth;
                maximum.y += halfWidth;
            }
            else
            {
                minimum.x -= halfWidth;
                maximum.x += halfWidth;
            }

            return Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
        }

        public static bool IsInsideRequiredDoorPassage(RoomTemplateDoor door, Vector2 point)
        {
            const float tolerance = 0.0001f;
            float halfWidth = RoomLayout.DoorOpeningLength * 0.5f;
            Vector2 start = door.SlotPosition;
            Vector2 end = door.SafeEntryPosition;
            if (door.Direction == RoomDoorDirection.Left || door.Direction == RoomDoorDirection.Right)
            {
                return point.x >= Mathf.Min(start.x, end.x) - tolerance &&
                       point.x <= Mathf.Max(start.x, end.x) + tolerance &&
                       Mathf.Abs(point.y - start.y) <= halfWidth + tolerance;
            }

            return point.y >= Mathf.Min(start.y, end.y) - tolerance &&
                   point.y <= Mathf.Max(start.y, end.y) + tolerance &&
                   Mathf.Abs(point.x - start.x) <= halfWidth + tolerance;
        }
    }

    public static class RoomContractCatalog
    {
        public static bool TryValidate(
            IReadOnlyList<RoomProfile> profiles,
            IReadOnlyList<RoomTemplateDefinition> templates,
            out string error)
        {
            if (profiles == null || profiles.Count == 0 || templates == null || templates.Count == 0)
            {
                error = "Room contract catalog requires at least one profile and template.";
                return false;
            }

            HashSet<string> profileIds = new(StringComparer.Ordinal);
            HashSet<RoomProfile> registeredProfiles = new();
            foreach (RoomProfile profile in profiles)
            {
                if (profile == null)
                {
                    error = "Room contract catalog contains a missing profile.";
                    return false;
                }

                if (!profile.TryValidate(out error))
                {
                    error = $"Room contract catalog contains an invalid profile. {error}";
                    return false;
                }

                if (!profileIds.Add(profile.ProfileId))
                {
                    error = $"Room contract catalog duplicates profile ID '{profile.ProfileId}'.";
                    return false;
                }

                registeredProfiles.Add(profile);
            }

            HashSet<string> templateIds = new(StringComparer.Ordinal);
            foreach (RoomTemplateDefinition template in templates)
            {
                if (template == null)
                {
                    error = "Room contract catalog contains a missing template.";
                    return false;
                }

                if (!template.TryValidate(out error))
                {
                    error = $"Room contract catalog contains an invalid template. {error}";
                    return false;
                }

                if (!template.TryValidateLayout(out error))
                {
                    error = $"Room contract catalog contains an invalid Layout. {error}";
                    return false;
                }

                if (!registeredProfiles.Contains(template.Profile))
                {
                    error = $"Room template '{template.TemplateId}' references an unregistered profile.";
                    return false;
                }

                if (!templateIds.Add(template.TemplateId))
                {
                    error = $"Room contract catalog duplicates template ID '{template.TemplateId}'.";
                    return false;
                }
            }

            error = null;
            return true;
        }
    }
}
