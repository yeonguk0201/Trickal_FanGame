using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // FakeMagic-0 (plan 33 §3.8, G9): 앨리스의 가짜마법 is a Rare jjangsem spell in the chest jjangsem list only, with
    // the user artwork. Each use draws every tarot stat on its own, an integer multiple −10~+20 of its tarot step weighted
    // e^(−0.06k), from the Run seed and use count. The share is kept apart from the tarot, only it may pass the overall
    // caps up to the fake magic caps, critical chance may pass 100% (a sure critical, no conversion), and the old floors
    // stay.
    public static class FakeMagic0EllisFakeMagicVerification
    {
        private const float Tolerance = 0.001f;

        public static void SetupAndVerifyBatch()
        {
            FakeMagic0EllisFakeMagicSetup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(FakeMagic0EllisFakeMagicSetup.ItemPath);
            string tableGuid = AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath);
            FakeMagic0EllisFakeMagicSetup.Setup();
            Assert(!string.IsNullOrWhiteSpace(guid) &&
                   guid == AssetDatabase.AssetPathToGUID(FakeMagic0EllisFakeMagicSetup.ItemPath) &&
                   tableGuid == AssetDatabase.AssetPathToGUID(Week22Chest1Setup.ChestContentTablePath),
                "FakeMagic-0 setup changed the fake magic or the chest content table GUID.");
            Verify();
        }

        // Also re-runs what the new caps and the new jjangsem touch: the tarot, overall caps and cap-aware weights,
        // the other jjangsem spells and chest lists, the panel, the user artwork and the Backend contract.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week26Spell6Verification.Verify();
            Pool1StackLimitVerification.Verify();
            Stack0ArtifactStackVerification.Verify();
            Magic1RoletMagicToolVerification.Verify();
            Week26Jjangsem2Verification.Verify();
            Week22Chest2Verification.Verify();
            Week20DevPanelVerification.Verify();
            UserArtworkVerification.Verify();
            BetaVerify0ContractVerification.Verify();
            Debug.Log("FakeMagic-0 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Power/Verify FakeMagic-0 Ellis Fake Magic")]
        public static void Verify()
        {
            ItemDefinition item = ValidateContract();
            ChestContentTable table = ValidateAcquisitionPath(item);
            ValidateDraw();
            ValidateStats();
            ValidateUse(item, table);
            Debug.Log("FakeMagic-0 verification passed: 앨리스의 가짜마법 is an Epic jjangsem spell with its artwork in " +
                      "the chest jjangsem list only, draws all seven stats on their own (−10~+20 tarot steps, " +
                      "e^(−0.06k)) from the Run seed and use count, keeps its share apart from the tarot, passes the " +
                      "overall caps only by its own share (attack speed 7x, move and shot speed 2.5x), lets critical " +
                      "chance pass 100% and keeps the old floors.");
        }

        private static ItemDefinition ValidateContract()
        {
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(FakeMagic0EllisFakeMagicSetup.ItemPath);
            Assert(item != null, $"Run FakeMagic-0 setup first: {FakeMagic0EllisFakeMagicSetup.ItemId} is missing.");
            Assert(item.ItemId == "jjangsem-ellis-fake-magic" && item.DisplayName == "앨리스의 가짜마법" &&
                   item.Kind == ItemKind.JjangsemSpell && item.Rarity == ItemRarity.Epic && item.IsActive &&
                   item.MaxStacks == 1 && item.IsValid && item.IsSingleUse,
                "앨리스의 가짜마법 must be an active Epic jjangsem spell with one stack.");
            Assert(item.Effects.Count == 1 && item.Effects[0].EffectType == ItemEffectType.GambleBasicStats &&
                   (int)ItemEffectType.GambleBasicStats == 96 &&
                   (int)ItemEffectType.ReplaceHeldArtifacts == 95 &&
                   new ItemEffectEntry(ItemEffectType.GambleBasicStats).TryValidate(out _),
                "The fake magic must use GambleBasicStats (96, appended) without value fields.");
            string description = ArtifactEffectDescription.Build(item);
            Assert(description.Contains("능력치") && !description.Contains("GambleBasicStats"),
                "The fake magic needs a Korean description. Got: " + description);
            Assert(UserArtwork.Load(item.ItemId) != null, "The fake magic must show the user artwork.");
            return item;
        }

        private static ChestContentTable ValidateAcquisitionPath(ItemDefinition item)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Assert(table != null && table.TryValidate(out _), "The chest content table is missing or invalid.");
            Assert(table.JjangsemSpells.Contains(item) && !table.Spells.Contains(item) &&
                   !table.GoldenExclusiveArtifacts.Contains(item),
                "The fake magic must be in the chest table's jjangsem spell list only.");
            bool diamondHolds = false;
            for (int index = 0; index < 8192 && !diamondHolds; index++)
                diamondHolds = table.RollContents(RoomClearRewardSpawner.DeriveChestSeed(index * 104729 + 11),
                    ChestKind.Diamond).Spell == item;
            Assert(diamondHolds, "A diamond chest must be able to hold the fake magic.");
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            Assert(!assembler.SelectionRewardPool.Contains(item),
                "The fake magic must not join the selection reward pool or the shop stock that shares it.");
            // The F1 spell slot Drop list collects every valid single-use ItemDefinition asset.
            Assert(AssetDatabase.FindAssets("t:ItemDefinition")
                    .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Count(definition => definition == item) == 1,
                "The fake magic must be a single ItemDefinition asset the F1 Drop list finds.");
            return table;
        }

        private static void ValidateDraw()
        {
            Assert(EllisFakeMagicDraw.MinimumMultiple == -10 && EllisFakeMagicDraw.MaximumMultiple == 20 &&
                   EllisFakeMagicDraw.MultipleCount == 31 && Mathf.Approximately(EllisFakeMagicDraw.BaseSlope, -0.06f) &&
                   Mathf.Approximately(EllisFakeMagicDraw.SlopeFor(0f), -0.06f),
                "The fake magic draws 31 multiples −10~+20 with slope −0.06 (G9).");
            double ratioLow = EllisFakeMagicDraw.ProbabilityOf(-10, -0.06f) / EllisFakeMagicDraw.ProbabilityOf(0, -0.06f);
            double ratioHigh = EllisFakeMagicDraw.ProbabilityOf(20, -0.06f) / EllisFakeMagicDraw.ProbabilityOf(0, -0.06f);
            double sum = Enumerable.Range(-10, 31).Sum(k => EllisFakeMagicDraw.ProbabilityOf(k, -0.06f));
            Assert(Math.Abs(ratioLow - 1.822) < 0.01 && Math.Abs(ratioHigh - 0.301) < 0.01 && Math.Abs(sum - 1d) < 1e-9,
                $"The weights must be e^(−0.06k): −10 {ratioLow:0.###}, +20 {ratioHigh:0.###} of 0, sum {sum}.");

            foreach (int seed in new[] { 0, 7, -1234567, int.MaxValue })
            {
                for (int index = 0; index < 4; index++)
                {
                    List<TarotStatChange> first = EllisFakeMagicDraw.Draw(seed, index);
                    List<TarotStatChange> again = EllisFakeMagicDraw.Draw(seed, index);
                    List<int> multiples = EllisFakeMagicDraw.DrawMultiples(seed, index);
                    Assert(first.Count == 7 && first.Select(change => change.Stat).SequenceEqual(TarotCardDraw.Stats),
                        "Every use draws all seven tarot stats, in order, a zero change included.");
                    Assert(first.Select(change => change.Amount).SequenceEqual(again.Select(change => change.Amount)),
                        "The same Run seed and use index must replay the same fake magic.");
                    for (int stat = 0; stat < 7; stat++)
                    {
                        Assert(multiples[stat] >= -10 && multiples[stat] <= 20 &&
                               Mathf.Abs(first[stat].Amount - multiples[stat] *
                                   TarotCardDraw.StepOf(TarotCardDraw.Stats[stat])) < Tolerance,
                            "Each change must be an integer multiple −10~+20 of the tarot step.");
                    }
                }
            }

            // Distribution over many uses: each multiple's share follows e^(−0.06k), and the extremes do happen.
            const int uses = 6000;
            int[] counts = new int[31];
            HashSet<string> distinct = new();
            for (int index = 0; index < uses; index++)
            {
                List<int> multiples = EllisFakeMagicDraw.DrawMultiples(90210, index);
                distinct.Add(string.Join(",", multiples));
                foreach (int multiple in multiples) counts[multiple + 10]++;
            }

            int total = uses * 7;
            for (int k = -10; k <= 20; k++)
            {
                double expected = EllisFakeMagicDraw.ProbabilityOf(k, -0.06f) * total;
                double deviation = Math.Abs(counts[k + 10] - expected);
                Assert(deviation <= 5d * Math.Sqrt(expected) + 5d,
                    $"Multiple {k} came {counts[k + 10]} times; expected about {expected:0}.");
            }

            Assert(counts[0] > 0 && counts[30] > 0 && counts[10] > 0, "−10, 0 and +20 must all be drawn.");
            Assert(distinct.Count > uses * 0.99, "Use indexes must give different results.");
            double mean = Enumerable.Range(0, 31).Sum(index => (double)(index - 10) * counts[index]) / total;
            Assert(mean > 0.2d && mean < 0.7d, $"The mean multiple must sit near +0.46 (e^(−0.06k)); got {mean:0.##}.");
        }

        private static void ValidateStats()
        {
            GameObject root = new("FakeMagic-0 Stats Verification");
            try
            {
                // Kept apart from the tarot.
                PlayerStats stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.AttackDamage, 0.4f);
                stats.AddTarotStep(TarotStat.AttackDamage, 0.08f);
                stats.AddFakeMagicStep(TarotStat.AttackDamage, -0.16f);
                Assert(Near(stats.GetFakeMagicStep(TarotStat.AttackDamage), 0.24f) &&
                       Near(stats.GetTarotStep(TarotStat.AttackDamage), 0.08f) &&
                       TarotCardDraw.Stats.Where(stat => stat != TarotStat.AttackDamage)
                           .All(stat => stats.GetFakeMagicStep(stat) == 0f && stats.GetTarotStep(stat) == 0f),
                    "The fake magic share must be stored apart from the tarot steps.");
                Assert(Near(stats.AttackDamage, 10f * 1.32f), "Attack damage adds the fake magic share without a cap.");

                // Attack damage: no cap, floor 0.
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.AttackDamage, 1.6f);
                Assert(Near(stats.AttackDamage, 26f), "Attack damage +160% must reach 26.");
                stats.AddFakeMagicStep(TarotStat.AttackDamage, -5f);
                Assert(Near(stats.AttackDamage, 0f), "Attack damage must stop at 0.");

                // Attack speed: the others stop at 5x, only the fake magic share goes on to 7x; floor 0.01x.
                stats = CreateStats(root);
                stats.AddTarotStep(TarotStat.AttackSpeed, 10f);
                Assert(Near(stats.AttackSpeed, 5f), "Other sources must stop at 5x attack speed.");
                Assert(stats.IsAtOverallCap(ItemEffectType.AttackSpeedPercent),
                    "Attack speed at the 5x cap must still count as capped.");
                stats.AddFakeMagicStep(TarotStat.AttackSpeed, 1f);
                Assert(Near(stats.AttackSpeed, 6f), "The fake magic share must pass the 5x cap (6x).");
                stats.AddFakeMagicStep(TarotStat.AttackSpeed, 5f);
                Assert(Near(stats.AttackSpeed, PlayerStats.MaximumFakeMagicAttackSpeedMultiplier) &&
                       Near(PlayerStats.MaximumFakeMagicAttackSpeedMultiplier, 7f),
                    "Attack speed must stop at 7x.");
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.AttackSpeed, 4f);
                Assert(Near(stats.AttackSpeed, 5f) && !stats.IsAtOverallCap(ItemEffectType.AttackSpeedPercent),
                    "The fake magic share alone reaches 5x and more attack speed artifacts still raise it.");
                stats.AddFakeMagicStep(TarotStat.AttackSpeed, 2f);
                Assert(Near(stats.AttackSpeed, 7f) && stats.IsAtOverallCap(ItemEffectType.AttackSpeedPercent),
                    "At 7x with the fake magic share, attack speed artifacts change nothing.");
                stats.AddFakeMagicStep(TarotStat.AttackSpeed, -20f);
                Assert(Near(stats.AttackSpeed, 0.01f), "Attack speed must keep its 0.01x floor.");

                // Move speed: the others stop at 2x, the fake magic share goes on to 2.5x; floor 0.1x.
                stats = CreateStats(root);
                float baseMove = stats.MoveSpeed;
                stats.AddTarotStep(TarotStat.MoveSpeed, 5f);
                Assert(Near(stats.MoveSpeed, baseMove * 2f), "Other sources must stop at 2x move speed.");
                stats.AddFakeMagicStep(TarotStat.MoveSpeed, 0.3f);
                Assert(Near(stats.MoveSpeed, baseMove * 2.3f), "The fake magic share must pass 2x move speed.");
                stats.AddFakeMagicStep(TarotStat.MoveSpeed, 1f);
                Assert(Near(stats.MoveSpeed, baseMove * 2.5f) && stats.IsAtOverallCap(ItemEffectType.MoveSpeedPercent),
                    "Move speed must stop at 2.5x.");
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.MoveSpeed, -0.5f);
                Assert(Near(stats.MoveSpeed, baseMove * 0.5f), "Move speed −50% must halve the speed.");
                stats.AddFakeMagicStep(TarotStat.MoveSpeed, -5f);
                Assert(Near(stats.MoveSpeed, baseMove * 0.1f), "Move speed must keep its 0.1x floor.");

                // Shot speed: the others stop at 2x, the fake magic share goes on to 2.5x; floor 0.6x.
                stats = CreateStats(root);
                stats.AddTarotStep(TarotStat.ShotSpeed, 5f);
                stats.AddFakeMagicStep(TarotStat.ShotSpeed, 0.2f);
                Assert(Near(stats.ProjectileSpeedMultiplier, 2.2f), "The fake magic share must pass 2x shot speed.");
                stats.AddFakeMagicStep(TarotStat.ShotSpeed, 2f);
                Assert(Near(stats.ProjectileSpeedMultiplier, 2.5f) &&
                       stats.IsAtOverallCap(ItemEffectType.ProjectileSpeedPercent),
                    "Shot speed must stop at 2.5x.");
                stats.AddFakeMagicStep(TarotStat.ShotSpeed, -20f);
                Assert(Near(stats.ProjectileSpeedMultiplier, 0.6f), "Shot speed must keep its 0.6x floor.");

                // Range: no cap, floor 0.1x.
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.Range, 2f);
                Assert(Near(stats.ProjectileLifetimeMultiplier, 3f), "Range +200% must triple the range.");
                stats.AddFakeMagicStep(TarotStat.Range, -10f);
                Assert(Near(stats.ProjectileLifetimeMultiplier, PlayerStats.MinimumTarotMultiplier),
                    "Range must keep its 0.1x floor.");

                // Critical chance passes 100% only by the fake magic share; the excess is not critical damage.
                stats = CreateStats(root);
                float baseCritical = stats.CriticalChance;
                float baseCriticalDamage = stats.CriticalDamageMultiplier;
                stats.AddFakeMagicStep(TarotStat.CriticalChance, 1f);
                Assert(Near(stats.CriticalChance, baseCritical + 1f) && stats.CriticalChance > 1f &&
                       Near(stats.CriticalDamageMultiplier, baseCriticalDamage) &&
                       stats.IsAtOverallCap(ItemEffectType.CriticalChance),
                    "Critical chance must pass 100% without turning into critical damage.");
                stats.AddTarotStep(TarotStat.CriticalChance, 5f);
                Assert(Near(stats.CriticalChance, 2f), "The other sources stop at 100%; the fake magic share adds on.");
                DamageContext context = new(null, DamageSourceType.PlayerProjectile, 10f,
                    criticalChance: stats.CriticalChance, criticalDamageMultiplier: stats.CriticalDamageMultiplier);
                Assert(Near(context.CriticalChance, 1f) && DamageCalculator.Resolve(context, 0.9999f).IsCritical,
                    "Above 100% every hit is critical, the same as 100%.");
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.CriticalChance, -0.5f);
                Assert(Near(stats.CriticalChance, 0f) && !stats.IsAtOverallCap(ItemEffectType.CriticalChance),
                    "Critical chance must stop at 0%.");

                // Critical damage: no cap, floor 1x.
                stats = CreateStats(root);
                stats.AddFakeMagicStep(TarotStat.CriticalDamage, 4f);
                Assert(Near(stats.CriticalDamageMultiplier, baseCriticalDamage + 4f),
                    "Critical damage +400%p must add on without a cap.");
                stats.AddFakeMagicStep(TarotStat.CriticalDamage, -10f);
                Assert(Near(stats.CriticalDamageMultiplier, 1f), "Critical damage must keep its 1x floor.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateUse(ItemDefinition item, ChestContentTable table)
        {
            SingleUseItemPickup prefab =
                AssetDatabase.LoadAssetAtPath<SingleUseItemPickup>(Week21Slot0Setup.PickupPrefabPath);
            Assert(prefab != null, "Run Slot-0 setup first: the single-use pickup Prefab is missing.");
            GameObject root = new("FakeMagic-0 Use Verification");
            try
            {
                RunProgress progress = new GameObject("FakeMagic-0 Progress", typeof(RunProgress))
                    .GetComponent<RunProgress>();
                progress.transform.SetParent(root.transform);
                GameObject player = ArtifactVerificationFixtures.CreatePlayer(root.transform, Vector2.zero,
                    typeof(PlayerSpellSlot));
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerSpellSlot slot = player.GetComponent<PlayerSpellSlot>();
                PlayerSingleUseEffects effects = player.GetComponent<PlayerSingleUseEffects>();
                PlayerStats stats = player.GetComponent<PlayerStats>();
                SetField(inventory, "runProgress", progress);
                SetField(effects, "chestContentTable", table);
                slot.Configure(progress, prefab);
                ArtifactVerificationFixtures.Invoke(slot, "Awake");
                ArtifactVerificationFixtures.Invoke(effects, "Awake");

                float[] expected = new float[7];
                for (int use = 0; use < 2; use++)
                {
                    SingleUseItemPickup pickup = Object.Instantiate(prefab, root.transform);
                    pickup.Configure(item, $"fake-magic-0-{use}", false);
                    Assert(slot.TryCollect(pickup) && slot.HeldDefinition == item, "The slot must take the fake magic.");
                    List<TarotStatChange> draw = EllisFakeMagicDraw.Draw(progress.RunSeed, use);
                    for (int stat = 0; stat < 7; stat++) expected[stat] += draw[stat].Amount;
                    // Usable anywhere, even without an artifact.
                    Assert(slot.TryUse() == SpellSlotUseResult.Used && !slot.HasItem &&
                           progress.FakeMagicUseCount == use + 1 && progress.TarotDrawCount == 0,
                        "The fake magic must be used and counted apart from the tarot.");
                    Assert(effects.LastFakeMagicChanges.Select(change => change.Amount)
                            .SequenceEqual(draw.Select(change => change.Amount)),
                        "The use must follow the Run seed and use count.");
                    for (int stat = 0; stat < 7; stat++)
                    {
                        TarotStat tarotStat = TarotCardDraw.Stats[stat];
                        Assert(Near(stats.GetFakeMagicStep(tarotStat), expected[stat]) &&
                               stats.GetTarotStep(tarotStat) == 0f,
                            $"{tarotStat} must hold the summed fake magic share and no tarot step.");
                    }
                }

                Assert(inventory.AcquiredItems.Count(record => record.ItemId == item.ItemId) == 2,
                    "Each fake magic instance is one Run record.");

                // The magic tool rebuilds only artifact shares; the fake magic share stays.
                ItemDefinition artifact = ArtifactVerificationFixtures.LoadItem("item-01");
                Assert(inventory.TryAcquire(artifact), "The test player must acquire item-01.");
                Assert(inventory.ReplaceArtifacts(new List<ItemDefinition>()), "Artifacts must be replaceable.");
                for (int stat = 0; stat < 7; stat++)
                    Assert(Near(stats.GetFakeMagicStep(TarotCardDraw.Stats[stat]), expected[stat]),
                        "Replacing artifacts must keep the fake magic share.");

                progress.ResetProgress();
                Assert(progress.FakeMagicUseCount == 0, "A new Run must start the fake magic count again.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static PlayerStats CreateStats(GameObject root) =>
            ArtifactVerificationFixtures.CreatePlayer(root.transform, Vector2.zero).GetComponent<PlayerStats>();

        private static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) <= Tolerance;

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new InvalidOperationException($"Field {fieldName} was not found.");
            field.SetValue(target, value);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("[FakeMagic-0] " + message);
        }
    }
}
