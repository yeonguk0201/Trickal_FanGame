using System;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TrickalFanGame.Editor
{
    // Occl-0 (docs/42): what a tree canopy covers shows through as a flat silhouette clipped to the canopy drawing,
    // and the canopy itself stays opaque. Edit-mode probe on a synthetic canopy and body in a preview scene; the
    // canopy wiring in FairyKingdomArtworkView runs only in Play and stays a manual check.
    public static class Occl0CanopySilhouetteVerification
    {
        private const int ProbeLayer = 31;
        private const int Size = 64;
        private static readonly Color Background = new(0.2f, 0.3f, 0.8f, 1f);

        [MenuItem("Trickal Fan Game/Artwork/Verify Tree Canopy Silhouettes (Occl-0)")]
        public static void Verify()
        {
            bool wasEnabled = TreeCanopyOcclusion.Enabled;
            var scene = EditorSceneManager.NewPreviewScene();
            var root = new GameObject("Occl-0 probe");
            Texture2D canopyTexture = null, bodyTexture = null, capture = null;
            RenderTexture target = null;
            RenderTexture previous = RenderTexture.active;
            Material unlit = null;
            TreeCanopySilhouette silhouette = null;
            try
            {
                TreeCanopyOcclusion.Enabled = true;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                Shader unlitShader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                Require(unlitShader != null, "URP unlit sprite shader is missing.");
                unlit = new Material(unlitShader);

                // Canopy: 2x2 units, opaque green on its left half only, so the mask must follow its alpha.
                canopyTexture = Texture(Size, Size, x => x < Size / 2 ? new Color(0f, 0.8f, 0f, 1f) : Color.clear);
                bodyTexture = Texture(Size, Size, _ => Color.white);
                SpriteRenderer canopy = Renderer(root.transform, "Canopy", canopyTexture, new Vector2(0.5f, 0.5f), unlit);
                canopy.sortingOrder = FairyKingdomArtworkView.TreeCanopySortingOrder;
                canopy.transform.localScale = Vector3.one * 2f;

                // Body: a 2 x 0.5 band across both canopy halves, drawn under the canopy like the player.
                GameObject actor = new("Actor");
                actor.transform.SetParent(root.transform, false);
                SpriteRenderer body = Renderer(actor.transform, "Body", bodyTexture, new Vector2(0.5f, 0.5f), unlit);
                body.transform.localScale = new Vector3(2f, 0.5f, 1f);
                body.sortingOrder = 2;
                Health health = actor.AddComponent<Health>();
                health.ResetHealth();
                int childrenBefore = actor.GetComponentsInChildren<Transform>(true).Length;

                TreeCanopyOcclusion.SyncMask(canopy);
                TreeCanopyOcclusion.SyncMask(canopy);
                SpriteMask mask = TreeCanopyOcclusion.MaskOf(canopy);
                Require(mask != null && mask.enabled && mask.sprite == canopy.sprite &&
                        canopy.GetComponentsInChildren<SpriteMask>(true).Length == 1,
                    "A canopy needs exactly one enabled mask cut from its own drawing, also after repeated syncs.");
                Require(mask.isCustomRangeActive &&
                        mask.backSortingOrder < TreeCanopyOcclusion.SilhouetteSortingOrder &&
                        mask.frontSortingOrder >= TreeCanopyOcclusion.SilhouetteSortingOrder &&
                        mask.backSortingOrder >= FairyKingdomArtworkView.TreeCanopySortingOrder - 1 &&
                        mask.frontSortingOrder < 20,
                    "The canopy mask must affect only the silhouette order, not other masked renderers.");
                Require(TreeCanopyOcclusion.SilhouetteSortingOrder > FairyKingdomArtworkView.TreeCanopySortingOrder &&
                        TreeCanopyOcclusion.SilhouetteSortingOrder < 20,
                    "Silhouettes must draw above the canopy and below the hedge foreground (20).");

                silhouette = actor.AddComponent<TreeCanopySilhouette>();
                silhouette.Refresh();
                SpriteRenderer copy = silhouette.Copy;
                Require(silhouette.IsShowing && silhouette.CurrentBody == body && copy.sprite == body.sprite &&
                        copy.maskInteraction == SpriteMaskInteraction.VisibleInsideMask &&
                        copy.sortingOrder == TreeCanopyOcclusion.SilhouetteSortingOrder &&
                        copy.color.r == 0f && copy.color.g == 0f && copy.color.b == 0f &&
                        Mathf.Approximately(copy.color.a, TreeCanopyOcclusion.SilhouetteAlpha),
                    "A body under a canopy needs a flat dark copy above the canopy, clipped to its mask.");
                Require(copy.transform.parent != body.transform && copy.transform.parent != actor.transform &&
                        actor.GetComponentsInChildren<Transform>(true).Length == childrenBefore,
                    "The silhouette must not add children to the body it copies.");
                Require(canopy.color.a == 1f && canopy.enabled,
                    "The tree canopy must stay opaque; Occl-0 never fades the tree.");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(copy.gameObject, scene);
                copy.transform.SetParent(root.transform, true);
                copy.sharedMaterial = unlit;

                // Render: dark silhouette on the canopy over the body; plain canopy elsewhere; plain body where the
                // canopy is transparent.
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = ProbeLayer;
                Camera camera = new GameObject("Occl-0 camera").AddComponent<Camera>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.transform.SetParent(root.transform, false);
                camera.scene = scene;
                camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camera.orthographic = true;
                camera.orthographicSize = 1.25f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                camera.cullingMask = 1 << ProbeLayer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Background;
                target = new RenderTexture(200, 200, 24);
                capture = new Texture2D(200, 200, TextureFormat.RGBA32, false);
                camera.targetTexture = target;

                Render(camera, target, capture);
                // World (x, y) -> pixel: 80 px per unit, origin at the centre.
                Color covered = Pixel(capture, -0.5f, 0f), canopyOnly = Pixel(capture, -0.5f, 0.75f);
                Color uncovered = Pixel(capture, 0.5f, 0f);
                Require(IsGreen(canopyOnly, 0.4f), $"Canopy away from the body must stay plain green: {canopyOnly}.");
                Require(covered.g > 0.08f && covered.g < canopyOnly.g - 0.2f && covered.r < 0.1f && covered.b < 0.1f,
                    $"The body behind the canopy must show as a dark silhouette on the canopy: {covered}.");
                Require(uncovered.r > 0.9f && uncovered.g > 0.9f && uncovered.b > 0.9f,
                    $"Where the canopy is transparent the body must show plainly, with no silhouette: {uncovered}.");

                // A flipped canopy (shake frames) flips its mask with it.
                canopy.flipX = true;
                TreeCanopyOcclusion.SyncMask(canopy);
                silhouette.Refresh();
                Render(camera, target, capture);
                Color flippedCovered = Pixel(capture, 0.5f, 0f), flippedClear = Pixel(capture, -0.5f, 0f);
                Require(flippedCovered.g > 0.08f && flippedCovered.g < canopyOnly.g - 0.2f && flippedCovered.r < 0.1f,
                    $"The mask must follow a mirrored canopy: {flippedCovered}.");
                Require(flippedClear.r > 0.9f && flippedClear.g > 0.9f && flippedClear.b > 0.9f,
                    $"A mirrored canopy's transparent half must not clip a silhouette: {flippedClear}.");
                canopy.flipX = false;
                TreeCanopyOcclusion.SyncMask(canopy);

                // Blinking bodies fade their silhouette with them.
                body.color = new Color(1f, 1f, 1f, 0.5f);
                silhouette.Refresh();
                Require(Mathf.Approximately(copy.color.a, TreeCanopyOcclusion.SilhouetteAlpha * 0.5f),
                    "A fading body must fade its silhouette.");
                body.color = Color.white;

                // Bodies drawn above the canopy, away from it, hidden or dead need no silhouette.
                body.sortingOrder = 20;
                silhouette.Refresh();
                Require(!silhouette.IsShowing, "A body drawn above the canopy must not get a silhouette.");
                body.sortingOrder = 2;
                actor.transform.position = new Vector3(5f, 0f, 0f);
                silhouette.Refresh();
                Require(!silhouette.IsShowing, "A body away from every canopy must not get a silhouette.");
                actor.transform.position = Vector3.zero;
                silhouette.Refresh();
                Require(silhouette.IsShowing, "Moving back under the canopy must show the silhouette again.");
                body.forceRenderingOff = true;
                silhouette.Refresh();
                Require(!silhouette.IsShowing, "A body hidden with no stand-in drawing must not get a silhouette.");
                body.forceRenderingOff = false;
                TreeCanopyOcclusion.Enabled = false;
                silhouette.Refresh();
                Require(!silhouette.IsShowing, "The development switch must turn silhouettes off.");
                TreeCanopyOcclusion.Enabled = true;
                canopy.enabled = false;
                TreeCanopyOcclusion.SyncMask(canopy);
                silhouette.Refresh();
                Require(!mask.enabled && !silhouette.IsShowing,
                    "A hidden canopy (fallen or broken tree) must disable its mask and silhouettes.");
                canopy.enabled = true;
                TreeCanopyOcclusion.SyncMask(canopy);
                silhouette.Refresh();
                Require(silhouette.IsShowing, "A shown canopy must bring silhouettes back.");
                health.TakeDamage(health.MaxHealth);
                silhouette.Refresh();
                Require(!silhouette.IsShowing, "A dead body must not leave a silhouette.");

                // OnDestroy (which removes the copy in Play) does not run for this component in Edit Mode; the copy
                // was re-parented under the probe root and goes with it.

                // Floor pickup (order 10, user decision 2026-12-15): a band across both canopy halves above the dead
                // actor. The ground shadow child comes first and must not be copied.
                GameObject pickup = Probe(root.transform, "Heart pickup", new Vector3(0f, 0.75f, 0f));
                pickup.AddComponent<TrickalFanGame.Resource.HealthPickup>();
                SpriteRenderer pickupBody = Renderer(pickup.transform, "Pickup body", bodyTexture,
                    new Vector2(0.5f, 0.5f), unlit);
                pickupBody.transform.localScale = new Vector3(1f, 0.3f, 1f);
                pickupBody.sortingOrder = 10;
                GroundShadow pickupShadow = GroundShadow.Ensure(pickup);
                pickupShadow.Refresh();
                pickupBody.transform.SetAsLastSibling();
                TreeCanopySilhouette pickupSilhouette = pickup.AddComponent<TreeCanopySilhouette>();
                pickupSilhouette.Refresh();
                Require(pickupSilhouette.IsShowing && pickupSilhouette.CurrentBody == pickupBody &&
                        (pickupShadow.Visual == null || pickupSilhouette.CurrentBody != pickupShadow.Visual) &&
                        pickupSilhouette.Copy.sortingOrder == TreeCanopyOcclusion.SilhouetteSortingOrder &&
                        Mathf.Approximately(pickupSilhouette.Copy.color.a, TreeCanopyOcclusion.SilhouetteAlpha) &&
                        pickupSilhouette.Copy.color.r == 0f,
                    "A floor pickup under a canopy needs the same black silhouette of its drawing, not its shadow.");
                SpriteRenderer pickupCopy = pickupSilhouette.Copy;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pickupCopy.gameObject, scene);
                pickupCopy.transform.SetParent(root.transform, true);
                pickupCopy.sharedMaterial = unlit;
                if (pickupShadow.Visual != null) pickupShadow.Visual.enabled = false;
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = ProbeLayer;
                Render(camera, target, capture);
                Color pickupCovered = Pixel(capture, -0.35f, 0.75f), pickupClear = Pixel(capture, 0.35f, 0.75f);
                Require(pickupCovered.g > 0.08f && pickupCovered.g < canopyOnly.g - 0.2f && pickupCovered.r < 0.1f,
                    $"A pickup behind the canopy must show as a dark silhouette there: {pickupCovered}.");
                Require(pickupClear.r > 0.9f && pickupClear.g > 0.9f && pickupClear.b > 0.9f,
                    $"A pickup where the canopy is transparent must show plainly, with no silhouette: {pickupClear}.");
                pickup.transform.position = new Vector3(5f, 0.75f, 0f);
                pickupSilhouette.Refresh();
                Require(!pickupSilhouette.IsShowing, "A pickup away from every canopy must not get a silhouette.");

                // Chest (room, golden, diamond chests share TreasureChest).
                GameObject chest = Probe(root.transform, "Chest", new Vector3(-0.5f, -0.75f, 0f));
                chest.AddComponent<TrickalFanGame.Room.TreasureChest>();
                SpriteRenderer chestBody = Renderer(chest.transform, "Chest body", bodyTexture,
                    new Vector2(0.5f, 0.5f), unlit);
                chestBody.transform.localScale = new Vector3(0.4f, 0.3f, 1f);
                TreeCanopySilhouette chestSilhouette = chest.AddComponent<TreeCanopySilhouette>();
                chestSilhouette.Refresh();
                Require(chestSilhouette.IsShowing && chestSilhouette.CurrentBody == chestBody &&
                        chestSilhouette.Copy.color.r == 0f &&
                        Mathf.Approximately(chestSilhouette.Copy.color.a, TreeCanopyOcclusion.SilhouetteAlpha),
                    "A chest under a canopy needs the black silhouette of its drawing.");
                chestBody.sortingOrder = 20;
                chestSilhouette.Refresh();
                Require(!chestSilhouette.IsShowing, "A chest drawn above the canopy must not get a silhouette.");
                if (chestSilhouette.Copy != null) Object.DestroyImmediate(chestSilhouette.Copy.gameObject);

                Debug.Log("Occl-0 canopy silhouette verification passed (pickup and chest included):one mask per canopy limited to the silhouette " +
                          "order, flat dark copy above the canopy clipped to its alpha (rendered), mirrored mask, fade, " +
                          "no silhouette above/away/hidden/dead/switched off/canopy hidden, opaque tree, no body children.");
            }
            finally
            {
                TreeCanopyOcclusion.Enabled = wasEnabled;
                RenderTexture.active = previous;
                if (silhouette != null) Object.DestroyImmediate(silhouette);
                if (capture != null) Object.DestroyImmediate(capture);
                if (canopyTexture != null) Object.DestroyImmediate(canopyTexture);
                if (bodyTexture != null) Object.DestroyImmediate(bodyTexture);
                if (unlit != null) Object.DestroyImmediate(unlit);
                // The camera (under root) still targets the texture, so it goes first.
                Object.DestroyImmediate(root);
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static void Render(Camera camera, RenderTexture target, Texture2D capture)
        {
            camera.Render();
            RenderTexture.active = target;
            capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            capture.Apply();
        }

        private static Color Pixel(Texture2D capture, float x, float y) =>
            capture.GetPixel(Mathf.RoundToInt(100f + x * 80f), Mathf.RoundToInt(100f + y * 80f));

        private static bool IsGreen(Color color, float minimum) =>
            color.g > minimum && color.r < 0.1f && color.b < 0.1f;

        private static Texture2D Texture(int width, int height, Func<int, Color> column)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = column(x);
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static SpriteRenderer Renderer(Transform parent, string name, Texture2D texture, Vector2 pivot,
            Material material)
        {
            var owner = new GameObject(name);
            owner.transform.SetParent(parent, false);
            var renderer = owner.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), pivot,
                texture.width, 0, SpriteMeshType.FullRect);
            renderer.sharedMaterial = material;
            return renderer;
        }

        // A pickup or chest root: the components they require, no gravity.
        private static GameObject Probe(Transform parent, string name, Vector3 position)
        {
            var owner = new GameObject(name);
            owner.transform.SetParent(parent, false);
            owner.transform.position = position;
            owner.AddComponent<BoxCollider2D>().isTrigger = true;
            Rigidbody2D body = owner.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            return owner;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
