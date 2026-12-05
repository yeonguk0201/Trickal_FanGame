using System.Collections.Generic;
using UnityEngine;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 파스텔빛 소풍: a translucent pastel aurora over the whole room floor while the pulses last, and a shower of
    // cakes over the whole room that land in bursts of light around every damage pulse. The cakes only show the
    // pulse; they aim at no one, and the pulse itself hits every enemy in the room.
    // Shapes are in preview pixels (see PreviewEffectMesh).
    public sealed class PastelPicnicEffect : MonoBehaviour
    {
        public const float CakeFallSeconds = .5f;
        // The shower's landings spread from this long before the pulse to a little after it.
        public const float ShowerLeadSeconds = .3f, ShowerTrailSeconds = .15f;
        public const float ShowerStartsBeforePulse = CakeFallSeconds + ShowerLeadSeconds;
        private const float FadeInSeconds = .7f, FadeOutSeconds = .6f, LandSeconds = .6f;
        private const float CakeHeight = 34f, CakeDrop = 230f, CakeSpacing = 95f;
        private const int FloorOrder = -60, FloorSparkleOrder = -59, CakeShadowOrder = -58, CakeOrder = 40, LandOrder = 41;
        private static readonly Color[] Pastels =
        {
            Rgb(255, 176, 214), Rgb(196, 160, 255), Rgb(166, 212, 255), Rgb(255, 236, 150), Rgb(226, 168, 255),
            Rgb(176, 240, 214), Rgb(180, 150, 240), Rgb(255, 204, 170),
        };
        private static readonly Color Cream = Rgb(255, 248, 225), Shadow = Rgb(60, 30, 60);

        private sealed class Cake
        {
            public Vector3 Landing;
            public SpriteRenderer Sprite;
            public float Age;
            public float Spin;
            public int Seed;
        }

        private readonly List<Cake> cakes = new();
        private PreviewLayer floor, sparkles, shadows, light;
        private Rect room;
        private float px, age, fadeOutAge = -1f;
        private int seed;

        public bool IsEnding => fadeOutAge >= 0f;

        public static PastelPicnicEffect Begin(GameObject owner, Rect room)
        {
            if (owner == null) return null;
            var effect = SpellEffectArt.CreateRoot<PastelPicnicEffect>(owner, "Pastel picnic");
            effect.transform.position = new Vector3(room.center.x, room.center.y, owner.transform.position.z);
            effect.Setup(room);
            effect.Render();
            return effect;
        }

        private void Setup(Rect area)
        {
            room = area;
            px = PixelSize();
            seed = Random.Range(1, 9999);
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            floor = new PreviewLayer(this, "Aurora floor", alpha, FloorOrder, px);
            sparkles = new PreviewLayer(this, "Floor sparkles", additive, FloorSparkleOrder, px);
            shadows = new PreviewLayer(this, "Cake shadows", alpha, CakeShadowOrder, px);
            light = new PreviewLayer(this, "Cake landing light", additive, LandOrder, px);
        }

        // Fades the floor out; the effect removes itself once the last cake has landed.
        public void End()
        {
            if (fadeOutAge < 0f) fadeOutAge = 0f;
        }

        // Cakes scattered over the whole room; called ShowerStartsBeforePulse before a damage pulse, so the
        // landings crowd around the moment it hits. One cell of a jittered grid per cake keeps them spread out.
        public void RainCakes()
        {
            if (IsEnding) return;
            float width = room.width / px, height = room.height / px;
            int columns = Mathf.Max(2, Mathf.RoundToInt(width / CakeSpacing));
            int rows = Mathf.Max(2, Mathf.RoundToInt(height / CakeSpacing));
            float cellX = width / columns, cellY = height / rows;
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                var landing = new Vector2(-width * .5f + (column + Random.Range(.2f, .8f)) * cellX,
                    -height * .5f + (row + Random.Range(.25f, .9f)) * cellY);
                var cake = new Cake
                {
                    Landing = ToWorld(landing),
                    Sprite = SpellEffectArt.Sprite(this, "Cake", SpellEffectArt.PicnicCake),
                    Age = -Random.Range(0f, ShowerLeadSeconds + ShowerTrailSeconds),
                    Spin = Random.Range(-1f, 1f),
                    Seed = Random.Range(1, 9999),
                };
                cake.Sprite.sortingOrder = CakeOrder;
                cakes.Add(cake);
            }
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            age += delta;
            if (fadeOutAge >= 0f) fadeOutAge += delta;
            for (int i = cakes.Count - 1; i >= 0; i--)
            {
                cakes[i].Age += delta;
                if (cakes[i].Age < CakeFallSeconds + LandSeconds) continue;
                CombatEffectArtwork.Release(cakes[i].Sprite.gameObject);
                cakes.RemoveAt(i);
            }
            if (fadeOutAge >= FadeOutSeconds && cakes.Count == 0)
            {
                CombatEffectArtwork.Release(gameObject);
                return;
            }
            Render();
        }

        private void Render()
        {
            floor.Clear();
            sparkles.Clear();
            shadows.Clear();
            light.Clear();
            float a = Ease(age / FadeInSeconds) * (fadeOutAge >= 0f ? 1f - Clip(fadeOutAge / FadeOutSeconds) : 1f);
            if (a > 0f) DrawAurora(a);
            foreach (Cake cake in cakes) DrawCake(cake);
            floor.Upload();
            sparkles.Upload();
            shadows.Upload();
            light.Upload();
        }

        // Soft pastel pools laid on a grid over the room; each drifts and slowly trades colours with its neighbours,
        // so the floor shimmers like an aurora.
        private void DrawAurora(float a)
        {
            float width = room.width / px, height = room.height / px;
            int columns = Mathf.Clamp(Mathf.RoundToInt(width / 150f), 2, 8);
            int rows = Mathf.Clamp(Mathf.RoundToInt(height / 120f), 2, 6);
            float cellX = width / columns, cellY = height / rows;
            float radius = Mathf.Max(cellX, cellY) * .95f;
            float flat = Mathf.Clamp(cellY / cellX, .5f, 1.2f);
            var random = new PreviewRng(seed);
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                float phase = random.Next() * Mathf.PI * 2f, speed = .25f + random.Next() * .25f;
                var center = new Vector2(-width * .5f + (column + .5f) * cellX, -height * .5f + (row + .5f) * cellY);
                center += new Vector2(Mathf.Cos(age * speed + phase), Mathf.Sin(age * speed * 1.3f + phase)) *
                          new Vector2(cellX * .18f, cellY * .18f);
                float hue = Mathf.Repeat((column + row * 2) * .37f + age * .07f + random.Next(), 1f) * Pastels.Length;
                int first = Mathf.FloorToInt(hue) % Pastels.Length;
                Color tint = Color.Lerp(Pastels[first], Pastels[(first + 1) % Pastels.Length], hue - Mathf.Floor(hue));
                float breathe = .8f + .2f * Mathf.Sin(age * 1.1f + phase);
                floor.Radial(center, radius * Mix(.9f, 1.05f, breathe), flat, WithAlpha(tint, .3f * a * breathe),
                    WithAlpha(tint, .17f * a * breathe), .55f, WithAlpha(tint, 0f));
            }

            // Tiny lights rising off the floor.
            for (int i = 0; i < columns * rows * 2; i++)
            {
                float x = (random.Next() - .5f) * width, y = (random.Next() - .5f) * height;
                float u = Mathf.Repeat(age * (.3f + random.Next() * .3f) + random.Next(), 1f);
                float twinkle = Mathf.Sin(u * Mathf.PI);
                sparkles.FourStar(new Vector2(x, y - u * 24f), 2f + 3f * twinkle, .2f,
                    WithAlpha(Pastels[i % Pastels.Length], .7f * twinkle * a));
            }
        }

        private void DrawCake(Cake cake)
        {
            SpriteRenderer sprite = cake.Sprite;
            if (cake.Age < 0f)
            {
                sprite.enabled = false;
                return;
            }
            Vector2 landing = ToPreview(cake.Landing);
            float fall = Clip(cake.Age / CakeFallSeconds);
            if (fall < 1f)
            {
                // Falls from above, speeding up, with its shadow growing under it.
                float drop = CakeDrop * (1f - fall * fall);
                sprite.transform.position = ToWorld(landing - new Vector2(0f, drop + CakeHeight * .45f));
                sprite.transform.localRotation = Quaternion.Euler(0f, 0f, cake.Spin * 25f * (1f - fall));
                SpellEffectArt.Height(sprite, CakeHeight * px);
                SpellEffectArt.Alpha(sprite, Clip(cake.Age / .12f));
                shadows.Ellipse(landing, Mix(6f, 18f, fall), Mix(2f, 6f, fall), WithAlpha(Shadow, .35f * fall));
                return;
            }

            // Lands: the cake squashes and bursts into pastel light.
            float t = cake.Age - CakeFallSeconds, u = Clip(t / .22f);
            sprite.transform.position = ToWorld(landing - new Vector2(0f, CakeHeight * .45f * (1f - .3f * u)));
            sprite.transform.localRotation = Quaternion.identity;
            SpellEffectArt.Height(sprite, CakeHeight * px * Mix(1f, .7f, u), Mix(1f, 1.35f, u));
            SpellEffectArt.Alpha(sprite, 1f - u);
            Color tint = Pastels[cake.Seed % Pastels.Length];
            light.Radial(landing, Mix(14f, 38f, Ease(t / .18f)), .6f, WithAlpha(White, .95f * Fade(t, 0f, .14f)),
                WithAlpha(tint, .55f * Fade(t, .04f, .32f)), .4f, WithAlpha(tint, 0f));
            Starburst(light, landing - new Vector2(0f, 10f), t, cake.Seed, 10, 40f, .36f, .8f, .9f, tint, Cream);
            TiltRing(light, landing, t, .42f, 8f, 44f, .42f, 0f, 2.2f, cake.Seed, tint, Cream);
            var random = new PreviewRng(cake.Seed * 5 + 1);
            for (int i = 0; i < 5; i++)
            {
                float angle = -Mathf.PI * (.1f + random.Next() * .8f), reach = 16f + random.Next() * 18f;
                float v = Clip((t - random.Next() * .08f) / .45f);
                if (v <= 0f || v >= 1f) continue;
                Vector2 at = landing + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach * Ease(v);
                float twinkle = Mathf.Sin(v * Mathf.PI);
                light.FourStar(at, 2f + 4f * twinkle, .15f, WithAlpha(Pastels[(cake.Seed + i) % Pastels.Length], twinkle));
            }
        }

        private Vector2 ToPreview(Vector3 world)
        {
            Vector3 local = world - transform.position;
            return new Vector2(local.x / px, -local.y / px);
        }

        private Vector3 ToWorld(Vector2 preview) =>
            transform.position + new Vector3(preview.x * px, -preview.y * px, 0f);

        private void OnDestroy()
        {
            floor?.Release();
            sparkles?.Release();
            shadows?.Release();
            light?.Release();
        }
    }
}
