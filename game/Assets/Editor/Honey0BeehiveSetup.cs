using System;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Honey-0 (35번 §2.1, D7): 벌집, a fixed obstacle kind the user places in a room Layout with 'H'. It is in no
    // seeded variant table. Every counted hit releases one 쥬비, the fifth hit breaks it, and breaking it always
    // leaves one heart or SP pickup. It rolls 베니의 꿀단지 on its own at 15% (luck applies); until Honey-1 adds the
    // artifact the slot stays empty. Adds the user's beehive drawing to the artwork catalog with its display Prefab.
    // Re-running updates the same assets and keeps their GUIDs; Scenes, the 쥬비 Prefab and rooms are untouched.
    public static class Honey0BeehiveSetup
    {
        public const string VariantId = "beehive";
        public const string DisplayName = "벌집";
        public const char LayoutSymbol = 'H';
        public const string ArtworkId = "obstacle-" + VariantId;
        public const int RequiredHits = 5;
        public const int JyubiPerHit = 1;
        // D20: rarer than Mayo's collection box (25%), commoner than a vault (5%); hives are few because the user
        // places each one.
        public const float HoneyPotChance = 0.15f;
        // Honey-1 creates the artifact under this stable ID; the setup links it once it exists.
        public const string HoneyPotItemId = "artifact-beni-honey-pot";
        public static readonly (string dropId, int weight)[] DropWeights = { ("heart", 50), ("sp", 50) };
        public static readonly Color IntactColor = new(1f, 0.82f, 0.45f);
        public static readonly Color CrackedColor = new(0.55f, 0.38f, 0.14f);

        public static string VariantPath => $"{Week20Obstacle4Setup.VariantFolder}/{VariantId}.asset";
        public static string DropTablePath => $"{Week17Resource3Setup.DropTableFolder}/obstacle-{VariantId}-drop-table.asset";

        public static string[] CreatedAssetPaths() => new[] { VariantPath, DropTablePath };

        [MenuItem("Trickal Fan Game/Items/Setup Honey-0 Beehive")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Honey-0");
            AssetDatabase.Refresh();
            FairyKingdomArtworkCatalog catalog = FairyKingdomArtworkSetup.RefreshCatalog();
            FairyKingdomArtworkSetup.BuildDisplayPrefab(catalog, ArtworkId);
            ObstacleVariantDefinition variant = EnsureVariant();
            AssetDatabase.SaveAssets();
            Debug.Log($"Honey-0 ready: {VariantPath} ({RequiredHits} hits, {JyubiPerHit} 쥬비 per hit, one heart or " +
                      $"SP on break, 꿀단지 {HoneyPotChance:P0} " +
                      (variant.FeaturedArtifact != null ? "linked" : "slot empty until Honey-1") +
                      $"). Place it with '{LayoutSymbol}' in a room Layout or from the development panel (F1) → " +
                      "— Obstacle — → Place beehive.");
        }

        public static ObstacleVariantDefinition EnsureVariant()
        {
            ResourceDropTable dropTable = Week17Resource3Setup.EnsureTable(DropTablePath, 1f, DropWeights,
                "Configure beehive drops");
            GameObject jyubi = AssetDatabase.LoadAssetAtPath<GameObject>(Week23Enemy6Setup.PrefabPath);
            ItemPickup artifactPickup = AssetDatabase.LoadAssetAtPath<GameObject>(Week22Flight0Setup.ArtifactPickupPrefabPath)
                ?.GetComponent<ItemPickup>();
            if (jyubi == null || artifactPickup == null)
                throw new InvalidOperationException("Honey-0 needs the Enemy-6 쥬비 Prefab and the artifact pickup Prefab.");
            ItemDefinition honeyPot = AssetDatabase.LoadAssetAtPath<ItemDefinition>(
                ArtifactSetupUtility.ItemPath(HoneyPotItemId));

            ObstacleVariantDefinition variant = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(VariantPath);
            if (variant == null)
            {
                variant = ScriptableObject.CreateInstance<ObstacleVariantDefinition>();
                AssetDatabase.CreateAsset(variant, VariantPath);
            }

            Undo.RecordObject(variant, "Configure beehive obstacle variant");
            variant.Configure(VariantId, RequiredHits, dropTable, IntactColor, CrackedColor);
            variant.ConfigureBreakAndDrops(ObstacleBreakRule.Hits, 1);
            variant.ConfigureExplosion(0f, 0f, Week23Obstacle5Setup.ExplosionChainDelay, null);
            variant.ConfigureEnemies(0f, 1, null);
            variant.ConfigureRareItems(0f, 0f, Array.Empty<ItemDefinition>(), null, null);
            variant.ConfigureHitEnemies(JyubiPerHit, jyubi);
            variant.ConfigureFeaturedArtifact(HoneyPotChance, honeyPot, artifactPickup);
            if (!variant.TryValidate(out string error))
                throw new InvalidOperationException($"Honey-0 built an invalid beehive variant. {error}");
            EditorUtility.SetDirty(variant);
            return variant;
        }
    }
}
