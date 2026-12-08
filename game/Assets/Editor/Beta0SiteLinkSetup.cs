using System;
using TMPro;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static TrickalFanGame.Editor.MenuUiBuilder;

namespace TrickalFanGame.Editor
{
    // Beta-0 (docs/38 §4.4). Adds the version label to the title and home screens and the feedback link
    // to the bottom-right of the home screen. The link opens the 던전 앤 볼 site (BetaSiteLinks); it is drawn as a
    // plum card with two right-aligned lines so it does not read as one of the cream menu buttons.
    public static class Beta0SiteLinkSetup
    {
        public const string VersionLabelName = "VersionLabel";
        public const string FeedbackButtonName = "FeedbackLinkButton";
        public const string FeedbackLeadLine = "개발자에게";
        public const string FeedbackMainLine = "피드백 하러 가기";

        public static readonly Vector2 FeedbackSize = new(310, 108);
        public static readonly Vector2 VersionSize = new(260, 40);
        public const float VersionFontSize = 22f;
        private static readonly Color FeedbackCard = new(0.48f, 0.29f, 0.6f, 0.94f);
        private static readonly Color LeadColor = new(1f, 0.93f, 0.84f, 0.9f);
        private static readonly Color VersionColor = new(1f, 0.97f, 0.93f, 0.9f);

        [MenuItem("Trickal Fan Game/Beta/Setup Beta-0 Version and Feedback Link")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Beta-0 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            MenuArtSetup.Apply();
            Menu2HomeSetup.AddGlyphs(FeedbackLeadLine + FeedbackMainLine + BetaSiteLinks.VersionLabel);

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendTitleView title = FindSingle<FrontendTitleView>(scene);
            FrontendHomeView home = FindSingle<FrontendHomeView>(scene);
            if (title.TitlePanel == null) throw new InvalidOperationException("The title panel is missing.");
            Transform homeSafe = home.HomePanel != null ? home.HomePanel.transform.Find("SafeArea") : null;
            if (homeSafe == null) throw new InvalidOperationException("Missing HomePanel/SafeArea.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Beta-0 Version and Feedback Link");

            // Bottom-left on title and home; the back button owns that corner on the other screens. The settings
            // panel gets none: UX-0 copies it into the pause menu, so a label there would also change the Game Scene.
            CornerVersion(title.TitlePanel.transform);
            CornerVersion(homeSafe);

            Button feedback = FeedbackButton(homeSafe);
            Undo.RecordObject(home, "Configure feedback link");
            home.ConfigureFeedback(feedback);

            foreach (Component component in title.GetComponentsInChildren<Component>(true)) EditorUtility.SetDirty(component);
            foreach (Component component in home.GetComponentsInChildren<Component>(true)) EditorUtility.SetDirty(component);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Week13FrontendSetup.ScenePath))
                throw new InvalidOperationException("FrontendScene save failed during Beta-0 setup.");
            Undo.CollapseUndoOperations(group);
            Debug.Log($"Beta-0 setup complete. {BetaSiteLinks.VersionLabel} on title and home; the home " +
                      $"feedback link opens {BetaSiteLinks.SiteUrl}{BetaSiteLinks.FeedbackPath}.");
        }

        private static void CornerVersion(Transform parent)
        {
            TMP_Text text = Label(parent, VersionLabelName, BetaSiteLinks.VersionLabel, Vector2.zero, VersionSize,
                VersionFontSize, VersionColor, TextAlignmentOptions.BottomLeft);
            Ensure<FrontendVersionLabel>(text.gameObject);
            AnchorCorner(text.rectTransform, new Vector2(0f, 0f), VersionSize);
        }

        private static Button FeedbackButton(Transform homeSafe)
        {
            RectTransform rect = Node(homeSafe, FeedbackButtonName, Vector2.zero, FeedbackSize);
            // Corner anchor, centre pivot: the hover pop grows the card from its middle, not from the corner.
            Undo.RecordObject(rect, "Anchor " + rect.name);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-FeedbackSize.x / 2f, FeedbackSize.y / 2f);
            Image card = Skin(rect.gameObject, MenuArtSetup.RoundedFill, FeedbackCard, raycast: true,
                fitHeight: FeedbackSize.y);
            Button button = Ensure<Button>(rect.gameObject);
            button.targetGraphic = card;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = Colors();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            MenuPopEffect pop = Ensure<MenuPopEffect>(rect.gameObject);
            pop.Configure(null, 1.06f);

            // Text only (user feedback 2026-12-08: the heart icon looked dated); earlier runs added one.
            RemoveChild(rect, "Icon");

            // Right-aligned: the short lead line on top, the action below it.
            TMP_Text lead = Label(rect, "LeadLine", FeedbackLeadLine, Vector2.zero, Vector2.zero, 22f, LeadColor,
                TextAlignmentOptions.Right);
            Anchor(lead.rectTransform, 1f, new Vector2(-26, 22), new Vector2(260, 32));
            TMP_Text main = Label(rect, "MainLine", FeedbackMainLine, Vector2.zero, Vector2.zero, 30f,
                MenuUiBuilder.RibbonText, TextAlignmentOptions.Right);
            Anchor(main.rectTransform, 1f, new Vector2(-26, -16), new Vector2(260, 42));
            return button;
        }

        // Pins a child to a corner of a stretched parent, with the pivot on the same corner.
        private static void AnchorCorner(RectTransform rect, Vector2 corner, Vector2 size)
        {
            Undo.RecordObject(rect, "Anchor " + rect.name);
            rect.anchorMin = rect.anchorMax = corner;
            rect.pivot = corner;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }
    }
}
