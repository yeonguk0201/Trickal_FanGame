using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 찐짜천벌: a short warning on the target, then a thick blue bolt from the top of the screen, a dip and a
    // re-strike, ground flash, cel-shaded smoke and leftover crackle. Ported from the reviewed browser preview
    // (see PreviewEffectMesh for the units). The warning holds until Strike is called, so the bolt always lands
    // where the damage does.
    public sealed class DivinePunishmentEffect : MonoBehaviour
    {
        public const float WarningSeconds = .16f;
        private const float Length = 1.45f;
        private const float SmokeOpacity = .6f;
        private const int FloorOrder = -50, DarkOrder = 200, GlowOrder = 240, CoreOrder = 245, SmokeOrder = 250,
            RimOrder = 252, FlashOrder = 260;
        private static readonly Color Glow = Rgb(40, 120, 255), Mid = Rgb(150, 205, 255), Rim = Rgb(110, 180, 255);
        private static readonly Color Dusk = Rgb(4, 10, 30), FlashColor = Rgb(255, 250, 235);
        private static readonly Color Ink = Rgb(38, 42, 53), Shadow = Rgb(74, 80, 95), Tone = Rgb(110, 118, 136),
            Light = Rgb(154, 163, 181);

        private PreviewLayer floor, dark, glow, core, smoke, rim, flash;
        private readonly List<Vector3> splashes = new();
        private Health target;
        private float px, time, topDistance;
        private bool struck;
        private int seed;

        public static DivinePunishmentEffect Play(Health target, GameObject owner)
        {
            if (target == null || owner == null) return null;
            var root = new GameObject("Divine punishment") { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, target.gameObject.scene);
            var effect = root.AddComponent<DivinePunishmentEffect>();
            effect.target = target;
            effect.Setup();
            return effect;
        }

        // Lands the bolt on this enemy now (it may differ from the one warned about if that one died).
        public void Strike(Health struckTarget)
        {
            if (struck) return;
            if (struckTarget != null) target = struckTarget;
            Follow();
            struck = true;
            time = WarningSeconds;
            CameraShake.Play(7f * px, .32f);
            Render();
        }

        // A nearby enemy caught by the strike: a small burst on it.
        public void Splash(Health enemy)
        {
            if (enemy != null) splashes.Add(enemy.transform.position);
        }

        public void Cancel() => CombatEffectArtwork.Release(gameObject);

#if UNITY_EDITOR
        public void RenderPreviewAt(float seconds, float cameraTop)
        {
            time = seconds;
            struck = seconds >= WarningSeconds;
            gameObject.SetActive(seconds < Length);
            if (!gameObject.activeSelf) return;
            Follow();
            topDistance = (cameraTop - transform.position.y) / px;
            Render();
        }
#endif

        private void Setup()
        {
            px = PixelSize();
            seed = Random.Range(1, 9999);
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            Material smokeMaterial = CombatEffectArtwork.Material("PowerEffectSmoke") ?? alpha;
            floor = new PreviewLayer(this, "Scorch", alpha, FloorOrder, px);
            dark = new PreviewLayer(this, "Darkening", alpha, DarkOrder, px);
            glow = new PreviewLayer(this, "Glow", additive, GlowOrder, px);
            core = new PreviewLayer(this, "Bolt core", alpha, CoreOrder, px);
            smoke = new PreviewLayer(this, "Smoke", smokeMaterial, SmokeOrder, px);
            rim = new PreviewLayer(this, "Smoke rim light", additive, RimOrder, px);
            flash = new PreviewLayer(this, "Flash", alpha, FlashOrder, px);
            Follow();
            Render();
        }

        private void Update()
        {
            float before = time;
            time += Time.deltaTime;
            // Without a strike the warning holds just short of the bolt.
            if (!struck) time = Mathf.Min(time, WarningSeconds - .001f);
            if (time >= Length)
            {
                CombatEffectArtwork.Release(gameObject);
                return;
            }
            if (struck && before < WarningSeconds + .08f && time >= WarningSeconds + .08f)
                CameraShake.Play(7f * (1f - .08f / .32f) * 1.2f * px, .24f);   // the re-strike
            if (!struck) Follow();
            Render();
        }

        private void Follow()
        {
            if (target != null) transform.position = target.transform.position;
            Camera camera = Camera.main;
            topDistance = camera != null && camera.orthographic
                ? (camera.transform.position.y + camera.orthographicSize - transform.position.y) / px
                : 220f;
        }

        private void Render()
        {
            foreach (PreviewLayer layer in Layers()) layer.Clear();
            float age = time - WarningSeconds;
            float strength = Intensity(age);
            Bolt bolt = ShapeFor(age < 0f ? 0 : Mathf.Min(6, Mathf.FloorToInt(age / .05f)) + (age >= .08f ? 10 : 0));

            dark.Screen(WithAlpha(Dusk, time < WarningSeconds ? Ease(time / WarningSeconds) * .42f : .42f * Fade(age, .25f, .8f)));
            Scorch(age);
            if (time < WarningSeconds) Warning(bolt);
            if (strength > 0f)
            {
                ColumnGlow(strength);
                float width = Mix(.22f, 1f, strength), alpha = Clip(strength * 1.8f);
                if (strength > .5f)
                    foreach (Branch branch in bolt.Branches) DrawBolt(branch, width, alpha, .55f);
                foreach (Branch root in bolt.Roots) DrawBolt(root, width, alpha, .6f);
                DrawBolt(bolt.Main, width, alpha, 1f);
            }
            ShockRing(age);
            GroundBurst(age);
            if (age >= .08f) GroundBurst(age - .08f);
            Smoke(age, strength);
            for (int i = 0; i < splashes.Count; i++)
            {
                Vector3 local = splashes[i] - transform.position;
                Starburst(glow, new Vector2(local.x / px, -local.y / px - 14f), age - .02f, seed * 19 + i, 10, 36f, .2f,
                    1f, 1f, Glow, Mid);
            }
            Sparks(age);
            Residue(age);
            if (age >= 0f)
                flash.Screen(WithAlpha(FlashColor, Mathf.Max(.42f * Fade(age, 0f, .045f),
                    age >= .08f ? .22f * Fade(age, .08f, .115f) : 0f)));
            foreach (PreviewLayer layer in Layers()) layer.Upload();
        }

        private static float Intensity(float age)
        {
            if (age < 0f) return 0f;
            if (age < .05f) return 1f;
            if (age < .08f) return .45f;          // dip
            if (age < .14f) return 1f;            // re-strike
            return 1f - Ease((age - .14f) / .16f);
        }

        private void Warning(Bolt bolt)
        {
            float p = Clip(time / WarningSeconds);
            float rx = Mix(40f, 15f, Ease(p));
            Color ring = WithAlpha(Mid, Clip(p * 3f) * .9f);
            glow.Ring(Vector2.zero, rx, rx * .38f, 0f, 2.2f, ring, 40);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI / 2f + time * 4f;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                glow.Polyline(new[] { new Vector2(direction.x * rx * 1.25f, direction.y * rx * .47f),
                    new Vector2(direction.x * rx * 1.6f, direction.y * rx * .6f) }, 2.2f, ring);
            }
            glow.Radial(new Vector2(bolt.Main.Points[0].x, -topDistance), 120f, 1f, WithAlpha(Mid, .55f * p),
                WithAlpha(Color.Lerp(Mid, Glow, .5f), .27f * p), .5f, WithAlpha(Glow, 0f));

            // A thin stepped leader creeps down the same channel and flickers.
            float reach = Mathf.Floor(Clip((time - .05f) / (WarningSeconds - .05f)) * 6f) / 6f;
            if (reach > 0f && Mathf.FloorToInt(time * 40f) % 3 != 0)
            {
                int count = Mathf.Max(2, Mathf.FloorToInt(bolt.Main.Points.Count * reach * .85f));
                glow.Polyline(bolt.Main.Points, 1.6f, WithAlpha(Mid, .75f), count);
                glow.Polyline(bolt.Main.Points, 7f, WithAlpha(Glow, .25f), count);
            }
        }

        private void ColumnGlow(float strength)
        {
            glow.HorizontalBand(0f, 60f, -topDistance, 0f, WithAlpha(Glow, 0f), WithAlpha(Glow, .22f * strength));
            glow.Radial(Vector2.zero, 110f, .55f, WithAlpha(Mid, .55f * strength),
                WithAlpha(Color.Lerp(Mid, Glow, .5f), .27f * strength), .5f, WithAlpha(Glow, 0f));
        }

        private void DrawBolt(Branch branch, float width, float alpha, float glowScale)
        {
            float scale = glowScale * Mix(.5f, 1f, width);
            glow.Polyline(branch.Points, 30f * scale, WithAlpha(Glow, .10f * alpha));
            glow.Polyline(branch.Points, 15f * scale, WithAlpha(Glow, .22f * alpha));
            glow.Polyline(branch.Points, 6f * scale, WithAlpha(Mid, .55f * alpha));
            var left = new List<Vector2>(branch.Points.Count);
            var right = new List<Vector2>(branch.Points.Count);
            for (int i = 0; i < branch.Points.Count; i++)
            {
                Vector2 a = branch.Points[Mathf.Max(0, i - 1)], b = branch.Points[Mathf.Min(branch.Points.Count - 1, i + 1)];
                Vector2 normal = new Vector2(-(b - a).y, (b - a).x).normalized * (branch.Widths[i] * width * .5f);
                left.Add(branch.Points[i] - normal);
                right.Add(branch.Points[i] + normal);
            }
            core.Strip(left, right, WithAlpha(White, alpha));
        }

        private void GroundBurst(float age)
        {
            if (age < 0f || age > .2f) return;
            float size = Ease(age / .03f) * (1f + age * 2.2f), a = Fade(age, .06f, .2f);
            var random = new PreviewRng(seed * 31 + 7);
            glow.Radial(Vector2.zero, 70f * size, .4f, WithAlpha(Glow, .7f * a), WithAlpha(Glow, .3f * a), .5f,
                WithAlpha(Glow, 0f));
            Color white = WithAlpha(White, a);
            Vector2 Flat(float x, float y) => new(x, y * .4f);
            for (int i = 0; i < 12; i++)
            {
                float angle = i / 12f * Mathf.PI * 2f + (random.Next() - .5f) * .35f;
                float horizontal = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle)), .6f);
                float length = (26f + random.Next() * 36f) * size * (.45f + .75f * horizontal);
                float width = (4f + random.Next() * 3f) * size;
                core.Triangle(Flat(Mathf.Cos(angle + Mathf.PI / 2f) * width, Mathf.Sin(angle + Mathf.PI / 2f) * width),
                    Flat(Mathf.Cos(angle) * length, Mathf.Sin(angle) * length),
                    Flat(Mathf.Cos(angle - Mathf.PI / 2f) * width, Mathf.Sin(angle - Mathf.PI / 2f) * width), white);
            }
            core.Ellipse(Vector2.zero, 22f * size, 22f * size * .4f, white);
        }

        private void ShockRing(float age)
        {
            if (age < 0f || age > .25f) return;
            float u = Ease(age / .22f), rx = Mix(14f, 90f, u);
            glow.Ring(Vector2.zero, rx, rx * .34f, 0f, Mix(5f, .5f, u), WithAlpha(Mid, Fade(age, .03f, .22f) * .55f), 48);
        }

        private void Scorch(float age)
        {
            if (age < 0f) return;
            float a = Fade(age, .5f, 1.25f);
            Color burnt = Rgb(20, 14, 18);
            floor.Radial(Vector2.zero, 40f, .36f, WithAlpha(burnt, .5f * a), WithAlpha(burnt, .25f * a), .5f,
                WithAlpha(burnt, 0f));
            var random = new PreviewRng(seed * 53 + 3);
            float cracks = Fade(age, .15f, .7f);
            var points = new Vector2[4];
            for (int i = 0; i < 6; i++)
            {
                float angle = i / 6f * Mathf.PI * 2f + random.Next() * .6f;
                float length = (28f + random.Next() * 24f) * Ease(age / .08f);
                points[0] = Vector2.zero;
                for (int k = 1; k <= 3; k++)
                {
                    float distance = length * k / 3f, jitter = (random.Next() - .5f) * .7f;
                    points[k] = new Vector2(Mathf.Cos(angle + jitter) * distance, Mathf.Sin(angle + jitter) * distance * .36f);
                }
                glow.Polyline(points, 2.5f, WithAlpha(Mid, cracks));
            }
        }

        private struct Puff
        {
            public Vector2 Position, Velocity;
            public float Radius, Delay, Out;
            public Vector3[] Blobs;
        }

        // [x offset, y offset, radius]: a low mound on each side of the bolt, taller next to it.
        private static readonly Vector3[] Mound =
        {
            new(24f, 4f, 15f), new(40f, 6f, 14f), new(56f, 8f, 11f), new(70f, 9f, 8f), new(30f, -12f, 12f),
            new(46f, -8f, 10f), new(36f, -24f, 8f),
        };

        private List<Puff> Puffs()
        {
            var random = new PreviewRng(seed * 71 + 9);
            var puffs = new List<Puff>(Mound.Length * 2);
            foreach (float side in new[] { -1f, 1f })
                for (int k = 0; k < Mound.Length; k++)
                {
                    Vector3 spot = Mound[k];
                    var puff = new Puff
                    {
                        Position = new Vector2(side * (spot.x + random.Next() * 5f), spot.y + (random.Next() - .5f) * 4f),
                        Radius = spot.z * (.85f + random.Next() * .3f),
                    };
                    float vx = side * (8f + random.Next() * 12f), vy = -(4f + random.Next() * 8f) - (spot.y < 0f ? 6f : 0f);
                    puff.Velocity = new Vector2(vx, vy);
                    puff.Delay = .01f + (spot.x - 24f) / 46f * .06f + (spot.y < 0f ? .04f : 0f);
                    puff.Out = .36f + k * .03f + random.Next() * .08f;
                    puff.Blobs = new[]
                    {
                        new Vector3(0f, 0f, 1f), new Vector3(-.55f, .2f, .7f + random.Next() * .1f),
                        new Vector3(.55f, .22f, .66f + random.Next() * .1f), new Vector3((random.Next() - .5f) * .4f, -.45f, .62f),
                    };
                    puffs.Add(puff);
                }
            puffs.Sort((a, b) => a.Position.y.CompareTo(b.Position.y));
            return puffs;
        }

        private void Smoke(float age, float strength)
        {
            if (age < 0f) return;
            var live = new List<(Vector2 at, float radius, Vector3[] blobs, float alpha)>();
            foreach (Puff puff in Puffs())
            {
                float a = age - puff.Delay;
                if (a < 0f) continue;
                float grow = 1f - Mathf.Pow(1f - Clip(a / .2f), 3f);
                float pop = grow + Mathf.Sin(Clip(a / .2f) * Mathf.PI) * .12f;
                float dissolve = Clip((age - puff.Out) / .5f);              // dissolve by shrinking, cel-style
                float radius = puff.Radius * pop * (1f - dissolve * .85f);
                if (radius < .6f) continue;
                live.Add((puff.Position + puff.Velocity * a + new Vector2(0f, -a * a * 6f), radius, puff.Blobs,
                    1f - Clip((dissolve - .6f) / .4f)));
            }

            // The smoke shader keeps the first tone drawn on a pixel, so the tones go topmost first.
            void Pass(Color color, float dx, float dy, float scale, bool upperOnly)
            {
                foreach (var puff in live)
                    foreach (Vector3 blob in puff.blobs)
                    {
                        if (upperOnly && blob.y > 0f) continue;
                        smoke.Circle(puff.at + new Vector2(blob.x + dx, blob.y + dy) * puff.radius, puff.radius * blob.z * scale,
                            WithAlpha(color, SmokeOpacity * puff.alpha));
                    }
            }
            Pass(Light, -.16f, -.3f, .56f, true);
            Pass(Tone, -.08f, -.16f, .8f, false);
            Pass(Shadow, 0f, 0f, 1f, false);
            Pass(Ink, 0f, 0f, 1.08f, false);

            float light = Mathf.Max(strength, Fade(age, .1f, .45f) * .6f);
            if (light <= 0f) return;
            foreach (var puff in live)
            {
                float side = puff.at.x > 0f ? -1f : 1f;
                rim.Circle(puff.at + new Vector2(side * .34f * puff.radius, -.28f * puff.radius), puff.radius * .42f,
                    WithAlpha(Rim, puff.alpha * light * .38f * SmokeOpacity));
            }
        }

        private void Sparks(float age)
        {
            if (age < 0f || age > .55f) return;
            var random = new PreviewRng(seed * 17 + 1);
            for (int i = 0; i < 16; i++)
            {
                float angle = -Mathf.PI * (.08f + random.Next() * .84f), speed = 110f + random.Next() * 170f;
                float life = .25f + random.Next() * .25f, u = age / life;
                if (u > 1f)
                {
                    random.Next();
                    continue;
                }
                var at = new Vector2(Mathf.Cos(angle) * speed * age,
                    -6f + Mathf.Sin(angle) * speed * age * .75f + 260f * age * age);
                var velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed * .75f + 520f * age);
                Vector2 tail = at - velocity.normalized * (7f * (1f - u));
                glow.Polyline(new[] { at, tail }, 2.6f * (1f - u) + .6f, WithAlpha(Mid, 1f - u));
            }
        }

        private void Residue(float age)
        {
            if (age < .18f || age > 1f) return;
            int frame = Mathf.FloorToInt(age * 20f);
            float a = Fade(age, .6f, 1f);
            var points = new Vector2[5];
            for (int i = 0; i < 3; i++)
            {
                var random = new PreviewRng(seed * 7 + frame * 13 + i);
                if (random.Next() < .35f) continue;
                Vector2 at = new((random.Next() - .5f) * 44f, -14f + (random.Next() - .5f) * 30f);
                points[0] = at;
                float angle = random.Next() * Mathf.PI * 2f;
                for (int k = 1; k <= 4; k++)
                {
                    at.x += Mathf.Cos(angle + (random.Next() - .5f) * 2f) * 5f;
                    at.y += Mathf.Sin(angle + (random.Next() - .5f) * 2f) * 5f;
                    points[k] = at;
                }
                glow.Polyline(points, 5f, WithAlpha(Glow, .5f * a));
                core.Polyline(points, 1.4f, WithAlpha(White, a));
            }
        }

        // ---------- bolt geometry (same generator as the preview) ----------
        private sealed class Branch
        {
            public List<Vector2> Points;
            public List<float> Widths;
        }

        private sealed class Bolt
        {
            public Branch Main;
            public readonly List<Branch> Branches = new(), Roots = new();
        }

        private Bolt ShapeFor(int variant)
        {
            var anchor = new PreviewRng(seed * 977 + 11);
            var random = new PreviewRng(seed * 977 + variant * 131 + 5);
            Vector2 top = new((anchor.Next() - .5f) * 90f, -(topDistance + 30f));
            List<Vector2> control = Trunk(ref anchor, top, new Vector2(0f, -2f), 9, 30f, true);
            for (int i = 1; i < control.Count - 1; i++)
                control[i] = new Vector2(control[i].x + (random.Next() - .5f) * 7f, control[i].y);
            List<Vector2> main = Roughen(ref random, control, .17f, 2);
            var bolt = new Bolt { Main = new Branch { Points = main, Widths = Widths(ref random, main, 4.5f, 15f) } };

            int branches = 3 + Mathf.FloorToInt(random.Next() * 3f);
            for (int i = 0; i < branches; i++)
            {
                Vector2 from = main[Mathf.FloorToInt(Mix(.18f, .72f, random.Next()) * main.Count)];
                float side = random.Next() < .5f ? -1f : 1f;
                float angle = Mathf.PI / 2f + side * (.4f + random.Next() * .5f), length = 26f + random.Next() * 50f;
                List<Vector2> points = Roughen(ref random, Trunk(ref random, from,
                    from + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * length, 4, length * .16f, false), .15f, 1);
                bolt.Branches.Add(new Branch { Points = points, Widths = Widths(ref random, points, 4f, 1.4f) });
                if (random.Next() < .55f)
                {
                    Vector2 fork = points[1 + Mathf.FloorToInt(random.Next() * (points.Count - 2))];
                    float forkAngle = angle + side * (.4f + random.Next() * .5f), forkLength = length * .45f;
                    List<Vector2> twig = Roughen(ref random, Trunk(ref random, fork,
                        fork + new Vector2(Mathf.Cos(forkAngle), Mathf.Sin(forkAngle)) * forkLength, 3, forkLength * .2f,
                        false), .15f, 1);
                    bolt.Branches.Add(new Branch { Points = twig, Widths = Widths(ref random, twig, 1.8f, .8f) });
                }
            }

            // Roots that grab the ground on both sides of the target.
            int roots = 3 + Mathf.FloorToInt(random.Next() * 2f);
            for (int i = 0; i < roots; i++)
            {
                Vector2 from = main[Mathf.FloorToInt(Mix(.8f, .92f, random.Next()) * main.Count)];
                float side = i % 2 == 1 ? 1f : -1f;
                var ground = new Vector2(side * (20f + random.Next() * 50f), (random.Next() - .4f) * 10f);
                List<Vector2> points = Roughen(ref random, Trunk(ref random, from, ground, 3, 7f, true), .18f, 1);
                bolt.Roots.Add(new Branch { Points = points, Widths = Widths(ref random, points, 5.5f, 2f) });
            }
            return bolt;
        }

        private static List<Vector2> Trunk(ref PreviewRng random, Vector2 a, Vector2 b, int segments, float amplitude,
            bool pin)
        {
            Vector2 delta = b - a;
            float length = delta.magnitude;
            Vector2 normal = new(-delta.y / length, delta.x / length);
            var points = new List<Vector2> { a };
            float drift = 0f;
            for (int i = 1; i < segments; i++)
            {
                float u = (i + (random.Next() - .5f) * .55f) / segments;
                float swing = (random.Next() - .5f) * 2f * amplitude;
                drift = drift * .3f + swing * (random.Next() < .3f ? 1.8f : 1f);      // occasional hard kink
                float hold = pin ? Mathf.Min(1f, (1f - u) * 3.2f) : 1f;
                points.Add(a + delta * u + normal * (drift * hold));
            }
            points.Add(b);
            return points;
        }

        private static List<Vector2> Roughen(ref PreviewRng random, List<Vector2> points, float amount, int levels)
        {
            for (int level = 0; level < levels; level++, amount *= .55f)
            {
                var result = new List<Vector2>(points.Count * 2) { points[0] };
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector2 a = points[i], b = points[i + 1], delta = b - a;
                    float length = Mathf.Max(.0001f, delta.magnitude);
                    float offset = (random.Next() - .5f) * 2f * length * amount;
                    result.Add((a + b) * .5f + new Vector2(-delta.y / length, delta.x / length) * offset);
                    result.Add(b);
                }
                points = result;
            }
            return points;
        }

        // Thin at the sky, fat and lumpy toward the ground, like inked anime bolts.
        private static List<float> Widths(ref PreviewRng random, List<Vector2> points, float from, float to)
        {
            var widths = new List<float>(points.Count);
            for (int i = 0; i < points.Count; i++)
                widths.Add(Mix(from, to, Mathf.Pow(i / (float)(points.Count - 1), 1.3f)) * (.7f + random.Next() * .6f));
            return widths;
        }

        private PreviewLayer[] Layers() => new[] { floor, dark, glow, core, smoke, rim, flash };

        private void OnDestroy()
        {
            foreach (PreviewLayer layer in Layers()) layer?.Release();
        }
    }
}
