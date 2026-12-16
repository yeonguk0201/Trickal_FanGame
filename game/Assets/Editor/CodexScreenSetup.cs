using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static TrickalFanGame.Editor.MenuUiBuilder;

namespace TrickalFanGame.Editor
{
    // Codex-0 (docs/39). Builds the 도감 screen under the home screen and the 도감 button on the home menu, after
    // 스킬 강화. The layout follows the approved concept docs/ui-mockups/codex-v1 (1920 x 1080, centre origin): grid
    // pane and detail pane 7:3. Runtime rules (what is found, ordering, stack text) live in FrontendCodexView,
    // CodexItemSlotView, CodexStackSummary and ItemDiscoveryLog; this setup only builds objects and references.
    public static class CodexScreenSetup
    {
        public const string PanelName = "CodexPanel";
        public const string HomeButtonName = "HomeCodexButton";
        public const string ButtonLabel = "도감";
        public const string ItemsFolder = "Assets/Items";
        // Codex-1 (docs/42): the 장애물 tab reads the special obstacle kinds and the trap Prefabs from here.
        public const string ObstacleVariantsFolder = "Assets/Rooms/ObstacleVariants";
        public const string TrapPrefabsFolder = "Assets/Prefabs/Traps";
        public const int TabCount = 4;

        public static readonly Color PanelColor = new(0.086f, 0.102f, 0.204f, 0.72f);
        public static readonly Color EdgeColor = new(1f, 1f, 1f, 0.3f);
        public static readonly Color DimColor = new(0.024f, 0.031f, 0.086f, 0.42f);
        public static readonly Color DescriptionColor = new(0.914f, 0.925f, 0.973f, 1f);
        public static readonly Color StackHeadingColor = new(1f, 0.914f, 0.659f, 1f);

        // Concept positions converted to the centred frame. QoL-2 (docs/42): the back button left the top-left corner
        // for the shared bottom-left one (MenuUiBuilder.BackPosition / BackSize), so the title starts at the left edge
        // of the tabs and grid, and the grid pane ends above the back button.
        public static readonly Vector2 TitlePosition = new(-766, 460);
        public static readonly Vector2 TitleSize = new(260, 80);
        public static readonly Vector2 TabSize = new(232, 72);
        public const float TabGap = 12f;
        // Codex-1: four tabs from the same left edge as the earlier three (the grid pane's left edge, x = -896).
        public static readonly Vector2 TabsPosition =
            new(-896f + (TabSize.x * TabCount + TabGap * (TabCount - 1)) / 2f, 364);
        public static readonly Vector2 GridPanelPosition = new(-281, -44);
        public static readonly Vector2 GridPanelSize = new(1230, 704);
        public static readonly Vector2 GridViewportSize = new(1174, 652);
        // Space kept between a pane above the back button and the button's top edge.
        public const float BackClearance = 20f;
        public static readonly Vector2 DetailPanelPosition = new(631, -50);
        public static readonly Vector2 DetailPanelSize = new(530, 900);
        public static readonly Vector2 DetailArtPosition = new(631, 203);
        public static readonly Vector2 DetailArtSize = new(290, 290);
        public static readonly Vector2 DetailNamePosition = new(631, -9);
        public static readonly Vector2 DetailNameSize = new(466, 62);
        public static readonly Vector2 BadgePosition = new(631, -66);
        public static readonly Vector2 BadgeSize = new(130, 44);
        public static readonly Vector2 LinePosition = new(631, -115);
        public static readonly Vector2 LineSize = new(418, 2);
        public static readonly Vector2 DescriptionPosition = new(631, -305);
        public static readonly Vector2 DescriptionSize = new(418, 330);

        public const float SlotSize = 128f;
        public const float SlotGap = 18f;
        public const int GridColumns = 8;
        public const float SlotRadius = 22f;
        public const float DetailRadius = 36f;
        public const float PanelRadius = 30f;
        // The rounded fill and ring sprites have 20 px corners; a lower multiplier draws a larger corner.
        private const float SpriteCorner = 20f;

        public const float TitleFontSize = 54f;
        public const float TabFontSize = 27f;
        public const float NameFontSize = 44f;
        public const float NameMinFontSize = 26f;
        public const float BadgeFontSize = 22f;
        public const float KindFontSize = 19f;
        public const float DescriptionFontSize = 27f;
        public const float StackFontSize = 23f;

        [MenuItem("Trickal Fan Game/Codex/Setup Codex Screen")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Codex-0 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            // After opening the scene: a single-mode open unloads item assets no scene uses yet, which would turn an
            // earlier list into missing references.
            List<ItemDefinition> items = CollectItems();
            List<CodexObstacleEntry> obstacles = CollectObstacles();
            PreloadGlyphs(items, obstacles);
            FrontendHomeView home = FindSingle<FrontendHomeView>(scene);
            if (home.QuitButton == null || home.SkillUpgradeButton == null || home.SettingsButton == null)
                throw new InvalidOperationException("The home menu is missing. Run the Frontend setups first.");
            RectTransform homeMenu = home.QuitButton.transform.parent as RectTransform;
            if (homeMenu == null) throw new InvalidOperationException("The home menu parent is missing.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Codex Screen");

            FrontendCodexView view = BuildPanel(home.transform);
            Undo.RecordObject(view, "Configure codex items");
            view.ConfigureItems(items);
            view.ConfigureObstacles(obstacles);
            FrontendStartButton button = HomeButton(homeMenu);
            Undo.RecordObject(home, "Configure codex route");
            home.ConfigureCodex(button, view);
            // Menu-2 owns the home layout; it places 도감 after 스킬 강화 and moves 크레딧 below the last button.
            Menu2HomeSetup.Apply(home);
            LinkNavigation(home);
            view.gameObject.SetActive(false);
            foreach (Component component in view.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(home);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Week13FrontendSetup.ScenePath))
                throw new InvalidOperationException("FrontendScene save failed during Codex-0 setup.");
            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log($"Codex-0 setup complete. {items.Count} items in the codex " +
                      $"({items.Count(i => i.Kind == ItemKind.Artifact)} artifacts, " +
                      $"{items.Count(i => i.Kind == ItemKind.SingleUseSpell)} spells, " +
                      $"{items.Count(i => i.Kind == ItemKind.JjangsemSpell)} 짱셈스펠, " +
                      $"{items.Count(i => i.Kind == ItemKind.Active)} 권능) and {obstacles.Count} obstacles " +
                      $"({obstacles.Count(o => o.IsTrap)} traps), opened from the home 도감 button.");
        }

        public static bool BelongsInCodex(ItemDefinition item) =>
            item != null && item.IsValid && item.IsActive &&
            item.Kind is ItemKind.Artifact or ItemKind.SingleUseSpell or ItemKind.JjangsemSpell or ItemKind.Active;

        // Every playable artifact, one-use spell, 짱셈스펠 and 권능 asset, in item ID order (the view sorts by rarity).
        public static List<ItemDefinition> CollectItems() => AssetDatabase
            .FindAssets("t:ItemDefinition", new[] { ItemsFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(BelongsInCodex)
            .GroupBy(item => item.ItemId)
            .Select(group => group.First())
            .OrderBy(item => item.ItemId, StringComparer.Ordinal)
            .ToList();

        // Codex-1: the 장애물 tab in screen order. Rock and tree have no variant asset: the rock takes the basic
        // obstacle drop table and hit count every room rock is built with, the tree the tree hit count and no drops.
        // A special obstacle keeps a reference to its variant, so its hits and drops are always the asset's. A trap
        // that breaks (불, 가시 돌, 독버섯) takes its Prefab's hit count and drop table. Every kind needs words in
        // CodexObstacleCatalog; a new variant or trap without them stops the setup.
        public static List<CodexObstacleEntry> CollectObstacles()
        {
            var entries = new List<CodexObstacleEntry>();
            ResourceDropTable basic = AssetDatabase.LoadAssetAtPath<ResourceDropTable>(Week18Obstacle1Setup.DropTablePath);
            if (basic == null) throw new InvalidOperationException("Missing " + Week18Obstacle1Setup.DropTablePath);
            entries.Add(new CodexObstacleEntry("rock", CodexObstacleGroup.Obstacle, null, basic,
                DestructibleObstacle.DefaultRequiredHits, ObstacleBreakRule.Hits));
            entries.Add(new CodexObstacleEntry(DestructibleObstacle.TreeVariantId, CodexObstacleGroup.Obstacle, null,
                null, Week23Obstacle6Setup.TreeHits, ObstacleBreakRule.Hits));
            foreach (ObstacleVariantDefinition variant in CollectVariants())
                entries.Add(new CodexObstacleEntry(variant.VariantId, CodexObstacleGroup.Obstacle, variant, null, 0,
                    variant.BreakRule));
            foreach (RoomTrapKind kind in Enum.GetValues(typeof(RoomTrapKind)).Cast<RoomTrapKind>())
            {
                string id = RoomTrap.ArtworkIdOf(kind);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{TrapPrefabsFolder}/{id}.prefab");
                if (prefab == null || !prefab.TryGetComponent(out RoomTrap trap) || trap.Kind != kind)
                    throw new InvalidOperationException($"Missing the {kind} trap Prefab {TrapPrefabsFolder}/{id}.prefab.");
                DestructibleObstacle breakable = prefab.GetComponent<DestructibleObstacle>();
                entries.Add(new CodexObstacleEntry(id, CodexObstacleGroup.Trap, null, breakable?.DropTable,
                    breakable != null ? breakable.RequiredHits : 0, ObstacleBreakRule.Hits));
            }

            string[] missing = entries.Where(entry => CodexObstacleCatalog.TextOf(entry.Id) == null)
                .Select(entry => entry.Id).ToArray();
            if (missing.Length > 0)
                throw new InvalidOperationException("CodexObstacleCatalog has no words for: " + string.Join(", ", missing));
            return entries.OrderBy(entry => CodexObstacleCatalog.OrderOf(entry.Id)).ToList();
        }

        public static List<ObstacleVariantDefinition> CollectVariants() => AssetDatabase
            .FindAssets("t:ObstacleVariantDefinition", new[] { ObstacleVariantsFolder })
            .Select(guid => AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(variant => variant != null && !string.IsNullOrWhiteSpace(variant.VariantId))
            .GroupBy(variant => variant.VariantId)
            .Select(group => group.First())
            .OrderBy(variant => variant.VariantId, StringComparer.Ordinal)
            .ToList();

        // The Frontend font is dynamic; every string the codex can show goes into the atlas for builds.
        private static void PreloadGlyphs(IEnumerable<ItemDefinition> items, IEnumerable<CodexObstacleEntry> obstacles)
        {
            var text = new System.Text.StringBuilder();
            text.Append(ButtonLabel).Append(FrontendCodexView.ScreenTitle).Append(FrontendCodexView.JjangsemDividerLabel)
                .Append(FrontendCodexView.StackDividerLabel).Append(FrontendCodexView.UnknownName)
                .Append(FrontendCodexView.UnknownRarity).Append("아직 획득하지 않은 입니다.0123456789 /·")
                .Append(string.Concat(FrontendCodexView.TabLabels)).Append("일반고급희귀전설");
            foreach (ItemDefinition item in items)
            {
                text.Append(item.DisplayName).Append(ItemKindText.GetDisplayName(item.Kind))
                    .Append(ArtifactEffectDescription.PlainText(ArtifactEffectDescription.Build(item)));
                foreach (string line in CodexStackSummary.Lines(item)) text.Append(line);
            }
            text.Append(CodexObstacleCatalog.TrapDividerLabel).Append(CodexObstacleCatalog.DropsHeading)
                .Append(CodexObstacleCatalog.EffectsHeading).Append(CodexObstacleCatalog.ObstacleBadge)
                .Append(CodexObstacleCatalog.TrapBadge).Append(CodexObstacleCatalog.UnknownBadge)
                .Append(CodexObstacleCatalog.UnknownDescription).Append(CodexObstacleCatalog.NoDrops)
                .Append("열쇠나 폭탄으로 열림공격번이나부서짐꺼짐개마리, ");
            foreach (CodexObstacleEntry entry in obstacles)
            {
                CodexObstacleText words = entry.Text;
                text.Append(words.Name).Append(words.Description).Append(words.Removal)
                    .Append(CodexObstacleCatalog.RemovalLine(entry)).Append(string.Concat(words.Effects));
                foreach (string line in CodexObstacleDrops.Lines(entry)) text.Append(line);
            }
            string characters = new(text.ToString().Distinct().Where(c => !char.IsControl(c)).ToArray());
            Menu2HomeSetup.AddGlyphs(characters);
        }

        private static FrontendCodexView BuildPanel(Transform homeRoot)
        {
            RectTransform root = Node(homeRoot, PanelName, Vector2.zero, new Vector2(1920, 1080));
            root.SetAsLastSibling();
            Image fallback = Ensure<Image>(root.gameObject);
            fallback.sprite = null;
            fallback.color = new Color(0.035f, 0.055f, 0.095f, 1f);
            fallback.raycastTarget = true;
            // The library artwork is added under the panel at runtime (FrontendHomeView.AddArtwork); the dim layer
            // stays above it.
            Image dim = Ensure<Image>(Node(root, "Dim", Vector2.zero, new Vector2(1920, 1080)).gameObject);
            dim.sprite = null;
            dim.color = DimColor;
            dim.raycastTarget = false;
            dim.transform.SetSiblingIndex(0);

            Button back = BuildBackButton(root, "CodexBackButton");
            TMP_Text title = Label(root, "CodexTitle", FrontendCodexView.ScreenTitle, TitlePosition, TitleSize,
                TitleFontSize, Color.white, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            RectTransform tabs = Node(root, "CodexTabs", TabsPosition,
                new Vector2(TabSize.x * TabCount + TabGap * (TabCount - 1), TabSize.y));
            var tabButtons = new Button[TabCount];
            var tabLabels = new TMP_Text[TabCount];
            for (int i = 0; i < TabCount; i++)
            {
                float x = (i - (TabCount - 1) / 2f) * (TabSize.x + TabGap);
                (tabButtons[i], tabLabels[i]) = Tab(tabs, "CodexTab" + i, new Vector2(x, 0), FrontendCodexView.TabLabels[i]);
            }

            Glass(Node(root, "CodexGridPanel", GridPanelPosition, GridPanelSize), PanelRadius, raycast: false);
            (ScrollRect gridScroll, RectTransform gridContent) =
                Scroll(root, "CodexGridViewport", GridPanelPosition, GridViewportSize, 12f, new RectOffset(0, 0, 10, 24));
            GridLayoutGroup section = SectionTemplate(gridContent);
            GameObject divider = DividerTemplate(gridContent, "Codex Divider Template",
                FrontendCodexView.JjangsemDividerLabel, 22f, Color.white, GridViewportSize.x, 48f);
            CodexItemSlotView slot = Slot(gridContent, "Codex Slot Template", SlotSize, SlotRadius, interactive: true);
            slot.gameObject.SetActive(false);

            Glass(Node(root, "CodexDetailPanel", DetailPanelPosition, DetailPanelSize), PanelRadius, raycast: false);
            CodexItemSlotView art = Slot(root, "CodexDetailArt", DetailArtSize.x, DetailRadius, interactive: false);
            Place((RectTransform)art.transform, DetailArtPosition, DetailArtSize);
            TMP_Text name = Label(root, "CodexDetailName", string.Empty, DetailNamePosition, DetailNameSize,
                NameFontSize, Color.white);
            name.fontStyle = FontStyles.Bold;
            // One line; a long name shrinks to fit (user feedback on the concept, 2026-12-07).
            name.enableAutoSizing = true;
            name.fontSizeMin = NameMinFontSize;
            name.fontSizeMax = NameFontSize;
            name.overflowMode = TextOverflowModes.Overflow;
            // Auto size fits the advance widths; the side margin keeps the bold glyph edges inside the box too.
            name.margin = new Vector4(8f, 0f, 8f, 0f);

            RectTransform badgeRect = Node(root, "CodexRarityBadge", BadgePosition, BadgeSize);
            Image badge = Skin(badgeRect.gameObject, MenuArtSetup.RoundedFill, Color.white, fitHeight: BadgeSize.y);
            TMP_Text badgeLabel = Label(badgeRect, "Label", string.Empty, Vector2.zero, BadgeSize, BadgeFontSize,
                Color.white);
            Stretch(badgeLabel.rectTransform);

            Image line = Ensure<Image>(Node(root, "CodexDetailLine", LinePosition, LineSize).gameObject);
            line.sprite = null;
            line.color = new Color(1f, 1f, 1f, 0.45f);
            line.raycastTarget = false;

            (ScrollRect descriptionScroll, RectTransform descriptionContent) = Scroll(root, "CodexDescriptionViewport",
                DescriptionPosition, DescriptionSize, 8f, new RectOffset(0, 8, 0, 12));
            TMP_Text kind = Paragraph(descriptionContent, "Kind", KindFontSize, new Color(1f, 1f, 1f, 0.7f));
            TMP_Text description = Paragraph(descriptionContent, "Description", DescriptionFontSize, DescriptionColor);
            description.lineSpacing = 12f;
            GameObject stackDivider = DividerTemplate(descriptionContent, "Stack Divider",
                FrontendCodexView.StackDividerLabel, KindFontSize, StackHeadingColor, DescriptionSize.x, 40f);
            stackDivider.SetActive(true);
            TMP_Text stacks = Paragraph(descriptionContent, "Stacks", StackFontSize, DescriptionColor);
            stacks.lineSpacing = 8f;
            stacks.richText = true;

            FrontendCodexView view = Ensure<FrontendCodexView>(root.gameObject);
            view.ConfigureControls(back, tabButtons, tabLabels, gridScroll, gridContent, section, divider, slot);
            view.ConfigureDetail(art, name, badge, badgeLabel, descriptionScroll, kind, description, stackDivider, stacks);
            return view;
        }

        // QoL-2 (docs/42): the 도감 and 도움말 back buttons are the shared cream "뒤로" button at the bottom left, like
        // character select, settings and credits. Earlier builds made a round glass arrow button at the top left; its
        // plain Button and edge ring are replaced. Navigation is explicit: the views link it at runtime to the
        // selection above it, so it never jumps to a hidden grid slot or tab.
        internal static FrontendStartButton BuildBackButton(RectTransform root, string name)
        {
            RectTransform rect = Node(root, name, BackPosition, BackSize);
            Button plain = rect.GetComponent<Button>();
            if (plain != null && plain is not FrontendStartButton)
            {
                // MenuPopEffect requires a Selectable, so it goes first; StyleButton adds it back.
                MenuPopEffect pop = rect.GetComponent<MenuPopEffect>();
                if (pop != null) Undo.DestroyObjectImmediate(pop);
                Undo.DestroyObjectImmediate(plain);
            }
            RemoveChild(rect, "Edge");
            FrontendStartButton button = Ensure<FrontendStartButton>(rect.gameObject);
            Label(rect, "Label", CreditsScreenSetup.BackLabel, Vector2.zero, BackSize, 26f, Ink);
            StyleBackButton(button);
            button.navigation = new Navigation { mode = Navigation.Mode.Explicit };
            return button;
        }

        private static (Button, TMP_Text) Tab(RectTransform parent, string name, Vector2 position, string label)
        {
            RectTransform rect = Node(parent, name, position, TabSize);
            Image image = Glass(rect, TabSize.y / 2f, raycast: true);
            Button button = Ensure<Button>(rect.gameObject);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = Colors();
            TMP_Text text = Label(rect, "Label", label, Vector2.zero, TabSize, TabFontSize, Color.white);
            text.fontStyle = FontStyles.Bold;
            text.richText = true;
            Stretch(text.rectTransform);
            Pop(button);
            return (button, text);
        }

        // A rounded glass pane: tinted fill with a faint light edge.
        internal static Image Glass(RectTransform rect, float radius, bool raycast)
        {
            Image image = Skin(rect.gameObject, MenuArtSetup.RoundedFill, PanelColor, raycast);
            image.pixelsPerUnitMultiplier = SpriteCorner / radius;
            RectTransform edge = Node(rect, "Edge", Vector2.zero, Vector2.zero);
            Stretch(edge);
            Image ring = Skin(edge.gameObject, MenuArtSetup.RingRounded, EdgeColor);
            ring.pixelsPerUnitMultiplier = SpriteCorner / radius;
            return image;
        }

        internal static (ScrollRect, RectTransform) Scroll(RectTransform root, string name, Vector2 position,
            Vector2 size, float spacing, RectOffset padding)
        {
            RectTransform viewport = Node(root, name, position, size);
            // Clear but hit-testable, so a drag that starts between slots or below the text still scrolls.
            Image hit = Ensure<Image>(viewport.gameObject);
            hit.sprite = null;
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Ensure<RectMask2D>(viewport.gameObject);

            RectTransform content = Node(viewport, "Content", Vector2.zero, Vector2.zero);
            Undo.RecordObject(content, "Layout codex content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup layout = Ensure<VerticalLayoutGroup>(content.gameObject);
            layout.padding = padding;
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = Ensure<ContentSizeFitter>(content.gameObject);
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = Ensure<ScrollRect>(viewport.gameObject);
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.1f;
            scroll.inertia = true;
            scroll.scrollSensitivity = 40f;
            return (scroll, content);
        }

        private static GridLayoutGroup SectionTemplate(RectTransform content)
        {
            RectTransform rect = Node(content, "Codex Section Template", Vector2.zero,
                new Vector2(GridViewportSize.x, SlotSize));
            GridLayoutGroup grid = Ensure<GridLayoutGroup>(rect.gameObject);
            grid.cellSize = new Vector2(SlotSize, SlotSize);
            grid.spacing = new Vector2(SlotGap, SlotGap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.padding = new RectOffset(0, 0, 4, 4);
            rect.gameObject.SetActive(false);
            return grid;
        }

        // A labelled rule: line, label, line. Used for the 짱셈스펠 split in the grid and the stack heading.
        private static GameObject DividerTemplate(RectTransform parent, string name, string label, float fontSize,
            Color color, float width, float height)
        {
            RectTransform rect = Node(parent, name, Vector2.zero, new Vector2(width, height));
            LayoutElement element = Ensure<LayoutElement>(rect.gameObject);
            element.preferredHeight = height;
            element.minHeight = height;
            HorizontalLayoutGroup row = Ensure<HorizontalLayoutGroup>(rect.gameObject);
            row.spacing = 16f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            DividerLine(rect, "LineLeft", color);
            // Wide enough for the label even before the row lays it out (the Frontend text-fit check measures templates).
            TMP_Text text = Label(rect, "Label", label, Vector2.zero, new Vector2(240, height), fontSize, color);
            text.fontStyle = FontStyles.Bold;
            LayoutElement labelElement = Ensure<LayoutElement>(text.gameObject);
            labelElement.flexibleWidth = 0f;
            text.transform.SetSiblingIndex(1);
            DividerLine(rect, "LineRight", color).transform.SetSiblingIndex(2);
            rect.gameObject.SetActive(false);
            return rect.gameObject;
        }

        private static Image DividerLine(RectTransform parent, string name, Color color)
        {
            RectTransform rect = Node(parent, name, Vector2.zero, new Vector2(10, 2));
            Image image = Ensure<Image>(rect.gameObject);
            image.sprite = null;
            image.color = new Color(color.r, color.g, color.b, 0.55f);
            image.raycastTarget = false;
            LayoutElement element = Ensure<LayoutElement>(rect.gameObject);
            element.flexibleWidth = 1f;
            element.preferredHeight = 2f;
            return image;
        }

        // A glass slot: glow (selected), fill, art clipped to the rounded shape, gloss, light edge, selected ring and
        // the "?" of an unfound card. Children draw after their parent, so the glow is a child placed first.
        private static CodexItemSlotView Slot(Transform parent, string name, float size, float radius, bool interactive)
        {
            RectTransform rect = Node(parent, name, Vector2.zero, new Vector2(size, size));
            float multiplier = SpriteCorner / radius;

            RectTransform glowRect = Node(rect, "Glow", Vector2.zero, Vector2.zero);
            Stretch(glowRect, size * 0.14f);
            Skin(glowRect.gameObject, MenuArtSetup.Glow, Color.white);
            glowRect.SetSiblingIndex(0);

            RectTransform bgRect = Node(rect, "Background", Vector2.zero, Vector2.zero);
            Stretch(bgRect);
            Image background = Skin(bgRect.gameObject, MenuArtSetup.RoundedFill, CodexItemSlotView.GlassColor, interactive);
            background.pixelsPerUnitMultiplier = multiplier;
            bgRect.SetSiblingIndex(1);

            RectTransform maskRect = Node(rect, "ArtMask", Vector2.zero, Vector2.zero);
            Stretch(maskRect);
            Image maskImage = Skin(maskRect.gameObject, MenuArtSetup.RoundedFill, Color.white);
            maskImage.pixelsPerUnitMultiplier = multiplier;
            Mask mask = Ensure<Mask>(maskRect.gameObject);
            mask.showMaskGraphic = false;
            maskRect.SetSiblingIndex(2);
            RectTransform artRect = Node(maskRect, "Art", Vector2.zero, Vector2.zero);
            Stretch(artRect);
            Image art = Ensure<Image>(artRect.gameObject);
            art.raycastTarget = false;
            art.preserveAspect = true;

            RectTransform glossRect = Node(rect, "Gloss", Vector2.zero, Vector2.zero);
            Undo.RecordObject(glossRect, "Layout gloss");
            glossRect.anchorMin = new Vector2(0f, 0.56f);
            glossRect.anchorMax = Vector2.one;
            glossRect.offsetMin = new Vector2(size * 0.04f, 0f);
            glossRect.offsetMax = new Vector2(-size * 0.04f, -size * 0.04f);
            Image gloss = Skin(glossRect.gameObject, MenuArtSetup.RoundedFill, new Color(1f, 1f, 1f, 0.13f));
            gloss.pixelsPerUnitMultiplier = multiplier * 1.4f;
            glossRect.SetSiblingIndex(3);

            RectTransform rimRect = Node(rect, "Rim", Vector2.zero, Vector2.zero);
            Stretch(rimRect);
            Image rim = Skin(rimRect.gameObject, MenuArtSetup.RingRounded, CodexItemSlotView.EdgeColor);
            rim.pixelsPerUnitMultiplier = multiplier;
            rimRect.SetSiblingIndex(4);

            RectTransform ringRect = Node(rect, "SelectedRing", Vector2.zero, Vector2.zero);
            Stretch(ringRect, 3f);
            Image ring = Skin(ringRect.gameObject, MenuArtSetup.RingRounded, Color.white);
            ring.pixelsPerUnitMultiplier = SpriteCorner / (radius + 3f) * 0.75f;
            ringRect.SetSiblingIndex(5);

            TMP_Text question = Label(rect, "Question", "?", Vector2.zero, new Vector2(size, size), size * 0.45f,
                new Color(1f, 1f, 1f, 0.8f));
            Stretch(question.rectTransform);
            question.transform.SetSiblingIndex(6);

            Button button = rect.GetComponent<Button>();
            if (interactive)
            {
                button = Ensure<Button>(rect.gameObject);
                button.targetGraphic = background;
                button.transition = Selectable.Transition.ColorTint;
                button.colors = Colors();
                button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                Pop(button);
            }
            else if (button != null)
            {
                Undo.DestroyObjectImmediate(button);
                button = null;
            }

            CodexItemSlotView view = Ensure<CodexItemSlotView>(rect.gameObject);
            view.Configure(button, background, art, rim, ringRect.gameObject, glowRect.gameObject, question);
            glowRect.gameObject.SetActive(false);
            ringRect.gameObject.SetActive(false);
            question.gameObject.SetActive(false);
            return view;
        }

        private static TMP_Text Paragraph(RectTransform parent, string name, float fontSize, Color color)
        {
            TMP_Text text = Label(parent, name, string.Empty, Vector2.zero,
                new Vector2(DescriptionSize.x, fontSize * 1.6f), fontSize, color, TextAlignmentOptions.TopLeft);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.richText = true;
            return text;
        }

        private static FrontendStartButton HomeButton(RectTransform homeMenu)
        {
            RectTransform rect = Node(homeMenu, HomeButtonName, Vector2.zero, Menu2HomeSetup.MenuButtonSize);
            Image image = Ensure<Image>(rect.gameObject);
            image.raycastTarget = true;
            FrontendStartButton button = Ensure<FrontendStartButton>(rect.gameObject);
            button.targetGraphic = image;
            Label(rect, "Label", ButtonLabel, Vector2.zero, Menu2HomeSetup.MenuButtonSize, 26f, Ink);
            // Sit between 스킬 강화 and 설정 in the hierarchy too, so the order reads the same as the screen.
            Transform settings = homeMenu.Cast<Transform>().FirstOrDefault(child =>
                child.GetComponent<Button>() != null && child.name.Contains("Settings"));
            if (settings != null) rect.SetSiblingIndex(settings.GetSiblingIndex());
            return button;
        }

        // The home loop owned by Frontend setup runs start → upgrade → settings → quit → credits; 도감 joins after
        // 스킬 강화.
        private static void LinkNavigation(FrontendHomeView home)
        {
            Button[] menu = Menu2HomeSetup.HomeMenuButtons(home);
            int codex = Array.IndexOf(menu, home.CodexButton);
            Button above = menu[codex - 1], below = menu[codex + 1];
            SetVertical(above, null, home.CodexButton);
            SetVertical(home.CodexButton, above, below);
            SetVertical(below, home.CodexButton, null);
        }

        private static void SetVertical(Selectable selectable, Selectable up, Selectable down)
        {
            Undo.RecordObject(selectable, "Navigation " + selectable.name);
            Navigation navigation = selectable.navigation;
            navigation.mode = Navigation.Mode.Explicit;
            if (up != null) navigation.selectOnUp = up;
            if (down != null) navigation.selectOnDown = down;
            selectable.navigation = navigation;
            EditorUtility.SetDirty(selectable);
        }
    }
}
