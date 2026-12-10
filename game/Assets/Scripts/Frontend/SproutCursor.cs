using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public sealed class SproutCursor : MonoBehaviour
    {
        const float Lifetime = 0.32f;
        readonly System.Random random = new System.Random();
        readonly Burst[] bursts = new Burst[8];
        int next;
        Texture2D cursor, ring, star;
        readonly Texture2D[] poses = new Texture2D[7];
        int pose;
        float pressedAt = -1, releasedAt = -1;

        sealed class Burst
        {
            public float Start;
            public Vector2 Origin;
            public readonly RawImage[] Images = new RawImage[9];
            public readonly Vector2[] Travel = new Vector2[9];
            public readonly float[] Sizes = new float[9];
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindFirstObjectByType<SproutCursor>() != null) return;
            var root = new GameObject(nameof(SproutCursor), typeof(Canvas));
            DontDestroyOnLoad(root);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32767;
            root.AddComponent<SproutCursor>();
        }

        void Awake()
        {
            cursor = Resources.Load<Texture2D>("SproutCursor");
            poses[0] = cursor;
            if (cursor)
                for (int i = 1; i < poses.Length; i++)
                    poses[i] = CreatePose(cursor, i <= 4 ? i * 0.25f : (4 - i) * 0.15f);
            ApplyCursor();
            ring = MakeTexture(false);
            star = MakeTexture(true);
        }

        void ApplyCursor()
        {
            // The rounded tip sits inside the transparent margin of the 64px texture.
            if (poses[pose]) Cursor.SetCursor(poses[pose], new Vector2(9, 10), CursorMode.Auto);
        }

        public static Texture2D CreatePose(Texture2D source, float pressure)
        {
            var frame = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            // Inverse sample around the fixed tip. Bend the leaf more toward its outer edge.
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = x - 9, down = 53 - y;
                float leaf = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(23, 43, dx))
                    * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(12, 24, down));
                float u = 9 + dx * (1 + pressure * (0.07f - 0.08f * leaf));
                float v = 53 - (down - 10 * pressure * leaf) / (1 - 0.16f * pressure);
                frame.SetPixel(x, y, source.GetPixelBilinear((u + 0.5f) / 64, (v + 0.5f) / 64));
            }
            frame.Apply(false);
            return frame;
        }

        void AnimateCursor(bool pressed, bool held)
        {
            float now = Time.unscaledTime;
            if (pressed)
            {
                pressedAt = now;
                releasedAt = -1;
            }
            if (pressedAt < 0) return;
            float elapsed = now - pressedAt;
            if (!held && releasedAt < 0) releasedAt = Mathf.Max(now, pressedAt + 0.05f);
            int target = Mathf.Min(4, 1 + (int)(elapsed / 0.012f));
            if (releasedAt >= 0 && now >= releasedAt)
            {
                float t = now - releasedAt;
                target = t < 0.045f ? 4 - (int)(t / 0.012f) :
                    t < 0.065f ? 6 : t < 0.095f ? 5 : 0;
                if (target == 0) pressedAt = -1;
            }
            if (pose == target) return;
            pose = target;
            ApplyCursor();
        }

        void OnApplicationFocus(bool focused)
        {
            pose = 0;
            pressedAt = -1;
            if (focused) ApplyCursor();
        }

        void OnDestroy()
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            for (int i = 1; i < poses.Length; i++) Destroy(poses[i]);
            Destroy(ring);
            Destroy(star);
        }

        Burst CreateBurst()
        {
            var burst = new Burst();
            for (int i = 0; i < burst.Images.Length; i++)
            {
                var image = new GameObject(i == 0 ? "Ripple" : "Star", typeof(RawImage)).GetComponent<RawImage>();
                image.transform.SetParent(transform, false);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                image.raycastTarget = false;
                image.texture = i == 0 ? ring : star;
                burst.Images[i] = image;
            }
            return burst;
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        void Click(Vector2 position)
        {
            var burst = bursts[next] ??= CreateBurst();
            next = (next + 1) % bursts.Length;
            burst.Start = Time.unscaledTime;
            burst.Origin = position;
            float phase = Range(115, 155);
            for (int i = 1; i < burst.Images.Length; i++)
            {
                float angle = (phase + (i - 1) * 45 + Range(-14, 14)) * Mathf.Deg2Rad;
                burst.Travel[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Range(29, 46);
                burst.Sizes[i] = i == 1 ? Range(17, 21) : i == 3 || i == 7 ? Range(10, 14) : Range(5, 9);
                burst.Images[i].rectTransform.localRotation = Quaternion.Euler(0, 0, Range(-32, 32));
            }
        }

        void Update()
        {
            var mouse = Mouse.current;
            bool pressed = Application.isFocused && mouse != null && mouse.leftButton.wasPressedThisFrame;
            AnimateCursor(pressed, mouse != null && mouse.leftButton.isPressed);
            if (pressed)
                Click(mouse.position.ReadValue());

            foreach (var burst in bursts)
            {
                if (burst == null || burst.Start < 0) continue;
                float t = Mathf.Clamp01((Time.unscaledTime - burst.Start) / Lifetime);
                float spread = 1 - (1 - t) * (1 - t);
                for (int i = 0; i < burst.Images.Length; i++)
                {
                    var image = burst.Images[i];
                    image.enabled = t < 1;
                    image.rectTransform.anchoredPosition = burst.Origin + burst.Travel[i] * spread;
                    float size = i == 0 ? 12 + 60 * spread : burst.Sizes[i] * (1 - t * t);
                    image.rectTransform.sizeDelta = Vector2.one * size;
                    image.color = new Color(1, 1, 1, 1 - (i == 0 ? spread : t * t));
                }
                if (t >= 1) burst.Start = -1;
            }
        }

        // Bake the glowing ring and five-point silhouette once, shared by all clicks.
        static Texture2D MakeTexture(bool isStar)
        {
            const int side = 96;
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f) / (side / 2f) - Vector2.one;
                float d = Mathf.Abs(p.magnitude - 0.75f) - 0.026f;
                if (isStar)
                {
                    float sector = Mathf.PI * 0.4f;
                    float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(p.x, p.y) + sector / 2, sector) - sector / 2);
                    d = p.magnitude * Mathf.Cos(angle - 1.1f) - 0.38f;
                }
                float glow = Mathf.Exp(-Mathf.Max(0, d) * 13);
                var color = Color.Lerp(new Color(1, 0.57f, 0.02f), new Color(1, 0.94f, 0.48f),
                    Mathf.Clamp01(-d * (isStar ? 9 : 45)));
                color.a = Mathf.Max(Mathf.Clamp01(0.5f - d * 48), glow * 0.55f);
                texture.SetPixel(x, y, color);
            }
            texture.Apply(true, true);
            return texture;
        }
    }
}
