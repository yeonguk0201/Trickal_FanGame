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
using static TrickalFanGame.Editor.MenuUiBuilder;

namespace TrickalFanGame.Editor
{
    // Menu-3 (docs/26 §3.5): character select and skill upgrade in the magic-library look, following the user's
    // reference screens. Selection, confirmation, progress loading and upgrade requests are unchanged; this adds the
    // roster grid with "준비중" slots, the centre stage with previous/next arrows and the character info panel.
    public static class Menu3CharacterSetup
    {
        public static readonly Vector2 SlotSize = new(150, 140);
        public const int RosterSlots = 8;
        public static readonly Vector2 ConfirmSize = new(360, 88);
        public static readonly Vector2 BackSize = MenuUiBuilder.BackSize;
        public const string ErpinPath = "Assets/Characters/erpin.asset";
        public const string ErpinSlotPortraitPath = "Assets/Resources/UserArtwork/erpin-high-grade.png";
        public const string HighGradeSkillIconPath = "Assets/Resources/UserArtwork/erpin-high-grade.png";
        public static readonly Vector2 InfoSkillTileSize = new(84, 84);
        public static readonly Vector2 UpgradeSkillTileSize = new(134, 134);
        public static readonly Color SkillTipColor = new(0.33f, 0.2f, 0.4f, 0.96f);

        public const string RoundedClipShader = "TrickalFanGame/UI/RoundedClip";
        public const string RoundedClipMaterialPath = "Assets/Art/UI/Menu/UI_RoundedClip.mat";

        // UI_Menu_PortraitSlot (189x192) has its purple inner area 161x160 px, 1 px above centre, with ~34 px
        // corners. Pictures are clipped to that area scaled to the shown slot, reaching 1.5 px under the cream rim
        // so no purple shows, with corners 20% rounder than the slot's (user feedback 2026-12-11).
        private static readonly Vector2 SlotArtSize = new(189, 192);
        private static readonly Vector2 SlotInnerArea = new(161, 160);
        private const float SlotInnerLift = 1f;
        private const float SlotInnerRadius = 34f;
        public const float ClipOverlap = 1.5f;
        public const float ClipRoundness = 1.2f;

        [MenuItem("Trickal Fan Game/Menu/Setup Menu-3 Character Select and Skill Upgrade")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Menu-3 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            MenuArtSetup.Apply();
            FillErpinPresentation();

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendHomeView home = FindSingle<FrontendHomeView>(scene);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Menu-3");

            Material roundedClip = RoundedClipMaterial();
            Canvas canvas = home.CharacterSelectionView.GetComponentInParent<Canvas>(true).rootCanvas;
            Undo.RecordObject(canvas, "Rounded clip channels");
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            StyleCharacterSelection(home.CharacterSelectionView, roundedClip);
            StyleSkillUpgrade(home.SkillUpgradeView, roundedClip);

            foreach (Component component in home.CharacterSelectionView.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            foreach (Component component in home.SkillUpgradeView.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Frontend save failed.");
            Undo.CollapseUndoOperations(group);
            Debug.Log("Menu-3 setup complete. Character select and skill upgrade use the magic-library parts.");
        }

        // Display text and art for the existing erpin asset. Only empty fields are filled, so later edits stay.
        private static void FillErpinPresentation()
        {
            CharacterDefinition erpin = AssetDatabase.LoadAssetAtPath<CharacterDefinition>(ErpinPath);
            if (erpin == null) throw new InvalidOperationException("Missing " + ErpinPath);
            var data = new SerializedObject(erpin);
            SetIfEmpty(data, "epithet", "요정의 여왕");
            // User text (2026-11-10). The first draft from the mockup is replaced; other edits stay.
            SetIfEmpty(data, "introduction", Introduction, FirstIntroductionDraft, UnbrokenIntroduction);
            SetIfEmpty(data, "lowGradeSkillName", "마력탄 폭주");
            SetIfEmpty(data, "highGradeSkillName", "돌겨어어어!!! 억...?");
            SetIfEmpty(data, "lowGradeSkillDescription", "SP를 써서 적을 쫓는\n마력탄을 연달아 쏴요.");
            SetIfEmpty(data, "highGradeSkillDescription", "무적 상태로 돌진해\n부딪힌 적과 주변에 큰 피해를 줘요.");
            SetIfEmpty(data, "lowGradeSkillIcon", MenuArtSetup.Load(MenuArtSetup.SkillLowGrade));
            SetIfEmpty(data, "highGradeSkillIcon", AssetDatabase.LoadAssetAtPath<Sprite>(HighGradeSkillIconPath));
            SetIfEmpty(data, "basicSkillDescription", "지팡이로 마력탄을 발사해\n앞의 적을 공격해요.");
            SetIfEmpty(data, "slotPortrait", AssetDatabase.LoadAssetAtPath<Sprite>(ErpinSlotPortraitPath));
            SetIfEmpty(data, "basicSkillIcon", MenuArtSetup.Load(MenuArtSetup.SkillBasic));
            SetIfZero(data, "healthRating", 5);
            SetIfZero(data, "skillPointRating", 3);
            SetIfZero(data, "attackRating", 3);
            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(erpin);
        }

        // TMP breaks Korean between any two letters, so the lines are broken by hand at phrase boundaries.
        private const string Introduction =
            "요정들의 여왕.\n달콤한 디저트라면 사족을 못 쓴다.\n한심해보일 때도 있고 많이 부족한 게 사실이지만,\n" +
            "자기 나름대로 노력하는 요정이다.\n아무리 버릇없게 행동해도\n미워할 수 없는 구석이 있다.";
        private const string UnbrokenIntroduction =
            "요정들의 여왕.\n달콤한 디저트라면 사족을 못 쓴다. 한심해보일 때도 있고 많이 부족한 게 사실이지만, " +
            "자기 나름대로 노력하는 요정이다.\n아무리 버릇없게 행동해도 미워할 수 없는 구석이 있다.";
        private const string FirstIntroductionDraft =
            "트릭컬 세계관의 요정 여왕.\n작고 귀여운 몸이지만, 강력한 마법으로\n전장을 누비는 기본 플레이 캐릭터예요.";

        private static void SetIfEmpty(SerializedObject data, string field, string value, params string[] replaceable)
        {
            SerializedProperty property = data.FindProperty(field);
            if (string.IsNullOrWhiteSpace(property.stringValue) || replaceable.Contains(property.stringValue))
                property.stringValue = value;
        }

        private static void SetIfEmpty(SerializedObject data, string field, UnityEngine.Object value)
        {
            if (value == null) throw new InvalidOperationException("Missing art for " + field);
            SerializedProperty property = data.FindProperty(field);
            if (property.objectReferenceValue == null) property.objectReferenceValue = value;
        }

        private static void SetIfZero(SerializedObject data, string field, int value)
        {
            SerializedProperty property = data.FindProperty(field);
            if (property.intValue == 0) property.intValue = value;
        }

        // ---------- Character select ----------

        // The material for RoundedClip pictures, created once next to the menu art.
        private static Material RoundedClipMaterial()
        {
            Shader shader = Shader.Find(RoundedClipShader);
            if (shader == null) throw new InvalidOperationException("Missing shader " + RoundedClipShader);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(RoundedClipMaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "UI_RoundedClip" };
                AssetDatabase.CreateAsset(material, RoundedClipMaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssetIfDirty(material);
            return material;
        }

        private static void StyleCharacterSelection(FrontendCharacterSelectionView view, Material roundedClip)
        {
            var root = (RectTransform)view.transform;
            Skin(root.gameObject, MenuArtSetup.Background, Color.white);
            TitlePlaque(root, Require<TMP_Text>(root, "CharacterSelectionTitle"));

            // Left: roster panel, ribbon and the slot grid.
            Image roster = Pill(root, "RosterPanel", MenuArtSetup.PanelRoster, new Vector2(-640, -30), new Vector2(470, 720));
            roster.pixelsPerUnitMultiplier = 1f;
            roster.transform.SetSiblingIndex(1);
            Image rosterRibbon = Pill(root, "RosterRibbon", MenuArtSetup.SliderTrack, new Vector2(-640, 282), new Vector2(340, 58), Accent);
            rosterRibbon.transform.SetSiblingIndex(2);
            // User feedback 2026-12-11: a plain "캐릭터" heading without the crown and clover.
            RemoveChild(rosterRibbon.transform, "Crown");
            RemoveChild(rosterRibbon.transform, "Clover");
            Label(rosterRibbon.transform, "Heading", "캐릭터", new Vector2(0, 1), new Vector2(220, 44), 24, RibbonText);

            RectTransform grid = view.CardContainer;
            Place(grid, new Vector2(-640, -68), new Vector2(SlotSize.x * 2 + 20, SlotSize.y * 4 + 16 * 3));
            HorizontalLayoutGroup oldLayout = grid.GetComponent<HorizontalLayoutGroup>();
            if (oldLayout != null) Undo.DestroyObjectImmediate(oldLayout);
            GridLayoutGroup layout = Ensure<GridLayoutGroup>(grid.gameObject);
            layout.cellSize = SlotSize;
            layout.spacing = new Vector2(20, 16);
            layout.startCorner = GridLayoutGroup.Corner.UpperLeft;
            layout.startAxis = GridLayoutGroup.Axis.Horizontal;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 2;
            grid.SetSiblingIndex(3);
            StyleSlot(view.CardTemplate, roundedClip);
            GameObject comingSoon = ComingSoonTemplate(root);

            // Centre: pedestal, character and the previous/next arrows.
            Image pedestal = Picture(root, "Pedestal", MenuArtSetup.Pedestal, new Vector2(0, -238), new Vector2(500, 234));
            pedestal.transform.SetSiblingIndex(4);
            RectTransform previewRect = Node(root, "CharacterPreview", new Vector2(0, 20), new Vector2(500, 500));
            Image preview = Skin(previewRect.gameObject, MenuArtSetup.SilhouetteComingSoon, Color.white, preserveAspect: true);
            previewRect.SetSiblingIndex(5);
            FrontendStartButton previous = ArrowButton(root, "PreviousCharacterButton", new Vector2(-330, 30), false);
            FrontendStartButton next = ArrowButton(root, "NextCharacterButton", new Vector2(330, 30), true);

            FrontendCharacterDetailsView details = DetailsPanel(root, preview, roundedClip);

            // Bottom: status line, confirm and back.
            TMP_Text status = view.StatusText;
            Image statusPill = Pill(root, "StatusPill", MenuArtSetup.ButtonSecondary, new Vector2(0, -378), new Vector2(560, 44));
            Place(status.rectTransform, new Vector2(0, -378), new Vector2(520, 40));
            StyleText(status, 20, Ink);
            DrawBehind(statusPill.transform, status.transform);

            var confirm = (FrontendStartButton)view.ConfirmButton;
            Place((RectTransform)confirm.transform, new Vector2(0, -444), ConfirmSize);
            StyleButton(confirm, true, ConfirmSize, 32);
            StyleBackButton((FrontendStartButton)view.BackButton);

            Undo.RecordObject(view, "Menu-3 presentation");
            view.ConfigurePresentation(details, previous, next, comingSoon, RosterSlots, statusPill.gameObject);
        }

        private static void StyleSlot(FrontendCharacterCardView card, Material roundedClip)
        {
            var rect = (RectTransform)card.transform;
            Undo.RecordObject(rect, "Slot size");
            rect.sizeDelta = SlotSize;
            var button = (FrontendStartButton)card.Button;
            // The root only catches clicks; the frame, glows and portrait are children so the glow can sit behind.
            Skin(rect.gameObject, MenuArtSetup.RoundedFill, new Color(1f, 1f, 1f, 0f), raycast: true);
            Image frame = Skin(Node(rect, "Frame", Vector2.zero, SlotSize).gameObject, MenuArtSetup.PortraitSlot, Color.white);

            // Portrait clipped to the slot's rounded inner area, filling it; the cream rim stays visible.
            RectTransform mask = SlotArea(rect, "PortraitMask", SlotSize);
            Image portrait = rect.Find("CharacterIcon")?.GetComponent<Image>() ?? Require<Image>(mask, "CharacterIcon");
            if (portrait.transform.parent != mask) Undo.SetTransformParent(portrait.transform, mask, "Mask portrait");
            float cover = Mathf.Max(mask.sizeDelta.x, mask.sizeDelta.y);
            Place(portrait.rectTransform, Vector2.zero, new Vector2(cover, cover));
            Undo.RecordObject(portrait, "Slot portrait");
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            Clip(portrait, mask, SlotSize, roundedClip);
            Deactivate(rect, "CharacterName");
            Deactivate(rect, "CharacterDescription");

            // "선택됨" badge above the portrait; the old badge lived inside the selection ring.
            RectTransform badge = Node(rect, "SelectionBadge", new Vector2(0, -60), new Vector2(100, 32));
            Skin(badge.gameObject, MenuArtSetup.SliderTrack, Accent, fitHeight: 32);
            TMP_Text state = new[] { rect, rect.Find("SelectionBorder") as RectTransform, badge }
                .Where(parent => parent != null)
                .Select(parent => parent.Find("SelectionState")?.GetComponent<TMP_Text>())
                .FirstOrDefault(text => text != null);
            if (state == null) throw new InvalidOperationException("Character slot is missing SelectionState.");
            if (state.transform.parent != badge) Undo.SetTransformParent(state.transform, badge, "Badge text");
            Place(state.rectTransform, Vector2.zero, new Vector2(96, 30));
            StyleText(state, 18, RibbonText);
            Transform oldBadge = rect.Find("SelectionBorder/Badge");
            if (oldBadge != null) Undo.DestroyObjectImmediate(oldBadge.gameObject);
            badge.SetAsLastSibling();
            badge.gameObject.SetActive(false);

            // Hover, focus and selection glow softly behind the frame instead of drawing a box around it.
            GameObject selection = GlowLayer(rect, "SelectionBorder", SelectedGlow, 12f, 0); // close glow so the slot keeps its size
            Undo.RecordObject(selection.GetComponent<Image>(), "Wide glow");
            selection.GetComponent<Image>().pixelsPerUnitMultiplier = 1f;
            GameObject focus = GlowLayer(rect, "FocusBorder", FocusGlow, 14f, 1);
            GameObject hover = GlowLayer(rect, "HoverBorder", HoverGlow, 12f, 2);
            Undo.RecordObject(button, "Slot button");
            button.targetGraphic = frame;
            button.colors = Colors();
            button.ConfigureBorders(hover, focus);
            Pop(button);
            Undo.RecordObject(card, "Slot references");
            card.ConfigureTemplate(button, Require<TMP_Text>(rect, "CharacterName"),
                Require<TMP_Text>(rect, "CharacterDescription"), state, selection, portrait);
            card.ConfigureBadge(badge.gameObject);
        }

        private static GameObject ComingSoonTemplate(RectTransform root)
        {
            RectTransform slot = Node(root, "ComingSoonTemplate", Vector2.zero, SlotSize);
            Skin(slot.gameObject, MenuArtSetup.PortraitSlot, new Color(1f, 1f, 1f, 0.85f));
            Picture(slot, "Silhouette", MenuArtSetup.SilhouetteComingSoon, new Vector2(0, 12), new Vector2(84, 90),
                new Color(1f, 1f, 1f, 0.9f));
            Label(slot, "Label", "준비중", new Vector2(0, -48), new Vector2(120, 28), 20, RibbonText);
            slot.gameObject.SetActive(false);
            return slot.gameObject;
        }

        private static FrontendStartButton ArrowButton(RectTransform root, string name, Vector2 position, bool flip)
        {
            RectTransform rect = Node(root, name, position, new Vector2(64, 96));
            Skin(rect.gameObject, MenuArtSetup.RoundedFill, new Color(1f, 1f, 1f, 0f), raycast: true);
            RectTransform iconRect = Node(rect, "Icon", Vector2.zero, new Vector2(64, 96));
            Image icon = Skin(iconRect.gameObject, MenuArtSetup.ArrowLeft, Color.white, preserveAspect: true);
            iconRect.localScale = new Vector3(flip ? -1 : 1, 1, 1);
            RemoveChild(rect, "HoverBorder");
            RemoveChild(rect, "FocusBorder");
            FrontendStartButton button = Ensure<FrontendStartButton>(rect.gameObject);
            button.targetGraphic = icon;
            button.colors = Colors();
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // keyboard uses left/right on slots
            button.ConfigureBorders(null, null); // hover shows as the pop-up scale
            Pop(button);
            return button;
        }

        private static FrontendCharacterDetailsView DetailsPanel(RectTransform root, Image preview, Material roundedClip)
        {
            RectTransform panel = Node(root, "CharacterDetailsPanel", new Vector2(640, -30), new Vector2(480, 728));
            Skin(panel.gameObject, MenuArtSetup.PanelDetails, Color.white);
            RemoveChild(panel, "Face"); // user feedback: no photo, the name sits in the middle

            TMP_Text name = Label(panel, "CharacterName", "", new Vector2(0, 280), new Vector2(300, 60), 44, Ink);
            Pill(panel, "EpithetPill", MenuArtSetup.SliderTrack, new Vector2(0, 226), new Vector2(200, 40));
            TMP_Text epithet = Label(panel, "Epithet", "", new Vector2(0, 226), new Vector2(190, 36), 20, InkSoft);
            Picture(panel, "Medal", MenuArtSetup.Clover, new Vector2(178, 300), new Vector2(64, 62));
            TMP_Text intro = Label(panel, "Introduction", "", new Vector2(0, 112), new Vector2(400, 172), 20, Ink);
            Undo.RecordObject(intro, "Wrap");
            intro.textWrappingMode = TextWrappingModes.Normal;
            intro.lineSpacing = 0f;

            SectionHeader(panel, "StatsHeader", MenuArtSetup.Clover, "기본 능력치", 4);
            Image[] health = StatRow(panel, "Health", MenuArtSetup.IconHeart, "HP", -40);
            Image[] skillPoints = StatRow(panel, "SkillPoint", MenuArtSetup.IconWand, "SP", -86);
            Image[] attack = StatRow(panel, "Attack", MenuArtSetup.IconSword, "공격력", -132);

            // Skills: basic, low-grade and high-grade tiles with their grade under each; hovering shows the details.
            SectionHeader(panel, "SkillHeader", MenuArtSetup.IconStarburst, "스킬", -184);
            RemoveChild(panel, "BasicSkillName");
            RemoveChild(panel, "BasicSkillDescription");
            Sprite highGrade = AssetDatabase.LoadAssetAtPath<Sprite>(HighGradeSkillIconPath);
            if (highGrade == null) throw new InvalidOperationException("Missing " + HighGradeSkillIconPath);
            (string Name, string Caption, Sprite Art, Vector2? IconSize)[] skills =
            {
                ("BasicSkillTile", "기본", MenuArtSetup.Load(MenuArtSetup.SkillBasic), new Vector2(64, 64)),
                ("LowGradeSkillTile", "저학년", MenuArtSetup.Load(MenuArtSetup.SkillLowGrade), new Vector2(64, 64)),
                ("HighGradeSkillTile", "고학년", highGrade, null),
            };
            var tiles = new ShopHoverTarget[skills.Length];
            var icons = new Image[skills.Length];
            for (int i = 0; i < skills.Length; i++)
            {
                float x = -140 + 140 * i;
                Image tile = Picture(panel, skills[i].Name, MenuArtSetup.PortraitSlot, new Vector2(x, -243), InfoSkillTileSize);
                tile.raycastTarget = true; // hover target for the skill tip
                icons[i] = TileIcon((RectTransform)tile.transform, InfoSkillTileSize, skills[i].Art, skills[i].IconSize,
                    roundedClip);
                RemoveChild(tile.transform, "GradeBadge"); // user feedback: the caption alone names the grade
                Label(panel, skills[i].Name + "Caption", skills[i].Caption, new Vector2(x, -300), new Vector2(120, 24), 18,
                    InkSoft);
                tiles[i] = Ensure<ShopHoverTarget>(tile.gameObject);
            }

            // The tip sizes itself to its text (FrontendCharacterDetailsView), growing up from just above the tiles.
            RectTransform tip = Node(panel, "SkillTip", new Vector2(0, -196), new Vector2(420, 112));
            tip.pivot = new Vector2(0.5f, 0f);
            Image tipBack = Skin(tip.gameObject, MenuArtSetup.RoundedFill, SkillTipColor);
            tipBack.pixelsPerUnitMultiplier = 1f;
            TMP_Text tipName = Label(tip, "Name", "", new Vector2(0, 30), new Vector2(390, 30), 22, RibbonText);
            TMP_Text tipDescription = Label(tip, "Description", "", new Vector2(0, -16), new Vector2(390, 56), 18,
                RibbonText);
            Undo.RecordObject(tipDescription, "Wrap");
            tipDescription.textWrappingMode = TextWrappingModes.Normal;
            tipDescription.lineSpacing = 0f;
            tip.SetAsLastSibling();
            tip.gameObject.SetActive(false);

            FrontendCharacterDetailsView details = Ensure<FrontendCharacterDetailsView>(panel.gameObject);
            details.Configure(preview, null, name, epithet, intro, health, skillPoints, attack, icons[0], null);
            details.ConfigureSkillTips(icons[1], icons[2], tiles, tip.gameObject, tipName, tipDescription);
            return details;
        }

        // The slot art's rounded purple inner area. Older setups made it a stencil Mask, whose edge is jagged;
        // the picture inside now clips itself with RoundedClip, so the Mask and its graphic are removed.
        private static RectTransform SlotArea(RectTransform slot, string name, Vector2 slotSize)
        {
            Vector2 scale = new(slotSize.x / SlotArtSize.x, slotSize.y / SlotArtSize.y);
            RectTransform area = Node(slot, name, new Vector2(0, SlotInnerLift * scale.y), Vector2.Scale(SlotInnerArea, scale));
            Mask mask = area.GetComponent<Mask>();
            if (mask != null) Undo.DestroyObjectImmediate(mask);
            Image graphic = area.GetComponent<Image>();
            if (graphic != null) Undo.DestroyObjectImmediate(graphic);
            return area;
        }

        // Clips a picture centred in a slot area to the area's rounded shape with a smooth edge.
        private static void Clip(Image picture, RectTransform area, Vector2 slotSize, Material roundedClip)
        {
            float scale = (slotSize.x / SlotArtSize.x + slotSize.y / SlotArtSize.y) / 2f;
            Undo.RecordObject(picture, "Rounded clip");
            picture.material = roundedClip;
            Ensure<RoundedClip>(picture.gameObject).Configure(area.sizeDelta + Vector2.one * ClipOverlap * 2f,
                SlotInnerRadius * scale * ClipRoundness);
        }

        // The skill icon inside a slot tile, clipped to its inner area. Without a size it covers the area (square art).
        private static Image TileIcon(RectTransform tile, Vector2 tileSize, Sprite art, Vector2? size, Material roundedClip)
        {
            if (art == null) throw new InvalidOperationException("Missing skill icon for " + tile.name);
            RectTransform mask = SlotArea(tile, "IconMask", tileSize);
            Image icon = tile.Find("Icon")?.GetComponent<Image>() ?? mask.Find("Icon")?.GetComponent<Image>();
            if (icon == null) icon = Ensure<Image>(Node(mask, "Icon", Vector2.zero, Vector2.one).gameObject);
            if (icon.transform.parent != mask) Undo.SetTransformParent(icon.transform, mask, "Clip skill icon");
            float cover = Mathf.Max(mask.sizeDelta.x, mask.sizeDelta.y);
            Place(icon.rectTransform, Vector2.zero, size ?? new Vector2(cover, cover));
            Undo.RecordObject(icon, "Skill icon");
            icon.sprite = art;
            icon.type = Image.Type.Simple;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Clip(icon, mask, tileSize, roundedClip);
            return icon;
        }

        private static void SectionHeader(RectTransform panel, string name, string icon, string text, float y)
        {
            Picture(panel, name + "Icon", icon, new Vector2(-180, y), new Vector2(32, 32));
            Label(panel, name, text, new Vector2(-84, y), new Vector2(160, 34), 24, Ink, TextAlignmentOptions.Left);
            Node(panel, name + "Line", new Vector2(110, y), new Vector2(170, 2));
            Image line = Ensure<Image>(panel.Find(name + "Line").gameObject);
            line.sprite = null;
            line.color = MenuUiBuilder.Divider;
            line.raycastTarget = false;
        }

        private static Image[] StatRow(RectTransform panel, string name, string icon, string text, float y)
        {
            Picture(panel, name + "Icon", icon, new Vector2(-170, y), new Vector2(32, 32));
            Label(panel, name + "Label", text, new Vector2(-92, y), new Vector2(100, 32), 22, Ink, TextAlignmentOptions.Left);
            RectTransform bar = Node(panel, name + "Bar", new Vector2(88, y), new Vector2(210, 26));
            var segments = new Image[CharacterDefinition.MaxRating];
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i] = Pill(bar, "Segment" + i, MenuArtSetup.SliderTrack, new Vector2(-84 + i * 42, 0), new Vector2(40, 24));
                segments[i].color = FrontendCharacterDetailsView.EmptySegment;
            }
            return segments;
        }

        private static void TitlePlaque(RectTransform root, TMP_Text title)
        {
            Image plaque = Picture(root, "TitlePlaque", MenuArtSetup.TitlePlaque, new Vector2(0, 410), new Vector2(600, 220));
            DrawBehind(plaque.transform, title.transform);
            Place(title.rectTransform, new Vector2(0, 414), new Vector2(420, 72)); // the cloud sits above the ribbon
            StyleText(title, 52, Ink);
        }

        // ---------- Skill upgrade ----------

        private static void StyleSkillUpgrade(FrontendSkillUpgradeView view, Material roundedClip)
        {
            var root = (RectTransform)view.transform;
            Skin(root.gameObject, MenuArtSetup.Background, Color.white);
            TitlePlaque(root, Require<TMP_Text>(root, "SkillUpgradeTitle"));

            // Left: character card.
            RectTransform card = Node(root, "CharacterCard", new Vector2(-570, -40), new Vector2(600, 720));
            Skin(card.gameObject, MenuArtSetup.PanelMain, Color.white);
            card.SetSiblingIndex(1);
            Image pedestal = Picture(card, "Pedestal", MenuArtSetup.Pedestal, new Vector2(0, -228), new Vector2(480, 225));
            // Feet sit on the pedestal as on character select (user feedback 2026-12-11: it looked afloat at y 16).
            Image portrait = Picture(card, "Portrait", MenuArtSetup.SilhouetteComingSoon, new Vector2(0, -6), new Vector2(430, 430));
            DrawBehind(pedestal.transform, portrait.transform);
            Image ribbon = Pill(card, "NameRibbon", MenuArtSetup.SliderTrack, new Vector2(0, 280), new Vector2(300, 66), Accent);
            // User feedback 2026-12-11: clovers on both sides of the name instead of the crown, level with the name.
            RemoveChild(card, "Crown");
            Picture(card, "CloverLeft", MenuArtSetup.Clover, new Vector2(-196, 282), new Vector2(46, 44));
            Picture(card, "Clover", MenuArtSetup.Clover, new Vector2(196, 282), new Vector2(46, 44));
            TMP_Text name = Label(card, "CharacterName", "", new Vector2(0, 282), new Vector2(260, 56), 36, RibbonText);
            RemoveChild(card, "EpithetPill"); // user feedback: the title stays on character select only
            RemoveChild(card, "Epithet");
            TMP_Text epithet = null;
            DrawBehind(ribbon.transform, name.transform);

            // Right: board, points row and the two skill cards.
            RectTransform board = Node(root, "SkillBoard", new Vector2(300, -40), new Vector2(1090, 720));
            Skin(board.gameObject, MenuArtSetup.PanelMain, Color.white);
            board.SetSiblingIndex(2);

            RectTransform summary = Require<RectTransform>(root, "ProgressSummary");
            Place(summary, new Vector2(300, 254), new Vector2(1000, 72));
            Image summaryImage = summary.GetComponent<Image>();
            Undo.RecordObject(summaryImage, "Clear summary");
            summaryImage.sprite = null;
            summaryImage.color = new Color(1f, 1f, 1f, 0f);
            Image pointsPill = Pill(summary, "PointsPill", MenuArtSetup.SliderTrack, new Vector2(-160, 0), new Vector2(440, 60), Accent);
            pointsPill.transform.SetAsFirstSibling();
            Picture(summary, "PointsClover", MenuArtSetup.Clover, new Vector2(-376, 2), new Vector2(76, 74));
            Place(view.SkillPointsText.rectTransform, new Vector2(-130, 0), new Vector2(360, 50));
            StyleText(view.SkillPointsText, 26, RibbonText);
            Place(view.CharacterLevelText.rectTransform, new Vector2(330, 16), new Vector2(330, 32));
            StyleText(view.CharacterLevelText, 22, Ink, TextAlignmentOptions.Right);
            Place(view.ExperienceText.rectTransform, new Vector2(330, -18), new Vector2(330, 28));
            StyleText(view.ExperienceText, 18, InkSoft, TextAlignmentOptions.Right);

            TMP_Text lowDescription = SkillCard(root, "LowGradeSkillPanel", 70, MenuArtSetup.IconSkillJunior,
                MenuArtSetup.Load(MenuArtSetup.SkillLowGrade), new Vector2(108, 108), roundedClip);
            // The high-grade tile uses the same art as the in-game HUD (UserArtwork.HudIcon(3)); square art fills the
            // tile's rounded inner area.
            Sprite highGrade = AssetDatabase.LoadAssetAtPath<Sprite>(HighGradeSkillIconPath);
            if (highGrade == null) throw new InvalidOperationException("Missing " + HighGradeSkillIconPath);
            TMP_Text highDescription = SkillCard(root, "HighGradeSkillPanel", -194, MenuArtSetup.IconSkillSenior, highGrade, null,
                roundedClip);
            Undo.RecordObject(view, "Menu-3 skill presentation");
            view.ConfigurePresentation(name, epithet, portrait,
                Require<TMP_Text>(root, "LowGradeSkillPanel/Summary"), Require<TMP_Text>(root, "HighGradeSkillPanel/Summary"),
                lowDescription, highDescription);

            Place(view.StatusText.rectTransform, new Vector2(300, -352), new Vector2(1000, 44));
            StyleText(view.StatusText, 20, InkSoft);
            Undo.RecordObject(view.StatusText, "Wrap");
            view.StatusText.textWrappingMode = TextWrappingModes.Normal;

            var back = (FrontendStartButton)view.BackButton;
            Vector2 backSize = new(250, 64);
            Place((RectTransform)back.transform, new Vector2(-775, -450), backSize);
            StyleButton(back, false, backSize, 24);
            BackArrow(back);
            var retry = (FrontendStartButton)view.RetryButton;
            Vector2 retrySize = new(280, 64);
            Place((RectTransform)retry.transform, new Vector2(700, -450), retrySize);
            StyleButton(retry, false, retrySize, 24);

            // The cards stack vertically, so up/down moves between the two upgrade buttons; left reaches back.
            var low = (FrontendStartButton)view.LowGradeUpgradeButton;
            var high = (FrontendStartButton)view.HighGradeUpgradeButton;
            SetNavigation(low, up: null, down: high, left: back, right: null);
            SetNavigation(high, up: low, down: back, left: back, right: null);
            SetNavigation(back, up: high, down: null, left: null, right: retry);
            SetNavigation(retry, up: high, down: null, left: back, right: null);
        }

        private static void SetNavigation(Selectable selectable, Selectable up, Selectable down, Selectable left,
            Selectable right)
        {
            Undo.RecordObject(selectable, "Navigation");
            selectable.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = left,
                selectOnRight = right,
            };
        }

        private static TMP_Text SkillCard(RectTransform root, string name, float y, string gradeIcon, Sprite skillIcon,
            Vector2? iconSize, Material roundedClip)
        {
            RectTransform card = Require<RectTransform>(root, name);
            Place(card, new Vector2(300, y), new Vector2(1000, 220));
            Image background = Skin(card.gameObject, MenuArtSetup.PanelMain, new Color(1f, 1f, 1f, 0.96f));
            background.pixelsPerUnitMultiplier = 2.4f;

            Image ribbon = Pill(card, "HeadingRibbon", MenuArtSetup.SliderTrack, new Vector2(-330, 110), new Vector2(270, 54), Accent);
            TMP_Text heading = Require<TMP_Text>(card, "Heading");
            Place(heading.rectTransform, new Vector2(-300, 110), new Vector2(170, 44));
            StyleText(heading, 26, RibbonText, TextAlignmentOptions.Left);
            DrawBehind(ribbon.transform, heading.transform);
            Picture(card, "GradeIcon", gradeIcon, new Vector2(-450, 116), new Vector2(74, 54));

            Image summaryPill = Pill(card, "SummaryPill", MenuArtSetup.SliderTrack, new Vector2(20, 110), new Vector2(300, 44));
            TMP_Text summary = Require<TMP_Text>(card, "Summary");
            Place(summary.rectTransform, new Vector2(20, 110), new Vector2(280, 40));
            StyleText(summary, 20, Ink);
            DrawBehind(summaryPill.transform, summary.transform);

            Image tile = Picture(card, "SkillTile", MenuArtSetup.PortraitSlot, new Vector2(-398, -22), UpgradeSkillTileSize);
            TileIcon((RectTransform)tile.transform, UpgradeSkillTileSize, skillIcon, iconSize, roundedClip);

            Image levelPill = Pill(card, "LevelPill", MenuArtSetup.ButtonSecondary, new Vector2(-104, 44), new Vector2(360, 58));
            TMP_Text level = Require<TMP_Text>(card, "SkillLevel");
            Place(level.rectTransform, new Vector2(-104, 44), new Vector2(300, 48));
            StyleText(level, 30, Ink);
            DrawBehind(levelPill.transform, level.transform);
            // What the skill does, from the character data; two lines of numbers follow (SkillDetailText).
            TMP_Text description = Label(card, "Description", "", new Vector2(-104, -10), new Vector2(460, 44), 18, InkSoft);
            Undo.RecordObject(description, "Wrap");
            description.textWrappingMode = TextWrappingModes.Normal;
            description.lineSpacing = 0f;
            TMP_Text effect = Require<TMP_Text>(card, "SkillEffect");
            Place(effect.rectTransform, new Vector2(-104, -64), new Vector2(460, 50));
            StyleText(effect, 18, Ink);
            Undo.RecordObject(effect, "Wrap");
            effect.textWrappingMode = TextWrappingModes.Normal;
            effect.richText = true;
            effect.lineSpacing = 0f;

            var upgrade = Require<FrontendStartButton>(card, "UpgradeButton");
            Vector2 size = new(300, 84);
            Place((RectTransform)upgrade.transform, new Vector2(318, -18), size);
            StyleButton(upgrade, true, size, 24);
            return description;
        }
    }
}
