using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    // Beta-0 (docs/38 §4.4). Core invariants, each failing loudly:
    // - the version label reads "Beta <bundle version>" on the title and home screens;
    // - the feedback link sits in the bottom-right of the home screen, apart from the menu buttons, with the two
    //   right-aligned lines, and the home view opens it;
    // - the feedback URL goes to the site's /feedback page and carries the nickname and version the site prefills.
    public static class Beta0SiteLinkVerification
    {
        [MenuItem("Trickal Fan Game/Beta/Verify Beta-0 Version and Feedback Link")]
        public static void Verify()
        {
            VerifyUrls();
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendTitleView title = MenuUiBuilder.FindSingle<FrontendTitleView>(scene);
            FrontendHomeView home = MenuUiBuilder.FindSingle<FrontendHomeView>(scene);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(font != null, "The Frontend font is missing.");
            Assert(font.HasCharacters(Beta0SiteLinkSetup.FeedbackLeadLine + Beta0SiteLinkSetup.FeedbackMainLine +
                                      BetaSiteLinks.VersionLabel), "The Frontend font lacks the Beta-0 glyphs.");

            Transform homeSafe = home.HomePanel.transform.Find("SafeArea");
            VerifyVersion(title.TitlePanel.transform, font, "title");
            VerifyVersion(homeSafe, font, "home");
            VerifyFeedback(home, (RectTransform)homeSafe, font);
            Debug.Log($"Beta-0 verification passed: {BetaSiteLinks.VersionLabel} on title and home, and the " +
                      $"home feedback link to {BetaSiteLinks.FeedbackUrl("에르핀", BetaSiteLinks.VersionLabel)}.");
        }

        // Batch only: it exits the Editor. In the Editor run the Setup menu, then the Verify menu.
        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            string guid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            Beta0SiteLinkSetup.Setup();
            int transforms = CountTransforms();
            Beta0SiteLinkSetup.Setup();
            Assert(transforms == CountTransforms(), "Repeated Beta-0 setup duplicated scene objects.");
            Assert(guid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath),
                "Beta-0 setup changed the FrontendScene GUID.");
            Verify();
            Menu2HomeVerification.Capture();
        });

        public static void VerifyBatch() => Batch(Verify);

        // Beta-0 adds texts to the title and home screens and a button to the home screen, so the Frontend layout,
        // the Menu-2 home, the credits route and the codex button are re-checked.
        public static void VerifyWithRegressionsBatch() => Batch(() =>
        {
            Verify();
            Menu2HomeVerification.Verify();
            EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            Week13FrontendVerification.Verify();
            CreditsScreenVerification.Verify();
            CodexScreenVerification.Verify();
            Menu2HomeVerification.Capture();
        });

        private static void VerifyUrls()
        {
            string version = "Beta " + PlayerSettings.bundleVersion;
            Assert(BetaSiteLinks.VersionLabel == version,
                $"The version label must follow the bundle version: {BetaSiteLinks.VersionLabel} != {version}.");
            Assert(BetaSiteLinks.SiteUrl.StartsWith("https://", StringComparison.Ordinal) &&
                   !BetaSiteLinks.SiteUrl.EndsWith("/", StringComparison.Ordinal), "The site URL must be https with no trailing slash.");
            Expect(BetaSiteLinks.FeedbackUrl("에르핀", "Beta 0.1.0"),
                BetaSiteLinks.SiteUrl + "/feedback?nickname=%EC%97%90%EB%A5%B4%ED%95%80&version=Beta%200.1.0",
                "nickname and version are escaped query values");
            Expect(BetaSiteLinks.FeedbackUrl("  ", "Beta 0.1.0"), BetaSiteLinks.SiteUrl + "/feedback?version=Beta%200.1.0",
                "an empty nickname is left out");
            Expect(BetaSiteLinks.FeedbackUrl(null, null), BetaSiteLinks.SiteUrl + "/feedback", "no values, no query");
            Expect(BetaSiteLinks.FeedbackUrl("a&b=c", "v"), BetaSiteLinks.SiteUrl + "/feedback?nickname=a%26b%3Dc&version=v",
                "reserved characters cannot break the query");
            Expect(BetaSiteLinks.FeedbackUrl(new string('가', 30), "v"),
                BetaSiteLinks.SiteUrl + "/feedback?nickname=" + Uri.EscapeDataString(new string('가', 20)) + "&version=v",
                "the nickname is cut to the site's 20 characters");
        }

        private static void VerifyVersion(Transform parent, TMP_FontAsset font, string screen)
        {
            TMP_Text text = parent.Find(Beta0SiteLinkSetup.VersionLabelName)?.GetComponent<TMP_Text>();
            Assert(text != null, $"The {screen} screen has no {Beta0SiteLinkSetup.VersionLabelName}.");
            Assert(text.GetComponent<FrontendVersionLabel>() != null,
                $"The {screen} version label must read the build version at runtime (FrontendVersionLabel).");
            Assert(text.text == BetaSiteLinks.VersionLabel, $"The {screen} version label shows '{text.text}'.");
            Assert(text.font == font && text.fontSize >= 20f, $"The {screen} version label must use the menu font at 20px or more.");
            Assert(parent.Cast<Transform>().Count(child => child.name == Beta0SiteLinkSetup.VersionLabelName) == 1,
                $"The {screen} screen has more than one version label.");
        }

        private static void VerifyFeedback(FrontendHomeView home, RectTransform homeSafe, TMP_FontAsset font)
        {
            Button button = home.FeedbackButton;
            Assert(button != null, "The home view has no feedback button.");
            Assert(button.transform.parent == homeSafe && button.name == Beta0SiteLinkSetup.FeedbackButtonName,
                "The feedback button must sit in HomePanel/SafeArea.");
            Assert(button is not FrontendStartButton, "The feedback link must not be one of the cream menu buttons.");
            Assert(button.GetComponent<MenuPopEffect>() != null, "The feedback link must react to hover and press.");
            Assert(button.transform.Find("Icon") == null, "The feedback link is text only, without an icon.");
            var rect = (RectTransform)button.transform;
            Assert(rect.anchorMin == new Vector2(1f, 0f) && rect.anchorMax == new Vector2(1f, 0f),
                "The feedback link must be anchored to the bottom-right corner.");
            Assert(button.targetGraphic is Image image && image.raycastTarget, "The feedback card must take clicks.");

            Rect area = homeSafe.rect;
            Rect card = Bounds(rect, homeSafe);
            // The card touches the corner, and Rect.Contains leaves out the top and right edges, so compare with a margin.
            Assert(card.xMin >= area.xMin - 0.5f && card.yMin >= area.yMin - 0.5f &&
                   card.xMax <= area.xMax + 0.5f && card.yMax <= area.yMax + 0.5f,
                "The feedback link must stay inside the home safe area.");
            foreach (Button menu in Menu2HomeSetup.HomeMenuButtons(home).Append(home.CreditsButton).Where(b => b != null))
                Assert(!card.Overlaps(Bounds((RectTransform)menu.transform, homeSafe)),
                    $"The feedback link overlaps {menu.name}.");

            TMP_Text lead = rect.Find("LeadLine")?.GetComponent<TMP_Text>();
            TMP_Text main = rect.Find("MainLine")?.GetComponent<TMP_Text>();
            Assert(lead != null && lead.text == Beta0SiteLinkSetup.FeedbackLeadLine, "The lead line must read '개발자에게'.");
            Assert(main != null && main.text == Beta0SiteLinkSetup.FeedbackMainLine, "The main line must read '피드백 하러 가기'.");
            foreach (TMP_Text line in new[] { lead, main })
            {
                Assert(line.font == font && line.fontSize >= 20f, $"{line.name} must use the menu font at 20px or more.");
                Assert(line.alignment == TextAlignmentOptions.Right, $"{line.name} must be right-aligned.");
                Assert(line.GetPreferredValues(line.text).x <= line.rectTransform.rect.width + 1, $"{line.name} does not fit its box.");
            }
            Assert(lead.rectTransform.anchoredPosition.y > main.rectTransform.anchoredPosition.y,
                "'개발자에게' must sit above '피드백 하러 가기'.");
            Assert(typeof(FrontendHomeView).GetMethod(nameof(FrontendHomeView.RequestFeedback)) != null,
                "The home view must open the feedback page.");
        }

        private static Rect Bounds(RectTransform rect, RectTransform space)
        {
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = space.InverseTransformPoint(corners[0]);
            Vector2 max = space.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static int CountTransforms()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            return scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length);
        }

        private static void Expect(string actual, string expected, string rule) =>
            Assert(actual == expected, $"Feedback URL: {rule}. Expected {expected}, got {actual}.");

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
