using System;
using System.Collections.Generic;
using TrickalFanGame.Room;

namespace TrickalFanGame.Item
{
    // FakeMagic-0 (앨리스의 가짜마법, plan 33 §3.8, G9): every basic stat the tarot card moves is drawn on its own.
    // Each stat moves by an integer multiple k of its tarot step (TarotCardDraw.StepOf), k from MinimumMultiple to
    // MaximumMultiple, 0 included. k weighs e^(slope × k); the base slope −0.06 makes a big loss more common than a big
    // win. The draw comes from the Run seed and how many fake magics were used before, so a seed replays the same
    // results in order.
    // Luck-0 (docs/34 L7): luck ±n draws n+1 whole bundles of seven multiples and keeps the bundle whose multiple sum
    // is the largest (+n) or the smallest (−n); a tie keeps the bundle drawn first. The first bundle is the luck 0
    // draw; the others come from seeds derived with BundleSalt. The slope stays the same.
    public static class EllisFakeMagicDraw
    {
        public const string ItemId = "jjangsem-ellis-fake-magic";
        public const uint Salt = 0x46414B45u;
        public const int MinimumMultiple = -10;
        public const int MaximumMultiple = 20;
        public const float BaseSlope = -0.06f;
        public const uint BundleSalt = 0x4C55434Bu;

        public static int MultipleCount => MaximumMultiple - MinimumMultiple + 1;

        // The share of multiple k among all multiples for this slope.
        public static double ProbabilityOf(int multiple, float slope)
        {
            if (multiple < MinimumMultiple || multiple > MaximumMultiple)
                throw new ArgumentOutOfRangeException(nameof(multiple));
            double total = 0d;
            for (int k = MinimumMultiple; k <= MaximumMultiple; k++) total += Math.Exp(slope * k);
            return Math.Exp(slope * multiple) / total;
        }

        // One change per stat in TarotCardDraw.Stats order, a zero change included, with the player's luck.
        public static List<TarotStatChange> Draw(int runSeed, int useIndex) =>
            Draw(runSeed, useIndex, Luck.Current);

        public static List<TarotStatChange> Draw(int runSeed, int useIndex, int luck)
        {
            List<int> multiples = DrawLuckyMultiples(runSeed, useIndex, luck);
            List<TarotStatChange> changes = new(multiples.Count);
            for (int index = 0; index < multiples.Count; index++)
            {
                TarotStat stat = TarotCardDraw.Stats[index];
                changes.Add(new TarotStatChange(stat, multiples[index] * TarotCardDraw.StepOf(stat)));
            }

            return changes;
        }

        // The bundle luck keeps among |luck| + 1 bundles.
        public static List<int> DrawLuckyMultiples(int runSeed, int useIndex, int luck)
        {
            List<int> kept = DrawMultiples(runSeed, useIndex);
            int keptSum = Sum(kept);
            int extra = Math.Abs(luck);
            for (int bundle = 1; bundle <= extra; bundle++)
            {
                List<int> candidate = DrawBundle(BundleSeed(runSeed, useIndex, bundle), BaseSlope);
                int sum = Sum(candidate);
                if (luck > 0 ? sum <= keptSum : sum >= keptSum) continue;
                kept = candidate;
                keptSum = sum;
            }

            return kept;
        }

        // Bundle 0 is the luck 0 draw; bundle b > 0 is an extra luck bundle.
        public static uint BundleSeed(int runSeed, int useIndex, int bundle)
        {
            if (bundle < 0) throw new ArgumentOutOfRangeException(nameof(bundle));
            int seed = FloorGenerator.DeriveSeed(runSeed, useIndex, Salt);
            return unchecked((uint)(bundle == 0 ? seed : FloorGenerator.DeriveSeed(seed, bundle, BundleSalt)));
        }

        public static int Sum(IReadOnlyList<int> multiples)
        {
            int sum = 0;
            foreach (int multiple in multiples) sum += multiple;
            return sum;
        }

        // The luck 0 bundle.
        public static List<int> DrawMultiples(int runSeed, int useIndex, float slope = BaseSlope)
        {
            if (useIndex < 0) throw new ArgumentOutOfRangeException(nameof(useIndex));
            return DrawBundle(BundleSeed(runSeed, useIndex, 0), slope);
        }

        private static List<int> DrawBundle(uint state, float slope)
        {
            if (float.IsNaN(slope) || float.IsInfinity(slope)) throw new ArgumentOutOfRangeException(nameof(slope));
            if (state == 0) state = 0x6D2B79F5u;

            double[] weights = new double[MultipleCount];
            double total = 0d;
            for (int index = 0; index < weights.Length; index++)
            {
                weights[index] = Math.Exp(slope * (MinimumMultiple + index));
                total += weights[index];
            }

            List<int> multiples = new(TarotCardDraw.Stats.Length);
            for (int stat = 0; stat < TarotCardDraw.Stats.Length; stat++)
            {
                double roll = NextUnit(ref state) * total;
                int picked = weights.Length - 1;
                for (int index = 0; index < weights.Length; index++)
                {
                    roll -= weights[index];
                    if (roll < 0d)
                    {
                        picked = index;
                        break;
                    }
                }

                multiples.Add(MinimumMultiple + picked);
            }

            return multiples;
        }

        // [0, 1) from 32 random bits.
        private static double NextUnit(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state / 4294967296d;
        }
    }
}
