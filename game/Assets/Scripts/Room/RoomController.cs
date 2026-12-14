using System;
using System.Collections.Generic;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Room
{
    [RequireComponent(typeof(Collider2D))]
    public sealed class RoomController : MonoBehaviour
    {
        [Header("Progress")]
        [SerializeField, Min(1)] private int floorNumber = 1;
        [SerializeField, Min(1)] private int roomNumber = 1;
        [SerializeField] private RunProgress runProgress;

        [Header("Encounter")]
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private GameObject[] enemyPrefabs = Array.Empty<GameObject>();
        [SerializeField] private Transform[] spawnPoints = Array.Empty<Transform>();
        [SerializeField] private Health[] preplacedEnemies = Array.Empty<Health>();
        [SerializeField] private DoorController[] doors = Array.Empty<DoorController>();

        private readonly Dictionary<Health, Action> enemyDeathHandlers = new();
        private readonly List<Health> summonedEnemies = new();
        // Drop-0: the wave slot of each living champion, for its kill reward.
        private readonly Dictionary<Health, int> championSlots = new();
        private EncounterRuntimeWave[] encounterWaves = Array.Empty<EncounterRuntimeWave>();
        private Health playerHealth;
        // Diff-1: where the player walked in, so a crowded wave drops the enemies nearest that door.
        private Vector3 entryPosition;
        private RoomRunState runState;
        private RoomClearRewardSpawner clearRewardSpawner;
        private EliteKillReward eliteKillReward;
        private ChampionKillReward championKillReward;

        public RoomState State { get; private set; } = RoomState.Waiting;
        public int AliveEnemyCount => enemyDeathHandlers.Count;
        public IReadOnlyCollection<Health> AliveEnemies => enemyDeathHandlers.Keys;

        // Every living enemy an effect aimed at "the whole room" may hit: the Encounter's enemies plus what a boss
        // summoned (부스러기·크레용 용사의 쫄따구), which also stay after the boss falls (Enemy-7).
        public IEnumerable<Health> EffectTargets
        {
            get
            {
                foreach (Health enemy in enemyDeathHandlers.Keys) yield return enemy;
                summonedEnemies.RemoveAll(enemy => enemy == null || enemy.IsDead);
                foreach (Health enemy in summonedEnemies)
                    if (!enemyDeathHandlers.ContainsKey(enemy)) yield return enemy;
            }
        }
        public bool HasStarted { get; private set; }
        public bool IsProgressionStopped { get; private set; }
        public int FloorNumber => floorNumber;
        public int RoomNumber => roomNumber;
        public int CurrentWaveNumber { get; private set; }
        public int WaveCount => encounterWaves.Length;
        public IReadOnlyList<EncounterRuntimeWave> EncounterWaves => encounterWaves;
        public IReadOnlyList<GameObject> EnemyPrefabs => enemyPrefabs;
        public IReadOnlyList<Transform> SpawnPoints => spawnPoints;
        public IReadOnlyList<Health> PreplacedEnemies => preplacedEnemies;

        public event Action<RoomState> StateChanged;
        public EliteKillReward EliteKillReward => eliteKillReward;
        public ChampionKillReward ChampionKillReward => championKillReward;
        public event Action<GameObject> EnemySpawned;
        public event Action<int> WaveStarted;
        public event Action<int> WaveCompleted;

        // Wave-0 (docs/42): in a room of two or more waves, each wave's number shows as it begins (wave number,
        // wave count). Static, so the HUD needs no reference to the room the player is in.
        public static event Action<RoomController, int, int> WaveAnnounced;
        public const float WaveDropSeconds = 0.4f;
        public const int WaveCountdownSeconds = 3;
        public const float WaveTransitionSeconds = WaveDropSeconds + WaveCountdownSeconds;
        // 2026-12-15 user: the marks show with the 3·2·1 countdown, not only in its last second.
        public const float WaveSpawnPreviewSeconds = WaveCountdownSeconds;
        public const string SpawnMarkerName = "Wave spawn preview";
        public const float SpawnMarkerMinimumRadius = 0.45f;
        // Amber, not the red of an explosion: an enemy appears here, the mark itself never hurts.
        public static readonly Color SpawnMarkerColor = new(1f, 0.78f, 0.18f, 0.95f);
        // 2026-12-15 user: a solid yellow ring with the inside filled in the same yellow, not dashes.
        public const float SpawnMarkerFillAlpha = 0.3f;
        private readonly List<DashedRadiusIndicator> incomingMarkers = new();
        private int incomingWaveIndex = -1;
        private double incomingWaveAt;
        private bool markersStarted;

        public float IncomingWaveRemaining => IsWaveIncoming
            ? Mathf.Max(0f, (float)(incomingWaveAt - Time.timeAsDouble)) : 0f;

        public bool IsWaveIncoming => incomingWaveIndex >= 0;
        public int IncomingWaveNumber => incomingWaveIndex + 1;
        public IReadOnlyList<DashedRadiusIndicator> IncomingSpawnMarkers => incomingMarkers;

        public void BindRunState(RoomRunState configuredState, bool startsCleared)
        {
            runState = configuredState;
            if (runState != null && (runState.IsCleared || startsCleared))
            {
                if (startsCleared && !runState.IsCleared) runState.MarkPreCleared();
                HasStarted = true;
                State = RoomState.Cleared;
                SetDoorsLocked(false);
            }
        }

        public void Configure(
            int configuredFloorNumber,
            int configuredRoomNumber,
            RunProgress configuredRunProgress,
            GameObject configuredEnemyPrefab,
            Transform[] configuredSpawnPoints,
            DoorController[] configuredDoors)
        {
            floorNumber = Mathf.Max(1, configuredFloorNumber);
            roomNumber = Mathf.Max(1, configuredRoomNumber);
            runProgress = configuredRunProgress;
            enemyPrefab = configuredEnemyPrefab;
            enemyPrefabs = Array.Empty<GameObject>();
            spawnPoints = configuredSpawnPoints ?? Array.Empty<Transform>();
            doors = configuredDoors ?? Array.Empty<DoorController>();
            SetDoorsLocked(false);
        }

        public void ConfigurePreplacedEnemies(Health[] configuredPreplacedEnemies)
        {
            preplacedEnemies = configuredPreplacedEnemies ?? Array.Empty<Health>();
        }

        public void ConfigureEnemyPrefabs(GameObject[] configuredEnemyPrefabs)
        {
            enemyPrefab = null;
            enemyPrefabs = configuredEnemyPrefabs ?? Array.Empty<GameObject>();
            encounterWaves = Array.Empty<EncounterRuntimeWave>();
        }

        public void ConfigureEnemyPrefabs(GameObject[] configuredEnemyPrefabs,
            Transform[] configuredSpawnPoints)
        {
            ConfigureEnemyPrefabs(configuredEnemyPrefabs);
            spawnPoints = configuredSpawnPoints ?? Array.Empty<Transform>();
            encounterWaves = enemyPrefabs.Length > 0
                ? new[] { new EncounterRuntimeWave(enemyPrefabs, spawnPoints) }
                : Array.Empty<EncounterRuntimeWave>();
        }

        public void ConfigureEncounterWaves(EncounterRuntimeWave[] configuredWaves)
        {
            enemyPrefab = null;
            encounterWaves = configuredWaves ?? Array.Empty<EncounterRuntimeWave>();
            if (encounterWaves.Length > 0 && encounterWaves[0] != null)
            {
                enemyPrefabs = new GameObject[encounterWaves[0].EnemyPrefabs.Count];
                spawnPoints = new Transform[encounterWaves[0].SpawnPoints.Count];
                for (int index = 0; index < enemyPrefabs.Length; index++)
                {
                    enemyPrefabs[index] = encounterWaves[0].EnemyPrefabs[index];
                    spawnPoints[index] = encounterWaves[0].SpawnPoints[index];
                }
            }
            else
            {
                enemyPrefabs = Array.Empty<GameObject>();
                spawnPoints = Array.Empty<Transform>();
            }
        }

        public void ConfigureClearReward(RoomClearRewardSpawner configuredSpawner)
        {
            clearRewardSpawner = configuredSpawner;
        }

        public void ConfigureEliteReward(EliteKillReward configuredReward)
        {
            eliteKillReward = configuredReward;
        }

        public void ConfigureChampionReward(ChampionKillReward configuredReward)
        {
            championKillReward = configuredReward;
        }

        public bool TryValidateEncounterConfiguration(out string error)
        {
            if (encounterWaves.Length > 0)
            {
                for (int index = 0; index < encounterWaves.Length; index++)
                {
                    if (encounterWaves[index] == null)
                    {
                        error = $"Encounter wave {index + 1} is missing.";
                        return false;
                    }
                    if (!encounterWaves[index].TryValidate(out error))
                    {
                        error = $"Encounter wave {index + 1} is invalid. {error}";
                        return false;
                    }
                }

                error = null;
                return true;
            }

            if (enemyPrefab != null && enemyPrefabs.Length > 0)
            {
                error = "A room cannot use both one repeated prefab and a per-spawn prefab list.";
                return false;
            }

            if (enemyPrefabs.Length > 0 && enemyPrefabs.Length != spawnPoints.Length)
            {
                error = $"Per-spawn enemy prefab count {enemyPrefabs.Length} does not match spawn point count {spawnPoints.Length}.";
                return false;
            }

            foreach (GameObject configuredPrefab in enemyPrefabs)
            {
                if (configuredPrefab == null || configuredPrefab.GetComponent<Health>() == null)
                {
                    error = "Every configured enemy prefab must exist and contain Health.";
                    return false;
                }
            }

            if (enemyPrefabs.Length > 0)
            {
                foreach (Transform spawnPoint in spawnPoints)
                {
                    if (spawnPoint == null)
                    {
                        error = "Per-spawn enemy configurations cannot contain a missing spawn point.";
                        return false;
                    }
                }
            }

            if (enemyPrefab != null && enemyPrefab.GetComponent<Health>() == null)
            {
                error = "The repeated enemy prefab must contain Health.";
                return false;
            }

            error = null;
            return true;
        }

        private void Awake()
        {
            Collider2D entryTrigger = GetComponent<Collider2D>();
            entryTrigger.isTrigger = true;

            foreach (Health enemy in preplacedEnemies)
            {
                if (enemy != null)
                {
                    enemy.gameObject.SetActive(false);
                }
            }

            SetDoorsLocked(false);
        }

        private void OnDestroy()
        {
            UnsubscribeFromPlayer();

            foreach (KeyValuePair<Health, Action> entry in enemyDeathHandlers)
            {
                if (entry.Key != null)
                {
                    entry.Key.Died -= entry.Value;
                }
            }

            enemyDeathHandlers.Clear();
            championSlots.Clear();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            PlayerMovement player = other.GetComponentInParent<PlayerMovement>();
            if (player == null)
            {
                return;
            }

            BeginCombat(player.GetComponent<Health>());
        }

        public void BeginCombat(Health enteringPlayerHealth)
        {
            if (HasStarted || enteringPlayerHealth == null || enteringPlayerHealth.IsDead)
            {
                return;
            }

            if (!TryValidateEncounterConfiguration(out string error))
            {
                Debug.LogError($"{name}: Invalid encounter configuration. {error}", this);
                return;
            }

            HasStarted = true;
            playerHealth = enteringPlayerHealth;
            entryPosition = enteringPlayerHealth.transform.position;
            playerHealth.Died += OnPlayerDied;
            runProgress?.RecordRoomEntry(floorNumber, roomNumber);
            runState?.MarkVisited();

            ChangeState(RoomState.Combat);
            SetDoorsLocked(true);
            ActivatePreplacedEnemies();
            if (encounterWaves.Length > 0)
            {
                int nextWaveIndex = runState != null ? runState.CompletedWaveCount : 0;
                // Entry-Hold: the wave met on walking in waits EnemyBehaviorContext.EntryActionDelaySeconds.
                enteringWave = true;
                try
                {
                    if (nextWaveIndex < encounterWaves.Length) StartWave(nextWaveIndex);
                }
                finally
                {
                    enteringWave = false;
                }
            }
            else
            {
                SpawnConfiguredEnemies();
            }

            if (AliveEnemyCount == 0)
            {
                ClearRoom();
            }
        }

        // 그건 내 잔상: the player escaped mid-fight. The remaining enemies leave without counting as kills, the room
        // returns to waiting with its doors open, and the next entry restarts the Encounter from the first wave.
        // Terrain and reward state (obstacles, pickups, clear reward) belong to the room state and stay untouched.
        public bool TryAbandonCombat()
        {
            if (State != RoomState.Combat || IsProgressionStopped) return false;

            foreach (KeyValuePair<Health, Action> entry in enemyDeathHandlers)
            {
                Health enemy = entry.Key;
                if (enemy == null) continue;
                enemy.Died -= entry.Value;
                if (Array.IndexOf(preplacedEnemies, enemy) >= 0) enemy.gameObject.SetActive(false);
                else if (Application.isPlaying) Destroy(enemy.gameObject);
                else DestroyImmediate(enemy.gameObject);
            }

            enemyDeathHandlers.Clear();
            summonedEnemies.Clear();
            championSlots.Clear();
            CancelIncomingWave();
            UnsubscribeFromPlayer();
            runState?.ResetEncounterProgress();
            HasStarted = false;
            CurrentWaveNumber = 0;
            ChangeState(RoomState.Waiting);
            SetDoorsLocked(false);
            return true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: kills the current wave through the normal death path, so wave progress, clear
        // state, and clear rewards run exactly as in play.
        public int KillAliveEnemiesForDevelopment()
        {
            int killed = 0;
            foreach (Health enemy in new List<Health>(enemyDeathHandlers.Keys))
            {
                if (enemy == null || enemy.IsDead) continue;
                enemy.TakeDamage(enemy.CurrentHealth + enemy.CurrentShield + 1f);
                killed += enemy.IsDead ? 1 : 0;
            }

            return killed;
        }

        // Development panel only: a room without a generated elite gets the elite reward the panel's elite will drop.
        public void EnsureEliteRewardForDevelopment(TrickalFanGame.Resource.ResourceDropTable table,
            Transform rewardParent, int seed)
        {
            if (eliteKillReward != null || table == null) return;
            eliteKillReward = new EliteKillReward(table, rewardParent, runState ?? new RoomRunState(name), seed,
                runProgress);
        }
#endif

        public void RegisterEnemy(Health enemyHealth)
        {
            if (enemyHealth == null || enemyHealth.IsDead || enemyDeathHandlers.ContainsKey(enemyHealth))
            {
                return;
            }

            Action deathHandler = () => OnEnemyDied(enemyHealth);
            enemyDeathHandlers.Add(enemyHealth, deathHandler);
            enemyHealth.Died += deathHandler;
        }

        // A boss's summon: a target for room-wide effects, but it never holds the doors, counts toward the clear or
        // counts as a kill, so the room still clears when the boss falls.
        public void RegisterSummonedEnemy(Health summoned)
        {
            if (summoned == null || summoned.IsDead || summonedEnemies.Contains(summoned)) return;
            summonedEnemies.Add(summoned);
        }

        // Enemy-6: an enemy that appears outside the Encounter (셰이디의 랜덤박스). It scales with the floor and
        // counts as a kill, but it never locks the doors of a cleared room or grants another clear reward. During
        // combat the room clears only after it dies too.
        public Health SpawnExtraEnemy(GameObject configuredPrefab, Vector3 position)
        {
            if (configuredPrefab == null || IsProgressionStopped) return null;
            GameObject enemy = Instantiate(configuredPrefab, position, Quaternion.identity, transform);
            Health enemyHealth = enemy.GetComponent<Health>();
            if (enemyHealth == null)
            {
                Debug.LogError($"{name}: Enemy prefab must have a Health component.", enemy);
                if (Application.isPlaying) Destroy(enemy);
                else DestroyImmediate(enemy);
                return null;
            }

            FloorDifficultyScaler.ApplyScaling(enemy, floorNumber);
            AlertEnemy(enemyHealth);
            // After a clear the room no longer holds the player, so the enemy finds them itself.
            EnemyBehaviorContext behavior = enemy.GetComponent<EnemyBehaviorContext>();
            if (behavior != null && !behavior.IsAlerted) behavior.TryAcquireOrAlert(float.PositiveInfinity);
            RegisterEnemy(enemyHealth);
            return enemyHealth;
        }

        private void ActivatePreplacedEnemies()
        {
            foreach (Health enemy in preplacedEnemies)
            {
                if (enemy == null)
                {
                    continue;
                }

                enemy.gameObject.SetActive(true);
                FloorDifficultyScaler.ApplyScaling(enemy.gameObject, floorNumber);
                enemy.ResetHealth();
                AlertEnemy(enemy);
                RegisterEnemy(enemy);
            }
        }

        private void SpawnConfiguredEnemies()
        {
            if (enemyPrefabs.Length > 0)
            {
                for (int index = 0; index < spawnPoints.Length; index++)
                {
                    SpawnEnemy(enemyPrefabs[index], spawnPoints[index]);
                }

                return;
            }

            if (enemyPrefab == null)
            {
                return;
            }

            foreach (Transform spawnPoint in spawnPoints)
            {
                SpawnEnemy(enemyPrefab, spawnPoint);
            }
        }

        private void StartWave(int waveIndex)
        {
            if (waveIndex < 0 || waveIndex >= encounterWaves.Length || AliveEnemyCount > 0) return;
            // The wave met on walking in has the entry hold instead of a preview; its number shows at once.
            AnnounceWave(waveIndex + 1);
            SpawnWave(waveIndex);
        }

        // Wave-0: every later wave first marks where its enemies will appear for WaveSpawnPreviewSeconds and shows
        // its number, then spawns. Edit-mode verification has no advancing clock, so there the wave spawns at once.
        private void BeginNextWave(int waveIndex)
        {
            if (waveIndex < 0 || waveIndex >= encounterWaves.Length) return;
            if (!Application.isPlaying && !PreviewWavesOutsidePlay)
            {
                StartWave(waveIndex);
                return;
            }

            CancelIncomingWave();
            incomingWaveIndex = waveIndex;
            incomingWaveAt = Time.timeAsDouble + WaveTransitionSeconds;
            markersStarted = false;
            AnnounceWave(waveIndex + 1);
        }

        private void ShowSpawnMarkers(int waveIndex, float remaining)
        {
            EncounterRuntimeWave wave = encounterWaves[waveIndex];
            HashSet<int> trimmed = TrimmedSpawns(wave);
            Renderer sortingSource = playerHealth != null ? playerHealth.GetComponentInChildren<SpriteRenderer>() : null;
            for (int index = 0; index < wave.EnemyPrefabs.Count; index++)
            {
                GameObject prefab = wave.EnemyPrefabs[index];
                Transform point = wave.SpawnPoints[index];
                if (prefab == null || point == null || trimmed.Contains(index)) continue;
                // A boss enters with its own introduction at the room's center.
                if (prefab.GetComponent<BossController>() != null) continue;
                DashedRadiusIndicator marker = DashedRadiusIndicator.CreateSolid(point.position,
                    SpawnMarkerRadius(prefab), sortingSource, Time.time, remaining, SpawnMarkerColor,
                    SpawnMarkerFillAlpha);
                marker.name = SpawnMarkerName;
                marker.transform.SetParent(transform, true);
                incomingMarkers.Add(marker);
            }
        }

        private void Update()
        {
            if (IsWaveIncoming) TickIncomingWave(IncomingWaveRemaining);
        }

        private void TickIncomingWave(float remaining)
        {
            if (!IsWaveIncoming) return;
            if (remaining <= 0f) SpawnIncomingWave();
            else if (!markersStarted && remaining <= WaveSpawnPreviewSeconds)
            {
                markersStarted = true;
                ShowSpawnMarkers(incomingWaveIndex, remaining);
            }
        }

        private void SpawnIncomingWave()
        {
            int waveIndex = incomingWaveIndex;
            CancelIncomingWave();
            if (State != RoomState.Combat || IsProgressionStopped) return;
            // An extra enemy (셰이디의 랜덤박스) may be alive by now; the wave still comes.
            SpawnWave(waveIndex);
        }

        private void CancelIncomingWave()
        {
            incomingWaveIndex = -1;
            foreach (DashedRadiusIndicator marker in incomingMarkers)
                if (marker != null) marker.Remove();
            incomingMarkers.Clear();
        }

        private void AnnounceWave(int waveNumber)
        {
            if (encounterWaves.Length >= 2) WaveAnnounced?.Invoke(this, waveNumber, encounterWaves.Length);
        }

        // About the enemy's body, so a big enemy gets a bigger mark.
        private static float SpawnMarkerRadius(GameObject prefab)
        {
            float radius = SpawnMarkerMinimumRadius;
            if (prefab.TryGetComponent(out CircleCollider2D circle))
            {
                Vector3 scale = prefab.transform.localScale;
                radius = Mathf.Max(radius, circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)) * 1.3f);
            }

            return radius;
        }

#if UNITY_EDITOR
        // Wave0Verification only: runs the spawn preview in Edit Mode, where it otherwise spawns at once.
        public void TickIncomingWaveForVerification(float remaining) => TickIncomingWave(remaining);
        public static bool PreviewWavesOutsidePlayForVerification;
        private static bool PreviewWavesOutsidePlay => PreviewWavesOutsidePlayForVerification;
#else
        private const bool PreviewWavesOutsidePlay = false;
#endif

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development panel only: the wave waiting behind its spawn preview comes now.
        public bool SpawnIncomingWaveForDevelopment()
        {
            if (incomingWaveIndex < 0) return false;
            SpawnIncomingWave();
            return true;
        }
#endif

        private void SpawnWave(int waveIndex)
        {
            EncounterRuntimeWave wave = encounterWaves[waveIndex];
            CurrentWaveNumber = waveIndex + 1;
            WaveStarted?.Invoke(CurrentWaveNumber);
            int aliveBefore = AliveEnemyCount;
            bool bossWave = false;
            HashSet<int> trimmed = TrimmedSpawns(wave);
            for (int index = 0; index < wave.EnemyPrefabs.Count; index++)
            {
                if (wave.EnemyPrefabs[index] != null && wave.EnemyPrefabs[index].GetComponent<BossController>() != null)
                    bossWave = true;
                if (trimmed.Contains(index)) continue;
                SpawnEnemy(wave.EnemyPrefabs[index], wave.SpawnPoints[index], wave.VariantAt(index),
                    EnemyVariantRules.SlotOf(waveIndex, index));
            }

            // Sound-2: a wave appearing. A boss has the VS intro instead.
            if (!bossWave && AliveEnemyCount > aliveBefore) CombatSfx.Play(CombatSfxCue.EnemyAppear);
        }

        private bool enteringWave;

        // Diff-1: an easier difficulty leaves out one or two plain enemies of a crowded wave, the ones nearest the
        // door the player came in by. A boss wave, elites and champions always come.
        private HashSet<int> TrimmedSpawns(EncounterRuntimeWave wave)
        {
            var trimmed = new HashSet<int>();
            var plain = new List<int>();
            for (int index = 0; index < wave.EnemyPrefabs.Count; index++)
            {
                GameObject prefab = wave.EnemyPrefabs[index];
                if (prefab == null || wave.SpawnPoints[index] == null) continue;
                if (prefab.GetComponent<BossController>() != null) return trimmed;
                if (wave.VariantAt(index) == EnemyVariantKind.None) plain.Add(index);
            }

            int count = Mathf.Min(Run.RunDifficulty.Current.Trim(wave.EnemyPrefabs.Count), plain.Count);
            plain.Sort((a, b) => (wave.SpawnPoints[a].position - entryPosition).sqrMagnitude
                .CompareTo((wave.SpawnPoints[b].position - entryPosition).sqrMagnitude));
            for (int index = 0; index < count; index++) trimmed.Add(plain[index]);
            return trimmed;
        }

        private void SpawnEnemy(GameObject configuredPrefab, Transform spawnPoint,
            EnemyVariantKind variant = EnemyVariantKind.None, int slot = -1)
        {
            if (configuredPrefab == null || spawnPoint == null)
            {
                return;
            }

            RoomNode roomNode = GetComponentInParent<RoomNode>();
            Vector3 spawnPosition = configuredPrefab.GetComponent<BossController>() != null &&
                                    roomNode != null && roomNode.Definition != null &&
                                    roomNode.Definition.RoomType == RoomType.Boss
                ? roomNode.transform.position
                : spawnPoint.position;
            GameObject enemy = Instantiate(configuredPrefab, spawnPosition, spawnPoint.rotation, transform);
            Health enemyHealth = enemy.GetComponent<Health>();
            if (enemyHealth == null)
            {
                Debug.LogError($"{name}: Enemy prefab must have a Health component.", enemy);
                Destroy(enemy);
                return;
            }

            FloorDifficultyScaler.ApplyScaling(enemy, floorNumber);
            // Variant-0: after the floor scaling, so an elite doubles the floor's health.
            EnemyVariant.Apply(enemy, variant);
            if (slot >= 0 && EnemyVariant.IsChampionKind(variant)) championSlots[enemyHealth] = slot;
            EnemySpawned?.Invoke(enemy);
            AlertEnemy(enemyHealth);
            RegisterEnemy(enemyHealth);
        }

        private void AlertEnemy(Health enemyHealth)
        {
            EnemyBehaviorContext behavior = enemyHealth != null
                ? enemyHealth.GetComponent<EnemyBehaviorContext>()
                : null;
            behavior?.BeginCombat(playerHealth != null ? playerHealth.transform : null);
            // Edit-mode verification has no advancing clock, so a grace started there would never end.
            if (Application.isPlaying) behavior?.BeginWaveSpawnGrace(Time.time);
            if (Application.isPlaying && enteringWave && enemyHealth.GetComponent<BossController>() == null)
                behavior?.BeginEntryHold(Time.time);
        }

        private void OnEnemyDied(Health enemyHealth)
        {
            if (!enemyDeathHandlers.Remove(enemyHealth, out Action deathHandler))
            {
                return;
            }

            enemyHealth.Died -= deathHandler;
            runProgress?.RecordKill();
            if (EnemyVariant.IsEliteEnemy(enemyHealth.gameObject))
                eliteKillReward?.TrySpawn(enemyHealth.transform.position);
            if (championSlots.Remove(enemyHealth, out int championSlot))
                championKillReward?.TrySpawn(championSlot, enemyHealth.transform.position);

            if (State == RoomState.Combat && !IsProgressionStopped && AliveEnemyCount == 0)
            {
                CompleteCurrentWaveOrRoom();
            }
        }

        private void CompleteCurrentWaveOrRoom()
        {
            if (encounterWaves.Length == 0)
            {
                ClearRoom();
                return;
            }

            int completedWave = CurrentWaveNumber;
            if (completedWave < 1 || IsWaveIncoming) return;
            bool newlyCompleted = runState == null || runState.TryMarkWaveCompleted(completedWave);
            if (!newlyCompleted) return;

            WaveCompleted?.Invoke(completedWave);
            if (completedWave < encounterWaves.Length)
            {
                BeginNextWave(completedWave);
                return;
            }

            ClearRoom();
        }

        private void ClearRoom()
        {
            if (State == RoomState.Cleared) return;
            runState?.MarkCleared();
            runProgress?.RecordRoomCleared(runState?.RoomId);
            ChangeState(RoomState.Cleared);
            SetDoorsLocked(false);
            clearRewardSpawner?.TrySpawn();
            UnsubscribeFromPlayer();
        }

        private void OnPlayerDied()
        {
            IsProgressionStopped = true;
            CancelIncomingWave();
            runProgress?.StopProgression();
            SetDoorsLocked(true);
            UnsubscribeFromPlayer();
        }

        private void UnsubscribeFromPlayer()
        {
            if (playerHealth == null)
            {
                return;
            }

            playerHealth.Died -= OnPlayerDied;
            playerHealth = null;
        }

        private void SetDoorsLocked(bool isLocked)
        {
            foreach (DoorController door in doors)
            {
                door?.SetLocked(isLocked);
            }
        }

        private void ChangeState(RoomState nextState)
        {
            if (State == nextState)
            {
                return;
            }

            State = nextState;
            StateChanged?.Invoke(State);
            Debug.Log($"{name}: Room state changed to {State}.", this);
        }
    }
}
