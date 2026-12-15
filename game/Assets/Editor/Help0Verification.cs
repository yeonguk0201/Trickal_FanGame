using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Help-0 (docs/42). Core invariants, each failing loudly:
    // - the help catalog has every default topic once, with a tab label, title and description; the 조작 topic names
    //   every play key;
    // - the 도움말 button sits on the home menu right after 도감 and opens the help screen in place of the menu;
    // - one tab per topic, a click shows that topic, a missing screenshot shows the placeholder;
    // - the pause window carries the key strip with every play key, fitting its box.
    public static class Help0Verification
    {
        [MenuItem("Trickal Fan Game/Help/Verify Help-0 Help Screen")]
        public static void Verify()
        {
            HelpCatalog catalog = AssetDatabase.LoadAssetAtPath<HelpCatalog>(Help0Setup.CatalogPath);
            VerifyCatalog(catalog);
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendHomeView home = MenuUiBuilder.FindSingle<FrontendHomeView>(scene);
            VerifyHome(home, catalog);
            VerifyBuiltScreen(home, catalog);
            VerifyPause();
            Debug.Log($"Help-0 verification passed: {catalog.Topics.Count} topics, the home 도움말 route, tabs, " +
                      "screenshots or placeholders, and the pause key strip.");
        }

        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            string frontendGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            Help0Setup.Setup();
            int frontend = CountTransforms(Week13FrontendSetup.ScenePath);
            int game = CountTransforms(Week13FrontendSetup.GameScenePath);
            int topics = AssetDatabase.LoadAssetAtPath<HelpCatalog>(Help0Setup.CatalogPath).Topics.Count;
            Help0Setup.Setup();
            Assert(frontend == CountTransforms(Week13FrontendSetup.ScenePath) &&
                   game == CountTransforms(Week13FrontendSetup.GameScenePath),
                "Repeated Help-0 setup duplicated scene objects.");
            Assert(topics == AssetDatabase.LoadAssetAtPath<HelpCatalog>(Help0Setup.CatalogPath).Topics.Count,
                "Repeated Help-0 setup duplicated help topics.");
            Assert(frontendGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath),
                "Help-0 setup changed the FrontendScene GUID.");
            Verify();
            Capture();
        });

        public static void VerifyBatch() => Batch(Verify);

        // QoL-2: rebuilds only the Frontend help screen (twice, for duplicates), leaving the Game Scene unsaved.
        public static void SetupHomeAndVerifyBatch() => Batch(() =>
        {
            string frontendGuid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            Help0Setup.SetupHomeScreen();
            int frontend = CountTransforms(Week13FrontendSetup.ScenePath);
            Help0Setup.SetupHomeScreen();
            Assert(frontend == CountTransforms(Week13FrontendSetup.ScenePath),
                "Repeated Help-0 home setup duplicated scene objects.");
            Assert(frontendGuid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath),
                "Help-0 setup changed the FrontendScene GUID.");
            Verify();
        });

        // Help-0 adds a sixth home button (moving 설정·나가기·크레딧), so the home layout, the Frontend screens, the
        // codex route and the pause presentation are re-checked.
        public static void VerifyWithRegressionsBatch() => Batch(() =>
        {
            Verify();
            Menu2HomeVerification.Verify();
            CodexScreenVerification.Verify();
            EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            Week13FrontendVerification.Verify();
            CreditsScreenVerification.Verify();
            InGamePresentationVerification.Verify();
            Capture();
        });

        private static void VerifyCatalog(HelpCatalog catalog)
        {
            Assert(catalog != null, "Missing help catalog " + Help0Setup.CatalogPath + ". Run Setup Help-0.");
            Assert(catalog.Topics.All(topic => topic != null), "The help catalog has empty entries.");
            Assert(catalog.Topics.Select(topic => topic.Id).Distinct().Count() == catalog.Topics.Count,
                "Help topic IDs must be unique.");
            foreach (HelpTopic topic in catalog.Topics)
            {
                Assert(!string.IsNullOrWhiteSpace(topic.Id) && topic.Id.StartsWith("help-"),
                    $"Help topic ID \"{topic.Id}\" must start with help-.");
                Assert(!string.IsNullOrWhiteSpace(topic.TabLabel) && !string.IsNullOrWhiteSpace(topic.Title) &&
                       !string.IsNullOrWhiteSpace(topic.Body), $"{topic.Id} needs a tab label, a title and a description.");
                Assert(!topic.Body.Contains("Run"), $"{topic.Id}: on screen a Run is called 모험 (AGENTS.md).");
            }
            foreach (HelpTopic topic in Help0Setup.DefaultTopics())
                Assert(catalog.Find(topic.Id) != null, $"The help catalog lost the default topic {topic.Id}.");
            HelpTopic controls = catalog.Find("help-controls");
            Assert(controls.Body.Contains(HelpCatalog.ControlsToken),
                $"The 조작 topic must show the key table ({HelpCatalog.ControlsToken}).");
            foreach (GameControls.Binding binding in GameControls.Bindings)
                Assert(controls.DisplayBody.Contains(binding.Key), $"The 조작 topic must name the {binding.Key} key.");
            Assert(catalog.Topics[0] == controls, "조작 must be the first help tab.");
        }

        private static void VerifyHome(FrontendHomeView home, HelpCatalog catalog)
        {
            FrontendHelpView view = home.HelpView;
            Assert(home.HelpButton is FrontendStartButton, "Home requires the 도움말 button (Help-0).");
            Assert(view != null && view.transform.parent == home.transform, "The help panel must sit under the home screen.");
            Assert(!view.gameObject.activeSelf, "The help panel must start hidden.");
            Assert(view.Catalog == catalog, "The help screen must use " + Help0Setup.CatalogPath + ".");
            Assert(home.HelpButton.onClick.GetPersistentEventCount() == 0,
                "The 도움말 button must be wired at runtime, not as a persistent Scene call.");
            Assert(home.HelpButton.GetComponentInChildren<TMP_Text>(true)?.text == Help0Setup.ButtonLabel,
                "The home button must read 도움말.");

            Button[] menu = Menu2HomeSetup.HomeMenuButtons(home);
            int help = Array.IndexOf(menu, home.HelpButton);
            Assert(menu.Length == 6 && help == 3 && menu[2] == home.CodexButton,
                "도움말 must be the fourth home button, right after 도감.");
            Assert(home.CodexButton.navigation.selectOnDown == home.HelpButton &&
                   home.HelpButton.navigation.selectOnUp == home.CodexButton &&
                   home.HelpButton.navigation.selectOnDown == home.SettingsButton &&
                   home.SettingsButton.navigation.selectOnUp == home.HelpButton,
                "Keyboard navigation must pass through 도움말 between 도감 and 설정.");
            for (int i = 0; i < menu.Length; i++)
                Assert(Mathf.Approximately(((RectTransform)menu[i].transform).anchoredPosition.y,
                        Menu2HomeSetup.ButtonY(menu.Length, i)), $"Home button {menu[i].name} is off the six-button layout.");

            Assert(view.BackButton != null && view.TabContent != null && view.TabTemplate != null &&
                   view.Screenshot != null && view.ScreenshotPlaceholder != null && view.TopicTitle != null &&
                   view.BodyScroll != null && view.BodyText != null, "Missing help screen references.");
            Assert(view.BodyScroll.vertical && !view.BodyScroll.horizontal &&
                   view.BodyScroll.viewport.GetComponent<RectMask2D>() != null,
                "The description must scroll vertically inside its pane.");
            Assert(view.BodyText.textWrappingMode == TextWrappingModes.Normal && view.BodyText.richText,
                "The description must wrap and allow bold text.");
            Assert(view.ScreenshotFrame != null && view.ScreenshotFrame.GetComponent<Mask>() != null,
                "The screenshot frame must clip the picture and its callouts.");
            CodexScreenVerification.VerifyBackButton(view.BackButton, "도움말",
                view.transform.Find("HelpTabPanel") as RectTransform, (RectTransform)view.TabContent.parent);
        }

        // Opens the help screen in a copy of the home screen and checks what the player would see.
        private static void VerifyBuiltScreen(FrontendHomeView source, HelpCatalog catalog)
        {
            GameObject clone = Object.Instantiate(source.gameObject, source.transform.parent);
            try
            {
                clone.SetActive(true);
                FrontendHomeView home = clone.GetComponent<FrontendHomeView>();
                FrontendHelpView view = home.HelpView;
                home.HomePanel.SetActive(true);
                home.RequestHelp();
                Assert(view.gameObject.activeSelf && !home.HomePanel.activeSelf &&
                       home.CurrentDestination == FrontendDestination.Help,
                    "Opening 도움말 must replace the home menu.");
                Assert(view.Tabs.Count == catalog.Topics.Count, $"The help screen shows {view.Tabs.Count} tabs, " +
                                                                $"not {catalog.Topics.Count}.");
                for (int i = 0; i < catalog.Topics.Count; i++)
                {
                    TMP_Text label = view.Tabs[i].GetComponentInChildren<TMP_Text>(true);
                    Assert(label.text == catalog.Topics[i].TabLabel, $"Tab {i} must read {catalog.Topics[i].TabLabel}.");
                    label.ForceMeshUpdate(true, true);
                    Assert(label.textBounds.size.x <= label.rectTransform.rect.width + 1f,
                        $"The tab label {label.text} is wider than its tab.");
                }
                Assert(view.SelectedIndex == 0 && view.TopicTitle.text == catalog.Topics[0].Title,
                    "The help screen must open on the first topic.");
                // QoL-2: the back button sits under the tab column, so keyboard order runs down the tabs to it.
                for (int i = 0; i < view.Tabs.Count; i++)
                {
                    Navigation tab = view.Tabs[i].navigation;
                    Assert(tab.mode == Navigation.Mode.Explicit &&
                           tab.selectOnUp == (i > 0 ? view.Tabs[i - 1] : null) &&
                           tab.selectOnDown == (i + 1 < view.Tabs.Count ? view.Tabs[i + 1] : view.BackButton),
                        $"Help tab {i} must step up and down the column; the last tab leads down to the back button.");
                }
                Assert(view.BackButton.navigation.mode == Navigation.Mode.Explicit &&
                       view.BackButton.navigation.selectOnUp == view.Tabs[0],
                    "Up from the help back button must return to the shown topic's tab.");
                LayoutRebuilder.ForceRebuildLayoutImmediate(view.TabContent);
                float listHeight = LayoutUtility.GetPreferredHeight(view.TabContent);
                float viewport = ((RectTransform)view.TabContent.parent).rect.height;
                Assert(listHeight <= viewport + 1f,
                    $"Every tab must fit the tab column without scrolling ({listHeight:F0} of {viewport:F0}).");
                // Each description fits its pane at once, so nothing hides below the fold.
                float bodyHeight = ((RectTransform)view.BodyScroll.transform).rect.height;
                for (int i = 0; i < catalog.Topics.Count; i++)
                {
                    view.Select(i);
                    view.BodyText.ForceMeshUpdate(true, true);
                    Assert(view.BodyText.preferredHeight <= bodyHeight,
                        $"{catalog.Topics[i].Id}: the description is taller than its pane " +
                        $"({view.BodyText.preferredHeight:F0} of {bodyHeight:F0}). Shorten it.");
                }
                for (int i = 0; i < catalog.Topics.Count; i++) VerifyPicture(view, catalog.Topics[i], i);
                view.Select(0);

                int power = catalog.Topics.ToList().FindIndex(topic => topic.Id == "help-power");
                view.Tabs[power].onClick.Invoke();
                HelpTopic topic = catalog.Topics[power];
                Assert(view.SelectedIndex == power && view.TopicTitle.text == topic.Title &&
                       view.BodyText.text == topic.DisplayBody,
                    "Clicking a tab must show that topic.");
                Assert(view.BackButton.navigation.selectOnUp == view.Tabs[power],
                    "Up from the help back button must follow the shown topic's tab.");
                Assert(view.Tabs[power].targetGraphic.color == FrontendHelpView.TabActiveColor &&
                       view.Tabs.Where((tab, i) => i != power)
                           .All(tab => tab.targetGraphic.color == FrontendHelpView.TabIdleColor),
                    "Only the shown topic's tab is highlighted.");
                Assert(view.ScreenshotPlaceholder.activeSelf == (topic.Screenshot == null) &&
                       view.Screenshot.enabled == (topic.Screenshot != null),
                    "A topic shows its screenshot, or the placeholder when it has none.");

                home.ReturnHome();
                Assert(!view.gameObject.activeSelf && home.HomePanel.activeSelf && home.CurrentDestination == null,
                    "Leaving 도움말 must return to the home menu.");
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        // A topic's picture keeps its aspect inside the frame, and every callout label sits inside the frame, fits its
        // text and overlaps no other label. A text-only topic hides the frame and gives its description the room.
        private static void VerifyPicture(FrontendHelpView view, HelpTopic topic, int index)
        {
            view.Select(index);
            if (topic.IsTextOnly)
            {
                Assert(!view.ScreenshotFrame.gameObject.activeSelf && view.CalloutViews.Count == 0,
                    $"{topic.Id} is text-only: the screenshot frame must be hidden.");
                Assert(((RectTransform)view.BodyScroll.transform).sizeDelta.y >= Help0Setup.TextOnlyBodySize.y - 1f,
                    $"{topic.Id} is text-only: its description must take the frame's place.");
                return;
            }
            Assert(view.ScreenshotFrame.gameObject.activeSelf &&
                   ((RectTransform)view.BodyScroll.transform).sizeDelta.y <= Help0Setup.BodySize.y + 1f,
                $"{topic.Id}: the screenshot frame must show above the description.");
            if (topic.Screenshot == null)
            {
                Assert(view.CalloutViews.Count == 0, $"{topic.Id}: callouts need a screenshot to point at.");
                return;
            }
            var frame = new Rect(-view.ScreenshotFrame.rect.size / 2f, view.ScreenshotFrame.rect.size);
            RectTransform picture = view.Screenshot.rectTransform;
            Rect pictureRect = Local(picture);
            float aspect = topic.Screenshot.rect.width / topic.Screenshot.rect.height;
            Assert(Mathf.Abs(pictureRect.width / pictureRect.height - aspect) <= aspect * 0.01f,
                $"{topic.Id}: the screenshot must keep its aspect ratio.");
            Assert(Inside(frame, pictureRect, 1f), $"{topic.Id}: the screenshot must fit inside its frame.");
            Assert(view.CalloutViews.Count == topic.Callouts.Count,
                $"{topic.Id} shows {view.CalloutViews.Count} callouts, not {topic.Callouts.Count}.");
            var labels = new List<Rect>();
            for (int i = 0; i < view.CalloutViews.Count; i++)
            {
                HelpCallout note = topic.Callouts[i];
                RectTransform label = (RectTransform)view.CalloutViews[i].Find("Label");
                TMP_Text text = label.GetComponentInChildren<TMP_Text>(true);
                Assert(text.text == note.Label, $"{topic.Id}: a callout must read {note.Label}.");
                Rect rect = Local(label);
                Assert(Inside(frame, rect, 8f), $"{topic.Id}: the callout {note.Label} must sit inside the frame.");
                Assert(Inside(pictureRect, view.CalloutArea(note), 1f),
                    $"{topic.Id}: the callout {note.Label} must mark a part of the screenshot.");
                text.ForceMeshUpdate(true, true);
                Assert(text.textBounds.size.x <= rect.width && text.textBounds.size.y <= rect.height,
                    $"{topic.Id}: the callout {note.Label} must fit its label.");
                Assert(labels.All(other => !other.Overlaps(rect)), $"{topic.Id}: the callout {note.Label} " +
                                                                    "overlaps another label.");
                labels.Add(rect);
            }
        }

        private static Rect Local(RectTransform rect) =>
            new(rect.anchoredPosition - rect.sizeDelta / 2f, rect.sizeDelta);

        private static bool Inside(Rect outer, Rect inner, float margin) =>
            inner.xMin >= outer.xMin + margin - 0.5f && inner.xMax <= outer.xMax - margin + 0.5f &&
            inner.yMin >= outer.yMin + margin - 0.5f && inner.yMax <= outer.yMax - margin + 0.5f;

        private static void VerifyPause()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GamePauseArtifactView pause = MenuUiBuilder.FindSingle<GamePauseArtifactView>(scene);
            Transform panel = pause.transform.Find(InGamePresentationSetup.PausePanelName);
            TMP_Text keys = panel?.Find(Help0Setup.PauseStripName + "/Keys")?.GetComponent<TMP_Text>();
            Assert(keys != null, "The pause window needs the key strip (Help-0).");
            Assert(keys.text == GameControls.StripText(), "The pause key strip is out of date. Run Setup Help-0.");
            foreach (GameControls.Binding binding in GameControls.Bindings)
                Assert(keys.text.Contains(binding.Key), $"The pause key strip must name the {binding.Key} key.");
            keys.ForceMeshUpdate(true, true);
            Assert(keys.textBounds.size.x <= keys.rectTransform.rect.width - 20f && keys.textInfo.lineCount == 1,
                $"The pause key strip must fit one line ({keys.textBounds.size.x:F0} of {keys.rectTransform.rect.width:F0}).");
            var strip = (RectTransform)keys.transform.parent;
            float bottom = strip.anchoredPosition.y - strip.sizeDelta.y / 2f;
            float panelBottom = -InGamePresentationSetup.PausePanelSize.y / 2f;
            Assert(strip.anchoredPosition.y + strip.sizeDelta.y / 2f < panelBottom && bottom > -540f,
                "The key strip must sit below the pause window, inside the screen.");
            // The skill slots at the bottom right start at x = 510 on the 1920 x 1080 frame.
            Assert(strip.anchoredPosition.x + strip.sizeDelta.x / 2f <= 500f,
                "The key strip must stay clear of the skill slots at the bottom right.");
        }

        // Review images in output/menu-review (graphics needed): the 권능 topic and the pause window with the key strip.
        [MenuItem("Trickal Fan Game/Help/Capture Help-0 Help Screen")]
        public static void Capture()
        {
            MenuScreenCapture.Capture("help-power", frame => Prepare(frame, "help-power"));
            MenuScreenCapture.Capture("help-controls", frame => Prepare(frame, "help-controls"));
            foreach (string topic in new[] { "help-attack", "help-artifact", "help-health", "help-skills", "help-resources",
                         "help-obstacles", "help-bomb", "help-rooms" })
                MenuScreenCapture.Capture(topic, frame => Prepare(frame, topic));
            InGamePresentationVerification.CaptureMenu();
        }

        private static void Prepare(RectTransform frame, string topicId)
        {
            MenuScreenCapture.ShowOnly(frame, "HomeScreen");
            FrontendHomeView home = frame.GetComponentInChildren<FrontendHomeView>(true);
            home.HomePanel.SetActive(false);
            home.DestinationPanel.SetActive(false);
            home.SettingsPanel.SetActive(false);
            home.CharacterSelectionPanel.SetActive(false);
            home.SkillUpgradePanel.SetActive(false);
            FrontendHelpView view = home.HelpView;
            view.gameObject.SetActive(true);
            FrontendHomeView.AddArtwork(view.transform, FrontendHomeView.LibraryArtworkKey);
            view.Refresh();
            int index = view.Catalog.Topics.ToList().FindIndex(topic => topic.Id == topicId);
            view.Select(index);
        }

        private static int CountTransforms(string scenePath)
        {
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            return scene.GetRootGameObjects().Sum(root => root.GetComponentsInChildren<Transform>(true).Length);
        }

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
