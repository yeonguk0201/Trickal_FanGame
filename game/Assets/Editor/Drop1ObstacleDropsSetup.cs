using System;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Drop-1 (docs/plans/active/42 §3, user decisions 2026-12-16): special obstacle drops tuned so keys stop piling up
    // and special boxes stop coming up empty, plus 호박, a new one-hit obstacle the user places in a room Layout with
    // 'u'. The drop numbers live in the setups that own each table (Week18Obstacle1Setup rock, Week20Obstacle4Setup
    // Marie, Week23Obstacle5Setup boxes); this setup re-runs them, builds the pumpkin and refreshes the codex list.
    // Re-running updates the same assets and keeps their GUIDs. It saves FrontendScene (the codex list) and never
    // touches rooms; the Game Scene is only saved if its room content version is below Obstacle-5's.
    public static class Drop1ObstacleDropsSetup
    {
        public const string PumpkinVariantId = PumpkinBreakEffect.VariantId;
        public const string PumpkinDisplayName = "호박";
        public const char PumpkinLayoutSymbol = 'u';
        public const int PumpkinRequiredHits = 1;
        // User decision 2026-12-16: 3% a break (a rock is about 1.35% a hit), gold, hearts and SP only.
        public const float PumpkinDropChance = 0.03f;
        public static readonly (string dropId, int weight)[] PumpkinDropWeights =
        {
            ("gold", 40), ("heart", 30), ("sp", 30),
        };
        public static readonly Color PumpkinIntactColor = new(0.85f, 0.5f, 0.35f);
        public static readonly Color PumpkinCrackedColor = new(0.45f, 0.24f, 0.15f);

        public static string PumpkinVariantPath => $"{Week20Obstacle4Setup.VariantFolder}/{PumpkinVariantId}.asset";
        public static string PumpkinDropTablePath =>
            $"{Week17Resource3Setup.DropTableFolder}/obstacle-{PumpkinVariantId}-drop-table.asset";

        public static string[] CreatedAssetPaths() => new[] { PumpkinVariantPath, PumpkinDropTablePath };

        [MenuItem("Trickal Fan Game/Beta/Setup Drop-1 Obstacle Drops and Pumpkin")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Drop-1");
            Week18Obstacle1Setup.EnsureDropTable();
            Week23Obstacle5Setup.Setup();
            EnsurePumpkin();
            CodexScreenSetup.Setup();
            AssetDatabase.SaveAssets();
            Debug.Log("Drop-1 ready: rock battery 15% of drops, Marie bombs 60%, 황금돌 gold 50%, snack SP 45%, bread " +
                      "hearts 45%, Ricotta two pickups 60%, key bundle always one key, vault without keys and 10% rare " +
                      $"item; 호박 breaks in {PumpkinRequiredHits} hit and drops {PumpkinDropChance:P0} gold, hearts " +
                      $"or SP. Place it with '{PumpkinLayoutSymbol}' in a room Layout or from the development panel " +
                      "(F1) → — Obstacle — → Place pumpkins (3).");
        }

        // The pumpkin drawing and its break frames, then the kind. Usable alone (the layout importer only needs the kind).
        public static ObstacleVariantDefinition EnsurePumpkin()
        {
            AssetDatabase.Refresh();
            FairyKingdomArtworkCatalog catalog = FairyKingdomArtworkSetup.RefreshCatalog();
            FairyKingdomArtworkSetup.BuildDisplayPrefab(catalog, PumpkinBreakEffect.IntactArtworkId);
            foreach (string frame in PumpkinBreakEffect.FrameIds)
                FairyKingdomArtworkSetup.BuildDisplayPrefab(catalog, frame);

            ResourceDropTable dropTable = Week17Resource3Setup.EnsureTable(PumpkinDropTablePath, PumpkinDropChance,
                PumpkinDropWeights, "Configure pumpkin drops");
            ObstacleVariantDefinition variant = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(PumpkinVariantPath);
            if (variant == null)
            {
                variant = ScriptableObject.CreateInstance<ObstacleVariantDefinition>();
                AssetDatabase.CreateAsset(variant, PumpkinVariantPath);
            }

            Undo.RecordObject(variant, "Configure pumpkin obstacle variant");
            variant.Configure(PumpkinVariantId, PumpkinRequiredHits, dropTable, PumpkinIntactColor, PumpkinCrackedColor);
            variant.ConfigureBreakAndDrops(ObstacleBreakRule.Hits, 1);
            variant.ConfigureExplosion(0f, 0f, Week23Obstacle5Setup.ExplosionChainDelay, null);
            variant.ConfigureEnemies(0f, 1, null);
            variant.ConfigureRareItems(0f, 0f, Array.Empty<ItemDefinition>(), null, null);
            variant.ConfigureHitEnemies(0, null);
            variant.ConfigureFeaturedArtifact(0f, null, null);
            if (!variant.TryValidate(out string error))
                throw new InvalidOperationException($"Drop-1 built an invalid pumpkin variant. {error}");
            EditorUtility.SetDirty(variant);
            AssetDatabase.SaveAssets();
            return variant;
        }
    }
}
