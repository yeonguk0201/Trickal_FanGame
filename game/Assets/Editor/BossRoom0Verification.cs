using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    public static class BossRoom0Verification
    {
        private const int SeedCount = 300;

        [MenuItem("Trickal Fan Game/Verification/Verify Boss-Room-0 Large Crayon Boss Room")]
        public static void Verify()
        {
            var large = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(Week14Room6Setup.BossFloor3TemplatePath);
            Require(large != null && large.IsExclusiveBossRoom, "boss-floor-3-large must be an exclusive boss room.");
            Require(large.Profile != null && large.Profile.InteriorSize == new Vector2(24f, 13.5f),
                "The floor 3 boss room must be large (24 x 13.5).");
            Require(large.AllowedRoomTypes.Count == 1 && large.AllowedRoomTypes[0] == RoomType.Boss &&
                    large.MinimumFloor == 3 && large.MaximumFloor == 3,
                "boss-floor-3-large must stay a floor 3 boss room only.");

            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = GameObject.Find(Week8RandomRoomSetup.GeneratorObjectName)
                ?.GetComponent<FloorGenerator>();
            Require(generator != null, "The Game Scene has no floor generator.");
            Require(generator.RoomTemplates.Contains(large), "The generator's template catalog lacks boss-floor-3-large.");
            foreach (RoomTemplateDefinition template in generator.RoomTemplates)
                Require(template == large || !template.IsExclusiveBossRoom,
                    $"Only the floor 3 boss room is exclusive; {template.TemplateId} is too (floors 1-2 stay as they were).");

            int[] before = CountFloor3Large(generator, large, false);
            int[] after = CountFloor3Large(generator, large, true);
            Require(after[0] == SeedCount, $"Every seed must place the floor 3 boss in the large room; {after[0]}/{SeedCount} did.");

            for (int seed = 1; seed <= 5; seed++)
            {
                Require(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph first, out string error), error);
                Require(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph second, out error), error);
                string a = string.Join(",", first.Floors.SelectMany(f => f.Nodes).Select(n => n.RoomId + ":" + n.TemplateId));
                string b = string.Join(",", second.Floors.SelectMany(f => f.Nodes).Select(n => n.RoomId + ":" + n.TemplateId));
                Require(a == b, $"Seed {seed} must give the same rooms every time.");
            }

            Debug.Log($"Boss-Room-0 verification passed: the floor 3 boss room is large on {after[0]}/{SeedCount} seeds " +
                      $"(before: {before[0]}/{SeedCount}); floors 1-2 boss rooms unchanged in kind " +
                      $"(dedicated {after[1]}/{SeedCount * 2}, before {before[1]}/{SeedCount * 2}).");
        }

        // [floor 3 boss rooms on the large template, floor 1-2 boss rooms on their dedicated templates], over the
        // seeds, with the exclusive flag set as given. The asset is restored and never saved here.
        private static int[] CountFloor3Large(FloorGenerator generator, RoomTemplateDefinition large, bool exclusive)
        {
            bool was = large.IsExclusiveBossRoom;
            large.ConfigureExclusiveBossRoom(exclusive);
            try
            {
                int floor3 = 0, dedicated = 0;
                for (int seed = 1; seed <= SeedCount; seed++)
                {
                    Require(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out string error),
                        $"Seed {seed} failed to generate: {error}");
                    foreach (GeneratedFloor floor in graph.Floors)
                    {
                        GeneratedRoomNode boss = floor.Nodes.First(node => node.RoomId == floor.BossRoomId);
                        if (floor.FloorNumber == 3 && boss.Template == large) floor3++;
                        if (floor.FloorNumber < 3 && boss.TemplateId != null && boss.TemplateId.StartsWith("boss-floor-"))
                            dedicated++;
                    }
                }
                return new[] { floor3, dedicated };
            }
            finally { large.ConfigureExclusiveBossRoom(was); }
        }

        public static void SetupAndVerifyBatch()
        {
            BossRoom0Setup.Setup();
            Verify();
        }

        // The selector change touches every floor's room order, so the room Layout and floor checks run too.
        // Each check starts from the Game Scene as saved: some leave generated rooms behind, and a later step that saves
        // the open scene would otherwise write them into it.
        public static void VerifyWithRegressionsBatch()
        {
            (string Name, Action Run)[] checks =
            {
                ("BossRoom0", Verify),
                ("Week14Room1", Week14Room1Verification.Verify),
                ("Week14Room6", Week14Room6Verification.Verify),
                ("Week20Floor1", Week20Floor1Verification.Verify),
                ("Week20DevPanel", Week20DevPanelVerification.Verify),
                ("Week15Boss4", Week15Boss4Verification.Verify),
                ("RoomLayoutImporter", RoomLayoutImporterVerification.Verify),
                ("RoomLayoutEmptyRoom", RoomLayoutEmptyRoomVerification.Verify),
                ("Week19Encounter4", Week19Encounter4Verification.Verify),
                ("Week19Difficulty1", Week19Difficulty1Verification.Verify),
            };
            List<string> failures = new();
            foreach ((string name, Action run) in checks)
            {
                try
                {
                    EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath);
                    run();
                    Debug.Log($"[Boss-Room-0 regression] PASS {name}");
                }
                catch (Exception exception)
                {
                    Exception root = exception.GetBaseException();
                    failures.Add($"{name}: {root.GetType().Name}: {root.Message}");
                    Debug.LogError($"[Boss-Room-0 regression] FAIL {name}: {root}");
                }
            }
            // Leave the Game Scene as it was on disk.
            EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath);
            if (failures.Count > 0)
                throw new InvalidOperationException(
                    $"Boss-Room-0 regression failed ({failures.Count}/{checks.Length}):\n" + string.Join("\n", failures));
            Debug.Log("Boss-Room-0 regression verification passed.");
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Boss-Room-0 verification failed: " + message);
        }
    }
}
