using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static TrickalFanGame.Editor.ArtifactVerificationFixtures;

namespace TrickalFanGame.Editor
{
    public static class Debuff0EnemyDebuffIconsVerification
    {
        private static readonly Vector2 Origin = new(-7200f, 7200f);
        private const float Start = 64f;

        [MenuItem("Trickal Fan Game/Debuff-0/Setup and Verify Enemy Debuff Icons")]
        public static void SetupAndVerifyBatch()
        {
            Debuff0EnemyDebuffIconsSetup.Setup();
            Debuff0EnemyDebuffIconsSetup.Setup();
            Verify();
        }

        // The icons sit on the HUD-6 health bar template and the HUD-5 boss name.
        [MenuItem("Trickal Fan Game/Debuff-0/Verify Enemy Debuff Icons With Regressions")]
        public static void VerifyWithRegressionsBatch()
        {
            SetupAndVerifyBatch();
            Week13Hud6Verification.Verify();
            Week13Hud5Verification.Verify();
            Debug.Log("Debuff-0 enemy debuff icon verification with regressions passed.");
        }

        [MenuItem("Trickal Fan Game/Debuff-0/Verify Enemy Debuff Icons")]
        public static void Verify()
        {
            VerifyIcons();
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            EnemyWorldHealthBarView template = Debuff0EnemyDebuffIconsSetup.FindHealthBarTemplate(scene);
            VerifyTemplate(template);
            VerifyRuntime(template);
            VerifyBossHud(Debuff0EnemyDebuffIconsSetup.FindBossHud(scene));
            Debug.Log("Debuff-0 verification passed: every debuff has an icon, regular enemy health bars and the boss " +
                      "HUD name list active debuffs left to right in DebuffKind order and show ×N from two stacks.");
        }

        private static void VerifyIcons()
        {
            DebuffKind[] kinds = EnemyStatusEffects.DebuffKinds;
            Assert(kinds.SequenceEqual(new[] { DebuffKind.Poison, DebuffKind.Burn, DebuffKind.Shock, DebuffKind.Honey }),
                "The debuffs are poison, burn, shock and honey (Honey-1), in that order.");
            Assert(kinds.Select(EnemyStatusEffects.DebuffId).Distinct().Count() == kinds.Length,
                "Every debuff needs its own icon id.");
            foreach (DebuffKind kind in kinds)
            {
                Sprite icon = EnemyDebuffIconsView.LoadIcon(kind);
                Assert(icon != null && icon.texture.width == 128 && icon.texture.height == 128,
                    $"The {kind} debuff needs a 128 px sprite at {Debuff0EnemyDebuffIconsSetup.IconPath(kind)}.");
            }
        }

        private static void VerifyTemplate(EnemyWorldHealthBarView template)
        {
            EnemyDebuffIconsView view = template.GetComponent<EnemyDebuffIconsView>();
            Assert(view != null && view.Row != null && view.Row.parent == template.transform &&
                   view.Row.name == Debuff0EnemyDebuffIconsSetup.RowName,
                "The health bar template must hold the debuff icon row.");
            Assert(view.SlotTemplate != null && view.SlotTemplate.parent == view.Row &&
                   !view.SlotTemplate.gameObject.activeSelf && view.Row.childCount == 1,
                "The row must hold exactly one inactive slot template (no duplicates after re-running the setup).");
            Assert(Mathf.Approximately(view.Row.anchorMin.x, 1f) && view.Row.anchoredPosition.x > 0f,
                "The icons must start right of the health bar.");
            TMP_Text stacks = view.SlotTemplate.GetComponentInChildren<TMP_Text>(true);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(stacks != null && stacks.font == font && font.HasCharacters("×0123456789"),
                "The stack label must use the Frontend font with the × and digit glyphs.");
            VerifyStackOutline(stacks);
        }

        private static void VerifyStackOutline(TMP_Text stacks)
        {
            Material material = stacks != null ? stacks.fontSharedMaterial : null;
            Assert(material != null && material.IsKeywordEnabled(ShaderUtilities.Keyword_Outline) &&
                   material.GetFloat(ShaderUtilities.ID_OutlineWidth) > 0f &&
                   material.GetColor(ShaderUtilities.ID_OutlineColor) == Color.black,
                "The stack label must use a material with a visible black outline.");
        }

        private static void VerifyBossHud(GameBossHudView bossHud)
        {
            EnemyDebuffIconsView view = bossHud.GetComponent<EnemyDebuffIconsView>();
            Assert(view != null && view.FollowText == bossHud.BossNameText && view.Row != null &&
                   view.Row.parent == bossHud.BossNameText.transform && view.SlotTemplate != null &&
                   view.SlotTemplate.parent == view.Row && !view.SlotTemplate.gameObject.activeSelf &&
                   view.Row.childCount == 1,
                "The boss HUD must hold one debuff icon row under the boss name with one inactive slot template.");
            Assert(view.SlotTemplate.sizeDelta.x > Debuff0EnemyDebuffIconsSetup.IconSize,
                "Boss HUD debuff icons must be larger than the world health bar icons.");
            VerifyStackOutline(view.SlotTemplate.GetComponentInChildren<TMP_Text>(true));

            GameObject root = new("Debuff-0 Boss HUD Verification");
            try
            {
                GameObject source = new("Debuff-0 Boss Source");
                source.transform.SetParent(root.transform);
                Health boss = CreateEnemy(root.transform, Origin + Vector2.right * 20f, 1000f);
                GameObject hud = Object.Instantiate(bossHud.gameObject, root.transform);
                EnemyDebuffIconsView clone = hud.GetComponent<EnemyDebuffIconsView>();
                TMP_Text name = clone.FollowText;
                clone.ObserveForTesting(boss);
                EnemyStatusEffects status = boss.gameObject.AddComponent<EnemyStatusEffects>();
                status.ApplyBurn(source, 10f, new BurnSettings(1f, 0.1f, 4f, 1f), Start);

                name.text = "보스";
                clone.Refresh();
                float shortEnd = name.rectTransform.rect.xMin + name.GetPreferredValues("보스").x;
                float shortRow = clone.Row.anchoredPosition.x;
                Assert(clone.VisibleCount == 1 && clone.TryGetShown(DebuffKind.Burn, out Image icon, out _) &&
                       icon.sprite == EnemyDebuffIconsView.LoadIcon(DebuffKind.Burn) && shortRow > shortEnd,
                    $"The burn icon must sit right of the boss name: row {shortRow}, name end {shortEnd}.");

                name.text = "보스보스보스";
                clone.Refresh();
                Assert(clone.Row.anchoredPosition.x > shortRow + 1f,
                    "A longer boss name must push the debuff icons further right.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifyRuntime(EnemyWorldHealthBarView template)
        {
            GameObject root = new("Debuff-0 Verification");
            try
            {
                GameObject source = new("Debuff-0 Source");
                source.transform.SetParent(root.transform);
                Health enemy = CreateEnemy(root.transform, Origin, 100f);
                EnemyWorldHealthBarView bar = Object.Instantiate(template, enemy.transform);
                bar.gameObject.SetActive(true);
                bar.Bind(enemy);
                EnemyDebuffIconsView view = bar.GetComponent<EnemyDebuffIconsView>();
                Assert(view != null && view.Row != template.GetComponent<EnemyDebuffIconsView>().Row,
                    "Each health bar must get its own icon row.");

                view.Refresh();
                Assert(view.VisibleCount == 0, "An enemy without a status must show no debuff icon.");

                EnemyStatusEffects status = enemy.gameObject.AddComponent<EnemyStatusEffects>();
                PoisonSettings poison = new(1f, 0.1f, 4f, 1f, 3);
                status.ApplyPoison(source, 10f, poison, Start);
                view.Refresh();
                bool poisonShown = view.TryGetShown(DebuffKind.Poison, out Image poisonIcon, out TMP_Text poisonStacks);
                Assert(view.VisibleCount == 1 && poisonShown &&
                       poisonIcon.sprite == EnemyDebuffIconsView.LoadIcon(DebuffKind.Poison) &&
                       !poisonStacks.gameObject.activeSelf,
                    "One poison stack must show the poison icon without a count.");

                status.ApplyPoison(source, 10f, poison, Start + 0.1f);
                status.ApplyBurn(source, 10f, new BurnSettings(1f, 0.1f, 4f, 1f), Start + 0.1f);
                view.Refresh();
                Assert(view.VisibleCount == 2 && poisonStacks.gameObject.activeSelf && poisonStacks.text == "×2",
                    $"Two poison stacks must read ×2, but read '{poisonStacks.text}'.");
                VerifyStackOutline(poisonStacks);
                Assert(view.TryGetShown(DebuffKind.Burn, out Image burnIcon, out TMP_Text burnStacks) &&
                       burnIcon.sprite == EnemyDebuffIconsView.LoadIcon(DebuffKind.Burn) &&
                       !burnStacks.gameObject.activeSelf &&
                       burnIcon.rectTransform.anchoredPosition.x >
                       poisonIcon.rectTransform.anchoredPosition.x + poisonIcon.rectTransform.sizeDelta.x,
                    "Burn never stacks and its icon must sit right of the poison icon and its count.");

                ShockSettings shock = new(1f, 0.1f, 4f, 3);
                status.ApplyShock(shock, Start + 0.2f);
                status.ApplyShock(shock, Start + 0.2f);
                status.ApplyShock(shock, Start + 0.2f);
                view.Refresh();
                Assert(view.VisibleCount == 3 && view.TryGetShown(DebuffKind.Shock, out _, out TMP_Text shockStacks) &&
                       shockStacks.text == "×3" && status.HasDebuff,
                    "Three shock stacks must add the shock icon with ×3.");

                enemy.TakeDamage(new DamageContext(source, DamageSourceType.PlayerProjectile, 1000f));
                view.Refresh();
                Assert(view.VisibleCount == 0, "A dead enemy must show no debuff icon.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
