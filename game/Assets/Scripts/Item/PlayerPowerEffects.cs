using System;
using System.Collections.Generic;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Item
{
    // Runs the 교주의 권능 effects (Power-1, plan 26 §4.4). Timed effects use game time, so pausing stops them, and
    // they follow the player across rooms and floors; death or the end of the Run ends them all.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health), typeof(PlayerStats), typeof(PlayerSP))]
    public sealed class PlayerPowerEffects : MonoBehaviour
    {
        private const float TickTolerance = 0.0001f;
        // 팝핀 스타 falls on the room center for this long, then hits every enemy in the room.
        public const float MeteorFallSeconds = .87f;
        // 찐짜천벌 strikes after its warning; 명치 꽂기 punches every enemy in turn after a wind-up.
        public const float SmiteStrikeSeconds = DivinePunishmentEffect.WarningSeconds;
        public const float PunchWindupSeconds = .12f;
        public const float PunchStaggerSeconds = .035f;
        // 찐짜천벌's splash: enemies within the effect's radius of the target take this many shock stacks.
        public const int SmiteSplashShockStacks = 2;
        // 애착 담요: a reduced hit still costs at least half a heart (1 HP unit).
        public const float BlanketDamageFloor = 1f;

        [SerializeField] private RoomGraphController roomGraph;
        // Verification seam: replaces the current room's enemy list.
        private Func<IEnumerable<Health>> enemySourceOverride;

        private Health health;
        private PlayerStats stats;
        private PlayerSP playerSP;
        private PlayerUltimate ultimate;
        private PlayerPowerSlot slot;
        private PlayerPowerPresentation presentation;

        // 팝핀 스타: player damage bonus from the enemies the last blast hit.
        private float blastDamageBonus;
        private float blastRemainingSeconds;
        private ItemEffectEntry pendingMeteor;
        private float meteorElapsed;
        private int meteorFloor, meteorRoom;
        private RoomNode meteorRoomNode;
        private float meteorFallSeconds = MeteorFallSeconds;
        private PoppinStarTiming.SoundTrack meteorFallingSound, meteorImpactSound;
        private bool meteorFallSoundPending, meteorImpactSoundPending;
        private int meteorFallVoice, meteorImpactVoice;
        private bool HasPendingMeteor => pendingMeteor != null || meteorFallSoundPending || meteorImpactSoundPending;
        private readonly List<PendingPowerSound> pendingPowerSounds = new();

        private struct PendingPowerSound
        {
            public CombatSfxCue Cue;
            public PoppinStarTiming.SoundTrack Track;
            public float Remaining;
            public int Floor, Room;
            public RoomNode Node;
        }

        // 찐짜천벌 and 명치 꽂기 land a moment after the cast, so the hit matches the effect. Leaving the room
        // first cancels them, like the meteor.
        private sealed class PendingSmite
        {
            public ItemEffectEntry Effect;
            public Health Target;
            public float Due;
            public DivinePunishmentEffect Visual;
        }

        private sealed class PendingStun
        {
            public Health Target;
            public float Due;
            public float Seconds;
            public bool FirstPunch;
        }

        private readonly List<PendingSmite> pendingSmites = new();
        private readonly List<PendingStun> pendingStuns = new();
        private readonly List<SolarPlexusEffect> punchVisuals = new();
        private float strikeClock;
        private int strikeFloor, strikeRoom;
        private RoomNode strikeRoomNode;

        private readonly Dictionary<ItemEffectType, ItemDefinition> lastSources = new();

        // 애착 담요
        private float blanketRemainingSeconds;
        private float blanketHealInterval;
        private float blanketHealAmount;
        private float blanketElapsed;
        private int blanketTotalTicks;
        private int blanketDeliveredTicks;

        // 급발진
        private float overdriveRemainingSeconds;
        private float overdriveAttackSpeed;
        private float overdriveMoveSpeed;

        // 날먹보호막 (2026-12-08 user): the shield pool is shared and the power's part counts as its bottom, so the
        // bubble and the speed last while any shield is left after the power is used and end when the pool runs out.
        private float freeloaderGranted;
        private float freeloaderLastRemaining;
        private float freeloaderShownAt;
        private float freeloaderHitAt = float.NegativeInfinity;
        private float freeloaderPoppedAt = float.NegativeInfinity;
        // 2026-12-08: the move speed bonus while the power's shield is left (its SecondaryMagnitude).
        private float freeloaderMoveSpeed;
        private bool freeloaderSpeedApplied;
        private ShieldBubble bubble;

        public RoomGraphController RoomGraph => roomGraph;
        public float BlastDamageBonus => blastRemainingSeconds > 0f ? blastDamageBonus : 0f;
        public float BlastRemainingSeconds => Mathf.Max(0f, blastRemainingSeconds);
        public bool IsBlanketActive => blanketRemainingSeconds > 0f;
        public float BlanketRemainingSeconds => Mathf.Max(0f, blanketRemainingSeconds);
        public int BlanketDeliveredTicks => blanketDeliveredTicks;
        public bool IsOverdriveActive => overdriveRemainingSeconds > 0f;
        public float OverdriveRemainingSeconds => Mathf.Max(0f, overdriveRemainingSeconds);
        public int LastHitCount { get; private set; }
        public Health LastSmiteTarget { get; private set; }
        public int LastSmiteSplashCount { get; private set; }
        public float FreeloaderShieldGranted => freeloaderGranted;
        public float FreeloaderShieldRemaining => freeloaderGranted > 0f && health != null
            ? Mathf.Clamp(health.CurrentShield, 0f, freeloaderGranted)
            : 0f;
        public bool IsFreeloaderShieldActive => FreeloaderShieldRemaining > TickTolerance;
        // The bubble blinks once half or less of the power's shield is left (half a heart of the one heart).
        public bool IsFreeloaderShieldLow => IsFreeloaderShieldActive &&
            FreeloaderShieldRemaining <= freeloaderGranted * 0.5f + TickTolerance;
        public float FreeloaderMoveSpeedBonus => IsFreeloaderShieldActive ? freeloaderMoveSpeed : 0f;
        public ShieldBubble Bubble => bubble;

        private void Awake()
        {
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
            playerSP = GetComponent<PlayerSP>();
            ultimate = GetComponent<PlayerUltimate>();
            slot = GetComponent<PlayerPowerSlot>();
        }

        public void Configure(RoomGraphController configuredRoomGraph)
        {
            roomGraph = configuredRoomGraph;
        }

        public void ConfigureEnemySourceForVerification(Func<IEnumerable<Health>> source)
        {
            enemySourceOverride = source;
        }

        private void Update() => Advance(Time.deltaTime);

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            UpdateShieldBubble(Time.time);
            presentation?.Update(OverdriveRemainingSeconds, BlanketRemainingSeconds);
        }

        private void OnDisable()
        {
            StopAll();
            presentation?.Dispose();
            presentation = null;
            if (bubble != null) bubble.Hide();
        }

        public bool CanExecute(ItemDefinition definition, out string reason)
        {
            if (definition == null || !definition.IsActivePower)
            {
                reason = "Only a 권능 can be used from the 권능 slot.";
                return false;
            }

            EnsureReferences();
            if (definition.Effects.Count == 0)
            {
                reason = $"{definition.DisplayName} has no effect connected yet.";
                return false;
            }

            foreach (ItemEffectEntry effect in definition.Effects)
            {
                if (!CanApply(effect, out reason)) return false;
            }

            reason = string.Empty;
            return true;
        }

        public void Execute(ItemDefinition definition)
        {
            if (!CanExecute(definition, out string reason))
                throw new InvalidOperationException($"[PlayerPowerEffects] {definition?.ItemId}: {reason}");

            foreach (ItemEffectEntry effect in definition.Effects)
            {
                lastSources[effect.EffectType] = definition;
                Apply(effect);
            }
        }

        // Buff-0 (presentation only): the power that last applied each effect type, for the HUD status icons.
        public ItemDefinition LastSource(ItemEffectType type) =>
            lastSources.TryGetValue(type, out ItemDefinition source) ? source : null;

        // Advances every timed effect. Paused game time (time scale 0) never advances them.
        public void Advance(float deltaSeconds)
        {
            if (pendingPowerSounds.Count == 0 && !HasPendingMeteor && !HasPendingStrikes && blastRemainingSeconds <= 0f && !IsBlanketActive &&
                !IsOverdriveActive) return;

            EnsureReferences();
            RunProgress progress = slot != null ? slot.Progress : null;
            if (health == null || health.IsDead || progress == null || progress.IsProgressionStopped)
            {
                StopAll();
                return;
            }

            if (HasPendingMeteor && (meteorFloor != progress.CurrentFloor ||
                meteorRoom != progress.CurrentRoom || meteorRoomNode != roomGraph?.CurrentNode))
                CancelMeteor();
            if (HasPendingStrikes && (strikeFloor != progress.CurrentFloor || strikeRoom != progress.CurrentRoom ||
                strikeRoomNode != roomGraph?.CurrentNode))
                CancelStrikes();

            if (deltaSeconds <= 0f || Time.timeScale <= 0f) return;
            AdvancePowerSounds(deltaSeconds, progress);

            if (blastRemainingSeconds > 0f)
            {
                blastRemainingSeconds -= deltaSeconds;
                if (blastRemainingSeconds <= TickTolerance) EndBlast();
            }

            if (IsBlanketActive) AdvanceBlanket(deltaSeconds);

            if (IsOverdriveActive)
            {
                overdriveRemainingSeconds -= deltaSeconds;
                if (overdriveRemainingSeconds <= TickTolerance) EndOverdrive();
            }

            if (HasPendingMeteor) AdvanceMeteor(deltaSeconds);
            if (HasPendingStrikes) AdvanceStrikes(deltaSeconds);
        }

        private bool HasPendingStrikes => pendingSmites.Count > 0 || pendingStuns.Count > 0;

        private void RememberStrikeRoom()
        {
            RunProgress progress = slot != null ? slot.Progress : null;
            if (!HasPendingStrikes) strikeClock = 0f;
            strikeFloor = progress != null ? progress.CurrentFloor : 0;
            strikeRoom = progress != null ? progress.CurrentRoom : 0;
            strikeRoomNode = roomGraph?.CurrentNode;
        }

        private void AdvanceStrikes(float deltaSeconds)
        {
            strikeClock += deltaSeconds + TickTolerance;
            for (int i = 0; i < pendingSmites.Count; i++)
            {
                PendingSmite smite = pendingSmites[i];
                if (smite.Due > strikeClock) continue;
                pendingSmites.RemoveAt(i--);
                StrikeSmite(smite);
            }
            for (int i = 0; i < pendingStuns.Count; i++)
            {
                PendingStun stun = pendingStuns[i];
                if (stun.Due > strikeClock) continue;
                pendingStuns.RemoveAt(i--);
                if (stun.FirstPunch) SchedulePowerSound(CombatSfxCue.PowerSolarPlexusHit);
                if (stun.Target == null || stun.Target.IsDead) continue;
                if (stun.Target.GetComponent<KnockbackReceiver>()?.ApplyStun(stun.Seconds) == true)
                    PowerEffectShape.Play(PowerEffectShape.Effect.Stun, stun.Target, stun.Seconds);
            }
            punchVisuals.RemoveAll(visual => visual == null);
            if (!HasPendingStrikes) punchVisuals.Clear();
        }

        private void CancelStrikes()
        {
            foreach (PendingSmite smite in pendingSmites)
                if (smite.Visual != null) smite.Visual.Cancel();
            foreach (SolarPlexusEffect visual in punchVisuals)
                if (visual != null) visual.Cancel();
            pendingSmites.Clear();
            pendingStuns.Clear();
            punchVisuals.Clear();
            strikeRoomNode = null;
        }

        private bool CanApply(ItemEffectEntry effect, out string reason)
        {
            if (effect == null)
            {
                reason = "Invalid 권능 effect: missing.";
                return false;
            }

            if (!effect.TryValidate(out string error))
            {
                reason = "Invalid 권능 effect: " + error;
                return false;
            }

            if (health == null || health.IsDead)
            {
                reason = "The player is dead.";
                return false;
            }

            switch (effect.EffectType)
            {
                case ItemEffectType.PowerRoomBlast when pendingMeteor != null:
                    reason = "Poppin star is already falling.";
                    return false;
                // Effects aimed at enemies would waste the gauge in an empty room.
                case ItemEffectType.PowerRoomBlast:
                case ItemEffectType.PowerSmite:
                case ItemEffectType.PowerStunRoomEnemies:
                case ItemEffectType.PowerRoomEnemyVulnerability:
                    if (CollectRoomEnemies().Count == 0)
                    {
                        reason = "There is no enemy in this room.";
                        return false;
                    }

                    reason = string.Empty;
                    return true;
                case ItemEffectType.PowerGainShield:
                    if (health.HealthAndShieldLimit > 0f &&
                        health.CurrentHealth + health.CurrentShield >= health.HealthAndShieldLimit)
                    {
                        reason = "Health and shield are already at the limit.";
                        return false;
                    }

                    reason = string.Empty;
                    return true;
                case ItemEffectType.PowerProtectiveBlanket:
                case ItemEffectType.PowerOverdrive:
                    reason = string.Empty;
                    return true;
                case ItemEffectType.PowerRestoreSP:
                    if (playerSP == null)
                    {
                        reason = "The player has no SP.";
                        return false;
                    }

                    reason = string.Empty;
                    return true;
                default:
                    reason = $"{effect.EffectType} is not a connected 권능 effect.";
                    return false;
            }
        }

        private void Apply(ItemEffectEntry effect)
        {
            switch (effect.EffectType)
            {
                case ItemEffectType.PowerRoomBlast:
                    BeginMeteor(effect);
                    break;
                case ItemEffectType.PowerProtectiveBlanket:
                    // Using it again while active restarts the window.
                    blanketRemainingSeconds = effect.DurationSeconds;
                    blanketHealInterval = effect.IntervalSeconds;
                    blanketHealAmount = effect.IntegerAmount;
                    blanketElapsed = 0f;
                    blanketDeliveredTicks = 0;
                    blanketTotalTicks = Mathf.Max(1,
                        Mathf.FloorToInt(effect.DurationSeconds / effect.IntervalSeconds + TickTolerance));
                    health.SetPowerDamageReduction(effect.Magnitude, BlanketDamageFloor);
                    if (Application.isPlaying)
                    {
                        presentation ??= new PlayerPowerPresentation(gameObject);
                        presentation.BeginBlanket();
                        SchedulePowerSound(CombatSfxCue.PowerBlanketCast);
                    }
                    Debug.Log($"[PlayerPowerEffects] Blanket for {blanketRemainingSeconds}s.", this);
                    break;
                case ItemEffectType.PowerSmite:
                    ApplySmite(effect);
                    break;
                case ItemEffectType.PowerStunRoomEnemies:
                    BeginPunches(effect);
                    break;
                case ItemEffectType.PowerRoomEnemyVulnerability:
                    foreach (Health enemy in CollectRoomEnemies())
                        enemy.ApplyIncomingDamageBonus(effect.Magnitude, effect.DurationSeconds);
                    break;
                case ItemEffectType.PowerGainShield:
                    ApplyFreeloaderShield(effect, Application.isPlaying ? Time.time : 0f);
                    SchedulePowerSound(CombatSfxCue.PowerCast);
                    break;
                case ItemEffectType.PowerOverdrive:
                    overdriveRemainingSeconds = effect.DurationSeconds;
                    overdriveAttackSpeed = effect.Magnitude;
                    overdriveMoveSpeed = effect.SecondaryMagnitude;
                    // Power-3 C (2026-12-16 user): a running high-grade cooldown loses ScaleMultiplier of its full
                    // length at once, and cooldowns started during 급발진 get 1 - ScaleMultiplier of their length.
                    float cooldownReduction = Mathf.Clamp01(effect.ScaleMultiplier);
                    if (ultimate != null && cooldownReduction > 0f)
                    {
                        ultimate.AdvanceCooldown(ultimate.Cooldown * cooldownReduction);
                        ultimate.SetCooldownStartMultiplier(1f - cooldownReduction);
                    }
                    if (Application.isPlaying)
                    {
                        presentation ??= new PlayerPowerPresentation(gameObject);
                        presentation.BeginOverdrive();
                        SchedulePowerSound(CombatSfxCue.PowerOverdrive);
                    }
                    ApplyStatBonuses();
                    Debug.Log($"[PlayerPowerEffects] Overdrive for {overdriveRemainingSeconds}s.", this);
                    break;
                case ItemEffectType.PowerRestoreSP:
                    playerSP.TryAdd(effect.IntegerAmount);
                    break;
            }
        }

        private void SchedulePowerSound(CombatSfxCue cue, bool beforeStrike = false)
        {
            if (!Application.isPlaying) return;
            PowerSoundTiming settings = Resources.Load<PowerSoundTiming>(PowerSoundTiming.ResourceName);
            PoppinStarTiming.SoundTrack track = settings != null ? settings.Get(cue) : PowerSoundTiming.DefaultTrack;
            if (track.muted || track.volume <= 0f || track.length == 0f) return;
            if (beforeStrike != (track.offset < 0f)) return;
            float delay = track.StartAt(beforeStrike ? PowerSoundTiming.Anchor(cue) : 0f);
            if (delay <= 0f)
            {
                track.Play(cue);
                return;
            }
            RunProgress progress = slot.Progress;
            pendingPowerSounds.Add(new PendingPowerSound
            {
                Cue = cue, Track = track, Remaining = delay, Floor = progress.CurrentFloor,
                Room = progress.CurrentRoom, Node = roomGraph?.CurrentNode,
            });
        }

        private void AdvancePowerSounds(float deltaSeconds, RunProgress progress)
        {
            for (int i = 0; i < pendingPowerSounds.Count; i++)
            {
                PendingPowerSound sound = pendingPowerSounds[i];
                if (sound.Floor != progress.CurrentFloor || sound.Room != progress.CurrentRoom || sound.Node != roomGraph?.CurrentNode)
                {
                    pendingPowerSounds.RemoveAt(i--);
                    continue;
                }
                sound.Remaining -= deltaSeconds;
                if (sound.Remaining > TickTolerance)
                {
                    pendingPowerSounds[i] = sound;
                    continue;
                }
                pendingPowerSounds.RemoveAt(i--);
                sound.Track.Play(sound.Cue);
            }
        }

        // A second use while the bubble is up adds to the same bubble instead of blowing a new one.
        private void ApplyFreeloaderShield(ItemEffectEntry effect, float now)
        {
            float remaining = FreeloaderShieldRemaining;
            float gained = health.GainShield(effect.Magnitude);
            Debug.Log($"[PlayerPowerEffects] Shield +{gained}.", this);
            if (gained <= 0f) return;
            if (remaining > TickTolerance)
            {
                freeloaderGranted = remaining + gained;
            }
            else
            {
                freeloaderGranted = gained;
                freeloaderShownAt = now;
                freeloaderHitAt = float.NegativeInfinity;
            }

            freeloaderPoppedAt = float.NegativeInfinity;
            freeloaderLastRemaining = FreeloaderShieldRemaining;
            freeloaderMoveSpeed = Mathf.Max(0f, effect.SecondaryMagnitude);
            RefreshFreeloaderSpeed();
        }

        // The speed lasts exactly as long as the power's shield: on when granted, off when it pops or the Run stops.
        private void RefreshFreeloaderSpeed()
        {
            bool active = FreeloaderMoveSpeedBonus > 0f;
            if (active == freeloaderSpeedApplied) return;
            freeloaderSpeedApplied = active;
            ApplyStatBonuses();
        }

        // Follows the power's shield every frame: a drop is a hit (ripple), reaching zero pops the bubble. Death or
        // the end of the Run removes it without a pop. Public so the verifier can drive it outside Play Mode.
        public void UpdateShieldBubble(float now)
        {
            EnsureReferences();
            RunProgress progress = slot != null ? slot.Progress : null;
            bool stopped = health == null || health.IsDead || (progress != null && progress.IsProgressionStopped);
            if (stopped)
            {
                freeloaderGranted = 0f;
                freeloaderLastRemaining = 0f;
                freeloaderPoppedAt = float.NegativeInfinity;
            }
            else if (freeloaderGranted > 0f)
            {
                float remaining = FreeloaderShieldRemaining;
                if (remaining <= TickTolerance)
                {
                    freeloaderGranted = 0f;
                    freeloaderPoppedAt = now;
                }
                else if (remaining < freeloaderLastRemaining - TickTolerance)
                {
                    freeloaderHitAt = now;
                }

                freeloaderLastRemaining = remaining;
            }

            RefreshFreeloaderSpeed();
            bool popping = now - freeloaderPoppedAt < ShieldBubble.PopSeconds;
            if (freeloaderGranted <= 0f && !popping)
            {
                if (bubble != null) bubble.Hide();
                return;
            }

            if (bubble == null)
            {
                bubble = ShieldBubble.Create(GetComponent<SpriteRenderer>());
                if (bubble == null) return;
            }

            if (freeloaderGranted > 0f)
                bubble.RenderShield(now - freeloaderShownAt, now, IsFreeloaderShieldLow, now - freeloaderHitAt);
            else
                bubble.RenderPop(now - freeloaderPoppedAt, now);
        }

        private void BeginMeteor(ItemEffectEntry effect)
        {
            List<Health> enemies = CollectRoomEnemies();
            if (enemies.Count == 0) return;

            CancelMeteor();
            PoppinStarTiming timing = Resources.Load<PoppinStarTiming>(PoppinStarTiming.ResourceName);
            meteorFallSeconds = timing != null ? timing.FallSeconds : MeteorFallSeconds;
            pendingMeteor = effect;
            meteorElapsed = 0f;
            RunProgress progress = slot.Progress;
            meteorFloor = progress.CurrentFloor;
            meteorRoom = progress.CurrentRoom;
            meteorRoomNode = roomGraph?.CurrentNode;
            LastHitCount = 0;

            if (!Application.isPlaying) return;
            Rect room = MeteorArea();
            presentation ??= new PlayerPowerPresentation(gameObject);
            presentation.BeginMeteor(new Vector3(room.center.x, room.center.y, transform.position.z), room);
            meteorFallingSound = timing != null ? timing.Falling : PoppinStarTiming.DefaultFalling;
            meteorImpactSound = timing != null ? timing.Impact : PoppinStarTiming.DefaultImpact;
            meteorFallSoundPending = meteorImpactSoundPending = true;
            PlayDueMeteorSounds();
        }

        // Where actors can stand in the current room; the camera view when no room profile is known.
        private Rect MeteorArea()
        {
            RoomNode node = roomGraph != null ? roomGraph.CurrentNode : null;
            if (node != null && node.Profile != null && node.Profile.MovementBounds.width > 0f &&
                node.Profile.MovementBounds.height > 0f)
            {
                Rect local = node.Profile.MovementBounds;
                Vector2 a = node.transform.TransformPoint(local.min), b = node.transform.TransformPoint(local.max);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }

            Camera view = Camera.main;
            if (view != null && view.orthographic)
            {
                float height = view.orthographicSize, width = height * view.aspect;
                Vector3 center = view.transform.position;
                return new Rect(center.x - width, center.y - height, width * 2f, height * 2f);
            }
            return new Rect(transform.position.x - 4f, transform.position.y - 3f, 8f, 6f);
        }

        private void CancelMeteor()
        {
            if (pendingMeteor != null) presentation?.CancelMeteor();
            CombatSfx.StopVoice(meteorFallVoice, 0f);
            CombatSfx.StopVoice(meteorImpactVoice, 0f);
            meteorFallVoice = meteorImpactVoice = 0;
            meteorFallSoundPending = meteorImpactSoundPending = false;
            pendingMeteor = null;
            meteorRoomNode = null;
        }

        private void PlayDueMeteorSounds()
        {
            if (meteorFallSoundPending && meteorElapsed >= meteorFallingSound.StartAt(0f))
            {
                meteorFallSoundPending = false;
                meteorFallVoice = meteorFallingSound.Play(CombatSfxCue.PowerPoppinFall);
            }
            if (meteorImpactSoundPending && meteorElapsed >= meteorImpactSound.StartAt(meteorFallSeconds))
            {
                meteorImpactSoundPending = false;
                meteorImpactVoice = meteorImpactSound.Play(CombatSfxCue.PowerPoppinImpact);
            }
        }

        private void AdvanceMeteor(float deltaSeconds)
        {
            meteorElapsed += deltaSeconds;
            PlayDueMeteorSounds();
            if (pendingMeteor == null) return;
            if (meteorElapsed < meteorFallSeconds)
            {
                presentation?.RenderMeteorFall(meteorElapsed / meteorFallSeconds);
                return;
            }

            ItemEffectEntry effect = pendingMeteor;
            pendingMeteor = null;
            if (presentation != null)
            {
                var targets = new List<Vector3>();
                foreach (Health enemy in CollectRoomEnemies())
                    if (enemy != null && !enemy.IsDead) targets.Add(enemy.transform.position);
                presentation.MeteorImpact(targets);
            }
            ApplyBlast(effect);
        }

        // The impact uses the attack value before this blast's own bonus is applied.
        private void ApplyBlast(ItemEffectEntry effect)
        {
            List<Health> enemies = CollectRoomEnemies();
            float baseDamage = stats.AttackDamage * effect.Magnitude;
            int hits = 0;
            foreach (Health enemy in enemies)
            {
                if (enemy == null || enemy.IsDead) continue;
                float damage = IsBoss(enemy) ? baseDamage : baseDamage * effect.ScaleMultiplier;
                enemy.TakeDamage(new DamageContext(gameObject, DamageSourceType.PlayerPower, damage));
                hits++;
            }

            LastHitCount = hits;
            if (hits == 0) return;
            float bonus = Mathf.Min(hits, effect.IntegerAmount) * effect.SecondaryMagnitude;
            // A second blast while one is running keeps the larger bonus and restarts the timer.
            blastDamageBonus = Mathf.Max(BlastDamageBonus, bonus);
            blastRemainingSeconds = effect.DurationSeconds;
            ApplyStatBonuses();
            Debug.Log($"[PlayerPowerEffects] Poppin star hit {hits} enemies: damage +{blastDamageBonus:P0} for " +
                      $"{blastRemainingSeconds}s.", this);
        }

        // 찐짜천벌: a boss is chosen first; otherwise the enemy with the most current health.
        private void ApplySmite(ItemEffectEntry effect)
        {
            Health target = SmiteTarget();
            LastSmiteTarget = target;
            if (target == null) return;
            RememberStrikeRoom();
            pendingSmites.Add(new PendingSmite
            {
                Effect = effect,
                Target = target,
                Due = strikeClock + SmiteStrikeSeconds,
                Visual = Application.isPlaying ? DivinePunishmentEffect.Play(target, gameObject) : null,
            });
            SchedulePowerSound(CombatSfxCue.PowerDivineStrike, beforeStrike: true);
        }

        // A boss first, otherwise the enemy with the most health.
        private Health SmiteTarget()
        {
            Health target = null;
            foreach (Health enemy in CollectRoomEnemies())
            {
                if (target == null) target = enemy;
                else if (IsBoss(enemy) != IsBoss(target))
                {
                    if (IsBoss(enemy)) target = enemy;
                }
                else if (enemy.CurrentHealth > target.CurrentHealth) target = enemy;
            }
            return target;
        }

        private void StrikeSmite(PendingSmite smite)
        {
            // If the warned enemy died meanwhile, the bolt picks the next one by the same rule.
            Health target = smite.Target;
            if (target == null || target.IsDead || !CollectRoomEnemies().Contains(target)) target = SmiteTarget();
            if (smite.Visual != null) smite.Visual.Strike(target);
            LastSmiteTarget = target;
            if (target == null) return;

            SchedulePowerSound(CombatSfxCue.PowerDivineStrike);
            ItemEffectEntry effect = smite.Effect;
            // Shock first, so items that reward hits on shocked enemies count the lightning.
            ShockSettings shock = new(1f, effect.SecondaryMagnitude, effect.DurationSeconds, effect.IntegerAmount);
            for (int stack = 0; stack < effect.IntegerAmount; stack++) EnemyStatusEffects.TryApplyShock(target, shock, 0f);
            float attack = stats.AttackDamage;
            Vector2 impact = target.transform.position;
            target.TakeDamage(new DamageContext(gameObject, DamageSourceType.PlayerPower, attack * effect.Magnitude));

            // Splash: nearby enemies take a smaller share and lighter shock, so a crowd still favours 팝핀 스타.
            int splashed = 0;
            if (effect.Radius > 0f && effect.ScaleMultiplier > 0f)
            {
                ShockSettings light = new(1f, effect.SecondaryMagnitude, effect.DurationSeconds, effect.IntegerAmount);
                foreach (Health enemy in CollectRoomEnemies())
                {
                    if (enemy == null || enemy == target || enemy.IsDead) continue;
                    if (((Vector2)enemy.transform.position - impact).sqrMagnitude > effect.Radius * effect.Radius) continue;
                    for (int stack = 0; stack < SmiteSplashShockStacks; stack++)
                        EnemyStatusEffects.TryApplyShock(enemy, light, 0f);
                    if (smite.Visual != null) smite.Visual.Splash(enemy);
                    enemy.TakeDamage(new DamageContext(gameObject, DamageSourceType.PlayerPower,
                        attack * effect.ScaleMultiplier));
                    splashed++;
                }
            }
            LastSmiteSplashCount = splashed;
            Debug.Log($"[PlayerPowerEffects] Divine punishment struck {target.name} and {splashed} nearby.", this);
        }

        // Closest enemies are punched first; each stun lands with its own punch.
        private void BeginPunches(ItemEffectEntry effect)
        {
            List<Health> enemies = CollectRoomEnemies();
            enemies.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude
                .CompareTo((b.transform.position - transform.position).sqrMagnitude));
            RememberStrikeRoom();
            var hits = new List<(Health, float)>(enemies.Count);
            for (int i = 0; i < enemies.Count; i++)
            {
                float delay = PunchWindupSeconds + i * PunchStaggerSeconds;
                pendingStuns.Add(new PendingStun
                {
                    Target = enemies[i], Due = strikeClock + delay, Seconds = effect.DurationSeconds, FirstPunch = i == 0,
                });
                hits.Add((enemies[i], delay));
            }
            if (Application.isPlaying && hits.Count > 0)
            {
                SchedulePowerSound(CombatSfxCue.PowerSolarPlexusHit, beforeStrike: true);
                SolarPlexusEffect visual = SolarPlexusEffect.Play(gameObject, hits);
                if (visual != null) punchVisuals.Add(visual);
            }
        }

        private void AdvanceBlanket(float deltaSeconds)
        {
            blanketElapsed += deltaSeconds;
            int dueTicks = Mathf.Min(blanketTotalTicks,
                Mathf.FloorToInt(blanketElapsed / blanketHealInterval + TickTolerance));
            while (blanketDeliveredTicks < dueTicks)
            {
                blanketDeliveredTicks++;
                health.Heal(blanketHealAmount);
            }

            blanketRemainingSeconds -= deltaSeconds;
            if (blanketRemainingSeconds <= TickTolerance) EndBlanket();
        }

        // The alive enemies of the room the player is in. Enemies of other rooms are never touched.
        public List<Health> CollectRoomEnemies()
        {
            IEnumerable<Health> overridden = enemySourceOverride?.Invoke();
            if (overridden != null) return CurrentRoomEnemies.Filter(overridden);
            if (roomGraph == null) roomGraph = FindFirstObjectByType<RoomGraphController>();
            return CurrentRoomEnemies.Collect(roomGraph);
        }

        private static bool IsBoss(Health enemy) => enemy != null && enemy.GetComponent<BossController>() != null;

        private void ApplyStatBonuses()
        {
            if (stats == null) return;
            stats.SetPowerBonuses(BlastDamageBonus,
                IsOverdriveActive ? overdriveAttackSpeed : 0f,
                (IsOverdriveActive ? overdriveMoveSpeed : 0f) + (freeloaderSpeedApplied ? freeloaderMoveSpeed : 0f));
        }

        private void EndBlast()
        {
            blastRemainingSeconds = 0f;
            blastDamageBonus = 0f;
            ApplyStatBonuses();
        }

        private void EndBlanket()
        {
            blanketRemainingSeconds = 0f;
            health?.SetPowerDamageReduction(0f, 0f);
        }

        private void EndOverdrive()
        {
            overdriveRemainingSeconds = 0f;
            overdriveAttackSpeed = 0f;
            overdriveMoveSpeed = 0f;
            if (ultimate != null) ultimate.SetCooldownStartMultiplier(1f);
            ApplyStatBonuses();
        }

        private void StopAll()
        {
            pendingPowerSounds.Clear();
            CancelMeteor();
            CancelStrikes();
            EndBlast();
            EndBlanket();
            EndOverdrive();
        }

        private void EnsureReferences()
        {
            if (health == null || stats == null || playerSP == null || slot == null) Awake();
        }
    }
}
