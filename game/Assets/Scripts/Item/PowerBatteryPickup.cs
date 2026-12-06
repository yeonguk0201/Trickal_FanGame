using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // Battery-1 (plan 33 §3.3): a pushable floor battery that adds one 권능 charge, the base gauge first and then the
    // overcharge (마도공학배터리). Like a heart at full HP it stays on the floor while the player holds no 권능 or the
    // gauge, overcharge included, is full, and is collected once a use makes room.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public sealed class PowerBatteryPickup : MonoBehaviour
    {
        public const string DropId = "battery";
        public const string ArtworkKey = "power-battery";
        public const int DefaultChargeAmount = 1;

        [SerializeField, Min(1)] private int chargeAmount = DefaultChargeAmount;

        private bool isCollected;

        public int ChargeAmount => Mathf.Max(1, chargeAmount);
        public bool IsCollected => isCollected;

        private void OnEnable() => TrickalFanGame.Frontend.GroundShadow.AttachDuringPlay(gameObject);

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = false;
            Rigidbody2D body = GetComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.freezeRotation = true;
            TrickalFanGame.Frontend.UserArtwork.ApplyResourcePickup(GetComponentInChildren<SpriteRenderer>(), ArtworkKey);
        }

        private void OnCollisionEnter2D(Collision2D collision) => TryCollectFrom(collision.collider);

        // Stay keeps a battery the player is already pressing against collectible once a 권능 use makes room.
        private void OnCollisionStay2D(Collision2D collision) => TryCollectFrom(collision.collider);

        public bool TryCollectFrom(Collider2D other)
        {
            PlayerMovement player = other != null ? other.GetComponentInParent<PlayerMovement>() : null;
            return player != null && Collect(player.GetComponent<PlayerPowerSlot>());
        }

        public bool CanCollect(PlayerPowerSlot slot)
        {
            if (isCollected || slot == null || !slot.HasPower || slot.IsAtCapacity) return false;
            Health health = slot.GetComponent<Health>();
            return health == null || !health.IsDead;
        }

        public bool Collect(PlayerPowerSlot slot)
        {
            if (!CanCollect(slot) || slot.AddCharge(ChargeAmount) <= 0) return false;
            isCollected = true;
            TrickalFanGame.Audio.CombatSfx.Play(TrickalFanGame.Audio.CombatSfxCue.BatteryPickup);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
            return true;
        }
    }
}
