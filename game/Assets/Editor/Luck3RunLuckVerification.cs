using System;
using System.IO;
using System.Reflection;
using System.Text;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using TrickalFanGame.Network;
using TrickalFanGame.Run;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Luck-3 (docs/plans/active/34-luck-plan.md L12): the Run save request carries the player's luck when the Run ended. Clear and
    // death requests both send it, a pending request saved before Luck-3 reads as luck 0 (the Backend keeps the
    // pre-Luck fingerprint for 0), and the Backend DTO and fingerprint name the same field.
    public static class Luck3RunLuckVerification
    {
        public static void VerifyBatch() => Verify();

        // The Run request shape is shared with the Elif save path; its verifier pins elif next to luck.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            Week27Elif2Verification.Verify();
            Debug.Log("Luck-3 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Item/Verify Luck-3 Run Luck")]
        public static void Verify()
        {
            ValidateSerialization();
            ValidateRunEndLuck();
            ValidateBackendContract();
            Debug.Log("Luck-3 verification passed: clear and death Run requests carry the ending luck, older " +
                      "pending requests read as luck 0, and the Backend DTO and fingerprint name the same field.");
        }

        private static void ValidateSerialization()
        {
            CreateRunRequest request = new()
            {
                clientRunId = "00000000-0000-4000-8000-0000000000e3",
                userId = "00000000-0000-4000-8000-000000000001",
                characterId = "erpin",
                isCleared = true,
                items = Array.Empty<RunItemDto>(),
                luck = -2
            };
            MethodInfo serialize = typeof(ApiClient).GetMethod("SerializeRunRequest",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert(serialize != null, "ApiClient.SerializeRunRequest was not found.");
            string clear = (string)serialize.Invoke(null, new object[] { request });
            request.isCleared = false;
            request.deathReason = "ENEMY";
            request.luck = 3;
            string death = (string)serialize.Invoke(null, new object[] { request });
            Assert(clear.Contains("\"luck\":-2") && !clear.Contains("deathReason") && death.Contains("\"luck\":3"),
                "Clear and death save requests must both carry the Run's luck.");

            CreateRunRequest legacy = JsonUtility.FromJson<CreateRunRequest>(
                "{\"clientRunId\":\"a\",\"userId\":\"b\",\"characterId\":\"erpin\"}");
            Assert(legacy.luck == 0 && JsonUtility.ToJson(legacy).Contains("\"luck\":0"),
                "A pending request saved before Luck-3 must resend luck 0, the Backend's pre-Luck fingerprint.");
        }

        // RunSession reads the luck from its own player, the same PlayerLuck total the rolls use.
        private static void ValidateRunEndLuck()
        {
            GameObject player = new("Luck3 Player");
            GameObject session = new("Luck3 Session");
            try
            {
                Health health = player.AddComponent<Health>();
                PlayerLuck luck = player.AddComponent<PlayerLuck>();
                luck.AddArtifactLuck(2);
                luck.AddArtifactLuck(-5);
                RunSession runSession = session.AddComponent<RunSession>();
                FieldInfo healthField = typeof(RunSession).GetField("playerHealth",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                MethodInfo endLuck = typeof(RunSession).GetMethod("RunEndLuck",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert(healthField != null && endLuck != null, "RunSession.playerHealth or RunEndLuck was not found.");
                healthField.SetValue(runSession, health);
                int value = (int)endLuck.Invoke(runSession, null);
                Assert(value == luck.Total && value == -3,
                    $"The Run must record its player's total luck (-3), got {value}.");
            }
            finally
            {
                Object.DestroyImmediate(session);
                Object.DestroyImmediate(player);
            }
        }

        private static void ValidateBackendContract()
        {
            string backend = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "backend"));
            string dto = File.ReadAllText(Path.Combine(backend, "src", "modules", "runs", "dto", "create-run.dto.ts"),
                Encoding.UTF8);
            string contract = File.ReadAllText(Path.Combine(backend, "src", "contracts", "meta-progression.ts"),
                Encoding.UTF8);
            string schema = File.ReadAllText(Path.Combine(backend, "prisma", "schema.prisma"), Encoding.UTF8);
            Assert(dto.Contains("luck?: number | null;"), "The Backend CreateRunDto must accept an optional luck.");
            Assert(contract.Contains("'luck',") && contract.Contains("luck === 0 ? canonical"),
                "The Backend fingerprint must list luck and keep the pre-Luck hash for luck 0.");
            Assert(schema.Contains("luck               Int      @default(0)"),
                "The Prisma Run model must store luck with default 0.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException($"Luck-3 verification failed: {message}");
            }
        }
    }
}
