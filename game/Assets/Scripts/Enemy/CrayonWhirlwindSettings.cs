using System;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Enemy
{
    // Boss-Pattern-4 (37번 §4, §6): the leap whirlwind's values. Start values to tune by Play; BossPattern4Setup writes
    // them to the prefab.
    [Serializable]
    public sealed class CrayonWhirlwindSettings
    {
        [Header("Leap")]
        // Whirlwind leap frames 0..3 on the ground, still vulnerable. Not scaled by the golden tempo.
        [Min(0.05f)] public float takeoff = 0.45f;
        // The shortest hover. The hero stays up until every whirlwind of the leap is gone, then lands.
        [Min(0.5f)] public float airTime = 3f;
        [Min(0.5f)] public float goldenAirTime = 3.5f;
        // Whirlwind actions in one leap, each of a kind drawn at random.
        [Min(1)] public int actions = 2;
        [Min(1)] public int goldenActions = 3;
        [Min(0f)] public float firstActionDelay = 0.25f;
        [Min(0.1f)] public float actionSpacing = 1.25f;
        [Min(0.1f)] public float goldenActionSpacing = 1.1f;
        // A kind already used in this leap is drawn with its weight times this, once per use.
        [Range(0f, 1f)] public float usedKindWeight = 0.6f;
        // Leap frames 3, 2, 1 as the hero comes down.
        [Min(0.05f)] public float landing = 0.25f;
        [Min(0.01f)] public float recovery = 0.7f;
        [Min(0.01f)] public float goldenRecovery = 0.6f;
        [Min(0)] public int selectionWeight = 15;
        public EnemyDamageTier damageTier = EnemyDamageTier.Light;

        [Header("Launched (A)")]
        [Min(1)] public int launchedCount = 3;
        [Min(1)] public int goldenLaunchedCount = 4;
        [Min(0.05f)] public float launchedInterval = 0.8f;
        [Min(0.05f)] public float goldenLaunchedInterval = 0.6f;
        [Min(0.1f)] public float launchedSpeed = 2.5f;
        [Min(0.1f)] public float goldenLaunchedSpeed = 3f;
        [Min(0.05f)] public float launchedHitRadius = 0.55f;
        [Min(0.1f)] public float launchedPullRadius = 3.5f;
        [Min(0.5f)] public float launchedLifetime = 7f;

        [Header("Zone (B)")]
        [Min(1)] public int zoneCount = 2;
        [Min(1)] public int goldenZoneCount = 3;
        // Forms harmlessly over this time, then lasts zoneDuration and fades over zoneFade.
        [Min(0.05f)] public float zoneWarning = 0.6f;
        [Min(0.1f)] public float zoneDuration = 5f;
        [Min(0.05f)] public float zoneFade = 0.5f;
        [Min(0.05f)] public float zoneTickRadius = 0.8f;
        [Min(0.05f)] public float zoneTickInterval = 0.5f;
        [Min(0.1f)] public float zonePullRadius = 5f;
        [Min(0f)] public float zoneSeparation = 2.5f;

        [Header("Spinning (C)")]
        [Min(1)] public int spinningCount = 4;
        [Min(1)] public int goldenSpinningCount = 6;
        [Min(0f)] public float spinningStartRadius = 0.9f;
        [Min(0.1f)] public float spinningSpreadSpeed = 1.5f;
        [Min(0.1f)] public float goldenSpinningSpreadSpeed = 1.8f;
        [Min(0f)] public float spinningTurnDegrees = 60f;
        // Out for spinningShown, gone for spinningHidden, from its start.
        [Min(0.1f)] public float spinningShown = 1.3f;
        [Min(0.05f)] public float spinningHidden = 0.4f;
        [Min(0.05f)] public float spinningHitRadius = 0.5f;
        [Min(0.1f)] public float spinningPullRadius = 3f;
        [Min(0.5f)] public float spinningLifetime = 6f;

        [Header("Suction")]
        // Speed toward a whirlwind's centre added to the player's movement (base move speed 5).
        [Min(0f)] public float launchedPull = 2f;
        [Min(0f)] public float goldenLaunchedPull = 2.4f;
        [Min(0f)] public float zonePull = 3.5f;
        [Min(0f)] public float goldenZonePull = 4f;
        // Several whirlwinds add up to at most this.
        [Min(0f)] public float pullCap = 4.5f;

        public CrayonWhirlwindSettings Clone() => (CrayonWhirlwindSettings)MemberwiseClone();
    }
}
