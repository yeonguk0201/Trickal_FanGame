using UnityEngine;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 롤렛의 마술도구: the hat pops up above the head, wobbles harder and harder, swells and bursts with a "팡" of
    // light, smoke and confetti. Shapes are in preview pixels (see PreviewEffectMesh).
    public sealed class MagicToolEffect : MonoBehaviour
    {
        private const float PopInSeconds = .28f, PopAt = 1.1f, SwellSeconds = .18f, BurstSeconds = .8f;
        private const float Life = PopAt + BurstSeconds;
        private const float ToolHeight = 26f, HeadGap = 20f;
        private static readonly Color Gold = Rgb(255, 200, 80), Cream = Rgb(255, 244, 205), Rose = Rgb(255, 120, 150);
        private static readonly Color Smoke = Rgb(246, 240, 250);
        private static readonly Color[] Confetti =
            { Rgb(255, 92, 120), Rgb(255, 214, 80), Rgb(120, 214, 255), Rgb(170, 240, 150), Rgb(220, 150, 255) };

        private SpriteRenderer body, tool;
        private PreviewLayer smoke, glow, confetti;
        private float px, age;
        private int seed;
        private bool popped;

        public static MagicToolEffect Begin(GameObject owner, SpriteRenderer body)
        {
            if (owner == null || body == null) return null;
            var effect = SpellEffectArt.CreateRoot<MagicToolEffect>(owner, "Magic tool");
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
            tool = SpellEffectArt.Sprite(this, "Tool", SpellEffectArt.MagicTool);
            smoke = new PreviewLayer(this, "Smoke", alpha, 0, px);
            glow = new PreviewLayer(this, "Burst light", additive, 0, px);
            confetti = new PreviewLayer(this, "Confetti", alpha, 0, px);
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
            transform.position = SpellEffectArt.HeadTop(body) + Vector3.up * (HeadGap * px);
            int order = body.sortingOrder;
            tool.sortingLayerID = body.sortingLayerID;
            tool.sortingOrder = order + 9;
            smoke.Order = order + 10;
            glow.Order = order + 11;
            confetti.Order = order + 12;
            smoke.Clear();
            glow.Clear();
            confetti.Clear();

            if (age < PopAt) DrawTool();
            else
            {
                tool.enabled = false;
                if (!popped)
                {
                    popped = true;
                    if (Application.isPlaying) CameraShake.Play(3f * px, .12f);
                }
                DrawBurst(age - PopAt);
            }
            smoke.Upload();
            glow.Upload();
            confetti.Upload();
        }

        private void DrawTool()
        {
            // Pops in with an overshoot, wobbles faster and wider, then swells just before bursting.
            float u = Clip(age / PopInSeconds);
            float pop = u < 1f ? 1f + 1.7f * Mathf.Pow(u - 1f, 3f) + .7f * Mathf.Pow(u - 1f, 2f) : 1f;
            float wobbleTime = Mathf.Max(0f, age - PopInSeconds * .6f);
            float shake = Clip(wobbleTime / (PopAt - PopInSeconds));
            float tilt = Mathf.Sin(wobbleTime * Mix(9f, 26f, shake)) * Mix(7f, 20f, shake);
            float swell = Clip((age - (PopAt - SwellSeconds)) / SwellSeconds);
            float scale = pop * (1f + .22f * swell * swell);
            float squash = 1f + Mathf.Sin(wobbleTime * 18f) * .05f * shake;
            tool.transform.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(wobbleTime * 9f)) * 2f * shake * px, 0f);
            tool.transform.localRotation = Quaternion.Euler(0f, 0f, tilt);
            SpellEffectArt.Height(tool, ToolHeight * scale * px / squash, squash);
            SpellEffectArt.Alpha(tool, Clip(age / (PopInSeconds * .5f)));
            if (swell > 0f)
                glow.Radial(Vector2.zero, 22f * scale, 1f, WithAlpha(Cream, .55f * swell), WithAlpha(Gold, .25f * swell), .45f,
                    WithAlpha(Gold, 0f));
        }

        private void DrawBurst(float t)
        {
            glow.Radial(Vector2.zero, Mix(22f, 50f, Ease(t / .2f)), 1f, WithAlpha(White, Fade(t, 0f, .14f)),
                WithAlpha(Cream, .6f * Fade(t, .03f, .28f)), .35f, WithAlpha(Gold, 0f));
            Starburst(glow, Vector2.zero, t, seed, 18, 54f, .38f, 1f, 1.3f, Gold, Cream);
            Starburst(glow, Vector2.zero, t - .04f, seed + 5, 10, 38f, .32f, 1f, 1f, Rose, Cream);
            TiltRing(glow, Vector2.zero, t, .4f, 10f, 60f, .6f, .15f, 2.4f, -.5f, Gold, Cream);

            var random = new PreviewRng(seed * 13 + 1);
            for (int i = 0; i < 7; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f, reach = 14f + random.Next() * 16f;
                float u = Clip(t / (.55f + random.Next() * .2f));
                if (u >= 1f) continue;
                Vector2 at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * .8f) * reach * Ease(u) - new Vector2(0f, 8f * u);
                float size = (9f + random.Next() * 7f) * Mix(.6f, 1.5f, Ease(u));
                float a = .75f * (1f - u) * Clip(t / .04f);
                smoke.Radial(at, size, .85f, WithAlpha(Smoke, a), WithAlpha(Smoke, a * .5f), .55f, WithAlpha(Smoke, 0f));
            }

            for (int i = 0; i < 20; i++)
            {
                float angle = -Mathf.PI * (.05f + random.Next() * .9f), speed = 75f + random.Next() * 85f;
                float life = .55f + random.Next() * .25f, u = t / life;
                if (u >= 1f) continue;
                // Shoots out and up, then flutters down.
                Vector2 at = new(Mathf.Cos(angle) * speed * t + Mathf.Sin(t * 9f + i) * 4f * u,
                    Mathf.Sin(angle) * speed * t + 200f * t * t);
                float size = 1.8f + random.Next() * 1.4f, turn = t * (6f + random.Next() * 8f) + i;
                float flip = Mathf.Abs(Mathf.Cos(t * 11f + i));
                confetti.Polygon(at, turn, WithAlpha(Confetti[i % Confetti.Length], 1f - u * u),
                    new Vector2(-size, -size * .6f * flip), new Vector2(size, -size * .6f * flip),
                    new Vector2(size, size * .6f * flip), new Vector2(-size, size * .6f * flip));
            }
        }

        private void OnDestroy()
        {
            smoke?.Release();
            glow?.Release();
            confetti?.Release();
        }
    }
}
