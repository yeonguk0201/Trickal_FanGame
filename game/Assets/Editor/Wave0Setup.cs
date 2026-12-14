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
    public static class Wave0Setup
    {
        public const string BannerName = "Wave Banner";
        public const string LabelName = "Wave Label";
        // Above the floor name banner (y 150~310 of the 1920×1080 frame), clear of the hearts and the minimap.
        public static readonly Vector2 BannerPosition = new(0, 392);
        public static readonly Vector2 BannerSize = new(380, 90);
        private const string MaterialPath = "Assets/Fonts/Wave Sprout.mat";
        private const string LeafPath = "Assets/Resources/UserArtwork/run-result-level-up-leaf.png";
        private const string StarPath = "Assets/Art/UI/Shop/shop-star.png";
        public const string RequiredGlyphs = "WAVE 0123456789/";

        [MenuItem("Trickal Fan Game/Menu/Setup Wave-0 Wave Banner")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Wave-0 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            GameHudView[] huds = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<GameHudView>(true)).ToArray();
            if (huds.Length != 1)
                throw new InvalidOperationException($"Game Scene requires exactly one GameHudView; found {huds.Length}.");
            RectTransform frame = huds[0].transform.Find("ReferenceFrame") as RectTransform;
            if (frame == null) throw new InvalidOperationException("Game HUD ReferenceFrame is missing.");
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Frontend TMP font is missing.");
            if (!font.HasCharacters(RequiredGlyphs) && !font.TryAddCharacters(RequiredGlyphs, out string missing))
                throw new InvalidOperationException("Missing Wave-0 banner glyphs: " + missing);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Wave-0 Wave Banner");

            RectTransform banner = Rect(frame, BannerName, BannerPosition, BannerSize);
            banner.localScale = new Vector3(GameWaveBannerView.BannerScale, GameWaveBannerView.BannerScale, 1);
            if (banner.TryGetComponent(out Image background)) Undo.DestroyObjectImmediate(background);
            CanvasGroup canvasGroup = Component<CanvasGroup>(banner.gameObject);
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            // The preview uses top-left coordinates and clockwise angles.
            Pair(banner, "Leaf", LeafPath, 159, 11, 53, 51, 3);
            Pair(banner, "Star", StarPath, 146, -28, 28, 30, 7);
            Pair(banner, "Spark", StarPath, 171, -17, 14, 16, 0);

            // Exported at 3x from the approved layout, including outline and drop shadow.
            Sprite[] numbers = Enumerable.Range(1, 9).Select(n => Artwork("current-" + n)).ToArray();
            Sprite[] counts = Enumerable.Range(1, 9).Select(n => Artwork("total-" + n)).ToArray();
            RectTransform title = Rect(banner, LabelName, new(-57.12f, -2), new(184, 96));
            if (title.TryGetComponent(out TextMeshProUGUI oldTitle)) Undo.DestroyObjectImmediate(oldTitle);
            title.localRotation = Quaternion.Euler(0, 0, 5);
            Image word = Component<Image>(title.gameObject);
            word.sprite = Artwork("title");
            word.raycastTarget = false;

            Material ink = SproutMaterial(font.material);
            var total = Fallback(banner, "Wave Total", "/2", new(113, -4), 44.37f, 51,
                new Color32(246, 255, 188, 255));
            total.rectTransform.localRotation = Quaternion.Euler(0, 0, 5);
            RectTransform holder = Rect(banner, "Number Tilt", new(57.63f, 0), new(40, 71.32f));
            holder.localRotation = Quaternion.Euler(0, 0, 5);
            var number = Fallback(holder, "Wave Current", "1", Vector2.zero, 67.32f, 40,
                new Color32(255, 218, 71, 255));
            number.rectTransform.pivot = new Vector2(0.5f, GameWaveBannerView.NumberPivotY);
            number.rectTransform.localRotation = Quaternion.identity;
            holder.SetAsLastSibling();
            GameWaveBannerView view = Component<GameWaveBannerView>(banner.gameObject);
            view.Configure(canvasGroup, word, number, total, Plate(number, numbers[0]), Plate(total, counts[1]),
                numbers, counts);

            // B layout uses 1920x1080 screen coordinates independently of the enlarged title.
            RectTransform row = Rect(banner, "Countdown", Vector2.zero, new(380, 300));
            row.localScale = Vector3.one / GameWaveBannerView.BannerScale;
            CanvasGroup rowGroup = Component<CanvasGroup>(row.gameObject);
            rowGroup.interactable = rowGroup.blocksRaycasts = false;
            CountdownImage("Caption", "caption", -36, -101, 260);
            CountdownImage("Clock", "clock", 132, -102, 88);
            Image gauge = CountdownImage("Ring", "ring", 132, -102, 88);
            gauge.type = Image.Type.Filled;
            gauge.fillMethod = Image.FillMethod.Radial360;
            gauge.fillOrigin = (int)Image.Origin360.Top;
            gauge.fillClockwise = true;
            gauge.fillAmount = 1;
            Image digit = CountdownImage("Seconds", "3", 132, -102, 88);
            view.ConfigureCountdown(rowGroup, gauge, digit, Enumerable.Range(1, TrickalFanGame.Room.RoomController.WaveCountdownSeconds)
                .Select(n => Artwork("countdown-" + n)).ToArray());

            Image CountdownImage(string name, string asset, float x, float y, float width)
            {
                var rect = Rect(row, name, new(x, y), new(width, 88));
                Image image = Component<Image>(rect.gameObject);
                image.sprite = Artwork("countdown-" + asset);
                image.raycastTarget = false;
                return image;
            }

            Image Plate(TMP_Text parent, Sprite sprite)
            {
                var rect = Rect(parent.transform, "Artwork", Vector2.zero, new(90, 96));
                var image = Component<Image>(rect.gameObject);
                image.sprite = sprite;
                image.raycastTarget = false;
                return image;
            }

            TextMeshProUGUI Fallback(Transform parent, string name, string value, Vector2 pos,
                float size, float width, Color color)
            {
                RectTransform rect = Rect(parent, name, pos, new(width, size + 4));
                var text = Component<TextMeshProUGUI>(rect.gameObject);
                text.enabled = false;
                text.font = font;
                text.fontSharedMaterial = ink;
                text.text = value;
                text.fontSize = size;
                text.fontStyle = FontStyles.Bold;
                text.alignment = TextAlignmentOptions.Center;
                text.color = color;
                text.raycastTarget = false;
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Overflow;
                return text;
            }

            // Under the pause overlay, which must stay last.
            banner.SetAsLastSibling();
            Transform pauseOverlay = frame.Find(Week13Hud3CSetup.OverlayName);
            if (pauseOverlay != null) pauseOverlay.SetAsLastSibling();

            foreach (Component component in banner.GetComponentsInChildren<Component>(true))
                EditorUtility.SetDirty(component);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Wave-0 setup.");
            Undo.CollapseUndoOperations(group);
            Debug.Log("Wave-0 setup complete: the Game HUD shows WAVE n/m when a wave of a multi-wave room begins.");
        }

        private static Sprite Artwork(string name)
        {
            string path = "Assets/Art/UI/Wave/wave-" + name + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing banner art: " + path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.alphaIsTransparency || importer.mipmapEnabled ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path)
                ?? throw new InvalidOperationException("Invalid banner sprite: " + path);
        }

        private static void Pair(Transform parent, string name, string path, float x, float y,
            float width, float height, float angle)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path)
                ?? throw new InvalidOperationException("Missing Wave-0 sprite: " + path);
            for (int side = -1; side <= 1; side += 2)
            {
                RectTransform rect = Rect(parent, name + (side < 0 ? " Left" : " Right"),
                    new(side * x, -y), new(width, height));
                rect.localScale = new Vector3(side, 1, 1);
                rect.localRotation = Quaternion.Euler(0, 0, -side * angle);
                Image image = Component<Image>(rect.gameObject);
                image.sprite = sprite;
                var shadow = Component<UnityEngine.UI.Shadow>(rect.gameObject);
                shadow.effectDistance = new Vector2(0, -5);
                shadow.effectColor = new Color32(50, 26, 57, 112);
                image.raycastTarget = false;
            }
        }

        private static Material SproutMaterial(Material source)
        {
            Material ink = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (ink == null)
            {
                ink = new Material(source) { name = "Wave Sprout" };
                AssetDatabase.CreateAsset(ink, MaterialPath);
            }
            else
            {
                Undo.RecordObject(ink, "Configure wave outline");
                ink.CopyPropertiesFromMaterial(source);
            }
            Color green = new Color32(25, 57, 35, 255);
            ink.EnableKeyword("OUTLINE_ON");
            ink.SetColor("_OutlineColor", green);
            ink.SetFloat("_OutlineWidth", 0.83f);
            ink.SetFloat("_FaceDilate", 0.72f);
            ink.DisableKeyword("UNDERLAY_ON");
            ShaderUtilities.UpdateShaderRatios(ink);
            EditorUtility.SetDirty(ink);
            return ink;
        }

        private static T Component<T>(GameObject owner) where T : Component
        {
            T component = owner.GetComponent<T>();
            if (component == null) component = Undo.AddComponent<T>(owner);
            else Undo.RecordObject(component, "Configure " + typeof(T).Name);
            return component;
        }

        private static RectTransform Rect(Transform parent, string name, Vector2 position, Vector2 size)
        {
            Transform existing = parent.Find(name);
            RectTransform rect = existing != null ? existing as RectTransform : null;
            if (existing != null && rect == null) throw new InvalidOperationException(name + " requires RectTransform.");
            if (rect == null)
            {
                rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                Undo.RegisterCreatedObjectUndo(rect.gameObject, "Create " + name);
                rect.SetParent(parent, false);
            }

            Undo.RecordObject(rect, "Layout " + name);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one;
            return rect;
        }
    }
}
