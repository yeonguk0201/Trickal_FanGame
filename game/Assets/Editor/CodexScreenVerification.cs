using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Meta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Codex-0 (docs/39). Core invariants, each failing loudly:
    // - every playable artifact, one-use spell, 짱셈스펠 and 권능 is in the codex once, with artwork;
    // - unfound items never show their name, rarity or description; found ones do;
    // - every artifact stack rule has a readable stack line (no rule effect without a name);
    // - the 도감 button sits on the home menu after 스킬 강화 and opens the codex in place of the menu;
    // - the back button is the shared bottom-left one, and keyboard order runs tabs → grid → back (QoL-2).
    public static class CodexScreenVerification
    {
        private const string ArtworkFolder = "Assets/Resources/UserArtwork/";

        [MenuItem("Trickal Fan Game/Codex/Verify Codex Screen")]
        public static void Verify()
        {
            // Open the scene first: a single-mode open unloads item assets loaded before it.
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            List<ItemDefinition> expected = CodexScreenSetup.CollectItems();
            VerifyCatalog(expected);
            VerifyStackSummary(expected);
            FrontendHomeView home = MenuUiBuilder.FindSingle<FrontendHomeView>(scene);
            VerifyScene(home, expected);
            VerifyBuiltScreen(home, expected);
            Debug.Log($"Codex-0 verification passed: {expected.Count} items, stack lines for every artifact, " +
                      "found/unfound looks, tabs, the 짱셈스펠 divider and the home route.");
        }

        [MenuItem("Trickal Fan Game/Codex/Setup and Verify Codex Screen")]
        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            string guid = AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath);
            CodexScreenSetup.Setup();
            int transforms = CountTransforms();
            CodexScreenSetup.Setup();
            Assert(transforms == CountTransforms(), "Repeated Codex-0 setup duplicated scene objects.");
            Assert(guid == AssetDatabase.AssetPathToGUID(Week13FrontendSetup.ScenePath),
                "Codex-0 setup changed the FrontendScene GUID.");
            Verify();
            Capture();
        });

        public static void VerifyBatch() => Batch(Verify);

        // Codex-0 adds a home button (moving 설정·나가기·크레딧 down), a panel under the home screen and a
        // discovery record in PlayerInventory, so the Frontend screens, credits and artifact stacking are re-checked.
        public static void VerifyWithRegressionsBatch() => Batch(() =>
        {
            Verify();
            Menu2HomeVerification.Verify();
            EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            Week13FrontendVerification.Verify();
            CreditsScreenVerification.Verify();
            Stack0ArtifactStackVerification.Verify();
            Capture();
        });

        private static void VerifyCatalog(List<ItemDefinition> expected)
        {
            foreach (ItemKind kind in new[] { ItemKind.Artifact, ItemKind.SingleUseSpell, ItemKind.JjangsemSpell, ItemKind.Active })
                Assert(expected.Any(item => item.Kind == kind), $"The codex has no {kind} items.");
            foreach (ItemDefinition item in expected)
                Assert(AssetDatabase.LoadAssetAtPath<Texture2D>(ArtworkFolder + item.ItemId + ".png") != null,
                    $"{item.ItemId} has no artwork in {ArtworkFolder}; its codex slot would be empty.");
        }

        private static void VerifyStackSummary(List<ItemDefinition> expected)
        {
            foreach (ItemDefinition item in expected.Where(item => item.Kind == ItemKind.Artifact))
            {
                // Acquire effects act on every pickup whatever their rule says; the summary gives them one shared line.
                foreach (ItemEffectStackRule rule in item.StackRules.Where(rule => !ItemEffectStackRule.IsAcquireEffect(rule.EffectType)))
                    Assert(CodexStackSummary.HasName(rule.EffectType),
                        $"{item.ItemId}: the stack rule for {rule.EffectType} has no codex name in CodexStackSummary.");
                List<string> lines = CodexStackSummary.Lines(item);
                Assert(lines.Count > 0, $"{item.ItemId} has no stack lines.");
                Assert(lines.All(line => !string.IsNullOrWhiteSpace(line) && !line.Contains("효과 +") &&
                                         !line.Contains("보조 효과") && !line.Contains("횟수")),
                    $"{item.ItemId} has a stack line with a placeholder name: {string.Join(" / ", lines)}");
            }

            // Lines confirmed in the concept (docs/ui-mockups/codex-v1).
            ExpectLine(expected, "item-08", "2~6스택은 스택마다 필요 처치 수 -1");
            ExpectLine(expected, "item-08", "효과 최대 6스택");
            ExpectLine(expected, "artifact-emergency-protection-belt", "3·5·7스택에 방어막 +반 칸");
            ExpectLine(expected, "artifact-30kg-kettlebell", "이동속도 감소는 곱으로 쌓임");
            ExpectLine(expected, "artifact-golden-crown", "모든 효과가 스택마다 그대로 더해짐");
            ExpectLine(expected, "artifact-clear-weather-card", "스택당 번개 피해 +20%p");
        }

        private static void ExpectLine(List<ItemDefinition> items, string itemId, string line)
        {
            ItemDefinition item = items.FirstOrDefault(candidate => candidate.ItemId == itemId);
            Assert(item != null, $"{itemId} is missing from the codex.");
            List<string> lines = CodexStackSummary.Lines(item);
            Assert(lines.Contains(line), $"{itemId}: expected the stack line \"{line}\", got {string.Join(" / ", lines)}.");
        }

        private static void VerifyScene(FrontendHomeView home, List<ItemDefinition> expected)
        {
            FrontendCodexView view = home.CodexView;
            Assert(home.CodexButton is FrontendStartButton, "Home requires the 도감 button (Codex-0).");
            Assert(view != null && view.transform.parent == home.transform, "The codex panel must sit under the home screen.");
            Assert(!view.gameObject.activeSelf, "The codex panel must start hidden.");
            Assert(home.CodexButton.onClick.GetPersistentEventCount() == 0,
                "The 도감 button must be wired at runtime, not as a persistent Scene call.");
            Assert(home.CodexButton.GetComponentInChildren<TMP_Text>(true)?.text == CodexScreenSetup.ButtonLabel,
                "The home button must read 도감.");

            Button[] menu = Menu2HomeSetup.HomeMenuButtons(home);
            // Help-0 may add 도움말 right after 도감; the button below 도감 is whichever comes next.
            Assert(menu.Length >= 5 && menu[2] == home.CodexButton, "도감 must be the third home button, after 스킬 강화.");
            Button below = menu[3];
            Assert(home.SkillUpgradeButton.navigation.selectOnDown == home.CodexButton &&
                   home.CodexButton.navigation.selectOnUp == home.SkillUpgradeButton &&
                   home.CodexButton.navigation.selectOnDown == below &&
                   below.navigation.selectOnUp == home.CodexButton,
                "Keyboard navigation must pass through 도감 between 스킬 강화 and the next button.");

            string[] wanted = expected.Select(item => item.ItemId).OrderBy(id => id, StringComparer.Ordinal).ToArray();
            string[] actual = view.Items.Where(item => item != null).Select(item => item.ItemId)
                .OrderBy(id => id, StringComparer.Ordinal).ToArray();
            Assert(actual.Length == view.Items.Count, "The codex item list has empty entries.");
            Assert(actual.SequenceEqual(wanted),
                "The codex item list is out of date. Missing: " + string.Join(", ", wanted.Except(actual)) +
                "; extra: " + string.Join(", ", actual.Except(wanted)) + ". Run Setup Codex Screen.");

            Assert(view.BackButton != null && view.TabButtons.Count == CodexScreenSetup.TabCount &&
                   view.TabButtons.All(tab => tab != null) &&
                   view.TabLabelTexts.Count == CodexScreenSetup.TabCount && view.GridScroll != null && view.GridContent != null &&
                   view.SlotTemplate != null && view.DetailArt != null && view.DetailName != null &&
                   view.DescriptionScroll != null && view.DescriptionText != null && view.StackText != null &&
                   view.StackDivider != null, "Missing codex references.");
            Assert(view.GridScroll.vertical && !view.GridScroll.horizontal && view.DescriptionScroll.vertical &&
                   !view.DescriptionScroll.horizontal, "The grid and the description must scroll vertically.");
            Assert(view.GridScroll.viewport.GetComponent<RectMask2D>() != null &&
                   view.DescriptionScroll.viewport.GetComponent<RectMask2D>() != null,
                "The grid and the description must clip to their panes.");
            Assert(view.DetailName.enableAutoSizing && view.DetailName.textWrappingMode == TextWrappingModes.NoWrap,
                "A long item name must shrink to one line, not overflow.");
            Assert(view.DescriptionText.textWrappingMode == TextWrappingModes.Normal &&
                   view.StackText.textWrappingMode == TextWrappingModes.Normal, "The description must wrap.");
            Assert(view.SlotTemplate.Button != null && view.DetailArt.Button == null,
                "Grid slots are buttons; the detail picture is not.");
            VerifyBackButton(view.BackButton, "도감", view.transform.Find("CodexGridPanel") as RectTransform,
                (RectTransform)view.GridScroll.transform);
        }

        // QoL-2 (docs/42): the 도감 and 도움말 back buttons are the shared bottom-left "뒤로" button of character select,
        // settings and credits (MenuUiBuilder.StyleBackButton), clear of the panes above it, with explicit navigation.
        internal static void VerifyBackButton(Button back, string screen, params RectTransform[] panesAbove)
        {
            Assert(back is FrontendStartButton, $"The {screen} back button must be the shared menu button (QoL-2).");
            var rect = (RectTransform)back.transform;
            Assert(rect.anchoredPosition == MenuUiBuilder.BackPosition && rect.sizeDelta == MenuUiBuilder.BackSize,
                $"The {screen} back button must sit at the shared bottom-left spot {MenuUiBuilder.BackPosition} " +
                $"with size {MenuUiBuilder.BackSize} (now {rect.anchoredPosition}, {rect.sizeDelta}).");
            Image image = back.GetComponent<Image>();
            Assert(image != null && image.sprite == MenuArtSetup.Load(MenuArtSetup.ButtonSecondary) &&
                   back.targetGraphic == image,
                $"The {screen} back button must use the cream secondary button art like the other screens.");
            Assert(rect.Find("ArrowIcon") != null && rect.Find("Edge") == null &&
                   rect.Find("Label")?.GetComponent<TMP_Text>()?.text == CreditsScreenSetup.BackLabel,
                $"The {screen} back button must read {CreditsScreenSetup.BackLabel} after a left arrow, without the old glass edge.");
            Assert(back.GetComponent<MenuPopEffect>() != null && back.GetComponents<Selectable>().Length == 1,
                $"The {screen} back button must be one selectable with the menu pop effect.");
            Assert(back.navigation.mode == Navigation.Mode.Explicit,
                $"The {screen} back button needs explicit navigation, linked at runtime to the selection above it.");
            float backTop = rect.anchoredPosition.y + rect.sizeDelta.y / 2f;
            float backLeft = rect.anchoredPosition.x - rect.sizeDelta.x / 2f;
            float backRight = rect.anchoredPosition.x + rect.sizeDelta.x / 2f;
            foreach (RectTransform pane in panesAbove)
            {
                Assert(pane != null, $"The {screen} screen lost a pane the back-button check needs.");
                float paneLeft = pane.anchoredPosition.x - pane.sizeDelta.x / 2f;
                float paneRight = pane.anchoredPosition.x + pane.sizeDelta.x / 2f;
                if (paneRight <= backLeft || paneLeft >= backRight) continue;
                float paneBottom = pane.anchoredPosition.y - pane.sizeDelta.y / 2f;
                Assert(paneBottom >= backTop + CodexScreenSetup.BackClearance - 0.5f,
                    $"{pane.name} must end {CodexScreenSetup.BackClearance} px above the {screen} back button " +
                    $"(bottom {paneBottom}, button top {backTop}).");
            }
        }

        // QoL-2: tabs → grid rows → back button, in screen order.
        internal static void VerifyNavigation(FrontendCodexView view)
        {
            List<List<Button>> rows = view.GridRows();
            Assert(rows.Count > 0 && rows.All(row => row.Count > 0), $"The {view.CurrentTab} tab has no grid rows.");
            for (int i = 0; i < view.TabButtons.Count; i++)
            {
                Navigation tab = view.TabButtons[i].navigation;
                Assert(tab.mode == Navigation.Mode.Explicit && tab.selectOnDown == rows[0][0] &&
                       tab.selectOnLeft == (i > 0 ? view.TabButtons[i - 1] : null) &&
                       tab.selectOnRight == (i + 1 < view.TabButtons.Count ? view.TabButtons[i + 1] : null),
                    $"Codex tab {i} must step left/right along the tabs and down into the first slot.");
            }
            for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Count; c++)
            {
                Navigation slot = rows[r][c].navigation;
                Selectable up = r > 0 ? rows[r - 1][Mathf.Min(c, rows[r - 1].Count - 1)] : view.CurrentTabButton;
                Selectable down = r + 1 < rows.Count ? rows[r + 1][Mathf.Min(c, rows[r + 1].Count - 1)] : view.BackButton;
                Assert(slot.mode == Navigation.Mode.Explicit && slot.selectOnUp == up && slot.selectOnDown == down &&
                       slot.selectOnLeft == (c > 0 ? rows[r][c - 1] : null) &&
                       slot.selectOnRight == (c + 1 < rows[r].Count ? rows[r][c + 1] : null),
                    $"Codex slot row {r} column {c} ({view.CurrentTab}) must move by row and column; the top row " +
                    "leads up to the open tab and the bottom row down to the back button.");
            }
            CodexItemSlotView selected = view.SelectedSlot;
            Assert(view.BackButton.navigation.mode == Navigation.Mode.Explicit &&
                   view.BackButton.navigation.selectOnUp == (selected != null ? selected.Button : view.CurrentTabButton),
                "Up from the codex back button must return to the selected item.");
        }

        // Builds every tab in a copy of the home screen with a chosen record, then checks what the player would see.
        private static void VerifyBuiltScreen(FrontendHomeView source, List<ItemDefinition> expected)
        {
            GameObject clone = Object.Instantiate(source.gameObject, source.transform.parent);
            try
            {
                // Active, so TMP lays out text (the saved home screen starts hidden behind the title).
                clone.SetActive(true);
                FrontendHomeView home = clone.GetComponent<FrontendHomeView>();
                FrontendCodexView view = home.CodexView;
                Assert(view != null && view.transform.IsChildOf(clone.transform), "The codex copy lost its reference.");

                home.HomePanel.SetActive(true);
                home.RequestCodex();
                Assert(view.gameObject.activeSelf && !home.HomePanel.activeSelf &&
                       home.CurrentDestination == FrontendDestination.Codex,
                    "Opening the codex must replace the home menu.");

                ItemDefinition belt = expected.Single(item => item.ItemId == "artifact-emergency-protection-belt");
                ItemDefinition longName = expected.OrderByDescending(item => item.DisplayName.Length).First();
                ItemDefinition foundSpell = expected.First(item => item.Kind == ItemKind.SingleUseSpell);
                ItemDefinition unfoundArtifact = expected.First(item => item.Kind == ItemKind.Artifact &&
                                                                         item != belt && item != longName);
                string[] found = { belt.ItemId, longName.ItemId, foundSpell.ItemId };
                using (ItemDiscoveryLog.OverrideForVerification(found))
                {
                    view.ShowTab(CodexTab.Artifact);
                    int artifacts = expected.Count(item => item.Kind == ItemKind.Artifact);
                    Assert(view.Slots.Count == artifacts, $"The artifact tab shows {view.Slots.Count} slots, not {artifacts}.");
                    Assert(view.BuiltRows.Count == 1, "The artifact tab must be one grid without dividers.");
                    Assert(view.TabLabelTexts[0].text.Contains($"{found.Count(id => expected.Any(i => i.ItemId == id && i.Kind == ItemKind.Artifact))} / {artifacts}"),
                        "The artifact tab must count found / all.");
                    List<ItemRarity> order = view.Slots.Select(slot => slot.Definition.Rarity).ToList();
                    Assert(order.SequenceEqual(order.OrderByDescending(r => r)), "Slots must list higher rarities first.");

                    CodexItemSlotView beltSlot = view.Slots.Single(slot => slot.Definition == belt);
                    Color rarity = UserArtwork.FrameColor(belt.Rarity);
                    Assert(beltSlot.Background.color == new Color(rarity.r, rarity.g, rarity.b, CodexItemSlotView.RarityAlpha),
                        "A found artifact sits on its rarity color.");
                    CodexItemSlotView hidden = view.Slots.Single(slot => slot.Definition == unfoundArtifact);
                    Assert(hidden.Background.color == CodexItemSlotView.GlassColor &&
                           hidden.Art.color == CodexItemSlotView.SilhouetteColor && hidden.Art.sprite != null &&
                           // Image.material falls back to the default UI material: no rarity outline shader.
                           hidden.Art.material == hidden.Art.defaultMaterial,
                        "An unfound artifact is a dark silhouette on grey glass, without its rarity color " +
                        $"(background {hidden.Background.color}, art {hidden.Art.color}, sprite {hidden.Art.sprite}, " +
                        $"material {hidden.Art.material?.name}).");

                    view.Select(belt);
                    VerifyNavigation(view);
                    Assert(view.BackButton.navigation.selectOnUp == beltSlot.Button,
                        "Up from the codex back button must return to the selected slot.");
                    Assert(beltSlot.SelectedRing.activeSelf && beltSlot.Glow.activeSelf &&
                           beltSlot.SelectedRing.GetComponent<Image>().color == rarity,
                        "The selected slot gets a ring and glow in its rarity color.");
                    Assert(view.Slots.Count(slot => slot.SelectedRing.activeSelf) == 1, "Only one slot is selected.");
                    Assert(view.DetailName.text == belt.DisplayName &&
                           view.RarityLabel.text == ItemRewardCardView.RewardRarityLabel(belt.Rarity) &&
                           view.DescriptionText.text == ArtifactEffectDescription.Build(belt),
                        "A found artifact shows its name, rarity and description.");
                    Assert(view.StackDivider.activeSelf && view.StackText.gameObject.activeSelf &&
                           view.StackText.text.Contains("3·5·7스택에 방어막 +반 칸"),
                        "A found artifact lists its stack changes under the divider.");

                    view.Select(unfoundArtifact);
                    Assert(view.DetailName.text == FrontendCodexView.UnknownName &&
                           view.RarityLabel.text == FrontendCodexView.UnknownRarity &&
                           !view.DescriptionText.text.Contains(unfoundArtifact.DisplayName) &&
                           !view.StackDivider.activeSelf && !view.StackText.gameObject.activeSelf,
                        "An unfound artifact must hide its name, rarity, description and stacks.");

                    view.Select(longName);
                    // The copy of the home screen may be inactive (the title shows first), so ignore the active state.
                    view.DetailName.ForceMeshUpdate(true, true);
                    Assert(view.DetailName.textBounds.size.x <= view.DetailName.rectTransform.rect.width + 1f &&
                           view.DetailName.textInfo.lineCount == 1,
                        $"The longest name \"{longName.DisplayName}\" must fit one line of the name box " +
                        $"(width {view.DetailName.textBounds.size.x:F0} of {view.DetailName.rectTransform.rect.width:F0}, " +
                        $"{view.DetailName.textInfo.lineCount} lines, size {view.DetailName.fontSize:F0}).");

                    view.ShowTab(CodexTab.Spell);
                    int spells = expected.Count(item => item.Kind == ItemKind.SingleUseSpell);
                    int jjangsem = expected.Count(item => item.Kind == ItemKind.JjangsemSpell);
                    Assert(view.Slots.Count == spells + jjangsem, "The spell tab must show spells and 짱셈스펠.");
                    Assert(view.BuiltRows.Count == 3 &&
                           view.BuiltRows[1].GetComponentInChildren<TMP_Text>(true).text == FrontendCodexView.JjangsemDividerLabel,
                        "The spell tab puts 짱셈스펠 below a divider.");
                    Assert(view.BuiltRows[2].GetComponentsInChildren<CodexItemSlotView>(true)
                            .All(slot => slot.Definition.Kind == ItemKind.JjangsemSpell),
                        "Only 짱셈스펠 belong below the divider.");
                    VerifyNavigation(view);
                    int columns = CodexScreenSetup.GridColumns;
                    int spellRows = (spells + columns - 1) / columns;
                    List<List<Button>> rows = view.GridRows();
                    Assert(rows.Count == spellRows + (jjangsem + columns - 1) / columns &&
                           rows[spellRows][0].GetComponent<CodexItemSlotView>().Definition.Kind == ItemKind.JjangsemSpell,
                        "Keyboard rows must follow the sections: spells, then 짱셈스펠 from a new row.");
                    CodexItemSlotView spellSlot = view.Slots.Single(slot => slot.Definition == foundSpell);
                    Assert(spellSlot.Rim.color == UserArtwork.FrameColor(foundSpell.Rarity) && !spellSlot.Question.gameObject.activeSelf,
                        "A found spell card has a rarity frame.");
                    CodexItemSlotView unknownCard = view.Slots.First(slot => !slot.Discovered);
                    Assert(unknownCard.Question.gameObject.activeSelf && unknownCard.Art.color == CodexItemSlotView.UnknownCardColor,
                        "An unfound card is dimmed with a question mark.");

                    view.ShowTab(CodexTab.Power);
                    int powers = expected.Count(item => item.Kind == ItemKind.Active);
                    Assert(view.Slots.Count == powers && view.Slots.All(slot => slot.Definition.Kind == ItemKind.Active),
                        "The 권능 tab must show every 권능.");
                    VerifyNavigation(view);
                }

                home.ReturnHome();
                Assert(!view.gameObject.activeSelf && home.HomePanel.activeSelf && home.CurrentDestination == null,
                    "Leaving the codex must return to the home menu.");
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }
        }

        // Review images in output/menu-review (graphics needed): the artifact tab with the long-name artifact
        // selected, and the spell tab with an unfound 짱셈스펠 selected. Half the items count as found.
        [MenuItem("Trickal Fan Game/Codex/Capture Codex Screen")]
        public static void Capture()
        {
            List<ItemDefinition> items = CodexScreenSetup.CollectItems();
            string[] found = items.Where((item, index) => index % 2 == 0 || item.ItemId == "item-11" ||
                                                           item.ItemId == "artifact-emergency-protection-belt")
                .Select(item => item.ItemId).ToArray();
            using (ItemDiscoveryLog.OverrideForVerification(found))
            {
                MenuScreenCapture.Capture("codex-artifacts", frame => Prepare(frame, CodexTab.Artifact,
                    "artifact-emergency-protection-belt"));
                MenuScreenCapture.Capture("codex-spells", frame => Prepare(frame, CodexTab.Spell,
                    items.Where(item => item.Kind == ItemKind.JjangsemSpell).Select(item => item.ItemId)
                        .FirstOrDefault(id => !found.Contains(id)) ?? "jjangsem-melune-card"));
                MenuScreenCapture.Capture("codex-powers", frame => Prepare(frame, CodexTab.Power, "active-poppin-star"));
            }
        }

        private static void Prepare(RectTransform frame, CodexTab tab, string itemId)
        {
            MenuScreenCapture.ShowOnly(frame, "HomeScreen");
            FrontendHomeView home = frame.GetComponentInChildren<FrontendHomeView>(true);
            home.HomePanel.SetActive(false);
            home.DestinationPanel.SetActive(false);
            home.SettingsPanel.SetActive(false);
            home.CharacterSelectionPanel.SetActive(false);
            home.SkillUpgradePanel.SetActive(false);
            FrontendCodexView view = home.CodexView;
            view.gameObject.SetActive(true);
            FrontendHomeView.AddArtwork(view.transform, FrontendHomeView.LibraryArtworkKey);
            view.ShowTab(tab);
            view.Select(view.Items.FirstOrDefault(item => item.ItemId == itemId));
        }

        private static int CountTransforms()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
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
