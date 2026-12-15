using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Frontend;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Ell-1 (docs/plans/active/40-multi-cell-rooms-plan.md): the four ㄱ자 rooms are real rooms. The setup is
    // idempotent; each room's profile, Prefab and template agree (eight doors on their cells, the blocked quadrant as
    // walls and as Layout obstacles, SpawnPoints and chests on the floor); the camera zooms to one cell and scrolls the room; the Game
    // Scene catalog generates them with the Large Encounters; and an assembled floor places them on their 2x2 block
    // with every door leading to the matching door of its neighbor and back.
    public static class Ell1MultiCellRoomVerification
    {
        private const int SeedCount = 200;
        private const float Tolerance = 0.001f;

        [MenuItem("Trickal Fan Game/Rooms/Verify Ell-1 Multi-Cell Rooms")]
        public static void Verify()
        {
            VerifyGeometry();
            VerifyCamera();
            VerifyChestPreference();
            Dictionary<string, string> guids = RunSetupTwice();
            FloorGenerator generator = Object.FindFirstObjectByType<RoomGraphAssembler>()?.Generator;
            Assert(generator != null, "Ell-1 requires the Game Scene generator.");
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds) VerifyRoom(generator, kind);
            VerifyEncounters(generator);
            (int seed, string summary) = VerifyGeneration(generator);
            string assembled;
            try { assembled = VerifyAssembly(seed); }
            finally
            {
                // The assembled floor must never reach the saved scene (the setup saves the open Game Scene).
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath,
                    UnityEditor.SceneManagement.OpenSceneMode.Single);
            }
            Debug.Log($"Ell-1 multi-cell room verification passed: {guids.Count} assets kept their GUIDs; {summary}; " +
                      $"{assembled}");
        }

        // ---- Shape geometry ------------------------------------------------------------------------------------

        private static void VerifyGeometry()
        {
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            Rect movement = Week14Room3Setup.MovementBounds(interior);
            Vector2 outer = interior * 0.5f - RoomShapes.CellWallMargin();
            Assert(Approximately(movement, Rect.MinMaxRect(-outer.x, -outer.y, outer.x, outer.y)),
                $"The multi-cell floor {movement} must be four Basic floors joined without walls.");
            Rect cellFloor = FairyVillageRoomGeometry.WalkableFloor(RoomLayout.RoomSize);
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            {
                Rect[] blocked = RoomShapes.BlockedRects(kind);
                for (int index = 0; index < blocked.Length; index++)
                {
                    Rect rect = blocked[index];
                    Assert(rect.width > 0f && rect.height > 0f && Contains(movement, rect) &&
                           new[] { rect.xMin, rect.xMax, rect.yMin, rect.yMax }.All(OnGrid),
                        $"{kind} blocked rect {rect} must lie on the Layout grid inside the movement bounds.");
                    for (int other = 0; other < index; other++)
                        Assert(!RoomTemplateSelector.RectsOverlap(rect, blocked[other]),
                            $"{kind} blocked rects {rect} and {blocked[other]} overlap.");
                    foreach (RoomGridPosition cell in RoomShapes.Cells(kind))
                    {
                        Rect floor = cellFloor;
                        floor.center = RoomShapes.LocalCellCenter(kind, cell, interior);
                        Assert(!RoomTemplateSelector.RectsOverlap(rect, floor),
                            $"{kind} blocked rect {rect} covers the floor of cell {cell}.");
                    }
                }

                // The empty cell's part of the floor is blocked everywhere but at the two inner door gaps.
                Vector2 empty = RoomShapes.LocalCellCenter(kind, RoomShapes.EmptyCell(kind), interior);
                foreach (Vector2 offset in new[] { Vector2.zero, new(-5f, -3f), new(5f, 3f), new(-5f, 3f), new(5f, -3f) })
                    Assert(blocked.Any(rect => rect.Contains(empty + offset)),
                        $"{kind} leaves {empty + offset} of its empty cell open.");
                Vector2[] outline = RoomShapes.Outline(kind, interior);
                Assert(outline.Length == 6 && outline.Distinct().Count() == 6 &&
                       Mathf.Abs(PolygonArea(outline)) > interior.x * interior.y * 0.75f - Tolerance &&
                       Mathf.Abs(PolygonArea(outline)) < interior.x * interior.y * 0.75f + Tolerance,
                    $"{kind} minimap outline must be the ㄱ around its three cells.");
                Assert(!RoomShapes.HubCell(kind).Equals(RoomShapes.EmptyCell(kind)) &&
                       RoomShapes.Cells(kind).Count(cell => Adjacent(cell, RoomShapes.HubCell(kind))) == 2,
                    $"{kind} bend must touch both other cells.");
            }
        }

        // ---- Camera --------------------------------------------------------------------------------------------

        private static void VerifyCamera()
        {
            // A multi-cell room zooms to one cell like a Basic room, then follows the player freely over its bounding
            // rectangle (a Large room's frame): no pull toward the arms, so turning the bend never swings the camera.
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            Vector2 cell = RoomLayout.RoomSize;
            float aspect = RoomCameraFraming.DesignAspectRatio;
            float size = RoomCameraFraming.FitOrthographicSize(
                RoomShapes.CellSize(RoomShapeKind.EllGiyeok, interior), RoomLayout.CameraOrthographicSize, aspect);
            Assert(Mathf.Abs(size - RoomCameraFraming.FitOrthographicSize(cell, RoomLayout.CameraOrthographicSize,
                    aspect)) < Tolerance, "A multi-cell room must zoom to one cell, like a Basic room.");
            Assert(RoomCameraFraming.TryCalculate(interior, size, aspect, out RoomCameraFrame frame, out string error),
                error);
            // The view is one cell plus the Basic room's fill margin; at an arm's end the frame stops that margin
            // short of the cell center so it does not look past the outer wall (as a Large room does).
            Vector2 view = new(size * 2f * aspect, size * 2f);
            Vector2 slack = (view - cell) * 0.5f;
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            foreach (RoomGridPosition covered in RoomShapes.Cells(kind))
            {
                Vector2 center = RoomShapes.LocalCellCenter(kind, covered, interior);
                Vector2 shown = frame.Clamp(center);
                Assert(Mathf.Abs(shown.x - center.x) <= slack.x + Tolerance &&
                       Mathf.Abs(shown.y - center.y) <= slack.y + Tolerance,
                    $"{kind} camera must frame cell {covered} when the player stands at its center (got {shown}).");
            }

            Rect reach = new(frame.CenterBounds.position - view * 0.5f, frame.CenterBounds.size + view);
            Assert(reach.xMin >= -interior.x * 0.5f - Tolerance && reach.xMax <= interior.x * 0.5f + Tolerance &&
                   reach.yMin >= -interior.y * 0.5f - Tolerance && reach.yMax <= interior.y * 0.5f + Tolerance,
                "The multi-cell camera must stay inside the room's bounding rectangle.");
        }

        // ---- Setup -----------------------------------------------------------------------------------------------

        private static Dictionary<string, string> RunSetupTwice()
        {
            Ell1MultiCellRoomSetup.Setup();
            Dictionary<string, string> guids = Ell1MultiCellRoomSetup.CreatedAssetPaths()
                .ToDictionary(path => path, AssetDatabase.AssetPathToGUID, StringComparer.Ordinal);
            Assert(guids.Values.All(guid => !string.IsNullOrEmpty(guid)), "Ell-1 setup must create every asset.");
            Ell1MultiCellRoomSetup.Setup();
            foreach (KeyValuePair<string, string> entry in guids)
                Assert(AssetDatabase.AssetPathToGUID(entry.Key) == entry.Value,
                    $"Running Ell-1 setup again replaced {entry.Key}.");
            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = Object.FindFirstObjectByType<RoomGraphAssembler>()?.Generator;
            Assert(generator != null && generator.RoomContentVersion >= Ell1MultiCellRoomSetup.RoomContentVersion,
                "Ell-1 must raise the room content version.");
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
                Assert(generator.RoomTemplates.Count(template => template != null &&
                                                                 template.TemplateId ==
                                                                 Ell1MultiCellRoomSetup.TemplateId(kind)) == 1,
                    $"The catalog must hold {Ell1MultiCellRoomSetup.TemplateId(kind)} exactly once.");
            Assert(generator.DifficultyTable.SizeDifficulties.Count(size =>
                       RoomShapes.MultiCellKinds.Any(kind => RoomShapes.Id(kind) == size.ProfileId)) ==
                   RoomShapes.MultiCellKinds.Length, "Each multi-cell size must be in the difficulty table once.");
            return guids;
        }

        // ---- One room ----------------------------------------------------------------------------------------------

        private static void VerifyRoom(FloorGenerator generator, RoomShapeKind kind)
        {
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            RoomTemplateDefinition template = generator.RoomTemplates.First(candidate =>
                candidate != null && candidate.TemplateId == Ell1MultiCellRoomSetup.TemplateId(kind));
            RoomProfile profile = template.Profile;
            RoomPrefab prefab = template.RoomPrefabAsset.GetComponent<RoomPrefab>();
            Assert(template.TryValidate(out string error), error);
            Assert(template.TryValidateLayout(out error), error);
            Assert(template.Shape == kind && profile.Shape == kind && prefab.Shape == kind &&
                   profile.ProfileId == RoomShapes.Id(kind) && profile.PowerClearCharge == 2 &&
                   HasEllOutline(profile) &&
                   template.IsRetiredFromIntermediateRooms ==
                   RoomLayoutImporter.ShouldRetire(template, generator.RoomTemplates) &&
                   template.SupportsRoomType(RoomType.Normal) && !template.SupportsRoomType(RoomType.Boss),
                $"{kind} profile, Prefab and template must share the shape and take two power charges.");
            Assert(!FairyVillageArtworkSetup.PrefabPaths().Contains(Ell1MultiCellRoomSetup.PrefabPath(kind)),
                $"{kind} must stay out of the one-room artwork pass.");

            // Eight door slots, each on its cell side, with door art copied from the Basic room.
            Assert(prefab.DoorSlots.Select(slot => slot.Key).OrderBy(key => key.ToString())
                       .SequenceEqual(RoomShapes.OuterDoors(kind).OrderBy(key => key.ToString())),
                $"{kind} door slots must be its eight outer cell sides.");
            foreach (RoomDoorSlot slot in prefab.DoorSlots)
            {
                Vector2 cellCenter = RoomShapes.LocalCellCenter(kind, slot.Cell, interior);
                Vector2 local = slot.transform.localPosition;
                Vector2 normal = RoomLayout.Direction(slot.Direction);
                Assert(Approximately(local, cellCenter + normal *
                           RoomLayout.TransitionCenter(RoomLayout.RoomSize, slot.Direction)) &&
                       slot.Blocker.GetComponentInChildren<FairyVillageDoorArtwork>(true) != null &&
                       slot.Blocker.transform.Find(FairyVillageArtworkSetup.ClosedBoundaryName) != null &&
                       slot.Seal.transform.Find(FairyVillageArtworkSetup.SealBoundaryName) != null,
                    $"{kind} slot {slot.Key} must sit on its cell side with the Basic door, art and boundaries.");
            }

            // The Layout footprints carry the blocked quadrant; every SpawnPoint and the bend stand on the floor.
            Assert(RoomObstacleLayout.TryCollectFootprints(template.RoomPrefabAsset,
                       out List<RoomObstacleFootprint> footprints, out error), error);
            Rect[] blocked = RoomShapes.BlockedRects(kind);
            Assert(footprints.Count(footprint => footprint.ObstacleId.StartsWith(
                       RoomShapes.BlockedFootprintPrefix, StringComparison.Ordinal)) == blocked.Length,
                $"{kind} Layout footprints must hold its blocked quadrant.");
            Vector2 bend = RoomShapes.LocalCellCenter(kind, RoomShapes.HubCell(kind), interior);
            Assert(Approximately((Vector2)prefab.Node.InitialSpawnPoint.localPosition, bend),
                $"{kind} arrivals without a door must land on the bend.");
            Assert(template.SpawnPoints.Count == 12 && template.SpawnPoints.All(point =>
                       blocked.All(rect => Distance(point, rect) >= RoomObstacleLayout.ActorRadius)),
                $"{kind} SpawnPoints must stand clear of the blocked quadrant.");

            // The real walls: the blocked quadrant is solid, each door aperture is open and its sides are closed.
            List<Rect> walls = WallRects(prefab, FairyVillageArtworkSetup.BoundaryName);
            foreach (Rect rect in blocked)
                Assert(walls.Any(wall => Contains(wall, rect)), $"{kind} blocked rect {rect} has no wall collider.");
            Rect cellFloor = FairyVillageRoomGeometry.WalkableFloor(RoomLayout.RoomSize);
            foreach (RoomDoorSlot slot in prefab.DoorSlots)
            {
                Vector2 cellCenter = RoomShapes.LocalCellCenter(kind, slot.Cell, interior);
                Vector2 normal = RoomLayout.Direction(slot.Direction);
                bool side = RoomLayout.IsSideDoor(slot.Direction);
                float floorHalf = side ? cellFloor.width * 0.5f : cellFloor.height * 0.5f;
                Vector2 doorway = cellCenter + normal * (floorHalf + 0.25f);
                Vector2 along = side ? Vector2.up : Vector2.right;
                Vector2 aperture = FairyVillageArtworkSetup.DoorOpening(slot.Direction, RoomLayout.RoomSize);
                Assert(walls.All(wall => !wall.Contains(doorway + along * (aperture.x + aperture.y) * 0.5f)),
                    $"{kind} door {slot.Key} has no opening in its wall.");
                Assert(walls.Any(wall => wall.Contains(doorway + along * (aperture.y + 0.1f))) &&
                       walls.Any(wall => wall.Contains(doorway + along * (aperture.x - 0.1f))),
                    $"{kind} door {slot.Key} wall must close beside its opening.");
            }

            foreach (RoomGridPosition cell in RoomShapes.Cells(kind))
            {
                Vector2 center = RoomShapes.LocalCellCenter(kind, cell, interior);
                Assert(walls.All(wall => !wall.Contains(center)), $"{kind} cell {cell} floor is walled.");
            }

            // A chest that prefers the room center (the corner of the empty cell) lands on the floor instead.
            Assert(ChestPlacement.TryFindSafeLocalPosition(template, template.RoomPrefabAsset, Vector2.zero,
                       Array.Empty<Vector2>(), null, ChestPlacement.MinimumChestSpacing, out Vector2 chest, out error),
                error);
            Assert(blocked.All(rect => Distance(chest, rect) >= RoomObstacleLayout.ActorRadius),
                $"{kind} chest at {chest} touches the blocked quadrant.");
        }

        private static bool HasEllOutline(RoomProfile profile) =>
            profile.MinimapSilhouette.Count == 6 && profile.InteriorSize == RoomShapes.MultiCellInteriorSize;

        private static List<Rect> WallRects(RoomPrefab prefab, string rootName)
        {
            Transform root = prefab.Node.ContentRoot.transform.Find(rootName);
            Assert(root != null, $"{prefab.name} has no {rootName}.");
            return root.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(box => box.enabled && !box.isTrigger)
                .Select(box =>
                {
                    Vector2 center = prefab.transform.InverseTransformPoint(box.transform.TransformPoint(box.offset));
                    Vector2 size = Vector2.Scale(box.size, box.transform.lossyScale);
                    return new Rect(center - size * 0.5f, size);
                })
                .ToList();
        }

        // ---- Encounters and generation -------------------------------------------------------------------------

        private static void VerifyEncounters(FloorGenerator generator)
        {
            RoomDifficultyTable table = generator.DifficultyTable;
            Assert(table.TryGetSizeDifficulty(Week14Room6Setup.LargeProfileId, out RoomSizeDifficulty large),
                "The difficulty table must keep the Large size.");
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            {
                RoomProfile profile = AssetDatabase.LoadAssetAtPath<RoomProfile>(Ell1MultiCellRoomSetup.ProfilePath(kind));
                Assert(table.TryGetSizeDifficulty(profile.ProfileId, out RoomSizeDifficulty size) &&
                       size.MaximumWaveEnemies == large.MaximumWaveEnemies &&
                       size.FloorRanges.SequenceEqual(large.FloorRanges) && size.TierBands.SequenceEqual(large.TierBands),
                    $"{kind} must take the Large size's difficulty.");
                EncounterDefinition[] largeEncounters = generator.EncounterDefinitions.Where(definition =>
                    definition != null && definition.AllowedProfiles.Any(allowed =>
                        allowed.ProfileId == Week14Room6Setup.LargeProfileId)).ToArray();
                Assert(largeEncounters.Length > 0 && largeEncounters.All(definition => definition.AllowedProfiles
                           .Count(allowed => allowed == profile) == 1),
                    $"{kind} must fight every Large Encounter once.");
                foreach (EncounterDefinition definition in largeEncounters)
                {
                    Assert(definition.TryValidate(out string error), error);
                    Assert(table.TryValidateEncounterSize(definition, out error), error);
                }
            }
        }

        // Returns a seed whose first floor has a multi-cell room, and a summary.
        private static (int, string) VerifyGeneration(FloorGenerator generator)
        {
            // Ell-2: the ㄱ/ㄴ rooms are the Layout files of each shape (or *-standard while a shape has none).
            HashSet<string> ellProfileIds = new(RoomShapes.MultiCellKinds.Select(RoomShapes.Id), StringComparer.Ordinal);
            int floors = 0, ellFloors = 0, firstSeed = 0;
            Dictionary<RoomShapeKind, int> byShape = RoomShapes.MultiCellKinds.ToDictionary(kind => kind, _ => 0);
            Dictionary<RoomShapeKind, HashSet<RoomDoorKey>> usedDoors =
                RoomShapes.MultiCellKinds.ToDictionary(kind => kind, _ => new HashSet<RoomDoorKey>());
            GeneratedRoomNode minimapSample = null;
            int notchRooms = 0;
            for (int seed = 1; seed <= SeedCount; seed++)
            {
                Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out string error),
                    $"Seed {seed} failed with the multi-cell catalog. {error}");
                foreach (GeneratedFloor floor in graph.Floors)
                {
                    floors++;
                    GeneratedRoomNode[] ell = floor.Nodes.Where(node => node.IsMultiCell).ToArray();
                    if (ell.Length == 0) continue;
                    ellFloors++;
                    if (firstSeed == 0 && floor.FloorNumber == 1) firstSeed = seed;
                    foreach (GeneratedRoomNode node in ell)
                    {
                        byShape[node.Shape]++;
                        minimapSample ??= node;
                        RoomGridPosition emptyCell = RoomShapes.Add(node.GridPosition, RoomShapes.EmptyCell(node.Shape));
                        GeneratedRoomNode notch = floor.Nodes.FirstOrDefault(other => other.CoversCell(emptyCell));
                        if (notch != null)
                        {
                            notchRooms++;
                            Assert(notch.Role == GeneratedRoomRole.Intermediate && !notch.IsMultiCell &&
                                   notch.Template != null &&
                                   notch.Template.Profile.InteriorSize.x <= RoomLayout.RoomSize.x + Tolerance &&
                                   notch.Template.Profile.InteriorSize.y <= RoomLayout.RoomSize.y + Tolerance,
                                $"Seed {seed} room {notch.RoomId} in an empty cell must be a Basic intermediate room.");
                        }
                        foreach (GeneratedRoomConnection connection in node.DirectionalConnections)
                            usedDoors[node.Shape].Add(connection.DoorKey);
                        Assert(ellProfileIds.Contains(node.Template.Profile.ProfileId) &&
                               node.Template.Shape == node.Shape &&
                               node.IsCombatRoom && node.ResolvedEncounterWaves.Count > 0,
                            $"Seed {seed} room {node.RoomId} must use its shape's template and an Encounter.");
                    }

                    Assert(floor.Nodes.Where(node => !node.IsMultiCell)
                            .All(node => !RoomShapes.IsMultiCell(node.Template.Shape)),
                        $"Seed {seed} gave a multi-cell template to a one-cell room.");
                }
            }

            float share = (float)ellFloors / floors;
            // Ell-2: a chance per branch room (FloorGenerator.MultiCellStepPercent), so most floors of a Run hold one.
            Assert(share > 0.25f && share < 0.85f && byShape.Values.All(count => count > 0) && firstSeed > 0,
                $"{ellFloors}/{floors} floors ({share:P0}) hold a multi-cell room; expected 25~85% with every shape.");
            // Every one of a shape's eight doors leads somewhere on some floor; the two inner doors lead to a Basic
            // intermediate room in the empty cell.
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
                Assert(usedDoors[kind].Count == RoomShapes.OuterDoors(kind).Count,
                    $"{kind} connected only {usedDoors[kind].Count} of its {RoomShapes.OuterDoors(kind).Count} doors.");
            Assert(notchRooms > 0, "No floor put a room in a multi-cell room's empty cell.");
            VerifyMinimapMarker(minimapSample);
            return (firstSeed, $"{ellFloors}/{floors} floors ({share:P0}) with a ㄱ자 room " +
                               $"({string.Join(", ", byShape.Select(entry => $"{RoomShapes.Id(entry.Key)} {entry.Value}"))}), " +
                               $"all 8 doors used per shape, {notchRooms} rooms in an empty cell");
        }

        // The minimap draws an ㄱ자 room as its three cells (two arm bars through the bend), not its bounding box.
        private static void VerifyMinimapMarker(GeneratedRoomNode node)
        {
            GameObject root = new("Ell Minimap Check", typeof(RectTransform), typeof(Image));
            try
            {
                Image fill = root.GetComponent<Image>();
                GameObject outlineObject = new("Current Outline", typeof(RectTransform), typeof(Image));
                outlineObject.transform.SetParent(root.transform, false);
                Image outline = outlineObject.GetComponent<Image>();
                outline.rectTransform.sizeDelta = new Vector2(38f, 38f);
                MinimapRoomMarkerView marker = root.AddComponent<MinimapRoomMarkerView>();
                marker.ConfigureVisuals(fill, outline, null);
                marker.CellSpacing = 48f;
                marker.Bind(node, null, true);
                Assert(!fill.enabled && marker.ShapeFills.Count == 2 && !outline.gameObject.activeSelf,
                    "An ㄱ자 room's minimap marker must draw two arm bars instead of its bounding box.");
                bool Covered(RoomGridPosition cell)
                {
                    Vector2 point = new((cell.X - 0.5f) * marker.CellSpacing, (cell.Y - 0.5f) * marker.CellSpacing);
                    return marker.ShapeFills.Any(bar =>
                    {
                        RectTransform rect = bar.rectTransform;
                        Rect area = new(rect.anchoredPosition - rect.sizeDelta * 0.5f, rect.sizeDelta);
                        return area.Contains(point);
                    });
                }

                Assert(RoomShapes.Cells(node.Shape).All(Covered) && !Covered(RoomShapes.EmptyCell(node.Shape)),
                    $"The {node.Shape} minimap marker must cover its three cells and leave the empty cell open.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void VerifyChestPreference()
        {
            // A chest prefers the center of the cell the player stands in (the bend without a player).
            Vector2 interior = RoomShapes.MultiCellInteriorSize;
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            {
                Assert(RoomChestSite.PreferredMultiCellLocal(kind, interior, null) ==
                       RoomShapes.LocalCellCenter(kind, RoomShapes.HubCell(kind), interior),
                    $"{kind} chest must prefer the bend cell without a player.");
                foreach (RoomGridPosition cell in RoomShapes.Cells(kind))
                {
                    Vector2 center = RoomShapes.LocalCellCenter(kind, cell, interior);
                    Assert(RoomChestSite.PreferredMultiCellLocal(kind, interior, center + new Vector2(2.5f, -1.5f)) ==
                           center, $"{kind} chest must prefer the center of cell {cell} when the player is there.");
                }
            }
        }

        // ---- Assembled floor -------------------------------------------------------------------------------------

        private static string VerifyAssembly(int seed)
        {
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphAssembler assembler = Object.FindFirstObjectByType<RoomGraphAssembler>();
            Assert(assembler.TryApplyGeneratedGraphForVerification(seed, out string error), error);
            GeneratedFloor floor = assembler.GeneratedGraph.FindFloor(1);
            Dictionary<string, RoomPrefab> rooms = assembler.CurrentFloorRoot.GetComponentsInChildren<RoomPrefab>(true)
                .ToDictionary(room => room.Node.RoomId, StringComparer.Ordinal);
            Vector2 spacing = new(RoomLayout.RoomSpacingX, RoomLayout.RoomSpacingY);
            int doors = 0;
            foreach (GeneratedRoomNode node in floor.Nodes.Where(node => node.IsMultiCell))
            {
                RoomPrefab room = rooms[node.RoomId];
                Vector2 expected = assembler.CurrentFloorRoot.transform.TransformPoint(
                    RoomShapes.WorldCenter(node.GridPosition, node.Shape, spacing));
                Assert(room.Shape == node.Shape && Approximately((Vector2)room.transform.position, expected),
                    $"Seed {seed} room {node.RoomId} must sit at the middle of its 2x2 block.");
                foreach (RoomDoorSlot slot in room.DoorSlots)
                {
                    bool connected = node.TryGetConnection(slot.Key, out GeneratedRoomConnection connection);
                    Assert(slot.Seal.activeSelf != connected || (connected && connection.IsSecret),
                        $"Seed {seed} room {node.RoomId} door {slot.Key} must be open only where it connects.");
                    if (!connected || connection.IsSecret) continue;
                    doors++;
                    // Walking out through the door enters it; walking along the wall does not (the inner doors stand
                    // beside the room center, so the direction must come from the slot, not from the center).
                    Vector2 outward = RoomLayout.Direction(slot.Direction);
                    Assert(slot.Doorway.IsMovingIntoPassage(outward) &&
                           !slot.Doorway.IsMovingIntoPassage(new Vector2(outward.y, outward.x)) &&
                           !slot.Doorway.IsMovingIntoPassage(-outward),
                        $"Seed {seed} room {node.RoomId} door {slot.Key} must be entered by walking {slot.Direction}.");
                    GeneratedRoomNode destination = floor.Nodes.First(other => other.RoomId == connection.DestinationRoomId);
                    RoomPrefab other = rooms[destination.RoomId];
                    RoomDoorSlot arrival = other.FindSlot(GeneratedFloorGraph.ArrivalDoor(node, connection, destination));
                    Assert(slot.Doorway.Destination == other.Node && slot.Doorway.DestinationEntryPoint == arrival.EntryPoint &&
                           arrival.Doorway.Destination == room.Node && arrival.Doorway.DestinationEntryPoint == slot.EntryPoint,
                        $"Seed {seed} door {node.RoomId} {slot.Key} must lead to {destination.RoomId} " +
                        $"{arrival.Key} and back.");
                    // The arrival is the opposite side, on the neighbor's far side of the corridor.
                    Vector2 gap = (Vector2)(arrival.transform.position - slot.transform.position);
                    Assert(arrival.Direction == GeneratedFloorGraph.Opposite(slot.Direction) &&
                           Vector2.Dot(gap, RoomLayout.Direction(slot.Direction)) > 0f,
                        $"Seed {seed} door {node.RoomId} {slot.Key} does not face {destination.RoomId} {arrival.Key}.");
                }
            }

            Assert(doors > 0, $"Seed {seed} assembled no door of its multi-cell room.");
            return $"seed {seed} assembled with {doors} ㄱ자 room doors facing their neighbors";
        }

        // ---- Helpers ---------------------------------------------------------------------------------------------

        private static bool Adjacent(RoomGridPosition first, RoomGridPosition second) =>
            Mathf.Abs(first.X - second.X) + Mathf.Abs(first.Y - second.Y) == 1;

        private static float PolygonArea(IReadOnlyList<Vector2> points)
        {
            float area = 0f;
            for (int index = 0; index < points.Count; index++)
            {
                Vector2 a = points[index], b = points[(index + 1) % points.Count];
                area += a.x * b.y - b.x * a.y;
            }

            return area * 0.5f;
        }

        private static float Distance(Vector2 point, Rect rect)
        {
            float dx = Mathf.Max(rect.xMin - point.x, 0f, point.x - rect.xMax);
            float dy = Mathf.Max(rect.yMin - point.y, 0f, point.y - rect.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static bool OnGrid(float value) => Mathf.Abs(value * 2f - Mathf.Round(value * 2f)) < Tolerance;

        private static bool Contains(Rect outer, Rect inner) =>
            inner.xMin >= outer.xMin - Tolerance && inner.xMax <= outer.xMax + Tolerance &&
            inner.yMin >= outer.yMin - Tolerance && inner.yMax <= outer.yMax + Tolerance;

        private static bool Approximately(Vector2 first, Vector2 second) => (first - second).sqrMagnitude < 0.0001f;

        private static bool Approximately(Rect first, Rect second) =>
            Approximately(first.min, second.min) && Approximately(first.max, second.max);

        // For per-profile Encounter checks: the ㄱ·ㄴ profiles own no Encounters and every Large Encounter also allows
        // all of them, so an Encounter's authored profile is its one non-multi-cell profile. False (with a reason) when
        // it has not exactly one, or when it carries ㄱ·ㄴ profiles other than all of them on a Large Encounter.
        public static bool TryGetAuthoredProfile(EncounterDefinition definition, out string profileId,
            out string error)
        {
            profileId = null;
            HashSet<string> ell = new(RoomShapes.MultiCellKinds.Select(RoomShapes.Id), StringComparer.Ordinal);
            string[] ids = definition.AllowedProfiles.Select(profile => profile == null ? null : profile.ProfileId)
                .ToArray();
            string[] own = ids.Where(id => id == null || !ell.Contains(id)).ToArray();
            HashSet<string> shared = new(ids.Where(id => id != null && ell.Contains(id)), StringComparer.Ordinal);
            if (own.Length != 1 || own[0] == null)
            {
                error = $"'{definition.EncounterId}' must be authored for exactly one room profile, found " +
                        $"{own.Length} besides the ㄱ·ㄴ profiles.";
                return false;
            }

            HashSet<string> expected = own[0] == Ell1MultiCellRoomSetup.EncounterSourceProfileId
                ? new HashSet<string>(Ell1MultiCellRoomSetup.LoadProfiles().Select(profile => profile.ProfileId),
                    StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
            if (!shared.SetEquals(expected) || ids.Length != 1 + expected.Count)
            {
                error = $"'{definition.EncounterId}' ({own[0]}) must allow the ㄱ·ㄴ profiles only if it is a Large " +
                        $"Encounter, and then all {expected.Count} once; found [{string.Join(", ", shared)}].";
                return false;
            }

            profileId = own[0];
            error = null;
            return true;
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
