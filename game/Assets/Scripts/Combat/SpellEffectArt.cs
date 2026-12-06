using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Combat
{
    // Shared pieces of the spell cast effects (앨리스의 타로카드, 앨리스의 가짜마법, 롤렛의 마술도구, 파스텔빛 소풍):
    // a root in the owner's scene and sprite children loaded from Resources/CombatEffects.
    internal static class SpellEffectArt
    {
        public const string TarotCard = "spell-tarot-card";
        public const string FakeMagicCard = "spell-fake-magic-card";
        public const string FakeMagicSkullCard = "spell-fake-magic-skull-card";
        public const string MagicTool = "spell-magic-tool";
        public const string PicnicCake = "spell-picnic-cake";

        public static T CreateRoot<T>(GameObject owner, string label) where T : MonoBehaviour
        {
            var root = new GameObject(label) { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            return root.AddComponent<T>();
        }

        public static SpriteRenderer Sprite(Component parent, string label, string resource)
        {
            var child = new GameObject(label) { layer = parent.gameObject.layer };
            child.transform.SetParent(parent.transform, false);
            Sprite[] frames = CombatEffectArtwork.Frames(resource);
            SpriteRenderer renderer = CombatEffectArtwork.Renderer(child, frames.Length > 0 ? frames[0] : null, null, 0);
            renderer.enabled = false;
            return renderer;
        }

        // Sizes a sprite to a world height, keeping the artwork's aspect; scale multiplies both sides.
        public static void Height(SpriteRenderer renderer, float height, float widthScale = 1f)
        {
            if (renderer.sprite == null) return;
            Vector3 size = renderer.sprite.bounds.size;
            float width = height * size.x / Mathf.Max(.001f, size.y);
            CombatEffectArtwork.Size(renderer, Mathf.Max(.0001f, width * widthScale), Mathf.Max(.0001f, height));
        }

        public static Vector3 HeadTop(SpriteRenderer body)
        {
            Bounds bounds = body.bounds;
            return new Vector3(bounds.center.x, bounds.max.y, body.transform.position.z);
        }

        public static void Alpha(SpriteRenderer renderer, float alpha, float shade = 1f)
        {
            renderer.color = new Color(shade, shade, shade, Mathf.Clamp01(alpha));
            renderer.enabled = renderer.sprite != null && alpha > 0f;
        }
    }
}
