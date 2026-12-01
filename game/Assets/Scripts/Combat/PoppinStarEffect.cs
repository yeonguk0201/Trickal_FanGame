using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 팝핀 스타: the meteor falling on the room center, the landing burst and the room-wide shockwave.
    // Shapes and timings follow the reviewed browser preview; see PreviewEffectMesh for the units.
    public sealed class PoppinStarEffect : MonoBehaviour
    {
        public const float ImpactSeconds = 1.25f;
        private const float WaveSeconds = .6f;
        private const float WaveSquash = .5f;
        private const float WaveStart = 30f;
        private const int FloorOrder = -50, DarkOrder = 200, LowGlowOrder = 210, EruptionOrder = 220,
            MeteorOrder = 230, HighGlowOrder = 240, ShardOrder = 245, FlashOrder = 260;
        private static readonly Vector2 MeteorStart = new(290f, -256f), MeteorEnd = new(0f, -22f);
        private static readonly Color GoldGlow = Rgb(255, 170, 40), GoldMid = Rgb(255, 232, 150);
        private static readonly Color CyanGlow = Rgb(40, 200, 220), CyanMid = Rgb(180, 255, 245);
        private static readonly Color Dusk = Rgb(18, 12, 26), Flash = Rgb(255, 250, 235);

        private PreviewLayer floor, dark, lowGlow, highGlow, shards, flash;
        private SpriteRenderer meteor, eruption;
        private Sprite[] eruptionFrames;
        private readonly List<Vector2> targets = new();
        private float px, waveReach, impactAge = -1f, nextRumble;
        private int seed;

        public static PoppinStarEffect Begin(GameObject owner, Vector3 landing, Rect room) =>
            Create(owner, landing, room, null);

        private static PoppinStarEffect Create(GameObject owner, Vector3 landing, Rect room, float? previewPixelSize)
        {
            var root = new GameObject("Poppin star") { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            root.transform.position = landing;
            var effect = root.AddComponent<PoppinStarEffect>();
            effect.Setup(room, previewPixelSize);
            return effect;
        }

        private void Setup(Rect room, float? previewPixelSize)
        {
            px = previewPixelSize ?? PixelSize();
            seed = previewPixelSize.HasValue ? 713 : Random.Range(1, 9999);
            waveReach = 560f;
            if (room.width > 0f && room.height > 0f)
            {
                // The wave runs until its ellipse has passed every corner of the room.
                waveReach = 0f;
                foreach (Vector2 corner in new[] { room.min, room.max, new Vector2(room.xMin, room.yMax),
                             new Vector2(room.xMax, room.yMin) })
                {
                    Vector2 local = ToPreview(corner);
                    waveReach = Mathf.Max(waveReach, Mathf.Sqrt(local.x * local.x +
                        local.y / WaveSquash * (local.y / WaveSquash)));
                }
                waveReach = Mathf.Max(waveReach + 20f, WaveStart + 60f);
            }

            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            floor = new PreviewLayer(this, "Floor", alpha, FloorOrder, px);
            dark = new PreviewLayer(this, "Darkening", alpha, DarkOrder, px);
            lowGlow = new PreviewLayer(this, "Cracks and reticle", additive, LowGlowOrder, px);
            highGlow = new PreviewLayer(this, "Bursts and waves", additive, HighGlowOrder, px);
            shards = new PreviewLayer(this, "Crystal shards", alpha, ShardOrder, px);
            flash = new PreviewLayer(this, "Flash", alpha, FlashOrder, px);
            meteor = CreateSprite("Meteor", MeteorOrder);
            Sprite[] meteorFrames = CombatEffectArtwork.Frames("poppin-star-meteor", 1, 1, new Vector2(.327f, .322f));
            meteor.sprite = meteorFrames.Length > 0 ? meteorFrames[0] : null;
            eruption = CreateSprite("Eruption", EruptionOrder);
            eruptionFrames = CombatEffectArtwork.Frames("poppin-star-eruption", 3, 1, new Vector2(.5f, .194f));
            eruption.enabled = false;
        }

        // progress: 0 when cast, 1 on landing. Driven by PlayerPowerEffects so a paused game holds the fall.
        public void RenderFall(float progress)
        {
            if (impactAge >= 0f) return;
            float p = Mathf.Clamp01(progress);
            ClearAll();

            floor.Ellipse(Vector2.zero, Mix(8f, 38f, p), Mix(3f, 13f, p), WithAlpha(Rgb(20, 10, 30), .45f * p));
            dark.Screen(WithAlpha(Dusk, Ease(p) * .45f));
            lowGlow.Ring(Vector2.zero, Mix(56f, 26f, Ease(p)), Mix(20f, 9f, Ease(p)), 0f, 2f,
                WithAlpha(GoldMid, .9f * Clip(p * 3f)), 48);

            var sparkle = new PreviewRng(Mathf.FloorToInt((Application.isPlaying ? Time.time : p) * 24f));
            for (int k = 1; k <= 9; k++)
            {
                float earlier = p - k * .03f;
                if (earlier < 0f) break;
                Vector2 at = MeteorAt(earlier, out _) + new Vector2(sparkle.Next() - .5f, sparkle.Next() - .5f) * 26f;
                highGlow.FourStar(at, 7f - k * .6f, sparkle.Next(), WithAlpha(Rgb(255, 246, 200), .9f - k * .09f));
            }

            if (meteor.sprite != null)
            {
                Vector2 at = MeteorAt(p, out float travel);
                meteor.enabled = true;
                meteor.transform.localPosition = ToWorld(at);
                meteor.transform.localRotation = Quaternion.Euler(0f, 0f, -(-.06f + travel * .095f) * Mathf.Rad2Deg);
                float size = Mix(170f, 260f, p * p) * px;
                CombatEffectArtwork.Size(meteor, size, size);
            }
            UploadAll();

            // The ground starts to rumble as the star closes in.
            if (Application.isPlaying && Time.time >= nextRumble)
            {
                CameraShake.Play(1.6f * p * p * px, .1f);
                nextRumble = Time.time + .07f;
            }
        }

        // Starts the landing. Every enemy flashes as the room-wide wave reaches it.
        public void Impact(IEnumerable<Vector3> enemies)
        {
            if (impactAge >= 0f) return;
            impactAge = 0f;
            SetImpactTargets(enemies);
            CameraShake.Play(12f * px, .55f);
            RenderImpact(0f);
        }

        private void SetImpactTargets(IEnumerable<Vector3> enemies)
        {
            meteor.enabled = false;
            targets.Clear();
            if (enemies != null)
                foreach (Vector3 enemy in enemies) targets.Add(ToPreview(enemy));
        }

#if UNITY_EDITOR
        public static PoppinStarEffect BeginPreview(GameObject owner, Rect room, float cameraHeight) =>
            Create(owner, Vector3.zero, room, cameraHeight / PreviewHeight);

        public void RenderPreviewAt(float time, float fallSeconds, IEnumerable<Vector3> enemies)
        {
            gameObject.SetActive(time < fallSeconds + ImpactSeconds);
            if (!gameObject.activeSelf) return;
            impactAge = -1f;
            if (time < fallSeconds)
            {
                eruption.enabled = false;
                RenderFall(time / fallSeconds);
                return;
            }
            SetImpactTargets(enemies);
            RenderImpact(time - fallSeconds);
        }
#endif

        public void Cancel() => CombatEffectArtwork.Release(gameObject);

        private void Update()
        {
            if (impactAge < 0f) return;
            impactAge += Time.deltaTime;
            if (impactAge >= ImpactSeconds)
            {
                CombatEffectArtwork.Release(gameObject);
                return;
            }
            RenderImpact(impactAge);
        }

        private void RenderImpact(float age)
        {
            ClearAll();
            dark.Screen(WithAlpha(Dusk, .45f * Fade(age, .3f, 1f)));
            flash.Screen(WithAlpha(Flash, .5f * Fade(age, 0f, .06f)));
            GroundCracks(age);

            int pose = age < .064f ? 0 : age < .29f ? 1 : 2;
            eruption.enabled = eruptionFrames.Length == 3 && age < 1.16f;
            if (eruption.enabled)
            {
                float width = pose switch
                {
                    0 => Mix(171f, 229f, Clip(age / .073f)),
                    1 => Mix(226f, 278f, Clip((age - .073f) / .22f)),
                    _ => Mix(283f, 355f, Clip((age - .29f) / .52f)),
                } * .9f * px;
                eruption.sprite = eruptionFrames[pose];
                eruption.transform.localPosition = ToWorld(new Vector2(0f, 4f));
                eruption.color = WithAlpha(White, pose == 2 ? Fade(age, .43f, .94f) : 1f);
                CombatEffectArtwork.Size(eruption, width, width);
            }

            RoomWave(age);
            TiltRing(highGlow, Vector2.zero, age, .42f, 16f, 170f, .3f, -.08f, 4f, -.6f, GoldGlow, GoldMid);
            TiltRing(highGlow, Vector2.zero, age - .06f, .4f, 10f, 120f, .3f, .1f, 3f, 2.4f, CyanGlow, CyanMid);
            Starburst(highGlow, new Vector2(0f, -14f), age, seed * 3 + 1, 26, 150f, .24f, .75f, 1.3f, GoldGlow, GoldMid);
            Starburst(highGlow, new Vector2(0f, -14f), age - .05f, seed * 3 + 2, 14, 90f, .2f, .75f, 1f, CyanGlow, CyanMid);
            CrystalShards(new Vector2(0f, -10f), age);
            for (int i = 0; i < targets.Count; i++)
                Starburst(highGlow, targets[i] + new Vector2(0f, -14f), age - WaveArrival(targets[i]), seed * 11 + i, 12, 42f,
                    .2f, 1f, 1f, CyanGlow, CyanMid);
            UploadAll();
        }

        private void RoomWave(float age)
        {
            if (age < 0f || age > WaveSeconds + .02f) return;
            float u = age / WaveSeconds;
            float radius = Mix(WaveStart, waveReach, Ease(u));
            float a = Fade(u, .55f, 1f) * Clip(age / .03f);
            highGlow.Ring(Vector2.zero, radius, radius * WaveSquash, 0f, Mix(70f, 18f, u), WithAlpha(GoldGlow, .16f * a), 96, true);
            highGlow.Ring(Vector2.zero, radius, radius * WaveSquash, 0f, Mix(22f, 6f, u), WithAlpha(GoldMid, .32f * a), 96);
            highGlow.Ring(Vector2.zero, radius, radius * WaveSquash, 0f, 3f, WithAlpha(White, .85f * a), 96);
            highGlow.Ring(Vector2.zero, radius * .86f, radius * .86f * WaveSquash, 0f, 1.5f, WithAlpha(CyanMid, .35f * a), 96);
        }

        // When the wave reaches a point: the inverse of RoomWave's radius.
        private float WaveArrival(Vector2 point)
        {
            float distance = Mathf.Sqrt(point.x * point.x + point.y / WaveSquash * (point.y / WaveSquash));
            float k = Clip((distance - WaveStart) / (waveReach - WaveStart));
            return WaveSeconds * (1f - Mathf.Pow(1f - k, 1f / 3f));
        }

        private void GroundCracks(float age)
        {
            if (age < 0f || age > 1.1f) return;
            float a = Fade(age, .35f, 1.1f);
            Color scorch = Rgb(40, 26, 14);
            floor.Radial(Vector2.zero, 70f, .42f, WithAlpha(scorch, .45f * a), WithAlpha(scorch, .22f * a), .5f,
                WithAlpha(scorch, 0f));
            var random = new PreviewRng(seed * 59 + 4);
            var points = new Vector2[5];
            for (int i = 0; i < 9; i++)
            {
                float angle = i / 9f * Mathf.PI * 2f + random.Next() * .5f;
                float length = (50f + random.Next() * 50f) * Ease(age / .07f);
                points[0] = Vector2.zero;
                for (int k = 1; k <= 4; k++)
                {
                    float distance = length * k / 4f, jitter = (random.Next() - .5f) * .6f;
                    points[k] = new Vector2(Mathf.Cos(angle + jitter) * distance,
                        Mathf.Sin(angle + jitter) * distance * .42f);
                }
                lowGlow.Polyline(points, 6f, WithAlpha(GoldGlow, .5f * a));
                lowGlow.Polyline(points, 2.2f, WithAlpha(GoldMid, a));
            }
        }

        private void CrystalShards(Vector2 at, float age)
        {
            if (age < 0f || age > .9f) return;
            var random = new PreviewRng(seed * 41 + 2);
            for (int i = 0; i < 11; i++)
            {
                float angle = -Mathf.PI * (.05f + random.Next() * .9f), speed = 120f + random.Next() * 150f;
                float life = .55f + random.Next() * .3f, size0 = 4f + random.Next() * 5f, spin = 8f + random.Next() * 10f;
                float u = age / life;
                if (u > 1f) continue;
                float flight = Mathf.Min(age, life * .7f);
                Vector2 point = at + new Vector2(Mathf.Cos(angle) * speed * flight,
                    Mathf.Sin(angle) * speed * flight * .7f + 330f * flight * flight);
                float size = size0 * (1f - Clip((u - .7f) / .3f));
                float turn = age * spin;
                shards.Polygon(point, turn, Rgb(29, 111, 122),
                    new Vector2(0f, -1.25f) * size, new Vector2(.75f, 0f) * size, new Vector2(0f, 1.25f) * size,
                    new Vector2(-.75f, 0f) * size);
                shards.Polygon(point, turn, Rgb(127, 243, 234),
                    new Vector2(0f, -1f) * size, new Vector2(.55f, 0f) * size, new Vector2(0f, 1f) * size,
                    new Vector2(-.55f, 0f) * size);
                shards.Polygon(point, turn, White, new Vector2(0f, -1f) * size, new Vector2(.3f, -.15f) * size,
                    new Vector2(-.1f, 0f) * size);
                if (Mathf.FloorToInt(age * 24f + i) % 3 == 0)
                    shards.FourStar(point, size * 1.4f, 0f, WithAlpha(Rgb(255, 251, 224), 1f - u));
            }
        }

        private static Vector2 MeteorAt(float p, out float travel)
        {
            travel = .42f * p + .58f * p * p;          // slow start, speeding up toward the ground
            return Vector2.Lerp(MeteorStart, MeteorEnd, travel);
        }

        private Vector2 ToPreview(Vector3 world)
        {
            Vector3 local = world - transform.position;
            return new Vector2(local.x / px, -local.y / px);
        }

        private Vector3 ToWorld(Vector2 preview) => new(preview.x * px, -preview.y * px, 0f);

        private SpriteRenderer CreateSprite(string label, int order)
        {
            var child = new GameObject(label) { layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            SpriteRenderer renderer = CombatEffectArtwork.Renderer(child, null, null, order);
            renderer.enabled = false;
            return renderer;
        }

        private void ClearAll()
        {
            foreach (PreviewLayer layer in new[] { floor, dark, lowGlow, highGlow, shards, flash }) layer.Clear();
        }

        private void UploadAll()
        {
            foreach (PreviewLayer layer in new[] { floor, dark, lowGlow, highGlow, shards, flash }) layer.Upload();
        }

        private void OnDestroy()
        {
            foreach (PreviewLayer layer in new[] { floor, dark, lowGlow, highGlow, shards, flash }) layer?.Release();
        }

    }
}
