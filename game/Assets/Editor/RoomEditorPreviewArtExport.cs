using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Layout-Preview (2026-11-26): renders the game's own room backgrounds, grid symbols and enemies to PNGs for the
    // room layout editor's "게임 화면" preview. It runs in Play Mode, because most art (FairyKingdomArtworkView, trap
    // visuals, ground shadows) is applied when objects wake. Each object stands alone, frozen (timeScale 0), and is
    // captured with an orthographic camera (Room/SpritePixelsPerUnit); the manifest keeps each image's bounds relative to the
    // object's pivot (a cell centre, a SpawnPoint or the room origin) so the editor can place it exactly.
    [InitializeOnLoad]
    public static class RoomEditorPreviewArtExport
    {
        public const string OutputFolder = "../tools/room-layout-editor/preview-art";
        // Rooms are large, so they use fewer pixels than the small sprites drawn over them.
        public const int RoomPixelsPerUnit = 48;
        public const int SpritePixelsPerUnit = 96;
        private const string Pending = "RoomEditorPreviewArtExport.Pending";
        private const string Started = "RoomEditorPreviewArtExport.Started";
        private const string Quit = "RoomEditorPreviewArtExport.Quit";
        private const float Spacing = 40f;
        private const int SettleFrames = 12;

        private sealed class Subject
        {
            public string Group;
            public string Key;
            public GameObject Root;
        }

        private static readonly List<Subject> Subjects = new();
        private static int placedFrame = -1;

        static RoomEditorPreviewArtExport() => EditorApplication.update += Tick;

        [MenuItem("Trickal Fan Game/Tools/Export Room Editor Preview Art")]
        public static void Export() => Begin(false);

        // Batch: run without -quit and without -nographics (the cameras must render).
        public static void ExportBatch() => Begin(true);

        private static void Begin(bool quitAfter)
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            SessionState.SetBool(Pending, true);
            SessionState.SetBool(Quit, quitAfter);
            SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
            if (!quitAfter && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(Pending, false)) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > 240f)
            {
                Finish(1, "Room editor preview art export timed out.");
                return;
            }

            if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            try
            {
                if (placedFrame < 0)
                {
                    PlaceSubjects();
                    placedFrame = Time.frameCount;
                    return;
                }

                if (Time.frameCount - placedFrame < SettleFrames) return;
                int written = Capture();
                Finish(0, $"Room editor preview art exported: {written} images to {Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputFolder))}.");
            }
            catch (Exception exception)
            {
                Finish(1, $"Room editor preview art export failed: {exception}");
            }
        }

        private static void PlaceSubjects()
        {
            Subjects.Clear();
            int slot = 0;
            Vector3 NextPosition() => new((slot++ % 12) * Spacing, (slot / 12) * Spacing, 0f);

            // Backgrounds: the profile's source room with its authored content removed.
            foreach (RoomLayoutProfile profile in RoomLayoutFormat.Profiles)
            {
                GameObject prefab = Load<GameObject>(profile.SourcePrefabPath);
                GameObject room = Object.Instantiate(prefab, new Vector3(slot * Spacing, 2000f, 0f), Quaternion.identity);
                slot++;
                foreach (Component content in room.GetComponentsInChildren<DestructibleObstacle>(true)
                             .Cast<Component>()
                             .Concat(room.GetComponentsInChildren<RoomTrap>(true))
                             .Concat(room.GetComponentsInChildren<RoomPit>(true))
                             .Concat(room.GetComponentsInChildren<TreasureChest>(true))
                             .Concat(room.GetComponentsInChildren<TrickalFanGame.Combat.Health>(true)))
                    if (content != null && content.GetComponentInParent<RoomDoorSlot>() == null)
                        Object.Destroy(content.gameObject);
                // Every side shows the default (normal) door, as a connected slot does (RoomDoorSlot.Bind).
                foreach (RoomDoorSlot door in room.GetComponentsInChildren<RoomDoorSlot>(true))
                {
                    if (door.Doorway != null) door.Doorway.gameObject.SetActive(true);
                    if (door.Blocker != null)
                    {
                        door.Blocker.ConfigureVisualKind(DoorVisualKind.Normal);
                        door.Blocker.gameObject.SetActive(true);
                    }

                    if (door.Seal != null) door.Seal.SetActive(false);
                }

                Subjects.Add(new Subject { Group = "rooms", Key = profile.ProfileId, Root = room });
            }

            slot = 0;
            GameObject obstaclePrefab = Load<GameObject>(Week18Obstacle1Setup.PrefabPath);
            GameObject pitPrefab = Load<GameObject>(Week22Terrain0Setup.PitPrefabPath);
            ChestContentTable chests = Load<ChestContentTable>(Week22Chest1Setup.ChestContentTablePath);
            Sprite fillSprite = Week13FrontendUiAssets.LoadPlaceholderFillSprite();
            int environment = LayerMask.NameToLayer(RoomMovementClass.EnvironmentLayerName);
            foreach (RoomLayoutSymbol symbol in RoomLayoutFormat.Symbols.Values)
            {
                GameObject subject = null;
                Vector3 position = NextPosition();
                switch (symbol.Kind)
                {
                    case RoomLayoutCellKind.Rock:
                        subject = Object.Instantiate(obstaclePrefab, position, Quaternion.identity);
                        break;
                    case RoomLayoutCellKind.FixedObstacle:
                    {
                        subject = Object.Instantiate(obstaclePrefab, position, Quaternion.identity);
                        DestructibleObstacle obstacle = subject.GetComponent<DestructibleObstacle>();
                        obstacle.Configure("preview-obstacle", DestructibleObstacle.DefaultRequiredHits, null,
                            subject.GetComponentInChildren<SpriteRenderer>(true));
                        obstacle.ConfigureFixedVariant(RoomLayoutImporter.LoadVariant(symbol.VariantId));
                        break;
                    }
                    case RoomLayoutCellKind.Tree:
                        subject = new GameObject("Preview tree");
                        Week23Obstacle6Setup.ConfigureTree(subject, "preview-tree", position, fillSprite, environment);
                        break;
                    case RoomLayoutCellKind.Pit:
                        subject = Object.Instantiate(pitPrefab, position, Quaternion.identity);
                        Week22Terrain0Setup.ApplySize(subject, Vector2.one);
                        subject.GetComponent<RoomPit>().Configure("preview-pit");
                        break;
                    case RoomLayoutCellKind.Chest:
                    {
                        subject = Object.Instantiate(chests.ChestPrefab.gameObject, position, Quaternion.identity);
                        subject.GetComponent<TreasureChest>().Configure("chest-preview", symbol.ChestKind);
                        break;
                    }
                    case RoomLayoutCellKind.FloorTrap:
                    case RoomLayoutCellKind.ObstacleTrap:
                        subject = Object.Instantiate(Load<GameObject>(Week25Trap0Setup.PrefabPath(symbol.TrapKind)),
                            position, Quaternion.identity);
                        subject.GetComponent<RoomTrap>().ConfigurePlacement("trap-preview", symbol.SecondPhase);
                        break;
                }

                if (subject != null)
                    Subjects.Add(new Subject { Group = "symbols", Key = symbol.Symbol.ToString(), Root = subject });
            }

            // Neighbouring pit cells merge in the game, so the editor stitches each pit cell from the part of a 1x1,
            // 3x1, 1x3 or 3x3 pit that has the same neighbours.
            foreach (Vector2Int size in new[] { new Vector2Int(1, 1), new Vector2Int(3, 1), new Vector2Int(1, 3),
                         new Vector2Int(3, 3) })
            {
                GameObject pit = Object.Instantiate(pitPrefab, NextPosition(), Quaternion.identity);
                Week22Terrain0Setup.ApplySize(pit, size);
                pit.GetComponent<RoomPit>().Configure($"preview-pit-{size.x}x{size.y}");
                Subjects.Add(new Subject { Group = "pits", Key = $"{size.x}x{size.y}", Root = pit });
            }

            // Spike-Timing: the 주기 가시 warning, frozen there (phase B one step late sits in the warning window).
            {
                GameObject warning = Object.Instantiate(Load<GameObject>(
                    Week25Trap0Setup.PrefabPath(RoomTrapKind.PeriodicSpikes)), NextPosition(), Quaternion.identity);
                RoomTrap trap = warning.GetComponent<RoomTrap>();
                trap.ConfigurePlacement("trap-preview-warning", true);
                trap.ConfigureTiming(1);
                Subjects.Add(new Subject { Group = "spikes", Key = "warning", Root = warning });
            }

            EncounterEnemyRoster roster = Load<EncounterEnemyRoster>(Week14Encounter2Setup.RosterPath);
            foreach (KeyValuePair<string, EncounterEnemyRole> enemy in RoomLayoutFormat.EnemyIds)
            {
                if (!roster.TryResolve(enemy.Value, out GameObject prefab, out string error))
                    throw new InvalidOperationException(error);
                GameObject subject = Object.Instantiate(prefab, NextPosition(), Quaternion.identity);
                Subjects.Add(new Subject { Group = "enemies", Key = enemy.Key, Root = subject });
            }

            // Frozen: enemies keep their spawn pose and no trap cycles while the frames settle.
            Time.timeScale = 0f;
        }

        private static int Capture()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutputFolder));
            Directory.CreateDirectory(folder);
            HashSet<string> writtenFiles = new(StringComparer.OrdinalIgnoreCase);

            GameObject cameraObject = new("Preview Camera");
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            // Transparent for sprites; JPEG rooms show it as the editor's dark backdrop.
            camera.backgroundColor = new Color(23f / 255f, 29f / 255f, 25f / 255f, 0f);
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 200f;
            camera.enabled = false;

            StringBuilder manifest = new();
            manifest.Append("{\n  \"roomPpu\": ").Append(RoomPixelsPerUnit).Append(",\n  \"spritePpu\": ")
                .Append(SpritePixelsPerUnit);
            int written = 0;
            foreach (IGrouping<string, Subject> group in Subjects.GroupBy(subject => subject.Group))
            {
                manifest.Append(",\n  \"").Append(group.Key).Append("\": {");
                bool first = true;
                int ppu = group.Key == "rooms" ? RoomPixelsPerUnit : SpritePixelsPerUnit;
                foreach (Subject subject in group)
                {
                    if (subject.Root == null || !TryBounds(subject.Root, ppu, out Bounds bounds)) continue;
                    // Rooms are opaque, so JPEG keeps the repository small; sprites need PNG transparency.
                    string file = $"{group.Key}-{FileKey(subject.Key)}{(group.Key == "rooms" ? ".jpg" : ".png")}";
                    Render(camera, bounds, ppu, Path.Combine(folder, file));
                    writtenFiles.Add(file);
                    Vector3 pivot = subject.Root.transform.position;
                    manifest.Append(first ? "\n" : ",\n").Append("    \"").Append(Escape(subject.Key))
                        .Append("\": {\"file\": \"").Append(file).Append("\", \"min\": [")
                        .Append(Number(bounds.min.x - pivot.x)).Append(", ").Append(Number(bounds.min.y - pivot.y))
                        .Append("], \"max\": [").Append(Number(bounds.max.x - pivot.x)).Append(", ")
                        .Append(Number(bounds.max.y - pivot.y)).Append("]}");
                    first = false;
                    written++;
                }

                manifest.Append("\n  }");
            }

            manifest.Append("\n}\n");
            File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest.ToString(), new UTF8Encoding(false));
            foreach (string stale in Directory.GetFiles(folder)
                         .Where(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                        path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                         .Where(path => !writtenFiles.Contains(Path.GetFileName(path))))
                Retry(() => File.Delete(stale));
            Object.Destroy(cameraObject);
            return written;
        }

        // Visible sprites only: hidden bars, empty renderers and world UI stay out of the window.
        private static bool TryBounds(GameObject root, int ppu, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                if (renderer is SpriteRenderer sprite && (sprite.sprite == null || sprite.color.a <= 0.01f)) continue;
                if (renderer is not SpriteRenderer && renderer is not MeshRenderer) continue;
                if (renderer.bounds.size.x > 60f || renderer.bounds.size.y > 60f) continue;
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
            }

            if (!found) return false;
            // Whole pixels, so the editor scales without a seam.
            Vector3 min = new(Mathf.Floor(bounds.min.x * ppu) / ppu,
                Mathf.Floor(bounds.min.y * ppu) / ppu, 0f);
            Vector3 max = new(Mathf.Ceil(bounds.max.x * ppu) / ppu,
                Mathf.Ceil(bounds.max.y * ppu) / ppu, 0f);
            bounds.SetMinMax(min, max);
            return true;
        }

        private static void Render(Camera camera, Bounds bounds, int ppu, string path)
        {
            int width = Mathf.Max(1, Mathf.RoundToInt(bounds.size.x * ppu));
            int height = Mathf.Max(1, Mathf.RoundToInt(bounds.size.y * ppu));
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, -100f);
                camera.orthographicSize = bounds.size.y * 0.5f;
                camera.aspect = bounds.size.x / bounds.size.y;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                Texture2D texture = new(width, height, TextureFormat.RGBA32, false);
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                byte[] bytes = path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                    ? texture.EncodeToJPG(86)
                    : texture.EncodeToPNG();
                Retry(() => File.WriteAllBytes(path, bytes));
                Object.Destroy(texture);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private static void Finish(int code, string message)
        {
            bool quit = SessionState.GetBool(Quit, false);
            SessionState.EraseBool(Pending);
            Subjects.Clear();
            placedFrame = -1;
            Time.timeScale = 1f;
            if (code == 0) Debug.Log(message);
            else Debug.LogError(message);
            EditorApplication.isPlaying = false;
            if (quit) EditorApplication.delayCall += () => EditorApplication.Exit(code);
        }

        // A virus scanner may hold a fresh PNG for a moment.
        private static void Retry(Action action)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    action();
                    return;
                }
                catch (IOException) when (attempt < 10)
                {
                    System.Threading.Thread.Sleep(200);
                }
            }
        }

        private static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ??
            throw new InvalidOperationException($"Room editor preview art needs {path}.");

        private static string FileKey(string key) => key.Length == 1 && !char.IsLetterOrDigit(key[0])
            ? $"u{(int)key[0]:x4}"
            : char.IsUpper(key[0]) ? $"upper-{key.ToLowerInvariant()}" : key;

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}
