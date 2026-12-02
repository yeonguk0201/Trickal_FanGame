using System;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Combat;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Charge-0 (doc 33 §3.1·§3.2): a 권능 instance held for the first time starts full (floor pickup, 3택1 card or shop
    // grant); a dropped instance comes back with its own gauge, so swapping back and forth never refills it. A combat
    // room clear adds its size profile's charge (large 2, the others 1), a boss room 2, other rooms nothing, and charge
    // past the gauge is lost.
    public static class Charge0PowerChargeVerification
    {
        public static void SetupAndVerifyBatch()
        {
            Charge0PowerChargeSetup.Setup();
            Charge0PowerChargeSetup.Setup();
            Verify();
        }

        [MenuItem("Trickal Fan Game/Power/Verify Charge-0 Room Clear Charge")]
        public static void Verify()
        {
            ValidateProfiles();
            ValidateFirstPickup();
            ValidateRoomClears();
            Debug.Log("Charge-0 verification passed: new 권능 instances start full, dropped ones keep their gauge and " +
                      "never refill by swapping, the large room charges 2, a boss 2, other combat rooms 1, non-combat " +
                      "rooms 0, and charge past the gauge is lost.");
        }

        private static void ValidateProfiles()
        {
            foreach (string profileId in Charge0PowerChargeSetup.SizeProfileIds)
            {
                RoomProfile profile = AssetDatabase.LoadAssetAtPath<RoomProfile>(
                    $"{Charge0PowerChargeSetup.ProfileFolder}/{profileId}.asset");
                Assert(profile != null && profile.ProfileId == profileId, $"Room profile {profileId} is missing.");
                int expected = Charge0PowerChargeSetup.ExpectedClearCharge(profileId);
                Assert(profile.PowerClearCharge == expected, $"Room profile {profileId} must charge {expected}.");
            }
        }

        private static void ValidateFirstPickup()
        {
            Rig rig = Rig.Create("First Pickup");
            try
            {
                PlayerPowerSlot slot = rig.Slot;
                ItemDefinition star = Load(Week27Power1Setup.PoppinStarId);
                ItemDefinition blanket = Load(Week27Power1Setup.SecurityBlanketId);
                ItemDefinition shield = Load(Week27Power1Setup.FreeloaderShieldId);

                Assert(slot.TryCollect(rig.Spawn(star, "charge0-star")) && slot.Charge == star.ActiveChargeRooms &&
                       slot.IsFullyCharged,
                    "A 권능 picked up for the first time must start with a full gauge.");
                slot.EmptyChargeForDevelopment();
                Assert(slot.AddCharge(1) == 1 && slot.Charge == 1, "The emptied gauge must charge again.");

                // Swapping back and forth keeps each instance's own gauge and never refills either one.
                Assert(slot.TryCollect(rig.Spawn(blanket, "charge0-blanket")) && slot.HeldDefinition == blanket &&
                       slot.Charge == blanket.ActiveChargeRooms,
                    "A second new 권능 must start full.");
                slot.EmptyChargeForDevelopment();
                for (int swap = 0; swap < 4; swap++)
                {
                    ActivePowerPickup dropped = rig.FloorPickups().Single();
                    int stored = dropped.StoredCharge;
                    ItemDefinition expected = dropped.Definition;
                    Assert(dropped.HasStoredCharge && slot.TryCollect(dropped) && slot.HeldDefinition == expected &&
                           slot.Charge == stored,
                        "A dropped 권능 picked up again must come back with the gauge it dropped with.");
                }

                Assert(slot.HeldDefinition == blanket && slot.Charge == 0 &&
                       rig.FloorPickups().Single().StoredCharge == 1,
                    "Swapping back and forth must never refill either gauge.");

                // A 3택1 card or a shop purchase is also a new instance and starts full.
                Assert(slot.TryGrant(shield, Vector3.zero, rig.Floor.transform) && slot.HeldDefinition == shield &&
                       slot.Charge == shield.ActiveChargeRooms,
                    "A granted 권능 must start full.");
                Assert(rig.FloorPickups().Count(pickup => pickup.Definition == blanket && pickup.StoredCharge == 0) == 1,
                    "The granted swap must drop the held 권능 with its empty gauge.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static void ValidateRoomClears()
        {
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            FloorGenerator generator = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<FloorGenerator>(true)).Single();
            GeneratedFloorGraph graph = null;
            for (int seed = 20261202; seed < 20261202 + 40 && graph == null; seed++)
            {
                Assert(generator.TryGenerateForSeed(seed, out GeneratedFloorGraph candidate, out string error),
                    $"Charge-0 graph generation failed for seed {seed}: {error}");
                if (candidate.Nodes.Any(node => node.IsCombatRoom && ProfileId(node) == "large") &&
                    candidate.Nodes.Any(node => node.IsCombatRoom && ProfileId(node) != "large"))
                    graph = candidate;
            }

            Assert(graph != null, "No test seed produced a large combat room.");
            GeneratedRoomNode large = graph.Nodes.First(node => node.IsCombatRoom && ProfileId(node) == "large");
            GeneratedRoomNode other = graph.Nodes.First(node => node.IsCombatRoom && ProfileId(node) != "large");
            GeneratedRoomNode boss = graph.Nodes.First(node => node.Role == GeneratedRoomRole.Boss);
            GeneratedRoomNode quiet = graph.Nodes.First(node => !node.IsCombatRoom &&
                                                                node.Role != GeneratedRoomRole.Boss);

            Rig rig = Rig.Create("Room Clears");
            try
            {
                Assert(rig.Progress.TrySetGeneratedGraph(graph, out string error),
                    "Charge-0 progress rejected the graph: " + error);
                PlayerPowerSlot slot = rig.Slot;
                InvokeLifecycle(slot, "OnEnable");
                ItemDefinition heaviest = Load(Week27Power1Setup.Specs
                    .OrderByDescending(spec => spec.ChargeRooms).First().Id);
                int required = heaviest.ActiveChargeRooms;
                Assert(required >= 5, "The heaviest 권능 must need at least 5 rooms.");
                Assert(slot.TryCollect(rig.Spawn(heaviest, "charge0-heaviest")), "The rig must hold the heaviest 권능.");

                Assert(slot.GetClearCharge(large.RoomId) == Charge0PowerChargeSetup.LargeClearCharge &&
                       slot.GetClearCharge(other.RoomId) == RoomProfile.DefaultPowerClearCharge &&
                       slot.GetClearCharge(boss.RoomId) == PlayerPowerSlot.BossClearCharge &&
                       slot.GetClearCharge(quiet.RoomId) == 0,
                    "Clear charge must be large 2, other combat 1, boss 2, non-combat 0.");

                slot.EmptyChargeForDevelopment();
                rig.Progress.RecordRoomCleared(quiet.RoomId);
                Assert(slot.Charge == 0, "A room without a fight must not charge.");
                rig.Progress.RecordRoomCleared(large.RoomId);
                rig.Progress.RecordRoomCleared(large.RoomId);
                Assert(slot.Charge == 2, "A large combat room must charge 2, once.");
                rig.Progress.RecordRoomCleared(other.RoomId);
                Assert(slot.Charge == 3, "A smaller combat room must charge 1.");
                rig.Progress.RecordRoomCleared(boss.RoomId);
                Assert(slot.Charge == Mathf.Min(5, required), "A boss must charge 2.");

                slot.EmptyChargeForDevelopment();
                Assert(slot.AddCharge(required - 1) == required - 1 &&
                       slot.AddCharge(Charge0PowerChargeSetup.LargeClearCharge) == 1 && slot.IsFullyCharged,
                    "Charge past the gauge must be lost.");
            }
            finally
            {
                rig.Dispose();
            }
        }

        private static string ProfileId(GeneratedRoomNode node) =>
            node.Template != null && node.Template.Profile != null ? node.Template.Profile.ProfileId : null;

        private sealed class Rig
        {
            public GameObject Root;
            public GameObject Floor;
            public RunProgress Progress;
            public PlayerPowerSlot Slot;
            private ActivePowerPickup prefab;

            public static Rig Create(string label)
            {
                Rig rig = new() { Root = new GameObject($"Charge-0 {label} Verification") };
                rig.prefab = AssetDatabase.LoadAssetAtPath<ActivePowerPickup>(Week27Power1Setup.PickupPrefabPath);
                Assert(rig.prefab != null, "Run Power-1 setup first: the 권능 pickup Prefab is missing.");
                GameObject progressObject = new("Progress", typeof(RunProgress));
                progressObject.transform.SetParent(rig.Root.transform);
                rig.Progress = progressObject.GetComponent<RunProgress>();
                GameObject player = new("Player", typeof(Rigidbody2D), typeof(Health), typeof(PlayerSP),
                    typeof(PlayerStats), typeof(PlayerInventory));
                player.GetComponent<Rigidbody2D>().gravityScale = 0f;
                player.transform.SetParent(rig.Root.transform);
                rig.Slot = player.AddComponent<PlayerPowerSlot>();
                Health health = player.GetComponent<Health>();
                health.EnableHealthUnits();
                InvokeLifecycle(health, "Awake");
                InvokeLifecycle(player.GetComponent<PlayerSP>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerStats>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerInventory>(), "Awake");
                InvokeLifecycle(player.GetComponent<PlayerPowerEffects>(), "Awake");
                rig.Slot.Configure(rig.Progress, rig.prefab);
                InvokeLifecycle(rig.Slot, "Awake");
                rig.Floor = new GameObject("Floor");
                rig.Floor.transform.SetParent(rig.Root.transform);
                return rig;
            }

            public ActivePowerPickup Spawn(ItemDefinition definition, string instanceId)
            {
                ActivePowerPickup pickup = Object.Instantiate(prefab, Floor.transform);
                pickup.Configure(definition, instanceId, ActivePowerPickup.NoStoredCharge, false);
                return pickup;
            }

            // A swapped-out 권능 drops under the collected pickup's parent, which is this floor.
            public ActivePowerPickup[] FloorPickups() => Floor.GetComponentsInChildren<ActivePowerPickup>(true)
                .Where(pickup => !pickup.IsCollected).ToArray();

            public void Dispose() => Object.DestroyImmediate(Root);
        }

        private static ItemDefinition Load(string itemId)
        {
            ItemDefinition definition = AssetDatabase.LoadAssetAtPath<ItemDefinition>($"Assets/Items/{itemId}.asset");
            Assert(definition != null, $"Run Power-1 setup first: {itemId} is missing.");
            return definition;
        }

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
