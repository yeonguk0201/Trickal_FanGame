using System;
using System.Linq;
using System.Reflection;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using UnityEditor;
using UnityEngine;

namespace TrickalFanGame.Editor
{
    // Boss-Pattern-5 (37번 §7): the crayon hero's melee combo (swing, horizontal slash, thrust).
    public static class BossPattern5Verification
    {
        private const BossPatternExecution Melee = BossPatternExecution.CrayonHeroApproachSwing;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private const float Step = 0.02f;
        private static readonly CrayonMeleeComboSettings Values = BossPattern5Setup.CreateSettings();

        [MenuItem("Trickal Fan Game/Beta/Verify Boss-Pattern-5 Crayon Melee Combo")]
        public static void Verify()
        {
            ValidateAssets();
            ValidateSelection();
            ValidateSingleSwingStaysPut();
            ValidateSingleThrustLunges();
            ValidateChaseFallback();
            ValidateChainedLungeAndWarning();
            ValidateLungeStopsAtPlayer();
            ValidateRandomChains();
            ValidateRecoveryGrowsWithChain();
            ValidateStunDropsCombo();
            ValidateSkillGate();
            ValidatePathLockedAtWindup();
            ValidateSlashLightFitsBox();
            Debug.Log("Boss-Pattern-5 verification passed: slash and thrust frames and sword light sheets, " +
                      "distance-weighted first action with used actions at x0.6, swing and slash in place, thrust " +
                      "lunge with frame 2 hitting once, 1.2s thrust fallback, chained lunges keeping each action's own range " +
                      "(no extra reach), stop at the player's body, chain length 2 (golden 3) near the set chances, recovery " +
                      "+0.15s per chained action, stun drop.");
        }

        public static void SetupAndVerifyBatch()
        {
            BossPattern5Setup.Setup();
            string guid = AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath);
            BossPattern5Setup.Setup();
            Require(!string.IsNullOrEmpty(guid) && guid == AssetDatabase.AssetPathToGUID(Week15Boss3Setup.BossPrefabPath),
                "Setup changed the prefab GUID.");
            Verify();
        }

        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            BossPattern4Verification.Verify();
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
            Debug.Log("Boss-Pattern-5 regression batch passed.");
        }

        private static void ValidateAssets()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            BossPatternDefinition pattern = prefab.GetComponent<BossController>().Patterns
                .SingleOrDefault(item => item.PatternId == BossPattern5Setup.PatternId);
            Require(pattern != null && pattern.Execution == Melee, "The melee combo keeps the swing pattern's ID.");
            var runtime = prefab.GetComponent<CrayonHeroBossPatternRuntime>();
            Require(runtime.GetSelectionWeight(Melee) == 45, "The melee combo keeps the swing's selection weight 45.");
            Require(JsonUtility.ToJson(runtime.MeleeCombo) == JsonUtility.ToJson(Values),
                "The prefab's melee combo values must match the setup's start values.");
            var animator = prefab.GetComponent<BossMovementAnimator>();
            Require(animator.NormalComboFrameCount == BossMovementAnimator.ComboFrameCount &&
                    animator.GoldenComboFrameCount == BossMovementAnimator.ComboFrameCount,
                "Both forms need eight combo frames.");
            for (int index = 0; index < BossMovementAnimator.ComboFrameCount; index++)
            {
                Require(animator.GetComboFrame(index, false)?.name == BossPattern5Setup.NormalComboFrames[index] &&
                        animator.GetComboFrame(index, true)?.name == BossPattern5Setup.GoldenComboFrames[index],
                    $"Combo frame {index} is bound out of order.");
                Require(Mathf.Approximately(animator.GetComboFrame(index, false).pixelsPerUnit, 400f),
                    "Combo frames must share the standing artwork's 400 pixels per unit.");
            }
            foreach (string sheet in BossPattern5Setup.EffectSheets)
            {
                Texture2D texture = Resources.Load<Texture2D>("CombatEffects/" + sheet);
                Require(texture != null && texture.width == 2048 && texture.height == 192,
                    $"Sword light sheet {sheet} must be a 2048 x 192 strip of four frames.");
            }
        }

        private static void ValidateSelection()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                var weights = new int[3];
                runtime.ResolveMeleeWeights(runtime.SwingTriggerRange - 0.01f, weights);
                Require(weights.SequenceEqual(new[] { 50, 40, 10 }), "Near: swing 50, slash 40, thrust 10.");
                runtime.ResolveMeleeWeights(runtime.SwingTriggerRange + 0.01f, weights);
                Require(weights.SequenceEqual(new[] { 0, 30, 70 }), "Middle: slash 30, thrust 70.");
                runtime.ResolveMeleeWeights(runtime.ThrustTriggerRange + 0.01f, weights);
                Require(weights.Sum() == 0, "Beyond thrust recognition the dash takes over.");
                Require(runtime.ThrustTriggerRange > runtime.SwingTriggerRange &&
                        runtime.SlashTriggerRange < runtime.SwingTriggerRange,
                    "The thrust reaches farthest and the slash shortest.");

                int[] Count(int[] w, int[] uses)
                {
                    var counts = new int[3];
                    // Every roll once: the share of each action is exact.
                    int total = 0;
                    CrayonHeroBossPatternRuntime.PickMeleeAction(w, uses, Values.usedActionWeight,
                        max => { total = max; return 0; }, out _);
                    for (int roll = 0; roll < total; roll++)
                    {
                        int fixedRoll = roll;
                        CrayonHeroBossPatternRuntime.PickMeleeAction(w, uses, Values.usedActionWeight,
                            _ => fixedRoll, out CrayonMeleeAction action);
                        counts[(int)action]++;
                    }
                    return counts;
                }
                int[] fresh = Count(new[] { 50, 40, 10 }, new int[3]);
                Require(fresh[0] * 4 == fresh[1] * 5 && fresh[1] == fresh[2] * 4, "Near shares must be 50:40:10.");
                int[] used = Count(new[] { 50, 40, 10 }, new[] { 1, 0, 0 });
                Require(Mathf.Abs(used[0] / (float)used[1] - 0.6f * 50f / 40f) < 0.01f,
                    "An action used once in the combo weighs x0.6.");
                Require(!CrayonHeroBossPatternRuntime.PickMeleeAction(new int[3], new int[3], 0.6f, _ => 0, out _),
                    "Nothing is picked with no weight.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateSingleSwingStaysPut()
        {
            foreach (CrayonMeleeAction action in new[] { CrayonMeleeAction.Swing, CrayonMeleeAction.HorizontalSlash })
            {
                GameObject root = Create(out var runtime, out GameObject target);
                try
                {
                    Health health = target.GetComponent<Health>();
                    target.transform.position = Vector2.right * (runtime.SwingStartOffset + 1f);
                    Start(runtime, target, action);
                    Require(runtime.HasMeleeAction && runtime.CurrentMeleeAction == action && runtime.AttackHitboxVisible,
                        $"A near {action} must start its windup with its range shown.");
                    LineRenderer line = GameObject.Find("Crayon Hero Sword Swing Hitbox").GetComponent<LineRenderer>();
                    Require(Mathf.Approximately(line.startWidth, runtime.MeleeWidth(action)) &&
                            Mathf.Abs(Vector2.Distance(line.GetPosition(0), line.GetPosition(1)) -
                                      runtime.MeleeLength(action)) < 0.01f,
                        $"A first {action} warns only its own range (no lunge).");
                    if (action == CrayonMeleeAction.HorizontalSlash)
                        Require(runtime.ComboPoseIndex == 0 && runtime.AttackPoseIndex == -1,
                            "The slash starts on its frame 0.");
                    float before = health.CurrentHealth;
                    Vector2 start = MovePosition(runtime);
                    Tick(runtime, 0f, runtime.SwingWindup - 0.01f);
                    Require(Mathf.Approximately(health.CurrentHealth, before), $"The {action} must wait for its windup.");
                    Require(action == CrayonMeleeAction.Swing || runtime.ComboPoseIndex == 1,
                        "The slash's windup ends on frame 1.");
                    Tick(runtime, runtime.SwingWindup - 0.01f, runtime.SwingWindup + 0.01f);
                    // The windup still creeps at the swing's move share; the strike itself does not lunge.
                    Require(health.CurrentHealth < before && !runtime.IsMeleeLunging &&
                            runtime.MeleeAdvanceStart == runtime.MeleeAdvanceEnd &&
                            Vector2.Distance(MovePosition(runtime), start) <=
                            runtime.CurrentApproachSpeed * runtime.SwingMoveSpeedMultiplier * 0.4f,
                        $"A first {action} hits in place when its windup ends.");
                    // 2026-12-06: the vertical swing keeps its tier; the horizontal slash hits half a heart less.
                    int swingUnits = runtime.MeleeDamageUnits(CrayonMeleeAction.Swing);
                    int expectedUnits = action == CrayonMeleeAction.Swing
                        ? swingUnits
                        : Mathf.Max(HealthUnits.MinimumEnemyDamageUnits, swingUnits - Values.slashThrustDamageReductionUnits);
                    Require(Values.slashThrustDamageReductionUnits == 1 &&
                            runtime.MeleeDamageUnits(CrayonMeleeAction.Thrust) == runtime.MeleeDamageUnits(
                                CrayonMeleeAction.HorizontalSlash) &&
                            Mathf.Approximately(before - health.CurrentHealth, expectedUnits),
                        $"The {action} must deal {expectedUnits} units (swing {swingUnits}).");
                    Require(action == CrayonMeleeAction.Swing ? runtime.AttackPoseIndex == 2 : runtime.ComboPoseIndex == 2,
                        $"The {action} strikes on frame 2.");
                }
                finally { Destroy(root, target); }
            }
        }

        private static void ValidateSingleThrustLunges()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                // Near the far end of the thrust's own range: the blade reaches it only as the lunge completes.
                float distance = runtime.SwingStartOffset + Values.thrustLength - 0.3f;
                target.transform.position = Vector2.right * distance;
                Start(runtime, target, CrayonMeleeAction.Thrust);
                Require(runtime.ComboPoseIndex == 4 && runtime.CurrentMeleeAction == CrayonMeleeAction.Thrust,
                    "The thrust starts on its frame 0.");
                LineRenderer line = GameObject.Find("Crayon Hero Sword Swing Hitbox").GetComponent<LineRenderer>();
                Require(Mathf.Abs(Vector2.Distance(line.GetPosition(0), line.GetPosition(1)) - Values.thrustLength) < 0.01f &&
                        Mathf.Approximately(line.startWidth, Values.thrustWidth),
                    "The thrust warns its own 3.4 x 1.2 range; the lunge adds no reach.");
                Tick(runtime, 0f, runtime.SwingWindup - 0.02f);
                Require(runtime.ComboPoseIndex == 5, "The thrust's feet leave the ground (frame 1) before it lunges.");
                float before = health.CurrentHealth;
                Vector2 start = MovePosition(runtime);
                Tick(runtime, runtime.SwingWindup - 0.02f, runtime.SwingWindup + 0.01f);
                Require(runtime.IsMeleeLunging && runtime.ComboPoseIndex == 6,
                    "The thrust holds frame 2 while lunging.");
                Tick(runtime, runtime.SwingWindup + 0.01f, runtime.SwingWindup + Values.thrustAdvanceDuration - 0.02f);
                Require(runtime.ComboPoseIndex == 6 && health.CurrentHealth < before,
                    "The lunging thrust hits during frame 2.");
                float afterHit = health.CurrentHealth;
                Tick(runtime, runtime.SwingWindup + Values.thrustAdvanceDuration - 0.02f,
                    runtime.SwingWindup + Values.thrustAdvanceDuration + 0.05f);
                Require(!runtime.IsMeleeLunging && runtime.ComboPoseIndex == 7 &&
                        Mathf.Approximately(health.CurrentHealth, afterHit),
                    "The thrust brakes on frame 3 and hits only once.");
                float travelled = Vector2.Distance(runtime.MeleeAdvanceStart, runtime.MeleeAdvanceEnd);
                Require(travelled > Values.advanceDistance * 0.5f && travelled <= Values.advanceDistance + 0.01f,
                    $"A single thrust lunges up to {Values.advanceDistance} ({travelled:0.00}).");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateChaseFallback()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                float keep = (runtime.SwingTriggerRange + runtime.ThrustTriggerRange) * 0.5f;
                target.transform.position = Vector2.right * keep;
                runtime.BeginCombat(target.transform, 11, 0f);
                runtime.OnPatternStateChanged(BossActionState.Active, Melee, 2.2f);
                runtime.ForceNextMeleeActions(CrayonMeleeAction.Swing);
                Require(runtime.TryExecute(Melee), "The melee combo must start.");
                for (float time = Step; time < Values.chaseFallback - 0.05f; time += Step)
                {
                    // The player keeps out of swing reach.
                    target.transform.position = MovePosition(runtime) + Vector2.right * keep;
                    runtime.TickPattern(BossActionState.Active, Melee, time);
                    Require(runtime.IsMeleeChasing, "A swing waits for its reach while the player keeps away.");
                }
                for (float time = Values.chaseFallback - 0.05f; time < Values.chaseFallback + 0.1f; time += Step)
                {
                    target.transform.position = MovePosition(runtime) + Vector2.right * keep;
                    runtime.TickPattern(BossActionState.Active, Melee, time);
                }
                Require(runtime.HasMeleeAction && runtime.CurrentMeleeAction == CrayonMeleeAction.Thrust,
                    "After 1.2s of chasing, a player within thrust reach gets a thrust.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateChainedLungeAndWarning()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Health health = target.GetComponent<Health>();
                target.transform.position = Vector2.right * (runtime.SwingStartOffset + 1f);
                Start(runtime, target, CrayonMeleeAction.Swing, CrayonMeleeAction.HorizontalSlash);
                float time = 0f;
                TickUntil(runtime, ref time, () => !runtime.HasMeleeAction, "the first action's end");
                Require(runtime.CompletedMeleeActions == 1 && !runtime.IsMeleeComboDone,
                    "Between actions the hero waits out the gap.");
                float gapStarted = time;
                // The player steps out past the slash's range (beyond the gap's and the windup's creep at the slowed
                // speed): the lunge adds no reach. It goes to the left, where the fallback arena leaves room to lunge.
                float creep = runtime.CurrentApproachSpeed * runtime.SwingMoveSpeedMultiplier * (Values.actionGap + 0.3f);
                target.transform.position = MovePosition(runtime) +
                                            Vector2.left * (runtime.SwingStartOffset + Values.horizontalSlashLength +
                                                             creep + 0.5f);
                health.ResetHealth();
                TickUntil(runtime, ref time, () => runtime.HasMeleeAction, "the chained slash");
                Require(runtime.CurrentMeleeAction == CrayonMeleeAction.HorizontalSlash &&
                        Mathf.Abs(time - gapStarted - Values.actionGap) <= Step + 0.001f,
                    "The chained slash starts after the 0.2s gap.");
                LineRenderer line = GameObject.Find("Crayon Hero Sword Swing Hitbox").GetComponent<LineRenderer>();
                Require(Mathf.Abs(Vector2.Distance(line.GetPosition(0), line.GetPosition(1)) -
                                  Values.horizontalSlashLength) < 0.01f,
                    "A chained action warns only its own range.");
                float before = health.CurrentHealth;
                TickUntil(runtime, ref time, () => runtime.IsMeleeLunging, "the chained lunge");
                Require(Mathf.Approximately(health.CurrentHealth, before),
                    "A chained slash lunges during its strike frame and hits where it arrives.");
                TickUntil(runtime, ref time, () => !runtime.IsMeleeLunging, "the lunge's end");
                Require(Mathf.Approximately(health.CurrentHealth, before) && runtime.CompletedMeleeActions == 2 &&
                        Vector2.Distance(runtime.MeleeAdvanceStart, runtime.MeleeAdvanceEnd) > Values.advanceDistance * 0.9f,
                    "The chained slash lunges but does not reach a player beyond its own range.");
                TickUntil(runtime, ref time, () => runtime.IsMeleeComboDone, "the combo's end");
                Require(runtime.ChainedMeleeActions == 1, "The forced two-action combo ends after its second action.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateLungeStopsAtPlayer()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                CircleCollider2D body = target.AddComponent<CircleCollider2D>();
                body.radius = 0.3f;
                // Already touching: the stop distance leaves no room to lunge.
                float stop = BossTargetSpacing.ResolveStopDistance(root, target.transform);
                target.transform.position = Vector2.right * (stop + 0.2f);
                Start(runtime, target, CrayonMeleeAction.Thrust);
                Tick(runtime, 0f, runtime.SwingWindup + Values.thrustAdvanceDuration + 0.05f);
                Vector2 position = MovePosition(runtime);
                Require(Vector2.Distance(position, target.transform.position) >= stop - 0.05f,
                    "The lunge stops in front of the player's body.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateRandomChains()
        {
            foreach (bool golden in new[] { false, true })
            {
                var lengths = new int[4];
                const int Runs = 160;
                for (int run = 0; run < Runs; run++)
                {
                    GameObject root = Create(out var runtime, out GameObject target);
                    try
                    {
                        if (golden) Set(root.GetComponent<BossController>(), "currentPhase", 2);
                        target.transform.position = Vector2.right * (runtime.SwingStartOffset + 0.6f);
                        runtime.BeginCombat(target.transform, 1000 + run * 7919, 0f);
                        runtime.OnPatternStateChanged(BossActionState.Active, Melee, 2.2f);
                        runtime.TryExecute(Melee);
                        float time = 0f;
                        while (!runtime.IsMeleeComboDone && time < 4f)
                        {
                            time += Step;
                            target.GetComponent<Health>().ResetHealth();
                            runtime.TickPattern(BossActionState.Active, Melee, time);
                        }
                        Require(runtime.IsMeleeComboDone, "A combo next to the player must end on its own.");
                        lengths[Mathf.Min(3, runtime.CompletedMeleeActions)]++;
                    }
                    finally { Destroy(root, target); }
                }
                int max = golden ? Values.goldenMaxActions : Values.maxActions;
                Require(lengths.Skip(max + 1).Sum() == 0 && lengths[0] == 0,
                    $"Combos run 1 to {max} actions ({string.Join("/", lengths)}).");
                float chained = (Runs - lengths[1]) / (float)Runs;
                float second = golden ? Values.goldenSecondActionChance : Values.secondActionChance;
                Require(chained > second - 0.15f && chained < second + 0.15f,
                    $"About {second:P0} of combos chain a second action ({chained:P0}).");
                Require(lengths[3] > 0, "Combos sometimes reach a third action.");
            }
        }

        private static void ValidateRecoveryGrowsWithChain()
        {
            foreach (int count in new[] { 1, 3 })
            {
                GameObject root = Create(out var runtime, out GameObject target);
                try
                {
                    BossController boss = root.GetComponent<BossController>();
                    target.transform.position = Vector2.right * (runtime.SwingStartOffset + 0.6f);
                    boss.BeginCombat(target.transform, 5, 0f);
                    runtime.ForceNextMeleeActions(Enumerable.Repeat(CrayonMeleeAction.Swing, count).ToArray());
                    Require(boss.ForcePattern(BossPattern5Setup.PatternId, 0f), "The test room must start the combo.");
                    float time = 0f, enteredRecovery = -1f;
                    while (time < 6f)
                    {
                        time += Step;
                        boss.TickBehavior(time);
                        if (boss.State == BossActionState.Recovery) { enteredRecovery = time; break; }
                    }
                    Require(enteredRecovery > 0f, "The combo must reach its recovery.");
                    float recovery = boss.StateEndsAt - enteredRecovery;
                    float baseRecovery = boss.Patterns.Single(item => item.PatternId == BossPattern5Setup.PatternId)
                        .RecoveryDuration;
                    float expected = baseRecovery + (count - 1) * Values.recoveryPerChainedAction;
                    Require(Mathf.Abs(recovery - expected) < Step + 0.001f,
                        $"After {count} action(s) the recovery is {expected:0.00}s ({recovery:0.00}).");
                }
                finally { Destroy(root, target); }
            }
        }

        private static void ValidateStunDropsCombo()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                target.transform.position = Vector2.right * (runtime.SwingStartOffset + Values.thrustLength);
                Start(runtime, target, CrayonMeleeAction.Thrust, CrayonMeleeAction.Swing);
                Tick(runtime, 0f, runtime.SwingWindup + 0.1f);
                Require(runtime.IsMeleeLunging, "The thrust must be lunging before the stun.");
                runtime.OnPatternStateChanged(BossActionState.Idle, BossPatternExecution.SignalOnly, float.PositiveInfinity);
                Require(!runtime.HasMeleeAction && !runtime.IsMeleeLunging && runtime.ComboPoseIndex == -1 &&
                        runtime.AttackPoseIndex == -1 && !runtime.AttackHitboxVisible && runtime.CompletedMeleeActions == 0,
                    "A stun drops the combo, its lunge, frames and warning.");
            }
            finally { Destroy(root, target); }
        }

        private static void ValidateSkillGate()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                var skills = new[]
                {
                    BossPatternExecution.CrayonHeroLeapPlunge, BossPatternExecution.CrayonHeroLeapWhirlwind,
                };
                target.transform.position = Vector2.right * (runtime.SwingStartOffset + 0.6f);
                runtime.BeginCombat(target.transform, 3, 0f);
                Require(skills.All(skill => !runtime.CanSelect(skill)), "A fight opens with combos before any skill.");
                float time = 0f;
                for (int combo = 0; combo < Values.combosBeforeSkill; combo++)
                {
                    Require(skills.All(skill => !runtime.CanSelect(skill)),
                        $"Skills wait for {Values.combosBeforeSkill} combos ({combo} so far).");
                    RunCombo(runtime, ref time);
                }
                Require(runtime.CombosSinceSkill == Values.combosBeforeSkill &&
                        skills.All(skill => runtime.CanSelect(skill)),
                    "Skills open after the combos once the shared cooldown is over.");
                // A skill starts, then a stun cuts it short: its cooldown counts from there.
                runtime.OnPatternStateChanged(BossActionState.Telegraph, BossPatternExecution.CrayonHeroLeapPlunge,
                    time + 0.3f);
                Require(runtime.CombosSinceSkill == 0 && skills.All(skill => !runtime.CanSelect(skill)),
                    "A skill resets the combo count and closes the gate.");
                runtime.OnPatternStateChanged(BossActionState.Idle, BossPatternExecution.SignalOnly, float.PositiveInfinity);
                Require(Mathf.Abs(runtime.SkillReadyAt - (time + Values.skillCooldown)) < 0.001f,
                    "The shared cooldown starts when the skill ends.");
                for (int combo = 0; combo < Values.combosBeforeSkill; combo++) RunCombo(runtime, ref time);
                Require(time < runtime.SkillReadyAt || skills.All(skill => runtime.CanSelect(skill)),
                    "Only the cooldown may still hold the skills after the combos.");
                runtime.TickPattern(BossActionState.Idle, BossPatternExecution.SignalOnly, runtime.SkillReadyAt + 0.01f);
                Require(skills.All(skill => runtime.CanSelect(skill)), "Skills open again after the cooldown.");
                Require(!runtime.CanSelect(BossPatternExecution.CrayonHeroMapSlash) ||
                        runtime.IsSkillGateOpen, "The map slash is gated like the leaps.");
            }
            finally { Destroy(root, target); }
        }

        // 2026-12-06 user: the direction is fixed as the windup starts; the hero still creeps on, only along it.
        private static void ValidatePathLockedAtWindup()
        {
            foreach (CrayonMeleeAction action in Enum.GetValues(typeof(CrayonMeleeAction)))
            {
                GameObject root = Create(out var runtime, out GameObject target);
                try
                {
                    Health health = target.GetComponent<Health>();
                    target.transform.position = Vector2.right * (runtime.SwingStartOffset + 0.6f);
                    Start(runtime, target, action);
                    Vector2 direction = runtime.LockedDirection, origin = MovePosition(runtime);
                    LineRenderer line = GameObject.Find("Crayon Hero Sword Swing Hitbox").GetComponent<LineRenderer>();
                    Vector3 lineStart = line.GetPosition(0), lineEnd = line.GetPosition(1);
                    // The player steps out to the side, out of the box.
                    target.transform.position = origin + Vector2.up * (runtime.MeleeWidth(action) * 0.5f + 1.5f);
                    float before = health.CurrentHealth;
                    float time = 0f;
                    while (runtime.HasMeleeAction && runtime.IsSwingPreparing && time < 1f)
                    {
                        time += Step;
                        runtime.TickPattern(BossActionState.Active, Melee, time);
                        if (!runtime.IsSwingPreparing) break;
                        Vector2 moved = MovePosition(runtime) - origin;
                    Vector2 drawn = line.GetPosition(1) - line.GetPosition(0);
                    Require(runtime.LockedDirection == direction &&
                            Mathf.Abs(moved.x * direction.y - moved.y * direction.x) < 0.001f &&
                            Vector2.Dot(moved, direction) >= -0.001f &&
                            Vector2.Dot(drawn.normalized, ((Vector2)(lineEnd - lineStart)).normalized) > 0.99999f &&
                            Vector2.Distance(line.GetPosition(0), runtime.MeleeWarningOrigin +
                                                                  direction * runtime.SwingStartOffset) < 0.001f,
                        $"The {action} must keep its direction through the windup, creeping only along it with its warning.");
                    }
                    Require(Vector2.Dot(MovePosition(runtime) - origin, direction) > 0.1f,
                        $"The {action} keeps creeping on along its line during the windup.");
                    Tick(runtime, time, time + 0.5f);
                    Require(runtime.LockedDirection == direction && Mathf.Approximately(health.CurrentHealth, before),
                        $"A player who left the fixed {action} path must not be hit.");
                }
                finally { Destroy(root, target); }
            }
        }

        // One combo that strikes, through its recovery.
        private static void RunCombo(CrayonHeroBossPatternRuntime runtime, ref float time)
        {
            runtime.OnPatternStateChanged(BossActionState.Telegraph, Melee, time + 0.05f);
            runtime.OnPatternStateChanged(BossActionState.Active, Melee, time + 2.2f);
            runtime.ForceNextMeleeActions(CrayonMeleeAction.Swing);
            runtime.TryExecute(Melee);
            TickUntil(runtime, ref time, () => runtime.IsMeleeComboDone, "a gate combo's end");
            runtime.OnPatternStateChanged(BossActionState.Recovery, Melee, time + 0.2f);
        }

        // The sweep sheet is stretched across the attack to cover the hit box's width, taller than its own shape.
        private static void ValidateSlashLightFitsBox()
        {
            GameObject root = Create(out var runtime, out GameObject target);
            try
            {
                Vector2 size = runtime.ResolveSlashLightSize(runtime.SwingStartOffset);
                Require(size.y >= Values.horizontalSlashWidth - 0.001f,
                    "The slash light must span the hit box's width across the attack.");
                Require(size.x >= runtime.SwingStartOffset + Values.horizontalSlashLength,
                    "The slash light must reach the hit box's far end.");
                Require(size.y > size.x / (512f / 192f) * 1.5f, "The slash light is stretched tall, not the sheet's thin shape.");
            }
            finally { Destroy(root, target); }
        }

        // Starts the combo in its Active state with the given actions; the first tick at 0 begins a reachable first one.
        private static void Start(CrayonHeroBossPatternRuntime runtime, GameObject target,
            params CrayonMeleeAction[] actions)
        {
            runtime.BeginCombat(target.transform, 7, 0f);
            runtime.OnPatternStateChanged(BossActionState.Active, Melee, 2.2f);
            runtime.ForceNextMeleeActions(actions);
            Require(runtime.TryExecute(Melee), "The melee combo must start.");
            runtime.TickPattern(BossActionState.Active, Melee, 0f);
            Require(runtime.HasMeleeAction, $"A player in reach must start the {actions[0]} at once.");
        }

        private static void Tick(CrayonHeroBossPatternRuntime runtime, float from, float to)
        {
            for (float time = from + Step; time < to; time += Step)
                runtime.TickPattern(BossActionState.Active, Melee, time);
            runtime.TickPattern(BossActionState.Active, Melee, to);
        }

        // Moves are queued on the kinematic body; in the Editor no physics step applies them.
        private static Vector2 MovePosition(CrayonHeroBossPatternRuntime runtime) =>
            (Vector2)runtime.GetType().GetProperty("CurrentMovePosition", Private).GetValue(runtime);

        // Ticks on until the condition holds; fails past the limit.
        private static void TickUntil(CrayonHeroBossPatternRuntime runtime, ref float time, Func<bool> condition,
            string waitingFor, float limit = 3f)
        {
            float end = time + limit;
            while (!condition())
            {
                if (time > end) throw new InvalidOperationException("Boss-Pattern-5: timed out waiting for " + waitingFor);
                time += Step;
                runtime.TickPattern(BossActionState.Active, Melee, time);
            }
        }

        private static GameObject Create(out CrayonHeroBossPatternRuntime runtime, out GameObject target)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Week15Boss3Setup.BossPrefabPath);
            GameObject root = UnityEngine.Object.Instantiate(prefab);
            root.transform.position = Vector3.zero;
            runtime = root.GetComponent<CrayonHeroBossPatternRuntime>();
            runtime.ConfigureMeleeCombo(BossPattern5Setup.CreateSettings());
            Call(root.GetComponent<Health>(), "Awake");
            Call(root.GetComponent<BossController>(), "Awake");
            Call(runtime, "Awake");
            target = new GameObject("Boss-Pattern-5 target");
            target.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            Health health = target.AddComponent<Health>();
            Set(health, "maxHealth", 100f);
            target.AddComponent<PlayerMovement>();
            Call(health, "Awake");
            health.ResetHealth();
            return root;
        }

        private static void Destroy(GameObject root, GameObject target)
        {
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(target);
            foreach (GameObject leftover in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None)
                         .Where(item => item != null && item.name == "Crayon Hero Sword Swing Hitbox"))
                UnityEngine.Object.DestroyImmediate(leftover);
        }

        private static void Call(object instance, string method, params object[] arguments) =>
            instance.GetType().GetMethod(method, Private).Invoke(instance, arguments);

        private static void Set(object instance, string field, object value) =>
            instance.GetType().GetField(field, Private).SetValue(instance, value);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Boss-Pattern-5: " + message);
        }
    }
}
