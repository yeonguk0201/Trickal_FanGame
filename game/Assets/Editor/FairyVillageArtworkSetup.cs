using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class FairyVillageArtworkSetup
    {
        public const string Folder = "Assets/Rooms/Artwork/FairyVillage/";
        public const string RootName = "Fairy Village Tiles";
        public const string BoundaryName = "Fairy Village Wall Boundaries";
        public const string SealBoundaryName = "Fairy Village Seal Boundary";
        public const string ForegroundName = "Fairy Village Foreground";
        public const string ForegroundMaskPath = Folder + "wall-foreground-cutout-v1.png";
        public const string OpenDoorMaskPath = Folder + "door-open-foreground-cutout-v1.png";
        public const string ClosedDoorMaskPath = Folder + "door-closed-foreground-cutout-v1.png";
        public const string ClosedBoundaryName = "Fairy Village Closed Door Boundary";
        public const float MasterScale = FairyVillageRoomGeometry.MasterScale;
        // The lower corner cuts also hold the foot of the side walls. Only the lower hedge, up to its top edge
        // (source Y=783 in the 221 px tall bottom row), may cover actors; the side wall above it must not.
        public const float CornerForegroundCutoff = (941f - 783f) / 221f;
        public static readonly string[] DoorFamilies = { "shop", "treasure", "boss", "secret" };
        public static string FamilyPath(string family, string state, int version = 2) => Folder + $"room-{family}-{state}-v{version}.png";
        public static int FamilyVersion(string family, RoomDoorDirection direction) => family switch {
            "shop" => 2, "secret" => direction == RoomDoorDirection.Down ? 2 : 1,
            _ => direction == RoomDoorDirection.Left || direction == RoomDoorDirection.Right ? 3 : 1 };
        public static string FamilyMaskPath(string family, string state) =>
            Folder + $"door-{family}-{state}-cutout-v{(family == "shop" || family == "secret" ? 2 : 1)}.png";
        // Common registered cuts preserve corner and door scale; long wall/grass spans resize together.
        private static readonly int[] SourceX = { 50, 220, 690, 982, 1452, 1622 };
        private static readonly int[] SourceY = { 0, 190, 300, 560, 720, 941 };
        private static readonly string[] Walls = { "Top Left Wall", "Top Right Wall", "Bottom Left Wall",
            "Bottom Right Wall", "Left Upper Wall", "Left Lower Wall", "Right Upper Wall", "Right Lower Wall" };

        [MenuItem("Trickal Fan Game/Artwork/Apply Fairy Village Tiles and Walls")]
        public static void Setup()
        {
            ImportForegroundMask(ForegroundMaskPath);
            ImportForegroundMask(OpenDoorMaskPath);
            ImportForegroundMask(ClosedDoorMaskPath);
            Slice("open"); Slice("closed"); Slice("locked"); Slice("sealed");
            foreach (string family in DoorFamilies)
            {
                SliceFamily(family, "open");
                if (family != "shop") SliceFamily(family, "open", 1);
                ImportForegroundMask(FamilyMaskPath(family, "open"));
                if (family == "secret") continue;
                SliceFamily(family, "closed");
                if (family != "shop") SliceFamily(family, "closed", 1);
                ImportForegroundMask(FamilyMaskPath(family, "closed"));
            }
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "ConnectedRoom.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Invalid connected room shader.");
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "connected-room.mat");
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, Folder + "connected-room.mat"); }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            foreach (string path in PrefabPaths()) Apply(path, material);
            AssetDatabase.SaveAssets();
            Debug.Log("Connected Fairy Village modules applied to all templates. Start a new run to refresh rooms.");
        }

        // Re-applies the connected artwork to one room Prefab whose walls a Layout setup has just rebuilt.
        public static void ApplyToPrefab(string path)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "connected-room.mat");
            if (material == null)
                throw new InvalidOperationException("Run Apply Fairy Village Tiles and Walls before a Layout setup.");
            Apply(path, material);
        }

        // Ell-1: multi-cell rooms are painted cell by cell (ApplyMultiCell), never with the one-room bands.
        public static string[] PrefabPaths() => AssetDatabase.FindAssets("t:Prefab", new[] { Week8GridFloorSetup.PrefabFolder })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<RoomPrefab>() is RoomPrefab room &&
                                                              !RoomShapes.IsMultiCell(room.Shape))
            .OrderBy(p => p).ToArray();

        // Ell-1 (docs/plans/active/40-multi-cell-rooms-plan.md): paints a multi-cell room from the Basic room's master.
        // The floor is one continuous grass pattern over all cells (no joints between cells). Each straight edge of the
        // room outline is one wall run, cut only by its doors, with the master's corner modules at the outer corners;
        // at the inner corner the horizontal run reaches over the end of the vertical one (its own art is Ell-3). The
        // door art comes with the door slots, which are copies of the Basic room's. Also builds the wall colliders:
        // the outer bands with their door apertures, and the blocked quadrant (RoomShapes.BlockedRects) with its inner
        // door apertures.
        public static void ApplyMultiCell(RoomPrefab room)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "connected-room.mat");
            if (material == null)
                throw new InvalidOperationException("Run Apply Fairy Village Tiles and Walls before the multi-cell setup.");
            RoomShapeKind shape = room.Shape;
            if (!RoomShapes.IsMultiCell(shape)) throw new InvalidOperationException("ApplyMultiCell needs a multi-cell room.");
            Transform content = room.Node.ContentRoot.transform;
            Remove(content, RootName);
            Transform temporary = content.Find(Week14BasicRoomArtworkSetup.BackgroundObjectName);
            if (temporary != null) temporary.gameObject.SetActive(false);
            Transform root = new GameObject(RootName).transform;
            root.SetParent(content, false);
            Vector2 cell = RoomLayout.RoomSize;
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            float nativeScale = NativeScale(cell);
            MultiCellBands bands = new(nativeScale);
            Rect bounds = new(-interior * 0.5f, interior);

            // Floor: the master's open grass (clear of the walls' shading), mirrored in one phase across every cell.
            Sprite grass = Load("open", "patch-2-2");
            Texture2D master = grass.texture;
            Rect source = new(FloorSourcePixels.x / master.width, 1f - FloorSourcePixels.yMax / master.height,
                FloorSourcePixels.width / master.width, FloorSourcePixels.height / master.height);
            Vector2 period = FloorSourcePixels.size * nativeScale;
            foreach (RoomGridPosition covered in RoomShapes.Cells(shape))
            {
                Rect rect = new(Vector2.zero, cell) { center = RoomShapes.LocalCellCenter(shape, covered, interior) };
                // Stop beneath opaque masonry. Shared cell edges must keep their full extent and UV phase.
                bool Exposed(RoomDoorDirection side) => !RoomShapes.Contains(shape, covered.Offset(side));
                float inset = 36f * nativeScale;
                if (Exposed(RoomDoorDirection.Left)) rect.xMin += inset;
                if (Exposed(RoomDoorDirection.Right)) rect.xMax -= inset;
                if (Exposed(RoomDoorDirection.Up)) rect.yMax -= inset;
                if (Exposed(RoomDoorDirection.Down)) rect.yMin += inset;
                SpriteRenderer floor = Draw(root, content, $"Grass Floor {covered.X}{covered.Y}", grass, rect, material,
                    nativeScale);
                floor.sortingOrder = -101;
                ConnectedRoomPatch patch = floor.GetComponent<ConnectedRoomPatch>();
                patch.Configure(floor, new Vector2(rect.width / period.x, rect.height / period.y));
                patch.ConfigureContinuous(new Vector2((rect.xMin - bounds.xMin) / period.x,
                    (rect.yMin - bounds.yMin) / period.y), source);
            }

            foreach (WallRun run in WallRuns(shape, interior, bands))
            {
                bool horizontal = !RoomLayout.IsSideDoor(run.Direction);
                int fixedIndex = run.Direction switch {
                    RoomDoorDirection.Up => 0, RoomDoorDirection.Down => 4, RoomDoorDirection.Left => 0, _ => 4 };
                float from = run.Start + (horizontal ? bands.Edge : 0f);
                float to = run.End - (horizontal ? bands.Edge : 0f);
                // Carry the actual wall and its painted shadow underneath the elbow.
                float overlap = 78f * nativeScale;
                if (horizontal && !run.StartConvex) from -= overlap;
                if (horizontal && !run.EndConvex) to += overlap;
                float firstEdge = from;
                // Corner modules close both ends of every horizontal run: at an outer corner, and at the inner corner,
                // where the run reaches over the vertical wall and the corner's rounded hedge caps it.
                if (horizontal)
                {
                    DrawModule(run, 0, run.Start, run.Start + bands.Edge, !run.StartConvex);
                    DrawModule(run, 4, run.End - bands.Edge, run.End, !run.EndConvex);
                }

                int segment = 0;
                foreach ((float doorFrom, float doorTo) in run.Doors.OrderBy(door => door.Item1))
                {
                    DrawModule(run, segment++ == 0 ? 1 : 3, from, doorFrom);
                    from = doorTo;
                }

                DrawModule(run, segment == 0 ? 1 : 3, from, to);

                void DrawModule(WallRun wall, int along, float start, float end, bool innerCorner = false)
                {
                    if (end - start <= 0.001f) return;
                    int col = horizontal ? along : fixedIndex, row = horizontal ? fixedIndex : along;
                    // Vertical runs count downward (-y) from the top, as the master's rows do.
                    Rect rect = horizontal
                        ? Rect.MinMaxRect(start, wall.AcrossMin, end, wall.AcrossMax)
                        : Rect.MinMaxRect(wall.AcrossMin, -end, wall.AcrossMax, -start);
                    if (innerCorner)
                    {
                        Sprite elbow = AssetDatabase.LoadAssetAtPath<Sprite>(Folder +
                            (row == 0 ? "hedge-elbow.png" : col == 0 ? "giyeok-flip-stone-turn.png" : "giyeok-stone-turn.png"));
                        if (elbow == null) throw new InvalidOperationException("Missing Fairy Village hedge elbow.");
                        SpriteRenderer turn = Draw(root, content, "Hedge Elbow", elbow, rect, material, nativeScale);
                        turn.sortingOrder = -98;
                        turn.GetComponent<ConnectedRoomPatch>().ConfigureElbow(col == 0, row == 0);
                        if (row == 4)
                        {
                            SpriteRenderer lip = Draw(root, content, ForegroundName + " Elbow", elbow, rect, material, nativeScale);
                            lip.sortingOrder = 21;
                            lip.GetComponent<ConnectedRoomPatch>().ConfigureElbow(col == 0, false, true);
                        }
                        return;
                    }
                    Sprite sprite = Load("open", $"patch-{col}-{row}");
                    string name = $"Connected Patch {wall.Direction} {rect.center.x:0.0} {rect.center.y:0.0}";
                    SpriteRenderer module = Draw(root, content, name, sprite, rect, material, nativeScale);
                    // Horizontal runs lie over the ends of the vertical ones at the inner corner.
                    if (horizontal) module.sortingOrder = -99;
                    // An outer corner module carries walls on two sides and keeps its edges; the others fade their
                    // painted grass into the floor.
                    if (along is 1 or 3)
                    {
                        Vector4 fade = InwardFade(wall.Direction);
                        float feather = 38f * nativeScale / (end - start);
                        if (!wall.StartConvex && Mathf.Approximately(start, firstEdge)) fade[horizontal ? 0 : 3] = feather;
                        if (!wall.EndConvex && Mathf.Approximately(end, to)) fade[horizontal ? 2 : 1] = feather;
                        module.GetComponent<ConnectedRoomPatch>().SetEdgeFade(fade);
                    }
                    else if (horizontal && along is 0 or 4)
                        module.GetComponent<ConnectedRoomPatch>().SetEdgeFade(
                            InwardFade(wall.Direction) + InwardFade(col == 0 ? RoomDoorDirection.Left : RoomDoorDirection.Right));
                    if (row == 4)
                    {
                        Rect front = rect;
                        if (!wall.StartConvex && Mathf.Approximately(start, firstEdge)) front.xMin += overlap - 24f * nativeScale;
                        if (!wall.EndConvex && Mathf.Approximately(end, to)) front.xMax -= overlap - 24f * nativeScale;
                        DrawForeground(root, content, $"{ForegroundName} {front.center.x:0.0} {front.center.y:0.0}", sprite,
                            front, material, nativeScale, cutoff: IsLowerCornerCell(col, row) ? CornerForegroundCutoff : 1f);
                    }
                }
            }

            // The door art keeps the Basic room's patches; their grass edge fades into the floor like the walls'.
            foreach (RoomDoorSlot slot in room.DoorSlots)
            foreach (Transform art in new[] { slot.Blocker.transform.Find("Fairy Village Door"),
                         slot.Seal.transform.Find("Fairy Village Seal") })
            {
                if (art == null || !art.TryGetComponent(out ConnectedRoomPatch doorPatch))
                    throw new InvalidOperationException($"Multi-cell door slot {slot.name} is missing its door art.");
                doorPatch.SetEdgeFade(InwardFade(slot.Direction));
            }

            foreach (string wallName in Walls)
            {
                Transform wall = content.Find(wallName);
                if (wall == null) throw new InvalidOperationException("Multi-cell room is missing " + wallName);
                wall.GetComponent<SpriteRenderer>().enabled = false;
                if (wall.TryGetComponent(out BoxCollider2D placeholder)) placeholder.enabled = false;
            }

            BuildMultiCellWallBoundaries(content, shape);
        }

        // The grass a wall module paints between its stones and the floor (source pixels over the band's width),
        // faded into the continuous floor: left, bottom, right, top.
        private static Vector4 InwardFade(RoomDoorDirection wall) => wall switch {
            RoomDoorDirection.Up => new Vector4(0f, 40f / 190f, 0f, 0f),
            RoomDoorDirection.Down => new Vector4(0f, 0f, 0f, 55f / 221f),
            RoomDoorDirection.Left => new Vector4(0f, 0f, 30f / 170f, 0f),
            _ => new Vector4(38f / 170f, 0f, 0f, 0f) };

        // Open grass in the master, away from the walls' shading and the doors (source pixels, top-left origin).
        private static readonly Rect FloorSourcePixels = Rect.MinMaxRect(280, 250, 1392, 680);

        // The Basic room's band measurements around one cell (see Apply): wall band widths and the door openings.
        private readonly struct MultiCellBands
        {
            public readonly float Edge, Top, Bottom, Margin, DoorHalf, SideDoorBelow, SideDoorAbove;

            public MultiCellBands(float nativeScale)
            {
                Edge = 170 * nativeScale;
                Top = 190 * nativeScale;
                Bottom = 221 * nativeScale;
                Margin = (941 * MasterScale - 9) * 0.5f * (nativeScale / MasterScale);
                DoorHalf = 146 * nativeScale;
                SideDoorBelow = 89.5f * nativeScale;
                SideDoorAbove = 170.5f * nativeScale;
            }
        }

        // One straight wall of the room outline: along X for Up/Down (Start..End left to right), along Y for Left/Right
        // (Start..End measured downward, i.e. -y, so Start is the top). Across is the band's extent.
        private sealed class WallRun
        {
            public RoomDoorDirection Direction;
            public float Start, End, AcrossMin, AcrossMax;
            public bool StartConvex, EndConvex;
            public readonly List<(float, float)> Doors = new();
        }

        private static List<WallRun> WallRuns(RoomShapeKind shape, Vector2 interior, MultiCellBands bands)
        {
            Vector2 cell = RoomLayout.RoomSize, half = cell * 0.5f;
            List<WallRun> runs = new();
            foreach (RoomDoorDirection direction in RoomShapes.Directions)
            {
                bool horizontal = !RoomLayout.IsSideDoor(direction);
                // Walled cell sides, grouped into straight runs along the side.
                List<RoomGridPosition> walled = RoomShapes.Cells(shape)
                    .Where(covered => !RoomShapes.Contains(shape, covered.Offset(direction)))
                    .OrderBy(covered => horizontal ? covered.X : -covered.Y).ToList();
                while (walled.Count > 0)
                {
                    List<RoomGridPosition> group = new() { walled[0] };
                    walled.RemoveAt(0);
                    RoomDoorDirection next = horizontal ? RoomDoorDirection.Right : RoomDoorDirection.Down;
                    while (walled.Count > 0 && walled[0].Equals(group[^1].Offset(next)))
                    {
                        group.Add(walled[0]);
                        walled.RemoveAt(0);
                    }

                    RoomGridPosition first = group[0], last = group[^1];
                    Vector2 a = RoomShapes.LocalCellCenter(shape, first, interior);
                    Vector2 b = RoomShapes.LocalCellCenter(shape, last, interior);
                    RoomDoorDirection back = horizontal ? RoomDoorDirection.Left : RoomDoorDirection.Up;
                    WallRun run = new()
                    {
                        Direction = direction,
                        // A run end is concave where the outline turns inward: the cell beyond it belongs to the room.
                        StartConvex = !RoomShapes.Contains(shape, first.Offset(back)),
                        EndConvex = !RoomShapes.Contains(shape, last.Offset(next))
                    };
                    if (horizontal)
                    {
                        float y = direction == RoomDoorDirection.Up ? a.y + half.y + bands.Margin : a.y - half.y - bands.Margin;
                        run.AcrossMin = direction == RoomDoorDirection.Up ? y - bands.Top : y;
                        run.AcrossMax = direction == RoomDoorDirection.Up ? y : y + bands.Bottom;
                        // At the inner corner the horizontal run reaches over the end of the vertical one.
                        run.Start = a.x - half.x - (run.StartConvex ? 0f : bands.Edge);
                        run.End = b.x + half.x + (run.EndConvex ? 0f : bands.Edge);
                        foreach (RoomGridPosition covered in group)
                        {
                            float x = RoomShapes.LocalCellCenter(shape, covered, interior).x;
                            run.Doors.Add((x - bands.DoorHalf, x + bands.DoorHalf));
                        }
                    }
                    else
                    {
                        run.AcrossMin = direction == RoomDoorDirection.Left ? a.x - half.x : a.x + half.x - bands.Edge;
                        run.AcrossMax = run.AcrossMin + bands.Edge;
                        // Between the horizontal bands: the cell's own band at a convex end, the band of the run that
                        // crosses the inner corner at a concave one (a Down band above, an Up band below).
                        // A concave end tucks halfway under that band, so no floor shows between them.
                        float top = a.y + half.y + (run.StartConvex ? bands.Margin - bands.Top
                            : bands.Bottom * 0.5f - bands.Margin);
                        float bottom = b.y - half.y + (run.EndConvex ? bands.Bottom - bands.Margin
                            : bands.Margin - bands.Top * 0.5f);
                        run.Start = -top;
                        run.End = -bottom;
                        foreach (RoomGridPosition covered in group)
                        {
                            float y = RoomShapes.LocalCellCenter(shape, covered, interior).y;
                            run.Doors.Add((-(y + bands.SideDoorAbove), -(y - bands.SideDoorBelow)));
                        }
                    }

                    runs.Add(run);
                }
            }

            return runs;
        }

        private static void BuildMultiCellWallBoundaries(Transform content, RoomShapeKind shape)
        {
            Remove(content, BoundaryName);
            Transform root = new GameObject(BoundaryName).transform;
            root.SetParent(content, false);
            int layer = content.Find("Top Left Wall").gameObject.layer;
            int count = 0;
            void Wall(string name, Rect rect)
            {
                if (rect.width <= 0.0001f || rect.height <= 0.0001f) return;
                Transform wall = new GameObject($"{name} {++count}").transform;
                wall.SetParent(root, false);
                wall.gameObject.layer = layer;
                wall.localPosition = rect.center;
                wall.gameObject.AddComponent<BoxCollider2D>().size = rect.size;
            }

            Vector2 cell = RoomLayout.RoomSize, half = cell * 0.5f;
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            RoomGridPosition empty = RoomShapes.EmptyCell(shape);
            const float step = 0.5f;
            foreach (Rect blocked in RoomShapes.BlockedRects(shape)) Wall("Shape Block", blocked);
            foreach (RoomGridPosition covered in RoomShapes.Cells(shape))
            {
                Vector2 o = RoomShapes.LocalCellCenter(shape, covered, interior);
                Rect floor = WalkableFloor(cell);
                floor.position += o;
                bool Open(RoomDoorDirection direction) => RoomShapes.Contains(shape, covered.Offset(direction));
                foreach (RoomDoorDirection direction in RoomShapes.Directions)
                {
                    if (Open(direction)) continue;
                    bool side = RoomLayout.IsSideDoor(direction);
                    Vector2 aperture = DoorOpening(direction, cell);
                    float center = side ? o.y : o.x;
                    bool inner = covered.Offset(direction).Equals(empty);
                    // Across the wall: from the floor edge to the cell edge, or into the blocked quadrant's band.
                    float near = direction switch {
                        RoomDoorDirection.Up => floor.yMax, RoomDoorDirection.Down => floor.yMin,
                        RoomDoorDirection.Left => floor.xMin, _ => floor.xMax };
                    float far = direction switch {
                        RoomDoorDirection.Up => o.y + half.y, RoomDoorDirection.Down => o.y - half.y,
                        RoomDoorDirection.Left => o.x - half.x, _ => o.x + half.x };
                    if (inner) far += direction is RoomDoorDirection.Up or RoomDoorDirection.Right ? step : -step;
                    float acrossMin = Mathf.Min(near, far), acrossMax = Mathf.Max(near, far);
                    // Along the wall: the whole cell side for an outer wall (open neighbors continue it), and only the
                    // inner door gap for a side facing the empty cell, whose rest the blocked quadrant fills.
                    float alongMin, alongMax;
                    if (inner)
                    {
                        alongMin = center - RoomShapes.InnerDoorGapHalf;
                        alongMax = center + RoomShapes.InnerDoorGapHalf;
                    }
                    else if (side)
                    {
                        alongMin = Open(RoomDoorDirection.Down) ? o.y - half.y : floor.yMin;
                        alongMax = Open(RoomDoorDirection.Up) ? o.y + half.y : floor.yMax;
                    }
                    else
                    {
                        alongMin = o.x - half.x;
                        alongMax = o.x + half.x;
                    }

                    Rect Piece(float from, float to) => side
                        ? Rect.MinMaxRect(acrossMin, from, acrossMax, to)
                        : Rect.MinMaxRect(from, acrossMin, to, acrossMax);
                    string name = inner ? "Inner Door Wall" : "Outer Wall";
                    Wall(name, Piece(alongMin, center + aperture.x));
                    Wall(name, Piece(center + aperture.y, alongMax));
                }
            }
        }

        public static Vector2 RoomSize(Transform content) => new Vector2(
            2f * Mathf.Abs(content.Find("Right Upper Wall").localPosition.x) + RoomLayout.WallThickness,
            2f * Mathf.Abs(content.Find("Top Left Wall").localPosition.y) + RoomLayout.WallThickness);

        public static float NativeScale(Vector2 size) => FairyVillageRoomGeometry.NativeScale(size);

        private static void Apply(string path, Material material)
        {
            GameObject prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                RoomPrefab room = prefab.GetComponent<RoomPrefab>();
                if (!room.TryValidate(out string error)) throw new InvalidOperationException(path + ": " + error);
                Transform content = room.Node.ContentRoot.transform;
                Remove(content, RootName);
                Transform temporary = content.Find(Week14BasicRoomArtworkSetup.BackgroundObjectName);
                if (temporary != null) temporary.gameObject.SetActive(false);
                Transform root = new GameObject(RootName).transform;
                root.SetParent(content, false);
                Vector2 size = RoomSize(content);
                float nativeScale = NativeScale(size);
                BuildWallBoundaries(content, size);
                float edge = 170 * nativeScale, dw = 146 * nativeScale, dh = 130 * nativeScale;
                float[] x = { -size.x / 2, -size.x / 2 + edge, -dw, dw, size.x / 2 - edge, size.x / 2 };
                // Preserve the master painting's vertical scale; its emblem/stone margins may extend
                // slightly past the collision rectangle, like other decorative wall overhangs.
                float margin = (941 * MasterScale - 9) * 0.5f * (nativeScale / MasterScale);
                float[] y = { size.y / 2 + margin, size.y / 2 + margin - 190 * nativeScale,
                    170.5f * nativeScale, -89.5f * nativeScale,
                    -size.y / 2 - margin + 221 * nativeScale, -size.y / 2 - margin };
                if (Enumerable.Range(0, 5).Any(i => x[i + 1] <= x[i] || y[i] <= y[i + 1]))
                    throw new InvalidOperationException(path + " is too small for the connected artwork bands.");
                for (int row = 0; row < 5; row++)
                for (int col = 0; col < 5; col++)
                {
                    if (IsDoorCell(col, row)) continue;
                    Draw(root, content, col == 2 && row == 2 ? "Grass Floor" : $"Connected Patch {col} {row}",
                        Load("open", $"patch-{col}-{row}"), CellRect(x, y, col, row), material, nativeScale);
                    if (row == 4) DrawForeground(root, content, ForegroundName + " " + col,
                        Load("open", $"patch-{col}-{row}"), CellRect(x, y, col, row), material, nativeScale,
                        cutoff: IsLowerCornerCell(col, row) ? CornerForegroundCutoff : 1f);
                }
                foreach (string wallName in Walls)
                {
                    Transform wall = content.Find(wallName);
                    if (wall == null || wall.GetComponent<BoxCollider2D>() == null) throw new InvalidOperationException(path + " missing " + wallName);
                    wall.GetComponent<SpriteRenderer>().enabled = false;
                }
                foreach (RoomDoorSlot slot in room.DoorSlots)
                {
                    (int col, int row) = DoorCell(slot.Direction);
                    Rect rect = CellRect(x, y, col, row);
                    Transform blocker = slot.Blocker.transform;
                    Remove(blocker, "Fairy Village Door");
                    blocker.GetComponent<SpriteRenderer>().enabled = false;
                    SpriteRenderer visual = Draw(blocker, content, "Fairy Village Door",
                        Load("open", DoorName(slot.Direction, "open")), rect, material, nativeScale);
                    FairyVillageDoorArtwork binding = blocker.GetComponent<FairyVillageDoorArtwork>();
                    if (binding == null) binding = blocker.gameObject.AddComponent<FairyVillageDoorArtwork>();
                    binding.Configure(slot.Blocker, visual, visual.sprite, Load("closed", DoorName(slot.Direction, "closed")),
                        Load("locked", DoorName(slot.Direction, "locked")));
                    binding.ConfigureVariants(DoorFamilies.Select(family => new FairyVillageDoorArtwork.Variant {
                        kind = FamilyKind(family),
                        open = LoadFamily(family, "open", slot.Direction),
                        closed = family == "secret" ? Load("sealed", DoorName(slot.Direction, "sealed")) : LoadFamily(family, "closed", slot.Direction),
                        locked = family == "secret" ? Load("sealed", DoorName(slot.Direction, "sealed")) : LoadFamily(family, "closed", slot.Direction),
                        openMask = AssetDatabase.LoadAssetAtPath<Texture2D>(FamilyMaskPath(family, "open")),
                        closedMask = AssetDatabase.LoadAssetAtPath<Texture2D>(family == "secret" ? ForegroundMaskPath : FamilyMaskPath(family, "closed"))
                    }).ToArray());
                    BoxCollider2D innerBlocker = BuildInnerBoundary(blocker, ClosedBoundaryName, slot.Direction, content, size);
                    innerBlocker.gameObject.AddComponent<ClosedDoorBoundary>().Configure(slot.Doorway);
                    slot.Blocker.ConfigureInteriorBlocker(innerBlocker);
                    Remove(blocker, ForegroundName);
                    if (slot.Direction == RoomDoorDirection.Down) {
                        SpriteRenderer front = DrawForeground(blocker, content, ForegroundName, visual.sprite, rect, material,
                            nativeScale, AssetDatabase.LoadAssetAtPath<Texture2D>(OpenDoorMaskPath));
                        binding.ConfigureForeground(front, AssetDatabase.LoadAssetAtPath<Texture2D>(OpenDoorMaskPath),
                            AssetDatabase.LoadAssetAtPath<Texture2D>(ClosedDoorMaskPath));
                    }
                    Remove(slot.Seal.transform, "Fairy Village Seal");
                    slot.Seal.GetComponent<SpriteRenderer>().enabled = false;
                    Draw(slot.Seal.transform, content, "Fairy Village Seal", Load("sealed", DoorName(slot.Direction, "sealed")), rect, material, nativeScale);
                    BuildSealBoundary(slot, content, size);
                    Remove(slot.Seal.transform, ForegroundName);
                    if (slot.Direction == RoomDoorDirection.Down)
                        DrawForeground(slot.Seal.transform, content, ForegroundName,
                            Load("sealed", DoorName(slot.Direction, "sealed")), rect, material, nativeScale);
                }
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        private static Rect CellRect(float[] x, float[] y, int col, int row) => new Rect(x[col], y[row + 1], x[col + 1] - x[col], y[row] - y[row + 1]);
        // Room measurements live in FairyVillageRoomGeometry so runtime visuals (the Shasha water end) can use them.
        public static Rect WalkableFloor(Vector2 size) => FairyVillageRoomGeometry.WalkableFloor(size);
        public static Rect PaintedFloor(Vector2 size) => FairyVillageRoomGeometry.PaintedFloor(size);
        public static float LowerHedgeEdge(Vector2 size) => FairyVillageRoomGeometry.LowerHedgeEdge(size);

        private static void BuildSealBoundary(RoomDoorSlot slot, Transform content, Vector2 size)
        {
            BuildInnerBoundary(slot.Seal.transform, SealBoundaryName, slot.Direction, content, size);
        }

        private static BoxCollider2D BuildInnerBoundary(Transform parent, string name, RoomDoorDirection direction,
            Transform content, Vector2 size)
        {
            Remove(parent, name);
            Rect floor = WalkableFloor(size);
            float gap = RoomLayout.DoorOpeningLength / 2;
            Rect rect = direction switch {
                RoomDoorDirection.Up => Rect.MinMaxRect(-gap, floor.yMax, gap, size.y / 2),
                RoomDoorDirection.Down => Rect.MinMaxRect(-gap, -size.y / 2, gap, floor.yMin),
                RoomDoorDirection.Left => Rect.MinMaxRect(-size.x / 2, -gap, floor.xMin, gap),
                _ => Rect.MinMaxRect(floor.xMax, -gap, size.x / 2, gap) };
            Transform wall = new GameObject(name).transform;
            wall.SetParent(parent, false);
            wall.position = content.TransformPoint(rect.center);
            Vector3 parentScale = parent.lossyScale;
            Vector3 contentScale = content.lossyScale;
            wall.localScale = new Vector3(contentScale.x / parentScale.x, contentScale.y / parentScale.y, 1);
            wall.gameObject.layer = content.Find("Top Left Wall").gameObject.layer;
            BoxCollider2D collider = wall.gameObject.AddComponent<BoxCollider2D>();
            collider.size = rect.size;
            return collider;
        }

        private static SpriteRenderer DrawForeground(Transform parent, Transform content, string name, Sprite sprite,
            Rect rect, Material material, float nativeScale, Texture2D mask = null, float cutoff = 1f)
        {
            SpriteRenderer renderer = Draw(parent, content, name, sprite, rect, material, nativeScale);
            renderer.sortingOrder = 20;
            renderer.GetComponent<ConnectedRoomPatch>().Configure(renderer,
                new Vector2(rect.width / (sprite.rect.width * nativeScale), rect.height / (sprite.rect.height * nativeScale)),
                cutoff, mask != null ? mask : AssetDatabase.LoadAssetAtPath<Texture2D>(ForegroundMaskPath));
            return renderer;
        }

        private static void ImportForegroundMask(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing transparent wall cutout.");
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        // The see-through aperture of the registered door frame, which every door family shares, in source pixels from
        // the door cell's world origin. Side doors open between the upper and lower frame stones where they meet the
        // wall face (source rows 400-489; row 470.5 is world 0 in the 300-560 cell). Top and bottom doors open
        // between the stone pillars (60 px either side of column 836).
        private const float SideOpeningTopPixels = 70.5f;
        private const float SideOpeningBottomPixels = -18.5f;
        private const float VerticalOpeningHalfPixels = 60f;
        // Feet diameter (0.6) plus clearance, so Small's scaled-down frame stays passable.
        public const float MinimumDoorOpening = 0.8f;

        // The lateral span (x = min, y = max) the wall boundaries leave open for a door: along Y for side doors and
        // along X for top and bottom doors. It follows the drawn aperture, so the walls stop actors and the Shasha
        // water stream wherever the painting shows wall or frame instead of the symmetric RoomLayout opening.
        public static Vector2 DoorOpening(RoomDoorDirection direction, Vector2 size)
        {
            float scale = NativeScale(size);
            bool side = direction == RoomDoorDirection.Left || direction == RoomDoorDirection.Right;
            float min = side ? SideOpeningBottomPixels * scale : -VerticalOpeningHalfPixels * scale;
            float max = side ? SideOpeningTopPixels * scale : VerticalOpeningHalfPixels * scale;
            float widen = Mathf.Max(0f, MinimumDoorOpening - (max - min)) * 0.5f;
            return new Vector2(min - widen, max + widen);
        }

        private static void BuildWallBoundaries(Transform content, Vector2 size)
        {
            Remove(content, BoundaryName);
            Transform root = new GameObject(BoundaryName).transform;
            root.SetParent(content, false);
            Rect floor = WalkableFloor(size);
            Vector2 vertical = DoorOpening(RoomDoorDirection.Up, size);
            Vector2 side = DoorOpening(RoomDoorDirection.Right, size);
            int layer = content.Find("Top Left Wall").gameObject.layer;
            void Wall(string name, float left, float bottom, float right, float top) {
                Transform wall = new GameObject(name).transform;
                wall.SetParent(root, false);
                wall.gameObject.layer = layer;
                wall.localPosition = new Vector3((left + right) / 2, (bottom + top) / 2, 0);
                wall.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(right - left, top - bottom);
            }
            foreach (bool upper in new[] { false, true }) {
                float bottom = upper ? floor.yMax : -size.y / 2;
                float top = upper ? size.y / 2 : floor.yMin;
                Wall(upper ? "Upper Left" : "Lower Left", -size.x / 2, bottom, vertical.x, top);
                Wall(upper ? "Upper Right" : "Lower Right", vertical.y, bottom, size.x / 2, top);
            }
            foreach (bool right in new[] { false, true }) {
                float left = right ? floor.xMax : -size.x / 2;
                float outer = right ? size.x / 2 : floor.xMin;
                Wall(right ? "Right Lower" : "Left Lower", left, floor.yMin, outer, side.x);
                Wall(right ? "Right Upper" : "Left Upper", left, side.y, outer, floor.yMax);
            }
        }
        private static bool IsDoorCell(int col, int row) => col == 2 && (row == 0 || row == 4) || row == 2 && (col == 0 || col == 4);
        public static bool IsLowerCornerCell(int col, int row) => row == 4 && (col == 0 || col == 4);
        private static (int, int) DoorCell(RoomDoorDirection direction) => direction switch {
            RoomDoorDirection.Up => (2, 0), RoomDoorDirection.Down => (2, 4), RoomDoorDirection.Left => (0, 2), _ => (4, 2) };
        private static string DoorName(RoomDoorDirection direction, string state) => $"{direction.ToString().ToLowerInvariant()}-{state}";
        private static void Remove(Transform parent, string name) {
            Transform old = parent.Find(name); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject); }

        private static SpriteRenderer Draw(Transform parent, Transform content, string name, Sprite sprite, Rect rect, Material material, float nativeScale)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.position = content.TransformPoint(rect.center);
            Vector3 scale = parent.lossyScale;
            t.localScale = new Vector3(rect.width / sprite.bounds.size.x / scale.x, rect.height / sprite.bounds.size.y / scale.y, 1);
            SpriteRenderer renderer = t.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sharedMaterial = material; renderer.sortingOrder = -100;
            t.gameObject.AddComponent<ConnectedRoomPatch>().Configure(renderer,
                new Vector2(rect.width / (sprite.rect.width * nativeScale), rect.height / (sprite.rect.height * nativeScale)));
            return renderer;
        }

        private static Sprite Load(string state, string name) => AssetDatabase.LoadAllAssetsAtPath(Folder + $"room-{state}-v3.png")
            .OfType<Sprite>().First(s => s.name == name);

        public static DoorVisualKind FamilyKind(string family) => family switch {
            "shop" => DoorVisualKind.Shop, "treasure" => DoorVisualKind.KeyLockedTreasure,
            "boss" => DoorVisualKind.Boss, "secret" => DoorVisualKind.SecretPassage,
            _ => throw new ArgumentException("Unknown door family: " + family) };

        private static Sprite LoadFamily(string family, string state, RoomDoorDirection direction) =>
            AssetDatabase.LoadAllAssetsAtPath(FamilyPath(family, state, FamilyVersion(family, direction))).OfType<Sprite>()
                .First(s => s.name == DoorName(direction, family + "-" + (family == "treasure" && state == "closed" ? "locked" : state)));

        private static void SliceFamily(string family, string state, int version = 0)
        {
            if (version == 0) version = family == "treasure" || family == "boss" ? 3 : 2;
            string path = FamilyPath(family, state, version);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing special door atlas: " + path);
#pragma warning disable CS0618
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Multiple &&
                importer.spritePixelsPerUnit == 100 && importer.spritesheet.Length == 4) return;
#pragma warning restore CS0618
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.GetSourceTextureWidthAndHeight(out int sourceWidth, out int sourceHeight);
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
#pragma warning disable CS0618
            importer.spritesheet = Enum.GetValues(typeof(RoomDoorDirection)).Cast<RoomDoorDirection>().Select(direction => {
                (int col, int row) = DoorCell(direction);
                SpriteMetaData metadata = Metadata(DoorName(direction, family + "-" +
                    (family == "treasure" && state == "closed" ? "locked" : state)), col, row);
                // Generated canvases can differ by one pixel. Register cuts in normalized source coordinates.
                Rect rect = metadata.rect;
                metadata.rect = new Rect(rect.x * sourceWidth / 1672f, rect.y * sourceHeight / 941f,
                    rect.width * sourceWidth / 1672f, rect.height * sourceHeight / 941f);
                return metadata;
            }).ToArray();
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        private static void Slice(string state)
        {
            string path = Folder + $"room-{state}-v3.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing room master: " + path);
#pragma warning disable CS0618
            // Existing registered masters already carry stable Sprite IDs. Do not rebuild their metadata.
            SpriteMetaData[] existing = importer.spritesheet;
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Multiple &&
                importer.spritePixelsPerUnit == 100 && existing.Length == 29 &&
                Enum.GetValues(typeof(RoomDoorDirection)).Cast<RoomDoorDirection>().All(direction =>
                    existing.Any(sprite => sprite.name == DoorName(direction, state)))) return;
#pragma warning restore CS0618
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
            List<SpriteMetaData> sprites = new List<SpriteMetaData>();
            for (int row = 0; row < 5; row++) for (int col = 0; col < 5; col++) sprites.Add(Metadata($"patch-{col}-{row}", col, row));
            foreach (RoomDoorDirection direction in Enum.GetValues(typeof(RoomDoorDirection))) {
                (int col, int row) = DoorCell(direction); sprites.Add(Metadata(DoorName(direction, state), col, row)); }
#pragma warning disable CS0618
            importer.spritesheet = sprites.ToArray();
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        private static SpriteMetaData Metadata(string name, int col, int row) => new SpriteMetaData {
            name = name, rect = new Rect(SourceX[col], 941 - SourceY[row + 1], SourceX[col + 1] - SourceX[col], SourceY[row + 1] - SourceY[row]),
            alignment = (int)SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f) };
    }
}
