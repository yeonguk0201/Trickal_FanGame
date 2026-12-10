using System;
using System.IO;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Luck-1 (docs/plans/active/34-luck-plan.md, 사용자 결정 2026-12-03): 우이의 네잎클로버 (luck +1) and 빛바랜 꽃 (luck -1, attack
    // +25%, attack speed +15%, move speed +5%), both Epic (전설) with no stack limit, so each stack adds its luck and
    // stats again. They join the selection reward pool as treasure finds, but every reward draw skips them until the
    // account unlocks them (ArtifactUnlocks, Field-0). Re-running updates the same assets and keeps their GUIDs.
    public static class Luck1LuckArtifactSetup
    {
        public const string CloverId = ArtifactUnlocks.CloverId;
        public const string CloverName = "우이의 네잎클로버";
        public const string FlowerId = ArtifactUnlocks.FlowerId;
        public const string FlowerName = "빛바랜 꽃";
        public const ItemRarity Rarity = ItemRarity.Epic;
        // 0: no stack limit; every stack adds its luck and stats again (Stack-0, no stack rule).
        public const int MaxStacks = 0;

        public const int CloverLuck = 1;
        public const int FlowerLuck = -1;
        public const float FlowerAttackDamagePercent = 0.25f;
        public const float FlowerAttackSpeedPercent = 0.15f;
        public const float FlowerMoveSpeedPercent = 0.05f;

        public const string ArtworkFolder = "Assets/Resources/UserArtwork";

        public static ItemEffectEntry[] CloverEffects => new[]
        {
            new ItemEffectEntry(ItemEffectType.Luck, configuredIntegerAmount: CloverLuck),
        };

        public static ItemEffectEntry[] FlowerEffects => new[]
        {
            new ItemEffectEntry(ItemEffectType.AttackDamagePercent, FlowerAttackDamagePercent),
            new ItemEffectEntry(ItemEffectType.AttackSpeedPercent, FlowerAttackSpeedPercent),
            new ItemEffectEntry(ItemEffectType.MoveSpeedPercent, FlowerMoveSpeedPercent),
            new ItemEffectEntry(ItemEffectType.Luck, configuredIntegerAmount: FlowerLuck),
        };

        public static string ArtworkPath(string itemId) => $"{ArtworkFolder}/{itemId}.png";

        [MenuItem("Trickal Fan Game/Item/Setup Luck-1 Luck Artifacts")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Luck-1");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Luck-1 Luck Artifacts");

            ItemDefinition clover = ConfigureItem(CloverId, CloverName, CloverEffects);
            ItemDefinition flower = ConfigureItem(FlowerId, FlowerName, FlowerEffects);
            ConfigureArtwork(CloverId);
            ConfigureArtwork(FlowerId);
            AssetDatabase.SaveAssets();

            ArtifactSetupUtility.AddToSelectionPool("Luck-1", clover, flower);
            ArtifactSetupUtility.EnsureGlyphs("Luck-1", clover, flower);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Luck-1 setup complete: {CloverName} ({CloverId}) and {FlowerName} ({FlowerId}) are Epic " +
                      "treasure artifacts, locked out of reward draws until the account unlocks them.");
        }

        private static ItemDefinition ConfigureItem(string itemId, string displayName, ItemEffectEntry[] effects)
        {
            ItemDefinition item = ArtifactSetupUtility.ConfigureArtifact(itemId, displayName, Rarity, MaxStacks,
                effects);
            ItemPoolSource sources = Pool0ItemPoolSetup.ExpectedSources(item);
            if (item.PoolSources != sources)
            {
                item.ConfigurePoolSources(sources);
                EditorUtility.SetDirty(item);
            }

            return item;
        }

        // The supplied artwork is copied into Resources/UserArtwork by hand; this keeps its import like the other
        // item artwork (single sprite, transparent alpha, no mipmaps).
        private static void ConfigureArtwork(string itemId)
        {
            string path = ArtworkPath(itemId);
            if (!File.Exists(path)) throw new InvalidOperationException($"Luck-1 needs the supplied artwork at {path}.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException($"Luck-1 artwork is not imported: {path}.");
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
