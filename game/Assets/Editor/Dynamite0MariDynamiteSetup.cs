using System;
using System.Linq;
using TMPro;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Dynamite-0: 마리의 다이너마이트 (Rare, one stack, treasure pool). While held, every bomb is the dynamite:
    // 60 enemy damage in a 2.75m circle (the bomb deals 30 in 2m) and three sparks of 10 damage each that land near
    // the edge. Re-running updates the same asset, keeps its GUID and leaves the reward pool unchanged.
    public static class Dynamite0MariDynamiteSetup
    {
        public const string ItemId = "artifact-mari-dynamite";
        public const float EnemyDamage = 60f;
        public const float ExplosionRadius = 2.75f;
        public const int SparkCount = 3;
        public const float SparkDamage = 10f;

        public static readonly Week23Artifact2Setup.ArtifactSpec Spec =
            new(ItemId, "마리의 다이너마이트", ItemRarity.Rare, 1,
                "폭탄이 마리의 다이너마이트로 바뀜 (피해 60, 반경 2.75m) · 폭발 시 불꽃 3개가 튀어 각각 피해 10",
                new ItemEffectEntry(ItemEffectType.MariDynamite, EnemyDamage,
                    configuredSecondaryMagnitude: SparkDamage, configuredIntegerAmount: SparkCount,
                    configuredRadius: ExplosionRadius));

        [MenuItem("Trickal Fan Game/Dynamite-0/Setup Mari Dynamite")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Dynamite-0 setup.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Dynamite-0 Mari Dynamite");

            ItemDefinition item = ConfigureItem();
            AddToSelectionPool(item);
            EnsureGlyphs(item);

            AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Debug.Log("Dynamite-0 setup complete: 마리의 다이너마이트 is in the treasure pool.");
        }

        private static ItemDefinition ConfigureItem()
        {
            string path = Week23Artifact2Setup.ItemPath(ItemId);
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ItemDefinition>();
                definition.name = ItemId;
                AssetDatabase.CreateAsset(definition, path);
                Undo.RegisterCreatedObjectUndo(definition, "Create " + ItemId);
            }
            else
            {
                Undo.RecordObject(definition, "Configure " + ItemId);
            }

            definition.ConfigureContract(Spec.ItemId, Spec.DisplayName, ItemKind.Artifact, Spec.Rarity, true,
                Spec.MaxStacks, Spec.Effects);
            definition.ConfigurePoolSources(Pool0ItemPoolSetup.ExpectedSources(definition));
            if (!definition.IsValid)
                throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(definition);
            return definition;
        }

        private static void AddToSelectionPool(ItemDefinition item)
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            RoomGraphAssembler assembler = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoomGraphAssembler>(true)).Single();
            ItemDefinition[] pool = assembler.SelectionRewardPool.ToArray();
            if (pool.Contains(item)) return;

            // Same order as the Reward-3 setup that builds the whole pool.
            ItemDefinition[] extended = pool.Append(item)
                .OrderBy(definition => definition.ItemId, StringComparer.Ordinal).ToArray();
            Undo.RecordObject(assembler, "Add Dynamite-0 artifact to the reward pool");
            assembler.ConfigureSelectionRewards(assembler.RewardSelectionSession, extended);
            EditorUtility.SetDirty(assembler);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Game Scene save failed during Dynamite-0 setup.");
        }

        // The acquisition toast, reward card, shop and pause list show the name and effect description.
        private static void EnsureGlyphs(ItemDefinition item)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            if (font == null) throw new InvalidOperationException("Dynamite-0 requires the Frontend TMP font.");
            string characters = item.DisplayName + ArtifactEffectDescription.Build(item);
            if (font.HasCharacters(characters)) return;
            if (!font.TryAddCharacters(characters, out string missing))
                throw new InvalidOperationException("Missing Dynamite-0 glyphs: " + missing);

            EditorUtility.SetDirty(font);
            if (font.material != null) EditorUtility.SetDirty(font.material);
            foreach (Texture2D atlas in font.atlasTextures) EditorUtility.SetDirty(atlas);
        }
    }
}
