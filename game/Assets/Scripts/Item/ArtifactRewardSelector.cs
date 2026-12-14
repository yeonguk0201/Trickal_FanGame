using System;
using System.Collections.Generic;

namespace TrickalFanGame.Item
{
    public static class ArtifactRewardSelector
    {
        public const int MaximumCandidateCount = 3;
        public const float FallbackHealMaxHealthRatio = 0.25f;
        public const int CommonWeight = 60;
        public const int UncommonWeight = 25;
        public const int RareWeight = 12;
        public const int EpicWeight = 3;

        public static bool TryChoose(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId,
            out ItemDefinition definition) =>
            TryChoose(itemPool, inventory, runSeed, rewardId, ItemPoolSource.None, out definition);

        public static bool TryChoose(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId,
            ItemPoolSource source,
            out ItemDefinition definition)
        {
            definition = null;
            IReadOnlyList<ItemRewardCandidate> rewardCandidates = BuildCandidates(
                itemPool, inventory, runSeed, rewardId, null, source);
            for (int index = 0; index < rewardCandidates.Count; index++)
            {
                if (rewardCandidates[index].IsItem)
                {
                    definition = rewardCandidates[index].Definition;
                    return true;
                }
            }

            return false;
        }

        public static IReadOnlyList<ItemRewardCandidate> BuildCandidates(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId) => BuildCandidates(itemPool, inventory, runSeed, rewardId, null, ItemPoolSource.None);

        public static IReadOnlyList<ItemRewardCandidate> BuildCandidates(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId,
            IReadOnlyList<ItemDefinition> powerPool) =>
            BuildCandidates(itemPool, inventory, runSeed, rewardId, powerPool, ItemPoolSource.None);

        // Power-2: a non-empty powerPool turns the last card into a 교주의 권능 (ActivePowerOffers) and leaves the
        // others to artifacts, with the usual healing fallback when too few artifacts are left.
        // Pool-0: a source other than None draws from the artifacts in that source's pool first and fills the cards
        // it cannot from the rest of itemPool (the shared pool), before the healing fallback.
        public static IReadOnlyList<ItemRewardCandidate> BuildCandidates(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId,
            IReadOnlyList<ItemDefinition> powerPool,
            ItemPoolSource source)
        {
            ItemDefinition power = null;
            if (ActivePowerOffers.ValidPowers(powerPool).Count > 0)
            {
                uint powerHash = Avalanche(Mix(unchecked((uint)runSeed), (rewardId ?? string.Empty) + ":power"));
                power = ActivePowerOffers.Choose(powerPool, ActivePowerOffers.HeldPower(inventory), powerHash);
            }

            List<ItemRewardCandidate> result = BuildArtifactCandidates(itemPool, inventory, runSeed, rewardId,
                power != null ? MaximumCandidateCount - 1 : MaximumCandidateCount, source);
            if (power != null) result.Add(ItemRewardCandidate.ForItem(power, 0));
            return result.ToArray();
        }

        private static List<ItemRewardCandidate> BuildArtifactCandidates(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory,
            int runSeed,
            string rewardId,
            int count,
            ItemPoolSource source)
        {
            if (itemPool == null || itemPool.Count == 0)
            {
                return new List<ItemRewardCandidate>();
            }

            Dictionary<string, ItemDefinition> activeById = new(StringComparer.Ordinal);
            for (int index = 0; index < itemPool.Count; index++)
            {
                ItemDefinition candidate = itemPool[index];
                if (candidate == null || !candidate.IsValid || !candidate.IsActive ||
                    activeById.ContainsKey(candidate.ItemId))
                {
                    continue;
                }

                activeById.Add(candidate.ItemId, candidate);
            }

            if (activeById.Count == 0)
            {
                return new List<ItemRewardCandidate>();
            }

            List<ItemDefinition> candidates = new(activeById.Values);
            candidates.Sort((left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
            candidates.RemoveAll(candidate => !IsEligible(candidate, inventory));

            uint stateHash = Mix(unchecked((uint)runSeed), rewardId ?? string.Empty);
            foreach (ItemDefinition candidate in candidates)
            {
                int currentStacks = inventory != null ? inventory.GetStackCount(candidate.ItemId) : 0;
                stateHash = Mix(stateHash, candidate.ItemId);
                stateHash = Avalanche(stateHash ^ unchecked((uint)currentStacks));
            }

            List<ItemDefinition> shared = new();
            if (source != ItemPoolSource.None)
            {
                shared = candidates.FindAll(candidate => !candidate.IsInPool(source));
                candidates.RemoveAll(candidate => !candidate.IsInPool(source));
            }

            List<ItemRewardCandidate> result = new(MaximumCandidateCount);
            while (result.Count < count && (candidates.Count > 0 || shared.Count > 0))
            {
                List<ItemDefinition> drawFrom = candidates.Count > 0 ? candidates : shared;
                ItemDefinition selected = ChooseWeighted(drawFrom, inventory, stateHash);
                int currentStacks = inventory != null ? inventory.GetStackCount(selected.ItemId) : 0;
                result.Add(ItemRewardCandidate.ForItem(selected, currentStacks));
                drawFrom.Remove(selected);
                stateHash = Mix(stateHash, selected.ItemId);
                stateHash = Avalanche(stateHash ^ unchecked((uint)result.Count));
            }

            if (result.Count < count)
            {
                result.Add(ItemRewardCandidate.ForHealing(FallbackHealMaxHealthRatio));
            }

            return result;
        }

        public static int GetWeight(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => CommonWeight,
                ItemRarity.Uncommon => UncommonWeight,
                ItemRarity.Rare => RareWeight,
                ItemRarity.Epic => EpicWeight,
                _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, null),
            };
        }

        // Stack-0 (plan 33 §3.7.2): each held stack multiplies the rarity weight by its factor, so duplicates grow rare
        // without a hard limit. An artifact that keeps growing never falls below MinimumStackWeightShare of its base
        // weight; one past its effect cap (maxStacks) weighs 0. Weights are in 1/StackWeightScale of the base.
        public const int StackWeightScale = 1000;
        public const double MinimumStackWeightShare = 0.05d;

        public static double GetStackWeightFactor(ItemRarity rarity)
        {
            return rarity switch
            {
                ItemRarity.Common => 0.75d,
                ItemRarity.Uncommon => 0.7d,
                ItemRarity.Rare => 0.6d,
                ItemRarity.Epic => 0.5d,
                _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, null),
            };
        }

        public static int GetStackWeight(ItemDefinition definition, int heldStacks)
        {
            if (definition == null) return 0;
            if (definition.MaxStacks > 0 && heldStacks >= definition.MaxStacks) return 0;
            int baseWeight = GetWeight(definition.Rarity) * StackWeightScale;
            int floor = (int)Math.Ceiling(baseWeight * MinimumStackWeightShare);
            double weight = baseWeight * Math.Pow(GetStackWeightFactor(definition.Rarity), Math.Max(0, heldStacks));
            return Math.Max(floor, (int)Math.Round(weight));
        }

        public static bool IsEligible(ItemDefinition definition, PlayerInventory inventory)
        {
            if (definition == null || !definition.IsValid || !definition.IsActive)
            {
                return false;
            }

            // Luck-1: an artifact that needs an account unlock is never offered before it (ArtifactUnlocks).
            if (ArtifactUnlocks.IsLocked(definition)) return false;

            int currentStacks = inventory != null ? inventory.GetStackCount(definition.ItemId) : 0;
            // Stack-0: past its effect cap an artifact changes nothing, so it weighs 0.
            if (GetStackWeight(definition, currentStacks) <= 0) return false;
            // Pool-1: an unlimited stat artifact whose every stat is at its overall cap would do nothing.
            return inventory == null || !inventory.AreAllEffectsAtOverallCap(definition);
        }

        public static bool AreAllActiveArtifactsAtMaximum(
            IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory)
        {
            if (itemPool == null || inventory == null)
            {
                return false;
            }

            bool foundActive = false;
            for (int index = 0; index < itemPool.Count; index++)
            {
                ItemDefinition definition = itemPool[index];
                if (definition == null || !definition.IsValid || !definition.IsActive)
                {
                    continue;
                }

                foundActive = true;
                if (IsEligible(definition, inventory))
                {
                    return false;
                }
            }

            return foundActive;
        }

        private static ItemDefinition ChooseWeighted(
            IReadOnlyList<ItemDefinition> candidates,
            PlayerInventory inventory,
            uint stateHash)
        {
            int[] weights = new int[candidates.Count];
            int totalWeight = 0;
            for (int index = 0; index < candidates.Count; index++)
            {
                int heldStacks = inventory != null ? inventory.GetStackCount(candidates[index].ItemId) : 0;
                weights[index] = Run.RunDifficulty.Current.RarityWeight(
                    GetStackWeight(candidates[index], heldStacks), candidates[index].Rarity);
                totalWeight += weights[index];
            }

            // Luck-0: luck makes a rarer artifact likelier (treasure rooms, shops, chests, rare obstacles, rerolls);
            // luck 0 walks the list as before.
            int roll = (int)(stateHash % unchecked((uint)totalWeight));
            int picked = Luck.PickIndex(weights, Luck.RarityRanks(candidates), roll, Luck.Current);
            if (picked >= 0) return candidates[picked];

            throw new InvalidOperationException("A positive item reward weight must select a candidate.");
        }

        private static uint Mix(uint hash, string value)
        {
            const uint fnvPrime = 16777619u;
            hash = hash == 0u ? 2166136261u : hash;
            for (int index = 0; index < value.Length; index++)
            {
                hash ^= value[index];
                hash *= fnvPrime;
            }

            return Avalanche(hash);
        }

        private static uint Avalanche(uint value)
        {
            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;
            return value;
        }
    }
}
