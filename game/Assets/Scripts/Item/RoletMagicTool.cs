using System;
using System.Collections.Generic;
using TrickalFanGame.Room;

namespace TrickalFanGame.Item
{
    // What one use of 롤렛의 마술도구 did to the held artifacts.
    public enum MagicToolOutcome
    {
        None = 0,
        RerollAll = 1,
        StackOne = 2,
    }

    public sealed class MagicToolResult
    {
        public MagicToolResult(MagicToolOutcome outcome, int useIndex, IReadOnlyList<ItemDefinition> before,
            IReadOnlyList<ItemDefinition> after, ItemDefinition stackedOn)
        {
            Outcome = outcome;
            UseIndex = useIndex;
            Before = before ?? Array.Empty<ItemDefinition>();
            After = after ?? Array.Empty<ItemDefinition>();
            StackedOn = stackedOn;
        }

        public MagicToolOutcome Outcome { get; }
        // How many tools were used in this Run before this one.
        public int UseIndex { get; }
        public IReadOnlyList<ItemDefinition> Before { get; }
        public IReadOnlyList<ItemDefinition> After { get; }
        // StackOne: the artifact every stack became. Null for RerollAll.
        public ItemDefinition StackedOn { get; }
    }

    // Magic-1 (plan 33 §3.6, P6): each use picks one of two effects, 50% each.
    // - RerollAll: every held artifact stack is drawn again from every artifact (any rarity, 황금 전용 included,
    //   user decision 2026-12-02). Draws use the reward weights: rarity weight lowered per stack already drawn in the
    //   new build, and an effect-only artifact at its effect cap weighs 0, so 가짜 날개 never comes twice. A stack with
    //   nothing left to draw stays as it was.
    // - StackOne: every stack becomes the artifact of one held stack picked at random (an artifact held more often is
    //   more likely). No limit applies; past an effect cap only the stats keep growing (Stack-0).
    // The result comes from the Run seed and how many tools were used before, so a seed replays the same uses in order.
    public static class RoletMagicTool
    {
        public const string ItemId = "jjangsem-rolet-magic-tool";
        public const uint Salt = 0x524F4C54u;
        public const int RerollAllPercent = 50;

        public static MagicToolResult Roll(int runSeed, int useIndex, IReadOnlyList<ItemDefinition> heldStacks,
            IReadOnlyList<ItemDefinition> artifactPool)
        {
            if (useIndex < 0) throw new ArgumentOutOfRangeException(nameof(useIndex));
            List<ItemDefinition> before = heldStacks != null ? new List<ItemDefinition>(heldStacks) : new();
            if (before.Count == 0) return new MagicToolResult(MagicToolOutcome.None, useIndex, before, before, null);

            uint state = unchecked((uint)FloorGenerator.DeriveSeed(runSeed, useIndex, Salt));
            if (state == 0) state = 0x6D2B79F5u;
            if (Next(ref state, 100) < RerollAllPercent)
                return new MagicToolResult(MagicToolOutcome.RerollAll, useIndex, before,
                    RerollAll(ref state, before, BuildPool(artifactPool)), null);

            ItemDefinition chosen = before[Next(ref state, before.Count)];
            List<ItemDefinition> stacked = new(before.Count);
            for (int index = 0; index < before.Count; index++) stacked.Add(chosen);
            return new MagicToolResult(MagicToolOutcome.StackOne, useIndex, before, stacked, chosen);
        }

        // Every valid active artifact once, in ItemId order so the draw does not depend on list order.
        public static List<ItemDefinition> BuildPool(IReadOnlyList<ItemDefinition> artifactPool)
        {
            Dictionary<string, ItemDefinition> byId = new(StringComparer.Ordinal);
            if (artifactPool != null)
            {
                foreach (ItemDefinition definition in artifactPool)
                {
                    // Luck-1: a locked artifact is not drawn before the account unlocks it (ArtifactUnlocks).
                    if (definition == null || !definition.IsValid || !definition.IsActive ||
                        definition.Kind != ItemKind.Artifact || ArtifactUnlocks.IsLocked(definition) ||
                        byId.ContainsKey(definition.ItemId)) continue;
                    byId.Add(definition.ItemId, definition);
                }
            }

            List<ItemDefinition> pool = new(byId.Values);
            pool.Sort((left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
            return pool;
        }

        private static List<ItemDefinition> RerollAll(ref uint state, List<ItemDefinition> before,
            List<ItemDefinition> pool)
        {
            Dictionary<string, int> drawn = new(StringComparer.Ordinal);
            List<ItemDefinition> after = new(before.Count);
            int[] weights = new int[pool.Count];
            int[] ranks = Luck.RarityRanks(pool);
            int luck = Luck.Current;
            foreach (ItemDefinition original in before)
            {
                long total = 0;
                for (int index = 0; index < pool.Count; index++)
                {
                    drawn.TryGetValue(pool[index].ItemId, out int count);
                    weights[index] = ArtifactRewardSelector.GetStackWeight(pool[index], count);
                    total += weights[index];
                }

                ItemDefinition selected = original;
                if (total > 0)
                {
                    // Luck-0: luck makes a rarer artifact likelier; luck 0 walks the pool as before.
                    long roll = NextLong(ref state, total);
                    int picked = Luck.PickIndex(weights, ranks, roll, luck);
                    if (picked >= 0) selected = pool[picked];
                }

                drawn.TryGetValue(selected.ItemId, out int selectedCount);
                drawn[selected.ItemId] = selectedCount + 1;
                after.Add(selected);
            }

            return after;
        }

        private static int Next(ref uint state, int count) => (int)(Step(ref state) % (uint)count);

        private static long NextLong(ref uint state, long count)
        {
            ulong value = ((ulong)Step(ref state) << 32) | Step(ref state);
            return (long)(value % (ulong)count);
        }

        private static uint Step(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }
}
