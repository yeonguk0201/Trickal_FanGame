using System;
using System.Collections.Generic;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    // Boss-Pattern-4 (37번 §3, §4): the leap whirlwind. The hero spreads its wings and leaps (Telegraph, on the ground),
    // hovers over the spot it left beating its wings (Active, in the air like the plunge: no damage, no collision, no
    // contact damage, stuns still land) while whirlwind actions go out, then comes down where it rose (Recovery).
    //
    // One leap has 2 actions (golden 3), each of a kind drawn at random; a kind already used in this leap is drawn
    // with its weight times usedKindWeight. Actions may overlap.
    //   A launched: one by one from the hero's spot, flying slowly at the player; one hit, then it is gone.
    //   B zone:     at random spots; forms harmlessly, then its centre ticks damage; pulls hardest.
    //   C spinning: several around the hero, spiralling out and blinking; out of sight they neither hit nor pull.
    // Every whirlwind pulls the player toward its centre (summed, capped) unless the player is invulnerable; a flying
    // player is pulled too. A zone's ticks are a floor hazard and miss a flying player.
    //
    // A stun cancels the leap: no new whirlwinds; launched ones keep flying, zones fade out, spinning ones end the next
    // time they blink out. A finished leap leaves its whirlwinds to run their course.
    public sealed partial class CrayonHeroBossPatternRuntime
    {
        [Header("Leap whirlwind")]
        [SerializeField] private CrayonWhirlwindSettings whirlwind = new CrayonWhirlwindSettings();

        // Whirlwind leap frames 0..3 over the takeoff: 0 holds, then 1..3 at the art preview's 130 / 80 / 90 ms.
        private static readonly float[] WhirlwindTakeoffFrameEnds = { 0.15f, 0.28f, 0.36f };
        // Hover 0, 1, 2, 1 at 100 / 70 / 90 / 70 ms (pose indices 5..7; 4 is the same drawing as hover 0).
        private static readonly int[] HoverLoopPoses = { 5, 6, 7, 6 };
        private static readonly float[] HoverLoopSeconds = { 0.1f, 0.07f, 0.09f, 0.07f };
        private const float WhirlwindSpawnSpread = 0.15f;
        private const float WhirlwindCenterDeadZone = 0.12f;
        // The ground layer sorts below the characters, the funnel above them.
        private const int WhirlwindBodyOrderOffset = 3;

        private enum WhirlwindStage { None, Takeoff, Air, Landing }

        // The game and the boss test room draw whirlwinds with CodexCrayonTempest (2026-12-06 user). false falls back to
        // CrayonWhirlwindEffect, which the Editor preview and the verifier's drawing check still use.
        internal bool UseCodexTempest { get; set; } = true;

        private sealed class Whirlwind
        {
            public CrayonWhirlwindKind Kind;
            public bool Golden;
            // The leap that sent it out, so only the current leap's whirlwinds keep the hero up.
            public int Leap;
            public Vector2 Origin, Velocity, Position;
            public float OrbitStartAngle, AngularSpeed, SpreadSpeed;
            public float SpawnedAt, NextTickAt, FadingAt = float.NaN;
            public bool HitApplied, EndAtNextHide, Shown = true;
            public float HitRadius, PullRadius, PullStrength;
            public CrayonWhirlwindEffect Effect;
            public CodexCrayonTempest Tempest;

            public void FinishEffect(bool burst)
            {
                if (Effect != null) Effect.Finish(burst);
                if (Tempest != null) Tempest.Finish(burst);
                Effect = null;
                Tempest = null;
            }
        }

        private struct WhirlwindSpawn
        {
            public float At;
            public CrayonWhirlwindKind Kind;
            public float SpinSign;
            // The spinning ones of one action start together, spaced round the hero.
            public int RingIndex, RingCount;
        }

        private readonly List<Whirlwind> whirlwinds = new List<Whirlwind>();
        private readonly List<WhirlwindSpawn> pendingWhirlwindSpawns = new List<WhirlwindSpawn>();
        private readonly List<CrayonWhirlwindKind> lastWhirlwindKinds = new List<CrayonWhirlwindKind>();
        private WhirlwindStage whirlwindStage;
        private float whirlwindTakeoffStartedAt, whirlwindAirStartedAt, whirlwindAirEndsAt, whirlwindLandingStartedAt;
        private Vector2 whirlwindGround;
        private bool whirlwindGolden;
        private int whirlwindPoseIndex = -1;
        private int whirlwindLeap;

        public CrayonWhirlwindSettings WhirlwindSettings => whirlwind;
        // Pose groups for BossMovementAnimator's whirlwind frames: leap 0..4, hover 5..7.
        public int WhirlwindPoseIndex => whirlwindPoseIndex;
        public bool IsWhirlwindAirborne => whirlwindStage == WhirlwindStage.Air;
        public Vector2 WhirlwindGround => whirlwindGround;
        // The earliest the hero may land; it stays up longer while this leap's whirlwinds are still out.
        public float WhirlwindAirEndsAt => whirlwindAirEndsAt;
        public int LeapWhirlwindCount => CountLeapWhirlwinds();
        public float CurrentWhirlwindAirTime => IsGolden ? whirlwind.goldenAirTime : whirlwind.airTime;
        public int CurrentWhirlwindActions => IsGolden ? whirlwind.goldenActions : whirlwind.actions;
        public IReadOnlyList<CrayonWhirlwindKind> LastWhirlwindKinds => lastWhirlwindKinds;
        public int ActiveWhirlwindCount => whirlwinds.Count;
        public int PendingWhirlwindSpawnCount => pendingWhirlwindSpawns.Count;
        public int WhirlwindHitCount { get; private set; }
        // The suction last applied to the player, after the cap.
        public Vector2 LastWhirlwindPull { get; private set; }

        public int CountWhirlwinds(CrayonWhirlwindKind kind)
        {
            int count = 0;
            foreach (Whirlwind item in whirlwinds) if (item.Kind == kind) count++;
            return count;
        }

        // Where each whirlwind of a kind is now, for the verifier.
        public List<Vector2> WhirlwindPositions(CrayonWhirlwindKind kind)
        {
            var positions = new List<Vector2>();
            foreach (Whirlwind item in whirlwinds) if (item.Kind == kind) positions.Add(item.Position);
            return positions;
        }

        public bool IsWhirlwindShown(int index) => index >= 0 && index < whirlwinds.Count && whirlwinds[index].Shown;
        public bool IsWhirlwindFading(int index) =>
            index >= 0 && index < whirlwinds.Count && !float.IsNaN(whirlwinds[index].FadingAt);

        // The boss test room and the verifier: the next leap uses these kinds, as many as its actions, instead of
        // drawing them.
        private CrayonWhirlwindKind[] forcedWhirlwindKinds;

        public void ForceNextWhirlwindKinds(params CrayonWhirlwindKind[] kinds) =>
            forcedWhirlwindKinds = kinds != null && kinds.Length > 0 ? (CrayonWhirlwindKind[])kinds.Clone() : null;

        public void ConfigureWhirlwind(CrayonWhirlwindSettings settings) =>
            whirlwind = settings != null ? settings.Clone() : new CrayonWhirlwindSettings();

        // Draws each action's kind. `random` gives 0 <= value < maximum.
        public static CrayonWhirlwindKind[] ResolveWhirlwindKinds(int actions, float usedKindWeight, Func<int, int> random)
        {
            var kinds = new CrayonWhirlwindKind[Mathf.Max(1, actions)];
            var weights = new[] { 1000, 1000, 1000 };
            for (int action = 0; action < kinds.Length; action++)
            {
                int total = weights[0] + weights[1] + weights[2];
                int roll = random(Mathf.Max(1, total));
                int pick = roll < weights[0] ? 0 : roll < weights[0] + weights[1] ? 1 : 2;
                kinds[action] = (CrayonWhirlwindKind)pick;
                weights[pick] = Mathf.Max(1, Mathf.RoundToInt(weights[pick] * Mathf.Clamp01(usedKindWeight)));
            }
            return kinds;
        }

        public static int ResolveWhirlwindTakeoffPose(float elapsed)
        {
            for (int frame = 0; frame < WhirlwindTakeoffFrameEnds.Length; frame++)
                if (elapsed < WhirlwindTakeoffFrameEnds[frame]) return frame;
            return 3;
        }

        public static int ResolveHoverPose(float elapsed)
        {
            float loop = 0f;
            foreach (float seconds in HoverLoopSeconds) loop += seconds;
            float time = Mathf.Repeat(Mathf.Max(0f, elapsed), loop);
            for (int frame = 0; frame < HoverLoopSeconds.Length; frame++)
            {
                if (time < HoverLoopSeconds[frame]) return HoverLoopPoses[frame];
                time -= HoverLoopSeconds[frame];
            }
            return HoverLoopPoses[0];
        }

        // Leap frames 3, 2, 1 as the hero comes down.
        public static int ResolveWhirlwindLandingPose(float elapsed, float landing)
        {
            float share = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, landing));
            return share < 1f / 3f ? 3 : share < 2f / 3f ? 2 : 1;
        }

        // Speed toward the centre at `distance` from it: full up to 60% of the reach, nothing at its edge, and none
        // right on the centre so the player does not jitter there.
        public static float WhirlwindPullFalloff(float distance, float reach)
        {
            if (distance <= WhirlwindCenterDeadZone || distance >= reach) return 0f;
            return Mathf.Clamp01((reach - distance) / Mathf.Max(0.01f, reach * 0.4f));
        }

        private void BeginWhirlwindTakeoff()
        {
            StopMovement();
            UpdateAimDirection();
            boss?.OverrideEnteringTelegraphDuration(whirlwind.takeoff);
            whirlwindStage = WhirlwindStage.Takeoff;
            whirlwindTakeoffStartedAt = lastTickTime;
            whirlwindPoseIndex = 0;
            // 2026-12-06 user: the whirlwind leap uses only its own sounds, the leap whoosh and the tornado wind.
            CombatSfx.Play(CombatSfxCue.BossCrayonLeap);
        }

        // Active starts: the hero hovers over the spot it rose from and the actions are drawn and scheduled.
        private bool BeginWhirlwindAir(float now)
        {
            if (target == null) return false;
            RestorePlayerCollision(true);
            whirlwindGolden = IsGolden;
            EnemyFeet.GroundShape(gameObject, out whirlwindGround, out _);
            queuedMoveFixedTime = float.NaN;
            SetAirborneColliders(true);
            health.SetInvulnerable(true);
            whirlwindStage = WhirlwindStage.Air;
            whirlwindAirStartedAt = now;
            whirlwindPoseIndex = 4;
            whirlwindLeap++;

            int actions = whirlwindGolden ? whirlwind.goldenActions : whirlwind.actions;
            CrayonWhirlwindKind[] kinds = ResolveWhirlwindKinds(actions, whirlwind.usedKindWeight, NextRandom);
            if (forcedWhirlwindKinds != null)
                for (int action = 0; action < kinds.Length; action++)
                    kinds[action] = forcedWhirlwindKinds[Mathf.Min(action, forcedWhirlwindKinds.Length - 1)];
            forcedWhirlwindKinds = null;
            lastWhirlwindKinds.Clear();
            lastWhirlwindKinds.AddRange(kinds);
            pendingWhirlwindSpawns.Clear();
            float spacing = whirlwindGolden ? whirlwind.goldenActionSpacing : whirlwind.actionSpacing;
            float lastSpawn = now;
            for (int action = 0; action < kinds.Length; action++)
            {
                float start = now + whirlwind.firstActionDelay + action * spacing;
                float spinSign = NextRandom(2) == 0 ? 1f : -1f;
                int count = kinds[action] switch
                {
                    CrayonWhirlwindKind.Launched => whirlwindGolden ? whirlwind.goldenLaunchedCount : whirlwind.launchedCount,
                    CrayonWhirlwindKind.Zone => whirlwindGolden ? whirlwind.goldenZoneCount : whirlwind.zoneCount,
                    _ => whirlwindGolden ? whirlwind.goldenSpinningCount : whirlwind.spinningCount,
                };
                // Launched ones go one by one; zones a beat apart; the spinning ones all at once, then spread.
                float interval = kinds[action] switch
                {
                    CrayonWhirlwindKind.Launched => whirlwindGolden ? whirlwind.goldenLaunchedInterval : whirlwind.launchedInterval,
                    CrayonWhirlwindKind.Zone => WhirlwindSpawnSpread,
                    _ => 0f,
                };
                for (int index = 0; index < count; index++)
                {
                    float at = start + index * interval;
                    pendingWhirlwindSpawns.Add(new WhirlwindSpawn
                    {
                        At = at, Kind = kinds[action], SpinSign = spinSign, RingIndex = index, RingCount = count,
                    });
                    lastSpawn = Mathf.Max(lastSpawn, at);
                }
            }
            // Stable by time, so the spinning ones of one action keep their order.
            var ordered = new List<WhirlwindSpawn>(pendingWhirlwindSpawns);
            pendingWhirlwindSpawns.Clear();
            ordered.Sort((a, b) => a.At != b.At ? a.At.CompareTo(b.At) : a.RingIndex.CompareTo(b.RingIndex));
            pendingWhirlwindSpawns.AddRange(ordered);
            whirlwindAirEndsAt = Mathf.Max(now + (whirlwindGolden ? whirlwind.goldenAirTime : whirlwind.airTime),
                lastSpawn + WhirlwindSpawnSpread);
            // The landing ends the Active state itself.
            boss?.SynchronizeActiveEndTime(float.PositiveInfinity);
            return true;
        }

        private void TickWhirlwindPattern(float now)
        {
            switch (whirlwindStage)
            {
                case WhirlwindStage.Air:
                {
                    float elapsed = now - whirlwindAirStartedAt;
                    whirlwindPoseIndex = elapsed < HoverLoopSeconds[0] ? 4 : ResolveHoverPose(elapsed - HoverLoopSeconds[0]);
                    // Turns to face the player while it hovers.
                    UpdateAimDirection();
                    SpawnDueWhirlwinds(now);
                    // Hovers until every whirlwind of this leap is gone, then comes down (2026-12-05 user).
                    if (now >= whirlwindAirEndsAt && pendingWhirlwindSpawns.Count == 0 && CountLeapWhirlwinds() == 0)
                    {
                        whirlwindStage = WhirlwindStage.Landing;
                        whirlwindLandingStartedAt = now;
                        whirlwindPoseIndex = 3;
                        ReturnToGround();
                    }
                    break;
                }
                case WhirlwindStage.Landing:
                    whirlwindPoseIndex = ResolveWhirlwindLandingPose(now - whirlwindLandingStartedAt, whirlwind.landing);
                    if (now >= whirlwindLandingStartedAt + whirlwind.landing) boss?.SynchronizeActiveEndTime(now);
                    break;
                default:
                    boss?.SynchronizeActiveEndTime(now);
                    break;
            }
        }

        private void SpawnDueWhirlwinds(float now)
        {
            while (pendingWhirlwindSpawns.Count > 0 && pendingWhirlwindSpawns[0].At <= now)
            {
                WhirlwindSpawn spawn = pendingWhirlwindSpawns[0];
                pendingWhirlwindSpawns.RemoveAt(0);
                SpawnWhirlwind(spawn, now);
            }
        }

        private void SpawnWhirlwind(WhirlwindSpawn spawn, float now)
        {
            bool golden = whirlwindGolden;
            var item = new Whirlwind { Kind = spawn.Kind, Golden = golden, SpawnedAt = now, Leap = whirlwindLeap };
            switch (spawn.Kind)
            {
                case CrayonWhirlwindKind.Launched:
                {
                    Vector2 aim = TargetGroundPoint() - whirlwindGround;
                    Vector2 direction = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.down;
                    item.Origin = item.Position = whirlwindGround;
                    item.Velocity = direction * (golden ? whirlwind.goldenLaunchedSpeed : whirlwind.launchedSpeed);
                    item.HitRadius = whirlwind.launchedHitRadius;
                    item.PullRadius = whirlwind.launchedPullRadius;
                    item.PullStrength = golden ? whirlwind.goldenLaunchedPull : whirlwind.launchedPull;
                    break;
                }
                case CrayonWhirlwindKind.Zone:
                    item.Origin = item.Position = ResolveZoneSpot();
                    item.HitRadius = whirlwind.zoneTickRadius;
                    item.PullRadius = whirlwind.zonePullRadius;
                    item.PullStrength = golden ? whirlwind.goldenZonePull : whirlwind.zonePull;
                    item.NextTickAt = now + whirlwind.zoneWarning;
                    break;
                default:
                    item.Origin = whirlwindGround;
                    item.OrbitStartAngle = Mathf.PI * 2f * spawn.RingIndex / Mathf.Max(1, spawn.RingCount);
                    item.AngularSpeed = spawn.SpinSign * whirlwind.spinningTurnDegrees * Mathf.Deg2Rad;
                    item.SpreadSpeed = golden ? whirlwind.goldenSpinningSpreadSpeed : whirlwind.spinningSpreadSpeed;
                    item.Position = SpinningPosition(item, 0f);
                    item.HitRadius = whirlwind.spinningHitRadius;
                    item.PullRadius = whirlwind.spinningPullRadius;
                    item.PullStrength = golden ? whirlwind.goldenLaunchedPull : whirlwind.launchedPull;
                    break;
            }
            float grow = spawn.Kind == CrayonWhirlwindKind.Zone ? whirlwind.zoneWarning : 0.25f;
            float drawnHit = spawn.Kind == CrayonWhirlwindKind.Zone ? item.HitRadius : 0f;
            if (UseCodexTempest && Application.isPlaying)
            {
                item.Tempest = CodexCrayonTempest.Show(item.Position, spawn.Kind, golden, drawnHit, item.PullRadius,
                    grow, visual, WarningOrderOffset + 1, WhirlwindBodyOrderOffset);
                boss?.RegisterOwnedObject(item.Tempest.gameObject);
            }
            else
            {
                item.Effect = CrayonWhirlwindEffect.Show(item.Position, spawn.Kind, golden, drawnHit, item.PullRadius, grow,
                    visual, WarningOrderOffset + 1, WhirlwindBodyOrderOffset);
                if (item.Effect != null) boss?.RegisterOwnedObject(item.Effect.gameObject);
            }
            whirlwinds.Add(item);
        }

        private int CountLeapWhirlwinds()
        {
            int count = 0;
            foreach (Whirlwind item in whirlwinds)
                if (item.Leap == whirlwindLeap) count++;
            return count;
        }

        private Vector2 SpinningPosition(Whirlwind item, float age)
        {
            float radius = whirlwind.spinningStartRadius + item.SpreadSpeed * age;
            float angle = item.OrbitStartAngle + item.AngularSpeed * age;
            return item.Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        // A random spot the zone's centre can stand on, away from other zones where possible.
        private Vector2 ResolveZoneSpot()
        {
            Rect area = Shrink(standingBounds, 0.4f);
            Vector2 best = area.center;
            float bestSeparation = -1f;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var candidate = new Vector2(area.xMin + area.width * NextRandom(10000) / 10000f,
                    area.yMin + area.height * NextRandom(10000) / 10000f);
                if (!IsStandable(candidate, new Vector2(0.3f, 0.15f))) continue;
                float separation = float.PositiveInfinity;
                foreach (Whirlwind other in whirlwinds)
                    if (other.Kind == CrayonWhirlwindKind.Zone && float.IsNaN(other.FadingAt))
                        separation = Mathf.Min(separation, Vector2.Distance(candidate, other.Position));
                if (separation >= whirlwind.zoneSeparation) return candidate;
                if (separation > bestSeparation) { bestSeparation = separation; best = candidate; }
            }
            return best;
        }

        // Runs in every state, so whirlwinds keep going through the recovery, the next pattern and a stun.
        // The wind loops on a voice of its own while any whirlwind is out, and fades when the last one is gone.
        private const float TornadoFadeSeconds = 0.5f;
        private int tornadoVoice;
        public bool IsTornadoSoundActive => tornadoVoice != 0;

        private void SyncTornadoSound(float fadeSeconds = TornadoFadeSeconds)
        {
            if (whirlwinds.Count > 0 && tornadoVoice == 0)
                tornadoVoice = CombatSfx.PlayVoice(CombatSfxCue.BossCrayonTornadoLoop, true);
            else if (whirlwinds.Count == 0 && tornadoVoice != 0)
            {
                CombatSfx.StopVoice(tornadoVoice, fadeSeconds);
                tornadoVoice = 0;
            }
        }

        private void TickWhirlwinds(float now)
        {
            SyncTornadoSound();
            if (whirlwinds.Count == 0)
            {
                LastWhirlwindPull = Vector2.zero;
                return;
            }
            Vector2 feet = TargetGroundPoint();
            bool damageable = IsDamageableTarget();
            PlayerFlight flight = damageable ? target.GetComponentInParent<PlayerFlight>() : null;
            bool flying = flight != null && flight.IsFlying;
            Vector2 pull = Vector2.zero;
            for (int index = whirlwinds.Count - 1; index >= 0; index--)
            {
                Whirlwind item = whirlwinds[index];
                float age = Mathf.Max(0f, now - item.SpawnedAt);
                // `shown` scales the suction, `drawn` the drawing.
                float shown = 1f, drawn = 1f;
                bool remove = false;
                switch (item.Kind)
                {
                    case CrayonWhirlwindKind.Launched:
                        item.Position = item.Origin + item.Velocity * age;
                        // It pierces (2026-12-06 user): one hit, then it flies on through the player.
                        if (damageable && !item.HitApplied && Vector2.Distance(feet, item.Position) <= item.HitRadius)
                        {
                            ApplyTargetDamage(whirlwind.damageTier, DamageSourceType.EnemyProjectile);
                            item.HitApplied = true;
                            WhirlwindHitCount++;
                        }
                        if (age >= whirlwind.launchedLifetime || !Shrink(arenaBounds, -1f).Contains(item.Position))
                            remove = true;
                        break;
                    case CrayonWhirlwindKind.Zone:
                    {
                        bool formed = age >= whirlwind.zoneWarning;
                        float endsAt = item.SpawnedAt + whirlwind.zoneWarning + whirlwind.zoneDuration;
                        if (float.IsNaN(item.FadingAt) && now >= endsAt) item.FadingAt = endsAt;
                        bool fading = !float.IsNaN(item.FadingAt);
                        drawn = fading ? 1f - Mathf.Clamp01((now - item.FadingAt) / whirlwind.zoneFade) : 1f;
                        if (fading && drawn <= 0f)
                        {
                            remove = true;
                            break;
                        }
                        // It forms harmlessly; once formed, its centre ticks until it starts to fade.
                        if (formed && !fading && damageable && !flying && now >= item.NextTickAt &&
                            Vector2.Distance(feet, item.Position) <= item.HitRadius)
                        {
                            ApplyTargetDamage(whirlwind.damageTier, DamageSourceType.EnemyMelee);
                            item.NextTickAt = now + whirlwind.zoneTickInterval;
                            WhirlwindHitCount++;
                        }
                        shown = formed ? drawn : 0f;
                        break;
                    }
                    default:
                    {
                        item.Position = SpinningPosition(item, age);
                        float cycle = whirlwind.spinningShown + whirlwind.spinningHidden;
                        float phase = Mathf.Repeat(age, cycle);
                        item.Shown = phase < whirlwind.spinningShown;
                        float edge = Mathf.Min(0.08f, whirlwind.spinningShown * 0.25f);
                        shown = drawn = item.Shown
                            ? Mathf.Min(Mathf.Clamp01(phase / edge), Mathf.Clamp01((whirlwind.spinningShown - phase) / edge))
                            : 0f;
                        if (age >= whirlwind.spinningLifetime ||
                            Vector2.Distance(item.Position, item.Origin) > FarthestArenaCorner(item.Origin) + 1f)
                            item.EndAtNextHide = true;
                        if (item.EndAtNextHide && !item.Shown)
                        {
                            remove = true;
                            break;
                        }
                        if (item.Shown && damageable && !item.HitApplied &&
                            Vector2.Distance(feet, item.Position) <= item.HitRadius)
                        {
                            ApplyTargetDamage(whirlwind.damageTier, DamageSourceType.EnemyProjectile);
                            item.HitApplied = true;
                            WhirlwindHitCount++;
                        }
                        break;
                    }
                }
                if (remove)
                {
                    item.FinishEffect(false);
                    whirlwinds.RemoveAt(index);
                    continue;
                }
                if (item.Effect != null)
                {
                    item.Effect.ViewerFeet = target != null ? feet : (Vector2?)null;
                    item.Effect.SetState(item.Position, age, drawn);
                }
                if (item.Tempest != null)
                {
                    item.Tempest.ViewerFeet = target != null ? feet : (Vector2?)null;
                    item.Tempest.Draw(item.Position, age, drawn, item.Golden);
                }
                if (damageable && shown > 0f)
                {
                    Vector2 toward = item.Position - feet;
                    float distance = toward.magnitude;
                    float falloff = WhirlwindPullFalloff(distance, item.PullRadius);
                    if (falloff > 0f) pull += toward / distance * item.PullStrength * falloff * shown;
                }
            }
            if (pull.magnitude > whirlwind.pullCap) pull = pull.normalized * whirlwind.pullCap;
            Health targetHealth = damageable ? target.GetComponentInParent<Health>() : null;
            if (targetHealth == null || targetHealth.IsInvulnerable) pull = Vector2.zero;
            LastWhirlwindPull = pull;
            if (pull.sqrMagnitude > 0f)
            {
                PlayerMovement player = target.GetComponentInParent<PlayerMovement>();
                if (player != null) player.ApplyExternalPull(pull);
            }
        }

        // A stun or a cancelled pattern: the hero drops where it is, nothing new goes out and every whirlwind ends the
        // way it normally does (2026-12-05 user): launched ones fade where they are, zones fade, spinning ones end
        // when they next blink out.
        private void CancelWhirlwind(float now)
        {
            bool wasAirborne = whirlwindStage == WhirlwindStage.Air;
            bool wasLeaping = whirlwindStage == WhirlwindStage.Air || whirlwindStage == WhirlwindStage.Landing;
            whirlwindStage = WhirlwindStage.None;
            whirlwindPoseIndex = -1;
            pendingWhirlwindSpawns.Clear();
            if (wasAirborne) ReturnToGround();
            if (!wasLeaping) return;
            for (int index = whirlwinds.Count - 1; index >= 0; index--)
            {
                Whirlwind item = whirlwinds[index];
                if (item.Kind == CrayonWhirlwindKind.Zone && float.IsNaN(item.FadingAt)) item.FadingAt = now;
                else if (item.Kind == CrayonWhirlwindKind.Spinning) item.EndAtNextHide = true;
                else if (item.Kind == CrayonWhirlwindKind.Launched)
                {
                    item.FinishEffect(false);
                    whirlwinds.RemoveAt(index);
                }
            }
        }

        private void EndWhirlwindForRecovery()
        {
            if (whirlwindStage == WhirlwindStage.Air) ReturnToGround();
            whirlwindStage = WhirlwindStage.None;
            pendingWhirlwindSpawns.Clear();
            whirlwindPoseIndex = -1;
            boss?.OverrideEnteringRecoveryDuration(whirlwindGolden ? whirlwind.goldenRecovery : whirlwind.recovery);
        }

        private void ClearWhirlwinds()
        {
            foreach (Whirlwind item in whirlwinds)
            {
                if (item.Effect != null) CombatEffectArtwork.Release(item.Effect.gameObject);
                if (item.Tempest != null) CombatEffectArtwork.Release(item.Tempest.gameObject);
            }
            whirlwinds.Clear();
            LastWhirlwindPull = Vector2.zero;
            SyncTornadoSound();
        }

        private void ResetWhirlwindState(bool clearWhirlwinds)
        {
            CancelWhirlwind(lastTickTime);
            if (clearWhirlwinds) ClearWhirlwinds();
        }
    }
}
