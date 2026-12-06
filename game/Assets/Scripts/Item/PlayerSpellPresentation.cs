using TrickalFanGame.Combat;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // Presentation only: plays the cast effects of 앨리스의 타로카드, 앨리스의 가짜마법, 롤렛의 마술도구 and
    // 파스텔빛 소풍 when the spell slot uses them. Game rules stay in PlayerSingleUseEffects; this only reads them.
    // PlayerSpellSlot adds it at runtime.
    [DisallowMultipleComponent]
    public sealed class PlayerSpellPresentation : MonoBehaviour
    {
        private PlayerSpellSlot slot;
        private PlayerSingleUseEffects effects;
        private SpriteRenderer body;
        private PastelPicnicEffect picnic;
        private int cakeTick;

        private void Awake()
        {
            slot = GetComponent<PlayerSpellSlot>();
            effects = GetComponent<PlayerSingleUseEffects>();
            body = GetComponentInChildren<SpriteRenderer>();
        }

        private void OnEnable()
        {
            if (slot != null) slot.ItemUsed += OnItemUsed;
        }

        private void OnDisable()
        {
            if (slot != null) slot.ItemUsed -= OnItemUsed;
            EndPicnic();
        }

        private void OnItemUsed(ItemDefinition used)
        {
            if (!Application.isPlaying || used == null || body == null) return;
            bool picnicStarted = false;
            foreach (ItemEffectEntry effect in used.Effects)
            {
                switch (effect.EffectType)
                {
                    case ItemEffectType.RandomStatShift:
                        TarotCardEffect.Begin(gameObject, body);
                        break;
                    case ItemEffectType.GambleBasicStats:
                        FakeMagicCardsEffect.Begin(gameObject, body);
                        break;
                    case ItemEffectType.ReplaceHeldArtifacts:
                        MagicToolEffect.Begin(gameObject, body);
                        break;
                    case ItemEffectType.CurrentRoomPulseDamage:
                    case ItemEffectType.CurrentRoomPulseHeal:
                    case ItemEffectType.CurrentRoomPulseSP:
                        if (!picnicStarted) BeginPicnic();
                        picnicStarted = true;
                        break;
                }
            }
        }

        private void BeginPicnic()
        {
            // Using it again in the same room restarts the pulses; the floor already laid stays.
            cakeTick = 0;
            if (picnic != null && !picnic.IsEnding) return;
            picnic = PastelPicnicEffect.Begin(gameObject, RoomArea());
        }

        private void Update()
        {
            if (picnic == null) return;
            if (effects == null || !effects.IsPulseActive)
            {
                EndPicnic();
                return;
            }

            // Cakes start falling over the whole room so their landings crowd around the next damage pulse.
            float untilPulse = effects.PulseSecondsToNextDamage;
            int nextTick = effects.PulseDamageDeliveredTicks + 1;
            if (untilPulse < 0f || untilPulse > PastelPicnicEffect.ShowerStartsBeforePulse || nextTick == cakeTick)
                return;
            cakeTick = nextTick;
            picnic.RainCakes();
        }

        private void EndPicnic()
        {
            if (picnic != null) picnic.End();
            picnic = null;
        }

        // Where actors can stand in the current room; the camera view when no room profile is known.
        private Rect RoomArea()
        {
            RoomNode node = effects != null && effects.RoomGraph != null ? effects.RoomGraph.CurrentNode : null;
            if (node != null && node.Profile != null && node.Profile.MovementBounds.width > 0f &&
                node.Profile.MovementBounds.height > 0f)
            {
                Rect local = node.Profile.MovementBounds;
                Vector2 a = node.transform.TransformPoint(local.min), b = node.transform.TransformPoint(local.max);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }

            Camera view = Camera.main;
            if (view != null && view.orthographic)
            {
                float height = view.orthographicSize, width = height * view.aspect;
                Vector3 center = view.transform.position;
                return new Rect(center.x - width, center.y - height, width * 2f, height * 2f);
            }
            return new Rect(transform.position.x - 4f, transform.position.y - 3f, 8f, 6f);
        }
    }
}
