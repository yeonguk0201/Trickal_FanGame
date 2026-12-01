using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    public enum EnemyLeapState { Resting, Crouching, Airborne, Landing }

    /// <summary>
    /// 불효자손-활발 (2026-11-23): travels only by quick, slightly erratic leaps toward the player and hurts on landing.
    /// The picture rises above its ground shadow. While airborne it can neither be hit nor hit: attacks pass under it
    /// and it only hurts on landing. The feet stay on the floor collider, so a leap still stops at walls, high
    /// obstacles (trees) and pits; a low obstacle is leapt over when a clear landing spot lies beyond it (Leaper-Hop).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Health), typeof(KnockbackReceiver))]
    [RequireComponent(typeof(EnemyBehaviorContext), typeof(EnemyAttackArtwork))]
    public sealed class EnemyLeapController : MonoBehaviour, IKnockbackPushBlocker
    {
        public const float MaximumTurnDegrees = 35f;

        [SerializeField, Min(0f)] private float detectionRange = 12f;
        [SerializeField, Min(0.1f)] private float leapDistance = 3.2f;
        [SerializeField, Min(0.01f)] private float crouchDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float airDuration = 0.58f;
        [SerializeField, Min(0f)] private float jumpHeight = 1.5f;
        [SerializeField, Min(0f)] private float landingDuration = 0.2f;
        [SerializeField, Min(0f)] private float minimumRest = 0.15f;
        [SerializeField, Min(0f)] private float maximumRest = 0.45f;
        [SerializeField, Min(0.05f)] private float landingRadius = 0.85f;
        [SerializeField] private EnemyDamageTier damageTier = EnemyDamageTier.Light;

        private Rigidbody2D body;
        private EnemyBehaviorContext behavior;
        private EnemyAttackArtwork artwork;
        private EnemyHopMotion hop;
        private Health health;
        private Collider2D hitbox;
        private EnemyObstacleNavigator.TerrainFootprint terrain;
        private float stateStartedAt;
        private float stateEndsAt;
        private Vector2 leapVelocity;
        private readonly List<Collider2D> leapOverObstacles = new();
        private readonly List<Collider2D> ownColliders = new();
        private readonly EnemyObstacleNavigator navigator = new();

        public EnemyLeapState State { get; private set; } = EnemyLeapState.Resting;
        public float LeapDistance => leapDistance;
        public float JumpHeight => jumpHeight;
        public float AirDuration => airDuration;
        public bool IsAirborne { get; private set; }
        public float LandingRadius => landingRadius;
        public EnemyDamageTier DamageTier => damageTier;
        public bool BlocksKnockbackPush => State == EnemyLeapState.Airborne;

        public void Configure(float detection, float distance, float crouch, float air, float height, float landing,
            float restMin, float restMax, float radius, EnemyDamageTier tier)
        {
            detectionRange = Mathf.Max(0f, detection);
            leapDistance = Mathf.Max(0.1f, distance);
            crouchDuration = Mathf.Max(0.01f, crouch);
            airDuration = Mathf.Max(0.01f, air);
            jumpHeight = Mathf.Max(0f, height);
            landingDuration = Mathf.Max(0f, landing);
            minimumRest = Mathf.Max(0f, restMin);
            maximumRest = Mathf.Max(minimumRest, restMax);
            landingRadius = Mathf.Max(0.05f, radius);
            damageTier = tier;
        }

        // roll is uniform in [0, 1). Squared toward zero, so most leaps go at the player and a few veer off.
        public static Vector2 ChooseDirection(Vector2 toward, float roll)
        {
            Vector2 forward = toward.sqrMagnitude > 0.0001f ? toward.normalized : Vector2.right;
            float signed = Mathf.Clamp01(roll) * 2f - 1f;
            float radians = Mathf.Sign(signed) * signed * signed * MaximumTurnDegrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            return new Vector2(forward.x * cos - forward.y * sin, forward.x * sin + forward.y * cos);
        }

        // Height of the picture at progress 0~1 of the jump.
        public static float ArcHeight(float progress, float height)
        {
            float p = Mathf.Clamp01(progress);
            return 4f * height * p * (1f - p);
        }

        // Public so verification can check the airborne rule without running physics.
        public void SetAirborne(bool airborne)
        {
            if (health == null) health = GetComponent<Health>();
            if (hitbox == null) hitbox = GetComponent<Collider2D>();
            if (hop == null) hop = GetComponent<EnemyHopMotion>();
            IsAirborne = airborne;
            health.SetInvulnerable(airborne);
            if (hitbox != null) hitbox.enabled = !airborne;
            SetLeapOverIgnored(airborne);
            if (!airborne && hop != null) hop.HoldLift(-1f);
        }

        // Leaper-Hop: the feet pass through the low obstacles this leap goes over, and meet them again on landing.
        private void SetLeapOverIgnored(bool ignored)
        {
            if (leapOverObstacles.Count == 0) return;
            if (body == null) body = GetComponent<Rigidbody2D>();
            body.GetAttachedColliders(ownColliders);
            foreach (Collider2D obstacle in leapOverObstacles)
            {
                if (obstacle == null) continue;
                foreach (Collider2D own in ownColliders)
                    if (own != null && !own.isTrigger) Physics2D.IgnoreCollision(own, obstacle, ignored);
            }

            if (ignored) return;
            leapOverObstacles.Clear();
            // A leap cut short in the air (stun, lost target) may come down on the obstacle; step off to the nearest
            // clear spot instead of sticking inside it.
            Vector2 feet = terrain.Center(transform.position);
            if (!RoomMovementClass.IsWalkable(feet, terrain.Radius) &&
                RoomMovementClass.TryFindNearestWalkablePoint(feet, terrain.Radius, leapDistance, out Vector2 clear))
                body.position += clear - feet;
        }

        private void Awake()
        {
            hop = GetComponent<EnemyHopMotion>();
            body = GetComponent<Rigidbody2D>();
            behavior = GetComponent<EnemyBehaviorContext>();
            behavior.Initialize();
            artwork = GetComponent<EnemyAttackArtwork>();
            terrain = EnemyObstacleNavigator.ResolveFootprint(gameObject);
        }

        private void OnDisable() => Interrupt();

        private void Update()
        {
            if (State == EnemyLeapState.Airborne && hop != null)
                hop.HoldLift(ArcHeight((Time.time - stateStartedAt) / airDuration, jumpHeight));
        }

        private void FixedUpdate()
        {
            float now = Time.time;
            if (!behavior.TryAcquireOrAlert(detectionRange) || behavior.IsActionSuppressed)
            {
                Interrupt();
                behavior.StopForSuppression();
                return;
            }

            switch (State)
            {
                case EnemyLeapState.Resting:
                    body.linearVelocity = Vector2.zero;
                    if (now >= stateEndsAt) BeginCrouch(now);
                    break;
                case EnemyLeapState.Crouching:
                    body.linearVelocity = Vector2.zero;
                    if (now >= stateEndsAt) BeginAir(now);
                    break;
                case EnemyLeapState.Airborne:
                    body.linearVelocity = leapVelocity;
                    artwork.HoldPose(artwork.GetFrame(now - stateStartedAt < airDuration * 0.5f ? 1 : 2));
                    if (now >= stateEndsAt) Land(now);
                    break;
                case EnemyLeapState.Landing:
                    body.linearVelocity = Vector2.zero;
                    if (now >= stateEndsAt) Rest(now);
                    break;
            }
        }

        // Leaper-Hop (2026-11-30): how far a leap goes. Walls, high obstacles and pits stop it at hardLimit. A low
        // obstacle (firstLow, the distance to the first one in the way) is leapt over only when a clear landing spot
        // lies beyond it; otherwise the leap stops in front of it as before. landsAt reports whether a body fits there.
        public static float ResolveLeapDistance(float wanted, float hardLimit, float firstLow,
            System.Func<float, bool> landsAt)
        {
            float far = Mathf.Min(wanted, hardLimit);
            if (firstLow >= far) return far;
            for (float distance = far; distance > firstLow + 0.0001f; distance -= LandingSearchStep)
                if (landsAt(distance)) return distance;
            return firstLow;
        }

        public const float LandingSearchStep = 0.1f;

        // Leaper-Path (2026-11-30): a straight leap cut shorter than this by a wall or tree is not taken; the leap
        // follows the walking path around the blocker instead of hopping in place against it.
        public const float MinimumUsefulLeap = 0.6f;

        // True when the straight leap is blocked too early to be worth taking and the path should be used instead.
        public static bool ShouldFollowPath(float planned, float wanted) =>
            planned < Mathf.Min(MinimumUsefulLeap, wanted * 0.5f);

        private void BeginCrouch(float now)
        {
            Vector2 toward = behavior.Target.position - transform.position;
            Vector2 direction = ChooseDirection(toward, Random.value);
            float wanted = Mathf.Min(leapDistance, toward.magnitude + 0.3f);
            float distance = PlanLeap(direction, wanted);
            if (ShouldFollowPath(distance, wanted))
            {
                // Still boxed in: rest and try again instead of jumping into the wall.
                if (!TryPlanPathLeap(now, wanted, out direction, out distance))
                {
                    leapOverObstacles.Clear();
                    Rest(now);
                    return;
                }
            }

            leapVelocity = direction * (distance / airDuration);
            artwork.HoldFacing(direction);
            artwork.HoldPose(artwork.GetFrame(0));
            Enter(EnemyLeapState.Crouching, now, crouchDuration);
        }

        // Leaper-Path-2 (2026-12-02): the walking path is planned with a body slightly thinner than the feet, so its
        // direction grazes the corner it goes around and a full-size leap along it stopped at once, every time, and the
        // leaper rested in place against the tree. The leap now aims at the farthest path waypoint it can reach at
        // full size; failing that, it turns off the path toward whichever leap gains the most ground.
        public const float WaypointReachTolerance = 0.1f;
        private static readonly float[] DetourAngles = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };

        private bool TryPlanPathLeap(float now, float wanted, out Vector2 direction, out float distance)
        {
            direction = Vector2.zero;
            distance = 0f;
            Vector2 heading = navigator.GetMoveDirection(transform.position, behavior.Target.position, terrain, now);
            // At the goal, or holding at the point nearest an unreachable one.
            if (heading.sqrMagnitude <= 0.0001f) return false;

            Vector2 feet = terrain.Center(transform.position);
            IReadOnlyList<Vector2> path = navigator.Path;
            for (int index = path.Count - 1; index >= navigator.PathIndex; index--)
            {
                Vector2 toWaypoint = path[index] - feet;
                float reach = toWaypoint.magnitude;
                if (reach <= 0.0001f) continue;
                Vector2 candidate = toWaypoint / reach;
                float planned = PlanLeap(candidate, wanted);
                if (ShouldFollowPath(planned, wanted) ||
                    planned < Mathf.Min(reach, wanted) - WaypointReachTolerance) continue;
                direction = candidate;
                distance = planned;
                return true;
            }

            float bestScore = 0f;
            foreach (float angle in DetourAngles)
            {
                Vector2 candidate = Rotate(heading, angle);
                float planned = PlanLeap(candidate, wanted);
                if (ShouldFollowPath(planned, wanted)) continue;
                // Ground gained along the path, with a sideways step still worth something over resting.
                float score = planned * (1f + Mathf.Cos(angle * Mathf.Deg2Rad));
                if (score <= bestScore) continue;
                bestScore = score;
                direction = candidate;
            }

            if (bestScore <= 0f) return false;
            // Plan the chosen leap again so the low obstacles it passes over are the ones remembered.
            distance = PlanLeap(direction, wanted);
            return true;
        }

        private static Vector2 Rotate(Vector2 vector, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            return new Vector2(vector.x * cos - vector.y * sin, vector.x * sin + vector.y * cos);
        }

        // Whether moving from point along direction goes into a collider the point is touching or inside.
        public static bool PushesInto(Collider2D collider, Vector2 point, Vector2 direction)
        {
            Vector2 outward = point - collider.ClosestPoint(point);
            return outward.sqrMagnitude <= 0.000001f || Vector2.Dot(outward, direction) < 0f;
        }

        // How far a leap along direction goes, and which low obstacles it passes over (leapOverObstacles).
        private float PlanLeap(Vector2 direction, float wanted)
        {
            Vector2 start = terrain.Center(transform.position);
            float hardLimit = wanted, firstLow = wanted;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(start, terrain.Radius, direction, wanted,
                EnemyObstacleNavigator.ObstacleMask);
            for (int index = 0; index < hits.Length; index++)
            {
                RaycastHit2D hit = hits[index];
                if (hit.collider == null || hit.collider.isTrigger) continue;
                // A cast reports what the feet already touch at distance 0 in every direction. Leaping along or away
                // from it is free, so only a touch the leap would push into counts.
                if (hit.distance <= 0.0001f && !PushesInto(hit.collider, start, direction))
                {
                    hits[index] = default;
                    continue;
                }

                if (RoomMovementClass.IsLowObstacle(hit.collider)) firstLow = Mathf.Min(firstLow, hit.distance);
                else hardLimit = Mathf.Min(hardLimit, hit.distance);
            }

            float distance = ResolveLeapDistance(wanted, hardLimit, firstLow,
                d => RoomMovementClass.IsWalkable(start + direction * d, terrain.Radius));
            // Only the low obstacles the leap actually passes over are ignored while it is in the air.
            leapOverObstacles.Clear();
            if (distance > firstLow)
                foreach (RaycastHit2D hit in hits)
                    if (hit.collider != null && !hit.collider.isTrigger && hit.distance < distance &&
                        RoomMovementClass.IsLowObstacle(hit.collider))
                        leapOverObstacles.Add(hit.collider);
            return distance;
        }

        private void BeginAir(float now)
        {
            EnemyProjectile.PlayAttackSound(gameObject);
            SetAirborne(true);
            Enter(EnemyLeapState.Airborne, now, airDuration);
        }

        private void Land(float now)
        {
            SetAirborne(false);
            body.linearVelocity = Vector2.zero;
            artwork.HoldPose(artwork.GetFrame(3));
            Enter(EnemyLeapState.Landing, now, landingDuration);
            if (!behavior.HasLivingTarget ||
                ((Vector2)behavior.Target.position - (Vector2)transform.position).sqrMagnitude >
                landingRadius * landingRadius) return;
            Health target = behavior.TargetHealth;
            if (target.GetComponent<PlayerMovement>() == null) return;
            target.GetComponent<PlayerDeathReason>()?.SetReason("ENEMY");
            target.TakeDamage(HealthUnits.CreateEnemyDamageContext(gameObject, DamageSourceType.EnemyMelee, damageTier));
        }

        private void Rest(float now)
        {
            artwork.HoldPose(null);
            artwork.HoldFacing(Vector2.zero);
            Enter(EnemyLeapState.Resting, now,
                EnemyVariant.AttackIntervalOf(this, Random.Range(minimumRest, maximumRest)));
        }

        private void Enter(EnemyLeapState state, float now, float duration)
        {
            State = state;
            stateStartedAt = now;
            stateEndsAt = now + duration;
        }

        private void Interrupt()
        {
            if (State == EnemyLeapState.Resting) return;
            if (IsAirborne) SetAirborne(false);
            artwork?.HoldPose(null);
            artwork?.HoldFacing(Vector2.zero);
            Enter(EnemyLeapState.Resting, Time.time, minimumRest);
        }
    }
}
