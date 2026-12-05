using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Combat
{
    // Sample the meshes by time so dragging the preview clock backwards also rewinds every streak and puff.
    public sealed class CrayonPlungeInk : IDisposable
    {
        public const float DescentLead = 0.18f;
        private readonly MeshLayer behind;
        private readonly MeshLayer inFront;

        private static readonly float[] TrailLanes = { -0.43f, 0.46f, -0.24f, 0.27f, -0.67f, 0.63f, 0.09f };
        private static readonly float[] BurstAngles = { 8f, 29f, 54f, 77f, 107f, 122f, 146f, 169f };
        private static readonly float[] BurstLengths = { 1.94f, 1.64f, 1.24f, 1.69f, 1.37f, 1.12f, 1.76f, 2.03f };
        private static readonly float[] PuffOffsets = { 0.18f, 0.24f, 0.48f, 0.51f, 0.77f, 0.85f, 1.05f, 1.12f };
        private static readonly Color Ink = new(0.10f, 0.13f, 0.25f);
        private static readonly Color Paper = new(1f, 0.99f, 0.92f);
        private readonly Vector2[] ribbon = new Vector2[10];
        private readonly Vector2[] bolt = new Vector2[6];
        private readonly Vector2[] fork = new Vector2[3];

        public CrayonPlungeInk(Transform owner, Renderer sortingSource)
        {
            behind = new MeshLayer(owner, "Plunge ink behind boss", sortingSource, -2);
            inFront = new MeshLayer(owner, "Plunge ink in front of boss", sortingSource, 2);
        }

        public static float DescentHeight(float age, float arrivalLead)
        {
            float fall = Mathf.InverseLerp(-arrivalLead, 0f, age);
            return 1.25f * (1f - fall * fall);
        }

        public void Evaluate(Vector2 target, float age, float height, bool golden, bool showBlade, bool showContact,
            bool showLateFragments)
        {
            behind.Begin();
            inFront.Begin();
            Color mid = golden ? new Color(0.98f, 0.43f, 0.075f) : new Color(0.16f, 0.39f, 0.94f);
            Color edge = golden ? new Color(1f, 0.76f, 0.25f) : new Color(0.34f, 0.89f, 1f);
            Color accent = golden ? new Color(1f, 0.29f, 0.30f) : new Color(0.64f, 0.34f, 0.99f);
            if (showBlade && age >= -DescentLead && age < 0.145f)
                DrawBlade(target + Vector2.up * height, age, mid, edge, accent);
            if (showContact && age >= 0f && age < 0.78f)
                DrawImpact(target, age, mid, edge, accent);
            if (showLateFragments && age > 0.095f && age < 0.78f)
                DrawFragments(target, age - 0.095f, mid, edge, accent);
            behind.End();
            inFront.End();
        }

        private void DrawBlade(Vector2 tip, float age, Color mid, Color edge, Color accent)
        {
            float fall = Mathf.InverseLerp(-DescentLead, 0f, age);
            float contact = Mathf.InverseLerp(0f, 0.145f, age);
            float tail = Mathf.Lerp(1.15f, 3.95f, fall);
            float width = Mathf.Lerp(0.18f, 0.76f, fall);
            DrawBladeRibbons(tip, age, fall, tail, mid, edge, accent);
            if (age < 0.064f)
            {
                float collapse = Mathf.InverseLerp(0.025f, 0.064f, age);
                Vector2 shoulder = tip + new Vector2(0.17f, 0.79f + 0.72f * collapse);
                Vector2 end = tip + new Vector2(0.48f, tail * (1f - 0.58f * collapse));
                float body = width * (1f - 0.64f * collapse);
                behind.Flare(tip, shoulder, end, body * 1.29f, Ink);
                behind.Flare(tip, shoulder, Vector2.Lerp(shoulder, end, 0.94f), body, mid);
                behind.Flare(tip, shoulder, Vector2.Lerp(shoulder, end, 0.75f), body * 0.65f, edge);
                behind.Flare(tip, shoulder + new Vector2(-0.035f, 0.05f), Vector2.Lerp(shoulder, end, 0.70f),
                    body * 0.29f, Paper);
            }

            for (int i = 0; i < TrailLanes.Length; i++)
            {
                float lane = TrailLanes[i];
                float drift = Mathf.Repeat((age + DescentLead) * (7f + i * 0.48f) + 0.37f * i, 1f);
                float rise = (0.12f + drift * 1.48f) + 1.85f * contact;
                float splay = Mathf.Abs(lane) * (0.45f + 1.1f * contact);
                Vector2 point = tip + new Vector2(lane * 0.82f + Mathf.Sign(lane) * splay, rise);
                float length = (0.46f + (i % 4) * 0.19f + fall * 0.64f) * (1f - 0.54f * contact);
                Vector2 end = point + new Vector2(0.21f + lane * 0.44f, length);
                float fade = Mathf.Sin(drift * Mathf.PI) * (1f - contact);
                float stroke = (i % 3 == 0 ? 0.12f : 0.065f) * fade;
                behind.Stroke(point, end, stroke * 1.6f, Tint(mid, fade));
                behind.Stroke(point, end, stroke, Tint(i % 2 == 0 ? edge : Paper, fade));
            }
        }

        private void DrawBladeRibbons(Vector2 tip, float age, float fall, float tail, Color mid, Color edge, Color accent)
        {
            for (int lane = 0; lane < 2; lane++)
            {
                float start = -0.155f + lane * 0.045f;
                float finish = 0.103f + lane * 0.024f;
                if (age <= start || age >= finish) continue;
                float life = Mathf.InverseLerp(start, finish, age);
                float fade = Mathf.SmoothStep(0f, 1f, life * 5f) * (1f - Mathf.InverseLerp(0.53f, 1f, life));
                float side = lane == 0 ? -1f : 1f;
                for (int i = 0; i < ribbon.Length; i++)
                {
                    float t = i / (ribbon.Length - 1f);
                    float belly = Mathf.Sin(Mathf.PI * t);
                    float curl = Mathf.Sin(t * 4.4f - life * 3.2f + lane * 0.9f);
                    float x = 0.43f * t + side * belly * (0.62f + 0.36f * curl);
                    float y = t * tail * (lane == 0 ? 0.87f : 0.71f);
                    ribbon[i] = tip + new Vector2(x * Mathf.Lerp(0.64f, 1.21f, fall), y + 0.12f + life * 0.28f);
                }
                behind.Ribbon(ribbon, 0.30f * fade, Tint(Ink, fade));
                behind.Ribbon(ribbon, 0.22f * fade, Tint(lane == 0 ? accent : mid, fade));
                behind.Ribbon(ribbon, 0.082f * fade, Tint(edge, fade));
            }
        }

        private void DrawImpact(Vector2 target, float age, Color mid, Color edge, Color accent)
        {
            for (int i = 0; i < BurstAngles.Length; i++)
            {
                float elapsed = age - (i % 3) * 0.012f;
                if (elapsed < 0f || elapsed >= 0.22f) continue;
                float expand = OutCubic(elapsed / 0.072f);
                float release = Mathf.InverseLerp(0.063f, 0.22f, elapsed);
                Vector2 axis = Heading(BurstAngles[i]);
                Vector2 tip = target + axis * (0.14f + BurstLengths[i] * expand);
                Vector2 root = target + axis * (0.06f + (tip - target).magnitude * release);
                Vector2 shoulder = Vector2.Lerp(root, tip, 0.27f) + new Vector2(axis.y * 0.095f, -axis.x * 0.075f);
                float width = (0.44f - 0.085f * (i % 3)) * expand * (1f - release);
                behind.Flare(root, shoulder, tip, width * 1.3f, Tint(Ink, 1f - release));
                behind.Flare(root, shoulder, tip, width, Tint(i % 3 == 0 ? accent : mid, 1f - release));
                behind.Flare(root, shoulder, Vector2.Lerp(root, tip, 0.90f), width * 0.73f, Tint(edge, 1f - release));
                behind.Flare(root, shoulder, Vector2.Lerp(root, tip, 0.68f), width * 0.30f, Tint(Paper, 1f - release));
            }

            DrawFractureBolts(target, age, accent, edge);
            float flashLife = 1f - Mathf.InverseLerp(0.028f, 0.091f, age);
            if (flashLife > 0f)
            {
                // A small inked star at the sword tip, in front for only the impact beat.
                float size = Mathf.Lerp(0.38f, 0.78f, OutCubic(age / 0.041f)) * flashLife;
                Vector2 pivot = target + Vector2.up * 0.07f;
                inFront.Stroke(pivot + Vector2.left * size, pivot + Vector2.right * size, size * 0.29f, edge);
                inFront.Stroke(pivot + Vector2.down * size * 0.15f, pivot + Vector2.up * size * 0.86f, size * 0.48f, edge);
                inFront.Stroke(pivot + Vector2.left * size * 0.87f, pivot + Vector2.right * size * 0.87f, size * 0.18f, Paper);
                inFront.Stroke(pivot + Vector2.down * size * 0.08f, pivot + Vector2.up * size * 0.73f, size * 0.29f, Paper);
            }

            for (int i = 0; i < PuffOffsets.Length; i++)
            {
                float life = (age - 0.042f - (i / 2) * 0.024f) / (0.39f + (i % 3) * 0.024f);
                if (life <= 0f || life >= 1f) continue;
                float side = i % 2 == 0 ? -1f : 1f;
                float slide = OutCubic(life);
                float radius = (0.16f + 0.040f * (i % 4)) * Mathf.Lerp(0.26f, 1.22f, OutCubic(life / 0.56f));
                float alpha = 1f - Mathf.InverseLerp(0.50f, 1f, life);
                Vector2 center = target + new Vector2(side * (PuffOffsets[i] + slide * (0.38f + 0.12f * (i % 3))),
                    -0.02f + slide * (0.06f + 0.24f * (i % 3)));
                Color smoke = Color.Lerp(new Color(0.52f, 0.50f, 0.61f), edge, 0.22f * (1f - life));
                behind.Puff(center, radius, slide, i, Tint(Ink, alpha * 0.90f));
                behind.Puff(center + new Vector2(0f, 0.025f), radius * 0.83f, slide, i, Tint(smoke, alpha * 0.94f));
                behind.Puff(center + new Vector2(-0.12f * radius, 0.33f * radius), radius * 0.54f,
                    slide, i, Tint(Color.Lerp(smoke, Paper, 0.43f), alpha));
            }
            DrawFragments(target, age, mid, edge, accent);
        }

        private void DrawFractureBolts(Vector2 target, float age, Color accent, Color edge)
        {
            for (int arm = 0; arm < 3; arm++)
            {
                float elapsed = age - arm * 0.028f;
                if (elapsed <= 0f || elapsed >= 0.235f) continue;
                float length = OutCubic(elapsed / 0.095f) * (arm == 1 ? 2.06f : 1.61f);
                float alpha = 1f - Mathf.InverseLerp(0.108f, 0.235f, elapsed);
                float tilt = arm == 0 ? 147f : arm == 1 ? 64f : 111f;
                Vector2 axis = Heading(tilt);
                Vector2 across = Vector2.Perpendicular(axis);
                int frame = Mathf.FloorToInt(elapsed * 48f);
                for (int i = 0; i < bolt.Length; i++)
                {
                    float t = i / (bolt.Length - 1f);
                    float jag = i % 2 == 0 ? -1f : 1f;
                    bolt[i] = target + axis * (0.23f + length * t)
                        + across * (Mathf.Sin(t * Mathf.PI) * jag * (0.17f + Noise(i + arm * 17, frame) * 0.22f));
                }
                fork[0] = bolt[2];
                fork[1] = fork[0] + axis * 0.16f + across * 0.31f;
                fork[2] = fork[1] + axis * 0.32f + across * 0.12f;
                behind.Ribbon(bolt, 0.22f * alpha, Tint(accent, alpha));
                behind.Ribbon(bolt, 0.115f * alpha, Tint(edge, alpha));
                behind.Ribbon(bolt, 0.050f * alpha, Tint(Paper, alpha));
                behind.Ribbon(fork, 0.083f * alpha, Tint(edge, alpha));
                behind.Ribbon(fork, 0.038f * alpha, Tint(Paper, alpha));
            }
        }

        private void DrawFragments(Vector2 target, float age, Color mid, Color edge, Color accent)
        {
            for (int i = 0; i < 16; i++)
            {
                float time = age - (0.02f + 0.022f * (i % 5));
                float duration = 0.36f + 0.24f * Noise(i, 3);
                if (time <= 0f || time >= duration) continue;
                float side = i % 2 == 0 ? -1f : 1f;
                float lift = 3.0f + 4.2f * Noise(i, 11);
                float rise = time * (lift - 8.1f * time);
                if (rise <= 0f) continue;
                float travel = 1.4f + 3.65f * Noise(i, 2);
                Vector2 center = target + new Vector2(side * (0.22f + time * travel), rise);
                float alpha = 1f - Mathf.InverseLerp(0.60f, 1f, time / duration);
                float size = Mathf.Lerp(0.105f, 0.25f, Noise(i, 9)) * (0.64f + 0.36f * alpha);
                if (i < 9)
                {
                    float angle = 68f + 175f * Noise(i, 1) + side * time * 540f;
                    behind.Crystal(center, Heading(angle), size, Tint(Ink, alpha), Tint(i % 3 == 0 ? accent : mid, alpha),
                        Tint(edge, alpha), Tint(Paper, alpha));
                    continue;
                }
                float flicker = 0.38f + 0.62f * Mathf.Abs(Mathf.Sin(time * 22f + i));
                float ray = size * (0.8f + 0.7f * flicker);
                inFront.Stroke(center - Vector2.up * ray, center + Vector2.up * ray, ray * 0.55f, Tint(edge, alpha));
                inFront.Stroke(center - Vector2.right * ray * 0.7f, center + Vector2.right * ray * 0.7f,
                    ray * 0.52f, Tint(edge, alpha));
                inFront.Stroke(center - Vector2.up * ray * 0.6f, center + Vector2.up * ray * 0.6f,
                    ray * 0.27f, Tint(Paper, alpha));
            }
        }

        public void Dispose()
        {
            behind.Dispose();
            inFront.Dispose();
        }

        private static Color Tint(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        private static float OutCubic(float value) => 1f - Mathf.Pow(1f - Mathf.Clamp01(value), 3f);

        private static float Noise(int item, int frame) =>
            Mathf.Repeat(Mathf.Sin(item * 12.9898f + frame * 78.233f) * 437.585f, 1f);

        private static Vector2 Heading(float degrees) =>
            new(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        private sealed class MeshLayer : IDisposable
        {
            private readonly Mesh mesh = new() { hideFlags = HideFlags.HideAndDontSave };
            private readonly List<Vector3> vertices = new();
            private readonly List<Color> colors = new();
            private readonly List<int> indices = new();

            public MeshLayer(Transform parent, string name, Renderer sortingSource, int order)
            {
                var owner = new GameObject(name);
                owner.transform.SetParent(parent, false);
                mesh.name = name;
                mesh.MarkDynamic();
                owner.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = owner.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = CrayonShockwaveRingEffect.SharedMaterial();
                if (sortingSource != null) renderer.sortingLayerID = sortingSource.sortingLayerID;
                renderer.sortingOrder = (sortingSource != null ? sortingSource.sortingOrder : 0) + order;
            }

            public void Begin()
            {
                vertices.Clear();
                colors.Clear();
                indices.Clear();
            }

            public void End()
            {
                mesh.Clear();
                if (vertices.Count == 0) return;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
            }

            public void Stroke(Vector2 a, Vector2 b, float width, Color color) =>
                Flare(a, Vector2.Lerp(a, b, 0.42f), b, width, color);

            public void Flare(Vector2 a, Vector2 shoulder, Vector2 b, float width, Color color)
            {
                Vector2 side = Vector2.Perpendicular(b - a).normalized * width * 0.5f;
                Vector2 left = shoulder + side;
                Vector2 right = shoulder - side * 0.62f;
                Triangle(a, left, right, color);
                Triangle(b, right, left, color);
            }

            public void Ribbon(Vector2[] points, float width, Color color)
            {
                Vector2 Offset(int index)
                {
                    Vector2 previous = points[Mathf.Max(0, index - 1)];
                    Vector2 next = points[Mathf.Min(points.Length - 1, index + 1)];
                    float t = index / (points.Length - 1f);
                    float taper = 0.18f + 0.82f * Mathf.Sin(t * Mathf.PI);
                    return Vector2.Perpendicular(next - previous).normalized * (0.5f * width * taper);
                }

                Vector2 side = Offset(0);
                for (int i = 0; i < points.Length - 1; i++)
                {
                    Vector2 nextSide = Offset(i + 1);
                    Triangle(points[i] + side, points[i + 1] + nextSide, points[i] - side, color);
                    Triangle(points[i] - side, points[i + 1] + nextSide, points[i + 1] - nextSide, color);
                    side = nextSide;
                }
            }

            public void Crystal(Vector2 center, Vector2 axis, float size, Color outline, Color dark, Color light, Color glint)
            {
                Vector2 side = Vector2.Perpendicular(axis) * size;
                axis *= size;
                Vector2 point = center + axis * 1.22f;
                Vector2 basePoint = center - axis * 0.81f;
                Vector2 left = center - side * 0.51f;
                Vector2 right = center + side * 0.57f + axis * 0.17f;
                Triangle(point, left, right, outline);
                Triangle(basePoint, right, left, outline);
                Triangle(center + axis * 1.04f, center - side * 0.43f, center + side * 0.08f, light);
                Triangle(center + axis * 1.04f, center + side * 0.08f, center + side * 0.46f + axis * 0.15f, dark);
                Triangle(center - axis * 0.65f, center + side * 0.46f + axis * 0.15f, center - side * 0.43f, dark);
                Triangle(center + axis * 0.80f, center - side * 0.36f, center + axis * 0.10f, glint);
            }

            public void Puff(Vector2 center, float radius, float travel, int seed, Color color)
            {
                const int segments = 15;
                for (int i = 0; i < segments; i++)
                    Triangle(center, PuffPoint(i), PuffPoint((i + 1) % segments), color);

                Vector2 PuffPoint(int i)
                {
                    float angle = i * (360f / segments);
                    Vector2 direction = Heading(angle);
                    float lobe = 0.86f + 0.13f * Mathf.Sin(i * 2.51f + seed * 1.1f);
                    direction.y *= 0.73f - travel * 0.19f;
                    return center + direction * radius * lobe;
                }
            }

            private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
            {
                int index = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                colors.Add(color);
                colors.Add(color);
                colors.Add(color);
                indices.Add(index);
                indices.Add(index + 1);
                indices.Add(index + 2);
            }

            public void Dispose()
            {
                if (Application.isPlaying) Object.Destroy(mesh);
                else Object.DestroyImmediate(mesh);
            }
        }
    }
}
