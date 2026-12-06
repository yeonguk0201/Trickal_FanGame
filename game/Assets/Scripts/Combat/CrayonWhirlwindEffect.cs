using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Boss-Pattern-4 (37번 §4): the three whirlwinds of the crayon hero's leap whirlwind.
    public enum CrayonWhirlwindKind
    {
        // Flies slowly at the player from where the hero leapt; one hit, then it is gone.
        Launched,
        // Stays where it formed; its centre ticks damage and it pulls hardest.
        Zone,
        // Spirals out around the hero, blinking out and back; it cannot hit while it is out.
        Spinning,
    }

    // A whirlwind drawn procedurally with no texture (Sprites/Default, vertex colours, the blue and gold
    // CrayonEffectPalette of the plunge). Two layers sort separately: the ground (dust swirl; the zone's danger disc and
    // the suction spirals drawn inward to it) below the characters, and the funnel (stacked turning bands, a soft core,
    // rising wind streaks, debris) above them. Every part is a function of age and seed, so SetState can show any
    // moment, also in the Editor preview. The runtime moves it and sets its visibility; it only fades itself out.
    public sealed class CrayonWhirlwindEffect : MonoBehaviour
    {
        private const float Squash = 0.28f;
        private const float Feather = 0.018f;
        private const float BurstSeconds = 0.22f;
        private const float FadeSeconds = 0.35f;

        public readonly struct Shape
        {
            public readonly float Height, BottomRadius, TopRadius, Spin, Sway;
            public readonly int Bands;
            // Band stroke width and core opacity, times the base.
            public readonly float Stroke, Body;

            public Shape(float height, float bottomRadius, float topRadius, int bands, float spin, float sway,
                float stroke, float body)
            {
                Height = height; BottomRadius = bottomRadius; TopRadius = topRadius; Bands = bands; Spin = spin;
                Sway = sway; Stroke = stroke; Body = body;
            }
        }

        // Sizes in world units, against the hero drawn about 4 tall (prefab scale 3.6) and the player 1. The zone is
        // a giant column, taller than the hero and dense, so it reads as
        // a different thing from the small launched and spinning whirlwinds (2026-12-05 Play feedback: all three
        // looked alike, and the small ones were too faint and small).
        public static Shape ShapeOf(CrayonWhirlwindKind kind) => kind switch
        {
            CrayonWhirlwindKind.Zone => new Shape(5.6f, 0.5f, 2.2f, 16, 4.5f, 0.26f, 2.5f, 1.6f),
            CrayonWhirlwindKind.Spinning => new Shape(2f, 0.16f, 0.75f, 7, 8f, 0.08f, 1.5f, 1.3f),
            _ => new Shape(2.8f, 0.2f, 1f, 9, 7f, 0.12f, 1.6f, 1.3f),
        };

        private readonly MeshPieces back = new MeshPieces();
        private readonly MeshPieces front = new MeshPieces();
        private readonly MeshPieces groundPieces = new MeshPieces();
        private readonly List<Vector3> run = new List<Vector3>();
        private readonly List<float> runWidths = new List<float>();
        private readonly List<Color> runColors = new List<Color>();
        private Mesh bodyMesh, groundMesh;
        private CrayonEffectPalette palette;
        private CrayonWhirlwindKind kind;
        private Shape shape;
        private float hitRadius, pullRadius, growSeconds, seed;
        private float age, visibility = 1f;
        private float fadingAt = float.NaN;
        private bool burst;
        private float alphaAtFinish = 1f;

        // The funnel turns see-through while the player stands behind it (2026-12-06 user), so they stay visible.
        // The ground layer keeps its full strength: it shows where the whirlwind is and how far it pulls.
        private const float BehindBodyAlpha = 0.33f;
        private const float BehindFadeSpeed = 6f;
        private const float PlayerHalfWidth = 0.4f;
        private float bodyFade = 1f;

        // The player's feet, set by the boss runtime each frame; null when there is no player to look for.
        public Vector2? ViewerFeet { get; set; }

        public CrayonWhirlwindKind Kind => kind;
        public float Age => age;
        public float Visibility => visibility;
        public bool IsFinishing => !float.IsNaN(fadingAt);

        // Play only; the runtime registers it with the boss so a defeat or room change removes it.
        public static CrayonWhirlwindEffect Show(Vector2 ground, CrayonWhirlwindKind kind, bool golden, float hitRadius,
            float pullRadius, float growSeconds, Renderer sortingSource, int groundOrderOffset, int bodyOrderOffset)
        {
            if (!Application.isPlaying) return null;
            return Create(ground, kind, golden, hitRadius, pullRadius, growSeconds, sortingSource, groundOrderOffset,
                bodyOrderOffset, Random.Range(0f, 100f));
        }

        // Also used by the Editor preview (CrayonWhirlwindPreview), with a fixed seed.
        public static CrayonWhirlwindEffect Create(Vector2 ground, CrayonWhirlwindKind kind, bool golden,
            float hitRadius, float pullRadius, float growSeconds, Renderer sortingSource, int groundOrderOffset,
            int bodyOrderOffset, float seed)
        {
            var owner = new GameObject("VFX crayon whirlwind " + kind);
            owner.transform.position = ground;
            var effect = owner.AddComponent<CrayonWhirlwindEffect>();
            effect.kind = kind;
            effect.shape = ShapeOf(kind);
            effect.palette = CrayonEffectPalette.For(golden);
            effect.hitRadius = hitRadius;
            effect.pullRadius = pullRadius;
            effect.growSeconds = Mathf.Max(0.01f, growSeconds);
            effect.seed = seed;
            effect.bodyMesh = AddLayer(owner.transform, "whirlwind body", sortingSource, bodyOrderOffset);
            effect.groundMesh = AddLayer(owner.transform, "whirlwind ground", sortingSource, groundOrderOffset);
            effect.Rebuild();
            return effect;
        }

        private static Mesh AddLayer(Transform parent, string name, Renderer sortingSource, int orderOffset)
        {
            var layer = new GameObject(name);
            layer.transform.SetParent(parent, false);
            var mesh = new Mesh { name = "crayon " + name };
            mesh.MarkDynamic();
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = layer.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CrayonShockwaveRingEffect.SharedMaterial();
            if (sortingSource != null) renderer.sortingLayerID = sortingSource.sortingLayerID;
            renderer.sortingOrder = (sortingSource != null ? sortingSource.sortingOrder : 0) + orderOffset;
            return mesh;
        }

        // `shown` is 0..1: the spinning whirlwind blinks with it, the zone fades with it after a stun.
        public void SetState(Vector2 ground, float ageSeconds, float shown)
        {
            transform.position = new Vector3(ground.x, ground.y, transform.position.z);
            if (IsFinishing) return;
            age = Mathf.Max(0f, ageSeconds);
            visibility = Mathf.Clamp01(shown);
            Rebuild();
        }

        // Fades out where it is and removes itself; a burst (the launched one hitting) swells as it goes.
        public void Finish(bool withBurst)
        {
            if (IsFinishing) return;
            fadingAt = age;
            burst = withBurst;
            alphaAtFinish = visibility;
            if (alphaAtFinish <= 0.001f) Release();
        }

        private void Update()
        {
            if (!IsFinishing) return;
            age += Time.deltaTime;
            float fade = (age - fadingAt) / (burst ? BurstSeconds : FadeSeconds);
            if (fade >= 1f)
            {
                Release();
                return;
            }
            visibility = alphaAtFinish * (1f - fade);
            Rebuild();
        }

        private void Release()
        {
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        private void OnDestroy()
        {
            CombatEffectArtwork.Release(bodyMesh);
            CombatEffectArtwork.Release(groundMesh);
        }

        // 0..1 as it forms. The zone forms over its warning, so its disc shows before it can hurt.
        private float Growth => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / growSeconds));

        private float BurstScale => burst && IsFinishing ? 1f + 0.35f * Mathf.Clamp01((age - fadingAt) / BurstSeconds) : 1f;

        public void Rebuild()
        {
            back.Clear();
            front.Clear();
            groundPieces.Clear();
            float grow = Growth;
            float alpha = visibility * Mathf.Lerp(0.25f, 1f, grow);
            float bodyTarget = IsPlayerBehind(grow) ? BehindBodyAlpha : 1f;
            bodyFade = Application.isPlaying
                ? Mathf.MoveTowards(bodyFade, bodyTarget, BehindFadeSpeed * Time.deltaTime)
                : bodyTarget;
            BuildGround(grow);
            if (alpha * bodyFade > 0.002f) BuildFunnel(grow, alpha * bodyFade);
            front.AppendTo(back);
            back.Apply(bodyMesh);
            groundPieces.Apply(groundMesh);
        }

        // Feet above the funnel's foot and inside its outline at that height: the funnel is drawn over the player.
        private bool IsPlayerBehind(float grow)
        {
            if (!ViewerFeet.HasValue) return false;
            Vector2 feet = ViewerFeet.Value;
            float height = Height(grow);
            float rise = feet.y - transform.position.y;
            if (rise <= 0f || height <= 0.001f || rise >= height) return false;
            float h01 = rise / height;
            float reach = RadiusAt(h01, grow) + PlayerHalfWidth;
            return Mathf.Abs(feet.x - (transform.position.x + SwayAt(h01))) <= reach;
        }

        private float Height(float grow) => shape.Height * Mathf.Lerp(0.35f, 1f, grow) * BurstScale *
                                            (kind == CrayonWhirlwindKind.Spinning ? Mathf.Lerp(0.7f, 1f, visibility) : 1f);

        private float RadiusAt(float h01, float grow) =>
            Mathf.Lerp(shape.BottomRadius, shape.TopRadius, Mathf.Pow(Mathf.Clamp01(h01), 0.85f)) *
            Mathf.Lerp(0.5f, 1f, grow) * BurstScale * (1f + 0.06f * Mathf.Sin(age * 9f + h01 * 5f + seed));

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
                float a = Mathf.Min(0.85f, alpha * 0.45f * shape.Body) * (1f - Mathf.SmoothStep(0.8f, 1f, h01)) * Mathf.SmoothStep(0f, 0.12f, h01 + 0.02f);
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
                float start = -shape.Spin * age + band * 1.3f + seed;
                float width = Mathf.Lerp(0.032f, 0.08f, band01) * shape.Stroke;
                float topFade = 1f - 0.45f * Mathf.SmoothStep(0.85f, 1f, h01);
                EmitArc(h01, height, grow, start, start + 4.36f, width, alpha * topFade, backColor, frontColor, 1f);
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
            const int points = 26;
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
                    float r = RadiusAt(h01, grow) * radiusScale;
                    var point = new Vector3(SwayAt(h01) + r * Mathf.Cos(angle), h01 * height + r * Squash * sine);
                    float taper = Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.6f);
                    float front01 = Mathf.Clamp01(-sine);
                    // The front brightens toward the viewer: mid colour at the sides, light in front.
                    Color color = frontPass
                        ? Color.Lerp(frontColor, palette.Light, front01 * front01 * 0.7f)
                        : backColor;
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
            // The spinning whirlwind keeps a faint mark while it is out, so it can be followed.
            float shown = kind == CrayonWhirlwindKind.Spinning ? Mathf.Max(visibility, 0.25f) : visibility;
            float alpha = shown * Mathf.Lerp(0.4f, 1f, grow);
            if (alpha <= 0.002f) return;

            // No circle marks the damage centre (2026-12-05 user): the column itself shows where it is.
            // Suction spirals drawn inward from the pull's reach to the foot, on every kind, so the player can see how
            // far each one pulls (2026-12-05 user). Only while it pulls: a hidden spinning one draws none.
            float pullAlpha = visibility * Mathf.Lerp(0.4f, 1f, grow);
            if (pullAlpha > 0.002f)
            {
                int arms = kind == CrayonWhirlwindKind.Zone ? 5 : 4;
                // The small ones stand on less ground of their own, so their spirals are a little stronger.
                float strength = kind == CrayonWhirlwindKind.Zone ? 0.4f : 0.6f;
                float stroke = kind == CrayonWhirlwindKind.Zone ? 0.032f : 0.042f;
                float inner = Mathf.Max(hitRadius, shape.BottomRadius);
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
            float dust = shape.BottomRadius * 3.2f + 0.25f;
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
                        0.045f * Mathf.Sin(Mathf.PI * u), WithAlpha(palette.Deep, 0.5f * alpha));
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
                var widths = new List<float>(runWidths.Count);
                var colors = new List<Color>(runColors.Count);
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

            public void Disc(Vector3 center, float radius, Color inner, Color outer, int segments)
            {
                int start = vertices.Count;
                Add(center, inner);
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    Add(center + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, outer);
                    if (i == 0) continue;
                    triangles.Add(start); triangles.Add(start + i); triangles.Add(start + i + 1);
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
