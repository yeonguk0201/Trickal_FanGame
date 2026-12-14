using System;
using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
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
            Require(normal.Waves(3) == 3 && normal.Enemies(7) == 7, "Normal changed encounter size.");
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
