using System;
using System.IO;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Drone-0 (docs/plans/active/35-remaining-artifacts-spells-plan.md §2.2, D10~D16, D19): 엘레나의 강화드론, Epic
    // (전설) with no acquisition limit. One drone per stack up to three, each firing a shot for 20% of attack power
    // every 2 seconds at attack speed 1 (attack speed shortens it); each stack past three adds 3%p to every drone
    // (사용자 결정 2026-12-08). Elena's exclusive effect makes it 1.5 seconds and 30%. A treasure find. Re-running updates the same asset and keeps its GUID.
    public static class Drone0EnhancedDroneSetup
    {
        public const string ItemId = "artifact-elena-enhanced-drone";
        public const string DisplayName = "엘레나의 강화드론";
        public const string ExclusiveCharacterId = "elena";
        public const ItemRarity Rarity = ItemRarity.Epic;
        // 0: no stack limit, and the damage keeps growing past the drone cap (no stack rule; PlayerEnhancedDrone
        // counts the held stacks).
        public const int MaxStacks = 0;

        public const float DamageRatio = 0.20f;
        public const float FireIntervalSeconds = 2f;
        public const int MaximumDrones = 3;
        public const float DamageRatioPerExtraStack = 0.03f;
        public const float ExclusiveDamageRatio = 0.30f;
        public const float ExclusiveFireIntervalSeconds = 1.5f;

        public const string ArtworkFolder = "Assets/Resources/UserArtwork";
        public const string ArtworkPath = ArtworkFolder + "/" + ItemId + ".png";
        // The item artwork's import scale, like the other item artwork.
        public const float ArtworkPixelsPerUnit = 2000f;

        public static ItemEffectEntry[] Effects => new[]
        {
            new ItemEffectEntry(ItemEffectType.EnhancedDrone, DamageRatio,
                configuredSecondaryMagnitude: DamageRatioPerExtraStack,
                configuredIntegerAmount: MaximumDrones,
                configuredIntervalSeconds: FireIntervalSeconds),
        };

        public static ItemEffectEntry[] ExclusiveEffects => new[]
        {
            new ItemEffectEntry(ItemEffectType.EnhancedDroneStrength, ExclusiveDamageRatio,
                configuredIntervalSeconds: ExclusiveFireIntervalSeconds),
        };

        [MenuItem("Trickal Fan Game/Item/Setup Drone-0 Enhanced Drone")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Drone-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Drone-0 Enhanced Drone");

            ItemDefinition drone = ArtifactSetupUtility.ConfigureArtifact(ItemId, DisplayName, Rarity, MaxStacks,
                Effects);
            drone.ConfigureExclusive(ExclusiveCharacterId, ExclusiveEffects);
            ItemPoolSource sources = Pool0ItemPoolSetup.ExpectedSources(drone);
            if (drone.PoolSources != sources) drone.ConfigurePoolSources(sources);
            if (!drone.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(drone);
            ConfigureArtwork();
            AssetDatabase.SaveAssets();

            ArtifactSetupUtility.AddToSelectionPool("Drone-0", drone);
            ArtifactSetupUtility.EnsureGlyphs("Drone-0", drone);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Drone-0 setup complete: {DisplayName} ({ItemId}) is an Epic treasure artifact with the " +
                      $"{ExclusiveCharacterId} exclusive drone strength.");
        }

        // The supplied artwork (Art/Items/elena-enhanced-drone.png) is copied into Resources/UserArtwork by hand; this
        // keeps its import like the other item artwork. The drone in the world uses the same sprite.
        private static void ConfigureArtwork()
        {
            if (!File.Exists(ArtworkPath))
                throw new InvalidOperationException($"Drone-0 needs the supplied artwork at {ArtworkPath}.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(ArtworkPath);
            if (importer == null) throw new InvalidOperationException($"Drone-0 artwork is not imported: {ArtworkPath}.");
            if (importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled &&
                importer.alphaIsTransparency && Mathf.Approximately(importer.spritePixelsPerUnit, ArtworkPixelsPerUnit))
                return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = ArtworkPixelsPerUnit;
            importer.SaveAndReimport();
        }
    }
}
