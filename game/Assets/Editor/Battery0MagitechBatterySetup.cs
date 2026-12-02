using TrickalFanGame.Item;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Battery-0 (plan 33 §3.4): 마도공학배터리 (Rare, one stack, treasure and shop pools). While held the 권능 gauge
    // stores one more full gauge (the red overcharge), and acquiring it adds one charge. Re-running updates the same
    // asset, keeps its GUID and leaves the reward pool unchanged once it holds the item.
    public static class Battery0MagitechBatterySetup
    {
        public const string ItemId = "artifact-magitech-battery";
        public const string DisplayName = "마도공학배터리";
        public const ItemRarity Rarity = ItemRarity.Rare;
        public const int MaxStacks = 1;
        public const int AcquireCharge = 1;

        public static ItemEffectEntry[] Effects => new[]
        {
            new ItemEffectEntry(ItemEffectType.PowerOvercharge, configuredIntegerAmount: AcquireCharge),
        };

        [MenuItem("Trickal Fan Game/Power/Setup Battery-0 Magitech Battery")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Battery-0");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Battery-0 Magitech Battery");

            ItemDefinition item = ArtifactSetupUtility.ConfigureArtifact(ItemId, DisplayName, Rarity, MaxStacks,
                Effects);
            ItemPoolSource sources = Pool0ItemPoolSetup.ExpectedSources(item);
            if (item.PoolSources != sources)
            {
                item.ConfigurePoolSources(sources);
                EditorUtility.SetDirty(item);
            }

            ArtifactSetupUtility.AddToSelectionPool("Battery-0", item);
            ArtifactSetupUtility.EnsureGlyphs("Battery-0", item);

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log("Battery-0 setup complete: 마도공학배터리 is in the treasure and shop pools.");
        }
    }
}
