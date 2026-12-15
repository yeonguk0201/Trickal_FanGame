using System.Collections.Generic;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using TrickalFanGame.Room;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Occl-0 (docs/42): a tree canopy (FairyKingdomArtworkView, order 15) covers the player, enemies, traps,
    // chests and floor pickups behind it. Each canopy carries a SpriteMask cut from its own drawing; whatever it covers is drawn again on top as a
    // flat dark silhouette (TreeCanopySilhouette) that shows only inside that mask. The tree itself stays opaque.
    // Presentation only: nothing here touches colliders, sorting of the real bodies, or room Prefabs.
    [DisallowMultipleComponent]
    public sealed class TreeCanopyOcclusion : MonoBehaviour
    {
        public const string ScannerName = "Tree canopy occlusion";
        public const string MaskName = "Tree canopy occlusion mask";
        // Above the canopy, below the hedge foreground (20) that still covers everything.
        public const int SilhouetteSortingOrder = FairyKingdomArtworkView.TreeCanopySortingOrder + 1;
        // The same flat black the airborne boss uses for the player behind it (BossMovementAnimator).
        public const float SilhouetteAlpha = 0.55f;
        // Soft leaf edges below this alpha barely hide anything, so they do not clip a silhouette.
        public const float MaskAlphaCutoff = 0.35f;
        public const float ScanInterval = 0.5f;

        // Development panel switch (— Obstacle —). Visual only.
        public static bool Enabled { get; set; } = true;

        private static readonly Dictionary<SpriteRenderer, SpriteMask> Masks = new();
        private static readonly List<SpriteRenderer> Stale = new();
        private static TreeCanopyOcclusion scanner;
        private float nextScan;

        public static int ShowingCount
        {
            get
            {
                int count = 0;
                foreach (TreeCanopySilhouette silhouette in TreeCanopySilhouette.Active)
                    if (silhouette != null && silhouette.IsShowing) count++;
                return count;
            }
        }

        // Called by the canopy owner every refresh, after the canopy sprite, flip and visibility are set.
        public static void SyncMask(SpriteRenderer canopy)
        {
            if (canopy == null) return;
            bool show = canopy.enabled && canopy.sprite != null;
            Masks.TryGetValue(canopy, out SpriteMask mask);
            if (mask == null)
            {
                if (!show) return;
                var maskObject = new GameObject(MaskName) { layer = canopy.gameObject.layer };
                maskObject.transform.SetParent(canopy.transform, false);
                mask = maskObject.AddComponent<SpriteMask>();
                mask.isCustomRangeActive = true;
                mask.alphaCutoff = MaskAlphaCutoff;
                Masks[canopy] = mask;
            }

            mask.sprite = canopy.sprite;
            mask.frontSortingLayerID = mask.backSortingLayerID = canopy.sortingLayerID;
            // Masks only the silhouette order, so other masked renderers in the room are untouched.
            mask.backSortingOrder = SilhouetteSortingOrder - 1;
            mask.frontSortingOrder = SilhouetteSortingOrder + 1;
            // A SpriteMask has no flip; mirroring its transform about the canopy pivot matches SpriteRenderer.flipX.
            mask.transform.localPosition = Vector3.zero;
            mask.transform.localScale = new Vector3(canopy.flipX ? -1f : 1f, canopy.flipY ? -1f : 1f, 1f);
            mask.enabled = show;
            if (show && Application.isPlaying) EnsureScanner();
        }

        public static SpriteMask MaskOf(SpriteRenderer canopy) =>
            canopy != null && Masks.TryGetValue(canopy, out SpriteMask mask) ? mask : null;

        // The visible canopy drawn over this body, if any; null when nothing covers it.
        public static SpriteRenderer CoveringCanopy(SpriteRenderer body)
        {
            if (!Enabled || body == null || body.sprite == null) return null;
            Bounds bodyBounds = body.bounds;
            SpriteRenderer found = null;
            foreach (KeyValuePair<SpriteRenderer, SpriteMask> pair in Masks)
            {
                SpriteRenderer canopy = pair.Key;
                if (canopy == null || pair.Value == null) { Stale.Add(canopy); continue; }
                if (found != null || !pair.Value.enabled || !canopy.enabled || !canopy.gameObject.activeInHierarchy)
                    continue;
                if (!DrawsOver(canopy, body)) continue;
                Bounds canopyBounds = canopy.bounds;
                if (canopyBounds.min.x <= bodyBounds.max.x && canopyBounds.max.x >= bodyBounds.min.x &&
                    canopyBounds.min.y <= bodyBounds.max.y && canopyBounds.max.y >= bodyBounds.min.y)
                    found = canopy;
            }

            if (Stale.Count > 0)
            {
                foreach (SpriteRenderer canopy in Stale)
                    if (!ReferenceEquals(canopy, null)) Masks.Remove(canopy);
                Stale.Clear();
            }

            return found;
        }

        // A body drawn above the canopy (another layer or order) is never hidden by it, so it needs no silhouette.
        public static bool DrawsOver(SpriteRenderer canopy, SpriteRenderer body)
        {
            int canopyLayer = SortingLayer.GetLayerValueFromID(canopy.sortingLayerID);
            int bodyLayer = SortingLayer.GetLayerValueFromID(body.sortingLayerID);
            return bodyLayer < canopyLayer || (bodyLayer == canopyLayer && body.sortingOrder < canopy.sortingOrder);
        }

        // Adds a silhouette to every player, enemy, trap, chest and floor pickup in the loaded scene that has none yet.
        public static int ScanNow()
        {
            int added = 0;
            foreach (PlayerMovement player in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
                added += Track(player.gameObject);
            foreach (TestEnemy enemy in FindObjectsByType<TestEnemy>(FindObjectsSortMode.None))
                added += Track(enemy.gameObject);
            foreach (RoomTrap trap in FindObjectsByType<RoomTrap>(FindObjectsSortMode.None))
                added += Track(trap.gameObject);
            // Floor pickups (order 10) and chests (user decision 2026-12-15). Projectiles and bosses are left out.
            foreach (TreasureChest chest in FindObjectsByType<TreasureChest>(FindObjectsSortMode.None))
                added += Track(chest.gameObject);
            added += TrackAll<TrickalFanGame.Item.ItemPickup>();
            added += TrackAll<TrickalFanGame.Item.ActivePowerPickup>();
            added += TrackAll<TrickalFanGame.Item.SingleUseItemPickup>();
            added += TrackAll<TrickalFanGame.Item.PowerBatteryPickup>();
            added += TrackAll<TrickalFanGame.Resource.HealthPickup>();
            added += TrackAll<TrickalFanGame.Resource.RunResourcePickup>();
            added += TrackAll<SPPickup>();
            return added;
        }

        private static int TrackAll<T>() where T : Component
        {
            int added = 0;
            foreach (T target in FindObjectsByType<T>(FindObjectsSortMode.None))
                added += Track(target.gameObject);
            return added;
        }

        private static int Track(GameObject target)
        {
            if (target.TryGetComponent(out TreeCanopySilhouette _)) return 0;
            target.AddComponent<TreeCanopySilhouette>();
            return 1;
        }

        public static bool HasVisibleCanopy()
        {
            foreach (KeyValuePair<SpriteRenderer, SpriteMask> pair in Masks)
                if (pair.Key != null && pair.Value != null && pair.Value.enabled && pair.Key.gameObject.activeInHierarchy)
                    return true;
            return false;
        }

        private static void EnsureScanner()
        {
            if (scanner != null) return;
            scanner = new GameObject(ScannerName).AddComponent<TreeCanopyOcclusion>();
        }

        // Scans only while a tree canopy is on screen in a loaded room; new enemies and traps join within a scan.
        private void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + ScanInterval;
            if (Enabled && HasVisibleCanopy()) ScanNow();
        }

        private void OnDestroy()
        {
            if (scanner == this) scanner = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Masks.Clear();
            Stale.Clear();
            scanner = null;
            Enabled = true;
        }
    }
}
