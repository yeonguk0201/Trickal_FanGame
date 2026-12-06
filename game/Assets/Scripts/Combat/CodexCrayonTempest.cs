using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Shared by the standalone preview and the boss test room.
    [ExecuteAlways]
    public sealed class CodexCrayonTempest : MonoBehaviour
    {
        public enum Form { Projectile, Zone, Orbit }

        private const float Squash = 0.43f;
        private const float Feather = 0.014f;
        private CrayonWhirlwindEffect.Shape shape;
        private float age, visibility, seed, hitRadius, pullRadius, growSeconds;
        private bool showDebris;
        private readonly List<float> widths = new List<float>();
        private readonly List<Color> colors = new List<Color>();
        private readonly MeshPieces back = new MeshPieces();
        private readonly MeshPieces front = new MeshPieces();
        private readonly MeshPieces groundPieces = new MeshPieces();
        private readonly List<Vector3> run = new List<Vector3>();
        private readonly List<float> runWidths = new List<float>();
        private readonly List<Color> runColors = new List<Color>();
        private Mesh bodyMesh, groundMesh;
        private Mesh plasmaFloor, plasmaCore, plasmaLight;
        private Material plasma;
        private const int Rows = 32;
        private readonly Vector3[] profile = new Vector3[(Rows + 1) * 2];
        private static readonly int StormId = Shader.PropertyToID("_Storm");
        private float FootRadius => kind == CrayonWhirlwindKind.Zone ? 1.26f : shape.BottomRadius;
        private float GroundRadius => kind == CrayonWhirlwindKind.Zone ? 2.48f : shape.BottomRadius * 4.6f + 0.38f;
        private CrayonEffectPalette palette;

        private CrayonWhirlwindKind kind;
        private bool goldenState, burst;
        private float fadeStart = -1f, fadeAlpha;

        // The column turns see-through while the player stands behind it (2026-12-06 user), so they stay visible.
        private const float BehindBodyAlpha = 0.33f;
        private const float BehindFadeSpeed = 6f;
        private const float PlayerHalfWidth = 0.4f;
        private float bodyFade = 1f;

        // The player's feet, set by the boss runtime each frame; null when there is no player to look for.
        internal Vector2? ViewerFeet { get; set; }

        internal static CodexCrayonTempest Show(Vector2 position, CrayonWhirlwindKind kind, bool golden,
            float hitRadius, float pullRadius, float grow, Renderer source, int groundOrder, int bodyOrder)
        {
            Form form = kind == CrayonWhirlwindKind.Zone ? Form.Zone :
                kind == CrayonWhirlwindKind.Spinning ? Form.Orbit : Form.Projectile;
            var effect = Create(form, hitRadius, pullRadius, Random.Range(0f, 100f));
            effect.growSeconds = Mathf.Max(0.001f, grow);
            foreach (var layer in effect.GetComponentsInChildren<MeshRenderer>())
            {
                if (source != null) layer.sortingLayerID = source.sortingLayerID;
                int order = layer.sortingOrder;
                layer.sortingOrder = (source != null ? source.sortingOrder : 0) +
                    (order < 0 ? groundOrder + order + 5 : bodyOrder + order - 12);
            }
            effect.Draw(position, 0f, 1f, golden);
            return effect;
        }

        internal void Finish(bool withBurst)
        {
            if (fadeStart >= 0f) return;
            fadeStart = age;
            fadeAlpha = visibility;
            burst = withBurst;
            if (fadeAlpha <= 0.001f) Destroy(gameObject);
        }

        private void Update()
        {
            if (fadeStart < 0f || !Application.isPlaying) return;
            float next = age + Time.deltaTime;
            float fade = (next - fadeStart) / (burst ? 0.22f : 0.35f);
            if (fade >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (burst) transform.localScale = Vector3.one * (1f + 0.35f * fade);
            Draw(transform.position, next, fadeAlpha * (1f - fade), goldenState);
        }

        public static CodexCrayonTempest Create(Form form, float hitRadius, float pullRadius, float seed)
        {
            Shader shader = Resources.Load<Shader>("CombatEffects/CodexTempestPlasma");
            if (!shader || !shader.isSupported) throw new System.InvalidOperationException("Missing tempest plasma shader");
            var root = new GameObject("Codex Tempest " + form);
            var effect = root.AddComponent<CodexCrayonTempest>();
            effect.kind = form switch
            {
                Form.Zone => CrayonWhirlwindKind.Zone,
                Form.Orbit => CrayonWhirlwindKind.Spinning,
                _ => CrayonWhirlwindKind.Launched
            };
            effect.shape = CrayonWhirlwindEffect.ShapeOf(effect.kind);
            effect.hitRadius = hitRadius;
            effect.pullRadius = pullRadius;
            effect.seed = seed;
            effect.growSeconds = form == Form.Zone ? 0.6f : 0.24f;
            effect.bodyMesh = AddLayer(root.transform, "Vortex volume", 12);
            effect.groundMesh = AddLayer(root.transform, "Ground wind", -5);
            effect.plasma = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            effect.plasmaFloor = effect.CreatePlasma("Ground plasma", -6, 0, out effect.plasmaFloorRenderer);
            effect.plasmaCore = effect.CreatePlasma("Storm core", 11, 1, out effect.plasmaCoreRenderer);
            effect.plasmaLight = effect.CreatePlasma("Crest light", 13, 2, out effect.plasmaLightRenderer);
            return effect;
        }

        private Mesh CreatePlasma(string name, int order, int layer, out MeshRenderer renderer)
        {
            Mesh mesh = AddLayer(transform, name, order, plasma);
            renderer = transform.Find(name).GetComponent<MeshRenderer>();
            var uv = new List<Vector3>(profile.Length);
            var triangles = new List<int>(Rows * 6);
            for (int row = 0; row <= Rows; row++)
            {
                float y = row / (float)Rows;
                if (layer == 0) y = y * 2f - 1f;
                uv.Add(new Vector3(-1f, y, layer));
                uv.Add(new Vector3(1f, y, layer));
                if (row == 0) continue;
                int i = row * 2;
                triangles.Add(i - 2); triangles.Add(i); triangles.Add(i - 1);
                triangles.Add(i - 1); triangles.Add(i); triangles.Add(i + 1);
            }
            mesh.vertices = profile;
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private void UpdatePlasma(float grow, bool golden, bool floor, bool core, bool light)
        {
            float alpha = visibility * grow;
            // w: the body layers' see-through factor (the ground plasma ignores it).
            plasma.SetVector(StormId, new Vector4(age + seed, alpha, golden ? 1f : 0f, bodyFade));
            plasmaFloorRenderer.enabled = floor && alpha > 0.002f;
            plasmaCoreRenderer.enabled = core && alpha > 0.002f;
            plasmaLightRenderer.enabled = light && alpha > 0.002f;
            if (alpha <= 0.002f) return;
            float radius = GroundRadius * Mathf.Lerp(0.65f, 1f, grow);
            for (int row = 0; row <= Rows; row++)
            {
                float y = (row / (float)Rows - 0.5f) * radius * 1.15f;
                profile[row * 2] = new Vector3(-radius, y);
                profile[row * 2 + 1] = new Vector3(radius, y);
            }
            plasmaFloor.vertices = profile;
            plasmaFloor.RecalculateBounds();
            for (int row = 0; row <= Rows; row++)
            {
                float h = row / (float)Rows;
                float span = RadiusAt(h, grow) * 1.38f;
                float center = SwayAt(h);
                float y = h * Height(grow);
                profile[row * 2] = new Vector3(center - span, y);
                profile[row * 2 + 1] = new Vector3(center + span, y);
            }
            plasmaCore.vertices = profile;
            plasmaLight.vertices = profile;
            plasmaCore.RecalculateBounds();
            plasmaLight.RecalculateBounds();
        }

        private MeshRenderer plasmaFloorRenderer, plasmaCoreRenderer, plasmaLightRenderer;

        private static Mesh AddLayer(Transform parent, string name, int orderOffset, Material material = null)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "crayon " + name };
            mesh.MarkDynamic();
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material != null ? material : CrayonShockwaveRingEffect.SharedMaterial();
            renderer.sortingOrder = orderOffset;
            return mesh;
        }

        private void OnDestroy()
        {
            CombatEffectArtwork.Release(bodyMesh);
            CombatEffectArtwork.Release(groundMesh);
            CombatEffectArtwork.Release(plasmaFloor);
            CombatEffectArtwork.Release(plasmaCore);
            CombatEffectArtwork.Release(plasmaLight);
            CombatEffectArtwork.Release(plasma);
        }


        public void Draw(Vector2 position, float ageSeconds, float shown, bool golden,
            bool showGround = true, bool showBody = true, bool showDebris = true, bool showPlasma = true)
        {
            transform.position = position;
            goldenState = golden;
            age = Mathf.Max(0f, ageSeconds);
            visibility = Mathf.Clamp01(shown);
            this.showDebris = showDebris;
            palette = CrayonEffectPalette.For(golden);
            back.Clear();
            front.Clear();
            groundPieces.Clear();
            float grow = Mathf.SmoothStep(0f, 1f, age / growSeconds);
            float bodyTarget = IsPlayerBehind(grow) ? BehindBodyAlpha : 1f;
            bodyFade = Application.isPlaying
                ? Mathf.MoveTowards(bodyFade, bodyTarget, BehindFadeSpeed * Time.deltaTime)
                : bodyTarget;
            UpdatePlasma(grow, golden, showGround && showPlasma, showBody && showPlasma, showBody && showPlasma);
            if (visibility * grow > 0.002f)
            {
                if (showGround) BuildGround(grow);
                if (showBody) BuildFunnel(grow, visibility * grow * bodyFade);
            }
            front.AppendTo(back);
            back.Apply(bodyMesh);
            groundPieces.Apply(groundMesh);
        }

        // Feet above the column's foot and inside its outline at that height: the column is drawn over the player.
        private bool IsPlayerBehind(float grow)
        {
            if (!ViewerFeet.HasValue) return false;
            Vector2 feet = ViewerFeet.Value;
            float height = Height(grow);
            float rise = feet.y - transform.position.y;
            if (rise <= 0f || height <= 0.001f || rise >= height) return false;
            float h01 = rise / height;
            float reach = RadiusAt(h01, grow) * 1.38f + PlayerHalfWidth;
            return Mathf.Abs(feet.x - (transform.position.x + SwayAt(h01))) <= reach;
        }

        private float Height(float grow) =>
            shape.Height * Mathf.Lerp(0.35f, 1f, grow) * Mathf.Lerp(0.72f, 1f, visibility);

        private float RadiusAt(float h01, float grow)
        {
            float h = Mathf.Clamp01(h01);
            float radius;
            if (kind == CrayonWhirlwindKind.Zone)
            {
                const float waistHeight = 0.39f;
                const float waistRadius = 0.48f;
                radius = h < waistHeight
                    ? Mathf.SmoothStep(FootRadius, waistRadius, h / waistHeight)
                    : Mathf.Lerp(waistRadius, shape.TopRadius, Mathf.Pow((h - waistHeight) / (1f - waistHeight), 1.65f));
            }
            else
            {
                radius = Mathf.Lerp(FootRadius, shape.TopRadius, Mathf.Pow(h, 1.42f));
            }
            return radius * Mathf.Lerp(0.5f, 1f, grow) * (1f + 0.06f * Mathf.Sin(age * 9f + h01 * 5f + seed));
        }

        private float SwayAt(float h01) =>
            shape.Sway * h01 * (Mathf.Sin(age * 1.7f + h01 * 1.9f + seed) + 0.4f * Mathf.Sin(age * 4.3f + seed * 0.7f));

        private void BuildFunnel(float grow, float alpha)
        {
            float height = Height(grow);
            Color backColor = palette.Deep, frontColor = palette.Mid;

            // Soft core behind the front bands, fading out at the top.
            const int rows = 12;
            for (int row = 0; row <= rows; row++)
            {
                float h01 = row / (float)rows;
                float r = RadiusAt(h01, grow) * 0.92f;
                float cx = SwayAt(h01), y = h01 * height;
                float a = alpha * 0.51f * shape.Body * Mathf.Clamp01((1f - h01) / 0.23f) * Mathf.Clamp01(h01 / 0.12f);
                back.Add(new Vector3(cx - r, y), WithAlpha(palette.Deep, 0f));
                back.Add(new Vector3(cx - r * 0.6f, y), WithAlpha(palette.Deep, a));
                back.Add(new Vector3(cx, y), WithAlpha(palette.Mid, a * 0.8f));
                back.Add(new Vector3(cx + r * 0.6f, y), WithAlpha(palette.Deep, a));
                back.Add(new Vector3(cx + r, y), WithAlpha(palette.Deep, 0f));
                if (row == 0) continue;
                int b = back.Count - 10;
                for (int column = 0; column < 4; column++)
                    back.Quad(b + column, b + column + 1, b + column + 6, b + column + 5);
            }

            // Turning bands: each a 250 degree arc, so its open part shows the spin. Back halves are dim and thin.
            for (int band = 0; band < shape.Bands; band++)
            {
                float band01 = band / (float)Mathf.Max(1, shape.Bands - 1);
                float h01 = 0.06f + 0.94f * band01;
                float start = -shape.Spin * age + band * 2.39996f + seed + 0.19f * Mathf.Sin(age * 3f + band);
                float width = Mathf.Lerp(0.032f, 0.08f, band01) * shape.Stroke;
                float topFade = 1f - 0.24f * Mathf.Clamp01((h01 - 0.85f) / 0.15f);
                EmitArc(h01, height, grow, start, start + 4.36f * Mathf.Lerp(0.25f, 1f, visibility), width, alpha * topFade, backColor, frontColor, 1f);
            }

            // Wind streaks rising round the funnel.
            for (int streak = 0; streak < 3; streak++)
            {
                const int points = 30;
                for (int pass = 0; pass < 2; pass++)
                {
                    bool frontPass = pass == 1;
                    ClearRun();
                    for (int i = 0; i <= points; i++)
                    {
                        float s = i / (float)points;
                        float h01 = 0.04f + 0.94f * s;
                        float angle = seed + streak * 2.1f - shape.Spin * 1.3f * age + s * 9.4f;
                        float r = RadiusAt(h01, grow) * 1.06f;
                        bool isFront = Mathf.Sin(angle) <= 0.05f;
                        bool isBack = Mathf.Sin(angle) >= -0.05f;
                        if (frontPass ? !isFront : !isBack)
                        {
                            FlushRun(frontPass ? front : back);
                            continue;
                        }
                        var point = new Vector3(SwayAt(h01) + r * Mathf.Cos(angle), h01 * height + r * Squash * Mathf.Sin(angle));
                        float w = 0.016f * Mathf.Sin(Mathf.PI * s);
                        Color color = frontPass ? WithAlpha(palette.White, alpha * 0.6f) : WithAlpha(palette.Mid, alpha * 0.3f);
                        AddRunPoint(point, frontPass ? w : w * 0.6f, color);
                    }
                    FlushRun(frontPass ? front : back);
                }
            }

            if (!showDebris) return;

            // Debris rising round it and wrapping back to the ground.
            for (int bit = 0; bit < 7; bit++)
            {
                float rise = Mathf.Repeat(bit * 0.37f + age * 0.25f * (0.6f + bit * 0.07f) + seed * 0.01f, 1f);
                float angle = seed * (bit + 1) - shape.Spin * 0.9f * age + bit;
                float r = RadiusAt(rise, grow) * 1.25f + 0.08f;
                var center = new Vector3(SwayAt(rise) + r * Mathf.Cos(angle), rise * height + r * Squash * Mathf.Sin(angle));
                float a = alpha * Mathf.Sin(Mathf.PI * rise);
                float size = 0.04f + 0.012f * (bit % 3);
                MeshPieces target = Mathf.Sin(angle) <= 0f ? front : back;
                target.Diamond(center, size, age * 6f + bit, WithAlpha(bit % 2 == 0 ? palette.Deep : palette.Ink, a * 0.9f));
            }
        }

        // One band: its back part goes to the back layer, its front part (the lower half of the ellipse) to the front.
        private void EmitArc(float h01, float height, float grow, float from, float to, float width, float alpha,
            Color backColor, Color frontColor, float radiusScale)
        {
            const int points = 44;
            for (int pass = 0; pass < 2; pass++)
            {
                bool frontPass = pass == 1;
                ClearRun();
                for (int i = 0; i <= points; i++)
                {
                    float u = i / (float)points;
                    float angle = Mathf.Lerp(from, to, u);
                    float sine = Mathf.Sin(angle);
                    if (frontPass ? sine > 0.06f : sine < -0.06f)
                    {
                        FlushRun(frontPass ? front : back);
                        continue;
                    }
                    float level = h01 + (u - 0.5f) * 0.88f / shape.Bands;
                    float r = RadiusAt(level, grow) * radiusScale;
                    var point = new Vector3(SwayAt(level) + r * Mathf.Cos(angle), level * height + r * Squash * sine, r * sine);
                    float taper = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)), 0.6f);
                    float front01 = Mathf.Clamp01(-sine);
                    // The front brightens toward the viewer: mid colour at the sides, light in front.
                    Color color = frontPass
                        ? Color.Lerp(frontColor, palette.Light, front01 * front01 * 0.7f)
                        : backColor;
                    float glint = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - Mathf.Abs(u - 0.73f) * 7f));
                    if (frontPass) color = Color.Lerp(color, palette.White, glint * 0.77f);
                    float a = frontPass ? alpha * Mathf.Lerp(0.85f, 1f, front01) : alpha * 0.6f;
                    float w = width * taper * (frontPass ? Mathf.Lerp(0.8f, 1.25f, front01) : 0.55f);
                    AddRunPoint(point, w, WithAlpha(color, a));
                }
                // The front strokes get a dark crayon outline so they read on any floor.
                if (frontPass) FlushOutlined(front, palette.Ink, 0.02f, 0.85f);
                else FlushRun(back);
            }
        }

        private void BuildGround(float grow)
        {
            float alpha = visibility * Mathf.Lerp(0.4f, 1f, grow);
            // No circle marks the damage centre (2026-12-05 user): the column itself shows where it is.
            // Suction spirals drawn inward from the pull's reach to the foot, on every kind, so the player can see how
            // far each one pulls (2026-12-05 user). Only while it pulls: a hidden spinning one draws none.
            float pullAlpha = alpha;
            if (pullAlpha > 0.002f)
            {
                int arms = kind == CrayonWhirlwindKind.Zone ? 5 : 4;
                // The small ones stand on less ground of their own, so their spirals are a little stronger.
                float strength = kind == CrayonWhirlwindKind.Zone ? 0.4f : 0.6f;
                float stroke = kind == CrayonWhirlwindKind.Zone ? 0.032f : 0.042f;
                float inner = Mathf.Max(hitRadius, FootRadius);
                for (int arm = 0; arm < arms; arm++)
                {
                    float head = Mathf.Repeat(age * 0.45f + arm / (float)arms + seed * 0.013f, 1f);
                    ClearRun();
                    const int points = 16;
                    for (int i = 0; i <= points; i++)
                    {
                        float s = Mathf.Lerp(head - 0.28f, head, i / (float)points);
                        if (s < 0f) continue;
                        float r = Mathf.Lerp(pullRadius, inner, s);
                        float angle = arm * Mathf.PI * 2f / arms + s * 1.6f - age * shape.Spin * 0.2f + seed;
                        float a = strength * pullAlpha * Mathf.Sin(Mathf.PI * s) * (i / (float)points);
                        AddRunPoint(new Vector3(r * Mathf.Cos(angle), r * Mathf.Sin(angle)), stroke,
                            WithAlpha(palette.Deep, a));
                    }
                    FlushRun(groundPieces);
                }
            }

            // Dust swirling round the foot.
            float dust = GroundRadius * 0.78f;
            for (int arc = 0; arc < 3; arc++)
            {
                float from = arc * Mathf.PI * 2f / 3f - shape.Spin * 0.6f * age + seed;
                ClearRun();
                const int points = 14;
                for (int i = 0; i <= points; i++)
                {
                    float u = i / (float)points;
                    float angle = from + u * 1.25f;
                    float r = dust * Mathf.Lerp(0.6f, 1f, grow) * (1f + 0.08f * u);
                    AddRunPoint(new Vector3(r * Mathf.Cos(angle), r * 0.5f * Mathf.Sin(angle)),
                        0.046f * Mathf.Sin(Mathf.PI * u), WithAlpha(palette.Light, 0.88f * alpha));
                }
                FlushRun(groundPieces);
            }
        }

        private void ClearRun()
        {
            run.Clear();
            runWidths.Clear();
            runColors.Clear();
        }

        private void AddRunPoint(Vector3 point, float halfWidth, Color color)
        {
            run.Add(point);
            runWidths.Add(halfWidth);
            runColors.Add(color);
        }

        // An outline stroke first (wider, dark, `share` of each point's alpha), then the stroke itself on it.
        private void FlushOutlined(MeshPieces target, Color outline, float extra, float share)
        {
            if (run.Count >= 2)
            {
                widths.Clear();
                colors.Clear();
                for (int i = 0; i < run.Count; i++)
                {
                    widths.Add(runWidths[i] > 0.0005f ? runWidths[i] + extra : 0f);
                    colors.Add(WithAlpha(outline, runColors[i].a * share));
                }
                target.Ribbon(run, widths, colors, Feather);
            }
            FlushRun(target);
        }

        private void FlushRun(MeshPieces target)
        {
            if (run.Count >= 2) target.Ribbon(run, runWidths, runColors, Feather);
            ClearRun();
        }

        private static Color WithAlpha(Color color, float alpha) => new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));

        // Vertices, colours and triangles in drawing order.
        private sealed class MeshPieces
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();

            public int Count => vertices.Count;

            public void Clear()
            {
                vertices.Clear();
                colors.Clear();
                triangles.Clear();
            }

            public void Add(Vector3 vertex, Color color)
            {
                vertices.Add(vertex);
                colors.Add(color);
            }

            public void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }

            // A stroke along the points: solid between the half widths, feathered to clear outside them.
            public void Ribbon(List<Vector3> points, List<float> halfWidths, List<Color> pointColors, float feather)
            {
                int start = vertices.Count;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector3 previous = points[Mathf.Max(0, i - 1)], next = points[Mathf.Min(points.Count - 1, i + 1)];
                    Vector2 along = next - previous;
                    Vector3 normal = along.sqrMagnitude > 1e-8f ? new Vector3(-along.y, along.x).normalized : Vector3.up;
                    float w = Mathf.Max(0f, halfWidths[i]);
                    Color color = pointColors[i], clear = new Color(color.r, color.g, color.b, 0f);
                    Add(points[i] - normal * (w + feather), clear);
                    Add(points[i] - normal * w, color);
                    Add(points[i] + normal * w, color);
                    Add(points[i] + normal * (w + feather), clear);
                    if (i == 0) continue;
                    int b = start + (i - 1) * 4;
                    for (int lane = 0; lane < 3; lane++) Quad(b + lane, b + lane + 1, b + lane + 5, b + lane + 4);
                }
            }

            public void Diamond(Vector3 center, float size, float angle, Color color)
            {
                int start = vertices.Count;
                for (int i = 0; i < 4; i++)
                {
                    float corner = angle + i * Mathf.PI * 0.5f;
                    float reach = i % 2 == 0 ? size : size * 0.55f;
                    Add(center + new Vector3(Mathf.Cos(corner), Mathf.Sin(corner)) * reach, color);
                }
                Quad(start, start + 1, start + 2, start + 3);
            }

            public void AppendTo(MeshPieces other)
            {
                int offset = other.vertices.Count;
                other.vertices.AddRange(vertices);
                other.colors.AddRange(colors);
                foreach (int index in triangles) other.triangles.Add(index + offset);
            }

            public void Apply(Mesh mesh)
            {
                if (mesh == null) return;
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
            }
        }
    }
}
