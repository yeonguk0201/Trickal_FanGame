using UnityEngine;

namespace TrickalFanGame.Combat
{
    // Boss-Pattern-1: the burst where the sword wave's rim meets a wall (2026-12-05 Play feedback "it looks like it
    // sinks into the wall; make it burst against it"). A flash, a half ring and shards fly back off the wall face.
    // Artwork: docs/art-prompts/crayon-sword-wave-v1/source/build_trail_burst.py. Plays once and removes itself; it
    // does not follow anything, so the boss's leap cannot cut it short.
    public sealed class CrayonSwordWaveImpactEffect : MonoBehaviour
    {
        public const string BlueArtwork = "crayon-sword-wave-burst-blue";
        public const string GoldArtwork = "crayon-sword-wave-burst-gold";
        public const int Columns = 4;
        public const int Rows = 2;
        public const int CellPixelSize = 256;
        private const float FramesPerSecond = 30f;
        // A cell is 2 x 2 world units at scale 1; the wall face is drawn 0.35 ahead of its center.
        private const float CellSize = 2f;
        private const float WallFaceOffset = 0.35f;

        private SpriteRenderer visual;
        private Sprite[] frames;
        private float age;

        // `contact` is on the wall face; `direction` points into the wall.
        public static CrayonSwordWaveImpactEffect Play(Vector2 contact, Vector2 direction, float scale, bool golden,
            Renderer sortingSource)
        {
            if (!Application.isPlaying) return null;
            Sprite[] sheet = CombatEffectArtwork.Frames(golden ? GoldArtwork : BlueArtwork, Columns, Rows);
            if (sheet.Length == 0) return null;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            var owner = new GameObject("VFX crayon sword wave impact");
            owner.transform.SetPositionAndRotation(contact - direction * (WallFaceOffset * scale),
                Quaternion.Euler(0f, 0f, angle));
            var effect = owner.AddComponent<CrayonSwordWaveImpactEffect>();
            effect.frames = sheet;
            effect.visual = CombatEffectArtwork.Renderer(owner, sheet[0], sortingSource, 3);
            CombatEffectArtwork.Size(effect.visual, CellSize * scale, CellSize * scale);
            return effect;
        }

        private void Update()
        {
            age += Time.deltaTime;
            int frame = (int)(age * FramesPerSecond);
            if (frame >= frames.Length) { Destroy(gameObject); return; }
            visual.sprite = frames[frame];
        }
    }
}
