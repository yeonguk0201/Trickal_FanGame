using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Frontend;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Drop-1: checks what Obstacle-5, Obstacle-4, Obstacle-1 and Battery-1 verification do not:
    // - 버터 (currency chance 1.5) leaves a special box's main drop chance alone and scales only the rest; a table
    //   without a main drop (rock, room clear) scales its whole chance, capped at 100%;
    // - keys: the key bundle always leaves one key, the vault, Marie's box and 황금돌 never one;
    // - 호박: its kind, drop table (3% gold, hearts or SP), one hit or a bomb breaks it, it stays broken in a rebuilt
    //   room, Layout symbol 'u' places it outside the seeded special obstacle table, its drawing, break frames,
    //   ground shadow and codex words exist, and its break effect lines the frames up with the intact pumpkin.
    public static class Drop1ObstacleDropsVerification
    {
        private static readonly Vector2 Origin = new(-5600f, 5600f);
        private const int SeedCount = 8192;
        private const float Butter = 1.5f;

        [MenuItem("Trickal Fan Game/Beta/Setup and Verify Drop-1 Obstacle Drops")]
        public static void SetupAndVerifyBatch()
        {
            Drop1ObstacleDropsSetup.Setup();
            Dictionary<string, string> guids = Drop1ObstacleDropsSetup.CreatedAssetPaths()
                .ToDictionary(path => path, AssetDatabase.AssetPathToGUID, StringComparer.Ordinal);
            Drop1ObstacleDropsSetup.EnsurePumpkin();
            foreach (KeyValuePair<string, string> entry in guids)
                Assert(!string.IsNullOrWhiteSpace(entry.Value) && entry.Value == AssetDatabase.AssetPathToGUID(entry.Key),
                    $"Drop-1 setup changed or lost the GUID for {entry.Key}.");
            Verify();
        }

        [MenuItem("Trickal Fan Game/Beta/Verify Drop-1 Obstacle Drops")]
        public static void Verify()
        {
            ValidateButter();
            ValidateKeys();
            ObstacleVariantDefinition pumpkin = ValidatePumpkinKind();
            ValidatePumpkinBreaks(pumpkin);
            ValidatePumpkinDrops(pumpkin);
            ValidatePumpkinLayoutAndArt(pumpkin);
            Debug.Log("Drop-1 verification passed: 버터 keeps each special box's main drop chance and scales only the " +
                      "rest (rock and room clear scale whole), the key bundle always leaves one key and the vault, " +
                      "Marie's box and 황금돌 none, and 호박 breaks in one hit or a bomb, stays broken, drops 3% gold, " +
                      "hearts or SP, is placed by 'u' only, and shatters in nine frames aligned with its drawing.");
        }

        [MenuItem("Trickal Fan Game/Beta/Verify Drop-1 With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week23Obstacle5Verification.VerifyWithRegressionsBatch();
            Week18Obstacle1Verification.Verify();
            Battery1PowerBatteryVerification.Verify();
            Honey0BeehiveVerification.Verify();
            Codex1ObstacleCodexVerification.Verify();
            FairyKingdomArtworkVerification.Verify();
            Debug.Log("Drop-1 regression verification passed.");
        }

        private static void ValidateButter()
        {
            var expected = new (string path, string main, float mainChance, float butterTotal)[]
            {
                (Week20Obstacle4Setup.MarieDropTablePath, "bomb", 0.6f, 0.831f),
                (Week23Obstacle5Setup.GoldRock.DropTablePath, "gold", 0.5f, 0.641f),
                (Week23Obstacle5Setup.ErpinSnackBox.DropTablePath, "sp", 0.45f, 0.681f),
                (Week23Obstacle5Setup.EshurBreadBox.DropTablePath, "heart", 0.45f, 0.681f),
            };
            foreach ((string path, string main, float mainChance, float butterTotal) in expected)
            {
                ResourceDropTable table = Load(path);
                Assert(table.MainDropId == main, $"{path} must name '{main}' as its main drop.");
                table.SplitChance(1f, null, out float normalMain, out float normalRest);
                table.SplitChance(Butter, null, out float butterMain, out float butterRest);
                Assert(Mathf.Abs(normalMain - mainChance) < 0.0005f && Mathf.Abs(butterMain - mainChance) < 0.0005f &&
                       Mathf.Abs(normalMain + normalRest - table.DropChance) < 0.0005f &&
                       Mathf.Abs(butterRest - normalRest * Butter) < 0.0005f &&
                       Mathf.Abs(butterMain + butterRest - butterTotal) < 0.0015f,
                    $"{path}: 버터 must keep the main {main} at {mainChance:P0} and scale the rest " +
                    $"({normalRest:P1} → {butterRest:P1}, total {butterMain + butterRest:P1}, expected {butterTotal:P1}).");
                Sample(table, Butter, main, out float rate, out float mainRate);
                Assert(Mathf.Abs(rate - butterTotal) <= 0.02f && Mathf.Abs(mainRate - mainChance) <= 0.02f,
                    $"{path}: 버터 rolls dropped {rate:P1} with {mainRate:P1} {main}; expected {butterTotal:P1} and " +
                    $"{mainChance:P0}.");
            }

            foreach ((string path, float baseChance) in new[]
                     {
                         (Week18Obstacle1Setup.DropTablePath, Week18Obstacle1Setup.DropChance),
                         (Week17Resource3Setup.RoomClearDropTablePath, Week17Resource3Setup.RoomClearDropChance),
                         (Drop1ObstacleDropsSetup.PumpkinDropTablePath, Drop1ObstacleDropsSetup.PumpkinDropChance),
                     })
            {
                ResourceDropTable table = Load(path);
                table.SplitChance(Butter, null, out float main, out float rest);
                float scaled = Mathf.Min(1f, baseChance * Butter);
                Assert(!table.HasMainDrop && main == 0f && Mathf.Abs(rest - scaled) < 0.0005f,
                    $"{path} has no main drop, so 버터 must scale its whole chance to {scaled:P1}.");
                Sample(table, Butter, null, out float rate, out _);
                Assert(Mathf.Abs(rate - scaled) <= Mathf.Max(0.01f, scaled * 0.15f),
                    $"{path}: 버터 rolls dropped {rate:P1}; expected {scaled:P1}.");
            }

            // The 100% cap: a table whose rest would pass 100% stops there.
            ResourceDropTable capped = ScriptableObject.CreateInstance<ResourceDropTable>();
            try
            {
                capped.Configure(0.9f, new[]
                {
                    new ResourceDropEntry("bomb", null, 6), new ResourceDropEntry("heart", null, 3),
                }, "bomb");
                capped.SplitChance(Butter, null, out float main, out float rest);
                Assert(Mathf.Abs(main - 0.6f) < 0.0005f && Mathf.Abs(main + rest - 1f) < 0.0005f,
                    "A 90% table with a 60% main drop would rise to 105% under 버터; it must stop at 100%.");
                capped.SplitChance(3f, null, out main, out rest);
                Assert(Mathf.Abs(main + rest - 1f) < 0.0005f && Mathf.Abs(main - 0.6f) < 0.0005f,
                    "The rest under a large currency chance stops at 100%.");
            }
            finally
            {
                Object.DestroyImmediate(capped);
            }
        }

        private static void ValidateKeys()
        {
            ResourceDropTable bundle = Load(Week23Obstacle5Setup.MayoKeyBundle.DropTablePath);
            Assert(Mathf.Approximately(bundle.DropChance, 1f) && bundle.Entries.Count == 1 &&
                   bundle.Entries[0].DropId == "key" &&
                   bundle.Entries[0].Prefab.GetComponent<RunResourcePickup>().ResourceType == RunResourceType.Key,
                "Mayo's key bundle must always drop exactly one key.");
            foreach (string path in new[]
                     {
                         Week23Obstacle5Setup.SistVault.DropTablePath, Week20Obstacle4Setup.MarieDropTablePath,
                         Week23Obstacle5Setup.GoldRock.DropTablePath,
                     })
                Assert(Load(path).Entries.All(entry => entry.DropId != "key"), $"{path} must not drop keys (Drop-1).");
        }

        private static ObstacleVariantDefinition ValidatePumpkinKind()
        {
            ObstacleVariantDefinition pumpkin = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                Drop1ObstacleDropsSetup.PumpkinVariantPath);
            Assert(pumpkin != null && pumpkin.TryValidate(out _), "The pumpkin kind is missing or invalid. Run Drop-1 setup.");
            Assert(pumpkin.VariantId == Drop1ObstacleDropsSetup.PumpkinVariantId && pumpkin.RequiredHits == 1 &&
                   pumpkin.BreakRule == ObstacleBreakRule.Hits && pumpkin.DropCount == 1,
                "호박 must break after one counted hit and leave at most one pickup.");
            Assert(pumpkin.ExplosionChance == 0f && pumpkin.EnemyChance == 0f && pumpkin.EnemiesPerHit == 0 &&
                   pumpkin.RareItemChance == 0f && pumpkin.FeaturedArtifactChance == 0f,
                "호박 must not explode, release enemies or roll items.");
            ResourceDropTable table = Load(Drop1ObstacleDropsSetup.PumpkinDropTablePath);
            Assert(pumpkin.DropTable == table && Mathf.Approximately(table.DropChance, Drop1ObstacleDropsSetup.PumpkinDropChance) &&
                   table.Entries.Select(entry => (entry.DropId, entry.Weight))
                       .SequenceEqual(Drop1ObstacleDropsSetup.PumpkinDropWeights) &&
                   table.Entries.All(entry => IsGoldHeartOrSp(entry.Prefab)),
                "호박 must drop gold, hearts or SP at 3% and nothing else (no key, battery, bomb or secret pit).");
            ObstacleVariantTable seeded = AssetDatabase.LoadAssetAtPath<ObstacleVariantTable>(
                Week20Obstacle4Setup.FairyKingdomVariantTablePath);
            Assert(seeded != null && seeded.Entries.All(entry => entry.Variant != pumpkin),
                "호박 is placed by the Layout only, never by the seeded special obstacle table.");
            return pumpkin;
        }

        private static void ValidatePumpkinBreaks(ObstacleVariantDefinition pumpkin)
        {
            GameObject root = new("Drop-1 Pumpkin Verification");
            GameObject progressHolder = new("Drop-1 Pumpkin Progress");
            try
            {
                RunProgress progress = progressHolder.AddComponent<RunProgress>();
                RoomRunState state = new("floor-01-room-02");
                DestructibleObstacle hit = CreatePumpkin(root.transform, pumpkin, Origin, "obstacle-c03-r02");
                hit.Bind(state, 17, root.transform, progress);
                Assert(hit.RegisterPlayerHit() && hit.IsBroken && !hit.gameObject.activeSelf &&
                       state.IsObstacleDestroyed("obstacle-c03-r02"),
                    "One counted hit must break 호박 and record it in the room state.");
                Assert(hit.LastDrops.All(drop => IsGoldHeartOrSp(drop)), "A broken 호박 leaves only gold, hearts or SP.");

                DestructibleObstacle rebuilt = CreatePumpkin(root.transform, pumpkin, Origin + Vector2.right * 3f, "obstacle-c03-r02");
                rebuilt.Bind(state, 17, root.transform, progress);
                Assert(rebuilt.IsBroken && !rebuilt.gameObject.activeSelf && rebuilt.LastDrops.Count == 0 &&
                       !rebuilt.RegisterPlayerHit(),
                    "A rebuilt room must keep 호박 broken without dropping again.");

                DestructibleObstacle bombed = CreatePumpkin(root.transform, pumpkin, Origin + Vector2.up * 3f, "obstacle-c05-r02");
                bombed.Bind(state, 17, root.transform, progress);
                Assert(bombed.TryDestroyByBomb() && bombed.IsBroken, "A bomb must break 호박.");

                Collider2D collider = CreatePumpkin(root.transform, pumpkin, Origin + Vector2.down * 3f, "obstacle-c07-r02")
                    .GetComponent<Collider2D>();
                Assert(collider != null && !collider.isTrigger && RoomMovementClass.IsLowObstacle(collider),
                    "호박 must block walking like a rock (a low obstacle a flying player passes).");

                // The drawing sits 0.13 lower on its shadow (user review 170); the collider and a rock stay on the cell.
                DestructibleObstacle drawn = CreatePumpkin(root.transform, pumpkin, Origin + Vector2.left * 3f, "obstacle-c09-r02");
                FairyKingdomArtworkView drawnView = drawn.GetComponent<FairyKingdomArtworkView>();
                drawnView.Refresh();
                Assert(drawnView.Visual.transform != drawn.transform &&
                       Mathf.Abs(drawnView.Visual.transform.position.y - drawn.transform.position.y -
                                 FairyKingdomArtworkView.PumpkinOffsetY) < 0.001f &&
                       Mathf.Abs(drawnView.Visual.transform.position.x - drawn.transform.position.x) < 0.001f,
                    "호박's drawing must sit PumpkinOffsetY below its cell.");
                Assert(FairyKingdomArtworkView.ArtworkOffsetY("obstacle-rock") == 0f,
                    "Only 호박 moves its drawing off the cell.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(progressHolder);
                Physics2D.SyncTransforms();
            }
        }

        private static void ValidatePumpkinDrops(ObstacleVariantDefinition pumpkin)
        {
            GameObject root = new("Drop-1 Pumpkin Drops");
            try
            {
                DestructibleObstacle probe = CreatePumpkin(root.transform, pumpkin, Origin, "obstacle-c01-r01");
                int drops = 0;
                for (int seed = 0; seed < SeedCount * 2; seed++)
                {
                    probe.Bind(new RoomRunState("floor-01-room-02"), seed, root.transform, null);
                    List<ResourceDropEntry> rolled = probe.RollDrops();
                    Assert(rolled.Count <= 1 && rolled.All(entry => IsGoldHeartOrSp(entry.Prefab)),
                        $"Seed {seed}: 호박 must leave at most one gold, heart or SP pickup.");
                    drops += rolled.Count;
                }

                float rate = drops / (float)(SeedCount * 2);
                Assert(Mathf.Abs(rate - Drop1ObstacleDropsSetup.PumpkinDropChance) <= 0.006f,
                    $"호박 dropped {rate:P2} of the time; expected {Drop1ObstacleDropsSetup.PumpkinDropChance:P0}.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidatePumpkinLayoutAndArt(ObstacleVariantDefinition pumpkin)
        {
            Assert(RoomLayoutFormat.Symbols.TryGetValue(Drop1ObstacleDropsSetup.PumpkinLayoutSymbol,
                       out RoomLayoutSymbol symbol) &&
                   symbol.Kind == RoomLayoutCellKind.FixedObstacle &&
                   symbol.VariantId == Drop1ObstacleDropsSetup.PumpkinVariantId,
                "Layout symbol 'u' must place 호박 as a fixed kind.");
            Assert(RoomLayoutImporter.LoadVariant(Drop1ObstacleDropsSetup.PumpkinVariantId) == pumpkin,
                "The importer must load the pumpkin kind.");

            FairyKingdomArtworkCatalog catalog = AssetDatabase.LoadAssetAtPath<FairyKingdomArtworkCatalog>(
                FairyKingdomArtworkSetup.CatalogPath);
            foreach (string id in PumpkinBreakEffect.FrameIds.Prepend(PumpkinBreakEffect.IntactArtworkId))
            {
                Assert(catalog != null && catalog.Entries.Any(entry => entry.id == id && entry.sprite != null),
                    $"The artwork catalog must hold {id}.");
                Assert(AssetDatabase.LoadAssetAtPath<GameObject>($"{FairyKingdomArtworkSetup.DisplayRoot}/{id}.prefab") != null,
                    $"{id} needs its display Prefab.");
            }

            Assert(GroundShadowProfiles.TryGet(PumpkinBreakEffect.IntactArtworkId, out _),
                "호박 needs a ground shadow profile.");
            Assert(CodexObstacleCatalog.TextOf(Drop1ObstacleDropsSetup.PumpkinVariantId)?.Name ==
                   Drop1ObstacleDropsSetup.PumpkinDisplayName &&
                   CodexObstacleCatalog.OrderOf(Drop1ObstacleDropsSetup.PumpkinVariantId) ==
                   CodexObstacleCatalog.OrderOf(DestructibleObstacle.TreeVariantId) + 1,
                "The codex lists 호박 right after the rock and the tree.");

            // The break frames share the intact canvas: each is drawn at the intact pumpkin's scale and centre.
            float width = FairyKingdomArtworkView.PumpkinWidthScale;
            Sprite intact = catalog.Fit(PumpkinBreakEffect.IntactArtworkId, width);
            Assert(intact != null && Mathf.Abs(intact.bounds.size.x - width) < 0.001f, "The intact pumpkin must fit its width.");
            Rect canvas = catalog.Entries.First(entry => entry.id == PumpkinBreakEffect.IntactArtworkId).sprite.rect;
            Rect visible = catalog.Entries.First(entry => entry.id == PumpkinBreakEffect.IntactArtworkId).visibleRect;
            float[] starts = { 0f, 0.06f, 0.11f, 0.16f, 0.21f, 0.27f, 0.32f, 0.37f, 0.43f };
            Assert(PumpkinBreakEffect.FrameIds.Length == starts.Length &&
                   Mathf.Approximately(PumpkinBreakEffect.FadeStartsAt, 1f), "Expected nine frames and a 0.5s hold.");
            for (int index = 0; index < starts.Length; index++)
            {
                Assert(PumpkinBreakEffect.FrameAt(starts[index]) == index &&
                       PumpkinBreakEffect.FrameIds[index] == $"obstacle-pumpkin-break-{index + 1:00}",
                    $"Unexpected pumpkin frame {index + 1} or timing.");
                Sprite frame = PumpkinBreakEffect.Frame(index, width);
                Assert(frame != null && Mathf.Abs(frame.pixelsPerUnit - intact.pixelsPerUnit) < 0.01f &&
                       Mathf.Abs(frame.pivot.x - (visible.center.x - canvas.x)) < 0.5f &&
                       Mathf.Abs(frame.pivot.y - (visible.center.y - canvas.y)) < 0.5f,
                    $"Break frame {index + 1} must share the intact pumpkin's scale and centre.");
            }

            Assert(PumpkinBreakEffect.FrameAt(0f) == 0 && PumpkinBreakEffect.FrameAt(0.06f) == 1 &&
                   PumpkinBreakEffect.FrameAt(PumpkinBreakEffect.FadeStartsAt) == PumpkinBreakEffect.FrameIds.Length - 1 &&
                   Mathf.Approximately(PumpkinBreakEffect.AlphaAt(PumpkinBreakEffect.FadeStartsAt), 1f) &&
                   PumpkinBreakEffect.AlphaAt(PumpkinBreakEffect.Duration) == 0f,
                "The break plays its nine frames, holds the pieces, then fades out.");

            GameObject source = new("Drop-1 Pumpkin Source");
            try
            {
                source.transform.position = Origin;
                SpriteRenderer renderer = source.AddComponent<SpriteRenderer>();
                renderer.sprite = intact;
                renderer.sortingOrder = 7;
                PumpkinBreakEffect effect = PumpkinBreakEffect.Create(renderer, width);
                Assert(effect != null && effect.Visual.sprite != null && effect.Visual.sortingOrder == 7 &&
                       ((Vector2)effect.transform.position - Origin).sqrMagnitude < 0.0001f &&
                       effect.GetComponentInChildren<Collider2D>() == null,
                    "The break effect must stand where the pumpkin stood, keep its sorting and carry no collider.");
                Object.DestroyImmediate(effect.gameObject);
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        private static void Sample(ResourceDropTable table, float currencyScale, string main, out float rate,
            out float mainRate)
        {
            int drops = 0;
            int mains = 0;
            for (int seed = 0; seed < SeedCount * 2; seed++)
            {
                if (!table.TryRoll(DestructibleObstacle.DeriveDropSeed(seed, "obstacle-01"), null, currencyScale,
                        out ResourceDropEntry entry))
                    continue;
                drops++;
                if (entry.DropId == main) mains++;
            }

            rate = drops / (float)(SeedCount * 2);
            mainRate = mains / (float)(SeedCount * 2);
        }

        private static bool IsGoldHeartOrSp(GameObject prefab) =>
            prefab != null && (prefab.GetComponent<HealthPickup>() != null || prefab.GetComponent<SPPickup>() != null ||
                               (prefab.TryGetComponent(out RunResourcePickup resource) &&
                                resource.ResourceType == RunResourceType.Gold));

        private static DestructibleObstacle CreatePumpkin(Transform parent, ObstacleVariantDefinition variant,
            Vector2 position, string obstacleId)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week18Obstacle1Setup.PrefabPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.position = position;
            DestructibleObstacle obstacle = instance.GetComponent<DestructibleObstacle>();
            obstacle.ConfigureObstacleId(obstacleId);
            obstacle.ConfigureFixedVariant(variant);
            return obstacle;
        }

        private static ResourceDropTable Load(string path)
        {
            ResourceDropTable table = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(path);
            Assert(table != null && table.TryValidate(out _), $"{path} is missing or invalid. Run Drop-1 setup.");
            return table;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
