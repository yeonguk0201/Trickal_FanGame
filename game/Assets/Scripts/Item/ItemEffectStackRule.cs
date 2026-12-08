using System;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // Stack-0 (plan 33 §3.7): how one effect of an artifact behaves as the player holds more of it. An artifact can be
    // held any number of times; an effect without a rule repeats in full with every stack (the stat parts). A rule
    // can stop the effect at StackLimit stacks and, from the second stack on, grow it by fixed amounts instead of
    // repeating it:
    // - every stack after the first adds MagnitudePerStack, SecondaryMagnitudePerStack and RadiusPerStack;
    // - at StepStartStack, then every StepInterval stacks, up to StepCount times, IntegerAmountPerStep (signed, so a
    //   "every N hits" count can fall), MagnitudePerStep and HealthThresholdPerStep are added.
    // Rules live on ItemDefinition next to the effects, keyed by effect type, so the older setups that rewrite the
    // effects keep them.
    [Serializable]
    public sealed class ItemEffectStackRule
    {
        [SerializeField] private ItemEffectType effectType;
        [SerializeField, Min(0)] private int stackLimit;
        [SerializeField] private float magnitudePerStack;
        [SerializeField] private float secondaryMagnitudePerStack;
        [SerializeField] private float radiusPerStack;
        [SerializeField, Min(0)] private int stepStartStack;
        [SerializeField, Min(0)] private int stepInterval;
        [SerializeField, Min(0)] private int stepCount;
        [SerializeField] private int integerAmountPerStep;
        [SerializeField] private float magnitudePerStep;
        [SerializeField] private float healthThresholdPerStep;

        public ItemEffectType EffectType => effectType;
        // Stacks past this add nothing to the effect (0 = no limit).
        public int StackLimit => stackLimit;
        public float MagnitudePerStack => magnitudePerStack;
        public float SecondaryMagnitudePerStack => secondaryMagnitudePerStack;
        public float RadiusPerStack => radiusPerStack;
        public int StepStartStack => stepStartStack;
        public int StepInterval => stepInterval;
        public int StepCount => stepCount;
        public int IntegerAmountPerStep => integerAmountPerStep;
        public float MagnitudePerStep => magnitudePerStep;
        public float HealthThresholdPerStep => healthThresholdPerStep;

        public bool HasSteps => stepCount > 0;
        // A growing effect changes its own values with each stack; otherwise every stack within the limit repeats it.
        public bool Grows => magnitudePerStack != 0f || secondaryMagnitudePerStack != 0f || radiusPerStack != 0f ||
                             HasSteps;

        public ItemEffectStackRule(
            ItemEffectType configuredEffectType,
            int configuredStackLimit = 0,
            float configuredMagnitudePerStack = 0f,
            float configuredSecondaryMagnitudePerStack = 0f,
            float configuredRadiusPerStack = 0f,
            int configuredStepStartStack = 0,
            int configuredStepInterval = 0,
            int configuredStepCount = 0,
            int configuredIntegerAmountPerStep = 0,
            float configuredMagnitudePerStep = 0f,
            float configuredHealthThresholdPerStep = 0f)
        {
            effectType = configuredEffectType;
            stackLimit = Mathf.Max(0, configuredStackLimit);
            magnitudePerStack = configuredMagnitudePerStack;
            secondaryMagnitudePerStack = configuredSecondaryMagnitudePerStack;
            radiusPerStack = configuredRadiusPerStack;
            stepStartStack = Mathf.Max(0, configuredStepStartStack);
            stepInterval = Mathf.Max(0, configuredStepInterval);
            stepCount = Mathf.Max(0, configuredStepCount);
            integerAmountPerStep = configuredIntegerAmountPerStep;
            magnitudePerStep = configuredMagnitudePerStep;
            healthThresholdPerStep = configuredHealthThresholdPerStep;
        }

        // The stack count the effect actually uses: held stacks, stopped at the limit.
        public int EffectiveStacks(int heldStacks) =>
            stackLimit > 0 ? Mathf.Min(Mathf.Max(0, heldStacks), stackLimit) : Mathf.Max(0, heldStacks);

        // How many steps have been reached at this many stacks.
        public int StepsReached(int stacks)
        {
            if (!HasSteps || stepStartStack < 2 || stepInterval < 1 || stacks < stepStartStack) return 0;
            return Mathf.Min(stepCount, (stacks - stepStartStack) / stepInterval + 1);
        }

        // The effect's values for one artifact held this many times (stopped at the limit). The first stack is the
        // base entry itself.
        public ItemEffectEntry Resolve(ItemEffectEntry baseEntry, int heldStacks)
        {
            if (baseEntry == null) throw new ArgumentNullException(nameof(baseEntry));
            int stacks = Mathf.Max(1, EffectiveStacks(heldStacks));
            int extra = stacks - 1;
            int steps = StepsReached(stacks);
            // A count that falls never reaches zero ("every 0 hits" would mean never).
            int integerAmount = integerAmountPerStep != 0
                ? Mathf.Max(1, baseEntry.IntegerAmount + integerAmountPerStep * steps)
                : baseEntry.IntegerAmount;
            return baseEntry.WithStackValues(
                baseEntry.Magnitude + magnitudePerStack * extra + magnitudePerStep * steps,
                baseEntry.SecondaryMagnitude + secondaryMagnitudePerStack * extra,
                baseEntry.Radius + radiusPerStack * extra,
                integerAmount,
                baseEntry.HealthThreshold + healthThresholdPerStep * steps);
        }

        // Effect types whose runtime can take a grown value after the first stack (PlayerInventory.ApplyGrowth).
        public static bool SupportsGrowth(ItemEffectType type) => type switch
        {
            ItemEffectType.BasicAttackHitLightning or
                ItemEffectType.HealOverTimeBelowHealthOnce or
                ItemEffectType.ShieldOnCombatRoomEntry or
                ItemEffectType.AttackDamageAura or
                ItemEffectType.HealOnKillEveryN or
                ItemEffectType.HealOnLowerGradeSkillEveryN or
                ItemEffectType.DistanceDamage or
                ItemEffectType.DirectDamagePercentVsDebuffed or
                ItemEffectType.UltimateCooldownReductionPercent or
                ItemEffectType.ExecuteBelowHealth or
                ItemEffectType.KillFrenzy or
                ItemEffectType.KillFrenzyKnockbackPercent or
                ItemEffectType.SkillDamagePercentVsShocked or
                ItemEffectType.BasicAttackHitExplosion or
                ItemEffectType.BasicAttackBurn or
                ItemEffectType.DirectDamagePercentVsBurning or
                ItemEffectType.MoveSpeedPercentBelowHealth or
                ItemEffectType.BasicAttackPoison or
                ItemEffectType.BasicAttackShock or
                ItemEffectType.BasicAttackHoneySlow or
                ItemEffectType.ProjectileSpeedFactor or
                ItemEffectType.AttackSpeedFactor => true,
            _ => false,
        };

        // Effects that act once when the item is acquired. They act on every acquisition (G6), so a limit on them
        // only marks where the artifact stops growing for the reward weights.
        public static bool IsAcquireEffect(ItemEffectType type) => type is
            ItemEffectType.GainGoldOnAcquire or
            ItemEffectType.GainPermanentElifRollOnAcquire or
            ItemEffectType.ShieldOnAcquireMaxHealthPercent or
            ItemEffectType.PowerOvercharge;

        public bool TryValidate(out string error)
        {
            if (Grows && !SupportsGrowth(effectType))
            {
                error = $"{effectType} cannot grow with stacks; only a stack limit is allowed.";
                return false;
            }

            if (HasSteps && (stepStartStack < 2 || stepInterval < 1))
            {
                error = $"{effectType} steps need a start stack of at least 2 and an interval of at least 1.";
                return false;
            }

            if (!HasSteps && (stepStartStack != 0 || stepInterval != 0 || integerAmountPerStep != 0 ||
                              magnitudePerStep != 0f || healthThresholdPerStep != 0f))
            {
                error = $"{effectType} has step values without a step count.";
                return false;
            }

            if (!Grows && stackLimit == 0)
            {
                error = $"{effectType} rule neither limits nor grows the effect.";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }
}
