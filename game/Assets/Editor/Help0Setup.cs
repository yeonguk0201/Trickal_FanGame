using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
    // Help-0 (docs/42). Builds the 도움말 screen under the home screen, the 도움말 button on the home menu after 도감,
    // and the one-line key strip under the pause window in the Game Scene. The topics live in the HelpCatalog asset:
    // setup adds the default topics that are missing and links screenshots dropped in ScreenshotFolder, but never
    // rewrites a topic already in the asset. Runtime rules live in FrontendHelpView and GameControls.
    public static class Help0Setup
    {
        public const string PanelName = "HelpPanel";
        public const string HomeButtonName = "HomeHelpButton";
        public const string ButtonLabel = "도움말";
        public const string CatalogFolder = "Assets/Help";
        public const string CatalogPath = CatalogFolder + "/help-catalog.asset";
        // <name>.png: a capture of the real game screen or a sheet of artworks (ScreenshotFiles; default <topic id>).
        public const string ScreenshotFolder = "Assets/Art/UI/Help";
        public static readonly IReadOnlyDictionary<string, string> ScreenshotFiles = new Dictionary<string, string>
        {
            ["help-attack"] = "attack",
            ["help-artifact"] = "artifact",
            ["help-rooms"] = "rooms",
            ["help-power"] = "hud-status",
            ["help-health"] = "hud-status",
            ["help-skills"] = "skill-slots",
            ["help-spell"] = "skill-slots",
            ["help-bomb"] = "bomb",
            ["help-resources"] = "resources",
            ["help-obstacles"] = "obstacles",
        };
        public const string PauseStripName = "Controls Strip";

        // Centred 1920 x 1080 frame; back button and title match the 도감 screen.
        public static readonly Vector2 TabPanelPosition = new(-660, -50);
        public static readonly Vector2 TabPanelSize = new(440, 900);
        public static readonly Vector2 TabViewportSize = new(400, 860);
        public static readonly Vector2 TabSize = new(360, 62);
        public const float TabGap = 10f;
        public static readonly Vector2 ContentPanelPosition = new(250, -50);
        public static readonly Vector2 ContentPanelSize = new(1300, 900);
        public static readonly Vector2 ScreenshotPosition = new(250, 125);
        public static readonly Vector2 ScreenshotSize = new(864, 486);
        public static readonly Vector2 TopicTitlePosition = new(250, -170);
        public static readonly Vector2 TopicTitleSize = new(1180, 60);
        public static readonly Vector2 BodyPosition = new(250, -355);
        public static readonly Vector2 BodySize = new(1180, 270);
        // A text-only topic (조작) has no screenshot: the title and description move up into its place.
        public static readonly Vector2 TextOnlyTitlePosition = new(250, 340);
        public static readonly Vector2 TextOnlyBodyPosition = new(250, -95);
        public static readonly Vector2 TextOnlyBodySize = new(1180, 790);
        public const float CalloutFontSize = 24f;
        public const float TabFontSize = 27f;
        public const float TopicTitleFontSize = 40f;
        public const float BodyFontSize = 28f;
        public const float ScreenshotRadius = 24f;

        // Under the pause window (1120 x 720, centred); narrower than the window so it clears the skill slots at the
        // bottom right (they start at x = 510).
        public static readonly Vector2 PauseStripPosition = new(0, -406);
        public static readonly Vector2 PauseStripSize = new(980, 54);
        public const float PauseStripFontSize = 19f;
        public static readonly Color PauseStripColor = new(1f, 0.97f, 0.93f, 0.95f);

        [MenuItem("Trickal Fan Game/Help/Setup Help-0 Help Screen")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Help-0 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            HelpCatalog catalog = SetupCatalog();
            SetupHome(catalog);
            SetupPause();
            Debug.Log($"Help-0 setup complete. {catalog.Topics.Count} help topics " +
                      $"({catalog.Topics.Count(topic => topic.Screenshot != null)} with screenshots), the home 도움말 " +
                      "button and the pause key strip.");
        }

        // ---------- Catalog ----------

        public static IReadOnlyList<HelpTopic> DefaultTopics() => new[]
        {
            new HelpTopic("help-controls", "조작", "조작 키",
                "키보드로 플레이합니다. 일시정지(Esc) 화면 아래에도 같은 키가 나옵니다.\n\n" + HelpCatalog.ControlsToken)
                .TextOnly(),
            new HelpTopic("help-attack", "기본 공격", "기본 공격",
                "방향키를 누르고 있는 동안 그 방향으로 마력탄을 계속 쏩니다. 이동(WASD)과 공격 방향은 따로 정할 수 " +
                "있어서, 물러나면서 앞을 쏠 수 있습니다.")
                .WithPicture(AttackArea,
                    new HelpCallout("이동 (WASD)", AttackPlayer, new Vector2(0.17f, 0.85f)),
                    new HelpCallout("마력탄 (방향키 방향)", AttackShots, new Vector2(0.5f, 0.85f))),
            new HelpTopic("help-skills", "스킬", "저학년·고학년 스킬",
                "캐릭터마다 스킬이 둘 있습니다. 화면 오른쪽 아래 슬롯에 키가 적혀 있습니다.\n\n" +
                "<b>저학년 스킬(Space)</b>: SP를 1 씁니다. SP는 소다맛 캡슐로 채웁니다.\n" +
                "<b>고학년 스킬(Q)</b>: 쓰고 나면 슬롯이 어두워지고, 다시 밝아지면 또 쓸 수 있습니다.\n\n" +
                "모험을 마치고 얻은 스킬 포인트로 홈의 스킬 강화에서 스킬을 강하게 만들 수 있습니다.")
                .WithPicture(SkillSlotsArea,
                    new HelpCallout("스펠\nShift", SpellSlot, new Vector2(0.29f, 0.82f)),
                    new HelpCallout("저학년 스킬\nSpace · SP 1개", LowSkillSlot, new Vector2(0.54f, 0.82f)),
                    new HelpCallout("고학년 스킬\nQ · 재사용 대기", HighSkillSlot, new Vector2(0.79f, 0.82f))),
            new HelpTopic("help-spell", "스펠", "스펠",
                "스펠은 Shift로 쓰는 일회용 아이템입니다. 한 번 쓰면 사라집니다. 짱셈스펠도 같은 칸, 같은 키를 씁니다.\n\n" +
                "스펠은 하나만 들 수 있습니다. 다른 스펠을 주우면 들고 있던 스펠은 바닥에 내려놓습니다.")
                .WithPicture(SkillSlotsArea,
                    new HelpCallout("스펠 칸 (Shift)\n한 번 쓰면 사라집니다", SpellSlot, new Vector2(0.34f, 0.82f))),
            new HelpTopic("help-power", "교주의 권능", "교주의 권능",
                "교주의 권능은 R로 쓰는 강력한 기술입니다. 화면의 권능 칸 옆 게이지가 충전 상태입니다.\n\n" +
                "· 처음 얻은 권능은 게이지가 가득 차 있습니다.\n" +
                "· 전투방을 처음 클리어할 때마다 게이지가 1칸(큰 방은 2칸, 보스는 2칸) 찹니다.\n" +
                "· 게이지가 가득 차면 R로 쓸 수 있고, 쓰면 게이지가 비지만 권능은 남습니다.\n" +
                "· 다른 권능에 닿으면 바꿔 들고, 들고 있던 권능은 게이지와 함께 바닥에 남습니다.")
                .WithPicture(HudStatusArea,
                    new HelpCallout("교주의 권능 (R)", PowerCard, new Vector2(0.14f, 0.74f)),
                    new HelpCallout("권능 게이지\n가득 차면 R로 사용", PowerGauge, new Vector2(0.4f, 0.8f))),
            new HelpTopic("help-artifact", "아티팩트", "아티팩트",
                "아티팩트는 주우면 바로 효과가 생기는 아이템입니다. 따로 누를 키가 없습니다.\n\n" +
                "같은 아티팩트를 또 얻으면 겹쳐서 더 강해집니다. 지금까지 얻은 아티팩트와 효과는 일시정지(Esc) " +
                "화면에서 볼 수 있습니다.")
                .WithPicture(ArtifactArea,
                    new HelpCallout("가까이 가면 설명", ArtifactPopup, new Vector2(0.81f, 0.16f)),
                    new HelpCallout("주우면 바로 효과", ArtifactOnFloor, new Vector2(0.81f, 0.37f)),
                    new HelpCallout("일시정지(Esc)\n찾은 아티팩트", ArtifactPauseList, new Vector2(0.81f, 0.72f))),
            new HelpTopic("help-health", "체력", "체력과 피격",
                "왼쪽 위 하트가 체력입니다. 하트는 반 칸씩 줄어듭니다. 맞은 뒤 잠깐 무적이 되어 깜빡이는 동안에는 " +
                "다시 맞지 않습니다.\n\n" +
                "딸기맛 캡슐로 체력을 회복합니다. 체력이 모두 사라지면 모험이 끝납니다.\n\n" +
                "하트 아래 별은 SP입니다. 저학년 스킬(Space)을 쓸 때 1개씩 씁니다.")
                .WithPicture(HudStatusArea,
                    new HelpCallout("체력", Hearts, new Vector2(0.52f, 0.72f)),
                    new HelpCallout("잃은 체력", LostHeart, new Vector2(0.86f, 0.72f)),
                    new HelpCallout("SP", SpStars, new Vector2(0.3f, 0.82f))),
            new HelpTopic("help-resources", "재화", "재화",
                "<b>골드</b>: 상점에서 물건을 삽니다.\n" +
                "<b>열쇠</b>: 잠긴 방 문, 황금상자, 상점 문, 금고를 엽니다. 닿으면 1개를 자동으로 씁니다.\n" +
                "<b>폭탄</b>: F로 놓습니다.\n" +
                "<b>엘리프</b>: 모험이 끝나도 남는 재화입니다. 상점의 엘리프 상품과 상점 업그레이드에 씁니다.")
                .WithPicture(ResourcesArea, SheetLabels(ResourcesArea, 0.7f, "골드", "열쇠", "폭탄", "엘리프")),
            new HelpTopic("help-bomb", "폭탄", "폭탄",
                "F를 누르면 발밑에 폭탄을 놓습니다. 붉게 깜빡이는 점선 원이 폭발 범위이고, 0.75초 뒤 터집니다.\n\n" +
                "폭발은 적과 장애물에 피해를 주고 나도 맞으니 범위 밖으로 피하세요.")
                .WithPicture(BombArea,
                    new HelpCallout("놓은 폭탄\n0.75초 뒤 폭발", BombPlaced, new Vector2(0.3f, 0.86f)),
                    new HelpCallout("폭발", BombBlast, new Vector2(0.78f, 0.86f))),
            new HelpTopic("help-rooms", "방과 지도", "방과 지도",
                "방의 적을 모두 쓰러뜨리면 문이 열립니다. 방에 따라 적이 여러 웨이브로 나눠 나옵니다. 오른쪽 위 지도에 지나온 방과 특별한 방이 표시됩니다. " +
                "보물방·상점은 문이 잠겨 있으면 열쇠가 필요합니다.\n\n" +
                "<b>비밀방</b>: 층마다 지도에 없는 방이 하나 생길 수 있습니다. 벽 너머가 수상하다면 폭탄을 터뜨려 " +
                "보세요. 장애물을 부순 자리에 구덩이가 생겼다면 뛰어들어 볼 만합니다. 보물이 있을 수도, 수상한 " +
                "상인이나 세계수 교단의 누군가가 기다릴 수도 있습니다. 깊은 층에서는 뜻밖의 풍경을 만나기도 합니다.")
                .WithPicture(RoomsArea,
                    new HelpCallout("지도", RoomsMap, new Vector2(0.86f, 0.16f)),
                    new HelpCallout("문\n적을 다 잡으면 열림", RoomsDoor, new Vector2(0.18f, 0.88f)),
                    new HelpCallout("보물방 문", RoomsTreasureDoor, new Vector2(0.5f, 0.88f))),
            new HelpTopic("help-obstacles", "장애물", "장애물과 함정",
                "나무, 돌, 상자 같은 장애물은 공격이나 폭탄으로 부술 수 있고, 부수면 무언가 나오기도 합니다.\n\n" +
                "가시, 독 장판, 거미줄 같은 함정은 밟으면 피해를 입거나 느려집니다. 바닥을 잘 보고 피하세요.")
                .WithPicture(ObstaclesArea,
                    SheetLabels(ObstaclesArea, 0.68f, "나무", "돌", "빵 상자", "폭발 상자", "가시 함정")),
        };

        // Callout geometry for the pictures in ScreenshotFolder. Areas are fractions of the picture, label positions
        // fractions of the frame, both from the top-left corner (HelpCallout).
        // attack.png: a Play capture of 에르핀 firing to the right, 1100 x 420.
        private static readonly Rect AttackArea = new(0.03f, 0.04f, 0.94f, 0.7f);
        private static readonly Rect AttackPlayer = new(0.055f, 0.27f, 0.145f, 0.39f);
        private static readonly Rect AttackShots = new(0.29f, 0.4f, 0.425f, 0.16f);
        // artifact.png: an artifact on the floor with its description (top) over the pause list (bottom), 750 x 616.
        private static readonly Rect ArtifactArea = new(0.03f, 0.04f, 0.6f, 0.92f);
        private static readonly Rect ArtifactPopup = new(0.147f, 0.02f, 0.553f, 0.175f);
        private static readonly Rect ArtifactOnFloor = new(0.353f, 0.26f, 0.14f, 0.17f);
        private static readonly Rect ArtifactPauseList = new(0.02f, 0.53f, 0.96f, 0.45f);
        // rooms.png: a Play capture of the first room with the map, 1840 x 1025.
        private static readonly Rect RoomsArea = new(0.02f, 0.02f, 0.7f, 0.8f);
        private static readonly Rect RoomsMap = new(0.84f, 0.024f, 0.155f, 0.21f);
        private static readonly Rect RoomsDoor = new(0.014f, 0.385f, 0.068f, 0.21f);
        private static readonly Rect RoomsTreasureDoor = new(0.429f, 0.82f, 0.12f, 0.175f);
        // hud-status.png: the top-left HUD (power card, gauge, hearts, SP), 813 x 224.
        private static readonly Rect HudStatusArea = new(0.03f, 0.06f, 0.94f, 0.5f);
        private static readonly Rect PowerCard = new(0.052f, 0.18f, 0.137f, 0.67f);
        private static readonly Rect PowerGauge = new(0.212f, 0.18f, 0.04f, 0.65f);
        private static readonly Rect Hearts = new(0.27f, 0.22f, 0.5f, 0.32f);
        private static readonly Rect LostHeart = new(0.78f, 0.22f, 0.09f, 0.32f);
        private static readonly Rect SpStars = new(0.27f, 0.6f, 0.24f, 0.25f);
        // skill-slots.png: the Shift / Space / Q slots at the bottom right, 630 x 256.
        private static readonly Rect SkillSlotsArea = new(0.08f, 0.04f, 0.84f, 0.62f);
        private static readonly Rect SpellSlot = new(0.214f, 0.3f, 0.194f, 0.47f);
        private static readonly Rect LowSkillSlot = new(0.449f, 0.3f, 0.198f, 0.47f);
        private static readonly Rect HighSkillSlot = new(0.687f, 0.3f, 0.198f, 0.47f);
        // bomb.png: two Play captures side by side (1680 x 640), the placed bomb with its range and the explosion.
        private static readonly Rect BombArea = new(0.03f, 0.04f, 0.94f, 0.7f);
        private static readonly Rect BombPlaced = new(0.262f, 0.43f, 0.055f, 0.17f);
        private static readonly Rect BombBlast = new(0.7f, 0.2f, 0.2f, 0.62f);
        // resources.png / obstacles.png: artwork sheets, one piece per equal cell from left to right.
        private static readonly Rect ResourcesArea = new(0.06f, 0.08f, 0.88f, 0.55f);
        private static readonly Rect ObstaclesArea = new(0.03f, 0.1f, 0.94f, 0.5f);

        // One label under each cell of an artwork sheet, without a box.
        private static HelpCallout[] SheetLabels(Rect pictureArea, float labelY, params string[] names)
        {
            var notes = new HelpCallout[names.Length];
            float cell = 1f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var area = new Rect(cell * (i + 0.15f), 0.1f, cell * 0.7f, 0.8f);
                notes[i] = new HelpCallout(names[i], area,
                    new Vector2(pictureArea.x + pictureArea.width * cell * (i + 0.5f), labelY), outline: false);
            }
            return notes;
        }

        public static HelpCatalog SetupCatalog()
        {
            if (!AssetDatabase.IsValidFolder(CatalogFolder)) AssetDatabase.CreateFolder("Assets", "Help");
            HelpCatalog catalog = AssetDatabase.LoadAssetAtPath<HelpCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HelpCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            Undo.RecordObject(catalog, "Help-0 catalog");
            foreach (HelpTopic topic in DefaultTopics())
            {
                HelpTopic existing = catalog.Find(topic.Id);
                if (existing == null) catalog.Add(topic);
                else existing.AdoptPictureSettings(topic);
            }
            foreach (HelpTopic topic in catalog.Topics)
            {
                if (topic == null || topic.IsTextOnly) continue;
                // Loading first also turns a sliced import into one whole sprite, which drops a link to a slice.
                Sprite picture = LoadScreenshot(topic.Id);
                if (topic.Screenshot == null) topic.Screenshot = picture;
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Menu2HomeSetup.AddGlyphs(Glyphs(catalog));
            return catalog;
        }

        public static string ScreenshotPath(string topicId) =>
            $"{ScreenshotFolder}/{(ScreenshotFiles.TryGetValue(topicId, out string file) ? file : topicId)}.png";

        // A capture dropped in the folder is imported as a UI sprite and linked to its topic.
        private static Sprite LoadScreenshot(string topicId)
        {
            string path = ScreenshotPath(topicId);
            if (!File.Exists(path)) return null;
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType != TextureImporterType.Sprite ||
                 importer.spriteImportMode != SpriteImportMode.Single || importer.mipmapEnabled))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static string Glyphs(HelpCatalog catalog)
        {
            var text = new System.Text.StringBuilder();
            text.Append(ButtonLabel).Append(FrontendHelpView.ScreenTitle).Append(FrontendHelpView.MissingScreenshotLabel)
                .Append(StripTags(GameControls.StripText()));
            foreach (HelpTopic topic in catalog.Topics.Where(topic => topic != null))
            {
                text.Append(topic.TabLabel).Append(topic.Title).Append(StripTags(topic.DisplayBody));
                foreach (HelpCallout note in topic.Callouts.Where(note => note != null)) text.Append(note.Label);
            }
            return new string(text.ToString().Distinct().Where(c => !char.IsControl(c)).ToArray());
        }

        private static string StripTags(string value) => Regex.Replace(value ?? string.Empty, "<[^>]+>", string.Empty);

        // ---------- Home ----------

        private static void SetupHome(HelpCatalog catalog)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.ScenePath, OpenSceneMode.Single);
            FrontendHomeView home = FindSingle<FrontendHomeView>(scene);
            if (home.CodexButton == null)
                throw new InvalidOperationException("The 도감 button is missing. Run Setup Codex Screen first.");
            RectTransform homeMenu = home.CodexButton.transform.parent as RectTransform;
            if (homeMenu == null) throw new InvalidOperationException("The home menu parent is missing.");

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Help-0 Help Screen");

            FrontendHelpView view = BuildPanel(home.transform);
            Undo.RecordObject(view, "Configure help catalog");
            view.ConfigureCatalog(catalog);
            FrontendStartButton button = HomeButton(homeMenu, home.CodexButton.transform);
            Undo.RecordObject(home, "Configure help route");
            home.ConfigureHelp(button, view);
            // Menu-2 owns the home layout; with 도움말 it spaces six buttons and moves 크레딧 below the last one.
            Menu2HomeSetup.Apply(home);
            LinkNavigation(home);
            view.gameObject.SetActive(false);
            foreach (Component component in view.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            EditorUtility.SetDirty(home);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Week13FrontendSetup.ScenePath))
                throw new InvalidOperationException("FrontendScene save failed during Help-0 setup.");
            Undo.CollapseUndoOperations(group);
        }

        private static FrontendHelpView BuildPanel(Transform homeRoot)
        {
            RectTransform root = Node(homeRoot, PanelName, Vector2.zero, new Vector2(1920, 1080));
            root.SetAsLastSibling();
            Image fallback = Ensure<Image>(root.gameObject);
            fallback.sprite = null;
            fallback.color = new Color(0.035f, 0.055f, 0.095f, 1f);
            fallback.raycastTarget = true;
            // The library artwork goes under the panel at runtime (FrontendHomeView.AddArtwork); the dim stays above.
            Image dim = Ensure<Image>(Node(root, "Dim", Vector2.zero, new Vector2(1920, 1080)).gameObject);
            dim.sprite = null;
            dim.color = CodexScreenSetup.DimColor;
            dim.raycastTarget = false;
            dim.transform.SetSiblingIndex(0);

            Button back = BackButton(root);
            TMP_Text title = Label(root, "HelpTitle", FrontendHelpView.ScreenTitle, CodexScreenSetup.TitlePosition,
                CodexScreenSetup.TitleSize, CodexScreenSetup.TitleFontSize, Color.white, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.Bold;

            CodexScreenSetup.Glass(Node(root, "HelpTabPanel", TabPanelPosition, TabPanelSize),
                CodexScreenSetup.PanelRadius, raycast: false);
            (ScrollRect tabScroll, RectTransform tabContent) = CodexScreenSetup.Scroll(root, "HelpTabViewport",
                TabPanelPosition, TabViewportSize, TabGap, new RectOffset(20, 20, 10, 20));
            Button template = TabTemplate(tabContent);

            CodexScreenSetup.Glass(Node(root, "HelpContentPanel", ContentPanelPosition, ContentPanelSize),
                CodexScreenSetup.PanelRadius, raycast: false);
            (Image screenshot, GameObject placeholder, RectTransform frame, RectTransform calloutLayer,
                RectTransform calloutTemplate) = ScreenshotFrame(root);
            TMP_Text topicTitle = Label(root, "HelpTopicTitle", string.Empty, TopicTitlePosition, TopicTitleSize,
                TopicTitleFontSize, Color.white, TextAlignmentOptions.Left);
            topicTitle.fontStyle = FontStyles.Bold;
            (ScrollRect bodyScroll, RectTransform bodyContent) = CodexScreenSetup.Scroll(root, "HelpBodyViewport",
                BodyPosition, BodySize, 0f, new RectOffset(0, 12, 0, 12));
            TMP_Text body = Label(bodyContent, "Body", string.Empty, Vector2.zero,
                new Vector2(BodySize.x, BodyFontSize * 1.6f), BodyFontSize, CodexScreenSetup.DescriptionColor,
                TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.richText = true;
            body.lineSpacing = 10f;

            FrontendHelpView view = Ensure<FrontendHelpView>(root.gameObject);
            view.ConfigureControls(back, tabScroll, tabContent, template);
            view.ConfigureDetail(screenshot, placeholder, topicTitle, bodyScroll, body);
            view.ConfigureLayout(frame, calloutLayer, calloutTemplate, TopicTitlePosition, TextOnlyTitlePosition,
                new Rect(BodyPosition, BodySize), new Rect(TextOnlyBodyPosition, TextOnlyBodySize));
            return view;
        }

        private static Button BackButton(RectTransform root)
        {
            RectTransform rect = Node(root, "HelpBackButton", CodexScreenSetup.BackPosition, CodexScreenSetup.BackSize);
            Image image = CodexScreenSetup.Glass(rect, CodexScreenSetup.BackSize.y / 2f, raycast: true);
            Button button = Ensure<Button>(rect.gameObject);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = Colors();
            button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            Picture(rect, "ArrowIcon", MenuArtSetup.ArrowLeft, new Vector2(-3, 0), new Vector2(30, 42), Color.white)
                .raycastTarget = false;
            Pop(button);
            return button;
        }

        // The hidden tab the view copies once per topic.
        private static Button TabTemplate(RectTransform content)
        {
            RectTransform rect = Node(content, "Help Tab Template", Vector2.zero, TabSize);
            LayoutElement element = Ensure<LayoutElement>(rect.gameObject);
            element.preferredHeight = TabSize.y;
            element.minHeight = TabSize.y;
            Image image = CodexScreenSetup.Glass(rect, TabSize.y / 2f, raycast: true);
            image.color = FrontendHelpView.TabIdleColor;
            Button button = Ensure<Button>(rect.gameObject);
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = Colors();
            TMP_Text text = Label(rect, "Label", "조작", Vector2.zero, TabSize, TabFontSize, Color.white);
            text.fontStyle = FontStyles.Bold;
            Stretch(text.rectTransform);
            Pop(button);
            rect.gameObject.SetActive(false);
            return button;
        }

        // A rounded frame clipping the screenshot, with a "준비 중" card shown while a topic has no capture.
        private static (Image, GameObject, RectTransform, RectTransform, RectTransform) ScreenshotFrame(
            RectTransform root)
        {
            RectTransform frame = Node(root, "HelpScreenshotFrame", ScreenshotPosition, ScreenshotSize);
            Image back = Skin(frame.gameObject, MenuArtSetup.RoundedFill, new Color(0.02f, 0.03f, 0.07f, 0.85f));
            back.pixelsPerUnitMultiplier = 20f / ScreenshotRadius;
            Mask mask = Ensure<Mask>(frame.gameObject);
            mask.showMaskGraphic = true;

            RectTransform pictureRect = Node(frame, "Screenshot", Vector2.zero, Vector2.zero);
            Stretch(pictureRect);
            Image picture = Ensure<Image>(pictureRect.gameObject);
            picture.raycastTarget = false;
            picture.preserveAspect = true;
            picture.color = Color.white;

            RectTransform placeholder = Node(frame, "Placeholder", Vector2.zero, Vector2.zero);
            Stretch(placeholder);
            TMP_Text label = Label(placeholder, "Label", FrontendHelpView.MissingScreenshotLabel, Vector2.zero,
                ScreenshotSize, 30f, new Color(1f, 1f, 1f, 0.55f));
            Stretch(label.rectTransform);

            RectTransform layer = Node(frame, "Callouts", Vector2.zero, Vector2.zero);
            Stretch(layer);
            RectTransform template = CalloutTemplate(layer);

            RectTransform edge = Node(frame, "Edge", Vector2.zero, Vector2.zero);
            Stretch(edge);
            edge.SetAsLastSibling();
            Image ring = Skin(edge.gameObject, MenuArtSetup.RingRounded, CodexScreenSetup.EdgeColor);
            ring.pixelsPerUnitMultiplier = 20f / ScreenshotRadius;
            return (picture, placeholder.gameObject, frame, layer, template);
        }

        // The hidden note the view copies per callout: a line under an orange outline and an orange label.
        private static RectTransform CalloutTemplate(RectTransform layer)
        {
            RectTransform template = Node(layer, "Callout Template", Vector2.zero, Vector2.zero);
            Stretch(template);
            Image line = Ensure<Image>(Node(template, "Line", Vector2.zero, new Vector2(100, 4)).gameObject);
            line.sprite = null;
            line.color = FrontendHelpView.CalloutColor;
            line.raycastTarget = false;
            Image box = Skin(Node(template, "Box", Vector2.zero, new Vector2(100, 100)).gameObject,
                MenuArtSetup.RingRounded, FrontendHelpView.CalloutColor);
            box.pixelsPerUnitMultiplier = 20f / 18f;
            RectTransform labelRect = Node(template, "Label", Vector2.zero, new Vector2(160, 44));
            Image pill = Skin(labelRect.gameObject, MenuArtSetup.RoundedFill, FrontendHelpView.CalloutColor);
            pill.pixelsPerUnitMultiplier = 20f / 14f;
            TMP_Text text = Label(labelRect, "Text", "체력", Vector2.zero, new Vector2(160, 44), CalloutFontSize, Ink);
            Stretch(text.rectTransform);
            text.fontStyle = FontStyles.Bold;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.lineSpacing = -6f;
            line.transform.SetSiblingIndex(0);
            template.gameObject.SetActive(false);
            return template;
        }

        private static FrontendStartButton HomeButton(RectTransform homeMenu, Transform codexButton)
        {
            RectTransform rect = Node(homeMenu, HomeButtonName, Vector2.zero, Menu2HomeSetup.MenuButtonSize);
            Image image = Ensure<Image>(rect.gameObject);
            image.raycastTarget = true;
            FrontendStartButton button = Ensure<FrontendStartButton>(rect.gameObject);
            button.targetGraphic = image;
            Label(rect, "Label", ButtonLabel, Vector2.zero, Menu2HomeSetup.MenuButtonSize, 26f, Ink);
            // Right after 도감 in the hierarchy too, so the order reads the same as the screen.
            rect.SetSiblingIndex(codexButton.GetSiblingIndex() + 1);
            return button;
        }

        // 도감 → 도움말 → 설정 in the explicit home loop.
        private static void LinkNavigation(FrontendHomeView home)
        {
            Button[] menu = Menu2HomeSetup.HomeMenuButtons(home);
            int help = Array.IndexOf(menu, home.HelpButton);
            Button above = menu[help - 1], below = menu[help + 1];
            SetVertical(above, null, home.HelpButton);
            SetVertical(home.HelpButton, above, below);
            SetVertical(below, home.HelpButton, null);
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

        // ---------- Pause ----------

        private static void SetupPause()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GamePauseArtifactView pause = FindSingle<GamePauseArtifactView>(scene);
            RectTransform panel = pause.transform.Find(InGamePresentationSetup.PausePanelName) as RectTransform;
            if (panel == null) throw new InvalidOperationException("The pause panel is missing. Run the HUD setups first.");
            BuildPauseStrip(panel);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, Week13FrontendSetup.GameScenePath))
                throw new InvalidOperationException("Game Scene save failed during Help-0 setup.");
        }

        public static TMP_Text BuildPauseStrip(RectTransform panel)
        {
            RectTransform strip = Node(panel, PauseStripName, PauseStripPosition, PauseStripSize);
            Image back = Skin(strip.gameObject, MenuArtSetup.RoundedFill, PauseStripColor, fitHeight: PauseStripSize.y);
            back.raycastTarget = false;
            TMP_Text label = Label(strip, "Keys", GameControls.StripText(), Vector2.zero, PauseStripSize,
                PauseStripFontSize, Ink);
            Stretch(label.rectTransform);
            label.richText = true;
            foreach (Component component in strip.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            return label;
        }
    }
}
