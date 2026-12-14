using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Item;
using UnityEngine;

namespace TrickalFanGame.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public sealed class PlayerStats : MonoBehaviour
    {
        [Header("Base Stats")]
        [Tooltip("Half-heart units. 2 units = 1 heart.")]
        [SerializeField, Min(1f)] private float baseMaxHealth = 10f;
        [SerializeField, Min(0.01f)] private float baseAttackDamage = 10f;
        [SerializeField, Min(0f)] private float baseMoveSpeed = 5f;
        [SerializeField, Min(0.01f)] private float baseAttackSpeed = 1f;
        [SerializeField, Range(0f, 1f)] private float baseCriticalChance = 0.05f;
        [SerializeField, Min(1f)] private float baseCriticalDamageMultiplier = 1.5f;

        private Health health;
        private float maxHealthBonus;
        private float flatAttackDamageBonus;
        private float attackDamagePercentBonus;
        private float currentRoomAttackDamagePercentBonus;
        // Single-use spells own this source, so the legacy spell refresh never overwrites it.
        private float singleUseRoomAttackDamagePercentBonus;
        private float singleUseRoomCriticalDamageBonus;
        private float singleUseRoomCriticalChanceBonus;
        private float singleUseRoomAttackSpeedPercentBonus;
        private float singleUseRoomMoveSpeedPercentBonus;
        // Jjangsem-2 (이성의 끈): final multiplier of player damage in the room it was used in. 1 = none.
        private float singleUseRoomDamageMultiplier = 1f;
        private float attackSpeedPercentBonus;
        private float currentRoomAttackSpeedPercentBonus;
        private float criticalChanceBonus;
        private float skillDamagePercentBonus;
        private float moveSpeedBonus;
        private float moveSpeedPercentBonus;
        private float moveSpeedPenaltyPercent;
        private float moveSpeedPenaltyKept = 1f;
        private float currentRoomMoveSpeedPercentBonus;
        private float moveSpeedPercentBelowHealthBonus;
        private float moveSpeedHealthThreshold;
        private int additionalProjectileCount;
        private int lowerGradeSkillProjectileBonus;
        private int lowerGradeSkillSPThreshold;
        private int pierceCount;
        private float healOnKill;
        private float healOnKillMaxHealthPercent;
        private float periodicKillHealAmount;
        private int periodicKillHealInterval;
        private int periodicKillHealProgress;
        private float distanceDamageBonus;
        private float distanceDamageMinimum;
        private float distanceDamageMaximum;
        private ProjectileSplitSettings projectileSplitSettings;
        private float projectileSpeedPercentBonus;
        private float playerSizePercentBonus;
        private float basicAttackDamagePercentBonus;
        private float basicAttackDamagePenaltyPercent;
        private float ultimateDamagePercentBonus;
        private float projectileLifetimePercentBonus;
        private float projectileSizePercentBonus;
        private PoisonSettings basicAttackPoison;
        private ProjectileBounceSettings projectileBounce;
        private BurnSettings basicAttackBurn;
        private ShockSettings basicAttackShock;
        // Honey-1 (베니의 꿀단지): the hit slow, and the shot speed factor applied after the Pool-1 shot speed clamp.
        private HoneySettings basicAttackHoney;
        private float projectileSpeedFactor = 1f;
        // Shotgun-0 (엘프식 산탄총): the final attack speed factor and the damage of each basic attack shot.
        private float attackSpeedFactor = 1f;
        private float basicShotDamageFactor = 1f;
        private int burnSourceCount;
        private float criticalDamageBonus;
        private float statusTickDamagePercentBonus;
        private float executeHealthThreshold;
        private float burningTargetDirectDamagePercent;
        private float debuffedTargetDirectDamagePercent;
        private float ultimateCooldownMultiplier = 1f;
        private float shockedTargetSkillDamagePercent;
        private float shockedTargetCriticalDamageBonus;
        private float shockedTargetCriticalChanceBonus;
        // 슈슈슈슉 글러브: bonuses that last only while its kill stacks are up.
        private float killFrenzyBasicAttackDamagePercent;
        private float killFrenzyAttackSpeedPercent;
        private float killFrenzyKnockbackPercent;
        // 교주의 권능 (Power-1): timed bonuses the 권능 effects own (팝핀 스타, 급발진).
        private float powerAttackDamagePercentBonus;
        private float powerAttackSpeedPercentBonus;
        private float powerMoveSpeedPercentBonus;
        // Spell-6 (앨리스의 타로카드): Run-long signed steps. Unlike item bonuses they may be negative.
        private float tarotAttackDamagePercent;
        private float tarotAttackSpeedPercent;
        private float tarotMoveSpeedPercent;
        private float tarotRangePercent;
        private float tarotShotSpeedPercent;
        private float tarotCriticalChance;
        private float tarotCriticalDamage;
        // FakeMagic-0 (앨리스의 가짜마법): Run-long signed shares, kept apart from the tarot. Only this share may pass the
        // overall caps up to the fake magic caps below, and critical chance past 100% (plan 33 §3.8, B안).
        private float fakeMagicAttackDamagePercent;
        private float fakeMagicAttackSpeedPercent;
        private float fakeMagicMoveSpeedPercent;
        private float fakeMagicRangePercent;
        private float fakeMagicShotSpeedPercent;
        private float fakeMagicCriticalChance;
        private float fakeMagicCriticalDamage;
        // Spell-6 (에슈르의 마도서): basic attack homing in the room the spell was used in.
        private ProjectileHomingSettings singleUseRoomHoming;

        public float MaxHealth => baseMaxHealth * Run.RunDifficulty.Current.startingHealth + maxHealthBonus;
        public float AttackDamage =>
            (baseAttackDamage + flatAttackDamageBonus) *
            Mathf.Max(0f, 1f + attackDamagePercentBonus + powerAttackDamagePercentBonus + tarotAttackDamagePercent +
                     fakeMagicAttackDamagePercent);
        public float SkillDamageMultiplier => 1f + skillDamagePercentBonus;
        // Pool-2 (블랑셰의 유리 파랑새): the high-grade skill adds its own bonus to the skill damage bonus.
        public float UltimateDamageMultiplier => SkillDamageMultiplier + ultimateDamagePercentBonus;
        // Exclusive-0: the high-grade skill cooldown scale from items (1 = unchanged).
        public float UltimateCooldownMultiplier => ultimateCooldownMultiplier;
        // Pool-2: the basic attack penalty stops here, so a basic attack keeps at least a fifth of its damage.
        public const float MaximumBasicAttackDamagePenalty = 0.8f;
        public float BasicAttackDamagePenalty =>
            Mathf.Min(basicAttackDamagePenaltyPercent, MaximumBasicAttackDamagePenalty);
        // Passive-2: PlayerBodySize turns this into the look, the hurtbox and the fixed feet.
        public float PlayerSizeMultiplier => 1f + playerSizePercentBonus;

        // Trap-0: a 거미줄 under the feet scales the final speed (EnvironmentSlow).
        // Pool-1: the speed from items and buffs stays between MinimumMoveSpeedMultiplier and
        // MaximumMoveSpeedMultiplier of the base speed; the 거미줄 slow applies after the clamp.
        // FakeMagic-0: the fake magic share (a share of the base speed) is added after that clamp and may reach
        // MaximumFakeMagicMoveSpeedMultiplier; the same floor still holds.
        public float MoveSpeed => Mathf.Clamp(
                Mathf.Clamp(
                    (baseMoveSpeed + moveSpeedBonus) *
                    Mathf.Max(0f, 1f + moveSpeedPercentBonus - moveSpeedPenaltyPercent +
                        currentRoomMoveSpeedPercentBonus + singleUseRoomMoveSpeedPercentBonus +
                        powerMoveSpeedPercentBonus + tarotMoveSpeedPercent +
                        (IsBelowMoveSpeedHealthThreshold ? moveSpeedPercentBelowHealthBonus : 0f)),
                    baseMoveSpeed * MinimumMoveSpeedMultiplier,
                    baseMoveSpeed * MaximumMoveSpeedMultiplier) +
                baseMoveSpeed * fakeMagicMoveSpeedPercent,
                baseMoveSpeed * MinimumMoveSpeedMultiplier,
                baseMoveSpeed * MaximumFakeMagicMoveSpeedMultiplier) *
            EnvironmentSlow.MultiplierOf(this);
        public float AttackSpeed => baseAttackSpeed *
            Mathf.Clamp(
                Mathf.Clamp(1f + attackSpeedPercentBonus + currentRoomAttackSpeedPercentBonus +
                            singleUseRoomAttackSpeedPercentBonus + killFrenzyAttackSpeedPercent +
                            powerAttackSpeedPercentBonus + tarotAttackSpeedPercent,
                    MinimumAttackSpeedMultiplier, MaximumAttackSpeedMultiplier) + fakeMagicAttackSpeedPercent,
                MinimumAttackSpeedMultiplier, MaximumFakeMagicAttackSpeedMultiplier) * attackSpeedFactor;
        // Shotgun-0: the share of the final attack speed left by 엘프식 산탄총 (1 = unchanged). It applies after the
        // clamps, so the cost stays the same share at the cap; the drone divides it back out (D22).
        public float AttackSpeedFactor => attackSpeedFactor;
        // Shotgun-0: the damage of each basic attack shot the player fires (1 = unchanged). Not the drone's.
        public float BasicShotDamageFactor => basicShotDamageFactor;

        // Pool-1: overall caps, so pure-stat artifacts can stack without limit and still not break the game.
        // Critical chance stops at 100%, health at the 15-heart ceiling (Health), basic shot size at
        // ProjectileSizing.MaximumPlayerBasicSizeMultiplier. Attack damage and critical damage have no cap.
        public const float MaximumAttackSpeedMultiplier = 5f;
        public const float MinimumAttackSpeedMultiplier = 0.01f;
        public const float MinimumMoveSpeedMultiplier = 0.1f;
        public const float MaximumMoveSpeedMultiplier = 2f;
        public const float MinimumProjectileSpeedMultiplier = 0.6f;
        public const float MaximumProjectileSpeedMultiplier = 2f;
        // FakeMagic-0 (B안): the other sources stop at the caps above; only the fake magic share goes on to these.
        public const float MaximumFakeMagicAttackSpeedMultiplier = 7f;
        public const float MaximumFakeMagicMoveSpeedMultiplier = 2.5f;
        public const float MaximumFakeMagicProjectileSpeedMultiplier = 2.5f;
        private const float CapTolerance = 0.0001f;

        // Pool-1: whether one more of this effect would change nothing because its stat already sits at the overall
        // cap. Only lasting bonuses count (artifacts, tarot); room, spell and power buffs end, so they never hide
        // an artifact from a reward. Effects without an overall cap are never capped.
        // FakeMagic-0: the fake magic share is lasting too. More of a stat also changes nothing once the fake magic
        // share lifts the total to its own cap (critical chance: to a sure critical).
        public bool IsAtOverallCap(ItemEffectType effectType)
        {
            float criticalChance = baseCriticalChance + criticalChanceBonus + tarotCriticalChance;
            float attackSpeed = 1f + attackSpeedPercentBonus + tarotAttackSpeedPercent;
            float moveSpeed = (baseMoveSpeed + moveSpeedBonus) *
                              (1f + moveSpeedPercentBonus - moveSpeedPenaltyPercent + tarotMoveSpeedPercent);
            float shotSpeed = 1f + projectileSpeedPercentBonus + tarotShotSpeedPercent;
            return effectType switch
            {
                ItemEffectType.CriticalChance =>
                    criticalChance >= 1f - CapTolerance ||
                    Mathf.Min(1f, criticalChance) + fakeMagicCriticalChance >= 1f - CapTolerance,
                ItemEffectType.AttackSpeedPercent =>
                    attackSpeed >= MaximumAttackSpeedMultiplier - CapTolerance ||
                    attackSpeed + fakeMagicAttackSpeedPercent >= MaximumFakeMagicAttackSpeedMultiplier - CapTolerance,
                ItemEffectType.MoveSpeedPercent =>
                    moveSpeed >= baseMoveSpeed * MaximumMoveSpeedMultiplier - CapTolerance ||
                    moveSpeed + baseMoveSpeed * fakeMagicMoveSpeedPercent >=
                    baseMoveSpeed * MaximumFakeMagicMoveSpeedMultiplier - CapTolerance,
                ItemEffectType.ProjectileSpeedPercent =>
                    shotSpeed >= MaximumProjectileSpeedMultiplier - CapTolerance ||
                    shotSpeed + fakeMagicShotSpeedPercent >=
                    MaximumFakeMagicProjectileSpeedMultiplier - CapTolerance,
                ItemEffectType.ProjectileSizePercent =>
                    1f + projectileSizePercentBonus >= ProjectileSizing.MaximumPlayerBasicSizeMultiplier - CapTolerance,
                ItemEffectType.MaxHealthFlat =>
                    MaxHealth >= HealthUnits.MaximumHealthAndShieldUnits - CapTolerance,
                // At 15 hearts of health there is no room left for any shield.
                ItemEffectType.ShieldGainBonus =>
                    MaxHealth >= HealthUnits.MaximumHealthAndShieldUnits - CapTolerance,
                _ => false,
            };
        }
        public float BasicAttackRoomDamageMultiplier => Mathf.Max(0f,
            1f + basicAttackDamagePercentBonus + currentRoomAttackDamagePercentBonus +
            singleUseRoomAttackDamagePercentBonus + killFrenzyBasicAttackDamagePercent - BasicAttackDamagePenalty);
        // FakeMagic-0: the other sources stop at 100%; the fake magic share may pass it. The shown value can exceed
        // 100% while a hit is simply always critical (DamageContext clamps); the excess does not become critical damage.
        public float CriticalChance =>
            Mathf.Max(0f, Mathf.Clamp01(baseCriticalChance + criticalChanceBonus + singleUseRoomCriticalChanceBonus +
                                        tarotCriticalChance) + fakeMagicCriticalChance);
        public float CriticalDamageMultiplier =>
            Mathf.Max(1f, baseCriticalDamageMultiplier + criticalDamageBonus + singleUseRoomCriticalDamageBonus +
                          tarotCriticalDamage + fakeMagicCriticalDamage);
        public int ProjectileCount => 1 + additionalProjectileCount;
        public int PierceCount => pierceCount;
        public float HealOnKill => healOnKill;
        public float HealOnKillMaxHealthPercent => healOnKillMaxHealthPercent;
        public float HealOnKillAmount => healOnKill +
            (health != null
                ? health.GetMaxHealthRatioAmount(healOnKillMaxHealthPercent)
                : MaxHealth * healOnKillMaxHealthPercent);
        public float PeriodicKillHealAmount => periodicKillHealAmount;
        public int PeriodicKillHealInterval => periodicKillHealInterval;
        public int PeriodicKillHealProgress => periodicKillHealProgress;
        public ProjectileSplitSettings ProjectileSplitSettings => projectileSplitSettings;
        // Range-0: basic attack travel distance = flight time × shot speed.
        // 앨리스의 타로카드 may lower range, never below MinimumTarotMultiplier. Shot speed stays between
        // MinimumProjectileSpeedMultiplier and MaximumProjectileSpeedMultiplier (Pool-1).
        // FakeMagic-0: the fake magic share is added after the clamp and may reach
        // MaximumFakeMagicProjectileSpeedMultiplier; range keeps only its floor.
        // Honey-1: 베니의 꿀단지 multiplies the result and may take it under the floor (no limit, plan 35 D20).
        public float ProjectileSpeedMultiplier =>
            Mathf.Clamp(
                Mathf.Clamp(1f + projectileSpeedPercentBonus + tarotShotSpeedPercent,
                    MinimumProjectileSpeedMultiplier, MaximumProjectileSpeedMultiplier) + fakeMagicShotSpeedPercent,
                MinimumProjectileSpeedMultiplier, MaximumFakeMagicProjectileSpeedMultiplier) * projectileSpeedFactor;
        public float ProjectileSpeedFactor => projectileSpeedFactor;
        public float ProjectileLifetimeMultiplier =>
            Mathf.Max(MinimumTarotMultiplier,
                1f + projectileLifetimePercentBonus + tarotRangePercent + fakeMagicRangePercent);
        public const float MinimumTarotMultiplier = 0.1f;
        public ProjectileHomingSettings BasicAttackHoming => singleUseRoomHoming;
        // Passive-0 §4.1: scales the basic attack shot's look and collision radius together, never its damage.
        public float ProjectileSizeMultiplier =>
            Mathf.Min(1f + projectileSizePercentBonus, ProjectileSizing.MaximumPlayerBasicSizeMultiplier);
        public PoisonSettings BasicAttackPoison => basicAttackPoison;
        // Passive-3 (칸타의 팽이): basic attack shots bounce between enemies.
        public ProjectileBounceSettings ProjectileBounce => projectileBounce;
        // Passive-4 (샤샤의 항아리): the basic attack is a water stream instead of shots. PlayerWaterStream fires it.
        public bool HasWaterStream { get; private set; }
        public BurnSettings BasicAttackBurn => basicAttackBurn;
        public ShockSettings BasicAttackShock => basicAttackShock;
        public HoneySettings BasicAttackHoney => basicAttackHoney;
        // Added to the tick damage of every status effect the player applies (앗따검, 탐욕의 반지).
        public float StatusTickDamagePercentBonus => statusTickDamagePercentBonus;
        public float ExecuteHealthThreshold => executeHealthThreshold;
        public ProjectileHitEffects BasicAttackHitEffects => new(true, basicAttackPoison, basicAttackBurn,
            basicAttackShock, statusTickDamagePercentBonus, killFrenzyKnockbackPercent, basicAttackHoney);
        // Obstacle-7: whether the player holds a burn artifact (활활 불타활, 불타는 가지). Their burn effect calls
        // AddBurnSource.
        public bool HasBurnSource
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (DevelopmentForceBurnSource) return true;
#endif
                return burnSourceCount > 0;
            }
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: the player counts as holding a burn artifact.
        public static bool DevelopmentForceBurnSource { get; set; }
#endif
        public bool IsBelowMoveSpeedHealthThreshold =>
            moveSpeedPercentBelowHealthBonus > 0f && health != null && !health.IsDead &&
            (health.CurrentHealth <= health.MaxHealth * moveSpeedHealthThreshold ||
             Mathf.Approximately(health.CurrentHealth, health.MaxHealth * moveSpeedHealthThreshold));

        private void Awake()
        {
            health = GetComponent<Health>();
            health.EnableHealthUnits();
            // Game rule: the player's current health and shield together stop at 15 hearts.
            health.SetHealthAndShieldLimit(HealthUnits.MaximumHealthAndShieldUnits);
            health.SetMaxHealth(MaxHealth, true);
        }

        public void AddMaxHealth(float amount, bool healAddedAmount)
        {
            if (amount <= 0)
            {
                return;
            }

            maxHealthBonus += amount;
            if (!IsRebuildingArtifacts) health.SetMaxHealth(MaxHealth, healAddedAmount);
        }

        // Magic-1 (롤렛의 마술도구): only PlayerInventory adds artifact bonuses here, so replacing the held artifacts
        // clears every artifact share and PlayerInventory applies the new stacks again. Tarot, 권능, room and spell
        // bonuses are not artifact shares and stay. Health is not touched until the end, so the current health is
        // only cut when the new maximum is lower, and a higher maximum heals the difference like an acquisition.
        public bool IsRebuildingArtifacts { get; private set; }

        public void BeginArtifactRebuild()
        {
            IsRebuildingArtifacts = true;
            maxHealthBonus = 0f;
            flatAttackDamageBonus = 0f;
            attackDamagePercentBonus = 0f;
            attackSpeedPercentBonus = 0f;
            criticalChanceBonus = 0f;
            skillDamagePercentBonus = 0f;
            moveSpeedBonus = 0f;
            moveSpeedPercentBonus = 0f;
            moveSpeedPenaltyPercent = 0f;
            moveSpeedPenaltyKept = 1f;
            moveSpeedPercentBelowHealthBonus = 0f;
            moveSpeedHealthThreshold = 0f;
            additionalProjectileCount = 0;
            lowerGradeSkillProjectileBonus = 0;
            lowerGradeSkillSPThreshold = 0;
            pierceCount = 0;
            healOnKill = 0f;
            healOnKillMaxHealthPercent = 0f;
            periodicKillHealAmount = 0f;
            periodicKillHealInterval = 0;
            distanceDamageBonus = 0f;
            distanceDamageMinimum = 0f;
            distanceDamageMaximum = 0f;
            projectileSplitSettings = default;
            projectileSpeedPercentBonus = 0f;
            playerSizePercentBonus = 0f;
            basicAttackDamagePercentBonus = 0f;
            basicAttackDamagePenaltyPercent = 0f;
            ultimateDamagePercentBonus = 0f;
            projectileLifetimePercentBonus = 0f;
            projectileSizePercentBonus = 0f;
            basicAttackPoison = default;
            projectileBounce = default;
            basicAttackBurn = default;
            basicAttackShock = default;
            basicAttackHoney = default;
            projectileSpeedFactor = 1f;
            attackSpeedFactor = 1f;
            basicShotDamageFactor = 1f;
            burnSourceCount = 0;
            criticalDamageBonus = 0f;
            statusTickDamagePercentBonus = 0f;
            executeHealthThreshold = 0f;
            burningTargetDirectDamagePercent = 0f;
            debuffedTargetDirectDamagePercent = 0f;
            ultimateCooldownMultiplier = 1f;
            shockedTargetSkillDamagePercent = 0f;
            shockedTargetCriticalDamageBonus = 0f;
            shockedTargetCriticalChanceBonus = 0f;
            killFrenzyBasicAttackDamagePercent = 0f;
            killFrenzyAttackSpeedPercent = 0f;
            killFrenzyKnockbackPercent = 0f;
            HasWaterStream = false;
            if (health != null) health.SetShieldGainBonus(0f);
        }

        public void EndArtifactRebuild()
        {
            if (!IsRebuildingArtifacts) return;
            IsRebuildingArtifacts = false;
            if (health != null) health.SetMaxHealth(MaxHealth, true);
        }

        public void AddAttackDamage(float amount)
        {
            flatAttackDamageBonus = Mathf.Max(0f, flatAttackDamageBonus + amount);
        }

        public void AddAttackDamagePercent(float amount)
        {
            attackDamagePercentBonus = Mathf.Max(0f, attackDamagePercentBonus + amount);
        }

        public void AddAttackSpeedPercent(float amount)
        {
            attackSpeedPercentBonus = Mathf.Max(0f, attackSpeedPercentBonus + amount);
        }

        public void AddMoveSpeedPercent(float amount)
        {
            moveSpeedPercentBonus = Mathf.Max(0f, moveSpeedPercentBonus + amount);
        }

        // Stack-0: move speed penalties multiply (two x0.8 keep 64%), so one penalty is unchanged and more never reach
        // zero. The total joins the other move speed percentages as 1 - kept share.
        public void AddMoveSpeedPenaltyPercent(float amount)
        {
            if (amount <= 0f) return;
            moveSpeedPenaltyKept *= 1f - Mathf.Clamp01(amount);
            moveSpeedPenaltyPercent = 1f - moveSpeedPenaltyKept;
        }

        public void SetCurrentRoomAttackDamagePercent(float amount)
        {
            currentRoomAttackDamagePercentBonus = Mathf.Max(0f, amount);
        }

        public void SetSingleUseRoomAttackDamagePercent(float amount)
        {
            singleUseRoomAttackDamagePercentBonus = Mathf.Max(0f, amount);
        }

        public void SetSingleUseRoomCritical(float damage, float chance)
        {
            singleUseRoomCriticalDamageBonus = Mathf.Max(0f, damage);
            singleUseRoomCriticalChanceBonus = Mathf.Max(0f, chance);
        }

        public void SetSingleUseRoomSpeedPercent(float attackSpeed, float moveSpeed)
        {
            singleUseRoomAttackSpeedPercentBonus = Mathf.Max(0f, attackSpeed);
            singleUseRoomMoveSpeedPercentBonus = Mathf.Max(0f, moveSpeed);
        }

        public float SingleUseRoomDamageMultiplier => singleUseRoomDamageMultiplier;

        public void SetSingleUseRoomDamageMultiplier(float multiplier)
        {
            singleUseRoomDamageMultiplier = Mathf.Max(1f, multiplier);
        }

        // 이성의 끈 doubles basic attacks, skills and artifact damage (lightning, aura, explosion). 권능 damage, status
        // ticks, bombs and jjangsem spell pulses are left out.
        public static bool IsRoomDamageMultiplierSource(DamageSourceType sourceType) => sourceType is
            DamageSourceType.PlayerProjectile or DamageSourceType.PlayerAttack or DamageSourceType.PlayerDrone or
            DamageSourceType.PlayerSkillExplosion or DamageSourceType.PlayerUltimateImpact or
            DamageSourceType.PlayerDamageAura or DamageSourceType.PlayerItemLightning or
            DamageSourceType.PlayerItemExplosion;

        public void SetPowerBonuses(float attackDamage, float attackSpeed, float moveSpeed)
        {
            powerAttackDamagePercentBonus = Mathf.Max(0f, attackDamage);
            powerAttackSpeedPercentBonus = Mathf.Max(0f, attackSpeed);
            powerMoveSpeedPercentBonus = Mathf.Max(0f, moveSpeed);
        }

        public void SetSingleUseRoomHoming(float coefficient, float detectionRange)
        {
            singleUseRoomHoming = new ProjectileHomingSettings(coefficient, detectionRange);
        }

        // 앨리스의 타로카드: adds one signed step for the rest of the Run.
        public void AddTarotStep(TarotStat stat, float amount)
        {
            switch (stat)
            {
                case TarotStat.AttackDamage: tarotAttackDamagePercent += amount; break;
                case TarotStat.AttackSpeed: tarotAttackSpeedPercent += amount; break;
                case TarotStat.MoveSpeed: tarotMoveSpeedPercent += amount; break;
                case TarotStat.Range: tarotRangePercent += amount; break;
                case TarotStat.ShotSpeed: tarotShotSpeedPercent += amount; break;
                case TarotStat.CriticalChance: tarotCriticalChance += amount; break;
                case TarotStat.CriticalDamage: tarotCriticalDamage += amount; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }

        public float GetTarotStep(TarotStat stat) => stat switch
        {
            TarotStat.AttackDamage => tarotAttackDamagePercent,
            TarotStat.AttackSpeed => tarotAttackSpeedPercent,
            TarotStat.MoveSpeed => tarotMoveSpeedPercent,
            TarotStat.Range => tarotRangePercent,
            TarotStat.ShotSpeed => tarotShotSpeedPercent,
            TarotStat.CriticalChance => tarotCriticalChance,
            TarotStat.CriticalDamage => tarotCriticalDamage,
            _ => 0f,
        };

        // 앨리스의 가짜마법: adds one signed share for the rest of the Run, apart from the tarot steps.
        public void AddFakeMagicStep(TarotStat stat, float amount)
        {
            switch (stat)
            {
                case TarotStat.AttackDamage: fakeMagicAttackDamagePercent += amount; break;
                case TarotStat.AttackSpeed: fakeMagicAttackSpeedPercent += amount; break;
                case TarotStat.MoveSpeed: fakeMagicMoveSpeedPercent += amount; break;
                case TarotStat.Range: fakeMagicRangePercent += amount; break;
                case TarotStat.ShotSpeed: fakeMagicShotSpeedPercent += amount; break;
                case TarotStat.CriticalChance: fakeMagicCriticalChance += amount; break;
                case TarotStat.CriticalDamage: fakeMagicCriticalDamage += amount; break;
                default: throw new System.ArgumentOutOfRangeException(nameof(stat), stat, null);
            }
        }

        public float GetFakeMagicStep(TarotStat stat) => stat switch
        {
            TarotStat.AttackDamage => fakeMagicAttackDamagePercent,
            TarotStat.AttackSpeed => fakeMagicAttackSpeedPercent,
            TarotStat.MoveSpeed => fakeMagicMoveSpeedPercent,
            TarotStat.Range => fakeMagicRangePercent,
            TarotStat.ShotSpeed => fakeMagicShotSpeedPercent,
            TarotStat.CriticalChance => fakeMagicCriticalChance,
            TarotStat.CriticalDamage => fakeMagicCriticalDamage,
            _ => 0f,
        };

        public void SetCurrentRoomAttackSpeedPercent(float amount)
        {
            currentRoomAttackSpeedPercentBonus = Mathf.Max(0f, amount);
        }

        public void SetCurrentRoomMoveSpeedPercent(float amount)
        {
            currentRoomMoveSpeedPercentBonus = Mathf.Max(0f, amount);
        }

        public void AddCriticalChance(float amount)
        {
            criticalChanceBonus = Mathf.Max(0f, criticalChanceBonus + amount);
        }

        public void AddSkillDamagePercent(float amount)
        {
            skillDamagePercentBonus = Mathf.Max(0f, skillDamagePercentBonus + amount);
        }

        public void AddMoveSpeed(float amount)
        {
            moveSpeedBonus = Mathf.Max(0f, moveSpeedBonus + amount);
        }

        public void AddMoveSpeedPercentBelowHealth(float amount, float healthThreshold)
        {
            if (amount <= 0f || healthThreshold <= 0f || healthThreshold > 1f)
            {
                return;
            }

            moveSpeedPercentBelowHealthBonus += amount;
            moveSpeedHealthThreshold = Mathf.Max(moveSpeedHealthThreshold, healthThreshold);
        }

        public void AddProjectiles(int amount)
        {
            additionalProjectileCount = Mathf.Max(0, additionalProjectileCount + amount);
        }

        public void AddLowerGradeSkillProjectileBonus(int amount, int spThreshold)
        {
            if (amount <= 0 || spThreshold <= 0)
            {
                return;
            }

            lowerGradeSkillProjectileBonus += amount;
            lowerGradeSkillSPThreshold = lowerGradeSkillSPThreshold == 0
                ? spThreshold
                : Mathf.Min(lowerGradeSkillSPThreshold, spThreshold);
        }

        public int GetLowerGradeSkillProjectileBonus(int currentSP)
        {
            return lowerGradeSkillSPThreshold > 0 && currentSP >= lowerGradeSkillSPThreshold
                ? lowerGradeSkillProjectileBonus
                : 0;
        }

        public void AddPierce(int amount)
        {
            pierceCount = Mathf.Max(0, pierceCount + amount);
        }

        public void AddHealOnKill(float amount)
        {
            healOnKill = Mathf.Max(0f, healOnKill + amount);
        }

        public void AddHealOnKillMaxHealthPercent(float amount)
        {
            healOnKillMaxHealthPercent = Mathf.Max(0f, healOnKillMaxHealthPercent + amount);
        }

        // The first stack sets the kill interval and heal amount; each later stack lowers the interval by one kill.
        public void AddPeriodicKillHeal(float amount, int killInterval)
        {
            if (amount <= 0f || killInterval <= 0)
            {
                return;
            }

            if (periodicKillHealInterval == 0)
            {
                periodicKillHealAmount = amount;
                periodicKillHealInterval = killInterval;
                return;
            }

            periodicKillHealInterval = Mathf.Max(1, periodicKillHealInterval - 1);
        }

        // Stack-0 (코미의 베개): a later stack sets the grown heal and kill interval. The kill progress is kept.
        public void SetPeriodicKillHeal(float amount, int killInterval)
        {
            if (periodicKillHealInterval == 0 || amount <= 0f || killInterval <= 0) return;
            periodicKillHealAmount = amount;
            periodicKillHealInterval = killInterval;
        }

        public float RegisterKillAndGetHealAmount()
        {
            float amount = HealOnKillAmount;
            if (periodicKillHealInterval <= 0)
            {
                return amount;
            }

            periodicKillHealProgress++;
            if (periodicKillHealProgress >= periodicKillHealInterval)
            {
                periodicKillHealProgress = 0;
                amount += periodicKillHealAmount;
            }

            return amount;
        }

        public void AddDistanceDamage(float maximumBonus, float minimumDistance, float maximumDistance)
        {
            if (maximumBonus <= 0f || minimumDistance < 0f || maximumDistance <= minimumDistance)
            {
                return;
            }

            distanceDamageBonus += maximumBonus;
            distanceDamageMinimum = minimumDistance;
            distanceDamageMaximum = maximumDistance;
        }

        public void AddProjectileSpeedPercent(float amount)
        {
            projectileSpeedPercentBonus = Mathf.Max(0f, projectileSpeedPercentBonus + amount);
        }

        public void AddProjectileLifetimePercent(float amount)
        {
            projectileLifetimePercentBonus = Mathf.Max(0f, projectileLifetimePercentBonus + amount);
        }

        public void AddProjectileSizePercent(float amount)
        {
            projectileSizePercentBonus = Mathf.Max(0f, projectileSizePercentBonus + amount);
        }

        // Passive-2: a Run-long bonus that joins the room bonuses of the basic attack multiplier.
        public void AddBasicAttackDamagePercent(float amount)
        {
            basicAttackDamagePercentBonus = Mathf.Max(0f, basicAttackDamagePercentBonus + amount);
        }

        public void AddBasicAttackDamagePenaltyPercent(float amount)
        {
            basicAttackDamagePenaltyPercent = Mathf.Max(0f, basicAttackDamagePenaltyPercent + amount);
        }

        public void AddUltimateDamagePercent(float amount)
        {
            ultimateDamagePercentBonus = Mathf.Max(0f, ultimateDamagePercentBonus + amount);
        }

        // Pool-2: the player's bonus on every shield gain lives on Health, where shields are gained.
        public void AddShieldGainBonus(float amount)
        {
            if (amount > 0f) health.SetShieldGainBonus(health.ShieldGainBonus + amount);
        }

        public void AddPlayerSizePercent(float amount)
        {
            playerSizePercentBonus = Mathf.Max(0f, playerSizePercentBonus + amount);
        }

        public void AddBurnSource() => burnSourceCount++;

        public void EnableWaterStream() => HasWaterStream = true;

        // The first stack sets the bounce; each later stack adds one bounce. Every stack costs basicAttackDamagePenalty
        // (the total stops at MaximumBasicAttackDamagePenalty).
        public void AddProjectileBounce(
            int bounceCount,
            float searchRadius,
            float otherEnemyDamageRatio,
            float repeatDamageRatio,
            float sameTargetDelaySeconds,
            float basicAttackDamagePenalty)
        {
            bool firstStack = !projectileBounce.IsEnabled;
            ProjectileBounceSettings configured = firstStack
                ? new ProjectileBounceSettings(bounceCount, searchRadius, otherEnemyDamageRatio, repeatDamageRatio,
                    sameTargetDelaySeconds)
                : projectileBounce.WithBounceCount(projectileBounce.BounceCount + 1);
            if (!configured.IsEnabled)
            {
                return;
            }

            projectileBounce = configured;
            AddBasicAttackDamagePenaltyPercent(basicAttackDamagePenalty);
        }

        public void AddCriticalDamage(float amount)
        {
            criticalDamageBonus = Mathf.Max(0f, criticalDamageBonus + amount);
        }

        public void AddStatusTickDamagePercent(float amount)
        {
            statusTickDamagePercentBonus = Mathf.Max(0f, statusTickDamagePercentBonus + amount);
        }

        public void AddExecuteHealthThreshold(float healthRatio)
        {
            executeHealthThreshold = Mathf.Clamp01(Mathf.Max(executeHealthThreshold, healthRatio));
        }

        public void AddBurningTargetDirectDamagePercent(float amount)
        {
            burningTargetDirectDamagePercent = Mathf.Max(0f, burningTargetDirectDamagePercent + amount);
        }

        public void AddDebuffedTargetDirectDamagePercent(float amount)
        {
            debuffedTargetDirectDamagePercent = Mathf.Max(0f, debuffedTargetDirectDamagePercent + amount);
        }

        // Each source multiplies, so stacked reductions never reach a zero cooldown. One source stops at
        // MaximumUltimateCooldownReduction (에르핀의 지팡이 at 30 stacks, G7).
        public const float MaximumUltimateCooldownReduction = 0.95f;

        public void AddUltimateCooldownReduction(float amount)
        {
            ultimateCooldownMultiplier *= 1f - Mathf.Clamp(amount, 0f, MaximumUltimateCooldownReduction);
        }

        // Stack-0: one source grew from previous to current, so its share of the product changes.
        public void ReplaceUltimateCooldownReduction(float previous, float current)
        {
            float before = 1f - Mathf.Clamp(previous, 0f, MaximumUltimateCooldownReduction);
            float after = 1f - Mathf.Clamp(current, 0f, MaximumUltimateCooldownReduction);
            if (before > 0f) ultimateCooldownMultiplier *= after / before;
        }

        public void AddShockedTargetSkillDamagePercent(float amount)
        {
            shockedTargetSkillDamagePercent = Mathf.Max(0f, shockedTargetSkillDamagePercent + amount);
        }

        public void AddShockedTargetCriticalBonus(float damage, float chance)
        {
            shockedTargetCriticalDamageBonus = Mathf.Max(0f, shockedTargetCriticalDamageBonus + damage);
            shockedTargetCriticalChanceBonus = Mathf.Max(0f, shockedTargetCriticalChanceBonus + chance);
        }

        public void SetKillFrenzyBonus(float basicAttackDamage, float attackSpeed, float knockback)
        {
            killFrenzyBasicAttackDamagePercent = Mathf.Max(0f, basicAttackDamage);
            killFrenzyAttackSpeedPercent = Mathf.Max(0f, attackSpeed);
            killFrenzyKnockbackPercent = Mathf.Max(0f, knockback);
        }

        // Sources of the same status effect add their chances (up to 100%); the other values follow the latest one.
        public void AddBasicAttackBurn(
            float chance,
            float tickDamageRatio,
            float durationSeconds,
            float intervalSeconds)
        {
            BurnSettings configured = new(
                basicAttackBurn.Chance + Mathf.Max(0f, chance),
                tickDamageRatio,
                durationSeconds,
                intervalSeconds);
            if (configured.IsEnabled)
            {
                basicAttackBurn = configured;
            }
        }

        public void AddBasicAttackShock(float chance, float slowPerStack, float durationSeconds, int maximumStacks)
        {
            ShockSettings configured = new(
                basicAttackShock.Chance + Mathf.Max(0f, chance),
                slowPerStack,
                durationSeconds,
                maximumStacks);
            if (configured.IsEnabled)
            {
                basicAttackShock = configured;
            }
        }

        // Honey-1: the slow adds up across sources (one artifact grows it per stack); the latest duration wins.
        public void AddBasicAttackHoneySlow(float slow, float durationSeconds)
        {
            HoneySettings configured = new(basicAttackHoney.Slow + slow, durationSeconds);
            if (configured.IsEnabled) basicAttackHoney = configured;
        }

        public void MultiplyProjectileSpeedFactor(float factor)
        {
            if (factor > 0f) projectileSpeedFactor *= factor;
        }

        public void MultiplyAttackSpeedFactor(float factor)
        {
            if (factor > 0f) attackSpeedFactor *= factor;
        }

        public void MultiplyBasicShotDamageFactor(float factor)
        {
            if (factor > 0f) basicShotDamageFactor *= factor;
        }

        // Bonuses that depend on the target's status when the hit lands. Only direct player hits gain them;
        // status ticks, auras and bombs do not.
        public DamageContext ApplyTargetBonuses(Health target, DamageContext context)
        {
            // 이성의 끈 is a final multiplier, so it multiplies with every other bonus.
            if (singleUseRoomDamageMultiplier > 1f && IsRoomDamageMultiplierSource(context.SourceType))
            {
                context = context.WithTargetBonuses(singleUseRoomDamageMultiplier, 0f, 0f);
            }

            if (target == null || context.DeliveryType != DamageDeliveryType.Direct ||
                (burningTargetDirectDamagePercent <= 0f && debuffedTargetDirectDamagePercent <= 0f &&
                 shockedTargetSkillDamagePercent <= 0f &&
                 shockedTargetCriticalDamageBonus <= 0f && shockedTargetCriticalChanceBonus <= 0f) ||
                !target.TryGetComponent(out EnemyStatusEffects status))
            {
                return context;
            }

            // Drone-0: a drone shot inherits the basic attack's bonuses against burning, debuffed and shocked enemies.
            bool isBasicAttack = context.SourceType is DamageSourceType.PlayerProjectile or
                DamageSourceType.PlayerAttack or DamageSourceType.PlayerDrone;
            bool isSkill = context.SourceType is DamageSourceType.PlayerSkillExplosion or
                DamageSourceType.PlayerUltimateImpact;
            if (!isBasicAttack && !isSkill && context.SourceType is not (DamageSourceType.PlayerItemLightning or
                    DamageSourceType.PlayerItemExplosion or DamageSourceType.PlayerPower))
            {
                return context;
            }

            float multiplier = 1f;
            float criticalChance = 0f;
            float criticalDamage = 0f;
            if (status.IsBurning)
            {
                multiplier *= 1f + burningTargetDirectDamagePercent;
            }

            if (status.HasDebuff)
            {
                multiplier *= 1f + debuffedTargetDirectDamagePercent;
            }

            if (status.IsShocked && (isBasicAttack || isSkill))
            {
                if (isSkill)
                {
                    // The same stat adds: the cast already holds the skill damage bonus (the high-grade one for the
                    // high-grade skill).
                    float castMultiplier = context.SourceType == DamageSourceType.PlayerUltimateImpact
                        ? UltimateDamageMultiplier
                        : SkillDamageMultiplier;
                    multiplier *= (castMultiplier + shockedTargetSkillDamagePercent) / castMultiplier;
                }

                criticalChance = shockedTargetCriticalChanceBonus;
                criticalDamage = shockedTargetCriticalDamageBonus;
            }

            return Mathf.Approximately(multiplier, 1f) && criticalChance <= 0f && criticalDamage <= 0f
                ? context
                : context.WithTargetBonuses(multiplier, criticalChance, criticalDamage);
        }

        // 림의 낫: right after player damage, an enemy left at or below the threshold dies. Bosses are exempt;
        // what a boss summons is an ordinary enemy.
        public bool Executes(Health target, DamageContext context)
        {
            return executeHealthThreshold > 0f && target != null &&
                   PlayerCombatEvents.IsPlayerDamage(context.SourceType) &&
                   target.CurrentHealth <= target.MaxHealth * executeHealthThreshold + 0.0001f &&
                   target.GetComponent<BossController>() == null;
        }

        // Sources of the same status effect add their chances (up to 100%); the other values follow the latest one.
        public void AddBasicAttackPoison(
            float chance,
            float tickDamageRatio,
            float durationSeconds,
            float intervalSeconds,
            int maximumStacks)
        {
            PoisonSettings configured = new(
                basicAttackPoison.Chance + Mathf.Max(0f, chance),
                tickDamageRatio,
                durationSeconds,
                intervalSeconds,
                maximumStacks);
            if (configured.IsEnabled)
            {
                basicAttackPoison = configured;
            }
        }

        public void ConfigureProjectileSplit(
            int projectileCount,
            float damageMultiplier,
            float maximumDistance,
            float spreadAngleDegrees,
            float scaleMultiplier)
        {
            ProjectileSplitSettings configured = new(
                projectileCount,
                damageMultiplier,
                maximumDistance,
                spreadAngleDegrees,
                scaleMultiplier);
            if (configured.IsEnabled)
            {
                projectileSplitSettings = configured;
            }
        }

        // Passive-5 (다야의 다이아몬드 커터): every hit splits into four small shots around the enemy.
        public void ConfigureProjectileSplitOnHit(float damageMultiplier, float maximumDistance, float scaleMultiplier)
        {
            ProjectileSplitSettings configured = ProjectileSplitSettings.OnHit(damageMultiplier, maximumDistance,
                scaleMultiplier);
            if (configured.IsEnabled)
            {
                projectileSplitSettings = configured;
            }
        }

        public DamageContext CreateDirectDamageContext(
            GameObject source,
            DamageSourceType sourceType,
            float multiplier = 1f)
        {
            // Drone-0: drone shots take the basic attack damage bonuses too.
            float roomMultiplier = sourceType is DamageSourceType.PlayerAttack or
                DamageSourceType.PlayerProjectile or DamageSourceType.PlayerDrone
                ? BasicAttackRoomDamageMultiplier
                : 1f;
            return new DamageContext(
                source,
                sourceType,
                AttackDamage,
                multiplier * roomMultiplier,
                DamageDeliveryType.Direct,
                CriticalChance,
                CriticalDamageMultiplier,
                distanceDamageBonus: distanceDamageBonus,
                distanceDamageMinimum: distanceDamageMinimum,
                distanceDamageMaximum: distanceDamageMaximum);
        }
    }
}
