using System;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    public enum BossMovementStyle { BuseureogiHop, VaultHop, CrayonWalk }

    /// <summary>Visual-only motion. Existing boss runtimes still own movement, attack scale and jump altitude.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossController), typeof(Rigidbody2D))]
    public sealed class BossMovementAnimator : MonoBehaviour
    {
        [SerializeField] private BossMovementStyle style;
        [SerializeField] private SpriteRenderer source;
        [SerializeField] private Sprite bodySprite;
        [SerializeField] private Sprite[] walkFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] hopFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] summonFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenSummonFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] jumpCycleFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] healFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] crayonAttackFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenAttackFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenWalkFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] awakeningFrames = Array.Empty<Sprite>();
        // Boss-Pattern-3: teleport leap 0..3, arrival 0..1, sword plunge 0..2 (CrayonHeroBossPatternRuntime.PlungePoseIndex).
        [SerializeField] private Sprite[] plungeFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenPlungeFrames = Array.Empty<Sprite>();
        // Boss-Pattern-4: whirlwind leap 0..4, hover 0..2 (CrayonHeroBossPatternRuntime.WhirlwindPoseIndex).
        [SerializeField] private Sprite[] whirlwindFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenWhirlwindFrames = Array.Empty<Sprite>();
        // Boss-Pattern-5: horizontal slash 0..3, thrust 0..3 (CrayonHeroBossPatternRuntime.ComboPoseIndex).
        [SerializeField] private Sprite[] comboFrames = Array.Empty<Sprite>();
        [SerializeField] private Sprite[] goldenComboFrames = Array.Empty<Sprite>();
        [SerializeField] private SpriteRenderer[] groundTreasures = Array.Empty<SpriteRenderer>();
        [SerializeField, Min(0.1f)] private float strideLength = 1.4f;
        [SerializeField, Min(0f)] private float hopHeight = 0.45f;

        private BossController boss;
        private Rigidbody2D body;
        private SaemaeumVaultBossPatternRuntime vault;
        private CrayonHeroBossPatternRuntime knight;
        private SpriteRenderer artwork;
        private const int AirOrder = 6;
        private SpriteMask bodyMask;
        private SpriteRenderer silhouette;
        private Vector2 previousPosition;
        private Vector3[] treasurePositions;
        private Vector3[] treasureScales;
        private Quaternion[] treasureRotations;
        private bool originalRenderingOff;
        private float cycle;
        private bool moving;
        // Physics steps in a row without travel. Below 50fps a frame can run two physics steps while the runtimes
        // queue one move per frame, so the second step sees no travel even though the boss keeps walking. The stride
        // only stops after this many still steps (0.1s), instead of snapping back to its first pose on every gap
        // (2026-11-20: legs flickered and looked too fast in large rooms in the Editor).
        public const int StillStepsBeforeStop = 5;
        private int stillSteps = StillStepsBeforeStop;
        private float impactAge = 1f;
        private float impactStrength;
        private bool initialized;
        private Vector3 displayedHopPosition;
        private Vector3 displayedHopScale = Vector3.one;

        public BossMovementStyle Style => style;
        public SpriteRenderer Source => source;
        public SpriteRenderer Artwork => artwork;
        public Sprite BodySprite => bodySprite;
        public int WalkFrameCount => walkFrames.Length;
        public Sprite GetWalkFrame(int i) => walkFrames[i];
        public int HopFrameCount => hopFrames.Length;
        public Sprite GetHopFrame(int i) => hopFrames[i];
        public int HealFrameCount => healFrames.Length;
        public Sprite GetHealFrame(int i) => healFrames[i];
        public void ConfigureHealing(Sprite[] frames) => healFrames = frames ?? Array.Empty<Sprite>();
        public void ConfigureCrayonAttacks(Sprite[] frames) => crayonAttackFrames = frames ?? Array.Empty<Sprite>();
        public int CrayonAttackFrameCount => crayonAttackFrames.Length;
        public Sprite GetCrayonAttackFrame(int i) => crayonAttackFrames[i];
        public int GoldenAttackFrameCount => goldenAttackFrames.Length;
        public Sprite GetGoldenAttackFrame(int i) => goldenAttackFrames[i];
        public void ConfigureGoldenAttacks(Sprite[] frames) => goldenAttackFrames = frames ?? Array.Empty<Sprite>();
        public int GoldenWalkFrameCount => goldenWalkFrames.Length;
        public Sprite GetGoldenWalkFrame(int i) => goldenWalkFrames[i];
        public void ConfigureGoldenWalking(Sprite[] frames) => goldenWalkFrames = frames ?? Array.Empty<Sprite>();
        public const int PlungeFrameCount = 9;
        // The plunge frames were drawn larger than the walk frames on the same canvas (figure area against
        // CrayonHero_Walk_0 / Golden_Walk_0: teleport x1.09, plunge up to x1.25, golden plunge x1.1). They are shown
        // at these scales about the drawings' ground line, so the hero keeps one size through the pattern.
        public static readonly float[] PlungeFrameScales = { 0.92f, 0.92f, 0.92f, 0.92f, 0.86f, 0.86f, 0.82f, 0.82f, 0.82f };
        public static readonly float[] GoldenPlungeFrameScales =
            { 0.91f, 0.91f, 0.91f, 0.91f, 0.92f, 0.92f, 0.92f, 0.91f, 0.91f };
        // Row of the feet in the 1024-tall crayon hero canvases, from the top.
        public const float CrayonGroundRow = 732f;
        public float CurrentPlungeFrameScale { get; private set; } = 1f;
        public int NormalPlungeFrameCount => plungeFrames.Length;
        public int GoldenPlungeFrameCount => goldenPlungeFrames.Length;
        public Sprite GetPlungeFrame(int i, bool golden) => golden ? goldenPlungeFrames[i] : plungeFrames[i];
        public void ConfigurePlunge(Sprite[] normal, Sprite[] golden)
        {
            plungeFrames = normal ?? Array.Empty<Sprite>();
            goldenPlungeFrames = golden ?? Array.Empty<Sprite>();
        }
        // The whirlwind frames were drawn to the standing artwork's world scale and feet, so they show at 1.
        public const int WhirlwindFrameCount = 8;
        public int NormalWhirlwindFrameCount => whirlwindFrames.Length;
        public int GoldenWhirlwindFrameCount => goldenWhirlwindFrames.Length;
        public Sprite GetWhirlwindFrame(int i, bool golden) => golden ? goldenWhirlwindFrames[i] : whirlwindFrames[i];
        public void ConfigureWhirlwind(Sprite[] normal, Sprite[] golden)
        {
            whirlwindFrames = normal ?? Array.Empty<Sprite>();
            goldenWhirlwindFrames = golden ?? Array.Empty<Sprite>();
        }
        // The slash and thrust frames share the standing artwork's canvas, scale and feet, so they show at 1.
        public const int ComboFrameCount = 8;
        public int NormalComboFrameCount => comboFrames.Length;
        public int GoldenComboFrameCount => goldenComboFrames.Length;
        public Sprite GetComboFrame(int i, bool golden) => golden ? goldenComboFrames[i] : comboFrames[i];
        public void ConfigureCombo(Sprite[] normal, Sprite[] golden)
        {
            comboFrames = normal ?? Array.Empty<Sprite>();
            goldenComboFrames = golden ?? Array.Empty<Sprite>();
        }
        public int AwakeningFrameCount => awakeningFrames.Length;
        public Sprite GetAwakeningFrame(int i) => awakeningFrames[i];
        public void ConfigureAwakening(Sprite[] transition)
        {
            awakeningFrames = transition ?? Array.Empty<Sprite>();
        }
        public void ConfigureSummoning(Sprite[] normal, Sprite[] golden)
        {
            summonFrames = normal ?? Array.Empty<Sprite>();
            goldenSummonFrames = golden ?? Array.Empty<Sprite>();
        }
        public void ConfigureJumpCycle(Sprite[] frames) => jumpCycleFrames = frames ?? Array.Empty<Sprite>();
        public int SummonFrameCount => summonFrames.Length;
        public int GoldenSummonFrameCount => goldenSummonFrames.Length;
        public Sprite GetSummonFrame(int i, bool golden) => golden ? goldenSummonFrames[i] : summonFrames[i];
        public int JumpCycleFrameCount => jumpCycleFrames.Length;
        public Sprite GetJumpCycleFrame(int i) => jumpCycleFrames[i];
        public int TreasureCount => groundTreasures.Length;
        public SpriteRenderer GetTreasure(int i) => groundTreasures[i];
        public bool IsAnimating => moving;
        // Share of the crayon hero's phase transition spent transforming; the stagger after it is the rest.
        public float AwakeningTransformDuration
        {
            get
            {
                Initialize();
                BossController owner = boss != null ? boss : GetComponent<BossController>();
                CrayonHeroBossPatternRuntime runtime = knight != null ? knight : GetComponent<CrayonHeroBossPatternRuntime>();
                if (owner == null) return 0.001f;
                float stagger = runtime != null ? Mathf.Min(runtime.AwakeningStagger, owner.PhaseTransitionDuration * 0.5f) : 0f;
                return Mathf.Max(0.001f, owner.PhaseTransitionDuration - stagger);
            }
        }
        // Which transformation frame shows at this point of the transition. The runtime's per-frame lengths are
        // stretched or squeezed to fit the transition's transformation part, so a different configured transition
        // length still plays every frame in proportion.
        public int AwakeningFrameAt(float elapsed, out float frameStart, out float frameLength)
        {
            float transformTime = AwakeningTransformDuration;
            CrayonHeroBossPatternRuntime runtime = knight != null ? knight : GetComponent<CrayonHeroBossPatternRuntime>();
            float authored = 0f;
            for (int i = 0; i < 4; i++) authored += runtime != null ? runtime.AwakeningFrameDuration(i) : 1f;
            float fit = transformTime / Mathf.Max(0.001f, authored);
            frameStart = 0f;
            for (int i = 0; i < 4; i++)
            {
                frameLength = (runtime != null ? runtime.AwakeningFrameDuration(i) : 1f) * fit;
                if (i == 3 || elapsed < frameStart + frameLength) return i;
                frameStart += frameLength;
            }
            frameLength = 0f;
            return 3;
        }
        public bool HasLandingImpulse => impactAge < 0.24f && impactStrength > 0f;

        public void Configure(BossMovementStyle motion, SpriteRenderer renderer, Sprite separateBody,
            Sprite[] frames, SpriteRenderer[] treasures, float stride, float height, Sprite[] drawnHopFrames = null)
        {
            style = motion;
            source = renderer;
            bodySprite = separateBody;
            walkFrames = frames ?? Array.Empty<Sprite>();
            hopFrames = drawnHopFrames ?? Array.Empty<Sprite>();
            groundTreasures = treasures ?? Array.Empty<SpriteRenderer>();
            strideLength = Mathf.Max(0.1f, stride);
            hopHeight = Mathf.Max(0f, height);
        }

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (initialized || source == null) return;
            initialized = true;
            boss = GetComponent<BossController>();
            body = GetComponent<Rigidbody2D>();
            vault = GetComponent<SaemaeumVaultBossPatternRuntime>();
            knight = GetComponent<CrayonHeroBossPatternRuntime>();
            originalRenderingOff = source.forceRenderingOff;
            previousPosition = body.position;
            treasurePositions = new Vector3[groundTreasures.Length];
            treasureScales = new Vector3[groundTreasures.Length];
            treasureRotations = new Quaternion[groundTreasures.Length];
            for (int i = 0; i < groundTreasures.Length; i++)
            {
                treasurePositions[i] = groundTreasures[i].transform.localPosition;
                treasureScales[i] = groundTreasures[i].transform.localScale;
                treasureRotations[i] = groundTreasures[i].transform.localRotation;
            }
        }

        private void OnEnable()
        {
            Initialize();
            if (!initialized) return;
            previousPosition = body.position;
            cycle = 0f;
            moving = false;
            stillSteps = StillStepsBeforeStop;
            impactAge = 1f;
            impactStrength = 0f;
            displayedHopPosition = Vector3.zero;
            displayedHopScale = Vector3.one;
        }

        private void FixedUpdate()
        {
            Initialize();
            if (!initialized) return;
            Vector2 displacement = body.position - previousPosition;
            float distance = displacement.magnitude;
            previousPosition = body.position;
            // Face actual travel, including dash/jump travel, without mirroring the collider or pattern transform.
            if (!boss.IsActionSuppressed && boss.State != BossActionState.PhaseTransition &&
                boss.State != BossActionState.Defeated && distance < 0.7f && Mathf.Abs(displacement.x) > 0.001f)
                source.flipX = displacement.x > 0f;
            bool suppressed = boss.IsActionSuppressed || boss.State == BossActionState.PhaseTransition ||
                              boss.State == BossActionState.Defeated || (vault != null && vault.IsJumping) ||
                              (knight != null && (knight.IsDashInMotion || knight.IsPlungeAirborne || knight.IsWhirlwindAirborne));
            bool travelled = !suppressed && distance > 0.0001f && distance < 0.7f;
            stillSteps = travelled ? 0 : suppressed ? StillStepsBeforeStop : Mathf.Min(stillSteps + 1, StillStepsBeforeStop);
            moving = !suppressed && stillSteps < StillStepsBeforeStop;
            float previousCycle = cycle;
            // Only real travel advances the stride, so a gap step holds the current pose.
            cycle = !moving ? 0f : travelled ? Mathf.Repeat(cycle + distance / strideLength, 1f) : cycle;
            // Sound-3: the ordinary vault hop leaves the ground at 18% of its stride (the drawn takeoff pose).
            if (style == BossMovementStyle.VaultHop && moving &&
                ((previousCycle < 0.18f && cycle >= 0.18f) || (cycle < previousCycle && cycle >= 0.18f)))
                TrickalFanGame.Audio.CombatSfx.Play(TrickalFanGame.Audio.CombatSfxCue.VaultMove);
            // Sound pass 2026-11-22: the 부스러기 boss's squish as each hop lands (86% of the stride, as below).
            if (style == BossMovementStyle.BuseureogiHop && moving &&
                ((previousCycle < 0.86f && cycle >= 0.86f) || (cycle < previousCycle && previousCycle < 0.86f)))
                TrickalFanGame.Audio.CombatSfx.Play(TrickalFanGame.Audio.CombatSfxCue.BossCrumbMove);
            // The ordinary vault hop lands at 86% of its stride. Its ground treasures react only on impact.
            if (style == BossMovementStyle.VaultHop && moving &&
                ((previousCycle < 0.86f && cycle >= 0.86f) || (cycle < previousCycle && previousCycle < 0.86f)))
                NotifyLanding(0.55f);
        }

        private void LateUpdate()
        {
            if (boss != null && boss.State == BossActionState.Defeated)
            {
                Restore();
                return;
            }
            bool animate = moving && (boss == null || (!boss.IsActionSuppressed && boss.State != BossActionState.PhaseTransition)) &&
                           (vault == null || !vault.IsJumping) &&
                           (knight == null || (!knight.IsDashInMotion && !knight.IsPlungeAirborne && !knight.IsWhirlwindAirborne));
            RenderPose(cycle, animate);
            if (style != BossMovementStyle.CrayonWalk && artwork != null)
            {
                // FixedUpdate advances travel in steps; ease the display between them and into idle.
                bool attackJump = vault != null && vault.IsJumping;
                float blend = attackJump ? 1f : 1f - Mathf.Exp(-Time.deltaTime / 0.035f);
                displayedHopPosition = Vector3.Lerp(displayedHopPosition, artwork.transform.localPosition, blend);
                displayedHopScale = Vector3.Lerp(displayedHopScale, artwork.transform.localScale, blend);
                artwork.transform.localPosition = displayedHopPosition;
                artwork.transform.localScale = displayedHopScale;
            }
            TickLanding(Time.deltaTime);
            UpdateOcclusion();
        }

        private bool AboveGround => (vault != null && vault.IsAboveGround) ||
            (knight != null && (knight.IsWhirlwindAirborne ||
                                (knight.IsPlungeAirborne && !knight.IsPlungeHidden)));

        private void HideOcclusion()
        {
            if (bodyMask != null) bodyMask.enabled = false;
            if (silhouette != null) silhouette.enabled = false;
        }

        private void UpdateOcclusion()
        {
            if (!AboveGround || artwork == null || !artwork.enabled || artwork.sprite == null ||
                boss == null || boss.CombatTarget == null ||
                !boss.CombatTarget.TryGetComponent(out SpriteRenderer player) ||
                !player.enabled || !player.gameObject.activeInHierarchy || player.forceRenderingOff ||
                player.sprite == null || !OverlapsInPlane(artwork.bounds, player.bounds))
            {
                HideOcclusion();
                return;
            }

            // Clip the player copy to the current boss frame, including transparent gaps.
            if (bodyMask == null)
            {
                var maskObject = new GameObject("Airborne Boss Mask");
                maskObject.layer = artwork.gameObject.layer;
                maskObject.transform.SetParent(artwork.transform, false);
                bodyMask = maskObject.AddComponent<SpriteMask>();
                bodyMask.isCustomRangeActive = true;
                bodyMask.backSortingOrder = AirOrder;
                bodyMask.frontSortingOrder = AirOrder + 2;
                bodyMask.alphaCutoff = 0.1f;
            }
            bodyMask.frontSortingLayerID = bodyMask.backSortingLayerID = artwork.sortingLayerID;
            bodyMask.sprite = artwork.sprite;
            bodyMask.transform.localScale = new Vector3(artwork.flipX ? -1 : 1, artwork.flipY ? -1 : 1, 1);
            bodyMask.enabled = true;

            if (silhouette == null)
            {
                var copy = new GameObject("Occluded Player");
                copy.layer = player.gameObject.layer;
                silhouette = copy.AddComponent<SpriteRenderer>();
                silhouette.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
                silhouette.sortingOrder = AirOrder + 1;
            }
            if (silhouette.transform.parent != player.transform)
                silhouette.transform.SetParent(player.transform, false);
            silhouette.sortingLayerID = artwork.sortingLayerID;
            silhouette.sprite = player.sprite;
            silhouette.flipX = player.flipX;
            silhouette.flipY = player.flipY;
            silhouette.color = new Color(0f, 0f, 0f, 0.55f * player.color.a);
            silhouette.enabled = true;
        }

        private static bool OverlapsInPlane(Bounds a, Bounds b) =>
            a.min.x <= b.max.x && a.max.x >= b.min.x && a.min.y <= b.max.y && a.max.y >= b.min.y;

        private void EnsureArtwork()
        {
            if (artwork != null) return;
            GameObject child = new GameObject("Boss Movement Artwork");
            child.layer = source.gameObject.layer;
            child.transform.SetParent(source.transform, false);
            artwork = child.AddComponent<SpriteRenderer>();
        }

        public void RenderPose(float progress, bool animate)
        {
            Initialize();
            if (!initialized) return;
            EnsureArtwork();
            source.forceRenderingOff = true;
            artwork.enabled = source.enabled && !originalRenderingOff;
            artwork.sharedMaterial = source.sharedMaterial;
            artwork.color = source.color;
            artwork.flipX = source.flipX;
            artwork.flipY = source.flipY;
            artwork.sortingLayerID = source.sortingLayerID;
            artwork.sortingOrder = AboveGround ? AirOrder : source.sortingOrder;
            artwork.maskInteraction = source.maskInteraction;
            artwork.sprite = bodySprite != null ? bodySprite : source.sprite;
            artwork.transform.localPosition = Vector3.zero;
            artwork.transform.localScale = Vector3.one;
            artwork.transform.localRotation = Quaternion.identity;
            CurrentPlungeFrameScale = 1f;
            foreach (SpriteRenderer treasure in groundTreasures)
            {
                treasure.enabled = source.enabled && !originalRenderingOff;
                treasure.flipX = source.flipX;
            }
            if (style == BossMovementStyle.CrayonWalk)
            {
                if (boss.State == BossActionState.PhaseTransition && awakeningFrames.Length == 4)
                {
                    // The transformation plays over the start of the transition; the rest is a short stagger in
                    // the new form, still invulnerable (2026-11-20).
                    float elapsed = boss.PhaseTransitionDuration - Mathf.Max(0f, boss.StateEndsAt - Time.time);
                    float transformTime = AwakeningTransformDuration;
                    int frame = AwakeningFrameAt(elapsed, out float frameStart, out float frameLength);
                    if (awakeningFrames[frame] != null) artwork.sprite = awakeningFrames[frame];
                    if (frame == 2 && elapsed < transformTime)
                    {
                        float settle = Mathf.Clamp01((elapsed - frameStart) / frameLength);
                        artwork.color = Color.Lerp(new Color(1.4f, 1.4f, 1.4f, source.color.a), source.color, settle);
                        artwork.transform.localScale = Vector3.one * Mathf.Lerp(1.035f, 1f, settle);
                    }
                    else if (elapsed >= transformTime)
                    {
                        // Stagger: holds the new form, trembling and sagging a little, then steadies.
                        float stagger = Mathf.Clamp01((elapsed - transformTime) /
                            Mathf.Max(0.001f, boss.PhaseTransitionDuration - transformTime));
                        float strength = 1f - stagger;
                        float scale = Mathf.Abs(source.transform.lossyScale.x);
                        artwork.transform.localPosition = new Vector3(
                            Mathf.Sin(Time.time * 55f) * (knight != null ? knight.AwakeningTremble : 0.035f) * strength /
                            Mathf.Max(0.001f, scale), 0f, 0f);
                        artwork.transform.localScale = new Vector3(1f + 0.025f * strength, 1f - 0.03f * strength, 1f);
                    }
                    return;
                }
                bool golden = boss.CurrentPhase >= 2 && knight != null && knight.AwakenedSprite != null;
                if (knight != null && knight.IsPlungeHidden)
                {
                    // Between the teleport and the arrival nothing of the hero shows; its ground shadow stays.
                    artwork.enabled = false;
                    return;
                }
                Sprite[] plunges = golden ? goldenPlungeFrames : plungeFrames;
                if (knight != null && knight.PlungePoseIndex >= 0 && plunges.Length == PlungeFrameCount &&
                    plunges[knight.PlungePoseIndex] != null && !boss.IsActionSuppressed &&
                    boss.State != BossActionState.Defeated)
                {
                    if (Mathf.Abs(knight.LockedDirection.x) > 0.001f) source.flipX = knight.LockedDirection.x > 0f;
                    artwork.flipX = source.flipX;
                    Sprite plunge = plunges[knight.PlungePoseIndex];
                    artwork.sprite = plunge;
                    float scale = (golden ? GoldenPlungeFrameScales : PlungeFrameScales)[knight.PlungePoseIndex];
                    CurrentPlungeFrameScale = scale;
                    float groundFromBottom = plunge.rect.height * (1f - CrayonGroundRow / 1024f);
                    float ground = (groundFromBottom - plunge.pivot.y) / plunge.pixelsPerUnit;
                    artwork.transform.localScale = new Vector3(scale, scale, 1f);
                    artwork.transform.localPosition = new Vector3(0f, ground * (1f - scale), 0f);
                    return;
                }
                Sprite[] whirls = golden ? goldenWhirlwindFrames : whirlwindFrames;
                if (knight != null && knight.WhirlwindPoseIndex >= 0 && whirls.Length == WhirlwindFrameCount &&
                    whirls[knight.WhirlwindPoseIndex] != null && !boss.IsActionSuppressed &&
                    boss.State != BossActionState.Defeated)
                {
                    if (Mathf.Abs(knight.LockedDirection.x) > 0.001f) source.flipX = knight.LockedDirection.x > 0f;
                    artwork.flipX = source.flipX;
                    artwork.sprite = whirls[knight.WhirlwindPoseIndex];
                    return;
                }
                Sprite[] summons = golden ? goldenSummonFrames : summonFrames;
                if (knight != null && knight.SummonPoseIndex >= 0 && summons.Length == 4 &&
                    !boss.IsActionSuppressed && boss.State != BossActionState.Defeated)
                {
                    if (Mathf.Abs(knight.LockedDirection.x) > 0.001f) source.flipX = knight.LockedDirection.x > 0f;
                    artwork.flipX = source.flipX;
                    artwork.sprite = summons[knight.SummonPoseIndex];
                    return;
                }
                Sprite[] combos = golden ? goldenComboFrames : comboFrames;
                if (knight != null && knight.ComboPoseIndex >= 0 && combos.Length == ComboFrameCount &&
                    combos[knight.ComboPoseIndex] != null && !boss.IsActionSuppressed &&
                    boss.State != BossActionState.PhaseTransition && boss.State != BossActionState.Defeated)
                {
                    if (Mathf.Abs(knight.LockedDirection.x) > 0.001f) source.flipX = knight.LockedDirection.x > 0f;
                    artwork.flipX = source.flipX;
                    artwork.sprite = combos[knight.ComboPoseIndex];
                    return;
                }
                Sprite[] attacks = golden ? goldenAttackFrames : crayonAttackFrames;
                if (knight != null && knight.AttackPoseIndex >= 0 && attacks.Length == 14 &&
                    attacks[knight.AttackPoseIndex] != null && !boss.IsActionSuppressed &&
                    boss.State != BossActionState.PhaseTransition && boss.State != BossActionState.Defeated)
                {
                    // Stationary windups must face their aim; travel alone cannot update facing here.
                    if (Mathf.Abs(knight.LockedDirection.x) > 0.001f)
                        source.flipX = knight.LockedDirection.x > 0f;
                    artwork.flipX = source.flipX;
                    artwork.sprite = attacks[knight.AttackPoseIndex];
                    return;
                }
                if (golden)
                {
                    artwork.sprite = animate && goldenWalkFrames.Length > 0
                        ? goldenWalkFrames[Mathf.FloorToInt(Mathf.Repeat(progress, 1f) * goldenWalkFrames.Length)]
                        : knight.AwakenedSprite;
                    return;
                }
                if (animate && walkFrames.Length > 0)
                    artwork.sprite = walkFrames[Mathf.FloorToInt(Mathf.Repeat(progress, 1f) * walkFrames.Length)];
                return;
            }
            if (style == BossMovementStyle.VaultHop && vault != null && boss.State == BossActionState.PhaseTransition)
            {
                // 2페이즈 예고: startled, annoyed, roaring with a shudder, seething.
                float warning = Mathf.Clamp01(1f - Mathf.Max(0f, boss.StateEndsAt - Time.time) /
                    Mathf.Max(0.001f, boss.PhaseTransitionDuration));
                Sprite angry = SaemaeumVaultPhaseTwoArtwork.Frame(SaemaeumVaultPhaseTwoArtwork.FrameAt(warning));
                if (angry != null)
                {
                    artwork.sprite = angry;
                    float scale = Mathf.Abs(source.transform.lossyScale.x);
                    artwork.transform.localPosition = new Vector3(
                        SaemaeumVaultPhaseTwoArtwork.ShakeAt(warning, Time.time) / Mathf.Max(0.001f, scale), 0f, 0f);
                    return;
                }
            }
            if (style == BossMovementStyle.VaultHop && vault != null && vault.HealPoseIndex >= 0 &&
                healFrames.Length == 4 && healFrames[vault.HealPoseIndex] != null &&
                !boss.IsActionSuppressed && boss.State != BossActionState.PhaseTransition)
            {
                artwork.sprite = healFrames[vault.HealPoseIndex];
                return;
            }
            if (style == BossMovementStyle.VaultHop && vault != null && vault.JumpCycleFrameIndex >= 0 &&
                jumpCycleFrames.Length == 8 && !boss.IsActionSuppressed)
            {
                artwork.sprite = jumpCycleFrames[vault.JumpCycleFrameIndex];
                return;
            }
            if (hopFrames.Length == 4)
            {
                float hopPhase = Mathf.Repeat(progress, 1f);
                int pose = !animate ? 0 : hopPhase < 0.12f ? 1 : hopPhase < 0.18f ? 0 :
                    hopPhase < 0.72f ? 2 : hopPhase < 0.86f ? 0 : hopPhase < 0.95f ? 3 : 0;
                if (vault != null && vault.JumpPoseIndex >= 0) pose = vault.JumpPoseIndex;
                artwork.sprite = hopFrames[pose];
            }
            if (!animate || artwork.sprite == null || (vault != null && vault.JumpPoseIndex >= 0)) return;
            float phase = Mathf.Repeat(progress, 1f);
            float lift = 0f;
            // Squared sine gives zero velocity at takeoff/contact and every segment boundary.
            if (phase >= 0.18f && phase < 0.86f) lift = SmoothPulse((phase - 0.18f) / 0.68f);
            artwork.transform.localPosition = new Vector3(0f,
                lift * hopHeight / Mathf.Max(0.001f, Mathf.Abs(source.transform.lossyScale.y)), 0f);
        }

        public void NotifyLanding(float strength = 1f)
        {
            impactAge = 0f;
            impactStrength = Mathf.Clamp01(strength);
        }

        private static float SmoothPulse(float progress)
        {
            float sine = Mathf.Sin(progress * Mathf.PI);
            return sine * sine;
        }

        public void TickLanding(float deltaTime)
        {
            Initialize();
            if (!initialized) return;
            impactAge += Mathf.Max(0f, deltaTime);
            for (int i = 0; i < groundTreasures.Length; i++)
            {
                Transform pile = groundTreasures[i].transform;
                float age = impactAge - i * 0.018f;
                float normalized = Mathf.Clamp01(age / 0.2f);
                float pulse = age >= 0f && normalized < 1f
                    ? Mathf.Sin(normalized * Mathf.PI * 2f) * (1f - normalized) * impactStrength : 0f;
                // First compress on contact, then the loose treasure hops and settles with a slight stagger.
                float lift = Mathf.Max(0f, -pulse) * 0.13f;
                pile.localPosition = treasurePositions[i] + Vector3.up * lift /
                    Mathf.Max(0.001f, Mathf.Abs(pile.parent.lossyScale.y));
                pile.localScale = Vector3.Scale(treasureScales[i], new Vector3(1f + pulse * 0.12f, 1f - pulse * 0.16f, 1f));
                pile.localRotation = treasureRotations[i] * Quaternion.Euler(0f, 0f, pulse * (i == 0 ? -2f : 2f));
                groundTreasures[i].color = source.color;
            }
        }

        private void Restore()
        {
            HideOcclusion();
            if (source != null && initialized) source.forceRenderingOff = originalRenderingOff;
            if (artwork != null) artwork.enabled = false;
            if (!initialized) return;
            for (int i = 0; i < groundTreasures.Length; i++)
            {
                if (groundTreasures[i] == null) continue;
                groundTreasures[i].enabled = false;
                groundTreasures[i].transform.localPosition = treasurePositions[i];
                groundTreasures[i].transform.localScale = treasureScales[i];
                groundTreasures[i].transform.localRotation = treasureRotations[i];
            }
        }

        private void OnDisable()
        {
            moving = false;
            cycle = 0f;
            impactAge = 1f;
            Restore();
        }

        private void OnDestroy()
        {
            Restore();
            if (silhouette != null)
            {
                if (Application.isPlaying) Destroy(silhouette.gameObject);
                else DestroyImmediate(silhouette.gameObject);
            }
            if (artwork == null) return;
            if (Application.isPlaying) Destroy(artwork.gameObject);
            else DestroyImmediate(artwork.gameObject);
        }
    }
}
