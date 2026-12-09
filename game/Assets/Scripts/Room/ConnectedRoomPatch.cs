using UnityEngine;

namespace TrickalFanGame.Room
{
    // Keeps painted leaf/flower scale on resized spans, while preserving registered edge pixels.
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ConnectedRoomPatch : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer artwork;
        [SerializeField] private Vector2 textureRepeat = Vector2.one;
        [SerializeField] private float foregroundCutoff = 1f;
        [SerializeField] private Texture2D foregroundMask;
        // Continuous tiling (Ell-1 multi-cell floors): xy is the pattern phase at this quad's lower-left corner in
        // repeat units, z > 0.5 turns it on. sourceRegion is the normalized texture rect the pattern repeats.
        [SerializeField] private Vector3 tileOffset;
        [SerializeField] private Rect sourceRegion = new(0f, 0f, 1f, 1f);
        // Fade widths at the left, bottom, right and top edges (fraction of the patch); zero keeps the edge opaque.
        [SerializeField] private Vector4 edgeFade;
        private Texture2D doorBaseTexture;
        public float ForegroundCutoff => foregroundCutoff;
        public Texture2D ForegroundMask => foregroundMask;
        private MaterialPropertyBlock properties;
        private Sprite registeredSprite;

        public void RefreshSpriteRegistration()
        {
            if (artwork != null && artwork.sprite != registeredSprite) Apply();
        }

        public void Configure(SpriteRenderer renderer, Vector2 repeat, float cutoff = 1f, Texture2D mask = null)
        {
            artwork = renderer;
            textureRepeat = repeat;
            foregroundCutoff = cutoff;
            foregroundMask = mask;
            Apply();
        }

        public void ConfigureContinuous(Vector2 phase, Rect normalizedSource)
        {
            tileOffset = new Vector3(phase.x, phase.y, 1f);
            sourceRegion = normalizedSource;
            Apply();
        }

        public void ConfigureElbow(bool mirrored, bool upper, bool foreground = false)
        {
            tileOffset = new Vector3(mirrored ? 1f : 0f, upper ? 1f : 0f, foreground ? 3f : 2f);
            Apply();
        }

        public void SetEdgeFade(Vector4 widths)
        {
            edgeFade = widths;
            Apply();
        }

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        public void SetForegroundMask(Texture2D mask)
        {
            if (foregroundMask == mask) return;
            foregroundMask = mask;
            Apply();
        }

        public void SetDoorBaseTexture(Texture2D texture)
        {
            if (doorBaseTexture == texture) return;
            doorBaseTexture = texture;
            Apply();
        }

        private void Apply()
        {
            if (artwork == null) artwork = GetComponent<SpriteRenderer>();
            if (artwork == null || artwork.sprite == null) return;
            Sprite sprite = artwork.sprite;
            registeredSprite = sprite;
            Rect rect = sprite.textureRect;
            Vector2 dimensions = new Vector2(sprite.texture.width, sprite.texture.height);
            if (properties == null) properties = new MaterialPropertyBlock();
            artwork.GetPropertyBlock(properties);
            properties.SetVector("_PatchRegion", new Vector4(rect.x / dimensions.x, rect.y / dimensions.y,
                rect.width / dimensions.x, rect.height / dimensions.y));
            properties.SetVector("_TextureRepeat", new Vector4(textureRepeat.x, textureRepeat.y, 24f / rect.width, 24f / rect.height));
            properties.SetFloat("_ForegroundCutoff", foregroundCutoff);
            properties.SetFloat("_UseForegroundMask", foregroundMask != null ? 1f : 0f);
            properties.SetFloat("_UseDoorBase", doorBaseTexture != null ? 1f : 0f);
            properties.SetVector("_TileOffset", tileOffset);
            properties.SetVector("_EdgeFade", edgeFade);
            properties.SetVector("_SourceRegion", new Vector4(sourceRegion.x, sourceRegion.y, sourceRegion.width,
                sourceRegion.height));
            if (doorBaseTexture != null) properties.SetTexture("_DoorBaseTex", doorBaseTexture);
            if (foregroundMask != null) properties.SetTexture("_ForegroundMask", foregroundMask);
            artwork.SetPropertyBlock(properties);
        }
    }
}
