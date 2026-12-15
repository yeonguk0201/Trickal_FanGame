using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Data;
using TrickalFanGame.Frontend;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    // Help-0 remaining items: the skill and spell slots show their letters from the shared key list (the bomb count
    // has none, by user decision), the first-room
    // control guide shows once and hides on leaving the room, the settings toggle turns it on again, and the first bomb
    // pickup shows "F로 폭탄 놓기" once. LocalSettings values touched here are restored afterwards.
    public static class Help0HintsVerification
    {
        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            Help0HintsSetup.Setup();
            Help0HintsSetup.Setup(); // a re-run must not add objects
            Verify();
        });

        public static void VerifyBatch() => Batch(Verify);

        [MenuItem("Trickal Fan Game/Help/Verify Help-0 First Run Hints")]
        public static void Verify()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null && font.HasCharacters(Help0HintsSetup.AllText), "The HUD font is missing hint glyphs.");

            Scene game = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            VerifyHudKeys(game, font);
            VerifyHintsLayout(game, font);
            VerifyPauseSettings(game);
            VerifyHintsBehaviour(game);

            Scene frontend = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            VerifyFrontendSettings(frontend, font);
            Debug.Log("Help-0 first run hints verification passed.");
        }

        private static void VerifyHudKeys(Scene scene, TMP_FontAsset font)
        {
            // Spell, 권능 and the two skills already had their strips; they must still match the key list.
            Assert(string.Equals(GameSpellSlotHudView.KeyLabel, GameFirstRunHintsView.KeyOf("스펠"),
                       StringComparison.OrdinalIgnoreCase) &&
                   GamePowerHudView.KeyLabel == GameFirstRunHintsView.KeyOf("교주의 권능"),
                "Spell and 권능 key letters must match GameControls.");
            GameHudView hud = Help0HintsSetup.FindSingle<GameHudView>(scene, "GameHudView");
            RectTransform frame = (RectTransform)hud.transform.Find("ReferenceFrame");
            Transform skills = frame.Find(Week13Hud2Setup.SkillPanelName);
            Assert(skills != null, "Skill HUD is missing.");
            string[] skillKeys = skills.GetComponentsInChildren<TMP_Text>(true).Where(text => text.name == "Key")
                .Select(text => text.text).ToArray();
            foreach (string action in new[] { "저학년 스킬", "고학년 스킬" })
                Assert(skillKeys.Any(key => string.Equals(key, GameFirstRunHintsView.KeyOf(action),
                        StringComparison.OrdinalIgnoreCase)),
                    $"The {action} tile must show its key letter {GameFirstRunHintsView.KeyOf(action)}.");

            GameResourceHudView resources = Help0HintsSetup.FindSingle<GameResourceHudView>(scene, "resource HUD");
            var panel = (RectTransform)resources.transform;
            Transform cell = panel.Find(RunResourceType.Bomb.ToString());
            Assert(cell != null, "The bomb cell is missing.");
            // 2026-12-15 user decision: no key letter beside the bomb count.
            Assert(cell.Find(Help0HintsSetup.BombKeyName) == null && cell.Find(Help0HintsSetup.BombKeyBackingName) == null,
                "The bomb count must not show a key letter (removed by user decision).");
        }

        private static void VerifyHintsLayout(Scene scene, TMP_FontAsset font)
        {
            GameFirstRunHintsView view = Help0HintsSetup.FindSingle<GameFirstRunHintsView>(scene, "first run hints");
            RunProgress progress = Help0HintsSetup.FindSingle<RunProgress>(scene, "RunProgress");
            GameHudView hud = Help0HintsSetup.FindSingle<GameHudView>(scene, "GameHudView");
            Transform frame = hud.transform.Find("ReferenceFrame");
            Assert(view.transform.parent == frame && view.Progress == progress, "Hints must sit on the HUD frame.");
            Assert(view.GuideGroup != null && view.BombNoticeGroup != null && view.GuideText != null &&
                   view.BombNoticeText != null, "Hint references are missing.");
            foreach (CanvasGroup group in new[] { view.GuideGroup, view.BombNoticeGroup })
                Assert(group.alpha == 0f && !group.blocksRaycasts && !group.interactable &&
                       group.GetComponent<Image>() != null && !group.GetComponent<Image>().raycastTarget,
                    "Hints must start hidden and never block input: " + group.name);
            Assert(view.GuideText.font == font && view.BombNoticeText.font == font &&
                   view.GuideText.text == GameFirstRunHintsView.GuideMessage &&
                   view.BombNoticeText.text == GameFirstRunHintsView.BombNoticeMessage,
                "Hint texts must use the HUD font and the shared key list.");
            Assert(GameFirstRunHintsView.PlainGuideText.Contains("WASD") &&
                   GameFirstRunHintsView.PlainBombNoticeText == "F로 폭탄 놓기",
                "Hint wording changed from the plan (docs/42 Help-0).");

            Rect guide = Area((RectTransform)view.GuideGroup.transform);
            Rect bomb = Area((RectTransform)view.BombNoticeGroup.transform);
            Rect skills = Area((RectTransform)frame.Find(Week13Hud2Setup.SkillPanelName));
            Rect spell = new(Week27Ux1Setup.SpellTilePosition - Vector2.one * Week27Ux1Setup.SkillIconSize * 0.5f,
                Vector2.one * Week27Ux1Setup.SkillIconSize);
            Rect screen = new(-960, -540, 1920, 1080);
            foreach (Rect area in new[] { guide, bomb })
                Assert(screen.Contains(area.min) && screen.Contains(area.max) && !area.Overlaps(skills) &&
                       !area.Overlaps(spell), "Hints must stay on screen and clear of the skill and spell tiles.");
            Assert(!guide.Overlaps(bomb), "The control guide and the bomb notice must not overlap.");
            foreach (TMP_Text text in new[] { view.GuideText, view.BombNoticeText })
            {
                Vector2 preferred = text.GetPreferredValues(text.text);
                Assert(preferred.x <= text.rectTransform.sizeDelta.x && preferred.y <= text.rectTransform.sizeDelta.y,
                    $"Hint text overflows its panel: {text.transform.parent.name} {preferred}.");
            }
        }

        private static void VerifyPauseSettings(Scene scene)
        {
            GamePauseArtifactView pause = Help0HintsSetup.FindSingle<GamePauseArtifactView>(scene, "pause menu");
            FrontendSettingsView settings = pause.SettingsView;
            Assert(settings != null && settings.ControlGuideToggle != null &&
                   settings.ControlGuideToggle.transform.IsChildOf(settings.transform),
                "The pause settings copy must have its own 첫 방 조작 안내 toggle.");
        }

        private static void VerifyHintsBehaviour(Scene scene)
        {
            GameFirstRunHintsView view = Help0HintsSetup.FindSingle<GameFirstRunHintsView>(scene, "first run hints");
            RunProgress progress = view.Progress;
            bool guidePending = LocalSettings.ControlGuidePending;
            bool bombPending = LocalSettings.BombNoticePending;
            Assert(LocalSettings.DefaultControlGuidePending, "A new player must see the control guide.");
            Invoke(view, "OnEnable");
            try
            {
                LocalSettings.ControlGuidePending = true;
                LocalSettings.BombNoticePending = false;
                progress.ResetProgress();
                view.Tick(0f);
                Assert(!view.IsGuideShown && view.GuideGroup.alpha == 0f, "The guide must wait for the first room.");

                progress.RecordRoomEntry(1, 1);
                view.Tick(0f);
                Assert(view.IsGuideShown && view.GuideGroup.alpha == 1f && !LocalSettings.ControlGuidePending,
                    "The first room must show the control guide once and clear the one-shot flag.");
                view.Tick(60f);
                Assert(view.IsGuideShown, "The guide stays while the player is still in the first room.");
                progress.RecordRoomEntry(1, 2);
                view.Tick(0f);
                Assert(!view.IsGuideShown && view.GuideGroup.alpha == 0f, "Leaving the first room must hide the guide.");

                progress.ResetProgress();
                view.Tick(0f);
                progress.RecordRoomEntry(1, 1);
                view.Tick(0f);
                Assert(!view.IsGuideShown, "The next Run must not show the guide again by itself.");

                // The settings toggle turns the guide (and the bomb notice) on again for the next Run.
                LocalSettings.ControlGuidePending = true;
                Assert(LocalSettings.BombNoticePending, "Turning the guide on must also re-arm the bomb notice.");
                progress.ResetProgress();
                view.Tick(0f);
                progress.RecordRoomEntry(1, 1);
                view.Tick(0f);
                Assert(view.IsGuideShown, "A re-enabled guide must show in the next Run's first room.");

                Assert(progress.TryAddResource(RunResourceType.Bomb, 1) == 1 && view.IsBombNoticeShown &&
                       view.BombNoticeGroup.alpha == 1f && !LocalSettings.BombNoticePending,
                    "The first bomb pickup must show the F notice once.");
                view.Tick(view.BombNoticeSeconds + 0.1f);
                Assert(!view.IsBombNoticeShown && view.BombNoticeGroup.alpha == 0f, "The bomb notice must time out.");
                progress.TryAddResource(RunResourceType.Bomb, 1);
                Assert(!view.IsBombNoticeShown, "The bomb notice shows only on the first pickup.");
                LocalSettings.BombNoticePending = true;
                Assert(progress.TrySpendResource(RunResourceType.Bomb) && !view.IsBombNoticeShown,
                    "Placing a bomb is not a pickup and must not show the notice.");
            }
            finally
            {
                Invoke(view, "OnDisable");
                progress.ResetProgress();
                LocalSettings.ControlGuidePending = guidePending;
                LocalSettings.BombNoticePending = bombPending;
            }
        }

        private static void VerifyFrontendSettings(Scene scene, TMP_FontAsset font)
        {
            FrontendSettingsView view = Help0HintsSetup.FindSingle<FrontendSettingsView>(scene, "settings view");
            var panel = (RectTransform)view.transform;
            Toggle toggle = view.ControlGuideToggle;
            TMP_Text label = panel.Find(Help0HintsSetup.ControlGuideLabelName)?.GetComponent<TMP_Text>();
            Assert(toggle != null && toggle.transform.parent == panel && label != null &&
                   label.text == Help0HintsSetup.ControlGuideLabelText && label.font == font && label.fontSize >= 20f,
                "Settings must have the 첫 방 조작 안내 row.");
            var rect = (RectTransform)toggle.transform;
            var detailed = (RectTransform)view.DetailedStatsHudToggle.transform;
            Assert(Mathf.Approximately(rect.anchoredPosition.y, Help0HintsSetup.SettingsRowY) &&
                   Mathf.Approximately(rect.anchoredPosition.x, detailed.anchoredPosition.x) &&
                   !Area(rect).Overlaps(Area(detailed)) &&
                   Mathf.Abs(rect.anchoredPosition.y) + rect.sizeDelta.y * 0.5f < panel.sizeDelta.y * 0.5f,
                "The guide toggle must line up under 상세 스탯 표시 inside the panel.");
            Assert(toggle.GetComponent<FrontendSelectableHighlight>() != null && toggle.graphic != null,
                "The guide toggle must use the styled checkbox with hover and focus.");
            Assert(panel.GetComponentsInChildren<Transform>(true).Count(t => t.name == Help0HintsSetup.ControlGuideToggleName) == 1,
                "The guide toggle was duplicated.");

            bool guidePending = LocalSettings.ControlGuidePending;
            bool bombPending = LocalSettings.BombNoticePending;
            Invoke(view, "OnEnable");
            try
            {
                LocalSettings.ControlGuidePending = false;
                Invoke(view, "OnDisable");
                Invoke(view, "OnEnable");
                Assert(!toggle.isOn, "The toggle must show the stored value.");
                toggle.isOn = true;
                Assert(LocalSettings.ControlGuidePending, "Checking the toggle must turn the guide on for the next Run.");
                toggle.isOn = false;
                Assert(!LocalSettings.ControlGuidePending, "Unchecking the toggle must turn the guide off.");
            }
            finally
            {
                Invoke(view, "OnDisable");
                LocalSettings.ControlGuidePending = guidePending;
                LocalSettings.BombNoticePending = bombPending;
            }
        }

        private static Rect Area(RectTransform rect) =>
            new(rect.anchoredPosition - rect.sizeDelta * 0.5f, rect.sizeDelta);

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(target, null);

        private static void Batch(Action action)
        {
            try
            {
                action();
                EditorApplication.Exit(0);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
