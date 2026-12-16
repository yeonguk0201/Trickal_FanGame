using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Battery-1 (plan 33 §3.3): the 권능 battery adds one charge, base gauge first and then the 마도공학배터리
    // overcharge, and stays on the floor without a 권능 or at a full gauge. A normal chest holds one 10% of the time
    // without changing its other contents, the basic obstacle drops one 2.4% of the time while its old drops keep 3%,
    // shop decor leaves it out, an elite's drop has it as a candidate (champions do not), the shop sells it, and the
    // development panel drops one.
    public static class Battery1PowerBatteryVerification
    {
        private const int SampleCount = 20000;
        private const float Tolerance = 0.006f;

        public static void SetupAndVerifyBatch()
        {
            Battery1PowerBatterySetup.Setup();
            Battery1PowerBatterySetup.Setup();
            Verify();
        }

        // Every older verifier whose assets or expectations Battery-1 touched: the 권능 slot (Charge-0, Battery-0),
        // the obstacle and shop decor tables, the kill drops, the chest contents and spawning, and the shop catalog.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Battery0MagitechBatteryVerification.Verify);
            Regression(Charge0PowerChargeVerification.Verify);
            Regression(Week18Obstacle1Verification.Verify);
            Regression(ShopDecorVerification.Verify);
            Regression(Drop0DropRateVerification.Verify);
            Regression(Week27Variant0Verification.Verify);
            Regression(Week22Chest1Verification.Verify);
            Regression(Week22Chest2Verification.Verify);
            Regression(Balance1ChestRewardVerification.Verify);
            Regression(Drop1KeyFreeFloorVerification.Verify);
            Regression(Week20Special4Verification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Battery-1 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Power/Verify Battery-1 Power Battery Drops")]
        public static void Verify()
        {
            PowerBatteryPickup prefab = ValidatePrefab();
            ValidatePickupRules(prefab);
            ValidateObstacleDrops(prefab);
            ValidateKillDrops(prefab);
            ValidateChests(prefab);
            ValidateShop(prefab);
            Assert(TrickalFanGame.Run.DevelopmentGamePanel.PowerBatteryPrefabPath == Battery1PowerBatterySetup.PrefabPath,
                "The development panel must drop the Battery-1 battery Prefab.");
            Debug.Log("Battery-1 verification passed: the 권능 battery adds one charge (base gauge first, then the " +
                      "overcharge), stays on the floor without a 권능 or at a full gauge, drops from normal chests " +
                      $"{Battery1PowerBatterySetup.NormalChestChance:P0}, basic obstacles " +
                      $"{Battery1PowerBatterySetup.ObstacleBatteryChance:P1} and elite kills, and sells in shops for " +
                      $"{Battery1PowerBatterySetup.ShopPrice} gold.");
        }

        private static PowerBatteryPickup ValidatePrefab()
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(Battery1PowerBatterySetup.PrefabPath);
            PowerBatteryPickup pickup = root != null ? root.GetComponent<PowerBatteryPickup>() : null;
            Assert(pickup != null, $"Run Battery-1 setup first: {Battery1PowerBatterySetup.PrefabPath} is missing.");
            Assert(pickup.ChargeAmount == 1, "One battery must add exactly one charge.");
            Assert(root.layer == LayerMask.NameToLayer(HealthPickup.LayerName) &&
                   root.GetComponent<Rigidbody2D>()?.bodyType == RigidbodyType2D.Dynamic &&
                   root.GetComponent<Rigidbody2D>().gravityScale == 0f &&
                   root.GetComponent<CircleCollider2D>() is { isTrigger: false },
                "The battery must be a pushable Pickup-layer body like the heart.");
            Sprite artwork = AssetDatabase.LoadAssetAtPath<Sprite>(Battery1PowerBatterySetup.SpritePath);
            Assert(artwork != null && root.GetComponent<SpriteRenderer>()?.sprite == artwork &&
                   UserArtwork.Load(PowerBatteryPickup.ArtworkKey) != null,
                "The battery Prefab must show the power-battery artwork, also loadable as user artwork.");
            Assert(PowerBatteryPickup.DropId == "battery", "The battery drop ID is a stable key.");
            return pickup;
        }

        private static void ValidatePickupRules(PowerBatteryPickup prefab)
        {
            ItemDefinition magitech = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                $"Assets/Items/{Battery0MagitechBatterySetup.ItemId}.asset");
            ItemDefinition blanket = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                $"Assets/Items/{Week27Power1Setup.SecurityBlanketId}.asset");
            ActivePowerPickup powerPrefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(
                Week27Power1Setup.PickupPrefabPath);
            Assert(magitech != null && blanket != null && powerPrefab != null,
                "Battery-1 needs 마도공학배터리, 애착 담요 and the 권능 pickup Prefab.");

            GameObject root = new("Battery-1 Verification");
            try
            {
                RunProgress progress = new GameObject("Progress", typeof(RunProgress)).GetComponent<RunProgress>();
                progress.transform.SetParent(root.transform);
                GameObject player = new("Player", typeof(Rigidbody2D), typeof(Health), typeof(PlayerSP),
                    typeof(PlayerStats), typeof(PlayerInventory));
                player.transform.SetParent(root.transform);
                player.GetComponent<Rigidbody2D>().gravityScale = 0f;
                PlayerPowerSlot slot = player.AddComponent<PlayerPowerSlot>();
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                Health health = player.GetComponent<Health>();
                health.EnableHealthUnits();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerStats>(), "Awake");
                InvokeLifecycle(inventory, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerPowerEffects>(), "Awake");
                slot.Configure(progress, powerPrefab);
                InvokeLifecycle(slot, "Awake");

                PowerBatteryPickup Spawn() => Object.Instantiate(prefab, root.transform);

                PowerBatteryPickup idle = Spawn();
                Assert(!idle.CanCollect(slot) && !idle.Collect(slot) && !idle.IsCollected && idle != null,
                    "Without a 권능 the battery must stay on the floor.");

                ActivePowerPickup power = Object.Instantiate(powerPrefab, root.transform);
                power.Configure(blanket, "battery1-blanket", ActivePowerPickup.NoStoredCharge, false);
                int required = blanket.ActiveChargeRooms;
                Assert(slot.TryCollect(power) && slot.Charge == required && slot.IsAtCapacity,
                    "A new 권능 starts full (Charge-0).");
                Assert(!idle.Collect(slot) && idle != null && slot.Charge == required,
                    "At a full gauge the battery must stay on the floor.");

                slot.EmptyChargeForDevelopment();
                Assert(idle.Collect(slot) && idle.IsCollected && slot.Charge == 1,
                    "A battery must add one charge to an empty gauge and be used up.");
                slot.AddCharge(required - 2);
                PowerBatteryPickup last = Spawn();
                Assert(last.Collect(slot) && slot.Charge == required && slot.Overcharge == 0 && slot.IsAtCapacity,
                    "A battery must fill the last base cell.");
                PowerBatteryPickup spare = Spawn();
                Assert(!spare.Collect(slot) && !spare.IsCollected, "A full base gauge must leave the battery.");

                // With 마도공학배터리 the battery goes on into the red overcharge, base gauge first.
                Assert(inventory.TryAcquire(magitech) && slot.HasOvercharge && slot.Charge == required + 1,
                    "Acquiring 마도공학배터리 adds its own charge into the overcharge.");
                slot.EmptyChargeForDevelopment();
                slot.AddCharge(required - 1);
                Assert(spare.Collect(slot) && slot.Charge == required && slot.Overcharge == 0,
                    "A battery must fill the base gauge before the overcharge.");
                PowerBatteryPickup over = Spawn();
                Assert(over.Collect(slot) && slot.Overcharge == 1, "Past a full base gauge a battery overcharges.");
                slot.AddCharge(slot.ChargeCapacity);
                PowerBatteryPickup capped = Spawn();
                Assert(slot.IsAtCapacity && !capped.Collect(slot) && !capped.IsCollected,
                    "At a full overcharge the battery must stay on the floor.");
                Assert(slot.TryUse() == PowerSlotUseResult.Used && capped.Collect(slot) &&
                       slot.Charge == required + 1,
                    "Once a use makes room, the battery left on the floor can be collected.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateObstacleDrops(PowerBatteryPickup prefab)
        {
            ResourceDropTable table = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(Week18Obstacle1Setup.DropTablePath);
            Assert(table != null && table.TryValidate(out _), "The basic obstacle drop table is missing or invalid.");
            ResourceDropEntry battery = table.Entries.SingleOrDefault(entry => entry.DropId == PowerBatteryPickup.DropId);
            Assert(battery != null && battery.Prefab == prefab.gameObject &&
                   battery.Weight == Battery1PowerBatterySetup.ObstacleBatteryWeight,
                "The basic obstacle table must hold the battery at its Battery-1 weight.");
            int total = table.Entries.Sum(entry => entry.Weight);
            float batteryChance = table.DropChance * battery.Weight / total;
            float otherChance = table.DropChance * (total - battery.Weight) / total;
            Assert(Mathf.Abs(batteryChance - Battery1PowerBatterySetup.ObstacleBatteryChance) < 0.0005f &&
                   Mathf.Abs(otherChance - (table.DropChance - Battery1PowerBatterySetup.ObstacleBatteryChance)) < 0.0005f,
                $"A basic obstacle must drop a battery {Battery1PowerBatterySetup.ObstacleBatteryChance:P2} and its " +
                $"other drops the rest of {table.DropChance:P1}, found {batteryChance:P2} and {otherChance:P2}.");

            int batteries = 0;
            for (int index = 0; index < SampleCount; index++)
                if (table.TryRoll(DestructibleObstacle.DeriveDropSeed(index, "obstacle-01"), out ResourceDropEntry entry) &&
                    entry.DropId == PowerBatteryPickup.DropId)
                    batteries++;
            AssertNear(batteries / (float)SampleCount, batteryChance, "Basic obstacle battery rate");

            foreach (string art in ShopDecorSetup.DropChances.Keys)
            {
                ResourceDropTable decor = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(ShopDecorSetup.DropTablePath(art));
                Assert(decor == null || decor.Entries.All(entry => entry.DropId != PowerBatteryPickup.DropId),
                    $"Shop decor ({art}) must not drop the battery at its high drop chance.");
            }
        }

        private static void ValidateKillDrops(PowerBatteryPickup prefab)
        {
            ResourceDropTable elite = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(
                Week27Variant0Setup.EliteDropTablePath);
            ResourceDropTable champion = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(
                Drop0DropRateSetup.ChampionDropTablePath);
            Assert(elite != null && elite.TryValidate(out _) && elite.Entries.Any(entry =>
                    entry.DropId == PowerBatteryPickup.DropId && entry.Prefab == prefab.gameObject &&
                    entry.Weight == Battery1PowerBatterySetup.EliteBatteryWeight),
                "The elite kill drop must list the battery as a candidate.");
            Assert(champion != null && champion.Entries.All(entry => entry.DropId != PowerBatteryPickup.DropId),
                "The champion kill drop keeps the Drop-0 list without the battery.");
            bool picked = false;
            for (int seed = 1; seed <= 400 && !picked; seed++)
                picked = elite.TryPick(seed, null, out ResourceDropEntry entry) && entry.DropId == PowerBatteryPickup.DropId;
            Assert(picked, "Some elite kill seeds must drop the battery.");
        }

        private static void ValidateChests(PowerBatteryPickup prefab)
        {
            ChestContentTable table = AssetDatabase.LoadAssetAtPath<ChestContentTable>(
                Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            Assert(table.PowerBatteryPrefab == prefab.gameObject &&
                   Mathf.Approximately(table.NormalBatteryChance, Battery1PowerBatterySetup.NormalChestChance) &&
                   table.Consumables.All(entry => entry.DropId != PowerBatteryPickup.DropId),
                "Normal chests must roll the battery apart from the consumable weights.");

            // The battery is the last draw, so a chest without it keeps every other content of its seed.
            ChestContentTable without = Object.Instantiate(table);
            try
            {
                without.ConfigurePowerBattery(null, 0f);
                ChestRewardRates rates = table.RatesFor(3);
                int batteries = 0;
                for (int index = 0; index < SampleCount; index++)
                {
                    int seed = RoomClearRewardSpawner.DeriveChestSeed(index * 104729 + 11);
                    ChestContents contents = table.RollContents(seed, ChestKind.Normal, rates, false);
                    ChestContents plain = without.RollContents(seed, ChestKind.Normal, rates, false);
                    Assert(contents.Consumables.SequenceEqual(plain.Consumables, DropComparer.Instance) &&
                           contents.Spell == plain.Spell && contents.HasArtifact == plain.HasArtifact &&
                           contents.FallbackSpell == plain.FallbackSpell && !plain.HasBattery,
                        $"Chest seed {seed} must keep its other contents with the battery roll.");
                    Assert(table.RollContents(seed, ChestKind.Normal, rates, false).HasBattery == contents.HasBattery,
                        $"Chest seed {seed} must replay its battery.");
                    if (contents.HasBattery)
                    {
                        Assert(contents.Battery == prefab.gameObject, "The chest battery must be the battery Prefab.");
                        batteries++;
                    }

                    if (index % 10 != 0) continue;
                    Assert(!table.RollContents(seed, ChestKind.Golden, rates, false).HasBattery &&
                           !table.RollContents(seed, ChestKind.Diamond, rates, false).HasBattery,
                        "Only normal chests hold the battery.");
                }

                AssertNear(batteries / (float)SampleCount, Battery1PowerBatterySetup.NormalChestChance,
                    "Normal chest battery rate");
            }
            finally
            {
                Object.DestroyImmediate(without);
            }
        }

        private static void ValidateShop(PowerBatteryPickup prefab)
        {
            ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(Week20Special4Setup.CatalogPath);
            Assert(catalog != null && catalog.TryValidate(out _), "The shop catalog is missing or invalid.");
            ShopConsumable battery = catalog.Consumables.SingleOrDefault(entry =>
                entry.ConsumableId == PowerBatteryPickup.DropId);
            Assert(battery != null && battery.PickupPrefab == prefab.gameObject &&
                   battery.Price == Battery1PowerBatterySetup.ShopPrice &&
                   battery.DisplayName == Battery1PowerBatterySetup.ShopDisplayName,
                "The shop must sell the battery as a consumable at its Battery-1 price.");
            Assert(ShopView.DescribeConsumable(PowerBatteryPickup.DropId).Contains("권능"),
                "The shop must describe what the battery does.");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(Battery1PowerBatterySetup.ShopText),
                "The Frontend font is missing the battery shop glyphs.");

            List<ItemDefinition> pool = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Items" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(item => item != null && item.IsValid && item.IsActive && item.Kind == ItemKind.Artifact)
                .Take(12).ToList();
            bool sold = false;
            for (int seed = 1; seed <= 64 && !sold; seed++)
                sold = ShopStockBuilder.Build("floor-01-room-09", seed, catalog, pool, null).Offers.Any(offer =>
                    offer.Kind == ShopOfferKind.Consumable && offer.Consumable == battery);
            Assert(sold, "Some shop stocks must offer the battery.");
        }

        private sealed class DropComparer : IEqualityComparer<ResourceDropEntry>
        {
            public static readonly DropComparer Instance = new();
            public bool Equals(ResourceDropEntry x, ResourceDropEntry y) =>
                x?.DropId == y?.DropId && x?.Prefab == y?.Prefab;
            public int GetHashCode(ResourceDropEntry entry) => entry?.DropId?.GetHashCode() ?? 0;
        }

        private static void AssertNear(float actual, float expected, string label) =>
            Assert(Mathf.Abs(actual - expected) <= Tolerance,
                $"{label} {actual:P2} must stay near {expected:P2}.");

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
