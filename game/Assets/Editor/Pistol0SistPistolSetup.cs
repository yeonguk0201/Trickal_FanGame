using System;
using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Pistol-0 (docs/plans/active/35-remaining-artifacts-spells-plan.md §2.4, D28·D29): 시스트의 권총, a Rare (희귀)
    // artifact with no stack limit. Basic attack shots pierce one enemy (once, however many are held), fly 10% faster
    // and critical hits deal 25%p more per stack. No debuff (사용자 결정 2026-12-08). Re-running updates the same
    // asset and keeps its GUID.
    public static class Pistol0SistPistolSetup
    {
        public const string ItemId = "artifact-sist-pistol";
        public const string DisplayName = "시스트의 권총";
        public const ItemRarity Rarity = ItemRarity.Rare;
        // 0: no stack limit, the shot speed and critical damage keep adding.
        public const int MaxStacks = 0;

        public const int Pierce = 1;
        public const float ProjectileSpeedPercent = 0.10f;
        public const float CriticalDamage = 0.25f;

        // Copied by hand from Art/Items/sist-pistol.png.
        public static string ArtworkPath => ArtifactSetupUtility.ItemArtworkPath(ItemId);

        public static ItemEffectEntry[] Effects => new[]
        {
            new ItemEffectEntry(ItemEffectType.Pierce, configuredIntegerAmount: Pierce),
            new ItemEffectEntry(ItemEffectType.ProjectileSpeedPercent, ProjectileSpeedPercent),
            new ItemEffectEntry(ItemEffectType.CriticalDamage, CriticalDamage),
        };

        public static ItemEffectStackRule[] StackRules => new[]
        {
            new ItemEffectStackRule(ItemEffectType.Pierce, configuredStackLimit: 1),
        };

        [MenuItem("Trickal Fan Game/Items/Setup Pistol-0 Sist Pistol")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Pistol-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Pistol-0 Sist Pistol");

            ItemDefinition item = ArtifactSetupUtility.ConfigureArtifact(ItemId, DisplayName, Rarity, MaxStacks,
                Effects);
            item.ConfigureStackRules(StackRules);
            ItemPoolSource sources = Pool0ItemPoolSetup.ExpectedSources(item);
            if (item.PoolSources != sources) item.ConfigurePoolSources(sources);
            if (!item.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(item);
            ArtifactSetupUtility.ConfigureItemArtwork("Pistol-0", ItemId);
            AssetDatabase.SaveAssets();

            ArtifactSetupUtility.AddToSelectionPool("Pistol-0", item);
            ArtifactSetupUtility.EnsureGlyphs("Pistol-0", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Pistol-0 setup complete: {DisplayName} ({ItemId}) is a Rare artifact in the selection pool.");
        }
    }
}
