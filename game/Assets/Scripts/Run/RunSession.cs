using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using TrickalFanGame.Combat;
using TrickalFanGame.Data;
using TrickalFanGame.Enemy;
using TrickalFanGame.Item;
using TrickalFanGame.Meta;
using TrickalFanGame.Network;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEngine;

namespace TrickalFanGame.Run
{
    [DefaultExecutionOrder(-300)]
    public sealed class RunSession : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Health playerHealth;
        [SerializeField] private PlayerDeathReason playerDeathReason;
        [SerializeField] private RunProgress runProgress;
        [SerializeField] private BossController boss;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PlayerProgressClient playerProgressClient;
        [SerializeField] private GameRunResultTransition resultTransition;
        [SerializeField] private GameOverSequence gameOverSequence;

        [Header("Run identity")]
        [SerializeField] private string userId = "00000000-0000-4000-8000-000000000001";
        [SerializeField] private string characterId = "erpin";
        [SerializeField] private bool waitForCharacterSelection;

        [Header("Result status")]
        [SerializeField] private string statusMessage = "Run not started.";
        [SerializeField] private string lastRunId;

        private DateTime startedAt;
        private float startedRealtime;
        private bool hasStarted;
        private bool hasEnded;
        private bool shouldSaveResult = true;
        private bool isSaveInFlight;
        private bool canRetrySave;
        private bool hasConfirmedGameOver;
        private string clientRunId;
        private CreateRunRequest pendingRequest;
        private IGameApiClient apiClient;
        private static int? lastGeneratedRunSeed;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: the next Run starts with this seed instead of a random one, then it clears.
        public static int? DevelopmentSeedOverride { get; set; }
        public DevelopmentPlaytestRecord DevelopmentPlaytest { get; private set; }
        public static string LastDevelopmentPlaytestReport { get; private set; }

        private void RecordDevelopmentFloor(int floor, int room)
        { DevelopmentPlaytest?.EnterFloor(floor, Time.realtimeSinceStartupAsDouble); }

        private void RecordDevelopmentItemUse(ItemDefinition item)
        { DevelopmentPlaytest?.RecordItemUse(item != null ? item.ItemId : null); }

        private PlayerSpellSlot DevelopmentSpellSlot => inventory != null ? inventory.GetComponent<PlayerSpellSlot>() : null;
        // Power-1: 권능 uses go to the same local item-use record (contract 23 §9.4).
        private PlayerPowerSlot DevelopmentPowerSlot => inventory != null ? inventory.GetComponent<PlayerPowerSlot>() : null;

        private void FinishDevelopmentPlaytest(string outcome)
        {
            if (DevelopmentPlaytest?.Finish(outcome, Time.realtimeSinceStartupAsDouble) != true) return;
            LastDevelopmentPlaytestReport = DevelopmentPlaytest.Format(Time.realtimeSinceStartupAsDouble);
            Debug.Log(LastDevelopmentPlaytestReport, this);
        }
#endif

        public bool HasStarted => hasStarted;
        public bool HasEnded => hasEnded;
        public bool IsCleared { get; private set; }
        public string UserId => userId;
        public string CharacterId => characterId;
        public string ClientRunId => clientRunId;
        public CreateRunRequest PendingRequest => pendingRequest;
        public bool IsSaveInFlight => isSaveInFlight;
        public bool CanRetrySave => canRetrySave;
        public string StatusMessage => statusMessage;
        public string LastRunId => lastRunId;
        public RunProgress Progress => runProgress;
        public GameRunResultTransition ResultTransition => resultTransition;
        public GameOverSequence GameOverSequence => gameOverSequence;
        public int RunSeed => runProgress != null && runProgress.HasRunSeed ? runProgress.RunSeed : 0;

        public void Configure(Health configuredPlayer, RunProgress configuredProgress, BossController configuredBoss)
        {
            playerHealth = configuredPlayer;
            runProgress = configuredProgress;
            boss = configuredBoss;
            playerDeathReason = playerHealth != null ? playerHealth.GetComponent<PlayerDeathReason>() : null;
        }

        public void SetWaitForCharacterSelection(bool shouldWait)
        {
            waitForCharacterSelection = shouldWait;
        }

        public void SetResultSavingEnabled(bool enabled)
        {
            shouldSaveResult = enabled;
        }

        public void ConfigureMetaProgression(PlayerProgressClient configuredProgressClient)
        {
            playerProgressClient = configuredProgressClient;
        }

        public void ConfigureInventory(PlayerInventory configuredInventory)
        {
            inventory = configuredInventory;
        }

        public void ConfigureResultTransition(GameRunResultTransition configuredTransition)
        {
            resultTransition = configuredTransition;
        }

        public void ConfigureGameOverSequence(GameOverSequence configuredSequence)
        {
            gameOverSequence = configuredSequence;
        }

        public void SetApiClient(IGameApiClient configuredApiClient)
        {
            apiClient = configuredApiClient;
        }

        public bool ConfigureLaunchIdentity(string configuredUserId, string configuredNickname,
            string configuredCharacterId)
        {
            if (hasStarted || hasEnded || string.IsNullOrWhiteSpace(configuredUserId) ||
                string.IsNullOrWhiteSpace(configuredNickname) || string.IsNullOrWhiteSpace(configuredCharacterId))
            {
                return false;
            }

            userId = configuredUserId;
            characterId = configuredCharacterId;
            waitForCharacterSelection = false;
            playerProgressClient?.Configure(configuredNickname, null, null);
            return true;
        }

        public DifficultyDefinition Difficulty { get; private set; }

        internal void SetDifficulty(DifficultyDefinition definition)
        {
            Difficulty = definition;
            RunDifficulty.Attach(this);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SetDevelopmentDifficulty(DifficultyDefinition option)
        {
            if (option != null && !hasEnded) SetDifficulty(option);
        }
#endif

        private void Awake()
        {
            if (Difficulty == null) SetDifficulty(RunDifficulty.Get(RunDifficulty.Normal));
            if (playerHealth == null)
            {
                playerHealth = FindFirstObjectByType<PlayerMovement>()?.GetComponent<Health>();
            }

            if (runProgress == null)
            {
                runProgress = FindFirstObjectByType<RunProgress>();
            }

            if (playerHealth != null && playerDeathReason == null)
            {
                playerDeathReason = playerHealth.GetComponent<PlayerDeathReason>();
                if (playerDeathReason == null)
                {
                    playerDeathReason = playerHealth.gameObject.AddComponent<PlayerDeathReason>();
                }
            }

            if (playerHealth != null && inventory == null)
            {
                inventory = playerHealth.GetComponent<PlayerInventory>();
            }

            if (playerProgressClient == null)
            {
                playerProgressClient = FindFirstObjectByType<PlayerProgressClient>();
            }

            apiClient ??= ApiClient.Instance;

            EnsureRunSeed();
        }

        private void Start()
        {
            var hud = FindFirstObjectByType<TrickalFanGame.Frontend.GameHudView>(FindObjectsInactive.Include);
            if (hud != null && hud.HighGradeCooldownText != null)
                TrickalFanGame.Frontend.DifficultyBadge.Show(hud.transform, hud.HighGradeCooldownText.font, this);
            if (waitForCharacterSelection)
            {
                statusMessage = "Select a character to begin.";
                return;
            }

            PrepareAndBeginRun(characterId, null);
        }

        public bool PrepareAndBeginRun(string selectedCharacterId, Action<bool> onCompleted)
        {
            if (hasStarted || hasEnded || string.IsNullOrWhiteSpace(selectedCharacterId))
            {
                onCompleted?.Invoke(false);
                return false;
            }

            if (playerProgressClient == null)
            {
                bool started = BeginRun(selectedCharacterId);
                onCompleted?.Invoke(started);
                return started;
            }

            // Offline first: the Run starts now from this PC's last confirmed progression and elif. The profile
            // lookup can take seconds or never answer, so it only refreshes them when it does; a slow or missing
            // server never delays or blocks play.
            if (!BeginRun(selectedCharacterId))
            {
                onCompleted?.Invoke(false);
                return false;
            }

            playerProgressClient.LoadAndApply(selectedCharacterId, _ => OnProgressionLoaded());
            onCompleted?.Invoke(true);
            return true;
        }

        // The lookup answered after the Run started: its skill levels are already applied by PlayerProgressClient;
        // the server's elif balance and upgrade levels replace the cached ones (elif gained or spent is kept).
        private void OnProgressionLoaded()
        {
            if (hasEnded || playerProgressClient == null) return;
            if (!string.IsNullOrWhiteSpace(playerProgressClient.ResolvedUserId))
                userId = playerProgressClient.ResolvedUserId;
            if (playerProgressClient.HasFreshElifMeta) ApplyElifStart(playerProgressClient.LoadedElifMeta, "server");
        }

        public bool BeginRun(string selectedCharacterId)
        {
            if (hasStarted || hasEnded || string.IsNullOrWhiteSpace(selectedCharacterId))
            {
                return false;
            }

            if (!EnsureRunSeed())
            {
                return false;
            }

            if (playerProgressClient != null && !playerProgressClient.IsAppliedFor(selectedCharacterId))
            {
                playerProgressClient.ApplyFallback(
                    selectedCharacterId,
                    "The Run started without a completed online lookup.");
            }

            characterId = selectedCharacterId;
            // Exclusive-0: character-exclusive artifact effects follow the Run's character.
            if (inventory != null) inventory.ConfigureCharacter(characterId);
            // Elif-3: the Run spends from the saved balance and levels it started with (contract 27 §4.3, §13).
            // The game plays the same without the server: an offline start uses the last confirmed values.
            if (playerProgressClient != null && playerProgressClient.HasFreshElifMeta)
                ApplyElifStart(playerProgressClient.LoadedElifMeta, "server");
            else
                ApplyElifStart(playerProgressClient != null
                    ? playerProgressClient.LoadedElifMeta ??
                      PlayerProgressClient.LoadCachedElifMeta(playerProgressClient.UserNickname)
                    : null, "cache");
            clientRunId = Guid.NewGuid().ToString();
            startedAt = DateTime.UtcNow;
            startedRealtime = Time.realtimeSinceStartup;
            hasStarted = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FloorGenerator developmentGenerator = FindFirstObjectByType<FloorGenerator>();
            DevelopmentPlaytest = new DevelopmentPlaytestRecord(RunSeed, runProgress.CurrentFloor,
                Time.realtimeSinceStartupAsDouble, characterId, developmentGenerator?.RoomContentVersion ?? 0,
                developmentGenerator?.EncounterContentVersion ?? 0);
            runProgress.RoomChanged += RecordDevelopmentFloor;
            if (DevelopmentSpellSlot != null) DevelopmentSpellSlot.ItemUsed += RecordDevelopmentItemUse;
            if (DevelopmentPowerSlot != null) DevelopmentPowerSlot.PowerUsed += RecordDevelopmentItemUse;
#endif
            statusMessage = $"Run in progress: {characterId}.";

            if (playerHealth != null)
            {
                playerHealth.Died += OnPlayerDied;
            }
            if (boss != null)
            {
                boss.Died += OnBossDied;
            }
            if (runProgress != null)
            {
                runProgress.FinalBossCleared += OnFinalBossCleared;
            }

            Debug.Log($"[RunSession] Started with character {characterId} and seed {RunSeed}.", this);
            return true;
        }

        private bool EnsureRunSeed()
        {
            if (runProgress == null)
            {
                statusMessage = "Run cannot start without RunProgress.";
                Debug.LogError($"[RunSession] {statusMessage}", this);
                return false;
            }

            if (runProgress.HasRunSeed)
            {
                return true;
            }

            int generatedSeed = CreateRunSeed();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DevelopmentSeedOverride.HasValue)
            {
                generatedSeed = DevelopmentSeedOverride.Value;
                DevelopmentSeedOverride = null;
            }
#endif
            if (runProgress.TryInitializeRunSeed(generatedSeed, out string error))
            {
                return true;
            }

            statusMessage = $"Run seed initialization failed: {error}";
            Debug.LogError($"[RunSession] {statusMessage}", this);
            return false;
        }

        private static int CreateRunSeed()
        {
            byte[] bytes = new byte[sizeof(int)];
            int generatedSeed;
            do
            {
                using RandomNumberGenerator generator = RandomNumberGenerator.Create();
                generator.GetBytes(bytes);
                generatedSeed = BitConverter.ToInt32(bytes, 0);
            }
            while (lastGeneratedRunSeed.HasValue && generatedSeed == lastGeneratedRunSeed.Value);

            lastGeneratedRunSeed = generatedSeed;
            return generatedSeed;
        }

        private void OnDestroy()
        {
            RunDifficulty.Detach(this);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FinishDevelopmentPlaytest("INTERRUPTED");
#endif
            UnbindRunEvents();
        }

        private string deathDescription;

        private void OnPlayerDied()
        {
            if (!hasStarted || hasEnded) return;
            deathDescription = PlayerDeathReason.Describe(playerHealth.KillingBlow);
            EndRun(false, playerDeathReason != null ? playerDeathReason.CurrentReason : "UNKNOWN");
        }
        private void OnBossDied()
        {
            runProgress?.RecordKill();
            EndRun(true, null);
        }
        private void OnFinalBossCleared() => EndRun(true, null);

        private void EndRun(bool isCleared, string deathReason)
        {
            if (!hasStarted || hasEnded)
            {
                return;
            }

            hasEnded = true;
            IsCleared = isCleared;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FinishDevelopmentPlaytest(isCleared ? "CLEARED" : $"DIED:{deathReason}");
#endif
            runProgress?.StopProgression();
            var endedAt = DateTime.UtcNow;
            pendingRequest = new CreateRunRequest
            {
                clientRunId = clientRunId,
                userId = userId,
                characterId = characterId,
                gameVersion = Application.version,
                startedAt = startedAt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                endedAt = endedAt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ"),
                playTime = Mathf.Max(0, Mathf.RoundToInt(Time.realtimeSinceStartup - startedRealtime)),
                reachedFloor = Mathf.Max(1, runProgress != null ? runProgress.CurrentFloor : 1),
                isCleared = isCleared,
                killCount = runProgress != null ? runProgress.KillCount : 0,
                deathReason = deathReason,
                items = BuildRunItems(endedAt),
                elif = BuildRunElif(),
                luck = RunEndLuck(),
                difficulty = RunDifficultyId()
            };

            if (!shouldSaveResult)
            {
                statusMessage = isCleared ? "Run cleared." : "Run ended.";
                Debug.Log($"[RunSession] {statusMessage} Result saving is disabled.", this);
                return;
            }

            // Offline-1: the experience this Run gives by the Backend rules, used until the server confirms it.
            LocalPendingRunStorage.RecordRunExperience(clientRunId, CalculateRunExperience(pendingRequest, inventory));

            // UX-0: a death waits for the GAME OVER sequence and its confirm input before the result screen.
            // The request is queued locally now, so quitting during the sequence still saves it once later.
            if (!isCleared && gameOverSequence != null &&
                gameOverSequence.TryBegin(playerHealth != null ? playerHealth.transform : null, OnGameOverConfirmed))
            {
                LocalPendingRunStorage.Save(pendingRequest);
                BeginPresentationWork();
                statusMessage = "Run ended. GAME OVER.";
                return;
            }

            // The last boss's clear: 에르핀's jump for joy after the boss's defeat presentation (truck), the iris,
            // VICTORY and its confirm input before the result screen. Queued locally now, like a death.
            if (isCleared && gameOverSequence != null &&
                gameOverSequence.TryBeginVictory(playerHealth != null ? playerHealth.transform : null,
                    OnGameOverConfirmed))
            {
                LocalPendingRunStorage.Save(pendingRequest);
                BeginPresentationWork();
                statusMessage = "Run cleared. VICTORY.";
                return;
            }

            // Without the sequence a clear still waits for the boss's defeat presentation before the result screen.
            if (isCleared && BossDefeatPresentation.Remaining > 0f && isActiveAndEnabled)
            {
                LocalPendingRunStorage.Save(pendingRequest);
                statusMessage = "Run cleared. Victory presentation...";
                StartCoroutine(OpenResultAfterBossDefeat());
                return;
            }

            OpenResult();
        }

        // Game time, so a pause holds the result too; capped in case a presentation never ends.
        public const float MaxBossDefeatWait = 8f;

        private System.Collections.IEnumerator OpenResultAfterBossDefeat()
        {
            float waited = 0f;
            while (BossDefeatPresentation.Remaining > 0f && waited < MaxBossDefeatWait)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            OpenResult();
        }

        // Balance-1: while GAME OVER or VICTORY plays, the result scene loads and the Run's save is sent, so the
        // confirm opens a result that is ready to show.
        private void BeginPresentationWork()
        {
            if (resultTransition != null) resultTransition.PreloadResult();
            RunSubmission.BeginEarly(GetValidApiClient(), pendingRequest,
                playerProgressClient != null ? playerProgressClient.UserNickname : null);
        }

        private void OnGameOverConfirmed()
        {
            if (hasConfirmedGameOver || pendingRequest == null) return;
            hasConfirmedGameOver = true;
            OpenResult();
        }

        private void OpenResult()
        {
            statusMessage = IsCleared ? "Run cleared. Saving result..." : "Run ended. Saving result...";
            if (resultTransition != null && resultTransition.TryTransition(
                    pendingRequest, playerProgressClient != null ? playerProgressClient.AppliedProgress : null,
                    GetValidApiClient(), ResultItemRarities(), deathDescription, SubmitPendingRun))
            {
                return;
            }
            SubmitPendingRun();
        }

        private Dictionary<string, ItemRarity> ResultItemRarities()
        {
            Dictionary<string, ItemRarity> rarities = new();
            if (inventory == null || pendingRequest.items == null) return rarities;

            foreach (RunItemDto item in pendingRequest.items)
                if (!string.IsNullOrEmpty(item?.itemId) && inventory.TryGetRecordedRarity(item.itemId, out ItemRarity rarity))
                    rarities[item.itemId] = rarity;

            return rarities;
        }

        public bool RetrySave()
        {
            if (!hasEnded || pendingRequest == null || isSaveInFlight || !canRetrySave)
            {
                return false;
            }

            SubmitPendingRun();
            return true;
        }

        public bool TryAbandonToHome()
        {
            if (!hasStarted || hasEnded || isSaveInFlight || resultTransition == null ||
                !resultTransition.CanLoadFrontend())
            {
                return false;
            }

            hasEnded = true;
            shouldSaveResult = false;
            canRetrySave = false;
            pendingRequest = null;
            statusMessage = "Run abandoned. Returning home.";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FinishDevelopmentPlaytest("ABANDONED");
#endif
            runProgress?.StopProgression();
            UnbindRunEvents();
            return resultTransition.TryReturnHomeWithoutResult();
        }

        public bool TryRestartRun()
        {
            string nickname = playerProgressClient != null ? playerProgressClient.UserNickname : null;
            if (!hasStarted || hasEnded || isSaveInFlight || resultTransition == null ||
                !resultTransition.CanReloadGame() || string.IsNullOrWhiteSpace(nickname))
            {
                return false;
            }

            hasEnded = true;
            shouldSaveResult = false;
            canRetrySave = false;
            pendingRequest = null;
            statusMessage = $"Restarting Run with {characterId}.";
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            FinishDevelopmentPlaytest("RESTARTED");
#endif
            runProgress?.StopProgression();
            UnbindRunEvents();
            return resultTransition.TryRestartRun(userId, nickname, characterId, GetValidApiClient());
        }

        private void SubmitPendingRun()
        {
            IGameApiClient client = GetValidApiClient();
            if (client == null)
            {
                OnSaveFailure("ApiClient is unavailable.");
                return;
            }

            isSaveInFlight = true;
            canRetrySave = false;
            if (RunSubmission.TryAttachEarly(pendingRequest.clientRunId, OnSaveSuccess, OnSaveFailure)) return;
            RunSubmission.Post(client, pendingRequest,
                playerProgressClient != null ? playerProgressClient.UserNickname : null, OnSaveSuccess, OnSaveFailure);
        }

        // Development grants stay out of the request. The gain is capped at the Backend's per-Run limit so an
        // unusual Run still saves its record and experience. Upgrade levels bought in the Run go in buying order;
        // development overrides are never bought, so they never appear.
        public static RunElifDto BuildRunElif(RunProgress progress)
        {
            List<RunElifUpgradePurchaseDto> purchases = new();
            if (progress != null)
                foreach (ShopUpgradePurchase purchase in progress.ShopUpgradePurchases)
                    purchases.Add(new RunElifUpgradePurchaseDto
                    {
                        upgradeId = purchase.UpgradeId,
                        level = purchase.Level,
                        floor = purchase.Floor,
                        order = purchase.Order
                    });
            return new RunElifDto
            {
                gained = progress != null ? Mathf.Clamp(progress.ElifGained, 0, PermanentElif.RunGainMax) : 0,
                spent = progress != null ? Mathf.Max(0, progress.ElifSpent) : 0,
                upgradePurchases = purchases.ToArray()
            };
        }

        // Sets only the starting balance and levels; elif gained or spent meanwhile is kept, so applying the cached
        // values first and the server's values later is safe.
        private void ApplyElifStart(ElifMetaDto saved, string source)
        {
            if (runProgress == null) return;
            List<CreateRunRequest> pendingRuns = LocalPendingRunStorage.LoadAll(userId);
            ElifRunStart start = ComputeElifStart(saved, pendingRuns);
            runProgress.ConfigureElifStart(start.Balance, start.UpgradeLevels, null, true);
            Debug.Log($"[RunSession] Elif start {start.Balance} from {source} " +
                      $"(saved {(saved != null ? saved.elifBalance.ToString() : "none")}, pending {pendingRuns.Count}).",
                this);
        }

        public sealed class ElifRunStart
        {
            public int Balance;
            public Dictionary<string, int> UpgradeLevels = new(StringComparer.Ordinal);
        }

        // Contract 27 §4.3: start = saved balance (this start's profile lookup, or the last confirmed value cached on
        // this PC, or 0) − what pending earlier Runs spent (their gains count only once they are saved); levels =
        // saved levels raised by what pending Runs bought. RunSubmission sends a Run that bought upgrades after
        // those pending Runs, so its levels never reach the server out of order.
        public static ElifRunStart ComputeElifStart(ElifMetaDto meta, IReadOnlyList<CreateRunRequest> pendingRequests)
        {
            ElifRunStart start = new() { Balance = meta != null ? Mathf.Max(0, meta.elifBalance) : 0 };
            if (meta?.shopUpgrades != null)
                foreach (ShopUpgradeLevelDto level in meta.shopUpgrades)
                    if (level != null && !string.IsNullOrWhiteSpace(level.upgradeId) && level.level > 0)
                        start.UpgradeLevels[level.upgradeId] = level.level;

            if (pendingRequests != null)
                foreach (CreateRunRequest request in pendingRequests)
                {
                    RunElifDto elif = request?.elif;
                    if (elif == null) continue;
                    start.Balance -= Mathf.Max(0, elif.spent);
                    if (elif.upgradePurchases == null) continue;
                    foreach (RunElifUpgradePurchaseDto purchase in elif.upgradePurchases)
                    {
                        if (purchase == null || string.IsNullOrWhiteSpace(purchase.upgradeId)) continue;
                        start.UpgradeLevels[purchase.upgradeId] = Mathf.Max(purchase.level,
                            start.UpgradeLevels.TryGetValue(purchase.upgradeId, out int saved) ? saved : 0);
                    }
                }

            start.Balance = Mathf.Clamp(start.Balance, 0, PermanentElif.BalanceMax);
            return start;
        }

        private RunElifDto BuildRunElif() => BuildRunElif(runProgress);

        // Diff-3: the difficulty recorded with the Run. A development-panel switch (F1) during the Run records the
        // difficulty active when it ended.
        private string RunDifficultyId() =>
            Difficulty != null && !string.IsNullOrEmpty(Difficulty.id) ? Difficulty.id : RunDifficultyIds.Normal;

        // Luck-3: the luck the Run ended with, read from the Run's player (the same total the game rolls with).
        private int RunEndLuck() =>
            playerHealth != null && playerHealth.TryGetComponent(out PlayerLuck luck) ? luck.Total : Luck.Current;

        // calculateRunExperience over the request's items. An item without a recorded rarity counts as Common;
        // the server's value replaces this one when the Run is saved.
        public static int CalculateRunExperience(CreateRunRequest request, PlayerInventory runInventory)
        {
            if (request == null) return 0;
            List<ItemRarity> rarities = new();
            if (request.items != null)
                foreach (RunItemDto item in request.items)
                    rarities.Add(runInventory != null && runInventory.TryGetRecordedRarity(item?.itemId, out ItemRarity rarity)
                        ? rarity
                        : ItemRarity.Common);
            return MetaProgressionRules.CalculateRunExperience(request.reachedFloor, request.killCount, rarities);
        }

        private RunItemDto[] BuildRunItems(DateTime endedAt)
        {
            if (inventory == null || inventory.AcquiredItems.Count == 0)
            {
                return Array.Empty<RunItemDto>();
            }

            RunItemDto[] result = new RunItemDto[inventory.AcquiredItems.Count];
            for (int index = 0; index < result.Length; index++)
            {
                AcquiredItem item = inventory.AcquiredItems[index];
                double elapsedSeconds = Math.Max(0d, item.AcquiredRealtime - startedRealtime);
                DateTime acquiredAt = startedAt.AddSeconds(elapsedSeconds);
                if (acquiredAt > endedAt)
                {
                    acquiredAt = endedAt;
                }

                result[index] = new RunItemDto
                {
                    itemId = item.ItemId,
                    floor = item.Floor,
                    order = item.Order,
                    acquiredAt = acquiredAt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ")
                };
            }

            return result;
        }

        private IGameApiClient GetValidApiClient()
        {
            // Unity objects destroyed at runtime report as == null but not ReferenceEquals null
            if (apiClient != null && (apiClient is not UnityEngine.Object obj || obj != null))
            {
                return apiClient;
            }
            return ApiClient.Instance;
        }

        private void OnSaveSuccess(CreateRunResponse response)
        {
            isSaveInFlight = false;
            canRetrySave = false;

            if (response?.data == null)
            {
                OnSaveFailure("Run response data is unavailable.");
                return;
            }

            LocalPendingRunStorage.Remove(pendingRequest.clientRunId);
            lastRunId = response.data.runId;
            playerProgressClient?.ShowRunResult(response.data);
            CharacterProgressDto progress = response.data.progress;
            statusMessage = progress == null
                ? $"Saved run: {lastRunId}"
                : $"Saved {lastRunId}: +{response.data.experienceGained} XP, " +
                  $"Lv.{progress.level}, XP {progress.experience}/{progress.experienceToNextLevel}, " +
                  $"points {progress.skillPoints}, skills " +
                  $"{progress.lowGradeSkillLevel}/{progress.highGradeSkillLevel}.";
            Debug.Log($"[RunSession] {statusMessage}");
        }

        private void OnSaveFailure(string error)
        {
            isSaveInFlight = false;
            canRetrySave = true;
            LocalPendingRunStorage.Save(pendingRequest);
            statusMessage = $"Run ended; save failed: {error}";
            Debug.LogWarning($"[RunSession] {statusMessage}");
        }

        private void UnbindRunEvents()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (runProgress != null) runProgress.RoomChanged -= RecordDevelopmentFloor;
            if (DevelopmentSpellSlot != null) DevelopmentSpellSlot.ItemUsed -= RecordDevelopmentItemUse;
            if (DevelopmentPowerSlot != null) DevelopmentPowerSlot.PowerUsed -= RecordDevelopmentItemUse;
#endif
            if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
            if (boss != null) boss.Died -= OnBossDied;
            if (runProgress != null) runProgress.FinalBossCleared -= OnFinalBossCleared;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development overlay only. Release builds queue a failed save (LocalPendingRunStorage) and resend it later.
        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 520, canRetrySave ? 76 : 45));
            GUILayout.Label(statusMessage, GUI.skin.box);
            if (canRetrySave && GUILayout.Button("Retry save with the same Run ID"))
            {
                RetrySave();
            }
            GUILayout.EndArea();
        }
#endif
    }
}
