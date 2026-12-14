using TrickalFanGame.Combat;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TrickalFanGame.Player
{
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(PlayerStats))]
    [RequireComponent(typeof(PlayerActionState), typeof(DamageInvulnerability), typeof(KnockbackReceiver))]
    public sealed class PlayerMovement : MonoBehaviour
    {
        private void OnEnable() => TrickalFanGame.Frontend.GroundShadow.AttachDuringPlay(gameObject);

        private Rigidbody2D body;
        private Health health;
        private PlayerStats stats;
        private PlayerActionState actionState;
        private KnockbackReceiver knockback;
        private SpriteRenderer spriteRenderer;
        private PlayerFeet feet;
        private Vector2 movement;

        public Vector2 FacingDirection { get; private set; } = Vector2.down;
        public bool IsAimingAttack { get; private set; }
        public Vector2 CurrentVelocity => body.linearVelocity;
        // Boss test room: a test-only scale on the final speed. 1 everywhere else.
        public float TestMoveSpeedMultiplier { get; private set; } = 1f;
        public void SetTestMoveSpeedMultiplier(float multiplier) =>
            TestMoveSpeedMultiplier = Mathf.Max(0f, multiplier);
        public float CurrentMoveSpeed => stats.MoveSpeed * TestMoveSpeedMultiplier * Run.RunDifficulty.Current.playerSpeed;
        public Vector2 MovementIntent => health != null && !health.IsDead ? movement : Vector2.zero;

        // Hitbox-0: the terrain collider. A fixture built without one falls back to the root.
        public PlayerFeet Feet
        {
            get
            {
                if (feet == null) feet = GetComponentInChildren<PlayerFeet>(true);
                return feet;
            }
        }

        public Vector2 FeetPosition => Feet != null ? Feet.WorldCenter : (Vector2)transform.position;

        public bool FeetOverlap(Collider2D other) => Feet == null || Feet.Overlaps(other);

        // Hitbox-1: where the root stands at size 1. A larger body grows upward from its feet, so its root sits
        // above this point; ground rules (placement, pits, bombs) use it instead of the root.
        public Vector2 StandingPosition =>
            Feet != null ? Feet.WorldCenter - PlayerFeet.LocalPosition : (Vector2)transform.position;

        public Vector2 RootPositionForStanding(Vector2 standingPosition) =>
            standingPosition + ((Vector2)transform.position - StandingPosition);

        // Obstacles and enemies draw at 0 and trees and chests at 1. With an equal order Unity may
        // put either sprite in front and the choice changed with the walk frames, so the player always draws above
        // them. Reward interaction markers (3) and the lower hedge foreground (20) still draw over the player.
        public const int BodySortingOrder = 2;
        // Pickups and placed bombs draw above the player, in flight too (BodySortingOrder + the flight boost).
        public const int AboveBodySortingOrder = 10;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            health = GetComponent<Health>();
            stats = GetComponent<PlayerStats>();
            actionState = GetComponent<PlayerActionState>();
            knockback = GetComponent<KnockbackReceiver>();
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.sortingOrder = BodySortingOrder;
            if (spriteRenderer != null && GetComponent<PlayerWalkAnimator>() == null)
            {
                gameObject.AddComponent<PlayerWalkAnimator>();
            }
            if (GetComponent<DamageInvulnerability>() == null)
            {
                gameObject.AddComponent<DamageInvulnerability>();
            }
            if (GetComponent<PlayerHitPassThrough>() == null)
            {
                gameObject.AddComponent<PlayerHitPassThrough>();
            }
            // The Player layer does not collide with terrain, so a player without feet would walk through walls.
            PlayerFeet.Ensure(gameObject, out feet);
            if (GetComponent<PlayerBodySize>() == null)
            {
                gameObject.AddComponent<PlayerBodySize>();
            }
        }

        // Entry-Hold (user decision, 2026-11-26): after walking through a door the player stands still this long, so a
        // held key does not carry them straight onto what is in front of the door. Only movement stops.
        private float movementHoldUntil;
        public bool IsMovementHeld => Time.time < movementHoldUntil;

        public void HoldMovement(float seconds)
        {
            movementHoldUntil = Mathf.Max(movementHoldUntil, Time.time + Mathf.Max(0f, seconds));
            movement = Vector2.zero;
        }

        private void Update()
        {
            IsAimingAttack = false;
            if (Time.timeScale <= 0f) return;
            if (health.IsDead)
            {
                movement = Vector2.zero;
                return;
            }

            if (actionState.IsDashing)
            {
                Vector2 dashInput = ReadMovement();
                if (dashInput.sqrMagnitude > 0.001f)
                {
                    actionState.TryUpdateDashDirection(dashInput);
                    SetFacingDirection(dashInput);
                }

                movement = actionState.DashDirection;
                return;
            }

            if (actionState.IsCoastRecovering)
            {
                movement = actionState.DashDirection;
                return;
            }

            if (!actionState.CanMove)
            {
                movement = Vector2.zero;
                return;
            }

            movement = IsMovementHeld ? Vector2.zero : ReadMovement();
            PlayerProjectileAttack projectileAttack = GetComponent<PlayerProjectileAttack>();
            PlayerAttack meleeAttack = GetComponent<PlayerAttack>();
            bool hasAttack = (projectileAttack != null && projectileAttack.isActiveAndEnabled) ||
                             (meleeAttack != null && meleeAttack.isActiveAndEnabled);
            // Read the same input as the attacks, even between shots; movement must not override held aim.
            if (hasAttack && actionState.CanBasicAttack && PlayerAttack.TryReadAttackDirection(out Vector2 aim))
            {
                IsAimingAttack = true;
                SetFacingDirection(aim);
            }
            else if (movement.sqrMagnitude > 0.001f)
            {
                SetFacingDirection(movement);
            }
        }

        public void SetFacingDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0.001f) return;
            FacingDirection = direction.normalized;
            if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null && Mathf.Abs(direction.x) > 0.001f)
                spriteRenderer.flipX = direction.x > 0f;
        }

        // Boss-Pattern-4 (37번 §4): a velocity added to the player's own movement, such as a whirlwind's suction. The
        // source sets it every frame; it lapses on its own shortly after the source stops. Not applied during a dash
        // or a knockback.
        public const float ExternalPullLifetime = 0.1f;
        private Vector2 externalPull;
        private float externalPullUntil = float.NegativeInfinity;
        public Vector2 ExternalPull => Time.time <= externalPullUntil ? externalPull : Vector2.zero;

        public void ApplyExternalPull(Vector2 velocity)
        {
            externalPull = velocity;
            externalPullUntil = Time.time + ExternalPullLifetime;
        }

        private void FixedUpdate()
        {
            if (knockback != null && knockback.IsActive) return;
            bool dashing = actionState.IsDashing || actionState.IsCoastRecovering;
            float speedMultiplier = dashing ? actionState.DashSpeedMultiplier : 1f;
            body.linearVelocity = health.IsDead
                ? Vector2.zero
                : movement * CurrentMoveSpeed * speedMultiplier + (dashing ? Vector2.zero : ExternalPull);
        }

        public void StopImmediately()
        {
            movement = Vector2.zero;
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        public bool IsMoving => movement.sqrMagnitude > 0.001f && health != null && !health.IsDead;

        private static Vector2 ReadMovement()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return Vector2.zero;
            }

            Vector2 input = Vector2.zero;
            if (keyboard.aKey.isPressed) input.x -= 1f;
            if (keyboard.dKey.isPressed) input.x += 1f;
            if (keyboard.sKey.isPressed) input.y -= 1f;
            if (keyboard.wKey.isPressed) input.y += 1f;
            return input.normalized;
        }
    }
}
