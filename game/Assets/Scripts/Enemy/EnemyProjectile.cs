using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using TrickalFanGame.Run;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public sealed class EnemyProjectile : MonoBehaviour
    {
        private Rigidbody2D body;
        private GameObject owner;
        private DamageContext damageContext;
        private float expiresAt;

        public bool IsLaunched { get; private set; }
        public Vector2 Velocity => body != null ? body.linearVelocity : Vector2.zero;
        public DamageContext DamageContext => damageContext;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
        }

        public static EnemyProjectile Create(
            Vector2 position,
            Vector2 direction,
            GameObject source,
            EnemyDamageTier damageTier,
            float speed,
            float lifetime,
            Sprite sprite,
            bool authoredArtwork = false,
            float drawnScale = ProjectileSizing.DrawnEnemyScale)
        {
            position = LaunchOrigin(source, position, authoredArtwork, drawnScale);
            GameObject projectileObject = new("Enemy Projectile");
            if (source != null && source.transform.parent != null)
            {
                projectileObject.transform.SetParent(source.transform.parent);
            }

            projectileObject.transform.position = position;
            SpriteRenderer renderer = projectileObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = authoredArtwork ? Color.white : new Color(0.2f, 0.8f, 1f);
            // Authored projectile points left; rotating the artwork leaves the circular hitbox unaffected.
            if (authoredArtwork && direction.sqrMagnitude > 0.001f)
                renderer.transform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 180f);

            Rigidbody2D projectileBody = projectileObject.AddComponent<Rigidbody2D>();
            projectileBody.bodyType = RigidbodyType2D.Kinematic;
            projectileBody.gravityScale = 0f;
            CircleCollider2D collider = projectileObject.AddComponent<CircleCollider2D>();
            collider.isTrigger = true;
            // Variant-0: an elite's shots are 1.5x, drawing and hitbox together.
            ProjectileSizing.Apply(projectileObject.transform, collider,
                (authoredArtwork ? drawnScale : ProjectileSizing.RangedEnemyScale) *
                EnemyVariant.ProjectileScaleOf(source));

            EnemyProjectile projectile = projectileObject.AddComponent<EnemyProjectile>();
            projectile.Launch(direction, source, damageTier, speed, lifetime);
            PlayAttackSound(source);
            return projectile;
        }

        // Sound-1: an ordinary enemy attacking. A four-way volley spawns its
        // shots on one frame, and the cue's retrigger guard folds them into a
        // single sound. Bosses voice their own patterns and stay out of it.
        public static void PlayAttackSound(GameObject source)
        {
            if (source != null && source.GetComponentInParent<BossController>() != null) return;
            CombatSfx.Play(CombatSfxCue.EnemyAttack);
        }

        public static float LaunchRadiusOf(GameObject source, bool authoredArtwork,
            float drawnScale = ProjectileSizing.DrawnEnemyScale)
        {
            float scale = (authoredArtwork ? drawnScale : ProjectileSizing.RangedEnemyScale) *
                          EnemyVariant.ProjectileScaleOf(source);
            return ProjectileSizing.WorldCollisionRadius(scale);
        }

        public static Vector2 LaunchOrigin(GameObject shooter, Vector2 desired, bool authoredArtwork,
            float drawnScale = ProjectileSizing.DrawnEnemyScale)
        {
            return ClearLaunchPosition(shooter, desired, LaunchRadiusOf(shooter, authoredArtwork, drawnScale));
        }

        // Hitbox-2: only the feet meet walls, so the root of an enemy pressed against a wall can sit on or inside
        // it. A shot born overlapping Environment would vanish on its first frame, so the launch slides toward the
        // feet center, which always stands clear of walls and is wider than any enemy shot, until the shot fits.
        public static Vector2 ClearLaunchPosition(GameObject shooter, Vector2 desired, float radius)
        {
            int mask = LayerMask.GetMask("Environment");
            if (Physics2D.OverlapCircle(desired, radius, mask) == null) return desired;
            EnemyFeet feet = shooter != null ? shooter.GetComponentInChildren<EnemyFeet>() : null;
            if (feet == null || !feet.isActiveAndEnabled || feet.Collider == null || !feet.Collider.enabled)
                return desired;

            Vector2 feetCenter = feet.WorldCenter;
            for (int step = 1; step < LaunchSearchSteps; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, feetCenter, step / (float)LaunchSearchSteps);
                if (Physics2D.OverlapCircle(candidate, radius, mask) == null) return candidate;
            }

            return feetCenter;
        }

        private const int LaunchSearchSteps = 8;

        public void Launch(
            Vector2 direction,
            GameObject source,
            EnemyDamageTier damageTier,
            float speed,
            float lifetime)
        {
            if (body == null)
            {
                body = GetComponent<Rigidbody2D>();
            }

            owner = source;
            damageContext = HealthUnits.CreateEnemyDamageContext(source, DamageSourceType.EnemyProjectile, damageTier);
            body.linearVelocity = direction.sqrMagnitude > 0.001f
                ? direction.normalized * Mathf.Max(0f, speed) * Run.RunDifficulty.Current.projectileSpeed
                : Vector2.zero;
            expiresAt = Time.time + Mathf.Max(0.01f, lifetime) * Run.RunDifficulty.Current.rangedDistance
                / Run.RunDifficulty.Current.projectileSpeed;
            IsLaunched = true;
        }

        private void Update()
        {
            TickLifetime(Time.time);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryHit(other);
        }

        public void TickLifetime(float currentTime)
        {
            if (IsLaunched && currentTime >= expiresAt)
            {
                Expire();
            }
        }

        // Range-0: travel distance = lifetime × speed per enemy. Reaching the end of the range is kept apart from
        // hits so an end-of-range visual asset can attach here later. For now it disappears immediately.
        private void Expire()
        {
            StopAtBoundary();
        }

        public bool TryHit(Collider2D other)
        {
            if (!IsLaunched || other == null ||
                (owner != null && other.transform.IsChildOf(owner.transform)))
            {
                return false;
            }

            if (other.GetComponentInParent<DoorController>() != null ||
                other.gameObject.layer == LayerMask.NameToLayer("Environment"))
            {
                StopAtBoundary();
                return true;
            }

            Health target = other.GetComponentInParent<Health>();
            if (target == null || target.IsDead || target.GetComponent<PlayerMovement>() == null)
            {
                return false;
            }

            target.GetComponent<PlayerDeathReason>()?.SetReason("ENEMY");
            target.TakeDamage(damageContext);
            StopAtBoundary();
            return true;
        }

        public void StopAtBoundary()
        {
            if (!IsLaunched)
            {
                return;
            }

            IsLaunched = false;
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }
    }
}
