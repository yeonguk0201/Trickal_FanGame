using System;
using System.Collections.Generic;

namespace TrickalFanGame.Item
{
    public sealed class ItemRewardSelectionState
    {
        private ItemRewardCandidate[] candidates;
        // Reroll-0: rebuilds the cards from a seed key (RunProgress.RerollSeedKey). Null for a selection that cannot
        // be rerolled.
        private Func<string, IReadOnlyList<ItemRewardCandidate>> candidateFactory;

        public ItemRewardSelectionState(string rewardId, IReadOnlyList<ItemRewardCandidate> configuredCandidates)
        {
            if (string.IsNullOrWhiteSpace(rewardId))
            {
                throw new ArgumentException("A reward selection requires a stable reward ID.", nameof(rewardId));
            }

            RewardId = rewardId;
            candidates = Validate(configuredCandidates, nameof(configuredCandidates));
        }

        public string RewardId { get; }
        public IReadOnlyList<ItemRewardCandidate> Candidates => candidates;
        public bool IsCompleted { get; private set; }
        public string SelectedCandidateId { get; private set; }
        public bool CanReroll => !IsCompleted && candidateFactory != null;
        public event Action Rerolled;

        public void ConfigureReroll(Func<string, IReadOnlyList<ItemRewardCandidate>> configuredFactory)
        {
            candidateFactory = configuredFactory;
        }

        // Reroll-0: replaces the cards of a selection not taken yet. A factory that finds no card keeps the old ones.
        public bool TryReroll(string seedKey)
        {
            if (!CanReroll || string.IsNullOrWhiteSpace(seedKey)) return false;
            IReadOnlyList<ItemRewardCandidate> rerolled = candidateFactory(seedKey);
            if (rerolled == null || rerolled.Count == 0) return false;
            candidates = Validate(rerolled, nameof(seedKey));
            Rerolled?.Invoke();
            return true;
        }

        internal bool TryComplete(ItemRewardCandidate selectedCandidate)
        {
            if (IsCompleted || selectedCandidate == null ||
                Array.IndexOf(candidates, selectedCandidate) < 0)
            {
                return false;
            }

            SelectedCandidateId = selectedCandidate.StableId;
            IsCompleted = true;
            return true;
        }

        private static ItemRewardCandidate[] Validate(IReadOnlyList<ItemRewardCandidate> configuredCandidates,
            string parameterName)
        {
            if (configuredCandidates == null || configuredCandidates.Count == 0)
            {
                throw new ArgumentException("A reward selection requires at least one candidate.", parameterName);
            }

            ItemRewardCandidate[] result = new ItemRewardCandidate[configuredCandidates.Count];
            HashSet<string> stableIds = new(StringComparer.Ordinal);
            for (int index = 0; index < configuredCandidates.Count; index++)
            {
                ItemRewardCandidate candidate = configuredCandidates[index];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.StableId) ||
                    !stableIds.Add(candidate.StableId))
                {
                    throw new ArgumentException("Reward candidates must be present and have unique stable IDs.",
                        parameterName);
                }

                result[index] = candidate;
            }

            return result;
        }
    }
}
