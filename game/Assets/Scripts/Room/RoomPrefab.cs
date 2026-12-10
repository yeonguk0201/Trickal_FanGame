using System;
using System.Collections.Generic;
using TrickalFanGame.Item;
using UnityEngine;

namespace TrickalFanGame.Room
{
    public static class RoomLayout
    {
        public const float Width = 16f;
        public const float Height = 9f;
        public const float WallThickness = 0.5f;
        public const float DoorOpeningLength = 2.4f;
        public const float DoorThickness = 0.45f;
        public const float DoorLength = 2.2f;
        // Door-1: 2/3 of the opening, so the player center must be inside the frame to pass.
        public const float TransitionLength = 1.6f;
        public const float SealThickness = 0.55f;
        public const float SealLength = 2.3f;
        public const float TransitionThickness = 0.3f;
        public const float TransitionInset = 0.2f;
        public const float EntryInsetFromTransition = 1.7f;
        public const float RoomSpacingX = 20f;
        public const float RoomSpacingY = 13f;
        public const float CameraOrthographicSize = 5.25f;
        public const float SpawnHorizontalSpacing = 3f;
        public const float SpawnVerticalOffset = 2f;
        public const float FloorExitVerticalOffset = 3.2f;
        // The feet land this far above an entry or start point; reviewed in Play to line up with side doors.
        public const float ArrivalFeetLift = 0.1f;
        public static Vector2 ArrivalFeetOffset => new(0f, ArrivalFeetLift);

        public static Vector2 RoomSize => new(Width, Height);
        // Grid-1: the Basic walkable floor.
        public static Vector2 EncounterSize => new(13f, 7f);
        public static Vector2 RewardTriggerSize => new(10f, 6f);
        public static float HorizontalWallCenter => Width * 0.5f - WallThickness * 0.5f;
        public static float VerticalWallCenter => Height * 0.5f - WallThickness * 0.5f;
        public static float HorizontalTransitionCenter => HorizontalWallCenter - TransitionInset;
        public static float VerticalTransitionCenter => VerticalWallCenter - TransitionInset;
        public static float TransitionInnerEdgeInset => TransitionInset + TransitionThickness * 0.5f;
        public static float SafeEntryInsetFromWall => TransitionInset + EntryInsetFromTransition;
        public static float HorizontalWallSegmentLength => (Width - DoorOpeningLength) * 0.5f;
        public static float VerticalWallSegmentLength => (Height - DoorOpeningLength) * 0.5f;
        public static float HorizontalWallSegmentCenter =>
            DoorOpeningLength * 0.5f + HorizontalWallSegmentLength * 0.5f;
        public static float VerticalWallSegmentCenter =>
            DoorOpeningLength * 0.5f + VerticalWallSegmentLength * 0.5f;

        public static bool IsSideDoor(RoomDoorDirection direction) =>
            direction == RoomDoorDirection.Left || direction == RoomDoorDirection.Right;

        public static Vector2 Direction(RoomDoorDirection direction) => direction switch
        {
            RoomDoorDirection.Left => Vector2.left,
            RoomDoorDirection.Right => Vector2.right,
            RoomDoorDirection.Up => Vector2.up,
            _ => Vector2.down,
        };

        public static float TransitionCenter(RoomDoorDirection direction) =>
            IsSideDoor(direction) ? HorizontalTransitionCenter : VerticalTransitionCenter;

        // Entry-Depth (user decision, 2026-11-26): the player arrives this far inside the walkable floor from every
        // door of every room size. Before, the arrival was a fixed 1.7 from the transition, which left the player
        // 0.65 in through the side doors of 16-wide rooms but up to 1.28 in (a quarter of a small room) through the
        // upper and lower doors.
        public const float EntryDepthFromFloor = 0.65f;

        public static float TransitionCenter(Vector2 roomSize, RoomDoorDirection direction) =>
            (IsSideDoor(direction) ? roomSize.x : roomSize.y) * 0.5f - WallThickness * 0.5f - TransitionInset;

        // How far the arrival point sits inward from the door slot (the transition center) for a room of this size.
        public static float EntryInsetFor(Vector2 roomSize, RoomDoorDirection direction)
        {
            Rect floor = FairyVillageRoomGeometry.WalkableFloor(roomSize);
            float floorHalf = IsSideDoor(direction) ? floor.width * 0.5f : floor.height * 0.5f;
            return TransitionCenter(roomSize, direction) - (floorHalf - EntryDepthFromFloor);
        }

        public static Vector2 SpawnPosition(int index, int count)
        {
            float x = (index - (count - 1) * 0.5f) * SpawnHorizontalSpacing;
            float y = index % 2 == 0 ? SpawnVerticalOffset : -SpawnVerticalOffset;
            return new Vector2(x, y);
        }
    }

    public sealed class RoomPrefab : MonoBehaviour
    {
        [SerializeField] private RoomNode node;
        [SerializeField] private RoomController controller;
        [SerializeField] private RewardRoom rewardRoom;
        [SerializeField] private RoomDoorSlot[] doorSlots = Array.Empty<RoomDoorSlot>();
        // Ell-0: the floor-grid cells this room covers; one door slot per outer cell side.
        [SerializeField] private RoomShapeKind shape;

        public RoomShapeKind Shape => shape;
        public void ConfigureShape(RoomShapeKind configuredShape) => shape = configuredShape;
        public RoomNode Node => node;
        public RoomController Controller => controller;
        public RewardRoom RewardRoom => rewardRoom;
        public RoomDoorSlot[] DoorSlots => doorSlots;
        public void Configure(RoomNode configuredNode, RoomController configuredController,
            RewardRoom configuredRewardRoom, RoomDoorSlot[] configuredSlots)
        { node = configuredNode; controller = configuredController; rewardRoom = configuredRewardRoom;
          doorSlots = configuredSlots ?? Array.Empty<RoomDoorSlot>(); }

        // The slot on the anchor cell's side. Ell-0: a multi-cell room has several slots per side; use the key.
        public RoomDoorSlot FindSlot(RoomDoorDirection direction) => FindSlot(new RoomDoorKey(RoomShapes.Origin, direction));

        public RoomDoorSlot FindSlot(RoomDoorKey key)
        { foreach (RoomDoorSlot slot in doorSlots) if (slot != null && slot.Key.Equals(key)) return slot; return null; }

        public bool TryValidate(out string error)
        {
            IReadOnlyList<RoomDoorKey> outerDoors = RoomShapes.OuterDoors(shape);
            if (node == null || controller == null || doorSlots == null || !RoomShapes.IsDefined(shape) ||
                doorSlots.Length != outerDoors.Count)
            { error = $"RoomPrefab requires a RoomNode, RoomController, and exactly {outerDoors.Count} door slots for shape {shape}."; return false; }
            HashSet<RoomDoorKey> found = new();
            foreach (RoomDoorSlot slot in doorSlots)
            {
                if (slot == null || slot.Doorway == null || slot.EntryPoint == null || slot.Blocker == null || slot.Seal == null)
                { error = "Every RoomPrefab door slot needs a doorway, opposite entry point, blocker, and seal."; return false; }
                if (!RoomShapes.IsOuterDoor(shape, slot.Key) || !found.Add(slot.Key))
                { error = $"RoomPrefab duplicates or misplaces its {slot.Key} slot."; return false; }
            }
            error = null; return true;
        }
    }
}
