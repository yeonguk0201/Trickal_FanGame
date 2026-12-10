using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Luck-2 (docs/plans/active/34-luck-plan.md L15~L17): 행복해져라~ is an Epic single-use spell held by chests, shop spell slots and
    // rare obstacle drops (never the selection pool), with the user artwork. It is used anywhere, adds +1 luck at luck 0
    // or more and flips a negative luck to positive, applies again on another use in the same room, and ends when the
    // player enters another room.
    public static class Luck2HappySpellVerification
    {
        public static void SetupAndVerifyBatch()
        {
            Luck2HappySpellSetup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Luck2HappySpellSetup.ItemPath);
            string tableGuid = AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath);
            Luck2HappySpellSetup.Setup();
            Assert(!string.IsNullOrWhiteSpace(guid) &&
                   guid == AssetDatabase.AssetPathToGUID(Luck2HappySpellSetup.ItemPath) &&
                   tableGuid == AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath),
                "Luck-2 setup changed the spell or the chest content table GUID.");
            Verify();
        }

        // The luck rules, the spell pools (chests, obstacles, shop slots, rarity weights), the other spells on the
        // same executor, the panel, the artwork and the item contract against the Backend catalog.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(Luck0LuckVerification.Verify);
            Regression(Week22Chest1Verification.Verify);
            Regression(Shop2SpellSupplyVerification.Verify);
            Regression(Rarity0SpellRarityVerification.Verify);
            Regression(Week26Spell6Verification.Verify);
            Regression(Reroll0GameControllerVerification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(UserArtworkVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Luck-2 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Item/Verify Luck-2 Happy Spell")]
        public static void Verify()
        {
            try
            {
                Luck.SetCurrentForTesting(null);
                ValidateRule();
                ItemDefinition spell = ValidateContract();
                RoomGraphAssembler assembler = ValidateAcquisitionPath(spell);
                int seed = FindSeed(assembler.Generator);
                ValidateUse(seed, spell);
            }
            finally
            {
                Luck.SetCurrentForTesting(null);
                EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            }

            Debug.Log("Luck-2 verification passed: 행복해져라~ is an Epic single-use spell with its artwork in chests, " +
                      "shop spell slots and rare obstacle drops, usable anywhere, adds luck +1 at 0 or more, flips a " +
                      "negative luck to positive, applies again in the same room and ends when the room is left.");
        }

        private static void ValidateRule()
        {
            Assert(Luck.HappyBoostGain(0, 1) == 1 && Luck.HappyBoostGain(4, 1) == 1 &&
                   Luck.HappyBoostGain(-1, 1) == 2 && Luck.HappyBoostGain(-3, 1) == 6,
                "행복해져라~ must add +1 at luck 0 or more and flip a negative luck (−3 → +3) (L15).");
        }

        private static ItemDefinition ValidateContract()
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(Luck2HappySpellSetup.ItemPath);
            Assert(item != null, $"Run Luck-2 setup first: {Luck2HappySpellSetup.ItemId} is missing.");
            Assert(item.ItemId == "single-spell-be-happy" && item.DisplayName == "행복해져라~" &&
                   item.Kind == ItemKind.SingleUseSpell && item.Rarity == ItemRarity.Epic && item.IsActive &&
                   item.MaxStacks == 1 && item.IsValid && item.IsSingleUse,
                "행복해져라~ must be an active Epic single-use spell with one stack (L16).");
            Assert((int)ItemEffectType.CurrentRoomLuckBoost == 98 && item.Effects.Count == 1 &&
                   item.Effects[0].EffectType == ItemEffectType.CurrentRoomLuckBoost &&
                   item.Effects[0].IntegerAmount == 1 &&
                   !new ItemEffectEntry(ItemEffectType.CurrentRoomLuckBoost).TryValidate(out _),
                "행복해져라~ must use CurrentRoomLuckBoost (98) with a required positive amount of 1.");
            string description = ArtifactEffectDescription.Build(item);
            Assert(description == "현재 방에서 행운 +1, 행운이 음수면 양수로 뒤집음 (방 이탈 시 해제)",
                "Unexpected 행복해져라~ description: " + description);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(item.DisplayName + description),
                "The Frontend font is missing Luck-2 glyphs.");
            Assert(UserArtwork.Load(item.ItemId) != null, "행복해져라~ must show the user artwork.");
            Assert(ShopStockBuilder.IsSellableSpell(item) && !ShopStockBuilder.IsMoneyItem(item),
                "행복해져라~ is no money item, so shops may sell it.");
            return item;
        }

        private static RoomGraphAssembler ValidateAcquisitionPath(ItemDefinition spell)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            Assert(table.Spells.Contains(spell) && !table.JjangsemSpells.Contains(spell) &&
                   !table.GoldenExclusiveArtifacts.Contains(spell),
                "행복해져라~ must be in the chest table's spell list only.");
            ObstacleVariantDefinition[] rareVariants = AssetDatabase.FindAssets("t:ObstacleVariantDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid)))
                .Where(variant => variant != null && variant.RareItemChance > 0f).ToArray();
            Assert(rareVariants.Length > 0 && rareVariants.All(variant => variant.RareSpells.Contains(spell)),
                "Every rare-spell obstacle variant must be able to drop 행복해져라~.");
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(!assembler.SelectionRewardPool.Contains(spell),
                "행복해져라~ must not join the selection reward pool.");
            return assembler;
        }

        private static int FindSeed(FloorGenerator generator)
        {
            Assert(generator != null, "The Game Scene assembler needs its FloorGenerator.");
            for (int seed = 1; seed <= 4096; seed++)
            {
                if (!generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out _)) continue;
                GeneratedFloor floor = graph.FindFloor(1);
                if (floor != null && floor.Nodes.Count > 1) return seed;
            }

            throw new InvalidOperationException("No seed produced the Luck-2 verification floor.");
        }

        private static void ValidateUse(int seed, ItemDefinition spell)
        {
            ItemDefinition flower = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                ArtifactSetupUtility.ItemPath(Luck1LuckArtifactSetup.FlowerId));
            Assert(flower != null, "Run Luck-1 setup first: 빛바랜 꽃 is missing.");

            using TestRun run = new(seed);
            RoomPrefab start = run.Graph.StartingNode.GetComponent<RoomPrefab>();
            run.MoveTo(start);
            RoomPrefab other = run.Graph.Nodes.Where(node => node != start.Node)
                .Select(node => node.GetComponent<RoomPrefab>()).First(room => room != null);
            PlayerLuck luck = run.Luck;
            int before = luck.Total;
            Assert(before == 0, $"The verification player must start at luck 0, not {before}.");

            // A cleared start room with nothing to roll: still usable, the spell is spent (docs/12).
            run.Give(spell, "luck2-first");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && !run.Slot.HasItem &&
                   run.Effects.LastHappyBoostGain == 1 && luck.Total == 1 && Luck.Current == 1,
                "At luck 0 행복해져라~ must be used anywhere and raise luck to +1.");
            Assert(luck.TryGetTemporaryLuck(Luck2HappySpellSetup.ItemId, out int amount,
                       out TemporaryLuckExpiry expiry, out _) && amount == 1 &&
                   expiry == TemporaryLuckExpiry.LeaveRoom,
                "The luck must be a temporary source that ends when the room is left.");
            run.Give(spell, "luck2-second");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && luck.Total == 2 &&
                   luck.TemporaryLuck == 2,
                "A second use in the same room must apply again on top (+1 → +2) (L17).");

            run.MoveTo(other);
            Assert(luck.TemporaryLuck == 0 && luck.Total == 0 && Luck.Current == 0,
                "Entering another room must end 행복해져라~'s luck.");

            for (int index = 0; index < 3; index++)
                Assert(run.Inventory.TryAcquire(flower), "The verification player must take 빛바랜 꽃.");
            Assert(luck.Total == -3, $"Three flowers must leave luck -3, not {luck.Total}.");
            run.Give(spell, "luck2-negative");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && run.Effects.LastHappyBoostGain == 6 &&
                   luck.Total == 3 && Luck.Current == 3,
                "At luck -3 행복해져라~ must flip the sign to +3.");
            run.Give(spell, "luck2-negative-again");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && run.Effects.LastHappyBoostGain == 1 &&
                   luck.Total == 4,
                "Used again at +3 it must add +1 more.");
            run.MoveTo(start);
            Assert(luck.TemporaryLuck == 0 && luck.Total == -3 && luck.ArtifactLuck == -3,
                "Leaving the room must leave only the flowers' luck.");
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            if (target == null) return;
            MethodInfo method = target.GetType().GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            method?.Invoke(target, null);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Luck-2 verification failed: " + message);
        }

        // A freshly opened Game Scene Run on a fixed seed with the real player, slot and executor (as Reroll-0).
        private sealed class TestRun : IDisposable
        {
            private readonly float previousTimeScale;
            private int givenCount;

            public RoomGraphAssembler Assembler { get; }
            public RunProgress Progress => Assembler.Progress;
            public RoomGraphController Graph => Assembler.Graph;
            public PlayerSpellSlot Slot { get; }
            public PlayerSingleUseEffects Effects { get; }
            public PlayerInventory Inventory { get; }
            public PlayerLuck Luck { get; }
            public SingleUseItemPickup PickupPrefab { get; }

            public TestRun(int seed)
            {
                Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
                Assembler = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
                previousTimeScale = Time.timeScale;
                Time.timeScale = 1f;
                GameObject owner = Graph.Player.gameObject;
                Health health = owner.GetComponent<Health>();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(owner.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(owner.GetComponent<PlayerStats>(), "Awake");
                Inventory = owner.GetComponent<PlayerInventory>();
                InvokeLifecycle(Inventory, "Awake");
                Progress.ResetProgress();
                Assert(Progress.TryInitializeRunSeed(seed, out string error), error);
                Assert(Assembler.TryApplyGeneratedGraphForVerification(seed, out error), error);

                Slot = owner.GetComponent<PlayerSpellSlot>();
                Effects = owner.GetComponent<PlayerSingleUseEffects>();
                PickupPrefab = Slot != null ? Slot.PickupPrefab : null;
                Assert(Slot != null && Effects != null && PickupPrefab != null,
                    "Run Slot-0 setup first: the Game Scene player needs the spell slot.");
                InvokeLifecycle(Slot, "Awake");
                InvokeLifecycle(Effects, "Awake");
                Effects.ConfigureRoomAssembler(Assembler);
                Luck = owner.TryGetComponent(out PlayerLuck existing) ? existing : owner.AddComponent<PlayerLuck>();
                InvokeLifecycle(Luck, "OnEnable");
                Luck.BindRunProgress(Progress);
                Luck.ClearTemporaryLuck();
                ResetTransitionCooldown();
            }

            public void Give(ItemDefinition item, string instanceId)
            {
                SingleUseItemPickup pickup = Object.Instantiate(PickupPrefab, Graph.CurrentNode.ContentRoot.transform);
                pickup.Configure(item, $"{instanceId}-{++givenCount}", false);
                Assert(Slot.TryCollect(pickup) && Slot.HeldDefinition == item, $"The slot must take {item.ItemId}.");
            }

            public void MoveTo(RoomPrefab room)
            {
                ResetTransitionCooldown();
                if (Graph.CurrentNode != room.Node)
                    Assert(Graph.TryTeleport(Graph.CurrentNode, room.Node, room.Node.DefaultEntryPoint.position,
                            Graph.Player) && Graph.CurrentNode == room.Node,
                        $"The verification player must reach {room.Node.RoomId}.");
                Physics2D.SyncTransforms();
                ResetTransitionCooldown();
            }

            private void ResetTransitionCooldown() =>
                typeof(RoomGraphController).GetField("nextTransitionTime", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(Graph, 0f);

            public void Dispose()
            {
                Time.timeScale = previousTimeScale;
                ResetTransitionCooldown();
                Progress.ResetProgress();
                if (Luck != null) Object.DestroyImmediate(Luck);
            }
        }
    }
}
