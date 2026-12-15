using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Data;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    public static class Week13Setting1CVerification
    {
        [MenuItem("Trickal Fan Game/Week 13/Verify Setting-1C Detailed Stats HUD")]
        public static void Verify()
        {
            ValidateFrontend();
            ValidateGameHud();
            ValidatePersistenceAndImmediateRefresh();
            Debug.Log("Setting-1C verification passed: default-off persistence, settings toggle, live PlayerStats values, translucent side layout, and non-blocking HUD input.");
        }

        public static void SetupAndVerifyBatch()
        {
            string frontendGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            string gameGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath);
            Week13Setting1CSetup.Setup();
            Week13Setting1CSetup.Setup();
            Assert(frontendGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath) &&
                   gameGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.GameScenePath),
                "Setting-1C setup changed a Scene GUID.");
            Verify();
            Week13Hud1Verification.Verify();
            Debug.Log("Setting-1C batch verification passed: repeated setup, stable Scene GUIDs, HUD-1 regression, and detailed stats contract.");
        }

        private static void ValidateFrontend()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendSettingsView settings = FindSingle<FrontendSettingsView>(scene);
            ValidateTransparencySlider(settings);
            Assert(settings.DetailedStatsHudToggle != null, "Settings requires the detailed stats HUD toggle.");
            Assert(settings.DetailedStatsHudToggle.transform.parent == settings.transform,
                "The detailed stats toggle must stay inside the settings popup.");
            // Menu-5 widened the popup for the magic-library layout; docs/16 allows popups up to 1120 × 760.
            Assert(settings.GetComponent<RectTransform>().sizeDelta == Menu5SettingsSetup.PanelSize,
                "The settings popup must keep the Menu-5 size inside the 1120 × 760 UI-spec popup limit.");
            TMP_Text label = settings.transform.Find("DetailedStatsHudLabel")?.GetComponent<TMP_Text>();
            Assert(label != null && label.text == "상세 스탯 표시" && label.fontSize >= 20f,
                "The detailed stats toggle needs a readable Korean label.");
        }

        private static void ValidateTransparencySlider(FrontendSettingsView settings)
        {
            Slider stats = settings.StatsTransparencySlider;
            Assert(stats != null && settings.StatsTransparencyValue != null && stats.wholeNumbers &&
                   stats.minValue == 0 && stats.maxValue == 100 && stats.value == LocalSettings.DefaultStatsTransparency &&
                   settings.transform.GetComponentsInChildren<Slider>(true).Count(s => s.name == stats.name) == 1,
                "Settings need one stats background transparency slider with the original 43% transparency.");
            Assert(((RectTransform)stats.transform).anchoredPosition.y ==
                   ((RectTransform)settings.DetailedStatsHudToggle.transform).anchoredPosition.y,
                "Stats transparency must stay beside the detailed stats toggle.");
            Slider slider = settings.MapTransparencySlider;
            Assert(slider != null && settings.MapTransparencyValue != null && slider.wholeNumbers &&
                   slider.minValue == 0 && slider.maxValue == 100 && slider.value == 4 &&
                   settings.transform.GetComponentsInChildren<Slider>(true).Count(s => s.name == slider.name) == 1,
                "Settings must have one map background transparency slider, 0–100%, default 4%.");
            var row = (RectTransform)slider.transform;
            var guide = (RectTransform)settings.ControlGuideToggle.transform;
            Assert(guide.anchoredPosition.y - row.anchoredPosition.y >= 47 &&
                   row.anchoredPosition.y - 23 > -((RectTransform)settings.transform).rect.height / 2,
                "The map slider must clear the guide toggle and the bottom of the settings panel.");
        }

        private static void ValidateGameHud()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GameDetailedStatsHudView view = FindSingle<GameDetailedStatsHudView>(scene);
            ValidateTransparencySlider(FindSingle<FrontendSettingsView>(scene));
            RectTransform panel = view.GetComponent<RectTransform>();
            Assert(panel.parent.name == "ReferenceFrame", "Detailed stats HUD must use the centered 16:9 frame.");
            Assert(panel.anchoredPosition == Week27Ux1Setup.DetailedStatsPosition && panel.sizeDelta == new Vector2(240, 216),
                "Detailed stats HUD must occupy the specified left safe-area slot without entering central combat space.");
            Assert(view.PlayerStats != null && view.Content != null && view.ValuesText != null,
                "Detailed stats HUD is missing its live PlayerStats or UI references.");
            Assert(!view.Content.interactable && !view.Content.blocksRaycasts,
                "Detailed stats HUD must never intercept combat input.");
            Image background = panel.GetComponent<Image>();
            var plate = panel.Find("Stats Backplate")?.GetComponent<RunLoadingScreenGraphic>();
            Assert(background != null && !background.raycastTarget && background.color.a == 0 && plate != null &&
                   view.Backplate == plate && !plate.raycastTarget && plate.rectTransform.sizeDelta == new Vector2(136, 206) &&
                   Mathf.Abs(plate.color.a - 0.57f) < 0.01f, "Detailed stats need a narrow non-interactive backplate.");
            Assert(view.ValuesText.color == Color.white, "Detailed stats text must be fully opaque.");
            // In-game presentation guide: the final icons (sword, bow, shoe, critical burst) replaced the letters.
            Image[] statIcons = InGamePresentationSetup.HudStatKeys
                .Select(key => panel.Find(InGamePresentationSetup.HudStatIconPrefix + key)?.GetComponent<Image>())
                .ToArray();
            Transform resources = panel.parent.Find(Week27Ux1Setup.ResourcePanelName);
            foreach (string key in new[] { "Gold", "Elif" })
            {
                float x = panel.parent.InverseTransformPoint(resources.Find(key + "/Icon").position).x;
                Assert(statIcons.All(icon => Mathf.Abs(panel.parent.InverseTransformPoint(icon.transform.position).x - x) < 0.1f),
                    $"Stat icons must align with the {key} column.");
            }
            Assert(statIcons.All(icon => icon != null && !icon.raycastTarget && icon.color == Color.white) &&
                   statIcons.Take(3).All(icon => icon.sprite != null) && view.CriticalChanceIcon == statIcons[3],
                "Detailed stats HUD needs the four stat icons in A · AS · M · C order.");
        }

        private static void ValidatePersistenceAndImmediateRefresh()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameDetailedStatsHudView view = FindSingle<GameDetailedStatsHudView>(scene);
            bool original = LocalSettings.DetailedStatsHud;
            int transparency = LocalSettings.MapTransparency;
            int statsTransparency = LocalSettings.StatsTransparency;
            var map = FindSingle<GameMinimapView>(scene);
            try
            {
                Assert(!LocalSettings.DefaultDetailedStatsHud, "Detailed stats HUD must default to off.");
                LocalSettings.DetailedStatsHud = false;
                view.RefreshNow();
                Assert(Mathf.Approximately(view.Content.alpha, 0f), "Turning the setting off must hide the current HUD.");

                LocalSettings.DetailedStatsHud = true;
                view.RefreshNow();
                Assert(Mathf.Approximately(view.Content.alpha, 1f), "Turning the setting on must show the current HUD.");
                string[] lines = view.ValuesText.text.Split('\n');
                Assert(lines.Length == 4 && lines[0] == $"{view.PlayerStats.AttackDamage:0.##}" &&
                       lines[1] == $"{view.PlayerStats.AttackSpeed:0.##}" &&
                       lines[2] == $"{view.PlayerStats.MoveSpeed:0.##}" &&
                       lines[3] == $"{view.PlayerStats.CriticalChance * 100f:0.#}%",
                    "Visible detailed stats must match the live PlayerStats values.");

                LocalSettings.StatsTransparency = 100;
                view.RefreshNow();
                Assert(view.Backplate.color.a == 0 && view.ValuesText.color == Color.white && view.Content.alpha == 1,
                    "Full transparency should hide only the stats backplate.");
                LocalSettings.StatsTransparency = 23;
                LocalSettings.MapTransparency = 63;
                LocalSettings.Load();
                map.RefreshBackground();
                Assert(LocalSettings.MapTransparency == 63 &&
                       Mathf.Approximately(map.GetComponent<Image>().color.a, 0.37f),
                    "Map transparency must survive reload and affect only the panel alpha.");
                view.RefreshNow();
                Assert(LocalSettings.StatsTransparency == 23 && Mathf.Approximately(view.Backplate.color.a, 0.77f),
                    "Stats transparency must reload independently of the map.");
                Assert(LocalSettings.DetailedStatsHud && Mathf.Approximately(view.Content.alpha, 1f),
                    "Detailed stats choice must survive LocalSettings reload.");
            }
            finally
            {
                LocalSettings.StatsTransparency = statsTransparency;
                LocalSettings.MapTransparency = transparency;
                map.RefreshBackground();
                LocalSettings.DetailedStatsHud = original;
                view.RefreshNow();
            }
        }

        private static T FindSingle<T>(Scene scene) where T : Component
        {
            T[] matches = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();
            Assert(matches.Length == 1, $"{scene.path} requires exactly one {typeof(T).Name}; found {matches.Length}.");
            return matches[0];
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
