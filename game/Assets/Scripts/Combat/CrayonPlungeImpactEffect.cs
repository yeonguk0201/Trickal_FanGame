using System.Collections.Generic;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Boss-Pattern-3: the moment the crayon hero's leap plunge lands (37번 §5), in the style of hand-drawn anime
    // impacts: a cel-shaded puff dome with banded colours, a jagged energy column, a starburst of sharp spikes,
    // lightning, rocks and smoke puffs rolling away on the floor. Shapes move on a stepped clock (FramesPerSecond),
    // like drawn frames. Three sorting layers (AGENTS.md: separate pieces, each with its own size and timing):
    // - ground, under the hero: a flash on the floor, the shock ring and the dark cracks left behind;
    // - back, behind the hero: the energy column, the puff dome and the starburst, so the hero stands out in front;
    // - front, over the hero: a short white impact frame, lightning, smoke puffs, rocks and sparks.
    // Everything is a function of the age, so SetAge shows any moment (reviews). Blue for the hero, gold once golden.
    public sealed class CrayonPlungeImpactEffect : MonoBehaviour
    {
        public const float Lifetime = 1f;
        public const float FramesPerSecond = 24f;
        public const float GroundSquash = 0.5f;
        public const float ShakeOffset = 0.18f;
        public const float ShakeSeconds = 0.35f;
        private const float Gravity = 11f;
        private const int PuffSegments = 20;

        private struct Puff { public Vector2 Position; public float Radius, Delay, Travel, Rise; public int Side; }
        private struct Spike { public float Angle, Length, Width, Delay; }
        private struct Flier { public Vector2 Velocity; public float Delay, Life, Size, Spin; }

        private readonly List<Puff> dome = new();
        private readonly List<Puff> smoke = new();
        private readonly List<Spike> spikes = new();
        private readonly List<Spike> cracks = new();
        private readonly List<Flier> sparks = new();
        private readonly List<Flier> rocks = new();
        private EffectLayer ground, back, front;
        private CrayonPlungeInk descent;
        private CrayonEffectPalette palette;
        private float radius;
        private float domeRadius;
        private float age;
        private float arrivalLead;
        private int seed;
        private bool golden;

        public float Age => age;
        // Stops the clock (reviews); SetAge still redraws.
        public bool Frozen { get; set; }
        public int GroundVertexCount => ground.VertexCount;
        public int BackVertexCount => back.VertexCount;
        public int FrontVertexCount => front.VertexCount;

        public static CrayonPlungeImpactEffect Play(Vector2 groundPoint, float plungeRadius, bool golden,
            Renderer sortingSource, int groundOrderOffset, int seed = 0, bool shake = true)
        {
            if (!Application.isPlaying) return null;
            CrayonPlungeImpactEffect effect = Create(groundPoint, plungeRadius, golden, sortingSource, groundOrderOffset, seed);
            effect.CommitImpact(shake);
            return effect;
        }

        public static CrayonPlungeImpactEffect BeginDescent(Vector2 groundPoint, float plungeRadius, bool golden,
            Renderer sortingSource, int groundOrderOffset, float arrivalLead, int seed = 0)
        {
            if (!Application.isPlaying) return null;
            CrayonPlungeImpactEffect effect = Create(groundPoint, plungeRadius, golden, sortingSource, groundOrderOffset, seed);
            effect.Frozen = true;
            effect.arrivalLead = arrivalLead;
            effect.descent = new CrayonPlungeInk(effect.transform, sortingSource);
            effect.SetAge(-arrivalLead);
            return effect;
        }

        private static CrayonPlungeImpactEffect Create(Vector2 groundPoint, float plungeRadius, bool golden,
            Renderer sortingSource, int groundOrderOffset, int seed)
        {
            var owner = new GameObject("VFX crayon plunge impact");
            owner.transform.position = groundPoint;
            var effect = owner.AddComponent<CrayonPlungeImpactEffect>();
            effect.radius = plungeRadius;
            effect.domeRadius = plungeRadius * 1.2f;
            effect.golden = golden;
            effect.palette = CrayonEffectPalette.For(golden);
            effect.ground = new EffectLayer(owner.transform, "Ground", sortingSource, groundOrderOffset);
            effect.back = new EffectLayer(owner.transform, "Back", sortingSource, -1);
            effect.front = new EffectLayer(owner.transform, "Front", sortingSource, 3);
            effect.seed = seed;
            return effect;
        }

        public void CommitImpact(bool shake = true)
        {
            Frozen = false;
            SetAge(0f);
            if (shake) CameraShake.Play(ShakeOffset, ShakeSeconds);
        }

        public void SetAge(float seconds, bool showBlade = true, bool showContact = true)
        {
            age = seconds;
            bool hybrid = descent != null;
            descent?.Evaluate(Vector2.zero, age, CrayonPlungeInk.DescentHeight(age, arrivalLead), golden,
                showBlade, false, showContact);
            ground.Begin();
            back.Begin();
            front.Begin();
            if (showContact && age >= 0f)
            {
                if (dome.Count == 0)
                {
                    if (seed == 0) seed = Random.Range(1, int.MaxValue);
                    Scatter();
                }
                DrawGround(hybrid);
                DrawBack();
                if (!hybrid || age >= 0.09f) DrawFront();
            }
            ground.End();
            back.End();
            front.End();
        }

        private void Update()
        {
            if (Frozen) return;
            if (age + Time.deltaTime >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }
            SetAge(age + Time.deltaTime);
        }

        private void OnDestroy()
        {
            ground?.Release();
            back?.Release();
            front?.Release();
            descent?.Dispose();
        }

        private void Scatter()
        {
            var random = new System.Random(seed);
            float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
            float r = domeRadius;
            // The dome: a rim of puffs along a half circle on the floor, and fuller puffs inside.
            for (int i = 0; i < 12; i++)
            {
                float angle = Mathf.PI * (i + Range(-0.25f, 0.25f)) / 11f;
                float distance = Range(0.8f, 0.95f);
                dome.Add(new Puff
                {
                    Position = new Vector2(Mathf.Cos(angle) * distance * r, Mathf.Sin(angle) * distance * r * 0.95f),
                    Radius = r * Range(0.22f, 0.3f), Delay = Range(0f, 0.04f),
                });
            }
            for (int i = 0; i < 9; i++)
            {
                float angle = Mathf.PI * Range(0.12f, 0.88f);
                float distance = Range(0.15f, 0.6f);
                dome.Add(new Puff
                {
                    Position = new Vector2(Mathf.Cos(angle) * distance * r, Mathf.Sin(angle) * distance * r * 0.95f),
                    Radius = r * Range(0.28f, 0.38f), Delay = Range(0f, 0.03f),
                });
            }
            // Smoke rolling away along the floor to both sides.
            for (int i = 0; i < 12; i++)
                smoke.Add(new Puff
                {
                    Side = i % 2 == 0 ? 1 : -1, Travel = r * Range(0.6f, 1.3f), Radius = Range(0.26f, 0.45f),
                    Delay = Range(0.06f, 0.2f), Rise = Range(0.1f, 0.5f), Position = new Vector2(0f, Range(-0.15f, 0.2f)),
                });
            for (int i = 0; i < 18; i++)
                spikes.Add(new Spike
                {
                    Angle = Mathf.Lerp(-12f, 192f, (i + Range(-0.35f, 0.35f)) / 17f) * Mathf.Deg2Rad,
                    Length = r * Range(1.1f, 1.65f), Width = Range(0.13f, 0.24f), Delay = Range(0f, 0.05f),
                });
            for (int i = 0; i < 12; i++)
                cracks.Add(new Spike
                {
                    Angle = (i + Range(-0.3f, 0.3f)) / 12f * Mathf.PI * 2f,
                    Length = radius * Range(0.7f, 1.15f), Width = Range(0.12f, 0.2f), Delay = Range(0f, 0.04f),
                });
            for (int i = 0; i < 30; i++)
            {
                float angle = Range(-10f, 190f) * Mathf.Deg2Rad;
                float speed = Range(5f, 11f);
                sparks.Add(new Flier
                {
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.85f + 0.3f) * speed,
                    Delay = Range(0.02f, 0.1f), Life = Range(0.3f, 0.55f), Size = Range(0.04f, 0.07f),
                });
            }
            for (int i = 0; i < 10; i++)
            {
                float angle = Range(15f, 165f) * Mathf.Deg2Rad;
                float speed = Range(4f, 8f);
                rocks.Add(new Flier
                {
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    Delay = Range(0.02f, 0.06f), Life = Range(0.55f, 0.85f), Size = Range(0.1f, 0.2f),
                    Spin = Range(-12f, 12f),
                });
            }
        }

        private float Stepped => Mathf.Floor(age * FramesPerSecond) / FramesPerSecond;
        private int Frame => Mathf.FloorToInt(age * FramesPerSecond);

        // A repeatable 0..1 value per drawn frame and index: shapes flicker frame to frame like hand-drawn ones.
        private float Hash(int frame, int index, int salt = 0)
        {
            float value = Mathf.Sin(frame * 12.9898f + index * 78.233f + salt * 37.719f + seed % 1000 * 0.013f) *
                          43758.5453f;
            return value - Mathf.Floor(value);
        }

        private static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x) * (1f - x);
        }

        private static float FadeAfter(float t, float start, float length) =>
            1f - Mathf.Clamp01((t - start) / Mathf.Max(0.001f, length));

        private static Vector3 Floor(float angle, float distance) =>
            new(Mathf.Cos(angle) * distance, Mathf.Sin(angle) * distance * GroundSquash, 0f);

        private void DrawGround(bool hybrid)
        {
            float t = age;
            float crackFade = FadeAfter(t, 0.45f, 0.45f);
            if (crackFade > 0f)
                foreach (Spike crack in cracks)
                {
                    float grow = EaseOut((t - crack.Delay) / 0.07f);
                    if (grow <= 0f) continue;
                    ground.Needle(Floor(crack.Angle, 0.2f), Floor(crack.Angle, crack.Length * grow), crack.Width,
                        Tint(palette.Ink, 0.75f * crackFade));
                }
            if (hybrid) return;
            float flash = FadeAfter(t, 0.03f, 0.25f);
            if (flash > 0f)
            {
                float r = Mathf.Lerp(0.6f, radius * 1.15f, EaseOut(t / 0.1f));
                ground.Disc(Vector3.zero, r, r * GroundSquash, Tint(palette.White, flash), Tint(palette.Glow, 0f), 40);
            }
            float ring = t / 0.4f;
            if (ring < 1f)
            {
                float r = radius * (0.3f + 1.3f * EaseOut(ring));
                float width = Mathf.Lerp(0.35f, 0.06f, ring);
                ground.Ring(Vector3.zero, r - width, r, GroundSquash, Tint(palette.Light, 0.3f * (1f - ring)),
                    Tint(palette.White, 1f - ring), 56);
            }
        }

        private void DrawBack()
        {
            float t = Stepped;
            int frame = Frame;

            // Energy column: jagged spikes shooting up, white inside, coloured outside, flickering per frame.
            float columnFade = FadeAfter(t, 0.2f, 0.25f);
            if (columnFade > 0f)
            {
                float grow = EaseOut(t / 0.08f);
                float thin = Mathf.Lerp(0.35f, 1f, columnFade);
                float height = domeRadius * 2.3f;
                float width = domeRadius * 0.45f;
                for (int i = 0; i < 16; i++)
                {
                    float x = (i / 15f - 0.5f) * 2f * width * (0.7f + 0.3f * Hash(frame, i, 1));
                    float h = height * (0.45f + 0.55f * Hash(frame, i, 2)) * grow * (1f - 0.6f * Mathf.Abs(x) / width);
                    float w = (0.22f + 0.2f * Hash(frame, i, 3)) * thin;
                    back.Needle(new Vector3(x, -0.05f), new Vector3(x * 0.6f, h), w * 2.2f,
                        Tint(palette.Mid, columnFade), Tint(palette.Glow, 0f));
                }
                for (int i = 0; i < 10; i++)
                {
                    float x = (i / 9f - 0.5f) * 1.3f * width * (0.7f + 0.3f * Hash(frame, i, 4));
                    float h = height * (0.35f + 0.5f * Hash(frame, i, 5)) * grow;
                    back.Needle(new Vector3(x, -0.05f), new Vector3(x * 0.5f, h), (0.18f + 0.12f * Hash(frame, i, 6)) * thin,
                        Tint(palette.White, columnFade), Tint(palette.Light, 0.4f * columnFade));
                }
            }

            // Puff dome: the same puffs drawn in nested bands, each smaller and closer to the middle, so the
            // colours step from a dark rim to a white core. Later the inner bands burn out first and the dome turns
            // into rising smoke.
            if (t < 0.9f)
            {
                float grow = EaseOut(t / 0.11f);
                float dissolve = Mathf.Clamp01((age - 0.24f) / 0.55f);
                float rise = dissolve * 0.8f;
                DrawDomeBand(1.1f, 1.12f, Tint(palette.Glow, 0.4f * (1f - dissolve)), grow, dissolve, rise, 1.2f);
                float opacity = Mathf.Lerp(1f, 0.26f, dissolve);
                DrawDomeBand(1f, 1f, Tint(Color.Lerp(palette.Deep, palette.Smoke, dissolve), opacity),
                    grow, dissolve, rise, 0.75f);
                DrawDomeBand(0.86f, 0.84f, Tint(Color.Lerp(palette.Mid, palette.SmokeLight, dissolve), opacity), grow, dissolve, rise,
                    1.2f);
                DrawDomeBand(0.72f, 0.68f, palette.Light, grow, dissolve, rise, 1.9f);
                DrawDomeBand(0.52f, 0.5f, palette.White, grow, dissolve, rise, 2.8f);
            }

            // Starburst: sharp white spikes stabbing out of the dome, length flickering per frame.
            foreach (Spike spike in spikes)
            {
                float grow = EaseOut((t - spike.Delay) / 0.06f);
                float retract = EaseOut((t - 0.16f) / 0.2f);
                float length = spike.Length * grow * (1f - retract) * (0.8f + 0.35f * Hash(frame, spikes.IndexOf(spike), 7));
                if (length < 0.05f) continue;
                Vector3 origin = new(0f, domeRadius * 0.35f);
                Vector3 direction = new(Mathf.Cos(spike.Angle), Mathf.Sin(spike.Angle));
                back.Needle(origin + direction * domeRadius * 0.3f, origin + direction * length, spike.Width,
                    Tint(palette.White, 1f), Tint(palette.Light, 0.9f));
            }
        }

        private void DrawDomeBand(float positionScale, float radiusScale, Color color, float grow, float dissolve,
            float rise, float burnRate)
        {
            float bandLife = Mathf.Clamp01(1f - dissolve * burnRate);
            if (bandLife <= 0f || color.a <= 0f) return;
            foreach (Puff puff in dome)
            {
                float puffGrow = EaseOut((age - puff.Delay) / 0.11f) * grow;
                float r = puff.Radius * radiusScale * puffGrow * bandLife;
                if (r < 0.02f) continue;
                Vector3 center = new(puff.Position.x * positionScale * puffGrow,
                    (puff.Position.y * positionScale + 0.05f) * puffGrow + rise * (0.6f + puff.Position.y / domeRadius));
                back.Disc(center, r, r, color, color, PuffSegments);
            }
        }

        private void DrawFront()
        {
            float t = age;
            int frame = Frame;

            // Impact frame: a white flash over everything for a couple of drawn frames.
            if (t < 0.1f)
            {
                float alpha = t < 0.04f ? 0.9f : 0.9f * (1f - (t - 0.04f) / 0.06f);
                front.Disc(new Vector3(0f, domeRadius * 0.45f), domeRadius * 1.05f, domeRadius * 1.05f,
                    Tint(palette.White, alpha), Tint(palette.Light, 0f), 40);
            }

            // Lightning: two jagged bolts, redrawn every other frame.
            if (t > 0.04f && t < 0.42f)
            {
                int boltFrame = frame / 2;
                for (int bolt = 0; bolt < 3; bolt++)
                {
                    if (Hash(boltFrame, bolt, 8) < 0.3f) continue;
                    Vector3 point = new((Hash(boltFrame, bolt, 9) - 0.5f) * domeRadius * 0.8f, domeRadius * 0.2f);
                    float heading = Mathf.Lerp(30f, 150f, Hash(boltFrame, bolt, 10)) * Mathf.Deg2Rad;
                    float fade = FadeAfter(t, 0.3f, 0.12f);
                    for (int step = 0; step < 7; step++)
                    {
                        float turn = heading + (Hash(boltFrame, bolt * 10 + step, 11) - 0.5f) * 1.6f;
                        Vector3 next = point + new Vector3(Mathf.Cos(turn), Mathf.Sin(turn)) * domeRadius * 0.2f;
                        front.Segment(point, next, 0.1f, Tint(palette.Light, 0.6f * fade));
                        front.Segment(point, next, 0.04f, Tint(palette.White, fade));
                        point = next;
                    }
                }
            }

            // Smoke rolling away on the floor, cel-shaded like drawn smoke: every puff is a clump of three lumps, and
            // the passes go outline, body, lit top for all of them, so touching puffs merge into one outlined cloud.
            DrawSmokePass(1.14f, 0f, Tint(palette.Ink, 0.44f));
            DrawSmokePass(1f, 0f, Tint(palette.Smoke, 0.62f));
            DrawSmokePass(0.6f, 0.3f, Tint(palette.SmokeLight, 0.56f));

            foreach (Flier rock in rocks)
            {
                float life = (t - rock.Delay) / rock.Life;
                if (life <= 0f || life >= 1f) continue;
                float time = t - rock.Delay;
                Vector3 position = rock.Velocity * time + 0.5f * Gravity * time * time * Vector2.down;
                float turn = rock.Spin * time;
                float size = rock.Size * (1f - life * 0.3f);
                float alpha = FadeAfter(life, 0.7f, 0.3f);
                Vector3[] corners = new Vector3[5];
                for (int i = 0; i < corners.Length; i++)
                {
                    float angle = turn + i * Mathf.PI * 2f / corners.Length;
                    float reach = size * (0.75f + 0.25f * Mathf.Sin(i * 2.3f + rock.Spin));
                    corners[i] = position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * reach;
                }
                for (int i = 0; i < corners.Length; i++)
                    front.Triangle(position, position + (corners[i] - position) * 1.3f,
                        position + (corners[(i + 1) % corners.Length] - position) * 1.3f, Tint(palette.Ink, alpha));
                for (int i = 0; i < corners.Length; i++)
                    front.Triangle(position, corners[i], corners[(i + 1) % corners.Length],
                        Tint(i < 2 ? RockLight : RockDark, alpha));
            }

            foreach (Flier spark in sparks)
            {
                float life = (t - spark.Delay) / spark.Life;
                if (life <= 0f || life >= 1f) continue;
                float time = t - spark.Delay;
                Vector2 position = spark.Velocity * time + 0.5f * Gravity * time * time * Vector2.down;
                Vector2 velocity = spark.Velocity + Gravity * time * Vector2.down;
                float length = 0.15f + velocity.magnitude * 0.04f;
                front.Needle(position, position - velocity.normalized * length, spark.Size * (1f - life * 0.5f),
                    Tint(palette.White, 1f - life), Tint(palette.Mid, 0f));
            }
        }

        private void DrawSmokePass(float scale, float lift, Color color)
        {
            float stepped = Stepped;
            foreach (Puff puff in smoke)
            {
                float life = (stepped - puff.Delay) / 0.75f;
                if (life <= 0f || life >= 1f) continue;
                float travel = EaseOut(life * 1.4f) * puff.Travel;
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(life * 1.1f));
                float size = puff.Radius * Mathf.Sqrt(Mathf.Max(0f, envelope));
                if (size < 0.03f) continue;
                float fadeLife = (age - puff.Delay) / 0.75f;
                float opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, fadeLife)) *
                    (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.19f, 0.90f, fadeLife)));
                Color smoke = Tint(color, opacity);
                Vector3 center = new(puff.Side * (0.4f + travel), puff.Position.y + puff.Rise * life + size * 0.6f);
                for (int lump = 0; lump < 3; lump++)
                {
                    Vector3 offset = lump switch
                    {
                        0 => Vector3.zero,
                        1 => new Vector3(puff.Side * size * 0.6f, -size * 0.2f),
                        _ => new Vector3(-puff.Side * size * 0.5f, -size * 0.25f),
                    };
                    float r = size * (lump == 0 ? 1f : 0.72f) * scale;
                    Vector3 litOffset = new(-puff.Side * size * 0.12f * lift, size * lift);
                    front.Disc(center + offset + litOffset, r, r, smoke, smoke, PuffSegments);
                }
            }
        }

        private static readonly Color RockLight = new(0.72f, 0.68f, 0.74f);
        private static readonly Color RockDark = new(0.42f, 0.38f, 0.46f);

        private static Color Tint(Color color, float alpha)
        {
            color.a *= Mathf.Clamp01(alpha);
            return color;
        }

        // One sorted mesh of vertex-coloured triangles.
        private sealed class EffectLayer
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Color> colors = new();
            private readonly List<int> triangles = new();
            private readonly Mesh mesh;

            public int VertexCount => vertices.Count;

            public EffectLayer(Transform parent, string name, Renderer sortingSource, int orderOffset)
            {
                var owner = new GameObject(name);
                owner.transform.SetParent(parent, false);
                mesh = new Mesh { name = "crayon plunge " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.MarkDynamic();
                owner.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = owner.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = CrayonShockwaveRingEffect.SharedMaterial();
                if (sortingSource != null) renderer.sortingLayerID = sortingSource.sortingLayerID;
                renderer.sortingOrder = (sortingSource != null ? sortingSource.sortingOrder : 0) + orderOffset;
            }

            public void Begin()
            {
                vertices.Clear();
                colors.Clear();
                triangles.Clear();
            }

            public void End()
            {
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
            }

            public void Release()
            {
                if (mesh == null) return;
                if (Application.isPlaying) Object.Destroy(mesh);
                else Object.DestroyImmediate(mesh);
            }

            private int Vertex(Vector3 position, Color color)
            {
                vertices.Add(position);
                colors.Add(color);
                return vertices.Count - 1;
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color) => Triangle(a, b, c, color, color, color);

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc)
            {
                triangles.Add(Vertex(a, ca));
                triangles.Add(Vertex(b, cb));
                triangles.Add(Vertex(c, cc));
            }

            // A sharp spike: `width` across at `from`, a point at `to`.
            public void Needle(Vector3 from, Vector3 to, float width, Color color) => Needle(from, to, width, color, color);

            public void Needle(Vector3 from, Vector3 to, float width, Color rootColor, Color tipColor)
            {
                Vector3 along = to - from;
                if (along.sqrMagnitude < 1e-6f) return;
                Vector3 side = new Vector3(-along.y, along.x, 0f).normalized * width * 0.5f;
                Triangle(from + side, to, from - side, rootColor, tipColor, rootColor);
            }

            // A straight band of even width, for bolts.
            public void Segment(Vector3 from, Vector3 to, float width, Color color)
            {
                Vector3 along = to - from;
                if (along.sqrMagnitude < 1e-6f) return;
                Vector3 side = new Vector3(-along.y, along.x, 0f).normalized * width * 0.5f;
                Triangle(from + side, to + side, to - side, color);
                Triangle(from + side, to - side, from - side, color);
            }

            public void Disc(Vector3 center, float rx, float ry, Color middle, Color edge, int segments)
            {
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Triangle(center, center + new Vector3(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry),
                        center + new Vector3(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry), middle, edge, edge);
                }
            }

            public void Ring(Vector3 center, float inner, float outer, float squash, Color innerColor, Color outerColor,
                int segments)
            {
                for (int i = 0; i < segments; i++)
                {
                    float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                    Vector3 d0 = new(Mathf.Cos(a0), Mathf.Sin(a0) * squash), d1 = new(Mathf.Cos(a1), Mathf.Sin(a1) * squash);
                    Triangle(center + d0 * inner, center + d0 * outer, center + d1 * outer, innerColor, outerColor,
                        outerColor);
                    Triangle(center + d0 * inner, center + d1 * outer, center + d1 * inner, innerColor, outerColor,
                        innerColor);
                }
            }
        }
    }
}
