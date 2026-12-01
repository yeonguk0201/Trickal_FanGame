using System.Collections.Generic;
using TrickalFanGame.Enemy;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 명치 꽂기: speed lines rush into every enemy's chest, then each is punched in turn with a blue burst, a
    // tilted ring, flying speed lines and two broken thorny crescents. Ported from the reviewed browser preview
    // (see PreviewEffectMesh for the units). The hit times match the stuns PlayerPowerEffects applies.
    public sealed class SolarPlexusEffect : MonoBehaviour
    {
        private const float HitLength = .4f;
        private const int DarkOrder = 200, GlowOrder = 240, ThornOrder = 245, FlashOrder = 260;
        private static readonly Color Glow = Rgb(50, 130, 255), Mid = Rgb(170, 215, 255);
        private static readonly Color Dusk = Rgb(6, 10, 30), FlashColor = Rgb(255, 250, 235);

        private sealed class Target
        {
            public Health Health;
            public SpriteRenderer Body;
            public float HitAt;
            public Vector3 Chest;
            public bool Shaken;
        }

        private readonly List<Target> targets = new();
        private PreviewLayer dark, glow, thorns, flash;
        private float px, time, firstHit = float.PositiveInfinity, length;
        private int seed;

        // hits: each enemy with the time after the cast its punch lands.
        public static SolarPlexusEffect Play(GameObject owner, IEnumerable<(Health enemy, float hitAt)> hits)
        {
            if (owner == null) return null;
            var root = new GameObject("Solar plexus strike") { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            Camera camera = Camera.main;
            root.transform.position = camera != null
                ? new Vector3(camera.transform.position.x, camera.transform.position.y, owner.transform.position.z)
                : owner.transform.position;
            var effect = root.AddComponent<SolarPlexusEffect>();
            foreach ((Health enemy, float hitAt) in hits)
            {
                if (enemy == null) continue;
                FindBody(enemy, out SpriteRenderer body);
                effect.targets.Add(new Target { Health = enemy, Body = body, HitAt = hitAt });
                effect.firstHit = Mathf.Min(effect.firstHit, hitAt);
                effect.length = Mathf.Max(effect.length, hitAt + HitLength);
            }
            effect.Setup();
            return effect;
        }

        public void Cancel() => CombatEffectArtwork.Release(gameObject);

#if UNITY_EDITOR
        public void RenderPreviewAt(float seconds)
        {
            time = seconds;
            gameObject.SetActive(seconds < length);
            if (!gameObject.activeSelf) return;
            Track();
            Render();
        }
#endif

        private static void FindBody(Health enemy, out SpriteRenderer body)
        {
            var boss = enemy.GetComponent<BossMovementAnimator>();
            body = boss != null ? boss.Artwork : null;
            if (body == null) body = enemy.GetComponentInChildren<SpriteRenderer>();
        }

        private void Setup()
        {
            px = PixelSize();
            seed = Random.Range(1, 9999);
            if (targets.Count == 0) firstHit = 0f;
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            dark = new PreviewLayer(this, "Darkening", alpha, DarkOrder, px);
            glow = new PreviewLayer(this, "Glow", additive, GlowOrder, px);
            thorns = new PreviewLayer(this, "Thorn crescents", alpha, ThornOrder, px);
            flash = new PreviewLayer(this, "Flash", alpha, FlashOrder, px);
            Track();
            Render();
        }

        private void Update()
        {
            time += Time.deltaTime;
            if (time >= Mathf.Max(length, firstHit + .4f))
            {
                CombatEffectArtwork.Release(gameObject);
                return;
            }
            Track();
            Render();
        }

        // Chests follow their enemy until the punch lands, then stay where it landed.
        private void Track()
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (time < target.HitAt || target.Chest == Vector3.zero)
                {
                    if (target.Health != null)
                        target.Chest = target.Body != null && target.Body.sprite != null
                            ? target.Body.bounds.center
                            : target.Health.transform.position + Vector3.up * .4f;
                }
                if (time >= target.HitAt && !target.Shaken)
                {
                    target.Shaken = true;
                    if (Application.isPlaying)
                        CameraShake.Play((Mathf.Approximately(target.HitAt, firstHit) ? 9f : 5f) * px, .22f);
                }
            }
        }

        private Vector2 ToPreview(Vector3 world)
        {
            Vector3 local = world - transform.position;
            return new Vector2(local.x / px, -local.y / px);
        }

        private void Render()
        {
            foreach (PreviewLayer layer in Layers()) layer.Clear();
            float age = time - firstHit;
            dark.Screen(WithAlpha(Dusk, time < firstHit ? Ease(time / Mathf.Max(.01f, firstHit)) * .3f : .3f * Fade(age, .12f, .4f)));
            for (int i = 0; i < targets.Count; i++)
            {
                Vector2 chest = ToPreview(targets[i].Chest);
                float hit = time - targets[i].HitAt;
                if (time < firstHit) InwardLines(chest, time, seed * 23 + i, firstHit);
                float tilt = (new PreviewRng(seed * 13 + i).Next() - .5f) * 1.1f;
                TiltRing(glow, chest, hit, .3f, 8f, 52f, .3f, tilt, 2.6f, tilt * 2f + .6f, Glow, Mid);
                Starburst(glow, chest, hit, seed * 5 + i, 18, 58f, .2f, .95f, 1f, Glow, Mid);
                SpeedLines(chest, hit, seed * 9 + i);
                ThornArcs(chest, hit - .015f, seed * 17 + i);
            }
            if (age >= 0f) flash.Screen(WithAlpha(FlashColor, .28f * Fade(age, 0f, .05f)));
            foreach (PreviewLayer layer in Layers()) layer.Upload();
        }

        private void InwardLines(Vector2 at, float t, int lineSeed, float life)
        {
            float u = Clip(t / Mathf.Max(.01f, life));
            if (u >= 1f) return;
            var random = new PreviewRng(lineSeed);
            for (int i = 0; i < 9; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f, far = 70f * (.7f + random.Next() * .3f);
                float head = Mix(far, 6f, Ease(u)), tail = Mathf.Min(far * 1.2f, head + 34f * (1f - u * .6f));
                glow.Spike(at, angle, tail, head, 1.2f, 1f, WithAlpha(i % 2 == 1 ? Mid : White, .85f * Clip(u * 4f)));
            }
        }

        private void SpeedLines(Vector2 at, float age, int lineSeed)
        {
            const float life = .17f;
            if (age < 0f || age > life) return;
            float u = age / life;
            var random = new PreviewRng(lineSeed);
            for (int i = 0; i < 10; i++)
            {
                float angle = random.Next() * Mathf.PI * 2f, reach = 70f * (.5f + random.Next() * .5f);
                float start = 16f + reach * u * .9f, width = (.8f + random.Next() * 1.2f) * (1f - u);
                glow.Spike(at, angle, start, start + reach * (1f - u * .5f), width, 1f,
                    WithAlpha(i % 2 == 1 ? Mid : White, (1f - u) * .9f));
            }
        }

        // Two broken crescents with thorns, pushed outward from the punch (reference: thorny impact ring).
        private void ThornArcs(Vector2 at, float age, int thornSeed)
        {
            const float life = .32f, thick = 5.5f, thorn = 15f;
            if (age < 0f || age > life) return;
            float u = age / life, radius = Mix(14f, 44f, Ease(u)), a = Fade(u, .4f, 1f), depth = thick * (1f - u * .55f);
            var random = new PreviewRng(thornSeed);
            Vector2 Point(float angle, float distance) => at + new Vector2(Mathf.Cos(angle) * distance,
                Mathf.Sin(angle) * distance * .86f);
            Color white = WithAlpha(White, a), halo = WithAlpha(Glow, .45f * a);
            var outer = new List<Vector2>(9);
            var inner = new List<Vector2>(9);
            var haloOuter = new List<Vector2>(9);
            var haloInner = new List<Vector2>(9);
            float first = random.Next() * Mathf.PI * 2f;
            float second = first + Mathf.PI + (random.Next() - .5f) * .7f;
            foreach (float center in new[] { first, second })
            {
                float span = 1.7f + random.Next() * .6f, direction = random.Next() < .5f ? -1f : 1f;
                float from = center - span / 2f;
                while (from < center + span / 2f)
                {
                    float piece = .5f + random.Next() * .55f, to = Mathf.Min(center + span / 2f, from + piece);
                    float turn = direction * u * .18f, reach = radius * (1f + (random.Next() - .5f) * .12f);
                    outer.Clear();
                    inner.Clear();
                    haloOuter.Clear();
                    haloInner.Clear();
                    for (int i = 0; i <= 8; i++)
                    {
                        float v = i / 8f, angle = Mix(from, to, v) + turn, bulge = depth * Mathf.Sin(Mathf.PI * v);
                        outer.Add(Point(angle, reach + bulge));
                        inner.Add(Point(angle, reach - bulge * .25f));
                        haloOuter.Add(Point(angle, reach + bulge + 3f));
                        haloInner.Add(Point(angle, reach - bulge * .25f - 3f));
                    }
                    glow.Strip(haloOuter, haloInner, halo);
                    thorns.Strip(outer, inner, white);

                    int count = 1 + Mathf.FloorToInt(random.Next() * 3f);
                    for (int k = 0; k < count; k++)
                    {
                        float angle = Mix(from, to, .15f + random.Next() * .7f) + turn;
                        float outward = random.Next() < .7f ? 1f : -1f;
                        float spike = thorn * (.5f + random.Next() * .8f) * (1f - u * .4f), lean = (random.Next() - .5f) * 1.3f;
                        Vector2 baseDirection = new(Mathf.Cos(angle), Mathf.Sin(angle));
                        Vector2 root = baseDirection * reach;
                        float tipAngle = angle + lean * .5f;
                        Vector2 tip = root + new Vector2(Mathf.Cos(tipAngle), Mathf.Sin(tipAngle)) * (spike * outward);
                        Vector2 side = new Vector2(-baseDirection.y, baseDirection.x) * 1.8f;
                        Vector2 Flat(Vector2 p) => at + new Vector2(p.x, p.y * .86f);
                        glow.Triangle(Flat(root + side * 2f), Flat(tip + (tip - root).normalized * 2f), Flat(root - side * 2f), halo);
                        thorns.Triangle(Flat(root + side), Flat(tip), Flat(root - side), white);
                    }
                    from = to + .05f + random.Next() * .08f;
                }
            }
        }

        private PreviewLayer[] Layers() => new[] { dark, glow, thorns, flash };

        private void OnDestroy()
        {
            foreach (PreviewLayer layer in Layers()) layer?.Release();
        }
    }
}
