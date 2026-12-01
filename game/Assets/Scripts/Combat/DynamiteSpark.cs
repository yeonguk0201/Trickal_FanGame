using System.Collections.Generic;
using TrickalFanGame.Audio;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Dynamite-0 (마리의 다이너마이트): a spark thrown by an exploding dynamite. Dynamite-1: it flies out visibly with a
    // trail, lands and fizzles over a red dashed circle that blinks faster and faster, then explodes there with
    // 폭발 머핀's small explosion, a little after the main blast. Each spark waits a bit longer than the previous
    // one, so the explosions come one by one. The spark only hurts enemies: the dynamite's self damage stays the
    // main blast's. Deterministic: never consumes UnityEngine.Random.
    [DisallowMultipleComponent]
    public sealed class DynamiteSpark : MonoBehaviour
    {
        public const float ExplosionRadius = 1f;
        // Landing distance as a share of the dynamite radius, so the sparks reach past the main circle.
        public const float LandingDistanceRatio = 0.9f;
        public const float FlightDuration = 0.4f;
        // Time on the ground before the first spark explodes; each later spark waits FlightStagger more.
        public const float LandedDelay = 0.3f;
        public const float FlightStagger = 0.12f;
        public const float ArcHeight = 0.9f;
        private const float FlightSize = 0.55f;
        private const float FizzleSize = 0.45f;
        // Above the dynamite burst (its drawing order and the layers just under it).
        private const int SortingOffset = 4;

        private static Sprite glowSprite;
        private static Material trailMaterial;

        private GameObject owner;
        private Health ownerHealth;
        private LayerMask enemyLayers;
        private Renderer sortingSource;
        private SpriteRenderer visual;
        private TrailRenderer trail;
        private DashedRadiusIndicator warning;
        private Vector2 start;
        private Vector2 landing;
        private float damage;
        private float startTime;
        private float explodeAt;
        private bool configured;

        public Vector2 Landing => landing;
        public float Damage => damage;
        public float StartTime => startTime;
        public float LandAt => startTime + FlightDuration;
        public float ExplodeAt => explodeAt;
        public DashedRadiusIndicator Warning => warning;
        public bool HasExploded { get; private set; }

        // `order` is the spark's place among the sparks of one dynamite (0 first).
        public static DynamiteSpark Throw(Vector2 center, Vector2 landing, int order, float damage,
            GameObject owner, Health ownerHealth, LayerMask enemyLayers, Renderer sortingSource, float currentTime)
        {
            var root = new GameObject("Dynamite Spark");
            root.transform.position = center;
            var spark = root.AddComponent<DynamiteSpark>();
            spark.owner = owner;
            spark.ownerHealth = ownerHealth;
            spark.enemyLayers = enemyLayers;
            spark.sortingSource = sortingSource;
            spark.start = center;
            spark.landing = landing;
            spark.damage = Mathf.Max(0f, damage);
            spark.startTime = currentTime;
            spark.explodeAt = currentTime + FlightDuration + LandedDelay + Mathf.Max(0, order) * FlightStagger;
            spark.configured = true;
            spark.CreateVisual();
            // The landing spot shows from the start, so the player sees where the extra explosion will be.
            spark.warning = DashedRadiusIndicator.Create(landing, ExplosionRadius, sortingSource, currentTime,
                spark.explodeAt - currentTime);
            return spark;
        }

        public static Vector2 PositionAt(Vector2 from, Vector2 to, float flightProgress)
        {
            float t = Mathf.Clamp01(flightProgress);
            return Vector2.Lerp(from, to, t) + Vector2.up * (4f * ArcHeight * t * (1f - t));
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Tick(Time.time);
        }

        public bool Tick(float currentTime)
        {
            if (!configured || HasExploded) return false;
            float elapsed = currentTime - startTime;
            transform.position = PositionAt(start, landing, elapsed / FlightDuration);
            if (visual != null)
            {
                bool landed = elapsed >= FlightDuration;
                // In flight the spark pulses gently; on the ground it fizzles quickly before it goes off.
                float size = landed
                    ? FizzleSize * (0.75f + 0.35f * Mathf.Abs(Mathf.Sin(elapsed * 55f)))
                    : FlightSize * (0.9f + 0.1f * Mathf.Sin(elapsed * 40f));
                visual.transform.localScale = Vector3.one * size;
            }
            if (warning != null) warning.RenderAt(currentTime);
            if (currentTime < explodeAt) return false;
            Explode();
            return true;
        }

        private void Explode()
        {
            HasExploded = true;
            transform.position = landing;
            if (warning != null) warning.Remove();
            warning = null;
            CombatSfx.Play(CombatSfxCue.MuffinExplosion);
            HashSet<Health> damaged = new();
            foreach (Collider2D hit in Physics2D.OverlapCircleAll(landing, ExplosionRadius, enemyLayers))
            {
                Health target = hit != null ? hit.GetComponentInParent<Health>() : null;
                if (target == null || target == ownerHealth || target.IsDead || !damaged.Add(target)) continue;
                target.TakeDamage(new DamageContext(owner != null ? owner : gameObject,
                    DamageSourceType.PlayerBomb, damage));
            }

            // The dynamite is gone by now, so the spark's own drawing gives the explosion its sorting.
            MuffinExplosionEffect.Play(landing, ExplosionRadius, owner != null ? owner.transform : null,
                visual != null ? visual : sortingSource);
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            if (warning != null) warning.Remove();
        }

        private void CreateVisual()
        {
            int layer = sortingSource != null ? sortingSource.sortingLayerID : 0;
            int order = (sortingSource != null ? sortingSource.sortingOrder : 0) + SortingOffset;

            var child = new GameObject("Spark");
            child.transform.SetParent(transform, false);
            visual = child.AddComponent<SpriteRenderer>();
            visual.sprite = GlowSprite();
            visual.color = new Color(1f, 0.9f, 0.45f, 1f);
            visual.sortingLayerID = layer;
            visual.sortingOrder = order;
            child.transform.localScale = Vector3.one * FlightSize;

            // A short orange streak behind the flying spark.
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.16f), new Keyframe(1f, 0f));
            trail.colorGradient = new Gradient
            {
                colorKeys = new[]
                {
                    new GradientColorKey(new Color(1f, 0.92f, 0.5f), 0f),
                    new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f),
                },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) },
            };
            trail.sortingLayerID = layer;
            trail.sortingOrder = order - 1;
            trail.sharedMaterial = TrailMaterial();
            trail.emitting = Application.isPlaying;
        }

        private static Material TrailMaterial()
        {
            if (trailMaterial != null) return trailMaterial;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
                trailMaterial = new Material(shader) { name = "Dynamite spark trail", hideFlags = HideFlags.DontSave };
            return trailMaterial;
        }

        // A soft round glow made once in code, so the spark needs no extra asset.
        private static Sprite GlowSprite()
        {
            if (glowSprite != null) return glowSprite;
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Dynamite spark glow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float distance = new Vector2(x - half, y - half).magnitude / half;
                float alpha = Mathf.Clamp01(1f - distance);
                alpha *= alpha;
                byte core = (byte)(255 * Mathf.Clamp01(1.4f - distance * 1.6f));
                pixels[y * size + x] = new Color32(255, (byte)Mathf.Max(core, (byte)200), core, (byte)(255 * alpha));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            glowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0,
                SpriteMeshType.FullRect);
            glowSprite.name = "Dynamite spark glow";
            glowSprite.hideFlags = HideFlags.DontSave;
            return glowSprite;
        }
    }
}
