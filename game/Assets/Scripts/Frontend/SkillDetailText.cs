using System;
using System.Globalization;
using TrickalFanGame.Player;

namespace TrickalFanGame.Frontend
{
    // Numbers shown for the low- and high-grade skills on the character select tip and the skill upgrade cards.
    // They follow PlayerSkill, SkillProgressionRules and the PlayerUltimate values of the game scene;
    // Menu3CharacterVerification fails when the scene values drift from the constants here.
    public static class SkillDetailText
    {
        public const string NextLevelColor = "#3E8E2E"; // upgrade preview on the cream cards
        public const int LowGradeSpCost = 1;
        public const float HighGradeDamageMultiplier = 2f;
        public const float HighGradeDashSeconds = 10f;
        public const float HighGradeStunSeconds = 0.4f;
        public const float HighGradeCooldownSeconds = 30f;

        public static int Projectiles(int level) =>
            PlayerSkill.BaseProjectileCount + SkillProgressionRules.LowerGradeProjectileBonus(level);

        public static float LowGradeDamagePercent(int level) => SkillProgressionRules.DamageMultiplier(level) * 100f;

        public static float HighGradeDamagePercent(int level) =>
            SkillProgressionRules.DamageMultiplier(level) * HighGradeDamageMultiplier * 100f;

        public static float HighGradeCooldown(int level) =>
            HighGradeCooldownSeconds * SkillProgressionRules.HighGradeCooldownMultiplier(level);

        // Character select: the values at the given level.
        public static string LowGradeSummary(int level) =>
            $"마력탄 {Projectiles(level)}발 · 한 발당 공격력의 {Percent(LowGradeDamagePercent(level))}";

        public static string HighGradeSummary(int level) =>
            $"공격력의 {Percent(HighGradeDamagePercent(level))} 범위 피해 · 최대 {Seconds(HighGradeDashSeconds)} 돌진";

        // Skill upgrade: this level's values with the next level's in parentheses where an upgrade changes them.
        public static string LowGradeDetail(int level, int maxLevel)
        {
            int? next = level < maxLevel ? level + 1 : null;
            int bonusLevel = FirstLevel(l => SkillProgressionRules.LowerGradeProjectileBonus(l) > 0);
            string hint = bonusLevel > 0 && level + 1 < bonusLevel ? $" · Lv.{bonusLevel}에 마력탄 +1발" : "";
            return $"마력탄 {Pair(level, next, l => $"{Projectiles(l)}발")} · " +
                   $"한 발당 공격력의 {Pair(level, next, l => Percent(LowGradeDamagePercent(l)))}\n" +
                   $"SP {LowGradeSpCost} 소모{hint}";
        }

        public static string HighGradeDetail(int level, int maxLevel)
        {
            int? next = level < maxLevel ? level + 1 : null;
            int cooldownLevel = FirstLevel(l => SkillProgressionRules.HighGradeCooldownMultiplier(l) < 1f);
            string hint = cooldownLevel > 0 && level + 1 < cooldownLevel
                ? $" · Lv.{cooldownLevel}에 재사용 -{Percent((1f - SkillProgressionRules.HighGradeCooldownMultiplier(cooldownLevel)) * 100f)}"
                : "";
            return $"공격력의 {Pair(level, next, l => Percent(HighGradeDamagePercent(l)))} 범위 피해 · " +
                   $"{Seconds(HighGradeStunSeconds)} 기절\n" +
                   $"최대 {Seconds(HighGradeDashSeconds)} 돌진 · 재사용 {Pair(level, next, l => Seconds(HighGradeCooldown(l)))}{hint}";
        }

        internal static string InlineStats(int level, int maxLevel, bool high)
        {
            int? next = level < maxLevel ? level + 1 : null;
            if (!high)
                return $"SP {LowGradeSpCost} 소모   ·   마력탄 {Pair(level, next, n => $"{Projectiles(n)}발")}";
            return $"최대 {Seconds(HighGradeDashSeconds)} 돌진   ·   기절 {Seconds(HighGradeStunSeconds)}   ·   " +
                   $"재사용 {Pair(level, next, n => Seconds(HighGradeCooldown(n)))}";
        }

        internal static string UpgradePreview(int level, int maxLevel, bool high)
        {
            string Damage(int n) => Percent(high ? HighGradeDamagePercent(n) : LowGradeDamagePercent(n));
            return level >= maxLevel ? $"{Damage(level)}  MAX" : $"{Damage(level)} → {Damage(level + 1)}";
        }

        private static string Pair(int level, int? next, Func<int, string> format)
        {
            string now = format(level);
            if (next == null) return now;
            string after = format(next.Value);
            return after == now ? now : $"{now}<color={NextLevelColor}>({after})</color>";
        }

        private static int FirstLevel(Func<int, bool> condition)
        {
            for (int level = SkillProgressionRules.MinimumLevel; level <= SkillProgressionRules.MaximumLevel; level++)
                if (condition(level)) return level;
            return 0;
        }

        private static string Percent(float value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture) + "%";

        private static string Seconds(float value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "초";
    }
}
