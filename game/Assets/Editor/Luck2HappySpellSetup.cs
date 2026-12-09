using System;
using System.IO;
using System.Linq;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Luck-2 (docs/plans/active/34-luck-plan.md, 사용자 결정 2026-12-03): 행복해져라~, an Epic (전설) single-use spell that raises luck
    // until the room is left: +1 at luck 0 or more, a negative luck flips its sign, and another use in the same room
    // applies again. Like the other single-use spells it joins the chest table's spell list (so chests, shop spell
    // slots and rare obstacle drops hold it) and never the selection reward pool. Re-running updates the same asset,
    // tables and artwork import and keeps their GUIDs; the rest of the chest table stays as later slices tuned it.
    public static class Luck2HappySpellSetup
    {
        public const string ItemId = PlayerSingleUseEffects.HappyBoostLuckSource;
        public const string DisplayName = "행복해져라~";
        public const ItemRarity Rarity = ItemRarity.Epic;
        // Luck added at luck 0 or more (L15).
        public const int Boost = 1;

        public static string ItemPath => ArtifactSetupUtility.ItemPath(ItemId);
        public static string ArtworkPath => Luck1LuckArtifactSetup.ArtworkPath(ItemId);

        [MenuItem("Trickal Fan Game/Item/Setup Luck-2 Happy Spell")]
        public static void Setup()
        {
            ArtifactSetupUtility.RequireEditMode("Luck-2");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Setup Luck-2 Happy Spell");

            ItemDefinition item = ConfigureItem();
            ConfigureArtwork();
            AssetDatabase.SaveAssets();
            ChestContentTable table = RefreshChestSpells();
            int variants = Week26Spell6Setup.RefreshObstacleRareSpells();
            ArtifactSetupUtility.EnsureGlyphs("Luck-2", item);
            AssetDatabase.SaveAssets();

            Undo.CollapseUndoOperations(group);
            Debug.Log($"Luck-2 setup complete: {DisplayName} ({ItemId}) is an Epic single-use spell; chests draw " +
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
                new[] { new ItemEffectEntry(ItemEffectType.CurrentRoomLuckBoost, configuredIntegerAmount: Boost) });
            if (!definition.IsValid) throw new InvalidOperationException($"{ItemId} is not a valid item contract.");
            EditorUtility.SetDirty(definition);
            return definition;
        }

        // The supplied artwork is copied into Resources/UserArtwork by hand; this keeps its import like the other
        // item artwork (single sprite, transparent alpha, no mipmaps).
        private static void ConfigureArtwork()
        {
            if (!File.Exists(ArtworkPath))
                throw new InvalidOperationException($"Luck-2 needs the supplied artwork at {ArtworkPath}.");
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(ArtworkPath);
            if (importer == null) throw new InvalidOperationException($"Luck-2 artwork is not imported: {ArtworkPath}.");
            if (importer.textureType == TextureImporterType.Sprite &&
                importer.spriteImportMode == SpriteImportMode.Single && !importer.mipmapEnabled &&
                importer.alphaIsTransparency) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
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

            Undo.RecordObject(table, "Add Luck-2 spell to the chest table");
            table.Configure(table.ChestChance, table.Kinds.ToArray(), table.Consumables.ToArray(), spells,
                table.ChestPrefab, table.SpellPickupPrefab);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Luck-2 left the chest content table invalid. {error}");
            EditorUtility.SetDirty(table);
            return table;
        }
    }
}
