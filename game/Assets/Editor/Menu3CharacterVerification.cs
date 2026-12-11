using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Character;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Menu-3 (docs/26 §3.5): character select and skill upgrade use the menu parts, the roster fills its grid with
    // "준비중" slots, selection shows a ring and a "선택됨" badge, and the info panel follows the selection.
    // Selection flow and upgrade requests are covered by Week13Frontend/Flow-4/Flow-5/SkillUpgrade verifiers.
    public static class Menu3CharacterVerification
    {
        [MenuItem("Trickal Fan Game/Menu/Verify Menu-3 Character Select and Skill Upgrade")]
        public static void Verify()
        {
            CharacterDefinition erpin = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(Menu3CharacterSetup.ErpinPath);
            Assert(erpin != null && !string.IsNullOrWhiteSpace(erpin.Epithet) && erpin.SlotPortrait != null &&
                   erpin.BasicSkillIcon != null && !string.IsNullOrWhiteSpace(erpin.BasicSkillDescription) &&
                   erpin.HealthRating is > 0 and <= CharacterDefinition.MaxRating &&
                   erpin.LowGradeSkillIcon != null && erpin.HighGradeSkillIcon != null &&
                   !string.IsNullOrWhiteSpace(erpin.LowGradeSkillDescription) &&
                   !string.IsNullOrWhiteSpace(erpin.HighGradeSkillDescription),
                "erpin needs its menu presentation data (epithet, slot portrait, ratings, skill icons and descriptions).");

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendHomeView home = MenuUiBuilder.FindSingle<FrontendHomeView>(scene);
            FrontendCharacterSelectionView selection = home.CharacterSelectionView;
            var root = selection.transform;
            Assert(UsesSprite(root.GetComponent<Image>(), MenuArtSetup.Background), "Character select needs the library background.");
            Assert(UsesSprite(root.Find("RosterPanel")?.GetComponent<Image>(), MenuArtSetup.PanelRoster), "Missing roster panel.");
            Assert(UsesSprite(selection.DetailsView.GetComponent<Image>(), MenuArtSetup.PanelDetails), "Missing info panel.");
            Assert(selection.CardContainer.GetComponent<GridLayoutGroup>() != null &&
                   selection.CardContainer.GetComponent<HorizontalLayoutGroup>() == null,
                "Roster slots must sit in a grid.");
            Assert(selection.ComingSoonTemplate.GetComponent<Selectable>() == null &&
                   selection.ComingSoonTemplate.GetComponentsInChildren<TMP_Text>(true).Any(text => text.text == "준비중") &&
                   selection.ComingSoonTemplate.GetComponentsInChildren<Image>(true)
                       .All(image => image.sprite == null || image.sprite.name != MenuArtSetup.IconLock),
                "Coming-soon slots must say 준비중, use no lock and not be clickable.");
            Transform rosterRibbon = root.Find("RosterRibbon");
            Assert(rosterRibbon.Find("Heading").GetComponent<TMP_Text>().text == "캐릭터" &&
                   rosterRibbon.Find("Crown") == null && rosterRibbon.Find("Clover") == null,
                "The roster heading reads 캐릭터 without the crown and clover.");
            Transform characterCard = home.SkillUpgradeView.transform.Find("CharacterCard");
            Assert(characterCard.Find("Crown") == null && characterCard.Find("CloverLeft") != null &&
                   characterCard.Find("Clover") != null,
                "The skill upgrade name ribbon has a clover on each side and no crown.");
            Assert(selection.PreviousButton != null && selection.NextButton != null, "Missing previous/next arrows.");
            Transform slot = selection.CardTemplate.transform;
            Assert(slot.Find("PortraitMask/CharacterIcon") != null, "The slot portrait must sit in the slot's inner area.");
            AssertInsideSlot(slot.Find("PortraitMask"), Menu3CharacterSetup.SlotSize, "Slot portrait");
            Canvas canvas = selection.GetComponentInParent<Canvas>(true).rootCanvas;
            Assert((canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) != 0 &&
                   (canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord2) != 0,
                "The menu canvas must pass TexCoord1/2 for the rounded clip shader.");
            Transform info = selection.DetailsView.transform;
            foreach (string tile in new[] { "BasicSkillTile", "LowGradeSkillTile", "HighGradeSkillTile" })
            {
                Transform skillTile = info.Find(tile);
                Assert(skillTile != null && skillTile.GetComponent<ShopHoverTarget>() != null &&
                       skillTile.GetComponent<Image>().raycastTarget &&
                       skillTile.Find("IconMask/Icon")?.GetComponent<Image>() != null &&
                       info.Find(tile + "Caption") != null && skillTile.Find("GradeBadge") == null,
                    tile + " must show its icon clipped to the tile, a grade caption without a badge, and react to hover.");
                AssertInsideSlot(skillTile.Find("IconMask"), Menu3CharacterSetup.InfoSkillTileSize, tile);
            }
            Assert(info.Find("SkillTip") != null && !info.Find("SkillTip").gameObject.activeSelf &&
                   info.Find("SkillTip").GetSiblingIndex() == info.childCount - 1 &&
                   info.Find("BasicSkillDescription") == null,
                "Skill descriptions must sit in a hidden hover tip drawn on top, not under the basic skill.");
            foreach (Transform layer in new[] { slot.Find("HoverBorder"), slot.Find("FocusBorder"), slot.Find("SelectionBorder") })
                Assert(UsesSprite(layer?.GetComponent<Image>(), MenuArtSetup.Glow) &&
                       layer.GetSiblingIndex() < slot.Find("Frame").GetSiblingIndex(),
                    "Slot hover, focus and selection must glow behind the frame, not draw a box.");
            foreach (Button arrow in new[] { selection.PreviousButton, selection.NextButton })
                Assert(arrow.transform.Find("HoverBorder") == null && arrow.GetComponent<MenuPopEffect>() != null,
                    "Arrows show hover by growing, without a box.");

            // Build the screen on a throwaway copy, as the player sees it.
            GameObject clone = Object.Instantiate(selection.gameObject);
            try
            {
                FrontendCharacterSelectionView copy = clone.GetComponent<FrontendCharacterSelectionView>();
                copy.Show();
                Assert(copy.Cards.Count + copy.ComingSoonSlots.Count == Menu3CharacterSetup.RosterSlots,
                    "Roster must fill all slots with characters first, then 준비중 slots.");
                Assert(copy.SelectedCharacter == copy.Cards[0].Character && copy.ConfirmButton.interactable &&
                       copy.DetailsView.Character == copy.Cards[0].Character,
                    "Opening character select must start with the first character selected.");
                Assert(string.IsNullOrEmpty(copy.StatusText.text) && !copy.transform.Find("StatusPill").gameObject.activeSelf,
                    "Selecting must not show a status line.");
                copy.SelectNext();
                FrontendCharacterCardView card = copy.Cards.Single(c => c.Character == copy.SelectedCharacter);
                Transform border = card.transform.Find("SelectionBorder");
                Transform badge = card.transform.Find("SelectionBadge");
                Assert(border != null && border.gameObject.activeSelf && badge != null && badge.gameObject.activeSelf &&
                       badge.GetComponentInChildren<TMP_Text>(true).text == "선택됨",
                    "Selected slot must show the ring and the 선택됨 badge, not only a colour.");
                Assert(copy.DetailsView.NameText.text == copy.SelectedCharacter.DisplayName,
                    "Info panel must follow the selection.");
                FrontendCharacterDetailsView detailsCopy = copy.DetailsView;
                Assert(detailsCopy.SkillTileCount == 3, "Info panel needs basic, low-grade and high-grade skill tiles.");
                detailsCopy.ShowSkillTip(0);
                Assert(detailsCopy.SkillTip.activeSelf && !detailsCopy.SkillTipNameText.gameObject.activeSelf &&
                       detailsCopy.SkillTipDescriptionText.text == copy.SelectedCharacter.BasicSkillDescription,
                    "The basic skill tip shows its description alone, without a name.");
                detailsCopy.ShowSkillTip(2);
                Assert(detailsCopy.SkillTip.activeSelf && detailsCopy.SkillTipNameText.gameObject.activeSelf &&
                       detailsCopy.SkillTipNameText.text == copy.SelectedCharacter.HighGradeSkillName &&
                       detailsCopy.SkillTipDescriptionText.text.StartsWith(copy.SelectedCharacter.HighGradeSkillDescription) &&
                       detailsCopy.SkillTipDescriptionText.text.Contains("공격력의") &&
                       detailsCopy.SkillTipDescriptionText.text.Contains("돌진"),
                    "Hovering the high-grade tile must show its name, description, damage and dash time.");
                detailsCopy.HideSkillTip();
                Assert(!detailsCopy.SkillTip.activeSelf, "Leaving a skill tile must hide the tip.");
                copy.Show(); // reopening must not add slots
                Assert(copy.Cards.Count + copy.ComingSoonSlots.Count == Menu3CharacterSetup.RosterSlots,
                    "Reopening character select duplicated roster slots.");
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }

            FrontendSkillUpgradeView skill = home.SkillUpgradeView;
            Assert(UsesSprite(skill.GetComponent<Image>(), MenuArtSetup.Background), "Skill upgrade needs the library background.");
            Assert(skill.CharacterNameText != null, "Skill upgrade needs the character card name.");
            Assert(skill.LowGradeDescriptionText == skill.transform.Find("LowGradeSkillPanel/Description")?.GetComponent<TMP_Text>() &&
                   skill.HighGradeDescriptionText == skill.transform.Find("HighGradeSkillPanel/Description")?.GetComponent<TMP_Text>() &&
                   skill.LowGradeDescriptionText != null && skill.HighGradeDescriptionText != null,
                "Skill upgrade must fill both skill descriptions from the character.");
            foreach (string panel in new[] { "LowGradeSkillPanel", "HighGradeSkillPanel" })
            {
                Transform card = skill.transform.Find(panel);
                Assert(UsesSprite(card.GetComponent<Image>(), MenuArtSetup.PanelMain) &&
                       card.Find("SkillTile/IconMask/Icon")?.GetComponent<Image>().sprite != null,
                    panel + " must use the card art and show its skill icon.");
                AssertInsideSlot(card.Find("SkillTile/IconMask"), Menu3CharacterSetup.UpgradeSkillTileSize, panel);
                Assert(card.Find("SkillEffect").GetComponent<TMP_Text>().richText, panel + " numbers need rich text for the next level.");
                Assert(card.Find("Description")?.GetComponent<TMP_Text>() != null, panel + " needs the skill description.");
                Assert(card.Find("HeadingRibbon").GetSiblingIndex() < card.Find("Heading").GetSiblingIndex() &&
                       card.Find("LevelPill").GetSiblingIndex() < card.Find("SkillLevel").GetSiblingIndex(),
                    panel + " art must draw behind its text.");
            }
            Assert(skill.LowGradeUpgradeButton.navigation.selectOnDown == skill.HighGradeUpgradeButton &&
                   skill.HighGradeUpgradeButton.navigation.selectOnUp == skill.LowGradeUpgradeButton,
                "Down from the low-grade upgrade button must reach the high-grade one, and up must come back.");
            string lowDetail = SkillDetailText.LowGradeDetail(2, 10);
            string highDetail = SkillDetailText.HighGradeDetail(4, 10);
            Assert(lowDetail.Contains("110%<color=") && lowDetail.Contains("(120%)") && lowDetail.Contains("4발") &&
                   !lowDetail.Contains("4발<color=") && highDetail.Contains("(25.5초)") &&
                   !SkillDetailText.HighGradeDetail(10, 10).Contains("<color="),
                "Skill numbers must show the next level in coloured parentheses only where it changes.");
            foreach (Button button in new[] { skill.LowGradeUpgradeButton, skill.HighGradeUpgradeButton, skill.RetryButton,
                         skill.BackButton, selection.ConfirmButton, selection.BackButton })
                Assert(button.GetComponent<Image>().sprite != null && button.GetComponent<MenuPopEffect>() != null &&
                       button.transform.Find("FocusBorder") == null,
                    "Button must use the menu art and grow on hover/focus without an outline: " + button.name);

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true).Concat(skill.GetComponentsInChildren<TMP_Text>(true)))
                Assert(text.font == font && text.fontSize >= 16f, "Menu-3 text must use the menu font at 16px or more: " + text.name);
            foreach (Transform screen in new[] { root, skill.transform })
            {
                int duplicates = screen.GetComponentsInChildren<Transform>(true)
                    .GroupBy(t => (t.parent, t.name)).Count(group => group.Count() > 1);
                Assert(duplicates == 0, $"{screen.name} has {duplicates} duplicated child name(s) after a rerun.");
            }
            VerifySkillNumbersMatchGame();
            Debug.Log("Menu-3 verification passed.");
        }

        public static void SetupAndVerifyBatch() => Batch(() =>
        {
            Menu3CharacterSetup.Setup();
            Menu3CharacterSetup.Setup(); // rerun must not add objects
            Verify();
            Week13FrontendVerification.Verify();
            Week13SkillUpgradeVerification.Verify();
            Capture();
        });

        public static void CaptureBatch() => Batch(Capture);

        [MenuItem("Trickal Fan Game/Menu/Capture Menu-3 Screens")]
        public static void Capture()
        {
            MenuScreenCapture.Capture("menu3-character-select", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, "CharacterSelectionPanel");
                FrontendCharacterSelectionView view = frame.GetComponentInChildren<FrontendCharacterSelectionView>(true);
                view.Show();
                view.SelectNext();
            });
            MenuScreenCapture.Capture("menu3-skill-tip", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, "CharacterSelectionPanel");
                FrontendCharacterSelectionView view = frame.GetComponentInChildren<FrontendCharacterSelectionView>(true);
                view.Show();
                view.DetailsView.ShowSkillTip(2); // as when the mouse rests on the high-grade tile
            });
            MenuScreenCapture.Capture("menu3-skill-upgrade", frame =>
            {
                MenuScreenCapture.ShowOnly(frame, "SkillUpgradePanel");
                FrontendSkillUpgradeView view = frame.GetComponentInChildren<FrontendSkillUpgradeView>(true);
                CharacterDefinition erpin = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(Menu3CharacterSetup.ErpinPath);
                Transform card = view.transform.Find("CharacterCard");
                card.Find("CharacterName").GetComponent<TMP_Text>().text = erpin.DisplayName;
                card.Find("Portrait").GetComponent<Image>().sprite = erpin.Portrait;
                view.transform.Find("SkillUpgradeTitle").GetComponent<TMP_Text>().text = "에르핀 강화";
                view.SkillPointsText.text = "남은 스킬 포인트  2";
                view.CharacterLevelText.text = "캐릭터 레벨  Lv. 3 / 30";
                view.ExperienceText.text = "경험치  120 / 400";
                view.LowGradeLevelText.text = "Lv. 2 / 10";
                view.HighGradeLevelText.text = "Lv. 4 / 10";
                view.transform.Find("LowGradeSkillPanel/SkillEffect").GetComponent<TMP_Text>().text = SkillDetailText.LowGradeDetail(2, 10);
                view.transform.Find("HighGradeSkillPanel/SkillEffect").GetComponent<TMP_Text>().text = SkillDetailText.HighGradeDetail(4, 10);
                view.transform.Find("LowGradeSkillPanel/Summary").GetComponent<TMP_Text>().text = erpin.LowGradeSkillName;
                view.transform.Find("HighGradeSkillPanel/Summary").GetComponent<TMP_Text>().text = erpin.HighGradeSkillName;
                view.LowGradeDescriptionText.text = erpin.LowGradeSkillDescription;
                view.HighGradeDescriptionText.text = erpin.HighGradeSkillDescription;
                view.StatusText.text = FrontendSkillUpgradeView.SelectMessage;
                view.RetryButton.gameObject.SetActive(true);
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

        // The picture in a slot must be clipped smoothly (RoundedClip, no stencil Mask) to the slot art's inner area,
        // with corners at least as round as the slot's.
        private static void AssertInsideSlot(Transform area, Vector2 slotSize, string label)
        {
            var rect = area as RectTransform;
            Assert(rect != null && rect.GetComponent<Mask>() == null && rect.GetComponent<Image>() == null,
                label + " area must not use a jagged stencil mask.");
            Vector2 ratio = new(rect.sizeDelta.x / slotSize.x, rect.sizeDelta.y / slotSize.y);
            Assert(ratio.x is > 0.8f and < 0.9f && ratio.y is > 0.8f and < 0.88f && Mathf.Abs(rect.anchoredPosition.x) < 0.01f,
                $"{label} area must match the slot's inner area, got {rect.sizeDelta} in {slotSize}.");
            Image picture = rect.childCount > 0 ? rect.GetChild(0).GetComponent<Image>() : null;
            RoundedClip clip = picture != null ? picture.GetComponent<RoundedClip>() : null;
            float slotRadius = 34f * (slotSize.x / 189f + slotSize.y / 192f) / 2f;
            Assert(clip != null && picture.material != null && picture.material.shader.name == Menu3CharacterSetup.RoundedClipShader &&
                   clip.Radius > slotRadius && clip.Size.x >= rect.sizeDelta.x && clip.Size.x <= rect.sizeDelta.x + 4f,
                $"{label} picture must be clipped smoothly to the slot's rounded inner area.");
        }

        // SkillDetailText mirrors the high-grade values of the player in the game scene.
        private static void VerifySkillNumbersMatchGame()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
            TrickalFanGame.Player.PlayerUltimate[] ultimates =
                Object.FindObjectsByType<TrickalFanGame.Player.PlayerUltimate>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            try
            {
                CheckUltimates(ultimates);
            }
            finally
            {
                // Later checks in the same batch expect the Frontend scene, as before this check.
                EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            }
        }

        private static void CheckUltimates(TrickalFanGame.Player.PlayerUltimate[] ultimates)
        {
            Assert(ultimates.Length > 0, "SampleScene needs the player's PlayerUltimate.");
            foreach (TrickalFanGame.Player.PlayerUltimate ultimate in ultimates)
            {
                var data = new SerializedObject(ultimate);
                Assert(Mathf.Approximately(data.FindProperty("cooldown").floatValue, SkillDetailText.HighGradeCooldownSeconds) &&
                       Mathf.Approximately(data.FindProperty("maximumDuration").floatValue, SkillDetailText.HighGradeDashSeconds) &&
                       Mathf.Approximately(data.FindProperty("damageMultiplier").floatValue, SkillDetailText.HighGradeDamageMultiplier) &&
                       Mathf.Approximately(data.FindProperty("enemyStunDuration").floatValue, SkillDetailText.HighGradeStunSeconds),
                    "SkillDetailText high-grade numbers differ from the game scene's PlayerUltimate.");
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
