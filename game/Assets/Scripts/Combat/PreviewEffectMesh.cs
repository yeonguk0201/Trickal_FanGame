using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Shared drawing for the 교주의 권능 effects ported from the browser preview
    // (output/power-preview/power-claude.html). Shapes are written in preview pixels — 394 of them span the
    // camera height — with +y pointing down like the preview canvas; a layer flips and scales them into world units.
    internal static class PreviewMath
    {
        public const float PreviewHeight = 394f;
        public static readonly Color White = Color.white;

        public static float PixelSize()
        {
            Camera camera = Camera.main;
            return camera != null && camera.orthographic ? camera.orthographicSize * 2f / PreviewHeight : .03f;
        }

        // Where a body's feet are drawn: the lowest point of its tight sprite mesh, not the padded sprite rect.
        public static Vector3 SpriteFeet(SpriteRenderer body)
        {
            Bounds bounds = body.bounds;
            Sprite sprite = body.sprite;
            if (sprite == null) return new Vector3(bounds.center.x, bounds.min.y, body.transform.position.z);
            float lowest = float.PositiveInfinity;
            foreach (Vector2 vertex in sprite.vertices) lowest = Mathf.Min(lowest, body.flipY ? -vertex.y : vertex.y);
            if (float.IsPositiveInfinity(lowest)) lowest = sprite.bounds.min.y;
            Vector3 feet = body.transform.TransformPoint(new Vector3(0f, lowest, 0f));
            return new Vector3(bounds.center.x, feet.y, body.transform.position.z);
        }

        public static float Clip(float value) => Mathf.Clamp01(value);
        public static float Mix(float a, float b, float t) => a + (b - a) * t;
        public static float Ease(float t) => 1f - Mathf.Pow(1f - Clip(t), 3f);
        public static float Fade(float value, float start, float end) => 1f - Clip((value - start) / (end - start));
        public static Color Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

        public static Color WithAlpha(Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            return color;
        }

        // The preview's lens-burst: a soft core and spikes that shoot out and thin away.
        public static void Starburst(PreviewLayer glow, Vector2 at, float age, int seed, int count, float length,
            float life, float flat, float thickness, Color glowColor, Color mid)
        {
            if (age < 0f || age > life) return;
            float u = age / life, grow = Ease(age / (life * .3f)), thin = 1f - Ease(u);
            var random = new PreviewRng(seed);
            glow.Radial(at, length * .55f, flat, WithAlpha(White, thin), WithAlpha(mid, .8f * thin), .22f,
                WithAlpha(glowColor, 0f));
            for (int i = 0; i < count; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f;
                float reach = length * (.35f + random.Next() * .65f) * grow * (1f + u * .3f);
                float spike = (1f + random.Next() * 2.2f) * thickness * thin + .3f;
                float start = reach * .35f * u;
                glow.Spike(at, angle, start, reach * 1.04f, spike * 2.6f, flat, WithAlpha(glowColor, .45f * thin));
                glow.Spike(at, angle, start, reach, spike, flat, WithAlpha(i % 3 != 0 ? mid : White, thin));
            }
        }

        // A tilted ellipse ring whose bright side sweeps around as it expands.
        public static void TiltRing(PreviewLayer glow, Vector2 at, float age, float life, float rx0, float rx1,
            float squash, float tilt, float width, float phase, Color glowColor, Color mid)
        {
            if (age < 0f || age > life) return;
            float u = age / life;
            float rx = Mix(rx0, rx1, Ease(u));
            float a = Fade(u, .3f, 1f) * Clip(age / .025f);
            const int segments = 48;
            float turn = phase + u * 1.4f;
            for (int k = 0; k < segments; k++)
            {
                float from = k * Mathf.PI * 2f / segments, to = from + Mathf.PI * 2f / segments;
                float bright = .15f + .85f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(from - turn)), 2f);
                float line = width * (1f - u * .6f) * (.35f + .9f * bright);
                glow.Arc(at, rx, rx * squash, tilt, from, to, line * 3f, WithAlpha(glowColor, a * bright * .5f));
                glow.Arc(at, rx, rx * squash, tilt, from, to, line, WithAlpha(bright > .6f ? White : mid, a * bright));
            }
        }
    }

    // Same hash generator as the preview, so a seed gives a stable layout from frame to frame.
    internal struct PreviewRng
    {
        private uint state;

        public PreviewRng(int seed) => state = unchecked((uint)seed * 2654435761u);

        public float Next()
        {
            unchecked
            {
                state += 0x6D2B79F5u;
                uint x = (state ^ (state >> 15)) * (1u | state);
                x = (x + ((x ^ (x >> 7)) * (61u | x))) ^ x;
                return (x ^ (x >> 14)) / 4294967296f;
            }
        }
    }

    // One mesh drawn at a fixed sorting order, rebuilt every frame. Points are preview pixels relative to the
    // owner's position.
    internal sealed class PreviewLayer
    {
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly float scale;
        private readonly List<Vector3> vertices = new(512);
        private readonly List<Color> colors = new(512);
        private readonly List<int> triangles = new(1024);

        public PreviewLayer(Component owner, string label, Material material, int order, float pixel)
        {
            scale = pixel;
            var child = new GameObject(label) { layer = owner.gameObject.layer };
            child.transform.SetParent(owner.transform, false);
            mesh = new Mesh { name = owner.name + " " + label };
            mesh.MarkDynamic();
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
        }

        public void Clear()
        {
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
        }

        public void Upload()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            renderer.enabled = vertices.Count > 0;
        }

        public void Release() => CombatEffectArtwork.Release(mesh);

        // Covers the whole view; the room camera never sees past a few thousand preview pixels.
        public void Screen(Color color)
        {
            if (color.a <= 0f) return;
            const float far = 4000f;
            Quad(new Vector2(-far, -far), new Vector2(far, -far), new Vector2(far, far), new Vector2(-far, far), color);
        }

        public int Order
        {
            set => renderer.sortingOrder = value;
        }

        public void Ellipse(Vector2 center, float rx, float ry, Color color, float tilt = 0f)
        {
            if (color.a <= 0f) return;
            int first = Add(center, color);
            const int segments = 32;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Add(center + Rotate(new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), tilt), color);
            }
            for (int i = 0; i < segments; i++) Triangle(first, first + 1 + i, first + 1 + (i + 1) % segments);
        }

        public void Circle(Vector2 center, float radius, Color color) => Ellipse(center, radius, radius, color);

        // A radial gradient: inner at the center, mid at midAt of the radius, outer at the edge.
        public void Radial(Vector2 center, float radius, float flat, Color inner, Color mid, float midAt, Color outer)
        {
            if (inner.a <= 0f && mid.a <= 0f) return;
            const int segments = 28;
            int first = Add(center, inner);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector2 direction = new(Mathf.Cos(a), Mathf.Sin(a) * flat);
                Add(center + direction * (radius * midAt), mid);
                Add(center + direction * radius, outer);
            }
            for (int i = 0; i < segments; i++)
            {
                int ring = first + 1 + i * 2, next = first + 1 + (i + 1) % segments * 2;
                Triangle(first, ring, next);
                Triangle(ring, ring + 1, next + 1);
                Triangle(ring, next + 1, next);
            }
        }

        // A quad whose colour changes across x: left edge, centre, right edge.
        public void HorizontalBand(float x, float halfWidth, float top, float bottom, Color edge, Color center)
        {
            if (center.a <= 0f) return;
            int a = Add(new Vector2(x - halfWidth, top), edge), b = Add(new Vector2(x, top), center);
            int c = Add(new Vector2(x + halfWidth, top), edge), d = Add(new Vector2(x - halfWidth, bottom), edge);
            int e = Add(new Vector2(x, bottom), center), f = Add(new Vector2(x + halfWidth, bottom), edge);
            QuadIndices(a, b, e, d);
            QuadIndices(b, c, f, e);
        }

        // A full ellipse outline. Soft rings fade to clear on both edges.
        public void Ring(Vector2 center, float rx, float ry, float tilt, float width, Color color, int segments,
            bool soft = false)
        {
            if (color.a <= 0f) return;
            if (!soft)
            {
                for (int i = 0; i < segments; i++)
                    Arc(center, rx, ry, tilt, i * Mathf.PI * 2f / segments, (i + 1) * Mathf.PI * 2f / segments,
                        width, color);
                return;
            }

            Color clear = color;
            clear.a = 0f;
            int first = vertices.Count;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                Vector2 point = EllipsePoint(center, rx, ry, tilt, a), normal = EllipseNormal(rx, ry, tilt, a);
                Add(point - normal * (width * .5f), clear);
                Add(point, color);
                Add(point + normal * (width * .5f), clear);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = first + i * 3, b = first + (i + 1) % segments * 3;
                QuadIndices(a, a + 1, b + 1, b);
                QuadIndices(a + 1, a + 2, b + 2, b + 1);
            }
        }

        public void Arc(Vector2 center, float rx, float ry, float tilt, float from, float to, float width, Color color)
        {
            if (color.a <= 0f || width <= 0f) return;
            Vector2 a = EllipsePoint(center, rx, ry, tilt, from), b = EllipsePoint(center, rx, ry, tilt, to);
            Vector2 na = EllipseNormal(rx, ry, tilt, from) * (width * .5f);
            Vector2 nb = EllipseNormal(rx, ry, tilt, to) * (width * .5f);
            Quad(a - na, a + na, b + nb, b - nb, color);
        }

        // A lens-shaped spike from start to length along angle, widest a little past its base.
        public void Spike(Vector2 center, float angle, float start, float length, float width, float flat, Color color)
        {
            if (color.a <= 0f || Mathf.Approximately(length, start)) return;
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle), mid = start + (length - start) * .28f;
            Vector2 Flat(float x, float y) => center + new Vector2(x, y * flat);
            Quad(Flat(c * start, s * start), Flat(c * mid - s * width, s * mid + c * width),
                Flat(c * length, s * length), Flat(c * mid + s * width, s * mid - c * width), color);
        }

        public void FourStar(Vector2 center, float radius, float turn, Color color)
        {
            if (color.a <= 0f || radius <= 0f) return;
            int first = Add(center, color);
            for (int i = 0; i < 8; i++)
            {
                float a = turn + i * Mathf.PI / 4f, r = i % 2 == 1 ? radius * .28f : radius;
                Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, color);
            }
            for (int i = 0; i < 8; i++) Triangle(first, first + 1 + i, first + 1 + (i + 1) % 8);
        }

        public void Polygon(Vector2 center, float turn, Color color, params Vector2[] points)
        {
            if (color.a <= 0f) return;
            float c = Mathf.Cos(turn), s = Mathf.Sin(turn);
            int first = vertices.Count;
            foreach (Vector2 point in points)
                Add(center + new Vector2(point.x * c - point.y * s, point.x * s + point.y * c), color);
            for (int i = 1; i < points.Length - 1; i++) Triangle(first, first + i, first + i + 1);
        }

        // A closed outline given as a left edge followed by the right edge reversed (convex pieces only).
        public void Strip(IReadOnlyList<Vector2> left, IReadOnlyList<Vector2> right, Color color)
        {
            if (color.a <= 0f || left.Count < 2) return;
            int first = vertices.Count;
            for (int i = 0; i < left.Count; i++)
            {
                Add(left[i], color);
                Add(right[i], color);
            }
            for (int i = 0; i < left.Count - 1; i++)
            {
                int a = first + i * 2;
                QuadIndices(a, a + 1, a + 3, a + 2);
            }
        }

        public void Polyline(IReadOnlyList<Vector2> points, float width, Color color, int count = -1)
        {
            if (color.a <= 0f || width <= 0f) return;
            int last = (count < 0 ? points.Count : Mathf.Min(count, points.Count)) - 1;
            for (int i = 0; i < last; i++)
            {
                Vector2 direction = points[i + 1] - points[i];
                if (direction.sqrMagnitude < .0001f) continue;
                Vector2 edge = new Vector2(-direction.y, direction.x).normalized * (width * .5f);
                // Overlap the joints a little so a zigzag reads as one line.
                Vector2 along = direction.normalized * (width * .25f);
                Quad(points[i] - edge - along, points[i] + edge - along, points[i + 1] + edge + along,
                    points[i + 1] - edge + along, color);
            }
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            if (color.a <= 0f) return;
            int first = Add(a, color);
            Add(b, color);
            Add(c, color);
            Triangle(first, first + 1, first + 2);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int first = Add(a, color);
            Add(b, color);
            Add(c, color);
            Add(d, color);
            QuadIndices(first, first + 1, first + 2, first + 3);
        }

        private static Vector2 EllipsePoint(Vector2 center, float rx, float ry, float tilt, float angle) =>
            center + Rotate(new Vector2(Mathf.Cos(angle) * rx, Mathf.Sin(angle) * ry), tilt);

        private static Vector2 EllipseNormal(float rx, float ry, float tilt, float angle)
        {
            Vector2 normal = new Vector2(Mathf.Cos(angle) / Mathf.Max(.001f, rx),
                Mathf.Sin(angle) / Mathf.Max(.001f, ry)).normalized;
            return Rotate(normal, tilt);
        }

        public static Vector2 Rotate(Vector2 point, float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return new Vector2(point.x * c - point.y * s, point.x * s + point.y * c);
        }

        private void QuadIndices(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        private void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private int Add(Vector2 preview, Color color)
        {
            vertices.Add(new Vector3(preview.x * scale, -preview.y * scale, 0f));
            colors.Add(color);
            return vertices.Count - 1;
        }
    }
}
