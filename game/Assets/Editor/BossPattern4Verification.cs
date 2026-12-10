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
    // Boss-Pattern-4 (37번 §3, §4): the crayon hero's leap whirlwind and its three whirlwinds.
    public static class BossPattern4Verification
    {
        private const BossPatternExecution Whirl = BossPatternExecution.CrayonHeroLeapWhirlwind;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const float Step = 0.02f;
        private static readonly CrayonWhirlwindSettings Values = BossPattern4Setup.CreateSettings();

        [MenuItem("Trickal Fan Game/Beta/Verify Boss-Pattern-4 Crayon Leap Whirlwind")]
        public static void Verify()
        {
            ValidateAssets();
            ValidateRules();
            ValidateTakeoffAirAndLanding();
            ValidateLaunched();
            ValidateZone();
            ValidateSpinning();
            ValidateSuction();
            ValidateGolden();
            ValidateStunCancels();
            ValidateLandingClearsLeap();
            ValidateForcedPattern();
            ValidateEffect();
            Debug.Log("Boss-Pattern-4 verification passed: wing leap on the ground, untouchable and collider-free " +
                      "hover over the spot it rose from until its whirlwinds are gone, 2 actions (golden 3) of mixed kinds, launched whirlwinds " +
                      "that fly at the player and hit once, zones that form harmlessly then tick their centre, " +
                      "spinning whirlwinds that spiral out and blink, capped suction that skips an invulnerable player, " +
                      "stun drop with every whirlwind ending its own way, procedural whirlwind drawing, test-room start.");
        }

        public static void SetupAndVerifyBatch()
        {
            BossPattern4Setup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath);
            BossPattern4Setup.Setup();
            Require(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath),
                "Setup changed the prefab GUID.");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            Require(prefab.GetComponent<BossController>().Patterns.Count(item => item.PatternId == BossPattern4Setup.PatternId) == 1,
                "Running setup twice must not add the whirlwind leap twice.");
            Verify();
        }

        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            BossPattern3Verification.Verify();
            BossPattern1Verification.Verify();
            BossMovementAnimationVerification.Verify();
            Week27Hitbox2Verification.Verify();
            // Boss-4 runs Boss-3 (and Boss-2) first; running them twice in one process counts leftover shots.
            Week15Boss4Verification.Verify();
            CrayonHeroAttackAnimationVerification.Verify();
            Week26Jjangsem2Verification.Verify();
            GroundShadowVerification.Verify();
            BossIntro0Verification.VerifyBossEntryBatch();
            Debug.Log("Boss-Pattern-4 regression batch passed.");
        }

        private static void ValidateAssets()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            BossPatternDefinition pattern = prefab.GetComponent<BossController>().Patterns
                .SingleOrDefault(item => item.PatternId == BossPattern4Setup.PatternId);
            Require(pattern != null && pattern.Execution == Whirl, "The prefab must have the leap whirlwind pattern.");
            Require(Mathf.Approximately(pattern.TelegraphDuration, Values.takeoff) &&
                    Mathf.Approximately(pattern.RecoveryDuration, BossPattern4Setup.Recovery) &&
                    Mathf.Approximately(pattern.ReuseCooldown, 0f), "Leap whirlwind pattern timing drifted.");
            var runtime = prefab.GetComponent<CrayonHeroBossPatternRuntime>();
            CrayonWhirlwindSettings stored = runtime.WhirlwindSettings;
            Require(stored != null, "The prefab must store the whirlwind values.");
            foreach (FieldInfo field in typeof(CrayonWhirlwindSettings).GetFields(BindingFlags.Instance | BindingFlags.Public))
                Require(Equals(field.GetValue(stored), field.GetValue(Values)),
                    $"Whirlwind value {field.Name} drifted: {field.GetValue(stored)} instead of {field.GetValue(Values)}.");
            Require(runtime.GetSelectionWeight(Whirl) == 15, "The whirlwind leap weight must be 15.");
            // 37번 §6 start values.
            Require(Values.actions == 2 && Values.goldenActions == 3 && Mathf.Approximately(Values.airTime, 3f) &&
                    Mathf.Approximately(Values.goldenAirTime, 3.5f) && Values.launchedCount == 3 &&
                    Values.goldenLaunchedCount == 4 && Mathf.Approximately(Values.launchedInterval, 0.8f) &&
                    Mathf.Approximately(Values.goldenLaunchedInterval, 0.6f) &&
                    Mathf.Approximately(Values.launchedSpeed, 2.5f) && Mathf.Approximately(Values.goldenLaunchedSpeed, 3f) &&
                    Values.zoneCount == 2 && Values.goldenZoneCount == 3 && Mathf.Approximately(Values.zoneDuration, 5f) &&
                    Mathf.Approximately(Values.zoneTickRadius, 0.8f) && Mathf.Approximately(Values.zoneTickInterval, 0.5f) &&
                    Values.spinningCount == 4 && Values.goldenSpinningCount == 6 &&
                    Mathf.Approximately(Values.spinningSpreadSpeed, 1.5f) &&
                    Mathf.Approximately(Values.goldenSpinningSpreadSpeed, 1.8f) &&
                    Mathf.Approximately(Values.launchedPull, 2f) && Mathf.Approximately(Values.zonePull, 3.5f) &&
                    Mathf.Approximately(Values.goldenLaunchedPull, 2.4f) && Mathf.Approximately(Values.goldenZonePull, 4f) &&
                    Mathf.Approximately(Values.zonePullRadius, 5f) &&
                    Mathf.Approximately(Values.launchedPullRadius, 3.5f) && Mathf.Approximately(Values.spinningPullRadius, 3f) && Mathf.Approximately(Values.pullCap, 4.5f) &&
                    Mathf.Approximately(Values.usedKindWeight, 0.6f) && Values.damageTier == EnemyDamageTier.Light,
                "Whirlwind start values must follow 37번 §6.");

            var animator = prefab.GetComponent<BossMovementAnimator>();
            Require(animator.NormalWhirlwindFrameCount == BossMovementAnimator.WhirlwindFrameCount &&
                    animator.GoldenWhirlwindFrameCount == BossMovementAnimator.WhirlwindFrameCount,
                "The whirlwind leap needs 8 normal and 8 golden frames.");
            for (int index = 0; index < BossMovementAnimator.WhirlwindFrameCount; index++)
            {
                Sprite normal = animator.GetWhirlwindFrame(index, false), golden = animator.GetWhirlwindFrame(index, true);
                Require(normal != null && normal.name == BossPattern4Setup.NormalWhirlwindFrames[index] &&
                        golden != null && golden.name == BossPattern4Setup.GoldenWhirlwindFrames[index],
                    $"Whirlwind frame {index} is bound to the wrong artwork.");
                Require(Mathf.Approximately(normal.pixelsPerUnit, 400f) && Mathf.Approximately(golden.pixelsPerUnit, 400f),
                    $"Whirlwind frame {index} must share the other crayon frames' 400 PPU.");
                // The golden v2 canvas (1080 x 1140) must not be shrunk by the import size limit.
                Require(Mathf.Approximately(golden.rect.width, 1080f) && Mathf.Approximately(golden.rect.height, 1140f) &&
                        Mathf.Approximately(normal.rect.width, 800f) && Mathf.Approximately(normal.rect.height, 880f),
                    $"Whirlwind frame {index} was resized on import.");
            }
        }

        private static void ValidateRules()
        {
            // A used kind is drawn less often but can still come again.
            var random = new System.Random(5);
            int repeats = 0, trials = 6000;
            int[] firsts = new int[3];
            for (int trial = 0; trial < trials; trial++)
            {
                CrayonWhirlwindKind[] kinds = CrayonHeroBossPatternRuntime.ResolveWhirlwindKinds(2, 0.6f,
                    maximum => random.Next(maximum));
                Require(kinds.Length == 2, "Two actions must draw two kinds.");
                firsts[(int)kinds[0]]++;
                if (kinds[0] == kinds[1]) repeats++;
            }
            float repeatShare = repeats / (float)trials;
            // Equal weights would repeat 1/3 of the time; x0.6 gives 0.6 / 2.6 = 0.23.
            Require(repeatShare > 0.19f && repeatShare < 0.27f,
                $"A used kind must be drawn at 0.6 of its weight, repeated {repeatShare:0.00} of the time.");
            Require(firsts.All(count => count > trials / 3 - 300 && count < trials / 3 + 300),
                "The first action must draw each kind about equally.");

            Require(CrayonHeroBossPatternRuntime.ResolveWhirlwindTakeoffPose(0f) == 0 &&
                    CrayonHeroBossPatternRuntime.ResolveWhirlwindTakeoffPose(0.2f) == 1 &&
                    CrayonHeroBossPatternRuntime.ResolveWhirlwindTakeoffPose(0.3f) == 2 &&
                    CrayonHeroBossPatternRuntime.ResolveWhirlwindTakeoffPose(0.44f) == 3, "Leap frames out of order.");
            Require(CrayonHeroBossPatternRuntime.ResolveHoverPose(0f) == 5 &&
                    CrayonHeroBossPatternRuntime.ResolveHoverPose(0.12f) == 6 &&
                    CrayonHeroBossPatternRuntime.ResolveHoverPose(0.2f) == 7 &&
                    CrayonHeroBossPatternRuntime.ResolveHoverPose(0.29f) == 6 &&
                    CrayonHeroBossPatternRuntime.ResolveHoverPose(0.34f) == 5, "Hover must loop 0 → 1 → 2 → 1.");
            Require(CrayonHeroBossPatternRuntime.ResolveWhirlwindLandingPose(0f, 0.25f) == 3 &&
                    CrayonHeroBossPatternRuntime.ResolveWhirlwindLandingPose(0.24f, 0.25f) == 1,
                "Landing must play leap 3 back to 1.");

            Require(CrayonHeroBossPatternRuntime.WhirlwindPullFalloff(1f, 3f) == 1f &&
                    CrayonHeroBossPatternRuntime.WhirlwindPullFalloff(3f, 3f) == 0f &&
                    Mathf.Abs(CrayonHeroBossPatternRuntime.WhirlwindPullFalloff(2.4f, 3f) - 0.5f) < 0.001f &&
                    CrayonHeroBossPatternRuntime.WhirlwindPullFalloff(0.05f, 3f) == 0f,
                "Suction must be full inside 60% of its reach, fade to its edge and stop on the centre.");
        }

        private static void ValidateTakeoffAirAndLanding()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health bossHealth = root.GetComponent<Health>();
                target.transform.position = new Vector2(6f, 3f);
                Vector2 start = root.transform.position;
                StartAir(runtime, target, CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone);
                float airStart = Values.takeoff;
                Require(runtime.IsWhirlwindAirborne && runtime.WhirlwindPoseIndex == 4,
                    "Active must start in the air on the spread-wing frame.");
                var animator = root.GetComponent<BossMovementAnimator>();
                animator.RenderPose(0f, false);
                Require(animator.Artwork.sortingOrder == 6, "Hover must draw above the flying player.");
                Require(bossHealth.IsInvulnerable && root.GetComponentsInChildren<Collider2D>().All(own => !own.enabled) &&
                        runtime.AirborneDisabledColliderCount > 0,
                    "The hovering hero must take no damage and have every collider off.");
                EnemyFeet.GroundShape(root, out Vector2 feet, out _);
                Require(Vector2.Distance(runtime.WhirlwindGround, feet) < 0.01f &&
                        Vector2.Distance(root.transform.position, start) < 0.01f,
                    "The hero must hover over the spot it rose from.");
                Require(runtime.LastWhirlwindKinds.SequenceEqual(new[] { CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone }),
                    "Phase one must run two actions.");
                Require(runtime.PendingWhirlwindSpawnCount == Values.launchedCount + Values.zoneCount,
                    "Every whirlwind of the two actions must be scheduled.");
                float end = runtime.WhirlwindAirEndsAt;
                float lastLaunched = airStart + Values.firstActionDelay + (Values.launchedCount - 1) * Values.launchedInterval;
                Require(end >= airStart + Values.airTime - 0.001f && end >= lastLaunched,
                    "The hover lasts at least the air time, or until the last whirlwind is out.");
                Tick(runtime, airStart + 0.3f, airStart + 0.3f);
                Require(runtime.WhirlwindPoseIndex is >= 5 and <= 7, "The hero must beat its wings while hovering.");
                // The zones last past the air time, so the hero stays up until they are gone.
                float zonesGone = airStart + Values.firstActionDelay + Values.actionSpacing + Values.zoneWarning +
                                  Values.zoneDuration + Values.zoneFade;
                Require(zonesGone > end + 0.5f, "The test needs zones that outlast the air time.");
                Tick(runtime, airStart + 0.3f, end + 0.3f);
                Require(runtime.IsWhirlwindAirborne && runtime.LeapWhirlwindCount > 0,
                    "The hero must stay up while its whirlwinds are still out.");
                float landedAt = TickUntilLanding(runtime, end + 0.3f, end + 20f);
                animator.RenderPose(0f, false);
                Require(animator.Artwork.sortingOrder == animator.Source.sortingOrder,
                    "Whirlwind landing must restore ground sorting.");
                Require(runtime.LeapWhirlwindCount == 0 && runtime.PendingWhirlwindSpawnCount == 0 &&
                        landedAt >= zonesGone - 0.05f && landedAt <= zonesGone + 0.3f,
                    $"The hero must land once its last whirlwind is gone, landed at {landedAt} (zones gone {zonesGone}).");
                Require(runtime.WhirlwindPoseIndex == 3 && !bossHealth.IsInvulnerable &&
                        root.GetComponentsInChildren<Collider2D>().Any(own => own.enabled) &&
                        runtime.AirborneDisabledColliderCount == 0,
                    "Landing must restore damage and colliders and start on leap frame 3.");
                end = landedAt;
                Tick(runtime, end, end + Values.landing - 0.01f);
                Require(runtime.WhirlwindPoseIndex == 1, "Landing must end on the crouch.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateLaunched()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                float full = health.CurrentHealth;
                target.transform.position = new Vector2(4f, 0f);
                StartAir(runtime, target, CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Launched);
                float first = Values.takeoff + Values.firstActionDelay;
                Tick(runtime, Values.takeoff, first + 0.001f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Launched) == 1,
                    "Launched whirlwinds must go out one by one.");
                Vector2 from = runtime.WhirlwindPositions(CrayonWhirlwindKind.Launched)[0];
                Tick(runtime, first + 0.001f, first + 0.4f);
                Vector2 moved = runtime.WhirlwindPositions(CrayonWhirlwindKind.Launched)[0] - from;
                Vector2 aim = (Vector2)target.transform.position - runtime.WhirlwindGround;
                Require(Mathf.Abs(moved.magnitude - Values.launchedSpeed * 0.4f) < 0.06f &&
                        Vector2.Angle(moved, aim) < 2f && from == runtime.WhirlwindGround,
                    $"A launched whirlwind must leave the hero's spot and fly at the player at 2.5, moved {moved}.");
                Tick(runtime, first + 0.4f, first + Values.launchedInterval + 0.001f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Launched) == 2, "The next one follows 0.8s later.");
                // The first reaches the player (4 - hit radius away) after about 1.4s.
                Tick(runtime, first + Values.launchedInterval + 0.001f, first + 1.6f);
                Require(health.CurrentHealth < full && runtime.WhirlwindHitCount == 1,
                    "A launched whirlwind must hit the player it reaches.");
                // It pierces: still flying past the player, and it does not hit again.
                Require(runtime.WhirlwindPositions(CrayonWhirlwindKind.Launched).Any(position => position.x >= 3.5f),
                    "A launched whirlwind must fly on through the player after its hit.");
                // By 2.0s the first is past the player; the second (0.8s behind) has not reached it yet.
                Tick(runtime, first + 1.6f, first + 2f);
                Require(runtime.WhirlwindHitCount == 1, "A launched whirlwind must hit the player only once.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateZone()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                target.transform.position = new Vector2(-6f, -4f);
                // One action, so only its two zones are out.
                runtime.WhirlwindSettings.actions = 1;
                StartAir(runtime, target, CrayonWhirlwindKind.Zone);
                float first = Values.takeoff + Values.firstActionDelay;
                Tick(runtime, Values.takeoff, first + 0.2f);
                List<Vector2> zones = runtime.WhirlwindPositions(CrayonWhirlwindKind.Zone);
                Require(zones.Count == 2 && Vector2.Distance(zones[0], zones[1]) >= Values.zoneSeparation - 0.001f,
                    "Two zones must form apart from each other.");
                // On the centre while it forms: no damage.
                target.transform.position = zones[0];
                Tick(runtime, first + 0.2f, first + Values.zoneWarning - 0.05f);
                Require(runtime.WhirlwindHitCount == 0, "A zone must not hurt while it forms.");
                Tick(runtime, first + Values.zoneWarning - 0.05f, first + Values.zoneWarning + 1.05f);
                Require(runtime.WhirlwindHitCount == 3, $"A formed zone must tick every 0.5s, ticked {runtime.WhirlwindHitCount}.");
                // Just outside the centre: no more ticks.
                target.transform.position = zones[0] + new Vector2(Values.zoneTickRadius + 0.1f, 0f);
                int before = runtime.WhirlwindHitCount;
                Tick(runtime, first + Values.zoneWarning + 1.05f, first + Values.zoneWarning + 2f);
                Require(runtime.WhirlwindHitCount == before, "Only the zone's centre ticks.");
                // A flying player is over the floor hazard.
                PlayerFlight flight = target.AddComponent<PlayerFlight>();
                typeof(PlayerFlight).GetProperty(nameof(PlayerFlight.IsFlying)).SetValue(flight, true);
                target.transform.position = zones[0];
                Tick(runtime, first + Values.zoneWarning + 2f, first + Values.zoneWarning + 3f);
                Require(runtime.WhirlwindHitCount == before, "A zone must not tick a flying player.");
                float ends = first + Values.zoneWarning + Values.zoneDuration;
                Tick(runtime, first + Values.zoneWarning + 3f, ends + Values.zoneFade * 0.5f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Zone) == 2, "Zones fade out after their time.");
                Tick(runtime, ends + Values.zoneFade * 0.5f, ends + Values.zoneFade + 0.2f + 0.15f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Zone) == 0, "Faded zones must be gone.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateSpinning()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                float full = health.CurrentHealth;
                target.transform.position = new Vector2(-7f, 5f);
                // One action, so a second ring does not join before the first blinks out.
                runtime.WhirlwindSettings.actions = 1;
                StartAir(runtime, target, CrayonWhirlwindKind.Spinning);
                Vector2 ground = runtime.WhirlwindGround;
                float first = Values.takeoff + Values.firstActionDelay;
                Tick(runtime, Values.takeoff, first + 0.001f);
                List<Vector2> ring = runtime.WhirlwindPositions(CrayonWhirlwindKind.Spinning);
                Require(ring.Count == Values.spinningCount, "The spinning ones must all start together.");
                Require(ring.All(position => Mathf.Abs(Vector2.Distance(position, ground) - Values.spinningStartRadius) < 0.02f),
                    "They must start round the hero.");
                float[] angles = ring.Select(position => Mathf.Atan2(position.y - ground.y, position.x - ground.x) * Mathf.Rad2Deg)
                    .OrderBy(angle => angle).ToArray();
                for (int index = 1; index < angles.Length; index++)
                    Require(Mathf.Abs(angles[index] - angles[index - 1] - 90f) < 1f, "They must be spaced evenly.");

                float hiddenAge = Values.spinningShown + Values.spinningHidden * 0.5f;
                Tick(runtime, first + 0.001f, first + hiddenAge);
                ring = runtime.WhirlwindPositions(CrayonWhirlwindKind.Spinning);
                float radius = Values.spinningStartRadius + Values.spinningSpreadSpeed * hiddenAge;
                Require(ring.All(position => Mathf.Abs(Vector2.Distance(position, ground) - radius) < 0.05f),
                    "They must spread out at 1.5 a second.");
                Require(Enumerable.Range(0, runtime.ActiveWhirlwindCount).All(index => !runtime.IsWhirlwindShown(index)),
                    $"They must blink out after {Values.spinningShown}s.");
                // A player standing right on a hidden one is not hit.
                target.transform.position = ring[0];
                Tick(runtime, first + hiddenAge, first + hiddenAge + 0.01f);
                Require(Mathf.Approximately(health.CurrentHealth, full) && runtime.WhirlwindHitCount == 0,
                    "A spinning whirlwind out of sight must not hit.");
                Require(runtime.LastWhirlwindPull == Vector2.zero, "A spinning whirlwind out of sight must not pull.");
                // Back in sight, it hits once.
                float shownAge = Values.spinningShown + Values.spinningHidden + 0.1f;
                Tick(runtime, first + hiddenAge + 0.01f, first + shownAge - Step);
                List<Vector2> next = runtime.WhirlwindPositions(CrayonWhirlwindKind.Spinning);
                target.transform.position = next[0];
                Tick(runtime, first + shownAge - Step, first + shownAge + 0.05f);
                Require(health.CurrentHealth < full && runtime.WhirlwindHitCount >= 1,
                    "A spinning whirlwind in sight must hit the player it touches.");
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Spinning) >= Values.spinningCount,
                    "A spinning whirlwind keeps going after its hit.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateSuction()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                target.transform.position = new Vector2(-6f, -4f);
                // One zone, so no other whirlwind adds to its pull.
                runtime.WhirlwindSettings.zoneCount = 1;
                StartAir(runtime, target, CrayonWhirlwindKind.Zone, CrayonWhirlwindKind.Spinning);
                float first = Values.takeoff + Values.firstActionDelay;
                Tick(runtime, Values.takeoff, first + 0.2f);
                Require(runtime.ActiveWhirlwindCount == 1, "The suction test needs one zone alone.");
                Vector2 zone = runtime.WhirlwindPositions(CrayonWhirlwindKind.Zone)[0];
                target.transform.position = zone + new Vector2(1.5f, 0f);
                Tick(runtime, first + 0.2f, first + 0.3f);
                Require(runtime.LastWhirlwindPull == Vector2.zero, "A zone must not pull while it forms.");
                Tick(runtime, first + 0.3f, first + Values.zoneWarning + 0.1f);
                Vector2 pull = runtime.LastWhirlwindPull;
                Require(Mathf.Abs(pull.magnitude - Values.zonePull) < 0.05f && pull.x < 0f,
                    $"A formed zone must pull the player toward its centre at {Values.zonePull}, pulled {pull}.");
                Require(target.GetComponent<PlayerMovement>().ExternalPull == pull,
                    "The pull must reach the player's movement.");

                // Every whirlwind adds up, but no more than the cap.
                float cap = Values.pullCap;
                runtime.WhirlwindSettings.pullCap = 0.5f;
                Tick(runtime, first + Values.zoneWarning + 0.1f, first + Values.zoneWarning + 0.15f);
                Require(Mathf.Abs(runtime.LastWhirlwindPull.magnitude - 0.5f) < 0.001f, "The summed pull must be capped.");
                runtime.WhirlwindSettings.pullCap = cap;

                // An invulnerable player is not pulled.
                target.GetComponent<Health>().SetInvulnerable(true);
                Tick(runtime, first + Values.zoneWarning + 0.15f, first + Values.zoneWarning + 0.2f);
                Require(runtime.LastWhirlwindPull == Vector2.zero, "An invulnerable player must not be pulled.");
                target.GetComponent<Health>().SetInvulnerable(false);

                // A flying player is pulled.
                PlayerFlight flight = target.AddComponent<PlayerFlight>();
                typeof(PlayerFlight).GetProperty(nameof(PlayerFlight.IsFlying)).SetValue(flight, true);
                Tick(runtime, first + Values.zoneWarning + 0.2f, first + Values.zoneWarning + 0.25f);
                Require(runtime.LastWhirlwindPull.magnitude > Values.zonePull - 0.05f, "A flying player must still be pulled.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateGolden()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Set(root.GetComponent<BossController>(), "currentPhase", 2);
                target.transform.position = new Vector2(-7f, 5f);
                StartAir(runtime, target, CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone,
                    CrayonWhirlwindKind.Spinning);
                Require(runtime.LastWhirlwindKinds.Count == 3, "The golden hero must run three actions.");
                Require(runtime.PendingWhirlwindSpawnCount ==
                        Values.goldenLaunchedCount + Values.goldenZoneCount + Values.goldenSpinningCount,
                    "Golden counts: 4 launched, 3 zones, 6 spinning.");
                Require(runtime.WhirlwindAirEndsAt >= Values.takeoff + Values.goldenAirTime - 0.001f,
                    "The golden hero hovers for at least 3.5s.");
                Tick(runtime, Values.takeoff, runtime.WhirlwindAirEndsAt - 0.01f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Zone) == Values.goldenZoneCount &&
                        runtime.CountWhirlwinds(CrayonWhirlwindKind.Spinning) == Values.goldenSpinningCount,
                    "Every golden whirlwind must be out, actions overlapping.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateStunCancels()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health bossHealth = root.GetComponent<Health>();
                target.transform.position = new Vector2(-7f, 5f);
                StartAir(runtime, target, CrayonWhirlwindKind.Zone, CrayonWhirlwindKind.Spinning);
                float spinningAt = Values.takeoff + Values.firstActionDelay + Values.actionSpacing;
                float stunAt = spinningAt + 0.3f;
                Tick(runtime, Values.takeoff, stunAt);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Zone) == 2 &&
                        runtime.CountWhirlwinds(CrayonWhirlwindKind.Spinning) == Values.spinningCount,
                    "Both actions must be out before the stun.");
                runtime.OnPatternStateChanged(BossActionState.Idle, BossPatternExecution.SignalOnly, float.PositiveInfinity);
                Require(!runtime.IsWhirlwindAirborne && !bossHealth.IsInvulnerable &&
                        root.GetComponentsInChildren<Collider2D>().Any(own => own.enabled) &&
                        runtime.PendingWhirlwindSpawnCount == 0,
                    "A stun in the air must drop the hero, hittable again, with nothing more to come.");
                Tick(runtime, stunAt, stunAt + 0.2f, BossActionState.Idle);
                Require(Enumerable.Range(0, runtime.ActiveWhirlwindCount).Count(runtime.IsWhirlwindFading) == 2,
                    "Zones must start fading at the stun.");
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Spinning) == Values.spinningCount,
                    "Spinning whirlwinds in sight must stay until they blink out.");
                // They blink out spinningShown after their start; the zones fade over 0.5s.
                Tick(runtime, stunAt + 0.2f,
                    Mathf.Max(spinningAt + Values.spinningShown, stunAt + Values.zoneFade) + 0.05f, BossActionState.Idle);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Spinning) == 0 &&
                        runtime.CountWhirlwinds(CrayonWhirlwindKind.Zone) == 0,
                    "After a stun, spinning whirlwinds end as they blink out and zones fade away.");
            }
            finally { Destroy(root, target); }

            root = Create(out runtime, out target);
            try
            {
                target.transform.position = new Vector2(-7f, 5f);
                StartAir(runtime, target, CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Launched);
                float first = Values.takeoff + Values.firstActionDelay;
                Tick(runtime, Values.takeoff, first + 0.1f);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Launched) == 1, "One launched whirlwind before the stun.");
                runtime.OnPatternStateChanged(BossActionState.Idle, BossPatternExecution.SignalOnly, float.PositiveInfinity);
                Tick(runtime, first + 0.1f, first + 1.5f, BossActionState.Idle);
                Require(runtime.CountWhirlwinds(CrayonWhirlwindKind.Launched) == 0 && runtime.WhirlwindHitCount == 0,
                    "After a stun, a launched whirlwind fades where it is and no new one goes out.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateLandingClearsLeap()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                target.transform.position = new Vector2(-7f, 5f);
                CombatSfx.ResetRequestCounts();
                StartAir(runtime, target, CrayonWhirlwindKind.Launched, CrayonWhirlwindKind.Zone);
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonLeap) == 1,
                    "The whirlwind takeoff must play the leap whoosh once.");
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonTornadoLoop) == 0,
                    "The tornado wind must wait for the first whirlwind.");
                float end = TickUntilLanding(runtime, Values.takeoff, Values.takeoff + 20f);
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossCrayonTornadoLoop) > 0,
                    "The tornado wind must start while whirlwinds are out.");
                Require(CombatSfx.GetRequestCount(CombatSfxCue.BossSwordSwing) == 0,
                    "The whirlwind leap must play only its own leap and tornado sounds.");
                Tick(runtime, end, end + Values.landing + 0.01f);
                runtime.OnPatternStateChanged(BossActionState.Recovery, Whirl, end + 1f);
                Require(runtime.WhirlwindPoseIndex == -1 && !runtime.IsWhirlwindAirborne && runtime.ActiveWhirlwindCount == 0,
                    "The recovery stands on the ground with the leap's whirlwinds over.");

                // A golden transformation in the air clears what is out.
                StartAir(runtime, target, CrayonWhirlwindKind.Zone);
                Tick(runtime, Values.takeoff, Values.takeoff + Values.firstActionDelay + 0.2f);
                Require(runtime.ActiveWhirlwindCount > 0, "The second leap must have whirlwinds out.");
                Set(root.GetComponent<BossController>(), "currentPhase", 2);
                runtime.OnPatternStateChanged(BossActionState.PhaseTransition, BossPatternExecution.SignalOnly, 10f);
                Require(runtime.ActiveWhirlwindCount == 0, "The golden transformation must clear the whirlwinds.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateForcedPattern()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                BossController boss = root.GetComponent<BossController>();
                boss.BeginCombat(target.transform, 7, 0f);
                Require(boss.ForcePattern(BossPattern4Setup.PatternId, 1f) && boss.State == BossActionState.Telegraph &&
                        boss.CurrentPatternId == BossPattern4Setup.PatternId,
                    "The boss test room must be able to start the leap whirlwind at once.");
                Require(Mathf.Abs(boss.StateEndsAt - (1f + Values.takeoff)) < 0.001f, "The takeoff must last 0.45s.");
            }
            finally { Destroy(root, target); }
        }

        // The drawing is built in the Editor too (the preview), so it can be checked here.
        private static void ValidateEffect()
        {
            foreach (CrayonWhirlwindKind kind in Enum.GetValues(typeof(CrayonWhirlwindKind)))
            foreach (bool golden in new[] { false, true })
            {
                CrayonWhirlwindEffect effect = CrayonWhirlwindEffect.Create(Vector2.zero, kind, golden, 0.8f, 3f, 0.6f,
                    null, -2, 3, 1.5f);
                try
                {
                    effect.SetState(new Vector2(1f, 2f), 1.2f, 1f);
                    MeshFilter[] layers = effect.GetComponentsInChildren<MeshFilter>();
                    Require(layers.Length == 2 && layers.All(layer => layer.sharedMesh.vertexCount > 0),
                        $"The {kind} whirlwind must draw its ground and funnel.");
                    Require(effect.GetComponentsInChildren<MeshRenderer>().All(renderer =>
                            renderer.sharedMaterial != null && renderer.sharedMaterial.mainTexture == null),
                        "The whirlwind must be procedural, with no texture.");
                    MeshRenderer[] renderers = effect.GetComponentsInChildren<MeshRenderer>();
                    Require(renderers.Max(renderer => renderer.sortingOrder) - renderers.Min(renderer => renderer.sortingOrder) == 5,
                        "The ground must sort below the characters and the funnel above them.");
                    Bounds funnel = layers.First(layer => layer.name.Contains("body")).sharedMesh.bounds;
                    float height = CrayonWhirlwindEffect.ShapeOf(kind).Height;
                    Require(funnel.max.y > height * 0.85f && funnel.min.y > -0.3f,
                        $"The {kind} funnel must stand on its foot, {height} tall.");
                    Color[] colors = layers[0].sharedMesh.colors;
                    Color expected = CrayonEffectPalette.For(golden).Light;
                    Require(colors.Any(color => Mathf.Abs(color.r - expected.r) < 0.2f &&
                                                 Mathf.Abs(color.b - expected.b) < 0.2f && color.a > 0.3f),
                        "Golden whirlwinds must be gold and the others blue.");
                    effect.SetState(Vector2.zero, 1.2f, 0f);
                    Require(kind != CrayonWhirlwindKind.Spinning ||
                            layers.First(layer => layer.name.Contains("body")).sharedMesh.vertexCount == 0,
                        "A spinning whirlwind out of sight must draw no funnel.");
                }
                finally
                {
                    foreach (MeshFilter layer in effect.GetComponentsInChildren<MeshFilter>())
                        UnityEngine.Object.DestroyImmediate(layer.sharedMesh);
                    UnityEngine.Object.DestroyImmediate(effect.gameObject);
                }
            }
        }

        // Telegraph from 0 to the takeoff's end, then Active with the leap into the air.
        private static void StartAir(CrayonHeroBossPatternRuntime runtime, GameObject target,
            params CrayonWhirlwindKind[] kinds)
        {
            runtime.BeginCombat(target.transform, 7, 0f);
            runtime.OnPatternStateChanged(BossActionState.Telegraph, Whirl, Values.takeoff);
            runtime.TickPattern(BossActionState.Telegraph, Whirl, 0.01f);
            Require(runtime.WhirlwindPoseIndex == 0, "The takeoff must start on leap frame 0.");
            runtime.TickPattern(BossActionState.Telegraph, Whirl, Values.takeoff - 0.01f);
            Require(runtime.WhirlwindPoseIndex == 3, "The takeoff must end on leap frame 3.");
            runtime.OnPatternStateChanged(BossActionState.Active, Whirl, Values.takeoff + 0.1f);
            runtime.ForceNextWhirlwindKinds(kinds);
            runtime.TickPattern(BossActionState.Active, Whirl, Values.takeoff);
            Require(runtime.TryExecute(Whirl), "The whirlwind leap must start.");
        }

        // Ticks the Active state until the hero lands and returns that time.
        private static float TickUntilLanding(CrayonHeroBossPatternRuntime runtime, float from, float limit)
        {
            for (float time = from + Step; time < limit; time += Step)
            {
                runtime.TickPattern(BossActionState.Active, Whirl, time);
                if (!runtime.IsWhirlwindAirborne) return time;
            }
            throw new InvalidOperationException("Boss-Pattern-4: the hero never landed.");
        }

        private static void Tick(CrayonHeroBossPatternRuntime runtime, float from, float to,
            BossActionState state = BossActionState.Active)
        {
            for (float time = from + Step; time < to; time += Step)
                runtime.TickPattern(state, state == BossActionState.Active ? Whirl : BossPatternExecution.SignalOnly, time);
            runtime.TickPattern(state, state == BossActionState.Active ? Whirl : BossPatternExecution.SignalOnly, to);
        }

        private static GameObject Create(out CrayonHeroBossPatternRuntime runtime, out GameObject target)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;
            runtime = root.GetComponent<CrayonHeroBossPatternRuntime>();
            runtime.ConfigureWhirlwind(BossPattern4Setup.CreateSettings());
            Call(root.GetComponent<Health>(), "Awake");
            Call(root.GetComponent<BossController>(), "Awake");
            Call(runtime, "Awake");
            target = new GameObject("Boss-Pattern-4 target");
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
            if (!condition) throw new InvalidOperationException("Boss-Pattern-4: " + message);
        }
    }
}
