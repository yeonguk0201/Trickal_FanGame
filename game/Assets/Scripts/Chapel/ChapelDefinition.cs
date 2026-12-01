using System;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Chapel
{
    // Chapel-1: the 교단's room art and where the keeper stands. The map leaves out what changes at each door; each side
    // then shows its open piece (broken arch) while connected and its closed piece otherwise. The front wall strips
    // cover actors.
    public sealed class ChapelDefinition : ScriptableObject
    {
        [SerializeField] private ChapelRoom roomPrefab;
        [SerializeField] private Sprite map;
        [SerializeField] private ShopDecorDefinition.DoorArt[] doors = Array.Empty<ShopDecorDefinition.DoorArt>();
        [SerializeField] private ShopDecorDefinition.DoorArt[] closedDoors = Array.Empty<ShopDecorDefinition.DoorArt>();
        [SerializeField] private ShopDecorDefinition.PlacedSprite foregroundLeft;
        [SerializeField] private ShopDecorDefinition.PlacedSprite foregroundCenter;
        [SerializeField] private ShopDecorDefinition.PlacedSprite foregroundRight;
        [SerializeField] private ShopDecorDefinition.PlacedSprite downDoorFront;
        [SerializeField] private Vector2 keeperPosition;
        [SerializeField] private float sideInset;

        public ChapelRoom RoomPrefab => roomPrefab;
        public Sprite Map => map;
        public ShopDecorDefinition.DoorArt[] Doors => doors;
        public ShopDecorDefinition.DoorArt[] ClosedDoors => closedDoors;
        public ShopDecorDefinition.PlacedSprite ForegroundLeft => foregroundLeft;
        public ShopDecorDefinition.PlacedSprite ForegroundCenter => foregroundCenter;
        public ShopDecorDefinition.PlacedSprite ForegroundRight => foregroundRight;
        public ShopDecorDefinition.PlacedSprite DownDoorFront => downDoorFront;
        public Vector2 KeeperPosition => keeperPosition;
        public float SideInset => sideInset;

        public void Configure(ChapelRoom configuredPrefab, Sprite configuredMap,
            ShopDecorDefinition.DoorArt[] configuredDoors, ShopDecorDefinition.DoorArt[] configuredClosedDoors,
            ShopDecorDefinition.PlacedSprite configuredLeft,
            ShopDecorDefinition.PlacedSprite configuredCenter, ShopDecorDefinition.PlacedSprite configuredRight,
            ShopDecorDefinition.PlacedSprite configuredDownDoorFront, Vector2 configuredKeeperPosition,
            float configuredSideInset)
        {
            roomPrefab = configuredPrefab;
            map = configuredMap;
            doors = configuredDoors ?? Array.Empty<ShopDecorDefinition.DoorArt>();
            closedDoors = configuredClosedDoors ?? Array.Empty<ShopDecorDefinition.DoorArt>();
            foregroundLeft = configuredLeft;
            foregroundCenter = configuredCenter;
            foregroundRight = configuredRight;
            downDoorFront = configuredDownDoorFront;
            keeperPosition = configuredKeeperPosition;
            sideInset = configuredSideInset;
        }

        public bool TryValidate(out string error)
        {
            if (roomPrefab == null || roomPrefab.Keeper == null)
            {
                error = "The chapel definition needs a ChapelRoom Prefab with a keeper.";
                return false;
            }

            if (map == null || foregroundLeft?.sprite == null || foregroundCenter?.sprite == null ||
                foregroundRight?.sprite == null || downDoorFront?.sprite == null)
            {
                error = "The chapel room art is incomplete.";
                return false;
            }

            foreach (RoomDoorDirection direction in Enum.GetValues(typeof(RoomDoorDirection)))
            {
                if (Find(doors, direction) != null && Find(closedDoors, direction) != null) continue;
                error = $"The chapel has no open and closed {direction} door art.";
                return false;
            }

            error = null;
            return true;
        }

        public static ShopDecorDefinition.DoorArt Find(ShopDecorDefinition.DoorArt[] art, RoomDoorDirection direction) =>
            Array.Find(art ?? Array.Empty<ShopDecorDefinition.DoorArt>(),
                door => door != null && door.direction == direction && door.art?.sprite != null);
    }
}
