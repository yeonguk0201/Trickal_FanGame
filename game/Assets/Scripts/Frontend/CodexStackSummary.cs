using System.Collections.Generic;
using System.Globalization;
using TrickalFanGame.Item;

namespace TrickalFanGame.Frontend
{
    // Codex-0 (docs/39): what each further stack of an artifact changes, in short lines under the codex description.
    // The lines come from the artifact's stack rules (ItemEffectStackRule) and MaxStacks, so a retuned rule needs no
    // text change here. Only the short effect names below are written by hand; the codex verifier fails when an
    // artifact has a rule for an effect that has no name yet.
    public static class CodexStackSummary
    {
        private static readonly Dictionary<ItemEffectType, string> Names = new()
        {
            [ItemEffectType.AttackDamageAura] = "주변 피해",
            [ItemEffectType.MoveSpeedPercentBelowHealth] = "이동속도",
            [ItemEffectType.HealOnKillEveryN] = "처치 회복",
            [ItemEffectType.DistanceDamage] = "거리 추가 피해",
            [ItemEffectType.ProjectileLifetimePercent] = "사거리 증가",
            [ItemEffectType.SplitOnHit] = "분열",
            [ItemEffectType.DirectDamagePercentVsDebuffed] = "디버프 적 피해",
            [ItemEffectType.MaxSP] = "최대 SP 증가",
            [ItemEffectType.UltimateCooldownReductionPercent] = "고학년 쿨타임 감소",
            [ItemEffectType.SkillProjectileBonusAtSP] = "투사체 추가",
            [ItemEffectType.HealOverTimeBelowHealthOnce] = "회복량",
            [ItemEffectType.BasicAttackHitLightning] = "번개 피해",
            [ItemEffectType.Flight] = "비행",
            [ItemEffectType.BasicAttackPoison] = "중독 확률",
            [ItemEffectType.PlayerSizePercent] = "몸 크기 증가",
            [ItemEffectType.HealOnLowerGradeSkillEveryN] = "저학년 스킬 회복",
            [ItemEffectType.ShieldOnCombatRoomEntry] = "방어막",
            [ItemEffectType.ExecuteBelowHealth] = "즉시 처치 기준",
            [ItemEffectType.BasicAttackHitExplosion] = "폭발 피해",
            [ItemEffectType.BasicAttackBurn] = "화상 확률",
            [ItemEffectType.BasicAttackShock] = "감전 확률",
            [ItemEffectType.BasicAttackHoneySlow] = "꿀 감속",
            [ItemEffectType.DirectDamagePercentVsBurning] = "화상 적 직접 피해",
            [ItemEffectType.SkillDamagePercentVsShocked] = "감전 적 스킬 피해",
            [ItemEffectType.CriticalBonusVsShocked] = "감전 적 치명타 보너스",
            [ItemEffectType.KillFrenzy] = "처치 연격 기본 공격 피해",
            [ItemEffectType.KillFrenzyKnockbackPercent] = "처치 연격 넉백",
            [ItemEffectType.NegateLethalDamageOnce] = "사망 피해 무효화",
            [ItemEffectType.WaterStreamAttack] = "물줄기 공격",
            [ItemEffectType.MariDynamite] = "다이너마이트",
            // Shotgun-0 (엘프식 산탄총) and Pistol-0 (시스트의 권총).
            [ItemEffectType.MultiShot] = "투사체 추가",
            [ItemEffectType.Pierce] = "관통",
            [ItemEffectType.BasicShotDamageFactor] = "탄당 피해",
            [ItemEffectType.AttackSpeedFactor] = "공격속도 배율",
            [ItemEffectType.ProjectileSpeedFactor] = "탄속 배율",
        };

        private static readonly Dictionary<ItemEffectType, string> SecondaryNames = new()
        {
            [ItemEffectType.KillFrenzy] = "공격속도",
        };

        private static readonly Dictionary<ItemEffectType, string> CountNames = new()
        {
            [ItemEffectType.HealOnKillEveryN] = "필요 처치 수",
            [ItemEffectType.BasicAttackHitLightning] = "필요 적중 수",
            [ItemEffectType.BasicAttackHitExplosion] = "필요 적중 수",
            [ItemEffectType.HealOnLowerGradeSkillEveryN] = "필요 시전 수",
        };

        // Effects without a rule repeat in full per stack; these repeat differently
        // (ArtifactEffectDescription.Repeated).
        private static readonly Dictionary<ItemEffectType, string> RepeatNotes = new()
        {
            [ItemEffectType.MoveSpeedPenaltyPercent] = "이동속도 감소는 곱으로 쌓임",
            [ItemEffectType.BounceBetweenEnemies] = "스택마다 튕김 +1회",
            [ItemEffectType.ProjectileSpeedFactor] = "탄속 감소는 2개째부터 5%씩 곱으로 쌓임",
        };

        public static bool HasName(ItemEffectType type) => Names.ContainsKey(type);

        public static List<string> Lines(ItemDefinition definition)
        {
            List<string> lines = new();
            if (definition == null || definition.Kind != ItemKind.Artifact) return lines;

            bool plain = false, acquire = false;
            List<string> notes = new();
            int cap = definition.MaxStacks;
            foreach (ItemEffectEntry effect in AllEffects(definition))
            {
                if (effect == null) continue;
                ItemEffectType type = effect.EffectType;
                if (ItemEffectStackRule.IsAcquireEffect(type))
                {
                    acquire = true;
                    continue;
                }
                ItemEffectStackRule rule = definition.GetStackRule(type);
                if (rule == null)
                {
                    plain = true;
                    if (RepeatNotes.TryGetValue(type, out string note) && !notes.Contains(note)) notes.Add(note);
                    continue;
                }
                AddRuleLines(lines, rule, cap);
            }

            if (plain)
            {
                // Rule lines first; the plain "adds up" line and its exceptions follow.
                lines.Add(lines.Count > 0 ? "그 밖의 효과는 스택마다 그대로 더해짐"
                    : notes.Count > 0 ? "효과가 스택마다 그대로 더해짐" : "모든 효과가 스택마다 그대로 더해짐");
                lines.AddRange(notes);
            }
            if (acquire) lines.Add("획득 효과는 얻을 때마다 다시 발동");
            if (cap > 0) lines.Add($"효과 최대 {cap}스택");
            return lines;
        }

        private static IEnumerable<ItemEffectEntry> AllEffects(ItemDefinition definition)
        {
            foreach (ItemEffectEntry effect in definition.Effects) yield return effect;
            if (!definition.HasExclusiveEffects) yield break;
            foreach (ItemEffectEntry effect in definition.ExclusiveEffects) yield return effect;
        }

        private static void AddRuleLines(List<string> lines, ItemEffectStackRule rule, int cap)
        {
            ItemEffectType type = rule.EffectType;
            string name = Names.TryGetValue(type, out string known) ? known : "효과";
            int limit = rule.StackLimit;
            int lastStep = rule.HasSteps ? rule.StepStartStack + (rule.StepCount - 1) * rule.StepInterval : 0;
            string until = limit > 1 && limit != cap && limit != lastStep ? $" ({limit}스택까지)" : string.Empty;

            List<string> grows = new();
            if (rule.MagnitudePerStack != 0f) grows.Add($"{name} {Signed(rule.MagnitudePerStack, type)}");
            if (rule.SecondaryMagnitudePerStack != 0f)
            {
                string secondary = SecondaryNames.TryGetValue(type, out string s) ? s : "보조 효과";
                grows.Add($"{secondary} {Percent(rule.SecondaryMagnitudePerStack)}");
            }
            if (rule.RadiusPerStack != 0f) grows.Add($"반경 +{Number(rule.RadiusPerStack)}m");

            List<string> steps = new();
            if (rule.HasSteps && rule.StepInterval > 0)
            {
                string at = StepText(rule);
                if (rule.IntegerAmountPerStep != 0)
                {
                    string count = CountNames.TryGetValue(type, out string c) ? c : "횟수";
                    steps.Add($"{at} {count} {rule.IntegerAmountPerStep.ToString("+0;-0", CultureInfo.InvariantCulture)}");
                }
                if (rule.HealthThresholdPerStep != 0f)
                    steps.Add($"{at} 발동 HP 기준 {Percent(rule.HealthThresholdPerStep)}");
                if (rule.MagnitudePerStep != 0f) steps.Add($"{at} {name} {Signed(rule.MagnitudePerStep, type)}");
            }

            if (grows.Count > 0) lines.Add("스택당 " + string.Join(", ", grows) + (steps.Count > 0 ? string.Empty : until));
            for (int i = 0; i < steps.Count; i++)
                lines.Add(steps[i] + (i == steps.Count - 1 && grows.Count == 0 ? until : string.Empty));
            if (grows.Count == 0 && steps.Count == 0)
                lines.Add(limit == 1 ? $"{name}: 중첩되지 않음" : $"{name}: {limit}스택까지 중첩");
        }

        private static string StepText(ItemEffectStackRule rule)
        {
            int first = rule.StepStartStack;
            int last = first + (rule.StepCount - 1) * rule.StepInterval;
            if (rule.StepInterval == 1) return $"{first}~{last}스택은 스택마다";
            List<string> at = new();
            for (int i = 0; i < rule.StepCount; i++) at.Add((first + i * rule.StepInterval).ToString(CultureInfo.InvariantCulture));
            return string.Join("·", at) + "스택에";
        }

        // 긴급 보호 벨트 counts its shield in half hearts (2 = 1 heart), like the other HP values.
        private static string Signed(float value, ItemEffectType type)
        {
            if (type == ItemEffectType.ShieldOnCombatRoomEntry)
                return "+" + (value == 1f ? "반 칸" : Number(value / 2f) + "칸");
            return Percent(value);
        }

        private static string Percent(float fraction) =>
            (fraction >= 0f ? "+" : "-") + Number(System.Math.Abs(fraction) * 100f) + "%p";

        private static string Number(float value) =>
            System.Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);
    }
}
