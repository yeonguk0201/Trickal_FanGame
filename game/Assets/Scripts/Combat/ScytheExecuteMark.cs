using TrickalFanGame.Enemy;
using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Visual only: when 림의 낫 executes an enemy, the scythe's own artwork pops in over that enemy's head, smaller
    // than the enemy, swings down a little, then rises and fades. It stands on its own in the world, because the
    // enemy is removed the moment it dies (its defeat picture flies off separately). Health spawns it; the execution
    // rule stays in PlayerStats.Executes. Deterministic: never consumes UnityEngine.Random.
    [DisallowMultipleComponent]
    public sealed class ScytheExecuteMark : MonoBehaviour
    {
        public const string ObjectName = "VFX scythe execute mark";
        public const string IconArtwork = "UserArtwork/artifact-rim-scythe";
        // The scythe's square artwork side as a share of the enemy drawing's width, kept within the bounds below so
        // a tiny enemy still shows it and a big one does not get a huge one.
        public const float WidthShare = 0.55f;
        public const float MinSide = 0.45f;
        public const float MaxSide = 1.1f;
        // Gap between the head and the artwork's bottom, as a share of the artwork side.
        public const float GapShare = 0.05f;
        public const float FallbackHeight = 0.6f;

        public const float PopSeconds = 0.12f;
        public const float HoldUntil = 0.5f;
        public const float Lifetime = 0.85f;
        public const float PopScale = 1.35f;
        public const float SwingDegrees = 28f;
        public const float Rise = 0.3f;

        private SpriteRenderer icon;
        private Vector3 anchor;
        private float startedAt;
        private bool runtime;

        public SpriteRenderer Icon => icon;
        // The artwork's square side in world units.
        public float Side { get; private set; }
        public float Opacity { get; private set; }
        // Top of the enemy's drawing in world space when it was executed.
        public float HeadY { get; private set; }

        // Called by Health on the hit that executes. Also the verifier's entry point outside Play Mode, where
        // nothing moves until RenderAt is called.
        public static ScytheExecuteMark Spawn(Health target)
        {
            if (target == null) return null;
            Sprite scythe = Resources.Load<Sprite>(IconArtwork);
            if (scythe == null) return null;

            SpriteRenderer body = EnemyDefeatAnimation.FindBody(target.gameObject);
            Bounds bounds = body != null && body.sprite != null
                ? body.bounds
                : new Bounds(target.transform.position + Vector3.up * FallbackHeight * 0.5f,
                    new Vector3(FallbackHeight, FallbackHeight, 0f));
            float side = Mathf.Clamp(bounds.size.x * WidthShare, MinSide, MaxSide);
            // Never wider than the enemy itself.
            if (bounds.size.x > 0.01f) side = Mathf.Min(side, bounds.size.x * 0.9f);

            var owner = new GameObject(ObjectName);
            ScytheExecuteMark mark = owner.AddComponent<ScytheExecuteMark>();
            mark.Side = side;
            mark.HeadY = bounds.max.y;
            mark.anchor = new Vector3(bounds.center.x, bounds.max.y + side * (0.5f + GapShare), 0f);
            owner.transform.position = mark.anchor;

            var iconObject = new GameObject("Scythe");
            iconObject.transform.SetParent(owner.transform, false);
            mark.icon = iconObject.AddComponent<SpriteRenderer>();
            mark.icon.sprite = scythe;
            if (body != null)
            {
                mark.icon.sortingLayerID = body.sortingLayerID;
                mark.icon.sortingOrder = body.sortingOrder + 20;
            }

            mark.runtime = Application.isPlaying;
            mark.startedAt = Application.isPlaying ? Time.time : 0f;
            mark.RenderAt(0f);
            return mark;
        }

        // Pops in big and settles, swinging down from a raised angle; holds; then rises and fades.
        public static float OpacityAt(float elapsed)
        {
            if (elapsed < 0f || elapsed >= Lifetime) return 0f;
            if (elapsed < PopSeconds) return Mathf.SmoothStep(0f, 1f, elapsed / PopSeconds);
            if (elapsed <= HoldUntil) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (elapsed - HoldUntil) / (Lifetime - HoldUntil));
        }

        public void RenderAt(float elapsed)
        {
            if (icon == null) return;
            Opacity = OpacityAt(elapsed);
            icon.enabled = Opacity > 0.001f;
            if (!icon.enabled) return;
            float pop = Mathf.Clamp01(elapsed / PopSeconds);
            float ease = 1f - (1f - pop) * (1f - pop);
            float scale = Mathf.Lerp(PopScale, 1f, ease);
            float fade = Mathf.Clamp01((elapsed - HoldUntil) / (Lifetime - HoldUntil));
            transform.position = anchor + Vector3.up * (Rise * fade * fade);
            transform.rotation = Quaternion.Euler(0f, 0f, SwingDegrees * (1f - ease));
            Vector2 spriteSize = icon.sprite.bounds.size;
            icon.transform.localScale = new Vector3(Side * scale / spriteSize.x, Side * scale / spriteSize.y, 1f);
            icon.color = new Color(1f, 1f, 1f, Opacity);
        }

        private void LateUpdate()
        {
            if (!runtime) return;
            float elapsed = Time.time - startedAt;
            if (elapsed >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }
            RenderAt(elapsed);
        }
    }
}
