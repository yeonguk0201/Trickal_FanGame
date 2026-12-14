using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Enemy;
using TrickalFanGame.Run;

namespace TrickalFanGame.Room
{
    // Variant-0 (user decision, 2026-10-24, docs/28 §8·§9): an elite is rolled once per combat room (at most one per
    // room) from the room's content seed after its Encounter is chosen, so the same seed keeps the same Encounter and
    // the same elite. The chance rises with depth. 쥬비, split bodies, boss summons and bosses never become variants;
    // only 쥬비 appears in generated spawns, the others are made at runtime and never pass through here.
    // Variant-1 adds champions with the same exclusions. Variant-2 adds the undying property; each slot keeps its own
    // champion roll, so the same enemies stay champions while the property pick now spreads over four.
    public static class EnemyVariantRules
    {
        public const uint EliteRollSalt = 0x6E1A7E01u;
        public const uint ElitePickSalt = 0x6E1A7E02u;

        // Depth 1~3 is the current Run. 4~9 are kept for the expansion (docs/28 §9).
        public static int ElitePercent(int floorNumber) => floorNumber switch
        {
            <= 2 => 0,
            3 => 20,
            <= 6 => 30,
            _ => 40,
        };

        public static bool IsEligible(EncounterEnemyRole role) =>
            role != EncounterEnemyRole.Jyubi && role != EncounterEnemyRole.Boss;

        public static bool RollsElite(int floorNumber, int contentSeed, int contentVersion) =>
            RollsElite(floorNumber, contentSeed, contentVersion, null);

        // Diff-2: a difficulty may add percentage points; without one (or with normal) the roll is unchanged.
        public static int ElitePercent(int floorNumber, DifficultyDefinition difficulty) =>
            ElitePercent(floorNumber) + (difficulty != null ? difficulty.EliteBonus(floorNumber) : 0);

        public static int ChampionPercent(int floorNumber, DifficultyDefinition difficulty) =>
            ChampionPercent(floorNumber) + (difficulty != null ? difficulty.ChampionBonus(floorNumber) : 0);

        public static bool RollsElite(int floorNumber, int contentSeed, int contentVersion,
            DifficultyDefinition difficulty)
        {
            int percent = ElitePercent(floorNumber, difficulty);
            if (percent <= 0) return false;
            int seed = FloorGenerator.DeriveSeed(contentSeed, contentVersion, EliteRollSalt);
            return unchecked((uint)seed) % 100u < (uint)percent;
        }

        // Returns new wave arrays with one eligible spawn marked elite when the room rolls one; otherwise the same
        // arrays. A room with no eligible enemy (a 쥬비 swarm) gets none.
        public static ResolvedEncounterSpawn[][] AssignElite(ResolvedEncounterSpawn[][] waves, int floorNumber,
            int contentSeed, int contentVersion, DifficultyDefinition difficulty = null)
        {
            if (difficulty != null && difficulty.elitesPerWave > 0)
                return AssignElitesPerWave(waves, floorNumber, contentSeed, contentVersion, difficulty);
            if (waves == null || !RollsElite(floorNumber, contentSeed, contentVersion, difficulty)) return waves;

            List<(int Wave, int Index)> eligible = new();
            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
            {
                ResolvedEncounterSpawn[] wave = waves[waveIndex] ?? Array.Empty<ResolvedEncounterSpawn>();
                for (int index = 0; index < wave.Length; index++)
                    if (IsEligible(wave[index].Role)) eligible.Add((waveIndex, index));
            }

            if (eligible.Count == 0) return waves;
            int pickSeed = FloorGenerator.DeriveSeed(contentSeed, contentVersion, ElitePickSalt);
            (int pickedWave, int pickedIndex) = eligible[(int)(unchecked((uint)pickSeed) % (uint)eligible.Count)];

            ResolvedEncounterSpawn[][] result = CloneWaves(waves);
            result[pickedWave][pickedIndex] = result[pickedWave][pickedIndex].WithVariant(EnemyVariantKind.Elite);
            return result;
        }

        // Diff-2 (2026-12-14 사용자, kanna): each wave rolls an elite at the floor chance and rolls again after every
        // success, up to elitesPerWave in that wave. Each roll and pick has its own slot seed.
        public const uint WaveEliteRollSalt = 0x6E1A7E03u;
        public const uint WaveElitePickSalt = 0x6E1A7E04u;
        private const int WaveEliteSlot = 200;

        private static ResolvedEncounterSpawn[][] AssignElitesPerWave(ResolvedEncounterSpawn[][] waves,
            int floorNumber, int contentSeed, int contentVersion, DifficultyDefinition difficulty)
        {
            int percent = ElitePercent(floorNumber, difficulty);
            if (waves == null || percent <= 0) return waves;
            ResolvedEncounterSpawn[][] result = null;
            int rollRoot = FloorGenerator.DeriveSeed(contentSeed, contentVersion, WaveEliteRollSalt);
            int pickRoot = FloorGenerator.DeriveSeed(contentSeed, contentVersion, WaveElitePickSalt);
            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
            {
                if (waves[waveIndex] == null) continue;
                for (int attempt = 0; attempt < difficulty.elitesPerWave; attempt++)
                {
                    int slot = SlotOf(waveIndex, WaveEliteSlot + attempt);
                    if (unchecked((uint)FloorGenerator.DeriveSeed(rollRoot, slot, WaveEliteRollSalt)) % 100u >=
                        (uint)percent) break;
                    ResolvedEncounterSpawn[] wave = (result ?? waves)[waveIndex];
                    List<int> eligible = new();
                    for (int index = 0; index < wave.Length; index++)
                        if (IsEligible(wave[index].Role) && wave[index].Variant != EnemyVariantKind.Elite)
                            eligible.Add(index);
                    if (eligible.Count == 0) break;
                    int picked = eligible[(int)(unchecked((uint)FloorGenerator.DeriveSeed(pickRoot, slot,
                        WaveElitePickSalt)) % (uint)eligible.Count)];
                    result ??= CloneWaves(waves);
                    result[waveIndex][picked] = result[waveIndex][picked].WithVariant(EnemyVariantKind.Elite);
                }
            }

            return result ?? waves;
        }

        // Variant-1 (user decision, 2026-10-24, docs/28 §9): every eligible enemy that is not the room's elite rolls
        // a champion on its own (elites and champions never stack), then one death property from those it can take.
        public const uint ChampionRollSalt = 0xC4A3910Du;
        public const uint ChampionKindSalt = 0xC4A3910Eu;

        public static int ChampionPercent(int floorNumber) => floorNumber switch
        {
            <= 1 => 0,
            2 => 10,
            3 => 15,
            <= 6 => 20,
            _ => 25,
        };

        // 자폭형 already explodes when it dies, so it never takes the death blast.
        public static EnemyVariantKind[] ChampionKindsFor(EncounterEnemyRole role) =>
            role == EncounterEnemyRole.SelfDestruct
                ? Array.FindAll(EnemyVariant.ChampionKinds, kind => kind != EnemyVariantKind.ChampionBlast)
                : (EnemyVariantKind[])EnemyVariant.ChampionKinds.Clone();

        // Each spawn slot has its own seed, so adding a property later does not move which enemies are champions.
        public static bool RollsChampion(int floorNumber, int contentSeed, int contentVersion, int waveIndex,
            int spawnIndex) => RollsChampion(floorNumber, contentSeed, contentVersion, waveIndex, spawnIndex, null);

        public static bool RollsChampion(int floorNumber, int contentSeed, int contentVersion, int waveIndex,
            int spawnIndex, DifficultyDefinition difficulty)
        {
            int percent = ChampionPercent(floorNumber, difficulty);
            if (percent <= 0) return false;
            int seed = FloorGenerator.DeriveSeed(FloorGenerator.DeriveSeed(contentSeed, contentVersion,
                ChampionRollSalt), SlotOf(waveIndex, spawnIndex), ChampionRollSalt);
            return unchecked((uint)seed) % 100u < (uint)percent;
        }

        public static EnemyVariantKind PickChampionKind(EncounterEnemyRole role, int contentSeed, int contentVersion,
            int waveIndex, int spawnIndex)
        {
            EnemyVariantKind[] kinds = ChampionKindsFor(role);
            int seed = FloorGenerator.DeriveSeed(FloorGenerator.DeriveSeed(contentSeed, contentVersion,
                ChampionKindSalt), SlotOf(waveIndex, spawnIndex), ChampionKindSalt);
            return kinds[(int)(unchecked((uint)seed) % (uint)kinds.Length)];
        }

        public static ResolvedEncounterSpawn[][] AssignChampions(ResolvedEncounterSpawn[][] waves, int floorNumber,
            int contentSeed, int contentVersion, DifficultyDefinition difficulty = null)
        {
            if (waves == null || ChampionPercent(floorNumber, difficulty) <= 0) return waves;
            ResolvedEncounterSpawn[][] result = null;
            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
            {
                ResolvedEncounterSpawn[] wave = waves[waveIndex];
                if (wave == null) continue;
                for (int index = 0; index < wave.Length; index++)
                {
                    ResolvedEncounterSpawn spawn = wave[index];
                    if (!IsEligible(spawn.Role) || spawn.Variant != EnemyVariantKind.None ||
                        !RollsChampion(floorNumber, contentSeed, contentVersion, waveIndex, index, difficulty))
                        continue;
                    result ??= CloneWaves(waves);
                    result[waveIndex][index] = spawn.WithVariant(PickChampionKind(spawn.Role, contentSeed,
                        contentVersion, waveIndex, index));
                }
            }

            return result ?? waves;
        }

        // The elite first (unchanged from Variant-0 for the same seed and version), then champions on the rest.
        // Diff-2: a difficulty that changes no variant rule passes as null, so normal and butter roll as before.
        public static ResolvedEncounterSpawn[][] AssignVariants(ResolvedEncounterSpawn[][] waves, int floorNumber,
            int contentSeed, int contentVersion, DifficultyDefinition difficulty = null)
        {
            if (difficulty != null && !difficulty.ChangesVariants) difficulty = null;
            return AssignChampions(AssignElite(waves, floorNumber, contentSeed, contentVersion, difficulty),
                floorNumber, contentSeed, contentVersion, difficulty);
        }

        // Layout-Wave-2 (2026-11-25): a room Layout entry may fix its enemies' variant. Random keeps the roll, Normal
        // clears it, Champion picks the slot's death property as a rolled champion would. An authored elite takes the
        // place of the room's rolled elite, so the roll never adds a second one beside it.
        public static ResolvedEncounterSpawn[][] ApplyLayoutVariants(ResolvedEncounterSpawn[][] waves,
            IReadOnlyList<RoomLayoutVariant[]> layoutVariants, int contentSeed, int contentVersion)
        {
            if (waves == null || layoutVariants == null ||
                layoutVariants.All(wave => wave == null || wave.All(variant => variant == RoomLayoutVariant.Random)))
                return waves;

            bool authoredElite = layoutVariants.Any(wave => wave != null &&
                                                            wave.Contains(RoomLayoutVariant.Elite));
            ResolvedEncounterSpawn[][] result = CloneWaves(waves);
            for (int waveIndex = 0; waveIndex < result.Length; waveIndex++)
            {
                ResolvedEncounterSpawn[] wave = result[waveIndex];
                RoomLayoutVariant[] fixedVariants = waveIndex < layoutVariants.Count ? layoutVariants[waveIndex] : null;
                if (wave == null) continue;
                for (int index = 0; index < wave.Length; index++)
                {
                    ResolvedEncounterSpawn spawn = wave[index];
                    RoomLayoutVariant layout = fixedVariants != null && index < fixedVariants.Length
                        ? fixedVariants[index]
                        : RoomLayoutVariant.Random;
                    EnemyVariantKind variant = layout switch
                    {
                        RoomLayoutVariant.Random => authoredElite && spawn.Variant == EnemyVariantKind.Elite
                            ? EnemyVariantKind.None
                            : spawn.Variant,
                        RoomLayoutVariant.Normal => EnemyVariantKind.None,
                        RoomLayoutVariant.Elite => EnemyVariantKind.Elite,
                        RoomLayoutVariant.Champion => PickChampionKind(spawn.Role, contentSeed, contentVersion,
                            waveIndex, index),
                        RoomLayoutVariant.ChampionPuddle => EnemyVariantKind.ChampionPuddle,
                        RoomLayoutVariant.ChampionShots => EnemyVariantKind.ChampionShots,
                        RoomLayoutVariant.ChampionBlast => EnemyVariantKind.ChampionBlast,
                        RoomLayoutVariant.ChampionUndying => EnemyVariantKind.ChampionUndying,
                        _ => spawn.Variant,
                    };
                    if (!IsEligible(spawn.Role)) variant = EnemyVariantKind.None;
                    wave[index] = spawn.WithVariant(variant);
                }
            }

            return result;
        }

        public static int CountChampions(IReadOnlyList<ResolvedEncounterSpawn[]> waves)
        {
            int count = 0;
            if (waves == null) return 0;
            foreach (ResolvedEncounterSpawn[] wave in waves)
                if (wave != null)
                    foreach (ResolvedEncounterSpawn spawn in wave)
                        if (EnemyVariant.IsChampionKind(spawn.Variant)) count++;
            return count;
        }

        public static int SlotOf(int waveIndex, int spawnIndex) => waveIndex * 256 + spawnIndex;

        private static ResolvedEncounterSpawn[][] CloneWaves(ResolvedEncounterSpawn[][] waves)
        {
            ResolvedEncounterSpawn[][] result = new ResolvedEncounterSpawn[waves.Length][];
            for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
                result[waveIndex] = waves[waveIndex] == null
                    ? null
                    : (ResolvedEncounterSpawn[])waves[waveIndex].Clone();
            return result;
        }

        public static int CountElites(IReadOnlyList<ResolvedEncounterSpawn[]> waves)
        {
            int count = 0;
            if (waves == null) return 0;
            foreach (ResolvedEncounterSpawn[] wave in waves)
                if (wave != null)
                    foreach (ResolvedEncounterSpawn spawn in wave)
                        if (spawn.Variant == EnemyVariantKind.Elite) count++;
            return count;
        }
    }
}
