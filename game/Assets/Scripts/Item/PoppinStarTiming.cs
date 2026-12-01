using System;
using TrickalFanGame.Audio;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Item
{
    public sealed class PoppinStarTiming : ScriptableObject
    {
        public const string ResourceName = "PoppinStarTiming";

        [Serializable]
        public struct SoundTrack
        {
            public float offset;
            public float clipStart;
            public float length;
            public float fadeIn;
            public float fadeOut;
            public float volume;
            public bool muted;

            public float StartAt(float anchor) => Mathf.Max(0f, anchor + offset);
            public float LengthAt(float clipLength) => length < 0f ? Mathf.Max(0f, clipLength - clipStart) : length;

            public float GainAt(float elapsed)
            {
                if (muted || elapsed < 0f || elapsed >= length) return 0f;
                float attack = fadeIn > 0f ? Mathf.Clamp01(elapsed / fadeIn) : 1f;
                float release = fadeOut > 0f ? Mathf.Clamp01((length - elapsed) / fadeOut) : 1f;
                return volume * attack * release;
            }

            public int Play(CombatSfxCue cue) => muted || volume <= 0f || length == 0f ? 0 :
                CombatSfx.PlaySpan(cue, clipStart, length, fadeOut, fadeIn, volume);
        }

        [SerializeField] private float fallSeconds = PlayerPowerEffects.MeteorFallSeconds;
        [SerializeField] private SoundTrack falling = DefaultFalling;
        [SerializeField] private SoundTrack impact = DefaultImpact;

        public static SoundTrack DefaultFalling => new()
            { clipStart = 3f, length = .87f, fadeIn = .015f, fadeOut = .16f, volume = 1f };
        public static SoundTrack DefaultImpact => new()
            { clipStart = .128f, length = 1.25f, fadeIn = .005f, fadeOut = .45f, volume = 1f };

        public float FallSeconds => fallSeconds;
        public SoundTrack Falling => falling;
        public SoundTrack Impact => impact;

        public static float EndAt(float fall, SoundTrack falling, SoundTrack impact) => Mathf.Max(
            fall + PoppinStarEffect.ImpactSeconds,
            Mathf.Max(falling.StartAt(0f) + falling.length, impact.StartAt(fall) + impact.length));

#if UNITY_EDITOR
        public void SetTiming(float fall, SoundTrack fallTrack, SoundTrack impactTrack)
        {
            fallSeconds = fall;
            falling = fallTrack;
            impact = impactTrack;
        }
#endif
    }
}
