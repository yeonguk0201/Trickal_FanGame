using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // T7: turns the room text files under game/RoomLayouts into Room Prefabs and Room Templates and registers them in
    // the Game Scene catalog. A room that breaks the Layout contract is rejected with its reason and its last good
    // import stays. Rooms whose text did not change are not rebuilt, so their assets keep their content as well as
    // their GUIDs; a room whose file is gone leaves the catalog and its assets are deleted.
    // The 19 templates authored before the importer are not part of it and are never touched.
    public static class RoomLayoutImporter
    {
        // Layout-1 added thirty rooms (six per profile), so the same seed now draws different templates.
        // 20: Ell-2 Layout files replace the code-built ㄱ/ㄴ rooms (Ell-1 raised the catalog to 19).
        public const int RoomContentVersion = 20;
        // Folder beside Assets, so the text files need no .meta.
        public const string LayoutFolderName = "RoomLayouts";
        public const string TemplateFolder = Week14Room1Setup.TemplateFolder + "/Layouts";
        public const string PrefabFolder = Week8GridFloorSetup.PrefabFolder + "/Layouts";
        public const string ReportPath = "Logs/room-layout-import-report.txt";
        public const string RockIdPrefix = "obstacle";
        public const string TreeIdPrefix = "tree";
        public const string ChestIdPrefix = "chest-layout";
        // Trap-1: a trap's ID, shared with its obstacle when the trap is one.
        public const string TrapIdPrefix = "trap";
        public const string TrapContainerName = "Traps";
        // Part of each room's content hash. Raise it when the importer builds a different Prefab from the same text.
        // 4: Density-0 appends generated SpawnPoints (RoomSpawnPointDensity), which the hash also covers through
        // the profile's SpawnPoint target.
        // 5: Entry-Depth (2026-11-26) moves every arrival point to 0.65 inside the floor, which moves the generated
        // SpawnPoints of some rooms.
        // 6: Authored-Spawns (2026-11-26) drops the generated SpawnPoints, treats trees as breakable and checks sight
        // only from SpawnPoints that take rear firing.
        public const int BuildRevision = 6;

        private const string StagingId = "staging";
        private const SpawnPointPlacementRole MeleeRear =
            SpawnPointPlacementRole.MeleePressure | SpawnPointPlacementRole.RearFiring;

        public sealed class RoomSummary
        {
            public string Id;
            public string ProfileId;
            public int Weight;
            public int Difficulty;
            public int Rocks;
            public int FixedObstacles;
            public int Trees;
            public int ObstacleTraps;
            public int FloorTraps;
            public int PitCells;
            public int Chests;
            public float Density;
            public bool Rebuilt;
            public bool CombatFree;
        }

        public sealed class Report
        {
            public readonly List<RoomSummary> Imported = new();
            public readonly List<(string file, string reason)> Rejected = new();
            public readonly List<string> Removed = new();
            public readonly List<string> Warnings = new();
            public int RoomContentVersion;
            public bool WroteAssets;

            public string Format()
            {
                StringBuilder text = new();
                text.AppendLine($"Room Layout {(WroteAssets ? "import" : "validation")}: {Imported.Count} accepted " +
                                $"({Imported.Count(room => room.Rebuilt)} rebuilt), {Rejected.Count} rejected, " +
                                $"{Removed.Count} removed. Room content version {RoomContentVersion}.");
                foreach (RoomSummary room in Imported)
                {
                    text.AppendLine($"  {room.Id}  [{room.ProfileId}] weight {room.Weight} difficulty +{room.Difficulty}  " +
                                    $"rock {room.Rocks} fixed {room.FixedObstacles} tree {room.Trees} " +
                                    $"pit {room.PitCells} chest {room.Chests} trap {room.ObstacleTraps}+" +
                                    $"{room.FloorTraps} floor  density {room.Density:P0}" +
                                    (room.CombatFree ? "  (no enemies)" : string.Empty) +
                                    (room.Rebuilt ? "  (rebuilt)" : string.Empty));
                }

                foreach (string removed in Removed) text.AppendLine($"  removed {removed}");
                foreach (string warning in Warnings) text.AppendLine($"  warning: {warning}");
                foreach ((string file, string reason) in Rejected) text.AppendLine($"  REJECTED {file}: {reason}");
                return text.ToString().TrimEnd();
            }
        }

        public static string LayoutFolderPath =>
            Path.Combine(Directory.GetParent(Application.dataPath).FullName, LayoutFolderName);

        public static string TemplatePath(string id) => $"{TemplateFolder}/{id}.asset";
        public static string PrefabPath(string id) => $"{PrefabFolder}/room-{id}.prefab";
        public static bool IsImportedTemplate(RoomTemplateDefinition template) =>
            template != null && AssetDatabase.GetAssetPath(template).StartsWith(TemplateFolder + "/",
                StringComparison.Ordinal);

        // Layout-Only (2026-11-30): a code-built template an intermediate room no longer draws. Selection coverage
        // checks written before the room Layout files leave these out of what the seeds must reach.
        public static bool IsRetiredFromIntermediateRooms(FloorGenerator generator, string templateId) =>
            generator.RoomTemplates.Any(template =>
                template != null && template.TemplateId == templateId && template.IsRetiredFromIntermediateRooms);

        // Layout-Only: every code-built template leaves the intermediate rooms. Ell-2: a code-built ㄱ/ㄴ room
        // (Ell-1 *-standard) stays drawn only while no Layout file of its shape exists.
        public static bool ShouldRetire(RoomTemplateDefinition template, IEnumerable<RoomTemplateDefinition> catalog) =>
            !IsImportedTemplate(template) && (!RoomShapes.IsMultiCell(template.Shape) || catalog.Any(other =>
                IsImportedTemplate(other) && other.Shape == template.Shape));

        // A retired template must never come back as an intermediate room.
        public static bool UsedAsIntermediateRoom(GeneratedFloorGraph graph, string templateId) =>
            graph.Nodes.Any(node => node.Role == GeneratedRoomRole.Intermediate && node.TemplateId == templateId);

        [MenuItem("Trickal Fan Game/Tools/Validate Room Layouts")]
        public static void Validate() => Finish(Run(LayoutFolderPath, false));

        [MenuItem("Trickal Fan Game/Tools/Import Room Layouts")]
        public static void Import()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before importing room Layouts.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Finish(Run(LayoutFolderPath, true));
        }

        // Rebuilds every room even when its text did not change.
        [MenuItem("Trickal Fan Game/Tools/Reimport All Room Layouts")]
        public static void Reimport()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before importing room Layouts.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Finish(Run(LayoutFolderPath, true, true));
        }

        // Reads every room file of a folder. With writeAssets the accepted rooms are built and registered; without
        // it nothing outside the staging assets is written and the Game Scene is not saved.
        public static Report Run(string folderPath, bool writeAssets, bool forceRebuild = false)
        {
            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = GameObject.Find(Week8RandomRoomSetup.GeneratorObjectName)
                ?.GetComponent<FloorGenerator>();
            if (generator == null) throw new InvalidOperationException("The room Layout importer requires the Game Scene generator.");
            EnsureFolder(TemplateFolder);
            EnsureFolder(PrefabFolder);

            Report report = new();
            report.WroteAssets = writeAssets;
            List<RoomLayoutDocument> documents = ReadDocuments(folderPath, generator, report);
            HashSet<string> fileIds = new(ListFiles(folderPath).Select(path =>
                Path.GetFileName(path).Substring(0, Path.GetFileName(path).Length - RoomLayoutFormat.FileSuffix.Length)),
                StringComparer.Ordinal);

            try
            {
                foreach (RoomLayoutDocument document in documents)
                {
                    bool unchanged = !forceRebuild && IsUpToDate(document);
                    if (!unchanged)
                    {
                        // The staging build proves the room against the Prefab-level contract and every Encounter
                        // before the real assets change.
                        RoomTemplateDefinition staged = Build(document, TemplatePath(StagingId), PrefabPath(StagingId));
                        if (!TryValidateBuilt(staged, generator, out string error))
                        {
                            report.Rejected.Add((document.Id + RoomLayoutFormat.FileSuffix, error));
                            continue;
                        }

                        if (writeAssets)
                        {
                            RoomTemplateDefinition built = Build(document, TemplatePath(document.Id),
                                PrefabPath(document.Id));
                            if (!TryValidateBuilt(built, generator, out error))
                                throw new InvalidOperationException(
                                    $"Room '{document.Id}' passed staging but its final build is invalid. {error}");
                            StoreHash(document);
                        }
                    }

                    report.Imported.Add(Summarize(document, !unchanged));
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(TemplatePath(StagingId));
                AssetDatabase.DeleteAsset(PrefabPath(StagingId));
            }

            AddMirrorWarnings(documents, report);
            report.RoomContentVersion = generator.RoomContentVersion;
            if (writeAssets)
            {
                Register(generator, documents, fileIds, report);
                report.RoomContentVersion = generator.RoomContentVersion;
                AssetDatabase.SaveAssets();
            }

            return report;
        }

        public static IEnumerable<string> ListFiles(string folderPath) => Directory.Exists(folderPath)
            ? Directory.GetFiles(folderPath, "*" + RoomLayoutFormat.FileSuffix, SearchOption.TopDirectoryOnly)
                .OrderBy(path => path, StringComparer.Ordinal)
            : Enumerable.Empty<string>();

        // Parses and checks every file against the rules that need no Prefab: the grid, the door passages, the
        // obstacle Layout contract, chest positions and floor trap placement.
        public static List<RoomLayoutDocument> ReadDocuments(string folderPath, FloorGenerator generator, Report report)
        {
            List<RoomLayoutDocument> documents = new();
            foreach (string path in ListFiles(folderPath))
            {
                string fileName = Path.GetFileName(path);
                string text = File.ReadAllText(path, Encoding.UTF8);
                if (!RoomLayoutFormat.TryParse(text, fileName, out RoomLayoutDocument document, out string error) ||
                    !TryValidateGeometry(document, out error))
                {
                    report.Rejected.Add((fileName, error));
                    continue;
                }

                RoomTemplateDefinition authored = generator.RoomTemplates.FirstOrDefault(template =>
                    template != null && template.TemplateId == document.Id && !IsImportedTemplate(template));
                if (authored != null)
                {
                    report.Rejected.Add((fileName, $"Room ID '{document.Id}' belongs to a template authored outside " +
                                                   "the importer. Use a new ID."));
                    continue;
                }

                documents.Add(document);
            }

            return documents;
        }

        public static bool TryValidateGeometry(RoomLayoutDocument document, out string error)
        {
            // Density-0: a broken Layout can leave no room for generated SpawnPoints, so its own reason is reported
            // first by checking the authored points; the generation failure counts only when nothing else fails.
            Vector2[] spawnPoints;
            try
            {
                spawnPoints = ResolveSpawnPoints(document);
            }
            catch (InvalidOperationException exception)
            {
                if (!TryValidateGeometry(document, document.SpawnPoints, out error)) return false;
                error = exception.Message;
                return false;
            }

            return TryValidateGeometry(document, spawnPoints, out error);
        }

        private static bool TryValidateGeometry(RoomLayoutDocument document, Vector2[] spawnPoints,
            out string error)
        {
            RoomLayoutProfile profile = document.Profile;
            // The walkable floor is narrower than the profile's movement bounds, so reachability is judged on the
            // floor the player can actually stand on. The built template is validated against the profile again.
            Rect movementBounds = profile.Floor;
            Rect encounterBounds = Week14Room3Setup.EncounterBounds(profile.RoomSize);
            RoomTemplateDoor[] doors = DoorContracts(profile);
            BuildFootprints(document, out List<RoomObstacleFootprint> terrain,
                out List<RoomObstacleFootprint> withChests, out List<RoomObstacleFootprint> floorTraps);
            for (int index = 0; index < spawnPoints.Length; index++)
            {
                if (!encounterBounds.Contains(spawnPoints[index]))
                {
                    error = $"SpawnPoint {index + 1} is outside the Encounter bounds.";
                    return false;
                }

                foreach (RoomTemplateDoor door in doors)
                {
                    if (!RoomTemplateGeometry.IsInsideRequiredDoorPassage(door, spawnPoints[index])) continue;
                    error = $"SpawnPoint {index + 1} sits in the {door.Direction} door passage.";
                    return false;
                }
            }

            List<RoomLayoutCell> chests = document.CellsOf(RoomLayoutCellKind.Chest).ToList();
            SpawnPointPlacementRole[] roles = ApplySpawnRoles(BuildSpawnPointRoles(profile, spawnPoints),
                document.SpawnRoles);
            if (!RoomObstacleLayout.TryValidate(document.Id, movementBounds, encounterBounds, doors, spawnPoints,
                    withChests, roles, out error))
            {
                return false;
            }

            // Trap-1: floor traps block nothing, so they are checked apart from the obstacles above.
            if (!RoomObstacleLayout.TryValidateFloorTraps(document.Id, movementBounds, doors, spawnPoints, withChests,
                    floorTraps, out error))
            {
                return false;
            }

            if (chests.Count == 0) return true;
            Func<Vector2, bool> isReachable = ChestPlacement.CreateReachability(movementBounds,
                doors[0].SafeEntryPosition, RoomObstacleLayout.AfterDestruction(terrain));
            List<Rect> doorPassages = doors.Select(door => RoomObstacleLayout.Expand(
                RoomTemplateGeometry.RequiredDoorPassageBounds(door),
                RoomObstacleLayout.ActorRadius + ChestPlacement.ChestHalfSize)).ToList();
            List<Vector2> placed = new();
            foreach (RoomLayoutCell chest in chests)
            {
                if (!ChestPlacement.IsSafe(chest.Center, isReachable, doorPassages, placed))
                {
                    error = $"Chest at column {chest.Column + 1}, row {chest.Row + 1} must be reachable, outside " +
                            $"every door passage and at least {ChestPlacement.MinimumChestSpacing} from another chest.";
                    return false;
                }

                placed.Add(chest.Center);
            }

            error = null;
            return true;
        }

        // The obstacles and pits (terrain), the same with every chest standing on its cell (a chest is a solid body
        // the player can push, so the door and SpawnPoint checks also run with it), and the floor traps.
        private static void BuildFootprints(RoomLayoutDocument document, out List<RoomObstacleFootprint> terrain,
            out List<RoomObstacleFootprint> withChests, out List<RoomObstacleFootprint> floorTraps)
        {
            RoomLayoutProfile profile = document.Profile;
            terrain = new List<RoomObstacleFootprint>();
            // Ell-2: the blocked quadrant is a permanent wall to every check, as RoomObstacleLayout reads it from the
            // built Prefab.
            Rect[] blocked = RoomShapes.BlockedRects(profile.Shape);
            for (int index = 0; index < blocked.Length; index++)
            {
                terrain.Add(new RoomObstacleFootprint($"{RoomShapes.BlockedFootprintPrefix}-{index + 1}", blocked[index],
                    false));
            }

            foreach (RoomLayoutCell cell in document.Obstacles)
            {
                // Authored-Spawns (2026-11-26): trees break like rocks (Obstacle-7), so routes and sight treat them as
                // breakable too; before, the importer alone still counted them as permanent walls.
                terrain.Add(new RoomObstacleFootprint(ObstacleId(cell), profile.CellRect(cell.Column, cell.Row), true));
            }

            foreach (RoomLayoutPit pit in document.Pits())
                terrain.Add(new RoomObstacleFootprint(pit.PitId, pit.Bounds, false, true));

            withChests = new List<RoomObstacleFootprint>(terrain);
            Vector2 chestSize = Vector2.one * ChestPlacement.ChestWorldSize;
            foreach (RoomLayoutCell chest in document.CellsOf(RoomLayoutCellKind.Chest))
            {
                withChests.Add(new RoomObstacleFootprint(chest.Id(ChestIdPrefix),
                    new Rect(chest.Center - chestSize * 0.5f, chestSize), false));
            }

            floorTraps = document.CellsOf(RoomLayoutCellKind.FloorTrap)
                .Select(cell => new RoomObstacleFootprint(cell.Id(TrapIdPrefix), profile.CellRect(cell.Column, cell.Row),
                    false, requiresSafePathAvoidance: cell.Symbol.TrapKind == RoomTrapKind.FloorSpikes)).ToList();
        }

        // Density-0: the Layout's SpawnPoints followed by the generated ones up to the profile's target.
        public static Vector2[] ResolveSpawnPoints(RoomLayoutDocument document)
        {
            RoomLayoutProfile profile = document.Profile;
            BuildFootprints(document, out _, out List<RoomObstacleFootprint> withChests,
                out List<RoomObstacleFootprint> floorTraps);
            // Authored-Spawns (2026-11-26): a room Layout has exactly the SpawnPoints its file marks, unless it keeps
            // the old fill ("spawns: auto").
            if (!document.AutoSpawns) return document.SpawnPoints;
            return RoomSpawnPointDensity.Extend(document.Id, profile.Floor,
                Week14Room3Setup.EncounterBounds(profile.RoomSize), DoorContracts(profile), document.SpawnPoints,
                withChests, floorTraps, SpawnPointTarget(profile));
        }

        // Ell-2: a ㄱ/ㄴ room has a door on every outer cell side (eight), as its Ell-1 Prefab.
        public static RoomTemplateDoor[] DoorContracts(RoomLayoutProfile profile) => profile.IsMultiCell
            ? Ell1MultiCellRoomSetup.DoorContracts(profile.Shape)
            : Week14Room3Setup.BuildDoorContracts(profile.RoomSize);

        // Ell-2: a ㄱ/ㄴ room fights as a Large room (Ell1MultiCellRoomSetup.EncounterSourceProfileId).
        public static int SpawnPointTarget(RoomLayoutProfile profile) => Density0Setup.SpawnPointTarget(
            profile.IsMultiCell ? Ell1MultiCellRoomSetup.EncounterSourceProfileId : profile.ProfileId);

        // Every non-empty set of the template's doors, as the connections a generated room may open. A one-cell
        // room has 15 sets; a ㄱ/ㄴ room 255.
        public static IEnumerable<GeneratedRoomConnection[]> DoorSets(RoomTemplateDefinition template)
        {
            RoomTemplateDoor[] doors = template.DoorSlots.ToArray();
            for (int mask = 1; mask < 1 << doors.Length; mask++)
            {
                yield return doors.Where((_, index) => (mask & (1 << index)) != 0)
                    .Select(door => new GeneratedRoomConnection(door.Cell, door.Direction, "layout-import")).ToArray();
            }
        }

        private static string DescribeDoors(IEnumerable<GeneratedRoomConnection> connections) =>
            string.Join("+", connections.Select(connection => connection.DoorCell.Equals(RoomShapes.Origin)
                ? connection.Direction.ToString()
                : connection.DoorKey.ToString()));

        // Every Encounter of the room's profile must be placeable whatever doors a generated room opens; a room
        // that fails would stop floor generation for the seeds that pick it.
        public static bool TryValidateBuilt(RoomTemplateDefinition template, FloorGenerator generator,
            out string error)
        {
            if (template == null)
            {
                error = "The room could not be built.";
                return false;
            }

            if (!template.TryValidate(out error) || !template.TryValidateLayout(out error)) return false;
            // Layout-Empty: a room without enemies rolls no Encounter, so there is nothing to place.
            if (template.IsCombatFree)
            {
                error = null;
                return true;
            }

            if (template.GivesClearChest && !TryValidateClearChestSpot(template, out error)) return false;

            // Layout-Fixed: a room whose waves are all written out rolls no Encounter, so only its own waves must fit.
            if (template.HasOnlyFixedWaves)
                return TryValidateFixedWaves(template, generator, out error);

            // Authored-Spawns: a room Layout fights the Encounters that fit its own SpawnPoints (a room with few
            // points simply never rolls the big ones), so it needs one fitting Encounter per floor and door set.
            if (template.RestrictsEncounters || IsImportedTemplate(template))
                return TryValidateNarrowed(template, generator, out error);
            bool anyEncounter = false;
            foreach (EncounterDefinition encounter in generator.EncounterDefinitions)
            {
                if (encounter == null) continue;
                int firstFloor = Math.Max(template.MinimumFloor, encounter.MinimumFloor);
                int lastFloor = Math.Min(template.MaximumFloor, encounter.MaximumFloor);
                for (int floor = firstFloor; floor <= lastFloor; floor++)
                {
                    if (!encounter.Supports(template.Profile, floor)) continue;
                    anyEncounter = true;
                    foreach (GeneratedRoomConnection[] connections in DoorSets(template))
                    {
                        string doors = DescribeDoors(connections);
                        if (!encounter.TryValidateFor(template, floor, connections, out error))
                        {
                            error = $"Encounter '{encounter.EncounterId}' cannot be placed with doors {doors} on " +
                                    $"floor {floor}. {error}";
                            return false;
                        }

                        // Layout-Wave: the room's fixed waves must fit with every door set on every floor it allows.
                        if (!TryValidateLayoutWaves(template, encounter, floor, connections, out error))
                        {
                            error = $"The room's fixed waves cannot be placed with doors {doors} on floor {floor}. " +
                                    error;
                            return false;
                        }
                    }
                }
            }

            if (!anyEncounter)
            {
                error = $"No Encounter supports profile '{template.Profile.ProfileId}' on the room's floors.";
                return false;
            }

            error = null;
            return true;
        }

        // Layout-Roles: a room with its own SpawnPoint roles or excluded enemies fights only the Encounters that still
        // fit, so on every floor the difficulty table covers and with every door set at least one Encounter must
        // place every wave (with seed 0, as generation pre-checks) and score inside the floor's range.
        private static bool TryValidateNarrowed(RoomTemplateDefinition template, FloorGenerator generator,
            out string error)
        {
            RoomDifficultyTable table = generator.DifficultyTable;
            string sizeId = template.Profile.ProfileId;
            int lastFloor = Math.Min(template.MaximumFloor, generator.EncounterDefinitions
                .Where(encounter => encounter != null).Max(encounter => encounter.MaximumFloor));
            bool anyFloor = false;
            for (int floor = template.MinimumFloor; floor <= lastFloor; floor++)
            {
                FloorDifficultyRange range = default;
                if (table != null && !table.TryGetFloorRange(floor, sizeId, out range)) continue;
                if (!generator.EncounterDefinitions.Any(encounter => encounter != null &&
                                                                   encounter.Supports(template.Profile, floor)))
                    continue;
                anyFloor = true;
                foreach (GeneratedRoomConnection[] connections in DoorSets(template))
                {
                    string doors = DescribeDoors(connections);
                    EncounterDefinition fitting = null;
                    string firstRejection = null;
                    foreach (EncounterDefinition encounter in generator.EncounterDefinitions)
                    {
                        if (encounter == null || !encounter.Supports(template.Profile, floor)) continue;
                        if (!encounter.TryValidateFor(template, floor, connections, out string rejection))
                        {
                            firstRejection ??= $"{encounter.EncounterId}: {rejection}";
                            continue;
                        }

                        if (table != null)
                        {
                            ResolvedEncounterSpawn[][] waves = new ResolvedEncounterSpawn[encounter.Waves.Count][];
                            for (int index = 0; index < waves.Length; index++)
                                encounter.TryResolveWave(template, floor, connections, index, out waves[index], out _);
                            // Layout-Wave-Score: generation scores the waves the room really fights, its own waves
                            // applied, so a room whose 'auto' waves push every Encounter past the range is caught here.
                            ResolvedEncounterSpawn[][] fought = waves;
                            if (template.HasLayoutWaves &&
                                !template.TryApplyLayoutWaves(encounter, waves, floor, connections, 0, out fought,
                                    out _))
                            {
                                firstRejection ??= $"{encounter.EncounterId}: the room's waves cannot be placed";
                                continue;
                            }

                            if (!table.TryScore(fought, template.LayoutDifficultyModifier, out int score, out _) ||
                                !range.Contains(score))
                            {
                                firstRejection ??= $"{encounter.EncounterId}: score outside floor {floor} range";
                                continue;
                            }
                        }

                        fitting = encounter;
                        break;
                    }

                    if (fitting == null)
                    {
                        error = $"No Encounter fits this room's SpawnPoint roles and excluded enemies on floor {floor} " +
                                $"with doors {doors}. Give a SpawnPoint back a role or exclude fewer enemies. " +
                                $"First rejection: {firstRejection}";
                        return false;
                    }

                    if (!TryValidateLayoutWaves(template, fitting, floor, connections, out error))
                    {
                        error = $"The room's fixed waves cannot be placed with doors {doors} on floor {floor}. " + error;
                        return false;
                    }
                }
            }

            error = anyFloor ? null : $"No Encounter supports profile '{sizeId}' on the room's floors.";
            return anyFloor;
        }

        // Layout-Fixed (2026-11-28): with every wave written out, each wave must be placed with every door set on
        // every floor the room allows (up to the last floor any Encounter covers, as for the other rooms). The waves'
        // score is not held to the floor range: the author picks the floors with 'floors:'.
        private static bool TryValidateFixedWaves(RoomTemplateDefinition template, FloorGenerator generator,
            out string error)
        {
            int lastFloor = Math.Min(template.MaximumFloor, generator.EncounterDefinitions
                .Where(encounter => encounter != null).Max(encounter => encounter.MaximumFloor));
            if (template.MinimumFloor > lastFloor)
            {
                error = $"The room's floors start at {template.MinimumFloor}, after the last floor {lastFloor}.";
                return false;
            }

            for (int floor = template.MinimumFloor; floor <= lastFloor; floor++)
            {
                foreach (GeneratedRoomConnection[] connections in DoorSets(template))
                {
                    if (TryValidateLayoutWaves(template, null, floor, connections, out error)) continue;
                    error = $"The room's fixed waves cannot be placed with doors {DescribeDoors(connections)} on " +
                            $"floor {floor}. {error}";
                    return false;
                }
            }

            error = null;
            return true;
        }

        // encounter may be null (a room with only fixed waves): the waves then keep the default spacing.
        public static bool TryValidateLayoutWaves(RoomTemplateDefinition template, EncounterDefinition encounter,
            int floor, IReadOnlyList<GeneratedRoomConnection> connections, out string error)
        {
            for (int index = 0; index < template.LayoutWaves.Count; index++)
            {
                RoomLayoutWave wave = template.LayoutWaves[index];
                if (wave.IsAuto) continue;
                EncounterEnemyRole[] early = wave.SpawnRules
                    .Where(rule => rule.Candidates.All(candidate =>
                        !EncounterEnemyFloorPool.IsAvailable(candidate.EnemyRole, floor)))
                    .SelectMany(rule => rule.Candidates.Select(candidate => candidate.EnemyRole)).ToArray();
                if (early.Length > 0)
                {
                    error = $"wave{index + 1}: " + string.Join(", ", early.Select(role =>
                                $"{RoomLayoutFormat.EnemyId(role)} appears from floor " +
                                EncounterEnemyFloorPool.IntroductionFloor(role))) +
                            ". Add 'floors:' or another enemy with '|'.";
                    return false;
                }

                if (!template.TryResolveLayoutWave(index, floor, connections, 0,
                        encounter != null
                            ? encounter.MinimumPlayerDistance
                            : RoomTemplateDefinition.DefaultMinimumPlayerDistance,
                        encounter != null
                            ? encounter.MinimumDoorDistance
                            : RoomTemplateDefinition.DefaultMinimumDoorDistance, out _, out _, out error))
                {
                    error = $"wave{index + 1}: {error}";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static RoomTemplateDefinition Build(RoomLayoutDocument document, string templatePath,
            string prefabPath)
        {
            RoomLayoutProfile profile = document.Profile;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(profile.SourcePrefabPath);
            if (source == null)
                throw new InvalidOperationException($"The importer is missing source Prefab {profile.SourcePrefabPath}.");

            Vector2[] spawnPoints = ResolveSpawnPoints(document);
            if (profile.IsMultiCell)
            {
                BuildMultiCellPrefab(document, source, prefabPath, spawnPoints);
                LoadOrCreateTemplate(templatePath);
            }
            else
            {
                Week14Room3Setup.ConfigureLayout(profile.ProfileId, document.Id, profile.ProfilePath, templatePath,
                    prefabPath, $"Room {document.Id}", profile.RoomSize, spawnPoints, source, null,
                    document.MinimumFloor, document.MaximumFloor, false);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return null;
            PlaceContent(document, prefabPath);
            // ConfigureLayout rebuilds the walls with placeholder sprites; restore the connected artwork. A ㄱ/ㄴ room
            // keeps the cell-by-cell artwork of its Ell-1 Prefab.
            if (!profile.IsMultiCell) FairyVillageArtworkSetup.ApplyToPrefab(prefabPath);

            // Prefab editing can unload assets held only from C#, so everything is loaded again by path.
            RoomTemplateDefinition template = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(templatePath);
            RoomProfile profileAsset = AssetDatabase.LoadAssetAtPath<RoomProfile>(profile.ProfilePath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (template == null || profileAsset == null || prefab == null) return null;
            template.Configure(document.Id, profileAsset, prefab, new[] { RoomType.Normal }, DoorContracts(profile),
                spawnPoints, document.MinimumFloor, document.MaximumFloor, BuildSpawnPointRoles(profile, spawnPoints));
            template.ConfigureShape(profile.Shape);
            template.ConfigureCombatFree(document.IsCombatFree);
            template.ConfigureNoClearChest(document.HasNoClearChest);
            template.ConfigureLayoutDifficultyModifier(document.Difficulty);
            template.ConfigureSelectionWeight(document.Weight);
            template.ConfigureAuthoredChests(document.CellsOf(RoomLayoutCellKind.Chest)
                .Select(cell => new RoomTemplateChest(cell.Id(ChestIdPrefix), cell.Symbol.ChestKind, cell.Center))
                .ToArray());
            template.ConfigureLayoutWaves(document.Waves);
            template.ConfigureEncounterRestrictions(document.SpawnRoles.Count > 0
                    ? ApplySpawnRoles(BuildSpawnPointRoles(profile, spawnPoints), document.SpawnRoles)
                    : null,
                document.ExcludedEnemies);
            EditorUtility.SetDirty(template);
            AssetDatabase.SaveAssetIfDirty(template);
            return template;
        }

        // Ell-2: a copy of the shape's Ell-1 Prefab (eight door slots, blocked quadrant, cell artwork) with the
        // Layout's SpawnPoints. Saving over an existing Prefab keeps its GUID.
        private static void BuildMultiCellPrefab(RoomLayoutDocument document, GameObject source, string prefabPath,
            Vector2[] spawnPoints)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(source));
            try
            {
                root.name = $"Room {document.Id}";
                RoomPrefab room = root.GetComponent<RoomPrefab>();
                if (room == null || room.Controller == null || room.Shape != document.Profile.Shape)
                {
                    throw new InvalidOperationException(
                        $"{document.Profile.SourcePrefabPath} is not the {document.Profile.ProfileId} room. Run " +
                        "Trickal Fan Game/Rooms/Setup Ell-1 Multi-Cell Rooms.");
                }

                RoomSpawnPointAuthoring.Sync(room.Controller, spawnPoints);
                if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                    throw new InvalidOperationException($"The importer could not save {prefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void LoadOrCreateTemplate(string templatePath)
        {
            if (AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(templatePath) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RoomTemplateDefinition>(), templatePath);
        }

        // SpawnPoints 1~3 keep the roles every authored template uses (1 and 2 melee pressure, 3 the charge lane,
        // all rear firing); the Encounter-4 points after them take melee and rear firing. A Small room has one
        // extra point, which takes every role.
        // Layout-Roles: the file's roles replace those of the listed SpawnPoints; generated points keep theirs.
        public static SpawnPointPlacementRole[] ApplySpawnRoles(SpawnPointPlacementRole[] defaults,
            IReadOnlyDictionary<int, SpawnPointPlacementRole> overrides)
        {
            SpawnPointPlacementRole[] roles = (SpawnPointPlacementRole[])defaults.Clone();
            foreach (KeyValuePair<int, SpawnPointPlacementRole> entry in overrides)
                if (entry.Key < roles.Length) roles[entry.Key] = entry.Value;
            return roles;
        }

        public static SpawnPointPlacementRole[] BuildSpawnPointRoles(RoomLayoutProfile profile,
            IReadOnlyList<Vector2> spawnPoints)
        {
            // Authored-Spawns: a Small room's point 4 takes every role whatever follows it.
            SpawnPointPlacementRole[] roles = RoomTemplateDefinition
                .BuildDefaultSpawnPointRoles(spawnPoints.Take(Week19Encounter4Setup.BaseSpawnPointCount).ToArray())
                .Concat(Enumerable.Range(Week19Encounter4Setup.BaseSpawnPointCount,
                        Math.Max(0, spawnPoints.Count - Week19Encounter4Setup.BaseSpawnPointCount))
                    .Select(index => profile.ProfileId == Week14Room3Setup.SmallProfileId &&
                                     index == Week19Encounter4Setup.BaseSpawnPointCount
                        ? SpawnPointPlacementRole.AllCombat
                        : MeleeRear))
                .ToArray();
            return roles;
        }

        private static void PlaceContent(RoomLayoutDocument document, string prefabPath)
        {
            GameObject obstaclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week18Obstacle1Setup.PrefabPath);
            GameObject pitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week22Terrain0Setup.PitPrefabPath);
            ObstacleVariantTable variantTable = AssetDatabase.LoadAssetAtPath<ObstacleVariantTable>(
                Week20Obstacle4Setup.FairyKingdomVariantTablePath);
            ResourceDropTable basicTable =
                AssetDatabase.LoadAssetAtPath<ResourceDropTable>(Week18Obstacle1Setup.DropTablePath);
            Sprite fillSprite = Week13FrontendUiAssets.LoadPlaceholderFillSprite();
            int environment = LayerMask.NameToLayer(RoomMovementClass.EnvironmentLayerName);
            if (obstaclePrefab == null || pitPrefab == null || variantTable == null || basicTable == null)
            {
                throw new InvalidOperationException("The importer needs the Obstacle-1 obstacle Prefab and drop " +
                                                    "table, the Terrain-0 pit Prefab and the Obstacle-4 variant table.");
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                RoomPrefab room = root.GetComponent<RoomPrefab>();
                Transform content = room?.Node?.ContentRoot != null ? room.Node.ContentRoot.transform : null;
                if (content == null) throw new InvalidOperationException($"{prefabPath} has no room content root.");
                Transform obstacles = EmptyContainer(content, Week18Obstacle2Setup.ObstacleContainerName);
                Transform trees = EmptyContainer(content, Week23Obstacle6Setup.TreeContainerName);
                Transform pits = EmptyContainer(content, Week22Terrain0Setup.PitContainerName);
                Transform traps = EmptyContainer(content, TrapContainerName);

                // Trap-1: a copy of the kind's Trap-0 Prefab with its own position-based ID. An obstacle trap keeps
                // the Prefab's fixed kind, so it is never a candidate for the room's seeded special obstacle.
                foreach (RoomLayoutCell cell in document.Traps)
                {
                    string id = cell.Id(TrapIdPrefix);
                    GameObject trapPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        Week25Trap0Setup.PrefabPath(cell.Symbol.TrapKind));
                    if (trapPrefab == null || trapPrefab.GetComponent<RoomTrap>() == null)
                    {
                        throw new InvalidOperationException(
                            $"The importer is missing the {cell.Symbol.TrapKind} trap Prefab. Run Trap-0 setup.");
                    }

                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(trapPrefab, traps);
                    instance.name = $"Trap {id}";
                    instance.transform.localPosition = cell.Center;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    RoomTrap trap = instance.GetComponent<RoomTrap>();
                    trap.ConfigurePlacement(id, cell.Symbol.SecondPhase);
                    // Spike-Timing: the file's delay for this 주기 가시 cell (0 without a spikes block).
                    if (cell.Symbol.TrapKind == RoomTrapKind.PeriodicSpikes)
                        trap.ConfigureTiming(document.SpikeStep(cell.Column, cell.Row));
                    if (!trap.TryValidate(out string error)) throw new InvalidOperationException(error);
                }

                foreach (RoomLayoutCell cell in document.Obstacles)
                {
                    if (cell.Symbol.Kind == RoomLayoutCellKind.ObstacleTrap) continue;
                    string id = ObstacleId(cell);
                    if (cell.Symbol.Kind == RoomLayoutCellKind.Tree)
                    {
                        GameObject tree = new($"Tree {id}");
                        tree.transform.SetParent(trees, false);
                        Week23Obstacle6Setup.ConfigureTree(tree, id, cell.Center, fillSprite, environment);
                        continue;
                    }

                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(obstaclePrefab, obstacles);
                    instance.name = $"Obstacle {id}";
                    instance.transform.localPosition = cell.Center;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    DestructibleObstacle obstacle = instance.GetComponent<DestructibleObstacle>();
                    obstacle.Configure(id, DestructibleObstacle.DefaultRequiredHits, basicTable,
                        instance.GetComponentInChildren<SpriteRenderer>(true));
                    RoomObstacleVariantSlot slot = instance.GetComponent<RoomObstacleVariantSlot>();
                    if (cell.Symbol.Kind == RoomLayoutCellKind.Rock)
                    {
                        if (slot == null) slot = instance.AddComponent<RoomObstacleVariantSlot>();
                        slot.Configure(variantTable);
                        continue;
                    }

                    // A fixed kind is not a candidate for the room's one seeded special obstacle.
                    if (slot != null) Object.DestroyImmediate(slot);
                    ObstacleVariantDefinition variant = LoadVariant(cell.Symbol.VariantId);
                    obstacle.ConfigureFixedVariant(variant);
                    if (!obstacle.TryValidate(out string error)) throw new InvalidOperationException(error);
                }

                foreach (RoomLayoutPit pit in document.Pits())
                {
                    GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(pitPrefab, pits);
                    instance.name = $"Pit {pit.PitId}";
                    instance.transform.localPosition = pit.Bounds.center;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    Week22Terrain0Setup.ApplySize(instance, pit.Bounds.size);
                    instance.GetComponent<RoomPit>().Configure(pit.PitId);
                }

                foreach (Transform container in new[] { obstacles, trees, pits, traps })
                    if (container.childCount == 0) Object.DestroyImmediate(container.gameObject);
                if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath) == null)
                    throw new InvalidOperationException($"The importer could not save {prefabPath}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public static string ObstacleId(RoomLayoutCell cell) => cell.Id(cell.Symbol.Kind switch
        {
            RoomLayoutCellKind.Tree => TreeIdPrefix,
            RoomLayoutCellKind.ObstacleTrap => TrapIdPrefix,
            _ => RockIdPrefix,
        });

        public static ObstacleVariantDefinition LoadVariant(string variantId)
        {
            ObstacleVariantDefinition variant = AssetDatabase.LoadAssetAtPath<ObstacleVariantDefinition>(
                $"{Week20Obstacle4Setup.VariantFolder}/{variantId}.asset");
            if (variant == null || variant.VariantId != variantId || !variant.TryValidate(out _))
                throw new InvalidOperationException($"The importer is missing obstacle kind '{variantId}'.");
            return variant;
        }

        private static Transform EmptyContainer(Transform content, string name)
        {
            Transform container = content.Find(name);
            if (container == null)
            {
                container = new GameObject(name).transform;
                container.SetParent(content, false);
            }

            container.localPosition = Vector3.zero;
            container.localRotation = Quaternion.identity;
            container.localScale = Vector3.one;
            foreach (Transform child in container.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            return container;
        }

        private static void Register(FloorGenerator generator, List<RoomLayoutDocument> documents,
            HashSet<string> fileIds, Report report)
        {
            // A rejected room keeps its file, so its last good import stays; only a room without a file leaves.
            List<RoomTemplateDefinition> templates = new();
            foreach (RoomTemplateDefinition template in generator.RoomTemplates)
            {
                if (template == null) continue;
                if (IsImportedTemplate(template) && !fileIds.Contains(template.TemplateId)) continue;
                templates.Add(template);
            }

            foreach (RoomLayoutDocument document in documents)
            {
                RoomTemplateDefinition template =
                    AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(TemplatePath(document.Id));
                if (template != null) templates.Add(template);
            }

            RoomTemplateDefinition[] catalog = templates
                .GroupBy(template => template.TemplateId, StringComparer.Ordinal)
                .Select(group => group.Last())
                .OrderBy(template => template.TemplateId, StringComparer.Ordinal)
                .ToArray();
            // Layout-Only (2026-11-30): intermediate rooms use the room Layout files only. The code-built templates
            // stay for the start, reward and shop rooms and for the verifiers that build them.
            foreach (RoomTemplateDefinition template in catalog)
            {
                bool retired = ShouldRetire(template, catalog);
                if (template.IsRetiredFromIntermediateRooms == retired) continue;
                Undo.RecordObject(template, "Retire code-built room template");
                template.ConfigureRetiredFromIntermediateRooms(retired);
                EditorUtility.SetDirty(template);
            }

            Undo.RecordObject(generator, "Configure room Layout catalog");
            generator.ConfigureTemplates(Math.Max(RoomContentVersion, generator.RoomContentVersion), catalog);
            EditorUtility.SetDirty(generator);

            foreach (string guid in AssetDatabase.FindAssets("t:Object", new[] { TemplateFolder, PrefabFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                string name = Path.GetFileNameWithoutExtension(path);
                string id = path.StartsWith(PrefabFolder + "/", StringComparison.Ordinal) &&
                            name.StartsWith("room-", StringComparison.Ordinal)
                    ? name.Substring("room-".Length)
                    : name;
                if (fileIds.Contains(id)) continue;
                if (AssetDatabase.DeleteAsset(path)) report.Removed.Add(path);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))
                throw new InvalidOperationException("Game Scene save failed during the room Layout import.");
        }

        private static RoomSummary Summarize(RoomLayoutDocument document, bool rebuilt)
        {
            int pitCells = document.CellsOf(RoomLayoutCellKind.Pit).Count();
            int rocks = document.CellsOf(RoomLayoutCellKind.Rock).Count();
            int fixedObstacles = document.CellsOf(RoomLayoutCellKind.FixedObstacle).Count();
            int trees = document.CellsOf(RoomLayoutCellKind.Tree).Count();
            int obstacleTraps = document.CellsOf(RoomLayoutCellKind.ObstacleTrap).Count();
            return new RoomSummary
            {
                Id = document.Id,
                ProfileId = document.Profile.ProfileId,
                Weight = document.Weight,
                Difficulty = document.Difficulty,
                Rocks = rocks,
                FixedObstacles = fixedObstacles,
                Trees = trees,
                ObstacleTraps = obstacleTraps,
                FloorTraps = document.CellsOf(RoomLayoutCellKind.FloorTrap).Count(),
                PitCells = pitCells,
                Chests = document.CellsOf(RoomLayoutCellKind.Chest).Count(),
                // Floor traps do not block movement, so they are not part of the density.
                Density = (rocks + fixedObstacles + trees + obstacleTraps + pitCells) /
                          (float)document.Profile.OpenCellCount,
                Rebuilt = rebuilt,
                CombatFree = document.IsCombatFree,
            };
        }

        private static void AddMirrorWarnings(List<RoomLayoutDocument> documents, Report report)
        {
            for (int first = 0; first < documents.Count; first++)
            for (int second = first + 1; second < documents.Count; second++)
            {
                RoomLayoutDocument a = documents[first];
                RoomLayoutDocument b = documents[second];
                if (a.Profile != b.Profile) continue;
                string signature = RoomLayoutFormat.TerrainSignature(a, false, false);
                foreach ((bool horizontal, bool vertical, string label) in new[]
                         {
                             (false, false, "the same terrain as"), (true, false, "a left-right mirror of"),
                             (false, true, "a top-bottom mirror of"), (true, true, "a half turn of"),
                         })
                {
                    if (signature != RoomLayoutFormat.TerrainSignature(b, horizontal, vertical)) continue;
                    report.Warnings.Add($"'{a.Id}' is {label} '{b.Id}'.");
                    break;
                }
            }
        }

        // Clear-Chest (2026-11-30): a combat room places its clear chest beside the Layout's own chests, wherever the
        // player stands when the last enemy falls. So a spot must remain with the player on the first one; a room
        // without one marks "clearChest: none" instead of failing at play time.
        public static bool TryValidateClearChestSpot(RoomTemplateDefinition template, out string error)
        {
            GameObject room = template.RoomPrefabAsset;
            List<Vector2> authored = template.AuthoredChests.Select(chest => chest.LocalPosition).ToList();
            if (!ChestPlacement.TryFindSafeLocalPosition(template, room, Vector2.zero, authored, out Vector2 first,
                    out error) ||
                !ChestPlacement.TryFindSafeLocalPosition(template, room, Vector2.zero, authored, first, out _,
                    out error))
            {
                error = $"Room '{template.TemplateId}' has no clear chest spot left once the player stands on one " +
                        "(reachable from the doors, off floor traps and door passages). Open some floor or add " +
                        $"'{RoomLayoutFormat.ClearChestKey}: {RoomLayoutFormat.NoClearChestValue}'. {error}";
                return false;
            }

            error = null;
            return true;
        }

        public static string ContentHash(RoomLayoutDocument document)
        {
            using SHA1 sha = SHA1.Create();
            byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(
                $"{BuildRevision}\n{RoomSpawnPointDensity.Revision}/{SpawnPointTarget(document.Profile)}\n" +
                SourcePrefabHash(document.Profile) + document.NormalizedText));
            return string.Concat(bytes.Select(value => value.ToString("x2")));
        }

        // Ell-2: a ㄱ/ㄴ room copies its Ell-1 Prefab, so a rebuilt Ell-1 Prefab (wall art, doors) rebuilds its rooms.
        // A one-cell room adds nothing, so its hash stays as before.
        private static string SourcePrefabHash(RoomLayoutProfile profile) => profile.IsMultiCell
            ? AssetDatabase.GetAssetDependencyHash(profile.SourcePrefabPath) + "\n"
            : string.Empty;

        // The hash of the text a room was last built from is kept in the template asset's .meta user data.
        private static bool IsUpToDate(RoomLayoutDocument document)
        {
            AssetImporter importer = AssetImporter.GetAtPath(TemplatePath(document.Id));
            return importer != null && importer.userData == ContentHash(document) &&
                   AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(document.Id)) != null &&
                   AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(TemplatePath(document.Id)) != null;
        }

        private static void StoreHash(RoomLayoutDocument document)
        {
            AssetImporter importer = AssetImporter.GetAtPath(TemplatePath(document.Id));
            if (importer == null)
                throw new InvalidOperationException($"Room '{document.Id}' has no template asset to record its import on.");
            importer.userData = ContentHash(document);
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private static void Finish(Report report)
        {
            string text = report.Format();
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, text + "\n", new UTF8Encoding(false));
            if (report.Rejected.Count > 0)
                throw new InvalidOperationException($"{report.Rejected.Count} room Layout(s) were rejected.\n{text}");
            Debug.Log(text);
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int index = 1; index < parts.Length; index++)
            {
                string next = current + "/" + parts[index];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[index]);
                current = next;
            }
        }
    }
}
