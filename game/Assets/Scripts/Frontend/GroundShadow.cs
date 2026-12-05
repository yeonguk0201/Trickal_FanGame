using TrickalFanGame.Combat;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // A presentation child only: never changes the body's sprite, transform, collider or damage rules.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(300)]
    public sealed class GroundShadow : MonoBehaviour
    {
        public const string ObjectName = "Ground Shadow";
        public const int FloorSortingOrder = -50; // Room floors are -100; bodies and obstacles start at 0.
        private static Sprite sharedSprite;

        [SerializeField, Min(0.01f)] private float widthMultiplier = 1f;
        [SerializeField, Range(0.05f, 1f)] private float thickness = 0.28f;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.28f;
        [SerializeField] private Vector2 offset;
        [SerializeField] private string profileId;
        [SerializeField] private bool useSharedProfile = true;
        // A raised surface the owner sits or floats above (the reward gift on its altar): the shadow stays at this
        // height instead of the owner's feet and draws just under the owner, above the surface's own sprite.
        [SerializeField] private Transform surface;
        private string appliedProfile;
        private bool defaultsCached;
        private float defaultWidth, defaultThickness, defaultOpacity;
        private Vector2 defaultOffset;
        private SpriteRenderer shadow;
        private SpriteRenderer source;
        private Collider2D footprint;
        // The footprint's last size and place from the root while its collider was on. A boss in the air (Boss-Pattern-3
        // plunge) turns its colliders off for a moment; its shadow keeps the same size instead of the drawing's.
        private bool hasLastFootprint;
        private Vector2 lastFootprintOffset;
        private Vector3 lastFootprintSize;
        private Health health;
        private PlacedBomb bomb;
        private PlayerFlight flight;
        // A player with drawn defeat poses keeps the shadow under the fall (Defeat-1).
        private PlayerWalkAnimator drawnFall;
        private RoomTrap trap;
        private TrickalFanGame.Enemy.AmbushEnemyMotion ambushMotion;
        private bool floating;
        private bool useSpriteFootprint;
        private TrickalFanGame.Shop.ShopDecorPiece decor;
        private bool pickup;
        public SpriteRenderer Visual => shadow;
        public string ProfileId => profileId;

        public Transform Surface => surface;

        public void SetProfileId(string id) { profileId = id; appliedProfile = null; }
        public void SetSurface(Transform value) => surface = value;

        // Called by physical world entities when enabled, including spawned pickups and rebuilt rooms.
        public static void AttachDuringPlay(GameObject owner)
        {
            if (Application.isPlaying) Ensure(owner);
        }

        public static GroundShadow Ensure(GameObject owner)
        {
            if (owner == null || owner.GetComponentInParent<Canvas>() != null) return null;
            GroundShadow result = owner.GetComponent<GroundShadow>();
            if (result == null) result = owner.AddComponent<GroundShadow>();
            result.Cache();
            return result;
        }

        private void Awake() => Cache();
        private void Start() => Cache();
        private void OnEnable() { Cache(); Refresh(); }
        private void OnDisable() { if (shadow != null) shadow.enabled = false; }
        private void LateUpdate() => Refresh();

        private void Cache()
        {
            health = GetComponent<Health>();
            bomb = GetComponent<PlacedBomb>();
            flight = GetComponent<PlayerFlight>();
            drawnFall = GetComponent<PlayerWalkAnimator>();
            trap = GetComponent<RoomTrap>();
            ambushMotion = GetComponent<TrickalFanGame.Enemy.AmbushEnemyMotion>();
            floating = GetComponent<TrickalFanGame.Enemy.EnemyFlight>() != null;
            pickup = GetComponent<RunResourcePickup>() != null || GetComponent<HealthPickup>() != null ||
                GetComponent<SPPickup>() != null || GetComponent<TrickalFanGame.Item.ItemPickup>() != null ||
                GetComponent<TrickalFanGame.Item.SingleUseItemPickup>() != null;
            decor = GetComponent<TrickalFanGame.Shop.ShopDecorPiece>();
            // Shop decor: the drawn art, not the solid area that wall pieces stretch into the wall.
            useSpriteFootprint = pickup || decor != null || GetComponent<TrickalFanGame.Shop.ShopKeeper>() != null ||
                GetComponent<TrickalFanGame.Chapel.ChapelKeeper>() != null;
            PlayerFeet feet = GetComponentInChildren<PlayerFeet>(true);
            footprint = feet != null ? feet.Collider : GetComponent<Collider2D>();
        }

        private SpriteRenderer FindSource()
        {
            var artwork = GetComponent<FairyKingdomArtworkView>();
            if (artwork != null && artwork.Visual != null) return artwork.Visual;
            var keeper = GetComponent<TrickalFanGame.Shop.ShopKeeper>();
            if (keeper != null && keeper.Portrait != null) return keeper.Portrait;
            // Chapel-1: the 교단 keeper, not her talking range or hurtbox.
            var chapelKeeper = GetComponent<TrickalFanGame.Chapel.ChapelKeeper>();
            if (chapelKeeper != null && chapelKeeper.Portrait != null) return chapelKeeper.Portrait;
            SpriteRenderer body = GetComponent<SpriteRenderer>();
            if (body != null) return body;
            foreach (SpriteRenderer candidate in GetComponentsInChildren<SpriteRenderer>(true))
                if (candidate != shadow && candidate.gameObject.name != PlayerFlight.ShadowObjectName)
                    return candidate;
            return null;
        }

        public void Refresh()
        {
            if (useSharedProfile)
            {
                if (!defaultsCached)
                {
                    defaultWidth = widthMultiplier; defaultThickness = thickness;
                    defaultOpacity = opacity; defaultOffset = offset; defaultsCached = true;
                }
                string id = GroundShadowProfiles.ResolveId(gameObject, profileId);
                if (id != appliedProfile)
                {
                    appliedProfile = id;
                    if (GroundShadowProfiles.TryGet(id, out var settings))
                    {
                        widthMultiplier = settings.widthMultiplier;
                        thickness = settings.thickness;
                        opacity = settings.opacity;
                        offset = new Vector2(settings.offsetX, settings.offsetY);
                    }
                    else
                    {
                        widthMultiplier = defaultWidth; thickness = defaultThickness;
                        opacity = defaultOpacity; offset = defaultOffset;
                    }
                }
            }
            if (source == null) source = FindSource();
            if (source == null || source.sprite == null) return;
            if (shadow == null)
            {
                GameObject child = new(ObjectName, typeof(SpriteRenderer));
                child.layer = gameObject.layer;
                child.transform.SetParent(transform, false);
                shadow = child.GetComponent<SpriteRenderer>();
                shadow.sprite = SharedSprite;
            }
            // The existing flight shadow retains its elevated sorting and bobbing; never draw two shadows.
            if (flight == null) flight = GetComponent<PlayerFlight>();
            shadow.enabled = isActiveAndEnabled && source.enabled && source.gameObject.activeInHierarchy &&
                (health == null || !health.IsDead || (drawnFall != null && drawnFall.HasDefeatFrames)) &&
                (bomb == null || !bomb.HasExploded) &&
                (flight == null || !flight.IsFlying);
            if (trap != null && trap.IsRemoved) shadow.enabled = false;
            if (!shadow.enabled) return;

            bool hasFootprint = footprint != null && footprint.enabled;
            Bounds floor = hasFootprint ? footprint.bounds : source.bounds;
            if (hasFootprint)
            {
                hasLastFootprint = true;
                lastFootprintOffset = floor.center - transform.position;
                lastFootprintSize = floor.size;
            }
            else if (footprint != null && hasLastFootprint && GetComponent<TrickalFanGame.Enemy.BossController>() != null)
            {
                floor = new Bounds((Vector2)transform.position + lastFootprintOffset, lastFootprintSize);
                hasFootprint = true;
            }
            // Use collision footprint, not tree height, animation frame or the shop's talking range.
            if (useSpriteFootprint || !hasFootprint) floor = source.bounds;
            // 잠복형's moving mound: keep the still mound's outline so flying clods do not resize the shadow.
            if (ambushMotion != null && ambushMotion.TryGetMoundBounds(out Bounds mound)) floor = mound;
            if (trap != null && trap.IsFloorTrap)
            {
                // Spike animation must not move the ground contact or add collision to floor traps.
                Vector3 scale = transform.lossyScale;
                floor = new Bounds(transform.position, new Vector3(trap.HitSize.x * Mathf.Abs(scale.x),
                    trap.HitSize.y * Mathf.Abs(scale.y), 0f));
            }
            else if (trap != null)
            {
                // Trap-Hitbox: 불 and 가시 돌 collide on a shrunk box, but the drawing still stands on its cell.
                Vector3 scale = transform.lossyScale;
                floor = new Bounds(transform.position, new Vector3(RoomTrap.CellSize * Mathf.Abs(scale.x),
                    RoomTrap.CellSize * Mathf.Abs(scale.y), 0f));
            }
            float width = Mathf.Max(0.08f, floor.size.x * (pickup ? 0.8f : 0.95f)) * widthMultiplier;
            float y = surface != null ? surface.position.y : floor.min.y + Mathf.Min(0.08f, floor.size.y * 0.1f);
            if (floating) y -= 0.1f;
            // A mirrored shop decoration mirrors its reviewed horizontal offset too.
            float offsetX = decor != null && decor.IsFlipped ? -offset.x : offset.x;
            shadow.transform.position = new Vector3(floor.center.x + offsetX, y + offset.y, transform.position.z);
            shadow.transform.rotation = Quaternion.identity;
            Vector3 parentScale = transform.lossyScale;
            shadow.transform.localScale = new Vector3(width / Mathf.Max(0.001f, Mathf.Abs(parentScale.x)),
                width * thickness / Mathf.Max(0.001f, Mathf.Abs(parentScale.y)), 1f);
            shadow.color = new Color(0f, 0f, 0f, floating ? opacity * 0.8f : opacity);
            shadow.sortingLayerID = source.sortingLayerID;
            shadow.sortingOrder = surface != null ? source.sortingOrder - 1
                : Mathf.Min(FloorSortingOrder, source.sortingOrder - 1);
        }

        // One smooth unit-square mask, shared by every ground and player-flight shadow.
        public static Sprite SharedSprite
        {
            get
            {
                if (sharedSprite != null) return sharedSprite;
                const int size = 64;
                Texture2D texture = new(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Shared ground shadow mask", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
                };
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - dx * dx - dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                sharedSprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
                    size, 0, SpriteMeshType.FullRect);
                sharedSprite.name = "Shared ground shadow";
                sharedSprite.hideFlags = HideFlags.HideAndDontSave;
                return sharedSprite;
            }
        }
    }
}
