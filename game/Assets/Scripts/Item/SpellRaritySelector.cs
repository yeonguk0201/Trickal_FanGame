using System;
using System.Collections.Generic;

namespace TrickalFanGame.Item
{
    // Rarity-0 (2026-12-03): every spell draw (chests, rare obstacles, shop spell slots, the game controller reroll)
    // weighs a spell by its rarity with the artifact reward weights (Common 60, Uncommon 25, Rare 12, Epic 3). The
    // split between normal and jjangsem spells stays the caller's own roll.
    public static class SpellRaritySelector
    {
        public static int WeightOf(ItemDefinition spell) =>
            spell != null
                ? Run.RunDifficulty.Current.RarityWeight(ArtifactRewardSelector.GetWeight(spell.Rarity), spell.Rarity)
                : 0;

        // unit in [0, 1), so a caller keeps its own draw count and order.
        public static int PickIndex(IReadOnlyList<ItemDefinition> spells, double unit)
        {
            int total = TotalWeight(spells);
            int roll = Math.Min(total - 1, Math.Max(0, (int)(unit * total)));
            return IndexOfRoll(spells, roll);
        }

        public static int PickIndex(IReadOnlyList<ItemDefinition> spells, uint hash)
        {
            int total = TotalWeight(spells);
            return IndexOfRoll(spells, (int)(hash % (uint)total));
        }

        private static int TotalWeight(IReadOnlyList<ItemDefinition> spells)
        {
            if (spells == null || spells.Count == 0) throw new ArgumentException("There is no spell to pick.");
            int total = 0;
            foreach (ItemDefinition spell in spells) total += WeightOf(spell);
            if (total <= 0) throw new ArgumentException("The spells have no weight.");
            return total;
        }

        // Luck-0: luck makes a rarer spell likelier (Luck.PickIndex); luck 0 walks the list as before.
        private static int IndexOfRoll(IReadOnlyList<ItemDefinition> spells, int roll)
        {
            int[] weights = new int[spells.Count];
            for (int index = 0; index < weights.Length; index++) weights[index] = WeightOf(spells[index]);
            int picked = Luck.PickIndex(weights, Luck.RarityRanks(spells), roll, Luck.Current);
            return picked >= 0 ? picked : spells.Count - 1;
        }
    }
}
