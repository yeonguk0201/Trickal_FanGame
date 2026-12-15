using System;
using System.Linq;
using TMPro;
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
    // Help-0 (docs/42) remaining items: the first Run's first-room control guide, the first bomb pickup notice, and
    // the settings toggle that turns the guide on again (the spell, 권능 and skill tiles already show SHIFT, R, SPACE
    // and Q; the bomb count has no key letter by user decision). Only scene objects and references are built here; the
    // rules live in GameFirstRunHintsView and LocalSettings. Re-running updates the same objects.
    public static class Help0HintsSetup
    {
        public const string HintsRootName = "First Run Hints";
        public const string GuidePanelName = "Control Guide";
        public const string BombNoticeName = "Bomb Notice";
        public const string BombKeyBackingName = "Use Key Backing";
        public const string BombKeyName = "Use Key";
        public const string ControlGuideLabelName = "ControlGuideLabel";
        public const string ControlGuideIconName = "ControlGuideIcon";
        public const string ControlGuideToggleName = "ControlGuideToggle";
        // Settings row text (Frontend settings and the pause copy).
        public const string ControlGuideLabelText = "첫 방 조작 안내";
        public const float SettingsRowY = -282f;

        // Bottom centre of the 1920 x 1080 HUD frame, clear of the skill tiles (bottom right) and the artifact toast
        // (centre). The bomb notice sits above the guide so both can show at once.
        public static readonly Vector2 GuidePosition = new(0, -372);
        public static readonly Vector2 GuideSize = new(380, 116);
        public static readonly Vector2 BombNoticePosition = new(0, -250);
        public static readonly Vector2 BombNoticeSize = new(340, 64);
        public static readonly Color PanelColor = new(0.035f, 0.055f, 0.09f, 0.88f);

        public static string AllText => GameFirstRunHintsView.PlainGuideText + GameFirstRunHintsView.PlainBombNoticeText +
                                        ControlGuideLabelText;

        [MenuItem("Trickal Fan Game/Help/Setup Help-0 First Run Hints")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Help-0 hints setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Help-0 hints require the Frontend TMP font.");
            Week27Power1Setup.EnsureGlyphs(font, AllText);
            AssetDatabase.SaveAssets();

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GameHudView gameHud = FindSingle<GameHudView>(scene, "GameHudView");
            RunProgress progress = FindSingle<RunProgress>(scene, "RunProgress");
            GameResourceHudView resources = FindSingle<GameResourceHudView>(scene, "resource HUD");
            RectTransform frame = gameHud.transform.Find("ReferenceFrame") as RectTransform;
            if (frame == null) throw new InvalidOperationException("Game HUD ReferenceFrame is missing.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Help-0 First Run Hints");

            RemoveBombKey((RectTransform)resources.transform);
            GameFirstRunHintsView hints = BuildHints(frame, progress, font);

            foreach (Component component in hints.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            foreach (Component component in resources.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Help-0 hints setup.");
            Undo.CollapseUndoOperations(group);

            // The settings row is part of the Menu-5 settings layout, which also copies the panel into the pause menu.
            Menu5SettingsSetup.Setup();
            Debug.Log("Help-0 hints setup complete. First-room control guide, first bomb notice and the settings " +
                      "toggle are connected; the bomb count has no key letter.");
        }

        // 2026-12-15 user decision: no key letter beside the bomb count. Earlier runs of this setup added one; a re-run
        // removes it so the scene ends up without it.
        public static void RemoveBombKey(RectTransform resourcePanel)
        {
            Transform cell = resourcePanel.Find(RunResourceType.Bomb.ToString());
            if (cell == null) throw new InvalidOperationException("Resource HUD has no Bomb cell.");
            foreach (string name in new[] { BombKeyName, BombKeyBackingName })
            {
                Transform child = cell.Find(name);
                while (child != null)
                {
                    Undo.DestroyObjectImmediate(child.gameObject);
                    child = cell.Find(name);
                }
            }
        }

        private static GameFirstRunHintsView BuildHints(RectTransform frame, RunProgress progress, TMP_FontAsset font)
        {
            RectTransform root = MenuUiBuilder.Node(frame, HintsRootName, Vector2.zero, new Vector2(1920, 1080));
            root.SetAsLastSibling();

            (CanvasGroup guideGroup, TMP_Text guideText) = Panel(root, GuidePanelName, GuidePosition, GuideSize, 30, font);
            (CanvasGroup bombGroup, TMP_Text bombText) =
                Panel(root, BombNoticeName, BombNoticePosition, BombNoticeSize, 28, font);

            GameFirstRunHintsView view = MenuUiBuilder.Ensure<GameFirstRunHintsView>(root.gameObject);
            view.Configure(progress, guideGroup, guideText, bombGroup, bombText);
            guideGroup.alpha = 0f;
            bombGroup.alpha = 0f;
            return view;
        }

        private static (CanvasGroup, TMP_Text) Panel(RectTransform parent, string name, Vector2 position, Vector2 size,
            float fontSize, TMP_FontAsset font)
        {
            RectTransform panel = MenuUiBuilder.Node(parent, name, position, size);
            Image background = MenuUiBuilder.Ensure<Image>(panel.gameObject);
            background.color = PanelColor;
            background.raycastTarget = false;
            InGameUiPolishSetup.RoundDescription(background);
            CanvasGroup group = MenuUiBuilder.Ensure<CanvasGroup>(panel.gameObject);
            group.interactable = false;
            group.blocksRaycasts = false;

            TMP_Text text = MenuUiBuilder.Ensure<TextMeshProUGUI>(
                MenuUiBuilder.Node(panel, "Message", Vector2.zero, size - new Vector2(28, 16)).gameObject);
            text.font = font;
            text.fontSize = fontSize;
            text.color = new Color(0.94f, 0.96f, 1f);
            text.alignment = TextAlignmentOptions.Center;
            text.richText = true;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            return (group, text);
        }

        // Menu-5 calls this before styling, so the row exists whenever the settings panel is laid out. The pause
        // settings copy the whole panel (UX-0), so they get the same toggle.
        public static void EnsureSettingsRow(FrontendSettingsView view)
        {
            var panel = (RectTransform)view.transform;
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Help-0 settings row requires the Frontend TMP font.");
            Week27Power1Setup.EnsureGlyphs(font, ControlGuideLabelText);
            TMP_Text label = MenuUiBuilder.Ensure<TextMeshProUGUI>(
                MenuUiBuilder.Node(panel, ControlGuideLabelName, new Vector2(-240, SettingsRowY), new Vector2(180, 40))
                    .gameObject);
            label.text = ControlGuideLabelText;
            Toggle toggle = view.ControlGuideToggle;
            if (toggle == null)
            {
                Transform existing = panel.Find(ControlGuideToggleName);
                toggle = existing != null ? existing.GetComponent<Toggle>() : null;
            }
            if (toggle == null)
            {
                // Same parts as the other settings toggles; Menu-5 skins them.
                RectTransform rect = MenuUiBuilder.Node(panel, ControlGuideToggleName, new Vector2(-116, SettingsRowY),
                    new Vector2(48, 48));
                toggle = MenuUiBuilder.Ensure<Toggle>(rect.gameObject);
                Image background = MenuUiBuilder.Ensure<Image>(
                    MenuUiBuilder.Node(rect, "Background", Vector2.zero, new Vector2(48, 48)).gameObject);
                Image check = MenuUiBuilder.Ensure<Image>(
                    MenuUiBuilder.Node(rect, "Checkmark", Vector2.zero, new Vector2(32, 26)).gameObject);
                toggle.targetGraphic = background;
                toggle.graphic = check;
            }
            Undo.RecordObject(view, "Configure control guide toggle");
            view.ConfigureControlGuide(toggle);
            EditorUtility.SetDirty(view);
        }

        internal static T FindSingle<T>(Scene scene, string label) where T : Component
        {
            T[] matches = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true))
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException($"{scene.path} requires exactly one {label}; found {matches.Length}.");
            return matches[0];
        }
    }
}
