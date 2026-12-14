using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using TrickalFanGame.Run;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    /// <summary>
    /// 불효자손-순수 (2026-11-23): walks into reach and whips its ribbon at the player from any direction.
    /// docs/42 Tele-2 (2026-12-14 user): like the melee lunge, the aim follows the player through the wind-up and locks
    /// AimLockLeadTime before the lash; the band's gauge fills yellow by the lock, then stays charged red until the hit.
    /// Stepping out of the locked band dodges it. The lash timing is unchanged.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // Position the tail after the movement animator sets the pose and facing.
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(KnockbackReceiver))]
    [RequireComponent(typeof(EnemyBehaviorContext), typeof(EnemyAttackPresentation))]
    public sealed class EnemyRibbonLashController : MonoBehaviour, IKnockbackPushBlocker
    {
        [SerializeField, Min(0f)] private float moveSpeed = 2.4f;
        [SerializeField, Min(0f)] private float detectionRange = 12f;
        [SerializeField, Min(0.1f)] private float reach = 1.8f;
        // The ribbon is drawn at head height, above the body's root.
        [SerializeField] private float ribbonHeight = 0.29f;
        [SerializeField] private Sprite tailSprite;
        [SerializeField, Min(0.05f)] private float hitHalfWidth = 0.4f;
        [SerializeField, Min(0.01f)] private float telegraphDuration = 0.5f;
        [SerializeField, Min(0.01f)] private float activeDuration = 0.16f;
        [SerializeField, Min(0f)] private float recoveryDuration = 0.5f;
        [SerializeField, Min(0f)] private float cooldown = 0.5f;
        [SerializeField] private EnemyDamageTier damageTier = EnemyDamageTier.Light;
        [SerializeField, Min(0f)] private float aimLockLeadTime = DefaultAimLockLeadTime;

        public const float DefaultAimLockLeadTime = 0.2f;

        private Rigidbody2D body;
        private EnemyBehaviorContext behavior;
        private EnemyAttackPresentation presentation;
        private EnemyAttackArtwork artwork;
        private SpriteRenderer source;
        private SpriteRenderer tail;
        private float phaseStartedAt;
        private LineRenderer band;
        private MeleeWarningVisual warning;
        private readonly EnemyObstacleNavigator navigator = new();
        private EnemyObstacleNavigator.TerrainFootprint terrain;
        private EnemyAttackPhase phase = EnemyAttackPhase.Idle;
        private float phaseEndsAt;
        private float nextAttackAt;
        private float aimLocksAt;
        private Vector2 aim = Vector2.left;
        private bool hitApplied;

        public float Reach => reach;
        public float RibbonHeight => ribbonHeight;
        public float HitHalfWidth => hitHalfWidth;
        public Sprite TailSprite => tailSprite;
        public EnemyDamageTier DamageTier => damageTier;
        public EnemyAttackPhase Phase => phase;
        public Vector2 Aim => aim;
        public bool IsAimLocked { get; private set; }
        public float AimLocksAt => aimLocksAt;
        public bool BlocksKnockbackPush => phase == EnemyAttackPhase.Active;

        public void Configure(float speed, float detection, float configuredReach, float height, float halfWidth,
            float telegraph, float active, float recovery, float configuredCooldown, EnemyDamageTier tier,
            Sprite ribbonTail = null)
        {
            moveSpeed = Mathf.Max(0f, speed);
            detectionRange = Mathf.Max(0f, detection);
            reach = Mathf.Max(0.1f, configuredReach);
            ribbonHeight = height;
            hitHalfWidth = Mathf.Max(0.05f, halfWidth);
            telegraphDuration = Mathf.Max(0.01f, telegraph);
            activeDuration = Mathf.Max(0.01f, active);
            recoveryDuration = Mathf.Max(0f, recovery);
            cooldown = Mathf.Max(0f, configuredCooldown);
            damageTier = tier;
            tailSprite = ribbonTail;
        }

        // True when a point (relative to the body's root) is on the ribbon whipped along direction from head height.
        public static bool IsOnRibbon(Vector2 offset, Vector2 direction, float reach, float height, float halfWidth)
        {
            Vector2 fromHead = offset - Vector2.up * height;
            float along = Vector2.Dot(fromHead, direction);
            return along >= 0f && along <= reach && (fromHead - direction * along).sqrMagnitude <= halfWidth * halfWidth;
        }

        private void Awake() => Cache();

        private void Cache()
        {
            body = GetComponent<Rigidbody2D>();
            behavior = GetComponent<EnemyBehaviorContext>();
            behavior.Initialize();
            presentation = GetComponent<EnemyAttackPresentation>();
            artwork = GetComponent<EnemyAttackArtwork>();
            source = GetComponent<SpriteRenderer>();
            terrain = EnemyObstacleNavigator.ResolveFootprint(gameObject);
        }

        private void OnDisable()
        {
            Cancel();
            if (tail != null) tail.enabled = false;
        }

        private void LateUpdate()
        {
            bool recovering = phase == EnemyAttackPhase.Recovery;
            float extension = recovering ? 1f - Mathf.Clamp01((Time.time - phaseStartedAt) / 0.1f) : 1f;
            if ((phase != EnemyAttackPhase.Active && !recovering) || tailSprite == null || extension <= 0f ||
                !source.enabled || source.forceRenderingOff || artwork == null || artwork.FrameCount != 4 ||
                source.sprite != artwork.GetFrame((int)phase))
            {
                if (tail != null) tail.enabled = false;
                return;
            }

            if (tail == null)
            {
                GameObject child = new("Ribbon Tail");
                child.layer = gameObject.layer;
                child.transform.SetParent(transform, false);
                tail = child.AddComponent<SpriteRenderer>();
                tail.sprite = tailSprite;
                tail.sharedMaterial = source.sharedMaterial;
            }

            // Knot centers measured from each pose's sprite pivot, in local units.
            Vector2 knot = recovering ? new Vector2(0.11f, 0.38f) : new Vector2(0.16f, 0.33f);
            if (source.flipX) knot.x = -knot.x;
            Vector2 worldTip = (Vector2)transform.position + Vector2.up * ribbonHeight + aim * reach;
            Vector2 target = transform.InverseTransformPoint(worldTip);
            Vector2 span = (target - knot) * extension;
            tail.transform.localPosition = knot + span * 0.5f;
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.left, span));
            tail.transform.localScale = new Vector3(span.magnitude * tailSprite.pixelsPerUnit / tailSprite.rect.width, 1f, 1f);
            tail.sortingLayerID = source.sortingLayerID;
            tail.sortingOrder = source.sortingOrder + (aim.y > 0.01f ? -1 : 1);
            tail.color = source.color;
            tail.enabled = true;
        }

        private void FixedUpdate()
        {
            float now = Time.time;
            if (!behavior.TryAcquireOrAlert(detectionRange) || behavior.IsActionSuppressed)
            {
                Cancel();
                behavior.StopForSuppression();
                return;
            }

            Vector2 offset = behavior.Target.position - transform.position;
            switch (phase)
            {
                case EnemyAttackPhase.Idle:
                    if (now >= nextAttackAt && CanLash(offset))
                    {
                        aim = AimFrom(offset);
                        body.linearVelocity = Vector2.zero;
                        hitApplied = false;
                        artwork?.HoldFacing(aim);
                        float windup = telegraphDuration * Run.RunDifficulty.Current.telegraph;
                        SetPhase(EnemyAttackPhase.Telegraph, now + windup);
                        // Never locks before the band has shown at all.
                        aimLocksAt = phaseEndsAt - Mathf.Min(aimLockLeadTime, windup * 0.8f);
                        IsAimLocked = false;
                        ShowBand(true);
                    }
                    else
                    {
                        Approach(offset, now);
                    }

                    break;
                case EnemyAttackPhase.Telegraph:
                    body.linearVelocity = Vector2.zero;
                    if (now >= aimLocksAt) IsAimLocked = true;
                    if (!IsAimLocked)
                    {
                        aim = AimFrom(offset);
                        artwork?.HoldFacing(aim);
                    }

                    if (now < phaseEndsAt) ShowBand(true);
                    if (now >= phaseEndsAt)
                    {
                        ShowBand(false);
                        EnemyProjectile.PlayAttackSound(gameObject);
                        SetPhase(EnemyAttackPhase.Active, now + activeDuration);
                    }

                    break;
                case EnemyAttackPhase.Active:
                    body.linearVelocity = Vector2.zero;
                    TryHit(offset);
                    if (now >= phaseEndsAt)
                        SetPhase(EnemyAttackPhase.Recovery, now + EnemyVariant.AttackIntervalOf(this, recoveryDuration));
                    break;
                case EnemyAttackPhase.Recovery:
                    body.linearVelocity = Vector2.zero;
                    if (now >= phaseEndsAt)
                    {
                        nextAttackAt = now + EnemyVariant.AttackIntervalOf(this, cooldown);
                        artwork?.HoldFacing(Vector2.zero);
                        SetPhase(EnemyAttackPhase.Idle, 0f);
                    }

                    break;
            }
        }

        private bool CanLash(Vector2 offset)
        {
            Vector2 fromHead = offset - Vector2.up * ribbonHeight;
            if (fromHead.sqrMagnitude > reach * reach) return false;
            Vector2 from = (Vector2)transform.position + Vector2.up * ribbonHeight;
            return EnemyObstacleNavigator.HasLineOfFire(from, from + fromHead);
        }

        private Vector2 AimFrom(Vector2 offset)
        {
            Vector2 fromHead = offset - Vector2.up * ribbonHeight;
            return fromHead.sqrMagnitude > 0.0001f ? fromHead.normalized : aim;
        }

        // Walks to the spot on its current bearing from which the ribbon reaches the player.
        private void Approach(Vector2 offset, float now)
        {
            Vector2 goal = (Vector2)behavior.Target.position - Vector2.up * ribbonHeight -
                           AimFrom(offset) * (reach * 0.7f);
            if (((Vector2)transform.position - goal).sqrMagnitude <= 0.01f)
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            body.linearVelocity = navigator.GetMoveDirection(transform.position, goal, terrain, now) *
                                  (moveSpeed * EnemyStatusEffects.MoveSpeedMultiplierOf(this));
        }

        private void TryHit(Vector2 offset)
        {
            if (hitApplied || !behavior.HasLivingTarget ||
                !IsOnRibbon(offset, aim, reach, ribbonHeight, hitHalfWidth)) return;
            Health target = behavior.TargetHealth;
            if (target.GetComponent<PlayerMovement>() == null) return;
            hitApplied = true;
            target.GetComponent<PlayerDeathReason>()?.SetReason("ENEMY");
            target.TakeDamage(HealthUnits.CreateEnemyDamageContext(gameObject, DamageSourceType.EnemyMelee, damageTier));
        }

        private void SetPhase(EnemyAttackPhase next, float endsAt)
        {
            phase = next;
            phaseStartedAt = Time.time;
            phaseEndsAt = endsAt;
            presentation.SetPhase(next);
        }

        private void ShowBand(bool show)
        {
            if (band == null)
            {
                if (!show) return;
                SpriteRenderer sprite = GetComponent<SpriteRenderer>();
                band = gameObject.AddComponent<LineRenderer>();
                band.useWorldSpace = true;
                band.positionCount = 2;
                band.sortingLayerID = sprite.sortingLayerID;
                band.sortingOrder = sprite.sortingOrder - 1;
                band.sharedMaterial = sprite.sharedMaterial;
                warning = MeleeWarningVisual.Bind(band, hitHalfWidth, 0.3f, -1);
            }

            band.enabled = show;
            if (!show) return;
            band.startWidth = band.endWidth = hitHalfWidth * 2f;
            // The band's tint: the melee lunge's yellow while following, red once locked.
            band.startColor = band.endColor = IsAimLocked
                ? LongRangeSniperController.LockedAimColor
                : LongRangeSniperController.TrackingAimColor;
            Vector2 from = (Vector2)transform.position + Vector2.up * ribbonHeight;
            band.SetPosition(0, from);
            band.SetPosition(1, from + aim * reach);
            warning?.SetTiming(phaseEndsAt - Time.time, telegraphDuration * Run.RunDifficulty.Current.telegraph,
                IsAimLocked, aimLocksAt - Time.time);
        }

        private void Cancel()
        {
            if (phase != EnemyAttackPhase.Idle)
                nextAttackAt = Mathf.Max(nextAttackAt, Time.time + cooldown);
            ShowBand(false);
            IsAimLocked = false;
            artwork?.HoldFacing(Vector2.zero);
            phase = EnemyAttackPhase.Idle;
            if (presentation != null) presentation.SetPhase(EnemyAttackPhase.Idle);
        }
    }
}
