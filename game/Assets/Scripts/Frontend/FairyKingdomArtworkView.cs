using TrickalFanGame.Combat;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    public enum FairyKingdomArtworkMode { Fixed, Obstacle, Chest, Bomb, Crumb }

    // Presentation only: sprite dimensions never rescale a collider, Rigidbody or gameplay root.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class FairyKingdomArtworkView : MonoBehaviour
    {
        [SerializeField] private string artworkId;
        [SerializeField] private FairyKingdomArtworkMode mode;
        [SerializeField] private SpriteRenderer visual;
        [SerializeField, Min(0.01f)] private float localWidth = 1f;
        private DestructibleObstacle obstacle;
        private TreasureChest chest;
        private PlacedBomb bomb;
        private Health health;
        private string shown;
        private Sprite fitted;
        private SpriteRenderer treeCanopy;
        // The upper half of a tree drawing, cut once per source sprite.
        private static readonly System.Collections.Generic.Dictionary<Sprite, Sprite> CanopySprites = new();
        // The part of a tree above its collider cell covers the player (2, flying 4), pickups and placed bombs (10);
        // the lower hedge foreground (20) still covers it. The trunk cell keeps the obstacle order under the player.
        public const int TreeCanopySortingOrder = 15;
        private bool referencesCached;
        // TreeHitEffect: the shake started by the last counted hit, and whether it is mirrored.
        private float treeShakeStartedAt = float.NegativeInfinity;
        private bool treeShakeMirrored;
        public string ArtworkId => artworkId;
        public FairyKingdomArtworkMode Mode => mode;
        public SpriteRenderer Visual => visual;
        public float LocalWidth => localWidth;

        public void Configure(string id, FairyKingdomArtworkMode value, SpriteRenderer renderer, float width)
        {
            artworkId = id; mode = value; visual = renderer; localWidth = Mathf.Max(0.01f, width);
            shown = null; Cache();
            if (Application.isPlaying) Refresh();
        }

        private void Awake() { Cache(); Refresh(); }
        private void OnEnable()
        {
            Cache();
            if (health != null && mode == FairyKingdomArtworkMode.Crumb) health.Died += OnDied;
            if (obstacle != null && mode == FairyKingdomArtworkMode.Obstacle)
            {
                obstacle.Broken += OnObstacleBroken;
                obstacle.Hit += OnObstacleHit;
            }
        }
        private void OnDisable()
        {
            if (health != null) health.Died -= OnDied;
            if (obstacle != null)
            {
                obstacle.Broken -= OnObstacleBroken;
                obstacle.Hit -= OnObstacleHit;
            }
            treeShakeStartedAt = float.NegativeInfinity;
        }

        // A standing tree shakes and drops leaves on each counted hit. A burning tree keeps its flame animation.
        private void OnObstacleHit(DestructibleObstacle hit)
        {
            if (!Application.isPlaying || hit.VariantId != DestructibleObstacle.TreeVariantId || hit.IsBurning) return;
            treeShakeStartedAt = Time.time;
            treeShakeMirrored = TreeFallEffect.FallsLeftFrom(hit);
            TreeHitEffect.CreateLeaves(hit, visual);
        }

        // A broken tree used to vanish at once; it now falls over away from the hit and fades (TreeFallEffect).
        // A tree restored as already broken on a revisit never raises Broken, so it does not fall again.
        private void OnObstacleBroken(DestructibleObstacle broken)
        {
            if (Application.isPlaying && broken.VariantId == DestructibleObstacle.TreeVariantId)
                TreeFallEffect.Create(broken, visual);
            // Drop-1: a broken 호박 shatters in its nine drawn frames instead of vanishing.
            else if (Application.isPlaying && broken.VariantId == PumpkinBreakEffect.VariantId)
                PumpkinBreakEffect.Create(visual, localWidth * WidthScale(PumpkinBreakEffect.IntactArtworkId));
        }
        private void Cache()
        {
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            obstacle = GetComponent<DestructibleObstacle>();
            chest = GetComponent<TreasureChest>();
            bomb = GetComponent<PlacedBomb>();
            health = GetComponent<Health>();
            referencesCached = true;
        }
        // Honey-0: the beehive drawing is tall (about 1.37 high per wide), so it draws narrower. 0.8 still read too
        // big in Play (user check, 2026-12-08); 0.65 stands it a little under one cell tall.
        public const float BeehiveWidthScale = 0.65f;
        // Drop-1: 호박 is a light obstacle and stands a little inside its cell. Size kept and drawing lowered 0.13 so it
        // sits on its shadow (user shadow review 170, 2026-12-16).
        public const float PumpkinWidthScale = 0.85f;
        public const float PumpkinOffsetY = -0.13f;
        // World units the drawing moves from its cell. The ground shadow follows the collider, so it stays put.
        public static float ArtworkOffsetY(string id) => id == PumpkinBreakEffect.IntactArtworkId ? PumpkinOffsetY : 0f;
        public static float WidthScale(string id) => id switch
        {
            "obstacle-beehive" => BeehiveWidthScale,
            PumpkinBreakEffect.IntactArtworkId => PumpkinWidthScale,
            _ => 1f,
        };

        public void SetArtwork(string id) { artworkId = id; shown = null; Refresh(); }
        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            if (!referencesCached) Cache();
            if (GetComponent<RoomPit>() != null)
            {
                PitTileArtwork tiles = GetComponent<PitTileArtwork>();
                if (tiles == null && Application.isPlaying) tiles = gameObject.AddComponent<PitTileArtwork>();
                if (tiles != null && tiles.isActiveAndEnabled && tiles.HasArtwork)
                {
                    if (visual != null) visual.enabled = false;
                    return;
                }
                if (visual != null) visual.enabled = true;
            }
            if (visual == null) return;
            string id = artworkId;
            // Obstacle traps keep their own drawing; stone kinds and resource boxes use progressive damage frames.
            if (mode == FairyKingdomArtworkMode.Obstacle && TryGetComponent(out RoomTrap trap))
                id = RoomTrap.ArtworkIdOf(trap.Kind);
            else if (mode == FairyKingdomArtworkMode.Obstacle && obstacle != null)
                id = "obstacle-" + obstacle.VariantId;
            else if (mode == FairyKingdomArtworkMode.Chest && chest != null)
                id = "chest-" + chest.Kind.ToString().ToLowerInvariant() + (chest.IsOpened ? "-open" : "-closed");
            else if (mode == FairyKingdomArtworkMode.Bomb && bomb != null)
                id = bomb.HasExploded ? "effect-bomb-explosion"
                    : bomb.IsDynamite ? PlayerDynamite.PickupArtworkId : "pickup-bomb";
            // Dynamite-0: while 마리의 다이너마이트 is held, the bombs on the floor are dynamite too.
            else if (id == "pickup-bomb" && PlayerDynamite.IsHeld && GetComponent<RunResourcePickup>() != null)
                id = PlayerDynamite.PickupArtworkId;
            if (shown != id)
            {
                fitted = id == PlayerDynamite.PickupArtworkId
                    ? FitDynamite(localWidth)
                    : FairyKingdomArtwork.Fit(id, id == "obstacle-tree" ? 1f : localWidth * WidthScale(id));
                shown = id;
                if (mode == FairyKingdomArtworkMode.Obstacle && id != "obstacle-tree" && visual.transform != transform)
                {
                    float scaleY = Mathf.Abs(transform.lossyScale.y) > 0.0001f ? transform.lossyScale.y : 1f;
                    Vector3 local = visual.transform.localPosition;
                    visual.transform.localPosition = new Vector3(local.x, ArtworkOffsetY(id) / scaleY, local.z);
                }
            }
            if (fitted == null) return;
            bool rockDamage = mode == FairyKingdomArtworkMode.Obstacle && RockDamageArtwork.Supports(id);
            int damageStage = rockDamage && obstacle != null
                ? RockDamageArtwork.Stage(obstacle.HitsTaken, obstacle.RequiredHits, RockDamageArtwork.FrameCount(id))
                : 0;
            visual.sprite = damageStage > 0 ? RockDamageArtwork.Fit(id, damageStage, localWidth) ?? fitted : fitted;
            bool authoredHazard = false;
            string hazard = id == "obstacle-tree" && obstacle != null && obstacle.IsBurning
                ? EnvironmentHazardArtwork.Tree
                : id == "trap-fire" ? EnvironmentHazardArtwork.FireStage(obstacle != null ? obstacle.HitsTaken : 0)
                : id == "trap-poison-mushroom" && obstacle != null && obstacle.HitsTaken > 0
                    ? EnvironmentHazardArtwork.Mushroom : null;
            if (hazard != null)
            {
                Sprite frame = EnvironmentHazardArtwork.Fit(hazard, Time.time, id == "obstacle-tree" ? 1f : localWidth);
                if (frame != null) { visual.sprite = frame; authoredHazard = true; }
            }
            if (TryGetComponent(out RoomTrap periodic) && periodic.Kind == RoomTrapKind.PeriodicSpikes)
                periodic.RefreshPeriodicArtwork(periodic.StateAt(Time.time));
            // Trap-2: a burst 진흙케이크 plays its burst frames and holds the puddle; the trap fades the color.
            if (periodic != null && periodic.Kind == RoomTrapKind.MudCake && periodic.HasBurst)
            {
                Sprite burst = EnvironmentHazardArtwork.Fit(EnvironmentHazardArtwork.MudCakeBurst,
                    Time.time - periodic.BurstTime, localWidth);
                if (burst != null) visual.sprite = burst;
            }
            // TreeHitEffect: the shake frames stand in for the intact drawing; a burning tree never shakes.
            bool shaking = id == "obstacle-tree" && !authoredHazard &&
                           Time.time - treeShakeStartedAt < TreeHitEffect.ShakeDuration;
            Sprite shakeFrame = shaking
                ? TreeHitEffect.ShakeFrame(TreeHitEffect.ShakeFrameAt(Time.time - treeShakeStartedAt), fitted)
                : null;
            if (shakeFrame != null) visual.sprite = shakeFrame;
            if (id == "obstacle-tree") visual.flipX = shakeFrame != null && treeShakeMirrored;
            if (id == "obstacle-tree" && visual.transform != transform)
            {
                // The root marks the lower grid cell. Only the drawing reaches into the cell above it.
                // Keep the intact transform for all burning frames; never stretch each changing flame silhouette.
                Vector3 size = fitted.bounds.size;
                visual.transform.localPosition = new Vector3(0f, 0.5f, 0f);
                visual.transform.localScale = new Vector3(1f / size.x, 2f / size.y, 1f);
            }
            RefreshTreeCanopy(id == "obstacle-tree" && visual.transform != transform);
            Rigidbody2D movingBody = GetComponent<Rigidbody2D>();
            // A bouncing 쥬비 keeps facing the player it hit, so the bounce does not read as walking backwards.
            bool bouncing = TryGetComponent(out TrickalFanGame.Enemy.EnemyContactRecoil recoil) && recoil.IsRecoiling;
            if ((mode == FairyKingdomArtworkMode.Fixed || mode == FairyKingdomArtworkMode.Crumb) &&
                GetComponent<TrickalFanGame.Enemy.TestEnemy>() != null && movingBody != null && !bouncing &&
                Mathf.Abs(movingBody.linearVelocity.x) > 0.001f)
                visual.flipX = movingBody.linearVelocity.x > 0f;
            // Legacy placeholder palettes must not recolor authored art. Hit feedback owns fixed enemy colors.
            if (mode == FairyKingdomArtworkMode.Obstacle)
            {
                // A tree shows its hits by shaking (TreeHitEffect), not by darkening.
                float shade = !rockDamage && !authoredHazard && id != "obstacle-tree" && obstacle != null ? Mathf.Lerp(1f, 0.7f,
                    obstacle.HitsTaken / (float)obstacle.RequiredHits) : 1f;
                visual.color = new Color(shade, shade, shade, 1f);
            }
            else if (mode == FairyKingdomArtworkMode.Chest || mode == FairyKingdomArtworkMode.Bomb)
                visual.color = Color.white;
            if (treeCanopy != null) treeCanopy.color = visual.color;
        }

        // Draws the half of the tree above its collider cell a second time, over actors and pickups. Play only, so
        // room Prefabs keep a single tree renderer.
        private void RefreshTreeCanopy(bool isTree)
        {
            if (!Application.isPlaying) return;
            if (!isTree || visual.sprite == null)
            {
                if (treeCanopy != null)
                {
                    treeCanopy.enabled = false;
                    TreeCanopyOcclusion.SyncMask(treeCanopy);
                }
                return;
            }

            if (treeCanopy == null)
            {
                GameObject child = new("Tree canopy artwork") { layer = visual.gameObject.layer };
                child.transform.SetParent(visual.transform, false);
                treeCanopy = child.AddComponent<SpriteRenderer>();
            }

            Sprite source = visual.sprite;
            if (!CanopySprites.TryGetValue(source, out Sprite canopy) || canopy == null)
            {
                Rect rect = source.rect;
                canopy = Sprite.Create(source.texture,
                    new Rect(rect.x, rect.y + rect.height * 0.5f, rect.width, rect.height * 0.5f),
                    new Vector2(0.5f, 0f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                canopy.name = source.name + " canopy";
                CanopySprites[source] = canopy;
            }

            Bounds bounds = source.bounds;
            treeCanopy.sprite = canopy;
            treeCanopy.transform.localPosition = new Vector3(bounds.center.x, bounds.center.y, 0f);
            treeCanopy.sharedMaterial = visual.sharedMaterial;
            treeCanopy.flipX = visual.flipX;
            treeCanopy.sortingLayerID = visual.sortingLayerID;
            treeCanopy.sortingOrder = TreeCanopySortingOrder;
            treeCanopy.enabled = visual.enabled;
            // Occl-0: what the canopy covers shows through as a silhouette clipped to this drawing.
            TreeCanopyOcclusion.SyncMask(treeCanopy);
        }

        // The artifact drawing has wide transparent margins around a diagonal stick, so it is drawn larger than
        // the bomb width to read at the same size on the floor.
        public const float DynamiteArtworkScale = 1.4f;
        private static readonly System.Collections.Generic.Dictionary<float, Sprite> DynamiteSprites = new();

        public static Sprite FitDynamite(float width)
        {
            width = Mathf.Max(0.01f, width) * DynamiteArtworkScale;
            if (DynamiteSprites.TryGetValue(width, out Sprite cached) && cached != null) return cached;
            Sprite source = UserArtwork.Load(PlayerDynamite.ArtworkKey);
            if (source == null) return null;
            Rect rect = source.rect;
            Sprite sprite = Sprite.Create(source.texture, rect, Vector2.one * 0.5f, rect.width / width, 0,
                SpriteMeshType.FullRect);
            sprite.name = PlayerDynamite.PickupArtworkId;
            DynamiteSprites[width] = sprite;
            return sprite;
        }

        public static void ConfigureTreeVisual(SpriteRenderer renderer)
        {
            if (renderer == null || renderer.sprite == null) return;
            Vector3 size = renderer.sprite.bounds.size;
            renderer.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            renderer.transform.localScale = new Vector3(1f / size.x, 2f / size.y, 1f);
        }

        private void OnDied()
        {
            // Enemy-7: an enemy that explodes after dying shows this burst with its explosion (EnemyDeathBlast).
            if (GetComponent<TrickalFanGame.Enemy.EnemyDeathExplosion>() != null) return;
            if (visual != null)
                FairyKingdomSpriteEffect.Play("effect-crumb-death", transform.position,
                    Mathf.Max(0.3f, visual.bounds.size.x * 1.2f), 0.24f, visual);
        }
    }
}
