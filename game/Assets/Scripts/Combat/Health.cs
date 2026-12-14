using System;
using TrickalFanGame.Audio;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    public sealed class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(0.1f)] private float maxHealth = 10f;
        [SerializeField, Min(0f)] private float currentShield;
        [SerializeField] private bool useHealthUnits;

        // Flat amount taken off every hit before the shield (빅우드의 열매). Health units when the owner uses them.
        private float incomingDamageReduction;
        // Power-1 (애착 담요): its own flat reduction, separate from 빅우드의 열매, that never takes a hit below the floor.
        private float powerDamageReduction;
        private float powerDamageFloor;
        // Power-1 (명치 꽂기): extra share of every hit taken until the end time. Game time.
        private float incomingDamageBonus;
        private float incomingDamageBonusEndTime;
        // Jjangsem-2 (수상한 물약): share taken off every enemy hit (contact, melee, projectile) when it lands.
        private float enemyDamageReduction;
        private bool explicitInvulnerability;
        private Func<float, bool> lethalDamageGuard;
        // Variant-2 (불사 챔피언): asked when a hit takes the health to 0. A value above 0 becomes the new health and
        // the death waits (no kill credit, no Died) until the health runs out again.
        private Func<DamageContext, float> lethalDeferral;
        // Current health + shield never exceeds this (the player's 15 hearts). 0 = no limit.
        private float healthAndShieldLimit;
        // Pool-2 (ShieldGainBonus): added to every shield gain. Only the player sets it.
        private float shieldGainBonus;
        private DamageInvulnerability damageInvulnerability;
        // Boss test room: hits still land, but the last half heart (or sliver) stays. Not cleared by ResetHealth.
        private bool preventDeathForTesting;

        public bool PreventDeathForTesting => preventDeathForTesting;
        public int PreventedDeathCount { get; private set; }
        public void SetPreventDeathForTesting(bool prevent) => preventDeathForTesting = prevent;
        public void ResetPreventedDeathCount() => PreventedDeathCount = 0;

        public float CurrentHealth { get; private set; }
        public float MaxHealth => maxHealth;
        public float CurrentShield => currentShield;
        public bool UsesHealthUnits => useHealthUnits;
        public float IncomingDamageReduction => incomingDamageReduction;
        public float IncomingDamageBonus => Time.time < incomingDamageBonusEndTime ? incomingDamageBonus : 0f;
        public float MaxHealthHearts => useHealthUnits ? HealthUnits.ToHearts(maxHealth) : maxHealth;
        public bool IsDead { get; private set; }
        public float HealthAndShieldLimit => healthAndShieldLimit;
        // The highest current health a heal can reach: the maximum health, or less when the shield already
        // fills part of the health + shield limit.
        public float HealthCeiling => healthAndShieldLimit > 0f
            ? Mathf.Max(0f, Mathf.Min(maxHealth, healthAndShieldLimit - currentShield))
            : maxHealth;
        public float MissingHealth => Mathf.Max(0f, HealthCeiling - CurrentHealth);
        public bool IsInvulnerable => explicitInvulnerability ||
                                      ResolveDamageInvulnerability()?.IsHitInvulnerableAt(Time.time) == true;

        public event Action<float, float> Damaged;
        public event Action<float, float> Changed;
        public event Action<DamageContext, float, float> DamageApplied;
        public event Action<DamageContext, DamageResult> DamageResolved;
        public event Action<float> ShieldChanged;
        public event Action ShieldAbsorbedDamage;
        public event Action Died;
        public DamageContext KillingBlow { get; private set; }
        public event Action<float> Healed;
        public static event Action<Health, DamageContext, DamageResult> AnyDamageResolved;
        public static event Action<Health, DamageContext> AnyDamageBlocked;
        public static event Action<Health, float> AnyHealed;

        private void Awake()
        {
            ResetHealth();
            if (Application.isPlaying &&
                (GetComponent<TrickalFanGame.Player.PlayerSP>() != null ||
                 GetComponent<TrickalFanGame.Enemy.TestEnemy>() != null ||
                 GetComponent<TrickalFanGame.Enemy.BossController>() != null) &&
                GetComponent<CombatVisualFeedback>() == null)
                gameObject.AddComponent<CombatVisualFeedback>();
        }

        public void TakeDamage(float amount)
        {
            TakeDamage(new DamageContext(null, DamageSourceType.Unknown, amount));
        }

        public void TakeDamage(DamageContext context)
        {
            // Artifact-2: the attacking player's bonuses against this target's state (burning, shocked).
            TrickalFanGame.Player.PlayerStats attacker = context.Source != null && context.Source != gameObject
                ? context.Source.GetComponent<TrickalFanGame.Player.PlayerStats>()
                : null;
            if (attacker != null)
            {
                context = attacker.ApplyTargetBonuses(this, context);
            }

            DamageResult result = DamageCalculator.Resolve(context);
            float damageBonus = IncomingDamageBonus;
            if (damageBonus > 0f)
            {
                result = new DamageResult(result.FinalDamage * (1f + damageBonus), result.IsCritical);
            }

            if (useHealthUnits)
            {
                result = new DamageResult(HealthUnits.ToDamageUnits(result.FinalDamage, context.AllowsHalfHeart),
                    result.IsCritical);
                // Diff-1/2: butter takes half hearts off every hit the player takes, kanna adds them.
                if (TryGetComponent<TrickalFanGame.Player.PlayerStats>(out _))
                    result = new DamageResult(Run.RunDifficulty.Current.AdjustIncomingDamage(
                        Mathf.RoundToInt(result.FinalDamage)), result.IsCritical);
            }

            if (enemyDamageReduction > 0f && IsEnemyDamage(context.SourceType) && result.FinalDamage > 0f)
            {
                float reduced = result.FinalDamage * (1f - enemyDamageReduction);
                result = new DamageResult(useHealthUnits
                    ? Mathf.Max(HealthUnits.HalfHeartDamageUnits, Mathf.CeilToInt(reduced - 0.0001f))
                    : reduced, result.IsCritical);
            }

            if (incomingDamageReduction > 0f)
            {
                result = new DamageResult(Mathf.Max(0f, result.FinalDamage - incomingDamageReduction),
                    result.IsCritical);
            }

            if (powerDamageReduction > 0f && result.FinalDamage > powerDamageFloor)
            {
                result = new DamageResult(Mathf.Max(powerDamageFloor, result.FinalDamage - powerDamageReduction),
                    result.IsCritical);
            }

            float amount = result.FinalDamage;
            if (!IsDead && amount > 0f && IsInvulnerable)
            {
                // Number-0: a hit that invulnerability stopped, so the target can show "무적 0".
                AnyDamageBlocked?.Invoke(this, context);
                return;
            }

            if (IsDead || amount <= 0)
            {
                return;
            }

            // 레비의 단도: a hit that would kill is cancelled whole, so health and shield stay as they were.
            // The guard gets the hit's damage so it can start the same post-hit window that hit would have.
            if (lethalDamageGuard != null && amount - currentShield >= CurrentHealth && lethalDamageGuard(amount))
            {
                return;
            }

            float absorbedDamage = Mathf.Min(currentShield, amount);
            if (absorbedDamage > 0f)
            {
                currentShield -= absorbedDamage;
                amount -= absorbedDamage;
                ShieldChanged?.Invoke(currentShield);
                ShieldAbsorbedDamage?.Invoke();
            }

            float previousHealth = CurrentHealth;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            // 림의 낫: the same hit finishes a weakened enemy, so the kill is credited through this context.
            bool executed = false;
            if (CurrentHealth > 0f && attacker != null && attacker.Executes(this, context))
            {
                CurrentHealth = 0f;
                executed = true;
            }
            float removedHealth = previousHealth - CurrentHealth;
            bool deferred = false;
            if (CurrentHealth <= 0f && lethalDeferral != null)
            {
                float restored = lethalDeferral(context);
                if (restored > 0f)
                {
                    CurrentHealth = Mathf.Min(restored, maxHealth);
                    deferred = true;
                }
            }
            if (CurrentHealth <= 0f && preventDeathForTesting)
            {
                CurrentHealth = TestSurvivalHealth;
                PreventedDeathCount++;
                deferred = true;
            }
            if (CurrentHealth > 0f)
            {
                ResolveDamageInvulnerability()?.BeginHitWindowForDamage(Time.time, result.FinalDamage);
            }
            DamageResolved?.Invoke(context, result);
            AnyDamageResolved?.Invoke(this, context, result);
            DamageApplied?.Invoke(context, removedHealth, CurrentHealth);
            if (deferred || !Mathf.Approximately(previousHealth, CurrentHealth))
            {
                Damaged?.Invoke(CurrentHealth, MaxHealth);
                Changed?.Invoke(CurrentHealth, MaxHealth);
            }

            if (CurrentHealth > 0f)
            {
                ResolvePlayerCombatEvents(context.Source)?.TryReportBasicAttackHit(this, context, removedHealth);
                return;
            }

            ResolvePlayerCombatEvents(context.Source)?.TryReportBasicAttackHit(this, context, removedHealth);
            // The scythe shows only when the execution really kills (not when the death was put off).
            if (executed) ScytheExecuteMark.Spawn(this);
            Die(context);
        }

        // A blow's source can be destroyed before the death it causes lands (the undying champion dies 3 seconds
        // after its downing blow). C# ?. skips Unity's destroyed-object check, so GetComponent on that source threw
        // before Died went out and the room never cleared; this compare honours it.
        private static PlayerCombatEvents ResolvePlayerCombatEvents(GameObject source) =>
            source != null && source.TryGetComponent(out PlayerCombatEvents events) ? events : null;

        private void Die(DamageContext killingBlow)
        {
            KillingBlow = killingBlow;
            IsDead = true;
            ResolvePlayerCombatEvents(killingBlow.Source)?.TryReportEnemyKilled(this, killingBlow);
            // Sound-1: every enemy death, whatever dealt the blow. The player
            // is the one Health that carries PlayerCombatEvents.
            if (GetComponent<PlayerCombatEvents>() == null) CombatSfx.Play(CombatSfxCue.EnemyDefeated);
            Died?.Invoke();
        }

        // Variant-2: the deferral is asked only about a hit that takes the health to 0 (an execution included).
        public void SetLethalDeferral(Func<DamageContext, float> deferral)
        {
            lethalDeferral = deferral;
        }

        private float TestSurvivalHealth => Mathf.Min(maxHealth,
            useHealthUnits ? HealthUnits.HalfHeartDamageUnits : Mathf.Max(0.0001f, maxHealth * 0.01f));

        // Variant-2: life running out on its own. Reported as a change only (no damage number, hit flash or hit
        // window) and ignores invulnerability. At 0 the death goes through with the given blow as the killing blow
        // (its kill credit included); the deferral is not asked.
        public void DrainHealth(float amount, DamageContext killingBlow)
        {
            if (IsDead || amount <= 0f || CurrentHealth <= 0f) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            if (CurrentHealth <= 0f && preventDeathForTesting)
            {
                CurrentHealth = TestSurvivalHealth;
                PreventedDeathCount++;
            }
            Changed?.Invoke(CurrentHealth, MaxHealth);
            if (CurrentHealth <= 0f) Die(killingBlow);
        }

        public void ResetHealth()
        {
            SetShield(0f);
            CurrentHealth = HealthCeiling;
            IsDead = false;
            incomingDamageReduction = 0f;
            incomingDamageBonus = 0f;
            incomingDamageBonusEndTime = 0f;
            powerDamageReduction = 0f;
            powerDamageFloor = 0f;
            enemyDamageReduction = 0f;
            explicitInvulnerability = false;
            ResolveDamageInvulnerability()?.ResetHitWindow();
            Changed?.Invoke(CurrentHealth, MaxHealth);
        }

        public void SetIncomingDamageReduction(float amount)
        {
            incomingDamageReduction = Mathf.Max(0f, amount);
        }

        public float PowerDamageReduction => powerDamageReduction;

        public void SetPowerDamageReduction(float amount, float floor)
        {
            powerDamageReduction = Mathf.Max(0f, amount);
            powerDamageFloor = Mathf.Max(0f, floor);
        }

        public float EnemyDamageReduction => enemyDamageReduction;

        public void SetEnemyDamageReduction(float share)
        {
            enemyDamageReduction = Mathf.Clamp(share, 0f, 0.99f);
        }

        public static bool IsEnemyDamage(DamageSourceType sourceType) => sourceType is DamageSourceType.EnemyContact
            or DamageSourceType.EnemyMelee or DamageSourceType.EnemyProjectile;

        // Jjangsem-2 (깜짝상자): takes a share of the maximum health. It is reported like a hit (damage number, health
        // bar, hit flash, aggro) but never kills (a sliver stays), starts no hit window, skips every damage modifier
        // and is ignored while invulnerable. Returns the health removed.
        public float CutHealth(float maxHealthShare, DamageContext context)
        {
            if (IsDead || IsInvulnerable || maxHealthShare <= 0f || CurrentHealth <= 0f) return 0f;

            float previousHealth = CurrentHealth;
            float next = previousHealth - MaxHealth * Mathf.Clamp01(maxHealthShare);
            if (useHealthUnits) next = Mathf.Max(1f, Mathf.Ceil(next - 0.0001f));
            CurrentHealth = Mathf.Clamp(next, Mathf.Min(previousHealth, 0.0001f), previousHealth);
            float removed = previousHealth - CurrentHealth;
            if (removed <= 0f) return 0f;

            DamageResult result = new(removed, false);
            DamageResolved?.Invoke(context, result);
            AnyDamageResolved?.Invoke(this, context, result);
            DamageApplied?.Invoke(context, removed, CurrentHealth);
            Damaged?.Invoke(CurrentHealth, MaxHealth);
            Changed?.Invoke(CurrentHealth, MaxHealth);
            return removed;
        }

        // A new bonus replaces a running one when it is larger or lasts longer; it never shortens the current one.
        public void ApplyIncomingDamageBonus(float bonus, float durationSeconds)
        {
            if (IsDead || bonus <= 0f || durationSeconds <= 0f) return;
            incomingDamageBonus = Mathf.Max(IncomingDamageBonus, bonus);
            incomingDamageBonusEndTime = Mathf.Max(incomingDamageBonusEndTime, Time.time + durationSeconds);
        }

        public void SetInvulnerable(bool invulnerable)
        {
            explicitInvulnerability = invulnerable && !IsDead;
        }

        // Gains beyond the limit are dropped: a heal never removes shield and a shield gain never removes health.
        public void SetHealthAndShieldLimit(float limit)
        {
            healthAndShieldLimit = Mathf.Max(0f, limit);
            if (healthAndShieldLimit <= 0f)
            {
                return;
            }

            if (CurrentHealth > healthAndShieldLimit)
            {
                CurrentHealth = healthAndShieldLimit;
                Changed?.Invoke(CurrentHealth, MaxHealth);
            }

            SetShield(currentShield);
        }

        // The guard is asked only about a hit that would kill, with its damage. Returning true cancels that hit.
        public void SetLethalDamageGuard(Func<float, bool> guard)
        {
            lethalDamageGuard = guard;
        }

        private DamageInvulnerability ResolveDamageInvulnerability()
        {
            if (damageInvulnerability == null)
            {
                damageInvulnerability = GetComponent<DamageInvulnerability>();
            }

            return damageInvulnerability;
        }

        public void EnableHealthUnits()
        {
            if (useHealthUnits)
            {
                return;
            }

            useHealthUnits = true;
            maxHealth = Mathf.Max(1f, Mathf.Round(maxHealth));
            CurrentHealth = Mathf.Min(maxHealth, HealthUnits.FloorToUnits(CurrentHealth));
            currentShield = HealthUnits.FloorToUnits(currentShield);
            Changed?.Invoke(CurrentHealth, MaxHealth);
        }

        public float GetMaxHealthRatioAmount(float ratio)
        {
            return useHealthUnits
                ? HealthUnits.FromMaxHealthRatio(maxHealth, ratio)
                : maxHealth * Mathf.Max(0f, ratio);
        }

        public bool SetShield(float value)
        {
            if (healthAndShieldLimit > 0f)
            {
                value = Mathf.Min(value, healthAndShieldLimit - CurrentHealth);
            }

            float nextShield = Mathf.Max(0f, useHealthUnits ? HealthUnits.FloorToUnits(value) : value);
            if (Mathf.Approximately(currentShield, nextShield))
            {
                return false;
            }

            currentShield = nextShield;
            ShieldChanged?.Invoke(currentShield);
            return true;
        }

        public float ShieldGainBonus => shieldGainBonus;

        public void SetShieldGainBonus(float bonus)
        {
            shieldGainBonus = Mathf.Max(0f, bonus);
        }

        // Every shield gain goes through here and gets the shield gain bonus (찬란한 티아라, 제사장의 향로).
        public bool AddShield(float amount)
        {
            return amount > 0f && SetShield(currentShield + amount + shieldGainBonus);
        }

        // Returns the shield actually gained; the part beyond the health + shield limit is dropped.
        public float GainShield(float amount)
        {
            float previousShield = currentShield;
            return !IsDead && AddShield(amount) ? currentShield - previousShield : 0f;
        }

        internal void SetMaxHealth(float value, bool healAddedAmount)
        {
            float nextMaxHealth = useHealthUnits ? Mathf.Max(1f, Mathf.Round(value)) : Mathf.Max(0.1f, value);
            float addedAmount = nextMaxHealth - maxHealth;
            if (Mathf.Approximately(addedAmount, 0f))
            {
                return;
            }

            maxHealth = nextMaxHealth;
            if (healAddedAmount && addedAmount > 0 && !IsDead)
            {
                CurrentHealth = Mathf.Max(CurrentHealth, Mathf.Min(HealthCeiling, CurrentHealth + addedAmount));
            }
            else
            {
                CurrentHealth = Mathf.Min(CurrentHealth, maxHealth);
            }

            Changed?.Invoke(CurrentHealth, MaxHealth);
        }

        public float Heal(float amount)
        {
            if (useHealthUnits)
            {
                amount = HealthUnits.FloorToUnits(amount);
            }

            float ceiling = HealthCeiling;
            if (IsDead || amount <= 0 || CurrentHealth >= ceiling)
            {
                return 0;
            }

            float previousHealth = CurrentHealth;
            CurrentHealth = Mathf.Min(ceiling, CurrentHealth + amount);
            float healedAmount = CurrentHealth - previousHealth;
            if (healedAmount > 0f)
            {
                Changed?.Invoke(CurrentHealth, MaxHealth);
                Healed?.Invoke(healedAmount);
                AnyHealed?.Invoke(this, healedAmount);
            }

            return healedAmount;
        }
    }
}
