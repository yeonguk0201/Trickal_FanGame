using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Tele-0 (docs/42, D13): the one range warning for every area attack (bomb, 자폭형, death blasts, the lob's landing,
    // 새마음금고's landing and meteors); `verticalScale` below 1 draws the same dashes as a floor ellipse.
    // Visual only: a red dashed circle on the floor that marks where an explosion will hit. Its outer edge is the
    // damage radius. It blinks with the bomb's fuse flash (BombFuseFlash timing), faster and brighter until the
    // explosion, and the owner removes it when the explosion goes off. Never consumes UnityEngine.Random.
    [DisallowMultipleComponent]
    public sealed class DashedRadiusIndicator : MonoBehaviour
    {
        // Over the bomb scorch (-60), pits (-10/-9) and the aura field (-7), under every actor (0). Under the pits
        // the circle vanished wherever it reached over a pit.
        public const int SortingOrder = -6;
        public const float LineWidth = 0.07f;
        // Arc length of one dash plus its gap; DashShare of it is drawn.
        public const float DashPeriod = 0.34f;
        public const float DashShare = 0.55f;
        public const int MinimumDashCount = 8;
        public const float MinimumAlpha = 0.25f;
        private const int SegmentsPerDash = 3;
        public static readonly Color WarningRed = new(1f, 0.13f, 0.1f, 0.9f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static Material sharedMaterial;

        private MeshRenderer meshRenderer;
        private Mesh mesh;
        private MaterialPropertyBlock properties;
        private float radius;
        private Color tint = WarningRed;
        private float startTime;
        private float duration;

        public float Radius => radius;
        public float VerticalScale { get; private set; } = 1f;
        public bool Visible => meshRenderer != null && meshRenderer.enabled;
        public int DashCount { get; private set; }
        public float Alpha { get; private set; }
        public Color Tint => tint;
        // Wave-0 spawn preview (2026-12-15 user): a solid ring with a translucent fill instead of dashes.
        public bool Solid { get; private set; }
        public float FillAlpha { get; private set; }
        public Color RingColor { get; private set; }
        public Color FillColor { get; private set; }
        public const int SolidSegmentCount = 48;
        public MeshRenderer Renderer => meshRenderer;

        // `duration` is the time until the explosion the circle warns of. `color` defaults to WarningRed; Wave-0's
        // spawn preview passes its own so "an enemy appears here" never reads as "this hurts".
        public static DashedRadiusIndicator Create(Vector2 center, float damageRadius, Renderer sortingSource,
            float currentTime, float duration, Color? color = null, float verticalScale = 1f)
        {
            var root = new GameObject("Explosion radius warning");
            root.transform.position = center;
            var indicator = root.AddComponent<DashedRadiusIndicator>();
            indicator.tint = color ?? WarningRed;
            indicator.VerticalScale = Mathf.Clamp(verticalScale, 0.05f, 1f);
            indicator.Build(Mathf.Max(0.05f, damageRadius), sortingSource);
            indicator.startTime = currentTime;
            indicator.duration = Mathf.Max(0.01f, duration);
            indicator.RenderAt(currentTime);
            return indicator;
        }

        // A solid ring of LineWidth in `ringColor`, the disc inside filled with `fillColor` (the ring's colour by
        // default) at `fillAlpha`. The colours ride on the vertices; the blink only scales the alpha.
        public static DashedRadiusIndicator CreateSolid(Vector2 center, float radius, Renderer sortingSource,
            float currentTime, float duration, Color ringColor, float fillAlpha, Color? fillColor = null)
        {
            var root = new GameObject("Explosion radius warning");
            root.transform.position = center;
            var indicator = root.AddComponent<DashedRadiusIndicator>();
            indicator.RingColor = ringColor;
            indicator.FillColor = fillColor ?? ringColor;
            indicator.tint = new Color(1f, 1f, 1f, ringColor.a);
            indicator.Solid = true;
            indicator.FillAlpha = Mathf.Clamp01(fillAlpha);
            indicator.BuildSolid(Mathf.Max(0.05f, radius), sortingSource);
            indicator.startTime = currentTime;
            indicator.duration = Mathf.Max(0.01f, duration);
            indicator.RenderAt(currentTime);
            return indicator;
        }

        public static int DashCountFor(float damageRadius) =>
            Mathf.Max(MinimumDashCount, Mathf.RoundToInt(2f * Mathf.PI * damageRadius / DashPeriod));

        // Blinks in step with the fuse flash and never fades out completely, so the circle stays readable.
        public static float AlphaAt(float elapsed, float duration)
        {
            float flash = BombFuseFlash.Intensity(Mathf.Min(elapsed, duration - 0.0001f), duration) /
                          BombFuseFlash.MaxOpacity;
            return Mathf.Lerp(MinimumAlpha, 1f, Mathf.Clamp01(flash));
        }

        // Solid marks (Wave-0 spawn preview, 2026-12-15 user: the fuse blink was distracting): steady until
        // SolidBlinkSeconds before the end, then a shallow blink that speeds up, slower than the fuse.
        public const float SolidBlinkSeconds = 2f;
        public const float SolidBlinkStartHz = 1.2f;
        public const float SolidBlinkEndHz = 6f;
        public const float SolidBlinkStartDepth = 0.12f;
        public const float SolidBlinkEndDepth = 0.35f;

        public static float SolidAlphaAt(float elapsed, float duration)
        {
            float blinkFor = Mathf.Min(SolidBlinkSeconds, duration);
            float t = elapsed - (duration - blinkFor);
            if (t <= 0f) return 1f;
            t = Mathf.Min(t, blinkFor);
            float share = t / blinkFor;
            // Phase of a frequency rising linearly from the start rate to the end rate.
            float cycles = SolidBlinkStartHz * t + (SolidBlinkEndHz - SolidBlinkStartHz) * t * share * 0.5f;
            float depth = Mathf.Lerp(SolidBlinkStartDepth, SolidBlinkEndDepth, share);
            return 1f - depth * (0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * cycles));
        }

        private void Update() => RenderAt(Time.time);

        public void RenderAt(float currentTime)
        {
            if (meshRenderer == null) return;
            Alpha = Solid ? SolidAlphaAt(currentTime - startTime, duration) : AlphaAt(currentTime - startTime, duration);
            Color color = tint;
            color.a *= Alpha;
            properties ??= new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(properties);
            properties.SetColor(ColorId, color);
            meshRenderer.SetPropertyBlock(properties);
        }

        // Hides the dashes and leaves the object to its owner (an owner that lingers after the hit).
        public void Hide()
        {
            if (meshRenderer != null) meshRenderer.enabled = false;
        }

        // Restarts the blink for a warning that began earlier than this circle (or was re-timed).
        public void Retime(float warningStartTime, float warningDuration)
        {
            startTime = warningStartTime;
            duration = Mathf.Max(0.01f, warningDuration);
        }

        public void Remove()
        {
            if (this == null) return;
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        private void BuildSolid(float markRadius, Renderer sortingSource)
        {
            radius = markRadius;
            int count = SolidSegmentCount;
            float outer = radius, inner = Mathf.Max(0f, radius - LineWidth);
            // Ring: inner/outer pairs. Fill: its own inner ring at FillAlpha plus the centre, so the two never blend.
            var vertices = new Vector3[count * 2 + count + 1];
            var colors = new Color[vertices.Length];
            var triangles = new int[count * 6 + count * 3];
            // Vertex colours skip the gamma conversion material colours get; convert them in a Linear project.
            Color ring = ToRenderSpace(RingColor), fill = ToRenderSpace(FillColor);
            int t = 0;
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                vertices[i * 2] = new Vector3(cos * inner, sin * inner, 0f);
                vertices[i * 2 + 1] = new Vector3(cos * outer, sin * outer, 0f);
                colors[i * 2] = colors[i * 2 + 1] = new Color(ring.r, ring.g, ring.b, 1f);
                vertices[count * 2 + i] = vertices[i * 2];
                colors[count * 2 + i] = new Color(fill.r, fill.g, fill.b, FillAlpha);
                int a = i * 2, b = (i + 1) % count * 2;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b + 1;
                triangles[t++] = a; triangles[t++] = b + 1; triangles[t++] = b;
            }

            int center = count * 3;
            vertices[center] = Vector3.zero;
            colors[center] = new Color(fill.r, fill.g, fill.b, FillAlpha);
            for (int i = 0; i < count; i++)
            {
                triangles[t++] = center;
                triangles[t++] = count * 2 + (i + 1) % count;
                triangles[t++] = count * 2 + i;
            }

            mesh = new Mesh { name = "Spawn mark", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            AttachRenderer(sortingSource);
        }

        private static Color ToRenderSpace(Color color) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;

        private void Build(float damageRadius, Renderer sortingSource)
        {
            radius = damageRadius;
            DashCount = DashCountFor(radius);
            float outer = radius;
            float inner = Mathf.Max(0f, radius - LineWidth);
            // An ellipse keeps the same line width: the inner edge pulls in by the width on both axes.
            float outerY = radius * VerticalScale;
            float innerY = Mathf.Max(0f, outerY - LineWidth);
            int vertexCount = DashCount * (SegmentsPerDash + 1) * 2;
            var vertices = new Vector3[vertexCount];
            var triangles = new int[DashCount * SegmentsPerDash * 6];
            float step = 2f * Mathf.PI / DashCount;
            int v = 0, t = 0;
            for (int dash = 0; dash < DashCount; dash++)
            {
                float from = dash * step;
                float span = step * DashShare;
                int first = v;
                for (int segment = 0; segment <= SegmentsPerDash; segment++)
                {
                    float angle = from + span * segment / SegmentsPerDash;
                    float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                    vertices[v++] = new Vector3(cos * inner, sin * innerY, 0f);
                    vertices[v++] = new Vector3(cos * outer, sin * outerY, 0f);
                }

                for (int segment = 0; segment < SegmentsPerDash; segment++)
                {
                    int a = first + segment * 2;
                    triangles[t++] = a;
                    triangles[t++] = a + 1;
                    triangles[t++] = a + 3;
                    triangles[t++] = a;
                    triangles[t++] = a + 3;
                    triangles[t++] = a + 2;
                }
            }

            mesh = new Mesh { name = "Explosion radius dashes", hideFlags = HideFlags.DontSave };
            mesh.vertices = vertices;
            var colors = new Color[vertexCount];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            mesh.colors = colors;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            AttachRenderer(sortingSource);
        }

        private void AttachRenderer(Renderer sortingSource)
        {
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            if (sharedMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                    sharedMaterial = new Material(shader)
                        { name = "Explosion radius warning", hideFlags = HideFlags.DontSave };
            }

            meshRenderer.sharedMaterial = sharedMaterial;
            meshRenderer.sortingLayerID = sortingSource != null ? sortingSource.sortingLayerID : 0;
            meshRenderer.sortingOrder = SortingOrder;
        }
    }
}
