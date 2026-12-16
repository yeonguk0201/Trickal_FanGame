using System;
using System.IO;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Battery-1 (plan 33 §3.3): the 권능 battery, a pushable floor pickup that adds one charge (base gauge first, then
    // the 마도공학배터리 overcharge) and stays on the floor without a 권능 or at a full gauge. It joins four sources at
    // the plan's starting rates: a normal chest holds one 10% of the time, the basic breakable obstacle drops one 2.4%
    // of the time (its other drops keep their 3%), an elite's guaranteed drop has it as a candidate, and the shop sells
    // it as a consumable. The rates live here; the older setups that build the same assets read them. Re-running
    // updates the same Prefab and assets in place and keeps their GUIDs.
    public static class Battery1PowerBatterySetup
    {
        public const string PrefabPath = "Assets/Prefabs/PowerBatteryPickup.prefab";
        public const string SpritePath = "Assets/Resources/UserArtwork/" + PowerBatteryPickup.ArtworkKey + ".png";
        // The user artwork (배터리팩, 1254 px) at the heart and SP capsules' 2000 pixels per unit.
        public const float SpritePixelsPerUnit = 2000f;
        public const int ChargeAmount = PowerBatteryPickup.DefaultChargeAmount;

        public const float NormalChestChance = 0.1f;
        // Week18Obstacle1Setup: the basic obstacle table rose from 3% to 5.4% with the battery. Drop-1 (2026-12-16) cut
        // the battery to 15% of the drops (150 of 1000), about 0.81% of breaks.
        public const int ObstacleBatteryWeight = 150;
        public const float ObstacleBatteryChance = 0.0081f;
        // Beside the 100 of the other elite candidates: about 9% of elite drops.
        public const int EliteBatteryWeight = 10;
        public const int ShopPrice = 5;

        [MenuItem("Trickal Fan Game/Power/Setup Battery-1 Power Battery Drops")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Battery-1 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Battery-1 Power Battery Drops");

            EnsurePrefab();
            Week18Obstacle1Setup.EnsureDropTable();
            Week17Resource3Setup.EnsureTable(Week27Variant0Setup.EliteDropTablePath, 1f,
                Drop0DropRateSetup.EliteKillDropWeights.Select(entry => (entry.DropId, entry.Weight)).ToArray(),
                "Configure Battery-1 elite drop table");
            ConfigureChestTable();
            Week20Special4Setup.EnsureCatalog();
            EnsureShopGlyphs();

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log($"Battery-1 setup complete: the 권능 battery drops from normal chests {NormalChestChance:P0}, " +
                      $"basic obstacles {ObstacleBatteryChance:P1}, elite drops (weight {EliteBatteryWeight}) and " +
                      $"sells in shops for {ShopPrice} gold.");
        }

        public static PowerBatteryPickup EnsurePrefab()
        {
            int pickupLayer = LayerMask.NameToLayer(HealthPickup.LayerName);
            if (pickupLayer < 0)
                throw new InvalidOperationException($"Layer '{HealthPickup.LayerName}' is missing from the Tag Manager.");
            Sprite sprite = EnsureSprite();

            bool exists = File.Exists(PrefabPath);
            GameObject root = exists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Power Battery Pickup");
            try
            {
                Configure(root, sprite, pickupLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException($"Could not save {PrefabPath}.");
            }
            finally
            {
                if (exists) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }

            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).GetComponent<PowerBatteryPickup>();
        }

        private static Sprite EnsureSprite()
        {
            if (!File.Exists(SpritePath)) throw new InvalidOperationException($"Battery artwork is missing at {SpritePath}.");
            if (AssetImporter.GetAtPath(SpritePath) is not TextureImporter importer)
            {
                AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
                importer = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
            }

            if (importer == null) throw new InvalidOperationException($"{SpritePath} is not a texture.");
            if (importer.textureType != TextureImporterType.Sprite ||
                importer.spriteImportMode != SpriteImportMode.Single ||
                !Mathf.Approximately(importer.spritePixelsPerUnit, SpritePixelsPerUnit) ||
                !importer.alphaIsTransparency || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = SpritePixelsPerUnit;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
            return sprite != null ? sprite : throw new InvalidOperationException($"{SpritePath} did not import as a sprite.");
        }

        // The heart's body (Resource-0): the same scale, mass, damping and collider, so it pushes the same way.
        private static void Configure(GameObject root, Sprite sprite, int pickupLayer)
        {
            root.layer = pickupLayer;
            root.transform.localScale = Vector3.one * Week17Resource0Setup.PickupScale;

            SpriteRenderer renderer = GetOrAdd<SpriteRenderer>(root);
            renderer.sprite = sprite;
            renderer.color = Color.white;
            renderer.sortingOrder = TrickalFanGame.Player.PlayerMovement.AboveBodySortingOrder;

            Rigidbody2D body = GetOrAdd<Rigidbody2D>(root);
            body.bodyType = RigidbodyType2D.Dynamic;
            body.gravityScale = 0f;
            body.mass = Week17Resource0Setup.PickupMass;
            body.linearDamping = Week17Resource0Setup.PickupLinearDamping;
            body.freezeRotation = true;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.sleepMode = RigidbodySleepMode2D.NeverSleep;

            CircleCollider2D collider = GetOrAdd<CircleCollider2D>(root);
            collider.isTrigger = false;
            collider.radius = sprite.bounds.extents.x * 0.8f;
            collider.offset = Vector2.zero;

            PowerBatteryPickup pickup = GetOrAdd<PowerBatteryPickup>(root);
            SerializedObject serialized = new(pickup);
            serialized.FindProperty("chargeAmount").intValue = ChargeAmount;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // Keeps every other chest setting and only sets the normal chest battery.
        private static void ConfigureChestTable()
        {
            ChestContentTable table = AssetDatabase.LoadAssetAtPath<ChestContentTable>(
                Week22Chest1Setup.ChestContentTablePath);
            if (table == null)
                throw new InvalidOperationException($"Run Chest-1 setup first: {Week22Chest1Setup.ChestContentTablePath}.");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (table.PowerBatteryPrefab == prefab && Mathf.Approximately(table.NormalBatteryChance, NormalChestChance))
                return;
            Undo.RecordObject(table, "Configure Battery-1 chest battery");
            table.ConfigurePowerBattery(prefab, NormalChestChance);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Battery-1 built an invalid chest content table. {error}");
            EditorUtility.SetDirty(table);
        }

        public static string ShopText => ShopDisplayName + TrickalFanGame.Frontend.ShopView.DescribeConsumable(
            PowerBatteryPickup.DropId);

        public const string ShopDisplayName = "배터리팩";

        private static void EnsureShopGlyphs()
        {
            TMPro.TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Battery-1 requires the Frontend TMP font.");
            if (font.HasCharacters(ShopText)) return;
            if (!font.TryAddCharacters(ShopText, out string missing))
                throw new InvalidOperationException("Missing Battery-1 glyphs: " + missing);
            EditorUtility.SetDirty(font);
            if (font.material != null) EditorUtility.SetDirty(font.material);
            foreach (Texture2D atlas in font.atlasTextures) EditorUtility.SetDirty(atlas);
        }

        private static T GetOrAdd<T>(GameObject target) where T : Component
        {
            T component = target.GetComponent<T>();
            return component != null ? component : target.AddComponent<T>();
        }
    }
}
