using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-3 (37번 §3, §5): the crayon hero's leap plunge and its gapped shockwave.
    public static class BossPattern3Verification
    {
        private const BossPatternExecution Plunge = BossPatternExecution.CrayonHeroLeapPlunge;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const float Takeoff = BossPattern3Setup.Takeoff;
        private const float AirTime = BossPattern3Setup.AirTime;

        [MenuItem("Trickal Fan Game/Beta/Verify Boss-Pattern-3 Crayon Leap Plunge")]
        public static void Verify()
        {
            ValidateAssets();
            ValidateRules();
            ValidateTakeoffAndAir();
            ValidatePlungeHit();
            ValidateShockwaveGapsAndHits();
            ValidateGolden();
            ValidateStunCancels();
            ValidateLandingAvoidsWalls();
            ValidateForcedPattern();
            Debug.Log("Boss-Pattern-3 verification passed: teleport takeoff, 3s gone with no warning, landing on the " +
                      "room's middle, untouchable and collider-free in the air, plunge hit inside the circle, a turning " +
                      "crescent shockwave with random gaps that widen as it spreads, golden second ring " +
                      "turning the other way, procedural effects, plunge frames shown at the walk size, stun drop, landing " +
                      "off walls, test-room start.");
        }

        public static void SetupAndVerifyBatch()
        {
            BossPattern3Setup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath);
            BossPattern3Setup.Setup();
            Require(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath),
                "Setup changed the prefab GUID.");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            Require(prefab.GetComponent<BossController>().Patterns.Count(item => item.PatternId == BossPattern3Setup.PatternId) == 1,
                "Running setup twice must not add the plunge twice.");
            Verify();
        }

        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            BossPattern1Verification.Verify();
            BossMovementAnimationVerification.Verify();
            Week27Hitbox2Verification.Verify();
            // Boss-4 runs Boss-3 (and Boss-2) first; running them twice in one process counts leftover shots.
            Week15Boss4Verification.Verify();
            CrayonHeroAttackAnimationVerification.Verify();
            Week26Jjangsem2Verification.Verify();
            // The shadow keeps its footprint while the hero's colliders are off in the air.
            GroundShadowVerification.Verify();
            BossIntro0Verification.VerifyBossEntryBatch();
            Debug.Log("Boss-Pattern-3 regression batch passed.");
        }

        private static void ValidateAssets()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            BossPatternDefinition pattern = prefab.GetComponent<BossController>().Patterns
                .SingleOrDefault(item => item.PatternId == BossPattern3Setup.PatternId);
            Require(pattern != null && pattern.Execution == Plunge, "The prefab must have the leap plunge pattern.");
            Require(Mathf.Approximately(pattern.TelegraphDuration, Takeoff) &&
                    Mathf.Approximately(pattern.RecoveryDuration, BossPattern3Setup.Recovery) &&
                    Mathf.Approximately(pattern.ReuseCooldown, 0f), "Leap plunge pattern timing drifted.");
            var runtime = prefab.GetComponent<CrayonHeroBossPatternRuntime>();
            Require(runtime.PlungeSelectionWeight == BossPattern3Setup.SelectionWeight, "Plunge weight must be 15.");
            Require(runtime.PlungeDamageHearts == 5 && runtime.PlungeDamageUnits == 10 &&
                    runtime.ShockwaveDamageTier == EnemyDamageTier.Light, "Plunge a fixed 5 hearts, shockwave Light.");
            Require(Mathf.Approximately(runtime.PlungeAirTime, AirTime), "The hero must be gone for 3s.");
            Require(Mathf.Approximately(runtime.ShockwaveGapWidth, 1.1f) &&
                    Mathf.Approximately(runtime.ShockwaveGapGrowth, 0.12f) &&
                    Mathf.Approximately(runtime.ShockwaveThickness, 0.9f) &&
                    Mathf.Approximately(runtime.ShockwaveGapSeparationDegrees, 60f) &&
                    Mathf.Approximately(runtime.GoldenSecondShockwaveDelay, 0.9f), "Shockwave values drifted.");

            var animator = prefab.GetComponent<BossMovementAnimator>();
            Require(animator.NormalPlungeFrameCount == BossMovementAnimator.PlungeFrameCount &&
                    animator.GoldenPlungeFrameCount == BossMovementAnimator.PlungeFrameCount,
                "The plunge needs 9 normal and 9 golden frames.");
            for (int index = 0; index < BossMovementAnimator.PlungeFrameCount; index++)
            {
                Sprite normal = animator.GetPlungeFrame(index, false), golden = animator.GetPlungeFrame(index, true);
                Require(normal != null && normal.name == BossPattern3Setup.NormalPlungeFrames[index] &&
                        golden != null && golden.name == BossPattern3Setup.GoldenPlungeFrames[index],
                    $"Plunge frame {index} is bound to the wrong artwork.");
                Require(Mathf.Approximately(normal.pixelsPerUnit, 400f) && Mathf.Approximately(golden.pixelsPerUnit, 400f),
                    $"Plunge frame {index} must share the other crayon frames' 400 PPU.");
            }
            // The plunge drawings are larger than the walk drawings on the same canvas; they are shown smaller.
            Require(BossMovementAnimator.PlungeFrameScales.Length == BossMovementAnimator.PlungeFrameCount &&
                    BossMovementAnimator.GoldenPlungeFrameScales.Length == BossMovementAnimator.PlungeFrameCount &&
                    BossMovementAnimator.PlungeFrameScales.Concat(BossMovementAnimator.GoldenPlungeFrameScales)
                        .All(scale => scale > 0.7f && scale < 1f) &&
                    BossMovementAnimator.PlungeFrameScales[8] < 0.85f,
                "Every plunge frame needs a display scale that brings it down to the walk size.");

            Require(Resources.Load<Texture2D>("CombatEffects/crayon-shockwave-ring-blue") == null,
                "The plunge effects are procedural; the old ring texture must be gone.");
        }

        private static void ValidateRules()
        {
            // A gap is 1.1 wide where the ring starts and widens by 0.12 per unit of radius; the drawing and the hit
            // use the same chord.
            float previousWidth = 0f;
            foreach (float radius in new[] { 2f, 3.5f, 8f, 15f })
            {
                float width = CrayonShockwaveGeometry.GapWidthAt(radius, 1.1f, 0.12f,
                    CrayonHeroBossPatternRuntime.ShockwaveStartRadius);
                Require(Mathf.Abs(width - (1.1f + 0.12f * (radius - 0.5f))) < 0.001f && width > previousWidth,
                    $"The gap must widen steadily, wrong at radius {radius}.");
                previousWidth = width;
                float half = CrayonShockwaveGeometry.GapHalfAngle(radius, width, 3);
                Require(Mathf.Abs(2f * radius * Mathf.Sin(half) - width) < 0.001f,
                    $"The gap must be {width} wide at radius {radius}.");
            }
            Require(CrayonShockwaveGeometry.GapHalfAngle(0.3f, 1.1f, 3) <= Mathf.PI / 3f * 0.45f + 0.0001f,
                "Near the centre a gap must be capped so gaps never merge.");

            var random = new System.Random(11);
            for (int trial = 0; trial < 400; trial++)
            {
                int count = trial % 2 == 0 ? 3 : 2;
                float[] gaps = CrayonHeroBossPatternRuntime.ResolveShockwaveGaps(count, 60f * Mathf.Deg2Rad,
                    () => (float)random.NextDouble());
                Require(gaps.Length == count, "Wrong gap count.");
                for (int a = 0; a < count; a++)
                    for (int b = a + 1; b < count; b++)
                        Require(Mathf.Abs(Mathf.DeltaAngle(gaps[a] * Mathf.Rad2Deg, gaps[b] * Mathf.Rad2Deg)) >= 59.99f,
                            "Gaps must be at least 60 degrees apart.");
            }

            // Crescents: thickest midway between two gaps, a point at each gap, nothing inside a gap.
            float[] two = { 0f, Mathf.PI };
            float middle = CrayonShockwaveGeometry.ThicknessAt(Mathf.PI * 0.5f, 4f, two, 1.1f, 0.9f);
            float nearTip = CrayonShockwaveGeometry.ThicknessAt(0.2f, 4f, two, 1.1f, 0.9f);
            Require(Mathf.Abs(middle - 0.9f) < 0.001f && nearTip > 0f && nearTip < middle * 0.8f &&
                    CrayonShockwaveGeometry.ThicknessAt(0.05f, 4f, two, 1.1f, 0.9f) == 0f,
                "A crescent must be thickest in its middle and taper to a point at each gap.");

            float[] one = { 0f };
            // Front edge at 4.1, last tick 3.8; the body reaches 0.9 * 0.75 behind the front opposite the gap.
            Require(!CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(4f, 0f), Vector2.zero, 3.8f, 4.1f,
                        0.9f, one, 0f, 1.1f),
                "A player in the middle of a gap must not be hit.");
            Require(CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(-4f, 0f), Vector2.zero, 3.8f, 4.1f,
                        0.9f, one, 0f, 1.1f),
                "A player opposite the gap in the swept band must be hit.");
            Require(!CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(-4.5f, 0f), Vector2.zero, 3.8f,
                        4.1f, 0.9f, one, 0f, 1.1f),
                "The ring must not reach ahead of its front edge.");
            Require(!CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(-2.5f, 0f), Vector2.zero, 3.8f,
                        4.1f, 0.9f, one, 0f, 1.1f),
                "A ring that already passed must not hit again.");
            Require(!CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(0f, 4f), Vector2.zero, 3.8f, 4.1f,
                        0.9f, one, Mathf.PI * 0.5f, 1.1f) &&
                    CrayonHeroBossPatternRuntime.IsInsideShockwaveBand(new Vector2(4f, 0f), Vector2.zero, 3.8f, 4.1f,
                        0.9f, one, Mathf.PI * 0.5f, 1.1f),
                "The gaps must turn with the ring.");

            Require(CrayonHeroBossPatternRuntime.ResolveTakeoffPose(0f) == 0 &&
                    CrayonHeroBossPatternRuntime.ResolveTakeoffPose(0.15f) == 1 &&
                    CrayonHeroBossPatternRuntime.ResolveTakeoffPose(0.2f) == 2 &&
                    CrayonHeroBossPatternRuntime.ResolveTakeoffPose(0.29f) == 3, "Teleport frames out of order.");
            float lead = CrayonHeroBossPatternRuntime.ArrivalLead;
            Require(CrayonHeroBossPatternRuntime.ResolveArrivalPose(lead + 0.01f) == -1 &&
                    CrayonHeroBossPatternRuntime.ResolveArrivalPose(lead - 0.01f) == 4 &&
                    CrayonHeroBossPatternRuntime.ResolveArrivalPose(0.001f) == 7, "Arrival frames out of order.");
        }

        private static void ValidateTakeoffAndAir()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health bossHealth = root.GetComponent<Health>();
                target.transform.position = new Vector2(5f, 1f);
                CombatSfx.ResetRequestCounts();
                StartAir(runtime, target);
                Require(runtime.IsPlungeAirborne && runtime.IsPlungeHidden, "Active must start in the air, hidden.");
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonLeap) == 1 &&
                        CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonPlungeLand) == 0,
                    "The takeoff must play the leap whoosh once, and no landing yet.");
                Require(bossHealth.IsInvulnerable, "The hero must take no damage in the air.");
                Require(root.GetComponentsInChildren<Collider2D>().All(own => !own.enabled) &&
                        runtime.AirborneDisabledColliderCount > 0,
                    "Every collider must be off in the air, so projectiles and swings pass through.");
                Require(Vector2.Distance(runtime.PlungeCenter, runtime.PlungeLandingAim) < 0.01f &&
                        Vector2.Distance(runtime.PlungeCenter, new Vector2(5f, 1f)) > 1f,
                    $"The hero must come down on the room's middle, not the player, was at {runtime.PlungeCenter}.");
                EnemyFeet.GroundShape(root, out Vector2 feet, out _);
                Require(Vector2.Distance(feet, runtime.PlungeCenter) < 0.01f,
                    "The hero must wait above the middle, feet on it.");
                Vector2 placed = runtime.PlungeCenter;
                target.transform.position = new Vector2(-3f, -2f);
                float impact = runtime.PlungeImpactAt;
                Require(Mathf.Abs(impact - (Takeoff + AirTime)) < 0.001f, "The hero must be gone for 3s.");
                runtime.TickPattern(BossActionState.Active, Plunge, impact - 1.5f);
                Require(runtime.PlungeCenter == placed && runtime.IsPlungeHidden,
                    "The landing spot must not follow the player; the hero stays hidden until its arrival.");
                runtime.TickPattern(BossActionState.Active, Plunge, impact - 0.2f);
                Require(runtime.PlungePoseIndex is 4 or 5 && !runtime.IsPlungeHidden && bossHealth.IsInvulnerable,
                    "The arrival must show before the impact, still untouchable.");
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.001f);
                Require(!runtime.IsPlungeAirborne && runtime.PlungePoseIndex == 8, "Impact must land on plunge frame 2.");
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonPlungeLand) == 1,
                    "The impact must play the plunge landing sound once.");
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossSwordSwing) == 0 &&
                        CombatSfx.GetRequestCount(CombatSfxCue.BossSwordSlam) == 0 &&
                        CombatSfx.GetRequestCount(CombatSfxCue.BossSwordSlamClash) == 0,
                    "The plunge must play only its own leap and landing sounds.");
                Require(!bossHealth.IsInvulnerable && root.GetComponentsInChildren<Collider2D>().Any(own => own.enabled) &&
                        runtime.AirborneDisabledColliderCount == 0, "Landing must restore damage and colliders.");
                Require(runtime.ActiveShockwaveCount == 1 && !runtime.HasPendingShockwave,
                    "Landing must send one ring in phase one.");
                Require(runtime.LastShockwaveGaps.Count == 4, "Phase one rings have 4 gaps.");
                // A large room's movement corner (10.5, 5.5) from its middle must stay out of the ring's reach.
                Require(Mathf.Approximately(runtime.ShockwaveRange, 11f) &&
                        runtime.ShockwaveRange + 0.05f < new Vector2(10.5f, 5.5f).magnitude,
                    "The ring must stop short of a large room's corner.");
                float held = impact + runtime.PlungeHold + 0.05f;
                runtime.TickPattern(BossActionState.Active, Plunge, held);
                Require(runtime.ActiveShockwaveCount == 1 && !runtime.IsPlungeLandingDone(held) &&
                        runtime.PlungePoseIndex == 8, "The hero must keep kneeling while its ring is still out.");
                float time = held;
                while (runtime.ActiveShockwaveCount > 0 && time < impact + 6f)
                {
                    time += 0.02f;
                    runtime.TickPattern(BossActionState.Active, Plunge, time);
                }
                Require(runtime.ActiveShockwaveCount == 0 && runtime.IsPlungeLandingDone(time),
                    "The recovery must start once every ring has run out.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidatePlungeHit()
        {
            foreach ((Vector2 fromCenter, bool hit) in new[] { (Vector2.zero, true), (new Vector2(2.1f, 0f), true),
                         (new Vector2(2.4f, 0f), false) })
            {
                GameObject root = Create(out var runtime, out GameObject target);
                try
                {
                    Health health = target.GetComponent<Health>();
                    float full = health.CurrentHealth;
                    target.transform.position = new Vector2(5f, 1f);
                    StartAir(runtime, target);
                    target.transform.position = runtime.PlungeCenter + fromCenter;
                    runtime.TickPattern(BossActionState.Active, Plunge, runtime.PlungeImpactAt + 0.001f);
                    Require(runtime.PlungeHitApplied == hit && (health.CurrentHealth < full) == hit,
                        $"A player {fromCenter} from the middle must {(hit ? "" : "not ")}be hit by the 2.2 circle.");
                    Require(!hit || Mathf.Approximately(full - health.CurrentHealth, 10f),
                        $"The plunge must take exactly 5 hearts, took {full - health.CurrentHealth} units.");
                }
                finally { Destroy(root, target); }
            }
        }

        // The player waits outside the circle (so the plunge misses) and the ring runs over them.
        private static void ValidateShockwaveGapsAndHits()
        {
            RunRing(inGap: true, out bool hitInGap, out int launched);
            Require(!hitInGap && launched == 1, "A player standing in a gap must not be hit by the ring.");
            RunRing(inGap: false, out bool hitOutside, out _);
            Require(hitOutside, "A player off the gaps must be hit by the ring.");
        }

        private static void RunRing(bool inGap, out bool hit, out int launched)
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                float full = health.CurrentHealth;
                target.transform.position = new Vector2(5f, 1f);
                StartAir(runtime, target);
                Vector2 center = runtime.PlungeCenter;
                target.transform.position = center + new Vector2(3.4f, 0f);
                float impact = runtime.PlungeImpactAt;
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.001f);
                Require(!runtime.PlungeHitApplied, "The ring test player must be outside the plunge circle.");
                launched = runtime.ActiveShockwaveCount;
                IReadOnlyList<float> gaps = runtime.LastShockwaveGaps;
                float spin = runtime.LastShockwaveSpin;
                float speed = runtime.CurrentShockwaveSpeed;
                Require(Mathf.Abs(Mathf.Abs(spin) - 40f * Mathf.Deg2Rad) < 0.0001f, "The ring must turn 40 degrees/s.");
                float start = CrayonHeroBossPatternRuntime.ShockwaveStartRadius;
                const float distance = 4.5f;
                float arrival = (distance - start) / speed;
                float angle = (inGap ? gaps[0] : FarFromGaps(gaps)) + spin * arrival;
                target.transform.position = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                // In frame-sized steps until the ring is well past the player.
                for (float time = impact + 0.02f; time < impact + 1.6f; time += 0.02f)
                    runtime.TickPattern(BossActionState.Recovery, Plunge, time);
                Require(runtime.ActiveShockwaveCount == 0 ||
                        Mathf.Abs(runtime.LastShockwaveRotation - spin * (1.58f - 0.001f)) < 0.05f,
                    "The ring must keep turning as it spreads.");
                hit = health.CurrentHealth < full;
            }
            finally { Destroy(root, target); }
        }

        private static float FarFromGaps(IReadOnlyList<float> gaps)
        {
            float best = 0f, bestDistance = -1f;
            for (int step = 0; step < 360; step += 5)
            {
                float nearest = gaps.Min(gap => Mathf.Abs(Mathf.DeltaAngle(step, gap * Mathf.Rad2Deg)));
                if (nearest > bestDistance) { bestDistance = nearest; best = step * Mathf.Deg2Rad; }
            }
            return best;
        }

        private static void ValidateGolden()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Set(root.GetComponent<BossController>(), "currentPhase", 2);
                target.transform.position = new Vector2(5f, 1f);
                StartAir(runtime, target);
                float impact = runtime.PlungeImpactAt;
                Require(Mathf.Abs(impact - (Takeoff + AirTime)) < 0.001f, "The golden hero is gone for 3s too.");
                Require(Mathf.Approximately(runtime.CurrentPlungeRadius, 2.6f), "The golden circle must be 2.6.");
                target.transform.position = runtime.PlungeCenter + new Vector2(3.5f, 0f);
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.001f);
                float[] first = runtime.LastShockwaveGaps.ToArray();
                float firstSpin = runtime.LastShockwaveSpin;
                Require(Mathf.Abs(Mathf.Abs(firstSpin) - 55f * Mathf.Deg2Rad) < 0.0001f,
                    "The golden ring must turn 55 degrees/s.");
                Require(first.Length == 4 && runtime.HasPendingShockwave, "Golden: 4 gaps and a second ring pending.");
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.3f);
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.85f);
                Require(runtime.ActiveShockwaveCount == 1, "The second ring must wait 0.9s.");
                runtime.TickPattern(BossActionState.Active, Plunge, impact + 0.91f);
                Require(runtime.ActiveShockwaveCount == 2 && !runtime.HasPendingShockwave,
                    "The second golden ring must follow 0.9s after the first.");
                Require(runtime.LastShockwaveGaps.Count == 4 && !runtime.LastShockwaveGaps.SequenceEqual(first),
                    "The second ring must have 4 other gaps.");
                Require(Mathf.Approximately(runtime.LastShockwaveSpin, -firstSpin),
                    "The second golden ring must turn the other way.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateStunCancels()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                float full = health.CurrentHealth;
                Health bossHealth = root.GetComponent<Health>();
                target.transform.position = new Vector2(5f, 1f);
                StartAir(runtime, target);
                float impact = runtime.PlungeImpactAt;
                runtime.TickPattern(BossActionState.Active, Plunge, impact - 0.4f);
                // BossController.OnStunned moves to Idle; that is what the runtime sees.
                runtime.OnPatternStateChanged(BossActionState.Idle, BossPatternExecution.SignalOnly, float.PositiveInfinity);
                Require(!runtime.IsPlungeAirborne && !bossHealth.IsInvulnerable &&
                        root.GetComponentsInChildren<Collider2D>().Any(own => own.enabled),
                    "A stun in the air must drop the hero, hittable and colliding again.");
                for (float time = impact - 0.38f; time < impact + 0.6f; time += 0.05f)
                    runtime.TickPattern(BossActionState.Idle, BossPatternExecution.SignalOnly, time);
                Require(Mathf.Approximately(health.CurrentHealth, full) && runtime.ActiveShockwaveCount == 0 &&
                        !runtime.HasPendingShockwave, "A cancelled plunge must neither hit nor send a ring.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateLandingAvoidsWalls()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            var wall = new GameObject("Boss-Pattern-3 wall") { layer = LayerMask.NameToLayer("Environment") };
            try
            {
                wall.AddComponent<BoxCollider2D>().size = new Vector2(2f, 2f);
                // Over the room's middle: the hero starts there in this test and its fallback room is centred on it.
                wall.transform.position = Vector2.zero;
                Physics2D.SyncTransforms();
                target.transform.position = new Vector2(5f, 1f);
                StartAir(runtime, target);
                Require(runtime.PlungeLandingAim.sqrMagnitude < 0.01f, "The test room's middle must be the origin.");
                EnemyFeet.GroundShape(root, out Vector2 feet, out Vector2 half);
                Physics2D.SyncTransforms();
                var filter = new ContactFilter2D { useTriggers = false };
                filter.SetLayerMask(EnemyFeet.TerrainMask);
                var hits = new List<Collider2D>();
                int overlaps = Physics2D.OverlapCapsule(feet, half * 2f, CapsuleDirection2D.Horizontal, 0f, filter, hits);
                Require(overlaps == 0, "Landing must move off a wall standing on the room's middle.");
                Require(Vector2.Distance(runtime.PlungeCenter, runtime.PlungeLandingAim) < 3f,
                    "Landing must move only to the nearest spot it can stand on.");
            }
            finally { UnityEngine.Object.DestroyImmediate(wall); Destroy(root, target); }
        }

        private static void ValidateForcedPattern()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                BossController boss = root.GetComponent<BossController>();
                boss.BeginCombat(target.transform, 7, 0f);
                Require(boss.ForcePattern(BossPattern3Setup.PatternId, 1f) && boss.State == BossActionState.Telegraph &&
                        boss.CurrentPatternId == BossPattern3Setup.PatternId,
                    "The boss test room must be able to start the leap plunge at once.");
                Require(Mathf.Abs(boss.StateEndsAt - (1f + Takeoff)) < 0.001f, "The takeoff must last 0.3s.");
                Require(!boss.ForcePattern("no-such-pattern", 1f), "An unknown pattern must not start.");
            }
            finally { Destroy(root, target); }
        }

        // Telegraph from 0 to the takeoff's end, then Active with the leap into the air.
        private static void StartAir(CrayonHeroBossPatternRuntime runtime, GameObject target)
        {
            runtime.BeginCombat(target.transform, 7, 0f);
            runtime.OnPatternStateChanged(BossActionState.Telegraph, Plunge, Takeoff);
            runtime.TickPattern(BossActionState.Telegraph, Plunge, 0.1f);
            Require(runtime.PlungePoseIndex == 0, "The takeoff must start on teleport frame 0.");
            runtime.TickPattern(BossActionState.Telegraph, Plunge, Takeoff);
            Require(runtime.PlungePoseIndex == 3, "The takeoff must end on teleport frame 3.");
            runtime.OnPatternStateChanged(BossActionState.Active, Plunge, Takeoff + 0.1f);
            Require(runtime.TryExecute(Plunge), "The plunge must start.");
        }

        private static GameObject Create(out CrayonHeroBossPatternRuntime runtime, out GameObject target)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;
            runtime = root.GetComponent<CrayonHeroBossPatternRuntime>();
            Call(root.GetComponent<Health>(), "Awake");
            Call(root.GetComponent<BossController>(), "Awake");
            Call(runtime, "Awake");
            target = new GameObject("Boss-Pattern-3 target");
            target.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            Health health = target.AddComponent<Health>();
            Set(health, "maxHealth", 100f);
            target.AddComponent<PlayerMovement>();
            Call(health, "Awake");
            return root;
        }

        private static void Destroy(GameObject root, GameObject target)
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(target);
        }

        private static void Call(object instance, string method, params object[] arguments) =>
            instance.GetType().GetMethod(method, Private).Invoke(instance, arguments);

        private static void Set(object instance, string field, object value) =>
            instance.GetType().GetField(field, Private).SetValue(instance, value);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Boss-Pattern-3: " + message);
        }
    }
}
