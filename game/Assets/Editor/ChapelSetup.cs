using System;
using System.IO;
using System.Linq;
using TMPro;
using TrickalFanGame.Chapel;
using TrickalFanGame.Character;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Chapel-1: connects the 교단 (docs/plans/active/32-chapel-plan.md). It imports the chapel room art and the keeper artwork built
    // by docs/art-prompts/chapel-room-v1/build_unity_art.py, builds the ChapelRoom Prefab (keeper, prompt, speech
    // bubble, solid body, hurtbox), the ChapelDefinition, and the dialogue box in the Game HUD, and connects them to the
    // room assembler. Running it again changes nothing that is already in place.
    public static class ChapelSetup
    {
        public const string ArtFolder = "Assets/Art/Chapel";
        public const string DefinitionPath = "Assets/Chapel/chapel-definition.asset";
        public const string PrefabPath = "Assets/Prefabs/ChapelRoom.prefab";
        public const string ArtworkFolder = "Assets/Resources/UserArtwork/";
        public const string KeeperObjectName = "Chapel Keeper";
        public const string DialogueObjectName = "Dialogue";
        public const string NextIndicatorText = "▼";

        // The 교단 cut (docs/art-prompts/chapel-room-v1/build_unity_art.py uses the same numbers). Each door rect covers
        // its broken arch and the rubble on the floor; the center front strip spans the down door's columns.
        public static readonly (RoomDoorDirection Direction, string Name, RectInt Rect)[] DoorRects =
        {
            (RoomDoorDirection.Up, "up", new RectInt(690, 0, 292, 215)),
            (RoomDoorDirection.Down, "down", new RectInt(690, 700, 292, 241)),
            (RoomDoorDirection.Left, "left", new RectInt(55, 320, 235, 285)),
            (RoomDoorDirection.Right, "right", new RectInt(1385, 320, 232, 285)),
        };
        public const int ForegroundTop = 740;
        public const int ForegroundDoorLeft = 690;
        public const int ForegroundDoorRight = 982;

        // Standing on the floor emblem (source y≈455, the room center is 470.5).
        public static readonly Vector2 KeeperPosition = new(0f, 0.55f);
        public static readonly Vector2 KeeperTriggerSize = new(3.2f, 3.2f);
        public static readonly Vector2 KeeperBubbleTailTip = new(0f, 0.8f);
        public static readonly Vector2 HurtboxSize = new(0.9f, 1.2f);
        // 2026-12-01 Play 확인: the side doors pass the player at the hole's center (source x≈184; the village door
        // passes at ≈118, 98.25 px per unit).
        public const float SideInset = 0.7f;
        // The keeper never falls: every hit restores her, this is only room for the largest hit.
        public const float KeeperMaxHealth = 1000000f;

        // Reference frame 1920x1080 (2026-11-30 사용자 시안).
        public static readonly Vector2 BoxPosition = new(60f, -390f);
        public static readonly Vector2 BoxSize = new(1180f, 190f);
        public static readonly Color BoxColor = new(1f, 1f, 1f, 0.86f);
        public static readonly Vector2 PortraitPosition = new(-440f, -390f);
        public static readonly Vector2 PortraitSize = new(160f, 160f);
        public static readonly Vector2 NameTagPosition = new(-440f, -293f);
        public static readonly Vector2 NameTagSize = new(130f, 46f);
        public static readonly Color NameTagColor = new(0.08f, 0.07f, 0.09f, 0.95f);
        public static readonly Vector2 LinePosition = new(110f, -390f);
        public static readonly Vector2 LineSize = new(860f, 140f);
        public static readonly Color LineColor = new(0.17f, 0.15f, 0.21f, 1f);
        public static readonly Vector2 NextPosition = new(610f, -452f);

        public static readonly string[] KeeperArtworkKeys =
        {
            ChapelScript.NereArtworkKey, ChapelScript.SpeakyArtworkKey,
            ChapelScript.NereDialogueArtworkKey, ChapelScript.SpeakyDialogueArtworkKey,
            ChapelScript.NereHurtDialogueArtworkKey, ChapelScript.NereAngryDialogueArtworkKey,
        };

        [MenuItem("Trickal Fan Game/Chapel/Setup Chapel-1 Chapel")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Chapel-1 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ShopDecorSetup.ImportRoomArt(ArtFolder);
            ImportKeeperArtwork();
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Chapel-1 requires the Frontend TMP font.");
            EnsureGlyphs(font);

            ChapelRoom prefab = EnsurePrefab(font);
            ChapelDefinition definition = EnsureDefinition(prefab);
            if (!definition.TryValidate(out string error)) throw new InvalidOperationException(error);
            ConfigureScene(definition, font);
            AssetDatabase.SaveAssets();
            Debug.Log("Chapel-1 setup finished: chapel art, ChapelRoom Prefab, ChapelDefinition and the dialogue box " +
                      "are connected to the Game Scene.");
        }

        private static void ImportKeeperArtwork()
        {
            foreach (string key in KeeperArtworkKeys)
            {
                string path = ArtworkFolder + key + ".png";
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing chapel keeper artwork: " + path);
                bool matches = importer.textureType == TextureImporterType.Sprite &&
                               importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled &&
                               importer.alphaIsTransparency && importer.maxTextureSize == 2048 &&
                               importer.textureCompression == TextureImporterCompression.Uncompressed;
                if (matches) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        public static string RequiredGlyphs() => ChapelScript.AllText() + NextIndicatorText;

        private static void EnsureGlyphs(TMP_FontAsset font)
        {
            string required = RequiredGlyphs();
            if (font.HasCharacters(required)) return;
            if (!font.TryAddCharacters(required, out string missing))
                throw new InvalidOperationException("Missing Chapel-1 glyphs: " + missing);
            EditorUtility.SetDirty(font);
            if (font.material != null) EditorUtility.SetDirty(font.material);
            foreach (Texture2D atlas in font.atlasTextures) EditorUtility.SetDirty(atlas);
        }

        private static ChapelRoom EnsurePrefab(TMP_FontAsset font)
        {
            int pickupLayer = LayerMask.NameToLayer("Pickup");
            int bodyLayer = LayerMask.NameToLayer("Environment");
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            Sprite nere = AssetDatabase.LoadAssetAtPath<Sprite>(ArtworkFolder + ChapelScript.NereArtworkKey + ".png");
            if (pickupLayer < 0 || bodyLayer < 0 || enemyLayer < 0 || nere == null)
                throw new InvalidOperationException("Chapel-1 needs the Pickup, Environment and Enemy layers and 네르's art.");

            bool exists = File.Exists(PrefabPath);
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Chapel Room");
            try
            {
                ChapelRoom chapel = GetOrAdd<ChapelRoom>(root);
                GameObject keeperObject = Child(root.transform, KeeperObjectName);
                keeperObject.layer = pickupLayer;
                keeperObject.transform.localPosition = KeeperPosition;
                BoxCollider2D trigger = GetOrAdd<BoxCollider2D>(keeperObject);
                trigger.isTrigger = true;
                trigger.size = KeeperTriggerSize;
                trigger.offset = Vector2.zero;
                ChapelKeeper keeper = GetOrAdd<ChapelKeeper>(keeperObject);
                SerializedObject health = new(keeperObject.GetComponent<Health>());
                health.FindProperty("maxHealth").floatValue = KeeperMaxHealth;
                health.FindProperty("useHealthUnits").boolValue = false;
                health.ApplyModifiedPropertiesWithoutUndo();

                // Solid like the shopkeeper: the player's feet collide with the Environment layer.
                GameObject bodyObject = Child(keeperObject.transform, ChapelKeeper.BodyObjectName);
                bodyObject.layer = bodyLayer;
                bodyObject.transform.localPosition = Vector3.zero;
                CircleCollider2D body = GetOrAdd<CircleCollider2D>(bodyObject);
                body.isTrigger = false;
                body.radius = ShopKeeper.BodyRadius;
                body.offset = Vector2.zero;

                // Player attacks look for the Enemy layer; the keeper's root is not on it, so homing shots ignore her.
                GameObject hurtboxObject = Child(keeperObject.transform, ChapelKeeper.HurtboxObjectName);
                hurtboxObject.layer = enemyLayer;
                hurtboxObject.transform.localPosition = Vector3.zero;
                BoxCollider2D hurtbox = GetOrAdd<BoxCollider2D>(hurtboxObject);
                hurtbox.isTrigger = true;
                hurtbox.size = HurtboxSize;
                hurtbox.offset = Vector2.zero;

                GameObject portraitObject = Child(keeperObject.transform, ChapelKeeper.PortraitObjectName);
                portraitObject.transform.localPosition = Vector3.zero;
                SpriteRenderer portrait = GetOrAdd<SpriteRenderer>(portraitObject);
                portrait.sprite = nere;
                portrait.color = Color.white;
                portrait.sortingOrder = NpcPresentation.BodySortingOrder;
                float longerSide = Mathf.Max(nere.bounds.size.x, nere.bounds.size.y);
                portraitObject.transform.localScale = Vector3.one * (ChapelKeeper.PortraitWorldSize / longerSide);

                TextMeshPro prompt = Text(keeperObject.transform, "Prompt", font, new Vector2(0f, -1f), 3f,
                    new Color(0.9f, 0.98f, 1f, 1f));
                prompt.text = ChapelScript.TalkPrompt;
                prompt.gameObject.SetActive(false);
                NpcSpeechBubble bubble = NpcSpeechBubbleSetup.Ensure(keeperObject.transform, font,
                    KeeperBubbleTailTip, ChapelScript.NereGreeting);

                keeper.ConfigureVisuals(portrait, prompt, bubble);
                chapel.ConfigureKeeper(keeper);
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save " + PrefabPath);
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<ChapelRoom>();
        }

        private static ChapelDefinition EnsureDefinition(ChapelRoom prefab)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DefinitionPath));
            AssetDatabase.Refresh();
            ChapelDefinition definition = AssetDatabase.LoadAssetAtPath<ChapelDefinition>(DefinitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ChapelDefinition>();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }

            Sprite map = LoadArt("chapel-room-walled");
            int width = Mathf.RoundToInt(map.rect.width), height = Mathf.RoundToInt(map.rect.height);
            int top = ForegroundTop, left = ForegroundDoorLeft, right = ForegroundDoorRight;
            Undo.RecordObject(definition, "Configure Chapel-1 definition");
            definition.Configure(prefab, map,
                DoorRects.Select(door => new ShopDecorDefinition.DoorArt
                {
                    direction = door.Direction,
                    art = ShopDecorSetup.Place(LoadArt($"chapel-door-{door.Name}"), door.Rect),
                }).ToArray(),
                DoorRects.Select(door => new ShopDecorDefinition.DoorArt
                {
                    direction = door.Direction,
                    art = ShopDecorSetup.Place(LoadArt($"chapel-door-{door.Name}-closed"), door.Rect),
                }).ToArray(),
                ShopDecorSetup.Place(LoadArt("chapel-foreground-left"), new RectInt(0, top, left, height - top)),
                ShopDecorSetup.Place(LoadArt("chapel-foreground-center"),
                    new RectInt(left, top, right - left, height - top)),
                ShopDecorSetup.Place(LoadArt("chapel-foreground-right"),
                    new RectInt(right, top, width - right, height - top)),
                ShopDecorSetup.Place(LoadArt("chapel-door-down-front"),
                    new RectInt(left, top, right - left, height - top)),
                KeeperPosition, SideInset);
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static Sprite LoadArt(string name)
        {
            string path = $"{ArtFolder}/{name}.png";
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            return sprite != null ? sprite : throw new InvalidOperationException("Missing chapel art: " + path);
        }

        private static void ConfigureScene(ChapelDefinition definition, TMP_FontAsset font)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = MenuUiBuilder.FindSingle<RoomGraphAssembler>(scene);
            GameHudView hud = MenuUiBuilder.FindSingle<GameHudView>(scene);
            PlayerActionState actionState = MenuUiBuilder.FindSingle<PlayerActionState>(scene);
            RectTransform frame = hud.transform.Find("ReferenceFrame") as RectTransform;
            if (frame == null) throw new InvalidOperationException("Game HUD ReferenceFrame is missing.");

            GameDialogueView dialogue = EnsureDialogue(frame, font, actionState);
            Undo.RecordObject(assembler, "Configure Chapel-1");
            assembler.ConfigureChapel(definition, dialogue);
            EditorUtility.SetDirty(assembler);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Chapel-1 setup.");
        }

        private static GameDialogueView EnsureDialogue(RectTransform frame, TMP_FontAsset font,
            PlayerActionState actionState)
        {
            bool created = frame.Find(DialogueObjectName) == null;
            RectTransform root = MenuUiBuilder.Node(frame, DialogueObjectName, Vector2.zero, new Vector2(1920f, 1080f));
            // Above the HUD; the pause menu and result screens live on their own canvases.
            if (created) root.SetAsLastSibling();
            CanvasGroup group = MenuUiBuilder.Ensure<CanvasGroup>(root.gameObject);
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            RectTransform box = MenuUiBuilder.Node(root, "Box", BoxPosition, BoxSize);
            Image boxImage = MenuUiBuilder.Skin(box.gameObject, MenuArtSetup.RoundedFill, BoxColor, fitHeight: 60f);
            boxImage.raycastTarget = false;

            RectTransform portraitRect = MenuUiBuilder.Node(root, "Portrait", PortraitPosition, PortraitSize);
            Image portrait = MenuUiBuilder.Ensure<Image>(portraitRect.gameObject);
            portrait.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(
                ArtworkFolder + ChapelScript.NereDialogueArtworkKey + ".png");
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.color = Color.white;

            RectTransform tag = MenuUiBuilder.Node(root, "Name Tag", NameTagPosition, NameTagSize);
            Image tagImage = MenuUiBuilder.Skin(tag.gameObject, MenuArtSetup.RoundedFill, NameTagColor, fitHeight: 30f);
            tagImage.raycastTarget = false;
            TMP_Text name = MenuUiBuilder.Label(tag, "Name", ChapelScript.NereName, Vector2.zero, NameTagSize, 26f,
                Color.white);
            name.font = font;
            name.fontStyle = FontStyles.Bold;
            name.raycastTarget = false;

            TMP_Text line = MenuUiBuilder.Label(root, "Line", ChapelScript.NereIntro[0], LinePosition, LineSize, 34f,
                LineColor, TextAlignmentOptions.MidlineLeft);
            line.font = font;
            line.textWrappingMode = TextWrappingModes.Normal;
            line.overflowMode = TextOverflowModes.Overflow;
            line.raycastTarget = false;

            TMP_Text next = MenuUiBuilder.Label(root, "Next", NextIndicatorText, NextPosition, new Vector2(40f, 40f),
                26f, new Color(0.45f, 0.42f, 0.5f, 1f));
            next.font = font;
            next.raycastTarget = false;

            GameDialogueView view = MenuUiBuilder.Ensure<GameDialogueView>(root.gameObject);
            view.Configure(group, portrait, name, line, next.gameObject, actionState);
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            return view;
        }

        private static TextMeshPro Text(Transform parent, string name, TMP_FontAsset font, Vector2 position,
            float size, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject textObject = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(TextMeshPro));
            textObject.transform.SetParent(parent, false);
            TextMeshPro text = textObject.GetComponent<TextMeshPro>();
            text.font = font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = color;
            text.sortingOrder = 4;
            RectTransform rect = (RectTransform)textObject.transform;
            rect.localPosition = position;
            rect.sizeDelta = new Vector2(4f, 1.4f);
            rect.localScale = Vector3.one;
            return text;
        }

        private static GameObject Child(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            GameObject created = new(name);
            created.transform.SetParent(parent, false);
            return created;
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }
    }
}
