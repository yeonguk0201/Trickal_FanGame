using System;
using System.Collections.Generic;

namespace TrickalFanGame.Item
{
    // Luck-0 (docs/plans/active/34-luck-plan.md, 사용자 결정 2026-12-03): luck is an integer, 0 by default, with no bound. Luck +n
    // acts as rolling n+1 times and keeping the best result, -n as rolling n+1 times and keeping the worst. Only the
    // threshold a roll is compared to changes: callers still draw one number, so luck 0 gives exactly today's result,
    // and with the same draw a higher luck never gives a worse result. A sure result (0% or 100%) stays sure.
    public static class Luck
    {
        private static int? currentOverride;

        // The luck of the player in play (PlayerLuck), or 0 without one.
        public static int Current
        {
            get
            {
                if (currentOverride.HasValue) return currentOverride.Value;
                PlayerLuck active = PlayerLuck.Active;
                return active != null ? active.Total : 0;
            }
        }

        // Editor verification only: pins Current (null lets the player's luck through again).
        public static void SetCurrentForTesting(int? luck) => currentOverride = luck;

        // The chance a good result of chance p happens: +n 1 − (1−p)^(n+1), −n p^(n+1).
        public static double Chance(double p, int luck)
        {
            if (luck == 0 || double.IsNaN(p) || p <= 0d || p >= 1d) return p;
            int rolls = Math.Abs(luck) + 1;
            return luck > 0 ? Math.Max(p, 1d - Math.Pow(1d - p, rolls)) : Math.Min(p, Math.Pow(p, rolls));
        }

        public static float Chance(float p, int luck) => luck == 0 ? p : (float)Chance((double)p, luck);

        // The chance a bad result of chance p happens (an explosion, a prank): luck makes it rarer.
        public static double BadChance(double p, int luck)
        {
            if (luck == 0 || double.IsNaN(p) || p <= 0d || p >= 1d) return p;
            return 1d - Chance(1d - p, luck);
        }

        public static float BadChance(float p, int luck) => luck == 0 ? p : (float)BadChance((double)p, luck);

        // A whole-percent roll in [0, 100) against a whole-percent chance of a good or a bad result.
        public static bool PassesPercent(long roll, int percent, int luck) =>
            luck == 0 ? roll < percent : roll < Chance(percent / 100d, luck) * 100d;

        public static bool PassesBadPercent(long roll, int percent, int luck) =>
            luck == 0 ? roll < percent : roll < BadChance(percent / 100d, luck) * 100d;

        // A weighted pick. weights and ranks are in the caller's order; a higher rank is a better result and equal
        // ranks have no order between them. roll is in [0, total weight), as the caller would walk its list. Luck 0
        // returns the entry the roll falls into in the caller's order. Otherwise the roll keeps its place in a list
        // sorted best rank first, the rank shares become "at least this good" chances raised by Chance, and the
        // entry inside the chosen rank keeps its weight share. -1 when no entry has weight.
        public static int PickIndex(IReadOnlyList<double> weights, IReadOnlyList<int> ranks, double roll, int luck)
        {
            if (weights == null || ranks == null || weights.Count != ranks.Count)
                throw new ArgumentException("Every weight needs a rank.");
            double total = 0d;
            int lastPositive = -1;
            for (int index = 0; index < weights.Count; index++)
            {
                if (weights[index] <= 0d) continue;
                total += weights[index];
                lastPositive = index;
            }

            if (lastPositive < 0) return -1;
            // A roll past the end (callers clamp, so only by rounding) counts as the very end of the last entry.
            int original = -1;
            double offset = 0d;
            double walk = Math.Max(0d, roll);
            for (int index = 0; index < weights.Count; index++)
            {
                if (weights[index] <= 0d) continue;
                if (walk < weights[index])
                {
                    original = index;
                    offset = walk;
                    break;
                }

                walk -= weights[index];
            }

            if (original < 0)
            {
                original = lastPositive;
                offset = weights[lastPositive] * (1d - 1e-12);
            }

            if (luck == 0) return original;

            List<int> distinct = new();
            for (int index = 0; index < ranks.Count; index++)
                if (weights[index] > 0d && !distinct.Contains(ranks[index])) distinct.Add(ranks[index]);
            if (distinct.Count < 2) return original;
            distinct.Sort((left, right) => right.CompareTo(left));

            double[] groupWeight = new double[distinct.Count];
            for (int index = 0; index < weights.Count; index++)
                if (weights[index] > 0d) groupWeight[distinct.IndexOf(ranks[index])] += weights[index];

            int originalGroup = distinct.IndexOf(ranks[original]);
            double position = 0d;
            for (int group = 0; group < originalGroup; group++) position += groupWeight[group];
            for (int index = 0; index < original; index++)
                if (weights[index] > 0d && ranks[index] == ranks[original]) position += weights[index];
            position += offset;
            double unit = position / total;

            double previousLucky = 0d;
            double cumulative = 0d;
            for (int group = 0; group < distinct.Count; group++)
            {
                cumulative += groupWeight[group];
                double lucky = group == distinct.Count - 1 ? 1d : Chance(cumulative / total, luck);
                if (unit < lucky && lucky > previousLucky)
                {
                    double share = (unit - previousLucky) / (lucky - previousLucky);
                    double target = Math.Max(0d, Math.Min(share, 1d)) * groupWeight[group];
                    int lastInGroup = -1;
                    for (int index = 0; index < weights.Count; index++)
                    {
                        if (weights[index] <= 0d || ranks[index] != distinct[group]) continue;
                        lastInGroup = index;
                        if (target < weights[index]) return index;
                        target -= weights[index];
                    }

                    return lastInGroup;
                }

                previousLucky = lucky;
            }

            return original;
        }

        // Whole-number weights, as most tables hold them.
        public static int PickIndex(IReadOnlyList<int> weights, IReadOnlyList<int> ranks, long roll, int luck)
        {
            double[] converted = new double[weights.Count];
            for (int index = 0; index < converted.Length; index++) converted[index] = weights[index];
            return PickIndex(converted, ranks, roll, luck);
        }

        // Ranks for items: a rarer item is better.
        public static int[] RarityRanks(IReadOnlyList<ItemDefinition> items)
        {
            int[] ranks = new int[items.Count];
            for (int index = 0; index < ranks.Length; index++) ranks[index] = items[index] != null ? (int)items[index].Rarity : 0;
            return ranks;
        }

        // Ranks equal to the position: the later entry is better (a larger count or amount).
        public static int[] AscendingRanks(int count)
        {
            int[] ranks = new int[count];
            for (int index = 0; index < count; index++) ranks[index] = index;
            return ranks;
        }

        // Display text for the stat window: "0", "+1", "-2".
        public static string Format(int luck) => luck > 0 ? $"+{luck}" : luck.ToString();

        // Luck-2 (행복해져라~, docs/34 L15): what one use adds to the luck it finds. At 0 or more it adds boost; a
        // negative luck flips its sign, so it adds twice its size (−3 gains +6 and ends at +3).
        public static int HappyBoostGain(int luck, int boost) => luck < 0 ? -2 * luck : boost;
    }
}
