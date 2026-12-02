using System;
using System.Collections.Generic;
using TrickalFanGame.Chapel;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // What 리스티의 게임 컨트롤러 can reroll in one room. A 3택1 not opened yet counts too: it rolls from the room's
    // reroll count when it is first opened.
    public sealed class RoomRewardRerollTargets
    {
        public RoomRewardRerollTargets(List<ItemRewardSelectionState> selections, List<string> unopenedRewardIds,
            ShopStockState shop, List<ItemPickup> artifacts, List<SingleUseItemPickup> spells)
        {
            Selections = selections;
            UnopenedRewardIds = unopenedRewardIds;
            Shop = shop;
            Artifacts = artifacts;
            Spells = spells;
        }

        public IReadOnlyList<ItemRewardSelectionState> Selections { get; }
        public IReadOnlyList<string> UnopenedRewardIds { get; }
        // Null when the room has no shop or nothing in it is still on sale.
        public ShopStockState Shop { get; }
        public IReadOnlyList<ItemPickup> Artifacts { get; }
        public IReadOnlyList<SingleUseItemPickup> Spells { get; }

        public int Count => Selections.Count + UnopenedRewardIds.Count + (Shop != null ? 1 : 0) + Artifacts.Count +
                            Spells.Count;
        public bool IsEmpty => Count == 0;
    }

    public sealed class RoomRewardRerollResult
    {
        public RoomRewardRerollResult(int rerollIndex, int selections, int unopened, bool shop, int artifacts,
            int spells)
        {
            RerollIndex = rerollIndex;
            Selections = selections;
            Unopened = unopened;
            Shop = shop;
            Artifacts = artifacts;
            Spells = spells;
        }

        public int RerollIndex { get; }
        public int Selections { get; }
        public int Unopened { get; }
        public bool Shop { get; }
        public int Artifacts { get; }
        public int Spells { get; }
    }

    // Reroll-0 (리스티의 게임 컨트롤러, plan 33 §3.5, 사용자 결정 2026-12-02): rerolls the rewards of one room the player
    // has not taken. 3택1 cards rebuild from their pools (a 권능 card stays a 권능), shop offers roll again by slot kind
    // with new prices, a floor artifact draws from the treasure pool and a floor spell from every spell weighted by
    // rarity (a spell the player put down after holding it counts too). Taken rewards, cards left behind and 권능
    // pickups on the floor are never touched. Every roll comes from the Run seed, the room content seed and the
    // room's reroll count, so the same seed and history give the same rewards, and RunProgress keeps the 3택1 and
    // shop results for revisits.
    public static class RoomRewardReroll
    {
        public const uint PickupSalt = 0x52524C50u;

        public static RoomRewardRerollTargets CollectTargets(RunProgress progress, string roomId, Transform contentRoot)
        {
            List<ItemRewardSelectionState> selections = new();
            List<string> unopened = new();
            ShopStockState shop = null;
            List<ItemPickup> artifacts = new();
            List<SingleUseItemPickup> spells = new();
            if (progress != null && !string.IsNullOrWhiteSpace(roomId))
            {
                List<string> rewardIds = new(progress.RewardSelections.Keys);
                rewardIds.Sort(StringComparer.Ordinal);
                foreach (string rewardId in rewardIds)
                {
                    ItemRewardSelectionState selection = progress.GetRewardSelection(rewardId);
                    if (selection != null && selection.CanReroll &&
                        string.Equals(RunProgress.RoomIdOfReward(rewardId), roomId, StringComparison.Ordinal))
                        selections.Add(selection);
                }

                ShopStockState stock = progress.GetShopStock(ShopStockBuilder.BuildShopId(roomId));
                if (stock != null && stock.CanReroll) shop = stock;
            }

            if (contentRoot != null)
            {
                foreach (RewardRoom reward in contentRoot.GetComponentsInChildren<RewardRoom>(false))
                    if (!reward.HasRewarded && progress?.GetRewardSelection(reward.RewardId) == null)
                        unopened.Add(reward.RewardId);
                foreach (ChapelRoom chapel in contentRoot.GetComponentsInChildren<ChapelRoom>(false))
                    if (chapel.KeeperKind == ChapelKeeperKind.Nere && !chapel.HasReceivedGift &&
                        !chapel.HasStartedSelection && progress != null && !progress.IsExpelledFromChapel)
                        unopened.Add(chapel.RewardId);
                foreach (ItemPickup pickup in contentRoot.GetComponentsInChildren<ItemPickup>(false))
                    if (pickup.IsAvailable && pickup.Definition.Kind == ItemKind.Artifact) artifacts.Add(pickup);
                foreach (SingleUseItemPickup pickup in contentRoot.GetComponentsInChildren<SingleUseItemPickup>(false))
                    if (pickup.IsAvailable) spells.Add(pickup);
            }

            return new RoomRewardRerollTargets(selections, unopened, shop, artifacts, spells);
        }

        // Counts the reroll first, so the 3택1 cards and unopened rewards roll from the new count.
        public static RoomRewardRerollResult Reroll(RunProgress progress, string roomId, int roomContentSeed,
            Transform contentRoot, PlayerInventory inventory, IReadOnlyList<ItemDefinition> artifactPool,
            IReadOnlyList<ItemDefinition> spellPool)
        {
            RoomRunState state = progress != null ? progress.GetRoomState(roomId) : null;
            if (state == null)
                throw new InvalidOperationException($"Room '{roomId}' has no Run state to reroll.");
            RoomRewardRerollTargets targets = CollectTargets(progress, roomId, contentRoot);
            int rerollIndex = state.RecordReroll();
            int count = state.RerollCount;

            int selections = 0;
            foreach (ItemRewardSelectionState selection in targets.Selections)
                if (selection.TryReroll(RunProgress.RerollSeedKey(selection.RewardId, count))) selections++;

            bool shop = targets.Shop != null && targets.Shop.TryReroll(rerollIndex);

            int seed = FloorGenerator.DeriveSeed(roomContentSeed, rerollIndex, PickupSalt);
            int artifacts = 0;
            for (int index = 0; index < targets.Artifacts.Count; index++)
            {
                ItemPickup pickup = targets.Artifacts[index];
                if (!ArtifactRewardSelector.TryChoose(artifactPool, inventory, seed,
                        $"{roomId}:reroll-{count}:artifact-{index}", ItemPoolSource.Treasure,
                        out ItemDefinition artifact))
                    continue;
                pickup.Configure(artifact);
                pickup.name = $"Rerolled Artifact {artifact.ItemId} - {roomId}";
                artifacts++;
            }

            List<ItemDefinition> spells = ValidSpells(spellPool);
            int spellCount = 0;
            for (int index = 0; index < targets.Spells.Count && spells.Count > 0; index++)
            {
                SingleUseItemPickup pickup = targets.Spells[index];
                ItemDefinition spell = ChooseSpell(spells,
                    unchecked((uint)FloorGenerator.DeriveSeed(seed, index + 1, PickupSalt)));
                // A new instance ID, so the rerolled spell is recorded as its own acquisition when picked up.
                pickup.Configure(spell, $"{roomId}-reroll-{count}-spell-{index}", true);
                pickup.name = $"Rerolled Spell {spell.ItemId} - {roomId}";
                spellCount++;
            }

            if (selections + artifacts + spellCount > 0 || shop || targets.UnopenedRewardIds.Count > 0)
                progress.NotifyRoomRewardsRerolled(roomId);
            return new RoomRewardRerollResult(rerollIndex, selections, targets.UnopenedRewardIds.Count, shop,
                artifacts, spellCount);
        }

        // Single-use and jjangsem spells together, in a stable ID order without duplicates.
        public static List<ItemDefinition> ValidSpells(IReadOnlyList<ItemDefinition> pool)
        {
            List<ItemDefinition> result = new();
            if (pool == null) return result;
            HashSet<string> ids = new(StringComparer.Ordinal);
            foreach (ItemDefinition spell in pool)
                if (spell != null && spell.IsValid && spell.IsActive && spell.IsSingleUse && ids.Add(spell.ItemId))
                    result.Add(spell);
            result.Sort((left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
            return result;
        }

        // Weighted by rarity with the artifact reward weights (Common 60, Uncommon 25, Rare 12, Epic 3).
        public static ItemDefinition ChooseSpell(IReadOnlyList<ItemDefinition> spells, uint hash)
        {
            int total = 0;
            foreach (ItemDefinition spell in spells) total += ArtifactRewardSelector.GetWeight(spell.Rarity);
            int roll = (int)(hash % (uint)total);
            foreach (ItemDefinition spell in spells)
            {
                roll -= ArtifactRewardSelector.GetWeight(spell.Rarity);
                if (roll < 0) return spell;
            }

            return spells[spells.Count - 1];
        }
    }
}
