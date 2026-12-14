using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;

namespace TrickalFanGame.Editor
{
    public static class Dynamite0MariDynamiteVerification
    {
        [MenuItem("Trickal Fan Game/Dynamite-0/Setup and Verify Mari Dynamite")]
        public static void SetupAndVerifyBatch()
        {
            Dynamite0MariDynamiteSetup.Setup();
            string path = Week23Artifact2Setup.ItemPath(Dynamite0MariDynamiteSetup.ItemId);
            string guid = AssetDatabase.AssetPathToGUID(path);
            Dynamite0MariDynamiteSetup.Setup();
            Assert(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(path),
                "Running Dynamite-0 setup twice must keep the same artifact asset and GUID.");
            Verify();
        }

        // The dynamite changes the shared bomb, its floor and HUD artwork, the reward pools and the artwork count.
        [MenuItem("Trickal Fan Game/Dynamite-0/Verify Mari Dynamite With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Pool0ItemPoolVerification.Verify();
            UserArtworkVerification.Verify();
            Week20Special2Verification.Verify();
            Week22Flight0Verification.Verify();
            BombBurstVerification.Verify();
            FairyKingdomArtworkVerification.Verify();
            Week27Ux1Verification.Verify();
            Debug.Log("Dynamite-0 Mari dynamite verification with regressions passed.");
        }

        [MenuItem("Trickal Fan Game/Dynamite-0/Verify Mari Dynamite")]
        public static void Verify()
        {
            ItemDefinition item = VerifyAsset();
            VerifyRewardPool(item);
            VerifyDynamiteBomb(item);
            VerifyRadiusWarning();
            Debug.Log("Dynamite-0 verification passed: 마리의 다이너마이트 (Rare, one stack, treasure pool) turns held, " +
                      "dropped and placed bombs into dynamite with 60 damage in 2.2m (1.375x the bomb) and three 10-damage sparks.");
        }

        private static ItemDefinition VerifyAsset()
        {
            ItemDefinition item = LoadItem(Dynamite0MariDynamiteSetup.ItemId);
            Assert(item.Kind == ItemKind.Artifact && item.IsActive && item.Rarity == ItemRarity.Rare &&
                   item.MaxStacks == 1 && item.DisplayName == "마리의 다이너마이트",
                "마리의 다이너마이트 must be an active Rare artifact with one stack.");
            Assert(item.Effects.Count == 1, "마리의 다이너마이트 must have exactly one effect.");
            ItemEffectEntry effect = item.Effects[0];
            Assert((int)ItemEffectType.MariDynamite == 90 && effect.EffectType == ItemEffectType.MariDynamite &&
                   Near(effect.Magnitude, 60f) && Near(effect.Radius, Dynamite0MariDynamiteSetup.ExplosionRadius) && Near(Dynamite0MariDynamiteSetup.ExplosionRadius, 2.2f) && effect.IntegerAmount == 3 &&
                   Near(effect.SecondaryMagnitude, 10f),
                "마리의 다이너마이트 must use effect 90 with 60 damage, radius 2.2, three sparks of 10 damage.");
            Assert(ArtifactEffectDescription.Build(item) == Dynamite0MariDynamiteSetup.Spec.Description,
                "마리의 다이너마이트 description drifted: " + ArtifactEffectDescription.Build(item));
            Assert(UserArtwork.Load(PlayerDynamite.ArtworkKey) != null,
                "마리의 다이너마이트 needs its supplied artwork in Resources/UserArtwork.");
            Assert(FairyKingdomArtworkView.FitDynamite(0.8f) != null,
                "The dynamite floor sprite must be built from the supplied artwork.");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(item.DisplayName + ArtifactEffectDescription.Build(item)),
                "The Frontend font must hold every glyph of the dynamite name and description.");
            return item;
        }

        private static void VerifyRewardPool(ItemDefinition item)
        {
            Assert(item.PoolSources == ItemPoolSource.Treasure && !ShopStockBuilder.IsMoneyItem(item),
                "마리의 다이너마이트 must be a build artifact drawn first by treasure rooms.");
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Assert(LoadAssembler().SelectionRewardPool.Contains(item),
                "마리의 다이너마이트 must be in the Game Scene selection reward pool.");
        }

        // Dynamite-1: the red dashed circle every lit bomb shows (Play only on the bomb itself, so it is checked here).
        private static void VerifyRadiusWarning()
        {
            const float fuse = PlacedBomb.DefaultFuseDuration;
            DashedRadiusIndicator indicator = DashedRadiusIndicator.Create(Vector2.zero, 2.75f, null, 5f, fuse);
            try
            {
                MeshFilter filter = indicator.GetComponent<MeshFilter>();
                Bounds bounds = filter.sharedMesh.bounds;
                Assert(indicator.DashCount == DashedRadiusIndicator.DashCountFor(2.75f) && indicator.DashCount >= 40 &&
                       Mathf.Abs(bounds.extents.x - 2.75f) < 0.01f && Mathf.Abs(bounds.extents.y - 2.75f) < 0.01f &&
                       indicator.Renderer.sortingOrder == DashedRadiusIndicator.SortingOrder &&
                       DashedRadiusIndicator.SortingOrder > Week22Terrain0Setup.PitSortingOrder + 1 &&
                       DashedRadiusIndicator.SortingOrder > DamageAuraField.SortingOrder &&
                       DashedRadiusIndicator.SortingOrder < 0 &&
                       indicator.Renderer.sharedMaterial != null,
                    "The warning circle must be a floor-level ring of dashes whose outer edge is the damage radius.");
                Assert(DashedRadiusIndicator.WarningRed.r > 0.9f && DashedRadiusIndicator.WarningRed.g < 0.2f,
                    "The warning circle must be red.");
                float[] alphas = Enumerable.Range(0, 60)
                    .Select(step => DashedRadiusIndicator.AlphaAt(step * fuse / 60f, fuse)).ToArray();
                Assert(alphas.All(alpha => alpha >= DashedRadiusIndicator.MinimumAlpha - 0.001f && alpha <= 1.001f) &&
                       alphas.Max() - alphas.Min() > 0.5f &&
                       alphas.Zip(alphas.Skip(1), (a, b) => Mathf.Abs(b - a) > 0.2f).Count(change => change) >= 4,
                    "The warning circle must blink (never fully vanishing) several times during the fuse.");
                indicator.RenderAt(5f);
                Assert(Near(indicator.Alpha, DashedRadiusIndicator.AlphaAt(0f, fuse)),
                    "Rendering must apply the blink alpha for the current time.");
            }
            finally
            {
                indicator.Remove();
            }
        }

        private static void VerifyDynamiteBomb(ItemDefinition item)
        {
            GameObject root = new("Dynamite-0 verification");
            GameObject pickupObject = null;
            GameObject hudObject = null;
            try
            {
                RunProgress progress = root.AddComponent<RunProgress>();
                GameObject player = CreatePlayer(root.transform, Vector2.zero);
                Health playerHealth = player.GetComponent<Health>();
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerBombController controller = player.AddComponent<PlayerBombController>();
                PlacedBomb prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    Week20Special2Setup.PlacedBombPrefabPath).GetComponent<PlacedBomb>();
                controller.Configure(progress, prefab);
                Health near = CreateEnemy(root.transform, new Vector2(1.9f, 0f), 100f);
                Health far = CreateEnemy(root.transform, new Vector2(8f, 0f), 100f);
                Physics2D.SyncTransforms();

                // Bombs held before the dynamite become dynamite too; the count does not change.
                Assert(progress.TryAddResource(RunResourceType.Bomb, 2) == 2 && !PlayerDynamite.IsHeld,
                    "The player must start with two ordinary bombs.");
                Assert(inventory.TryAcquire(item) && PlayerDynamite.IsHeld &&
                       progress.GetResourceCount(RunResourceType.Bomb) == 2,
                    "Acquiring 마리의 다이너마이트 must turn the held bombs into dynamite without changing the count.");
                // Stack-0: rewards stop offering it at its one-stack effect cap; one acquired anyway changes nothing.
                Assert(!ArtifactRewardSelector.IsEligible(item, inventory) && inventory.TryAcquire(item) &&
                       inventory.GetStackCount(item.ItemId) == 2 && PlayerDynamite.IsHeld &&
                       progress.GetResourceCount(RunResourceType.Bomb) == 2,
                    "마리의 다이너마이트 must stop growing at one stack.");

                // The floor drop and HUD cell show the dynamite.
                GameObject pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week17Resource1Setup.BombPrefabPath);
                pickupObject = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab);
                FairyKingdomArtworkView pickupView = pickupObject.GetComponent<FairyKingdomArtworkView>();
                Assert(pickupView != null, "The bomb pickup Prefab must use FairyKingdomArtworkView.");
                pickupView.Refresh();
                Assert(pickupView.Visual.sprite != null &&
                       pickupView.Visual.sprite.name == PlayerDynamite.PickupArtworkId,
                    "A bomb on the floor must show the dynamite while it is held.");
                hudObject = new GameObject("Dynamite HUD", typeof(RectTransform), typeof(GameResourceHudView));
                Image[] icons = GameResourceHudView.DisplayOrder
                    .Select(type => new GameObject(type + " icon", typeof(RectTransform), typeof(Image))
                        .GetComponent<Image>()).ToArray();
                foreach (Image icon in icons) icon.transform.SetParent(hudObject.transform, false);
                Sprite bombIcon = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f);
                int bombIndex = Array.IndexOf(GameResourceHudView.DisplayOrder, RunResourceType.Bomb);
                icons[bombIndex].sprite = bombIcon;
                GameResourceHudView hud = hudObject.GetComponent<GameResourceHudView>();
                hud.Configure(progress, icons, Array.Empty<TMP_Text>());
                hud.RefreshBombArtwork();
                Assert(hud.ShowsDynamite && icons[bombIndex].sprite == UserArtwork.Load(PlayerDynamite.ArtworkKey),
                    "The HUD bomb cell must show the dynamite while it is held.");

                Assert(controller.TryPlaceBomb(10f), "A player holding the dynamite must place it.");
                PlacedBomb dynamite = controller.PendingBomb;
                Assert(dynamite != null && dynamite.IsDynamite && Near(dynamite.EnemyDamage, 60f) &&
                       Near(dynamite.ExplosionRadius, Dynamite0MariDynamiteSetup.ExplosionRadius) && dynamite.SparkCount == 3 &&
                       Near(dynamite.SparkDamage, 10f) && Near(dynamite.SelfDamage, prefab.SelfDamage) &&
                       Near(dynamite.ExplodeAt, 10f + prefab.FuseDuration) &&
                       progress.GetResourceCount(RunResourceType.Bomb) == 1,
                    "A placed dynamite must deal 60 in 2.2m, keep the bomb fuse and self damage and spend one bomb.");
                FairyKingdomArtworkView placedView = dynamite.GetComponent<FairyKingdomArtworkView>();
                if (placedView != null)
                {
                    placedView.Refresh();
                    Assert(placedView.Visual.sprite != null &&
                           placedView.Visual.sprite.name == PlayerDynamite.PickupArtworkId,
                        "An armed dynamite must show the dynamite drawing.");
                }

                float playerBefore = playerHealth.CurrentHealth;
                Assert(dynamite.Tick(10f + prefab.FuseDuration) && dynamite.HasExploded,
                    "The dynamite must explode at the end of the bomb fuse.");
                Assert(Near(near.CurrentHealth, 40f) && Near(far.CurrentHealth, 100f),
                    "The dynamite must deal 60 at 1.9m (outside the 1.6m bomb) and miss a target outside its reach.");
                Assert(Near(playerHealth.CurrentHealth, playerBefore - prefab.SelfDamage),
                    "The dynamite keeps the bomb's self damage once; its sparks never hurt the player.");

                Assert(dynamite.ThrownSparks.Count == 3, "The dynamite must throw three sparks.");
                Vector2 center = dynamite.transform.position;
                Vector2[] landings = dynamite.ThrownSparks.Select(spark => spark.Landing).ToArray();
                Assert(landings.All(landing => Near(Vector2.Distance(center, landing),
                           Dynamite0MariDynamiteSetup.ExplosionRadius * DynamiteSpark.LandingDistanceRatio)) &&
                       landings.Select(landing => Mathf.Round(Vector2.SignedAngle(Vector2.right, landing - center)))
                           .Distinct().Count() == 3,
                    "The sparks must land in three directions near the edge of the dynamite circle.");

                Health sparkTarget = CreateEnemy(root.transform, landings[0], 100f);
                Physics2D.SyncTransforms();
                float healthBeforeSparks = playerHealth.CurrentHealth;
                // Dynamite-1: each spark lands, waits over a dashed warning circle and explodes after the previous one.
                DynamiteSpark[] sparks = dynamite.ThrownSparks.ToArray();
                for (int index = 0; index < sparks.Length; index++)
                {
                    DynamiteSpark spark = sparks[index];
                    Assert(spark.Warning != null && Near(spark.Warning.Radius, DynamiteSpark.ExplosionRadius) &&
                           Near(spark.Warning.transform.position.x, spark.Landing.x) &&
                           Near(spark.Warning.transform.position.y, spark.Landing.y),
                        "A spark must mark its landing spot with a dashed circle of its explosion radius.");
                    Assert(Near(spark.ExplodeAt - spark.StartTime, DynamiteSpark.FlightDuration +
                               DynamiteSpark.LandedDelay + index * DynamiteSpark.FlightStagger),
                        "Sparks must explode after their flight and landed delay, one after another.");
                    Assert(!spark.Tick(spark.LandAt) && !spark.HasExploded &&
                           Near(spark.transform.position.x, spark.Landing.x) &&
                           Near(spark.transform.position.y, spark.Landing.y) &&
                           Near(sparkTarget.CurrentHealth, 100f),
                        "A spark must wait on the ground after landing instead of exploding at once.");
                }

                foreach (DynamiteSpark spark in sparks)
                    Assert(spark.Tick(spark.ExplodeAt), "A spark must explode when its delay ends.");
                Assert(!Object.FindObjectsByType<DashedRadiusIndicator>(FindObjectsSortMode.None).Any(),
                    "Exploded sparks must remove their warning circles.");
                Assert(Near(sparkTarget.CurrentHealth, 90f) && Near(far.CurrentHealth, 100f) &&
                       Near(playerHealth.CurrentHealth, healthBeforeSparks),
                    "A spark must deal 10 where it lands, miss distant enemies and spare the player.");

                Object.DestroyImmediate(player);
                Assert(!PlayerDynamite.IsHeld, "Without the holder no bomb is dynamite.");
                hud.RefreshBombArtwork();
                pickupView.Refresh();
                Assert(!hud.ShowsDynamite && icons[bombIndex].sprite == bombIcon &&
                       pickupView.Visual.sprite != null && pickupView.Visual.sprite.name == "pickup-bomb",
                    "The HUD and floor bombs must return to the bomb once the dynamite is gone.");
            }
            finally
            {
                foreach (DashedRadiusIndicator indicator in
                         Object.FindObjectsByType<DashedRadiusIndicator>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(indicator.gameObject);
                foreach (DynamiteSpark spark in Object.FindObjectsByType<DynamiteSpark>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(spark.gameObject);
                foreach (PlacedBomb bomb in Object.FindObjectsByType<PlacedBomb>(FindObjectsSortMode.None))
                    Object.DestroyImmediate(bomb.gameObject);
                if (pickupObject != null) Object.DestroyImmediate(pickupObject);
                if (hudObject != null) Object.DestroyImmediate(hudObject);
                Object.DestroyImmediate(root);
            }
        }
    }
}
