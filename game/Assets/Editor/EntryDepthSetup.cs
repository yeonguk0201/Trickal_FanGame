using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Entry-Depth (user decision, 2026-11-26): every door lands the player RoomLayout.EntryDepthFromFloor (0.65) inside
    // the walkable floor. The room setups now build arrival points that way; this setup moves the arrival points and
    // template safe entries already saved in room Prefabs and Room Templates. Only points still at the old fixed 1.7
    // inset (or already at the new one) move, so authored exceptions such as the shop's side doors stay. Idempotent.
    public static class EntryDepthSetup
    {
        public const float OldEntryInset = 1.7f;
        private const float Tolerance = 0.002f;

        [MenuItem("Trickal Fan Game/Tools/Setup Entry Depth")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before the Entry-Depth setup.");
            (int prefabs, int points) = MovePrefabEntries();
            (int templates, int doors) = MoveTemplateEntries();
            AssetDatabase.SaveAssets();
            Debug.Log($"Entry-Depth setup complete: {points} arrival points in {prefabs} room Prefabs and {doors} safe " +
                      $"entries in {templates} Room Templates now stand {RoomLayout.EntryDepthFromFloor} inside the floor.");
        }

        public static void SetupAndVerifyBatch()
        {
            Setup();
            EntryDepthVerification.Verify();
        }

        // The room size a Prefab was built for, read back from where its door slots stand.
        public static bool TryRoomSize(IReadOnlyList<RoomDoorSlot> slots, out Vector2 size)
        {
            size = RoomLayout.RoomSize;
            RoomDoorSlot side = slots.FirstOrDefault(slot => slot != null && RoomLayout.IsSideDoor(slot.Direction));
            RoomDoorSlot vertical = slots.FirstOrDefault(slot => slot != null && !RoomLayout.IsSideDoor(slot.Direction));
            if (side == null || vertical == null) return false;
            float Dimension(RoomDoorSlot slot) =>
                2f * (Mathf.Abs(Vector2.Dot(slot.transform.localPosition, RoomLayout.Direction(slot.Direction))) +
                      RoomLayout.WallThickness * 0.5f + RoomLayout.TransitionInset);
            size = new Vector2(Dimension(side), Dimension(vertical));
            return true;
        }

        // The same from a Room Template's door contracts.
        public static Vector2 RoomSizeOf(RoomTemplateDefinition template)
        {
            float Dimension(bool side) => 2f * (template.DoorSlots.Where(door => RoomLayout.IsSideDoor(door.Direction) == side)
                .Select(door => Mathf.Abs(Vector2.Dot(door.SlotPosition, RoomLayout.Direction(door.Direction))))
                .DefaultIfEmpty(side ? RoomLayout.HorizontalTransitionCenter : RoomLayout.VerticalTransitionCenter)
                .First() + RoomLayout.WallThickness * 0.5f + RoomLayout.TransitionInset);
            return new Vector2(Dimension(true), Dimension(false));
        }

        private static (int prefabs, int points) MovePrefabEntries()
        {
            int prefabs = 0, points = 0;
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                         .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal))
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponent<RoomPrefab>() == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    RoomPrefab room = root.GetComponent<RoomPrefab>();
                    if (!TryRoomSize(room.DoorSlots, out Vector2 size)) continue;
                    int moved = 0;
                    foreach (RoomDoorSlot slot in room.DoorSlots)
                    {
                        if (slot == null || slot.EntryPoint == null) continue;
                        Vector2 inward = -RoomLayout.Direction(slot.Direction);
                        Vector2 target = inward * RoomLayout.EntryInsetFor(size, slot.Direction);
                        Vector2 current = slot.EntryPoint.localPosition;
                        if (Vector2.Distance(current, target) <= Tolerance) continue;
                        if (Vector2.Distance(current, inward * OldEntryInset) > Tolerance) continue;
                        slot.EntryPoint.localPosition = new Vector3(target.x, target.y, slot.EntryPoint.localPosition.z);
                        moved++;
                    }

                    if (moved == 0) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    prefabs++;
                    points += moved;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            return (prefabs, points);
        }

        private static (int templates, int doors) MoveTemplateEntries()
        {
            int templates = 0, doors = 0;
            foreach (string path in AssetDatabase.FindAssets("t:RoomTemplateDefinition", new[] { "Assets" })
                         .Select(AssetDatabase.GUIDToAssetPath))
            {
                RoomTemplateDefinition template = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(path);
                if (template == null || template.Profile == null) continue;
                SerializedObject serialized = new(template);
                SerializedProperty slots = serialized.FindProperty("doorSlots");
                int moved = 0;
                for (int index = 0; index < slots.arraySize; index++)
                {
                    SerializedProperty door = slots.GetArrayElementAtIndex(index);
                    RoomDoorDirection direction = (RoomDoorDirection)door.FindPropertyRelative("direction").enumValueIndex;
                    Vector2 slot = door.FindPropertyRelative("slotPosition").vector2Value;
                    SerializedProperty safe = door.FindPropertyRelative("safeEntryPosition");
                    Vector2 inward = -RoomLayout.Direction(direction);
                    Vector2 target = slot + inward * RoomLayout.EntryInsetFor(RoomSizeOf(template), direction);
                    if (Vector2.Distance(safe.vector2Value, target) <= Tolerance) continue;
                    if (Vector2.Distance(safe.vector2Value, slot + inward * OldEntryInset) > Tolerance) continue;
                    safe.vector2Value = target;
                    moved++;
                }

                if (moved == 0) continue;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(template);
                templates++;
                doors += moved;
            }

            return (templates, doors);
        }
    }

    // Entry-Depth: every room Prefab's arrival points and every Room Template's safe entries stand
    // EntryDepthFromFloor inside the walkable floor (authored exceptions aside), and the two agree.
    public static class EntryDepthVerification
    {
        [MenuItem("Trickal Fan Game/Tools/Verify Entry Depth")]
        public static void Verify()
        {
            foreach ((string profile, Vector2 size) in new[]
                     {
                         ("small", Week14Room3Setup.SmallSize), ("basic", RoomLayout.RoomSize),
                         ("wide", Week14Room3Setup.WideSize), ("tall", Week14Room6Setup.TallSize),
                         ("large", Week14Room6Setup.LargeSize),
                     })
            {
                Rect floor = FairyVillageRoomGeometry.WalkableFloor(size);
                foreach (RoomDoorDirection direction in Enum.GetValues(typeof(RoomDoorDirection)))
                {
                    float arrival = RoomLayout.TransitionCenter(size, direction) - RoomLayout.EntryInsetFor(size, direction);
                    float edge = RoomLayout.IsSideDoor(direction) ? floor.width * 0.5f : floor.height * 0.5f;
                    Assert(Mathf.Abs(edge - arrival - RoomLayout.EntryDepthFromFloor) < 0.001f,
                        $"{profile} {direction} must land {RoomLayout.EntryDepthFromFloor} inside the floor.");
                }
            }

            int templates = 0;
            foreach (string path in AssetDatabase.FindAssets("t:RoomTemplateDefinition", new[] { "Assets" })
                         .Select(AssetDatabase.GUIDToAssetPath))
            {
                RoomTemplateDefinition template = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(path);
                if (template == null || template.Profile == null || template.RoomPrefabAsset == null) continue;
                RoomPrefab prefab = template.RoomPrefabAsset.GetComponent<RoomPrefab>();
                if (prefab == null) continue;
                foreach (RoomTemplateDoor door in template.DoorSlots)
                {
                    float expected = RoomLayout.EntryInsetFor(EntryDepthSetup.RoomSizeOf(template), door.Direction);
                    float inset = Vector2.Distance(door.SlotPosition, door.SafeEntryPosition);
                    Assert(Mathf.Abs(inset - expected) < 0.002f,
                        $"{template.TemplateId} {door.Direction} safe entry sits {inset} from its slot; expected {expected}.");
                }

                Assert(template.TryValidate(out string error), $"{template.TemplateId}: {error}");
                templates++;
            }

            Debug.Log($"Entry depth verification passed: all five room sizes land {RoomLayout.EntryDepthFromFloor} " +
                      $"inside the floor from every door, and {templates} Room Templates agree with their Prefabs.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
