using System;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // FakeMagic-0 (plan 33 §3.8): 앨리스의 가짜마법, an Epic jjangsem spell that gambles the seven basic stats. Like the
    // other jjangsem spells it joins only the chest table's jjangsem list, never the selection reward pool or the shop.
    // Re-running updates the same asset and list and keeps their GUIDs; the rest of the chest table stays as later
    // slices tuned it.
    public static class FakeMagic0EllisFakeMagicSetup
    {
        public const string ItemId = EllisFakeMagicDraw.ItemId;
        public const string DisplayName = "앨리스의 가짜마법";
        // Rarity-0 (2026-12-03): Epic (전설).
        public const ItemRarity Rarity = ItemRarity.Epic;

        public static string ItemPath => ArtifactSetupUtility.ItemPath(ItemId);

        [MenuItem("Trickal Fan Game/Power/Setup FakeMagic-0 Ellis Fake Magic")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("FakeMagic-0");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup FakeMagic-0 Ellis Fake Magic");

            ItemDefinition item = ConfigureItem();
            AssetDatabase.SaveAssets();
            ChestContentTable table = RefreshChestJjangsemSpells();
            ArtifactSetupUtility.EnsureGlyphs("FakeMagic-0", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"FakeMagic-0 setup complete: {DisplayName} ({ItemId}) is an Epic jjangsem spell; chests draw " +
                      $"from {table.JjangsemSpells.Count} jjangsem spells.");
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
                new[] { new ItemEffectEntry(ItemEffectType.GambleBasicStats) });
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

            Undo.RecordObject(table, "Add FakeMagic-0 jjangsem spell to the chest table");
            table.ConfigureJjangsemSpells(jjangsem);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"FakeMagic-0 left the chest content table invalid. {error}");
            EditorUtility.SetDirty(table);
            return table;
        }
    }
}
