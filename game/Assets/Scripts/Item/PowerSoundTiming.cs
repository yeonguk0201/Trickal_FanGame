using System;
using TrickalFanGame.Audio;
using UnityEngine;
using Track = TrickalFanGame.Item.PoppinStarTiming.SoundTrack;

namespace TrickalFanGame.Item
{
    public sealed class PowerSoundTiming : ScriptableObject
    {
        public const string ResourceName = "PowerSoundTiming";

        [Serializable]
        public struct Entry
        {
            public CombatSfxCue cue;
            public Track track;
        }

        [SerializeField] private Entry[] sounds = Array.Empty<Entry>();

        public static Track DefaultTrack => new() { length = -1f, volume = 1f };

        public Track Get(CombatSfxCue cue)
        {
            foreach (Entry entry in sounds)
                if (entry.cue == cue) return entry.track;
            return DefaultTrack;
        }

        public static float Anchor(CombatSfxCue cue) => cue switch
        {
            CombatSfxCue.PowerSolarPlexusHit => PlayerPowerEffects.PunchWindupSeconds,
            CombatSfxCue.PowerDivineStrike => PlayerPowerEffects.SmiteStrikeSeconds,
            _ => 0f,
        };

#if UNITY_EDITOR
        public void SetSounds(Entry[] entries) => sounds = entries;
#endif
    }
}
