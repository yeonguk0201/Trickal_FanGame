using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    // Reroll-0 (plan 33 §3.5): 리스티의 게임 컨트롤러 is a Rare single-use spell held by chests, shop spell slots and
    // rare obstacle drops (never the selection pool), with the user artwork. It is refused and kept where nothing can
    // be rerolled. A 3택1 rerolls its cards (opened or not; the 권능 card stays a 권능) from the room's reroll count
    // and keeps them on a revisit; a shop rerolls every unsold slot by kind with new prices and leaves sold slots;
    // floor artifacts and spells change, spells weighted by rarity; and the same seed and history give the same
    // rewards.
    public static class Reroll0GameControllerVerification
    {
        private const int MaximumSeedSearch = 4096;

        public static void SetupAndVerifyBatch()
        {
            Reroll0GameControllerSetup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Reroll0GameControllerSetup.ItemPath);
            string tableGuid = AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath);
            Reroll0GameControllerSetup.Setup();
            Assert(!string.IsNullOrWhiteSpace(guid) &&
                   guid == AssetDatabase.AssetPathToGUID(Reroll0GameControllerSetup.ItemPath) &&
                   tableGuid == AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath),
                "Reroll-0 setup changed the controller or the chest content table GUID.");
            Verify();
        }

        // Also re-runs what the reroll touches: the 3택1 rolls and their revisits, the 권능 card, shop stock and
        // spell slots, the chest and obstacle spell pools, the other spells on the same executor, the panel, the user
        // artwork and the item contract against the Backend catalog.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week16Reward1Verification.Verify();
            Week16Reward3Verification.Verify();
            Week27Power2Verification.Verify();
            Shop2SpellSupplyVerification.Verify();
            Week22Spell4Verification.Verify();
            Week22Chest1Verification.Verify();
            Week20DevPanelVerification.Verify();
            UserArtworkVerification.Verify();
            BetaVerify0ContractVerification.Verify();
            Week26Spell6Verification.Verify();
            Week23Shop1Verification.Verify();
            Debug.Log("Reroll-0 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Power/Verify Reroll-0 Game Controller")]
        public static void Verify()
        {
            ItemDefinition controller = ValidateContract();
            RoomGraphAssembler assembler = ValidateAcquisitionPath(controller);
            // Each check reopens the Game Scene, so the seeds are found first.
            int anySeed = FindSeed(assembler.Generator, floor => floor.Nodes.Count > 0);
            int treasureSeed = FindSeed(assembler.Generator, floor =>
                floor.Nodes.Any(node => node.Role == GeneratedRoomRole.Treasure));
            int shopSeed = FindSeed(assembler.Generator, floor =>
                floor.Nodes.Any(node => node.Role == GeneratedRoomRole.Shop));
            ValidateRefusal(anySeed, controller);
            ValidateRewardSelection(treasureSeed, controller);
            ValidateShop(shopSeed, controller);
            ValidateFloorPickups(anySeed, controller);
            ValidateSpellWeights();
            Debug.Log("Reroll-0 verification passed: 리스티의 게임 컨트롤러 is an Epic single-use spell with its artwork in " +
                      "chests, shop spell slots and rare obstacle drops, is refused where nothing can be rerolled, " +
                      "rerolls 3택1 cards (the 권능 card stays a 권능) from the room's reroll count before or after " +
                      "opening and keeps them on a revisit, rerolls every unsold shop slot by kind with new prices, " +
                      "changes floor artifacts and spells (spells by rarity), and replays the same rewards on a seed.");
        }

        private static ItemDefinition ValidateContract()
        {
            ItemDefinition item =
                AssetDatabase.LoadAssetAtPath<ItemDefinition>(Reroll0GameControllerSetup.ItemPath);
            Assert(item != null, $"Run Reroll-0 setup first: {Reroll0GameControllerSetup.ItemId} is missing.");
            Assert(item.ItemId == "single-spell-listy-game-controller" && item.DisplayName == "리스티의 게임 컨트롤러" &&
                   item.Kind == ItemKind.SingleUseSpell && item.Rarity == ItemRarity.Epic && item.IsActive &&
                   item.MaxStacks == 1 && item.IsValid && item.IsSingleUse,
                "리스티의 게임 컨트롤러 must be an active Rare single-use spell with one stack.");
            Assert(item.Effects.Count == 1 &&
                   item.Effects[0].EffectType == ItemEffectType.RerollCurrentRoomRewards &&
                   (int)ItemEffectType.RerollCurrentRoomRewards == 94 &&
                   new ItemEffectEntry(ItemEffectType.RerollCurrentRoomRewards).TryValidate(out _),
                "The controller must use RerollCurrentRoomRewards (94) without value fields.");
            string description = ArtifactEffectDescription.Build(item);
            Assert(description.Contains("다시 뽑") && !description.Contains("RerollCurrentRoomRewards"),
                "The controller needs a Korean description.");
            Assert(UserArtwork.Load(item.ItemId) != null, "The controller must show the user artwork.");
            Assert(ShopStockBuilder.IsSellableSpell(item) && !ShopStockBuilder.IsMoneyItem(item),
                "The controller is no money item, so shops may sell it.");
            return item;
        }

        private static RoomGraphAssembler ValidateAcquisitionPath(ItemDefinition controller)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            Assert(table.Spells.Contains(controller) && !table.JjangsemSpells.Contains(controller) &&
                   !table.GoldenExclusiveArtifacts.Contains(controller),
                "The controller must be in the chest table's spell list only.");
            ObstacleVariantDefinition[] rareVariants = AssetDatabase.FindAssets("t:ObstacleVariantDefinition")
                .Select(guid => AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid)))
                .Where(variant => variant != null && variant.RareItemChance > 0f).ToArray();
            Assert(rareVariants.Length > 0 && rareVariants.All(variant => variant.RareSpells.Contains(controller)),
                "Every rare-spell obstacle variant must be able to drop the controller.");
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(!assembler.SelectionRewardPool.Contains(controller),
                "The controller must not join the selection reward pool.");
            return assembler;
        }

        private static void ValidateRefusal(int seed, ItemDefinition controller)
        {
            using TestRun run = new(seed);
            run.MoveTo(run.Graph.StartingNode.GetComponent<RoomPrefab>());
            Assert(RoomRewardReroll.CollectTargets(run.Progress, run.Graph.CurrentNode.RoomId,
                    run.Graph.CurrentNode.transform).IsEmpty,
                "The verification start room must hold no reward.");
            run.Give(controller, "reroll0-refused");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.ConditionNotMet && run.Slot.HasItem &&
                   run.Progress.GetRoomRerollCount(run.Graph.CurrentNode.RoomId) == 0,
                "A room with nothing to reroll must refuse the controller and keep it.");
        }

        private static void ValidateRewardSelection(int seed, ItemDefinition controller)
        {
            using TestRun run = new(seed);
            GeneratedRoomNode treasure = run.Floor.Nodes.First(node => node.Role == GeneratedRoomRole.Treasure);
            RoomPrefab room = run.FindRoom(treasure.RoomId);
            RewardRoom reward = room.RewardRoom;
            ItemRewardSelectionSession session = run.Assembler.RewardSelectionSession;
            PlayerInventory inventory = run.Graph.Player.GetComponent<PlayerInventory>();
            Assert(reward != null && session != null && reward.OffersPower,
                "The start-floor treasure room needs its 3택1 with the 권능 card.");
            run.MoveTo(room);
            reward.SetPlayerPresenceForVerification(true, inventory);

            // Before the 3택1 is first opened: the reroll is counted and the cards roll from it on opening.
            run.Give(controller, "reroll0-unopened");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && !run.Slot.HasItem &&
                   run.Progress.GetRoomRerollCount(treasure.RoomId) == 1 && run.Effects.LastReroll.Unopened == 1,
                "An unopened 3택1 must be a reroll target.");
            Assert(reward.TryOpenRewardSelection(inventory) && session.IsOpen, "The 3택1 must open after a reroll.");
            ItemRewardSelectionState state = run.Progress.GetRewardSelection(reward.RewardId);
            AssertCards(state, Expected(run, reward, inventory, 1), "after a reroll before opening");
            Assert(state.Candidates.Last().IsItem && state.Candidates.Last().Definition.IsActivePower,
                "The 권능 card must stay a 권능.");
            Assert(session.TryCancel(), "The 3택1 must close without a pick.");

            // An opened 3택1 rerolls its cards in place.
            run.Give(controller, "reroll0-opened");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && run.Effects.LastReroll.Selections == 1 &&
                   ReferenceEquals(run.Progress.GetRewardSelection(reward.RewardId), state),
                "An opened 3택1 must reroll in place.");
            AssertCards(state, Expected(run, reward, inventory, 2), "after a second reroll");
            Assert(state.Candidates.Last().Definition.IsActivePower, "The 권능 card must stay a 권능 after rerolls.");
            string[] rerolled = state.Candidates.Select(card => card.StableId).ToArray();

            // Leaving and coming back keeps the rerolled cards.
            run.MoveTo(run.Graph.StartingNode.GetComponent<RoomPrefab>());
            run.MoveTo(room);
            reward.SetPlayerPresenceForVerification(true, inventory);
            Assert(reward.TryOpenRewardSelection(inventory) &&
                   run.Progress.GetRewardSelection(reward.RewardId).Candidates.Select(card => card.StableId)
                       .SequenceEqual(rerolled),
                "A revisit must show the rerolled cards.");
            Assert(session.TrySelect(0), "A rerolled card must be selectable.");

            // A taken 3택1 (and the cards left behind) is no target.
            run.Give(controller, "reroll0-taken");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.ConditionNotMet && run.Slot.HasItem &&
                   run.Progress.GetRoomRerollCount(treasure.RoomId) == 2,
                "A taken 3택1 must not be rerolled.");
        }

        private static void ValidateShop(int seed, ItemDefinition controller)
        {
            List<string> first;
            using (TestRun run = new(seed))
                first = RerollShop(run, controller);
            using (TestRun run = new(seed))
                Assert(RerollShop(run, controller).SequenceEqual(first),
                    "The same seed and purchases must reroll the same shop offers and prices.");
        }

        private static List<string> RerollShop(TestRun run, ItemDefinition controller)
        {
            GeneratedRoomNode shopNode = run.Floor.Nodes.First(node => node.Role == GeneratedRoomRole.Shop);
            run.MoveTo(run.FindRoom(shopNode.RoomId));
            ShopStockState stock = run.Progress.GetShopStock(ShopStockBuilder.BuildShopId(shopNode.RoomId));
            Assert(stock != null && stock.Offers.Count >= ShopCatalog.OfferCount, "The shop must have its stock.");
            ShopOffer sold = stock.GetOffer(0);
            Assert(stock.TryMarkPurchased(0), "The first slot must sell.");
            Dictionary<int, ShopOffer> before = stock.Offers.ToDictionary(offer => offer.SlotIndex);

            run.Give(controller, "reroll0-shop");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && run.Effects.LastReroll.Shop,
                "Unsold shop offers must be a reroll target.");
            Assert(ReferenceEquals(stock.GetOffer(0), sold) && stock.IsPurchased(0),
                "A sold slot must stay sold and unchanged.");
            ShopCatalog catalog = run.Assembler.ShopCatalog;
            bool anyChanged = false;
            foreach (ShopOffer offer in stock.Offers.Where(offer => offer.SlotIndex != 0))
            {
                ShopOffer old = before[offer.SlotIndex];
                anyChanged |= !ReferenceEquals(offer, old) && offer.OfferId != old.OfferId;
                Assert(KindOf(offer) == KindOf(old),
                    $"Shop slot {offer.SlotIndex} must keep its kind ({KindOf(old)}) after a reroll.");
                int price = offer.Kind switch
                {
                    ShopOfferKind.Item => catalog.GetItemPrice(offer.Item.Rarity),
                    ShopOfferKind.Spell => catalog.SpellPrice,
                    _ => offer.Consumable.Price,
                };
                Assert(offer.Price == price && offer.IsElifPriced == old.IsElifPriced,
                    $"Shop slot {offer.SlotIndex} must be priced for its new offer.");
                Assert(offer.Kind == ShopOfferKind.Consumable || !ShopStockBuilder.IsMoneyItem(offer.Item),
                    "A rerolled shop must still sell no money item.");
            }

            Assert(anyChanged, "A reroll must change the unsold shop offers.");
            List<string> result = stock.Offers.Select(offer => $"{offer.SlotIndex}:{offer.OfferId}:{offer.Price}")
                .ToList();

            foreach (ShopOffer offer in stock.Offers) stock.TryMarkPurchased(offer.SlotIndex);
            run.Give(controller, "reroll0-sold-out");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.ConditionNotMet && run.Slot.HasItem,
                "A sold-out shop must refuse the controller.");
            return result;
        }

        private static void ValidateFloorPickups(int seed, ItemDefinition controller)
        {
            string first;
            using (TestRun run = new(seed))
                first = RerollPickups(run, controller);
            using (TestRun run = new(seed))
                Assert(RerollPickups(run, controller) == first,
                    "The same seed must reroll the same floor artifacts and spells.");
        }

        private static string RerollPickups(TestRun run, ItemDefinition controller)
        {
            RoomGraphAssembler assembler = run.Assembler;
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            run.MoveTo(run.Graph.StartingNode.GetComponent<RoomPrefab>());
            Transform content = run.Graph.CurrentNode.ContentRoot.transform;
            ItemDefinition oldArtifact = assembler.SelectionRewardPool.First(item => item.Kind == ItemKind.Artifact);
            ItemPickup artifact = Object.Instantiate(table.ArtifactPickupPrefab, content);
            artifact.Configure(oldArtifact);
            List<SingleUseItemPickup> spells = new();
            for (int index = 0; index < 3; index++)
            {
                SingleUseItemPickup spell = Object.Instantiate(run.PickupPrefab, content);
                spell.Configure(table.Spells[index], $"reroll0-floor-{index}", false);
                spells.Add(spell);
            }

            // The player holds the controller and also put a spell down: that spell is a target too.
            run.Give(controller, "reroll0-floor");
            Assert(run.Slot.TryUse() == SpellSlotUseResult.Used && run.Effects.LastReroll.Artifacts == 1 &&
                   run.Effects.LastReroll.Spells == spells.Count,
                "Floor artifacts and spells must be reroll targets.");
            Assert(artifact.Definition != null && artifact.Definition.Kind == ItemKind.Artifact &&
                   assembler.SelectionRewardPool.Contains(artifact.Definition),
                "A floor artifact must reroll into an artifact of the treasure pool.");
            Assert(spells.All(spell => spell.Definition != null && spell.Definition.IsSingleUse &&
                                       spell.InstanceId.Contains("reroll-1")),
                "A floor spell must reroll into a spell with a new instance ID.");
            Assert(run.Progress.GetRoomRerollCount(run.Graph.CurrentNode.RoomId) == 1,
                "The room must count its reroll.");
            string result = artifact.Definition.ItemId + "|" +
                            string.Join(",", spells.Select(spell => spell.Definition.ItemId));
            Object.DestroyImmediate(artifact.gameObject);
            foreach (SingleUseItemPickup spell in spells) Object.DestroyImmediate(spell.gameObject);
            return result;
        }

        // Floor spells draw single-use and jjangsem spells together by rarity weight.
        private static void ValidateSpellWeights()
        {
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            List<ItemDefinition> spells = RoomRewardReroll.ValidSpells(table.Spells.Concat(table.JjangsemSpells)
                .ToList());
            Assert(spells.Any(spell => spell.Kind == ItemKind.JjangsemSpell) &&
                   spells.Any(spell => spell.Kind == ItemKind.SingleUseSpell),
                "Floor spell rerolls must draw from single-use and jjangsem spells together.");
            const int samples = 40000;
            Dictionary<ItemRarity, int> counts = new();
            for (int index = 0; index < samples; index++)
            {
                ItemDefinition spell = RoomRewardReroll.ChooseSpell(spells,
                    unchecked((uint)FloorGenerator.DeriveSeed(index * 7919 + 3, index, RoomRewardReroll.PickupSalt)));
                counts[spell.Rarity] = counts.TryGetValue(spell.Rarity, out int count) ? count + 1 : 1;
            }

            int total = spells.Sum(spell => ArtifactRewardSelector.GetWeight(spell.Rarity));
            foreach (IGrouping<ItemRarity, ItemDefinition> group in spells.GroupBy(spell => spell.Rarity))
            {
                float expected = group.Count() * ArtifactRewardSelector.GetWeight(group.Key) / (float)total;
                float actual = (counts.TryGetValue(group.Key, out int count) ? count : 0) / (float)samples;
                Assert(Mathf.Abs(actual - expected) <= 0.02f,
                    $"{group.Key} floor spells must come up {expected:P1} of the time, not {actual:P1}.");
            }
        }

        private static IReadOnlyList<ItemRewardCandidate> Expected(TestRun run, RewardRoom reward,
            PlayerInventory inventory, int rerollCount) =>
            ArtifactRewardSelector.BuildCandidates(run.Assembler.SelectionRewardPool, inventory, run.Progress.RunSeed,
                RunProgress.RerollSeedKey(reward.RewardId, rerollCount), reward.PowerOfferPool,
                RewardRoom.RewardPoolSource);

        private static void AssertCards(ItemRewardSelectionState state, IReadOnlyList<ItemRewardCandidate> expected,
            string when)
        {
            Assert(state != null && !state.IsCompleted &&
                   state.Candidates.Select(card => card.StableId)
                       .SequenceEqual(expected.Select(card => card.StableId)),
                $"The 3택1 cards {when} must roll from the room's reroll count.");
        }

        private static string KindOf(ShopOffer offer) => offer.Kind == ShopOfferKind.Item
            ? offer.Item.IsActivePower ? "power" : "artifact"
            : "consumable slot";

        private static int FindSeed(FloorGenerator generator, Func<GeneratedFloor, bool> wanted)
        {
            Assert(generator != null, "The Game Scene assembler needs its FloorGenerator.");
            for (int seed = 1; seed <= MaximumSeedSearch; seed++)
            {
                if (!generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out _)) continue;
                GeneratedFloor floor = graph.FindFloor(1);
                if (floor != null && wanted(floor)) return seed;
            }

            throw new InvalidOperationException("No seed produced the Reroll-0 verification floor.");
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
            if (!condition) throw new InvalidOperationException(message);
        }

        // A freshly opened Game Scene Run on a fixed seed with the real player, slot, executor, 3택1 session and room
        // graph (as Spell-6 and Power-2), so nothing carries over from an earlier check.
        private sealed class TestRun : IDisposable
        {
            private readonly float previousTimeScale;
            private int givenCount;

            public RoomGraphAssembler Assembler { get; }
            public RunProgress Progress => Assembler.Progress;
            public RoomGraphController Graph => Assembler.Graph;
            public GeneratedFloor Floor { get; }
            public PlayerSpellSlot Slot { get; }
            public PlayerSingleUseEffects Effects { get; }
            public SingleUseItemPickup PickupPrefab { get; }

            public TestRun(int seed)
            {
                Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
                RoomGraphAssembler assembler = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
                Assembler = assembler;
                previousTimeScale = Time.timeScale;
                Time.timeScale = 1f;
                GameObject owner = Graph.Player.gameObject;
                Health health = owner.GetComponent<Health>();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(owner.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(owner.GetComponent<PlayerStats>(), "Awake");
                InvokeLifecycle(owner.GetComponent<PlayerInventory>(), "Awake");
                assembler.RewardSelectionSession.Configure(Progress, owner.GetComponent<PlayerInventory>(), health,
                    owner.GetComponent<PlayerActionState>());
                Progress.ResetProgress();
                Assert(Progress.TryInitializeRunSeed(seed, out string error), error);
                Assert(assembler.TryApplyGeneratedGraphForVerification(seed, out error), error);
                Floor = assembler.GeneratedGraph.FindFloor(1);

                GameObject player = Graph.Player.gameObject;
                Slot = player.GetComponent<PlayerSpellSlot>();
                Effects = player.GetComponent<PlayerSingleUseEffects>();
                PickupPrefab = Slot != null ? Slot.PickupPrefab : null;
                Assert(Slot != null && Effects != null && PickupPrefab != null,
                    "Run Slot-0 setup first: the Game Scene player needs the spell slot.");
                InvokeLifecycle(player.GetComponent<Health>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerInventory>(), "Awake");
                InvokeLifecycle(Slot, "Awake");
                InvokeLifecycle(Effects, "Awake");
                Effects.ConfigureRoomAssembler(assembler);
                ResetTransitionCooldown();
            }

            public void Give(ItemDefinition item, string instanceId)
            {
                SingleUseItemPickup pickup = Object.Instantiate(PickupPrefab, Graph.CurrentNode.ContentRoot.transform);
                pickup.Configure(item, $"{instanceId}-{++givenCount}", false);
                Assert(Slot.TryCollect(pickup) && Slot.HeldDefinition == item, $"The slot must take {item.ItemId}.");
            }

            public RoomPrefab FindRoom(string roomId)
            {
                foreach (RoomNode node in Graph.Nodes)
                    if (node.RoomId == roomId) return node.GetComponent<RoomPrefab>();
                throw new InvalidOperationException($"Runtime room {roomId} is missing.");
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

            public void ResetTransitionCooldown() =>
                typeof(RoomGraphController).GetField("nextTransitionTime", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.SetValue(Graph, 0f);

            public void Dispose()
            {
                Time.timeScale = previousTimeScale;
                ResetTransitionCooldown();
                Progress.ResetProgress();
            }
        }
    }
}
