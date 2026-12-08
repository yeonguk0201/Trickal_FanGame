using System;
using System.IO;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Honey-1 (docs/plans/active/35 §2.1, D8·D9·D18·D20·D21): 베니의 꿀단지, an Uncommon (고급) artifact with no stack
    // limit. Attack +3% per stack; basic attack shots fly ×0.8 as fast, ×0.95 more per further stack, with no floor;
    // an enemy a basic attack hits moves 20% slower for 2 s (+3%p per further stack), a debuff that stops with every
    // other slow at the common limit (−90%, bosses −50%). Only the beehive drops it (15%, luck applies), so it stays
    // out of the selection reward pool and the shop (ObstacleExclusivePool). Re-running updates the same assets and
    // keeps their GUIDs; it changes no Scene.
    public static class Honey1HoneyPotSetup
    {
        public const string ItemId = Honey0BeehiveSetup.HoneyPotItemId;
        public const string DisplayName = "베니의 꿀단지";
        public const ItemRarity Rarity = ItemRarity.Uncommon;
        // 0: no stack limit (D8). The attack share repeats in full and the slow keeps growing.
        public const int MaxStacks = 0;

        public const float AttackDamagePercent = 0.03f;
        public const float FirstShotSpeedFactor = 0.8f;
        public const float FurtherShotSpeedFactor = 0.95f;
        public const float EnemySlow = 0.2f; // 2026-12-08 tuned from 0.3 after play
        public const float EnemySlowPerStack = 0.03f;
        public const float SlowDurationSeconds = 2f;

        public const string ArtworkFolder = "Assets/Resources/UserArtwork";
        public static string ArtworkPath => $"{ArtworkFolder}/{ItemId}.png";
        public static string StatusIconPath =>
            $"Assets/Resources/{EnemyDebuffIconsView.IconFolder}{EnemyStatusEffects.DebuffId(DebuffKind.Honey)}.png";

        public static ItemEffectEntry[] Effects => new[]
        {
            new ItemEffectEntry(ItemEffectType.AttackDamagePercent, AttackDamagePercent),
            new ItemEffectEntry(ItemEffectType.ProjectileSpeedFactor, FirstShotSpeedFactor,
                configuredSecondaryMagnitude: FurtherShotSpeedFactor),
            new ItemEffectEntry(ItemEffectType.BasicAttackHoneySlow, EnemySlow,
                configuredDurationSeconds: SlowDurationSeconds),
        };

        public static ItemEffectStackRule[] StackRules => new[]
        {
            new ItemEffectStackRule(ItemEffectType.BasicAttackHoneySlow,
                configuredMagnitudePerStack: EnemySlowPerStack),
        };

        [MenuItem("Trickal Fan Game/Items/Setup Honey-1 Honey Pot")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Honey-1");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Honey-1 Honey Pot");

            ItemDefinition item = ArtifactSetupUtility.ConfigureArtifact(ItemId, DisplayName, Rarity, MaxStacks,
                Effects);
            item.ConfigureStackRules(StackRules);
            if (item.PoolSources != ItemPoolSource.None) item.ConfigurePoolSources(ItemPoolSource.None);
            if (!item.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(item);
            ConfigureSprite(ArtworkPath);
            ConfigureSprite(StatusIconPath);
            AssetDatabase.SaveAssets();

            // The beehive's featured artifact slot (Honey-0) takes the item now that it exists.
            Honey0BeehiveSetup.EnsureVariant();
            ArtifactSetupUtility.EnsureGlyphs("Honey-1", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Honey-1 setup complete: {DisplayName} ({ItemId}) is an Uncommon artifact that only the " +
                      "beehive drops. Get it from the development panel (F1) → — Artifact — → Drop " +
                      $"{DisplayName}, or → — Obstacle — → Place beehive with the artifact toggle on.");
        }

        // The supplied drawings are copied in by hand; this keeps the import like the other item and status art.
        private static void ConfigureSprite(string path)
        {
            if (!File.Exists(path)) throw new InvalidOperationException($"Honey-1 needs the artwork at {path}.");
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
                throw new InvalidOperationException($"Honey-1 artwork is not imported: {path}.");
            if (importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled &&
                importer.alphaIsTransparency) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
    }
}
