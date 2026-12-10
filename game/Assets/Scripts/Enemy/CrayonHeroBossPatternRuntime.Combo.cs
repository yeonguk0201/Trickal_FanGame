using System;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    public enum CrayonMeleeAction { Swing, HorizontalSlash, Thrust }

    // Boss-Pattern-5 (37번 §7) start values, tuned in Play.
    [Serializable]
    public sealed class CrayonMeleeComboSettings
    {
        // Ranges: length runs along the attack, width across it. The swing keeps the runtime's swingRange/swingWidth.
        // 2026-12-07 boss test room Play (user): slash length x0.75 and width x1.25, thrust length x1.5 and
        // width x1.05 from 2.35 x 5 and 3.4 x 1.6.
        [Min(0.1f)] public float horizontalSlashLength = 1.7625f;
        [Min(0.1f)] public float horizontalSlashWidth = 6.25f;
        [Min(0.1f)] public float thrustLength = 5.1f;
        [Min(0.1f)] public float thrustWidth = 1.68f;
        // 2026-12-06 Play feedback: the horizontal slash and the thrust hit half a heart (one unit) below the
        // swing's tier damage; the vertical swing keeps it. Never below the one-heart enemy minimum.
        [Min(0)] public int slashThrustDamageReductionUnits = 1;
        // Chained actions, and every thrust, step forward this far (half the swing's range length).
        [Min(0f)] public float advanceDistance = 1.2f;
        // Thrust frame 2 is held while the hero lunges; it hits only during it.
        [Min(0.05f)] public float thrustAdvanceDuration = 0.3f;
        // A chained swing or slash lunges during its strike frame and hits where it ends.
        [Min(0.02f)] public float strikeAdvanceDuration = 0.12f;
        // Past this much chasing, a player within thrust reach gets a thrust instead of the action waited for.
        [Min(0f)] public float chaseFallback = 1.2f;
        // First-action weights by distance (§7.5): near = within swing recognition, middle = up to thrust recognition.
        public int nearSwingWeight = 50, nearSlashWeight = 40, nearThrustWeight = 10;
        public int middleSlashWeight = 30, middleThrustWeight = 70;
        // Chain (§7.6). 2026-12-06 Play feedback (three hits were rare): phase one also reaches three, odds raised
        // from 45% / 25% (golden only).
        [Min(1)] public int maxActions = 3;
        [Min(1)] public int goldenMaxActions = 3;
        [Range(0f, 1f)] public float secondActionChance = 0.6f;
        [Range(0f, 1f)] public float thirdActionChance = 0.4f;
        [Range(0f, 1f)] public float goldenSecondActionChance = 0.7f;
        [Range(0f, 1f)] public float goldenThirdActionChance = 0.5f;
        [Min(0f)] public float actionGap = 0.2f;
        [Min(0f)] public float goldenActionGap = 0.15f;
        // An action already used in this combo has its weight multiplied by this.
        [Range(0f, 1f)] public float usedActionWeight = 0.6f;
        // Added to the pattern's recovery for each chained action, so the opening comes after the last one.
        [Min(0f)] public float recoveryPerChainedAction = 0.15f;
        // 2026-12-06 Play feedback: the combo is the basic attack, the leaps and the map slash are skills. A skill
        // needs this many combos (that struck) since the last skill, and the skills share a cooldown from one's end.
        [Min(0)] public int combosBeforeSkill = 2;
        [Min(0f)] public float skillCooldown = 6f;
        [Min(0f)] public float goldenSkillCooldown = 5f;
        // The horizontal sweep sheet is stretched across the attack to this height (2026-12-06 user: a tall cut
        // rather than the sheet's own thin shape), the hit box's width by default.
        [Min(0.1f)] public float slashLightHeight = 6.25f;
        // Along the attack, the sweep spans this share of the body gap plus the slash's length.
        [Min(0.1f)] public float slashLightLengthScale = 1.3f;

        public CrayonMeleeComboSettings Clone() => (CrayonMeleeComboSettings)MemberwiseClone();
    }

    // Boss-Pattern-5 (37번 §7): the approach swing pattern became the melee combo. The hero chases, picks its first
    // action by distance (swing, horizontal slash or thrust) and may chain more (two in phase one, three golden).
    // Chained actions and every thrust lunge forward; their warning covers the start spot to the far end, and the
    // body passes through the player while lunging. A stun drops the combo (Stun-1 chooses a new pattern).
    public sealed partial class CrayonHeroBossPatternRuntime
    {
        private enum MeleeStage { None, Chase, Windup, Strike, FollowThrough, Gap, Done }

        [Header("Melee combo")]
        [SerializeField] private CrayonMeleeComboSettings melee = new CrayonMeleeComboSettings();

        // Swing poses 2 and 3 after a strike that does not lunge (CrayonHeroAttackAnimationVerification timing).
        private const float SwingStrikePose = 0.08f, SwingFollowPose = 0.12f;
        private const float SlashStrikePose = 0.11f, SlashFollowPose = 0.11f;
        private const float ThrustFollowPose = 0.15f;
        // Windup frame 1 (slash: sword drawn back, thrust: feet leaving) shows for the windup's last part.
        private const float WindupSecondPose = 0.1f;

        private MeleeStage meleeStage;
        // Where the hero is during the windup (it creeps along the locked direction): the warning's base.
        private Vector2 meleeWarningOrigin;
        public Vector2 MeleeWarningOrigin => meleeWarningOrigin;
        private CrayonMeleeAction meleeAction;
        private bool meleePending;
        private CrayonMeleeAction pendingMeleeAction;
        private float meleeChaseStartedAt;
        private float meleeStageEndsAt;
        private int meleeActionsDone;
        private readonly int[] meleeActionUses = new int[3];
        private bool meleeAdvancing;
        private bool meleeHitApplied;
        private Vector2 meleeAdvanceStart, meleeAdvanceEnd;
        private float meleeAdvanceStartedAt, meleeAdvanceDuration;
        private CrayonMeleeAction[] forcedMeleeActions;
        private CrayonMeleeAction[] activeForcedMeleeActions;
        private int comboPoseIndex = -1;

        // Slash 0..3, thrust 4..7 (BossMovementAnimator combo frames). The swing keeps AttackPoseIndex 0..3.
        public int ComboPoseIndex => comboPoseIndex;
        public CrayonMeleeComboSettings MeleeCombo => melee;
        public bool HasMeleeAction => meleeStage is MeleeStage.Windup or MeleeStage.Strike or MeleeStage.FollowThrough;
        public CrayonMeleeAction CurrentMeleeAction => meleeAction;
        public int CompletedMeleeActions => meleeActionsDone;
        // Chained actions after the first, for the recovery bonus.
        public int ChainedMeleeActions => Mathf.Max(0, meleeActionsDone - 1);
        public bool IsMeleeLunging => meleeStage == MeleeStage.Strike && meleeAdvancing;
        public bool IsMeleeComboDone => meleeStage == MeleeStage.Done;
        public bool IsMeleeChasing => meleeStage == MeleeStage.Chase;
        public Vector2 MeleeAdvanceStart => meleeAdvanceStart;
        public Vector2 MeleeAdvanceEnd => meleeAdvanceEnd;
        public int CurrentMeleeMaxActions => IsGolden ? melee.goldenMaxActions : melee.maxActions;
        public float CurrentMeleeActionGap => IsGolden ? melee.goldenActionGap : melee.actionGap;
        public float SlashTriggerRange =>
            (SwingStartOffset + MeleeLength(CrayonMeleeAction.HorizontalSlash)) * swingRecognitionMultiplier;
        // Lunging does not add reach (2026-12-06), so the thrust is recognized by its own length too.
        public float ThrustTriggerRange =>
            (SwingStartOffset + MeleeLength(CrayonMeleeAction.Thrust)) * swingRecognitionMultiplier;

        // Boss test room: per-action scales on the hit box (and its warning and recognition), 1 everywhere else.
        private readonly Vector2[] testMeleeHitboxScales = { Vector2.one, Vector2.one, Vector2.one };
        // Boss test room: every combo action is this one and the combo is the only pattern picked. Null = off.
        private CrayonMeleeAction? testLockedMeleeAction;

        public CrayonMeleeAction? TestLockedMeleeAction => testLockedMeleeAction;
        public void SetTestLockedMeleeAction(CrayonMeleeAction? action) => testLockedMeleeAction = action;
        // x = length (along the attack), y = width (across it).
        public Vector2 TestMeleeHitboxScale(CrayonMeleeAction action) => testMeleeHitboxScales[(int)action];
        public void SetTestMeleeHitboxScale(CrayonMeleeAction action, float lengthScale, float widthScale) =>
            testMeleeHitboxScales[(int)action] = new Vector2(Mathf.Max(0.1f, lengthScale), Mathf.Max(0.1f, widthScale));

        public void ConfigureMeleeCombo(CrayonMeleeComboSettings settings) =>
            melee = settings != null ? settings.Clone() : new CrayonMeleeComboSettings();

        // Development and verification: the next melee pattern uses exactly these actions in order (first one
        // still waits for its reach), with no chain roll.
        public void ForceNextMeleeActions(params CrayonMeleeAction[] actions) =>
            forcedMeleeActions = actions != null && actions.Length > 0 ? (CrayonMeleeAction[])actions.Clone() : null;

        public float MeleeLength(CrayonMeleeAction action) => testMeleeHitboxScales[(int)action].x * action switch
        {
            CrayonMeleeAction.HorizontalSlash => melee.horizontalSlashLength,
            CrayonMeleeAction.Thrust => melee.thrustLength,
            _ => swingRange,
        };

        public float MeleeWidth(CrayonMeleeAction action) => testMeleeHitboxScales[(int)action].y * action switch
        {
            CrayonMeleeAction.HorizontalSlash => melee.horizontalSlashWidth,
            CrayonMeleeAction.Thrust => melee.thrustWidth,
            _ => swingWidth,
        };

        public float MeleeTriggerRange(CrayonMeleeAction action) => action switch
        {
            CrayonMeleeAction.HorizontalSlash => SlashTriggerRange,
            CrayonMeleeAction.Thrust => ThrustTriggerRange,
            _ => SwingTriggerRange,
        };

        // Chained actions and every thrust lunge (§7.2).
        public bool MeleeActionAdvances(CrayonMeleeAction action, int index) =>
            index > 0 || action == CrayonMeleeAction.Thrust;

        // §7.5 weights for a distance; all zero when the player is beyond thrust recognition (the dash's job).
        public void ResolveMeleeWeights(float distance, int[] weights)
        {
            if (distance <= SwingTriggerRange)
            {
                weights[0] = melee.nearSwingWeight;
                weights[1] = melee.nearSlashWeight;
                weights[2] = melee.nearThrustWeight;
            }
            else if (distance <= ThrustTriggerRange)
            {
                weights[0] = 0;
                weights[1] = melee.middleSlashWeight;
                weights[2] = melee.middleThrustWeight;
            }
            else weights[0] = weights[1] = weights[2] = 0;
        }

        // Picks by distance; used actions weigh usedActionWeight per use. `random` gives 0 <= value < maximum.
        public static bool PickMeleeAction(int[] weights, int[] uses, float usedWeight, Func<int, int> random,
            out CrayonMeleeAction action)
        {
            action = CrayonMeleeAction.Swing;
            var scaled = new int[3];
            int total = 0;
            for (int index = 0; index < 3; index++)
            {
                scaled[index] = Mathf.RoundToInt(Mathf.Max(0, weights[index]) * 100f *
                                                 Mathf.Pow(usedWeight, uses != null ? uses[index] : 0));
                total += scaled[index];
            }
            if (total <= 0) return false;
            int roll = random(total);
            for (int index = 0; index < 3; index++)
            {
                if (roll < scaled[index]) { action = (CrayonMeleeAction)index; return true; }
                roll -= scaled[index];
            }
            action = CrayonMeleeAction.Thrust;
            return true;
        }

        private bool TryPickMeleeAction(out CrayonMeleeAction action)
        {
            action = CrayonMeleeAction.Swing;
            if (target == null) return false;
            if (testLockedMeleeAction.HasValue)
            {
                action = testLockedMeleeAction.Value;
                return true;
            }
            var weights = new int[3];
            ResolveMeleeWeights(Vector2.Distance(CurrentMovePosition, target.position), weights);
            return PickMeleeAction(weights, meleeActionUses, melee.usedActionWeight, NextRandom, out action);
        }

        private void BeginMeleeCombo(float now)
        {
            ResetSwingState();
            activeForcedMeleeActions = forcedMeleeActions;
            forcedMeleeActions = null;
            meleeStage = MeleeStage.Chase;
            meleeChaseStartedAt = now;
            if (activeForcedMeleeActions != null)
            {
                meleePending = true;
                pendingMeleeAction = activeForcedMeleeActions[0];
            }
        }

        private void TickMeleeCombo(float now, float deltaTime)
        {
            switch (meleeStage)
            {
                case MeleeStage.Chase:
                    TickMeleeChase(now, deltaTime);
                    break;
                case MeleeStage.Windup:
                    TickMeleeWindup(now, deltaTime);
                    break;
                case MeleeStage.Strike:
                    TickMeleeStrike(now);
                    break;
                case MeleeStage.FollowThrough:
                    TickMeleeFollowThrough(now, deltaTime);
                    break;
                case MeleeStage.Gap:
                    MoveTowardTarget(deltaTime, swingMoveSpeedMultiplier);
                    if (now >= meleeStageEndsAt) BeginMeleeAction(pendingMeleeAction, now);
                    break;
            }
        }

        // Chases at full speed; the first action is picked when the player first comes within thrust recognition.
        private void TickMeleeChase(float now, float deltaTime)
        {
            if (target == null) return;
            MoveTowardTarget(deltaTime, 1f);
            float distance = Vector2.Distance(CurrentMovePosition, target.position);
            if (!meleePending)
            {
                if (!TryPickMeleeAction(out pendingMeleeAction)) return;
                meleePending = true;
            }
            if (distance <= MeleeTriggerRange(pendingMeleeAction))
                BeginMeleeAction(pendingMeleeAction, now);
            else if (!testLockedMeleeAction.HasValue && now - meleeChaseStartedAt >= melee.chaseFallback &&
                     distance <= ThrustTriggerRange)
                BeginMeleeAction(CrayonMeleeAction.Thrust, now);
        }

        private void BeginMeleeAction(CrayonMeleeAction action, float now)
        {
            // The combo's length is not known ahead, so it ends the Active state itself.
            if (meleeActionsDone == 0) boss?.SynchronizeActiveEndTime(float.PositiveInfinity);
            meleeAction = action;
            meleePending = false;
            meleeStage = MeleeStage.Windup;
            meleeStageEndsAt = now + swingWindup;
            meleeHitApplied = false;
            meleeAdvancing = false;
            swingPreparing = true;
            // The direction is fixed as the windup starts (2026-12-06 user): the hero keeps creeping on, but only along
            // that line, and its warning moves with it without turning.
            meleeWarningOrigin = CurrentMovePosition;
            Vector2 aim = target != null ? (Vector2)target.position - meleeWarningOrigin : Vector2.zero;
            if (aim.sqrMagnitude > 0.001f) lockedDirection = aim.normalized;
            swingDirectionLocked = true;
            ApplyMeleeWindupPose(now);
            ShowSwingTelegraph();
            if (swingWarning != null) swingWarning.SetTiming(swingWindup, swingWindup, true);
        }

        private void ApplyMeleeWindupPose(float now)
        {
            bool late = meleeAction == CrayonMeleeAction.Swing
                ? now >= meleeStageEndsAt - swingWindup * 0.5f
                : now >= meleeStageEndsAt - WindupSecondPose;
            int pose = late ? 1 : 0;
            if (meleeAction == CrayonMeleeAction.Swing) { attackPoseIndex = pose; comboPoseIndex = -1; }
            else { attackPoseIndex = -1; comboPoseIndex = ComboPoseBase(meleeAction) + pose; }
        }

        private static int ComboPoseBase(CrayonMeleeAction action) => action == CrayonMeleeAction.Thrust ? 4 : 0;

        private void SetMeleeStrikePose(int pose)
        {
            if (meleeAction == CrayonMeleeAction.Swing) { attackPoseIndex = pose; comboPoseIndex = -1; }
            else { attackPoseIndex = -1; comboPoseIndex = ComboPoseBase(meleeAction) + pose; }
        }

        private void TickMeleeWindup(float now, float deltaTime)
        {
            float step = CurrentApproachSpeed * swingMoveSpeedMultiplier * EnemyStatusEffects.MoveSpeedMultiplierOf(this) *
                         deltaTime;
            if (step > 0f)
            {
                Vector2 next = ResolveMeleeStepEnd(CurrentMovePosition, step);
                if ((next - CurrentMovePosition).sqrMagnitude > 0.000001f) QueueMove(next);
            }
            meleeWarningOrigin = CurrentMovePosition;
            UpdateSwingTelegraphPositions();
            if (swingWarning != null)
                swingWarning.SetTiming(meleeStageEndsAt - now, swingWindup, swingDirectionLocked);
            if (now < meleeStageEndsAt)
            {
                ApplyMeleeWindupPose(now);
                return;
            }
            BeginMeleeStrike(now);
        }

        private void BeginMeleeStrike(float now)
        {
            swingPreparing = false;
            swingDirectionLocked = false;
            ClearTelegraph();
            meleeActionUses[(int)meleeAction]++;
            int index = meleeActionsDone++;
            meleeAdvanceStart = CurrentMovePosition;
            meleeAdvanceEnd = meleeAdvanceStart;
            meleeAdvancing = MeleeActionAdvances(meleeAction, index);
            SetMeleeStrikePose(2);
            attackFollowThroughStartedAt = now;
            PlayMeleeEffect();
            CombatSfx.Play(CombatSfxCue.BossSwordSwing);
            if (!meleeAdvancing)
            {
                // From the warning's base, where the windup's creep ended.
                ResolveMeleeHit(meleeWarningOrigin, 0f);
                BeginMeleeFollowThrough(now, meleeAction == CrayonMeleeAction.Swing ? SwingStrikePose : SlashStrikePose,
                    meleeAction == CrayonMeleeAction.Swing ? SwingFollowPose : SlashFollowPose);
                return;
            }
            meleeAdvanceEnd = ResolveMeleeAdvanceEnd(meleeAdvanceStart);
            meleeAdvanceStartedAt = now;
            meleeAdvanceDuration = meleeAction == CrayonMeleeAction.Thrust
                ? melee.thrustAdvanceDuration : melee.strikeAdvanceDuration;
            meleeStage = MeleeStage.Strike;
            meleeStageEndsAt = now + meleeAdvanceDuration;
            SetPlayerCollisionIgnored();
            if (meleeAction == CrayonMeleeAction.Thrust) ResolveMeleeHit(meleeAdvanceStart, 0f);
        }

        private void TickMeleeStrike(float now)
        {
            float progress = Mathf.Clamp01((now - meleeAdvanceStartedAt) / Mathf.Max(0.001f, meleeAdvanceDuration));
            Vector2 next = Vector2.Lerp(meleeAdvanceStart, meleeAdvanceEnd, progress);
            QueueMove(next);
            float travelled = Vector2.Distance(meleeAdvanceStart, next);
            // A thrust's blade reaches further as it lunges; a lunging swing or slash hits once it arrives.
            if (meleeAction == CrayonMeleeAction.Thrust) ResolveMeleeHit(meleeAdvanceStart, travelled);
            if (now < meleeStageEndsAt) return;
            if (meleeAction != CrayonMeleeAction.Thrust) ResolveMeleeHit(meleeAdvanceStart, travelled);
            meleeAdvancing = false;
            SetMeleeStrikePose(3);
            BeginMeleeFollowThrough(now, 0f,
                meleeAction == CrayonMeleeAction.Thrust ? ThrustFollowPose
                : meleeAction == CrayonMeleeAction.Swing ? SwingFollowPose : SlashFollowPose);
        }

        private float meleeFollowPoseAt;

        private void BeginMeleeFollowThrough(float now, float strikePoseHold, float followPose)
        {
            meleeStage = MeleeStage.FollowThrough;
            meleeFollowPoseAt = now + strikePoseHold;
            meleeStageEndsAt = meleeFollowPoseAt + followPose;
        }

        private void TickMeleeFollowThrough(float now, float deltaTime)
        {
            MoveTowardTarget(deltaTime, swingMoveSpeedMultiplier);
            SetMeleeStrikePose(now < meleeFollowPoseAt ? 2 : 3);
            if (now < meleeStageEndsAt) return;
            if (TryChainMeleeAction(out CrayonMeleeAction next))
            {
                pendingMeleeAction = next;
                meleeStage = MeleeStage.Gap;
                meleeStageEndsAt = now + CurrentMeleeActionGap;
                attackPoseIndex = -1;
                comboPoseIndex = -1;
                return;
            }
            meleeStage = MeleeStage.Done;
            boss?.SynchronizeActiveEndTime(now);
        }

        private bool TryChainMeleeAction(out CrayonMeleeAction next)
        {
            next = CrayonMeleeAction.Swing;
            if (activeForcedMeleeActions != null)
            {
                if (meleeActionsDone >= activeForcedMeleeActions.Length) return false;
                next = activeForcedMeleeActions[meleeActionsDone];
                return true;
            }
            if (meleeActionsDone >= CurrentMeleeMaxActions) return false;
            float chance = meleeActionsDone == 1
                ? IsGolden ? melee.goldenSecondActionChance : melee.secondActionChance
                : IsGolden ? melee.goldenThirdActionChance : melee.thirdActionChance;
            if (NextRandom(1000) >= Mathf.RoundToInt(chance * 1000f)) return false;
            return TryPickMeleeAction(out next);
        }

        // Stops short of walls, obstacles and pits (the dash's terrain cast) and of the player's body ahead.
        private Vector2 ResolveMeleeAdvanceEnd(Vector2 start) => ResolveMeleeStepEnd(start, melee.advanceDistance);

        // Up to `distance` along the locked direction, short of walls, obstacles, pits and the player's body ahead.
        private Vector2 ResolveMeleeStepEnd(Vector2 start, float distance)
        {
            Vector2 direction = lockedDirection.sqrMagnitude > 0.0001f ? lockedDirection.normalized : Vector2.down;
            if (target != null)
            {
                Vector2 offset = (Vector2)target.position - start;
                float along = Vector2.Dot(offset, direction);
                float across = Mathf.Abs(Vector2.Dot(offset, new Vector2(-direction.y, direction.x)));
                float stop = BossTargetSpacing.ResolveStopDistance(gameObject, target);
                if (along > 0f && across < stop)
                    distance = Mathf.Min(distance, Mathf.Max(0f, along - Mathf.Sqrt(stop * stop - across * across)));
            }
            if (distance <= 0.0001f) return start;
            return ClampToArena(ResolveLeapEnd(start, direction * distance));
        }

        // The box is the action's own range from where it began, lunge or not (2026-12-06 user: a lunge closes the
        // distance for what follows but does not lengthen the hit). While a thrust lunges its blade reaches the
        // range's far end only as the lunge completes.
        private void ResolveMeleeHit(Vector2 origin, float travelled)
        {
            if (meleeHitApplied) return;
            float length = MeleeLength(meleeAction);
            float lunge = Vector2.Distance(meleeAdvanceStart, meleeAdvanceEnd);
            float reach = Mathf.Min(length, length - lunge + travelled);
            if (!IsTargetInsideMeleeBox(origin, lockedDirection, SwingStartOffset, reach, MeleeWidth(meleeAction)))
                return;
            if (meleeAction == CrayonMeleeAction.Swing) ApplyTargetDamage(swingDamageTier, DamageSourceType.EnemyMelee);
            else ApplyTargetDamageUnits(MeleeDamageUnits(meleeAction), DamageSourceType.EnemyMelee);
            meleeHitApplied = true;
        }

        // The hit's damage in units: the swing tier on this floor (elite step included), less the slash/thrust cut.
        public int MeleeDamageUnits(CrayonMeleeAction action)
        {
            int units = Mathf.RoundToInt(HealthUnits.CreateEnemyDamageContext(gameObject, DamageSourceType.EnemyMelee,
                swingDamageTier).BaseDamage);
            if (action == CrayonMeleeAction.Swing) return units;
            return Mathf.Max(HealthUnits.MinimumEnemyDamageUnits, units - melee.slashThrustDamageReductionUnits);
        }

        private bool IsTargetInsideMeleeBox(Vector2 origin, Vector2 direction, float startOffset, float length,
            float width)
        {
            if (!IsDamageableTarget()) return false;
            Vector2 unit = direction.sqrMagnitude > 0.001f ? direction.normalized : Vector2.down;
            Vector2 offset = (Vector2)target.position - origin;
            float forward = Vector2.Dot(offset, unit);
            float sideways = Mathf.Abs(Vector2.Dot(offset, new Vector2(-unit.y, unit.x)));
            return forward >= startOffset && forward <= startOffset + length && sideways <= width * 0.5f;
        }

        // The warning shows the action's own range whether it lunges or not (2026-12-06).
        private float CurrentMeleeWarningLength => MeleeLength(meleeAction);

        // Sword light per action (25번): the swing keeps its sword-slash sheet; the slash and thrust use their own
        // four-frame sheets (onset, peak, fade, gone) facing right, mirrored for leftward attacks.
        private void PlayMeleeEffect()
        {
            Vector2 direction = lockedDirection.sqrMagnitude > 0.0001f ? lockedDirection.normalized : Vector2.right;
            float aim = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            if (meleeAction == CrayonMeleeAction.Swing)
            {
                CombatSpriteEffect.Play("sword-slash", (Vector2)transform.position +
                    direction * (SwingStartOffset + swingRange * 0.5f),
                    swingRange * 2f, Mathf.Max(swingWidth * 2f, ResolveEffectBodyWidth() * 1.2f), 0.35f, transform,
                    visual, follow: meleeAdvancing, angle: aim);
                return;
            }
            bool flip = false;
            float angle = aim;
            if (angle > 90f) { angle -= 180f; flip = true; }
            else if (angle < -90f) { angle += 180f; flip = true; }
            string sheet = meleeAction == CrayonMeleeAction.Thrust
                ? IsGolden ? "crayon-dash-thrust-golden" : "crayon-dash-thrust-normal"
                : IsGolden ? "crayon-horizontal-sweep-golden" : "crayon-horizontal-sweep-normal";
            // A sheet cell is 512 x 192.
            const float CellAspect = 512f / 192f;
            float length = MeleeLength(meleeAction);
            float width, height, seconds, centerDistance;
            if (meleeAction == CrayonMeleeAction.Thrust)
            {
                width = (length + SwingStartOffset) * 1.15f;
                height = width / CellAspect;
                centerDistance = SwingStartOffset * 0.5f + length * 0.5f;
                seconds = melee.thrustAdvanceDuration + ThrustFollowPose;
            }
            else
            {
                Vector2 size = ResolveSlashLightSize(SwingStartOffset);
                width = size.x;
                height = size.y;
                centerDistance = (SwingStartOffset + length) * 0.5f;
                seconds = 0.3f;
            }
            CombatSpriteEffect.Play(sheet, (Vector2)transform.position + direction * centerDistance, width,
                height, seconds, transform, visual, follow: true, angle: angle, flipX: flip,
                columns: 4, rows: 1);
        }

        // The horizontal sweep sheet's drawn size: x along the attack, y across it (stretched tall, 2026-12-06).
        public Vector2 ResolveSlashLightSize(float startOffset) =>
            new Vector2((startOffset + melee.horizontalSlashLength) * melee.slashLightLengthScale, melee.slashLightHeight);

        // Skill gate (2026-12-06): the leap plunge, the leap whirlwind and the map slash.
        private int combosSinceSkill;
        private float skillReadyAt;
        private bool skillUnderWay;

        public int CombosSinceSkill => combosSinceSkill;
        public float SkillReadyAt => skillReadyAt;
        public float CurrentSkillCooldown => IsGolden ? melee.goldenSkillCooldown : melee.skillCooldown;

        public static bool IsSkill(BossPatternExecution execution) =>
            execution == BossPatternExecution.CrayonHeroLeapPlunge ||
            execution == BossPatternExecution.CrayonHeroLeapWhirlwind ||
            execution == BossPatternExecution.CrayonHeroMapSlash;

        public bool IsSkillGateOpen => combosSinceSkill >= melee.combosBeforeSkill && lastTickTime >= skillReadyAt;

        private void ResetSkillGate()
        {
            combosSinceSkill = 0;
            skillReadyAt = 0f;
            skillUnderWay = false;
        }

        // Called on every pattern state change, before the state's own handling.
        private void TrackSkillGate(BossActionState state, BossPatternExecution execution)
        {
            if (state == BossActionState.Telegraph && IsSkill(execution))
            {
                skillUnderWay = true;
                combosSinceSkill = 0;
                skillReadyAt = float.PositiveInfinity;
                return;
            }
            if (state == BossActionState.Recovery && execution == BossPatternExecution.CrayonHeroApproachSwing &&
                meleeActionsDone > 0)
                combosSinceSkill++;
            // A skill's cooldown starts when it ends, by its recovery or by a stun or phase change cutting it short.
            if (skillUnderWay && state != BossActionState.Active && state != BossActionState.Telegraph)
            {
                skillUnderWay = false;
                skillReadyAt = lastTickTime + CurrentSkillCooldown;
            }
        }

        private void ResetMeleeComboState()
        {
            meleeStage = MeleeStage.None;
            meleePending = false;
            meleeActionsDone = 0;
            meleeAdvancing = false;
            meleeHitApplied = false;
            activeForcedMeleeActions = null;
            comboPoseIndex = -1;
            Array.Clear(meleeActionUses, 0, meleeActionUses.Length);
        }
    }
}
