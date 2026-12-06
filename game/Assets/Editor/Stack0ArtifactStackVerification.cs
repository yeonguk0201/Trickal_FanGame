using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;

namespace TrickalFanGame.Editor
{
    // Stack-0 (plan 33 §3.7): an artifact is acquired any number of times. Effects stop at their limit or grow by the
    // §3.7.2 values, maxStacks is the effect cap, each held stack lowers the reward weight by the rarity factor down to
    // 5% for an artifact that keeps growing and to 0 for one past its effect cap, and the cards show the effect cap.
    public static class Stack0ArtifactStackVerification
    {
        public static void SetupAndVerifyBatch()
        {
            Stack0ArtifactStackSetup.Setup();
            Stack0ArtifactStackSetup.Setup();
            Verify();
        }

        // Every check that asserted the old acquisition limits or reads reward weights: the artifact contracts, the
        // stack-limit and pool rules, reward cards, shops, chests, the development panel and the Backend catalog.
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Regression(PhaseGArtifactContractVerification.Verify);
            Regression(PhaseGSimpleEffectsVerification.Verify);
            Regression(PhaseGConditionalEffectsVerification.Verify);
            Regression(PhaseGRewardRunVerification.Verify);
            Regression(Pool1StackLimitVerification.Verify);
            Regression(Exclusive0ArtifactVerification.Verify);
            Regression(Week16Content0Verification.Verify);
            Regression(Week16Reward2Verification.Verify);
            Regression(Week16Reward3Verification.Verify);
            Regression(Week21Range0Verification.Verify);
            Regression(Week22Chest2Verification.Verify);
            Regression(Week22Flight0Verification.Verify);
            Regression(Week22Shop0Verification.Verify);
            Regression(Week23Artifact2Verification.Verify);
            Regression(Week23Artifact3Verification.Verify);
            Regression(Week23Passive1Verification.Verify);
            Regression(Week23Passive2Verification.Verify);
            Regression(Week23Passive3Verification.Verify);
            Regression(Week23Passive4Verification.Verify);
            Regression(Dynamite0MariDynamiteVerification.Verify);
            Regression(Battery0MagitechBatteryVerification.Verify);
            Regression(Pool0ItemPoolVerification.Verify);
            Regression(Pool2PureStatArtifactVerification.Verify);
            Regression(Reroll0GameControllerVerification.Verify);
            Regression(Week20DevPanelVerification.Verify);
            Regression(Week13Hud3CVerification.Verify);
            Regression(BetaVerify0ContractVerification.Verify);
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            Debug.Log("Stack-0 regression verification passed.");
        }

        private static void Regression(Action verification)
        {
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            verification();
        }

        [MenuItem("Trickal Fan Game/Stack-0/Verify Artifact Stack Rules")]
        public static void Verify()
        {
            ValidateAssets();
            ValidateCurves();
            ValidateRuntime();
            ValidateWeights();
            ValidateLabels();
            Debug.Log("Stack-0 artifact stack verification passed: artifacts stack without an acquisition limit, " +
                      "effects stop or grow by their rules, maxStacks is the effect cap, reward weights fall per " +
                      "stack (5% floor, 0 past the cap) and the cards show the effect cap.");
        }

        private static void ValidateAssets()
        {
            foreach (Stack0ArtifactStackSetup.ArtifactStackSpec spec in Stack0ArtifactStackSetup.Specs)
            {
                ItemDefinition item = LoadItem(spec.ItemId);
                Assert(Stack0ArtifactStackSetup.SameRules(item.StackRules, spec.Rules),
                    $"{spec.ItemId} stack rules differ from Stack-0. Run Stack-0 setup.");
            }

            ItemDefinition[] artifacts = Pool0ItemPoolSetup.LoadArtifacts().Where(item => item.IsActive).ToArray();
            Assert(artifacts.Length > 40, "Stack-0 expects the active artifact assets.");
            foreach (ItemDefinition item in artifacts)
            {
                Assert(item.IsValid, $"{item.ItemId} must stay a valid contract with its stack rules.");
                Assert(item.MaxStacks == item.DerivedEffectStackCap,
                    $"{item.ItemId} maxStacks {item.MaxStacks} must be its effect cap {item.DerivedEffectStackCap}.");
            }

            // §3.7.2: only the effect-only artifacts whose every effect stops have an effect cap.
            string[] capped = artifacts.Where(item => item.MaxStacks > 0).Select(item => item.ItemId)
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
            string[] expected =
            {
                Stack0ArtifactStackSetup.AisiaWalletId, Stack0ArtifactStackSetup.BeltId,
                Stack0ArtifactStackSetup.LifeGemId, Stack0ArtifactStackSetup.MagitechBatteryId,
                Stack0ArtifactStackSetup.MariDynamiteId, Stack0ArtifactStackSetup.ShashaJarId,
                Stack0ArtifactStackSetup.FakeWingsId, Stack0ArtifactStackSetup.KomiPillowId,
            };
            Array.Sort(expected, StringComparer.Ordinal);
            Assert(capped.SequenceEqual(expected),
                $"Effect caps belong to the effect-only artifacts only, got {string.Join(", ", capped)}.");
            Assert(LoadItem(Stack0ArtifactStackSetup.LifeGemId).MaxStacks == 12 &&
                   LoadItem(Stack0ArtifactStackSetup.BeltId).MaxStacks == 7 &&
                   LoadItem(Stack0ArtifactStackSetup.KomiPillowId).MaxStacks == 6,
                "생명의 보석 12, 긴급 보호 벨트 7 and 코미의 베개 6 must be their effect caps.");

            // A rule may only grow an effect the runtime can grow, and only an artifact can carry rules.
            ItemDefinition spell = ScriptableObject.CreateInstance<ItemDefinition>();
            try
            {
                spell.ConfigureContract("single-spell-stack0-check", "check", ItemKind.SingleUseSpell, ItemRarity.Common,
                    true, 1, new ItemEffectEntry(ItemEffectType.GainGold, configuredIntegerAmount: 1));
                spell.ConfigureStackRules(new ItemEffectStackRule(ItemEffectType.GainGold, configuredStackLimit: 1));
                Assert(!spell.IsValid, "A single-use item must not carry stack rules.");
                Assert(!new ItemEffectStackRule(ItemEffectType.Flight, configuredMagnitudePerStack: 1f).TryValidate(out _),
                    "Flight cannot grow with stacks.");
                Assert(!new ItemEffectStackRule(ItemEffectType.AttackDamagePercent).TryValidate(out _),
                    "A rule that neither limits nor grows must be rejected.");
            }
            finally
            {
                Object.DestroyImmediate(spell);
            }
        }

        // The §3.7.2 limits each curve reaches.
        private static void ValidateCurves()
        {
            ItemEffectEntry weather = Resolve(Stack0ArtifactStackSetup.ClearWeatherCardId,
                ItemEffectType.BasicAttackHitLightning, 16);
            Assert(weather.IntegerAmount == 2 && Near(weather.Magnitude, 4.5f),
                "날씨는 맑음 카드 at 16 stacks must strike every 2 hits for 450%.");
            Assert(Resolve(Stack0ArtifactStackSetup.ClearWeatherCardId, ItemEffectType.BasicAttackHitLightning, 30)
                       .IntegerAmount == 2, "날씨는 맑음 카드 must stop at every 2 hits.");
            Assert(Resolve(Stack0ArtifactStackSetup.ClearWeatherCardId, ItemEffectType.BasicAttackHitLightning, 3)
                       .IntegerAmount == 9, "날씨는 맑음 카드 must lose one hit at 2 stacks only.");
            ItemEffectEntry muffin = Resolve(Stack0ArtifactStackSetup.MuffinId, ItemEffectType.BasicAttackHitExplosion, 15);
            Assert(muffin.IntegerAmount == 1 && Near(muffin.Magnitude, 3.1f),
                "폭발 머핀 at 15 stacks must explode every hit for 310%.");
            Assert(Resolve(Stack0ArtifactStackSetup.MuffinId, ItemEffectType.BasicAttackHitExplosion, 2)
                       .IntegerAmount == 8, "폭발 머핀 keeps 8 hits at 2 stacks (RARE steps start at 3).");
            Assert(Near(Resolve(Stack0ArtifactStackSetup.BeltId, ItemEffectType.ShieldOnCombatRoomEntry, 7).Magnitude, 4f) &&
                   Near(Resolve(Stack0ArtifactStackSetup.BeltId, ItemEffectType.ShieldOnCombatRoomEntry, 9).Magnitude, 4f) &&
                   Near(Resolve(Stack0ArtifactStackSetup.BeltId, ItemEffectType.ShieldOnCombatRoomEntry, 4).Magnitude, 2f),
                "긴급 보호 벨트 must add half a heart at 3, 5 and 7 stacks and stop at 2 hearts.");
            Assert(Near(Resolve(Stack0ArtifactStackSetup.LifeGemId, ItemEffectType.HealOverTimeBelowHealthOnce, 12).Magnitude, 1f) &&
                   Near(Resolve(Stack0ArtifactStackSetup.LifeGemId, ItemEffectType.HealOverTimeBelowHealthOnce, 20).Magnitude, 1f),
                "생명의 보석 must reach and stop at 100%.");
            Assert(Near(Resolve(Stack0ArtifactStackSetup.ErpinStaffId, ItemEffectType.UltimateCooldownReductionPercent, 30).Magnitude,
                       PlayerStats.MaximumUltimateCooldownReduction),
                "에르핀의 지팡이 must reach a 95% cooldown reduction at 30 stacks.");
            Assert(Near(Resolve(Stack0ArtifactStackSetup.RimScytheId, ItemEffectType.ExecuteBelowHealth, 16).Magnitude, 0.5f) &&
                   Near(Resolve(Stack0ArtifactStackSetup.RimScytheId, ItemEffectType.ExecuteBelowHealth, 40).Magnitude, 0.5f),
                "림의 낫 must reach and stop at 50%.");
            ItemEffectEntry hat = Resolve(Stack0ArtifactStackSetup.DokkaebiHatId, ItemEffectType.MoveSpeedPercentBelowHealth, 11);
            Assert(Near(hat.HealthThreshold, 0.5f) && Near(hat.Magnitude, 0.75f),
                "도깨비 감투 must reach a 50% threshold at 9 stacks while its speed keeps growing.");
            Assert(Resolve(Stack0ArtifactStackSetup.NerFlagId, ItemEffectType.HealOnLowerGradeSkillEveryN, 3).IntegerAmount == 1,
                "네르의 엘드르 깃발 must heal every cast at 3 stacks.");
            Assert(Resolve(Stack0ArtifactStackSetup.KomiPillowId, ItemEffectType.HealOnKillEveryN, 1).IntegerAmount == 6 &&
                   Resolve(Stack0ArtifactStackSetup.KomiPillowId, ItemEffectType.HealOnKillEveryN, 2).IntegerAmount == 5 &&
                   Resolve(Stack0ArtifactStackSetup.KomiPillowId, ItemEffectType.HealOnKillEveryN, 6).IntegerAmount == 1 &&
                   Resolve(Stack0ArtifactStackSetup.KomiPillowId, ItemEffectType.HealOnKillEveryN, 9).IntegerAmount == 1,
                "코미의 베개 must heal every 6 kills, one fewer per stack, and every kill from 6 stacks.");
        }

        private static ItemEffectEntry Resolve(string itemId, ItemEffectType type, int stacks)
        {
            ItemDefinition item = LoadItem(itemId);
            ItemEffectEntry effect = item.Effects.Concat(item.ExclusiveEffects).Single(entry => entry.EffectType == type);
            return item.GetStackRule(type).Resolve(effect, stacks);
        }

        // The stacks past the old acquisition limits are acquired, and each growing effect reaches its runtime.
        private static void ValidateRuntime()
        {
            GameObject root = new("Stack-0 Verification");
            try
            {
                GameObject player = CreatePlayer(root.transform, Vector2.zero);
                PlayerInventory inventory = player.GetComponent<PlayerInventory>();
                PlayerStats stats = player.GetComponent<PlayerStats>();

                ItemDefinition weather = Acquire(inventory, Stack0ArtifactStackSetup.ClearWeatherCardId, 3);
                PlayerBasicAttackLightning lightning = player.GetComponent<PlayerBasicAttackLightning>();
                Assert(lightning.RequiredHitCount == 9 && Near(lightning.DamageMultiplier, 1.9f),
                    $"Three {weather.DisplayName} must strike every 9 hits for 190%.");

                Acquire(inventory, Stack0ArtifactStackSetup.MuffinId, 3);
                PlayerBasicAttackExplosion explosion = player.GetComponent<PlayerBasicAttackExplosion>();
                Assert(explosion.RequiredHitCount == 7 && Near(explosion.DamageMultiplier, 1.3f),
                    "Three 폭발 머핀 must explode every 7 hits for 130%.");
                Assert(Near(stats.CriticalChance - BaseCritical(stats), 0.15f),
                    "폭발 머핀's critical chance must repeat with every stack.");

                Acquire(inventory, Stack0ArtifactStackSetup.BeltId, 9);
                Assert(Near(player.GetComponent<PlayerCombatRoomShield>().ShieldAmount, 4f),
                    "Nine 긴급 보호 벨트 must give the 7-stack 2 hearts.");

                Acquire(inventory, Stack0ArtifactStackSetup.LifeGemId, 2);
                Assert(Near(player.GetComponent<PlayerLowHealthRecovery>().HealRatio, 0.5f),
                    "Two 생명의 보석 must heal 50%.");

                Acquire(inventory, Stack0ArtifactStackSetup.MaskId, 4);
                PlayerDamageAura aura = player.GetComponent<PlayerDamageAura>();
                Assert(Near(aura.AttackDamagePercent, 0.35f) && Near(aura.Radius, 3.1f) && aura.StackCount == 4,
                    "Four 광기의 가면 must deal 35% in 3.1 m.");

                Acquire(inventory, Stack0ArtifactStackSetup.KomiPillowId, 7);
                Assert(stats.PeriodicKillHealInterval == 1, "코미의 베개 must heal every kill from 6 stacks.");

                Acquire(inventory, Stack0ArtifactStackSetup.NerFlagId, 4);
                Assert(player.GetComponent<PlayerSkillCastHeal>().RequiredCastCount == 1,
                    "네르의 엘드르 깃발 must heal every cast from 3 stacks.");

                Acquire(inventory, Stack0ArtifactStackSetup.ErpinStaffId, 2);
                Assert(Near(stats.UltimateCooldownMultiplier, 0.89f),
                    "Two 에르핀의 지팡이 must shorten the high-grade cooldown by 11% (one growing source).");

                Acquire(inventory, Stack0ArtifactStackSetup.RimScytheId, 3);
                Assert(Near(stats.ExecuteHealthThreshold, 0.24f), "Three 림의 낫 must execute at 24%.");

                Acquire(inventory, Stack0ArtifactStackSetup.GloveId, 2);
                PlayerKillFrenzy frenzy = player.GetComponent<PlayerKillFrenzy>();
                ItemEffectEntry gloveFrenzy = LoadItem(Stack0ArtifactStackSetup.GloveId).Effects
                    .Single(entry => entry.EffectType == ItemEffectType.KillFrenzy);
                ItemEffectEntry gloveKnockback = LoadItem(Stack0ArtifactStackSetup.GloveId).Effects
                    .Single(entry => entry.EffectType == ItemEffectType.KillFrenzyKnockbackPercent);
                Assert(Near(frenzy.BasicAttackDamagePerStack, gloveFrenzy.Magnitude + 0.01f) &&
                       Near(frenzy.AttackSpeedPerStack, gloveFrenzy.SecondaryMagnitude + 0.02f) &&
                       Near(frenzy.KnockbackPerStack, gloveKnockback.Magnitude + 0.03f),
                    "Two 슈슈슈슉 글러브 must grow the frenzy by 1%p, 2%p and 3%p per frenzy stack.");

                ItemDefinition potion = Acquire(inventory, Stack0ArtifactStackSetup.GiantPotionId, 3);
                float sizePerStack = potion.Effects.Single(entry => entry.EffectType == ItemEffectType.PlayerSizePercent)
                    .Magnitude;
                Assert(Near(stats.PlayerSizeMultiplier, 1f + sizePerStack * 2f),
                    "Three 거대화 물약 must keep the two-stack body size.");

                Acquire(inventory, Stack0ArtifactStackSetup.BibiSnotId, 30);
                Assert(Near(stats.BasicAttackPoison.Chance, 1f), "30 비비의 수은 must poison on every hit.");
                Assert(ArtifactRewardSelector.IsEligible(LoadItem(Stack0ArtifactStackSetup.BibiSnotId), inventory),
                    "비비의 수은 keeps being offered past 100%.");

                Acquire(inventory, Stack0ArtifactStackSetup.FakeWingsId, 2);
                Assert(inventory.GetStackCount(Stack0ArtifactStackSetup.FakeWingsId) == 2,
                    "An effect-only artifact must still be acquired past its effect cap (마술도구).");

                // Move speed penalties multiply: two 30KG 케틀벨 keep 0.9 x 0.9 of the speed.
                GameObject runner = CreatePlayer(root.transform, Vector2.right * 10f);
                PlayerStats runnerStats = runner.GetComponent<PlayerStats>();
                float baseSpeed = runnerStats.MoveSpeed;
                Acquire(runner.GetComponent<PlayerInventory>(), "artifact-30kg-kettlebell", 2);
                Assert(Near(runnerStats.MoveSpeed, baseSpeed * 0.81f),
                    "Two 30KG 케틀벨 must multiply the move speed penalty (x0.81).");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static float BaseCritical(PlayerStats stats) => Field(stats, "baseCriticalChance");

        private static float Field(object target, string name) => Field<float>(target, name);

        private static T Field<T>(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(field != null, $"{target.GetType().Name}.{name} is missing.");
            return (T)field.GetValue(target);
        }

        private static ItemDefinition Acquire(PlayerInventory inventory, string itemId, int count)
        {
            ItemDefinition item = LoadItem(itemId);
            for (int index = 0; index < count; index++)
                Assert(inventory.TryAcquire(item), $"{itemId} stack {index + 1} must be acquired (no limit).");
            return item;
        }

        // Each held stack multiplies the weight by the rarity factor; growing artifacts keep 5%, capped ones fall to 0.
        private static void ValidateWeights()
        {
            ItemDefinition sword = LoadItem("item-01");
            Assert(ArtifactRewardSelector.GetStackWeight(sword, 0) == 60000 &&
                   ArtifactRewardSelector.GetStackWeight(sword, 1) == 45000 &&
                   ArtifactRewardSelector.GetStackWeight(sword, 50) == 3000,
                "COMMON weights must be 60, 45 and the 5% floor of 3 (x1000).");
            ItemDefinition snot = LoadItem(Stack0ArtifactStackSetup.BibiSnotId);
            Assert(ArtifactRewardSelector.GetStackWeight(snot, 1) == 7200,
                "RARE weights must fall to 60% per stack.");
            ItemDefinition weather = LoadItem(Stack0ArtifactStackSetup.ClearWeatherCardId);
            Assert(ArtifactRewardSelector.GetStackWeight(weather, 1) == 1500 &&
                   ArtifactRewardSelector.GetStackWeight(weather, 10) == 150,
                "EPIC weights must halve per stack down to the 5% floor.");
            ItemDefinition wings = LoadItem(Stack0ArtifactStackSetup.FakeWingsId);
            Assert(ArtifactRewardSelector.GetStackWeight(wings, 0) == 3000 &&
                   ArtifactRewardSelector.GetStackWeight(wings, 1) == 0 &&
                   ArtifactRewardSelector.GetStackWeight(wings, 5) == 0,
                "An effect-only artifact at its effect cap must weigh 0.");

            GameObject root = new("Stack-0 Weight Verification");
            try
            {
                PlayerInventory inventory = CreatePlayer(root.transform, Vector2.zero).GetComponent<PlayerInventory>();
                ItemDefinition pillow = LoadItem(Stack0ArtifactStackSetup.KomiPillowId);
                for (int stack = 0; stack < 5; stack++)
                    Assert(inventory.TryAcquire(pillow) && ArtifactRewardSelector.IsEligible(pillow, inventory),
                        "코미의 베개 must keep being offered below its effect cap of 6.");
                Assert(inventory.TryAcquire(pillow) && !ArtifactRewardSelector.IsEligible(pillow, inventory),
                    "코미의 베개 must be offered until its effect cap of 6.");
                ItemDefinition rim = LoadItem(Stack0ArtifactStackSetup.RimScytheId);
                for (int index = 0; index < 20; index++) inventory.TryAcquire(rim);
                Assert(ArtifactRewardSelector.IsEligible(rim, inventory),
                    "림의 낫 keeps being offered for its attack after the execute stops at 16.");

                // Rewards follow the weights: many held swords make other artifacts likelier.
                ItemDefinition[] pool = { sword, LoadItem("item-12") };
                int heldSwordPicks = 0;
                int freshSwordPicks = 0;
                for (int index = 0; index < 20; index++) inventory.TryAcquire(sword);
                for (int seed = 0; seed < 400; seed++)
                {
                    ArtifactRewardSelector.TryChoose(pool, inventory, seed, "stack0", out ItemDefinition held);
                    ArtifactRewardSelector.TryChoose(pool, null, seed, "stack0", out ItemDefinition fresh);
                    if (held == sword) heldSwordPicks++;
                    if (fresh == sword) freshSwordPicks++;
                }

                Assert(freshSwordPicks > 150 && heldSwordPicks < 60,
                    $"Held stacks must lower the pick rate (fresh {freshSwordPicks}/400, 20 held {heldSwordPicks}/400).");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ValidateLabels()
        {
            Assert(ArtifactEffectDescription.StackLine(LoadItem(Stack0ArtifactStackSetup.BeltId), 3) ==
                   "현재 스택 3 / 효과 최대 7",
                "An effect-capped artifact must show its effect cap.");
            Assert(ArtifactEffectDescription.StackLine(LoadItem("item-01"), 4) == "현재 스택 4",
                "An artifact that keeps growing shows only its stacks.");

            // The ESC list describes the held stacks together; every other place describes one copy.
            ItemDefinition weather = LoadItem(Stack0ArtifactStackSetup.ClearWeatherCardId);
            Assert(ArtifactEffectDescription.Build(weather, 1) == ArtifactEffectDescription.Build(weather) &&
                   ArtifactEffectDescription.Build(weather, 3) == "기본 공격 9회 적중마다 공격력의 190% 번개 피해",
                $"Three 날씨는 맑음 카드 must read as 9 hits for 190%, got {ArtifactEffectDescription.Build(weather, 3)}.");
            Assert(ArtifactEffectDescription.Build(LoadItem("item-01"), 3) == "공격력 +15%",
                "Three 급조한 목검 must read as +15% attack.");
            string potion = ArtifactEffectDescription.Build(LoadItem(Stack0ArtifactStackSetup.GiantPotionId), 3);
            Assert(potion.Contains("몸 크기 +60%") && potion.Contains("이동속도 -49%"),
                $"Three 거대화 물약 must read as the two-stack size and a multiplied speed penalty, got {potion}.");
            string wings = ArtifactEffectDescription.Build(LoadItem(Stack0ArtifactStackSetup.FakeWingsId), 2);
            Assert(wings == ArtifactEffectDescription.Build(LoadItem(Stack0ArtifactStackSetup.FakeWingsId)),
                "An effect past its limit must keep its one-copy text.");

            GameObject root = new("Stack-0 Pause Entry Verification");
            try
            {
                ArtifactPauseListEntryView entry = root.AddComponent<ArtifactPauseListEntryView>();
                TMP_Text description = new GameObject("Description").AddComponent<TextMeshProUGUI>();
                description.transform.SetParent(root.transform);
                entry.ConfigureVisuals(null, null, null, null, description);
                entry.Bind(weather, 3);
                Assert(description.text == ArtifactEffectDescription.Build(weather, 3),
                    "The ESC artifact list must describe the held stacks.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
