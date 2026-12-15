using System;
using TrickalFanGame.Item;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Power-3 (plan 42, user decision 2026-12-15): players without a 권능 from the floor 1 treasure room rarely met one
    // again, so normal, golden and diamond chests also hold one 교주의 권능 at ChestChance. It stays below the normal
    // chest artifact and spell chances (20% each) so filling the gauge keeps its meaning. Only the chest content table
    // changes; re-running reassigns the same references.
    public static class Power3ChestPowerSetup
    {
        public const float ChestChance = 0.05f;

        [MenuItem("Trickal Fan Game/Power/Setup Power-3 Chest Powers")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before Power-3 setup.");

            ChestContentTable table = AssetDatabase.LoadAssetAtPath<ChestContentTable>(
                Week22Chest1Setup.ChestContentTablePath);
            if (table == null)
                throw new InvalidOperationException($"Run Chest-1 setup first: {Week22Chest1Setup.ChestContentTablePath}.");
            ActivePowerPickup prefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(Week27Power1Setup.PickupPrefabPath);
            if (prefab == null)
                throw new InvalidOperationException($"Run Power-1 setup first: {Week27Power1Setup.PickupPrefabPath}.");
            ItemDefinition[] powers = Week27Power2Setup.LoadPowers();

            Undo.RecordObject(table, "Setup Power-3 Chest Powers");
            table.ConfigurePowers(powers, prefab, ChestChance);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Power-3 built an invalid chest content table. {error}");
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            Debug.Log($"Power-3 setup complete: every chest kind holds one of {powers.Length} 권능 {ChestChance:P0} " +
                      "of the time.");
        }
    }
}
