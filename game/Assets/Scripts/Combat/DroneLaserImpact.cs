using UnityEngine;

namespace TrickalFanGame.Combat
{
    public sealed class DroneLaserImpact : MonoBehaviour
    {
        // Variant 2. The painted disc spans 246 pixels, matching the projectile's unit collider.
        private static Sprite shot;
        private static Sprite burst;
        private const float Diameter = 2.1f;
        private const float PeakAlpha = 0.8f;
        private const float Duration = 0.28f;
        private SpriteRenderer visual;
        private float elapsed;

        public static Sprite Shot
        {
            get
            {
                if (shot != null && burst != null) return shot;
                Texture2D sheet = Resources.Load<Texture2D>("CombatEffects/drone-laser");
                if (sheet == null) return null;
                shot = Slice(sheet, new Rect(406, 401, 352, 352), 246f);
                burst = Slice(sheet, new Rect(395, 17, 384, 384), 384f);
                return shot;
            }
        }

        private static Sprite Slice(Texture2D sheet, Rect rect, float pixelsPerUnit)
        {
            return Sprite.Create(sheet, rect, Vector2.one * 0.5f, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        public static void Play(Vector3 position, Renderer sortingSource)
        {
            if (!Application.isPlaying || Shot == null) return;
            var root = new GameObject("VFX Drone Laser Impact");
            root.transform.position = position;
            var effect = root.AddComponent<DroneLaserImpact>();
            effect.visual = CombatEffectArtwork.Renderer(root, burst, sortingSource, 2);
            effect.Draw(0f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration) Destroy(gameObject);
            else Draw(elapsed / Duration);
        }

        private void Draw(float progress)
        {
            float expansion = 1f - Mathf.Pow(1f - progress, 3f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.32f, Diameter, expansion);
            float fade = Mathf.InverseLerp(0.35f, 1f, progress);
            visual.color = new Color(1f, 1f, 1f, PeakAlpha * (1f - fade));
        }
    }
}
