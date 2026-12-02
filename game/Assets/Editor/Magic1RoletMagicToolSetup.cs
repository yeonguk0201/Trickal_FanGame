using System;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Magic-1 (plan 33 §3.6): 롤렛의 마술도구, a Rare jjangsem spell that rerolls or stacks the held artifacts. Like the
    // other jjangsem spells it joins only the chest table's jjangsem list (user decision 2026-12-02), never the selection
    // reward pool or the shop. Re-running updates the same asset and list and keeps their GUIDs; the rest of the chest
    // table stays as later slices tuned it.
    public static class Magic1RoletMagicToolSetup
    {
        public const string ItemId = RoletMagicTool.ItemId;
        public const string DisplayName = "롤렛의 마술도구";
        // 사용자 결정(2026-12-02): Rare, like the other jjangsem spells.
        public const ItemRarity Rarity = ItemRarity.Rare;

        public static string ItemPath => ArtifactSetupUtility.ItemPath(ItemId);

        [MenuItem("Trickal Fan Game/Power/Setup Magic-1 Rolet Magic Tool")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Magic-1");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Magic-1 Rolet Magic Tool");

            ItemDefinition item = ConfigureItem();
            AssetDatabase.SaveAssets();
            ChestContentTable table = RefreshChestJjangsemSpells();
            ArtifactSetupUtility.EnsureGlyphs("Magic-1", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Magic-1 setup complete: {DisplayName} ({ItemId}) is a Rare jjangsem spell; chests draw from " +
                      $"{table.JjangsemSpells.Count} jjangsem spells.");
        }

        private static ItemDefinition ConfigureItem()
        {
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>(ItemPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<ItemDefinition>();
                definition.name = ItemId;
                AssetDatabase.CreateAsset(definition, ItemPath);
                Undo.RegisterCreatedObjectUndo(definition, "Create " + ItemId);
            }
            else
            {
                Undo.RecordObject(definition, "Configure " + ItemId);
            }

            definition.ConfigureContract(ItemId, DisplayName, ItemKind.JjangsemSpell, Rarity, true, 1,
                new[] { new ItemEffectEntry(ItemEffectType.ReplaceHeldArtifacts) });
            if (!definition.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // Only the jjangsem list changes; everything else in the chest table keeps its tuned values.
        private static ChestContentTable RefreshChestJjangsemSpells()
        {
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            if (table == null)
                throw new InvalidOperationException($"Run Chest-1 setup first: {Week22Chest1Setup.ChestContentTablePath}.");
            ItemDefinition[] jjangsem = Week22Chest1Setup.FindSingleUseItems(ItemKind.JjangsemSpell);
            if (table.JjangsemSpells.SequenceEqual(jjangsem)) return table;

            Undo.RecordObject(table, "Add Magic-1 jjangsem spell to the chest table");
            table.ConfigureJjangsemSpells(jjangsem);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Magic-1 left the chest content table invalid. {error}");
            EditorUtility.SetDirty(table);
            return table;
        }
    }
}
