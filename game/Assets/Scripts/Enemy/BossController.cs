using System;
using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using UnityEngine;
using UnityEngine.Serialization;

namespace TrickalFanGame.Enemy
{
    public enum BossActionState
    {
        Idle,
        Telegraph,
        Active,
        Recovery,
        Cooldown,
        PhaseTransition,
        Defeated,
    }

    [RequireComponent(typeof(Health), typeof(KnockbackReceiver))]
    public sealed class BossController : MonoBehaviour, IKnockbackPushBlocker
    {
        [Header("HUD")]
        [SerializeField] private string displayName = "보스";
        [SerializeField, Min(1)] private int phaseCount = 1;

        [Header("Common pattern runtime")]
        [SerializeField] private BossPatternDefinition[] patterns = Array.Empty<BossPatternDefinition>();
        [SerializeField] private int encounterSeed = 1;
        [SerializeField, Min(0.1f)] private float attackInterval = 1.2f;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 4f;
        [SerializeField] private EnemyDamageTier projectileDamageTier = EnemyDamageTier.Medium;

        [Header("Phase transition")]
        [SerializeField, Min(0f)] private float phaseTransitionDuration;
        [SerializeField, Range(0.1f, 1f)] private float phaseTwoTempoMultiplier = 1f;

        // Music-1 (2026-12-06): this boss's own track, started after the VS cue, and the track its second phase
        // switches to (none keeps the first). Without a track the shared boss track plays.
        [Header("Music")]
        [SerializeField] private AudioClip bossMusic;
        [SerializeField] private AudioClip phaseTwoMusic;

        [Header("Defeat")]
        [SerializeField] private bool keepsOwnedObjectsOnDefeat;
        // The feet that meet walls, obstacles and pits (EnemyFeet), in world units, set per boss from its drawing
        // (Boss-Pattern-0, 2026-11-19). Equal half width and height make a circle, different ones a capsule.
        [FormerlySerializedAs("feetRadius")]
        [SerializeField, Min(0.05f)] private float feetHalfHeight = 0.5f;
        // 0 keeps the feet round: the half width follows the half height.
        [SerializeField, Min(0f)] private float feetHalfWidth;
        // Sideways offset for the drawing as authored (unflipped); it mirrors when the drawing flips.
        [SerializeField] private float feetOffsetX;
        // How far the feet sit below the bottom of the body circle, toward the drawn soles (negative raises them).
        [SerializeField] private float feetDrop;

        private readonly List<GameObject> ownedObjects = new();
        private Health health;
        private KnockbackReceiver knockback;
        private EnemyAttackPresentation attackPresentation;
        private readonly List<IBossPatternRuntime> patternRuntimes = new();
        private Transform target;
        internal Transform CombatTarget => target;
        private float[] nextReusableTimes = Array.Empty<float>();
        private uint randomState;
        private float stateEndsAt;
        private int currentPatternIndex = -1;
        private int previousPatternIndex = -1;
        private int currentPhase = 1;
        private int pendingPhase;
        private bool combatStarted;
        // Stun-1: a stun (명치 꽂기, 깜짝상자) cancels the pattern being telegraphed or carried out. Once the stun ends
        // the boss chooses its next pattern afresh instead of restarting the cancelled one.
        private bool stunCancelledPattern;

        public event Action Died;
        public event Action<int, int> PhaseChanged;
        public event Action<BossActionState, string> PatternStateChanged;

        public EnemyDamageTier ProjectileDamageTier => projectileDamageTier;
        public Health Health => health != null ? health : GetComponent<Health>();
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "보스" : displayName.Trim();
        public int CurrentPhase => currentPhase;
        public int PhaseCount => Mathf.Max(1, phaseCount);
        public BossActionState State { get; private set; } = BossActionState.Idle;
        public float StateEndsAt => stateEndsAt;
        public string CurrentPatternId => CurrentPattern?.PatternId;
        public bool HasStunCancelledPattern => stunCancelledPattern;
        public int EncounterSeed => encounterSeed;
        public float PhaseTransitionDuration => Mathf.Max(0f, phaseTransitionDuration);
        public float PhaseTwoTempoMultiplier => Mathf.Clamp(phaseTwoTempoMultiplier, 0.1f, 1f);
        public float CurrentTempoMultiplier => CurrentPhase >= 2 ? PhaseTwoTempoMultiplier : 1f;
        public bool KeepsOwnedObjectsOnDefeat => keepsOwnedObjectsOnDefeat;
        public AudioClip BossMusic => bossMusic;
        public AudioClip PhaseTwoMusic => phaseTwoMusic;
        public int OwnedObjectCount
        {
            get
            {
                ownedObjects.RemoveAll(item => item == null);
                return ownedObjects.Count;
            }
        }
        public IReadOnlyList<BossPatternDefinition> Patterns => patterns;

        // A basic attack push does not move a boss while its pattern is running (Passive-0 §4.6).
        public bool BlocksKnockbackPush =>
            State == BossActionState.Active || State == BossActionState.PhaseTransition;

        public bool IsActionSuppressed =>
            health != null && (health.IsDead ||
                               (State != BossActionState.PhaseTransition && knockback != null && knockback.IsActive));

        private BossPatternDefinition CurrentPattern =>
            currentPatternIndex >= 0 && currentPatternIndex < patterns.Length
                ? patterns[currentPatternIndex]
                : null;

        public void SetProjectileDamageTier(EnemyDamageTier configuredProjectileDamageTier) =>
            projectileDamageTier = configuredProjectileDamageTier;

        public void ConfigureHud(string configuredDisplayName, int configuredPhaseCount)
        {
            displayName = string.IsNullOrWhiteSpace(configuredDisplayName) ? "보스" : configuredDisplayName.Trim();
            phaseCount = Mathf.Max(1, configuredPhaseCount);
            SetPhase(Mathf.Min(currentPhase, phaseCount));
        }

        public void ConfigurePatterns(BossPatternDefinition[] configuredPatterns)
        {
            patterns = configuredPatterns ?? Array.Empty<BossPatternDefinition>();
            ResetPatternRuntime();
        }

        public void ConfigurePhaseTwo(float configuredTransitionDuration, float configuredTempoMultiplier)
        {
            phaseTransitionDuration = Mathf.Max(0f, configuredTransitionDuration);
            phaseTwoTempoMultiplier = Mathf.Clamp(configuredTempoMultiplier, 0.1f, 1f);
        }

        public void ConfigureMusic(AudioClip configuredBossMusic, AudioClip configuredPhaseTwoMusic)
        {
            bossMusic = configuredBossMusic;
            phaseTwoMusic = configuredPhaseTwoMusic;
        }

        public void ConfigureEncounterSeed(int configuredSeed)
        {
            encounterSeed = configuredSeed;
            randomState = SeedToState(configuredSeed);
        }

        public void BeginCombat(Transform configuredTarget, int configuredSeed, float now)
        {
            if (health != null && health.IsDead) return;
            target = configuredTarget;
            ConfigureEncounterSeed(configuredSeed);
            combatStarted = true;
            nextReusableTimes = new float[patterns.Length];
            currentPatternIndex = -1;
            previousPatternIndex = -1;
            pendingPhase = 0;
            stunCancelledPattern = false;
            foreach (IBossPatternRuntime runtime in patternRuntimes)
                runtime.BeginCombat(configuredTarget, configuredSeed, now);
            StartNextPattern(now);
        }

        public void TickBehavior(float now)
        {
            if (!combatStarted || IsActionSuppressed || State == BossActionState.Defeated) return;
            if (stunCancelledPattern) ChooseAfterStun(now);

            foreach (IBossPatternRuntime runtime in patternRuntimes)
                runtime.TickPattern(State, CurrentPattern?.Execution ?? BossPatternExecution.SignalOnly, now);

            int safety = 0;
            while (now >= stateEndsAt && safety++ < 16)
            {
                float transitionTime = stateEndsAt;
                switch (State)
                {
                    case BossActionState.Telegraph:
                        SetState(BossActionState.Active, transitionTime + ScaleDuration(CurrentPattern.ActiveDuration));
                        ExecuteCurrentPattern();
                        break;
                    case BossActionState.Active:
                        SetState(BossActionState.Recovery,
                            transitionTime + ScaleDuration(CurrentPattern.RecoveryDuration));
                        break;
                    case BossActionState.Recovery:
                        // ScaleDuration keeps a 0.01s floor; a zero reuse cooldown must mean "ready right away"
                        // so a pattern allowed to repeat (IBossPatternRepeatPolicy) can follow itself.
                        nextReusableTimes[currentPatternIndex] = CurrentPattern.ReuseCooldown > 0f
                            ? transitionTime + ScaleDuration(CurrentPattern.ReuseCooldown)
                            : transitionTime;
                        previousPatternIndex = currentPatternIndex;
                        currentPatternIndex = -1;
                        StartNextPattern(transitionTime);
                        break;
                    case BossActionState.Cooldown:
                    case BossActionState.Idle:
                        StartNextPattern(transitionTime);
                        break;
                    case BossActionState.PhaseTransition:
                        CompletePhaseTransition(transitionTime);
                        break;
                    default:
                        return;
                }
            }
        }

        public void RegisterOwnedObject(GameObject ownedObject)
        {
            if (ownedObject != null && !ownedObjects.Contains(ownedObject)) ownedObjects.Add(ownedObject);
        }

        // A summoned enemy (쫄따구) is owned like the boss's other objects and is also a target for effects aimed at
        // every enemy in the room (교주의 권능, 짱셈스펠).
        public void RegisterSummonedEnemy(GameObject summoned)
        {
            RegisterOwnedObject(summoned);
            Health health = summoned != null ? summoned.GetComponent<Health>() : null;
            GetComponentInParent<TrickalFanGame.Room.RoomController>()?.RegisterSummonedEnemy(health);
        }

        // Development (boss test room): drops the pattern under way and starts the named one from its telegraph,
        // ignoring its reuse time and selection conditions. False when it cannot start now.
        public bool ForcePattern(string patternId, float now)
        {
            if (!combatStarted || health == null || health.IsDead || State == BossActionState.PhaseTransition ||
                State == BossActionState.Defeated)
                return false;
            int index = Array.FindIndex(patterns, pattern => pattern != null && pattern.PatternId == patternId);
            if (index < 0) return false;
            if (currentPatternIndex >= 0) previousPatternIndex = currentPatternIndex;
            currentPatternIndex = -1;
            stunCancelledPattern = false;
            SetState(BossActionState.Idle, now);
            currentPatternIndex = index;
            SetState(BossActionState.Telegraph, now + CurrentPattern.GetTelegraphDuration(CurrentTempoMultiplier));
            return true;
        }

        public void SynchronizeActiveEndTime(float endsAt)
        {
            if (State == BossActionState.Active) stateEndsAt = endsAt;
        }

        // For a pattern whose warning or recovery has its own per-phase length instead of the phase tempo. Call while
        // that state is being entered (OnPatternStateChanged), when its end still holds the tempo-scaled length.
        public void OverrideEnteringTelegraphDuration(float duration)
        {
            if (State == BossActionState.Telegraph && CurrentPattern != null)
                stateEndsAt += Mathf.Max(0.01f, duration) - CurrentPattern.GetTelegraphDuration(CurrentTempoMultiplier);
        }

        // Adds to the recovery being entered, on top of its tempo-scaled length (Boss-Pattern-5 combo opening).
        public void ExtendEnteringRecoveryDuration(float extra)
        {
            if (State == BossActionState.Recovery && extra > 0f) stateEndsAt += extra;
        }

        public void OverrideEnteringRecoveryDuration(float duration)
        {
            if (State == BossActionState.Recovery && CurrentPattern != null)
                stateEndsAt += Mathf.Max(0.01f, duration) - ScaleDuration(CurrentPattern.RecoveryDuration);
        }

        public void CleanupOwnedObjects()
        {
            for (int index = ownedObjects.Count - 1; index >= 0; index--)
            {
                GameObject ownedObject = ownedObjects[index];
                if (ownedObject == null) continue;
                if (Application.isPlaying) Destroy(ownedObject);
                else DestroyImmediate(ownedObject);
            }
            ownedObjects.Clear();
        }

        // Enemy-7: a defeated boss can leave what it made (부스러기's 쫄따구, obstacles and projectiles). They stop
        // being the boss's and move under its parent, so they still go away with the room.
        public float FeetHalfHeight => Mathf.Max(0.05f, feetHalfHeight);
        public float FeetHalfWidth => feetHalfWidth > 0f ? Mathf.Max(0.05f, feetHalfWidth) : FeetHalfHeight;
        public float FeetOffsetX => feetOffsetX;
        public float FeetDrop => feetDrop;

        public void ConfigureFeet(float halfWidth, float halfHeight, float offsetX = 0f, float drop = 0f)
        {
            feetHalfHeight = Mathf.Max(0.05f, halfHeight);
            feetHalfWidth = Mathf.Max(0.05f, halfWidth);
            feetOffsetX = offsetX;
            feetDrop = drop;
        }

        public void ConfigureDefeat(bool configuredKeepsOwnedObjects)
        {
            keepsOwnedObjectsOnDefeat = configuredKeepsOwnedObjects;
        }

        public void ReleaseOwnedObjects()
        {
            foreach (GameObject ownedObject in ownedObjects)
                if (ownedObject != null && ownedObject.transform.parent == null)
                    ownedObject.transform.SetParent(transform.parent, true);
            ownedObjects.Clear();
        }

        public void CancelCombat()
        {
            combatStarted = false;
            target = null;
            currentPatternIndex = -1;
            stunCancelledPattern = false;
            pendingPhase = 0;
            SetState(BossActionState.Idle, 0f);
            CleanupOwnedObjects();
        }

        public bool SetPhase(int phase)
        {
            int nextPhase = Mathf.Clamp(phase, 1, PhaseCount);
            if (currentPhase == nextPhase) return false;
            currentPhase = nextPhase;
            PhaseChanged?.Invoke(CurrentPhase, PhaseCount);
            return true;
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            knockback = GetComponent<KnockbackReceiver>();
            attackPresentation = GetComponent<EnemyAttackPresentation>();
            patternRuntimes.Clear();
            foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
                if (component is IBossPatternRuntime runtime) patternRuntimes.Add(runtime);
            currentPhase = Mathf.Clamp(currentPhase, 1, PhaseCount);
            health.Changed += OnHealthChanged;
            health.Died += OnDied;
            if (knockback != null) knockback.Stunned += OnStunned;
            ResetPatternRuntime();
        }

        private void OnEnable()
        {
            TrickalFanGame.Frontend.GroundShadow.AttachDuringPlay(gameObject);
            if (health != null && !health.IsDead && State == BossActionState.Defeated)
                SetState(BossActionState.Idle, 0f);
        }

        private void OnDisable()
        {
            // The dead boss's object can be removed, and so disabled, before OnDied has run.
            if (keepsOwnedObjectsOnDefeat && health != null && health.IsDead) ReleaseOwnedObjects();
            else if (State != BossActionState.Defeated) CancelCombat();
            else CleanupOwnedObjects();
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.Changed -= OnHealthChanged;
                health.Died -= OnDied;
            }
            if (knockback != null) knockback.Stunned -= OnStunned;
            CleanupOwnedObjects();
        }

        private void Update()
        {
            // A room trigger can spawn us after the intro view's Update has already run.
            // Give it the first chance to stop time before any pattern can start or move us.
            if (!combatStarted)
                FindFirstObjectByType<TrickalFanGame.Frontend.GameBossIntroView>()?.TryBegin();
            if (Time.timeScale == 0f) return;

            if (!combatStarted)
            {
                if (target == null) target = FindFirstObjectByType<PlayerMovement>()?.transform;
                if (target != null) BeginCombat(target, encounterSeed, Time.time);
            }
            TickBehavior(Time.time);
        }

        private void ResetPatternRuntime()
        {
            nextReusableTimes = new float[patterns.Length];
            randomState = SeedToState(encounterSeed);
            currentPatternIndex = -1;
            previousPatternIndex = -1;
            pendingPhase = 0;
            stunCancelledPattern = false;
            combatStarted = false;
            State = BossActionState.Idle;
        }

        private void StartNextPattern(float now)
        {
            if (patterns.Length == 0)
            {
                patterns = new[]
                {
                    new BossPatternDefinition("aimed-projectile", BossPatternExecution.AimedProjectile,
                        attackInterval * 0.4f, 0.1f, attackInterval * 0.6f, 0f),
                };
                nextReusableTimes = new float[patterns.Length];
            }

            List<int> candidates = new();
            float earliestReuse = float.PositiveInfinity;
            for (int index = 0; index < patterns.Length; index++)
            {
                if (patterns[index] == null) continue;
                bool selectable = true;
                foreach (IBossPatternRuntime runtime in patternRuntimes)
                    selectable &= runtime.CanSelect(patterns[index].Execution);
                if (!selectable) continue;
                earliestReuse = Mathf.Min(earliestReuse, nextReusableTimes[index]);
                if (now >= nextReusableTimes[index]) candidates.Add(index);
            }

            if (candidates.Count > 1 && candidates.Contains(previousPatternIndex) &&
                !AllowsConsecutive(patterns[previousPatternIndex].Execution))
                candidates.Remove(previousPatternIndex);

            if (candidates.Count == 0)
            {
                SetState(BossActionState.Cooldown,
                    float.IsPositiveInfinity(earliestReuse) ? now + 0.1f : Mathf.Max(now + 0.01f, earliestReuse));
                return;
            }

            currentPatternIndex = SelectWeightedPattern(candidates);
            SetState(BossActionState.Telegraph, now + CurrentPattern.GetTelegraphDuration(CurrentTempoMultiplier));
        }

        private bool AllowsConsecutive(BossPatternExecution execution)
        {
            foreach (IBossPatternRuntime runtime in patternRuntimes)
                if (runtime is IBossPatternRepeatPolicy policy && policy.AllowsConsecutive(execution)) return true;
            return false;
        }

        private int SelectWeightedPattern(IReadOnlyList<int> candidates)
        {
            int totalWeight = 0;
            int[] weights = new int[candidates.Count];
            for (int candidate = 0; candidate < candidates.Count; candidate++)
            {
                BossPatternExecution execution = patterns[candidates[candidate]].Execution;
                int weight = 1;
                foreach (IBossPatternRuntime runtime in patternRuntimes)
                {
                    if (runtime is not IBossPatternSelectionPolicy policy) continue;
                    weight = Mathf.Max(0, policy.GetSelectionWeight(execution));
                    break;
                }
                weights[candidate] = weight;
                totalWeight += weight;
            }

            if (totalWeight <= 0) return candidates[NextRandom(candidates.Count)];
            int roll = NextRandom(totalWeight);
            for (int candidate = 0; candidate < candidates.Count; candidate++)
            {
                roll -= weights[candidate];
                if (roll < 0) return candidates[candidate];
            }
            return candidates[candidates.Count - 1];
        }

        private void ExecuteCurrentPattern()
        {
            if (CurrentPattern == null || target == null) return;
            foreach (IBossPatternRuntime runtime in patternRuntimes)
                if (runtime.TryExecute(CurrentPattern.Execution)) return;
            if (CurrentPattern.Execution != BossPatternExecution.AimedProjectile) return;
            Vector2 direction = ((Vector2)target.position - (Vector2)transform.position).normalized;
            BossProjectile.Create(BossProjectile.FrontLaunchPoint(gameObject, direction), direction * projectileSpeed,
                gameObject, projectileDamageTier,
                GetComponentInChildren<SpriteRenderer>()?.sprite);
        }

        private void SetState(BossActionState state, float endsAt)
        {
            State = state;
            stateEndsAt = endsAt;
            attackPresentation?.SetPhase(state switch
            {
                BossActionState.Telegraph => EnemyAttackPhase.Telegraph,
                BossActionState.Active => EnemyAttackPhase.Active,
                BossActionState.Recovery => EnemyAttackPhase.Recovery,
                BossActionState.PhaseTransition => EnemyAttackPhase.Telegraph,
                _ => EnemyAttackPhase.Idle,
            });
            PatternStateChanged?.Invoke(state, CurrentPatternId);
            foreach (IBossPatternRuntime runtime in patternRuntimes)
                runtime.OnPatternStateChanged(state,
                    CurrentPattern?.Execution ?? BossPatternExecution.SignalOnly, endsAt);
        }

        private void OnHealthChanged(float currentHealth, float maximumHealth)
        {
            if (maximumHealth <= 0f) return;
            if (currentHealth > 0f && State == BossActionState.Defeated)
                SetState(BossActionState.Idle, 0f);
            int phase = Mathf.Min(PhaseCount,
                Mathf.FloorToInt((1f - currentHealth / maximumHealth) * PhaseCount) + 1);
            if (phase > currentPhase && phase == 2 && PhaseTransitionDuration > 0f && combatStarted)
            {
                BeginPhaseTransition(phase, Time.time);
                return;
            }
            SetPhase(phase);
        }

        // Idle tells every pattern runtime to drop its telegraph, movement and attack state. The cancelled pattern
        // counts as the previous one for the next choice, as a finished pattern would, but its reuse time is left
        // as it was (it only starts when a pattern finishes its recovery).
        private void OnStunned()
        {
            if (!combatStarted || health == null || health.IsDead || currentPatternIndex < 0 ||
                (State != BossActionState.Telegraph && State != BossActionState.Active))
                return;

            previousPatternIndex = currentPatternIndex;
            stunCancelledPattern = true;
            SetState(BossActionState.Idle, float.PositiveInfinity);
            currentPatternIndex = -1;
        }

        private void ChooseAfterStun(float now)
        {
            stunCancelledPattern = false;
            currentPatternIndex = -1;
            StartNextPattern(now);
        }

        private void OnDied()
        {
            combatStarted = false;
            currentPatternIndex = -1;
            stunCancelledPattern = false;
            pendingPhase = 0;
            SetState(BossActionState.Defeated, 0f);
            if (keepsOwnedObjectsOnDefeat) ReleaseOwnedObjects();
            else CleanupOwnedObjects();
            PlayDefeatPresentation();
            Died?.Invoke();
        }

        // When 에르핀 may jump for joy (after 황금 용사's truck has hit, when this boss has one). Set before Died so the
        // run's VICTORY sequence, which only the last boss's clear starts, finds it. Other bosses play no victory.
        public const float VictoryDelay = 0.5f;

        private void PlayDefeatPresentation()
        {
            if (!Application.isPlaying) return;
            float victoryDelay = VictoryDelay;
            if (TryGetComponent(out CrayonHeroTruckDefeat truck) && truck.HasFrames)
            {
                victoryDelay = truck.VictoryDelay;
                BossDefeatPresentation.Hold(truck.Duration);
            }
            BossDefeatPresentation.CueVictory(victoryDelay);
        }

        private int NextRandom(int maximumExclusive)
        {
            randomState ^= randomState << 13;
            randomState ^= randomState >> 17;
            randomState ^= randomState << 5;
            return (int)(randomState % (uint)maximumExclusive);
        }

        private float ScaleDuration(float duration) => Mathf.Max(0.01f, duration * CurrentTempoMultiplier);

        private void BeginPhaseTransition(int phase, float now)
        {
            if (pendingPhase >= phase || State == BossActionState.PhaseTransition) return;
            pendingPhase = phase;
            currentPatternIndex = -1;
            stunCancelledPattern = false;
            knockback?.Stop();
            SetState(BossActionState.PhaseTransition, now + PhaseTransitionDuration);
        }

        private void CompletePhaseTransition(float now)
        {
            SetPhase(pendingPhase <= 0 ? 2 : pendingPhase);
            pendingPhase = 0;
            previousPatternIndex = -1;
            Array.Clear(nextReusableTimes, 0, nextReusableTimes.Length);
            StartNextPattern(now);
        }

        private static uint SeedToState(int seed)
        {
            uint state = unchecked((uint)seed) ^ 0x9E3779B9u;
            return state == 0u ? 0xA341316Cu : state;
        }
    }
}
