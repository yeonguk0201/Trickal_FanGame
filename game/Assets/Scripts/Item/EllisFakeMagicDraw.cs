using System;
using System.Collections.Generic;
using TrickalFanGame.Room;

namespace TrickalFanGame.Item
{
    // FakeMagic-0 (앨리스의 가짜마법, plan 33 §3.8, G9): every basic stat the tarot card moves is drawn on its own.
    // Each stat moves by an integer multiple k of its tarot step (TarotCardDraw.StepOf), k from MinimumMultiple to
    // MaximumMultiple, 0 included. k weighs e^(slope × k); the base slope −0.06 makes a big loss more common than a big
    // win. The later luck stat adds to the slope (SlopeFor). The draw comes from the Run seed and how many fake magics
    // were used before, so a seed replays the same results in order.
    public static class EllisFakeMagicDraw
    {
        public const string ItemId = "jjangsem-ellis-fake-magic";
        public const uint Salt = 0x46414B45u;
        public const int MinimumMultiple = -10;
        public const int MaximumMultiple = 20;
        public const float BaseSlope = -0.06f;

        // Luck does not exist yet (docs/12 사용자 아이디어); its per-point value and slope cap are decided with it.
        public static float SlopeFor(float luck) => BaseSlope;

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

        // One change per stat in TarotCardDraw.Stats order, a zero change included.
        public static List<TarotStatChange> Draw(int runSeed, int useIndex, float slope = BaseSlope)
        {
            List<int> multiples = DrawMultiples(runSeed, useIndex, slope);
            List<TarotStatChange> changes = new(multiples.Count);
            for (int index = 0; index < multiples.Count; index++)
            {
                TarotStat stat = TarotCardDraw.Stats[index];
                changes.Add(new TarotStatChange(stat, multiples[index] * TarotCardDraw.StepOf(stat)));
            }

            return changes;
        }

        public static List<int> DrawMultiples(int runSeed, int useIndex, float slope = BaseSlope)
        {
            if (useIndex < 0) throw new ArgumentOutOfRangeException(nameof(useIndex));
            if (float.IsNaN(slope) || float.IsInfinity(slope)) throw new ArgumentOutOfRangeException(nameof(slope));
            uint state = unchecked((uint)FloorGenerator.DeriveSeed(runSeed, useIndex, Salt));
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
