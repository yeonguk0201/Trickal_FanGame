using System;
using System.Collections.Generic;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Chapel
{
    // Chapel-1: dresses a built secret room as the 교단 the way a shop room is dressed (ShopRoomDecor): the chapel
    // map replaces the village art, each side shows its broken arch while connected and its whole wall otherwise, and
    // the front wall strips cover actors. Walls, door colliders and door rules stay with the room.
    [DisallowMultipleComponent]
    public sealed class ChapelRoomDecor : MonoBehaviour
    {
        public const string RootName = "Chapel Decor";
        public const string MapName = "Chapel Map";
        public const string SideBoundaryRootName = "Fairy Village Wall Boundaries";
        // 2026-12-01 Play 피드백: the village rooms leave their side door gap at local y -0.18..0.72, above the 교단's
        // painted holes (source y 355-568, local +1.17..-0.99). The chapel moves each side gap down into its hole by
        // reshaping the side wall boundaries, so the player walks in where the hole is drawn.
        public const float SideDoorGapBottom = -0.95f;
        public const float SideDoorGapTop = 0.05f;

        private readonly List<(RoomDoorSlot Slot, SpriteRenderer Open, SpriteRenderer Closed)> doors = new();
        private RoomDoorSlot downSlot;
        private SpriteRenderer foregroundCenter;
        private SpriteRenderer downDoorFront;

        public SpriteRenderer MapRenderer { get; private set; }

        public static ChapelRoomDecor Build(Transform parent, ChapelDefinition definition, RoomPrefab room)
        {
            if (parent == null || definition == null || room == null) return null;
            Transform content = room.Node.ContentRoot.transform;
            if (!ShopRoomDecor.FitsRoom(content)) return null;

            GameObject rootObject = new(RootName);
            rootObject.transform.SetParent(parent, false);
            ChapelRoomDecor decor = rootObject.AddComponent<ChapelRoomDecor>();
            ShopRoomDecor.HideVillageArt(content);
            decor.MapRenderer = decor.Draw(MapName, definition.Map, Vector2.zero, ShopRoomDecor.MapSortingOrder);
            foreach (RoomDoorSlot slot in room.DoorSlots)
            {
                ShopDecorDefinition.DoorArt open = ChapelDefinition.Find(definition.Doors, slot.Direction);
                ShopDecorDefinition.DoorArt closed = ChapelDefinition.Find(definition.ClosedDoors, slot.Direction);
                if (open == null || closed == null) continue;
                decor.doors.Add((slot,
                    decor.Draw($"Chapel Door {slot.Direction}", open.art.sprite, open.art.position,
                        ShopRoomDecor.DoorSortingOrder),
                    decor.Draw($"Chapel Wall {slot.Direction}", closed.art.sprite, closed.art.position,
                        ShopRoomDecor.DoorSortingOrder)));
                if (slot.Direction == RoomDoorDirection.Down) decor.downSlot = slot;
            }

            decor.Draw("Chapel Foreground Left", definition.ForegroundLeft.sprite, definition.ForegroundLeft.position,
                ShopRoomDecor.ForegroundSortingOrder);
            decor.Draw("Chapel Foreground Right", definition.ForegroundRight.sprite,
                definition.ForegroundRight.position, ShopRoomDecor.ForegroundSortingOrder);
            decor.foregroundCenter = decor.Draw("Chapel Foreground Center", definition.ForegroundCenter.sprite,
                definition.ForegroundCenter.position, ShopRoomDecor.ForegroundSortingOrder);
            decor.downDoorFront = decor.Draw("Chapel Door Down Front", definition.DownDoorFront.sprite,
                definition.DownDoorFront.position, ShopRoomDecor.ForegroundSortingOrder);
            ShopRoomDecor.FitSideDoors(room, definition.SideInset);
            if (!TryMoveSideDoorGaps(content))
                Debug.LogError($"[ChapelRoomDecor] {room.name} has no side wall boundaries to move.", room);
            decor.Refresh();
            return decor;
        }

        public static bool TryMoveSideDoorGaps(Transform content)
        {
            Transform root = content != null ? content.Find(SideBoundaryRootName) : null;
            if (root == null) return false;
            foreach (string side in new[] { "Left", "Right" })
            {
                BoxCollider2D upper = root.Find(side + " Upper")?.GetComponent<BoxCollider2D>();
                BoxCollider2D lower = root.Find(side + " Lower")?.GetComponent<BoxCollider2D>();
                if (upper == null || lower == null) return false;
                SetVerticalSpan(upper, content, SideDoorGapTop, LocalEdge(upper, content, true));
                SetVerticalSpan(lower, content, LocalEdge(lower, content, false), SideDoorGapBottom);
            }

            return true;
        }

        // The collider's top (or bottom) edge in the room content's space. From its shape, not Collider2D.bounds,
        // which is empty while the room is hidden (rooms are built hidden).
        public static float LocalEdge(BoxCollider2D collider, Transform content, bool top)
        {
            float y = collider.offset.y + (top ? 0.5f : -0.5f) * collider.size.y;
            return content.InverseTransformPoint(collider.transform.TransformPoint(new Vector3(collider.offset.x, y, 0f))).y;
        }

        private static void SetVerticalSpan(BoxCollider2D collider, Transform content, float bottom, float top)
        {
            Transform owner = collider.transform;
            float LocalY(float contentY) =>
                owner.InverseTransformPoint(content.TransformPoint(new Vector3(0f, contentY, 0f))).y;
            float localBottom = LocalY(bottom), localTop = LocalY(top);
            collider.size = new Vector2(collider.size.x, Mathf.Abs(localTop - localBottom));
            collider.offset = new Vector2(collider.offset.x, (localTop + localBottom) * 0.5f);
        }

        private SpriteRenderer Draw(string objectName, Sprite sprite, Vector2 position, int sortingOrder)
        {
            GameObject child = new(objectName);
            child.transform.SetParent(transform, false);
            child.transform.localPosition = position;
            SpriteRenderer renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        private void OnEnable() => Refresh();
        // A hidden passage can open or close while the player stands in this room.
        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            foreach ((RoomDoorSlot slot, SpriteRenderer open, SpriteRenderer closed) in doors)
            {
                bool connected = slot != null && slot.IsConnected;
                open.enabled = connected;
                closed.enabled = !connected;
            }
            bool downOpen = downSlot != null && downSlot.IsConnected;
            if (foregroundCenter != null) foregroundCenter.enabled = !downOpen;
            if (downDoorFront != null) downDoorFront.enabled = downOpen;
        }
    }
}
