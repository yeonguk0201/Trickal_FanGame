using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Item;

namespace TrickalFanGame.Editor
{
    // Honey-1 (plan 35 §2.1): artifacts that only an obstacle drops, like the golden chest exclusives
    // (GoldenChestExclusivePool) but without the chest. Setups that gather every active artifact skip them, so the
    // selection reward pool and the shop stock never offer them; Pool-0 gives them no reward pool.
    public static class ObstacleExclusivePool
    {
        public static readonly IReadOnlyList<string> ItemIds = new[]
        {
            Honey0BeehiveSetup.HoneyPotItemId, // 베니의 꿀단지: only the beehive drops it.
        };

        public static bool IsExclusive(ItemDefinition definition) =>
            definition != null && definition.Kind == ItemKind.Artifact &&
            ItemIds.Contains(definition.ItemId, StringComparer.Ordinal);

        // Kept out of every reward draw: golden chest and obstacle exclusives.
        public static bool IsKeptOutOfRewards(ItemDefinition definition) =>
            GoldenChestExclusivePool.IsExclusive(definition) || IsExclusive(definition);
    }
}
