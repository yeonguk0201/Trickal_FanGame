using System;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Reroll-0 (plan 33 §3.5): 리스티의 게임 컨트롤러, a Rare single-use spell that rerolls the current room's rewards
    // not taken yet. Like the other single-use spells it joins the chest table's spell list (so chests, shop spell
    // slots and rare obstacle drops hold it) and never the selection reward pool. Re-running updates the same asset
    // and tables and keeps their GUIDs; the rest of the chest table stays as later slices tuned it.
    public static class Reroll0GameControllerSetup
    {
        public const string ItemId = "single-spell-listy-game-controller";
        public const string DisplayName = "리스티의 게임 컨트롤러";
        // 사용자 결정(2026-12-02): Rare, like 골디의 초대장 and 앨리스의 타로카드.
        public const ItemRarity Rarity = ItemRarity.Rare;

        public static string ItemPath => ArtifactSetupUtility.ItemPath(ItemId);

        [MenuItem("Trickal Fan Game/Power/Setup Reroll-0 Game Controller")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Reroll-0");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Reroll-0 Game Controller");

            ItemDefinition item = ConfigureItem();
            AssetDatabase.SaveAssets();
            ChestContentTable table = RefreshChestSpells();
            int variants = Week26Spell6Setup.RefreshObstacleRareSpells();
            ArtifactSetupUtility.EnsureGlyphs("Reroll-0", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Reroll-0 setup complete: {DisplayName} ({ItemId}) is a Rare single-use spell; chests draw " +
                      $"from {table.Spells.Count} spells and {variants} obstacle variant(s) drop it as a rare spell.");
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

            definition.ConfigureContract(ItemId, DisplayName, ItemKind.SingleUseSpell, Rarity, true, 1,
                new[] { new ItemEffectEntry(ItemEffectType.RerollCurrentRoomRewards) });
            if (!definition.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // Only the spell list changes; chest chance, kinds, consumables, batteries and rates keep their tuned values.
        private static ChestContentTable RefreshChestSpells()
        {
            ChestContentTable table =
                AssetDatabase.LoadAssetAtPath<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            if (table == null)
                throw new InvalidOperationException($"Run Chest-1 setup first: {Week22Chest1Setup.ChestContentTablePath}.");
            ItemDefinition[] spells = Week22Chest1Setup.FindSingleUseItems(ItemKind.SingleUseSpell);
            if (table.Spells.SequenceEqual(spells)) return table;

            Undo.RecordObject(table, "Add Reroll-0 spell to the chest table");
            table.Configure(table.ChestChance, table.Kinds.ToArray(), table.Consumables.ToArray(), spells,
                table.ChestPrefab, table.SpellPickupPrefab);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Reroll-0 left the chest content table invalid. {error}");
            EditorUtility.SetDirty(table);
            return table;
        }
    }
}
