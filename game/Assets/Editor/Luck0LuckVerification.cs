using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Chapel;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Luck-0 (docs/plans/active/34-luck-plan.md): the luck math, luck 0 leaving every roll as it was, a higher luck never giving a
    // worse result for the same draw, the fake magic bundle redraw, the player's luck sources and the stat window row.
    public static class Luck0LuckVerification
    {
        private static readonly int[] Lucks = { -3, -2, -1, 0, 1, 2, 3 };

        // Adds the luck row to the Game Scene's pause stats (saves the Scene), then checks it and the luck rules.
        public static void SetupAndVerifyBatch()
        {
            InGamePresentationSetup.Setup();
            InGamePresentationVerification.Verify();
            Verify();
        }

        // The roll paths luck touches and the checks that pin their seeds. Drop0DropRateVerification is left out
        // while Balance-0 moves its targets (unity-verification-runner).
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Rarity0SpellRarityVerification.Verify();
            FakeMagic0EllisFakeMagicVerification.Verify();
            Week26Spell6Verification.Verify();
            Week27Elif2Verification.Verify();
            ChapelVerification.Verify();
            Week22Chest1Verification.Verify();
            Week22Chest2Verification.Verify();
            Balance1ChestRewardVerification.Verify();
            Week23Obstacle5Verification.Verify();
            Magic1RoletMagicToolVerification.Verify();
            Shop2SpellSupplyVerification.Verify();
            Reroll0GameControllerVerification.Verify();
            Stack0ArtifactStackVerification.Verify();
            PhaseGCombatFoundationVerification.Verify();
            InGamePresentationVerification.Verify();
            Week20DevPanelVerification.Verify();
            Debug.Log("Luck-0 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Item/Verify Luck-0 Luck")]
        public static void Verify()
        {
            try
            {
                Luck.SetCurrentForTesting(null);
                Assert(Luck.Current == 0 || PlayerLuck.Active != null, "Without a player the luck is 0.");
                VerifyChanceMath();
                VerifyWeightedPick();
                VerifyRollSites();
                VerifyFakeMagicBundles();
                VerifyPlayerLuck();
                VerifyStatWindow();
            }
            finally
            {
                Luck.SetCurrentForTesting(null);
            }

            Debug.Log("Luck-0 verification passed.");
        }

        private static void VerifyChanceMath()
        {
            Assert(Near(Luck.Chance(0.5d, 1), 0.75d) && Near(Luck.Chance(0.5d, -1), 0.25d) &&
                   Near(Luck.Chance(0.1d, 2), 1d - Math.Pow(0.9d, 3)) && Near(Luck.Chance(0.1d, -2), 0.001d),
                "Luck +n must be the best of n+1 rolls and −n the worst (L2).");
            Assert(Near(Luck.BadChance(0.25d, 1), 0.0625d) && Near(Luck.BadChance(0.25d, -1), 1d - 0.5625d),
                "A bad result must get rarer with luck and likelier without it.");
            foreach (int luck in Lucks)
            {
                Assert(Luck.Chance(0f, luck) == 0f && Luck.Chance(1f, luck) == 1f && Luck.BadChance(1f, luck) == 1f &&
                       Luck.BadChance(0f, luck) == 0f, "A sure result must stay sure (L3).");
                Assert(Luck.PassesPercent(99, 100, luck) && !Luck.PassesPercent(0, 0, luck),
                       "A sure whole-percent result must stay sure.");
            }

            for (int step = 0; step <= 100; step++)
            {
                float p = step / 100f;
                Assert(Luck.Chance(p, 0) == p && Luck.BadChance(p, 0) == p, "Luck 0 must leave a chance as it is.");
                for (int index = 1; index < Lucks.Length; index++)
                {
                    Assert(Luck.Chance(p, Lucks[index]) >= Luck.Chance(p, Lucks[index - 1]) &&
                           Luck.BadChance(p, Lucks[index]) <= Luck.BadChance(p, Lucks[index - 1]),
                        $"Luck must never lower a good chance or raise a bad one (p {p}).");
                }

                for (int roll = 0; roll < 100; roll++)
                    Assert(Luck.PassesPercent(roll, step, 0) == roll < step &&
                           Luck.PassesBadPercent(roll, step, 0) == roll < step,
                        "Luck 0 must leave a whole-percent roll as it is.");
            }

            Assert(Luck.Format(0) == "0" && Luck.Format(2) == "+2" && Luck.Format(-1) == "-1",
                "Luck shows as 0, +n or −n.");
        }

        private static void VerifyWeightedPick()
        {
            System.Random random = new(3401);
            for (int table = 0; table < 300; table++)
            {
                int count = random.Next(1, 9);
                int[] weights = Enumerable.Range(0, count).Select(_ => random.Next(0, 6) == 0 ? 0 : random.Next(1, 40))
                    .ToArray();
                int[] ranks = Enumerable.Range(0, count).Select(_ => random.Next(0, 4)).ToArray();
                int total = weights.Sum();
                if (total == 0)
                {
                    Assert(Luck.PickIndex(weights, ranks, 0, 1) == -1, "A table without weight picks nothing.");
                    continue;
                }

                for (int roll = 0; roll < total; roll++)
                {
                    Assert(Luck.PickIndex(weights, ranks, roll, 0) == Walk(weights, roll),
                        "Luck 0 must pick what the caller's own walk picks.");
                    for (int index = 1; index < Lucks.Length; index++)
                    {
                        int lower = Luck.PickIndex(weights, ranks, roll, Lucks[index - 1]);
                        int higher = Luck.PickIndex(weights, ranks, roll, Lucks[index]);
                        Assert(lower >= 0 && higher >= 0 && weights[lower] > 0 && weights[higher] > 0 &&
                               ranks[higher] >= ranks[lower],
                            $"With the same roll a higher luck must not pick a worse rank (table {table}, roll {roll}).");
                    }
                }
            }

            // The reward rarity shares follow "at least this good" raised by luck: Epic at +1 is 1 − 0.97².
            int[] rarity = { 60, 25, 12, 3 };
            int[] rarityRanks = { 0, 1, 2, 3 };
            foreach (int luck in new[] { -1, 1, 2 })
            {
                int[] counts = new int[4];
                for (int roll = 0; roll < 100; roll++) counts[Luck.PickIndex(rarity, rarityRanks, roll, luck)]++;
                double atLeastRare = Luck.Chance(0.15d, luck);
                double epic = Luck.Chance(0.03d, luck);
                Assert(Math.Abs(counts[3] / 100d - epic) <= 0.011d &&
                       Math.Abs((counts[2] + counts[3]) / 100d - atLeastRare) <= 0.011d,
                    $"Luck {luck} must give the raised rarity shares (epic {counts[3]}, rare+ {counts[2] + counts[3]}).");
            }

            // Inside one rank the weights keep their shares.
            int[] same = { 10, 30 };
            int[] sameRanks = { 1, 1 };
            for (int roll = 0; roll < 40; roll++)
                Assert(Luck.PickIndex(same, sameRanks, roll, 2) == Walk(same, roll),
                    "Entries of one rank must not be reordered by luck.");
        }

        private static void VerifyRollSites()
        {
            ChestContentTable chests =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            ResourceDropTable drops = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(Week18Obstacle1Setup.DropTablePath);
            Assert(chests != null && chests.TryValidate(out _) && drops != null && drops.TryValidate(out _),
                "The chest and obstacle drop tables are missing or invalid.");
            List<ItemDefinition> artifacts = AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Items" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<ItemDefinition>)
                .Where(item => item != null && item.IsValid && item.IsActive && item.Kind == ItemKind.Artifact).ToList();
            Assert(artifacts.Select(item => item.Rarity).Distinct().Count() >= 3,
                "The artifacts must mix rarities for the reward check.");
            List<ItemDefinition> spells = chests.Spells.ToList();
            ChestRewardRates rates = chests.RatesFor(3);

            bool anyChange = false;
            for (int seed = 1; seed <= 600; seed++)
            {
                int[] dropHit = new int[Lucks.Length];
                int[] chestHit = new int[Lucks.Length];
                int[] count = new int[Lucks.Length];
                int[] gift = new int[Lucks.Length];
                int[] convert = new int[Lucks.Length];
                int[] wallet = new int[Lucks.Length];
                int[] champion = new int[Lucks.Length];
                int[] raises = new int[Lucks.Length];
                int[] reward = new int[Lucks.Length];
                int[] spell = new int[Lucks.Length];
                int[] critical = new int[Lucks.Length];
                int[] poison = new int[Lucks.Length];
                int[] coin = new int[Lucks.Length];
                float unit = (seed * 0.6180339887f) % 1f;
                for (int index = 0; index < Lucks.Length; index++)
                {
                    Luck.SetCurrentForTesting(Lucks[index]);
                    dropHit[index] = drops.TryRoll(seed * 7919, out _) ? 1 : 0;
                    chestHit[index] = chests.TryRollChest(seed * 104729, out _) ? 1 : 0;
                    count[index] = chests.RollContents(seed, ChestKind.Normal, rates, false).Consumables.Count;
                    gift[index] = SpeakyGift.IsGift(SpeakyGift.Roll(seed, 10f, 2f, 5, 10).Kind) ? 1 : 0;
                    convert[index] = PermanentElif.ShouldConvert(seed, "F1-R2", "obstacle-01", seed % 3) ? 1 : 0;
                    wallet[index] = PermanentElif.RollWallet(seed, "artifact-aisia-wallet");
                    champion[index] = ChampionKillReward.Rolls(2, seed, seed % 4) ? 1 : 0;
                    raises[index] = TarotCardDraw.Draw(seed, 0).Count(change => change.Amount > 0f);
                    reward[index] = (int)ArtifactRewardSelector.BuildCandidates(artifacts, null, seed, "luck-check")[0]
                        .Definition.Rarity;
                    spell[index] = (int)spells[SpellRaritySelector.PickIndex(spells, unit)].Rarity;
                    critical[index] = DamageCalculator.Resolve(new DamageContext(null, DamageSourceType.PlayerProjectile,
                        10f, criticalChance: 0.2f, criticalDamageMultiplier: 2f), unit).IsCritical ? 1 : 0;
                    poison[index] = EnemyStatusEffects.RollsPoison(new PoisonSettings(0.3f, 0.1f, 3f, 1f, 3), unit)
                        ? 1
                        : 0;
                    coin[index] = PlayerSingleUseEffects.LuckyGoldRoll(1 + seed % 10, 1, 10, Lucks[index]);
                }

                int zero = Array.IndexOf(Lucks, 0);
                Luck.SetCurrentForTesting(null);
                Assert(dropHit[zero] == (drops.TryRoll(seed * 7919, out _) ? 1 : 0) &&
                       count[zero] == chests.RollContents(seed, ChestKind.Normal, rates, false).Consumables.Count &&
                       coin[zero] == 1 + seed % 10,
                    "Luck 0 must roll exactly like no luck.");
                foreach ((int[] values, string what) in new[]
                         {
                             (dropHit, "obstacle drop"), (chestHit, "clear chest"), (count, "chest consumable count"),
                             (gift, "Speaky gift"), (convert, "elif conversion"), (wallet, "wallet elif"),
                             (champion, "champion drop"), (raises, "tarot raises"), (reward, "artifact rarity"),
                             (spell, "spell rarity"), (critical, "critical hit"), (poison, "poison"),
                             (coin, "random coin"),
                         })
                {
                    for (int index = 1; index < values.Length; index++)
                        Assert(values[index] >= values[index - 1],
                            $"A higher luck must not give a worse {what} for seed {seed}.");
                    anyChange |= values[0] != values[^1];
                }
            }

            Assert(anyChange, "Luck ±3 must change some results over 600 seeds.");
        }

        private static void VerifyFakeMagicBundles()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                List<int> first = EllisFakeMagicDraw.DrawMultiples(seed, seed % 3);
                Assert(EllisFakeMagicDraw.DrawLuckyMultiples(seed, seed % 3, 0).SequenceEqual(first) &&
                       EllisFakeMagicDraw.Draw(seed, seed % 3, 0).Select(change => change.Amount).SequenceEqual(
                           first.Select((multiple, index) =>
                               multiple * TarotCardDraw.StepOf(TarotCardDraw.Stats[index]))),
                    "Luck 0 must keep the first fake magic bundle.");
                int previous = int.MinValue;
                foreach (int luck in Lucks)
                {
                    List<int> kept = EllisFakeMagicDraw.DrawLuckyMultiples(seed, seed % 3, luck);
                    Assert(kept.Count == TarotCardDraw.Stats.Length, "A bundle holds one multiple per stat.");
                    int sum = EllisFakeMagicDraw.Sum(kept);
                    Assert(sum >= previous, $"A higher luck must keep a bundle with a larger sum (seed {seed}).");
                    previous = sum;
                }

                // Equal sums keep the bundle drawn first, so a kept later bundle is strictly better or worse.
                List<int> plusOne = EllisFakeMagicDraw.DrawLuckyMultiples(seed, seed % 3, 1);
                List<int> minusOne = EllisFakeMagicDraw.DrawLuckyMultiples(seed, seed % 3, -1);
                Assert((plusOne.SequenceEqual(first) || EllisFakeMagicDraw.Sum(plusOne) > EllisFakeMagicDraw.Sum(first)) &&
                       (minusOne.SequenceEqual(first) ||
                        EllisFakeMagicDraw.Sum(minusOne) < EllisFakeMagicDraw.Sum(first)),
                    "A tie must keep the first bundle (L7).");
                Assert(EllisFakeMagicDraw.BundleSeed(seed, 0, 0) != EllisFakeMagicDraw.BundleSeed(seed, 0, 1),
                    "Extra bundles need their own seeds.");
            }
        }

        private static void VerifyPlayerLuck()
        {
            GameObject player = new("Luck-0 Player", typeof(Health), typeof(PlayerStats));
            GameObject progressObject = new("Luck-0 Progress", typeof(RunProgress));
            try
            {
                PlayerLuck luck = player.AddComponent<PlayerLuck>();
                Assert(Luck.Current == 0 && luck.Total == 0, "A new player's luck is 0.");
                luck.AddArtifactLuck(1);
                Assert(PlayerLuck.Active == luck && Luck.Current == 1, "The game must roll with the player's luck.");
                luck.SetDevelopmentLuck(-2);
                RunProgress progress = progressObject.GetComponent<RunProgress>();
                progress.RecordRoomEntry(1, 2);
                luck.BindRunProgress(progress);
                luck.SetTemporaryLuck("check-room", 2, TemporaryLuckExpiry.LeaveRoom);
                luck.SetTemporaryLuck("check-timed", 3, TemporaryLuckExpiry.Seconds, 5f);
                Assert(luck.ArtifactLuck == 1 && luck.TemporaryLuck == 5 && luck.Total == 4 && Luck.Current == 4,
                    "Luck must be artifacts + temporary sources (+ development) (L5).");
                luck.SetTemporaryLuck("check-timed", 1, TemporaryLuckExpiry.Seconds, 5f);
                Assert(luck.TemporaryLuck == 3, "Setting a source again must replace it.");
                luck.AdvanceTemporaryLuck(4f);
                Assert(luck.TemporaryLuck == 3, "A timed source must last its seconds.");
                luck.AdvanceTemporaryLuck(1.5f);
                Assert(luck.TemporaryLuck == 2 && !luck.TryGetTemporaryLuck("check-timed", out _, out _, out _),
                    "A timed source must end when its seconds run out.");
                progress.RecordRoomEntry(1, 2);
                Assert(luck.TemporaryLuck == 2, "Entering the same room again must keep a room source.");
                progress.RecordRoomEntry(1, 3);
                Assert(luck.TemporaryLuck == 0, "Leaving the room must end a room source.");
                luck.ClearArtifactLuck();
                luck.SetDevelopmentLuck(0);
                Assert(luck.Total == 0, "Clearing the artifact share must leave no luck.");
                Object.DestroyImmediate(luck);
                Assert(PlayerLuck.Active == null && Luck.Current == 0, "Without a player luck component the luck is 0.");
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(progressObject);
            }
        }

        private static void VerifyStatWindow()
        {
            GameObject player = new("Luck-0 Stat Player", typeof(Health), typeof(PlayerStats));
            try
            {
                PlayerStats stats = player.GetComponent<PlayerStats>();
                string[] values = GamePauseArtifactView.BuildStatValues(stats);
                Assert(values.Length == GamePauseArtifactView.StatRowCount && values[^1] == "0",
                    "The stat window must show luck last, even at 0 (L6).");
                float criticalBefore = stats.CriticalChance;
                PlayerLuck luck = player.AddComponent<PlayerLuck>();
                luck.AddArtifactLuck(2);
                values = GamePauseArtifactView.BuildStatValues(stats);
                Assert(values[^1] == "+2" && Mathf.Approximately(stats.CriticalChance, criticalBefore) &&
                       values[3] == $"{criticalBefore * 100f:0.#}%",
                    "The stat window must show +2 luck and the critical chance before luck.");
                Assert(GamePauseArtifactView.BuildStatValues(null).Length == GamePauseArtifactView.StatRowCount,
                    "The empty stat window needs every row.");
                Assert(InGamePresentationSetup.PauseStatKeys.Length == GamePauseArtifactView.StatRowCount &&
                       InGamePresentationSetup.PauseStatKeys[^1] == "Luck" &&
                       InGamePresentationSetup.LoadSprite(InGamePresentationSetup.StatLuck) != null,
                    "The pause stat rows need a luck row with its icon.");
                float lowest = InGamePresentationSetup.StatRowTop -
                               (InGamePresentationSetup.PauseStatKeys.Length - 1) * InGamePresentationSetup.StatRowStep;
                Assert(lowest - 22f >= -InGamePresentationSetup.StatsBoxSize.y / 2f,
                    "Every stat row must fit inside the stat box.");
            }
            finally
            {
                Object.DestroyImmediate(player);
            }
        }

        private static int Walk(IReadOnlyList<int> weights, int roll)
        {
            for (int index = 0; index < weights.Count; index++)
            {
                if (roll < weights[index]) return index;
                roll -= weights[index];
            }

            return -1;
        }

        private static bool Near(double left, double right) => Math.Abs(left - right) < 1e-9;

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[Luck-0] " + message);
        }
    }
}
