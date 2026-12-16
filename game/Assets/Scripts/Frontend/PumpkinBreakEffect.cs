using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // All nine frames use the intact sprite's canvas. The obstacle stops blocking immediately.
    public sealed class PumpkinBreakEffect : MonoBehaviour
    {
        public const string VariantId = "pumpkin";
        public const string IntactArtworkId = "obstacle-" + VariantId;
        public static readonly string[] FrameIds =
        {
            IntactArtworkId + "-break-01", IntactArtworkId + "-break-02",
            IntactArtworkId + "-break-03", IntactArtworkId + "-break-04",
            IntactArtworkId + "-break-05", IntactArtworkId + "-break-06",
            IntactArtworkId + "-break-07", IntactArtworkId + "-break-08",
            IntactArtworkId + "-break-09",
        };
        // Cumulative frame ends in seconds, matching the approved 0.50 s animation.
        private static readonly float[] FrameEnds = { 0.06f, 0.11f, 0.16f, 0.21f, 0.27f, 0.32f, 0.37f, 0.43f, 0.50f };
        // The pieces stay fully visible this long after they land, then fade.
        public const float HoldAfterLastFrame = 0.5f;
        public const float FadeDuration = 0.35f;
        public static float FadeStartsAt => FrameEnds[FrameEnds.Length - 1] + HoldAfterLastFrame;
        public static float Duration => FadeStartsAt + FadeDuration;

        private SpriteRenderer visual;
        private float width;
        private float age;
        public SpriteRenderer Visual => visual;

        public static Sprite Frame(int index, float width) => FairyKingdomArtwork.Catalog != null
            ? FairyKingdomArtwork.Catalog.FitOnCanvasOf(FrameIds[Mathf.Clamp(index, 0, FrameIds.Length - 1)],
                IntactArtworkId, width)
            : null;

        public static int FrameAt(float elapsed)
        {
            for (int i = 0; i < FrameEnds.Length - 1; i++)
                if (elapsed < FrameEnds[i]) return i;
            return FrameIds.Length - 1;
        }

        public static float AlphaAt(float elapsed)
        {
            if (elapsed >= Duration) return 0f;
            float fade = Mathf.Clamp01((elapsed - FadeStartsAt) / FadeDuration);
            return 1f - fade * fade * (3f - 2f * fade);
        }

        // source: the intact pumpkin's drawing, whose place, scale, sorting and material the pieces keep. width: the
        // width its intact sprite was fitted to.
        public static PumpkinBreakEffect Create(SpriteRenderer source, float width)
        {
            if (source == null || Frame(0, width) == null) return null;
            Transform obstacle = source.transform;
            while (obstacle != null && obstacle.GetComponent<DestructibleObstacle>() == null)
                obstacle = obstacle.parent;
            Transform room = obstacle != null ? obstacle.parent : source.transform.parent;
            var effectObject = new GameObject("Pumpkin break") { layer = source.gameObject.layer };
            effectObject.transform.SetParent(room, false);
            effectObject.transform.position = source.transform.position;
            Vector3 scale = source.transform.lossyScale;
            if (room != null)
            {
                Vector3 parent = room.lossyScale;
                scale = new Vector3(scale.x / parent.x, scale.y / parent.y, scale.z / parent.z);
            }
            effectObject.transform.localScale = scale;

            var effect = effectObject.AddComponent<PumpkinBreakEffect>();
            effect.width = width;
            effect.visual = effectObject.AddComponent<SpriteRenderer>();
            effect.visual.flipX = source.flipX;
            effect.visual.sharedMaterial = source.sharedMaterial;
            effect.visual.sortingLayerID = source.sortingLayerID;
            effect.visual.sortingOrder = source.sortingOrder;
            effect.RenderAt(0f);
            return effect;
        }

        public void RenderAt(float elapsed)
        {
            visual.sprite = Frame(FrameAt(elapsed), width);
            visual.color = new Color(1f, 1f, 1f, AlphaAt(elapsed));
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= Duration) { Destroy(gameObject); return; }
            RenderAt(age);
        }
    }
}
