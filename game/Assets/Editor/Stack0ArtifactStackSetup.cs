using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Stack-0 (plan 33 §3.7): artifacts have no acquisition limit. Each effect stops at its own limit or grows from the
    // second stack by the initial values of §3.7.2, and maxStacks becomes the effect cap (the stack count after which
    // nothing changes, 0 when something always grows). Artifacts not listed here repeat every effect with every
    // stack. Re-running writes the same rules and leaves the effects and every other field to their own setups.
    public static class Stack0ArtifactStackSetup
    {
        public sealed class ArtifactStackSpec
        {
            public ArtifactStackSpec(string itemId, params ItemEffectStackRule[] rules)
            {
                ItemId = itemId;
                Rules = rules;
            }

            public string ItemId { get; }
            public IReadOnlyList<ItemEffectStackRule> Rules { get; }
        }

        // Effect-only artifacts whose every effect stops (weight 0 at the cap).
        public const string FakeWingsId = "artifact-sist-fake-wings";
        public const string ShashaJarId = "artifact-shasha-jar";
        public const string MariDynamiteId = "artifact-mari-dynamite";
        public const string AisiaWalletId = "artifact-aisia-wallet";
        public const string MagitechBatteryId = "artifact-magitech-battery";
        public const string LifeGemId = "artifact-life-gem";
        public const string BeltId = "artifact-emergency-protection-belt";
        public const string KomiPillowId = "item-08";
        // Effects that keep growing.
        public const string ClearWeatherCardId = "artifact-clear-weather-card";
        public const string MaskId = "item-14";
        public const string TelescopeId = "item-15";
        public const string DiamondCutterId = "item-11";
        public const string ErpinStaffId = "item-13";
        public const string RimScytheId = "artifact-rim-scythe";
        public const string LeviDaggerId = "artifact-levi-dagger";
        public const string GloveId = "artifact-shushushushuk-glove";
        public const string EPadId = "artifact-amelia-epad-classic";
        public const string MuffinId = "artifact-explosive-muffin";
        public const string BranchId = "artifact-burning-branch";
        public const string GiantPotionId = "artifact-giant-potion";
        public const string NerFlagId = "artifact-ner-eldr-flag";
        public const string DokkaebiHatId = "item-03";
        public const string BibiSnotId = "artifact-bibi-snot";
        public const string BlazingBowId = "artifact-blazing-bow";
        public const string AttattaGunId = "artifact-attatta-gun";

        public static IReadOnlyList<ArtifactStackSpec> Specs => new[]
        {
            // 효과 전용 (plan 33 §3.7.2): one stack, then weight 0.
            new ArtifactStackSpec(FakeWingsId, Limit(ItemEffectType.Flight, 1)),
            new ArtifactStackSpec(ShashaJarId, Limit(ItemEffectType.WaterStreamAttack, 1)),
            new ArtifactStackSpec(MariDynamiteId, Limit(ItemEffectType.MariDynamite, 1)),
            // The wallet's gold and elif act on every acquisition (G6); the limit only ends its reward weight.
            new ArtifactStackSpec(AisiaWalletId,
                Limit(ItemEffectType.GainGoldOnAcquire, 1),
                Limit(ItemEffectType.GainPermanentElifRollOnAcquire, 1)),
            // More batteries never add a third gauge (Battery-0).
            new ArtifactStackSpec(MagitechBatteryId, Limit(ItemEffectType.PowerOvercharge, 1)),
            // 45% + 5%p per stack reaches 100% at 12 stacks.
            new ArtifactStackSpec(LifeGemId,
                new ItemEffectStackRule(ItemEffectType.HealOverTimeBelowHealthOnce, configuredStackLimit: 12,
                    configuredMagnitudePerStack: 0.05f)),
            // Half a heart more at 3, 5 and 7 stacks: 2 hearts at 7.
            new ArtifactStackSpec(BeltId,
                new ItemEffectStackRule(ItemEffectType.ShieldOnCombatRoomEntry, configuredStackLimit: 7,
                    configuredStepStartStack: 3, configuredStepInterval: 2, configuredStepCount: 3,
                    configuredMagnitudePerStep: 1f)),
            // Every 6 kills, one fewer per stack: every kill at 6 stacks (2026-12-07 사용자 결정, 2 → 6 kills).
            new ArtifactStackSpec(KomiPillowId,
                new ItemEffectStackRule(ItemEffectType.HealOnKillEveryN, configuredStackLimit: 6,
                    configuredStepStartStack: 2, configuredStepInterval: 1, configuredStepCount: 5,
                    configuredIntegerAmountPerStep: -1)),
            // 효과가 계속 자라는 효과 전용.
            // Lightning +20%p per stack; every 10 hits, one fewer at 2, 4, ..., 16 down to every 2 hits.
            new ArtifactStackSpec(ClearWeatherCardId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackHitLightning, configuredMagnitudePerStack: 0.20f,
                    configuredStepStartStack: 2, configuredStepInterval: 2, configuredStepCount: 8,
                    configuredIntegerAmountPerStep: -1)),
            // Aura +5%p and +0.2 m per stack. The floor field's look stops at DamageAuraField.MaxStacks.
            new ArtifactStackSpec(MaskId,
                new ItemEffectStackRule(ItemEffectType.AttackDamageAura, configuredMagnitudePerStack: 0.05f,
                    configuredRadiusPerStack: 0.2f)),
            // 스탯 + 효과: the stats repeat with every stack, so these keep appearing (weight never 0).
            new ArtifactStackSpec(TelescopeId,
                new ItemEffectStackRule(ItemEffectType.DistanceDamage, configuredMagnitudePerStack: 0.08f),
                Limit(ItemEffectType.ProjectileLifetimePercent, 1)),
            new ArtifactStackSpec(DiamondCutterId,
                Limit(ItemEffectType.SplitOnHit, 1),
                new ItemEffectStackRule(ItemEffectType.DirectDamagePercentVsDebuffed, configuredMagnitudePerStack: 0.05f)),
            // Cooldown 8% + 3%p reaches 95% at 30 stacks (G7). Maximum SP and the exclusive projectiles stay at one.
            new ArtifactStackSpec(ErpinStaffId,
                Limit(ItemEffectType.MaxSP, 1),
                new ItemEffectStackRule(ItemEffectType.UltimateCooldownReductionPercent, configuredStackLimit: 30,
                    configuredMagnitudePerStack: 0.03f),
                Limit(ItemEffectType.SkillProjectileBonusAtSP, 1)),
            // Execute 20% + 2%p reaches 50% at 16 stacks.
            new ArtifactStackSpec(RimScytheId,
                new ItemEffectStackRule(ItemEffectType.ExecuteBelowHealth, configuredStackLimit: 16,
                    configuredMagnitudePerStack: 0.02f)),
            new ArtifactStackSpec(LeviDaggerId, Limit(ItemEffectType.NegateLethalDamageOnce, 1)),
            // Per frenzy stack +1%p damage, +2%p attack speed, +3%p knockback. The frenzy still stops at 3.
            new ArtifactStackSpec(GloveId,
                new ItemEffectStackRule(ItemEffectType.KillFrenzy, configuredMagnitudePerStack: 0.01f,
                    configuredSecondaryMagnitudePerStack: 0.02f),
                new ItemEffectStackRule(ItemEffectType.KillFrenzyKnockbackPercent, configuredMagnitudePerStack: 0.03f)),
            new ArtifactStackSpec(EPadId,
                new ItemEffectStackRule(ItemEffectType.SkillDamagePercentVsShocked, configuredMagnitudePerStack: 0.10f),
                Limit(ItemEffectType.CriticalBonusVsShocked, 1)),
            // Explosion +15%p; every 8 hits, one fewer at 3, 5, ..., 15 down to every hit.
            new ArtifactStackSpec(MuffinId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackHitExplosion, configuredMagnitudePerStack: 0.15f,
                    configuredStepStartStack: 3, configuredStepInterval: 2, configuredStepCount: 7,
                    configuredIntegerAmountPerStep: -1)),
            new ArtifactStackSpec(BranchId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackBurn, configuredMagnitudePerStack: 0.02f),
                new ItemEffectStackRule(ItemEffectType.DirectDamagePercentVsBurning, configuredMagnitudePerStack: 0.05f)),
            // The body size stops at two stacks (G8); health, basic attack and the x0.8 speed keep stacking.
            new ArtifactStackSpec(GiantPotionId, Limit(ItemEffectType.PlayerSizePercent, 2)),
            // Every 3 lower-grade casts, one fewer at 2 and 3 stacks.
            new ArtifactStackSpec(NerFlagId,
                new ItemEffectStackRule(ItemEffectType.HealOnLowerGradeSkillEveryN, configuredStackLimit: 3,
                    configuredStepStartStack: 2, configuredStepInterval: 1, configuredStepCount: 2,
                    configuredIntegerAmountPerStep: -1)),
            // Speed +5%p per stack; the health threshold +5%p at 3, 5, 7 and 9 stacks up to 50%.
            new ArtifactStackSpec(DokkaebiHatId,
                new ItemEffectStackRule(ItemEffectType.MoveSpeedPercentBelowHealth, configuredMagnitudePerStack: 0.05f,
                    configuredStepStartStack: 3, configuredStepInterval: 2, configuredStepCount: 4,
                    configuredHealthThresholdPerStep: 0.05f)),
            // 확률 성장형: the chance keeps growing past 100% (the hit itself stops at 100%).
            new ArtifactStackSpec(BibiSnotId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackPoison, configuredMagnitudePerStack: 0.03f)),
            new ArtifactStackSpec(BlazingBowId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackBurn, configuredMagnitudePerStack: 0.03f)),
            new ArtifactStackSpec(AttattaGunId,
                new ItemEffectStackRule(ItemEffectType.BasicAttackShock, configuredMagnitudePerStack: 0.03f)),
        };

        private static ItemEffectStackRule Limit(ItemEffectType type, int stackLimit) =>
            new(type, configuredStackLimit: stackLimit);

        [MenuItem("Trickal Fan Game/Stack-0/Setup Artifact Stack Rules")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Stack-0");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Stack-0 Artifact Stack Rules");

            int changed = 0;
            foreach (ArtifactStackSpec spec in Specs)
            {
                ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ArtifactSetupUtility.ItemPath(spec.ItemId));
                if (item == null)
                    throw new InvalidOperationException($"Stack-0 updates the existing {spec.ItemId} asset, which is missing.");
                if (SameRules(item.StackRules, spec.Rules) && item.MaxStacks == item.DerivedEffectStackCap) continue;

                Undo.RecordObject(item, "Configure Stack-0 stack rules");
                item.ConfigureStackRules(spec.Rules.ToArray());
                if (!item.IsValid)
                    throw new InvalidOperationException($"{spec.ItemId} stack rules are not valid for its effects.");
                EditorUtility.SetDirty(item);
                changed++;
            }

            // Artifacts without rules lose their old acquisition limit: every effect repeats, so the cap is 0.
            foreach (ItemDefinition item in Pool0ItemPoolSetup.LoadArtifacts())
            {
                if (!item.IsActive || item.MaxStacks == item.DerivedEffectStackCap) continue;
                Undo.RecordObject(item, "Configure Stack-0 effect cap");
                item.ConfigureMaxStacks(item.DerivedEffectStackCap);
                EditorUtility.SetDirty(item);
                changed++;
            }

            if (changed > 0) AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log($"Stack-0 setup complete: {Specs.Count} artifacts carry stack rules ({changed} updated).");
        }

        public static bool SameRules(IReadOnlyList<ItemEffectStackRule> actual, IReadOnlyList<ItemEffectStackRule> expected)
        {
            if (actual.Count != expected.Count) return false;
            for (int index = 0; index < actual.Count; index++)
                if (!SameRule(actual[index], expected[index])) return false;
            return true;
        }

        public static bool SameRule(ItemEffectStackRule left, ItemEffectStackRule right) =>
            left != null && right != null &&
            left.EffectType == right.EffectType &&
            left.StackLimit == right.StackLimit &&
            Mathf.Approximately(left.MagnitudePerStack, right.MagnitudePerStack) &&
            Mathf.Approximately(left.SecondaryMagnitudePerStack, right.SecondaryMagnitudePerStack) &&
            Mathf.Approximately(left.RadiusPerStack, right.RadiusPerStack) &&
            left.StepStartStack == right.StepStartStack &&
            left.StepInterval == right.StepInterval &&
            left.StepCount == right.StepCount &&
            left.IntegerAmountPerStep == right.IntegerAmountPerStep &&
            Mathf.Approximately(left.MagnitudePerStep, right.MagnitudePerStep) &&
            Mathf.Approximately(left.HealthThresholdPerStep, right.HealthThresholdPerStep);
    }
}
