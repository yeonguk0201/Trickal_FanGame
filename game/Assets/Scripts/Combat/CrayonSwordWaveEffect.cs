using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Boss-Pattern-1 sword wave: the crescent-moon energy wave that flies on from the dash rift (2026-12-05). Its own
    // artwork, rendered in Blender (docs/art-prompts/crayon-sword-wave-v1): blue for the hero, gold for the golden hero,
    // grown by the golden rift's scale. The runtime moves it and owns the damage; this only draws. Separate layers:
    // the crescent, three fading afterimages a step behind it, and a light smear stretched from the start up to it
    // (2026-12-05 Play feedback "it looks like one frame sliding"). Walls hide only what has gone into them
    // (CrayonSwordWave.shader); the runtime plays CrayonSwordWaveImpactEffect where the rim meets a wall.
    public sealed class CrayonSwordWaveEffect : MonoBehaviour
    {
        public const string BlueArtwork = "crayon-sword-wave-blue";
        public const string GoldArtwork = "crayon-sword-wave-gold";
        public const string BlueTrailArtwork = "crayon-sword-wave-trail-blue";
        public const string GoldTrailArtwork = "crayon-sword-wave-trail-gold";
        public const string ShaderName = "CrayonSwordWave";
        public const int Columns = 6;
        public const int Rows = 2;
        // Frames 0-3 unfurl the rim, 4-11 loop while it flies.
        public const int OpeningFrames = 4;
        public const int LoopFrames = 8;
        public const float FramesPerSecond = 30f;
        // One cell is 5.6 x 6 world units (448 x 480 px) at scale 1; the rim's circle is 5 across.
        public const int CellPixelWidth = 448;
        public const int CellPixelHeight = 480;
        public const float CellWidth = 5.6f;
        public const float CellHeight = 6f;
        public const float RimRadius = 2.5f;
        // The apex of the leading edge, ahead of the cell's center along the flight.
        public const float ApexOffset = 2.25f;
        // How far behind the apex the drawing reaches (the cell's back edge), at scale 1.
        public const float Depth = ApexOffset + CellWidth * 0.5f;
        // The wall lanes cover the cell's height; the shader's WALL_LANES must match.
        public const int WallLanes = 17;
        public const float HalfLaneSpan = CellHeight * 0.5f;
        // The smear image is 384 x 352 for 4.8 x 4.4; it is stretched along the flight and drawn this tall.
        public const int TrailPixelWidth = 384;
        public const int TrailPixelHeight = 352;
        private const float TrailHeight = 3.8f;
        private const float TrailMaxLength = 5f;
        // The smear's bright head tucks under the crescent's thick front.
        private const float TrailJoin = 0.55f;
        private static readonly float[] AfterimageAlphas = { 0.42f, 0.24f, 0.11f };
        private const float AfterimageGap = 0.42f;
        private const float WallEdgeSoftness = 0.15f;
        private const float FadeOutSeconds = 0.1f;

        private static readonly int WaveFrameId = Shader.PropertyToID("_WaveFrame");
        private static readonly int WaveLanesId = Shader.PropertyToID("_WaveLanes");
        private static readonly int WallDistanceId = Shader.PropertyToID("_WallDistance");

        private SpriteRenderer crescent;
        private SpriteRenderer trail;
        private SpriteRenderer[] afterimages;
        private Sprite[] frames;
        private float scale;
        private float age;
        private float alpha = 1f;
        private float fadeAge = -1f;
        private Vector2 fadeVelocity;

        // `front` is where the leading edge's apex starts; it faces `direction`. `wallDistances` (WallLanes values) are
        // measured from `front` along `direction`, lane 0 at -HalfLaneSpan * scale across, the last at +.
        public static CrayonSwordWaveEffect Show(Vector2 front, Vector2 direction, float scale, bool golden,
            float[] wallDistances, Renderer sortingSource)
        {
            if (!Application.isPlaying) return null;
            Sprite[] sheet = CombatEffectArtwork.Frames(golden ? GoldArtwork : BlueArtwork, Columns, Rows);
            Sprite[] trailSprite = CombatEffectArtwork.Frames(golden ? GoldTrailArtwork : BlueTrailArtwork,
                pivot: new Vector2(1f, 0.5f));
            if (sheet.Length < OpeningFrames + LoopFrames) return null;

            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            var owner = new GameObject("VFX crayon sword wave");
            owner.transform.SetPositionAndRotation(front, Quaternion.Euler(0f, 0f, angle));
            var effect = owner.AddComponent<CrayonSwordWaveEffect>();
            effect.frames = sheet;
            effect.scale = scale;
            if (trailSprite.Length > 0)
            {
                effect.trail = effect.Layer("Trail", trailSprite[0], sortingSource, 0, -TrailJoin * scale);
                effect.trail.enabled = false;
            }
            effect.afterimages = new SpriteRenderer[AfterimageAlphas.Length];
            for (int index = 0; index < effect.afterimages.Length; index++)
            {
                effect.afterimages[index] = effect.Layer($"Afterimage {index + 1}", sheet[0], sortingSource, 1,
                    -ApexOffset * scale);
                CombatEffectArtwork.Size(effect.afterimages[index], CellWidth * scale, CellHeight * scale);
                effect.afterimages[index].enabled = false;
            }
            effect.crescent = effect.Layer("Crescent", sheet[0], sortingSource, 2, -ApexOffset * scale);
            CombatEffectArtwork.Size(effect.crescent, CellWidth * scale, CellHeight * scale);
            effect.ApplyWalls(front, direction, wallDistances);
            effect.Refresh();
            return effect;
        }

        private SpriteRenderer Layer(string layerName, Sprite sprite, Renderer sortingSource, int orderOffset, float x)
        {
            var child = new GameObject(layerName);
            child.transform.SetParent(transform, false);
            child.transform.localPosition = new Vector3(x, 0f, 0f);
            return CombatEffectArtwork.Renderer(child, sprite, sortingSource, orderOffset);
        }

        private void ApplyWalls(Vector2 front, Vector2 direction, float[] wallDistances)
        {
            Material material = CombatEffectArtwork.Material(ShaderName);
            if (material == null || wallDistances == null || wallDistances.Length != WallLanes) return;
            float span = HalfLaneSpan * scale;
            foreach (SpriteRenderer renderer in Renderers())
            {
                renderer.sharedMaterial = material;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetVector(WaveFrameId, new Vector4(front.x, front.y, direction.x, direction.y));
                block.SetVector(WaveLanesId, new Vector4(-span, 2f * span / (WallLanes - 1), WallEdgeSoftness, 0f));
                block.SetFloatArray(WallDistanceId, wallDistances);
                renderer.SetPropertyBlock(block);
            }
        }

        private System.Collections.Generic.IEnumerable<SpriteRenderer> Renderers()
        {
            if (crescent != null) yield return crescent;
            if (trail != null) yield return trail;
            if (afterimages == null) yield break;
            foreach (SpriteRenderer afterimage in afterimages)
                if (afterimage != null) yield return afterimage;
        }

        // `travelled` is how far the apex has come from the start; the smear and afterimages never reach behind it.
        public void MoveTo(Vector2 front, float travelled)
        {
            transform.position = front;
            Travelled = travelled;
        }

        private float Travelled { get; set; }

        // Fades out; at the end of its reach it drifts on while fading (walls still cut it), otherwise it stops.
        public void Finish(Vector2 velocity)
        {
            if (fadeAge >= 0f) return;
            fadeAge = 0f;
            fadeVelocity = velocity;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (fadeAge >= 0f)
            {
                fadeAge += Time.deltaTime;
                transform.position += (Vector3)(fadeVelocity * Time.deltaTime);
                Travelled += fadeVelocity.magnitude * Time.deltaTime;
                alpha = 1f - fadeAge / FadeOutSeconds;
                if (alpha <= 0f) { Destroy(gameObject); return; }
            }
            Refresh();
        }

        private void Refresh()
        {
            int frame = (int)(age * FramesPerSecond);
            Sprite sprite = frames[frame < OpeningFrames ? frame : OpeningFrames + (frame - OpeningFrames) % LoopFrames];
            crescent.sprite = sprite;
            crescent.color = new Color(1f, 1f, 1f, alpha);
            for (int index = 0; index < afterimages.Length; index++)
            {
                float back = (index + 1) * AfterimageGap * scale;
                SpriteRenderer afterimage = afterimages[index];
                afterimage.enabled = Travelled > back;
                if (!afterimage.enabled) continue;
                afterimage.sprite = sprite;
                afterimage.transform.localPosition = new Vector3(-ApexOffset * scale - back, 0f, 0f);
                afterimage.color = new Color(1f, 1f, 1f, AfterimageAlphas[index] * alpha);
            }
            if (trail == null) return;
            float length = Mathf.Min(Travelled - TrailJoin * scale, TrailMaxLength * scale);
            trail.enabled = length > 0.1f;
            if (!trail.enabled) return;
            CombatEffectArtwork.Size(trail, length, TrailHeight * scale);
            trail.color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
