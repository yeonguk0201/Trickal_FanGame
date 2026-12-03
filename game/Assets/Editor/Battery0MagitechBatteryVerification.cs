using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Battery-0 (plan 33 §3.4): 마도공학배터리 is a Rare one-stack artifact in the treasure and shop pools. Acquiring it
    // adds one charge (base gauge first) and lets the 권능 gauge store twice its requirement; R spends one
    // requirement's worth and keeps the overcharge, the HUD draws the overcharge red over the same cells, a swapped-out
    // 권능 keeps its overcharge, and losing the battery cuts the held and the dropped gauges back to the requirement.
    public static class Battery0MagitechBatteryVerification
    {
        public static void SetupAndVerifyBatch()
        {
            Battery0MagitechBatterySetup.Setup();
            Battery0MagitechBatterySetup.Setup();
            Verify();
        }

        // The 권능 slot rules the overcharge touches (Charge-0, Power-1, Power-2), the reward pools the new artifact
        // joins, the development panel and the Backend catalog.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Charge0PowerChargeVerification.Verify);
            Regression(Week27Power1Verification.Verify);
            Regression(Week27Power2Verification.Verify);
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Week16Reward3Verification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Battery-0 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Power/Verify Battery-0 Magitech Battery")]
        public static void Verify()
        {
            ItemDefinition battery = ValidateAsset();
            ValidateOvercharge(battery);
            ValidateSwapAndLoss(battery);
            ValidateAcquiredWithoutPower(battery);
            Debug.Log("Battery-0 verification passed: 마도공학배터리 is a Rare one-stack treasure/shop artifact, adds one " +
                      "charge on acquire, doubles the gauge capacity with a red overcharge, keeps the overcharge after a " +
                      "use or a swap, and losing it cuts the held and dropped gauges back to the requirement.");
        }

        private static ItemDefinition ValidateAsset()
        {
            ItemDefinition battery = Load(Battery0MagitechBatterySetup.ItemId);
            Assert(battery.ItemId == Battery0MagitechBatterySetup.ItemId &&
                   battery.DisplayName == Battery0MagitechBatterySetup.DisplayName &&
                   battery.Kind == ItemKind.Artifact && battery.Rarity == ItemRarity.Rare && battery.IsActive &&
                   battery.MaxStacks == 1 && battery.IsValid && !battery.HasExclusiveEffects,
                "마도공학배터리 must be a valid active Rare artifact with one stack.");
            Assert(battery.Effects.Count == 1 && battery.Effects[0].EffectType == ItemEffectType.PowerOvercharge &&
                   battery.Effects[0].IntegerAmount == Battery0MagitechBatterySetup.AcquireCharge &&
                   (int)ItemEffectType.PowerOvercharge == 93,
                "마도공학배터리 must use the PowerOvercharge effect (93) with one acquire charge.");
            Assert(battery.PoolSources == (ItemPoolSource.Treasure | ItemPoolSource.Shop),
                "마도공학배터리 must be drawn first by treasure rooms and shops.");

            string description = ArtifactEffectDescription.Build(battery);
            Assert(description.Contains("한 번 더") && !description.Contains("빨간색") && !description.Contains("PowerOvercharge"),
                "마도공학배터리 needs a Korean effect description.");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(battery.DisplayName +
                                                      ArtifactEffectDescription.PlainText(description)) &&
                   font.HasCharacters(GamePowerHudView.AllFixedText),
                "The Frontend font is missing 마도공학배터리 or 권능 gauge glyphs.");

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(assembler.SelectionRewardPool.Contains(battery),
                "마도공학배터리 must be in the Game Scene selection reward pool.");
            return battery;
        }

        private static void ValidateOvercharge(ItemDefinition battery)
        {
            Rig rig = Rig.Create("Overcharge");
            try
            {
                PlayerPowerSlot slot = rig.Slot;
                ItemDefinition blanket = Load(Week27Power1Setup.SecurityBlanketId);
                int required = blanket.ActiveChargeRooms;
                Assert(slot.TryCollect(rig.Spawn(blanket, "battery0-blanket")) && slot.Charge == required,
                    "The rig must hold a full 애착 담요.");
                Assert(!slot.HasOvercharge && slot.ChargeCapacity == required && slot.AddCharge(3) == 0,
                    "Without the battery the gauge must stop at its requirement.");

                slot.EmptyChargeForDevelopment();
                Assert(rig.Inventory.TryAcquire(battery) && slot.HasOvercharge && slot.Charge == 1 &&
                       slot.ChargeCapacity == required * 2,
                    "Acquiring the battery must add one charge and double the capacity.");
                // Stack-0: the battery's effect stops at one stack, so rewards stop offering another.
                Assert(!ArtifactRewardSelector.IsEligible(battery, rig.Inventory) &&
                       slot.ChargeCapacity == required * 2,
                    "Rewards must stop offering the battery at its one-stack effect cap.");

                // The base gauge fills first, then the overcharge; the rest is lost.
                Assert(slot.AddCharge(required - 1) == required - 1 && slot.Overcharge == 0 && slot.IsFullyCharged,
                    "The base gauge must fill before the overcharge.");
                Assert(slot.AddCharge(1) == 1 && slot.Overcharge == 1, "Charge past the base gauge is overcharge.");
                rig.Hud.RefreshNow();
                Assert(rig.Hud.ShownOvercharge == 1 && rig.Hud.GaugeCells[0].color == GamePowerHudView.OverchargeCellColor &&
                       rig.Hud.GaugeCells[1].color == GamePowerHudView.FullCellColor &&
                       GamePowerHudView.BuildGauge(slot.Charge, required) == $"{required}/{required}+1",
                    "The HUD must draw one red overcharge cell over the full gauge.");
                Assert(slot.AddCharge(required * 3) == required - 1 && slot.IsAtCapacity &&
                       slot.Charge == required * 2,
                    "Charge past the doubled gauge must be lost.");
                rig.Hud.RefreshNow();
                Assert(rig.Hud.ShownOvercharge == required &&
                       rig.Hud.GaugeCells.Take(required).All(cell => cell.color == GamePowerHudView.OverchargeCellColor) &&
                       rig.Hud.GaugeCells.Skip(required).All(cell => !cell.gameObject.activeSelf),
                    "A full overcharge must draw every visible cell red and keep the gauge height.");

                // R spends one requirement's worth; the overcharge becomes the next full gauge.
                Assert(slot.TryUse() == PowerSlotUseResult.Used && slot.Charge == required && slot.IsFullyCharged &&
                       slot.Overcharge == 0,
                    "Using the 권능 must keep the overcharge as the next full gauge.");
                rig.Hud.RefreshNow();
                Assert(rig.Hud.ShownOvercharge == 0 && rig.Hud.IsShowingFull &&
                       rig.Hud.GaugeCells[0].color == GamePowerHudView.FullCellColor,
                    "After the use the HUD must show a plain full gauge.");
                Assert(slot.TryUse() == PowerSlotUseResult.Used && slot.Charge == 0,
                    "The second gauge must allow a second use.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateSwapAndLoss(ItemDefinition battery)
        {
            Rig rig = Rig.Create("Swap");
            try
            {
                PlayerPowerSlot slot = rig.Slot;
                ItemDefinition blanket = Load(Week27Power1Setup.SecurityBlanketId);
                ItemDefinition shield = Load(Week27Power1Setup.FreeloaderShieldId);
                Assert(rig.Inventory.TryAcquire(battery) && slot.HasOvercharge && !slot.HasPower,
                    "The battery must be acquirable before any 권능 is held.");

                Assert(slot.TryCollect(rig.Spawn(blanket, "battery0-swap-blanket")), "The rig must hold 애착 담요.");
                slot.AddCharge(slot.ChargeCapacity);
                int blanketFull = blanket.ActiveChargeRooms * 2;
                Assert(slot.Charge == blanketFull, "애착 담요 must hold its overcharge.");

                // A swapped-out 권능 keeps its overcharge on the floor and brings it back (plan 33 P7).
                Assert(slot.TryCollect(rig.Spawn(shield, "battery0-swap-shield")) && slot.HeldDefinition == shield &&
                       slot.Charge == shield.ActiveChargeRooms,
                    "A new 권능 starts with a full base gauge, not the overcharge.");
                ActivePowerPickup droppedBlanket = rig.FloorPickups().Single();
                Assert(droppedBlanket.Definition == blanket && droppedBlanket.StoredCharge == blanketFull,
                    "The dropped 권능 must keep its overcharge.");
                slot.AddCharge(slot.ChargeCapacity);
                int shieldFull = shield.ActiveChargeRooms * 2;
                Assert(slot.TryCollect(droppedBlanket) && slot.HeldDefinition == blanket && slot.Charge == blanketFull,
                    "Picking the dropped 권능 up again must bring its overcharge back.");
                ActivePowerPickup droppedShield = rig.FloorPickups().Single();
                Assert(droppedShield.Definition == shield && droppedShield.StoredCharge == shieldFull,
                    "The second swap must drop 날먹보호막 with its overcharge.");

                // Losing the battery cuts the held gauge now and the dropped one when it is picked up again.
                slot.RemoveOverchargeSource();
                Assert(!slot.HasOvercharge && slot.Charge == blanket.ActiveChargeRooms && slot.Overcharge == 0 &&
                       slot.AddCharge(1) == 0,
                    "Losing the battery must cut the held gauge back to the requirement.");
                Assert(slot.TryCollect(droppedShield) && slot.HeldDefinition == shield &&
                       slot.Charge == shield.ActiveChargeRooms,
                    "A dropped 권능 picked up without the battery must lose its overcharge.");
                slot.RemoveOverchargeSource();
                Assert(!slot.HasOvercharge && slot.ChargeCapacity == shield.ActiveChargeRooms,
                    "Removing a source that is not there must change nothing.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        // Acquiring the battery with no 권능 held adds no charge anywhere, and a later 권능 still starts at its
        // requirement but can then store the overcharge.
        private static void ValidateAcquiredWithoutPower(ItemDefinition battery)
        {
            Rig rig = Rig.Create("No Power");
            try
            {
                PlayerPowerSlot slot = rig.Slot;
                ItemDefinition star = Load(Week27Power1Setup.PoppinStarId);
                Assert(rig.Inventory.TryAcquire(battery) && slot.Charge == 0, "No 권능 means no acquire charge.");
                Assert(slot.TryCollect(rig.Spawn(star, "battery0-star")) && slot.Charge == star.ActiveChargeRooms &&
                       slot.AddCharge(star.ActiveChargeRooms) == star.ActiveChargeRooms &&
                       slot.Charge == star.ActiveChargeRooms * 2,
                    "A 권능 picked up after the battery must store the overcharge.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private sealed class Rig
        {
            public GameObject Root;
            public GameObject Floor;
            public RunProgress Progress;
            public PlayerPowerSlot Slot;
            public PlayerInventory Inventory;
            public GamePowerHudView Hud;
            private ActivePowerPickup prefab;

            public static Rig Create(string label)
            {
                Rig rig = new() { Root = new GameObject($"Battery-0 {label} Verification") };
                rig.prefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(Week27Power1Setup.PickupPrefabPath);
                Assert(rig.prefab != null, "Run Power-1 setup first: the 권능 pickup Prefab is missing.");
                GameObject progressObject = new("Progress", typeof(RunProgress));
                progressObject.transform.SetParent(rig.Root.transform);
                rig.Progress = progressObject.GetComponent<RunProgress>();
                GameObject player = new("Player", typeof(Rigidbody2D), typeof(Health), typeof(PlayerSP),
                    typeof(PlayerStats), typeof(PlayerInventory));
                player.GetComponent<Rigidbody2D>().gravityScale = 0f;
                player.transform.SetParent(rig.Root.transform);
                rig.Slot = player.AddComponent<PlayerPowerSlot>();
                rig.Inventory = player.GetComponent<PlayerInventory>();
                Health health = player.GetComponent<Health>();
                health.EnableHealthUnits();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerStats>(), "Awake");
                InvokeLifecycle(rig.Inventory, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerPowerEffects>(), "Awake");
                rig.Slot.Configure(rig.Progress, rig.prefab);
                InvokeLifecycle(rig.Slot, "Awake");
                rig.Floor = new GameObject("Floor");
                rig.Floor.transform.SetParent(rig.Root.transform);
                rig.Hud = CreateHud(rig.Root.transform, rig.Slot);
                return rig;
            }

            // The HUD gauge as the Game Scene builds it: track (outline) > inner bar > five cells.
            private static GamePowerHudView CreateHud(Transform parent, PlayerPowerSlot slot)
            {
                GameObject hud = new("Power HUD", typeof(RectTransform));
                hud.transform.SetParent(parent);
                Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                icon.transform.SetParent(hud.transform);
                GameObject track = new("Track", typeof(RectTransform), typeof(Image));
                track.transform.SetParent(hud.transform);
                GameObject bar = new("Bar", typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(track.transform);
                ((RectTransform)bar.transform).sizeDelta = new Vector2(12f, 100f);
                Image[] cells = Enumerable.Range(0, 5).Select(index =>
                {
                    Image cell = new GameObject($"Cell {index}", typeof(RectTransform), typeof(Image))
                        .GetComponent<Image>();
                    cell.transform.SetParent(bar.transform);
                    return cell;
                }).ToArray();
                GamePowerHudView view = hud.AddComponent<GamePowerHudView>();
                view.Configure(slot, icon, null, null, null, cells);
                return view;
            }

            public ActivePowerPickup Spawn(ItemDefinition definition, string instanceId)
            {
                ActivePowerPickup pickup = Object.Instantiate(prefab, Floor.transform);
                pickup.Configure(definition, instanceId, ActivePowerPickup.NoStoredCharge, false);
                return pickup;
            }

            public ActivePowerPickup[] FloorPickups() => Floor.GetComponentsInChildren<ActivePowerPickup>(true)
                .Where(pickup => !pickup.IsCollected).ToArray();

            public void Dispose() => Object.DestroyImmediate(Root);
        }

        private static ItemDefinition Load(string itemId)
        {
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Items/{itemId}.asset");
            Assert(definition != null, $"Run the setup first: {itemId} is missing.");
            return definition;
        }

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
