using System.Collections.Generic;
using System.Text.RegularExpressions;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    public static class ArtifactEffectDescription
    {
        // Exclusive-0: the character-exclusive line is gold and starts on its own line (TMP rich text).
        public const string ExclusiveColor = "#FFD24A";

        // The description without rich text tags, for glyph checks.
        public static string PlainText(string description) =>
            string.IsNullOrEmpty(description) ? string.Empty : Regex.Replace(description, "<[^>]+>", string.Empty);

        // Stack-0: an artifact has no acquisition limit. The line shows the held stacks and, for an artifact whose
        // effects all stop growing, the effect cap after which rewards stop offering it.
        public static string StackLine(ItemDefinition definition, int heldStacks)
        {
            int cap = definition != null ? definition.MaxStacks : 0;
            return cap > 0 ? $"현재 스택 {heldStacks} / 효과 최대 {cap}" : $"현재 스택 {heldStacks}";
        }

        // Reward cards, the shop and pickups describe one copy (what taking it gives).
        public static string Build(ItemDefinition definition) => Build(definition, 1);

        // Stack-0: the ESC artifact list describes what the held stacks give together. A growing effect shows its
        // grown value (ItemEffectStackRule), a limited one stops at its limit, and the rest add up per stack.
        public static string Build(ItemDefinition definition, int heldStacks)
        {
            if (definition == null) return string.Empty;
            int stacks = Mathf.Max(1, heldStacks);

            IReadOnlyList<ItemEffectEntry> effects = definition.Effects;
            if (effects.Count == 0)
            {
                return BuildLegacy(definition.EffectType, definition.EffectValue);
            }

            List<string> parts = new();
            foreach (ItemEffectEntry effect in effects)
            {
                string part = effect != null && effect.EffectType == ItemEffectType.EnhancedDrone
                    ? DroneText(effect, stacks)
                    : BuildEffect(Stacked(definition, effect, stacks));
                if (!string.IsNullOrEmpty(part)) parts.Add(part);
            }

            string description = string.Join(" · ", parts);
            // Exclusive-0: the character-exclusive effects follow on a gold line under their character's name.
            if (definition.HasExclusiveEffects)
            {
                List<string> exclusiveParts = new();
                foreach (ItemEffectEntry effect in definition.ExclusiveEffects)
                {
                    string part = effect != null && effect.EffectType == ItemEffectType.EnhancedDroneStrength
                        ? DroneStrengthText(definition, effect, stacks)
                        : BuildEffect(Stacked(definition, effect, stacks));
                    if (!string.IsNullOrEmpty(part)) exclusiveParts.Add(part);
                }

                if (exclusiveParts.Count > 0)
                    description += $"\n<color={ExclusiveColor}>{CharacterName(definition.ExclusiveCharacterId)} 전용: " +
                                   string.Join(" · ", exclusiveParts) + "</color>";
            }

            return description;
        }

        // The values one artifact's effect has with this many held, the way PlayerInventory applies them.
        private static ItemEffectEntry Stacked(ItemDefinition definition, ItemEffectEntry effect, int stacks)
        {
            if (effect == null || stacks <= 1) return effect;
            // Acquire effects (gold, shield, charge) act once per pickup, so the text stays per pickup.
            if (ItemEffectStackRule.IsAcquireEffect(effect.EffectType)) return effect;
            ItemEffectStackRule rule = definition.GetStackRule(effect.EffectType);
            if (rule != null && rule.Grows) return rule.Resolve(effect, stacks);
            int repeats = rule != null ? rule.EffectiveStacks(stacks) : stacks;
            return Repeated(effect, repeats);
        }

        // An effect applied in full `repeats` times. Stats add up, move speed penalties multiply and 칸타의 팽이 adds
        // one bounce per stack; effects that do not add up keep their one-copy text.
        private static ItemEffectEntry Repeated(ItemEffectEntry effect, int repeats)
        {
            if (repeats <= 1) return effect;
            switch (effect.EffectType)
            {
                case ItemEffectType.AttackDamage:
                case ItemEffectType.AttackDamagePercent:
                case ItemEffectType.SkillDamagePercent:
                case ItemEffectType.CriticalChance:
                case ItemEffectType.AttackSpeedPercent:
                case ItemEffectType.MaxHealth:
                case ItemEffectType.MaxHealthFlat:
                case ItemEffectType.MoveSpeed:
                case ItemEffectType.MoveSpeedPercent:
                case ItemEffectType.ProjectileSpeedPercent:
                case ItemEffectType.ProjectileLifetimePercent:
                case ItemEffectType.ProjectileSizePercent:
                case ItemEffectType.BasicAttackDamagePercent:
                case ItemEffectType.PlayerSizePercent:
                case ItemEffectType.CriticalDamage:
                case ItemEffectType.StatusTickDamagePercent:
                case ItemEffectType.UltimateDamagePercent:
                case ItemEffectType.BasicAttackDamagePenaltyPercent:
                case ItemEffectType.ShieldGainBonus:
                case ItemEffectType.HealOnKill:
                case ItemEffectType.HealOnKillMaxHealthPercent:
                    return WithMagnitude(effect, effect.Magnitude * repeats);
                case ItemEffectType.MoveSpeedPenaltyPercent:
                    return WithMagnitude(effect, 1f - Mathf.Pow(1f - effect.Magnitude, repeats));
                // Honey-1: the first stack's factor, then the further stacks' factor once per extra stack.
                case ItemEffectType.ProjectileSpeedFactor:
                    return WithMagnitude(effect, effect.Magnitude * Mathf.Pow(effect.SecondaryMagnitude, repeats - 1));
                case ItemEffectType.MultiShot:
                case ItemEffectType.Pierce:
                case ItemEffectType.MaxSP:
                case ItemEffectType.Luck:
                case ItemEffectType.SkillProjectileBonusAtSP:
                    return effect.WithStackValues(effect.Magnitude, effect.SecondaryMagnitude, effect.Radius,
                        effect.IntegerAmount * repeats, effect.HealthThreshold);
                case ItemEffectType.BounceBetweenEnemies:
                    return effect.WithStackValues(effect.Magnitude * repeats, effect.SecondaryMagnitude, effect.Radius,
                        effect.IntegerAmount + repeats - 1, effect.HealthThreshold);
                default:
                    return effect;
            }
        }

        private static ItemEffectEntry WithMagnitude(ItemEffectEntry effect, float magnitude) =>
            effect.WithStackValues(magnitude, effect.SecondaryMagnitude, effect.Radius, effect.IntegerAmount,
                effect.HealthThreshold);

        // Playable characters are few, so their display names live here rather than in a lookup asset.
        private static string CharacterName(string characterId) => characterId switch
        {
            "erpin" => "에르핀",
            "elena" => "엘레나",
            _ => characterId,
        };

        // Drone-0 (엘레나의 강화드론): one drone per stack up to IntegerAmount, then more damage per drone.
        private static string DroneText(ItemEffectEntry effect, int stacks)
        {
            int drones = Mathf.Min(stacks, Mathf.Max(1, effect.IntegerAmount));
            float damage = effect.Magnitude + effect.SecondaryMagnitude * Mathf.Max(0, stacks - effect.IntegerAmount);
            return $"드론 {drones}대가 {Number(effect.IntervalSeconds)}초마다(공격속도 적용) 가까운 적에게 공격력의 " +
                   $"{Percent(damage)} 투사체 발사" +
                   (stacks < effect.IntegerAmount ? $" (중복 획득 시 드론 +1, 최대 {effect.IntegerAmount}대)" : string.Empty);
        }

        private static string DroneStrengthText(ItemDefinition definition, ItemEffectEntry effect, int stacks)
        {
            ItemEffectEntry drone = null;
            foreach (ItemEffectEntry candidate in definition.Effects)
                if (candidate != null && candidate.EffectType == ItemEffectType.EnhancedDrone) drone = candidate;
            float growth = drone != null
                ? drone.SecondaryMagnitude * Mathf.Max(0, stacks - drone.IntegerAmount)
                : 0f;
            return $"{Number(effect.IntervalSeconds)}초마다 공격력의 {Percent(effect.Magnitude + growth)}";
        }

        private static string BuildLegacy(ItemEffectType type, float value)
        {
            return type switch
            {
                ItemEffectType.AttackDamage => $"공격력 +{Number(value)}",
                ItemEffectType.MaxHealth => $"최대 HP +{Hearts(value)}",
                ItemEffectType.MoveSpeed => $"이동속도 +{Number(value)}",
                ItemEffectType.MultiShot => $"투사체 +{Mathf.RoundToInt(value)}",
                ItemEffectType.Pierce => $"관통 +{Mathf.RoundToInt(value)}",
                ItemEffectType.HealOnKill => $"처치 시 HP {Hearts(value)} 회복",
                _ => type.ToString(),
            };
        }

        private static string BuildEffect(ItemEffectEntry effect)
        {
            if (effect == null) return string.Empty;

            return effect.EffectType switch
            {
                ItemEffectType.AttackDamage => $"공격력 +{Number(effect.Magnitude)}",
                ItemEffectType.MaxHealth => $"최대 HP +{Hearts(effect.Magnitude)}",
                ItemEffectType.MoveSpeed => $"이동속도 +{Number(effect.Magnitude)}",
                ItemEffectType.MultiShot => $"투사체 +{effect.IntegerAmount}",
                ItemEffectType.Pierce => $"관통 +{effect.IntegerAmount}",
                ItemEffectType.HealOnKill => $"처치 시 HP {Hearts(effect.Magnitude)} 회복",
                ItemEffectType.AttackDamagePercent => $"공격력 +{Percent(effect.Magnitude)}",
                ItemEffectType.SkillDamagePercent => $"스킬 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.CriticalChance => $"치명타 확률 +{PercentPoint(effect.Magnitude)}",
                ItemEffectType.AttackSpeedPercent => $"공격속도 +{Percent(effect.Magnitude)}",
                ItemEffectType.MaxHealthDamageAura => $"주변 적에게 초당 최대 HP의 {Percent(effect.Magnitude)} 피해",
                ItemEffectType.MaxHealthFlat => $"최대 HP +{Hearts(effect.Magnitude)}",
                ItemEffectType.ShieldOnAcquireMaxHealthPercent => $"획득 시 최대 HP {Percent(effect.Magnitude)} 방어막",
                ItemEffectType.MoveSpeedPercentBelowHealth =>
                    $"HP {Percent(effect.HealthThreshold)} 이하 이동속도 +{Percent(effect.Magnitude)}",
                ItemEffectType.HealOnKillMaxHealthPercent =>
                    $"처치 시 최대 HP의 {Percent(effect.Magnitude)} 회복",
                ItemEffectType.DistanceDamage =>
                    $"{Number(effect.MinimumDistance)}~{Number(effect.MaximumDistance)}m 거리 비례 피해 최대 +{Percent(effect.Magnitude)}",
                ItemEffectType.SplitAfterPierce => $"첫 관통 시 분열탄 {effect.IntegerAmount}개",
                ItemEffectType.MaxSP => $"최대 SP +{effect.IntegerAmount}",
                ItemEffectType.SkillProjectileBonusAtSP => $"저학년 투사체 +{effect.IntegerAmount}",
                ItemEffectType.MoveSpeedPercent => $"이동속도 +{Percent(effect.Magnitude)}",
                ItemEffectType.MoveSpeedPenaltyPercent => $"이동속도 -{Percent(effect.Magnitude)}",
                ItemEffectType.NextCombatRoomAttackDamagePercent =>
                    $"다음 전투방 기본 공격 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.BossRoomAttackSpeedPercent =>
                    $"보스방 공격속도 +{Percent(effect.Magnitude)}",
                ItemEffectType.BossRoomMoveSpeedPercent =>
                    $"보스방 이동속도 +{Percent(effect.Magnitude)}",
                ItemEffectType.HealOverTimeBelowHealthOnce =>
                    $"HP {Percent(effect.HealthThreshold)} 이하 시 {Number(effect.DurationSeconds)}초간 최대 HP의 {Percent(effect.Magnitude)} 회복 (층당 1회)",
                ItemEffectType.HealOnKillEveryN =>
                    $"적 {effect.IntegerAmount}마리 처치마다 HP {Hearts(effect.Magnitude)} 회복 (스택마다 필요 처치 -1)",
                ItemEffectType.AttackDamageAura =>
                    $"반경 {Number(effect.Radius)}m 적에게 {Number(effect.IntervalSeconds)}초마다 공격력의 {Percent(effect.Magnitude)} 피해",
                ItemEffectType.BasicAttackHitLightning =>
                    $"기본 공격 {effect.IntegerAmount}회 적중마다 공격력의 {Percent(effect.Magnitude)} 번개 피해",
                ItemEffectType.RestoreAllSPWithOvercharge => effect.IntegerAmount > 0
                    ? $"SP를 최대치 +{effect.IntegerAmount}까지 즉시 회복 (초과분은 SP 사용 시 사라짐)"
                    : "SP를 최대치까지 즉시 회복",
                ItemEffectType.RegenerateSPHalvesOverTime =>
                    $"{Number(effect.DurationSeconds)}초간 {Number(effect.IntervalSeconds)}초마다 SP {SPHalves(effect.IntegerAmount)} 회복",
                ItemEffectType.CurrentRoomBasicAttackDamagePercent =>
                    $"사용한 전투방에서 기본 공격 피해 +{Percent(effect.Magnitude)} (방을 떠나면 해제)",
                ItemEffectType.CurrentBossRoomSpeedPercent =>
                    $"사용한 보스방에서 공격속도 +{Percent(effect.Magnitude)}·이동속도 +{Percent(effect.SecondaryMagnitude)} (방을 떠나면 해제)",
                ItemEffectType.ProjectileSpeedPercent => $"탄속 +{Percent(effect.Magnitude)} (사거리 증가)",
                ItemEffectType.ProjectileLifetimePercent => $"사거리 +{Percent(effect.Magnitude)}",
                ItemEffectType.EscapeToFloorStartRoom =>
                    "전투 중 현재 층 시작방으로 탈출 (탈출한 방은 다시 들어가면 처음부터 시작)",
                ItemEffectType.Flight => "비행 (구덩이·장애물 위 이동, 벽·문은 통과 불가)",
                ItemEffectType.ProjectileSizePercent => $"투사체 크기 +{Percent(effect.Magnitude)}",
                ItemEffectType.PlayerSizePercent => $"몸 크기 +{Percent(effect.Magnitude)}",
                ItemEffectType.BasicAttackDamagePercent => $"기본 공격 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.BasicAttackDamagePenaltyPercent => $"기본 공격 피해 -{Percent(effect.Magnitude)}",
                ItemEffectType.UltimateDamagePercent => $"고학년 스킬 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.UltimateCooldownReductionPercent => $"고학년 쿨타임 -{Percent(effect.Magnitude)}",
                ItemEffectType.DirectDamagePercentVsDebuffed =>
                    $"디버프 걸린 적에게 주는 직접 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.ShieldGainBonus => $"방어막을 얻을 때 {Hearts(effect.Magnitude)} 더",
                ItemEffectType.BasicAttackPoison =>
                    $"기본 공격 적중 시 {Percent(effect.Magnitude)} 확률로 중독 ({Number(effect.DurationSeconds)}초간 " +
                    $"{Number(effect.IntervalSeconds)}초마다 공격력의 {Percent(effect.SecondaryMagnitude)} 피해, " +
                    $"최대 {effect.IntegerAmount}중첩)",
                ItemEffectType.HealOnLowerGradeSkillEveryN =>
                    $"저학년 스킬 {effect.IntegerAmount}회 시전마다 HP {Hearts(effect.Magnitude)} 회복",
                ItemEffectType.ShieldOnCombatRoomEntry =>
                    $"전투방에 들어갈 때마다 방어막 {Hearts(effect.Magnitude)} 획득 (HP와 방어막 합 15칸까지)",
                ItemEffectType.ExecuteBelowHealth =>
                    $"피해를 준 적의 HP가 {Percent(effect.Magnitude)} 이하면 즉시 처치 (보스 제외)",
                ItemEffectType.MariDynamite =>
                    "폭탄이 더 강력한 마리의 다이너마이트로 바뀜" +
                    (effect.IntegerAmount > 0
                        ? " · 터지면 불꽃이 튀어 추가 피해"
                        : string.Empty),
                ItemEffectType.BasicAttackHitExplosion =>
                    $"기본 공격 {effect.IntegerAmount}회 적중마다 반경 {Number(effect.Radius)}m에 공격력의 " +
                    $"{Percent(effect.Magnitude)} 폭발 피해",
                ItemEffectType.BasicAttackBurn =>
                    $"기본 공격 적중 시 {Percent(effect.Magnitude)} 확률로 화상 ({Number(effect.DurationSeconds)}초간 " +
                    $"{Number(effect.IntervalSeconds)}초마다 공격력의 {Percent(effect.SecondaryMagnitude)} 피해)",
                ItemEffectType.BasicAttackShock =>
                    $"기본 공격 적중 시 {Percent(effect.Magnitude)} 확률로 감전 ({Number(effect.DurationSeconds)}초간 " +
                    $"이동속도 -{Percent(effect.SecondaryMagnitude)}, 최대 {effect.IntegerAmount}중첩)",
                ItemEffectType.BasicAttackHoneySlow =>
                    $"기본 공격에 맞은 적은 {Number(effect.DurationSeconds)}초간 이동속도 -{Percent(effect.Magnitude)}",
                // Shotgun-0: a factor grown back to 1 (엘프식 산탄총 at three stacks) leaves no cost to show.
                ItemEffectType.ProjectileSpeedFactor => effect.Magnitude >= 0.999f
                    ? string.Empty
                    : $"탄속 -{Percent(1f - effect.Magnitude)}",
                ItemEffectType.AttackSpeedFactor => effect.Magnitude >= 0.999f
                    ? string.Empty
                    : $"공격속도 -{Percent(1f - effect.Magnitude)}",
                ItemEffectType.BasicShotDamageFactor => $"탄당 피해 {Percent(effect.Magnitude)}",
                ItemEffectType.StatusTickDamagePercent => $"상태이상 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.DirectDamagePercentVsBurning =>
                    $"화상에 걸린 적에게 주는 직접 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.SkillDamagePercentVsShocked =>
                    $"감전된 적에게 스킬 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.CriticalBonusVsShocked =>
                    $"감전된 적에게 치명타 확률 +{PercentPoint(effect.SecondaryMagnitude)}·치명타 피해 " +
                    $"+{PercentPoint(effect.Magnitude)}",
                ItemEffectType.CriticalDamage => $"치명타 피해 +{PercentPoint(effect.Magnitude)}",
                ItemEffectType.NegateLethalDamageOnce =>
                    $"모험당 1회 사망 피해 무효 후 {Number(effect.DurationSeconds)}초간 무적",
                ItemEffectType.KillFrenzy =>
                    $"적 처치 시 {Number(effect.DurationSeconds)}초간 기본 공격 피해 +{Percent(effect.Magnitude)}·공격속도 " +
                    $"+{Percent(effect.SecondaryMagnitude)} (최대 {effect.IntegerAmount}중첩, 끝난 뒤 " +
                    $"{Number(effect.IntervalSeconds)}초간 재발동 불가)",
                ItemEffectType.KillFrenzyKnockbackPercent => $"중첩당 넉백 +{Percent(effect.Magnitude)}",
                ItemEffectType.GainGoldOnAcquire => $"획득 시 골드 +{Number(effect.Magnitude)} (보유 한도 99까지)",
                ItemEffectType.GainPermanentElifRollOnAcquire => "획득 시 엘리프 0~4개",
                ItemEffectType.BounceBetweenEnemies =>
                    (effect.Magnitude > 0f ? $"기본 공격 피해 -{Percent(effect.Magnitude)}, " : "") +
                    $"기본 공격이 적을 맞히면 가까운 다른 적에게 {effect.IntegerAmount}회 튕김 (튕길 때마다 " +
                    $"피해 -{Percent(1f - effect.ScaleMultiplier)}, 같은 적을 다시 맞히면 " +
                    $"-{Percent(1f - effect.SecondaryMagnitude)})",
                ItemEffectType.SplitOnHit =>
                    $"적을 맞히면 그 적의 상하좌우 {effect.IntegerAmount}방향으로 분열 (분열탄 피해 " +
                    $"{Percent(effect.SecondaryMagnitude)})",
                ItemEffectType.WaterStreamAttack =>
                    "기본 공격이 벽까지 뻗는 물줄기로 변경 · 물줄기는 화상을 입히지 않음",
                ItemEffectType.GainShield => $"방어막 {Hearts(effect.Magnitude)} 획득",
                ItemEffectType.SpawnHealthPickups => $"주변에 딸기맛 캡슐 {effect.IntegerAmount}개 생성",
                ItemEffectType.GainRandomGold =>
                    $"골드 {effect.IntegerAmount}~{Number(effect.Magnitude)} 무작위 획득",
                ItemEffectType.CurrentRoomCriticalBonus =>
                    $"사용한 전투방에서 치명타 확률 +{PercentPoint(effect.SecondaryMagnitude)}·치명타 피해 " +
                    $"+{PercentPoint(effect.Magnitude)} (방을 떠나면 해제)",
                ItemEffectType.ReduceAndRecoverDamageTaken =>
                    $"{Number(effect.DurationSeconds)}초간 받는 피해 -{Hearts(effect.Magnitude)}, 피해를 받으면 " +
                    $"{Number(effect.IntervalSeconds)}초 뒤 그 피해 +{Hearts(effect.IntegerAmount)} 회복",
                ItemEffectType.DuplicateRoomChestsAndPickups =>
                    "현재 방의 열지 않은 상자와 바닥 소모품을 하나씩 복제 (복제 상자는 내용물을 따로 추첨)",
                ItemEffectType.FreeCurrentShopOffers =>
                    "현재 상점의 남은 상품을 모두 무료로 변경 (상점 밖에서는 사용 불가)",
                ItemEffectType.PowerRoomBlast =>
                    $"방의 모든 적에게 공격력 {Percent(effect.Magnitude)} 피해 (보스가 아닌 적은 " +
                    $"{Number(effect.ScaleMultiplier)}배), 맞힌 적 1명당 {Number(effect.DurationSeconds)}초간 피해 " +
                    $"+{Percent(effect.SecondaryMagnitude)} (최대 " +
                    $"+{Percent(effect.SecondaryMagnitude * effect.IntegerAmount)})",
                ItemEffectType.PowerProtectiveBlanket =>
                    $"{Number(effect.DurationSeconds)}초간 받는 피해 -{Hearts(effect.Magnitude)} (최소 반 칸), " +
                    $"{Number(effect.IntervalSeconds)}초마다 HP {Hearts(effect.IntegerAmount)} 회복",
                ItemEffectType.PowerSmite =>
                    $"체력이 가장 높은 적 1명(보스 우선)에게 공격력 {Percent(effect.Magnitude)} 번개와 감전 " +
                    $"{effect.IntegerAmount}스택" + (effect.Radius > 0f
                        ? $", 주변 적에게 공격력 {Percent(effect.ScaleMultiplier)}와 감전 " +
                          $"{PlayerPowerEffects.SmiteSplashShockStacks}스택"
                        : ""),
                ItemEffectType.PowerStunRoomEnemies =>
                    $"방의 모든 적 {Number(effect.DurationSeconds)}초 기절 (보스 포함)",
                ItemEffectType.PowerRoomEnemyVulnerability =>
                    $"방의 모든 적이 {Number(effect.DurationSeconds)}초간 받는 피해 +{Percent(effect.Magnitude)}",
                ItemEffectType.PowerGainShield =>
                    $"방어막 {Hearts(effect.Magnitude)} 획득" +
                    (effect.SecondaryMagnitude > 0f
                        ? $", 방어막이 남아 있는 동안 이동속도 +{Percent(effect.SecondaryMagnitude)}"
                        : string.Empty) + " (HP·방어막 합 15칸 상한)",
                ItemEffectType.PowerOverdrive =>
                    $"{Number(effect.DurationSeconds)}초간 공격속도 +{Percent(effect.Magnitude)}·이동속도 " +
                    $"+{Percent(effect.SecondaryMagnitude)}·고학년 스킬 쿨타임 {Percent(effect.ScaleMultiplier)} 감소",
                ItemEffectType.PowerRestoreSP => $"SP {effect.IntegerAmount}칸 즉시 회복",
                ItemEffectType.PowerOvercharge =>
                    "권능 게이지를 한 번 더 채울 수 있음" +
                    (effect.IntegerAmount > 0 ? $" · 획득 시 권능 {effect.IntegerAmount}칸 충전" : string.Empty),
                ItemEffectType.CurrentRoomPulseDamage =>
                    $"현재 방에서 {Number(effect.DurationSeconds)}초 동안 {Number(effect.IntervalSeconds)}초마다 모든 적에게 " +
                    $"공격력 {Percent(effect.Magnitude)} 피해",
                ItemEffectType.CurrentRoomPulseHeal =>
                    $"{Number(effect.IntervalSeconds)}초마다 HP {Hearts(effect.IntegerAmount)} 회복 (방 클리어·이탈 시 종료)",
                ItemEffectType.CurrentRoomEnemyDamageReduction =>
                    $"현재 방의 적에게 받는 피해 {Number(effect.DurationSeconds)}초간 {Percent(effect.Magnitude)} 감소 " +
                    "(최소 반 칸)",
                ItemEffectType.CurrentRoomDamageMultiplier =>
                    $"현재 방에서 주는 피해 {Number(effect.Magnitude)}배 (권능·상태이상·폭탄 제외, 방 이탈 시 해제)",
                ItemEffectType.StunAndCutRandomEnemies =>
                    $"무작위 적 {effect.IntegerAmount}명 {Number(effect.DurationSeconds)}초 기절, 최대 체력 " +
                    $"{Percent(effect.Magnitude)} 감소" +
                    (effect.SecondaryMagnitude > 0f
                        ? $" (보스는 {Percent(effect.SecondaryMagnitude)})"
                        : " (보스 포함)"),
                ItemEffectType.CurrentRoomPulseSP =>
                    $"{Number(effect.IntervalSeconds)}초마다 SP {SPHalves(effect.IntegerAmount)} 회복",
                ItemEffectType.CurrentRoomEnemyPoison =>
                    $"현재 방의 모든 적에게 중독 {effect.IntegerAmount}중첩 ({Number(effect.DurationSeconds)}초간 " +
                    $"{Number(effect.IntervalSeconds)}초마다 중첩당 공격력 {Percent(effect.Magnitude)} 피해)",
                ItemEffectType.RevealCurrentFloorMap => "현재 층 지도 전체 공개 (비밀방은 위치만 표시)",
                ItemEffectType.GainGold => $"골드 +{effect.IntegerAmount} (보유 한도 99까지)",
                ItemEffectType.CurrentRoomBasicAttackHoming =>
                    $"현재 방에서 기본 공격이 앞쪽 {Number(effect.Radius)}m 안의 적을 유도 추적 (유도 계수 " +
                    $"{Number(effect.Magnitude)}, 방 이탈 시 해제)",
                ItemEffectType.TeleportToBossRoom => "현재 층 보스방으로 즉시 이동해 보스전 시작 (보스방 안에서는 사용 불가)",
                ItemEffectType.TeleportToGoldiShop =>
                    "현재 층 비밀방을 골디 상점으로 바꿈 (전투 중·비밀방이 없거나 보상을 받았으면 사용 불가)",
                ItemEffectType.RandomStatShift => TarotDescription(),
                ItemEffectType.RerollCurrentRoomRewards =>
                    "현재 방에서 드롭을 포함한 획득 가능한 보상을 모두 다시 뽑음",
                ItemEffectType.ReplaceHeldArtifacts =>
                    "50% 확률로 가진 아티팩트를 모두 새로 뽑거나, 모두 그중 하나로 바꿈 (아티팩트가 없으면 사용 불가)",
                ItemEffectType.GambleBasicStats => "기본 능력치가 무작위로 크게 바뀜",
                ItemEffectType.Luck => $"행운 {TrickalFanGame.Item.Luck.Format(effect.IntegerAmount)}",
                ItemEffectType.EnhancedDrone => DroneText(effect, 1),
                ItemEffectType.EnhancedDroneStrength =>
                    $"{Number(effect.IntervalSeconds)}초마다 공격력의 {Percent(effect.Magnitude)}",
                ItemEffectType.CurrentRoomLuckBoost =>
                    $"현재 방에서 행운 +{effect.IntegerAmount}, 행운이 음수면 양수로 뒤집음 (방 이탈 시 해제)",
                _ => effect.EffectType.ToString(),
            };
        }

        // 앨리스의 타로카드: the drop chance follows TarotCardDraw. The per-stat steps stay out of the short text.
        private static string TarotDescription() =>
            $"무작위 능력치 1~2개 증가, {TarotCardDraw.DropPercent}% 확률로 다른 1~2개 감소";

        private static string SPHalves(int halves) => halves == 1
            ? "반 칸"
            : halves % 2 == 0 ? $"{halves / 2}칸" : $"{halves / 2}.5칸";

        private static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
        // Player HP values are half-heart units: 1 unit = half a heart.
        private static string Hearts(float units)
        {
            int roundedUnits = Mathf.RoundToInt(units);
            if (roundedUnits == 1) return "반 칸";
            return roundedUnits % 2 == 0
                ? $"{roundedUnits / 2}칸"
                : $"{roundedUnits / 2}.5칸";
        }

        // Keeps fractions such as 33.61%p (아멜리아의 E-Pad 클래식).
        private static string PercentPoint(float value) => Number(Mathf.Round(value * 10000f) / 100f) + "%p";
        private static string Number(float value) => Mathf.Approximately(value, Mathf.Round(value))
            ? Mathf.RoundToInt(value).ToString()
            : value.ToString("0.##");
    }
}
