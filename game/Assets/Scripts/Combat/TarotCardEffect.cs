using UnityEngine;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 앨리스의 타로카드: the card fades in small above the head, grows as it fades away, and vanishes in a purple
    // flash ("파칭"). Shapes are in preview pixels (see PreviewEffectMesh).
    public sealed class TarotCardEffect : MonoBehaviour
    {
        private const float AppearSeconds = .4f, VanishAt = .85f, VanishSeconds = .38f, FlashSeconds = .55f;
        private const float Life = VanishAt + FlashSeconds;
        private const float CardHeight = 26f, HeadGap = 20f;
        private static readonly Color Purple = Rgb(168, 92, 255), Lilac = Rgb(222, 190, 255), Gold = Rgb(255, 228, 140);

        private SpriteRenderer body, card;
        private PreviewLayer glow, flash;
        private float px, age;
        private int seed;

        public static TarotCardEffect Begin(GameObject owner, SpriteRenderer body)
        {
            if (owner == null || body == null) return null;
            var effect = SpellEffectArt.CreateRoot<TarotCardEffect>(owner, "Tarot card");
            effect.Setup(body);
            effect.Render();
            return effect;
        }

        private void Setup(SpriteRenderer owner)
        {
            body = owner;
            px = PixelSize();
            seed = Random.Range(1, 9999);
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ??
                                CombatEffectArtwork.Material("PowerEffectShapes");
            glow = new PreviewLayer(this, "Card glow", additive, 0, px);
            card = SpellEffectArt.Sprite(this, "Card", SpellEffectArt.TarotCard);
            flash = new PreviewLayer(this, "Vanish flash", additive, 0, px);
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
            transform.position = SpellEffectArt.HeadTop(body) + Vector3.up * ((HeadGap + Mathf.Sin(age * 5f) * 2f) * px);
            int order = body.sortingOrder;
            glow.Order = order + 8;
            card.sortingLayerID = body.sortingLayerID;
            card.sortingOrder = order + 9;
            flash.Order = order + 10;
            glow.Clear();
            flash.Clear();

            float appear = Ease(age / AppearSeconds);
            float vanish = Clip((age - VanishAt) / VanishSeconds);
            float scale = age < VanishAt ? Mix(.45f, 1f, appear) : Mix(1f, 1.65f, Ease(vanish));
            float alpha = Clip(age / AppearSeconds) * (1f - vanish * vanish);
            SpellEffectArt.Height(card, CardHeight * scale * px);
            SpellEffectArt.Alpha(card, alpha);
            glow.Radial(Vector2.zero, 24f * scale, 1f, WithAlpha(Purple, .42f * alpha), WithAlpha(Purple, .18f * alpha),
                .45f, WithAlpha(Purple, 0f));

            DrawFlash(age - VanishAt);
            glow.Upload();
            flash.Upload();
        }

        private void DrawFlash(float t)
        {
            if (t < 0f || t > FlashSeconds) return;
            flash.Radial(Vector2.zero, Mix(18f, 42f, Ease(t / .25f)), 1f, WithAlpha(White, .9f * Fade(t, 0f, .16f)),
                WithAlpha(Lilac, .55f * Fade(t, .05f, .3f)), .35f, WithAlpha(Purple, 0f));
            Starburst(flash, Vector2.zero, t, seed, 16, 48f, .42f, 1f, 1.2f, Purple, Lilac);
            TiltRing(flash, Vector2.zero, t, .45f, 8f, 50f, .55f, -.2f, 2.2f, .4f, Purple, Lilac);
            var random = new PreviewRng(seed * 7 + 3);
            for (int i = 0; i < 9; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f, distance = 14f + random.Next() * 28f;
                float delay = random.Next() * .12f, u = Clip((t - delay) / .42f);
                if (u <= 0f || u >= 1f) continue;
                Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance * Ease(u) - new Vector2(0f, 6f * u);
                float twinkle = Mathf.Sin(u * Mathf.PI);
                flash.FourStar(at, (2f + random.Next() * 2.5f) * twinkle + .8f, .1f, WithAlpha(i % 3 == 0 ? Gold : Lilac,
                    twinkle));
            }
        }

        private void OnDestroy()
        {
            glow?.Release();
            flash?.Release();
        }
    }
}
