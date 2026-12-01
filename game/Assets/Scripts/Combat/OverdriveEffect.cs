using UnityEngine;
using UnityEngine.SceneManagement;
using static TrickalFanGame.Combat.PreviewMath;

namespace TrickalFanGame.Combat
{
    // 급발진: a scarlet burst on activation, then a translucent streak disk spreading from the feet, a glowing
    // aura with rising flames, and long red afterimages while moving. Ported from the reviewed browser preview
    // (see PreviewEffectMesh for the units). Normal blending keeps the scarlet from washing to yellow on grass.
    public sealed class OverdriveEffect : MonoBehaviour
    {
        public const int GhostCount = 7;
        public const float GhostInterval = .045f;
        public const float GhostLifetime = .33f;
        private const float SigilOpacity = .7f;
        private const int FloorOrder = -50;
        private static readonly Color Glow = Rgb(235, 45, 30), Mid = Rgb(255, 120, 60), Hot = Rgb(255, 214, 150);
        private static readonly Color AuraColor = Rgb(255, 90, 45), GhostColor = Rgb(240, 50, 35);
        private static readonly float[] AuraScales = { 1.06f, 1.12f, 1.18f };
        private static readonly float[] AuraShares = { .45f, .3f, .18f };
        private static Material ghostMaterial, auraMaterial;

        private SpriteRenderer body;
        private PreviewLayer sigil, flames, burst, flash;
        private readonly SpriteRenderer[] ghosts = new SpriteRenderer[GhostCount];
        private readonly float[] ghostTimes = new float[GhostCount];
        private readonly SpriteRenderer[] aura = new SpriteRenderer[3];
        private float px, age, nextGhost;
        private int ghostIndex, seed;

        public static OverdriveEffect Begin(GameObject owner, SpriteRenderer body)
        {
            if (owner == null || body == null) return null;
            var root = new GameObject("Overdrive") { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            var effect = root.AddComponent<OverdriveEffect>();
            effect.body = body;
            effect.Setup();
            return effect;
        }

        private void Setup()
        {
            px = PixelSize();
            seed = Random.Range(1, 9999);
            for (int i = 0; i < GhostCount; i++) ghostTimes[i] = float.NegativeInfinity;
            Material alpha = CombatEffectArtwork.Material("PowerEffectShapes");
            Material additive = CombatEffectArtwork.Material("PowerEffectAdditive") ?? alpha;
            sigil = new PreviewLayer(this, "Spreading disk", alpha, FloorOrder, px);
            flames = new PreviewLayer(this, "Aura flames", alpha, 0, px);
            burst = new PreviewLayer(this, "Activation burst", additive, 0, px);
            flash = new PreviewLayer(this, "Flash", alpha, 260, px);
            for (int i = 0; i < aura.Length; i++) aura[i] = CreateCopy("Overdrive aura", Silhouette(ref auraMaterial, 1f));
            if (Application.isPlaying) CameraShake.Play(5f * px, .25f);
        }

        private static Material Silhouette(ref Material cached, float tint)
        {
            if (cached != null) return cached;
            Shader shader = Resources.Load<Shader>("CombatEffects/PowerEffectSilhouette");
            if (shader == null) return null;
            cached = new Material(shader) { name = "Overdrive silhouette " + tint };
            cached.SetFloat("_Tint", tint);
            return cached;
        }

        private SpriteRenderer CreateCopy(string label, Material material)
        {
            // Copies stay out of the effect root, which follows the player, so afterimages keep their place.
            var copy = new GameObject(label) { layer = gameObject.layer };
            SceneManager.MoveGameObjectToScene(copy, gameObject.scene);
            SpriteRenderer renderer = CombatEffectArtwork.Renderer(copy, null, body, 0);
            if (material != null) renderer.sharedMaterial = material;
            renderer.enabled = false;
            return renderer;
        }

        // remaining: seconds of 급발진 left. movement: how far the player moved this frame.
        public void Render(float remaining, Vector3 movement)
        {
            age += Time.deltaTime;
            DrawFrame(remaining, movement);
        }

#if UNITY_EDITOR
        public void RenderPreviewAt(float seconds, float duration)
        {
            age = seconds;
            DrawFrame(Mathf.Max(0f, duration - seconds), Vector3.zero);
        }
#endif

        private void DrawFrame(float remaining, Vector3 movement)
        {
            if (body == null) return;
            bool visible = body.enabled && body.sprite != null;
            Bounds bounds = body.bounds;
            transform.position = SpriteFeet(body);
            float strength = Clip(age / .12f) * Clip(remaining / .2f);
            int order = body.sortingOrder;
            flames.Order = order - 1;
            burst.Order = order + 5;

            foreach (PreviewLayer layer in Layers()) layer.Clear();
            if (visible)
            {
                Sigil(strength * SigilOpacity);
                Flames(strength, bounds.size.y / px);
                Starburst(burst, new Vector2(0f, -20f), age, seed * 7 + 1, 16, 70f, .24f, .8f, 1f, Glow, Mid);
                TiltRing(burst, Vector2.zero, age, .35f, 10f, 70f, .32f, 0f, 3f, -.8f, Glow, Mid);
                flash.Screen(WithAlpha(Rgb(255, 250, 235), .22f * Fade(age, 0f, .06f)));
            }
            foreach (PreviewLayer layer in Layers()) layer.Upload();

            float pulse = (.55f + .15f * Mathf.Sin(age * 18f)) * strength;
            for (int i = 0; i < aura.Length; i++)
            {
                Copy(aura[i], body.transform.position, AuraScales[i], order - 2);
                aura[i].enabled = visible;
                aura[i].color = WithAlpha(AuraColor, pulse * AuraShares[i]);
            }
            UpdateGhosts(visible, movement, order);
        }

        private void UpdateGhosts(bool visible, Vector3 movement, int order)
        {
            float now = Time.time;
            if (visible && Time.deltaTime > 0f && movement.sqrMagnitude > .00001f && now >= nextGhost)
            {
                SpriteRenderer ghost = ghosts[ghostIndex] ??= CreateCopy("Overdrive afterimage",
                    Silhouette(ref ghostMaterial, .8f));
                Copy(ghost, body.transform.position, 1f, order - 3);
                ghostTimes[ghostIndex] = now;
                ghostIndex = (ghostIndex + 1) % GhostCount;
                nextGhost = now + GhostInterval;
            }
            for (int i = 0; i < GhostCount; i++)
            {
                if (ghosts[i] == null) continue;
                float left = 1f - Clip((now - ghostTimes[i]) / GhostLifetime);
                ghosts[i].enabled = left > 0f;
                ghosts[i].color = WithAlpha(GhostColor, .75f * left);
            }
        }

        private void Copy(SpriteRenderer copy, Vector3 position, float scale, int order)
        {
            copy.sprite = body.sprite;
            copy.flipX = body.flipX;
            copy.flipY = body.flipY;
            copy.sortingLayerID = body.sortingLayerID;
            copy.sortingOrder = order;
            copy.transform.SetPositionAndRotation(position, body.transform.rotation);
            copy.transform.localScale = body.transform.lossyScale * scale;
        }

        // Streaks born near the feet that keep running outward (reference: radial streak disk).
        private void Sigil(float strength)
        {
            if (strength <= 0f) return;
            const float flat = .34f;
            sigil.Radial(Vector2.zero, 46f, flat, WithAlpha(Glow, 0f), WithAlpha(Glow, .3f * strength), .45f,
                WithAlpha(Glow, 0f));
            for (int i = 0; i < 44; i++)
            {
                var random = new PreviewRng(seed * 3 + i * 977);
                float angle = i / 44f * Mathf.PI * 2f + (random.Next() - .5f) * .12f;
                float rate = 1.6f + random.Next() * .8f, offset = random.Next();
                float u = Mathf.Repeat(age * rate + offset, 1f);
                float inner = Mix(9f, 30f, u), outer = inner + Mix(6f, 22f, Mathf.Sin(u * Mathf.PI));
                float width = (1.2f + random.Next() * 2f) * (1f - u * .5f);
                bool bright = random.Next() < .35f;
                float alpha = Clip(u / .15f) * (1f - Clip((u - .55f) / .45f)) * strength;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                // The disk lies on the floor: flatten the streak, not its width.
                Vector2 Floor(Vector2 p) => new(p.x, p.y * flat);
                Vector2 a = Floor(direction * inner), b = Floor(direction * outer), mid = (a + b) * .5f;
                Vector2 side = new Vector2(-(b - a).y, (b - a).x).normalized;
                sigil.Quad(a, mid + side * width * 2.4f, b, mid - side * width * 2.4f, WithAlpha(Glow, .55f * alpha));
                sigil.Quad(a, mid + side * width, b, mid - side * width, WithAlpha(bright ? Hot : Mid, .95f * alpha));
            }
        }

        // Licks of light rising off both sides of the body, behind the sprite.
        private void Flames(float strength, float height)
        {
            if (strength <= 0f) return;
            float reach = Mathf.Max(24f, height * .72f);
            for (int i = 0; i < 12; i++)
            {
                var random = new PreviewRng(seed * 5 + i);
                float life = .35f + random.Next() * .25f;
                float u = Mathf.Repeat(age + random.Next() * life, life) / life;
                float side = i % 2 == 1 ? 1f : -1f;
                float x = side * (9f + random.Next() * 11f) * (1f - u * .3f);
                float y = -4f - random.Next() * reach - u * 22f;
                float length = 10f + random.Next() * 12f;
                flames.Polygon(new Vector2(x, y), 0f,
                    WithAlpha(i % 3 != 0 ? Mid : Hot, strength * Mathf.Sin(u * Mathf.PI) * .85f),
                    new Vector2(0f, -length), new Vector2(1.6f, -length * .35f), Vector2.zero,
                    new Vector2(-1.6f, -length * .35f));
            }
        }

        private PreviewLayer[] Layers() => new[] { sigil, flames, burst, flash };

        private void OnDestroy()
        {
            foreach (PreviewLayer layer in Layers()) layer?.Release();
            foreach (SpriteRenderer ghost in ghosts)
                if (ghost != null) CombatEffectArtwork.Release(ghost.gameObject);
            foreach (SpriteRenderer copy in aura)
                if (copy != null) CombatEffectArtwork.Release(copy.gameObject);
        }
    }
}
