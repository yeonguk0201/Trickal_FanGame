using System;
using System.Collections.Generic;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Chapel
{
    // Chapel-1: the 교단 built into a secret room (RoomGraphAssembler). It dresses the room, places the keeper and
    // owns this Run's chapel rules: 네르's 3택1 (once), 스피키's gift (once), and the expulsion.
    [DisallowMultipleComponent]
    public sealed class ChapelRoom : MonoBehaviour
    {
        [SerializeField] private ChapelKeeper keeper;

        private GeneratedRoomNode node;
        private RunProgress progress;
        private RoomRunState state;
        private IReadOnlyList<ItemDefinition> itemPool = Array.Empty<ItemDefinition>();
        private Func<string, bool> expelFromRoom;
        private Health playerHealth;
        private PlayerSP playerSP;

        public ChapelKeeper Keeper => keeper;
        public ChapelRoomDecor Decor { get; private set; }
        public GameDialogueView Dialogue { get; private set; }
        public ItemRewardSelectionSession SelectionSession { get; private set; }
        public string RoomId => node?.RoomId;
        public ChapelKeeperKind KeeperKind => node != null ? node.ChapelKeeper : ChapelKeeperKind.Nere;
        public RunProgress Progress => progress;
        public string RewardId => BuildRewardId(RoomId);
        public bool HasReceivedGift => state?.HasReceivedChapelGift == true;
        public bool HasStartedSelection => progress?.GetRewardSelection(RewardId) != null;

        public static string BuildRewardId(string roomId) => $"{roomId}:chapel";

        public void ConfigureKeeper(ChapelKeeper configuredKeeper) => keeper = configuredKeeper;

        // expel moves the player out of this room and seals it; it gets this room's ID.
        public void Configure(GeneratedRoomNode configuredNode, RoomPrefab room, ChapelDefinition definition,
            RunProgress configuredProgress, GameDialogueView dialogue, ItemRewardSelectionSession selectionSession,
            IReadOnlyList<ItemDefinition> configuredPool, PlayerMovement player, Func<string, bool> expel)
        {
            Unsubscribe();
            node = configuredNode;
            progress = configuredProgress;
            state = progress?.GetRoomState(node.RoomId);
            Dialogue = dialogue;
            SelectionSession = selectionSession;
            itemPool = configuredPool ?? Array.Empty<ItemDefinition>();
            expelFromRoom = expel;
            playerHealth = player != null ? player.GetComponent<Health>() : null;
            playerSP = player != null ? player.GetComponent<PlayerSP>() : null;
            Decor = ChapelRoomDecor.Build(transform, definition, room);
            if (keeper != null)
            {
                Vector3 position = keeper.transform.localPosition;
                keeper.transform.localPosition = new Vector3(definition.KeeperPosition.x, definition.KeeperPosition.y,
                    position.z);
                keeper.Bind(this);
            }

            Subscribe();
            SynchronizeCompletedSelection();
        }

        private void OnDestroy() => Unsubscribe();

        private void Subscribe()
        {
            if (SelectionSession != null) SelectionSession.Completed += OnSelectionCompleted;
        }

        private void Unsubscribe()
        {
            if (SelectionSession != null) SelectionSession.Completed -= OnSelectionCompleted;
        }

        public bool TryOpenSelection()
        {
            if (KeeperKind != ChapelKeeperKind.Nere || HasReceivedGift || SelectionSession == null) return false;
            if (SelectionSession.TryOpen(itemPool, RewardId, ItemPoolSource.Treasure, out string error)) return true;
            SynchronizeCompletedSelection();
            if (!HasReceivedGift && !string.IsNullOrWhiteSpace(error))
                Debug.LogError($"[ChapelRoom] Could not open 네르's 3택1 '{RewardId}'. {error}", this);
            return false;
        }

        private void OnSelectionCompleted(ItemRewardSelectionState selection, ItemRewardCandidate candidate)
        {
            if (string.Equals(selection?.RewardId, RewardId, StringComparison.Ordinal)) state?.TryMarkChapelGiftReceived();
        }

        private void SynchronizeCompletedSelection()
        {
            if (progress?.GetRewardSelection(RewardId)?.IsCompleted == true) state?.TryMarkChapelGiftReceived();
        }

        public SpeakyGiftResult RollSpeakyGift() => SpeakyGift.Roll(
            SpeakyGift.Seed(progress != null ? progress.RunSeed : 0, RoomId), playerHealth, playerSP, progress);

        public bool TryGiveSpeakyGift(SpeakyGiftResult gift)
        {
            if (KeeperKind != ChapelKeeperKind.Speaky || state == null || !state.TryMarkChapelGiftReceived())
                return false;
            SpeakyGift.Apply(gift, keeper != null ? keeper.gameObject : gameObject, playerHealth, playerSP, progress);
            return true;
        }

        // Two hearts, then out. Shields and invulnerability do not stop it; it can end the Run.
        public void Expel(GameObject source)
        {
            if (playerHealth != null && !playerHealth.IsDead)
            {
                float amount = ChapelKeeper.ExpulsionHearts *
                               (playerHealth.UsesHealthUnits ? HealthUnits.UnitsPerHeart : 1f);
                playerHealth.DrainHealth(amount, new DamageContext(source, DamageSourceType.Environment, amount,
                    sourceDisplayName: ChapelScript.NereName));
                // 2026-12-01 사용자 결정: it lands like an enemy hit — the hurt sound and a light shake.
                CombatSfx.Play(CombatSfxCue.PlayerHurt);
                CameraShake.Play();
            }

            if (playerHealth != null && playerHealth.IsDead) return;
            if (expelFromRoom == null || !expelFromRoom(RoomId))
                Debug.LogError($"[ChapelRoom] Could not throw the player out of the chapel {RoomId}.", this);
        }
    }
}
