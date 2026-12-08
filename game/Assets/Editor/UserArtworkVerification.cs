using System;
using System.Linq;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Editor
{
    public static class UserArtworkVerification
    {
        [MenuItem("Trickal Fan Game/Artwork/Verify User Artwork")]
        public static void Verify()
        {
            string[] paths = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/UserArtwork" })
                .Select(AssetDatabase.GUIDToAssetPath).ToArray();
            // No total count: each feature below requires its own artwork by key, so adding PNGs never breaks this check.
            Require(paths.Length > 0, "No supplied artwork found under Assets/Resources/UserArtwork.");
            foreach (string path in paths)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                Require(sprite != null, "Missing Sprite import: " + path);
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Require(!importer.mipmapEnabled && importer.alphaIsTransparency &&
                    importer.spriteImportMode == SpriteImportMode.Single,
                    "Artwork must use single sprites, transparent alpha, and no mipmaps: " + path);
            }
            Shader shader = Resources.Load<Shader>("UserArtwork/ItemArtwork");
            Require(shader != null && !ShaderUtil.ShaderHasError(shader), "Artwork shader failed compilation.");
            Require(UserArtwork.Load(TrickalFanGame.Frontend.FrontendHomeView.HomeArtworkKey) != null &&
                UserArtwork.Load(TrickalFanGame.Frontend.FrontendHomeView.LibraryArtworkKey) != null,
                "Menu backgrounds must be available for home/settings/credits and character selection/skill upgrade.");
            Require(UserArtwork.Load("goldi") != null,"Goldi artwork must be available for the Goldi shop (Shop-1).");
            Require(UserArtwork.Load(TrickalFanGame.Resource.RunResourcePickup.GoldArtworkKey) != null,
                "Gold pickup artwork must be available for the floor gold pickup.");
            Require(UserArtwork.Load(TrickalFanGame.Resource.PermanentElif.ArtworkKey) != null,
                "Permanent elif artwork must be available for the converted floor pickup and the HUD (Elif-2).");
            Require(UserArtwork.HudIcon(3) != null &&UserArtwork.HudIcon(3) == UserArtwork.Load("erpin-high-grade"),
                "High-grade HUD icon must use the supplied Erpin artwork.");
            for (int i = 0; i < 3; i++)
            {
                Sprite icon = UserArtwork.HudIcon(i);
                Sprite sheet = UserArtwork.Load("hud-icons");
                Require(icon != null && icon.rect.width == sheet.texture.width / 2f &&
                    icon.rect.height == sheet.texture.height / 2f,
                    "HUD icon must be one of four equal quadrants of the supplied sheet.");
            }
            GameObject root = new("Artwork verification", typeof(RectTransform), typeof(Image));
            try
            {
                Image image = root.GetComponent<Image>();
                int linked = 0, powers = 0;
                foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { "Assets/Items" }))
                {
                    ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                    if (UserArtwork.Load(item.ItemId) == null) continue;
                    Require(UserArtwork.Apply(image, item) && image.color == Color.white &&
                        image.material.GetFloat("_Card") == (item.Kind == ItemKind.Artifact ? 0f : 1f) &&
                        image.material.GetColor("_FrameColor") == UserArtwork.FrameColor(item.Rarity),
                        "Artwork must retain its colors and the correct frame style and rarity colour: " + item.ItemId);
                    linked++;
                    if (item.Kind == ItemKind.Active) powers++;
                }
                // Battery-0 (2026-12-02): 마도공학배터리 joined as the 81st, Reroll-0 리스티의 게임 컨트롤러 as the 82nd,
                // Magic-1 롤렛의 마술도구 as the 83rd, FakeMagic-0 앨리스의 가짜마법 as the 84th, Luck-1 우이의 네잎클로버
                // and 빛바랜 꽃 as the 85th and 86th, Luck-2 행복해져라~ as the 87th, Honey-1 베니의 꿀단지 as the 88th,
                // Drone-0 엘레나의 강화드론 as the 89th, Pistol-0 시스트의 권총 and Shotgun-0 엘프식 산탄총 as the 90th and 91st.
                Require(linked == 91, "Expected 91 existing item definitions with supplied artwork; got " + linked);
                // Every 교주의 권능 has its own rectangular card artwork.
                Require(powers == 6, "Expected all six 권능 to have supplied artwork; got " + powers);
                Require(!UserArtwork.Apply(image, (ItemDefinition)null) && image.sprite == null && image.material == Graphic.defaultGraphicMaterial,
                    "An empty slot must clear the previous artwork and material.");
                foreach (string name in new[] { "HealthPickup", "SPPickup" })
                {
                    GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/" + name + ".prefab");
                    SpriteRenderer display = prefab.GetComponentInChildren<SpriteRenderer>();
                    string key = name == "HealthPickup" ? "hp-pickup" : "sp-pickup";
                    Require(display.sprite == UserArtwork.Load(key) && display.color == Color.white,
                        name + " must use the supplied capsule, including in the shop.");
                }
                Debug.Log("User artwork verification passed: " + paths.Length + " PNGs, menu backgrounds, Goldi shopkeeper, gold pickup, permanent elif, 91 item illustrations (six 권능 cards), four HUD icons including Erpin high grade, capsule prefabs and frame shader.");
                CapturePreview();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void CapturePreview()
        {
            GameObject cameraObject = new("Artwork preview camera", typeof(Camera));
            GameObject canvasObject = new("Artwork preview canvas", typeof(RectTransform), typeof(Canvas));
            RenderTexture target = new(1600, 1000, 24);
            Texture2D capture = new(1600, 1000, TextureFormat.RGBA32, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                Camera camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 500;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.07f, 0.08f, 0.14f);
                camera.targetTexture = target;
                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = camera;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(1600, 1000);
                Image background = PreviewImage(canvas.transform, "Home", Vector2.zero, new Vector2(1600,1000));
                background.sprite = UserArtwork.Load("home-background");
                background.color = new Color(0.6f,0.6f,0.6f,1);
                string[] keys = { "single-spell-random-coin", "single-spell-afterimage", "single-spell-decisive-strike",
                    "single-spell-aroma-therapy", "single-spell-membership-card", "single-spell-meditation-time",
                    "artifact-levi-dagger", "artifact-greed-ring", "artifact-sylla-wind-arrow",
                    "item-02", "item-13", "artifact-explosive-muffin" };
                for (int i = 0; i < keys.Length; i++)
                {
                    Image image = PreviewImage(canvas.transform, keys[i],
                        new Vector2(-610 + i % 6 * 244, i < 6 ? 335 : 85), new Vector2(204,204));
                    image.sprite = UserArtwork.Load(keys[i]);
                    image.preserveAspect = true;
                    image.material = UserArtwork.ItemMaterial(i < 6);
                }
                for (int i = 0; i < 4; i++)
                    UserArtwork.Apply(PreviewImage(canvas.transform,"HUD " + i,
                        new Vector2(-450 + i*220,-205),new Vector2(150,150)),UserArtwork.HudIcon(i));
                UserArtwork.Apply(PreviewImage(canvas.transform,"Sist",new Vector2(630,-235),new Vector2(240,320)),UserArtwork.Load("sist"));
                UserArtwork.Apply(PreviewImage(canvas.transform,"HP pickup",new Vector2(-310,-390),new Vector2(100,100)),UserArtwork.Load("hp-pickup"));
                UserArtwork.Apply(PreviewImage(canvas.transform,"SP pickup",new Vector2(-100,-390),new Vector2(100,100)),UserArtwork.Load("sp-pickup"));
                UserArtwork.Apply(PreviewImage(canvas.transform,"Gold pickup",new Vector2(110,-390),new Vector2(100,100)),UserArtwork.Load(TrickalFanGame.Resource.RunResourcePickup.GoldArtworkKey));
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                capture.ReadPixels(new Rect(0,0,1600,1000),0,0);
                capture.Apply();
                System.IO.File.WriteAllBytes(Application.dataPath + "/../Logs/user-artwork-preview.png",capture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(canvasObject);
                UnityEngine.Object.DestroyImmediate(capture);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static Image PreviewImage(Transform parent, string name, Vector2 position, Vector2 size)
        {
            GameObject child = new(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = child.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
    }
}
