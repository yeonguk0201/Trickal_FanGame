using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Item
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStats), typeof(PlayerCombatEvents))]
    public sealed class PlayerBasicAttackLightning : MonoBehaviour
    {
        private PlayerStats stats;
        private PlayerCombatEvents combatEvents;
        private int requiredHitCount;
        private float damageMultiplier;

        public int HitProgress { get; private set; }
        public int TriggerCount { get; private set; }
        // Drone-0 (D13): drone shot hits count apart from the player's basic attack hits, with the same hit count.
        public int DroneHitProgress { get; private set; }
        public int DroneTriggerCount { get; private set; }
        public bool IsConfigured => requiredHitCount > 0 && damageMultiplier > 0f;

        private void Awake()
        {
            stats = GetComponent<PlayerStats>();
            combatEvents = GetComponent<PlayerCombatEvents>();
        }

        private void OnEnable()
        {
            BindEvents();
        }

        private void OnDisable()
        {
            if (combatEvents == null) return;
            combatEvents.BasicAttackHit -= HandleBasicAttackHit;
            combatEvents.DroneHit -= HandleDroneHit;
        }

        public void Configure(int configuredRequiredHitCount, float configuredDamageMultiplier)
        {
            if (IsConfigured || configuredRequiredHitCount <= 0 || configuredDamageMultiplier <= 0f)
            {
                return;
            }

            requiredHitCount = configuredRequiredHitCount;
            damageMultiplier = configuredDamageMultiplier;
            if (stats == null) stats = GetComponent<PlayerStats>();
            BindEvents();
        }

        // Magic-1: the held artifacts are being replaced. The hit progress is kept for a card that stays.
        public void ClearArtifactConfiguration()
        {
            requiredHitCount = 0;
            damageMultiplier = 0f;
        }

        // Stack-0 (날씨는 맑음 카드): a later stack sets the grown hit count and damage. The hit progress is kept.
        public void SetStrength(int configuredRequiredHitCount, float configuredDamageMultiplier)
        {
            if (!IsConfigured || configuredRequiredHitCount <= 0 || configuredDamageMultiplier <= 0f) return;
            requiredHitCount = configuredRequiredHitCount;
            damageMultiplier = configuredDamageMultiplier;
        }

        public int RequiredHitCount => requiredHitCount;
        public float DamageMultiplier => damageMultiplier;

        private void HandleBasicAttackHit(PlayerBasicAttackHitEvent hitEvent)
        {
            if (!IsConfigured || hitEvent.Target == null) return;

            HitProgress++;
            if (HitProgress < requiredHitCount) return;

            HitProgress = 0;
            TriggerCount++;
            Strike(hitEvent.Target);
        }

        private void HandleDroneHit(PlayerBasicAttackHitEvent hitEvent)
        {
            if (!IsConfigured || hitEvent.Target == null) return;

            DroneHitProgress++;
            if (DroneHitProgress < requiredHitCount) return;

            DroneHitProgress = 0;
            DroneTriggerCount++;
            Strike(hitEvent.Target);
        }

        private void Strike(Health target)
        {
            if (target.IsDead) return;
            if (stats == null) stats = GetComponent<PlayerStats>();
            ClearWeatherLightning.Play(target, gameObject);
            target.TakeDamage(new DamageContext(
                gameObject,
                DamageSourceType.PlayerItemLightning,
                stats.AttackDamage,
                damageMultiplier,
                DamageDeliveryType.Direct));
        }

        private void BindEvents()
        {
            if (combatEvents == null) combatEvents = GetComponent<PlayerCombatEvents>();
            if (combatEvents == null) return;
            combatEvents.BasicAttackHit -= HandleBasicAttackHit;
            combatEvents.BasicAttackHit += HandleBasicAttackHit;
            combatEvents.DroneHit -= HandleDroneHit;
            combatEvents.DroneHit += HandleDroneHit;
        }
    }
}
