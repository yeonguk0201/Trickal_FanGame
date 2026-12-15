using System.Collections.Generic;
using TrickalFanGame.Combat;
using TrickalFanGame.Enemy;
using TrickalFanGame.Player;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Occl-0: a flat dark copy of this player, enemy, trap, chest or floor pickup's visible body, drawn above tree
    // canopies and clipped to them (TreeCanopyOcclusion). Shown only while a canopy actually overlaps the body. The copy is not parented to
    // the body, so code that walks the body's child renderers never sees it; it follows the body's world transform.
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10002)]
    public sealed class TreeCanopySilhouette : MonoBehaviour
    {
        public const string CopyName = "Tree canopy silhouette";
        private static readonly HashSet<TreeCanopySilhouette> ActiveSet = new();
        private readonly List<MeshRenderer> meshCandidates = new();
        private readonly List<SpriteRenderer> spriteCandidates = new();
        private SpriteRenderer copy;
        private Health health;

        public static IReadOnlyCollection<TreeCanopySilhouette> Active => ActiveSet;
        public SpriteRenderer Copy => copy;
        public bool IsShowing => copy != null && copy.enabled;
        // The body the copy followed on the last refresh; null when hidden.
        public SpriteRenderer CurrentBody { get; private set; }

        private void OnEnable() => ActiveSet.Add(this);

        private void OnDisable()
        {
            ActiveSet.Remove(this);
            Hide();
        }

        private void OnDestroy()
        {
            ActiveSet.Remove(this);
            if (copy == null) return;
            if (Application.isPlaying) Destroy(copy.gameObject);
            else DestroyImmediate(copy.gameObject);
        }

        private void LateUpdate() => Refresh();

        // Public so Editor verification can run one frame without Play.
        public void Refresh()
        {
            SpriteRenderer body = ResolveBody();
            SpriteRenderer canopy = body != null ? TreeCanopyOcclusion.CoveringCanopy(body) : null;
            if (canopy == null)
            {
                Hide();
                return;
            }

            if (copy == null)
            {
                var owner = new GameObject(CopyName + " (" + name + ")") { layer = body.gameObject.layer };
                copy = owner.AddComponent<SpriteRenderer>();
                copy.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            }

            Transform source = body.transform;
            copy.transform.SetPositionAndRotation(source.position, source.rotation);
            copy.transform.localScale = source.lossyScale;
            copy.sprite = body.sprite;
            copy.flipX = body.flipX;
            copy.flipY = body.flipY;
            copy.drawMode = body.drawMode;
            if (body.drawMode != SpriteDrawMode.Simple) copy.size = body.size;
            copy.sortingLayerID = canopy.sortingLayerID;
            copy.sortingOrder = TreeCanopyOcclusion.SilhouetteSortingOrder;
            // Black times the sprite keeps only its shape; a blinking or fading body fades its silhouette too.
            copy.color = new Color(0f, 0f, 0f, TreeCanopyOcclusion.SilhouetteAlpha * body.color.a);
            copy.enabled = true;
            CurrentBody = body;
        }

        private void Hide()
        {
            CurrentBody = null;
            if (copy != null) copy.enabled = false;
        }

        // The sprite that shows this object's body now, or null when it is hidden (dead, burrowed, broken).
        private SpriteRenderer ResolveBody()
        {
            if (health == null) health = GetComponent<Health>();
            if (health != null && health.IsDead) return null;
            SpriteRenderer body;
            if (TryGetComponent(out PlayerMovement _)) body = GetComponent<SpriteRenderer>();
            else if (TryGetComponent(out TestEnemy _)) body = EnemyChampionOutline.ResolveBodySprite(gameObject);
            else body = ResolveObjectBody();

            if (body == null || body == copy || !body.enabled || !body.gameObject.activeInHierarchy || body.sprite == null)
                return null;
            if (!body.forceRenderingOff) return body;
            // A hopping picture drawn in the body's place (EnemyHopMotion).
            if (TryGetComponent(out EnemyHopMotion hop) && hop.Artwork != null && hop.Artwork.enabled &&
                hop.Artwork.sprite != null)
                return hop.Artwork;
            // A movement mesh drawn in the sprite's place keeps the sprite's shape closely enough for a silhouette.
            GetComponentsInChildren(false, meshCandidates);
            foreach (MeshRenderer candidate in meshCandidates)
                if (candidate.enabled && candidate.sortingLayerID == body.sortingLayerID &&
                    candidate.sortingOrder == body.sortingOrder)
                    return body;
            return null;
        }

        // Traps, chests and floor pickups: their own drawing, never a ground shadow child.
        private SpriteRenderer ResolveObjectBody()
        {
            FairyKingdomArtworkView artwork = GetComponent<FairyKingdomArtworkView>();
            if (artwork != null && artwork.Visual != null) return artwork.Visual;
            if (TryGetComponent(out TrickalFanGame.Room.TreasureChest chest) && chest.Visual != null) return chest.Visual;
            if (TryGetComponent(out TrickalFanGame.Item.ActivePowerPickup power) && power.Display != null)
                return power.Display;
            if (TryGetComponent(out TrickalFanGame.Item.SingleUseItemPickup single) && single.Display != null)
                return single.Display;
            GroundShadow shadow = GetComponent<GroundShadow>();
            GetComponentsInChildren(false, spriteCandidates);
            foreach (SpriteRenderer candidate in spriteCandidates)
                if (candidate != copy && (shadow == null || candidate != shadow.Visual)) return candidate;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ActiveSet.Clear();
    }
}
