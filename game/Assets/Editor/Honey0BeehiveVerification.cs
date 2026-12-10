using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Honey-0: the beehive kind, its Layout symbol and artwork, one 쥬비 per counted hit, the fifth hit breaking it
    // into one heart or SP pickup, and the separate luck-raised featured artifact roll (35번 §2.1).
    public static class Honey0BeehiveVerification
    {
        // Far from every authored scene so the verification objects never meet scene content.
        private static readonly Vector2 Origin = new(-6100f, 6100f);
        private const int SeedCount = 8192;

        [MenuItem("Trickal Fan Game/Items/Setup and Verify Honey-0 Beehive")]
        public static void SetupAndVerifyBatch()
        {
            Honey0BeehiveSetup.Setup();
            Dictionary<string, string> guids = Honey0BeehiveSetup.CreatedAssetPaths()
                .ToDictionary(path => path, AssetDatabase.AssetPathToGUID, StringComparer.Ordinal);
            Honey0BeehiveSetup.Setup();
            foreach (KeyValuePair<string, string> entry in guids)
                Assert(!string.IsNullOrWhiteSpace(entry.Value) && entry.Value == AssetDatabase.AssetPathToGUID(entry.Key),
                    $"Honey-0 setup changed or lost the GUID for {entry.Key}.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Items/Verify Honey-0 Beehive")]
        public static void Verify()
        {
            ObstacleVariantDefinition hive = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                Honey0BeehiveSetup.VariantPath);
            Assert(hive != null && hive.TryValidate(out _), "The beehive kind is missing or invalid. Run Honey-0 setup.");
            ValidateKind(hive);
            ValidateLayoutAndArtwork();
            ValidateHitsAndBreak(hive);
            ValidateDrops(hive);
            ValidateFeaturedArtifact(hive);
            Debug.Log("Honey-0 verification passed: 벌집 is the fixed kind of Layout symbol 'H' outside the seeded " +
                      "table, with its drawing in the artwork catalog. Every counted hit releases one 쥬비 (five " +
                      "in all), the fifth hit breaks it, a bomb breaks it without 쥬비, a rebuilt room keeps it " +
                      "broken, every break leaves exactly one heart or SP, and the featured artifact comes out " +
                      $"{Honey0BeehiveSetup.HoneyPotChance:P0} of the time (more with luck, always when forced).");
        }

        // The obstacle runtime, the artwork catalog count, the Layout symbols and the development panel changed.
        [MenuItem("Trickal Fan Game/Items/Verify Honey-0 With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week23Obstacle6Verification.Verify();
            Luck0LuckVerification.Verify();
            FairyKingdomArtworkVerification.Verify();
            GroundShadowVerification.Verify();
            RoomLayoutImporterVerification.Verify();
            Week20DevPanelVerification.Verify();
            Debug.Log("Honey-0 regression verification passed.");
        }

        private static void ValidateKind(ObstacleVariantDefinition hive)
        {
            Assert(hive.VariantId == Honey0BeehiveSetup.VariantId && hive.RequiredHits == 5 &&
                   hive.BreakRule == ObstacleBreakRule.Hits && hive.DropCount == 1,
                "The beehive must break after five counted hits and leave one pickup.");
            GameObject jyubi = AssetDatabase.LoadAssetAtPath<GameObject>(Week23Enemy6Setup.PrefabPath);
            Assert(hive.EnemiesPerHit == 1 && hive.HitEnemyPrefab == jyubi && jyubi != null,
                "The beehive must release one 쥬비 per hit.");
            Assert(hive.ExplosionChance == 0f && hive.EnemyChance == 0f && hive.RareItemChance == 0f,
                "The beehive must not explode, release break enemies or roll the generic rare item.");
            Assert(Mathf.Approximately(hive.FeaturedArtifactChance, 0.15f) && hive.ArtifactPickupPrefab != null,
                "The beehive must roll its featured artifact at 15% through the artifact pickup Prefab.");
            Assert(hive.FeaturedArtifact == null || hive.FeaturedArtifact.ItemId == Honey0BeehiveSetup.HoneyPotItemId,
                $"The beehive's featured artifact must be {Honey0BeehiveSetup.HoneyPotItemId}.");
            ResourceDropTable table = hive.DropTable;
            Assert(table != null && Mathf.Approximately(table.DropChance, 1f) && table.Entries.Count == 2 &&
                   table.Entries.Any(entry => entry.Prefab != null && entry.Prefab.GetComponent<HealthPickup>() != null) &&
                   table.Entries.Any(entry => entry.Prefab != null && entry.Prefab.GetComponent<SPPickup>() != null),
                "The beehive drop table must always drop a heart or an SP pickup.");
            ObstacleVariantTable seeded = AssetDatabase.LoadAssetAtPath<ObstacleVariantTable>(
                Week20Obstacle4Setup.FairyKingdomVariantTablePath);
            Assert(seeded != null && seeded.Entries.All(entry => entry.Variant != hive),
                "D7: the beehive is placed by the Layout only, never by the seeded special obstacle table.");
        }

        private static void ValidateLayoutAndArtwork()
        {
            Assert(RoomLayoutFormat.Symbols.TryGetValue(Honey0BeehiveSetup.LayoutSymbol, out RoomLayoutSymbol symbol) &&
                   symbol.Kind == RoomLayoutCellKind.FixedObstacle && symbol.VariantId == Honey0BeehiveSetup.VariantId,
                "Layout symbol 'H' must place the beehive.");
            Assert(RoomLayoutImporter.LoadVariant(Honey0BeehiveSetup.VariantId) != null,
                "The importer must load the beehive kind.");
            FairyKingdomArtworkCatalog catalog = AssetDatabase.LoadAssetAtPath<FairyKingdomArtworkCatalog>(
                FairyKingdomArtworkSetup.CatalogPath);
            Assert(catalog != null && catalog.Entries.Any(entry => entry.id == Honey0BeehiveSetup.ArtworkId &&
                                                                   entry.sprite != null),
                "The beehive drawing must be in the artwork catalog.");
            Assert(AssetDatabase.LoadAssetAtPath<GameObject>(
                       $"{FairyKingdomArtworkSetup.DisplayRoot}/{Honey0BeehiveSetup.ArtworkId}.prefab") != null,
                "The beehive drawing needs its display Prefab.");
            Assert(GroundShadowProfiles.TryGet(Honey0BeehiveSetup.ArtworkId, out _),
                "The beehive needs a ground shadow profile.");
        }

        private static void ValidateHitsAndBreak(ObstacleVariantDefinition hive)
        {
            GameObject root = new("Honey-0 Hit Verification");
            GameObject progressHolder = new("Honey-0 Progress");
            try
            {
                RunProgress progress = progressHolder.AddComponent<RunProgress>();
                RoomRunState state = new("floor-01-room-02");
                DestructibleObstacle obstacle = CreateObstacle(root.transform, hive, Origin, "rock-c03-r02");
                obstacle.Bind(state, 17, root.transform, progress);
                for (int hit = 1; hit < obstacle.RequiredHits; hit++)
                {
                    Assert(obstacle.RegisterPlayerHit() && !obstacle.IsBroken && obstacle.HitEnemies.Count == hit,
                        $"Hit {hit} must release exactly one 쥬비 and leave the beehive standing.");
                }

                Assert(obstacle.RegisterPlayerHit() && obstacle.IsBroken && obstacle.HitEnemies.Count == 5 &&
                       state.IsObstacleDestroyed("rock-c03-r02"),
                    "The fifth hit must release a fifth 쥬비 and break the beehive.");
                Assert(obstacle.HitEnemies.All(enemy => enemy != null && enemy.GetComponent<Health>() != null &&
                                                         enemy.GetComponent<EnemyFlight>() != null),
                    "Every released enemy must be a flying 쥬비 with Health.");
                Assert(obstacle.LastEnemies.Count == 0 && obstacle.LastExplosion == null &&
                       obstacle.LastDrops.Count == 1 && IsHeartOrSp(obstacle.LastDrops[0]),
                    "The broken beehive must leave exactly one heart or SP pickup.");
                Assert(!obstacle.RegisterPlayerHit() && obstacle.HitEnemies.Count == 5,
                    "A broken beehive must not release more 쥬비.");

                DestructibleObstacle rebuilt = CreateObstacle(root.transform, hive, Origin + Vector2.right * 3f,
                    "rock-c03-r02");
                rebuilt.Bind(state, 17, root.transform, progress);
                Assert(rebuilt.IsBroken && !rebuilt.gameObject.activeSelf && rebuilt.HitEnemies.Count == 0,
                    "A rebuilt room must keep the beehive broken without releasing 쥬비 again.");

                DestructibleObstacle bombed = CreateObstacle(root.transform, hive, Origin + Vector2.up * 3f,
                    "rock-c05-r02");
                bombed.Bind(state, 17, root.transform, progress);
                Assert(bombed.TryDestroyByBomb() && bombed.IsBroken && bombed.HitEnemies.Count == 0 &&
                       bombed.LastDrops.Count == 1 && IsHeartOrSp(bombed.LastDrops[0]),
                    "A bomb must break the beehive into its pickup without releasing 쥬비.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(progressHolder);
            }
        }

        private static void ValidateDrops(ObstacleVariantDefinition hive)
        {
            GameObject root = new("Honey-0 Drop Verification");
            try
            {
                DestructibleObstacle probe = CreateObstacle(root.transform, hive, Origin, "rock-c01-r01");
                int hearts = 0, sp = 0;
                for (int seed = 0; seed < SeedCount; seed++)
                {
                    probe.Bind(new RoomRunState("floor-01-room-02"), seed, root.transform, null);
                    List<ResourceDropEntry> drops = probe.RollDrops();
                    Assert(drops.Count == 1, $"Seed {seed}: the beehive must always leave exactly one pickup.");
                    if (drops[0].Prefab.GetComponent<HealthPickup>() != null) hearts++;
                    else if (drops[0].Prefab.GetComponent<SPPickup>() != null) sp++;
                    else Assert(false, $"Seed {seed}: the beehive dropped {drops[0].DropId}, not a heart or SP.");
                }

                float heartRate = hearts / (float)SeedCount;
                Assert(Mathf.Abs(heartRate - 0.5f) <= 0.03f && hearts + sp == SeedCount,
                    $"Hearts and SP must split evenly; hearts came out {heartRate:P1}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // The roll works before Honey-1 links 꿀단지: a copy of the kind stands in any artifact.
        private static void ValidateFeaturedArtifact(ObstacleVariantDefinition hive)
        {
            ItemDefinition artifact = hive.FeaturedArtifact ?? AssetDatabase.FindAssets("t:ItemDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .First(item => item != null && item.IsValid && item.Kind == ItemKind.Artifact && item.IsActive);
            ObstacleVariantDefinition probeKind = Object.Instantiate(hive);
            probeKind.ConfigureFeaturedArtifact(hive.FeaturedArtifactChance, artifact, hive.ArtifactPickupPrefab);
            GameObject root = new("Honey-0 Artifact Verification");
            GameObject progressHolder = new("Honey-0 Artifact Progress");
            try
            {
                Assert(probeKind.TryValidate(out string error), error);
                DestructibleObstacle probe = CreateObstacle(root.transform, probeKind, Origin, "rock-c02-r01");
                int baseHits = CountFeatured(probe, root.transform, 0, out int artifactSeed);
                int luckyHits = CountFeatured(probe, root.transform, 3, out _);
                float rate = baseHits / (float)SeedCount;
                Assert(Mathf.Abs(rate - 0.15f) <= 0.015f,
                    $"The featured artifact must come out about 15% of the time; it came out {rate:P1}.");
                Assert(luckyHits > baseHits, "Luck must raise the featured artifact chance.");
                Assert(artifactSeed >= 0, "No seed dropped the featured artifact.");

                RunProgress progress = progressHolder.AddComponent<RunProgress>();
                // The drop seed comes from the room seed and the obstacle ID, so the replay keeps the probe's ID.
                DestructibleObstacle paying = CreateObstacle(root.transform, probeKind, Origin + Vector2.right * 3f,
                    "rock-c02-r01");
                paying.Bind(new RoomRunState("floor-01-room-03"), artifactSeed, root.transform, progress);
                BreakWithHits(paying);
                Assert(paying.LastDrops.Count == 2 && IsHeartOrSp(paying.LastDrops[0]) &&
                       paying.LastDrops[1].GetComponent<ItemPickup>()?.Definition == artifact,
                    "A paying beehive must leave its heart or SP and then the featured artifact.");

#if UNITY_EDITOR || DEVELOPMENT_BUILD
                int missSeed = Enumerable.Range(0, SeedCount).First(seed =>
                {
                    probe.Bind(new RoomRunState("floor-01-room-04"), seed, root.transform, null);
                    return !probe.TryRollFeaturedArtifact(out _);
                });
                DestructibleObstacle.DevelopmentForceNextFeaturedArtifact = true;
                DestructibleObstacle forced = CreateObstacle(root.transform, probeKind, Origin + Vector2.up * 3f,
                    "rock-c02-r01");
                forced.Bind(new RoomRunState("floor-01-room-04"), missSeed, root.transform, progress);
                BreakWithHits(forced);
                Assert(!DestructibleObstacle.DevelopmentForceNextFeaturedArtifact &&
                       forced.LastDrops.Any(drop => drop.GetComponent<ItemPickup>()?.Definition == artifact),
                    "The development toggle must force the next beehive's artifact once.");
#endif
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                DestructibleObstacle.DevelopmentForceNextFeaturedArtifact = false;
#endif
                Luck.SetCurrentForTesting(null);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(progressHolder);
                Object.DestroyImmediate(probeKind);
            }
        }

        private static int CountFeatured(DestructibleObstacle probe, Transform parent, int luck, out int firstSeed)
        {
            Luck.SetCurrentForTesting(luck);
            int count = 0;
            firstSeed = -1;
            for (int seed = 0; seed < SeedCount; seed++)
            {
                probe.Bind(new RoomRunState("floor-01-room-02"), seed, parent, null);
                if (!probe.TryRollFeaturedArtifact(out _)) continue;
                count++;
                if (firstSeed < 0) firstSeed = seed;
            }

            Luck.SetCurrentForTesting(null);
            return count;
        }

        private static bool IsHeartOrSp(GameObject drop) =>
            drop != null && (drop.GetComponent<HealthPickup>() != null || drop.GetComponent<SPPickup>() != null);

        private static void BreakWithHits(DestructibleObstacle obstacle)
        {
            for (int hit = 0; hit < obstacle.RequiredHits; hit++) obstacle.RegisterPlayerHit();
            Assert(obstacle.IsBroken, "The beehive must break after its required hits.");
        }

        private static DestructibleObstacle CreateObstacle(Transform parent, ObstacleVariantDefinition variant,
            Vector2 position, string obstacleId)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week18Obstacle1Setup.PrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = position;
            DestructibleObstacle obstacle = instance.GetComponent<DestructibleObstacle>();
            obstacle.Configure(obstacleId, DestructibleObstacle.DefaultRequiredHits, obstacle.DropTable,
                instance.GetComponentInChildren<SpriteRenderer>(true));
            obstacle.ApplyVariant(variant);
            return obstacle;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
