using System;
using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Room
{
    // Ell-0 (docs/plans/active/40-multi-cell-rooms-plan.md): the floor-grid cells a room covers. Cells are offsets
    // from the room's anchor (GeneratedRoomNode.GridPosition); a multi-cell shape lies in the 2x2 block whose
    // lower-left cell is the anchor, and the anchor itself may be the empty cell. Append only: stored in templates.
    public enum RoomShapeKind
    {
        Single = 0,
        // ㄱ: the lower-left cell is empty.
        EllGiyeok = 1,
        // ㄴ: the upper-right cell is empty.
        EllNieun = 2,
        // ┏: the lower-right cell is empty.
        EllGiyeokFlip = 3,
        // ┛: the upper-left cell is empty.
        EllNieunFlip = 4,
    }

    // One door place of a shape: the cell (anchor offset) and the side of that cell it opens on.
    public readonly struct RoomDoorKey : IEquatable<RoomDoorKey>
    {
        public RoomDoorKey(RoomGridPosition cell, RoomDoorDirection direction)
        {
            Cell = cell;
            Direction = direction;
        }

        public RoomGridPosition Cell { get; }
        public RoomDoorDirection Direction { get; }
        public bool Equals(RoomDoorKey other) => Cell.Equals(other.Cell) && Direction == other.Direction;
        public override bool Equals(object obj) => obj is RoomDoorKey other && Equals(other);
        public override int GetHashCode() => (Cell.X * 397) ^ (Cell.Y * 31) ^ (int)Direction;
        public override string ToString() => $"{Direction}@{Cell}";
    }

    public static class RoomShapes
    {
        public static readonly RoomShapeKind[] MultiCellKinds =
        {
            RoomShapeKind.EllGiyeok, RoomShapeKind.EllNieun, RoomShapeKind.EllGiyeokFlip, RoomShapeKind.EllNieunFlip,
        };

        public static readonly RoomDoorDirection[] Directions =
            { RoomDoorDirection.Left, RoomDoorDirection.Right, RoomDoorDirection.Up, RoomDoorDirection.Down };

        public static readonly RoomGridPosition Origin = new(0, 0);

        private static readonly RoomGridPosition[] SingleCells = { Origin };
        // Cells run top row first, left to right, so door order reads like the room.
        private static readonly RoomGridPosition[] GiyeokCells = { new(0, 1), new(1, 1), new(1, 0) };
        private static readonly RoomGridPosition[] NieunCells = { new(0, 1), new(0, 0), new(1, 0) };
        private static readonly RoomGridPosition[] GiyeokFlipCells = { new(0, 1), new(1, 1), new(0, 0) };
        private static readonly RoomGridPosition[] NieunFlipCells = { new(1, 1), new(0, 0), new(1, 0) };
        private static readonly Dictionary<RoomShapeKind, RoomDoorKey[]> OuterDoorCache = new();

        public static bool IsDefined(RoomShapeKind kind) => Enum.IsDefined(typeof(RoomShapeKind), kind);
        public static bool IsMultiCell(RoomShapeKind kind) => kind != RoomShapeKind.Single;

        public static IReadOnlyList<RoomGridPosition> Cells(RoomShapeKind kind) => kind switch
        {
            RoomShapeKind.EllGiyeok => GiyeokCells,
            RoomShapeKind.EllNieun => NieunCells,
            RoomShapeKind.EllGiyeokFlip => GiyeokFlipCells,
            RoomShapeKind.EllNieunFlip => NieunFlipCells,
            _ => SingleCells,
        };

        // Stable IDs (Room Profile and Layout names use them).
        public static string Id(RoomShapeKind kind) => kind switch
        {
            RoomShapeKind.EllGiyeok => "ell-giyeok",
            RoomShapeKind.EllNieun => "ell-nieun",
            RoomShapeKind.EllGiyeokFlip => "ell-giyeok-flip",
            RoomShapeKind.EllNieunFlip => "ell-nieun-flip",
            _ => "single",
        };

        public static bool Contains(RoomShapeKind kind, RoomGridPosition offset)
        {
            foreach (RoomGridPosition cell in Cells(kind))
                if (cell.Equals(offset)) return true;
            return false;
        }

        // The cell of the 2x2 block a multi-cell shape leaves empty.
        public static RoomGridPosition EmptyCell(RoomShapeKind kind)
        {
            for (int y = 1; y >= 0; y--)
            for (int x = 0; x <= 1; x++)
                if (!Contains(kind, new RoomGridPosition(x, y))) return new RoomGridPosition(x, y);
            throw new ArgumentException($"{kind} leaves no cell of its block empty.", nameof(kind));
        }

        public static RoomGridPosition Add(RoomGridPosition first, RoomGridPosition second) =>
            new(first.X + second.X, first.Y + second.Y);

        public static RoomGridPosition Subtract(RoomGridPosition first, RoomGridPosition second) =>
            new(first.X - second.X, first.Y - second.Y);

        // Every side of a cell that faces outside the shape: one door place each, cells in Cells order and sides in
        // Directions order. A single room has its four doors on the anchor.
        public static IReadOnlyList<RoomDoorKey> OuterDoors(RoomShapeKind kind)
        {
            lock (OuterDoorCache)
            {
                if (OuterDoorCache.TryGetValue(kind, out RoomDoorKey[] cached)) return cached;
                List<RoomDoorKey> doors = new();
                foreach (RoomGridPosition cell in Cells(kind))
                foreach (RoomDoorDirection direction in Directions)
                    if (!Contains(kind, cell.Offset(direction))) doors.Add(new RoomDoorKey(cell, direction));
                cached = doors.ToArray();
                OuterDoorCache.Add(kind, cached);
                return cached;
            }
        }

        public static bool IsOuterDoor(RoomShapeKind kind, RoomDoorKey key)
        {
            foreach (RoomDoorKey door in OuterDoors(kind))
                if (door.Equals(key)) return true;
            return false;
        }

        // World center of a room: its anchor cell for a single room, the middle of its 2x2 block otherwise.
        public static Vector2 WorldCenter(RoomGridPosition anchor, RoomShapeKind kind, Vector2 gridSpacing)
        {
            Vector2 center = new(anchor.X * gridSpacing.x, anchor.Y * gridSpacing.y);
            return IsMultiCell(kind) ? center + gridSpacing * 0.5f : center;
        }

        // The center of one cell in room-local space. The cells of a multi-cell room touch (no wall between them),
        // so each cell is half the room's interior size.
        public static Vector2 LocalCellCenter(RoomShapeKind kind, RoomGridPosition cell, Vector2 interiorSize)
        {
            if (!IsMultiCell(kind)) return Vector2.zero;
            return new Vector2((cell.X - 0.5f) * interiorSize.x * 0.5f, (cell.Y - 0.5f) * interiorSize.y * 0.5f);
        }

        public static Vector2 CellSize(RoomShapeKind kind, Vector2 interiorSize) =>
            IsMultiCell(kind) ? interiorSize * 0.5f : interiorSize;

        // Ell-1: every cell of a multi-cell room is a Basic room, so the room is their 2x2 block.
        public static Vector2 MultiCellInteriorSize => RoomLayout.RoomSize * 2f;
        public const string BlockedFootprintPrefix = "shape-block";
        // Half the gap the blocked quadrant leaves at each inner door: wider than the required door passage
        // (RoomLayout.DoorOpeningLength) and on the Layout grid.
        public const float InnerDoorGapHalf = 1.5f;

        // The cell beside both others (the bend), diagonal from the empty cell. A single room's only cell.
        public static RoomGridPosition HubCell(RoomShapeKind kind)
        {
            if (!IsMultiCell(kind)) return Origin;
            RoomGridPosition empty = EmptyCell(kind);
            return new RoomGridPosition(1 - empty.X, 1 - empty.Y);
        }

        // The wall band between a Basic cell's edge and its walkable floor, per axis.
        public static Vector2 CellWallMargin()
        {
            Rect floor = FairyVillageRoomGeometry.WalkableFloor(RoomLayout.RoomSize);
            return (RoomLayout.RoomSize - floor.size) * 0.5f;
        }

        // Ell-1: the parts of a multi-cell room's movement bounds that its empty cell blocks, in room-local space.
        // They are the empty cell and the wall bands of the two cells beside it, cut open where those cells have their
        // inner doors. Every edge is on the Layout grid and the rectangles only touch, so Layout checks
        // (RoomObstacleLayout) take them as fixed obstacles. A single room has none.
        public static Rect[] BlockedRects(RoomShapeKind kind)
        {
            if (!IsMultiCell(kind)) return Array.Empty<Rect>();
            Vector2 interior = MultiCellInteriorSize;
            Vector2 margin = CellWallMargin();
            Vector2 outer = interior * 0.5f - margin;
            RoomGridPosition empty = EmptyCell(kind);
            // Worked out with the empty cell lower left (ㄱ) and mirrored for the other shapes.
            float mirrorX = empty.X == 0 ? 1f : -1f, mirrorY = empty.Y == 0 ? 1f : -1f;
            Vector2 door = new(-interior.x * 0.25f, -interior.y * 0.25f);
            const float step = 0.5f;
            Rect[] canonical =
            {
                Rect.MinMaxRect(-outer.x, -outer.y, -step, -step),
                Rect.MinMaxRect(-outer.x, -step, door.x - InnerDoorGapHalf, margin.y),
                Rect.MinMaxRect(door.x + InnerDoorGapHalf, -step, margin.x, margin.y),
                Rect.MinMaxRect(-step, -outer.y, margin.x, door.y - InnerDoorGapHalf),
                Rect.MinMaxRect(-step, door.y + InnerDoorGapHalf, margin.x, -step),
            };
            Rect[] rects = new Rect[canonical.Length];
            for (int index = 0; index < canonical.Length; index++)
            {
                Rect rect = canonical[index];
                float x0 = rect.xMin * mirrorX, x1 = rect.xMax * mirrorX;
                float y0 = rect.yMin * mirrorY, y1 = rect.yMax * mirrorY;
                rects[index] = Rect.MinMaxRect(Mathf.Min(x0, x1), Mathf.Min(y0, y1), Mathf.Max(x0, x1),
                    Mathf.Max(y0, y1));
            }

            return rects;
        }

        // The room's outer outline (the minimap silhouette): its interior rectangle, or the ㄱ around the empty cell.
        public static Vector2[] Outline(RoomShapeKind kind, Vector2 interiorSize)
        {
            Vector2 half = interiorSize * 0.5f;
            if (!IsMultiCell(kind))
                return new[] { new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y), half,
                    new Vector2(-half.x, half.y) };
            RoomGridPosition empty = EmptyCell(kind);
            float mirrorX = empty.X == 0 ? 1f : -1f, mirrorY = empty.Y == 0 ? 1f : -1f;
            Vector2[] canonical =
            {
                new(0f, -half.y), new(half.x, -half.y), new(half.x, half.y), new(-half.x, half.y),
                new(-half.x, 0f), Vector2.zero,
            };
            Vector2[] points = new Vector2[canonical.Length];
            for (int index = 0; index < canonical.Length; index++)
                points[index] = new Vector2(canonical[index].x * mirrorX, canonical[index].y * mirrorY);
            return points;
        }

        // The world rectangles a room covers: its interior for a single room, one per cell otherwise.
        public static Rect[] WorldRects(RoomGridPosition anchor, RoomShapeKind kind, Vector2 interiorSize,
            Vector2 gridSpacing)
        {
            Vector2 center = WorldCenter(anchor, kind, gridSpacing);
            Vector2 size = CellSize(kind, interiorSize);
            IReadOnlyList<RoomGridPosition> cells = Cells(kind);
            Rect[] rects = new Rect[cells.Count];
            for (int index = 0; index < cells.Count; index++)
            {
                Vector2 cellCenter = center + LocalCellCenter(kind, cells[index], interiorSize);
                rects[index] = new Rect(cellCenter - size * 0.5f, size);
            }

            return rects;
        }
    }
}
