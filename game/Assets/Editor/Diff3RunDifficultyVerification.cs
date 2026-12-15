using System;
using System.IO;
using System.Reflection;
using System.Text;
using TrickalFanGame.Network;
using TrickalFanGame.Run;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Diff-3 (docs/plans/active/42-beta-feedback-patch-plan.md §2.4): the Run save request carries the difficulty ID
    // the Run was played on. Clear and death requests both send it, a pending request saved before Diff-3 is sent as
    // difficulty-normal (the Backend keeps the pre-difficulty fingerprint for normal), and the Unity difficulty
    // assets, Network IDs and Backend contract name the same three IDs.
    public static class Diff3RunDifficultyVerification
    {
        public static void VerifyBatch() => Verify();

        [MenuItem("Trickal Fan Game/Menu/Verify Diff-3 Run Difficulty")]
        public static void Verify()
        {
            ValidateIds();
            ValidateSerialization();
            ValidateRunDifficulty();
            ValidateBackendContract();
            Debug.Log("Diff-3 verification passed: Run requests carry the difficulty ID, older pending requests " +
                      "are sent as difficulty-normal, and Unity and the Backend share the same three IDs.");
        }

        private static void ValidateIds()
        {
            string[] expected = { RunDifficultyIds.Butter, RunDifficultyIds.Normal, RunDifficultyIds.Kanna };
            for (int i = 0; i < expected.Length; i++)
            {
                DifficultyDefinition definition = RunDifficulty.Get(i);
                Assert(definition != null && definition.id == expected[i],
                    $"Difficulty asset {i} must have id {expected[i]}, got {(definition != null ? definition.id : "none")}.");
            }
            Assert(RunDifficulty.Get(RunDifficulty.Normal).id == RunDifficultyIds.Normal,
                "RunDifficulty.Normal must point at difficulty-normal.");
        }

        private static void ValidateSerialization()
        {
            MethodInfo serialize = typeof(ApiClient).GetMethod("SerializeRunRequest",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert(serialize != null, "ApiClient.SerializeRunRequest was not found.");

            CreateRunRequest request = new()
            {
                clientRunId = "00000000-0000-4000-8000-0000000000d3",
                userId = "00000000-0000-4000-8000-000000000001",
                characterId = "erpin",
                isCleared = true,
                items = Array.Empty<RunItemDto>(),
                difficulty = RunDifficultyIds.Kanna
            };
            string clear = (string)serialize.Invoke(null, new object[] { request });
            request.isCleared = false;
            request.deathReason = "ENEMY";
            request.difficulty = RunDifficultyIds.Butter;
            string death = (string)serialize.Invoke(null, new object[] { request });
            Assert(clear.Contains("\"difficulty\":\"difficulty-kanna\"") && !clear.Contains("deathReason") &&
                   death.Contains("\"difficulty\":\"difficulty-butter\""),
                "Clear and death save requests must both carry the Run's difficulty.");

            CreateRunRequest legacy = JsonUtility.FromJson<CreateRunRequest>(
                "{\"clientRunId\":\"a\",\"userId\":\"b\",\"characterId\":\"erpin\",\"isCleared\":false," +
                "\"deathReason\":\"ENEMY\"}");
            string legacyJson = (string)serialize.Invoke(null, new object[] { legacy });
            Assert(legacyJson.Contains("\"difficulty\":\"difficulty-normal\"") && string.IsNullOrEmpty(legacy.difficulty),
                "A pending request saved before Diff-3 must be sent as difficulty-normal without changing the stored copy.");
        }

        // RunSession records the difficulty it holds when the Run ends.
        private static void ValidateRunDifficulty()
        {
            GameObject session = new("Diff3 Session");
            try
            {
                RunSession runSession = session.AddComponent<RunSession>();
                MethodInfo read = typeof(RunSession).GetMethod("RunDifficultyId",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                MethodInfo set = typeof(RunSession).GetMethod("SetDifficulty",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert(read != null && set != null, "RunSession.RunDifficultyId or SetDifficulty was not found.");
                Assert((string)read.Invoke(runSession, null) == RunDifficultyIds.Normal,
                    "A RunSession without a difficulty must record difficulty-normal.");
                set.Invoke(runSession, new object[] { RunDifficulty.Get(0) });
                Assert((string)read.Invoke(runSession, null) == RunDifficultyIds.Butter,
                    "A butter Run must record difficulty-butter.");
            }
            finally
            {
                Object.DestroyImmediate(session);
            }
        }

        private static void ValidateBackendContract()
        {
            string backend = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "backend"));
            string ids = File.ReadAllText(Path.Combine(backend, "src", "contracts", "run-difficulty.ts"), Encoding.UTF8);
            string dto = File.ReadAllText(Path.Combine(backend, "src", "modules", "runs", "dto", "create-run.dto.ts"),
                Encoding.UTF8);
            string contract = File.ReadAllText(Path.Combine(backend, "src", "contracts", "meta-progression.ts"),
                Encoding.UTF8);
            string schema = File.ReadAllText(Path.Combine(backend, "prisma", "schema.prisma"), Encoding.UTF8);
            foreach (string id in new[] { RunDifficultyIds.Butter, RunDifficultyIds.Normal, RunDifficultyIds.Kanna })
                Assert(ids.Contains($"'{id}'"), $"The Backend RUN_DIFFICULTY_IDS must list {id}.");
            Assert(ids.Contains("DEFAULT_RUN_DIFFICULTY: RunDifficultyId = 'difficulty-normal'"),
                "The Backend default difficulty must be difficulty-normal.");
            Assert(dto.Contains("difficulty?: RunDifficultyId | null;"),
                "The Backend CreateRunDto must accept an optional difficulty.");
            Assert(contract.Contains("'difficulty',") && contract.Contains("difficulty === DEFAULT_RUN_DIFFICULTY"),
                "The Backend fingerprint must list difficulty and keep the pre-difficulty hash for normal.");
            Assert(schema.Contains("difficulty         String   @default(\"difficulty-normal\")"),
                "The Prisma Run model must store difficulty with default difficulty-normal.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException($"Diff-3 verification failed: {message}");
            }
        }
    }
}
