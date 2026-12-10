using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Ell-1 (docs/plans/active/40-multi-cell-rooms-plan.md): the four ㄱ자 rooms. Each shape gets a Room Profile, a
    // Prefab built from the Basic room (one Basic room per cell, eight door slots, the blocked quadrant) and a
    // standard Room Template, all registered in the Game Scene catalog. The large rooms' Encounters and difficulty
    // also cover them. Running it again rebuilds the same assets in place, so their GUIDs stay.
    public static class Ell1MultiCellRoomSetup
    {
        // The multi-cell templates join the catalog, so the same seed draws different floors.
        public const int RoomContentVersion = 19;
        public const int PowerClearCharge = 2;
        public const string PrefabFolder = Week8GridFloorSetup.PrefabFolder + "/MultiCell";
        public const string TemplateFolder = Week14Room1Setup.TemplateFolder + "/MultiCell";
        // The ㄱ자 room holds about as much floor as a Large room, so it fights the Large Encounters.
        public const string EncounterSourceProfileId = Week14Room6Setup.LargeProfileId;

        // SpawnPoints around each cell's center, the bend first; the first three keep the authored roles.
        private static readonly Vector2[] CellSpawnOffsets =
            { new(-4f, 2f), new(4f, -2f), new(4f, 2f), new(-4f, -2f) };

        public static string ProfileId(RoomShapeKind kind) => RoomShapes.Id(kind);
        public static string ProfilePath(RoomShapeKind kind) => $"{Week14Room1Setup.ProfileFolder}/{ProfileId(kind)}.asset";
        public static string TemplateId(RoomShapeKind kind) => $"{RoomShapes.Id(kind)}-standard";
        public static string TemplatePath(RoomShapeKind kind) => $"{TemplateFolder}/{TemplateId(kind)}.asset";
        public static string PrefabPath(RoomShapeKind kind) => $"{PrefabFolder}/room-{TemplateId(kind)}.prefab";

        public static string[] CreatedAssetPaths() => RoomShapes.MultiCellKinds
            .SelectMany(kind => new[] { ProfilePath(kind), PrefabPath(kind), TemplatePath(kind) })
            .ToArray();

        [MenuItem("Trickal Fan Game/Rooms/Setup Ell-1 Multi-Cell Rooms")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before the Ell-1 setup.");
            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = GameObject.Find(Week8RandomRoomSetup.GeneratorObjectName)
                ?.GetComponent<FloorGenerator>();
            if (generator == null || generator.DifficultyTable == null)
                throw new InvalidOperationException("Ell-1 requires the Game Scene generator and difficulty table.");
            EnsureFolder(PrefabFolder);
            EnsureFolder(TemplateFolder);

            List<RoomTemplateDefinition> built = new();
            foreach (RoomShapeKind kind in RoomShapes.MultiCellKinds)
            {
                ConfigureProfile(kind);
                BuildPrefab(kind);
                built.Add(ConfigureTemplate(kind));
            }

            AddMultiCellSizes(generator.DifficultyTable);
            AddMultiCellProfiles(generator.EncounterDefinitions);
            foreach (RoomTemplateDefinition template in built)
            {
                if (!template.TryValidate(out string error) || !template.TryValidateLayout(out error))
                    throw new InvalidOperationException($"Ell-1 built an invalid template. {error}");
            }

            Undo.RecordObject(generator, "Register Ell-1 multi-cell rooms");
            HashSet<string> builtIds = new(built.Select(template => template.TemplateId), StringComparer.Ordinal);
            RoomTemplateDefinition[] catalog = generator.RoomTemplates
                .Where(template => template != null && !builtIds.Contains(template.TemplateId))
                .Concat(built)
                .OrderBy(template => template.TemplateId, StringComparer.Ordinal)
                .ToArray();
            generator.ConfigureTemplates(Math.Max(RoomContentVersion, generator.RoomContentVersion), catalog);
            EditorUtility.SetDirty(generator);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))
                throw new InvalidOperationException("Game Scene save failed during the Ell-1 setup.");
            AssetDatabase.SaveAssets();
            Debug.Log($"Ell-1 ready: {built.Count} multi-cell rooms ({string.Join(", ", builtIds)}) in the catalog, " +
                      $"room content version {generator.RoomContentVersion}.");
        }

        // ---- Encounters and difficulty (also re-applied by Density0Setup, which rewrites both) -------------------

        public static RoomProfile[] LoadProfiles() => RoomShapes.MultiCellKinds
            .Select(kind => AssetDatabase.LoadAssetAtPath<RoomProfile>(ProfilePath(kind)))
            .Where(profile => profile != null)
            .ToArray();

        // Every Encounter of the Large rooms also allows the multi-cell profiles. Nothing happens before they exist.
        public static void AddMultiCellProfiles(IEnumerable<EncounterDefinition> definitions)
        {
            RoomProfile[] profiles = LoadProfiles();
            if (profiles.Length == 0) return;
            HashSet<string> ids = new(profiles.Select(profile => profile.ProfileId), StringComparer.Ordinal);
            foreach (EncounterDefinition definition in definitions)
            {
                if (definition == null) continue;
                RoomProfile[] kept = definition.AllowedProfiles
                    .Where(profile => profile != null && !ids.Contains(profile.ProfileId)).ToArray();
                bool large = kept.Any(profile => profile.ProfileId == EncounterSourceProfileId);
                RoomProfile[] allowed = large ? kept.Concat(profiles).ToArray() : kept;
                if (allowed.SequenceEqual(definition.AllowedProfiles)) continue;
                Undo.RecordObject(definition, "Allow Ell-1 multi-cell rooms");
                definition.ConfigureAllowedProfiles(allowed);
                EditorUtility.SetDirty(definition);
            }
        }

        // Each multi-cell profile takes the Large size's enemy limits, tiers and floor ranges.
        public static void AddMultiCellSizes(RoomDifficultyTable table)
        {
            RoomProfile[] profiles = LoadProfiles();
            if (table == null || profiles.Length == 0) return;
            if (!table.TryGetSizeDifficulty(EncounterSourceProfileId, out RoomSizeDifficulty large))
                throw new InvalidOperationException("Ell-1 needs the Large size in the room difficulty table.");
            HashSet<string> ids = new(profiles.Select(profile => profile.ProfileId), StringComparer.Ordinal);
            RoomSizeDifficulty[] sizes = table.SizeDifficulties
                .Where(size => !ids.Contains(size.ProfileId))
                .Concat(profiles.Select(profile => new RoomSizeDifficulty(profile.ProfileId, large.MinimumRoomEnemies,
                    large.MaximumRoomEnemies, large.MaximumWaveEnemies, large.MaximumWaveRearFiring,
                    large.TierBands.ToArray(), large.FloorRanges.ToArray())))
                .ToArray();
            Undo.RecordObject(table, "Add Ell-1 multi-cell room sizes");
            table.ConfigureSizeDifficulties(sizes);
            EditorUtility.SetDirty(table);
            if (!table.TryValidate(out string error))
                throw new InvalidOperationException($"Ell-1 difficulty table is invalid. {error}");
        }

        // ---- Profile, Prefab and Template ------------------------------------------------------------------------

        private static void ConfigureProfile(RoomShapeKind kind)
        {
            Vector2 size = RoomShapes.MultiCellInteriorSize;
            if (!RoomCameraFraming.TryCalculate(size, RoomLayout.CameraOrthographicSize,
                    RoomCameraFraming.DesignAspectRatio, out RoomCameraFrame frame, out string error))
                throw new InvalidOperationException($"Ell-1 could not frame {kind}. {error}");
            RoomProfile profile = LoadOrCreate<RoomProfile>(ProfilePath(kind));
            Undo.RecordObject(profile, "Configure Ell-1 profile");
            profile.Configure(ProfileId(kind), size, Week14Room3Setup.MovementBounds(size),
                Week14Room3Setup.EncounterBounds(size), RoomLayout.CameraOrthographicSize, frame.CenterBounds,
                RoomShapes.Outline(kind, size));
            profile.ConfigureShape(kind);
            profile.ConfigurePowerClearCharge(PowerClearCharge);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            if (!profile.TryValidate(out error)) throw new InvalidOperationException(error);
        }

        public static Vector2[] SpawnPoints(RoomShapeKind kind)
        {
            Vector2 size = RoomShapes.MultiCellInteriorSize;
            RoomGridPosition hub = RoomShapes.HubCell(kind);
            return new[] { hub }.Concat(RoomShapes.Cells(kind).Where(cell => !cell.Equals(hub)))
                .SelectMany(cell => CellSpawnOffsets.Select(offset =>
                    RoomShapes.LocalCellCenter(kind, cell, size) + offset))
                .ToArray();
        }

        // SpawnPoints 1 and 2 press in melee and 3 is the charge lane (as in every authored room); all fire from the
        // rear and the rest also take melee.
        public static SpawnPointPlacementRole[] SpawnRoles(IReadOnlyList<Vector2> points)
        {
            SpawnPointPlacementRole[] first = RoomTemplateDefinition.BuildDefaultSpawnPointRoles(
                points.Take(Week19Encounter4Setup.BaseSpawnPointCount).ToArray());
            return first.Concat(Enumerable.Repeat(
                    SpawnPointPlacementRole.MeleePressure | SpawnPointPlacementRole.RearFiring,
                    points.Count - first.Length))
                .ToArray();
        }

        public static RoomTemplateDoor[] DoorContracts(RoomShapeKind kind)
        {
            Vector2 size = RoomShapes.MultiCellInteriorSize;
            Vector2 cell = RoomLayout.RoomSize;
            return RoomShapes.OuterDoors(kind).Select(key =>
            {
                Vector2 normal = RoomLayout.Direction(key.Direction);
                Vector2 slot = RoomShapes.LocalCellCenter(kind, key.Cell, size) +
                               normal * RoomLayout.TransitionCenter(cell, key.Direction);
                return new RoomTemplateDoor(new Vector2Int(key.Cell.X, key.Cell.Y), key.Direction, slot,
                    slot - normal * RoomLayout.EntryInsetFor(cell, key.Direction));
            }).ToArray();
        }

        private static void BuildPrefab(RoomShapeKind kind)
        {
            Vector2 size = RoomShapes.MultiCellInteriorSize;
            Vector2 cell = RoomLayout.RoomSize;
            GameObject root = PrefabUtility.LoadPrefabContents(Week8GridFloorSetup.PrefabPath);
            try
            {
                root.name = $"Room {TemplateId(kind)}";
                RoomPrefab room = root.GetComponent<RoomPrefab>();
                if (room == null || room.Node == null || room.Controller == null || room.DoorSlots.Length != 4)
                    throw new InvalidOperationException("Ell-1 needs the Basic room Prefab with four door slots.");
                Transform content = room.Node.ContentRoot.transform;
                PlaceNamedWalls(content, size);

                // Every door slot is a copy of the Basic room's slot of that side, moved to its cell. Its door, seal
                // and their art and boundaries keep their Basic-room offsets, which fit a cell.
                Dictionary<RoomDoorDirection, RoomDoorSlot> basicSlots =
                    room.DoorSlots.ToDictionary(slot => slot.Direction);
                HashSet<RoomDoorDirection> reused = new();
                List<RoomDoorSlot> slots = new();
                foreach (RoomDoorKey key in RoomShapes.OuterDoors(kind))
                {
                    RoomDoorSlot slot = reused.Add(key.Direction)
                        ? basicSlots[key.Direction]
                        : Object.Instantiate(basicSlots[key.Direction].gameObject, content).GetComponent<RoomDoorSlot>();
                    slot.name = $"{key.Direction} Door Slot {key.Cell.X}{key.Cell.Y}";
                    slot.ConfigureCell(new Vector2Int(key.Cell.X, key.Cell.Y));
                    Vector2 normal = RoomLayout.Direction(key.Direction);
                    slot.transform.localPosition = RoomShapes.LocalCellCenter(kind, key.Cell, size) +
                                                   normal * RoomLayout.TransitionCenter(cell, key.Direction);
                    slot.EntryPoint.localPosition = -normal * RoomLayout.EntryInsetFor(cell, key.Direction);
                    slots.Add(slot);
                }

                room.Configure(room.Node, room.Controller, room.RewardRoom, slots.ToArray());
                room.ConfigureShape(kind);
                room.Node.SetDoorways(slots.Select(slot => slot.Doorway).ToArray());

                BoxCollider2D encounter = room.Controller.GetComponent<BoxCollider2D>();
                if (encounter == null) throw new InvalidOperationException("Ell-1 needs the Basic room Encounter.");
                encounter.offset = Vector2.zero;
                encounter.size = Week14Room3Setup.EncounterBounds(size).size;
                RoomSpawnPointAuthoring.Sync(room.Controller, SpawnPoints(kind));
                // The room center is the corner of the empty cell, so arrivals without a door use the bend.
                if (room.Node.InitialSpawnPoint != null)
                    room.Node.InitialSpawnPoint.localPosition =
                        RoomShapes.LocalCellCenter(kind, RoomShapes.HubCell(kind), size);

                FairyVillageArtworkSetup.ApplyMultiCell(room);
                if (!room.TryValidate(out string error)) throw new InvalidOperationException(error);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(kind)) == null)
                    throw new InvalidOperationException($"Ell-1 could not save {PrefabPath(kind)}.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // The Basic room's placeholder walls (their sprites and colliders off) stay as the room's size markers,
        // which FairyVillageRoomGeometry.RoomSize reads; the real walls are the multi-cell boundaries.
        private static void PlaceNamedWalls(Transform content, Vector2 size)
        {
            float wallX = size.x * 0.5f - RoomLayout.WallThickness * 0.5f;
            float wallY = size.y * 0.5f - RoomLayout.WallThickness * 0.5f;
            float spanX = (size.x - RoomLayout.DoorOpeningLength) * 0.5f;
            float spanY = (size.y - RoomLayout.DoorOpeningLength) * 0.5f;
            float centerX = RoomLayout.DoorOpeningLength * 0.5f + spanX * 0.5f;
            float centerY = RoomLayout.DoorOpeningLength * 0.5f + spanY * 0.5f;
            (string Name, Vector2 Position, Vector2 Scale)[] walls =
            {
                ("Top Left Wall", new(-centerX, wallY), new(spanX, RoomLayout.WallThickness)),
                ("Top Right Wall", new(centerX, wallY), new(spanX, RoomLayout.WallThickness)),
                ("Bottom Left Wall", new(-centerX, -wallY), new(spanX, RoomLayout.WallThickness)),
                ("Bottom Right Wall", new(centerX, -wallY), new(spanX, RoomLayout.WallThickness)),
                ("Left Upper Wall", new(-wallX, centerY), new(RoomLayout.WallThickness, spanY)),
                ("Left Lower Wall", new(-wallX, -centerY), new(RoomLayout.WallThickness, spanY)),
                ("Right Upper Wall", new(wallX, centerY), new(RoomLayout.WallThickness, spanY)),
                ("Right Lower Wall", new(wallX, -centerY), new(RoomLayout.WallThickness, spanY)),
            };
            foreach ((string name, Vector2 position, Vector2 scale) in walls)
            {
                Transform wall = content.Find(name);
                if (wall == null) throw new InvalidOperationException($"Ell-1 source Prefab is missing '{name}'.");
                wall.localPosition = position;
                wall.localScale = new Vector3(scale.x, scale.y, 1f);
            }
        }

        private static RoomTemplateDefinition ConfigureTemplate(RoomShapeKind kind)
        {
            // Prefab saving can unload assets held only from C#, so everything is loaded again by path.
            RoomProfile profile = AssetDatabase.LoadAssetAtPath<RoomProfile>(ProfilePath(kind));
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(kind));
            if (profile == null || prefab == null) throw new InvalidOperationException($"Ell-1 lost the {kind} assets.");
            RoomTemplateDefinition template = LoadOrCreate<RoomTemplateDefinition>(TemplatePath(kind));
            Undo.RecordObject(template, "Configure Ell-1 template");
            Vector2[] points = SpawnPoints(kind);
            template.Configure(TemplateId(kind), profile, prefab, new[] { RoomType.Normal }, DoorContracts(kind),
                points, 1, 99, SpawnRoles(points));
            template.ConfigureShape(kind);
            EditorUtility.SetDirty(template);
            AssetDatabase.SaveAssetIfDirty(template);
            return template;
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
