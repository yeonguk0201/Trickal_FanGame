using System;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Entry-Hold (user decision, 2026-11-26): after walking through a door (not into a boss room) the player's movement
    // stops for 0.2 s while attacks and skills stay free; the enemies of the wave met on walking in neither move nor
    // attack for 0.8 s (EnemyBehaviorContext.TryAcquireOrAlert); floor traps only stay out of the door passage.
    // Play timing is the user's check (values tuned after Play).
    public static class EntryHoldVerification
    {
        [MenuItem("Trickal Fan Game/Tools/Verify Entry Hold")]
        public static void Verify()
        {
            Assert(RoomGraphController.DefaultEntryMovementHold == 0.2f &&
                   EnemyBehaviorContext.EntryActionDelaySeconds == 0.8f,
                "Entry hold is 0.2 s for the player and 0.8 s for the entry wave.");
            Week18Obstacle2Setup.OpenGameScene();
            RoomGraphController graph = Object.FindFirstObjectByType<RoomGraphController>();
            Assert(graph != null && Mathf.Approximately(graph.EntryMovementHold, RoomGraphController.DefaultEntryMovementHold),
                $"The Game Scene graph must hold movement {RoomGraphController.DefaultEntryMovementHold} s.");

            VerifyPlayerHold();
            VerifyEnemyHold();
            Debug.Log("Entry hold verification passed: a door holds only the player's movement for 0.2 s, the entry " +
                      "wave's enemies skip target acquisition for 0.8 s, later spawns are not held, and floor traps " +
                      "only avoid the door passage (Week25Trap1). Play feel pending.");
        }

        private static void VerifyPlayerHold()
        {
            PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
            Assert(player != null, "The Game Scene must hold the player.");
            Assert(!player.IsMovementHeld, "The player must start free.");
            player.HoldMovement(RoomGraphController.DefaultEntryMovementHold);
            Assert(player.IsMovementHeld, "A door must hold the player's movement.");
            PlayerActionState state = player.GetComponent<PlayerActionState>();
            Assert(state == null || (state.CanBasicAttack && state.CanUseLowerGradeSkill && state.CanStartUltimate),
                "The entry hold must leave attacks and skills free.");
            player.HoldMovement(0f);
            Assert(player.IsMovementHeld, "A shorter hold must not cut a running one short.");
        }

        private static void VerifyEnemyHold()
        {
            EncounterEnemyRoster roster = AssetDatabase.LoadAssetAtPath<EncounterEnemyRoster>(
                Week14Encounter2Setup.RosterPath);
            Assert(roster != null, "Entry hold needs the enemy roster.");
            Assert(roster.TryResolve(EncounterEnemyRole.Ranged, out GameObject prefab, out _),
                "Entry hold needs the ranged enemy.");
            GameObject enemy = Object.Instantiate(prefab, new Vector3(9000f, 9000f, 0f), Quaternion.identity);
            try
            {
                EnemyBehaviorContext behavior = enemy.GetComponent<EnemyBehaviorContext>();
                Assert(behavior != null, "Enemies act through EnemyBehaviorContext.");
                behavior.Initialize();
                PlayerMovement player = Object.FindFirstObjectByType<PlayerMovement>();
                behavior.BeginCombat(player.transform);
                Assert(!behavior.IsEntryHeld && behavior.TryAcquireOrAlert(999f),
                    "An enemy without the entry hold acquires the player at once (later waves).");
                behavior.BeginEntryHold(Time.time);
                Assert(behavior.IsEntryHeld && !behavior.TryAcquireOrAlert(999f),
                    "The entry wave must not acquire (move or attack) during its hold.");
                behavior.BeginEntryHold(Time.time - EnemyBehaviorContext.EntryActionDelaySeconds - 0.01f);
                Assert(!behavior.IsEntryHeld && behavior.TryAcquireOrAlert(999f),
                    "The entry wave must act once its hold ends.");
            }
            finally
            {
                Object.DestroyImmediate(enemy);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
