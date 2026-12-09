using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Ell-0 (docs/plans/active/40-multi-cell-rooms-plan.md): multi-cell (ㄱ자) rooms in the floor generator and graph
    // contract. A copy of the Game Scene generator told to use every shape must place them per branch room (a chance per
    // branch room, more on bigger floors, a shape rarely twice on one floor) and keep every graph rule (cells, doors, reverse links, roles, boss and treasure rooms).
    public static class Ell0MultiCellGenerationVerification
    {
        private const int CatalogSeedCount = 64;
        private const int ShapeSeedCount = 1000;

        [MenuItem("Trickal Fan Game/Rooms/Verify Ell-0 Multi-Cell Generation")]
        public static void Verify()
        {
            VerifyShapes();
            VerifyOverlap();
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphAssembler assembler = Object.FindFirstObjectByType<RoomGraphAssembler>();
            Assert(assembler != null && assembler.Generator != null, "Ell-0 requires the Game Scene generator.");
            FloorGenerator generator = assembler.Generator;
            Assert(generator.FloorSettings.Count > 0, "Ell-0 expects the Game Scene generator to use floor settings.");
            string catalog = VerifyCatalogWithoutShapes(generator);
            string shapes = VerifyGenerationWithShapes(generator);
            Debug.Log($"Ell-0 multi-cell generation verification passed. {catalog} {shapes}");
        }

        private static void VerifyShapes()
        {
            Assert(RoomShapes.OuterDoors(RoomShapeKind.Single).Select(door => door.Direction)
                       .SequenceEqual(new[] { RoomDoorDirection.Left, RoomDoorDirection.Right, RoomDoorDirection.Up,
                           RoomDoorDirection.Down }) &&
                   RoomShapes.OuterDoors(RoomShapeKind.Single).All(door => door.Cell.Equals(RoomShapes.Origin)),
                "A single room keeps its four doors on the anchor in Left, Right, Up, Down order.");
            (RoomShapeKind Kind, RoomGridPosition Empty, string Id)[] expected =
            {
                (RoomShapeKind.EllGiyeok, new RoomGridPosition(0, 0), "ell-giyeok"),
                (RoomShapeKind.EllNieun, new RoomGridPosition(1, 1), "ell-nieun"),
                (RoomShapeKind.EllGiyeokFlip, new RoomGridPosition(1, 0), "ell-giyeok-flip"),
                (RoomShapeKind.EllNieunFlip, new RoomGridPosition(0, 1), "ell-nieun-flip"),
            };
            Assert(RoomShapes.MultiCellKinds.SequenceEqual(expected.Select(entry => entry.Kind)),
                "The multi-cell shapes are the four ㄱ자 rooms.");
            foreach ((RoomShapeKind kind, RoomGridPosition empty, string id) in expected)
            {
                IReadOnlyList<RoomGridPosition> cells = RoomShapes.Cells(kind);
                Assert(cells.Count == 3 && cells.Distinct().Count() == 3 &&
                       cells.All(cell => cell.X is 0 or 1 && cell.Y is 0 or 1) &&
                       RoomShapes.EmptyCell(kind).Equals(empty) && RoomShapes.Id(kind) == id,
                    $"{kind} covers three cells of its 2x2 block and leaves {empty} empty.");
                IReadOnlyList<RoomDoorKey> doors = RoomShapes.OuterDoors(kind);
                Assert(doors.Count == 8 && doors.Distinct().Count() == 8 &&
                       doors.All(door => RoomShapes.Contains(kind, door.Cell) &&
                                         !RoomShapes.Contains(kind, door.Cell.Offset(door.Direction))),
                    $"{kind} has one door on each of its eight outer cell sides.");
            }
        }

        // A ㄱ자 room is 32x18 (four Basic cells, one empty) at the middle of its 2x2 block: it clears every profile
        // in the cells around it, and a Basic room fits in its empty cell, which a larger profile does not.
        private static void VerifyOverlap()
        {
            Vector2 spacing = new(RoomLayout.RoomSpacingX, RoomLayout.RoomSpacingY);
            Vector2 ell = new(32f, 18f);
            Vector2 basic = RoomLayout.RoomSize;
            Vector2 wide = Week14Room3Setup.WideSize, tall = Week14Room6Setup.TallSize;
            Vector2 large = Week14Room6Setup.LargeSize;
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            {
                RoomGridPosition anchor = new(0, 0);
                RoomGridPosition empty = RoomShapes.Add(anchor, RoomShapes.EmptyCell(kind));
                Assert(!Overlaps(anchor, kind, ell, empty, RoomShapeKind.Single, basic, spacing) &&
                       Overlaps(anchor, kind, ell, empty, RoomShapeKind.Single, wide, spacing) &&
                       Overlaps(anchor, kind, ell, empty, RoomShapeKind.Single, tall, spacing) &&
                       Overlaps(anchor, kind, ell, empty, RoomShapeKind.Single, large, spacing),
                    $"{kind} takes a Basic room in its empty cell but no wider or taller one.");
                foreach (RoomGridPosition covered in RoomShapes.Cells(kind))
                foreach (RoomDoorDirection direction in RoomShapes.Directions)
                {
                    RoomGridPosition neighbor = RoomShapes.Add(anchor, covered).Offset(direction);
                    if (RoomShapes.Contains(kind, RoomShapes.Subtract(neighbor, anchor)) || neighbor.Equals(empty))
                        continue;
                    Assert(!Overlaps(anchor, kind, ell, neighbor, RoomShapeKind.Single, large, spacing),
                        $"{kind} overlaps a Large room at {neighbor}.");
                }
            }
        }

        private static bool Overlaps(RoomGridPosition firstAnchor, RoomShapeKind firstShape, Vector2 firstSize,
            RoomGridPosition secondAnchor, RoomShapeKind secondShape, Vector2 secondSize, Vector2 spacing) =>
            RoomShapes.WorldRects(firstAnchor, firstShape, firstSize, spacing).Any(first =>
                RoomShapes.WorldRects(secondAnchor, secondShape, secondSize, spacing)
                    .Any(second => RoomTemplateSelector.RectsOverlap(first, second)));

        private static string VerifyCatalogWithoutShapes(FloorGenerator generator)
        {
            for (int floor = 1; floor <= generator.FloorCount; floor++)
                Assert(generator.MultiCellShapes(floor).Length == 0 ||
                       generator.RoomTemplates.Any(template => template != null &&
                                                               RoomShapes.IsMultiCell(template.Shape)),
                    $"Floor {floor} offers a multi-cell shape without a multi-cell template.");
            if (generator.RoomTemplates.Any(template => template != null && RoomShapes.IsMultiCell(template.Shape)))
                return "Catalog has multi-cell templates; catalog-only check skipped.";
            for (int seed = 1; seed <= CatalogSeedCount; seed++)
            {
                Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out string error),
                    $"Game Scene generation failed for seed {seed}. {error}");
                Assert(graph.Nodes.All(node => node.Shape == RoomShapeKind.Single &&
                                               node.DirectionalConnections.All(connection =>
                                                   connection.DoorCell.Equals(RoomShapes.Origin))),
                    $"Seed {seed} made a multi-cell room without a multi-cell template.");
            }

            return $"Catalog: {CatalogSeedCount} seeds, single-cell only.";
        }

        private static string VerifyGenerationWithShapes(FloorGenerator source)
        {
            GameObject holder = new("Ell-0 Verification Generator") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                FloorGenerator generator = holder.AddComponent<FloorGenerator>();
                EditorUtility.CopySerialized(source, generator);
                // Topology only: no template or Encounter selection, so no multi-cell Prefab is needed yet.
                generator.ConfigureTemplates(source.RoomContentVersion, Array.Empty<RoomTemplateDefinition>());
                generator.ConfigureEncounters(source.EncounterContentVersion, Array.Empty<EncounterDefinition>());
                generator.ConfigureMultiCellShapeOverride(RoomShapes.MultiCellKinds);

                int floors = 0, multiFloors = 0, multiRooms = 0, multiDoorCells = 0, secretNeighbors = 0,
                    shopParents = 0, repeatedFloors = 0, crowdedFloors = 0;
                // Ell-2: per floor number, its floors and multi-cell rooms (bigger floors must hold more).
                SortedDictionary<int, (int Floors, int Rooms, int Nodes)> byFloor = new();
                Dictionary<RoomShapeKind, int> byShape = RoomShapes.MultiCellKinds.ToDictionary(kind => kind, _ => 0);
                for (int seed = 1; seed <= ShapeSeedCount; seed++)
                {
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out string error),
                        $"Multi-cell generation failed for seed {seed}. {error}");
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph again, out error) &&
                           Fingerprint(graph) == Fingerprint(again),
                        $"Multi-cell generation is not deterministic for seed {seed}.");
                    foreach (GeneratedFloor floor in graph.Floors)
                    {
                        floors++;
                        GeneratedRoomNode[] multi = floor.Nodes.Where(node => node.IsMultiCell).ToArray();
                        Assert(multi.Length <= FloorGenerator.MaximumMultiCellRoomsPerFloor,
                            $"Seed {seed} floor {floor.FloorNumber} has {multi.Length} multi-cell rooms; at most " +
                            $"{FloorGenerator.MaximumMultiCellRoomsPerFloor} are planned.");
                        byFloor.TryGetValue(floor.FloorNumber, out var total);
                        byFloor[floor.FloorNumber] = (total.Floors + 1, total.Rooms + multi.Length,
                            total.Nodes + floor.Nodes.Count);
                        if (multi.Length == 0) continue;
                        multiFloors++;
                        if (multi.Length > 1) crowdedFloors++;
                        if (multi.Select(room => room.Shape).Distinct().Count() < multi.Length) repeatedFloors++;
                        foreach (GeneratedRoomNode room in multi)
                        {
                            multiRooms++;
                            byShape[room.Shape]++;
                            Assert(room.Role == GeneratedRoomRole.Intermediate && room.Cells.Count == 3 &&
                                   room.Cells.All(cell => !RoomShapes.Add(room.GridPosition,
                                       RoomShapes.EmptyCell(room.Shape)).Equals(cell)),
                                $"Seed {seed} room {room.RoomId} is a multi-cell {room.Role} or covers its empty cell.");
                            multiDoorCells += room.DirectionalConnections
                                .Select(connection => connection.DoorCell).Distinct().Count() > 1 ? 1 : 0;
                            foreach (GeneratedRoomConnection connection in room.DirectionalConnections)
                            {
                                GeneratedRoomNode other = floor.Nodes.First(node =>
                                    node.RoomId == connection.DestinationRoomId);
                                secretNeighbors += other.Role == GeneratedRoomRole.Secret ? 1 : 0;
                                shopParents += other.Role == GeneratedRoomRole.Shop ? 1 : 0;
                            }
                        }
                    }
                }

                float share = (float)multiFloors / floors;
                string perFloor = string.Join(", ", byFloor.Select(entry =>
                    $"floor {entry.Key}: {(float)entry.Value.Rooms / entry.Value.Floors:0.00} per floor " +
                    $"({(float)entry.Value.Nodes / entry.Value.Floors:0.0} rooms)"));
                Assert(share > 0.25f && share < 0.85f,
                    $"{multiFloors} of {floors} floors ({share:P1}) hold a multi-cell room. {perFloor}");
                // Each branch room may become one, so the floors with the most rooms hold the most.
                var smallest = byFloor.OrderBy(entry => (float)entry.Value.Nodes / entry.Value.Floors).First().Value;
                var largest = byFloor.OrderBy(entry => (float)entry.Value.Nodes / entry.Value.Floors).Last().Value;
                Assert((float)largest.Rooms / largest.Floors > (float)smallest.Rooms / smallest.Floors * 1.3f,
                    $"Floors with more rooms must hold more multi-cell rooms. {perFloor}");
                Assert(crowdedFloors > 0, $"No floor held two multi-cell rooms. {perFloor}");
                Assert(repeatedFloors * 4 < crowdedFloors,
                    $"{repeatedFloors} of {crowdedFloors} floors with several multi-cell rooms repeat a shape; a placed " +
                    "shape should rarely come back.");
                Assert(byShape.Values.All(count => count > multiRooms / 8),
                    $"Every shape should appear: {string.Join(", ", byShape.Select(entry => $"{entry.Key}={entry.Value}"))}.");
                Assert(multiDoorCells > 0 && secretNeighbors > 0 && shopParents > 0,
                    $"Multi-cell rooms should link through several cells ({multiDoorCells}), touch secret rooms " +
                    $"({secretNeighbors}) and lead to shops ({shopParents}).");
                return $"Shapes: {multiFloors}/{floors} floors ({share:P1}), {multiRooms} rooms, {perFloor}, " +
                       $"several on {crowdedFloors} floors ({repeatedFloors} repeating a shape), " +
                       $"{string.Join(", ", byShape.Select(entry => $"{entry.Key}={entry.Value}"))}, " +
                       $"multi-door {multiDoorCells}, secret links {secretNeighbors}, shop links {shopParents}.";
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        private static string Fingerprint(GeneratedFloorGraph graph) => string.Join(";", graph.Nodes.Select(node =>
            $"{node.RoomId}:{node.Role}:{node.Shape}:{node.GridPosition}:" + string.Join(",",
                node.DirectionalConnections.Select(connection =>
                    $"{connection.DoorKey}>{connection.DestinationRoomId}{(connection.IsSecret ? "*" : "")}"))));

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
