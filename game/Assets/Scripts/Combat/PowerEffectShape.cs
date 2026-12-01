using System.Collections.Generic;
using TrickalFanGame.Enemy;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Combat
{
    // Small unlit meshes keep impact marks, stun stars and blanket motion independent of sprite animation.
    public sealed class PowerEffectShape : MonoBehaviour
    {
        public enum Effect { Thunder, Punch, Stun, Star, Heal }

        private static readonly Color Ink = new(0.43f, 0.23f, 0.13f);
        private static readonly Color Honey = new(1f, 0.68f, 0.24f);
        private static readonly Color Cream = new(1f, 0.89f, 0.52f);
        private static readonly Color Blue = new(0.28f, 0.62f, 1f);
        private static readonly Color Violet = new(0.59f, 0.38f, 1f);
        private static readonly Color Teal = new(0.18f, 0.89f, 0.87f);
        private static readonly Color Rose = new(1f, 0.37f, 0.55f);
        private static readonly Color White = new(1f, 0.99f, 0.91f);
        private const int ClothSegments = 10;

        private readonly List<Vector3> vertices = new(192);
        private readonly List<Color> colors = new(192);
        private readonly List<int> triangles = new(384);
        private readonly Vector2[] outline = new Vector2[2 * ClothSegments + 2];
        private Mesh mesh;
        private Effect effect;
        private Health follow;
        private SpriteRenderer body;
        private float age, lifetime, size;

        public static PowerEffectShape Create(string label, GameObject owner, Renderer sorting, int order)
        {
            Material material = CombatEffectArtwork.Material("PowerEffectShapes");
            if (material == null) return null;
            var root = new GameObject(label) { layer = owner.layer };
            SceneManager.MoveGameObjectToScene(root, owner.scene);
            var shape = root.AddComponent<PowerEffectShape>();
            shape.mesh = new Mesh { name = label };
            shape.mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = shape.mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingLayerID = sorting != null ? sorting.sortingLayerID : 0;
            renderer.sortingOrder = (sorting != null ? sorting.sortingOrder : 0) + order;
            return shape;
        }

        public static void Play(Effect style, Health target, float seconds)
        {
            if (!Application.isPlaying || target == null) return;
            BossMovementAnimator boss = target.GetComponent<BossMovementAnimator>();
            SpriteRenderer sprite = boss != null ? boss.Artwork : null;
            if (sprite == null) sprite = target.GetComponentInChildren<SpriteRenderer>();
            PowerEffectShape visual = Create(style.ToString(), target.gameObject, sprite, 5);
            if (visual == null) return;
            visual.effect = style;
            visual.body = sprite;
            visual.follow = style is Effect.Stun or Effect.Heal ? target : null;
            visual.lifetime = seconds;
            visual.size = sprite != null ? Mathf.Clamp(sprite.bounds.size.y, 0.8f, 1.7f) : 1f;
            visual.transform.position = style == Effect.Thunder
                ? target.transform.position + Vector3.up * 0.35f
                : sprite != null ? sprite.bounds.center : target.transform.position + Vector3.up * 0.4f;
            visual.Render();
        }

        private void LateUpdate()
        {
            if (lifetime <= 0f) return;
            age += Time.deltaTime;
            if (age >= lifetime ||
                ((effect is Effect.Stun or Effect.Heal) && (follow == null || follow.IsDead || !follow.isActiveAndEnabled)))
            {
                Destroy(gameObject);
                return;
            }

            Render();
        }

        public void RenderBlanket(Vector3 shoulder, float width, float height, float openness, float drag,
            float flutter, float recoil)
        {
            transform.position = shoulder;
            float half = width * 0.65f * openness;
            float depth = height * Mathf.Lerp(0.12f, 0.44f, openness);
            for (int i = 0; i <= ClothSegments; i++)
            {
                float t = i / (float)ClothSegments;
                float arch = Mathf.Sin(t * Mathf.PI);
                float shift = Mathf.Sin(flutter + t * 7f) * 0.035f + recoil * 0.06f;
                outline[i] = new Vector2(Mathf.Lerp(-half, half, t), (arch - 0.2f) * height * 0.16f);
                outline[outline.Length - 1 - i] = outline[i] +
                    new Vector2(drag * (0.12f + 0.10f * arch), -depth * (1.08f - 0.21f * arch + shift));
            }

            Clear();
            for (int i = 0; i < ClothSegments; i++)
            {
                Vector2 top = outline[i];
                Vector2 nextTop = outline[i + 1];
                Vector2 bottom = outline[outline.Length - 1 - i];
                Vector2 nextBottom = outline[outline.Length - 2 - i];
                Color cloth = Color.Lerp(Honey, Cream, 0.30f + Mathf.Sin(i * 0.68f + flutter * 0.24f) * 0.19f);
                Quad(top, nextTop, nextBottom, bottom, cloth);
                Quad(top, nextTop, Vector2.Lerp(nextTop, nextBottom, .24f), Vector2.Lerp(top, bottom, .24f), Cream);
                Stroke(bottom, nextBottom, height * .041f, Honey);
                Stroke(top, nextTop, height * .020f, Ink);
                if (i % 2 == 0)
                    Stroke(Vector2.Lerp(top, bottom, .84f), Vector2.Lerp(nextTop, nextBottom, .84f),
                        height * .016f, Cream);
            }
            Stroke(outline[0], outline[outline.Length - 1], height * .025f, Ink);
            Stroke(outline[ClothSegments], outline[ClothSegments + 1], height * .025f, Ink);
            Upload();
        }

        private void Render()
        {
            Clear();
            float t = Mathf.Clamp01(age / lifetime);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.28f, 1f, t));
            switch (effect)
            {
                case Effect.Stun:
                    FollowHead(.11f);
                    for (int i = 0; i < 3; i++)
                    {
                        float phase = age * 5f + i * Mathf.PI * 2f / 3f;
                        var center = new Vector2(Mathf.Cos(phase) * size * .29f, Mathf.Sin(phase) * size * .09f);
                        float radius = size * (.097f + Mathf.Sin(phase) * .027f);
                        float alpha = Mathf.Clamp01((1f - t) * 8f);
                        Star(center, radius * 1.22f, .45f, 4, phase, WithAlpha(Honey, alpha));
                        Star(center, radius, .38f, 4, phase, WithAlpha(White, alpha));
                    }
                    break;
                case Effect.Heal:
                    FollowHead(.10f + t * .55f);
                    float scale = size * Mathf.Lerp(.11f, .18f, Mathf.SmoothStep(0f, 1f, t * 4f));
                    Heart(scale, WithAlpha(Ink, fade));
                    Heart(scale * .83f, WithAlpha(Rose, fade));
                    Star(new Vector2(.12f, .12f), .053f, .36f, 4, 0f, WithAlpha(White, fade));
                    break;
                default:
                    Impact(t, fade);
                    break;
            }
            Upload();
        }

        private void Impact(float t, float fade)
        {
            Color accent = effect == Effect.Punch ? Blue : effect == Effect.Thunder ? Violet : Teal;
            float expansion = Mathf.SmoothStep(.48f, 1f, Mathf.Clamp01(t * 5f));
            float radius = size * expansion * (effect == Effect.Punch ? .53f : .42f);
            if (effect == Effect.Thunder) transform.localScale = new Vector3(1f, .67f, 1f);
            float core = fade * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.16f, .72f, t)));
            Star(Vector2.zero, radius, .31f, effect == Effect.Punch ? 7 : 5, .22f, WithAlpha(accent, core));
            Star(Vector2.zero, radius * .69f, .35f, 5, .33f, WithAlpha(White, core));
            for (int i = 0; i < 7; i++)
            {
                float angle = i * Mathf.PI * 2f / 7f + .39f;
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 center = direction * size * (.20f + t * (.51f + (i % 3) * .09f));
                Vector2 side = new(-direction.y, direction.x);
                float length = size * (.16f - .09f * t);
                Color shimmer = WithAlpha(i % 2 == 0 ? accent : White, fade);
                Quad(center + direction * length, center + side * length * .25f,
                    center - direction * length * .39f, center - side * length * .25f, shimmer);
            }
        }

        private void FollowHead(float extra)
        {
            if (body == null || body.sprite == null)
            {
                transform.position = follow.transform.position + Vector3.up * (0.72f + extra);
                return;
            }

            Bounds bounds = body.bounds;
            transform.position = new Vector3(bounds.center.x, bounds.max.y + extra, bounds.center.z);
        }

        private void Heart(float radius, Color color)
        {
            int first = vertices.Count;
            Add(Vector2.zero, color);
            const int segments = 20;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                float x = Mathf.Sin(a);
                float y = (13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) -
                           Mathf.Cos(4f * a)) / 16f;
                Add(new Vector2(x * x * x, y) * radius, color);
            }
            Fan(first, segments);
        }

        private void Star(Vector2 center, float radius, float inner, int points, float angle, Color color)
        {
            int first = vertices.Count;
            Add(center, color);
            int count = points * 2;
            for (int i = 0; i < count; i++)
            {
                float a = angle + i * Mathf.PI / points;
                Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * (i % 2 == 0 ? 1f : inner)), color);
            }
            Fan(first, count);
        }

        private void Fan(int first, int count)
        {
            for (int i = 0; i < count; i++)
            {
                triangles.Add(first);
                triangles.Add(first + i + 1);
                triangles.Add(first + (i + 1) % count + 1);
            }
        }

        private void Stroke(Vector2 start, Vector2 end, float width, Color color)
        {
            Vector2 delta = (end - start).normalized;
            Vector2 edge = new Vector2(-delta.y, delta.x) * (width * .5f);
            Quad(start - edge, start + edge, end + edge, end - edge, color);
        }

        private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int index = vertices.Count;
            Add(a, color);
            Add(b, color);
            Add(c, color);
            Add(d, color);
            triangles.Add(index);
            triangles.Add(index + 1);
            triangles.Add(index + 2);
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 3);
        }

        private void Add(Vector2 point, Color color)
        {
            vertices.Add(point);
            colors.Add(color);
        }

        private void Clear()
        {
            vertices.Clear();
            colors.Clear();
            triangles.Clear();
        }

        private void Upload()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private void OnDestroy() => CombatEffectArtwork.Release(mesh);
    }
}
