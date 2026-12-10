using System;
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
    // Layout-Empty (user decision, 2026-11-28): "waves: none" makes a room Layout without enemies that now and then
    // takes an ordinary combat room's place. It marks no SpawnPoint and takes no wave, roles, exclude or spawns line;
    // it rolls no Encounter, starts cleared like the start room (no clear reward) and still places its Layout chests.
    // Uses a temporary room file in the Layout folder and removes it again.
    public static class RoomLayoutEmptyRoomVerification
    {
        private const string TemporaryId = "basic-verification-empty";
        private const int SeedCount = 12;

        private static readonly string[] EmptyGrid =
        {
            ".............",
            "..c.......#..",
            ".............",
            ".............",
            ".............",
            "..#.......o..",
            ".............",
        };

        [MenuItem("Trickal Fan Game/Tools/Verify Room Layout Empty Rooms")]
        public static void Verify()
        {
            ValidateFormat();
            ValidateImportAndGeneration();
            Debug.Log("Room Layout empty room verification passed: 'waves: none' parses without SpawnPoints, rejects " +
                      "SpawnPoints and enemy lines, imports with no SpawnPoint, rolls no Encounter or difficulty in " +
                      "generation while the other combat rooms keep theirs, and builds a cleared room with its " +
                      "Layout chest and no enemy.");
        }

        private static void ValidateFormat()
        {
            string name = TemporaryId + RoomLayoutFormat.FileSuffix;
            Assert(RoomLayoutFormat.TryParse(Text(EmptyGrid), name, out RoomLayoutDocument document, out string error),
                $"An empty room must parse. {error}");
            Assert(document.IsCombatFree && document.SpawnPoints.Length == 0 && document.Waves.Length == 0 &&
                   document.SpawnRoles.Count == 0 && document.ExcludedEnemies.Length == 0 && !document.AutoSpawns,
                "An empty room must keep no SpawnPoint, wave, role or excluded enemy.");
            Assert(RoomLayoutImporter.TryValidateGeometry(document, out error),
                $"An empty room with obstacles, a pit and a chest must pass the geometry checks. {error}");

            string[] withSpawn = (string[])EmptyGrid.Clone();
            withSpawn[3] = "......1......";
            Reject(Text(withSpawn), name, "SpawnPoint", "An empty room must reject a SpawnPoint.");
            withSpawn[3] = "......s......";
            Reject(Text(withSpawn), name, "SpawnPoint", "An empty room must reject an extra SpawnPoint.");
            Reject(Text(EmptyGrid, "waves: auto\n", false), name, "must be 'none'",
                "'waves' must accept only 'none'.");
            foreach (string line in new[] { "wave1: chaser\n", "roles: 1=melee\n", "exclude: leaper\n", "spawns: auto\n" })
                Reject(Text(EmptyGrid, line), name, "cannot have", $"An empty room must reject '{line.Trim()}'.");

            // A room with enemies still needs a SpawnPoint (Layout-Fixed, 2026-11-28: '1' is enough).
            Assert(!RoomLayoutFormat.TryParse(Text(EmptyGrid, string.Empty, false), name, out _, out error) &&
                   error.Contains("needs SpawnPoint '1'", StringComparison.Ordinal),
                $"A room with enemies and no SpawnPoint must still be rejected. {error}");
        }

        private static void ValidateImportAndGeneration()
        {
            string filePath = Path.Combine(RoomLayoutImporter.LayoutFolderPath, TemporaryId + RoomLayoutFormat.FileSuffix);
            Assert(!File.Exists(filePath), $"Remove the leftover verification room file {filePath}.");
            Assert(string.IsNullOrEmpty(RoomTemplateSelector.DevelopmentForcedTemplateId),
                "A forced template was left set before verification.");
            try
            {
                File.WriteAllText(filePath, Text(EmptyGrid), new UTF8Encoding(false));
                RoomLayoutImporter.Report report = RoomLayoutImporter.Run(RoomLayoutImporter.LayoutFolderPath, true);
                Assert(report.Rejected.Count == 0 && report.Imported.Any(room => room.Id == TemporaryId && room.CombatFree),
                    $"The empty room must import.\n{report.Format()}");

                RoomGraphAssembler assembler = Object.FindFirstObjectByType<RoomGraphAssembler>();
                Assert(assembler != null && assembler.Generator != null && assembler.ChestContentTable != null,
                    "Empty room verification needs the Game Scene assembler, its generator and chest content table.");
                FloorGenerator generator = assembler.Generator;
                RoomTemplateDefinition template = generator.RoomTemplates.Single(candidate =>
                    candidate != null && candidate.TemplateId == TemporaryId);
                Assert(template.IsCombatFree && template.SpawnPoints.Count == 0 &&
                       template.RoomPrefabAsset.GetComponent<RoomPrefab>().Controller.SpawnPoints.Count == 0 &&
                       template.AuthoredChests.Count == 1 && template.TryValidate(out string error),
                    "The imported empty room must keep no SpawnPoint and its one Layout chest.");

                // Ordinary generation still works with the empty room in the catalog.
                for (int seed = 1; seed <= SeedCount; seed++)
                {
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out error),
                        $"Seed {seed} failed with the empty room in the catalog. {error}");
                    AssertRooms(graph, seed, false);
                }

                RoomTemplateSelector.DevelopmentForcedTemplateId = TemporaryId;
                int forcedSeed = 0;
                for (int seed = 1; seed <= SeedCount; seed++)
                {
                    Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out error),
                        $"Seed {seed} failed with the empty room forced. {error}");
                    AssertRooms(graph, seed, true);
                    if (forcedSeed == 0 && graph.FindFloor(1).Nodes.Any(node => node.TemplateId == TemporaryId))
                        forcedSeed = seed;
                }

                Assert(forcedSeed > 0, "No seed placed the forced empty room on floor 1.");
                ValidateRuntime(assembler, forcedSeed);
            }
            finally
            {
                RoomTemplateSelector.DevelopmentForcedTemplateId = null;
                if (File.Exists(filePath)) File.Delete(filePath);
                // The runtime check built a floor into the open Game Scene, and the import below saves the active
                // scene. Reopen it first so the built rooms and the fitted camera size never reach SampleScene.
                EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
                RoomLayoutImporter.Report removed = RoomLayoutImporter.Run(RoomLayoutImporter.LayoutFolderPath, true);
                Assert(removed.Rejected.Count == 0 && removed.Imported.All(room => room.Id != TemporaryId),
                    $"Removing the empty room file must unregister it.\n{removed.Format()}");
            }
        }

        private static void AssertRooms(GeneratedFloorGraph graph, int seed, bool forced)
        {
            int empty = 0;
            foreach (GeneratedRoomNode node in graph.Nodes)
            {
                // An authored 'waves: none' room (basic-collectibles) is empty by its own file, like the temporary one.
                bool authoredEmpty = node.Template != null && node.Template.IsCombatFree &&
                                     RoomLayoutImporter.IsImportedTemplate(node.Template);
                if (node.TemplateId == TemporaryId || authoredEmpty)
                {
                    if (node.TemplateId == TemporaryId) empty++;
                    Assert(node.Role == GeneratedRoomRole.Intermediate && node.IsCombatFree && !node.IsCombatRoom &&
                           node.Encounter == null && node.ResolvedEncounterWaves.Count == 0 && !node.HasDifficulty,
                        $"Seed {seed} empty room {node.RoomId} rolled an Encounter or difficulty.");
                    continue;
                }

                Assert(!node.IsCombatFree, $"Seed {seed} room {node.RoomId} is empty without the empty Layout.");
                if (node.IsCombatRoom)
                    Assert((node.Encounter != null || node.Template.HasOnlyFixedWaves) && node.ResolvedEncounterWaves.Count > 0,
                        $"Seed {seed} combat room {node.RoomId} lost its Encounter next to an empty room.");
            }

            Assert(!forced || empty > 0, $"Seed {seed} never used the forced empty room.");
        }

        private static void ValidateRuntime(RoomGraphAssembler assembler, int seed)
        {
            RunProgress progress = assembler.Progress;
            Assert(progress != null, "Empty room verification needs the Game Scene Run progress.");
            try
            {
                progress.ResetProgress();
                Assert(assembler.TryApplyGeneratedGraphForVerification(seed, out string error), error);
                GeneratedRoomNode node = assembler.GeneratedGraph.FindFloor(1).Nodes
                    .First(candidate => candidate.TemplateId == TemporaryId);
                RoomPrefab instance = assembler.CurrentFloorRoot.GetComponentsInChildren<RoomPrefab>(true)
                    .Single(room => room.Node.RoomId == node.RoomId);
                RoomRunState state = progress.GetRoomState(node.RoomId);
                Assert(state != null && state.IsCleared && instance.Controller.State == RoomState.Cleared &&
                       instance.Controller.SpawnPoints.Count == 0 && instance.Controller.WaveCount == 0,
                    $"Empty room {node.RoomId} must start cleared with no SpawnPoint or wave.");
                Assert(state.GetChest(node.Template.AuthoredChests[0].ChestId) != null &&
                       instance.GetComponentsInChildren<TreasureChest>(true).Length == 1,
                    $"Empty room {node.RoomId} must place its Layout chest.");
            }
            finally
            {
                progress.ResetProgress();
            }
        }

        // A basic room file; empty adds "waves: none" and extraHeader adds header lines before the grid.
        private static string Text(string[] grid, string extraHeader = "", bool empty = true) =>
            $"id: {TemporaryId}\nprofile: basic\nnote: verification empty room\n" +
            (empty ? $"{RoomLayoutFormat.WavesKey}: {RoomLayoutFormat.NoWavesValue}\n" : string.Empty) +
            extraHeader + RoomLayoutFormat.GridMarker + "\n" + string.Join("\n", grid) + "\n";

        private static void Reject(string text, string name, string reason, string message)
        {
            Assert(!RoomLayoutFormat.TryParse(text, name, out _, out string error) &&
                   error.Contains(reason, StringComparison.Ordinal), $"{message} {error}");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
