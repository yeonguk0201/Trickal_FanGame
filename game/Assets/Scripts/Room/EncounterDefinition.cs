using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Enemy;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // Existing numeric values are serialized in Encounter assets. Append variants only.
    public enum EncounterEnemyRole
    {
        Chaser,
        Ranged,
        Charging,
        Boss,
        FastChaser,
        Sniper,
        // Enemy-7: 쥬비 as an Encounter enemy. It only appears in the dedicated jyubi-swarm Encounters.
        Jyubi,
        // Enemy-8: 저혈당 요정-활발, which stops and fires bread up, down, left and right.
        FourWayShooter,
        // Enemy-9: 누루링-요정전사, which splits into two small 누루링 when it dies.
        SplittingChaser,
        // Enemy-10: 자폭형, which stops near the player and blows itself up after a telegraph.
        SelfDestruct,
        // Enemy-11: 대왕쥬비, a big flying 쥬비 that keeps its distance and summons 쥬비. Only in jyubi-nest.
        JyubiKing,
        // Enemy-12: 곡사형, which lobs projectiles over obstacles at the player's spot. Crossfire rear slots only.
        Lobber,
        // Enemy-13: 잠복형, which moves under the floor out of reach and bursts out near the player. Pressure melee
        // slots only.
        Ambusher,
        // Attribute-0 (2026-11-23): 불효자손-순수, a ribbon whip aimed at the player.
        RibbonLasher,
        // Attribute-0: 불효자손-활발, which leaps around and hurts on landing.
        Leaper,
        // Attribute-0: 불효자손-우울, which throws three shots in a fan.
        FanShooter,
        // Attribute-0: 산사모-냉정, whose shot flies out and back along a long teardrop.
        BoomerangThrower,
        // Attribute-0: 산사모-우울, which follows allies, digs in and heals them.
        BurrowHealer,
    }
    public enum EncounterWaveStartCondition { RoomEntered, PreviousWaveCleared }
    public enum EncounterWaveCompletionCondition { AllRequiredEnemiesDefeated }
    public enum EncounterClearCondition { AllWavesCleared }

    public readonly struct ResolvedEncounterSpawn
    {
        public ResolvedEncounterSpawn(EncounterEnemyRole role, int spawnPointIndex,
            EnemyVariantKind variant = EnemyVariantKind.None)
        {
            Role = role;
            SpawnPointIndex = spawnPointIndex;
            Variant = variant;
        }

        public EncounterEnemyRole Role { get; }
        public int SpawnPointIndex { get; }
        // Variant-0: rolled after the Encounter is chosen (EnemyVariantRules), so it never changes the selection.
        public EnemyVariantKind Variant { get; }

        public ResolvedEncounterSpawn WithVariant(EnemyVariantKind variant) =>
            new(Role, SpawnPointIndex, variant);
    }

    [Serializable]
    public struct EncounterEnemyCandidate
    {
        [SerializeField] private EncounterEnemyRole enemyRole;
        [SerializeField, Min(1)] private int weight;

        public EncounterEnemyCandidate(EncounterEnemyRole configuredRole, int configuredWeight)
        {
            enemyRole = configuredRole;
            weight = configuredWeight;
        }

        public EncounterEnemyRole EnemyRole => enemyRole;
        public int Weight => weight;
    }

    [Serializable]
    public struct EncounterSpawnRule
    {
        [SerializeField] private EncounterEnemyRole enemyRole;
        [SerializeField, Min(1)] private int count;
        [SerializeField] private string spawnPointId;
        [SerializeField] private string spawnGroupId;
        [SerializeField] private EncounterEnemyCandidate[] candidates;

        public EncounterSpawnRule(EncounterEnemyRole configuredRole, int configuredCount,
            string configuredSpawnPointId, string configuredSpawnGroupId)
        {
            enemyRole = configuredRole;
            count = configuredCount;
            spawnPointId = configuredSpawnPointId;
            spawnGroupId = configuredSpawnGroupId;
            candidates = Array.Empty<EncounterEnemyCandidate>();
        }

        public EncounterSpawnRule(EncounterEnemyCandidate[] configuredCandidates, int configuredCount,
            string configuredSpawnPointId, string configuredSpawnGroupId)
        {
            enemyRole = configuredCandidates != null && configuredCandidates.Length > 0
                ? configuredCandidates[0].EnemyRole
                : EncounterEnemyRole.Chaser;
            count = configuredCount;
            spawnPointId = configuredSpawnPointId;
            spawnGroupId = configuredSpawnGroupId;
            candidates = configuredCandidates ?? Array.Empty<EncounterEnemyCandidate>();
        }

        public EncounterEnemyRole EnemyRole => candidates != null && candidates.Length > 0
            ? candidates[0].EnemyRole
            : enemyRole;
        public int Count => count;
        public string SpawnPointId => spawnPointId;
        public string SpawnGroupId => spawnGroupId;
        public bool HasWeightedCandidates => candidates != null && candidates.Length > 0;
        public IReadOnlyList<EncounterEnemyCandidate> Candidates => HasWeightedCandidates
            ? candidates
            : new[] { new EncounterEnemyCandidate(enemyRole, 1) };
    }

    [Serializable]
    public struct EncounterWaveDefinition
    {
        [SerializeField, Min(1)] private int waveNumber;
        [SerializeField] private EncounterWaveStartCondition startCondition;
        [SerializeField] private EncounterWaveCompletionCondition completionCondition;
        [SerializeField] private EncounterSpawnRule[] spawnRules;

        public EncounterWaveDefinition(int configuredWaveNumber,
            EncounterWaveStartCondition configuredStartCondition,
            EncounterWaveCompletionCondition configuredCompletionCondition,
            EncounterSpawnRule[] configuredSpawnRules)
        {
            waveNumber = configuredWaveNumber;
            startCondition = configuredStartCondition;
            completionCondition = configuredCompletionCondition;
            spawnRules = configuredSpawnRules ?? Array.Empty<EncounterSpawnRule>();
        }

        public int WaveNumber => waveNumber;
        public EncounterWaveStartCondition StartCondition => startCondition;
        public EncounterWaveCompletionCondition CompletionCondition => completionCondition;
        public IReadOnlyList<EncounterSpawnRule> SpawnRules => spawnRules ?? Array.Empty<EncounterSpawnRule>();
    }

    [CreateAssetMenu(fileName = "Encounter", menuName = "Trickal Fan Game/Encounter Definition")]
    public sealed class EncounterDefinition : ScriptableObject
    {
        [SerializeField] private string encounterId;
        [SerializeField] private RoomProfile[] allowedProfiles = Array.Empty<RoomProfile>();
        [SerializeField, Min(1)] private int minimumFloor = 1;
        [SerializeField, Min(1)] private int maximumFloor = 3;
        [SerializeField, Min(0f)] private float minimumPlayerDistance = 1.5f;
        [SerializeField, Min(0f)] private float minimumDoorDistance = 2f;
        [SerializeField] private EncounterWaveDefinition[] waves = Array.Empty<EncounterWaveDefinition>();
        [SerializeField] private EncounterClearCondition clearCondition = EncounterClearCondition.AllWavesCleared;
        [SerializeField, Min(0)] private int declaredMinimumThreat;
        [SerializeField, Min(0)] private int declaredMaximumThreat;

        public string EncounterId => encounterId;
        public IReadOnlyList<RoomProfile> AllowedProfiles => allowedProfiles;
        public int MinimumFloor => minimumFloor;
        public int MaximumFloor => maximumFloor;
        public float MinimumPlayerDistance => minimumPlayerDistance;
        public float MinimumDoorDistance => minimumDoorDistance;
        public IReadOnlyList<EncounterWaveDefinition> Waves => waves;
        public EncounterClearCondition ClearCondition => clearCondition;
        public int DeclaredMinimumThreat => declaredMinimumThreat;
        public int DeclaredMaximumThreat => declaredMaximumThreat;

        public void Configure(string configuredId, RoomProfile[] configuredProfiles, int configuredMinimumFloor,
            int configuredMaximumFloor, float configuredMinimumPlayerDistance, float configuredMinimumDoorDistance,
            EncounterWaveDefinition[] configuredWaves, EncounterClearCondition configuredClearCondition)
        {
            encounterId = configuredId;
            allowedProfiles = configuredProfiles ?? Array.Empty<RoomProfile>();
            minimumFloor = configuredMinimumFloor;
            maximumFloor = configuredMaximumFloor;
            minimumPlayerDistance = configuredMinimumPlayerDistance;
            minimumDoorDistance = configuredMinimumDoorDistance;
            waves = configuredWaves ?? Array.Empty<EncounterWaveDefinition>();
            clearCondition = configuredClearCondition;
        }

        // Ell-1: adds a room profile (the multi-cell rooms) without touching anything else of the Encounter.
        public void ConfigureAllowedProfiles(RoomProfile[] configuredProfiles) =>
            allowedProfiles = configuredProfiles ?? Array.Empty<RoomProfile>();

        public void ConfigureFloorRange(int configuredMinimumFloor, int configuredMaximumFloor)
        {
            minimumFloor = configuredMinimumFloor;
            maximumFloor = configuredMaximumFloor;
        }

        public void ConfigureDeclaredThreat(int minimum, int maximum)
        {
            declaredMinimumThreat = minimum;
            declaredMaximumThreat = maximum;
        }

        // The minimum and maximum threat sums every candidate combination can produce must stay inside the
        // authored declaration, so a candidate weight or role change cannot silently move the Encounter's difficulty.
        public bool TryValidateThreat(RoomDifficultyTable table, out string error)
        {
            if (table == null)
            { error = $"Encounter '{encounterId}' threat validation requires a difficulty table."; return false; }
            if (declaredMinimumThreat < 1 || declaredMaximumThreat < declaredMinimumThreat)
            { error = $"Encounter '{encounterId}' needs a declared threat range with 1 <= minimum <= maximum."; return false; }
            if (!table.TryComputeThreatRange(this, out int minimum, out int maximum, out error)) return false;
            if (minimum < declaredMinimumThreat || maximum > declaredMaximumThreat)
            {
                error = $"Encounter '{encounterId}' candidate threat sums {minimum}~{maximum} fall outside the " +
                        $"declared range {declaredMinimumThreat}~{declaredMaximumThreat}.";
                return false;
            }

            // Curve-1: each floor drops the enemies it has not introduced yet, so every floor's own sums must fit too.
            for (int floor = minimumFloor; floor <= maximumFloor; floor++)
            {
                if (!table.TryComputeThreatRange(this, floor, out minimum, out maximum, out error)) return false;
                if (minimum < declaredMinimumThreat || maximum > declaredMaximumThreat)
                {
                    error = $"Encounter '{encounterId}' floor {floor} threat sums {minimum}~{maximum} fall outside " +
                            $"the declared range {declaredMinimumThreat}~{declaredMaximumThreat}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        public bool Supports(RoomProfile profile, int floorNumber) =>
            profile != null && floorNumber >= minimumFloor && floorNumber <= maximumFloor &&
            allowedProfiles != null && allowedProfiles.Any(allowed => allowed != null &&
                string.Equals(allowed.ProfileId, profile.ProfileId, StringComparison.Ordinal));

        public bool TryValidate(out string error)
        {
            if (!StableRoomId.TryValidate(encounterId, "Encounter", out error)) return false;
            if (allowedProfiles == null || allowedProfiles.Length == 0)
            { error = $"Encounter '{encounterId}' needs at least one allowed Room Profile."; return false; }
            HashSet<string> profileIds = new(StringComparer.Ordinal);
            foreach (RoomProfile profile in allowedProfiles)
            {
                if (profile == null || !profile.TryValidate(out error) || !profileIds.Add(profile.ProfileId))
                { error = $"Encounter '{encounterId}' has a missing, invalid, or duplicated Room Profile."; return false; }
            }
            if (minimumFloor < 1 || maximumFloor < minimumFloor)
            { error = $"Encounter '{encounterId}' has an invalid floor range."; return false; }
            if (minimumPlayerDistance < 0f || minimumDoorDistance < 0f)
            { error = $"Encounter '{encounterId}' safety distances cannot be negative."; return false; }
            if (waves == null || waves.Length == 0)
            { error = $"Encounter '{encounterId}' needs at least one wave."; return false; }
            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
            {
                EncounterWaveDefinition wave = waves[waveIndex];
                if (wave.WaveNumber != waveIndex + 1 ||
                    wave.StartCondition != (waveIndex == 0
                        ? EncounterWaveStartCondition.RoomEntered
                        : EncounterWaveStartCondition.PreviousWaveCleared) ||
                    wave.CompletionCondition != EncounterWaveCompletionCondition.AllRequiredEnemiesDefeated ||
                    wave.SpawnRules.Count == 0)
                { error = $"Encounter '{encounterId}' wave {waveIndex + 1} has invalid order or conditions."; return false; }
                foreach (EncounterSpawnRule rule in wave.SpawnRules)
                {
                    bool point = !string.IsNullOrWhiteSpace(rule.SpawnPointId);
                    bool group = !string.IsNullOrWhiteSpace(rule.SpawnGroupId);
                    if (rule.Count < 1 || point == group || rule.Candidates.Count == 0 ||
                        (point && !StableRoomId.TryValidate(rule.SpawnPointId, "SpawnPoint", out _)) ||
                        (group && !StableRoomId.TryValidate(rule.SpawnGroupId, "SpawnGroup", out _)))
                    { error = $"Encounter '{encounterId}' has an invalid spawn rule in wave {wave.WaveNumber}."; return false; }

                    HashSet<EncounterEnemyRole> candidateRoles = new();
                    foreach (EncounterEnemyCandidate candidate in rule.Candidates)
                    {
                        if (candidate.Weight < 1 || !Enum.IsDefined(typeof(EncounterEnemyRole), candidate.EnemyRole) ||
                            candidate.EnemyRole == EncounterEnemyRole.Boss ||
                            !candidateRoles.Add(candidate.EnemyRole))
                        {
                            error = $"Encounter '{encounterId}' wave {wave.WaveNumber} has an invalid, " +
                                    "duplicated, or non-normal weighted enemy candidate.";
                            return false;
                        }
                    }

                    // Curve-1: a rule must keep at least one enemy on every floor the Encounter allows.
                    for (int floor = minimumFloor; floor <= maximumFloor; floor++)
                    {
                        if (rule.Candidates.Any(candidate =>
                                EncounterEnemyFloorPool.IsAvailable(candidate.EnemyRole, floor))) continue;
                        error = $"Encounter '{encounterId}' wave {wave.WaveNumber} has a spawn rule with no enemy " +
                                $"introduced by floor {floor}.";
                        return false;
                    }
                }
            }
            error = null;
            return true;
        }

        public bool TryValidateFor(RoomTemplateDefinition template, int floorNumber, out string error)
        {
            return TryValidateFor(template, floorNumber, null, out error);
        }

        public bool TryValidateFor(RoomTemplateDefinition template, int floorNumber,
            IReadOnlyList<GeneratedRoomConnection> connections, out string error)
        {
            if (!TryValidate(out error)) return false;
            if (template == null || template.Profile == null || !Supports(template.Profile, floorNumber))
            { error = $"Encounter '{encounterId}' does not support the selected Room Profile or floor {floorNumber}."; return false; }
            if (!template.TryValidate(out error))
            { error = $"Encounter '{encounterId}' received an invalid Room Template. {error}"; return false; }

            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
            {
                if (!TryResolveWave(template, floorNumber, connections, waveIndex, out _, out error)) return false;
            }
            error = null;
            return true;
        }

        public bool TryResolveWave(RoomTemplateDefinition template, int floorNumber,
            IReadOnlyList<GeneratedRoomConnection> connections, int waveIndex,
            out ResolvedEncounterSpawn[] resolved, out string error)
        {
            return TryResolveWave(template, floorNumber, connections, waveIndex, 0, out resolved, out error);
        }

        public bool TryResolveWave(RoomTemplateDefinition template, int floorNumber,
            IReadOnlyList<GeneratedRoomConnection> connections, int waveIndex, int selectionSeed,
            out ResolvedEncounterSpawn[] resolved, out string error)
        {
            resolved = Array.Empty<ResolvedEncounterSpawn>();
            if (!TryValidate(out error)) return false;
            if (template == null || template.Profile == null || !Supports(template.Profile, floorNumber))
            { error = $"Encounter '{encounterId}' does not support the selected Room Profile or floor {floorNumber}."; return false; }
            if (!template.TryValidate(out error))
            { error = $"Encounter '{encounterId}' received an invalid Room Template. {error}"; return false; }
            if (waveIndex < 0 || waveIndex >= waves.Length)
            { error = $"Encounter '{encounterId}' has no wave index {waveIndex}."; return false; }

            EncounterWaveDefinition wave = waves[waveIndex];
            return TryResolveRules($"Encounter '{encounterId}'", wave.WaveNumber, wave.SpawnRules, template,
                floorNumber, connections, waveIndex, selectionSeed, minimumPlayerDistance, minimumDoorDistance, null,
                true, out resolved, out error);
        }

        // One wave's spawn rules placed on a room: shared by Encounter waves and the fixed waves of a room Layout
        // (Layout-Wave). The seed and the wave index pick the same roles and points on every rebuild.
        // Layout-Wave-2: ruleSpawnPoints (optional, per rule) limits a rule to those 0-based SpawnPoints.
        // Layout-Roles: honoursExclusions keeps the room's excluded enemies out (Encounter waves only; a Layout's own
        // fixed waves name their enemies on purpose).
        public static bool TryResolveRules(string owner, int waveNumber, IReadOnlyList<EncounterSpawnRule> rules,
            RoomTemplateDefinition template, int floorNumber, IReadOnlyList<GeneratedRoomConnection> connections,
            int waveIndex, int selectionSeed, float minimumPlayerDistance, float minimumDoorDistance,
            IReadOnlyList<IReadOnlyList<int>> ruleSpawnPoints, bool honoursExclusions,
            out ResolvedEncounterSpawn[] resolved, out string error)
        {
            resolved = Array.Empty<ResolvedEncounterSpawn>();
            List<RoomTemplateDoor> activeDoors = ResolveActiveDoors(template, connections);
            HashSet<int> occupied = new();
            List<ResolvedEncounterSpawn> result = new();
            bool IsSafe(Vector2 point, IReadOnlyList<RoomTemplateDoor> doors)
            {
                foreach (RoomTemplateDoor door in doors)
                    if (Vector2.Distance(point, door.SafeEntryPosition) < minimumPlayerDistance ||
                        Vector2.Distance(point, door.SlotPosition) < minimumDoorDistance)
                        return false;
                return true;
            }

            for (int ruleIndex = 0; ruleIndex < rules.Count; ruleIndex++)
            {
                EncounterSpawnRule rule = rules[ruleIndex];
                int[] candidates;
                IReadOnlyList<int> pinned = ruleSpawnPoints != null && ruleIndex < ruleSpawnPoints.Count
                    ? ruleSpawnPoints[ruleIndex]
                    : null;
                if (pinned != null && pinned.Count > 0)
                {
                    if (pinned.Any(index => index < 0 || index >= template.SpawnPoints.Count))
                    {
                        error = $"{owner} wave {waveNumber} rule {ruleIndex + 1} pins a SpawnPoint the room lacks.";
                        return false;
                    }

                    candidates = pinned.Distinct().ToArray();
                }
                else if (!string.IsNullOrWhiteSpace(rule.SpawnPointId))
                {
                    if (!template.TryResolveSpawnReference(rule.SpawnPointId, null, rule.Count,
                            out candidates, out error))
                    { error = $"{owner} wave {waveNumber} cannot resolve a spawn reference. {error}"; return false; }
                }
                else
                {
                    if (!template.TryResolveSpawnReference(null, rule.SpawnGroupId,
                            template.SpawnPoints.Count, out candidates, out error))
                    { error = $"{owner} wave {waveNumber} cannot resolve a spawn group. {error}"; return false; }
                }

                for (int instanceIndex = 0; instanceIndex < rule.Count; instanceIndex++)
                {
                    // Layout-Roles: an enemy the room excludes is never a candidate there.
                    // Curve-2: next-floor previews roll at x0.5 only beside an introduced enemy that can still be placed.
                    EncounterEnemyCandidate[] viable = EncounterEnemyFloorPool.Rollable(rule.Candidates.Where(candidate =>
                            !(honoursExclusions && template.ExcludesEnemy(candidate.EnemyRole)) &&
                            candidates.Any(index =>
                                !occupied.Contains(index) && template.SupportsEnemyRole(index, candidate.EnemyRole) &&
                                IsSafe(template.SpawnPoints[index], activeDoors))),
                        candidate => candidate.EnemyRole, floorNumber);
                    if (viable.Length == 0)
                    {
                        string required = string.Join(", ", rule.Candidates.Select(candidate =>
                            $"{candidate.EnemyRole} requires {RoomTemplateDefinition.RequiredPlacementRole(candidate.EnemyRole)}"));
                        error = $"{owner} wave {waveNumber} cannot place candidate " +
                                $"{instanceIndex + 1} of rule {ruleIndex + 1} on a role-compatible, safe, unused " +
                                $"SpawnPoint ({required}).";
                        return false;
                    }

                    int discriminator = (waveIndex + 1) * 10000 + (ruleIndex + 1) * 100 + instanceIndex + 1;
                    int candidateSeed = FloorGenerator.DeriveSeed(selectionSeed, discriminator, 0x91E10DA5u);
                    EncounterEnemyRole selectedRole = SelectWeightedRole(viable, floorNumber, candidateSeed);
                    IEnumerable<int> available = candidates.Where(index => !occupied.Contains(index) &&
                        template.SupportsEnemyRole(index, selectedRole) &&
                        IsSafe(template.SpawnPoints[index], activeDoors));
                    bool prefersCloseSpawn = selectedRole == EncounterEnemyRole.Chaser ||
                                             selectedRole == EncounterEnemyRole.FastChaser ||
                                             selectedRole == EncounterEnemyRole.Jyubi ||
                                             selectedRole == EncounterEnemyRole.FourWayShooter ||
                                             selectedRole == EncounterEnemyRole.SplittingChaser ||
                                             selectedRole == EncounterEnemyRole.SelfDestruct ||
                                             selectedRole == EncounterEnemyRole.Ambusher ||
                                             selectedRole == EncounterEnemyRole.RibbonLasher ||
                                             selectedRole == EncounterEnemyRole.Leaper ||
                                             selectedRole == EncounterEnemyRole.BurrowHealer;
                    int selectedIndex = prefersCloseSpawn
                        ? available.OrderBy(index => template.SpawnPoints[index].sqrMagnitude)
                            .ThenBy(index => index).First()
                        : available.OrderByDescending(index => template.SpawnPoints[index].sqrMagnitude)
                            .ThenBy(index => index).First();
                    occupied.Add(selectedIndex);
                    result.Add(new ResolvedEncounterSpawn(selectedRole, selectedIndex));
                }
            }

            resolved = result.ToArray();
            error = null;
            return true;
        }

        // Weights are the authored weights scaled by the floor (Curve-1), so the same rule leans toward the
        // floor's new enemies.
        private static EncounterEnemyRole SelectWeightedRole(
            IReadOnlyList<EncounterEnemyCandidate> candidates, int floorNumber, int seed)
        {
            int totalWeight = candidates.Sum(candidate =>
                EncounterEnemyFloorPool.EffectiveWeight(candidate, floorNumber));
            int roll = (int)(unchecked((uint)seed) % unchecked((uint)totalWeight));
            foreach (EncounterEnemyCandidate candidate in candidates)
            {
                int weight = EncounterEnemyFloorPool.EffectiveWeight(candidate, floorNumber);
                if (roll < weight) return candidate.EnemyRole;
                roll -= weight;
            }

            throw new InvalidOperationException("A positive weighted enemy candidate list must select a role.");
        }

        private static List<RoomTemplateDoor> ResolveActiveDoors(RoomTemplateDefinition template,
            IReadOnlyList<GeneratedRoomConnection> connections)
        {
            if (connections == null) return template.DoorSlots.ToList();
            // Ell-0: doors are matched by cell and side, since a multi-cell room has several per side.
            HashSet<RoomDoorKey> doors = new(connections.Select(connection => connection.DoorKey));
            return template.DoorSlots.Where(door => doors.Contains(door.Key)).ToList();
        }
    }

    public static class EncounterContractCatalog
    {
        public static bool TryValidate(IReadOnlyList<EncounterDefinition> definitions, out string error)
        {
            if (definitions == null || definitions.Count == 0)
            { error = "Encounter catalog requires at least one definition."; return false; }
            HashSet<string> ids = new(StringComparer.Ordinal);
            foreach (EncounterDefinition definition in definitions)
            {
                if (definition == null)
                { error = "Encounter catalog contains a missing definition."; return false; }
                if (!definition.TryValidate(out error))
                { error = $"Encounter catalog contains an invalid definition. {error}"; return false; }
                if (!ids.Add(definition.EncounterId))
                { error = $"Encounter catalog duplicates Encounter ID '{definition.EncounterId}'."; return false; }
            }
            error = null;
            return true;
        }
    }

    public static class EncounterSelector
    {
        private const uint EncounterSalt = 0x68E31DA4u;
        private const uint DifficultySalt = 0x3C6EF372u;

        public static bool TryAssign(GeneratedFloorGraph graph,
            IReadOnlyList<EncounterDefinition> definitions, int contentVersion, out string error) =>
            TryAssign(graph, definitions, contentVersion, null, out error);

        // Without a difficulty table every compatible Encounter is equally likely. With one, each combat room rolls
        // a target tier weighted by its distance from the floor start, then picks among compatible Encounters whose
        // resolved room score fits the floor range and the target tier, falling back to the nearest available tier.
        public static bool TryAssign(GeneratedFloorGraph graph,
            IReadOnlyList<EncounterDefinition> definitions, int contentVersion, RoomDifficultyTable difficultyTable,
            out string error)
        {
            if (graph == null || contentVersion < 1)
            { error = "Encounter selection requires a graph and positive content version."; return false; }
            if (!EncounterContractCatalog.TryValidate(definitions, out error)) return false;
            if (difficultyTable != null)
            {
                if (!difficultyTable.TryValidate(out error)) return false;
                foreach (EncounterDefinition definition in definitions)
                    if (!definition.TryValidateThreat(difficultyTable, out error) ||
                        !difficultyTable.TryValidateEncounterSize(definition, out error)) return false;
            }

            EncounterDefinition[] ordered = definitions.OrderBy(definition => definition.EncounterId,
                StringComparer.Ordinal).ToArray();
            foreach (GeneratedFloor floor in graph.Floors)
            {
                // Layout-Empty: an empty room Layout fights nothing, so it rolls no Encounter. It still counts as a
                // room on the route, so the distance span below is measured over the rooms that fight.
                foreach (GeneratedRoomNode empty in floor.Nodes.Where(node => node.IsCombatFree))
                    empty.AssignEncounter(null);
                GeneratedRoomNode[] combatRooms = floor.Nodes
                    .Where(node => node.IsCombatRoom).ToArray();
                if (combatRooms.Length == 0) continue;
                Dictionary<string, int> distances = null;
                int nearest = 0, farthest = 0;
                if (difficultyTable != null)
                {
                    distances = StartDistances(floor);
                    if (combatRooms.Any(node => !distances.ContainsKey(node.RoomId)))
                    { error = $"Floor {floor.FloorNumber} has a combat room unreachable from its start."; return false; }
                    nearest = combatRooms.Min(node => distances[node.RoomId]);
                    farthest = combatRooms.Max(node => distances[node.RoomId]);
                }

                Dictionary<string, GeneratedRoomNode> byId = floor.Nodes.ToDictionary(node => node.RoomId,
                    StringComparer.Ordinal);
                foreach (GeneratedRoomNode node in combatRooms)
                {
                    int distance = distances != null ? distances[node.RoomId] : 0;
                    // Jyubi-Adjacent (2026-12-02): a room next to one that already fights 쥬비 picks a non-쥬비
                    // Encounter whenever one fits, so 쥬비 rooms never come back to back.
                    bool avoidJyubi = node.ConnectedRoomIds.Any(id =>
                        byId.TryGetValue(id, out GeneratedRoomNode neighbour) &&
                        FightsJyubi(neighbour.ResolvedEncounterWaves));
                    if (!TryAssignRoom(node, ordered, contentVersion, difficultyTable, distance,
                            distance - nearest, farthest - nearest, avoidJyubi, out error))
                        return false;
                }
            }

            error = null;
            return true;
        }

        public static RoomDifficultyTier RollTargetTier(RoomDifficultyTable table, int contentSeed,
            int contentVersion, int distanceStep, int distanceSpan)
        {
            int[] weights = table.TierWeightsAt(distanceStep, distanceSpan);
            int seed = FloorGenerator.DeriveSeed(contentSeed, contentVersion, DifficultySalt);
            int roll = (int)(unchecked((uint)seed) % unchecked((uint)weights.Sum()));
            for (int index = 0; index < weights.Length; index++)
            {
                if (roll < weights[index]) return table.DistanceWeights[index].Tier;
                roll -= weights[index];
            }

            throw new InvalidOperationException("A positive tier weight list must select a tier.");
        }

        // The rooms whose waves hold a flying 쥬비 (쥬비 swarms and 대왕쥬비 nests).
        public static bool FightsJyubi(IEnumerable<ResolvedEncounterSpawn[]> waves) =>
            waves != null && waves.Any(wave => wave != null && wave.Any(spawn =>
                spawn.Role is EncounterEnemyRole.Jyubi or EncounterEnemyRole.JyubiKing));

        private static bool TryAssignRoom(GeneratedRoomNode node, IReadOnlyList<EncounterDefinition> ordered,
            int contentVersion, RoomDifficultyTable table, int distance, int distanceStep, int distanceSpan,
            bool avoidJyubi, out string error)
        {
            if (node.Template == null)
            { error = $"Room {node.RoomId} requires a selected Room Template before Encounter selection."; return false; }
            if (node.Template.HasOnlyFixedWaves)
                return TryAssignFixedWaves(node, contentVersion, table, distance, distanceStep, distanceSpan,
                    out error);
            List<EncounterDefinition> candidates = new();
            string firstRejection = null;
            foreach (EncounterDefinition definition in ordered)
            {
                if (definition.TryValidateFor(node.Template, node.FloorNumber,
                        node.DirectionalConnections, out string rejection))
                    candidates.Add(definition);
                else if (firstRejection == null)
                    firstRejection = rejection;
            }
            if (candidates.Count == 0)
            { error = $"Room {node.RoomId} has no Encounter compatible with profile '{node.Template.Profile.ProfileId}' and floor {node.FloorNumber}. First rejection: {firstRejection}"; return false; }

            int seed = FloorGenerator.DeriveSeed(node.ContentSeed, contentVersion, EncounterSalt);
            FloorDifficultyRange range = default;
            // Density-0: the floor range and tier bands of the room's size.
            string sizeId = node.Template.Profile.ProfileId;
            if (table != null && !table.TryGetFloorRange(node.FloorNumber, sizeId, out range))
            { error = $"Room {node.RoomId} has no difficulty range for floor {node.FloorNumber}."; return false; }
            // Jyubi-Adjacent: without a table the Encounters that can only bring 쥬비 sit out beside a 쥬비 room.
            if (table == null && avoidJyubi)
            {
                List<EncounterDefinition> calm = candidates.Where(definition => !OnlyJyubi(definition)).ToList();
                if (calm.Count > 0) candidates = calm;
            }
            IEnumerable<EncounterDefinition> resolving = table != null
                ? candidates
                : new[] { candidates[(int)(unchecked((uint)seed) % (uint)candidates.Count)] };
            List<ScoredEncounter> scored = new();
            foreach (EncounterDefinition candidate in resolving)
            {
                ResolvedEncounterSpawn[][] resolvedWaves = new ResolvedEncounterSpawn[candidate.Waves.Count][];
                for (int waveIndex = 0; waveIndex < resolvedWaves.Length; waveIndex++)
                {
                    if (!candidate.TryResolveWave(node.Template, node.FloorNumber, node.DirectionalConnections,
                            waveIndex, seed, out resolvedWaves[waveIndex], out error))
                    {
                        // Layout-Roles / Authored-Spawns: a seeded pick can starve a later rule in a room with its own
                        // SpawnPoints; that Encounter is simply not used there.
                        if (table != null)
                        {
                            resolvedWaves = null;
                            break;
                        }

                        error = $"Room {node.RoomId} could not persist Encounter '{candidate.EncounterId}' " +
                                $"wave {waveIndex + 1}. {error}";
                        return false;
                    }
                }

                if (resolvedWaves == null) continue;
                if (table == null)
                {
                    if (!node.Template.TryApplyLayoutWaves(candidate, resolvedWaves, node.FloorNumber,
                            node.DirectionalConnections, seed, out ResolvedEncounterSpawn[][] planned,
                            out RoomLayoutVariant[][] plannedVariants, out error))
                    { error = $"Room {node.RoomId} could not place its Layout waves. {error}"; return false; }
                    planned = WithBonusWave(candidate, node, planned, contentVersion, seed);
                    node.AssignEncounter(candidate, EnemyVariantRules.ApplyLayoutVariants(
                        EnemyVariantRules.AssignVariants(planned, node.FloorNumber, node.ContentSeed, contentVersion,
                            Run.RunDifficulty.Current),
                        plannedVariants, node.ContentSeed, contentVersion));
                    error = null;
                    return true;
                }

                // Layout-Wave-Score (2026-11-30): a room Layout's own waves replace or extend the Encounter's, so each
                // candidate is scored, kept in the floor range and matched to the target tier by the waves the room
                // really fights. A candidate whose Layout waves cannot be placed is not used in this room.
                ResolvedEncounterSpawn[][] fought = resolvedWaves;
                RoomLayoutVariant[][] candidateVariants = null;
                if (node.Template.HasLayoutWaves &&
                    !node.Template.TryApplyLayoutWaves(candidate, resolvedWaves, node.FloorNumber,
                        node.DirectionalConnections, seed, out fought, out candidateVariants, out _))
                    continue;
                if (!table.TryScore(fought, node.Template.LayoutDifficultyModifier, out int score, out error))
                { error = $"Room {node.RoomId} could not score Encounter '{candidate.EncounterId}'. {error}"; return false; }
                if (range.Contains(score))
                    scored.Add(new ScoredEncounter(candidate, fought, candidateVariants, score,
                        table.Classify(score, sizeId)));
            }

            if (scored.Count == 0)
            {
                error = $"Room {node.RoomId} has no compatible Encounter whose room score fits floor " +
                        $"{node.FloorNumber} range {range.MinimumScore}~{range.MaximumScore}.";
                return false;
            }

            // Jyubi-Adjacent: beside a 쥬비 room the waves that really hold 쥬비 drop out while another fits. The
            // available tier mask below then reads the Encounters this room could really take.
            if (avoidJyubi && scored.Any(entry => !FightsJyubi(entry.Waves)))
                scored = scored.Where(entry => !FightsJyubi(entry.Waves)).ToList();

            RoomDifficultyTier target = RollTargetTier(table, node.ContentSeed, contentVersion,
                distanceStep, distanceSpan);
            int closestGap = scored.Min(entry => Math.Abs((int)entry.Tier - (int)target));
            ScoredEncounter[] pool = scored
                .Where(entry => Math.Abs((int)entry.Tier - (int)target) == closestGap).ToArray();
            ScoredEncounter selected = pool[(int)(unchecked((uint)seed) % (uint)pool.Length)];
            int availableTierMask = scored.Aggregate(0, (mask, entry) => mask | 1 << (int)entry.Tier);

            // Variant-0: the stored score stays the waves' own score (selection and floor range); the elite's
            // extra threat is read separately with RoomDifficultyTable.TryScoreVariants. Variant-1 champions too.
            // Layout-Wave-2: a Layout entry's fixed variant replaces the roll on its enemies.
            // Diff-2: the bonus wave comes after scoring, so the stored score stays that of the authored waves.
            node.AssignEncounter(selected.Definition, EnemyVariantRules.ApplyLayoutVariants(
                    EnemyVariantRules.AssignVariants(
                        WithBonusWave(selected.Definition, node, selected.Waves, contentVersion, seed),
                        node.FloorNumber, node.ContentSeed, contentVersion, Run.RunDifficulty.Current),
                    selected.LayoutVariants, node.ContentSeed, contentVersion),
                new GeneratedRoomDifficulty(distance, selected.Score, selected.Tier, target, availableTierMask));
            error = null;
            return true;
        }

        private const uint BonusWaveSalt = 0x57A1E0B2u;

        // Diff-2 (2026-12-14 사용자, kanna): a room fighting at least bonusWaveFrom waves may gain one more, rolled from
        // the room seed. The extra wave is one of the Encounter's own waves resolved again with a fresh selection
        // seed, so its enemies are a new pick from that wave's candidates. Rooms with Layout waves keep their
        // authored waves. A wave that cannot be resolved in this room is simply not added.
        private static ResolvedEncounterSpawn[][] WithBonusWave(EncounterDefinition definition, GeneratedRoomNode node,
            ResolvedEncounterSpawn[][] waves, int contentVersion, int selectionSeed)
        {
            Run.DifficultyDefinition difficulty = Run.RunDifficulty.Current;
            if (definition == null || waves == null || difficulty == null || difficulty.bonusWavePercent <= 0 ||
                node.Template.HasLayoutWaves || definition.Waves.Count == 0)
                return waves;
            int root = FloorGenerator.DeriveSeed(node.ContentSeed, contentVersion, BonusWaveSalt);
            int roll = (int)(unchecked((uint)FloorGenerator.DeriveSeed(root, 0, BonusWaveSalt)) % 100u);
            if (!difficulty.AddsBonusWave(waves.Length, roll)) return waves;
            int source = (int)(unchecked((uint)FloorGenerator.DeriveSeed(root, 1, BonusWaveSalt)) %
                               (uint)definition.Waves.Count);
            if (!definition.TryResolveWave(node.Template, node.FloorNumber, node.DirectionalConnections, source,
                    FloorGenerator.DeriveSeed(selectionSeed, 2, BonusWaveSalt), out ResolvedEncounterSpawn[] extra,
                    out _) || extra.Length == 0)
                return waves;
            ResolvedEncounterSpawn[][] result = new ResolvedEncounterSpawn[waves.Length + 1][];
            Array.Copy(waves, result, waves.Length);
            result[waves.Length] = extra;
            return result;
        }

        private static bool OnlyJyubi(EncounterDefinition definition) =>
            definition.Waves.Any(wave => wave.SpawnRules.Any(rule => rule.Candidates.All(candidate =>
                candidate.EnemyRole is EncounterEnemyRole.Jyubi or EncounterEnemyRole.JyubiKing)));

        // Layout-Fixed (2026-11-28): a room whose waves are all written out fights exactly them, so no Encounter is
        // rolled (its SpawnPoints need not fit any Encounter). The waves keep the default spacing; the score and tier
        // are those of the waves and are stored as they are, since the author keeps the room on fitting floors.
        private static bool TryAssignFixedWaves(GeneratedRoomNode node, int contentVersion, RoomDifficultyTable table,
            int distance, int distanceStep, int distanceSpan, out string error)
        {
            int seed = FloorGenerator.DeriveSeed(node.ContentSeed, contentVersion, EncounterSalt);
            if (!node.Template.TryApplyLayoutWaves(null, null, node.FloorNumber, node.DirectionalConnections, seed,
                    out ResolvedEncounterSpawn[][] waves, out RoomLayoutVariant[][] layoutVariants, out error))
            { error = $"Room {node.RoomId} could not place its Layout waves. {error}"; return false; }
            ResolvedEncounterSpawn[][] assigned = EnemyVariantRules.ApplyLayoutVariants(
                EnemyVariantRules.AssignVariants(waves, node.FloorNumber, node.ContentSeed, contentVersion,
                    Run.RunDifficulty.Current),
                layoutVariants, node.ContentSeed, contentVersion);
            if (table == null)
            {
                node.AssignEncounter(null, assigned);
                error = null;
                return true;
            }

            string sizeId = node.Template.Profile.ProfileId;
            if (!table.TryScore(waves, node.Template.LayoutDifficultyModifier, out int score, out error))
            { error = $"Room {node.RoomId} could not score its Layout waves. {error}"; return false; }
            RoomDifficultyTier tier = table.Classify(score, sizeId);
            RoomDifficultyTier target = RollTargetTier(table, node.ContentSeed, contentVersion,
                distanceStep, distanceSpan);
            node.AssignEncounter(null, assigned,
                new GeneratedRoomDifficulty(distance, score, tier, target, 1 << (int)tier));
            error = null;
            return true;
        }

        private static Dictionary<string, int> StartDistances(GeneratedFloor floor)
        {
            Dictionary<string, GeneratedRoomNode> byId = floor.Nodes.ToDictionary(node => node.RoomId,
                StringComparer.Ordinal);
            Dictionary<string, int> result = new(StringComparer.Ordinal);
            if (floor.StartingRoomId == null || !byId.ContainsKey(floor.StartingRoomId)) return result;
            result[floor.StartingRoomId] = 0;
            Queue<string> queue = new();
            queue.Enqueue(floor.StartingRoomId);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                foreach (GeneratedRoomConnection connection in byId[current].DirectionalConnections)
                    if (!connection.IsSecret && byId.ContainsKey(connection.DestinationRoomId) &&
                        result.TryAdd(connection.DestinationRoomId, result[current] + 1))
                        queue.Enqueue(connection.DestinationRoomId);
            }

            return result;
        }

        private readonly struct ScoredEncounter
        {
            public ScoredEncounter(EncounterDefinition definition, ResolvedEncounterSpawn[][] waves,
                RoomLayoutVariant[][] layoutVariants, int score, RoomDifficultyTier tier)
            {
                Definition = definition;
                Waves = waves;
                LayoutVariants = layoutVariants;
                Score = score;
                Tier = tier;
            }

            public EncounterDefinition Definition { get; }
            // The waves the room fights: the Encounter's, with the room Layout's own waves applied.
            public ResolvedEncounterSpawn[][] Waves { get; }
            public RoomLayoutVariant[][] LayoutVariants { get; }
            public int Score { get; }
            public RoomDifficultyTier Tier { get; }
        }
    }
}
