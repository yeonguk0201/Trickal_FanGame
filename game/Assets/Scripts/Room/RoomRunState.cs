using System;
using System.Collections.Generic;

namespace TrickalFanGame.Room
{
    public sealed class RoomRunState
    {
        public RoomRunState(string roomId) => RoomId = roomId;
        public string RoomId { get; }
        public bool HasVisited { get; private set; }
        public bool IsCleared { get; private set; }
        public bool HasClaimedArtifact { get; private set; }
        public int CompletedWaveCount { get; private set; }
        public bool HasGrantedClearReward { get; private set; }
        // Variant-0: the room's elite drops its reward once per Run, even if an escaped fight brings it back.
        public bool HasGrantedEliteReward { get; private set; }
        // Drop-0: champion slots (wave * 256 + spawn index) whose kill already rolled its drop this Run.
        public IReadOnlyCollection<int> RewardedChampionSlots => rewardedChampionSlots;
        private readonly HashSet<int> rewardedChampionSlots = new();
        public bool IsKeyLockOpen { get; private set; }
        // Reroll-0 (리스티의 게임 컨트롤러): how many times this room's rewards were rerolled. Every reroll of the room
        // seeds from it, so a revisit or a floor rebuild shows the same rerolled rewards.
        public int RerollCount { get; private set; }
        public IReadOnlyCollection<string> DestroyedObstacleIds => destroyedObstacleIds;
        private readonly HashSet<string> destroyedObstacleIds = new(StringComparer.Ordinal);
        public IReadOnlyCollection<string> RemovedTrapIds => removedTrapIds;
        private readonly HashSet<string> removedTrapIds = new(StringComparer.Ordinal);
        // Secret rooms only: neighbor room IDs whose hidden passage is open on both sides.
        public IReadOnlyCollection<string> OpenedSecretPassages => openedSecretPassages;
        private readonly HashSet<string> openedSecretPassages = new(StringComparer.Ordinal);
        public bool IsSecretDiscovered => HasVisited || openedSecretPassages.Count > 0;
        // Chapel-1: the 교단 keeper already gave this Run's gift (네르's 3택1 taken, or 스피키's gift or prank).
        public bool HasReceivedChapelGift { get; private set; }
        // Chest-0: chests placed in this room during the Run, by room-local chest ID.
        public IReadOnlyCollection<ChestRunState> Chests => chests.Values;
        private readonly Dictionary<string, ChestRunState> chests = new(StringComparer.Ordinal);
        public event Action Changed;

        public ChestRunState GetChest(string chestId) =>
            !string.IsNullOrWhiteSpace(chestId) && chests.TryGetValue(chestId, out ChestRunState chest) ? chest : null;

        // The first build of a chest records it; later builds of the room get the stored record and its state. A chest
        // ID keeps its kind for the whole Run.
        public ChestRunState RegisterChest(string chestId, ChestKind kind)
        {
            if (!StableRoomId.TryValidate(chestId, "Chest", out string error))
                throw new ArgumentException(error, nameof(chestId));
            if (!Enum.IsDefined(typeof(ChestKind), kind))
                throw new ArgumentOutOfRangeException(nameof(kind),
                    $"Chest '{chestId}' has an undefined kind {(int)kind}.");
            if (chests.TryGetValue(chestId, out ChestRunState existing))
            {
                if (existing.Kind != kind)
                    throw new InvalidOperationException(
                        $"Room '{RoomId}' chest '{chestId}' is {existing.Kind} and cannot become {kind}.");
                return existing;
            }

            ChestRunState chest = new(chestId, kind);
            chests.Add(chestId, chest);
            Changed?.Invoke();
            return chest;
        }

        public bool TryRecordChestPosition(string chestId, UnityEngine.Vector2 localPosition)
        {
            ChestRunState chest = GetChest(chestId);
            if (chest == null || chest.HasPosition) return false;
            chest.HasPosition = true;
            chest.LocalPosition = localPosition;
            return true;
        }

        public bool TryRecordChestContentSeed(string chestId, int contentSeed)
        {
            ChestRunState chest = GetChest(chestId);
            if (chest == null || chest.HasContentSeed) return false;
            chest.HasContentSeed = true;
            chest.ContentSeed = contentSeed;
            return true;
        }

        public bool TryRecordChestForcedItem(string chestId)
        {
            ChestRunState chest = GetChest(chestId);
            if (chest == null || chest.ForcesItem) return false;
            chest.ForcesItem = true;
            return true;
        }

        public bool TryOpenChest(string chestId)
        {
            ChestRunState chest = GetChest(chestId);
            if (chest == null || !chest.IsClosed) return false;
            chest.IsOpened = true;
            Changed?.Invoke();
            return true;
        }

        // Leaving the floor: every unopened chest of the room is gone for the rest of the Run.
        public int DiscardClosedChests()
        {
            int discarded = 0;
            foreach (ChestRunState chest in chests.Values)
            {
                if (!chest.IsClosed) continue;
                chest.IsDiscarded = true;
                discarded++;
            }

            if (discarded > 0) Changed?.Invoke();
            return discarded;
        }

        public bool IsSecretPassageOpen(string neighborRoomId) =>
            !string.IsNullOrWhiteSpace(neighborRoomId) && openedSecretPassages.Contains(neighborRoomId);

        public bool TryOpenSecretPassage(string neighborRoomId)
        {
            if (string.IsNullOrWhiteSpace(neighborRoomId) || !openedSecretPassages.Add(neighborRoomId)) return false;
            Changed?.Invoke();
            return true;
        }

        // Entering the secret room with no passage open (by pit) opens every hidden passage it has, so the player
        // is never trapped inside.
        public bool TryOpenSecretPassages(IEnumerable<string> neighborRoomIds)
        {
            bool opened = false;
            foreach (string neighborRoomId in neighborRoomIds)
                opened |= !string.IsNullOrWhiteSpace(neighborRoomId) && openedSecretPassages.Add(neighborRoomId);
            if (opened) Changed?.Invoke();
            return opened;
        }

        public void MarkVisited()
        {
            if (HasVisited) return;
            HasVisited = true;
            Changed?.Invoke();
        }

        public void MarkCleared()
        {
            if (HasVisited && IsCleared) return;
            HasVisited = true;
            IsCleared = true;
            Changed?.Invoke();
        }

        public void MarkPreCleared()
        {
            if (IsCleared) return;
            IsCleared = true;
            Changed?.Invoke();
        }

        public bool TryMarkChapelGiftReceived()
        {
            if (HasReceivedChapelGift) return false;
            HasVisited = true;
            HasReceivedChapelGift = true;
            Changed?.Invoke();
            return true;
        }

        public void MarkArtifactClaimed()
        {
            if (HasVisited && HasClaimedArtifact) return;
            HasVisited = true;
            HasClaimedArtifact = true;
            Changed?.Invoke();
        }

        public bool TryMarkWaveCompleted(int waveNumber)
        {
            if (waveNumber <= CompletedWaveCount) return false;
            if (waveNumber != CompletedWaveCount + 1)
                throw new InvalidOperationException(
                    $"Room '{RoomId}' cannot complete wave {waveNumber} after wave {CompletedWaveCount}.");

            HasVisited = true;
            CompletedWaveCount = waveNumber;
            Changed?.Invoke();
            return true;
        }

        // 그건 내 잔상: an escaped Encounter restarts from its first wave on the next entry. A cleared room never resets.
        public bool ResetEncounterProgress()
        {
            if (IsCleared || CompletedWaveCount == 0) return false;
            CompletedWaveCount = 0;
            Changed?.Invoke();
            return true;
        }

        public bool IsObstacleDestroyed(string obstacleId) =>
            !string.IsNullOrWhiteSpace(obstacleId) && destroyedObstacleIds.Contains(obstacleId);

        public bool TryMarkObstacleDestroyed(string obstacleId)
        {
            if (string.IsNullOrWhiteSpace(obstacleId) || !destroyedObstacleIds.Add(obstacleId)) return false;
            HasVisited = true;
            Changed?.Invoke();
            return true;
        }

        // Trap-0: a 거미줄 a bomb removed stays removed. Traps that are obstacles (불, 가시 돌, 독버섯) are kept as
        // destroyed obstacles instead.
        public bool IsTrapRemoved(string trapId) =>
            !string.IsNullOrWhiteSpace(trapId) && removedTrapIds.Contains(trapId);

        public bool TryMarkTrapRemoved(string trapId)
        {
            if (string.IsNullOrWhiteSpace(trapId) || !removedTrapIds.Add(trapId)) return false;
            HasVisited = true;
            Changed?.Invoke();
            return true;
        }

        public bool TryMarkClearRewardGranted()
        {
            if (HasGrantedClearReward) return false;
            HasVisited = true;
            HasGrantedClearReward = true;
            Changed?.Invoke();
            return true;
        }

        public bool TryMarkEliteRewardGranted()
        {
            if (HasGrantedEliteReward) return false;
            HasVisited = true;
            HasGrantedEliteReward = true;
            Changed?.Invoke();
            return true;
        }

        public bool TryMarkChampionRewardRolled(int slot)
        {
            if (slot < 0 || !rewardedChampionSlots.Add(slot)) return false;
            HasVisited = true;
            Changed?.Invoke();
            return true;
        }

        // Returns the index of this reroll (0 for the first) and counts it.
        public int RecordReroll()
        {
            HasVisited = true;
            int index = RerollCount++;
            Changed?.Invoke();
            return index;
        }

        public bool TryOpenKeyLock()
        {
            if (IsKeyLockOpen) return false;
            IsKeyLockOpen = true;
            Changed?.Invoke();
            return true;
        }
    }
}
