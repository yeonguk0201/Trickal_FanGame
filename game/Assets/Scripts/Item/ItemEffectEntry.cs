using System;
using UnityEngine;

namespace TrickalFanGame.Item
{
    [Serializable]
    public sealed class ItemEffectEntry
    {
        [SerializeField] private ItemEffectType effectType;
        [SerializeField] private float magnitude;
        [SerializeField] private float healthThreshold;
        [SerializeField] private float secondaryMagnitude;
        [SerializeField, Min(0)] private int integerAmount;
        [SerializeField, Min(0f)] private float minimumDistance;
        [SerializeField, Min(0f)] private float maximumDistance;
        [SerializeField, Min(0f)] private float radius;
        [SerializeField, Min(0f)] private float intervalSeconds;
        [SerializeField, Min(0f)] private float spreadAngleDegrees;
        [SerializeField, Min(0f)] private float scaleMultiplier;
        [SerializeField, Min(0f)] private float durationSeconds;

        public ItemEffectType EffectType => effectType;
        public float Magnitude => magnitude;
        public float HealthThreshold => healthThreshold;
        public float SecondaryMagnitude => secondaryMagnitude;
        public int IntegerAmount => integerAmount;
        public float MinimumDistance => minimumDistance;
        public float MaximumDistance => maximumDistance;
        public float Radius => radius;
        public float IntervalSeconds => intervalSeconds;
        public float SpreadAngleDegrees => spreadAngleDegrees;
        public float ScaleMultiplier => scaleMultiplier;
        public float DurationSeconds => durationSeconds;

        public ItemEffectEntry(
            ItemEffectType configuredEffectType,
            float configuredMagnitude = 0f,
            float configuredHealthThreshold = 0f,
            float configuredSecondaryMagnitude = 0f,
            int configuredIntegerAmount = 0,
            float configuredMinimumDistance = 0f,
            float configuredMaximumDistance = 0f,
            float configuredRadius = 0f,
            float configuredIntervalSeconds = 0f,
            float configuredSpreadAngleDegrees = 0f,
            float configuredScaleMultiplier = 0f,
            float configuredDurationSeconds = 0f)
        {
            effectType = configuredEffectType;
            magnitude = configuredMagnitude;
            healthThreshold = configuredHealthThreshold;
            secondaryMagnitude = configuredSecondaryMagnitude;
            integerAmount = configuredIntegerAmount;
            minimumDistance = configuredMinimumDistance;
            maximumDistance = configuredMaximumDistance;
            radius = configuredRadius;
            intervalSeconds = configuredIntervalSeconds;
            spreadAngleDegrees = configuredSpreadAngleDegrees;
            scaleMultiplier = configuredScaleMultiplier;
            durationSeconds = configuredDurationSeconds;
        }

        // Stack-0: a copy with the values ItemEffectStackRule grows; every other field stays.
        public ItemEffectEntry WithStackValues(
            float stackedMagnitude,
            float stackedSecondaryMagnitude,
            float stackedRadius,
            int stackedIntegerAmount,
            float stackedHealthThreshold) =>
            new(effectType, stackedMagnitude, stackedHealthThreshold, stackedSecondaryMagnitude, stackedIntegerAmount,
                minimumDistance, maximumDistance, stackedRadius, intervalSeconds, spreadAngleDegrees, scaleMultiplier,
                durationSeconds);

        public bool TryValidate(out string error)
        {
            if (RequiresMagnitude(effectType) && magnitude <= 0f)
            {
                error = $"{effectType} requires a positive magnitude.";
                return false;
            }

            switch (effectType)
            {
                case ItemEffectType.MoveSpeedPercentBelowHealth:
                    if (healthThreshold <= 0f || healthThreshold > 1f)
                    {
                        error = "MoveSpeedPercentBelowHealth requires a health threshold in (0, 1].";
                        return false;
                    }

                    break;
                case ItemEffectType.MaxHealthDamageAura:
                case ItemEffectType.AttackDamageAura:
                    if (radius <= 0f || intervalSeconds <= 0f)
                    {
                        error = $"{effectType} requires a positive radius and tick interval.";
                        return false;
                    }

                    break;
                case ItemEffectType.HealOnKillEveryN:
                    if (integerAmount <= 0)
                    {
                        error = "HealOnKillEveryN requires a positive kill count.";
                        return false;
                    }

                    break;
                case ItemEffectType.DistanceDamage:
                    if (minimumDistance < 0f || maximumDistance <= minimumDistance)
                    {
                        error = "DistanceDamage requires a non-negative minimum and a greater maximum distance.";
                        return false;
                    }

                    break;
                case ItemEffectType.SplitAfterPierce:
                    if (integerAmount <= 0 || secondaryMagnitude <= 0f || maximumDistance <= 0f ||
                        spreadAngleDegrees <= 0f || scaleMultiplier <= 0f)
                    {
                        error = "SplitAfterPierce requires projectile count, damage multiplier, maximum distance, spread angle, and scale multiplier.";
                        return false;
                    }

                    break;
                case ItemEffectType.SkillProjectileBonusAtSP:
                    if (healthThreshold <= 0f || integerAmount <= 0)
                    {
                        error = "SkillProjectileBonusAtSP requires a positive SP threshold and projectile count.";
                        return false;
                    }

                    break;
                case ItemEffectType.HealOverTimeBelowHealthOnce:
                    if (healthThreshold <= 0f || healthThreshold > 1f || durationSeconds <= 0f)
                    {
                        error = "HealOverTimeBelowHealthOnce requires a health threshold in (0, 1] and a positive duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackHitLightning:
                    if (integerAmount <= 0)
                    {
                        error = "BasicAttackHitLightning requires a positive hit count.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentBossRoomSpeedPercent:
                    if (secondaryMagnitude < 0f)
                    {
                        error = "CurrentBossRoomSpeedPercent requires a non-negative move speed bonus.";
                        return false;
                    }

                    break;
                case ItemEffectType.RegenerateSPHalvesOverTime:
                    if (integerAmount <= 0 || intervalSeconds <= 0f || durationSeconds < intervalSeconds)
                    {
                        error = "RegenerateSPHalvesOverTime requires positive half-SP units, a positive tick " +
                                "interval and a duration of at least one tick.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomCriticalBonus:
                    if (secondaryMagnitude < 0f || secondaryMagnitude > 1f)
                    {
                        error = "CurrentRoomCriticalBonus requires a critical chance bonus within 0..1.";
                        return false;
                    }

                    break;
                case ItemEffectType.SpawnHealthPickups:
                    if (integerAmount <= 0)
                    {
                        error = "SpawnHealthPickups requires a positive pickup count.";
                        return false;
                    }

                    break;
                case ItemEffectType.GainRandomGold:
                    if (integerAmount <= 0 || magnitude < integerAmount)
                    {
                        error = "GainRandomGold requires a positive minimum and a maximum that is not below it.";
                        return false;
                    }

                    break;
                case ItemEffectType.ReduceAndRecoverDamageTaken:
                    if (intervalSeconds <= 0f || durationSeconds <= 0f)
                    {
                        error = "ReduceAndRecoverDamageTaken requires a positive recovery delay and duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackPoison:
                    if (magnitude > 1f || secondaryMagnitude <= 0f || durationSeconds <= 0f ||
                        intervalSeconds <= 0f || integerAmount <= 0)
                    {
                        error = "BasicAttackPoison requires a chance within (0, 1], a positive tick damage ratio, " +
                                "duration and tick interval, and a positive maximum stack count.";
                        return false;
                    }

                    break;
                case ItemEffectType.HealOnLowerGradeSkillEveryN:
                    if (integerAmount <= 0)
                    {
                        error = "HealOnLowerGradeSkillEveryN requires a positive cast count.";
                        return false;
                    }

                    break;
                case ItemEffectType.ExecuteBelowHealth:
                    if (magnitude >= 1f)
                    {
                        error = "ExecuteBelowHealth requires a health ratio within (0, 1).";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackHitExplosion:
                    if (integerAmount <= 0 || radius <= 0f)
                    {
                        error = "BasicAttackHitExplosion requires a positive hit count and radius.";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackBurn:
                    if (magnitude > 1f || secondaryMagnitude <= 0f || durationSeconds <= 0f ||
                        intervalSeconds <= 0f)
                    {
                        error = "BasicAttackBurn requires a chance within (0, 1] and a positive tick damage ratio, " +
                                "duration and tick interval.";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackShock:
                    if (magnitude > 1f || secondaryMagnitude <= 0f || secondaryMagnitude > 1f ||
                        durationSeconds <= 0f || integerAmount <= 0)
                    {
                        error = "BasicAttackShock requires a chance and a slow per stack within (0, 1], a positive " +
                                "duration and a positive maximum stack count.";
                        return false;
                    }

                    break;
                case ItemEffectType.CriticalBonusVsShocked:
                    if (secondaryMagnitude < 0f || secondaryMagnitude > 1f)
                    {
                        error = "CriticalBonusVsShocked requires a critical chance bonus within 0..1.";
                        return false;
                    }

                    break;
                case ItemEffectType.NegateLethalDamageOnce:
                    if (durationSeconds <= 0f)
                    {
                        error = "NegateLethalDamageOnce requires a positive invulnerability duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.KillFrenzy:
                    if (secondaryMagnitude < 0f || integerAmount <= 0 || durationSeconds <= 0f ||
                        intervalSeconds < 0f)
                    {
                        error = "KillFrenzy requires a non-negative attack speed bonus, a positive maximum stack " +
                                "count and duration, and a non-negative cooldown.";
                        return false;
                    }

                    break;
                case ItemEffectType.BounceBetweenEnemies:
                    if (integerAmount <= 0 || radius <= 0f || secondaryMagnitude <= 0f || secondaryMagnitude > 1f ||
                        scaleMultiplier <= 0f || scaleMultiplier > 1f || intervalSeconds <= 0f ||
                        magnitude < 0f || magnitude >= 1f)
                    {
                        error = "BounceBetweenEnemies requires a positive bounce count, search radius and same-enemy " +
                                "delay, same-enemy and other-enemy damage ratios within (0, 1], and a basic attack " +
                                "penalty within [0, 1).";
                        return false;
                    }

                    break;
                case ItemEffectType.SplitOnHit:
                    if (integerAmount != 4 || secondaryMagnitude <= 0f || maximumDistance <= 0f ||
                        scaleMultiplier <= 0f)
                    {
                        error = "SplitOnHit requires four directions, a damage multiplier, a maximum distance and a " +
                                "scale multiplier.";
                        return false;
                    }

                    break;
                case ItemEffectType.WaterStreamAttack:
                    if (secondaryMagnitude < 0f || secondaryMagnitude > 1f)
                    {
                        error = "WaterStreamAttack requires a knockback share within 0..1.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerRoomBlast:
                    if (scaleMultiplier < 1f || secondaryMagnitude <= 0f || integerAmount <= 0 ||
                        durationSeconds <= 0f)
                    {
                        error = "PowerRoomBlast requires a non-boss multiplier of at least 1 and a positive damage " +
                                "bonus, stack limit and duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerProtectiveBlanket:
                    if (integerAmount <= 0 || intervalSeconds <= 0f || durationSeconds <= 0f)
                    {
                        error = "PowerProtectiveBlanket requires a positive heal, heal interval and duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerSmite:
                    if (integerAmount <= 0 || secondaryMagnitude <= 0f || secondaryMagnitude > 1f ||
                        durationSeconds <= 0f)
                    {
                        error = "PowerSmite requires positive shock stacks, a slow within (0, 1] and a duration.";
                        return false;
                    }

                    if ((radius > 0f) != (scaleMultiplier > 0f))
                    {
                        error = "PowerSmite splash needs both a radius and an attack ratio, or neither.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerStunRoomEnemies:
                case ItemEffectType.PowerRoomEnemyVulnerability:
                    if (durationSeconds <= 0f)
                    {
                        error = $"{effectType} requires a positive duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerOverdrive:
                    if (secondaryMagnitude < 0f || scaleMultiplier < 0f || scaleMultiplier >= 1f ||
                        durationSeconds <= 0f)
                    {
                        error = "PowerOverdrive requires a cooldown reduction within [0, 1) and a positive duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomPulseDamage:
                    if (intervalSeconds <= 0f || durationSeconds < intervalSeconds)
                    {
                        error = "CurrentRoomPulseDamage requires a positive interval and a duration of at least one " +
                                "pulse.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomPulseHeal:
                    if (integerAmount <= 0 || intervalSeconds <= 0f || durationSeconds < intervalSeconds)
                    {
                        error = "CurrentRoomPulseHeal requires a positive heal, a positive interval and a duration of " +
                                "at least one pulse.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomEnemyDamageReduction:
                    if (magnitude >= 1f || durationSeconds <= 0f)
                    {
                        error = "CurrentRoomEnemyDamageReduction requires a reduction within (0, 1) and a positive " +
                                "duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomDamageMultiplier:
                    if (magnitude <= 1f)
                    {
                        error = "CurrentRoomDamageMultiplier requires a multiplier above 1.";
                        return false;
                    }

                    break;
                case ItemEffectType.StunAndCutRandomEnemies:
                    if (magnitude >= 1f || integerAmount <= 0 || durationSeconds <= 0f ||
                        secondaryMagnitude < 0f || secondaryMagnitude >= 1f)
                    {
                        error = "StunAndCutRandomEnemies requires a health cut within (0, 1), a positive target count, " +
                                "a positive stun duration and a boss share within [0, 1).";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomPulseSP:
                    if (integerAmount <= 0 || intervalSeconds <= 0f || durationSeconds < intervalSeconds)
                    {
                        error = "CurrentRoomPulseSP requires a positive SP gain, a positive interval and a duration of " +
                                "at least one pulse.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomEnemyPoison:
                    if (integerAmount <= 0 || intervalSeconds <= 0f || durationSeconds < intervalSeconds)
                    {
                        error = "CurrentRoomEnemyPoison requires a positive stack count, a positive interval and a " +
                                "duration of at least one tick.";
                        return false;
                    }

                    break;
                case ItemEffectType.MariDynamite:
                    if (radius <= 0f || integerAmount < 0 || secondaryMagnitude < 0f ||
                        (integerAmount > 0 && secondaryMagnitude <= 0f))
                    {
                        error = "MariDynamite requires a positive radius, a non-negative spark count and a positive " +
                                "spark damage when sparks are thrown.";
                        return false;
                    }

                    break;
                case ItemEffectType.BasicAttackHoneySlow:
                    if (magnitude > 1f || durationSeconds <= 0f)
                    {
                        error = "BasicAttackHoneySlow requires a slow within (0, 1] and a positive duration.";
                        return false;
                    }

                    break;
                case ItemEffectType.ProjectileSpeedFactor:
                    if (magnitude > 1f || secondaryMagnitude <= 0f || secondaryMagnitude > 1f)
                    {
                        error = "ProjectileSpeedFactor requires first and further stack factors within (0, 1].";
                        return false;
                    }

                    break;
                case ItemEffectType.AttackSpeedFactor:
                case ItemEffectType.BasicShotDamageFactor:
                    if (magnitude > 1f)
                    {
                        error = $"{effectType} requires a factor within (0, 1].";
                        return false;
                    }

                    break;
                case ItemEffectType.Luck:
                    if (integerAmount == 0)
                    {
                        error = "Luck requires a non-zero luck amount.";
                        return false;
                    }

                    break;
                case ItemEffectType.PowerOvercharge:
                    if (integerAmount < 0)
                    {
                        error = "PowerOvercharge requires a non-negative acquire charge.";
                        return false;
                    }

                    break;
                case ItemEffectType.UltimateCooldownReductionPercent:
                    if (magnitude >= 1f)
                    {
                        error = "UltimateCooldownReductionPercent requires a reduction within (0, 1).";
                        return false;
                    }

                    break;
                case ItemEffectType.EnhancedDrone:
                    if (intervalSeconds <= 0f || integerAmount <= 0 || secondaryMagnitude < 0f)
                    {
                        error = "EnhancedDrone requires a positive interval, a positive drone count and a " +
                                "non-negative damage share per extra stack.";
                        return false;
                    }

                    break;
                case ItemEffectType.EnhancedDroneStrength:
                    if (intervalSeconds <= 0f)
                    {
                        error = "EnhancedDroneStrength requires a positive interval.";
                        return false;
                    }

                    break;
                case ItemEffectType.CurrentRoomBasicAttackHoming:
                    if (radius <= 0f)
                    {
                        error = "CurrentRoomBasicAttackHoming requires a positive detection range.";
                        return false;
                    }

                    break;
                case ItemEffectType.GainGold:
                case ItemEffectType.CurrentRoomLuckBoost:
                case ItemEffectType.PowerRestoreSP:
                case ItemEffectType.Pierce:
                case ItemEffectType.MaxSP:
                case ItemEffectType.MultiShot:
                    if (integerAmount <= 0)
                    {
                        error = $"{effectType} requires a positive integer amount.";
                        return false;
                    }

                    break;
            }

            error = string.Empty;
            return true;
        }

        private static bool RequiresMagnitude(ItemEffectType type)
        {
            return type != ItemEffectType.Pierce &&
                   type != ItemEffectType.SplitAfterPierce &&
                   type != ItemEffectType.MaxSP &&
                   type != ItemEffectType.SkillProjectileBonusAtSP &&
                   type != ItemEffectType.MultiShot &&
                   type != ItemEffectType.RestoreAllSPWithOvercharge &&
                   type != ItemEffectType.RegenerateSPHalvesOverTime &&
                   type != ItemEffectType.EscapeToFloorStartRoom &&
                   type != ItemEffectType.SpawnHealthPickups &&
                   type != ItemEffectType.Flight &&
                   type != ItemEffectType.DuplicateRoomChestsAndPickups &&
                   type != ItemEffectType.NegateLethalDamageOnce &&
                   type != ItemEffectType.BounceBetweenEnemies &&
                   type != ItemEffectType.SplitOnHit &&
                   type != ItemEffectType.FreeCurrentShopOffers &&
                   type != ItemEffectType.PowerStunRoomEnemies &&
                   type != ItemEffectType.PowerRestoreSP &&
                   type != ItemEffectType.CurrentRoomPulseHeal &&
                   type != ItemEffectType.CurrentRoomPulseSP &&
                   type != ItemEffectType.RevealCurrentFloorMap &&
                   type != ItemEffectType.GainGold &&
                   type != ItemEffectType.TeleportToBossRoom &&
                   type != ItemEffectType.TeleportToGoldiShop &&
                   type != ItemEffectType.RandomStatShift &&
                   type != ItemEffectType.GainPermanentElifRollOnAcquire &&
                   type != ItemEffectType.PowerOvercharge &&
                   type != ItemEffectType.RerollCurrentRoomRewards &&
                   type != ItemEffectType.ReplaceHeldArtifacts &&
                   type != ItemEffectType.GambleBasicStats &&
                   type != ItemEffectType.Luck &&
                   type != ItemEffectType.CurrentRoomLuckBoost;
        }
    }
}
