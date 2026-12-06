using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Chapel
{
    public enum SpeakyGiftKind
    {
        Gold,
        Bomb,
        Key,
        // Pranks (2026-11-30 사용자 결정): she takes a little instead of giving.
        LoseHeart,
        LoseSP,
        LoseGold,
    }

    public readonly struct SpeakyGiftResult
    {
        public SpeakyGiftResult(SpeakyGiftKind kind, int amount)
        {
            Kind = kind;
            Amount = amount;
        }

        public SpeakyGiftKind Kind { get; }
        // Gold and resources in their own units; LoseHeart in health units.
        public int Amount { get; }
        public bool IsPrank => Kind is SpeakyGiftKind.LoseHeart or SpeakyGiftKind.LoseSP or SpeakyGiftKind.LoseGold;
    }

    // Chapel-1: what 스피키 imitating 네르 gives instead of 네르's 3택1. Mostly a small consumable, sometimes a prank
    // that takes a heart (never the last one), an SP or a little gold. A prank that cannot take anything falls to the
    // next prank, then to a gift. The roll is fixed per Run and room, so talking again cannot reroll it.
    public static class SpeakyGift
    {
        public const int GiftGold = 3;
        public const int PrankGold = 3;
        public const int PrankSP = 1;

        private static readonly (SpeakyGiftKind Kind, int Weight)[] Weights =
        {
            (SpeakyGiftKind.Gold, 20),
            (SpeakyGiftKind.Bomb, 20),
            (SpeakyGiftKind.Key, 20),
            (SpeakyGiftKind.LoseHeart, 15),
            (SpeakyGiftKind.LoseSP, 10),
            (SpeakyGiftKind.LoseGold, 15),
        };

        private static readonly SpeakyGiftKind[] PrankFallback =
            { SpeakyGiftKind.LoseHeart, SpeakyGiftKind.LoseGold, SpeakyGiftKind.LoseSP };

        public static int TotalWeight
        {
            get
            {
                int total = 0;
                foreach ((SpeakyGiftKind _, int weight) in Weights) total += weight;
                return total;
            }
        }

        public static int WeightOf(SpeakyGiftKind kind)
        {
            foreach ((SpeakyGiftKind candidate, int weight) in Weights)
                if (candidate == kind) return weight;
            return 0;
        }

        public static int Seed(int runSeed, string roomId)
        {
            unchecked
            {
                uint hash = 2166136261u ^ (uint)runSeed;
                foreach (char character in roomId ?? string.Empty) hash = (hash ^ character) * 16777619u;
                hash ^= hash >> 15;
                hash *= 0x2C1B3C6Du;
                hash ^= hash >> 12;
                return (int)(hash & 0x7FFFFFFF);
            }
        }

        // healthUnits and heartUnits are in the player's health units (2 per heart).
        // Luck-0: a gift (gold, bomb, key) is the good result and a prank the bad one, so luck makes a gift
        // likelier. Which gift or prank keeps its weight.
        public static bool IsGift(SpeakyGiftKind kind) =>
            kind is SpeakyGiftKind.Gold or SpeakyGiftKind.Bomb or SpeakyGiftKind.Key;

        public static SpeakyGiftResult Roll(int seed, float health, float heartUnits, int sp, int gold)
        {
            int pick = Mathf.Abs(seed) % TotalWeight;
            int[] weights = new int[Weights.Length];
            int[] ranks = new int[Weights.Length];
            for (int index = 0; index < Weights.Length; index++)
            {
                weights[index] = Weights[index].Weight;
                ranks[index] = IsGift(Weights[index].Kind) ? 1 : 0;
            }

            int picked = Luck.PickIndex(weights, ranks, pick, Luck.Current);
            SpeakyGiftKind rolled = picked >= 0 ? Weights[picked].Kind : Weights[^1].Kind;

            if (TryResolve(rolled, health, heartUnits, sp, gold, out SpeakyGiftResult result)) return result;
            foreach (SpeakyGiftKind prank in PrankFallback)
                if (TryResolve(prank, health, heartUnits, sp, gold, out result)) return result;
            return new SpeakyGiftResult(SpeakyGiftKind.Gold, GiftGold);
        }

        private static bool TryResolve(SpeakyGiftKind kind, float health, float heartUnits, int sp, int gold,
            out SpeakyGiftResult result)
        {
            int amount = kind switch
            {
                SpeakyGiftKind.Gold => GiftGold,
                SpeakyGiftKind.Bomb or SpeakyGiftKind.Key => 1,
                // Never below one heart: "하트가 1이 아닐때".
                SpeakyGiftKind.LoseHeart => Mathf.FloorToInt(Mathf.Min(heartUnits, health - heartUnits) + 0.0001f),
                SpeakyGiftKind.LoseSP => sp >= PrankSP ? PrankSP : 0,
                SpeakyGiftKind.LoseGold => Mathf.Min(PrankGold, gold),
                _ => 0,
            };
            result = new SpeakyGiftResult(kind, amount);
            return amount > 0;
        }

        public static SpeakyGiftResult Roll(int seed, Health health, PlayerSP sp, RunProgress progress)
        {
            float heart = health != null && health.UsesHealthUnits ? HealthUnits.UnitsPerHeart : 1f;
            return Roll(seed, health != null && !health.IsDead ? health.CurrentHealth : 0f, heart,
                sp != null ? sp.CurrentSP : 0,
                progress != null ? progress.GetResourceCount(RunResourceType.Gold) : 0);
        }

        public static void Apply(SpeakyGiftResult result, GameObject source, Health health, PlayerSP sp,
            RunProgress progress)
        {
            switch (result.Kind)
            {
                case SpeakyGiftKind.Gold:
                    progress?.TryAddResource(RunResourceType.Gold, result.Amount);
                    // 2026-12-07 사용자 결정: her gold sounds like gold picked up off the floor.
                    CombatSfx.Play(CombatSfxCue.GoldPickup);
                    break;
                case SpeakyGiftKind.Bomb:
                    progress?.TryAddResource(RunResourceType.Bomb, result.Amount);
                    break;
                case SpeakyGiftKind.Key:
                    progress?.TryAddResource(RunResourceType.Key, result.Amount);
                    break;
                case SpeakyGiftKind.LoseHeart:
                    if (health == null || health.IsDead) break;
                    health.DrainHealth(result.Amount, new DamageContext(source, DamageSourceType.Environment,
                        result.Amount, sourceDisplayName: ChapelScript.SpeakyName));
                    // 2026-12-01 사용자 결정: the 꿀밤 lands like an enemy hit — the hurt sound and a light shake.
                    CombatSfx.Play(CombatSfxCue.PlayerHurt);
                    CameraShake.Play();
                    break;
                case SpeakyGiftKind.LoseSP:
                    sp?.TrySpend(result.Amount);
                    break;
                case SpeakyGiftKind.LoseGold:
                    progress?.TrySpendResource(RunResourceType.Gold, result.Amount);
                    break;
            }
        }
    }
}
