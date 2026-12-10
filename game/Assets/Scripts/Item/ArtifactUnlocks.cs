using System;
using System.Collections.Generic;

namespace TrickalFanGame.Item
{
    // Luck-1 (docs/plans/active/34-luck-plan.md L10): some artifacts stay out of every reward draw until the account unlocks them.
    // Until then they come only from their own source (the clover and the flower from the Field-0 secret rooms). Every
    // artifact draw (ArtifactRewardSelector, 롤렛의 마술도구) skips a locked one, so unlocking only flips this check and
    // the artifacts join the pools they are already listed in. The account unlock store comes with Field-0; until then
    // nothing is unlocked.
    public static class ArtifactUnlocks
    {
        public const string CloverId = "artifact-ui-four-leaf-clover";
        public const string FlowerId = "artifact-faded-flower";

        // Artifacts that need an account unlock before rewards may offer them.
        public static readonly IReadOnlyList<string> LockedUntilUnlocked = new[] { CloverId, FlowerId };

        private static Func<string, bool> unlockedProvider;

        public static bool RequiresUnlock(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (string lockedId in LockedUntilUnlocked)
                if (string.Equals(lockedId, itemId, StringComparison.Ordinal)) return true;
            return false;
        }

        public static bool IsUnlocked(string itemId) =>
            !RequiresUnlock(itemId) || (unlockedProvider != null && unlockedProvider(itemId));

        public static bool IsLocked(ItemDefinition definition) =>
            definition != null && !IsUnlocked(definition.ItemId);

        // Field-0 sets the account unlock store here; Editor verification sets a stand-in (null locks them again).
        public static void SetUnlockedProvider(Func<string, bool> provider) => unlockedProvider = provider;
    }
}
