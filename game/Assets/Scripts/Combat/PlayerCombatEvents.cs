using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    public readonly struct PlayerEnemyKilledEvent
    {
        public PlayerEnemyKilledEvent(Health target, DamageContext killingBlow)
        {
            Target = target;
            KillingBlow = killingBlow;
        }

        public Health Target { get; }
        public DamageContext KillingBlow { get; }
    }

    public readonly struct PlayerBasicAttackHitEvent
    {
        public PlayerBasicAttackHitEvent(Health target, DamageContext damage, float appliedDamage)
        {
            Target = target;
            Damage = damage;
            AppliedDamage = appliedDamage;
        }

        public Health Target { get; }
        public DamageContext Damage { get; }
        public float AppliedDamage { get; }
    }

    [DisallowMultipleComponent]
    public sealed class PlayerCombatEvents : MonoBehaviour
    {
        private readonly HashSet<int> reportedTargetIds = new();

        public event Action<PlayerEnemyKilledEvent> EnemyKilled;
        public event Action<PlayerBasicAttackHitEvent> BasicAttackHit;
        // Drone-0 (D13): a drone shot hit. 날씨는 맑음 카드 and 폭발 머핀 count these on their own drone counters, apart
        // from the basic attack hits.
        public event Action<PlayerBasicAttackHitEvent> DroneHit;

        internal bool TryReportBasicAttackHit(Health target, DamageContext damage, float appliedDamage)
        {
            if (target == null || target.gameObject == gameObject || appliedDamage <= 0f ||
                damage.Source != gameObject ||
                damage.SourceType is not (DamageSourceType.PlayerAttack or DamageSourceType.PlayerProjectile
                    or DamageSourceType.PlayerDrone))
            {
                return false;
            }

            PlayerBasicAttackHitEvent hit = new(target, damage, appliedDamage);
            if (damage.SourceType == DamageSourceType.PlayerDrone) DroneHit?.Invoke(hit);
            else BasicAttackHit?.Invoke(hit);
            return true;
        }

        internal bool TryReportEnemyKilled(Health target, DamageContext killingBlow)
        {
            // Drone-0 (D14): a drone's kill still clears the room and drops its loot (Health.Died), but kill rewards
            // (코미의 베개, 슈슈슈슉 글러브, heal on kill) do not see it.
            if (target == null || target.gameObject == gameObject || !target.IsDead ||
                killingBlow.Source != gameObject ||
                !IsPlayerDamage(killingBlow.SourceType) ||
                killingBlow.SourceType == DamageSourceType.PlayerDrone ||
                !reportedTargetIds.Add(target.GetInstanceID()))
            {
                return false;
            }

            EnemyKilled?.Invoke(new PlayerEnemyKilledEvent(target, killingBlow));
            return true;
        }

        public static bool IsPlayerDamage(DamageSourceType sourceType)
        {
            return sourceType == DamageSourceType.PlayerProjectile ||
                   sourceType == DamageSourceType.PlayerAttack ||
                   sourceType == DamageSourceType.PlayerSkillExplosion ||
                   sourceType == DamageSourceType.PlayerUltimateImpact ||
                   sourceType == DamageSourceType.PlayerDamageAura ||
                   sourceType == DamageSourceType.PlayerItemLightning ||
                   sourceType == DamageSourceType.PlayerStatusEffect ||
                   sourceType == DamageSourceType.PlayerItemExplosion ||
                   sourceType == DamageSourceType.PlayerPower ||
                   sourceType == DamageSourceType.PlayerSpell ||
                   sourceType == DamageSourceType.PlayerDrone;
        }
    }
}
