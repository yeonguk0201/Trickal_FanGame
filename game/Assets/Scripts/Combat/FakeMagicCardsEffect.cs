using UnityEngine;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 앨리스의 가짜마법: one skull card and plain cards circle the player like a carousel seen from the front (they
    // pass behind and in front of the body), speed up, then sink into the body in a purple mist.
    // Shapes are in preview pixels (see PreviewEffectMesh).
    public sealed class FakeMagicCardsEffect : MonoBehaviour
    {
        private const int CardCount = 6;
        private const float SpreadSeconds = .4f, AbsorbAt = 1.45f, AbsorbSeconds = .5f, MistAt = 1.3f, MistSeconds = 1.15f;
        private const float Life = MistAt + MistSeconds;
        private const float Radius = 34f, Tilt = .3f, CardHeight = 17f;
        private static readonly Color Violet = Rgb(124, 58, 200), Purple = Rgb(170, 100, 255), Lilac = Rgb(220, 186, 255);
        private static readonly Color DeepMist = Rgb(88, 40, 140);

        private SpriteRenderer body;
        private readonly SpriteRenderer[] cards = new SpriteRenderer[CardCount];
        private PreviewLayer backMist, frontMist, glow;
        private float px, age;
        private int seed;

        public static FakeMagicCardsEffect Begin(GameObject owner, SpriteRenderer body)
        {
            if (owner == null || body == null) return null;
            var effect = SpellEffectArt.CreateRoot<FakeMagicCardsEffect>(owner, "Fake magic cards");
            effect.Setup(body);
            effect.Render();
            return effect;
        }

        private void Setup(SpriteRenderer owner)
        {
            body = owner;
            px = PixelSize();
            seed = Random.Range(1, 9999);
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            backMist = new PreviewLayer(this, "Mist behind", alpha, 0, px);
            frontMist = new PreviewLayer(this, "Mist in front", alpha, 0, px);
            glow = new PreviewLayer(this, "Absorb glow", additive, 0, px);
            for (int i = 0; i < CardCount; i++)
                cards[i] = SpellEffectArt.Sprite(this, "Card " + i,
                    i == 0 ? SpellEffectArt.FakeMagicSkullCard : SpellEffectArt.FakeMagicCard);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= Life || body == null)
            {
                CombatEffectArtwork.Release(gameObject);
                return;
            }
            Render();
        }

        private void Render()
        {
            transform.position = body.bounds.center;
            int order = body.sortingOrder;
            backMist.Order = order - 1;
            frontMist.Order = order + 2;
            glow.Order = order + 3;
            backMist.Clear();
            frontMist.Clear();
            glow.Clear();

            float spread = Ease(age / SpreadSeconds);
            float absorb = Clip((age - AbsorbAt) / AbsorbSeconds);
            float pull = absorb * absorb;
            float radius = Radius * spread * (1f - pull);
            // The carousel speeds up until the cards are swallowed.
            float turn = age * (2.6f + 2.4f * age);
            for (int i = 0; i < CardCount; i++)
            {
                float angle = turn + i * Mathf.PI * 2f / CardCount;
                float depth = Mathf.Sin(angle);            // +1 nearest the camera, -1 behind the body
                // Preview pixels, +y down: the near half of the circle sits lower on screen.
                var local = new Vector2(Mathf.Cos(angle) * radius, depth * radius * Tilt);
                SpriteRenderer card = cards[i];
                card.sortingLayerID = body.sortingLayerID;
                card.sortingOrder = depth >= 0f ? order + 1 : order - 1;
                card.transform.localPosition = new Vector3(local.x * px, -local.y * px, -depth * .01f);
                // Each card faces outward, so it narrows to its edge at the sides of the circle.
                float facing = .22f + .78f * Mathf.Abs(depth);
                float size = CardHeight * Mix(.78f, 1.08f, (depth + 1f) * .5f) * Mix(.35f, 1f, spread) * (1f - .8f * pull);
                SpellEffectArt.Height(card, size * px, facing);
                card.transform.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Cos(angle) * 12f);
                SpellEffectArt.Alpha(card, Clip(age / (SpreadSeconds * .6f)) * (1f - pull),
                    depth >= 0f ? 1f : Mix(.55f, .8f, depth + 1f));
                if (absorb > 0f && absorb < 1f)
                    glow.FourStar(new Vector2(local.x, local.y), 4f * (1f - absorb) + .8f, angle,
                        WithAlpha(Lilac, .8f * (1f - absorb)));
            }

            DrawMist(age - MistAt);
            backMist.Upload();
            frontMist.Upload();
            glow.Upload();
        }

        // A purple haze that gathers into the body and thins out.
        private void DrawMist(float t)
        {
            if (t < 0f || t > MistSeconds) return;
            float rise = Clip(t / .25f), fade = Fade(t, .45f, MistSeconds);
            var random = new PreviewRng(seed);
            for (int i = 0; i < 10; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f, start = 28f + random.Next() * 16f;
                float delay = random.Next() * .25f, u = Clip((t - delay) / .7f);
                if (u <= 0f) continue;
                // Puffs drift inward, then swell softly once they reach the body.
                float distance = start * (1f - Ease(u));
                var at = new Vector2(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance * .7f - 7f * u);
                float size = (11f + random.Next() * 8f) * Mix(.7f, 1.4f, u);
                float a = (.24f + random.Next() * .12f) * rise * fade * Mathf.Sin(Mathf.Min(1f, u * 1.4f) * Mathf.PI * .5f);
                PreviewLayer layer = i % 2 == 0 ? backMist : frontMist;
                Color tint = i % 3 == 0 ? DeepMist : Violet;
                layer.Radial(at, size, .8f, WithAlpha(tint, a), WithAlpha(tint, a * .55f), .5f, WithAlpha(tint, 0f));
            }

            // The moment the last card sinks in, the body glows briefly.
            float core = t - (AbsorbAt + AbsorbSeconds - MistAt);
            if (core >= 0f)
            {
                glow.Radial(Vector2.zero, Mix(18f, 38f, Ease(core / .3f)), .9f, WithAlpha(Lilac, .7f * Fade(core, 0f, .35f)),
                    WithAlpha(Purple, .35f * Fade(core, 0f, .45f)), .4f, WithAlpha(Purple, 0f));
                TiltRing(glow, Vector2.zero, core, .4f, 8f, 42f, .45f, 0f, 2f, 1.2f, Purple, Lilac);
            }
        }

        private void OnDestroy()
        {
            backMist?.Release();
            frontMist?.Release();
            glow?.Release();
        }
    }
}
