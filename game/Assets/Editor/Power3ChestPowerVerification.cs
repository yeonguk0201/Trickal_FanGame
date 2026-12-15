using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Power-3: every chest kind holds a 교주의 권능 at Power3ChestPowerSetup.ChestChance, below the artifact and spell
    // chances; the roll is the last draw, so a seed keeps its other contents; the power skips the one the player holds;
    // and opening the chest leaves a full-gauge 권능 pickup beside the other drops.
    public static class Power3ChestPowerVerification
    {
        private const int SampleCount = 20000;
        private const float Tolerance = 0.006f;

        [MenuItem("Trickal Fan Game/Power/Setup and Verify Power-3 Chest Powers")]
        public static void SetupAndVerifyBatch()
        {
            Power3ChestPowerSetup.Setup();
            Power3ChestPowerSetup.Setup();
            Verify();
        }

        [MenuItem("Trickal Fan Game/Power/Verify Power-3 Chest Powers With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            // The chest content roll and spawn: chests, the battery draw before the power draw, power offers.
            Week22Chest1Verification.Verify();
            Battery1PowerBatteryVerification.Verify();
            Week27Power2Verification.Verify();
            Debug.Log("Power-3 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Power/Verify Power-3 Chest Powers")]
        public static void Verify()
        {
            ChestContentTable table = AssetDatabase.LoadAssetAtPath<ChestContentTable>(
                Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            ItemDefinition[] powers = Week27Power2Setup.LoadPowers();
            ActivePowerPickup prefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(Week27Power1Setup.PickupPrefabPath);
            Assert(Mathf.Approximately(table.PowerChance, Power3ChestPowerSetup.ChestChance) &&
                   table.PowerPickupPrefab == prefab && prefab != null &&
                   table.PowerPool.OrderBy(power => power.ItemId, StringComparer.Ordinal)
                       .SequenceEqual(powers.OrderBy(power => power.ItemId, StringComparer.Ordinal)),
                "The chest table must hold every 교주의 권능 with the 권능 pickup at the Power-3 chance.");
            ChestRewardRates rates = table.RatesFor(3);
            Assert(rates != null && table.PowerChance < rates.NormalArtifactChance &&
                   table.PowerChance < rates.NormalSpellChance,
                "Chest 권능 must stay rarer than normal chest artifacts and spells.");

            ValidateRolls(table, rates);
            ValidateHeldPowerSkipped(table, powers);
            ValidateSpawn(table);
            Debug.Log($"Power-3 verification passed: normal, golden and diamond chests hold a 권능 about " +
                      $"{Power3ChestPowerSetup.ChestChance:P0} of the time as their last draw, the held 권능 is " +
                      "skipped, and an opened chest leaves a full-gauge 권능 pickup.");
        }

        private static void ValidateRolls(ChestContentTable table, ChestRewardRates rates)
        {
            ChestContentTable without = Object.Instantiate(table);
            try
            {
                without.ConfigurePowers(null, null, 0f);
                foreach (ChestKind kind in new[] { ChestKind.Normal, ChestKind.Golden, ChestKind.Diamond })
                {
                    int hits = 0;
                    for (int index = 0; index < SampleCount; index++)
                    {
                        int seed = RoomClearRewardSpawner.DeriveChestSeed(index * 104729 + 17);
                        ChestContents contents = table.RollContents(seed, kind, rates, false);
                        ChestContents plain = without.RollContents(seed, kind, rates, false);
                        Assert(contents.Consumables.Select(entry => entry.DropId)
                                   .SequenceEqual(plain.Consumables.Select(entry => entry.DropId)) &&
                               contents.Spell == plain.Spell && contents.HasArtifact == plain.HasArtifact &&
                               contents.FallbackSpell == plain.FallbackSpell &&
                               contents.HasSpecialReward == plain.HasSpecialReward &&
                               Mathf.Approximately(contents.SpecialRewardPick, plain.SpecialRewardPick) &&
                               contents.Battery == plain.Battery && !plain.HasPower,
                            $"{kind} chest seed {seed} must keep its other contents with the 권능 roll.");
                        ChestContents replay = table.RollContents(seed, kind, rates, false);
                        Assert(replay.HasPower == contents.HasPower &&
                               Mathf.Approximately(replay.PowerPick, contents.PowerPick),
                            $"{kind} chest seed {seed} must replay its 권능.");
                        if (contents.HasPower) hits++;
                    }

                    float rate = hits / (float)SampleCount;
                    Assert(Mathf.Abs(rate - Power3ChestPowerSetup.ChestChance) <= Tolerance,
                        $"{kind} chest 권능 rate {rate:P2} must stay near {Power3ChestPowerSetup.ChestChance:P0}.");
                }
            }
            finally
            {
                Object.DestroyImmediate(without);
            }
        }

        private static void ValidateHeldPowerSkipped(ChestContentTable table, IReadOnlyList<ItemDefinition> powers)
        {
            HashSet<string> seen = new(StringComparer.Ordinal);
            for (int step = 0; step < 64; step++)
            {
                ChestContents contents = new(ChestKind.Normal, Array.Empty<ResourceDropEntry>(), null,
                    hasPower: true, powerPick: step / 64f);
                ItemDefinition any = table.ResolvePower(contents, null);
                Assert(any != null && any.IsActivePower, "A chest 권능 roll must resolve to a 권능.");
                seen.Add(any.ItemId);
                foreach (ItemDefinition held in powers)
                    Assert(table.ResolvePower(contents, held) != held,
                        $"A chest must not give the 권능 the player holds ({held.ItemId}).");
            }

            Assert(seen.Count == powers.Count, "Chest 권능 picks must reach every 권능.");
            Assert(table.ResolvePower(new ChestContents(ChestKind.Normal, Array.Empty<ResourceDropEntry>(), null),
                    null) == null,
                "A chest without the 권능 roll must give no 권능.");
        }

        private static void ValidateSpawn(ChestContentTable table)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            try
            {
                RoomGraphAssembler assembler = UnityEngine.SceneManagement.SceneManager.GetActiveScene()
                    .GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true))
                    .Single();
                int graphSeed = Enumerable.Range(1, 64)
                    .FirstOrDefault(seed => assembler.TryApplyGeneratedGraphForVerification(seed, out _));
                Assert(graphSeed > 0, "No seed built the first floor for the Power-3 chest check.");
                GeneratedRoomNode start = assembler.GeneratedGraph.FindFloor(1).Nodes
                    .Single(node => node.Role == GeneratedRoomRole.Start);
                if (!assembler.Progress.HasRunSeed)
                    Assert(assembler.Progress.TryInitializeRunSeed(7, out string seedError), seedError);
                RoomPrefab room = assembler.CurrentFloorRoot.GetComponentsInChildren<RoomPrefab>(true)
                    .Single(candidate => candidate.Node.RoomId == start.RoomId);
                RoomChestSite site = new(room, start.Template, assembler.Progress.GetRoomState(start.RoomId),
                    assembler.Progress);
                TreasureChest chest = RoomChestSpawner.SpawnDevelopmentChest(table, site, start.ContentSeed,
                    ChestKind.Normal, out string error);
                Assert(chest != null, error);
                ResourceDropEntry[] drops = { table.Consumables[0] };
                ChestContents contents = new(ChestKind.Normal, drops, null, hasPower: true, powerPick: 0.4f);
                List<GameObject> spawned = RoomChestSpawner.SpawnContents(table, chest, contents, site);
                ActivePowerPickup[] pickups = spawned.Select(drop => drop.GetComponent<ActivePowerPickup>())
                    .Where(pickup => pickup != null).ToArray();
                Assert(spawned.Count == 2 && pickups.Length == 1 &&
                       pickups[0].Definition == table.ResolvePower(contents, null) && pickups[0].IsAvailable &&
                       !pickups[0].HasStoredCharge && pickups[0].WaitsForPlayerExit,
                    "An opened chest with the 권능 roll must leave its drops and one full-gauge 권능 pickup.");
            }
            finally
            {
                // The Run seed and spawned pickups stay on the scene, so it is reloaded from disk.
                EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
