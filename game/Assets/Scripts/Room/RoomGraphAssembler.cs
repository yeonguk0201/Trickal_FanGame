using System;
using System.Collections.Generic;
using TrickalFanGame.Chapel;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Room
{
    [DefaultExecutionOrder(-200)]
    public sealed class RoomGraphAssembler : MonoBehaviour
    {
        [SerializeField] private FloorGenerator generator;
        [SerializeField] private RoomGraphController graph;
        [SerializeField] private RunProgress runProgress;
        [SerializeField] private RoomPrefab roomPrefab;
        [SerializeField] private EncounterEnemyRoster encounterEnemyRoster;
        [SerializeField] private ResourceDropTable encounterClearDropTable;
        // Variant-0: the guaranteed pickup an elite drops when killed.
        [SerializeField] private ResourceDropTable eliteKillDropTable;
        [SerializeField] private ResourceDropTable championKillDropTable;
        [SerializeField] private ChestContentTable chestContentTable;
        [SerializeField] private GameObject[] floorBossPrefabs = Array.Empty<GameObject>();
        [SerializeField] private ItemRewardSelectionSession rewardSelectionSession;
        [SerializeField] private ItemDefinition[] selectionRewardPool = Array.Empty<ItemDefinition>();
        [SerializeField] private ShopRoom shopRoomPrefab;
        [SerializeField] private ShopCatalog shopCatalog;
        [SerializeField] private ShopSession shopSession;
        // Power-2: the 교주의 권능 a start-floor treasure room, a secret room or a shop can offer (ActivePowerOffers).
        [SerializeField] private ItemDefinition[] powerRewardPool = Array.Empty<ItemDefinition>();
        // Chapel-1: the 교단 a secret room can become, and the dialogue box its keeper talks through.
        [SerializeField] private ChapelDefinition chapelDefinition;
        [SerializeField] private GameDialogueView dialogueView;

        private GeneratedFloorGraph generatedGraph;
        // Chapel-1: re-applies each hidden passage of the built floor, so an expulsion seals them at once.
        private readonly List<Action> secretPassageRefreshers = new();
        private RunProgress subscribedChapelProgress;
        private GameObject currentFloorRoot;

        private bool hasAppliedRuntimeGraph;
        private int appliedRunSeed;

        public FloorGenerator Generator => generator;
        public RoomGraphController Graph => graph;
        public RunProgress Progress => runProgress;
        public bool HasAppliedRuntimeGraph => hasAppliedRuntimeGraph;
        public int AppliedRunSeed => appliedRunSeed;
        public RoomPrefab ConfiguredRoomPrefab => roomPrefab;
        public EncounterEnemyRoster EnemyRoster => encounterEnemyRoster;
        public ResourceDropTable EncounterClearDropTable => encounterClearDropTable;
        public ResourceDropTable EliteKillDropTable => eliteKillDropTable;
        public ResourceDropTable ChampionKillDropTable => championKillDropTable;
        public ChestContentTable ChestContentTable => chestContentTable;
        public IReadOnlyList<GameObject> FloorBossPrefabs => floorBossPrefabs;
        public GeneratedFloorGraph GeneratedGraph => generatedGraph;
        public GameObject CurrentFloorRoot => currentFloorRoot;
        public ItemRewardSelectionSession RewardSelectionSession => rewardSelectionSession;
        public IReadOnlyList<ItemDefinition> SelectionRewardPool => selectionRewardPool;

        // Balance-1: a chest's artifact comes from the Run's selection pool, and the Run's floor count picks the
        // chest reward rates.
        public RoomChestSite WithChestRewards(RoomChestSite site) =>
            site?.WithRewards(selectionRewardPool, generator != null ? generator.FloorCount : 0);
        public ShopRoom ShopRoomPrefab => shopRoomPrefab;
        public ShopCatalog ShopCatalog => shopCatalog;
        public ShopSession ShopSession => shopSession;
        public IReadOnlyList<ItemDefinition> PowerRewardPool => powerRewardPool;
        public ChapelDefinition ChapelDefinition => chapelDefinition;
        public GameDialogueView DialogueView => dialogueView;

        public void Configure(
            FloorGenerator configuredGenerator,
            RoomGraphController configuredGraph,
            RunProgress configuredProgress)
        {
            generator = configuredGenerator;
            graph = configuredGraph;
            runProgress = configuredProgress;
        }

        public void Configure(FloorGenerator configuredGenerator, RoomGraphController configuredGraph,
            RunProgress configuredProgress, RoomPrefab configuredRoomPrefab)
        {
            Configure(configuredGenerator, configuredGraph, configuredProgress);
            roomPrefab = configuredRoomPrefab;
        }

        public void ConfigureEncounterRoster(EncounterEnemyRoster configuredRoster)
        {
            encounterEnemyRoster = configuredRoster;
        }

        public void ConfigureEncounterClearDrop(ResourceDropTable configuredTable)
        {
            encounterClearDropTable = configuredTable;
        }

        public void ConfigureEliteKillDrop(ResourceDropTable configuredTable)
        {
            eliteKillDropTable = configuredTable;
        }

        public void ConfigureChampionKillDrop(ResourceDropTable configuredTable)
        {
            championKillDropTable = configuredTable;
        }

        // Chest-1: combat room clears roll a chest instead of the old single-pickup drop table.
        public void ConfigureChestContents(ChestContentTable configuredTable)
        {
            chestContentTable = configuredTable;
        }

        public void ConfigureFloorBossPrefabs(GameObject[] configuredPrefabs)
        {
            floorBossPrefabs = configuredPrefabs ?? Array.Empty<GameObject>();
        }

        public void ConfigureSelectionRewards(ItemRewardSelectionSession configuredSession,
            ItemDefinition[] configuredPool)
        {
            rewardSelectionSession = configuredSession;
            selectionRewardPool = configuredPool ?? Array.Empty<ItemDefinition>();
        }

        public void ConfigureShop(ShopRoom configuredPrefab, ShopCatalog configuredCatalog)
        {
            shopRoomPrefab = configuredPrefab;
            shopCatalog = configuredCatalog;
        }

        public void ConfigureShopSession(ShopSession configuredSession)
        {
            shopSession = configuredSession;
        }

        public void ConfigureChapel(ChapelDefinition configuredDefinition, GameDialogueView configuredDialogue)
        {
            chapelDefinition = configuredDefinition;
            dialogueView = configuredDialogue;
        }

        public void ConfigurePowerRewards(ItemDefinition[] configuredPool)
        {
            powerRewardPool = configuredPool ?? Array.Empty<ItemDefinition>();
        }

        public GameObject ResolveBossPrefab(int floorNumber)
        {
            int index = floorNumber - 1;
            if (index < 0 || index >= floorBossPrefabs.Length) return null;
            GameObject prefab = floorBossPrefabs[index];
            return prefab != null && prefab.GetComponent<BossController>() != null &&
                   prefab.GetComponent<Health>() != null
                ? prefab
                : null;
        }

        private void Awake()
        {
            if (runProgress == null && graph != null)
            {
                runProgress = graph.Progress;
            }

            if (roomPrefab != null)
            {
                for (int index = transform.childCount - 1; index >= 0; index--)
                {
                    GameObject child = transform.GetChild(index).gameObject;
                    if (child.name.StartsWith("Generated Floor ", StringComparison.Ordinal))
                        DestroyFloor(child);
                }
            }

            if (!TryApplyGeneratedGraph(out string error))
            {
                Debug.LogError($"{name}: Failed to assemble generated room graph. {error}", this);
                enabled = false;
            }
        }

        public bool TryApplyGeneratedGraph(out string error)
        {
            if (generator == null || graph == null || runProgress == null)
            {
                error = "FloorGenerator, RoomGraphController, and RunProgress references are required.";
                return false;
            }

            if (!runProgress.HasRunSeed)
            {
                error = "RunProgress must initialize the Run seed before graph assembly.";
                return false;
            }

            if (hasAppliedRuntimeGraph && appliedRunSeed != runProgress.RunSeed)
            {
                error = $"The assembled Run seed {appliedRunSeed} cannot change to {runProgress.RunSeed}.";
                return false;
            }

            if (!generator.TryInitializeRunSeed(runProgress.RunSeed, out error))
            {
                return false;
            }

            if (!TryApplyGeneratedGraphForSeed(runProgress.RunSeed, out error))
            {
                return false;
            }

            appliedRunSeed = runProgress.RunSeed;
            hasAppliedRuntimeGraph = true;
            return true;
        }

        public bool TryApplyGeneratedGraphForVerification(int fixedSeed, out string error)
        {
            return TryApplyGeneratedGraphForSeed(fixedSeed, out error);
        }

        private bool TryApplyGeneratedGraphForSeed(int seed, out string error)
        {
            if (generator == null || graph == null)
            {
                error = "FloorGenerator and RoomGraphController references are required.";
                return false;
            }

            if (!generator.TryGenerateForSeed(seed, out GeneratedFloorGraph generatedGraph, out error))
            {
                return false;
            }

            this.generatedGraph = generatedGraph;
            if (roomPrefab != null)
            {
                if (!roomPrefab.TryValidate(out error)) return false;
                if (runProgress != null && runProgress.GeneratedGraph == null &&
                    !runProgress.TrySetGeneratedGraph(generatedGraph, out error)) return false;
                return TryBuildFloor(1, null, out error);
            }

            if (!graph.TryValidateConfiguration(out error))
            {
                error = $"RoomGraphController is invalid before generated binding. {error}";
                return false;
            }

            if (!TryCreateBindings(generatedGraph, out List<RoomBinding> bindings, out error))
            {
                return false;
            }

            foreach (RoomBinding binding in bindings)
            {
                ApplyDefinition(binding);
                ApplyDoorways(binding);
            }

            return graph.TryValidateConfiguration(out error);
        }

        public bool TryLoadFloor(int floorNumber, PlayerMovement transitioningPlayer, out string error)
        {
            if (runProgress?.IsRewardSelectionPending == true)
            {
                error = "The pending reward selection must be completed before loading another floor.";
                return false;
            }

            if (generatedGraph == null)
            {
                error = "No generated graph is available for floor loading.";
                return false;
            }

            if (!TryBuildFloor(floorNumber, transitioningPlayer, out error)) return false;
            return true;
        }

        private bool TryBuildFloor(int floorNumber, PlayerMovement transitioningPlayer, out string error)
        {
            GeneratedFloor floor = generatedGraph?.FindFloor(floorNumber);
            if (floor == null || roomPrefab == null)
            {
                error = $"Generated floor {floorNumber} or its verified Room Prefab is missing.";
                return false;
            }

            // A conversation belongs to a keeper of the floor being replaced.
            if (dialogueView != null) dialogueView.Close(false);
            SubscribeChapelExpulsion();
            secretPassageRefreshers.Clear();
            GameObject nextRoot = new($"Generated Floor {floorNumber:00}");
            nextRoot.transform.SetParent(transform, false);
            Dictionary<string, RoomPrefab> instances = new(StringComparer.Ordinal);
            Dictionary<string, GeneratedRoomNode> generatedNodes = new(StringComparer.Ordinal);
            List<RoomNode> nodes = new(floor.Nodes.Count);
            GeneratedRoomNode secretRoom = null;
            foreach (GeneratedRoomNode generatedNode in floor.Nodes)
                if (generatedNode.Role == GeneratedRoomRole.Secret) secretRoom = generatedNode;
            SecretRoomLink secretLink = secretRoom != null ? new SecretRoomLink(graph) : null;
            if (secretLink != null)
            {
                RunProgress progress = runProgress;
                GeneratedRoomNode linkedSecret = secretRoom;
                secretLink.IsClosed = () => ChapelRooms.Status(linkedSecret, progress) == ChapelRoomStatus.Closed;
            }
            foreach (GeneratedRoomNode generatedNode in floor.Nodes)
            {
                RoomPrefab sourcePrefab = ResolveRoomPrefab(generatedNode, out error);
                if (sourcePrefab == null) { DestroyFloor(nextRoot); return false; }
                RoomPrefab instance = Instantiate(sourcePrefab, nextRoot.transform);
                instance.name = generatedNode.RoomId;
                instance.transform.localPosition = RoomShapes.WorldCenter(generatedNode.GridPosition,
                    generatedNode.Shape, new Vector2(RoomLayout.RoomSpacingX, RoomLayout.RoomSpacingY));
                if (!instance.TryValidate(out error)) { DestroyFloor(nextRoot); return false; }

                RoomNode node = instance.Node;
                node.Configure(generatedNode.RoomId, generatedNode.FloorNumber, generatedNode.RoomNumber,
                    node.ContentRoot, node.CameraAnchor, node.DefaultEntryPoint, Array.Empty<RoomDoorway>());
                node.ApplyGeneratedDefinition(generatedNode.Definition);
                node.ApplyRoomProfile(generatedNode.Template != null ? generatedNode.Template.Profile : null);
                RoomRunState state = runProgress?.GetRoomState(generatedNode.RoomId);
                DoorController[] blockers = new DoorController[instance.DoorSlots.Length];
                for (int i = 0; i < blockers.Length; i++) blockers[i] = instance.DoorSlots[i].Blocker;
                Transform[] spawnPoints = CopySpawnPoints(instance.Controller.SpawnPoints,
                    generatedNode.Role == GeneratedRoomRole.Boss ? 1 : int.MaxValue);
                instance.Controller.Configure(generatedNode.FloorNumber, generatedNode.RoomNumber, runProgress,
                    null, spawnPoints, blockers);
                // Layout-Empty: an empty room Layout starts cleared like the start room, so it gives no clear reward.
                bool safeRoom = generatedNode.Role is GeneratedRoomRole.Start or GeneratedRoomRole.Treasure or
                    GeneratedRoomRole.Secret or GeneratedRoomRole.Shop || generatedNode.IsCombatFree;
                instance.Controller.BindRunState(state, safeRoom);
                if (!BindDestructibleObstacles(instance, generatedNode, state, secretLink, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                if (!BindTraps(instance, generatedNode, state, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                if (!ApplyEncounter(instance, generatedNode, state, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                if ((generatedNode.Role == GeneratedRoomRole.Shop || generatedNode.IsGoldiShop) &&
                    !TryBuildShop(instance, generatedNode, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                // Chapel-1: an open 교단 replaces the treasure-style reward; the one the player was thrown out of has
                // none either.
                ChapelRoomStatus chapel = ChapelRooms.Status(generatedNode, runProgress);
                if (chapel == ChapelRoomStatus.Open && chapelDefinition != null &&
                    !TryBuildChapel(instance, generatedNode, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                if (generatedNode.Role == GeneratedRoomRole.Boss)
                    ConfigureBossDrop(
                        instance,
                        generatedNode.FloorNumber >= generatedGraph.Floors.Count,
                        runProgress,
                        generatedNode.RoomId,
                        generatedNode.ContentSeed,
                        selectionRewardPool);
                if (instance.RewardRoom != null)
                {
                    // Shop-1: a secret room holding the 골디 shop has no treasure-style reward.
                    instance.RewardRoom.gameObject.SetActive(!generatedNode.IsGoldiShop &&
                        (chapel == ChapelRoomStatus.None || chapelDefinition == null) &&
                        generatedNode.Role is GeneratedRoomRole.Treasure or GeneratedRoomRole.Secret);
                    instance.RewardRoom.Configure(generatedNode.FloorNumber, generatedNode.RoomNumber,
                        runProgress, instance.RewardRoom.GetComponent<ItemDropSource>(), instance.Controller,
                        rewardSelectionSession, selectionRewardPool);
                    instance.RewardRoom.ConfigurePowerOffer(ActivePowerOffers.IsOfferedInRewardRoom(generatedNode)
                        ? powerRewardPool
                        : null);
                    instance.RewardRoom.BindRunState(state);
                }
                if (generatedNode.Role == GeneratedRoomRole.Secret)
                    ConfigureSecretReturnLadder(instance, generatedNode, chapel);
                if (generatedNode.LuckRoom != LuckRoomKind.None &&
                    !LuckRoomDecor.TryBuild(instance, generatedNode.LuckRoom, selectionRewardPool, out error))
                {
                    DestroyFloor(nextRoot);
                    return false;
                }
                instances.Add(generatedNode.RoomId, instance);
                generatedNodes.Add(generatedNode.RoomId, generatedNode);
                nodes.Add(node);
            }

            if (secretLink != null) secretLink.Target = instances[secretRoom.RoomId].Node;
            foreach (GeneratedRoomNode generatedNode in floor.Nodes)
            {
                RoomPrefab instance = instances[generatedNode.RoomId];
                List<RoomDoorway> doorways = new();
                // Ell-0: every outer cell side of the room's shape (Left, Right, Up, Down for a single room).
                foreach (RoomDoorKey door in RoomShapes.OuterDoors(generatedNode.Shape))
                {
                    RoomDoorSlot slot = instance.FindSlot(door);
                    if (slot == null) { error = $"{generatedNode.RoomId} is missing its {door} slot."; DestroyFloor(nextRoot); return false; }
                    RoomNode destination = null; Transform entry = null;
                    if (generatedNode.TryGetConnection(door, out GeneratedRoomConnection connection))
                    {
                        RoomPrefab destinationPrefab = instances[connection.DestinationRoomId];
                        GeneratedRoomNode destinationGenerated = generatedNodes[connection.DestinationRoomId];
                        destination = destinationPrefab.Node;
                        RoomDoorSlot arrivalSlot = destinationPrefab.FindSlot(
                            GeneratedFloorGraph.ArrivalDoor(generatedNode, connection, destinationGenerated));
                        if (arrivalSlot == null) { error = $"{destinationGenerated.RoomId} is missing the slot {generatedNode.RoomId} leads into."; DestroyFloor(nextRoot); return false; }
                        entry = arrivalSlot.EntryPoint;
                        doorways.Add(slot.Doorway);
                        bool requiresKey = destinationGenerated.RequiresKey;
                        slot.Blocker.ConfigureVisualKind(ConnectionVisualKind(generatedNode, destinationGenerated, connection.IsSecret));
                        if (connection.IsSecret)
                            BindSecretPassage(slot, instance, generatedNode, destination, entry, destinationGenerated);
                        else
                            slot.Bind(graph, instance.Node, destination, entry, instance.Controller,
                                requiresKey, runProgress?.GetRoomState(destinationGenerated.RoomId));
                    }
                    else
                    {
                        slot.Bind(graph, instance.Node, null, null, instance.Controller);
                    }
                }
                instance.Node.SetDoorways(doorways.ToArray());
                instance.Node.SetVisible(false);
            }

            RoomNode startingNode = instances[floor.StartingRoomId].Node;
            graph.Configure(nodes.ToArray(), startingNode, graph.Player, graph.RoomCamera, runProgress);
            if (!graph.TryInitializeStartingRoom(transitioningPlayer, out error))
            {
                DestroyFloor(nextRoot);
                return false;
            }

            ConfigureFloorCompletion(floor, instances[floor.BossRoomId], nextRoot);
            GameObject previousRoot = currentFloorRoot;
            currentFloorRoot = nextRoot;
            if (previousRoot != null) DestroyFloor(previousRoot);
            return true;
        }

        // Special-3: a bomb opens the passage it reaches. The same state drives both sides and survives floor
        // rebuilds. Dropping in from a pit leaves the walls alone and gives the ladder a return route.
        // Once open it ignores the room's combat lock, so a wall bombed mid-fight can be walked through right away.
        private void BindSecretPassage(RoomDoorSlot slot, RoomPrefab instance, GeneratedRoomNode generatedNode,
            RoomNode destination, Transform entry, GeneratedRoomNode destinationGenerated)
        {
            bool fromSecret = generatedNode.Role == GeneratedRoomRole.Secret;
            string secretId = fromSecret ? generatedNode.RoomId : destinationGenerated.RoomId;
            string neighborId = fromSecret ? destinationGenerated.RoomId : generatedNode.RoomId;
            RoomRunState secretState = runProgress?.GetRoomState(secretId);
            bool requiresKey = destinationGenerated.RequiresKey;
            RoomRunState keyLockState = runProgress?.GetRoomState(destinationGenerated.RoomId);
            RoomGraphController graphController = graph;
            RoomNode source = instance.Node;
            RoomController sourceRoom = instance.Controller;
            GeneratedRoomNode secretNode = fromSecret ? generatedNode : destinationGenerated;
            RunProgress progress = runProgress;
            // Chapel-1: the chapel the player was thrown out of stays sealed, even where a passage was open.
            bool IsClosed() => ChapelRooms.Status(secretNode, progress) == ChapelRoomStatus.Closed;
            void Bind(bool isSealed) => slot.Bind(graphController, source, destination, entry, sourceRoom,
                requiresKey, keyLockState, isSealed, true);
            void Apply() => Bind(IsClosed() || secretState?.IsSecretPassageOpen(neighborId) != true);

            Apply();
            SecretPassageWall wall = slot.Seal.GetComponent<SecretPassageWall>();
            if (wall == null) wall = slot.Seal.AddComponent<SecretPassageWall>();
            wall.Bind(secretState, neighborId, Apply, IsClosed);
            secretPassageRefreshers.Add(Apply);
        }

        // Spell-6 (골디의 초대장): reports whether the current floor's secret room can hold the 골디 shop. It already does,
        // or it can become one while its treasure-style reward is untaken.
        public bool CanHoldGoldiShop(GeneratedRoomNode secretRoom, out string error)
        {
            if (secretRoom == null || secretRoom.Role != GeneratedRoomRole.Secret)
            {
                error = "This floor has no secret room.";
                return false;
            }

            if (secretRoom.LuckRoom != LuckRoomKind.None)
            {
                error = "This secret room has a dedicated altar.";
                return false;
            }

            if (secretRoom.IsGoldiShop)
            {
                error = null;
                return true;
            }

            if (ChapelRooms.Status(secretRoom, runProgress) != ChapelRoomStatus.None)
            {
                error = "The secret room is the chapel.";
                return false;
            }

            if (runProgress?.GetRoomState(secretRoom.RoomId)?.HasClaimedArtifact == true)
            {
                error = "The secret room's reward was already taken.";
                return false;
            }

            if (FindRoomInstance(secretRoom.RoomId) == null)
            {
                error = $"The secret room {secretRoom.RoomId} is not on the floor being shown.";
                return false;
            }

            if (shopRoomPrefab == null || shopCatalog == null || !shopCatalog.TryValidate(out error))
            {
                error = "The 골디 shop requires a ShopRoom Prefab and a valid ShopCatalog.";
                return false;
            }

            error = null;
            return true;
        }

        // Turns the built secret room into the 골디 shop: the generated node remembers it for later floor builds, the
        // stock rolls from the room's content seed like a rolled 골디 shop, and the treasure-style reward goes away.
        public bool TryConvertSecretRoomToGoldiShop(GeneratedRoomNode secretRoom, out string error)
        {
            if (!CanHoldGoldiShop(secretRoom, out error)) return false;
            if (secretRoom.IsGoldiShop) return true;

            RoomPrefab instance = FindRoomInstance(secretRoom.RoomId);
            secretRoom.AssignGoldiShop();
            if (!TryBuildShop(instance, secretRoom, out error)) return false;
            if (instance.RewardRoom != null) instance.RewardRoom.gameObject.SetActive(false);
            ConfigureSecretReturnLadder(instance, secretRoom, ChapelRoomStatus.None);
            runProgress?.NotifyMapChanged();
            Debug.Log($"[RoomGraphAssembler] {secretRoom.RoomId} became the 골디 shop.", this);
            return true;
        }

        // Chapel-1: dresses the secret room as the 교단 and places its keeper. Nothing of it is stored: the gift and
        // the expulsion live in the room state and RunProgress, so a rebuilt floor shows the same chapel.
        private bool TryBuildChapel(RoomPrefab instance, GeneratedRoomNode node, out string error)
        {
            if (chapelDefinition == null || !chapelDefinition.TryValidate(out error))
            {
                error = $"Chapel room {node.RoomId} requires a valid ChapelDefinition.";
                return false;
            }

            Transform content = instance.Node.ContentRoot.transform;
            ChapelRoom chapel = Instantiate(chapelDefinition.RoomPrefab, content);
            chapel.name = $"Chapel - {node.RoomId}";
            chapel.transform.localPosition = Vector3.zero;
            chapel.Configure(node, instance, chapelDefinition, runProgress, dialogueView, rewardSelectionSession,
                selectionRewardPool, graph != null ? graph.Player : null, TryExpelFromChapel);
            error = null;
            return true;
        }

        // Chapel-1: moves the player out of the chapel through a passage the player knows (any passage otherwise),
        // then records the expulsion, which seals the chapel for the rest of the Run. Nothing is recorded when the
        // move fails, so the player is never shut inside.
        public bool TryExpelFromChapel(string chapelRoomId)
        {
            GeneratedRoomNode chapel = FindGeneratedNode(chapelRoomId);
            RoomPrefab chapelRoom = FindRoomInstance(chapelRoomId);
            if (chapel == null || chapelRoom == null || graph == null || graph.Player == null) return false;

            RoomRunState state = runProgress?.GetRoomState(chapelRoomId);
            GeneratedRoomConnection exit = default;
            bool found = false;
            foreach (GeneratedRoomConnection connection in chapel.DirectionalConnections)
            {
                bool known = state?.IsSecretPassageOpen(connection.DestinationRoomId) == true;
                if (found && !known) continue;
                exit = connection;
                found = true;
                if (known) break;
            }

            RoomPrefab neighbor = found ? FindRoomInstance(exit.DestinationRoomId) : null;
            GeneratedRoomNode neighborNode = found ? FindGeneratedNode(exit.DestinationRoomId) : null;
            RoomDoorSlot arrival = neighbor != null && neighborNode != null
                ? neighbor.FindSlot(GeneratedFloorGraph.ArrivalDoor(chapel, exit, neighborNode))
                : null;
            if (arrival == null || arrival.EntryPoint == null ||
                !graph.TryTeleport(chapelRoom.Node, neighbor.Node, arrival.EntryPoint.position, graph.Player))
                return false;
            if (runProgress?.TryExpelFromChapel(chapelRoomId) == true)
            {
                SecretReturnLadder ladder =
                    chapelRoom.Node.ContentRoot.GetComponentInChildren<SecretReturnLadder>(true);
                if (ladder != null) ladder.gameObject.SetActive(false);
            }
            return true;
        }

        private void SubscribeChapelExpulsion()
        {
            if (subscribedChapelProgress == runProgress) return;
            if (subscribedChapelProgress != null)
                subscribedChapelProgress.ChapelExpulsionChanged -= RefreshSecretPassages;
            subscribedChapelProgress = runProgress;
            if (subscribedChapelProgress != null)
                subscribedChapelProgress.ChapelExpulsionChanged += RefreshSecretPassages;
        }

        private void OnDestroy()
        {
            if (subscribedChapelProgress != null)
                subscribedChapelProgress.ChapelExpulsionChanged -= RefreshSecretPassages;
            subscribedChapelProgress = null;
        }

        private void RefreshSecretPassages()
        {
            foreach (Action refresh in secretPassageRefreshers) refresh();
        }

        // Development panel: turns the floor's secret room into the 교단 while its treasure-style reward is untaken.
        public bool TryConvertSecretRoomToChapel(GeneratedRoomNode secretRoom, ChapelKeeperKind keeper,
            out string error)
        {
            if (secretRoom == null || secretRoom.Role != GeneratedRoomRole.Secret)
            {
                error = "This floor has no secret room.";
                return false;
            }

            if (secretRoom.LuckRoom != LuckRoomKind.None)
            {
                error = "This secret room has a dedicated altar.";
                return false;
            }

            if (secretRoom.IsChapel || secretRoom.IsGoldiShop)
            {
                error = secretRoom.IsChapel ? "The secret room is already the chapel." : "The secret room is the Goldi shop.";
                return false;
            }

            if (runProgress?.IsExpelledFromChapel == true)
            {
                error = "The player was thrown out of the chapel in this Run.";
                return false;
            }

            if (chapelDefinition == null)
            {
                error = "No ChapelDefinition is connected.";
                return false;
            }

            if (runProgress?.GetRoomState(secretRoom.RoomId)?.HasClaimedArtifact == true)
            {
                error = "The secret room's reward was already taken.";
                return false;
            }

            RoomPrefab instance = FindRoomInstance(secretRoom.RoomId);
            if (instance == null)
            {
                error = $"The secret room {secretRoom.RoomId} is not on the floor being shown.";
                return false;
            }

            secretRoom.AssignChapel(keeper);
            if (!TryBuildChapel(instance, secretRoom, out error)) return false;
            if (instance.RewardRoom != null) instance.RewardRoom.gameObject.SetActive(false);
            ConfigureSecretReturnLadder(instance, secretRoom, ChapelRoomStatus.Open);
            runProgress?.NotifyMapChanged();
            return true;
        }

        private void ConfigureSecretReturnLadder(RoomPrefab room, GeneratedRoomNode node, ChapelRoomStatus chapel)
        {
            if (chapel == ChapelRoomStatus.Closed) return;
            Transform content = room.Node.ContentRoot.transform;
            SecretReturnLadder ladder = content.GetComponentInChildren<SecretReturnLadder>(true);
            if (ladder == null)
            {
                GameObject ladderObject = new("Secret Return Ladder");
                ladderObject.transform.SetParent(content, false);
                ladder = ladderObject.AddComponent<SecretReturnLadder>();
            }

            // Keep the altar and the north doorway clear, the Goldi displays to either side,
            // and the 교단 keeper and its approach at the center.
            ladder.transform.localPosition = node.IsGoldiShop ? new Vector2(3.35f, 1.15f)
                : chapel == ChapelRoomStatus.Open ? new Vector2(-3.65f, 1.25f)
                : new Vector2(3.15f, 1.45f);
            ladder.Configure(graph, room.Node, () => shopSession?.IsOpen == true ||
                dialogueView?.IsOpen == true || dialogueView?.WasClosedThisFrame == true);
        }

        private RoomPrefab FindRoomInstance(string roomId)
        {
            if (graph == null) return null;
            foreach (RoomNode node in graph.Nodes)
                if (node != null && node.RoomId == roomId) return node.GetComponent<RoomPrefab>();
            return null;
        }

        // Special-4: the shopkeeper goes into the room content; the stock rolls on the first build and is reused after.
        // Shop-1: a 골디 secret room gets the same shop with the 골디 stock.
        private bool TryBuildShop(RoomPrefab instance, GeneratedRoomNode node, out string error)
        {
            if (shopRoomPrefab == null || shopCatalog == null || !shopCatalog.TryValidate(out error))
            {
                error = $"Shop room {node.RoomId} requires a ShopRoom Prefab and a valid ShopCatalog.";
                return false;
            }

            PlayerInventory inventory = graph.Player != null ? graph.Player.GetComponent<PlayerInventory>() : null;
            ShopKind kind = node.IsGoldiShop ? ShopKind.Goldi : ShopKind.General;
            // Elif-3: elif offers roll only in a seeded Run, like the Elif-2 gold conversion; Editor fixtures
            // without a Run seed keep gold-only shops.
            bool rollElifPrice = runProgress != null && runProgress.HasRunSeed;
            // Shop-2: spells join the consumable slots under the same rule, from the chest table's spell list.
            ChestContentTable spellSource = rollElifPrice ? ChestContentTable : null;
            ShopStockState Build() => ShopStockBuilder.Build(node.RoomId, node.ContentSeed, shopCatalog,
                selectionRewardPool, inventory, kind, powerRewardPool, rollElifPrice,
                spellSource != null ? spellSource.Spells : null,
                spellSource != null ? spellSource.SpellPickupPrefab : null);
            ShopStockState stock = runProgress != null
                ? runProgress.GetOrCreateShopStock(ShopStockBuilder.BuildShopId(node.RoomId), Build)
                : Build();
            Transform content = instance.Node.ContentRoot.transform;
            ShopRoom shop = Instantiate(shopRoomPrefab, content);
            shop.name = $"Shop - {node.RoomId}";
            shop.transform.localPosition = Vector3.zero;
            shop.Configure(runProgress, stock, content, shopSession);
            shop.BuildDecor(instance, runProgress?.GetRoomState(node.RoomId), node.ContentSeed);
            error = null;
            return true;
        }

        private RoomPrefab ResolveRoomPrefab(GeneratedRoomNode generatedNode, out string error)
        {
            GameObject templateAsset = generatedNode?.Template?.RoomPrefabAsset;
            RoomPrefab resolved = templateAsset != null ? templateAsset.GetComponent<RoomPrefab>() : roomPrefab;
            if (resolved == null)
            {
                error = $"Room {generatedNode?.RoomId ?? "<missing>"} has no usable Room Prefab.";
                return null;
            }

            if (generatedNode?.Template != null && generatedNode.Template.Profile == null)
            {
                error = $"Room {generatedNode.RoomId} template '{generatedNode.TemplateId}' has no Room Profile.";
                return null;
            }

            error = null;
            return resolved;
        }

        private void ConfigureFloorCompletion(GeneratedFloor floor, RoomPrefab bossRoom, GameObject floorRoot)
        {
            if (floor.FloorNumber >= generatedGraph.Floors.Count)
            {
                bossRoom.Controller.StateChanged += state =>
                {
                    if (state == RoomState.Cleared) runProgress?.RecordFinalBossCleared();
                };
                return;
            }

            GameObject portalObject = new($"Floor {floor.FloorNumber} Exit");
            portalObject.transform.SetParent(bossRoom.Node.ContentRoot.transform, false);
            portalObject.transform.localPosition = Vector3.zero;
            SpriteRenderer indicator = portalObject.AddComponent<SpriteRenderer>();
            indicator.sortingOrder = 1;
            BoxCollider2D collider = portalObject.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(1.2f, 1.2f);
            FloorAdvancePortal portal = portalObject.AddComponent<FloorAdvancePortal>();
            portal.Configure(this, bossRoom.Controller, floor.FloorNumber + 1, indicator,
                runProgress, null);
        }

        private static Transform[] CopySpawnPoints(IReadOnlyList<Transform> source, int maximumCount)
        {
            Transform[] result = new Transform[Math.Min(source.Count, maximumCount)];
            for (int i = 0; i < result.Length; i++) result[i] = source[i];
            return result;
        }

        private static void ConfigureBossDrop(
            RoomPrefab instance,
            bool isFinalBoss,
            RunProgress progress,
            string roomId,
            int contentSeed,
            ItemDefinition[] configuredSelectionPool)
        {
            ItemDropSource template = instance.RewardRoom != null
                ? instance.RewardRoom.GetComponent<ItemDropSource>()
                : instance.GetComponentInChildren<ItemDropSource>(true);
            if (template == null)
            {
                Debug.LogError($"{roomId}: boss reward source is missing from the instantiated boss room.", instance);
                return;
            }
            instance.Controller.EnemySpawned += enemy =>
            {
                BossController boss = enemy != null ? enemy.GetComponent<BossController>() : null;
                if (boss == null) return;
                boss.ConfigureEncounterSeed(contentSeed);
                ItemDropSource source = enemy.GetComponent<ItemDropSource>();
                if (source == null) source = enemy.AddComponent<ItemDropSource>();
                IReadOnlyList<ItemDefinition> sourcePool = configuredSelectionPool != null &&
                                                           configuredSelectionPool.Length > 0
                    ? configuredSelectionPool
                    : template.ItemPool;
                ItemDefinition[] items = new ItemDefinition[sourcePool.Count];
                for (int i = 0; i < items.Length; i++) items[i] = sourcePool[i];
                source.Configure(template.PickupPrefab, items, enemy.transform, instance.Node.ContentRoot.transform);
                source.ConfigureRewardContext(progress, $"{roomId}:boss");
                BossItemDrop drop = enemy.GetComponent<BossItemDrop>();
                if (drop == null) drop = enemy.AddComponent<BossItemDrop>();
                drop.Configure(isFinalBoss, source);
                Health health = enemy.GetComponent<Health>();
                health.Died += () => drop.TryHandleBossDefeated();
            };
        }

        private bool BindDestructibleObstacles(RoomPrefab instance, GeneratedRoomNode node, RoomRunState state,
            SecretRoomLink secretLink, out string error)
        {
            if (!RoomObstacleVariantSlot.TryResolveForRoom(instance, node.ContentSeed, out error))
            {
                error = $"Room {node.RoomId} could not resolve its obstacle variants. {error}";
                return false;
            }

            PlayerInventory inventory = graph.Player != null ? graph.Player.GetComponent<PlayerInventory>() : null;
            PlayerStats stats = graph.Player != null ? graph.Player.GetComponent<PlayerStats>() : null;
            HashSet<string> ids = new(StringComparer.Ordinal);
            foreach (DestructibleObstacle obstacle in instance.GetComponentsInChildren<DestructibleObstacle>(true))
            {
                if (!obstacle.TryValidate(out error) || !ids.Add(obstacle.ObstacleId))
                {
                    error = $"Room {node.RoomId} has an invalid or duplicate destructible obstacle " +
                            $"'{obstacle.ObstacleId}'. {error}";
                    return false;
                }

                obstacle.Bind(state, node.ContentSeed, instance.Node.ContentRoot.transform, runProgress, secretLink,
                    instance.Node, instance.Controller);
                obstacle.BindRareItems(selectionRewardPool, inventory);
                obstacle.BindBurnSource(stats);
            }

            error = null;
            return true;
        }

        // Trap-0: runs after the obstacles are bound, because an obstacle trap reads its obstacle's broken state.
        private bool BindTraps(RoomPrefab instance, GeneratedRoomNode node, RoomRunState state, out string error)
        {
            HashSet<string> ids = new(StringComparer.Ordinal);
            RoomTrap[] traps = instance.GetComponentsInChildren<RoomTrap>(true);
            foreach (RoomTrap trap in traps)
            {
                if (!trap.TryValidate(out error) || !ids.Add(trap.TrapId))
                {
                    error = $"Room {node.RoomId} has an invalid or duplicate trap '{trap.TrapId}'. {error}";
                    return false;
                }

                trap.Bind(state, graph.Player, Time.time);
                EnvironmentHazardArtwork.Preload(EnvironmentHazardArtwork.SheetsFor(trap.Kind));
            }
            PuddleTiles.Connect(traps);

            error = null;
            return true;
        }

        private const uint ExtraWaveSeedSalt = 0x57A1E0B1u;

        private bool ApplyEncounter(RoomPrefab instance, GeneratedRoomNode node,
            RoomRunState state, out string error)
        {
            RoomController controller = instance.Controller;
            // Layout-Fixed: a room whose waves are all written out fights them without an Encounter.
            if (node.Encounter != null || node.ResolvedEncounterWaves.Count > 0)
            {
                if (encounterEnemyRoster == null)
                { error = $"Room {node.RoomId} requires an Encounter enemy roster."; return false; }
                if (!encounterEnemyRoster.TryValidate(out error))
                { error = $"Room {node.RoomId} requires a valid Encounter enemy roster. {error}"; return false; }
                // Layout-Wave: the persisted waves are the ones the room fights, and a Layout may ask for more or
                // fewer waves than its Encounter has, so their count comes from the persisted selection.
                if (node.ResolvedEncounterWaves.Count == 0)
                { error = $"Room {node.RoomId} is missing its persisted Encounter candidate selection."; return false; }
                var difficulty = Run.RunDifficulty.Current;
                bool boss = node.Role == GeneratedRoomRole.Boss;
                int count = node.ResolvedEncounterWaves.Count;
                // Diff-1: the extra-wave roll comes from the room's seed, so a replayed seed keeps its waves.
                int waveRoll = (int)(unchecked((uint)FloorGenerator.DeriveSeed(node.ContentSeed, count,
                    ExtraWaveSeedSalt)) % 100u);
                var waves = new EncounterRuntimeWave[boss ? count : difficulty.Waves(count, waveRoll)];
                for (int waveIndex = 0; waveIndex < waves.Length; waveIndex++)
                {
                    ResolvedEncounterSpawn[] resolved = node.ResolvedEncounterWaves[waveIndex];
                    // Keep the persisted seed selection intact; trim only the runtime array.
                    if (!boss) Array.Resize(ref resolved, difficulty.Enemies(resolved.Length));

                    GameObject[] encounterPrefabs = new GameObject[resolved.Length];
                    Transform[] encounterSpawnPoints = new Transform[resolved.Length];
                    EnemyVariantKind[] encounterVariants = new EnemyVariantKind[resolved.Length];
                    for (int index = 0; index < resolved.Length; index++)
                    {
                        ResolvedEncounterSpawn spawn = resolved[index];
                        encounterVariants[index] = spawn.Variant;
                        if (!encounterEnemyRoster.TryResolve(spawn.Role, out encounterPrefabs[index], out error))
                        { error = $"Room {node.RoomId} could not resolve role '{spawn.Role}'. {error}"; return false; }
                        if (spawn.SpawnPointIndex < 0 || spawn.SpawnPointIndex >= controller.SpawnPoints.Count)
                        { error = $"Room {node.RoomId} resolved an invalid SpawnPoint index {spawn.SpawnPointIndex}."; return false; }
                        encounterSpawnPoints[index] = controller.SpawnPoints[spawn.SpawnPointIndex];
                    }

                    waves[waveIndex] = new EncounterRuntimeWave(encounterPrefabs, encounterSpawnPoints,
                        encounterVariants);
                }

                controller.ConfigurePreplacedEnemies(Array.Empty<Health>());
                controller.ConfigureEncounterWaves(waves);
                // Variant-0: without a table (older test scenes) the elite still fights but drops nothing; the
                // Variant-0 verification requires the Game Scene table.
                controller.ConfigureEliteReward(EnemyVariantRules.CountElites(node.ResolvedEncounterWaves) > 0 &&
                                                eliteKillDropTable != null && eliteKillDropTable.TryValidate(out _)
                    ? new EliteKillReward(eliteKillDropTable, instance.Node.ContentRoot.transform, state,
                        EliteKillReward.DeriveSeed(node.ContentSeed), runProgress)
                    : null);
                // Drop-0: without a table (older test scenes) champions still fight but drop nothing.
                controller.ConfigureChampionReward(EnemyVariantRules.CountChampions(node.ResolvedEncounterWaves) > 0 &&
                                                   championKillDropTable != null &&
                                                   championKillDropTable.TryValidate(out _)
                    ? new ChampionKillReward(championKillDropTable, instance.Node.ContentRoot.transform, state,
                        node.FloorNumber, ChampionKillReward.DeriveRoomSeed(node.ContentSeed), runProgress)
                    : null);
                if (chestContentTable != null)
                {
                    if (!chestContentTable.TryValidate(out error))
                    { error = $"Room {node.RoomId} requires a valid chest content table. {error}"; return false; }
                    if (node.Template == null || runProgress == null)
                    { error = $"Room {node.RoomId} needs its Template and Run progress to place a chest."; return false; }
                    RoomClearRewardSpawner rewardSpawner = controller.GetComponent<RoomClearRewardSpawner>();
                    if (rewardSpawner == null)
                        rewardSpawner = controller.gameObject.AddComponent<RoomClearRewardSpawner>();
                    RoomChestSite chestSite = WithChestRewards(new RoomChestSite(instance, node.Template, state,
                        runProgress, graph != null && graph.Player != null ? graph.Player.transform : null,
                        generatedGraph?.FindFloor(node.FloorNumber)?.IsKeyFree == true));
                    rewardSpawner.ConfigureChest(chestContentTable, chestSite,
                        RoomClearRewardSpawner.DeriveChestSeed(node.ContentSeed));
                    controller.ConfigureClearReward(rewardSpawner);
                    if (!RoomChestSpawner.TrySpawnAuthoredChests(chestContentTable, chestSite, node.ContentSeed,
                            out _, out error))
                    { error = $"Room {node.RoomId} could not place its Layout chests. {error}"; return false; }
                }
                else if (encounterClearDropTable != null)
                {
                    RoomClearRewardSpawner rewardSpawner = controller.GetComponent<RoomClearRewardSpawner>();
                    if (rewardSpawner == null)
                        rewardSpawner = controller.gameObject.AddComponent<RoomClearRewardSpawner>();
                    // Ell-1: a multi-cell room's center is the corner of its empty cell; its drop falls at the bend.
                    Transform rewardPoint = RoomShapes.IsMultiCell(instance.Shape) &&
                                            instance.Node.InitialSpawnPoint != null
                        ? instance.Node.InitialSpawnPoint
                        : controller.transform;
                    rewardSpawner.Configure(encounterClearDropTable, rewardPoint,
                        instance.Node.ContentRoot.transform, state,
                        RoomClearRewardSpawner.DeriveDropSeed(node.ContentSeed), runProgress);
                    controller.ConfigureClearReward(rewardSpawner);
                }
                error = null;
                return true;
            }

            if (node.IsCombatFree)
            {
                // Layout-Empty: no enemies and no clear reward (the room starts cleared and never registers one).
                // Chests still work as in a combat room: the ones already recorded come back on a rebuild, and the
                // chests the Layout marks are placed.
                controller.ConfigurePreplacedEnemies(Array.Empty<Health>());
                controller.ConfigureEnemyPrefabs(Array.Empty<GameObject>());
                if (chestContentTable != null)
                {
                    if (!chestContentTable.TryValidate(out error))
                    { error = $"Room {node.RoomId} requires a valid chest content table. {error}"; return false; }
                    if (runProgress == null)
                    { error = $"Room {node.RoomId} needs Run progress to place a chest."; return false; }
                    RoomClearRewardSpawner chestRestorer = controller.GetComponent<RoomClearRewardSpawner>();
                    if (chestRestorer == null)
                        chestRestorer = controller.gameObject.AddComponent<RoomClearRewardSpawner>();
                    RoomChestSite chestSite = WithChestRewards(new RoomChestSite(instance, node.Template, state,
                        runProgress, graph != null && graph.Player != null ? graph.Player.transform : null,
                        generatedGraph?.FindFloor(node.FloorNumber)?.IsKeyFree == true));
                    chestRestorer.ConfigureChest(chestContentTable, chestSite,
                        RoomClearRewardSpawner.DeriveChestSeed(node.ContentSeed));
                    if (!RoomChestSpawner.TrySpawnAuthoredChests(chestContentTable, chestSite, node.ContentSeed,
                            out _, out error))
                    { error = $"Room {node.RoomId} could not place its Layout chests. {error}"; return false; }
                }

                error = null;
                return true;
            }

            RoomDefinition definition = node.Definition;
            GameObject[] prefabs = new GameObject[controller.SpawnPoints.Count];
            GameObject floorBossPrefab = node.Role == GeneratedRoomRole.Boss
                ? ResolveBossPrefab(node.FloorNumber)
                : null;
            for (int i = 0; i < prefabs.Length; i++)
                prefabs[i] = floorBossPrefab != null
                    ? floorBossPrefab
                    : definition.EncounterPrefabs[i % definition.EncounterPrefabs.Count];
            controller.ConfigurePreplacedEnemies(Array.Empty<Health>());
            controller.ConfigureEnemyPrefabs(prefabs);
            error = null;
            return true;
        }

        private static void DestroyFloor(GameObject floorRoot)
        {
            if (floorRoot == null) return;
            foreach (FloorAdvancePortal portal in floorRoot.GetComponentsInChildren<FloorAdvancePortal>(true))
                portal.ReleaseRuntimeBindings();
            foreach (RewardRoom rewardRoom in floorRoot.GetComponentsInChildren<RewardRoom>(true))
                rewardRoom.ReleaseRuntimeBindings();
            foreach (BossItemDrop bossDrop in floorRoot.GetComponentsInChildren<BossItemDrop>(true))
                bossDrop.ReleaseRuntimeBindings();
            floorRoot.SetActive(false);
            if (Application.isPlaying) Destroy(floorRoot); else DestroyImmediate(floorRoot);
        }

        private bool TryCreateBindings(
            GeneratedFloorGraph generatedGraph,
            out List<RoomBinding> bindings,
            out string error)
        {
            bindings = new List<RoomBinding>(generatedGraph.Nodes.Count);
            if (graph.Nodes.Count != generatedGraph.Nodes.Count)
            {
                error = $"Generated graph has {generatedGraph.Nodes.Count} rooms but the scene graph has {graph.Nodes.Count}.";
                return false;
            }

            Dictionary<string, RoomNode> sceneNodes = new(StringComparer.Ordinal);
            foreach (RoomNode sceneNode in graph.Nodes)
            {
                if (sceneNode == null || !sceneNodes.TryAdd(sceneNode.RoomId, sceneNode))
                {
                    error = $"Scene room ID '{sceneNode?.RoomId}' is empty or duplicated.";
                    return false;
                }
            }

            foreach (GeneratedRoomNode generatedNode in generatedGraph.Nodes)
            {
                if (!sceneNodes.TryGetValue(generatedNode.RoomId, out RoomNode sceneNode) ||
                    sceneNode.FloorNumber != generatedNode.FloorNumber ||
                    sceneNode.RoomNumber != generatedNode.RoomNumber)
                {
                    error = $"Generated room {generatedNode.RoomId} has no matching scene room instance.";
                    return false;
                }

                RoomController controller = sceneNode.ContentRoot != null
                    ? sceneNode.ContentRoot.GetComponentInChildren<RoomController>(true)
                    : null;
                if (controller == null)
                {
                    error = $"Scene room {sceneNode.RoomId} is missing RoomController.";
                    return false;
                }

                RewardRoom reward = sceneNode.ContentRoot.GetComponentInChildren<RewardRoom>(true);
                if (generatedNode.Definition.RoomType == RoomType.Reward && reward == null)
                {
                    error = $"Generated reward room {sceneNode.RoomId} has no verified RewardRoom instance.";
                    return false;
                }

                if (generatedNode.Definition.RoomType == RoomType.Boss)
                {
                    if (controller.PreplacedEnemies.Count != 1 ||
                        controller.PreplacedEnemies[0] == null ||
                        controller.PreplacedEnemies[0].GetComponent<BossController>() == null)
                    {
                        error = $"Generated boss room {sceneNode.RoomId} has no verified preplaced boss.";
                        return false;
                    }
                }
                else if (controller.SpawnPoints.Count == 0 && !generatedNode.IsCombatFree)
                {
                    error = $"Generated encounter room {sceneNode.RoomId} has no spawn points.";
                    return false;
                }

                if (!TryResolveDoorways(
                        sceneNode,
                        generatedNode,
                        sceneNodes,
                        out RoomDoorway[] orderedDoorways,
                        out error))
                {
                    return false;
                }

                bindings.Add(new RoomBinding(
                    generatedNode,
                    sceneNode,
                    controller,
                    reward,
                    orderedDoorways));
            }

            error = null;
            return true;
        }

        private static bool TryResolveDoorways(
            RoomNode sceneNode,
            GeneratedRoomNode generatedNode,
            IReadOnlyDictionary<string, RoomNode> sceneNodes,
            out RoomDoorway[] orderedDoorways,
            out string error)
        {
            orderedDoorways = null;
            Dictionary<string, RoomDoorway> existing = new(StringComparer.Ordinal);
            foreach (RoomDoorway doorway in sceneNode.Doorways)
            {
                if (doorway == null || doorway.Destination == null ||
                    !existing.TryAdd(doorway.Destination.RoomId, doorway))
                {
                    error = $"Scene room {sceneNode.RoomId} has a missing or duplicate doorway destination.";
                    return false;
                }
            }

            if (existing.Count != generatedNode.ConnectedRoomIds.Count)
            {
                error = $"Scene room {sceneNode.RoomId} has {existing.Count} doorways but generated room needs " +
                        $"{generatedNode.ConnectedRoomIds.Count}.";
                return false;
            }

            orderedDoorways = new RoomDoorway[generatedNode.ConnectedRoomIds.Count];
            for (int index = 0; index < generatedNode.ConnectedRoomIds.Count; index++)
            {
                string destinationId = generatedNode.ConnectedRoomIds[index];
                if (!sceneNodes.ContainsKey(destinationId) ||
                    !existing.TryGetValue(destinationId, out RoomDoorway doorway))
                {
                    error = $"Scene room {sceneNode.RoomId} is missing generated connection to {destinationId}.";
                    return false;
                }

                orderedDoorways[index] = doorway;
            }

            error = null;
            return true;
        }

        private static void ApplyDefinition(RoomBinding binding)
        {
            RoomDefinition definition = binding.GeneratedNode.Definition;
            binding.SceneNode.ApplyGeneratedDefinition(definition);

            if (binding.Reward != null)
            {
                binding.Reward.gameObject.SetActive(definition.RoomType == RoomType.Reward);
            }

            if (definition.RoomType == RoomType.Boss)
            {
                return;
            }

            GameObject[] encounterPrefabs = new GameObject[binding.Controller.SpawnPoints.Count];
            for (int index = 0; index < encounterPrefabs.Length; index++)
            {
                encounterPrefabs[index] =
                    definition.EncounterPrefabs[index % definition.EncounterPrefabs.Count];
            }

            binding.Controller.ConfigurePreplacedEnemies(Array.Empty<Health>());
            binding.Controller.ConfigureEnemyPrefabs(encounterPrefabs);
        }

        private void ApplyDoorways(RoomBinding binding)
        {
            foreach (RoomDoorway doorway in binding.OrderedDoorways)
            {
                GeneratedRoomNode destinationGenerated = FindGeneratedNode(doorway.Destination.RoomId);
                bool requiresKey = destinationGenerated?.RequiresKey == true;
                DoorController visual = doorway.GetComponentInChildren<DoorController>();
                visual?.ConfigureVisualKind(ConnectionVisualKind(binding.GeneratedNode, destinationGenerated));
                doorway.Configure(
                    graph,
                    binding.SceneNode,
                    doorway.Destination,
                    doorway.DestinationEntryPoint,
                    doorway.RequiredClearedRoom,
                    doorway.AllowsOneWay,
                    requiresKey,
                    runProgress?.GetRoomState(destinationGenerated?.RoomId),
                    visual);
            }

            binding.SceneNode.SetDoorways(binding.OrderedDoorways);
        }

        public static DoorVisualKind ConnectionVisualKind(GeneratedRoomNode source, GeneratedRoomNode destination,
            bool isSecret = false)
        {
            bool HasRole(GeneratedRoomRole role) => source?.Role == role || destination?.Role == role;
            if (isSecret || HasRole(GeneratedRoomRole.Secret)) return DoorVisualKind.SecretPassage;
            if (HasRole(GeneratedRoomRole.Boss)) return DoorVisualKind.Boss;
            if (HasRole(GeneratedRoomRole.Treasure)) return DoorVisualKind.KeyLockedTreasure;
            if (HasRole(GeneratedRoomRole.Shop)) return DoorVisualKind.Shop;
            return DoorVisualKind.Normal;
        }

        private GeneratedRoomNode FindGeneratedNode(string roomId)
        {
            if (generatedGraph != null)
            {
                foreach (GeneratedRoomNode node in generatedGraph.Nodes)
                    if (string.Equals(node.RoomId, roomId, StringComparison.Ordinal)) return node;
            }
            return null;
        }

        private sealed class RoomBinding
        {
            public RoomBinding(
                GeneratedRoomNode generatedNode,
                RoomNode sceneNode,
                RoomController controller,
                RewardRoom reward,
                RoomDoorway[] orderedDoorways)
            {
                GeneratedNode = generatedNode;
                SceneNode = sceneNode;
                Controller = controller;
                Reward = reward;
                OrderedDoorways = orderedDoorways;
            }

            public GeneratedRoomNode GeneratedNode { get; }
            public RoomNode SceneNode { get; }
            public RoomController Controller { get; }
            public RewardRoom Reward { get; }
            public RoomDoorway[] OrderedDoorways { get; }
        }
    }
}
