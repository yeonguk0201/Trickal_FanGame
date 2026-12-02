using TrickalFanGame.Item;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Gauge-FX: the 교주의 권능 gauge's liquid look, layered over GamePowerHudView's flat cells without changing them.
    // - Charging: the filled part reads as water. A glass gloss stripe runs down its left side, caustic ripples drift
    //   up through it, and its top is a moving wave: a strip of the same water whose wavy top edge rises out of the
    //   cell's straight edge (never dipping below it, so no gap opens between the water and the wave), lit along the crest.
    // - Full: the gloss stays, a shine sweeps up the gold bar now and then, and a gold halo pulses behind the gauge.
    // - Overcharge: the red part gets its own red halo that fades upward into the gold one, and the top red cell bleeds
    //   into the gold cell above it so the two colours meet in a gradient instead of a hard line.
    // - Ticks: the cells touch, so thin tick lines mark the room count on the empty part. The liquid covers every tick
    //   at or below its surface, so a filled cell shows no line.
    // Everything is built at play time only (never saved into the scene) from textures generated in code.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(GamePowerHudView))]
    public sealed class GamePowerGaugeEffects : MonoBehaviour
    {
        public const float RippleSpeed = 0.35f;
        public const float SurfaceWaveSpeed = 0.6f;
        public const float SweepPeriod = 2.4f;
        public const float SweepDuration = 0.75f;
        public const float HaloPadding = 16f;
        public static readonly Color RippleColor = new(1f, 1f, 1f, 0.32f);
        public static readonly Color GlossColor = new(1f, 1f, 1f, 0.5f);
        public static readonly Color SurfaceColor = new(0.9f, 0.98f, 1f, 0.9f);
        // The wave strip, in UI units: it starts SurfaceOverlap below the straight water line and its wavy top edge
        // runs between SurfaceTroughHeight and SurfaceCrestHeight above that line.
        public const float SurfaceOverlap = 2f;
        public const float SurfaceTroughHeight = 0.5f;
        public const float SurfaceCrestHeight = 4f;
        private const float SurfaceStripHeight = SurfaceOverlap + SurfaceCrestHeight + 1f;
        public static readonly Color SweepColor = new(1f, 1f, 0.92f, 0.75f);
        public static readonly Color GoldHaloColor = new(1f, 0.8f, 0.25f, 1f);
        public static readonly Color RedHaloColor = new(1f, 0.25f, 0.18f, 1f);
        public const float TickThickness = 1.5f;
        public static readonly Color TickColor = GamePowerHudView.GaugeFrameColor;

        private static Texture2D rippleTexture;
        private static Texture2D glossTexture;
        private static Texture2D surfaceTexture;
        private static Texture2D sweepTexture;
        private static Texture2D glowTexture;
        private static Texture2D fadeTexture;

        private GamePowerHudView view;
        private RectTransform bar;
        private RectTransform gauge;
        private RawImage ripple;
        private RawImage gloss;
        private RawImage surface;
        private RawImage sweep;
        private RawImage blend;
        private RawImage goldHalo;
        private RawImage redHalo;
        private RawImage[] ticks = System.Array.Empty<RawImage>();
        private bool built;

        public bool IsBuilt => built;
        public RawImage Ripple => ripple;
        public RawImage Gloss => gloss;
        public RawImage Surface => surface;
        public RawImage Sweep => sweep;
        public RawImage Blend => blend;
        public RawImage GoldHalo => goldHalo;
        public RawImage RedHalo => redHalo;
        public System.Collections.Generic.IReadOnlyList<RawImage> Ticks => ticks;

        public static GamePowerGaugeEffects Ensure(GamePowerHudView owner)
        {
            if (owner == null || !Application.isPlaying) return null;
            return owner.TryGetComponent(out GamePowerGaugeEffects effects)
                ? effects
                : owner.gameObject.AddComponent<GamePowerGaugeEffects>();
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!built && !TryBuild()) return;
            Render(Time.unscaledTime);
        }

        private void OnDisable()
        {
            SetAll(false);
            ShowTicks(0, 0, 0f);
        }

        private void OnDestroy()
        {
            foreach (RawImage image in new[] { ripple, gloss, surface, sweep, blend, goldHalo, redHalo })
                if (image != null) Destroy(image.gameObject);
            foreach (RawImage tick in ticks)
                if (tick != null) Destroy(tick.gameObject);
        }

        private bool TryBuild()
        {
            view = GetComponent<GamePowerHudView>();
            if (view == null || view.GaugeCells.Count == 0 || view.GaugeCells[0] == null) return false;
            bar = view.GaugeCells[0].transform.parent as RectTransform;
            gauge = bar != null ? bar.parent as RectTransform : null;
            if (gauge == null || gauge == transform) return false;

            // Halos sit behind the gauge in the panel, outside the bar's mask.
            goldHalo = Create("Gauge FX Gold Halo", gauge.parent, GlowTexture, false);
            redHalo = Create("Gauge FX Red Halo", gauge.parent, GlowTexture, false);
            int behind = gauge.GetSiblingIndex();
            goldHalo.transform.SetSiblingIndex(behind);
            redHalo.transform.SetSiblingIndex(behind + 1);
            foreach (RawImage halo in new[] { goldHalo, redHalo })
            {
                RectTransform rect = halo.rectTransform;
                rect.anchorMin = gauge.anchorMin;
                rect.anchorMax = gauge.anchorMax;
                rect.pivot = new Vector2(0.5f, 0.5f);
            }

            // Ticks sit over the cells but under the liquid layers, which cover them as the gauge fills.
            ticks = new RawImage[Mathf.Max(0, view.GaugeCells.Count - 1)];
            for (int index = 0; index < ticks.Length; index++)
            {
                ticks[index] = Create($"Gauge FX Tick {index + 1}", bar, null, true);
                ticks[index].color = TickColor;
            }

            // Liquid layers sit inside the bar, over the cells, so its mask rounds them off with the cells.
            blend = Create("Gauge FX Blend", bar, FadeTexture, true);
            // The wave strip goes under the ripples and gloss, so they still show through its lower part.
            surface = Create("Gauge FX Surface", bar, SurfaceTexture, true);
            ripple = Create("Gauge FX Ripple", bar, RippleTexture, true);
            gloss = Create("Gauge FX Gloss", bar, GlossTexture, true);
            sweep = Create("Gauge FX Sweep", bar, SweepTexture, true);
            built = true;
            return true;
        }

        private static RawImage Create(string name, Transform parent, Texture texture, bool centred)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.hideFlags = HideFlags.DontSave;
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            if (centred) rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            RawImage image = go.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        private void Render(float time)
        {
            ItemDefinition held = view.Definition;
            int required = held != null ? held.ActiveChargeRooms : 0;
            int charge = view.Slot != null ? view.Slot.Charge : 0;
            int filled = Mathf.Clamp(charge, 0, required);
            if (required <= 0 || !gauge.gameObject.activeInHierarchy)
            {
                SetAll(false);
                ShowTicks(0, 0, 0f);
                return;
            }

            Vector2 inner = bar.sizeDelta;
            ShowTicks(required, filled, inner.x);
            if (filled <= 0)
            {
                SetAll(false);
                return;
            }
            float bottom = -inner.y * 0.5f;
            float top = CellTop(filled - 1, inner.y);
            float liquid = Mathf.Max(0f, top - bottom);
            bool full = view.IsShowingFull;
            int overcharge = view.ShownOvercharge;

            // Ripples drift up and sway; the uv keeps the bar's scale so they don't stretch with the fill.
            Place(ripple.rectTransform, bottom, liquid, inner.x);
            float aspect = inner.y > 0f ? inner.x / inner.y : 0.15f;
            ripple.uvRect = new Rect(0.08f * Mathf.Sin(time * 0.9f), -time * RippleSpeed,
                aspect * 3.2f, liquid / Mathf.Max(1f, inner.y) * 1.6f);
            ripple.color = full ? new Color(1f, 1f, 1f, RippleColor.a * 0.45f) : RippleColor;
            ripple.gameObject.SetActive(true);

            Place(gloss.rectTransform, bottom, liquid, inner.x);
            gloss.color = full ? new Color(1f, 1f, 0.9f, GlossColor.a + 0.1f) : GlossColor;
            gloss.gameObject.SetActive(true);

            // The wavy water top only while the water is still rising. The strip carries the water colour itself.
            bool showSurface = !full;
            if (showSurface)
            {
                Place(surface.rectTransform, top - SurfaceOverlap, SurfaceStripHeight, inner.x);
                surface.uvRect = new Rect(time * SurfaceWaveSpeed, 0f, 0.6f, 1f);
                surface.color = Color.white;
            }
            surface.gameObject.SetActive(showSurface);

            // A shine sweeps bottom to top across the whole full bar, then rests.
            float phase = Mathf.Repeat(time, SweepPeriod);
            bool sweeping = full && phase < SweepDuration;
            if (sweeping)
            {
                float height = inner.y * 0.55f;
                float t = phase / SweepDuration;
                float y = Mathf.Lerp(bottom - height, -bottom, t * t * (3f - 2f * t));
                Place(sweep.rectTransform, y, height, inner.x);
                sweep.color = SweepColor;
            }
            sweep.gameObject.SetActive(sweeping);

            // The top red cell bleeds into the gold cell above it.
            bool blending = full && overcharge > 0 && overcharge < required;
            if (blending)
            {
                float boundary = CellTop(overcharge - 1, inner.y);
                float cellHeight = view.GaugeCells[overcharge - 1].rectTransform.sizeDelta.y;
                float height = cellHeight * 0.7f;
                Place(blend.rectTransform, boundary - cellHeight * 0.15f, height, inner.x);
                blend.color = GamePowerHudView.OverchargeCellColor;
            }
            blend.gameObject.SetActive(blending);

            // Halos: gold behind the whole gauge, red behind the overcharged part, fading upward into the gold.
            float glow = GamePowerHudView.FullGlowAmount(time);
            Vector2 centre = gauge.anchoredPosition;
            Vector2 size = gauge.sizeDelta;
            if (full)
            {
                RectTransform rect = goldHalo.rectTransform;
                rect.anchoredPosition = centre;
                rect.sizeDelta = size + Vector2.one * (HaloPadding * 2f);
                goldHalo.color = WithAlpha(GoldHaloColor, Mathf.Lerp(0.5f, 0.9f, glow));
            }
            goldHalo.gameObject.SetActive(full);

            bool redGlow = full && overcharge > 0;
            if (redGlow)
            {
                float gaugeBottom = centre.y - size.y * 0.5f;
                float boundary = centre.y + CellTop(overcharge - 1, inner.y);
                // Reaching past the boundary lets the glow's soft top end overlap the gold.
                float height = boundary - gaugeBottom + HaloPadding * 2f + size.x * 0.5f;
                RectTransform rect = redHalo.rectTransform;
                rect.anchoredPosition = new Vector2(centre.x, gaugeBottom - HaloPadding + height * 0.5f);
                rect.sizeDelta = new Vector2(size.x + HaloPadding * 2f, height);
                redHalo.color = WithAlpha(RedHaloColor, Mathf.Lerp(0.55f, 0.95f, glow));
            }
            redHalo.gameObject.SetActive(redGlow);
        }

        // The top edge of cell `index` in the bar's centred space.
        private float CellTop(int index, float innerHeight)
        {
            if (index < 0) return -innerHeight * 0.5f;
            RectTransform cell = view.GaugeCells[Mathf.Min(index, view.GaugeCells.Count - 1)].rectTransform;
            return cell.anchoredPosition.y + cell.sizeDelta.y * 0.5f;
        }

        private static void Place(RectTransform rect, float bottom, float height, float width)
        {
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(0f, bottom + height * 0.5f);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        // Tick `index` is the line on top of cell `index`. Only the ones above the liquid's surface show; the one at
        // the surface is covered too, so the surface wave reads as the water's edge.
        private void ShowTicks(int required, int filled, float width)
        {
            for (int index = 0; index < ticks.Length; index++)
            {
                RawImage tick = ticks[index];
                if (tick == null) continue;
                bool show = index < required - 1 && index >= filled;
                if (show)
                {
                    RectTransform rect = tick.rectTransform;
                    rect.sizeDelta = new Vector2(width, TickThickness);
                    rect.anchoredPosition = new Vector2(0f, CellTop(index, 0f));
                }
                if (tick.gameObject.activeSelf != show) tick.gameObject.SetActive(show);
            }
        }

        private void SetAll(bool active)
        {
            foreach (RawImage image in new[] { ripple, gloss, surface, sweep, blend, goldHalo, redHalo })
                if (image != null && image.gameObject.activeSelf != active) image.gameObject.SetActive(active);
        }

        // ---- Generated textures (white with alpha; the RawImage colour tints them) ----

        private static Texture2D RippleTexture => rippleTexture != null ? rippleTexture : rippleTexture = Build(
            "Gauge FX Ripple", 64, 64, TextureWrapMode.Repeat, (u, v) =>
            {
                const float Tau = Mathf.PI * 2f;
                // Whole-number frequencies keep the pattern tileable.
                float n = Mathf.Sin(Tau * (u + 2f * v)) + Mathf.Sin(Tau * (-2f * u + 3f * v) + 1.3f) +
                          0.6f * Mathf.Sin(Tau * (3f * u - v) + 2.1f);
                n = (n + 2.6f) / 5.2f;
                return Smooth(0.58f, 0.86f, n);
            });

        // A glass highlight down the left side and a faint rim on the right.
        private static Texture2D GlossTexture => glossTexture != null ? glossTexture : glossTexture = Build(
            "Gauge FX Gloss", 32, 4, TextureWrapMode.Clamp, (u, _) =>
                Mathf.Exp(-Sq((u - 0.3f) / 0.11f)) * 0.95f + Mathf.Exp(-Sq((u - 0.88f) / 0.07f)) * 0.35f);

        // The wave strip: water-coloured below a wavy edge, lit just under the edge, clear above it. Tileable sideways.
        private static Texture2D SurfaceTexture
        {
            get
            {
                if (surfaceTexture != null) return surfaceTexture;
                const int Width = 64;
                const int Height = 32;
                float unitsPerPixel = SurfaceStripHeight / Height;
                Color water = GamePowerHudView.FilledCellColor;
                surfaceTexture = BuildColored("Gauge FX Surface", Width, Height, (u, v) =>
                {
                    float y = v * SurfaceStripHeight;
                    float wave = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * 2f * u);
                    float edge = SurfaceOverlap + Mathf.Lerp(SurfaceTroughHeight, SurfaceCrestHeight, wave);
                    float depth = edge - y;
                    float alpha = Mathf.Clamp01(depth / unitsPerPixel + 0.5f);
                    float light = Mathf.Exp(-Sq(Mathf.Max(0f, depth) / 1.1f)) * SurfaceColor.a;
                    Color colour = Color.Lerp(water, SurfaceColor, light);
                    colour.a = alpha;
                    return colour;
                });
                surfaceTexture.wrapModeU = TextureWrapMode.Repeat;
                surfaceTexture.wrapModeV = TextureWrapMode.Clamp;
                return surfaceTexture;
            }
        }

        // A soft diagonal band of light.
        private static Texture2D SweepTexture => sweepTexture != null ? sweepTexture : sweepTexture = Build(
            "Gauge FX Sweep", 32, 64, TextureWrapMode.Clamp, (u, v) =>
            {
                float d = v - 0.5f + (u - 0.5f) * 0.5f;
                return Mathf.Exp(-Sq(d / 0.1f));
            });

        // A capsule-shaped glow: brightest along the centre line, fading out to every edge.
        private static Texture2D GlowTexture => glowTexture != null ? glowTexture : glowTexture = Build(
            "Gauge FX Glow", 64, 128, TextureWrapMode.Clamp, (u, v) =>
            {
                float x = (u - 0.5f) * 64f;
                float y = Mathf.Clamp(v * 128f, 32f, 96f) - v * 128f;
                float d = Mathf.Sqrt(x * x + y * y) / 32f;
                return Sq(Mathf.Clamp01(1f - d));
            });

        // Opaque at the bottom, clear at the top.
        private static Texture2D FadeTexture => fadeTexture != null ? fadeTexture : fadeTexture = Build(
            "Gauge FX Fade", 4, 32, TextureWrapMode.Clamp, (_, v) => 1f - Smooth(0f, 1f, v));

        private static Texture2D Build(string name, int width, int height, TextureWrapMode wrap,
            System.Func<float, float, float> alpha)
        {
            Texture2D texture = BuildColored(name, width, height,
                (u, v) => new Color(1f, 1f, 1f, alpha(u, v)));
            texture.wrapMode = wrap;
            return texture;
        }

        private static Texture2D BuildColored(string name, int width, int height,
            System.Func<float, float, Color> colour)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color c = colour((x + 0.5f) / width, (y + 0.5f) / height);
                c.a = Mathf.Clamp01(c.a);
                pixels[y * width + x] = c;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        private static float Sq(float value) => value * value;
    }
}
