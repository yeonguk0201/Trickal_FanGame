using System;
using System.Collections.Generic;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    // Boss-Pattern-3 (37번 §3, §5): the leap plunge. The hero vanishes (teleport leap, Telegraph), stays gone for
    // plungeAirTime and always comes down on the middle of the room (Active), then kneels with the sword in the ground
    // (Recovery). There is no warning circle: the landing spot is always the same and the hero's shadow waits there.
    // Landing bursts out and sends a shockwave ring with gaps that widen and turn as it spreads (§5.1).
    //
    // In the air the hero takes no damage, has no collision and deals no contact damage: its colliders are off, so
    // projectiles and swings pass through and no on-hit effect lands. Stuns still reach it (명치 꽂기 and 깜짝상자 pick
    // their targets from the room's enemy list, not by colliders). A stun cancels the plunge: the hero drops where it
    // is, without the hit or the shockwave, and takes damage again.
    public sealed partial class CrayonHeroBossPatternRuntime
    {
        [Header("Leap plunge")]
        // Teleport leap frames 0..3, on the ground and still vulnerable. Not scaled by the golden tempo.
        [SerializeField, Min(0.05f)] private float plungeTakeoff = 0.3f;
        // Gone from the teleport's end to the impact, in both phases.
        [SerializeField, Min(0.3f)] private float plungeAirTime = 3f;
        [SerializeField, Min(0.1f)] private float plungeRadius = 2.2f;
        [SerializeField, Min(0.1f)] private float goldenPlungeRadius = 2.6f;
        // A near-certain kill: a fixed 5 hearts on every floor, not a floor-scaled tier (사용자 결정, 2026-12-05).
        [SerializeField, Min(1)] private int plungeDamageHearts = 5;
        // Plunge frame 2 (kneeling, sword in the ground) holds this long before the recovery starts.
        [SerializeField, Min(0f)] private float plungeHold = 0.37f;
        [SerializeField, Min(0.01f)] private float plungeRecovery = 0.8f;
        [SerializeField, Min(0.01f)] private float goldenPlungeRecovery = 0.7f;
        [SerializeField, Min(0)] private int plungeSelectionWeight = 15;

        [Header("Plunge shockwave")]
        // A gap's world width where the ring starts; it widens by shockwaveGapGrowth per unit of radius.
        [SerializeField, Min(0.1f)] private float shockwaveGapWidth = 1.1f;
        [SerializeField, Min(0f)] private float shockwaveGapGrowth = 0.12f;
        // The ring and its gaps turn as it spreads, either way at random.
        [SerializeField, Min(0f)] private float shockwaveSpinDegrees = 40f;
        [SerializeField, Min(0f)] private float goldenShockwaveSpinDegrees = 55f;
        [SerializeField, Min(1)] private int shockwaveGaps = 4;
        [SerializeField, Min(1)] private int goldenShockwaveGaps = 4;
        // Gaps are random, with no regard to the player: the ring turns, so the player moves to meet a gap. A far
        // gap is bad luck.
        [SerializeField, Range(0f, 180f)] private float shockwaveGapSeparationDegrees = 60f;
        // The thickest part of a crescent behind its front edge; it hits over CrayonShockwaveGeometry.HitShare of it.
        [SerializeField, Min(0.05f)] private float shockwaveThickness = 0.9f;
        [SerializeField, Min(0.1f)] private float shockwaveSpeed = 4.5f;
        [SerializeField, Min(0.1f)] private float goldenShockwaveSpeed = 5.5f;
        [SerializeField] private EnemyDamageTier shockwaveDamageTier = EnemyDamageTier.Light;
        // Golden: a second ring with other gaps follows the first, turning the other way.
        // 2026-12-07 user (boss test room): 0.45 -> 0.9.
        [SerializeField, Min(0f)] private float goldenSecondShockwaveDelay = 0.9f;
        // The front edge stops here. A large room's corner is about 11.85 from its middle, so a player standing in a
        // corner is out of reach (사용자 결정, 2026-12-05).
        [SerializeField, Min(1f)] private float shockwaveRange = 11f;

        // The ring starts around the sword, not at a point.
        public const float ShockwaveStartRadius = 0.5f;
        // Arrival 0..1 and plunge 0..1 play over this lead before the impact (50 / 60 / 70 / 60 ms, the art preview).
        public static readonly float[] ArrivalFrameSeconds = { 0.05f, 0.06f, 0.07f, 0.06f };
        public static float ArrivalLead => ArrivalFrameSeconds[0] + ArrivalFrameSeconds[1] + ArrivalFrameSeconds[2] +
                                           ArrivalFrameSeconds[3];
        // Teleport frames 0..3 over the takeoff: 0 holds, then 1..3 at the art preview's 60 / 50 / 60 ms.
        private static readonly float[] TakeoffFrameEnds = { 0.13f, 0.19f, 0.24f };
        private const float ShockwaveSweepSlack = 0.1f;
        private const float StandingSearchStep = 0.3f;
        private const int StandingSearchRings = 20;
        private const int StandingSearchDirections = 16;

        private enum PlungeStage { None, Takeoff, Air, Landed }

        private sealed class Shockwave
        {
            public Vector2 Center;
            public float LaunchedAt, Speed, MaxRadius, PreviousRadius, Spin, PreviousRotation;
            public float[] Gaps;
            public bool HitApplied;
            public CrayonShockwaveRingEffect Effect;
        }

        private readonly List<Shockwave> shockwaves = new List<Shockwave>();
        private readonly List<Collider2D> airborneDisabledColliders = new List<Collider2D>();
        private PlungeStage plungeStage;
        private float plungeTakeoffStartedAt;
        private float plungeImpactAt;
        private float plungeLandedAt;
        private Vector2 plungeCenter;
        private bool plungeGolden;
        private bool plungeHitApplied;
        private CrayonPlungeImpactEffect plungeDescent;
        private float pendingShockwaveAt = float.NaN;
        private Vector2 pendingShockwaveCenter;
        private bool pendingShockwaveGolden;
        private float pendingShockwaveSpinSign = 1f;
        private int plungePoseIndex = -1;

        // Pose groups for BossMovementAnimator's plunge frames: teleport leap 0..3, arrival 4..5, plunge 6..8.
        public int PlungePoseIndex => plungePoseIndex;
        public bool IsPlungeAirborne => plungeStage == PlungeStage.Air;
        // Between the teleport's last frame and the arrival: nothing of the hero is drawn.
        public bool IsPlungeHidden => plungeStage == PlungeStage.Air && plungePoseIndex < 0;
        public bool PlungeHitApplied => plungeHitApplied;
        public Vector2 PlungeCenter => plungeCenter;
        public float PlungeImpactAt => plungeImpactAt;
        public float CurrentPlungeRadius => IsGolden ? goldenPlungeRadius : plungeRadius;
        public float PlungeAirTime => plungeAirTime;
        public float CurrentPlungeRecovery => IsGolden ? goldenPlungeRecovery : plungeRecovery;
        public float PlungeTakeoff => plungeTakeoff;
        public float PlungeHold => plungeHold;
        public int PlungeDamageHearts => plungeDamageHearts;
        public int PlungeDamageUnits => plungeDamageHearts * HealthUnits.UnitsPerHeart;
        public EnemyDamageTier ShockwaveDamageTier => shockwaveDamageTier;
        public float ShockwaveGapWidth => shockwaveGapWidth;
        public float ShockwaveGapGrowth => shockwaveGapGrowth;
        public float CurrentShockwaveSpinDegrees => IsGolden ? goldenShockwaveSpinDegrees : shockwaveSpinDegrees;
        public float ShockwaveThickness => shockwaveThickness;
        public int CurrentShockwaveGaps => IsGolden ? goldenShockwaveGaps : shockwaveGaps;
        public float CurrentShockwaveSpeed => IsGolden ? goldenShockwaveSpeed : shockwaveSpeed;
        public float ShockwaveGapSeparationDegrees => shockwaveGapSeparationDegrees;
        public float GoldenSecondShockwaveDelay => goldenSecondShockwaveDelay;
        // Boss test room: changes when the golden second ring follows the first.
        public void SetGoldenSecondShockwaveDelay(float delay) => goldenSecondShockwaveDelay = Mathf.Max(0f, delay);
        public float ShockwaveRange => shockwaveRange;
        public int PlungeSelectionWeight => plungeSelectionWeight;
        public int ActiveShockwaveCount => shockwaves.Count;
        public bool HasPendingShockwave => !float.IsNaN(pendingShockwaveAt);
        public int AirborneDisabledColliderCount => airborneDisabledColliders.Count;
        // The last ring launched, for the verifier.
        public IReadOnlyList<float> LastShockwaveGaps { get; private set; } = Array.Empty<float>();
        public float LastShockwaveRadius => shockwaves.Count > 0 ? shockwaves[shockwaves.Count - 1].PreviousRadius : 0f;
        // Radians the last ring has turned since it left, signed.
        public float LastShockwaveRotation =>
            shockwaves.Count > 0 ? shockwaves[shockwaves.Count - 1].PreviousRotation : 0f;
        public float LastShockwaveSpin => shockwaves.Count > 0 ? shockwaves[shockwaves.Count - 1].Spin : 0f;
        public int ShockwaveHitCount { get; private set; }

        public void ConfigurePlunge(float takeoff, float airTime, float radius, float goldenRadius,
            int damageHearts, float hold, float recovery, float goldenRecovery, int selectionWeight)
        {
            plungeTakeoff = Mathf.Max(0.05f, takeoff);
            plungeAirTime = Mathf.Max(0.3f, airTime);
            plungeRadius = Mathf.Max(0.1f, radius);
            goldenPlungeRadius = Mathf.Max(0.1f, goldenRadius);
            plungeDamageHearts = Mathf.Max(1, damageHearts);
            plungeHold = Mathf.Max(0f, hold);
            plungeRecovery = Mathf.Max(0.01f, recovery);
            goldenPlungeRecovery = Mathf.Max(0.01f, goldenRecovery);
            plungeSelectionWeight = Mathf.Max(0, selectionWeight);
        }

        public void ConfigureShockwave(float gapWidth, float gapGrowth, float spinDegrees, float goldenSpinDegrees,
            int gaps, int goldenGaps, float gapSeparationDegrees, float thickness, float speed, float goldenSpeed,
            EnemyDamageTier damageTier, float goldenSecondDelay, float range)
        {
            shockwaveGapWidth = Mathf.Max(0.1f, gapWidth);
            shockwaveGapGrowth = Mathf.Max(0f, gapGrowth);
            shockwaveSpinDegrees = Mathf.Max(0f, spinDegrees);
            goldenShockwaveSpinDegrees = Mathf.Max(0f, goldenSpinDegrees);
            shockwaveGaps = Mathf.Max(1, gaps);
            goldenShockwaveGaps = Mathf.Max(1, goldenGaps);
            shockwaveGapSeparationDegrees = Mathf.Clamp(gapSeparationDegrees, 0f, 180f);
            shockwaveThickness = Mathf.Max(0.05f, thickness);
            shockwaveSpeed = Mathf.Max(0.1f, speed);
            goldenShockwaveSpeed = Mathf.Max(0.1f, goldenSpeed);
            shockwaveDamageTier = damageTier;
            goldenSecondShockwaveDelay = Mathf.Max(0f, goldenSecondDelay);
            shockwaveRange = Mathf.Max(1f, range);
        }

        // Gap centres in radians, random but at least minSeparation from every other gap (spread evenly when random
        // tries keep failing).
        public static float[] ResolveShockwaveGaps(int count, float minSeparation, Func<float> random01)
        {
            count = Mathf.Max(1, count);
            var gaps = new float[count];
            gaps[0] = random01() * Mathf.PI * 2f;
            float separation = Mathf.Min(minSeparation, Mathf.PI * 2f / count);
            for (int index = 1; index < count; index++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 64 && !placed; attempt++)
                {
                    float candidate = random01() * Mathf.PI * 2f;
                    placed = true;
                    for (int other = 0; other < index && placed; other++)
                        placed = Mathf.Abs(Mathf.DeltaAngle(candidate * Mathf.Rad2Deg, gaps[other] * Mathf.Rad2Deg)) *
                            Mathf.Deg2Rad >= separation;
                    if (placed) gaps[index] = candidate;
                }
                if (!placed) gaps[index] = gaps[0] + Mathf.PI * 2f * index / count;
            }
            return gaps;
        }

        private void BeginPlungeTakeoff()
        {
            StopMovement();
            UpdateAimDirection();
            boss?.OverrideEnteringTelegraphDuration(plungeTakeoff);
            plungeStage = PlungeStage.Takeoff;
            plungeTakeoffStartedAt = lastTickTime;
            plungeHitApplied = false;
            plungePoseIndex = 0;
            // 2026-12-06 user: the plunge uses only its own two sounds, the leap whoosh and the landing.
            CombatSfx.Play(CombatSfxCue.BossCrayonLeap);
        }

        // Active starts: the hero is gone. It waits, invisible, over the middle of the room (moved to the nearest
        // spot it can stand on) until it comes down.
        private bool BeginPlungeAir(float now)
        {
            if (target == null) return false;
            RestorePlayerCollision(true);
            plungeGolden = IsGolden;
            Vector2 root = ResolvePlungeLandingRoot(PlungeLandingAim);
            EnemyFeet.GroundShape(gameObject, out Vector2 feet, out _);
            Vector2 feetOffset = feet - (Vector2)transform.position;
            body.position = root;
            transform.position = new Vector3(root.x, root.y, transform.position.z);
            queuedMoveFixedTime = float.NaN;
            plungeCenter = root + feetOffset;
            SetAirborneColliders(true);
            health.SetInvulnerable(true);
            plungeStage = PlungeStage.Air;
            plungePoseIndex = -1;
            plungeImpactAt = now + plungeAirTime;
            // The landing ends the Active state itself.
            boss?.SynchronizeActiveEndTime(float.PositiveInfinity);
            return true;
        }

        private void TickPlunge(float now)
        {
            switch (plungeStage)
            {
                case PlungeStage.Air:
                {
                    float untilImpact = plungeImpactAt - now;
                    plungePoseIndex = ResolveArrivalPose(untilImpact);
                    if (untilImpact <= 0f) LandPlunge(now);
                    else if (untilImpact <= CrayonPlungeInk.DescentLead)
                    {
                        EnsurePlungeDescent();
                        if (plungeDescent != null) plungeDescent.SetAge(-untilImpact);
                    }
                    break;
                }
                case PlungeStage.Landed:
                    plungePoseIndex = 8;
                    if (IsPlungeLandingDone(now)) boss?.SynchronizeActiveEndTime(now);
                    break;
                default:
                    boss?.SynchronizeActiveEndTime(now);
                    break;
            }
        }

        // The hero kneels until every ring (the golden second one included) has run out, so a player waiting it out
        // in a corner is not caught by the next pattern (사용자 결정, 2026-12-05). Then the recovery starts.
        public bool IsPlungeLandingDone(float now) =>
            plungeStage == PlungeStage.Landed && now >= plungeLandedAt + plungeHold && shockwaves.Count == 0 &&
            float.IsNaN(pendingShockwaveAt);

        // -1 while hidden; arrival 4..5 and plunge 6..7 over the last ArrivalLead seconds.
        public static int ResolveArrivalPose(float untilImpact)
        {
            if (untilImpact > ArrivalLead) return -1;
            float elapsed = ArrivalLead - Mathf.Max(0f, untilImpact);
            float end = 0f;
            for (int frame = 0; frame < ArrivalFrameSeconds.Length; frame++)
            {
                end += ArrivalFrameSeconds[frame];
                if (elapsed < end) return 4 + frame;
            }
            return 7;
        }

        public static int ResolveTakeoffPose(float elapsed)
        {
            for (int frame = 0; frame < TakeoffFrameEnds.Length; frame++)
                if (elapsed < TakeoffFrameEnds[frame]) return frame;
            return 3;
        }

        private void LandPlunge(float now)
        {
            plungeStage = PlungeStage.Landed;
            plungeLandedAt = now;
            plungePoseIndex = 8;
            ReturnToGround();
            CombatSfx.Play(CombatSfxCue.BossCrayonPlungeLand);
            float radius = plungeGolden ? goldenPlungeRadius : plungeRadius;
            if (IsDamageableTarget() && Vector2.Distance(TargetGroundPoint(), plungeCenter) <= radius)
            {
                ApplyTargetDamageUnits(PlungeDamageUnits, DamageSourceType.EnemyMelee);
                plungeHitApplied = true;
            }
            EnsurePlungeDescent();
            if (plungeDescent != null)
            {
                plungeDescent.CommitImpact();
                plungeDescent = null;
            }
            float spinSign = NextRandom(2) == 0 ? 1f : -1f;
            LaunchShockwave(plungeCenter, plungeGolden, spinSign, now);
            pendingShockwaveAt = plungeGolden ? now + goldenSecondShockwaveDelay : float.NaN;
            pendingShockwaveCenter = plungeCenter;
            pendingShockwaveGolden = plungeGolden;
            pendingShockwaveSpinSign = -spinSign;
        }

        private void EnsurePlungeDescent()
        {
            if (plungeDescent != null || !Application.isPlaying) return;
            float radius = plungeGolden ? goldenPlungeRadius : plungeRadius;
            plungeDescent = CrayonPlungeImpactEffect.BeginDescent(plungeCenter, radius, plungeGolden, visual,
                WarningOrderOffset + 1, ArrivalLead);
            boss?.RegisterOwnedObject(plungeDescent.gameObject);
        }

        // Back on the ground: hit again, colliding again, but not with a player it landed on until they part.
        private void ReturnToGround()
        {
            SetAirborneColliders(false);
            if (health != null) health.SetInvulnerable(false);
            SetPlayerCollisionIgnored();
        }

        // A stun or a cancelled pattern: the hero drops where it is, with no hit and no shockwave.
        private void CancelPlunge()
        {
            if (plungeDescent != null)
            {
                plungeDescent.gameObject.SetActive(false);
                Destroy(plungeDescent.gameObject);
                plungeDescent = null;
            }
            bool wasAirborne = plungeStage == PlungeStage.Air;
            plungeStage = PlungeStage.None;
            plungePoseIndex = -1;
            if (wasAirborne) ReturnToGround();
        }

        private void EndPlungeForRecovery()
        {
            if (plungeStage == PlungeStage.Air) CancelPlunge();
            plungeStage = PlungeStage.None;
            // Stays kneeling with the sword in the ground through the recovery (BossMovementAnimator).
            plungePoseIndex = 8;
            boss?.OverrideEnteringRecoveryDuration(plungeGolden ? goldenPlungeRecovery : plungeRecovery);
        }

        private void SetAirborneColliders(bool airborne)
        {
            if (airborne)
            {
                if (airborneDisabledColliders.Count > 0) return;
                foreach (Collider2D own in GetComponentsInChildren<Collider2D>())
                {
                    if (!own.enabled) continue;
                    own.enabled = false;
                    airborneDisabledColliders.Add(own);
                }
                return;
            }
            foreach (Collider2D own in airborneDisabledColliders)
                if (own != null) own.enabled = true;
            airborneDisabledColliders.Clear();
        }

        private Vector2 TargetGroundPoint()
        {
            if (target == null) return transform.position;
            PlayerMovement player = target.GetComponentInParent<PlayerMovement>();
            return player != null ? player.FeetPosition : (Vector2)target.position;
        }

        // The middle of the room's floor.
        public Vector2 PlungeLandingAim => arenaBounds.center;

        // Where the root goes so the feet land on `aim`, kept inside the room and off walls, obstacles and pits.
        private Vector2 ResolvePlungeLandingRoot(Vector2 aim)
        {
            EnemyFeet.GroundShape(gameObject, out Vector2 feet, out Vector2 half);
            Vector2 offset = feet - (Vector2)transform.position;
            Rect area = EnemyFeet.StandingRootArea(gameObject, standingBounds);
            Vector2 wanted = aim - offset;
            Vector2 Clamp(Vector2 point) => new Vector2(Mathf.Clamp(point.x, area.xMin, area.xMax),
                Mathf.Clamp(point.y, area.yMin, area.yMax));
            Vector2 start = Clamp(wanted);
            if (IsStandable(start + offset, half)) return start;
            for (int ring = 1; ring <= StandingSearchRings; ring++)
            {
                float distance = ring * StandingSearchStep;
                Vector2 best = start;
                float bestScore = float.PositiveInfinity;
                for (int direction = 0; direction < StandingSearchDirections; direction++)
                {
                    float angle = direction * Mathf.PI * 2f / StandingSearchDirections;
                    Vector2 candidate = Clamp(start + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance);
                    if (!IsStandable(candidate + offset, half)) continue;
                    float score = (candidate - wanted).sqrMagnitude;
                    if (score < bestScore) { bestScore = score; best = candidate; }
                }
                if (!float.IsPositiveInfinity(bestScore)) return best;
            }
            return start;
        }

        private static readonly List<Collider2D> StandingHits = new List<Collider2D>();

        private static bool IsStandable(Vector2 feetCenter, Vector2 half)
        {
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(EnemyFeet.TerrainMask);
            Vector2 size = new Vector2(Mathf.Max(0.05f, half.x * 2f), Mathf.Max(0.05f, half.y * 2f));
            return Physics2D.OverlapCapsule(feetCenter, size, CapsuleDirection2D.Horizontal, 0f, filter,
                StandingHits) == 0;
        }

        private void LaunchShockwave(Vector2 center, bool golden, float spinSign, float now)
        {
            float speed = golden ? goldenShockwaveSpeed : shockwaveSpeed;
            float spin = spinSign * (golden ? goldenShockwaveSpinDegrees : shockwaveSpinDegrees) * Mathf.Deg2Rad;
            float[] gaps = ResolveShockwaveGaps(golden ? goldenShockwaveGaps : shockwaveGaps,
                shockwaveGapSeparationDegrees * Mathf.Deg2Rad, () => NextRandom(10000) / 10000f);
            LastShockwaveGaps = gaps;
            var wave = new Shockwave
            {
                Center = center,
                LaunchedAt = now,
                Speed = speed,
                // A small room ends the ring at its far corner instead.
                MaxRadius = Mathf.Min(shockwaveRange, FarthestArenaCorner(center) + shockwaveThickness),
                PreviousRadius = ShockwaveStartRadius,
                Spin = spin,
                Gaps = gaps,
            };
            wave.Effect = CrayonShockwaveRingEffect.Show(center, shockwaveThickness, gaps, speed, spin, golden,
                visual, WarningOrderOffset + 1);
            if (wave.Effect != null)
            {
                boss?.RegisterOwnedObject(wave.Effect.gameObject);
                wave.Effect.SetState(ShockwaveStartRadius, 0f, GapWidthAt(ShockwaveStartRadius), 1f, 0f);
            }
            shockwaves.Add(wave);
        }

        private float FarthestArenaCorner(Vector2 center)
        {
            float farthest = 0f;
            foreach (Vector2 corner in new[]
                     {
                         arenaBounds.min, arenaBounds.max, new Vector2(arenaBounds.xMin, arenaBounds.yMax),
                         new Vector2(arenaBounds.xMax, arenaBounds.yMin),
                     })
                farthest = Mathf.Max(farthest, Vector2.Distance(center, corner));
            return Mathf.Max(farthest, 4f);
        }

        // BossController skips TickPattern while the hero is stunned or knocked back; rings and whirlwinds already
        // out keep going.
        private void Update()
        {
            if (!Application.isPlaying || boss == null || !boss.IsActionSuppressed) return;
            if (shockwaves.Count > 0 || !float.IsNaN(pendingShockwaveAt)) TickShockwaves(Time.time);
            if (whirlwinds.Count > 0) TickWhirlwinds(Time.time);
        }

        // Runs in every state, so rings keep spreading through the recovery and the next pattern.
        private void TickShockwaves(float now)
        {
            if (!float.IsNaN(pendingShockwaveAt) && now >= pendingShockwaveAt)
            {
                pendingShockwaveAt = float.NaN;
                LaunchShockwave(pendingShockwaveCenter, pendingShockwaveGolden, pendingShockwaveSpinSign, now);
            }
            for (int index = shockwaves.Count - 1; index >= 0; index--)
            {
                Shockwave wave = shockwaves[index];
                float elapsed = Mathf.Max(0f, now - wave.LaunchedAt);
                float radius = Mathf.Min(wave.MaxRadius, ShockwaveStartRadius + elapsed * wave.Speed);
                float rotation = wave.Spin * elapsed;
                if (!wave.HitApplied && IsTargetInShockwaveSweep(wave, radius, rotation))
                {
                    ApplyTargetDamage(shockwaveDamageTier, DamageSourceType.EnemyMelee);
                    wave.HitApplied = true;
                    ShockwaveHitCount++;
                }
                wave.PreviousRadius = radius;
                wave.PreviousRotation = rotation;
                // Fades over the last fifth of its way out.
                float opacity = Mathf.Clamp01((wave.MaxRadius - radius) / Mathf.Max(0.01f, wave.MaxRadius * 0.2f));
                if (wave.Effect != null) wave.Effect.SetState(radius, rotation, GapWidthAt(radius), opacity, elapsed);
                if (radius < wave.MaxRadius) continue;
                if (wave.Effect != null) wave.Effect.Finish();
                shockwaves.RemoveAt(index);
            }
        }

        // The band the ring swept since the last tick, outside its gaps. A flying or invulnerable player is not hit
        // (the invulnerable one by Health itself).
        private bool IsTargetInShockwaveSweep(Shockwave wave, float radius, float rotation)
        {
            if (!IsDamageableTarget()) return false;
            PlayerFlight flight = target.GetComponentInParent<PlayerFlight>();
            if (flight != null && flight.IsFlying) return false;
            return IsInsideShockwaveBand(TargetGroundPoint(), wave.Center, wave.PreviousRadius, radius,
                shockwaveThickness, wave.Gaps, rotation, GapWidthAt(radius));
        }

        // The gap width at this radius, the same for the hit and the drawing.
        public float GapWidthAt(float radius) => CrayonShockwaveGeometry.GapWidthAt(radius, shockwaveGapWidth,
            shockwaveGapGrowth, ShockwaveStartRadius);

        // `gaps` are the launch angles; the ring has turned by `rotation` since. `radius` is the front edge; the hit
        // reaches back over the crescent's body there, so it thins to nothing at each gap like the drawing.
        public static bool IsInsideShockwaveBand(Vector2 point, Vector2 center, float previousRadius, float radius,
            float maxThickness, IReadOnlyList<float> gaps, float rotation, float gapWidth)
        {
            Vector2 offset = point - center;
            float distance = offset.magnitude;
            if (distance > radius + 0.05f) return false;
            float body = CrayonShockwaveGeometry.ThicknessAt(Mathf.Atan2(offset.y, offset.x) - rotation, radius, gaps,
                gapWidth, maxThickness) * CrayonShockwaveGeometry.HitShare;
            return body > 0f && distance >= previousRadius - body - ShockwaveSweepSlack;
        }

        private void ClearShockwaves()
        {
            foreach (Shockwave wave in shockwaves)
                if (wave.Effect != null) CombatEffectArtwork.Release(wave.Effect.gameObject);
            shockwaves.Clear();
            pendingShockwaveAt = float.NaN;
        }

        private void ResetPlungeState(bool clearShockwaves)
        {
            CancelPlunge();
            plungePoseIndex = -1;
            if (clearShockwaves) ClearShockwaves();
        }
    }
}
