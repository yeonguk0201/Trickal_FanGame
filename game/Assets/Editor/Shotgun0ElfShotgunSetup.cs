using System;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Shotgun-0 (docs/plans/active/35-remaining-artifacts-spells-plan.md §2.3, D24~D27): 엘프식 산탄총, a Rare (희귀)
    // artifact with no stack limit. The first stack fires two basic attack shots at once, each for 80% damage, at
    // ×0.7 final attack speed and ×0.8 shot speed. The second stack eases the attack speed to ×0.85; the third
    // removes it and eases the shot speed to ×0.9. Every stack adds 4%p critical chance, so stacks past the third
    // add only that. Re-running updates the same asset and keeps its GUID.
    public static class Shotgun0ElfShotgunSetup
    {
        public const string ItemId = "artifact-elf-shotgun";
        public const string DisplayName = "엘프식 산탄총";
        public const ItemRarity Rarity = ItemRarity.Rare;
        // 0: no stack limit, the critical chance keeps adding.
        public const int MaxStacks = 0;

        public const int ExtraShots = 1;
        public const float ShotDamageFactor = 0.8f;
        public const float FirstAttackSpeedFactor = 0.7f;
        public const float AttackSpeedFactorPerStack = 0.15f;
        public const int AttackSpeedStackLimit = 3;
        public const float FirstShotSpeedFactor = 0.8f;
        public const float ShotSpeedFactorAtThird = 0.1f;
        public const int ShotSpeedStackLimit = 3;
        public const float CriticalChance = 0.04f;

        // Copied by hand from Art/Items/elf-shotgun.png.
        public static string ArtworkPath => ArtifactSetupUtility.ItemArtworkPath(ItemId);

        public static ItemEffectEntry[] Effects => new[]
        {
            new ItemEffectEntry(ItemEffectType.MultiShot, 0f, configuredIntegerAmount: ExtraShots),
            new ItemEffectEntry(ItemEffectType.BasicShotDamageFactor, ShotDamageFactor),
            new ItemEffectEntry(ItemEffectType.AttackSpeedFactor, FirstAttackSpeedFactor),
            // The further stack factor is unused: the stack rule grows the factor instead (no compounding).
            new ItemEffectEntry(ItemEffectType.ProjectileSpeedFactor, FirstShotSpeedFactor,
                configuredSecondaryMagnitude: 1f),
            new ItemEffectEntry(ItemEffectType.CriticalChance, CriticalChance),
        };

        public static ItemEffectStackRule[] StackRules => new[]
        {
            new ItemEffectStackRule(ItemEffectType.MultiShot, configuredStackLimit: 1),
            new ItemEffectStackRule(ItemEffectType.BasicShotDamageFactor, configuredStackLimit: 1),
            new ItemEffectStackRule(ItemEffectType.AttackSpeedFactor, AttackSpeedStackLimit,
                configuredMagnitudePerStack: AttackSpeedFactorPerStack),
            new ItemEffectStackRule(ItemEffectType.ProjectileSpeedFactor, ShotSpeedStackLimit,
                configuredStepStartStack: 3, configuredStepInterval: 1, configuredStepCount: 1,
                configuredMagnitudePerStep: ShotSpeedFactorAtThird),
        };

        [MenuItem("Trickal Fan Game/Items/Setup Shotgun-0 Elf Shotgun")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Shotgun-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Shotgun-0 Elf Shotgun");

            ItemDefinition item = ArtifactSetupUtility.ConfigureArtifact(ItemId, DisplayName, Rarity, MaxStacks,
                Effects);
            item.ConfigureStackRules(StackRules);
            ItemPoolSource sources = Pool0ItemPoolSetup.ExpectedSources(item);
            if (item.PoolSources != sources) item.ConfigurePoolSources(sources);
            if (!item.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(item);
            ArtifactSetupUtility.ConfigureItemArtwork("Shotgun-0", ItemId);
            AssetDatabase.SaveAssets();

            ArtifactSetupUtility.AddToSelectionPool("Shotgun-0", item);
            ArtifactSetupUtility.EnsureGlyphs("Shotgun-0", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Shotgun-0 setup complete: {DisplayName} ({ItemId}) is a Rare artifact in the selection pool.");
        }
    }
}
