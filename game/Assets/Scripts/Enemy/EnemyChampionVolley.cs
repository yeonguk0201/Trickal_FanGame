using System.Collections.Generic;
using System.Linq;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    // Variant-1 (docs/28 §8): the purple volley a 죽으면 4방향 탄 champion leaves where it died. A short purple flash
    // warns first, then plain enemy shots fly up, down, left and right (8 ways for 저혈당 요정-활발) at the light
    // tier of the champion's floor. Tele-1 (docs/42): the warning also draws a short arrow for each way the shots
    // will fly, the same chevron arrow as 저혈당 요정-활발's four-way warning (2026-12-14 user), and each shot is a white-cored purple orb with a dark rim, a glow and a short trail, instead of the
    // soft shadow dot that vanished on the floor. Speed, damage and warning time are unchanged. The volley is its own object carrying the floor, because the dead enemy is
    // destroyed at once. Room transitions remove a volley that has not fired yet.
    [DisallowMultipleComponent]
    public sealed class EnemyChampionVolley : MonoBehaviour
    {
        public const string ObjectName = "Champion Death Volley";
        // Implementation defaults (docs/28 §8.6).
        public const float TelegraphDuration = 0.3f;
        public const float ProjectileSpeed = 5f;
        public const float ProjectileLifetime = 1.2f;
        public const EnemyDamageTier DamageTier = EnemyDamageTier.Light;
        public const float FlashDiameter = 1f;
        // Under actors, over the floor (as the death blast telegraph).
        private const int FlashSortingOrder = 1;
        // The object stays until its shots expire, so their damage source stays a living object.
        private const float LingerAfterFire = ProjectileLifetime + 0.1f;

        public static readonly Color ShotColor = new(0.72f, 0.36f, 1f, 1f);
        private static readonly Color FlashColor = new(0.72f, 0.36f, 1f, 0.55f);
        // Tele-1: one short chevron arrow per direction, the lively fairy's four-way warning (same size).
        public const string PathName = "Shot Arrow";
        public const float ArrowLength = FourWayShooterController.WarningLength;
        public const float ArrowWidth = FourWayShooterController.WarningWidth;
        public const string GlowName = "Shot Glow";
        public const float GlowScale = 2.2f;
        public const float TrailSeconds = 0.12f;
        private static readonly Color RimColor = new(0.28f, 0.06f, 0.45f, 1f);
        private static readonly List<EnemyChampionVolley> live = new();
        private static Sprite shotSprite;
        private static Material lineMaterial;

        private Vector2[] directions;
        private SpriteRenderer flash;
        private LineRenderer[] paths = System.Array.Empty<LineRenderer>();
        private float destroyAt;

        public static IReadOnlyList<EnemyChampionVolley> Live
        {
            get
            {
                live.RemoveAll(item => item == null);
                return live;
            }
        }

        internal string SourceDisplayName { get; private set; }
        public float FireAt { get; private set; }
        public bool HasFired { get; private set; }
        public bool HasEnded { get; private set; }
        public int DirectionCount => directions?.Length ?? 0;
        public IReadOnlyList<EnemyProjectile> Shots { get; private set; } = System.Array.Empty<EnemyProjectile>();
        public IReadOnlyList<LineRenderer> Paths => paths;

        public static EnemyChampionVolley Spawn(Vector3 position, Transform parent, int floorNumber,
            IReadOnlyList<Vector2> configuredDirections, float now, GameObject source = null)
        {
            GameObject host = new(ObjectName);
            host.transform.SetParent(parent, false);
            host.transform.position = position;
            // The projectiles read their damage floor from their source.
            EnemyFloorLevel.Apply(host, Mathf.Max(1, floorNumber));
            EnemyChampionVolley volley = host.AddComponent<EnemyChampionVolley>();
            volley.SourceDisplayName = EnemyDamageName.From(source);
            volley.directions = (configuredDirections ?? EnemyChampionDeath.FourWays).ToArray();
            volley.FireAt = now + TelegraphDuration;

            GameObject ring = new("Flash");
            ring.transform.SetParent(host.transform, false);
            volley.flash = ring.AddComponent<SpriteRenderer>();
            volley.flash.sprite = GroundShadow.SharedSprite;
            volley.flash.sortingOrder = FlashSortingOrder;
            volley.CreatePaths();
            volley.ApplyFlash(now);
            if (!live.Contains(volley)) live.Add(volley);
            return volley;
        }

        public static void ClearAll()
        {
            foreach (EnemyChampionVolley volley in Live.ToArray()) volley.End();
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            Tick(Time.time);
        }

        public void Tick(float now)
        {
            if (HasEnded) return;
            if (!HasFired)
            {
                if (now < FireAt)
                {
                    ApplyFlash(now);
                    return;
                }

                Fire();
                destroyAt = now + LingerAfterFire;
                return;
            }

            if (now >= destroyAt) End();
        }

        public bool Fire()
        {
            if (HasFired) return false;
            HasFired = true;
            if (flash != null) flash.enabled = false;
            foreach (LineRenderer path in paths)
                if (path != null) path.enabled = false;
            EnemyProjectile[] shots = new EnemyProjectile[directions.Length];
            for (int index = 0; index < directions.Length; index++)
            {
                shots[index] = EnemyProjectile.Create(transform.position, directions[index], gameObject, DamageTier,
                    ProjectileSpeed, ProjectileLifetime, GroundShadow.SharedSprite);
                // EnemyProjectile parents itself to the source's parent: the room, not this short-lived object.
                DressShot(shots[index]);
            }

            Shots = shots;
            return true;
        }

        private void ApplyFlash(float now)
        {
            if (flash == null) return;
            float progress = TelegraphDuration > 0f ? Mathf.Clamp01((now - (FireAt - TelegraphDuration)) /
                                                                    TelegraphDuration) : 1f;
            flash.transform.localScale = Vector3.one * (FlashDiameter * Mathf.Lerp(0.4f, 1f, progress));
            Color color = FlashColor;
            color.a *= Mathf.Lerp(0.4f, 1f, progress);
            flash.color = color;
        }

        private void CreatePaths()
        {
            paths = new LineRenderer[directions.Length];
            for (int index = 0; index < directions.Length; index++)
            {
                GameObject line = new(PathName);
                line.transform.SetParent(transform, false);
                LineRenderer path = line.AddComponent<LineRenderer>();
                // World space: the arrow reads the line's ends as world points. The volley never moves.
                path.useWorldSpace = true;
                path.positionCount = 2;
                Vector3 direction = directions[index].normalized;
                path.SetPosition(0, transform.position);
                path.SetPosition(1, transform.position + direction * ArrowLength);
                path.startWidth = ArrowWidth;
                path.endWidth = ArrowWidth;
                path.numCapVertices = 2;
                path.sharedMaterial = LineMaterial;
                path.sortingLayerID = flash.sortingLayerID;
                path.sortingOrder = FlashSortingOrder;
                path.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                path.receiveShadows = false;
                paths[index] = path;
                ChargeWarningVisual.Bind(path, ArrowWidth, true);
            }
        }

        // Body sprite at the projectile's own scale (the hitbox), with a glow and a trail around it.
        private static void DressShot(EnemyProjectile shot)
        {
            if (shot == null || !shot.TryGetComponent(out SpriteRenderer renderer)) return;
            renderer.sprite = ShotSprite;
            renderer.color = Color.white;

            GameObject glowObject = new(GlowName);
            glowObject.transform.SetParent(shot.transform, false);
            glowObject.transform.localScale = Vector3.one * GlowScale;
            SpriteRenderer glow = glowObject.AddComponent<SpriteRenderer>();
            glow.sprite = GroundShadow.SharedSprite;
            glow.color = new Color(ShotColor.r, ShotColor.g, ShotColor.b, 0.6f);
            glow.sortingLayerID = renderer.sortingLayerID;
            glow.sortingOrder = renderer.sortingOrder - 1;

            TrailRenderer trail = shot.gameObject.AddComponent<TrailRenderer>();
            trail.time = TrailSeconds;
            trail.minVertexDistance = 0.03f;
            float width = shot.transform.lossyScale.x * 0.8f;
            trail.startWidth = width;
            trail.endWidth = 0f;
            trail.startColor = new Color(ShotColor.r, ShotColor.g, ShotColor.b, 0.7f);
            trail.endColor = new Color(ShotColor.r, ShotColor.g, ShotColor.b, 0f);
            trail.sharedMaterial = LineMaterial;
            trail.sortingLayerID = renderer.sortingLayerID;
            trail.sortingOrder = renderer.sortingOrder - 1;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material LineMaterial
        {
            get
            {
                if (lineMaterial != null) return lineMaterial;
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    lineMaterial = new Material(shader)
                        { name = "Champion volley lines", hideFlags = HideFlags.HideAndDontSave };
                return lineMaterial;
            }
        }

        // White core, purple body, dark purple rim with a soft edge; fills the sprite's unit square like the shadow
        // dot it replaces, so the drawn orb matches the shot's hitbox.
        public static Sprite ShotSprite
        {
            get
            {
                if (shotSprite != null) return shotSprite;
                const int size = 64;
                Texture2D texture = new(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Champion volley shot", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                };
                Color32[] pixels = new Color32[size * size];
                float pixel = 2f / size;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color body = Color.Lerp(Color.white, ShotColor, Mathf.SmoothStep(0f, 1f, (r - 0.3f) / 0.25f));
                    Color color = Color.Lerp(body, RimColor, Mathf.Clamp01((r - 0.76f) / pixel));
                    color.a = Mathf.Clamp01((1f - r) / pixel);
                    pixels[y * size + x] = color;
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                shotSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size, 0,
                    SpriteMeshType.FullRect);
                shotSprite.name = "Champion volley shot";
                shotSprite.hideFlags = HideFlags.HideAndDontSave;
                return shotSprite;
            }
        }

        public void End()
        {
            if (HasEnded) return;
            HasEnded = true;
            live.Remove(this);
            CombatEffectArtwork.Release(gameObject);
        }

        private void OnDestroy() => live.Remove(this);
    }
}
