using TrickalFanGame.Enemy;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Visual only: when 림의 낫 executes an enemy, the scythe's own artwork pops in over that enemy's head, always the
    // same size, and reaps down fast through about 110 degrees. The red diagonal slash is cut across the enemy's body
    // the moment it is executed, with red shards bursting off the cut, and a faint, see-through red aura glows behind
    // the enemy with a few embers drifting up out of it. Separate layers (scythe, slash, aura, particles) so each
    // one's size, timing and opacity can be tuned on its own. It stands on its own in the world, because the enemy is
    // removed the moment it dies (its defeat picture flies off separately). Health spawns it; the execution rule
    // stays in PlayerStats.Executes. Deterministic: never consumes UnityEngine.Random.
    [DisallowMultipleComponent]
    public sealed class ScytheExecuteMark : MonoBehaviour
    {
        public const string ObjectName = "VFX scythe execute mark";
        public const string IconArtwork = "UserArtwork/artifact-rim-scythe";
        // The scythe's square artwork side in world units, the same over every enemy.
        public const float ScytheSide = 0.7f;
        // Gap between the head and the artwork's bottom, as a share of the artwork side.
        public const float GapShare = 0.05f;
        public const float FallbackHeight = 0.6f;

        // Scythe: pops in raised, reaps down clockwise through SwingDegrees, holds, then rises and fades.
        public const float PopSeconds = 0.08f;
        public const float SwingSeconds = 0.1f;
        public const float SwingStartAngle = 55f;
        public const float SwingDegrees = 110f;
        public const float HoldUntil = 0.45f;
        public const float Lifetime = 0.8f;
        public const float PopScale = 1.25f;
        public const float Rise = 0.3f;
        // How far the scythe dips toward the enemy at the bottom of the swing, as a share of its side.
        public const float DipShare = 0.22f;

        // Slash: drawn from the upper left to the lower right the moment the enemy is executed, then thins and fades.
        public const float SlashAt = 0f;
        public const float SlashDrawSeconds = 0.06f;
        public const float SlashHoldSeconds = 0.14f;
        public const float SlashEnd = 0.5f;
        public const float SlashAngle = -35f;
        // Slash length as a share of the enemy drawing's larger side, and thickness as a share of that length.
        public const float SlashLengthShare = 1.35f;
        public const float SlashMinLength = 0.8f;
        public const float SlashMaxLength = 2.4f;
        public const float SlashThicknessShare = 0.17f;
        public static readonly Color SlashEdgeColor = new(0.86f, 0.04f, 0.1f, 1f);

        // Aura: a soft, faint red glow behind the enemy; it is brightest right at the execution.
        public const float AuraSizeShare = 1.7f;
        public const float AuraMinSize = 1f;
        public const float AuraMaxSize = 3f;
        public const float AuraInSeconds = 0.08f;
        public const float AuraOpacity = 0.3f;
        public const float AuraSlashBoost = 0.18f;
        public static readonly Color AuraColor = new(0.9f, 0.06f, 0.12f, 1f);

        // Shards burst off the cut as the slash passes them; embers drift up out of the aura.
        public const int ShardCount = 12;
        public const float ShardMinLife = 0.22f;
        public const float ShardMaxLife = 0.42f;
        public const float ShardMinSpeed = 2.4f;
        public const float ShardMaxSpeed = 4.6f;
        public const float ShardDrag = 7f;
        public const float ShardMinSize = 0.07f;
        public const float ShardMaxSize = 0.13f;
        public const int EmberCount = 7;
        public const float EmberMinSpeed = 0.45f;
        public const float EmberMaxSpeed = 0.9f;
        public const float EmberSize = 0.07f;
        public static readonly Color ShardColor = new(1f, 0.22f, 0.25f, 1f);
        public static readonly Color EmberColor = new(1f, 0.35f, 0.3f, 1f);

        private const int SlashTextureWidth = 128;
        private const int SlashTextureHeight = 32;
        private const int AuraTextureSize = 64;
        private const int SparkTextureSize = 32;

        private static Sprite slashSprite;
        private static Sprite auraSprite;
        private static Sprite sparkSprite;
        private static int nextSeed = 1;

        private SpriteRenderer icon;
        private SpriteRenderer slash;
        private SpriteRenderer aura;
        private Particle[] shards;
        private Particle[] embers;
        private Vector3 anchor;
        private Vector3 bodyCenter;
        private float slashLength;
        private float auraSize;
        private float startedAt;
        private bool runtime;

        private struct Particle
        {
            public SpriteRenderer Renderer;
            public Vector3 Origin;
            public Vector2 Velocity;
            public float Delay;
            public float Life;
            public float Size;
            public float Sway;
        }

        public SpriteRenderer Icon => icon;
        public SpriteRenderer Slash => slash;
        public SpriteRenderer Aura => aura;
        // The artwork's square side in world units.
        public float Side { get; private set; }
        public float Opacity { get; private set; }
        public float SlashOpacity { get; private set; }
        public float AuraAlpha { get; private set; }
        // Particles drawn at the last RenderAt.
        public int VisibleParticles { get; private set; }
        public int ParticleCount => (shards?.Length ?? 0) + (embers?.Length ?? 0);
        // Top of the enemy's drawing in world space when it was executed.
        public float HeadY { get; private set; }
        // Centre of the enemy's drawing in world space when it was executed; the slash crosses it.
        public Vector3 BodyCenter => bodyCenter;
        public float SlashLength => slashLength;

        // Called by Health on the hit that executes. Also the verifier's entry point outside Play Mode, where
        // nothing moves until RenderAt is called.
        public static ScytheExecuteMark Spawn(Health target)
        {
            if (target == null) return null;
            Sprite scythe = Resources.Load<Sprite>(IconArtwork);
            if (scythe == null) return null;

            SpriteRenderer body = EnemyDefeatAnimation.FindBody(target.gameObject);
            Bounds bounds = body != null && body.sprite != null
                ? body.bounds
                : new Bounds(target.transform.position + Vector3.up * FallbackHeight * 0.5f,
                    new Vector3(FallbackHeight, FallbackHeight, 0f));
            float larger = Mathf.Max(bounds.size.x, bounds.size.y);

            var owner = new GameObject(ObjectName);
            ScytheExecuteMark mark = owner.AddComponent<ScytheExecuteMark>();
            mark.Side = ScytheSide;
            mark.HeadY = bounds.max.y;
            mark.bodyCenter = new Vector3(bounds.center.x, bounds.center.y, 0f);
            mark.anchor = new Vector3(bounds.center.x, bounds.max.y + ScytheSide * (0.5f + GapShare), 0f);
            mark.slashLength = Mathf.Clamp(larger * SlashLengthShare, SlashMinLength, SlashMaxLength);
            mark.auraSize = Mathf.Clamp(larger * AuraSizeShare, AuraMinSize, AuraMaxSize);
            owner.transform.position = mark.bodyCenter;

            int layer = body != null ? body.sortingLayerID : 0;
            int order = body != null ? body.sortingOrder : 0;
            mark.aura = CreateLayer(owner.transform, "Aura", AuraSprite(), layer, order - 1);
            mark.slash = CreateLayer(owner.transform, "Slash", SlashSprite(), layer, order + 19);
            mark.icon = CreateLayer(owner.transform, "Scythe", scythe, layer, order + 20);
            mark.CreateParticles(layer, order, nextSeed++);

            mark.runtime = Application.isPlaying;
            mark.startedAt = Application.isPlaying ? Time.time : 0f;
            mark.RenderAt(0f);
            return mark;
        }

        private static SpriteRenderer CreateLayer(Transform parent, string name, Sprite sprite, int layer, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void CreateParticles(int layer, int order, int seed)
        {
            var random = new System.Random(seed * 7919);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

            float radians = SlashAngle * Mathf.Deg2Rad;
            var along = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            var across = new Vector2(-along.y, along.x);
            Vector3 slashStart = bodyCenter - (Vector3)along * (slashLength * 0.5f);

            shards = new Particle[ShardCount];
            for (int i = 0; i < ShardCount; i++)
            {
                // Spread evenly along the cut, each flung off to one side and onward with the blade.
                float u = Mathf.Lerp(0.12f, 0.88f, (i + (float)random.NextDouble()) / ShardCount);
                float sideSign = i % 2 == 0 ? 1f : -1f;
                Vector2 direction = (across * sideSign * Range(0.6f, 1f) + along * Range(0.3f, 0.9f)).normalized;
                shards[i] = new Particle
                {
                    Renderer = CreateLayer(transform, "Shard", SparkSprite(), layer, order + 21),
                    Origin = slashStart + (Vector3)along * (slashLength * u),
                    Velocity = direction * Range(ShardMinSpeed, ShardMaxSpeed),
                    Delay = SlashAt + SlashDrawSeconds * u,
                    Life = Range(ShardMinLife, ShardMaxLife),
                    Size = Range(ShardMinSize, ShardMaxSize),
                };
            }

            embers = new Particle[EmberCount];
            for (int i = 0; i < EmberCount; i++)
            {
                float angle = Range(0f, Mathf.PI * 2f);
                float radius = auraSize * 0.35f * Mathf.Sqrt((float)random.NextDouble());
                embers[i] = new Particle
                {
                    Renderer = CreateLayer(transform, "Ember", SparkSprite(), layer, order - 1),
                    Origin = bodyCenter + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.6f, 0f) * radius,
                    Velocity = Vector2.up * Range(EmberMinSpeed, EmberMaxSpeed),
                    Delay = Range(0f, 0.2f),
                    Life = Range(0.4f, Lifetime - 0.2f),
                    Size = EmberSize * Range(0.7f, 1.2f),
                    Sway = Range(-0.08f, 0.08f),
                };
            }
        }

        // Pops in big and settles; holds through the swing; then rises and fades.
        public static float OpacityAt(float elapsed)
        {
            if (elapsed < 0f || elapsed >= Lifetime) return 0f;
            if (elapsed < PopSeconds) return Mathf.SmoothStep(0f, 1f, elapsed / PopSeconds);
            if (elapsed <= HoldUntil) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (elapsed - HoldUntil) / (Lifetime - HoldUntil));
        }

        // Clockwise degrees swung so far: a fast reap that slams through and stops.
        public static float SwingAt(float elapsed)
        {
            float t = Mathf.Clamp01(elapsed / SwingSeconds);
            return SwingDegrees * (1f - (1f - t) * (1f - t) * (1f - t));
        }

        // Share of the slash's length drawn so far.
        public static float SlashDrawnAt(float elapsed) =>
            Mathf.Clamp01((elapsed - SlashAt) / SlashDrawSeconds);

        public static float SlashOpacityAt(float elapsed)
        {
            if (elapsed < SlashAt || elapsed >= SlashEnd) return 0f;
            float fadeFrom = SlashAt + SlashDrawSeconds + SlashHoldSeconds;
            if (elapsed <= fadeFrom) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (elapsed - fadeFrom) / (SlashEnd - fadeFrom));
        }

        public static float AuraAlphaAt(float elapsed)
        {
            if (elapsed < 0f || elapsed >= Lifetime) return 0f;
            // Already half lit on the execution frame, so it lands with the slash.
            float fadeIn = Mathf.Lerp(0.5f, 1f, Mathf.SmoothStep(0f, 1f, elapsed / AuraInSeconds));
            float fadeOut = elapsed <= HoldUntil
                ? 1f
                : 1f - Mathf.SmoothStep(0f, 1f, (elapsed - HoldUntil) / (Lifetime - HoldUntil));
            float boost = elapsed >= SlashAt ? AuraSlashBoost * Mathf.Exp(-(elapsed - SlashAt) / 0.15f) : 0f;
            return (AuraOpacity + boost) * fadeIn * fadeOut;
        }

        public void RenderAt(float elapsed)
        {
            RenderScythe(elapsed);
            RenderSlash(elapsed);
            RenderAura(elapsed);
            VisibleParticles = RenderShards(elapsed) + RenderEmbers(elapsed);
        }

        private void RenderScythe(float elapsed)
        {
            if (icon == null) return;
            Opacity = OpacityAt(elapsed);
            icon.enabled = Opacity > 0.001f;
            if (!icon.enabled) return;
            float pop = Mathf.Clamp01(elapsed / PopSeconds);
            float ease = 1f - (1f - pop) * (1f - pop);
            float scale = Mathf.Lerp(PopScale, 1f, ease);
            float fade = Mathf.Clamp01((elapsed - HoldUntil) / (Lifetime - HoldUntil));
            // Dips toward the enemy with the swing, and is back up by the time it fades.
            float dipIn = SwingAt(elapsed) / SwingDegrees;
            float dipOut = Mathf.Clamp01((elapsed - SwingSeconds) / (HoldUntil - SwingSeconds));
            float dip = Side * DipShare * dipIn * (1f - Mathf.SmoothStep(0f, 1f, dipOut));
            icon.transform.position = anchor + Vector3.up * (Rise * fade * fade - dip);
            icon.transform.rotation = Quaternion.Euler(0f, 0f, SwingStartAngle - SwingAt(elapsed));
            Vector2 spriteSize = icon.sprite.bounds.size;
            icon.transform.localScale = new Vector3(Side * scale / spriteSize.x, Side * scale / spriteSize.y, 1f);
            icon.color = new Color(1f, 1f, 1f, Opacity);
        }

        private void RenderSlash(float elapsed)
        {
            if (slash == null) return;
            SlashOpacity = SlashOpacityAt(elapsed);
            float drawn = SlashDrawnAt(elapsed);
            // A sliver shows on the execution frame itself.
            float shown = Mathf.Max(drawn, 0.15f);
            slash.enabled = SlashOpacity > 0.001f;
            if (!slash.enabled) return;
            // The sprite's pivot is its starting end, so growing its length draws it from the upper left.
            float radians = SlashAngle * Mathf.Deg2Rad;
            var direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
            float fadeFrom = SlashAt + SlashDrawSeconds + SlashHoldSeconds;
            float fade = Mathf.Clamp01((elapsed - fadeFrom) / (SlashEnd - fadeFrom));
            // Slides on a touch along the cut while it thins away.
            slash.transform.position = bodyCenter - direction * (slashLength * 0.5f) + direction * (0.12f * fade);
            slash.transform.rotation = Quaternion.Euler(0f, 0f, SlashAngle);
            float drawEase = 1f - (1f - shown) * (1f - shown);
            float thickness = slashLength * SlashThicknessShare * Mathf.Lerp(1f, 0.25f, fade);
            Vector2 spriteSize = slash.sprite.bounds.size;
            slash.transform.localScale = new Vector3(slashLength * drawEase / spriteSize.x,
                thickness / spriteSize.y, 1f);
            slash.color = new Color(1f, 1f, 1f, SlashOpacity);
        }

        private void RenderAura(float elapsed)
        {
            if (aura == null) return;
            AuraAlpha = AuraAlphaAt(elapsed);
            aura.enabled = AuraAlpha > 0.001f;
            if (!aura.enabled) return;
            float grow = Mathf.Lerp(0.85f, 1.1f, Mathf.Clamp01(elapsed / Lifetime));
            Vector2 spriteSize = aura.sprite.bounds.size;
            aura.transform.position = bodyCenter;
            aura.transform.localScale = new Vector3(auraSize * grow / spriteSize.x, auraSize * grow / spriteSize.y, 1f);
            aura.color = new Color(1f, 1f, 1f, AuraAlpha);
        }

        // Flung out fast, dragged to a stop, stretched along their flight and shrinking as they fade.
        private int RenderShards(float elapsed)
        {
            if (shards == null) return 0;
            int visible = 0;
            for (int i = 0; i < shards.Length; i++)
            {
                Particle p = shards[i];
                if (p.Renderer == null) continue;
                float age = elapsed - p.Delay;
                p.Renderer.enabled = age >= 0f && age < p.Life;
                if (!p.Renderer.enabled) continue;
                visible++;
                float t = age / p.Life;
                float travel = (1f - Mathf.Exp(-ShardDrag * age)) / ShardDrag;
                Transform pt = p.Renderer.transform;
                pt.position = p.Origin + (Vector3)(p.Velocity * travel);
                float speed = p.Velocity.magnitude * Mathf.Exp(-ShardDrag * age);
                pt.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(p.Velocity.y, p.Velocity.x) * Mathf.Rad2Deg);
                float size = p.Size * (1f - t * 0.6f);
                float stretch = 1f + Mathf.Min(speed * 0.5f, 2.5f);
                Vector2 spriteSize = p.Renderer.sprite.bounds.size;
                pt.localScale = new Vector3(size * stretch / spriteSize.x, size / spriteSize.y, 1f);
                Color c = ShardColor;
                c.a = 1f - t * t;
                p.Renderer.color = c;
            }
            return visible;
        }

        // Rise slowly with a little sway, glowing in and out.
        private int RenderEmbers(float elapsed)
        {
            if (embers == null) return 0;
            int visible = 0;
            for (int i = 0; i < embers.Length; i++)
            {
                Particle p = embers[i];
                if (p.Renderer == null) continue;
                float age = elapsed - p.Delay;
                p.Renderer.enabled = age >= 0f && age < p.Life && elapsed < Lifetime;
                if (!p.Renderer.enabled) continue;
                visible++;
                float t = age / p.Life;
                Transform pt = p.Renderer.transform;
                pt.position = p.Origin + (Vector3)(p.Velocity * age) +
                              Vector3.right * (p.Sway * Mathf.Sin(age * 9f + i));
                pt.rotation = Quaternion.Euler(0f, 0f, 45f);
                Vector2 spriteSize = p.Renderer.sprite.bounds.size;
                float size = p.Size * (1f - t * 0.5f);
                pt.localScale = new Vector3(size / spriteSize.x, size / spriteSize.y, 1f);
                Color c = EmberColor;
                c.a = 0.85f * Mathf.Sin(Mathf.PI * t);
                p.Renderer.color = c;
            }
            return visible;
        }

        private void LateUpdate()
        {
            if (!runtime) return;
            float elapsed = Time.time - startedAt;
            if (elapsed >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }
            RenderAt(elapsed);
        }

        // A thin crescent cut, pivot at its starting (left) end: hot pink-white core, crimson body and a dark red
        // rim so it reads on light floors. The middle is thickest and both ends taper to points, and the whole cut
        // bows slightly downward. Colours are baked; the renderer only fades alpha.
        private static Sprite SlashSprite()
        {
            if (slashSprite != null) return slashSprite;
            const int w = SlashTextureWidth, h = SlashTextureHeight;
            var texture = NewTexture("Scythe execute slash (generated)", w, h);
            var pixels = new Color32[w * h];
            var core = new Color(1f, 0.9f, 0.9f, 1f);
            var rim = new Color(0.32f, 0f, 0.04f, 1f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float v = (y + 0.5f) / h * 2f - 1f;
                    // Bows downward in the middle; tapers sharper toward the tail (right) than the head.
                    float centre = -0.22f * Mathf.Sin(Mathf.PI * u);
                    float half = 0.62f * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.7f) * Mathf.Lerp(1f, 0.75f, u);
                    float distance = Mathf.Abs(v - centre);
                    float outline = half + 0.12f;
                    if (half <= 0.0001f || distance >= outline)
                    {
                        pixels[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float inside = Mathf.Clamp01((half - distance) / 0.08f);
                    float hot = Mathf.Clamp01(1f - distance / (half * 0.45f));
                    Color fill = Color.Lerp(SlashEdgeColor, core, hot * hot);
                    Color c = Color.Lerp(rim, fill, inside);
                    c.a = Mathf.Max(inside, Mathf.Clamp01((outline - distance) / 0.08f) * 0.7f);
                    pixels[y * w + x] = c;
                }
            }

            slashSprite = FinishSprite(texture, pixels, "Scythe execute slash", new Vector2(0f, 0.5f), w);
            return slashSprite;
        }

        // A soft round glow that fades to nothing at its edge; the colour is baked red.
        private static Sprite AuraSprite()
        {
            if (auraSprite != null) return auraSprite;
            const int size = AuraTextureSize;
            var texture = NewTexture("Scythe execute aura (generated)", size, size);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half, dy = (y + 0.5f - half) / half;
                    float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    Color c = AuraColor;
                    c.a = falloff * falloff * (3f - 2f * falloff);
                    pixels[y * size + x] = c;
                }
            }

            auraSprite = FinishSprite(texture, pixels, "Scythe execute aura", new Vector2(0.5f, 0.5f), size);
            return auraSprite;
        }

        // A small four-point diamond with a white-hot middle and soft edge; renderers tint it red.
        private static Sprite SparkSprite()
        {
            if (sparkSprite != null) return sparkSprite;
            const int size = SparkTextureSize;
            var texture = NewTexture("Scythe execute spark (generated)", size, size);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f - half) / half), dy = Mathf.Abs((y + 0.5f - half) / half);
                    float diamond = 1f - (dx + dy);
                    float alpha = Mathf.Clamp01(diamond / 0.25f);
                    float white = Mathf.Clamp01(diamond / 0.7f);
                    var c = new Color(1f, Mathf.Lerp(0.55f, 1f, white), Mathf.Lerp(0.55f, 1f, white), alpha);
                    pixels[y * size + x] = c;
                }
            }

            sparkSprite = FinishSprite(texture, pixels, "Scythe execute spark", new Vector2(0.5f, 0.5f), size);
            return sparkSprite;
        }

        private static Texture2D NewTexture(string name, int width, int height) =>
            new(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

        private static Sprite FinishSprite(Texture2D texture, Color32[] pixels, string name, Vector2 pivot,
            float pixelsPerUnit)
        {
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot,
                pixelsPerUnit);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
