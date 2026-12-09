using System;
using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Character;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrickalFanGame.Chapel
{
    // Chapel-1: 네르 (or 스피키 imitating her) standing in the 교단. Like the shopkeeper she is drawn at the player's
    // size with a solid body, greets the player in a speech bubble, and E opens a conversation in the dialogue box.
    // 네르 then offers a 3택1 of artifacts once; 스피키 gives a small consumable or plays a prank once.
    // Attacking her counts any hit the player aims (basic attack, shot, skill, ultimate, bomb): 네르 takes two hearts
    // and throws the player out of the 교단 for the rest of the Run; 스피키 only complains until Chapel-2 adds her fight.
    // Passive damage (lightning, auras, status ticks, room-wide spells) does not count.
    [RequireComponent(typeof(Collider2D), typeof(Health))]
    public sealed class ChapelKeeper : MonoBehaviour
    {
        public const string BodyObjectName = "Body";
        public const string HurtboxObjectName = "Hurtbox";
        public const string PortraitObjectName = "Portrait";
        public const float PortraitWorldSize = 1.254f;
        // Chapel-1 (2026-11-30 사용자 결정): attacking 네르 costs two hearts.
        public const int ExpulsionHearts = 2;
        public const float HurtLineSeconds = 1.6f;

        [SerializeField] private SpriteRenderer portrait;
        [SerializeField] private TextMeshPro prompt;
        [SerializeField] private NpcSpeechBubble speechBubble;

        private ChapelRoom owner;
        private Health hurtHealth;
        private bool isPlayerInside;
        private PlayerActionState playerActionState;
        private Health presentPlayerHealth;
        private Action pendingAfterDialogue;
        private int pendingAfterFrame = -1;
        private float hurtLineUntil;
        private bool isExpelling;
        // Who an unbound keeper shows (the ground shadow review renders the Prefab without a chapel).
        private ChapelKeeperKind unboundKind;

        public SpriteRenderer Portrait => portrait;
        public TextMeshPro Prompt => prompt;
        public NpcSpeechBubble SpeechBubble => speechBubble;
        public ChapelRoom Owner => owner;
        public ChapelKeeperKind Kind => owner != null ? owner.KeeperKind : unboundKind;
        public bool IsExpelling => isExpelling;
        public int AttackCount { get; private set; }

        public bool CanInteract => isPlayerInside && owner != null && owner.Dialogue != null && !isExpelling &&
                                   !owner.Dialogue.IsOpen && !owner.Dialogue.WasClosedThisFrame &&
                                   owner.SelectionSession?.IsOpen != true && pendingAfterDialogue == null &&
                                   Time.timeScale > 0f && (presentPlayerHealth == null || !presentPlayerHealth.IsDead) &&
                                   (playerActionState == null || playerActionState.CanTransition);

        public void ConfigureVisuals(SpriteRenderer configuredPortrait, TextMeshPro configuredPrompt,
            NpcSpeechBubble configuredSpeechBubble)
        {
            portrait = configuredPortrait;
            prompt = configuredPrompt;
            speechBubble = configuredSpeechBubble;
        }

        private void OnEnable() => GroundShadow.AttachDuringPlay(gameObject);

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            EnsureHurtHealth();
            ApplyLook();
        }

        private void OnDestroy()
        {
            if (hurtHealth != null) hurtHealth.DamageResolved -= OnDamaged;
        }

        public void Bind(ChapelRoom configuredOwner)
        {
            owner = configuredOwner;
            EnsureHurtHealth();
            ApplyLook();
            RefreshPrompt();
        }

        // Editor previews only: shows this unbound keeper as the given keeper.
        public void ShowForPreview(ChapelKeeperKind kind)
        {
            unboundKind = kind;
            ApplyLook();
        }

        private void EnsureHurtHealth()
        {
            if (hurtHealth != null) return;
            hurtHealth = GetComponent<Health>();
            hurtHealth.DamageResolved -= OnDamaged;
            hurtHealth.DamageResolved += OnDamaged;
        }

        private void ApplyLook()
        {
            UserArtwork.ApplyPickup(portrait, ChapelScript.ArtworkKey(Kind));
            if (portrait == null || portrait.sprite == null) return;
            portrait.sortingOrder = NpcPresentation.BodySortingOrder;
            Vector2 size = portrait.sprite.bounds.size;
            float longerSide = Mathf.Max(size.x, size.y);
            if (longerSide > 0f) portrait.transform.localScale = Vector3.one * (PortraitWorldSize / longerSide);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
            if (player == null) return;
            SetPlayerPresence(true, player.GetComponent<Health>(), player.GetComponent<PlayerActionState>());
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.GetComponentInParent<PlayerMovement>() != null) SetPlayerPresence(false, null, null);
        }

        public void SetPlayerPresence(bool inside, Health health, PlayerActionState actionState)
        {
            isPlayerInside = inside;
            presentPlayerHealth = inside ? health : null;
            playerActionState = inside ? actionState : null;
            RefreshPrompt();
        }

        private void Update()
        {
            RunPendingAfterDialogue();
            if (hurtLineUntil > 0f && Time.unscaledTime >= hurtLineUntil)
            {
                hurtLineUntil = 0f;
                RefreshPrompt();
            }

            if (!isPlayerInside) return;
            RefreshPrompt();
            if (Keyboard.current?.eKey.wasPressedThisFrame == true) TryTalk();
        }

        // What follows a conversation (the 3택1, 스피키's gift, the expulsion) waits one frame, so the key that closed
        // the box cannot also pick a card or reopen the conversation.
        public void RunPendingAfterDialogue()
        {
            if (pendingAfterDialogue == null || Time.frameCount <= pendingAfterFrame) return;
            Action action = pendingAfterDialogue;
            pendingAfterDialogue = null;
            action();
            RefreshPrompt();
        }

        private void QueueAfterDialogue(Action action)
        {
            pendingAfterDialogue = action;
            pendingAfterFrame = Time.frameCount;
        }

        public bool TryTalk()
        {
            if (!CanInteract) return false;
            List<DialogueLine> lines = new();
            Action after = null;
            if (owner.HasReceivedGift)
            {
                lines.Add(Line(Kind == ChapelKeeperKind.Speaky ? ChapelScript.SpeakyAfterGift : ChapelScript.NereAfterGift));
            }
            else if (Kind == ChapelKeeperKind.Nere)
            {
                if (owner.HasStartedSelection) lines.Add(Line(ChapelScript.NereChooseAgain));
                else foreach (string text in ChapelScript.NereIntro) lines.Add(Line(text));
                after = () => owner.TryOpenSelection();
            }
            else
            {
                SpeakyGiftResult gift = owner.RollSpeakyGift();
                foreach (string text in ChapelScript.SpeakyIntro) lines.Add(Line(text));
                lines.Add(Line(ChapelScript.GiftLine(gift)));
                after = () => owner.TryGiveSpeakyGift(gift);
            }

            bool shown = owner.Dialogue.TryShow(lines, after != null ? () => QueueAfterDialogue(after) : null);
            RefreshPrompt();
            return shown;
        }

        private DialogueLine Line(string text, string faceKey = null)
        {
            Sprite face = (faceKey != null ? UserArtwork.Load(faceKey) : null) ??
                          UserArtwork.Load(ChapelScript.DialogueArtworkKey(Kind)) ??
                          UserArtwork.Load(ChapelScript.ArtworkKey(Kind));
            return new DialogueLine(ChapelScript.KeeperName(Kind), face, text);
        }

        private void OnDamaged(DamageContext context, DamageResult result)
        {
            // She never falls: every hit is only a signal, and her health is restored right away.
            hurtHealth.ResetHealth();
            if (!IsAimedPlayerDamage(context.SourceType)) return;
            ReportAttack();
        }

        public static bool IsAimedPlayerDamage(DamageSourceType sourceType) => sourceType is
            DamageSourceType.PlayerAttack or DamageSourceType.PlayerProjectile or
            DamageSourceType.PlayerSkillExplosion or DamageSourceType.PlayerUltimateImpact or
            DamageSourceType.PlayerBomb or DamageSourceType.PlayerItemExplosion;

        // Also called by the verification, which has no physics hits in Edit Mode.
        public void ReportAttack()
        {
            if (owner == null || isExpelling) return;
            AttackCount++;
            if (Kind == ChapelKeeperKind.Speaky)
            {
                // Chapel-2 (docs/plans/active/32-chapel-plan.md) turns this into the 스피키 fight.
                hurtLineUntil = Time.unscaledTime + HurtLineSeconds;
                speechBubble?.Show(ChapelScript.SpeakyHurt);
                return;
            }

            isExpelling = true;
            pendingAfterDialogue = null;
            owner.Dialogue?.Close(false);
            owner.SelectionSession?.TryCancel();
            List<DialogueLine> lines = new();
            for (int i = 0; i < ChapelScript.NereExpulsion.Length; i++)
                lines.Add(Line(ChapelScript.NereExpulsion[i], ChapelScript.NereExpulsionArtworkKey(i)));
            if (owner.Dialogue == null || !owner.Dialogue.TryShow(lines, () => QueueAfterDialogue(FinishExpulsion)))
                FinishExpulsion();
            RefreshPrompt();
        }

        private void FinishExpulsion()
        {
            owner.Expel(gameObject);
            isExpelling = false;
        }

        private void RefreshPrompt()
        {
            if (prompt != null)
            {
                prompt.text = ChapelScript.TalkPrompt;
                prompt.gameObject.SetActive(CanInteract);
            }

            if (speechBubble == null) return;
            if (hurtLineUntil > 0f) return;
            bool talking = owner != null && owner.Dialogue != null && owner.Dialogue.IsOpen;
            if (isPlayerInside && !talking && !isExpelling && owner?.SelectionSession?.IsOpen != true)
                speechBubble.Show(ChapelScript.Greeting(Kind));
            else
                speechBubble.Hide();
        }
    }
}
