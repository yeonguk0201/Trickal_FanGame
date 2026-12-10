using System;
using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Debugging
{
    public sealed class BossTestRoomController : MonoBehaviour
    {
        [Header("Player")]
        [SerializeField] private PlayerInventory playerInventory;
        [SerializeField] private Health playerHealth;
        [SerializeField] private PlayerStats playerStats;
        [SerializeField] private RunProgress runProgress;

        [Header("Item catalog")]
        [Tooltip("Play Mode에서 보스전과 함께 개별 획득해 볼 수 있는 아이템·스펠 목록입니다.")]
        [SerializeField] private ItemTestRoomController.ItemLoadoutEntry[] itemCatalog =
            Array.Empty<ItemTestRoomController.ItemLoadoutEntry>();

        [Header("Boss Prefabs")]
        [Tooltip("소환 가능한 보스 프리팹 목록입니다.")]
        [SerializeField] private GameObject[] bossPrefabs = Array.Empty<GameObject>();

        [Tooltip("보스 이름 목록입니다. bossPrefabs와 같은 순서여야 합니다.")]
        [SerializeField] private string[] bossNames = Array.Empty<string>();

        [Header("Test room")]
        [SerializeField] private Vector2 roomSize = new(16f, 12f);
        [SerializeField] private bool showDebugPanel = true;
        [SerializeField] private bool showCrayonRecognitionRadius;

        [Header("Test tuning")]
        [Tooltip("켜면 플레이어가 피해는 받지만 마지막 반 칸에서 죽지 않습니다.")]
        [SerializeField] private bool preventPlayerDeath = true;
        [SerializeField, Range(MinimumSpeedMultiplier, MaximumSpeedMultiplier)]
        private float playerMoveSpeedMultiplier = 1f;
        [SerializeField, Range(MinimumSpeedMultiplier, MaximumSpeedMultiplier)]
        private float crayonMoveSpeedMultiplier = 1f;

        // Crayon hero combo (index = CrayonMeleeAction): x = length scale, y = width scale.
        private readonly Vector2[] crayonHitboxScales = { Vector2.one, Vector2.one, Vector2.one };
        private CrayonMeleeAction? crayonLockedAction;
        // Golden plunge: seconds from the first ring to the second. NaN = the prefab's own value.
        private float crayonSecondShockwaveDelay = float.NaN;
        private float crayonDefaultSecondShockwaveDelay = float.NaN;
        private const float MaximumSecondShockwaveDelay = 1.5f;

        private static readonly CrayonMeleeAction[] CrayonMeleeActions =
        {
            CrayonMeleeAction.Swing, CrayonMeleeAction.HorizontalSlash, CrayonMeleeAction.Thrust,
        };
        private const float MinimumHitboxScale = 0.5f;
        private const float MaximumHitboxScale = 1.5f;
        private const float MinimumSpeedMultiplier = 0.25f;
        private const float MaximumSpeedMultiplier = 2f;

        private GameObject spawnedBoss;
        private int selectedBossIndex;
        private Vector2 panelScroll;

        public int BossPrefabCount => bossPrefabs.Length;
        public IReadOnlyList<ItemTestRoomController.ItemLoadoutEntry> ItemCatalog => itemCatalog;
        public int CurrentFloor => runProgress != null ? Mathf.Max(1, runProgress.CurrentFloor) : 1;
        public BossController ActiveBoss => spawnedBoss != null
            ? spawnedBoss.GetComponent<BossController>()
            : null;
        public bool ShowCrayonRecognitionRadius => showCrayonRecognitionRadius;
        public bool PreventPlayerDeath => preventPlayerDeath;
        public float PlayerMoveSpeedMultiplier => playerMoveSpeedMultiplier;
        public float CrayonMoveSpeedMultiplier => crayonMoveSpeedMultiplier;

        public void Configure(
            PlayerInventory configuredInventory,
            Health configuredHealth,
            PlayerStats configuredStats,
            ItemTestRoomController.ItemLoadoutEntry[] configuredItemCatalog,
            GameObject[] configuredBossPrefabs,
            string[] configuredBossNames,
            Vector2 configuredRoomSize)
        {
            playerInventory = configuredInventory;
            playerHealth = configuredHealth;
            playerStats = configuredStats;
            itemCatalog = configuredItemCatalog ?? Array.Empty<ItemTestRoomController.ItemLoadoutEntry>();
            bossPrefabs = configuredBossPrefabs ?? Array.Empty<GameObject>();
            bossNames = configuredBossNames ?? Array.Empty<string>();
            roomSize = new Vector2(
                Mathf.Max(1f, configuredRoomSize.x),
                Mathf.Max(1f, configuredRoomSize.y));
        }

        private void Awake()
        {
            ResolvePlayerReferences();
        }

        private void Start()
        {
            if (!TryValidateConfiguration(out string error))
            {
                Debug.LogError($"[BossTestRoom] Invalid configuration: {error}", this);
                return;
            }

            SetPreventPlayerDeath(preventPlayerDeath);
            SetPlayerMoveSpeedMultiplier(playerMoveSpeedMultiplier);
            if (bossPrefabs.Length > 0)
            {
                SpawnBoss(0);
            }

            EnsureTestFloorInitialized();
        }

        public bool TryValidateConfiguration(out string error)
        {
            ResolvePlayerReferences();
            if (playerInventory == null || playerHealth == null || playerStats == null)
            {
                error = "PlayerInventory, Health, and PlayerStats references are required.";
                return false;
            }

            foreach (GameObject prefab in bossPrefabs)
            {
                if (prefab == null)
                {
                    error = "Boss prefab is null.";
                    return false;
                }
                if (prefab.GetComponent<Health>() == null)
                {
                    error = $"Boss prefab {prefab.name} is missing Health component.";
                    return false;
                }
                if (prefab.GetComponent<BossController>() == null)
                {
                    error = $"Boss prefab {prefab.name} is missing BossController component.";
                    return false;
                }
            }

            HashSet<string> itemIds = new(StringComparer.Ordinal);
            foreach (ItemTestRoomController.ItemLoadoutEntry entry in itemCatalog)
            {
                if (entry?.Item == null || !entry.Item.IsValid)
                {
                    error = "Every item catalog entry must reference a valid ItemDefinition.";
                    return false;
                }

                if (!itemIds.Add(entry.Item.ItemId))
                {
                    error = $"Duplicate item catalog entry: {entry.Item.ItemId}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        public void SpawnBoss(int index)
        {
            if (index < 0 || index >= bossPrefabs.Length)
            {
                Debug.LogError($"[BossTestRoom] Invalid boss index: {index}", this);
                return;
            }

            DespawnCurrentBoss();

            GameObject prefab = bossPrefabs[index];
            Vector3 spawnPosition = transform.position;
            spawnedBoss = Instantiate(prefab, spawnPosition, Quaternion.identity, transform);
            spawnedBoss.name = $"Test Boss - {GetBossName(index)}";
            selectedBossIndex = index;
            ApplyCrayonRecognitionRadius();
            ApplyCrayonMoveSpeedMultiplier();
            ApplyCrayonComboTuning();
            ApplyCrayonSecondShockwaveDelay(true);

            Debug.Log($"[BossTestRoom] Spawned {GetBossName(index)}.", this);
        }

        public void DespawnCurrentBoss()
        {
            if (spawnedBoss != null)
            {
                Destroy(spawnedBoss);
                spawnedBoss = null;
            }
        }

        public void RespawnCurrentBoss()
        {
            SpawnBoss(selectedBossIndex);
        }

        public void ResetPlayerVitals()
        {
            playerHealth?.ResetHealth();
        }

        public void DamagePlayerToLowHealth()
        {
            if (playerHealth == null || playerHealth.IsDead)
            {
                return;
            }

            float targetHealth = Mathf.Max(1f, Mathf.Floor(playerHealth.MaxHealth * 0.25f));
            float damage = playerHealth.CurrentHealth - targetHealth;
            if (damage > 0f)
            {
                playerHealth.TakeDamage(damage);
            }
        }

        public void AdvanceTestFloor()
        {
            ResolveRunProgress();
            runProgress?.RecordRoomEntry(CurrentFloor + 1, 1);
        }

        public void SetCrayonRecognitionRadiusVisible(bool visible)
        {
            showCrayonRecognitionRadius = visible;
            ApplyCrayonRecognitionRadius();
        }

        public void SetPreventPlayerDeath(bool prevent)
        {
            preventPlayerDeath = prevent;
            playerHealth?.SetPreventDeathForTesting(prevent);
        }

        public void SetPlayerMoveSpeedMultiplier(float multiplier)
        {
            playerMoveSpeedMultiplier = Mathf.Clamp(multiplier, MinimumSpeedMultiplier, MaximumSpeedMultiplier);
            if (playerInventory != null && playerInventory.TryGetComponent(out PlayerMovement movement))
                movement.SetTestMoveSpeedMultiplier(playerMoveSpeedMultiplier);
        }

        public void SetCrayonMoveSpeedMultiplier(float multiplier)
        {
            crayonMoveSpeedMultiplier = Mathf.Clamp(multiplier, MinimumSpeedMultiplier, MaximumSpeedMultiplier);
            ApplyCrayonMoveSpeedMultiplier();
        }

        public Vector2 GetCrayonHitboxScale(CrayonMeleeAction action) => crayonHitboxScales[(int)action];
        public CrayonMeleeAction? CrayonLockedAction => crayonLockedAction;

        public void SetCrayonHitboxScale(CrayonMeleeAction action, float lengthScale, float widthScale)
        {
            crayonHitboxScales[(int)action] = new Vector2(
                Mathf.Clamp(lengthScale, MinimumHitboxScale, MaximumHitboxScale),
                Mathf.Clamp(widthScale, MinimumHitboxScale, MaximumHitboxScale));
            ApplyCrayonComboTuning();
        }

        public void SetCrayonLockedAction(CrayonMeleeAction? action)
        {
            crayonLockedAction = action;
            ApplyCrayonComboTuning();
        }

        public float CrayonSecondShockwaveDelay => crayonSecondShockwaveDelay;

        // NaN returns to the prefab's value.
        public void SetCrayonSecondShockwaveDelay(float seconds)
        {
            crayonSecondShockwaveDelay = float.IsNaN(seconds)
                ? float.NaN
                : Mathf.Clamp(seconds, 0f, MaximumSecondShockwaveDelay);
            ApplyCrayonSecondShockwaveDelay(false);
        }

        private void ApplyCrayonSecondShockwaveDelay(bool spawned)
        {
            CrayonHeroBossPatternRuntime crayon = spawnedBoss?.GetComponent<CrayonHeroBossPatternRuntime>();
            if (crayon == null) return;
            if (spawned) crayonDefaultSecondShockwaveDelay = crayon.GoldenSecondShockwaveDelay;
            float delay = float.IsNaN(crayonSecondShockwaveDelay)
                ? crayonDefaultSecondShockwaveDelay
                : crayonSecondShockwaveDelay;
            if (!float.IsNaN(delay)) crayon.SetGoldenSecondShockwaveDelay(delay);
        }

        private void ApplyCrayonComboTuning()
        {
            CrayonHeroBossPatternRuntime crayon = spawnedBoss?.GetComponent<CrayonHeroBossPatternRuntime>();
            if (crayon == null) return;
            foreach (CrayonMeleeAction action in CrayonMeleeActions)
            {
                Vector2 scale = crayonHitboxScales[(int)action];
                crayon.SetTestMeleeHitboxScale(action, scale.x, scale.y);
            }
            crayon.SetTestLockedMeleeAction(crayonLockedAction);
        }

        private void ApplyCrayonMoveSpeedMultiplier()
        {
            spawnedBoss?.GetComponent<CrayonHeroBossPatternRuntime>()
                ?.SetTestMoveSpeedMultiplier(crayonMoveSpeedMultiplier);
        }

        private void ApplyCrayonRecognitionRadius()
        {
            spawnedBoss?.GetComponent<CrayonHeroBossPatternRuntime>()
                ?.SetRecognitionRadiusDebugVisible(showCrayonRecognitionRadius);
        }

        private string GetBossName(int index)
        {
            if (index < 0 || index >= bossPrefabs.Length)
            {
                return "Unknown";
            }
            if (index < bossNames.Length && !string.IsNullOrEmpty(bossNames[index]))
            {
                return bossNames[index];
            }
            return bossPrefabs[index]?.name ?? "Unknown";
        }

        private void ResolvePlayerReferences()
        {
            if (playerInventory == null)
            {
                playerInventory = FindFirstObjectByType<PlayerInventory>();
            }
            if (playerInventory == null)
            {
                return;
            }

            playerHealth ??= playerInventory.GetComponent<Health>();
            playerStats ??= playerInventory.GetComponent<PlayerStats>();
            ResolveRunProgress();
        }

        private void ResolveRunProgress()
        {
            if (runProgress == null)
            {
                runProgress = FindFirstObjectByType<RunProgress>();
            }
        }

        private void EnsureTestFloorInitialized()
        {
            ResolveRunProgress();
            if (runProgress != null && runProgress.CurrentFloor < 1)
            {
                runProgress.RecordRoomEntry(1, 1);
            }
        }

        private void OnGUI()
        {
            if (!showDebugPanel || playerInventory == null || playerHealth == null || playerStats == null)
            {
                return;
            }

            const float width = 380f;
            Rect area = new(Screen.width - width - 10f, 10f, width, Mathf.Min(Screen.height - 20f, 720f));
            GUILayout.BeginArea(area, "Boss Test Room", GUI.skin.window);

            // Player and Boss vitals
            BossController activeBoss = ActiveBoss;
            string bossVitals = activeBoss == null || activeBoss.Health == null
                ? "BOSS HP --"
                : $"BOSS {activeBoss.DisplayName}  HP {activeBoss.Health.CurrentHealth:0.#}/{activeBoss.Health.MaxHealth:0.#}";
            GUILayout.Label(
                $"FLOOR {CurrentFloor}  PLAYER HP {playerHealth.CurrentHealth:0.#}/{playerHealth.MaxHealth:0.#}  Shield {playerHealth.CurrentShield:0.#}\n" +
                bossVitals + "\n" +
                $"ATK {playerStats.AttackDamage:0.##}  ASPD {playerStats.AttackSpeed:0.##}  " +
                $"CRIT {playerStats.CriticalChance:P0}\n" +
                $"MOVE {playerStats.MoveSpeed * playerMoveSpeedMultiplier:0.##}  SHOT {playerStats.ProjectileCount}  PIERCE {playerStats.PierceCount}",
                GUI.skin.box);

            // Control buttons
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Heal Player"))
            {
                ResetPlayerVitals();
            }
            if (GUILayout.Button("Respawn Boss"))
            {
                RespawnCurrentBoss();
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("HP 25% (Life Gem)"))
            {
                DamagePlayerToLowHealth();
            }
            if (GUILayout.Button("Next Floor"))
            {
                AdvanceTestFloor();
            }
            GUILayout.EndHorizontal();

            CrayonHeroBossPatternRuntime crayonRuntime = spawnedBoss != null
                ? spawnedBoss.GetComponent<CrayonHeroBossPatternRuntime>()
                : null;
            DrawTuning(crayonRuntime);
            if (crayonRuntime != null)
            {
                bool requested = GUILayout.Toggle(showCrayonRecognitionRadius,
                    $"Show Crayon Recognition Radius ({crayonRuntime.SwingTriggerRange:0.00})");
                if (requested != showCrayonRecognitionRadius)
                    SetCrayonRecognitionRadiusVisible(requested);
            }

            // Boss selection
            GUILayout.Label("Boss Selection", GUI.skin.box);
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            if (crayonRuntime != null)
            {
                DrawCrayonComboTuning(crayonRuntime);
                DrawCrayonShockwaveTuning(crayonRuntime);
            }
            DrawPatternButtons(activeBoss);

            for (int i = 0; i < bossPrefabs.Length; i++)
            {
                string bossName = GetBossName(i);
                bool isSelected = i == selectedBossIndex;
                string buttonLabel = isSelected ? $"▶ {bossName} (Current)" : bossName;

                GUILayout.BeginHorizontal();
                GUI.enabled = !isSelected;
                if (GUILayout.Button(buttonLabel))
                {
                    SpawnBoss(i);
                }
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }

            GUILayout.Label("보스를 클릭하면 해당 보스가 소환됩니다.");

            GUILayout.Label("Items / Spells — 보스전 중 개별 +1", GUI.skin.box);
            foreach (ItemTestRoomController.ItemLoadoutEntry entry in itemCatalog)
            {
                if (entry?.Item == null)
                {
                    continue;
                }

                GUILayout.BeginHorizontal();
                int current = playerInventory.GetStackCount(entry.Item.ItemId);
                string kind = entry.Item.Kind == ItemKind.Spell ? "SPELL" : "ART";
                // Stack-0: artifacts have no acquisition limit; the effect cap is shown when there is one.
                string cap = entry.Item.MaxStacks > 0 ? $" (effect cap {entry.Item.MaxStacks})" : string.Empty;
                GUILayout.Label($"[{kind}] {entry.Item.DisplayName}  x{current}{cap}");
                if (GUILayout.Button("+1", GUILayout.Width(42f)))
                {
                    playerInventory.TryAcquire(entry.Item);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            PlayerDamageAura aura = playerInventory.GetComponent<PlayerDamageAura>();
            if (aura != null && aura.StackCount > 0)
            {
                GUILayout.Label($"광기의 가면 범위: {aura.Radius:0.##}m (Scene 뷰 Gizmo 표시 중)");
            }
            GUILayout.Label("아이템은 보스를 바꿔도 유지됩니다. 초기화는 Play Mode를 다시 시작하세요.");
            GUILayout.EndArea();
        }

        private void DrawTuning(CrayonHeroBossPatternRuntime crayonRuntime)
        {
            GUILayout.BeginHorizontal();
            bool prevent = GUILayout.Toggle(preventPlayerDeath, "Player can't die");
            if (prevent != preventPlayerDeath) SetPreventPlayerDeath(prevent);
            GUILayout.Label($"prevented deaths {playerHealth.PreventedDeathCount}");
            if (GUILayout.Button("Reset", GUILayout.Width(52f))) playerHealth.ResetPreventedDeathCount();
            GUILayout.EndHorizontal();

            float player = DrawSpeedSlider("Player move", playerMoveSpeedMultiplier);
            if (!Mathf.Approximately(player, playerMoveSpeedMultiplier)) SetPlayerMoveSpeedMultiplier(player);
            if (crayonRuntime == null) return;
            float crayon = DrawSpeedSlider($"Crayon move ({crayonRuntime.CurrentApproachSpeed:0.##})",
                crayonMoveSpeedMultiplier);
            if (!Mathf.Approximately(crayon, crayonMoveSpeedMultiplier)) SetCrayonMoveSpeedMultiplier(crayon);
        }

        // Crayon hero combo: one action on repeat, and each action's hit box length and width.
        private void DrawCrayonComboTuning(CrayonHeroBossPatternRuntime crayon)
        {
            GUILayout.Label("Crayon combo test", GUI.skin.box);
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(!crayonLockedAction.HasValue, "Random", GUI.skin.button) && crayonLockedAction.HasValue)
                SetCrayonLockedAction(null);
            foreach (CrayonMeleeAction action in CrayonMeleeActions)
            {
                bool selected = crayonLockedAction == action;
                if (GUILayout.Toggle(selected, "Only " + ShortName(action), GUI.skin.button) && !selected)
                    SetCrayonLockedAction(action);
            }
            GUILayout.EndHorizontal();
            if (crayonLockedAction.HasValue)
                GUILayout.Label("고정 중: 콤보 패턴만 반복하고 모든 동작이 이 공격입니다.");

            foreach (CrayonMeleeAction action in CrayonMeleeActions)
            {
                Vector2 scale = crayonHitboxScales[(int)action];
                GUILayout.Label($"{ShortName(action)} hitbox  length {crayon.MeleeLength(action):0.##}  " +
                                $"width {crayon.MeleeWidth(action):0.##}");
                float length = DrawScaleSlider("  length", scale.x, MinimumHitboxScale, MaximumHitboxScale);
                float width = DrawScaleSlider("  width", scale.y, MinimumHitboxScale, MaximumHitboxScale);
                if (!Mathf.Approximately(length, scale.x) || !Mathf.Approximately(width, scale.y))
                    SetCrayonHitboxScale(action, length, width);
            }
        }

        // Golden leap plunge: when the second ring follows the first (phase two only).
        private void DrawCrayonShockwaveTuning(CrayonHeroBossPatternRuntime crayon)
        {
            GUILayout.Label($"Golden plunge 2nd shockwave  {crayon.GoldenSecondShockwaveDelay:0.00}s after the 1st " +
                            $"(prefab {crayonDefaultSecondShockwaveDelay:0.00}s, phase 2 only)", GUI.skin.box);
            GUILayout.BeginHorizontal();
            float current = crayon.GoldenSecondShockwaveDelay;
            float next = Mathf.Round(GUILayout.HorizontalSlider(current, 0f, MaximumSecondShockwaveDelay) * 20f) / 20f;
            if (GUILayout.Button("prefab", GUILayout.Width(56f))) SetCrayonSecondShockwaveDelay(float.NaN);
            else if (!Mathf.Approximately(next, current)) SetCrayonSecondShockwaveDelay(next);
            GUILayout.EndHorizontal();
        }

        private static string ShortName(CrayonMeleeAction action) => action switch
        {
            CrayonMeleeAction.HorizontalSlash => "Slash",
            CrayonMeleeAction.Thrust => "Thrust",
            _ => "Swing",
        };

        private static float DrawSpeedSlider(string label, float value) =>
            DrawScaleSlider(label, value, MinimumSpeedMultiplier, MaximumSpeedMultiplier);

        // Steps of 0.05 so the value reads cleanly; the x1 button resets it.
        private static float DrawScaleSlider(string label, float value, float minimum, float maximum)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label} x{value:0.00}", GUILayout.Width(170f));
            float next = GUILayout.HorizontalSlider(value, minimum, maximum);
            if (GUILayout.Button("x1", GUILayout.Width(32f))) next = 1f;
            GUILayout.EndHorizontal();
            return Mathf.Round(next * 20f) / 20f;
        }

        // Boss-Pattern-3: start any of the boss's patterns at once, and reach its second phase.
        private void DrawPatternButtons(BossController activeBoss)
        {
            if (activeBoss == null) return;
            GUILayout.Label($"Patterns — now {activeBoss.CurrentPatternId ?? "-"} ({activeBoss.State})", GUI.skin.box);
            foreach (BossPatternDefinition pattern in activeBoss.Patterns)
            {
                if (pattern == null) continue;
                if (GUILayout.Button("Start " + pattern.PatternId)) activeBoss.ForcePattern(pattern.PatternId, Time.time);
                // Boss-Pattern-4: the whirlwind leap with every action of one kind.
                if (pattern.Execution == BossPatternExecution.CrayonHeroLeapWhirlwind &&
                    activeBoss.TryGetComponent(out CrayonHeroBossPatternRuntime crayon))
                {
                    GUILayout.BeginHorizontal();
                    foreach (CrayonWhirlwindKind kind in new[]
                             {
                                 CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone, CrayonWhirlwindKind.Spinning,
                             })
                    {
                        if (!GUILayout.Button("  only " + kind)) continue;
                        crayon.ForceNextWhirlwindKinds(kind, kind, kind);
                        activeBoss.ForcePattern(pattern.PatternId, Time.time);
                    }
                    GUILayout.EndHorizontal();
                }
                // Boss-Pattern-5: the melee combo with one action, or a fixed three-action chain.
                if (pattern.Execution == BossPatternExecution.CrayonHeroApproachSwing &&
                    activeBoss.TryGetComponent(out CrayonHeroBossPatternRuntime melee))
                {
                    GUILayout.BeginHorizontal();
                    foreach (CrayonMeleeAction action in new[]
                             {
                                 CrayonMeleeAction.Swing, CrayonMeleeAction.HorizontalSlash, CrayonMeleeAction.Thrust,
                             })
                    {
                        if (!GUILayout.Button("  only " + action)) continue;
                        melee.ForceNextMeleeActions(action);
                        activeBoss.ForcePattern(pattern.PatternId, Time.time);
                    }
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("  chain Slash > Thrust > Swing"))
                    {
                        melee.ForceNextMeleeActions(CrayonMeleeAction.HorizontalSlash, CrayonMeleeAction.Thrust,
                            CrayonMeleeAction.Swing);
                        activeBoss.ForcePattern(pattern.PatternId, Time.time);
                    }
                }
            }
            if (activeBoss.PhaseCount >= 2 && activeBoss.CurrentPhase < 2 && activeBoss.Health != null &&
                GUILayout.Button("Boss HP 49% (phase 2)"))
                DamageBossToPhaseTwo(activeBoss);
        }

        public static void DamageBossToPhaseTwo(BossController activeBoss)
        {
            Health health = activeBoss.Health;
            float damage = health.CurrentHealth - health.MaxHealth * 0.49f;
            if (damage > 0f) health.TakeDamage(damage);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.65f);
            Gizmos.DrawWireCube(transform.position, roomSize);
        }
    }
}
