using UnityEngine;

namespace TrickalFanGame.Room
{
    public sealed class RoomDoorSlot : MonoBehaviour
    {
        [SerializeField] private RoomDoorDirection direction;
        [SerializeField] private RoomDoorway doorway;
        [SerializeField] private Transform entryPoint;
        [SerializeField] private DoorController blocker;
        [SerializeField] private GameObject seal;
        // Ell-0: the shape cell (anchor offset) whose side holds this slot; (0, 0) for a single-cell room.
        [SerializeField] private Vector2Int cell;

        public RoomDoorDirection Direction => direction;
        public RoomGridPosition Cell => new(cell.x, cell.y);
        public RoomDoorKey Key => new(Cell, direction);
        public void ConfigureCell(Vector2Int configuredCell) => cell = configuredCell;
        public RoomDoorway Doorway => doorway;
        public Transform EntryPoint => entryPoint;
        public DoorController Blocker => blocker;
        public GameObject Seal => seal;
        public bool IsConnected => doorway != null && doorway.gameObject.activeSelf;

        public void Configure(RoomDoorDirection configuredDirection, RoomDoorway configuredDoorway,
            Transform configuredEntryPoint, DoorController configuredBlocker, GameObject configuredSeal)
        {
            direction = configuredDirection; doorway = configuredDoorway; entryPoint = configuredEntryPoint;
            blocker = configuredBlocker; seal = configuredSeal;
        }

        public void Bind(RoomGraphController graph, RoomNode source, RoomNode destination,
            Transform destinationEntryPoint, RoomController requiredClearedRoom,
            bool requiresKey = false, RoomRunState keyLockState = null, bool isSealed = false,
            bool allowsCombatExit = false)
        {
            // A sealed hidden passage keeps its destination but stays a wall until it opens.
            bool connected = destination != null && !isSealed;
            if (doorway != null)
            {
                doorway.Configure(graph, source, destination, destinationEntryPoint, requiredClearedRoom,
                    false, requiresKey, keyLockState, blocker);
                doorway.ConfigureCombatExit(allowsCombatExit);
                doorway.gameObject.SetActive(connected);
            }
            if (blocker != null)
            {
                blocker.ConfigureEncounterLock(allowsCombatExit);
                blocker.SetKeyLocked(connected && requiresKey && keyLockState?.IsKeyLockOpen != true);
                blocker.gameObject.SetActive(connected);
            }
            if (seal != null) seal.SetActive(!connected);
        }
    }
}
