using System;
using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    public static class Diff0Verification
    {
        [MenuItem("Trickal Fan Game/Menu/Verify Diff-0")]
        public static void Verify()
        {
            var all = Resources.LoadAll<DifficultyDefinition>("Difficulty");
            Require(all.Length == 3, "Expected exactly three difficulty definitions.");
            var ids = new HashSet<string>();
            string[] expected = { "difficulty-butter", "difficulty-normal", "difficulty-kanna" };
            for (int i = 0; i < 3; i++)
            {
                var d = RunDifficulty.Get(i);
                Require(d != null && ids.Add(d.id) && d.id == expected[i], "Missing or duplicate difficulty ID.");
                Require(!string.IsNullOrWhiteSpace(d.description) && d.portrait != null,
                    "Missing difficulty description or portrait.");
                foreach (var field in typeof(DifficultyDefinition).GetFields())
                {
                    if (field.FieldType != typeof(float)) continue;
                    float value = (float)field.GetValue(d);
                    var min = (MinAttribute)Attribute.GetCustomAttribute(field, typeof(MinAttribute));
                    Require(!float.IsInfinity(value) && !float.IsNaN(value) && value >= (min?.min ?? 0f)
                        && (i != RunDifficulty.Normal || value == 1f),
                        d.id + " invalid multiplier " + field.Name);
                }
            }
            var normal = RunDifficulty.Get(RunDifficulty.Normal);
            Require(normal.waveLimit == 0 && normal.enemiesPerWaveLimit == 0 && !normal.stationaryMobileShooter &&
                normal.normalDamageUnits == 0 && normal.eliteBossDamageUnits == 0, "Normal must preserve authored rules.");
            Require(normal.Waves(3) == 3 && normal.Waves(3, 0) == 3 && normal.Enemies(7) == 7 && normal.Trim(9) == 0 &&
                normal.extraWavePercent == 0 && normal.incomingDamageReductionUnits == 0 &&
                normal.ReduceIncomingDamage(2) == 2 &&
                normal.RarityWeight(60000, TrickalFanGame.Item.ItemRarity.Epic) == 60000,
                "Normal changed encounter size, incoming damage or rarity weights.");
            // Diff-1 (2026-12-14 사용자): butter rules.
            var butter = RunDifficulty.Get(0);
            Require(butter.Waves(3, 14) == 2 && butter.Waves(3, 15) == 1 && butter.Waves(1, 0) == 1,
                "Butter must mostly keep one wave and sometimes two.");
            Require(butter.Trim(3) == 0 && butter.Trim(4) == 1 && butter.Trim(5) == 1 && butter.Trim(6) == 2 &&
                butter.Trim(1) == 0, "Butter must trim one or two enemies from crowded waves.");
            Require(butter.ReduceIncomingDamage(1) == 1 && butter.ReduceIncomingDamage(2) == 1 &&
                butter.ReduceIncomingDamage(4) == 3 && butter.ReduceIncomingDamage(0) == 0,
                "Butter must take half a heart off every hit, down to half a heart.");
            Require(butter.RarityWeight(12, TrickalFanGame.Item.ItemRarity.Rare) * 600 >
                    butter.RarityWeight(60, TrickalFanGame.Item.ItemRarity.Common) * 120 &&
                butter.RarityWeight(60, TrickalFanGame.Item.ItemRarity.Common) == 600,
                "Butter must raise only the higher rarities.");
            Require(butter.enemySpeed < 1 && butter.telegraph > 1 && butter.bossSpeed < 1 && butter.bossTelegraph > 1 &&
                butter.bossCooldown > 1 && butter.bossHealth < 1 && butter.chestChance > 1 &&
                butter.currencyChance > 1 && butter.specialObstacleChance > 1 && butter.highRarityWeight > 1,
                "Butter must be slower and more rewarding than normal.");
            VerifyKanna(normal, butter, RunDifficulty.Get(2));
            if (!Application.isPlaying)
            {
                foreach (EnemyDamageTier tier in Enum.GetValues(typeof(EnemyDamageTier)))
                {
                    var hit = HealthUnits.CreateEnemyDamageContext(null, DamageSourceType.EnemyContact, tier);
                    Require(hit.BaseDamage == HealthUnits.GetEnemyDamageUnits(tier, 1) && hit.Multiplier == 1 &&
                        !hit.AllowsHalfHeart, "Normal tier damage changed.");
                }
                Require(HealthUnits.EnemyHit(null, DamageSourceType.EnemyContact, 1, allowsHalfHeart: true)
                    .AllowsHalfHeart, "Lost the half-heart exception.");
            }
            var copy = UnityEngine.Object.Instantiate(normal);
            try
            {
                copy.waveLimit = 1;
                copy.enemiesPerWaveLimit = 2;
                Require(copy.Waves(0) == 0 && copy.Waves(3) == 1 && copy.Enemies(1) == 1 && copy.Enemies(5) == 2,
                    "Encounter caps must not add spawns.");
            }
            finally { UnityEngine.Object.DestroyImmediate(copy); }
            Debug.Log("Diff-0 verification passed.");
        }

        // Diff-2 (2026-12-14 사용자): kanna is denser and hurts more, never faster or richer.
        private static void VerifyKanna(DifficultyDefinition normal, DifficultyDefinition butter,
            DifficultyDefinition kanna)
        {
            Require(Mathf.Approximately(kanna.enemyHealth, 1.1f) && Mathf.Approximately(kanna.bossHealth, 1.1f) &&
                kanna.enemySpeed == 1 && kanna.projectileSpeed == 1 && kanna.telegraph == 1 &&
                kanna.rangedDistance == 1 && kanna.playerSpeed == 1 && kanna.bossSpeed == 1 &&
                kanna.bossTelegraph == 1 && kanna.bossCooldown == 1 && kanna.enemyAttack == 1 &&
                kanna.currencyChance == 1 && kanna.chestChance == 1 && kanna.specialObstacleChance == 1 &&
                kanna.highRarityWeight == 1 && kanna.waveLimit == 0 && kanna.incomingDamageReductionUnits == 0,
                "Kanna must only raise health, damage and room density.");
            Require(kanna.AdjustIncomingDamage(1) == 2 && kanna.AdjustIncomingDamage(2) == 3 &&
                kanna.AdjustIncomingDamage(0) == 0 && normal.AdjustIncomingDamage(2) == 2 &&
                normal.incomingDamageIncreaseUnits == 0 && butter.AdjustIncomingDamage(2) == 1 &&
                butter.incomingDamageIncreaseUnits == 0, "Kanna must add half a heart to every hit.");
            Require(kanna.AddsBonusWave(2, 14) && !kanna.AddsBonusWave(2, 15) && kanna.AddsBonusWave(3, 0) &&
                !kanna.AddsBonusWave(1, 0) && !kanna.AddsBonusWave(4, 0) && !normal.AddsBonusWave(3, 0) &&
                !butter.AddsBonusWave(3, 0), "Kanna must add a 15% wave to rooms of 2~3 waves, up to 4.");
            int[] elite = { 5, 10, 30 }, champion = { 5, 15, 20 };
            for (int floor = 1; floor <= 3; floor++)
                Require(EnemyVariantRules.ElitePercent(floor, kanna) == elite[floor - 1] &&
                    EnemyVariantRules.ChampionPercent(floor, kanna) == champion[floor - 1] &&
                    EnemyVariantRules.ElitePercent(floor, normal) == EnemyVariantRules.ElitePercent(floor) &&
                    EnemyVariantRules.ChampionPercent(floor, butter) == EnemyVariantRules.ChampionPercent(floor),
                    "Kanna elite/champion chance on floor " + floor + " is wrong.");
            Require(!normal.ChangesVariants && !butter.ChangesVariants && kanna.ChangesVariants &&
                kanna.elitesPerWave == 3, "Only kanna may change elite and champion rolls.");

            var waves = new ResolvedEncounterSpawn[3][];
            for (int w = 0; w < waves.Length; w++)
            {
                waves[w] = new ResolvedEncounterSpawn[6];
                for (int i = 0; i < 6; i++) waves[w][i] = new ResolvedEncounterSpawn(EncounterEnemyRole.Chaser, i);
            }
            int multiEliteWaves = 0, kannaElites = 0, normalElites = 0;
            for (int seed = 1; seed <= 400; seed++)
            {
                var plain = EnemyVariantRules.AssignVariants(waves, 3, seed, 1);
                foreach (var other in new[] { normal, butter })
                {
                    var same = EnemyVariantRules.AssignVariants(waves, 3, seed, 1, other);
                    for (int w = 0; w < waves.Length; w++)
                        for (int i = 0; i < 6; i++)
                            Require(same[w][i].Variant == plain[w][i].Variant,
                                other.id + " changed the variant rolls of seed " + seed + ".");
                }
                normalElites += EnemyVariantRules.CountElites(plain);
                var rolled = EnemyVariantRules.AssignVariants(waves, 3, seed, 1, kanna);
                foreach (var wave in rolled)
                {
                    int count = 0;
                    foreach (var spawn in wave) if (spawn.Variant == TrickalFanGame.Enemy.EnemyVariantKind.Elite) count++;
                    Require(count <= 3, "Kanna put more than three elites in one wave.");
                    if (count > 1) multiEliteWaves++;
                    kannaElites += count;
                }
            }
            Require(multiEliteWaves > 0 && kannaElites > normalElites,
                "Kanna must roll elites per wave and sometimes more than one.");
        }

        public static void VerifyAndCaptureBatch()
        {
            Verify();
            MenuScreenCapture.Capture("diff0-home", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, "HomeScreen");
                var home = frame.GetComponentInChildren<FrontendHomeView>(true);
                FrontendHomeView.AddArtwork(home.HomePanel.transform, FrontendHomeView.HomeArtworkKey);
                home.Show("교주");
                home.ApplyInlineSkillMenu();
                home.ApplyInlineSkillMenu();
                Require(!home.SkillUpgradeButton.gameObject.activeSelf &&
                    home.GameStartButton.navigation.selectOnDown == home.CodexButton &&
                    home.CodexButton.navigation.selectOnUp == home.GameStartButton &&
                    (home.HelpButton == null || home.CodexButton.navigation.selectOnDown == home.HelpButton &&
                     home.HelpButton.navigation.selectOnDown == home.SettingsButton),
                    "Home must skip the standalone skill upgrade.");
            });
            foreach (bool upgrade in new[] { false, true })
                MenuScreenCapture.Capture(upgrade ? "diff0-upgrade" : "diff0-select", frame =>
                {
                    MenuScreenCapture.ShowOnly(frame, "CharacterSelectionPanel");
                    var view = frame.GetComponentInChildren<FrontendCharacterSelectionView>(true);
                    FrontendHomeView.AddArtwork(view.transform, FrontendHomeView.LibraryArtworkKey);
                    view.Show();
                    var options = new CharacterRunOptions(view);
                    options.Show(true);
                    options.Show(false);
                    options.Show(true);
                    var selector = view.GetComponentInChildren<DifficultySelector>();
                    Require(selector != null && selector.Selected == RunDifficulty.Selected, "Selection did not load.");
                    for (int i = 0; i < 3; i++)
                    {
                        var slot = selector.transform.Find(RunDifficulty.Get(i).id);
                        Require(slot.Find("Portrait").GetComponent<RawImage>().texture != null &&
                            slot.Find("Portrait").GetSiblingIndex() < slot.Find("Selection").GetSiblingIndex() &&
                            slot.Find("Check").GetComponent<RawImage>().texture != null &&
                            slot.Find("Check").gameObject.activeSelf == (i == selector.Selected), "Incorrect face order or selection.");
                    }
                    if (upgrade)
                    {
                        view.DetailsView.transform.Find("스킬 보기").GetComponent<Button>().onClick.Invoke();
                        var skills = view.GetComponentInChildren<FrontendSkillUpgradeView>();
                        Require(skills != null && skills.Character == view.SelectedCharacter &&
                            !view.DetailsView.gameObject.activeSelf, "Inline upgrade did not open.");
                        Require(skills.SkillPointsText.text == "스킬 포인트" &&
                            !string.IsNullOrWhiteSpace(skills.LowGradeDescriptionText.text) &&
                            !string.IsNullOrWhiteSpace(skills.HighGradeDescriptionText.text), "Missing skill text.");
                        var card = (RectTransform)skills.transform.Find("HighGrade");
                        var back = (RectTransform)skills.BackButton.transform;
                        float above = card.anchoredPosition.y + card.rect.yMin - (back.anchoredPosition.y + back.rect.yMax);
                        float below = back.anchoredPosition.y + back.rect.yMin - (((RectTransform)skills.transform).rect.yMin + 27);
                        Require(above > 0 && Mathf.Abs(above - below) < 1, "Back button is not centered in the footer.");
                    }
                });
            Debug.Log("Diff-0 UI verification passed.");
        }

        private static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }
    }
}
