using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 애착 담요: faint warmth at the feet and fluff that drifts up like bits of cloth while the blanket lasts.
    // Ported from the reviewed browser preview (see PreviewEffectMesh for the units).
    public sealed class BlanketWarmthEffect : MonoBehaviour
    {
        private const float FadeIn = .28f, FadeOut = .3f;
        private static readonly Color Warm = Rgb(255, 207, 93), Glow = Rgb(255, 229, 133);
        private static readonly Color Rim = Rgb(234, 197, 112), RimLight = Rgb(255, 242, 174);
        private static readonly Color Spark = Rgb(255, 245, 195), Vane = Rgb(255, 246, 222), Quill = Rgb(226, 190, 120);

        private SpriteRenderer body;
        private PreviewLayer warmth, fluff;
        private float px, age;

        public static BlanketWarmthEffect Begin(GameObject owner, SpriteRenderer body)
        {
            if (owner == null || body == null) return null;
            var root = new GameObject("Security blanket warmth") { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            var effect = root.AddComponent<BlanketWarmthEffect>();
            effect.body = body;
            effect.px = PixelSize();
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            effect.warmth = new PreviewLayer(effect, "Warmth", alpha, 0, effect.px);
            effect.fluff = new PreviewLayer(effect, "Fluff", alpha, 0, effect.px);
            return effect;
        }

        // Using the blanket again restarts the fade-in.
        public void Restart() => age = 0f;

        public void Render(float remaining)
        {
            age += Time.deltaTime;
            DrawFrame(remaining);
        }

#if UNITY_EDITOR
        public void RenderPreviewAt(float seconds, float duration)
        {
            age = seconds;
            DrawFrame(Mathf.Max(0f, duration - seconds));
        }
#endif

        private void DrawFrame(float remaining)
        {
            if (body == null) return;
            transform.position = SpriteFeet(body);
            warmth.Order = body.sortingOrder - 1;
            fluff.Order = body.sortingOrder + 1;
            warmth.Clear();
            fluff.Clear();
            float a = Clip(age / FadeIn) * Clip(remaining / FadeOut);
            if (body.enabled && body.sprite != null && a > 0f) Draw(a);
            warmth.Upload();
            fluff.Upload();
        }

        private void Draw(float a)
        {
            warmth.Radial(new Vector2(0f, 1f), 49f, 20f / 49f, WithAlpha(Warm, .55f * a), WithAlpha(Warm, .22f * a), .46f,
                WithAlpha(Warm, 0f));
            warmth.Radial(new Vector2(0f, -7f), 30f, 25f / 30f, WithAlpha(Glow, .31f * a), WithAlpha(Glow, .124f * a), .46f,
                WithAlpha(Glow, 0f));
            Arc(new Vector2(0f, 1f), .11f, 2.74f, 1.5f, WithAlpha(Rim, .74f * a));
            Arc(new Vector2(0f, 1f), 3.32f, 5.83f, 1.1f, WithAlpha(RimLight, .35f * a));

            for (int i = 0; i < 7; i++)
            {
                float p = Mathf.Repeat(age * .46f + i * .181f, 1f);
                float side = i % 2 == 1 ? 1f : -1f;
                var at = new Vector2(side * (20f + i % 3 * 7f + Mathf.Sin(p * 4f + i) * 6f), 4f - p * (33f + i % 3 * 8f));
                float radius = (3f + i % 3) * (.65f + p * .46f);
                float alpha = a * Mathf.Sin(p * Mathf.PI) * .75f;
                if (i % 3 == 0)
                {
                    fluff.FourStar(at, radius, .08f, WithAlpha(Spark, alpha));
                    continue;
                }
                // A feather that rocks side to side like a falling leaf as it drifts up.
                float sway = side * .35f + Mathf.Sin(age * 2.4f + i * 1.7f) * .5f;
                Feather(at, radius * 2.7f, radius * .8f, sway, alpha);
            }
        }

        private void Feather(Vector2 center, float length, float width, float turn, float alpha)
        {
            const int steps = 8;
            var left = new Vector2[steps + 1];
            var right = new Vector2[steps + 1];
            var spine = new Vector2[steps + 2];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float y = Mix(-length * .5f, length * .5f, t);
                float bend = Mathf.Sin(Mathf.PI * t) * length * .1f;
                // Fullest just above the middle, tapering to the tip and to the quill.
                float half = width * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.08f)), .8f) * (1f - .3f * t);
                left[i] = center + PreviewLayer.Rotate(new Vector2(bend - half, y), turn);
                right[i] = center + PreviewLayer.Rotate(new Vector2(bend + half * .8f, y), turn);
                spine[i] = center + PreviewLayer.Rotate(new Vector2(bend, y), turn);
            }
            spine[steps + 1] = center + PreviewLayer.Rotate(new Vector2(0f, length * .68f), turn);
            fluff.Strip(left, right, WithAlpha(Vane, alpha));
            fluff.Polyline(spine, .9f, WithAlpha(Quill, alpha * .9f));
        }

        private void Arc(Vector2 center, float from, float to, float width, Color color)
        {
            const int segments = 20;
            for (int i = 0; i < segments; i++)
                warmth.Arc(center, 28f, 8f, 0f, Mix(from, to, i / (float)segments), Mix(from, to, (i + 1f) / segments),
                    width, color);
        }

        private void OnDestroy()
        {
            warmth?.Release();
            fluff?.Release();
        }
    }
}
