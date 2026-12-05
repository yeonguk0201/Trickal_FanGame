using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Boss-Pattern-3 (37번 §5.1): the shockwave the crayon hero's plunge sends out. One ring, broken by a few random
    // gaps, that grows and turns. Each piece between two gaps is a crescent: a smooth bright blade at the front
    // (outer) edge, jagged teeth behind it, thickest in the middle and narrowing to a point at each gap. Gaps widen a
    // little as the ring grows. The same geometry decides the hit (CrayonHeroBossPatternRuntime) and the drawing.
    public static class CrayonShockwaveGeometry
    {
        // The hit covers this share of the drawn body behind the front edge; the teeth's tips do not hit.
        public const float HitShare = 0.75f;

        // World width of a gap at this radius: `width` where the ring starts, `growth` more per unit of radius.
        public static float GapWidthAt(float radius, float width, float growth, float startRadius) =>
            width + growth * Mathf.Max(0f, radius - startRadius);

        // Half of a gap's angle at this radius. Near the centre a gap would cover too much of the ring, so it is
        // capped at 45% of the share each gap has.
        public static float GapHalfAngle(float radius, float gapWidth, int gapCount)
        {
            float cap = Mathf.PI / Mathf.Max(1, gapCount) * 0.45f;
            float half = gapWidth * 0.5f;
            if (radius <= half) return cap;
            return Mathf.Min(cap, Mathf.Asin(Mathf.Clamp01(half / radius)));
        }

        // 0 at a piece's tips, 1 in its middle: a crescent with pointed ends.
        public static float BodyProfile(float u) =>
            Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Clamp01(u))), 0.45f);

        // Body thickness behind the front edge at this angle (in the ring's own turning frame); 0 inside a gap.
        public static float ThicknessAt(float angle, float radius, IReadOnlyList<float> gaps, float gapWidth,
            float maxThickness)
        {
            if (gaps == null || gaps.Count == 0) return maxThickness;
            float half = GapHalfAngle(radius, gapWidth, gaps.Count);
            float sinceGap = float.PositiveInfinity, untilGap = float.PositiveInfinity;
            foreach (float gap in gaps)
            {
                sinceGap = Mathf.Min(sinceGap, Mathf.Repeat(angle - gap, Mathf.PI * 2f));
                untilGap = Mathf.Min(untilGap, Mathf.Repeat(gap - angle, Mathf.PI * 2f));
            }
            if (sinceGap <= half || untilGap <= half) return 0f;
            float length = sinceGap + untilGap - 2f * half;
            return maxThickness * BodyProfile((sinceGap - half) / Mathf.Max(1e-5f, length));
        }

        public static bool IsInGap(float angle, float radius, IReadOnlyList<float> gaps, float gapWidth) =>
            gaps != null && gaps.Count > 0 && ThicknessAt(angle, radius, gaps, gapWidth, 1f) <= 0f;

        // The solid pieces between the gaps, as (from, to) angles in increasing order.
        public static void Pieces(IReadOnlyList<float> gaps, float half, List<Vector2> pieces)
        {
            pieces.Clear();
            if (gaps == null || gaps.Count == 0)
            {
                pieces.Add(new Vector2(0f, Mathf.PI * 2f));
                return;
            }
            var sorted = new List<float>(gaps.Count);
            foreach (float gap in gaps) sorted.Add(Mathf.Repeat(gap, Mathf.PI * 2f));
            sorted.Sort();
            for (int i = 0; i < sorted.Count; i++)
            {
                float from = sorted[i] + half;
                float to = (i + 1 < sorted.Count ? sorted[i + 1] : sorted[0] + Mathf.PI * 2f) - half;
                if (to > from) pieces.Add(new Vector2(from, to));
            }
        }
    }

    public sealed class CrayonShockwaveRingEffect : MonoBehaviour
    {
        private const float ColumnWorldLength = 0.065f;
        private const float FadeOutSeconds = 0.25f;
        private const float FullCircle = Mathf.PI * 2f;
        private const float WakeDepth = 1.70f;
        private const float WakeTipLength = 0.83f;
        private const float TrailSpacing = 0.42f;
        private const float EmberSpacing = 0.18f;
        private const float LaneStep = 0.618033989f;

        private static Material sharedMaterial;
        private static Material bladeMaterial;
        private static Material lightMaterial;

        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> lightCoordinates = new();
        private readonly List<Color> colors = new();
        private readonly List<int> glowTriangles = new();
        private readonly List<int> bodyTriangles = new();
        private readonly List<Vector2> pieces = new();
        private float[] gaps;
        private float gapWidth;
        private float maxThickness;
        private float speed;
        private float angularVelocity;
        private float launchRadius;
        private float elapsed;
        private float seedPhase;
        private bool initialized;
        private float radius;
        private float alpha = 1f;
        private float alphaAtFinish = 1f;
        private float fadingAt = float.NaN;
        private Mesh mesh;
        private CrayonEffectPalette palette;

        public float CurrentRadius => radius;
        public float CurrentGapWidth => gapWidth;

        // Gap angles are defined in the ring frame at launch. Speed and angular velocity also drive the wake.
        public static CrayonShockwaveRingEffect Show(Vector2 center, float bodyThickness, float[] gapAngles,
            float speed, float angularVelocity, bool golden, Renderer sortingSource, int orderOffset)
        {
            if (!Application.isPlaying) return null;
            var owner = new GameObject("VFX crayon plunge shockwave");
            owner.transform.position = center;
            var effect = owner.AddComponent<CrayonShockwaveRingEffect>();
            effect.gaps = gapAngles ?? new float[0];
            effect.maxThickness = bodyThickness;
            effect.speed = speed;
            effect.angularVelocity = angularVelocity;
            effect.palette = CrayonEffectPalette.For(golden);
            var random = new System.Random(Random.Range(int.MinValue, int.MaxValue));
            effect.seedPhase = (float)random.NextDouble() * FullCircle;
            effect.mesh = new Mesh
            {
                name = "crayon shockwave ring",
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            effect.mesh.MarkDynamic();
            effect.mesh.subMeshCount = 2;
            owner.AddComponent<MeshFilter>().sharedMesh = effect.mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = RingMaterials();
            if (sortingSource != null) renderer.sortingLayerID = sortingSource.sortingLayerID;
            renderer.sortingOrder = (sortingSource != null ? sortingSource.sortingOrder : 0) + orderOffset;
            return effect;
        }

        public static Material SharedMaterial()
        {
            if (sharedMaterial == null)
                sharedMaterial = new Material(Shader.Find("Sprites/Default")) { name = "crayon procedural effect" };
            return sharedMaterial;
        }

        private static Material[] RingMaterials()
        {
            if (bladeMaterial == null || lightMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("CombatEffects/CrayonShockwaveLight");
                if (shader == null || !shader.isSupported) return new[] { SharedMaterial(), SharedMaterial() };
                bladeMaterial = new Material(shader) { name = "crayon shockwave blade" };
                bladeMaterial.SetFloat("_DestinationBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                lightMaterial = new Material(shader) { name = "crayon shockwave light" };
            }
            return new[] { bladeMaterial, lightMaterial };
        }

        public void SetState(float worldRadius, float rotation, float gapWorldWidth, float opacity, float age)
        {
            radius = Mathf.Max(0f, worldRadius);
            if (!initialized)
            {
                launchRadius = radius;
                initialized = true;
            }
            gapWidth = gapWorldWidth;
            alpha = Mathf.Clamp01(opacity);
            elapsed = Mathf.Max(0f, age);
            transform.localRotation = Quaternion.Euler(0f, 0f, rotation * Mathf.Rad2Deg);
            Rebuild();
        }

        // The ring reached its end: fade the last drawing out and remove it.
        public void Finish()
        {
            if (!float.IsNaN(fadingAt)) return;
            fadingAt = Time.time;
            alphaAtFinish = alpha;
        }

        private void Update()
        {
            if (float.IsNaN(fadingAt)) return;
            float fade = (Time.time - fadingAt) / FadeOutSeconds;
            if (fade >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            alpha = alphaAtFinish * (1f - fade);
            Rebuild();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        private void Rebuild()
        {
            vertices.Clear();
            lightCoordinates.Clear();
            colors.Clear();
            glowTriangles.Clear();
            bodyTriangles.Clear();
            if (radius > 0.01f && alpha > 0.001f)
            {
                float half = CrayonShockwaveGeometry.GapHalfAngle(radius, gapWidth, gaps.Length);
                CrayonShockwaveGeometry.Pieces(gaps, half, pieces);
                // Convert a fixed world distance to history time for each phase's speed.
                float wakeDuration = WakeDepth / Mathf.Max(0.1f, speed);
                for (int i = 0; i < pieces.Count; i++)
                {
                    Vector2 piece = pieces[i];
                    bool whole = gaps.Length == 0;
                    AddWake(piece.x, piece.y, whole, wakeDuration);
                    AddBlade(piece.x, piece.y, whole);
                    AddLightTrails(piece.x, piece.y, i, wakeDuration);
                    AddEmbers(piece.x, piece.y, i);
                }
            }
            mesh.Clear();
            mesh.subMeshCount = 2;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, lightCoordinates);
            mesh.SetTriangles(bodyTriangles, 0);
            mesh.SetTriangles(glowTriangles, 1);
            mesh.RecalculateBounds();
        }

        private void AddBlade(float from, float to, bool whole)
        {
            int columns = Mathf.Clamp(Mathf.CeilToInt((to - from) * radius / ColumnWorldLength) + 2, 4, 2000);
            const int stride = 8;
            for (int i = 0; i <= columns; i++)
            {
                float u = i / (float)columns;
                float angle = Mathf.Lerp(from, to, u);
                float profile = whole ? 1f : CrayonShockwaveGeometry.BodyProfile(u);
                float thickness = Mathf.Min(radius, maxThickness * profile);
                float tip = alpha * Mathf.SmoothStep(0f, 1f, profile * 2.7f);
                Vector3 direction = Heading(angle);

                AddBladeVertex(direction, 0f, palette.White, 0.68f * tip);
                AddBladeVertex(direction, thickness * 0.11f, palette.Light, 0.52f * tip);
                AddBladeVertex(direction, thickness * 0.35f, palette.Glow, 0.22f * tip);
                AddBladeVertex(direction, thickness * 0.67f, palette.Glow, 0f);
                AddBladeVertex(direction, 0f, palette.White, tip);
                AddBladeVertex(direction, thickness * 0.15f, palette.Light, tip);
                AddBladeVertex(direction, thickness * 0.42f, palette.Mid, 0.78f * tip);
                AddBladeVertex(direction, thickness, palette.Deep, 0f);
                if (i == 0) continue;
                int b = vertices.Count - stride * 2;
                for (int row = 0; row < 3; row++) Strip(glowTriangles, b + row, b + row + 1, stride);
                for (int row = 4; row < 7; row++) Strip(bodyTriangles, b + row, b + row + 1, stride);
            }
        }

        private void AddBladeVertex(Vector3 direction, float inset, Color color, float opacity) =>
            Add(direction, radius - inset, color, opacity, inset);

        private void AddWake(float from, float to, bool whole, float wakeDuration)
        {
            float timeSpan = Mathf.Min(elapsed, wakeDuration);
            if (timeSpan <= 0.001f) return;
            const int rows = 12;
            float arcAngle = to - from;
            float arcLength = arcAngle * radius;
            int columns = Mathf.Clamp(Mathf.CeilToInt(arcLength / 0.11f), 5, 520);
            int start = vertices.Count;
            int stride = columns + 1;
            for (int row = 0; row <= rows; row++)
            {
                float progress = row / (float)rows;
                float delay = timeSpan * progress;
                float age = delay / wakeDuration;
                float turn = -angularVelocity * delay;
                if (!whole) turn = Mathf.Clamp(turn, -arcAngle * 0.24f, arcAngle * 0.24f);
                float feather = Mathf.Lerp(0.21f, 0.96f, age);
                float tailFade = 1f - Mathf.SmoothStep(0.76f, 1f, progress);
                Color tint = Color.Lerp(palette.Light, palette.Glow, Mathf.SmoothStep(0f, 1f, age));
                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns;
                    float angle = Mathf.Lerp(from, to, u) + turn * (whole ? 1f : Mathf.Sin(Mathf.PI * u));
                    float edge = Mathf.Max(0f, Mathf.Min(angle - from, to - angle) * radius);
                    float tip = whole ? 1f : Mathf.SmoothStep(0f, 1f, edge / feather);
                    // Fade the depth into the live radius at each end while the middle retains its history.
                    float depth = whole ? 1f : Mathf.SmoothStep(0f, 1f, edge / WakeTipLength);
                    float distance = Mathf.Max(launchRadius, radius - speed * delay * depth);
                    // Vary the brightness inside the tail while leaving the blade and its silhouette smooth.
                    float streak = 0.78f + 0.22f * Mathf.Sin(u * (12f + arcLength * 1.1f) + seedPhase);
                    float spread = Mathf.Lerp(1f, streak, Mathf.SmoothStep(0.12f, 0.50f, age));
                    Add(Heading(angle), distance, tint,
                        alpha * 0.64f * tip * tailFade * spread, edge: radius - distance, wakeAge: age);
                    if (row == 0 || column == 0) continue;
                    int previous = start + (row - 1) * stride + column - 1;
                    Strip(glowTriangles, previous, previous + 1, stride);
                }
            }
        }

        private void AddLightTrails(float from, float to, int piece, float wakeDuration)
        {
            if (radius < 0.9f || elapsed < 0.035f) return;
            float density = Mathf.Clamp((to - from) * radius / TrailSpacing, 4f, 64f);
            int strands = Mathf.CeilToInt(density);
            float laneOffset = seedPhase + piece * 0.237f;
            const int columns = 12;
            const int stride = 3;
            for (int strand = 0; strand < strands; strand++)
            {
                float salt = seedPhase + piece * 5.27f + strand * 3.19f;
                float life = Mathf.Repeat(elapsed * 2.7f + salt * 0.49f, 1f);
                // Adding a strand as the arc grows leaves the existing lanes in place.
                float lane = Mathf.Repeat(laneOffset + (strand + 0.5f) * LaneStep, 1f);
                float center = Mathf.Lerp(from, to, lane);
                float headDelay = 0.028f + life * 0.095f;
                float trailLifetime = Mathf.Lerp(0.40f, 0.72f, Mathf.Abs(Mathf.Sin(salt))) * wakeDuration;
                float tailDelay = Mathf.Min(Mathf.Min(elapsed, wakeDuration), headDelay + trailLifetime);
                if (tailDelay <= headDelay) continue;
                float strength = alpha * CrayonShockwaveGeometry.BodyProfile(lane) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Sin(life * Mathf.PI)) *
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(density - strand)) * 0.84f;
                for (int i = 0; i <= columns; i++)
                {
                    float u = i / (float)columns;
                    float delay = Mathf.Lerp(tailDelay, headDelay, u);
                    float distance = Mathf.Max(launchRadius, radius - speed * delay);
                    float angle = center - angularVelocity * delay;
                    float taper = Mathf.SmoothStep(0f, 1f, u) * (1f - Mathf.SmoothStep(0.86f, 1f, u));
                    float halfWidth = (0.033f + 0.024f * Mathf.Abs(Mathf.Cos(salt))) * taper / distance;
                    float margin = Mathf.Min(angle - from, to - angle);
                    float visible = Mathf.InverseLerp(halfWidth, halfWidth + 0.04f, margin);
                    Add(Heading(Mathf.Clamp(angle - halfWidth, from, to)), distance, palette.Glow, 0f);
                    Add(Heading(Mathf.Clamp(angle, from, to)), distance,
                        Color.Lerp(palette.Mid, palette.White, u * u), strength * taper * visible);
                    Add(Heading(Mathf.Clamp(angle + halfWidth, from, to)), distance, palette.Glow, 0f);
                    if (i == 0) continue;
                    int b = vertices.Count - stride * 2;
                    Strip(glowTriangles, b, b + 1, stride);
                    Strip(glowTriangles, b + 1, b + 2, stride);
                }
            }
        }

        private void AddEmbers(float from, float to, int piece)
        {
            if (elapsed < 0.035f || radius < 0.75f) return;
            float density = Mathf.Clamp((to - from) * radius / EmberSpacing, 8f, 112f);
            int count = Mathf.CeilToInt(density);
            float laneOffset = seedPhase * 0.43f + piece * 0.381f;
            for (int i = 0; i < count; i++)
            {
                float salt = seedPhase + piece * 11.24f + i * 1.61f;
                float period = Mathf.Lerp(0.17f, 0.29f, Mathf.Abs(Mathf.Sin(salt * 1.9f)));
                float life = Mathf.Repeat(elapsed / period + salt * 0.38f, 1f);
                float time = life * period;
                if (time >= elapsed) continue;

                float lane = Mathf.Repeat(laneOffset + (i + 0.5f) * LaneStep, 1f);
                float angle = Mathf.Lerp(from, to, lane) - angularVelocity * time * 0.57f;
                float setback = Mathf.Lerp(0.09f, 0.35f, Mathf.Abs(Mathf.Cos(salt))) +
                                life * Mathf.Lerp(0.46f, 1.15f, Mathf.Abs(Mathf.Sin(salt * 2.1f)));
                float distance = radius - setback;
                if (distance < 0.12f) continue;
                float size = Mathf.Lerp(0.062f, 0.163f, Mathf.Abs(Mathf.Cos(salt * 3.7f))) *
                             Mathf.Lerp(1f, 0.42f, life);
                float width = size * (i % 4 == 0 ? 0.53f : 0.36f) / distance;
                float edge = Mathf.Min(angle - from, to - angle);
                if (edge <= width) continue;

                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.13f, life)) *
                             (1f - Mathf.SmoothStep(0.24f, 1f, life));
                float brightness = fade * alpha * CrayonShockwaveGeometry.BodyProfile(lane) *
                                   Mathf.Clamp01(density - i);
                if (brightness < 0.01f) continue;
                AddEmber(angle, distance, size, width, brightness);
            }
        }

        private void AddEmber(float angle, float distance, float size, float width, float brightness)
        {
            int start = vertices.Count;
            Add(Heading(angle), distance - size, palette.Glow, 0f);
            Add(Heading(angle - width), distance, palette.Light, 0f);
            Add(Heading(angle + width), distance, palette.Light, 0f);
            Add(Heading(angle), Mathf.Min(radius, distance + size * 0.47f), palette.Glow, 0f);
            Add(Heading(angle), distance, palette.White, brightness);
            Triangle(glowTriangles, start, start + 1, start + 4);
            Triangle(glowTriangles, start + 1, start + 3, start + 4);
            Triangle(glowTriangles, start + 3, start + 2, start + 4);
            Triangle(glowTriangles, start + 2, start, start + 4);
        }

        private static Vector3 Heading(float angle) => new(Mathf.Cos(angle), Mathf.Sin(angle), 0f);

        private void Add(Vector3 direction, float distance, Color color, float opacity, float edge = 1f,
            float wakeAge = -1f)
        {
            vertices.Add(direction * Mathf.Max(0f, distance));
            lightCoordinates.Add(new Vector2(edge, wakeAge));
            color.a *= opacity;
            colors.Add(color);
        }

        // A quad between two rows of the previous column and the same rows of this one.
        private static void Strip(List<int> triangles, int a, int b, int stride)
        {
            int c = a + stride, d = b + stride;
            Triangle(triangles, a, c, b);
            Triangle(triangles, b, c, d);
        }

        private static void Triangle(List<int> triangles, int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
    }

    // Colours for the crayon hero's attack effects: blue for the hero, gold once golden. Smoke is the cel-shaded
    // dark of the puffs (navy for the hero, dark red once golden), SmokeLight its lit top.
    public readonly struct CrayonEffectPalette
    {
        public readonly Color White, Light, Mid, Deep, Ink, Glow, Smoke, SmokeLight;

        private CrayonEffectPalette(Color white, Color light, Color mid, Color deep, Color ink, Color glow, Color smoke,
            Color smokeLight)
        {
            White = white; Light = light; Mid = mid; Deep = deep; Ink = ink; Glow = glow;
            Smoke = smoke; SmokeLight = smokeLight;
        }

        public static CrayonEffectPalette For(bool golden) => golden
            ? new CrayonEffectPalette(new Color(1f, 0.99f, 0.92f), new Color(1f, 0.93f, 0.55f),
                new Color(1f, 0.74f, 0.18f), new Color(0.9f, 0.4f, 0.05f), new Color(0.26f, 0.1f, 0.02f),
                new Color(1f, 0.55f, 0.1f), new Color(0.48f, 0.1f, 0.1f), new Color(0.68f, 0.2f, 0.16f))
            : new CrayonEffectPalette(new Color(0.96f, 0.99f, 1f), new Color(0.7f, 0.92f, 1f),
                new Color(0.3f, 0.68f, 1f), new Color(0.12f, 0.32f, 0.88f), new Color(0.05f, 0.08f, 0.22f),
                new Color(0.25f, 0.55f, 1f), new Color(0.13f, 0.15f, 0.36f), new Color(0.26f, 0.32f, 0.6f));
    }
}
