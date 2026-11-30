using System;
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
    // Menu-5 (docs/26 §3.5): the credits screen uses the menu parts, headings get the ribbon row, BGM rows show the
    // music icon and sound rows the starburst. Credit text and licences are covered by CreditsScreenVerification.
    public static class Menu5CreditsVerification
    {
        [MenuItem("Trickal Fan Game/Menu/Verify Menu-5 Credits")]
        public static void Verify()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendCreditsView view = MenuUiBuilder.FindSingle<FrontendCreditsView>(scene);
            Assert(UsesSprite(view.GetComponent<Image>(), MenuArtSetup.Background), "Credits need the library background.");
            Assert(UsesSprite(view.transform.Find("CreditsBoard")?.GetComponent<Image>(), MenuArtSetup.PanelMain), "Missing credits board.");
            Assert(view.transform.Find("TitlePlaque").GetSiblingIndex() < view.transform.Find("CreditsTitle").GetSiblingIndex(),
                "Title plaque must draw behind the title.");
            Assert(view.SectionRowTemplate != null && !view.SectionRowTemplate.activeSelf, "Missing hidden section row template.");
            Assert(UsesSprite(view.EntryTemplate.GetComponent<Image>(), MenuArtSetup.PanelMain), "Credit rows must use the card art.");
            Assert(UsesSprite(view.BackButton.GetComponent<Image>(), MenuArtSetup.ButtonSecondary) &&
                   ((RectTransform)view.BackButton.transform).anchoredPosition == MenuUiBuilder.BackPosition &&
                   ((RectTransform)view.BackButton.transform).sizeDelta == MenuUiBuilder.BackSize,
                "Back must be the shared back button in the shared spot.");
            Assert(view.transform.Find("ErpinSticker") == null, "The credits screen must not show the Erpin sticker.");

            GameObject clone = Object.Instantiate(view.gameObject);
            try
            {
                clone.SetActive(true);
                FrontendCreditsView copy = clone.GetComponent<FrontendCreditsView>();
                copy.Build(CreditsScreenSetup.LoadSections());
                GameObject[] headings = copy.Rows.Where(row => row.name == "Credits Section").ToArray();
                Assert(headings.Length > 0 && headings.All(row => row.transform.Find("Ribbon") != null),
                    "Section headings must use the ribbon row.");
                foreach (FrontendCreditsEntryView entry in copy.Entries)
                {
                    Image icon = entry.transform.Find("KindIcon").GetComponent<Image>();
                    bool music = entry.Entry.usage != null && entry.Entry.usage.Contains("BGM", StringComparison.OrdinalIgnoreCase);
                    Assert(UsesSprite(icon, music ? MenuArtSetup.IconMusic : MenuArtSetup.IconStarburst),
                        "Wrong credit row icon for " + entry.Entry.title);
                    // Every credit line must show in full, not only the CC BY ones Credits-0 checks. A long title
                    // shrinks, then wraps to two lines, and must still fit its box above the licence line.
                    TMP_Text title = entry.PrimaryText;
                    RectTransform titleBox = title.rectTransform;
                    bool wraps = title.textWrappingMode != TextWrappingModes.NoWrap;
                    Vector2 titleSize = wraps
                        ? title.GetPreferredValues(title.text, titleBox.sizeDelta.x, 0f)
                        : title.GetPreferredValues(title.text);
                    Assert(titleSize.x <= titleBox.sizeDelta.x + 0.5f && titleSize.y <= titleBox.sizeDelta.y + 0.5f &&
                           title.fontSize >= FrontendCreditsEntryView.TwoLineSize,
                        $"{entry.Entry.title}: title needs {titleSize.x:0}x{titleSize.y:0} at {title.fontSize:0}pt, " +
                        $"more than its box ({titleBox.sizeDelta.x:0}x{titleBox.sizeDelta.y:0}).");
                    RectTransform licenceBox = entry.LicenseText.rectTransform;
                    float titleBottom = titleBox.anchoredPosition.y - titleBox.sizeDelta.y * 0.5f;
                    var rowBox = (RectTransform)entry.transform;
                    float rowTop = rowBox.sizeDelta.y * 0.5f;
                    float rowBottom = -rowTop + FrontendCreditsEntryView.RowBottomMargin;
                    Assert(rowBox.sizeDelta.y >= Menu5CreditsSetup.EntryHeight &&
                           Mathf.Approximately(rowBox.GetComponent<LayoutElement>().preferredHeight, rowBox.sizeDelta.y),
                        $"{entry.Entry.title}: row height and its layout height must match and never drop below the base.");
                    Assert(titleBottom + titleBox.sizeDelta.y <= rowTop + 0.5f &&
                           titleBottom >= licenceBox.anchoredPosition.y + licenceBox.sizeDelta.y * 0.5f,
                        $"{entry.Entry.title}: title box must stay inside its row and above the licence line.");
                    // The usage pill keeps its width and grows downward to fit its wrapped text; the licence narrows
                    // beside it once they share height, and the row grows so both stay inside.
                    TMP_Text usage = entry.UsageText;
                    RectTransform pillBox = entry.UsagePill;
                    Assert(pillBox != null, "Credit rows need their usage pill wired to the entry view.");
                    RectTransform usageBox = usage.rectTransform;
                    Vector2 usageNeed = usage.GetPreferredValues(usage.text, usageBox.sizeDelta.x, 0f);
                    float pillTop = pillBox.anchoredPosition.y + pillBox.sizeDelta.y * 0.5f;
                    float pillBottom = pillTop - pillBox.sizeDelta.y;
                    Assert(!usage.enableAutoSizing && usageNeed.x <= usageBox.sizeDelta.x + 0.5f &&
                           usageNeed.y <= usageBox.sizeDelta.y + 0.5f &&
                           usageBox.sizeDelta.x <= pillBox.sizeDelta.x && usageBox.sizeDelta.y <= pillBox.sizeDelta.y &&
                           Mathf.Approximately(pillBox.sizeDelta.x, FrontendCreditsEntryView.UsagePillWidth),
                        $"{entry.Entry.title}: usage \"{usage.text}\" needs {usageNeed.x:0}x{usageNeed.y:0}, more than its pill.");
                    Assert(Mathf.Abs(rowTop - pillTop - (Menu5CreditsSetup.EntryHeight * 0.5f - FrontendCreditsEntryView.UsagePillTop)) < 0.5f &&
                           pillBottom >= rowBottom - 0.5f,
                        $"{entry.Entry.title}: usage pill must keep its top edge and end inside its row.");
                    float pillLeft = FrontendCreditsEntryView.RowWidth - FrontendCreditsEntryView.UsagePillRightInset -
                                     pillBox.sizeDelta.x;
                    Assert(titleBox.anchoredPosition.x + titleBox.sizeDelta.x <= pillLeft + 0.5f,
                        $"{entry.Entry.title}: title box runs into the usage pill.");
                    float licenceTop = licenceBox.anchoredPosition.y + licenceBox.sizeDelta.y * 0.5f;
                    Assert(licenceTop - licenceBox.sizeDelta.y >= rowBottom - 0.5f &&
                           (pillBottom >= licenceTop - 0.5f ||
                            licenceBox.anchoredPosition.x + licenceBox.sizeDelta.x <= pillLeft + 0.5f),
                        $"{entry.Entry.title}: licence must end inside its row and left of a pill that reaches it.");
                    Vector2 box = entry.LicenseText.rectTransform.sizeDelta;
                    float licenceHeight = entry.LicenseText.GetPreferredValues(entry.LicenseText.text, box.x, 0f).y;
                    Assert(licenceHeight <= box.y + 0.5f,
                        $"{entry.Entry.title}: licence needs {licenceHeight:0}px, more than its box ({box.y:0}px).");
                }
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
            Debug.Log("Menu-5 credits verification passed.");
        }

        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            Menu5CreditsSetup.Setup();
            CreditsScreenVerification.SetupAndVerifyBatch(); // Credits-0 twice, no duplicates, data still on screen
            Verify();
            Capture();
        });

        public static void VerifyBatch() => Batch(() =>
        {
            Verify();
            Capture();
        });

        public static void CaptureBatch() => Batch(Capture);

        [MenuItem("Trickal Fan Game/Menu/Capture Menu-5 Credits")]
        public static void Capture()
        {
            MenuScreenCapture.Capture("menu5-credits", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, CreditsScreenSetup.PanelName);
                FrontendCreditsView view = frame.GetComponentInChildren<FrontendCreditsView>(true);
                view.gameObject.SetActive(true);
                view.Build(CreditsScreenSetup.LoadSections());
            });
            // Second shot scrolled to the longest usage text, so its downward-grown pill shows on screen.
            MenuScreenCapture.Capture("menu5-credits-long-usage", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, CreditsScreenSetup.PanelName);
                FrontendCreditsView view = frame.GetComponentInChildren<FrontendCreditsView>(true);
                view.gameObject.SetActive(true);
                view.Build(CreditsScreenSetup.LoadSections());
                FrontendCreditsEntryView longest = view.Entries
                    .OrderByDescending(entry => entry.UsagePill.sizeDelta.y).First();
                LayoutRebuilder.ForceRebuildLayoutImmediate(view.Content);
                var row = (RectTransform)longest.transform;
                view.Content.anchoredPosition = new Vector2(view.Content.anchoredPosition.x,
                    Mathf.Max(0f, -row.anchoredPosition.y - row.sizeDelta.y * 0.5f - 120f));
            });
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

        private static bool UsesSprite(Image image, string name) =>
            image != null && image.sprite != null && image.sprite.name == name;

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
