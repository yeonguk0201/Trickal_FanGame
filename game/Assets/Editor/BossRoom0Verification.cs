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

        [MenuItem("Trickal Fan Game/Verification/Verify Boss-Room-0 Exclusive Boss Rooms")]
        public static void Verify()
        {
            RoomTemplateDefinition floor2 = ValidateBossTemplate(Week14Room6Setup.BossFloor2TemplatePath, 2,
                Week14Room3Setup.WideSize, Week14Room3Setup.WidePrefabPath);
            RoomTemplateDefinition floor3 = ValidateBossTemplate(Week14Room6Setup.BossFloor3TemplatePath, 3,
                Week14Room6Setup.LargeSize, Week14Room6Setup.BossFloor3PrefabPath);

            Week18Obstacle2Setup.OpenGameScene();
            FloorGenerator generator = GameObject.Find(Week8RandomRoomSetup.GeneratorObjectName)
                ?.GetComponent<FloorGenerator>();
            Require(generator != null, "The Game Scene has no floor generator.");
            Require(generator.RoomTemplates.Contains(floor2) && generator.RoomTemplates.Contains(floor3),
                "The generator's template catalog lacks one or both exclusive boss rooms.");
            foreach (RoomTemplateDefinition template in generator.RoomTemplates)
                Require(template == floor2 || template == floor3 || !template.IsExclusiveBossRoom,
                    $"Only the floor 2 and 3 boss rooms are exclusive; {template.TemplateId} is too.");

            for (int seed = 1; seed <= SeedCount; seed++)
            {
                Require(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out string error),
                    $"Seed {seed} failed to generate: {error}");
                foreach (GeneratedFloor floor in graph.Floors.Where(floor => floor.FloorNumber is 2 or 3))
                {
                    GeneratedRoomNode boss = floor.Nodes.First(node => node.RoomId == floor.BossRoomId);
                    Require(boss.Template == (floor.FloorNumber == 2 ? floor2 : floor3),
                        $"Seed {seed} floor {floor.FloorNumber} placed the boss in {boss.TemplateId}.");
                }
                Require(graph.Floors.Any(floor => floor.FloorNumber == 2) &&
                        graph.Floors.Any(floor => floor.FloorNumber == 3), $"Seed {seed} is missing floor 2 or 3.");

                if (seed > 5) continue;
                Require(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph repeat, out error), error);
                Require(graph.Nodes.Select(node => (node.RoomId, node.TemplateId))
                        .SequenceEqual(repeat.Nodes.Select(node => (node.RoomId, node.TemplateId))),
                    $"Seed {seed} must give the same rooms every time.");
            }

            Debug.Log($"Boss-Room-0 verification passed: floor 2 uses Wide and floor 3 uses Large on all {SeedCount} seeds.");
        }

        private static RoomTemplateDefinition ValidateBossTemplate(string path, int floor, Vector2 size, string prefabPath)
        {
            var template = AssetDatabase.LoadAssetAtPath<RoomTemplateDefinition>(path);
            Require(template != null && template.IsExclusiveBossRoom, $"Floor {floor} needs an exclusive boss room.");
            Require(template.Profile != null && template.Profile.InteriorSize == size,
                $"The floor {floor} boss room must have interior size {size}.");
            Require(template.RoomPrefabAsset != null && AssetDatabase.GetAssetPath(template.RoomPrefabAsset) == prefabPath,
                $"The floor {floor} boss room must use {prefabPath}.");
            Require(template.AllowedRoomTypes.Count == 1 && template.AllowedRoomTypes[0] == RoomType.Boss &&
                    template.MinimumFloor == floor && template.MaximumFloor == floor,
                $"The floor {floor} template must be restricted to its own boss room.");
            return template;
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
