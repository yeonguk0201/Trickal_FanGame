using UnityEngine;

namespace TrickalFanGame.Combat
{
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
        private float startTime;
        private float duration;

        public float Radius => radius;
        public int DashCount { get; private set; }
        public float Alpha { get; private set; }
        public MeshRenderer Renderer => meshRenderer;

        // `duration` is the time until the explosion the circle warns of.
        public static DashedRadiusIndicator Create(Vector2 center, float damageRadius, Renderer sortingSource,
            float currentTime, float duration)
        {
            var root = new GameObject("Explosion radius warning");
            root.transform.position = center;
            var indicator = root.AddComponent<DashedRadiusIndicator>();
            indicator.Build(Mathf.Max(0.05f, damageRadius), sortingSource);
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

        private void Update() => RenderAt(Time.time);

        public void RenderAt(float currentTime)
        {
            if (meshRenderer == null) return;
            Alpha = AlphaAt(currentTime - startTime, duration);
            Color color = WarningRed;
            color.a *= Alpha;
            properties ??= new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(properties);
            properties.SetColor(ColorId, color);
            meshRenderer.SetPropertyBlock(properties);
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

        private void Build(float damageRadius, Renderer sortingSource)
        {
            radius = damageRadius;
            DashCount = DashCountFor(radius);
            float outer = radius;
            float inner = Mathf.Max(0f, radius - LineWidth);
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
                    Vector3 direction = new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    vertices[v++] = direction * inner;
                    vertices[v++] = direction * outer;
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
