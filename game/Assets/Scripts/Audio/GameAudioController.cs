using System;
using System.Collections.Generic;
using TrickalFanGame.Data;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TrickalFanGame.Audio
{
    public sealed class GameAudioController : MonoBehaviour
    {
        public const string FrontendSceneName = "FrontendScene";
        public const string GameSceneName = "SampleScene";

        // Sound-0: one combat cue. Volume and the retrigger guard are data, so
        // the mix can be tuned without touching code. A volume of 0 — which is
        // what an unfilled entry holds — plays at full level instead of
        // silently muting the cue; silence a cue by leaving its clip empty.
        [Serializable]
        public struct CombatSfxEntry
        {
            public CombatSfxCue cue;
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
            [Min(0f)] public float minimumInterval;
        }

        [SerializeField] private AudioClip homeBgm;
        [SerializeField] private AudioClip combatBgm;
        [SerializeField] private AudioClip bossBgm;
        // Music-1 (2026-12-06): the run's end, the shop-like rooms and the chapel have tracks of their own.
        // A boss's own tracks sit on its BossController; bossBgm is the fallback for a boss without one.
        [SerializeField] private AudioClip gameOverBgm;
        [SerializeField] private AudioClip victoryBgm;
        [SerializeField] private AudioClip shopBgm;
        [SerializeField] private AudioClip chapelBgm;
        // Music-1 (2026-12-07 사용자 결정): a track can play quieter than the BGM setting, by clip. A clip not listed,
        // or listed at 0, plays at full level.
        [Serializable]
        public struct MusicVolumeEntry
        {
            public AudioClip clip;
            [Range(0f, 1f)] public float volume;
        }

        [SerializeField] private MusicVolumeEntry[] musicVolumes = Array.Empty<MusicVolumeEntry>();
        [SerializeField] private AudioClip uiClick;
        [SerializeField] private AudioSource bgmSource;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private CombatSfxEntry[] combatSfx = Array.Empty<CombatSfxEntry>();

        // Sound-2: a cue that has to stop when its moment ends (a falling
        // whistle cut by the landing, the wind of a meteor cut by its impact)
        // cannot ride the shared one-shot source, so it gets a voice of its own.
        private sealed class Voice
        {
            public AudioSource Source;
            public int Handle;
            public CombatSfxCue Cue;
            public float Volume;
            public float FadeStartedAt = -1f;
            public float FadeSeconds;
            // Sound pass 2026-11-21: a voice told to fade out on its own at this time (-1 = never).
            public float StopAt = -1f;
            public float StopFadeSeconds;
            // Sound pass 2026-11-22: a multiplier the caller changes while the voice plays (a loop heard by distance).
            public float Gain = 1f;
            // Defeat-6 sound (2026-11-30): a voice that rises from silence over FadeInSeconds after FadeInStartedAt.
            public float FadeInStartedAt = -1f;
            public float FadeInSeconds;
        }

        // Sound pass 2026-11-21: cues asked for with a delay, the later layers of one moment.
        private readonly List<(float At, CombatSfxCue Cue)> pendingCues = new();

        // Sound pass 2026-11-22: the ambience (CombatAmbienceAudio) can hold up to eleven loops at once: one per
        // hazard kind and one each for up to four 쥬비 and four 잠복형.
        private const int MaximumVoices = 20;
        private readonly List<Voice> voices = new();
        private int nextVoiceHandle;

        private readonly HashSet<Button> boundButtons = new();
        private readonly HashSet<Button> cancelButtons = new();
        private readonly Dictionary<CombatSfxCue, float> nextCueTime = new();
        private readonly Dictionary<CombatSfxCue, int> cuePlayCounts = new();
        private float nextButtonScanTime;

        public static GameAudioController Instance { get; private set; }
        public AudioClip HomeBgm => homeBgm;
        public AudioClip CombatBgm => combatBgm;
        public AudioClip BossBgm => bossBgm;
        public AudioClip GameOverBgm => gameOverBgm;
        public AudioClip VictoryBgm => victoryBgm;
        public AudioClip ShopBgm => shopBgm;
        public AudioClip ChapelBgm => chapelBgm;
        public IReadOnlyList<MusicVolumeEntry> MusicVolumes => musicVolumes;
        public AudioClip UiClick => uiClick;
        public AudioSource BgmSource => bgmSource;
        public AudioSource SfxSource => sfxSource;
        public AudioClip CurrentBgm => bgmSource != null ? bgmSource.clip : null;
        public int UiClickPlayCount { get; private set; }
        public int UiCancelPlayCount { get; private set; }
        public IReadOnlyList<CombatSfxEntry> CombatSfx => combatSfx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        public void Configure(AudioClip configuredHomeBgm, AudioClip configuredCombatBgm,
            AudioClip configuredUiClick, AudioSource configuredBgmSource, AudioSource configuredSfxSource,
            AudioClip configuredBossBgm = null)
        {
            homeBgm = configuredHomeBgm;
            combatBgm = configuredCombatBgm;
            bossBgm = configuredBossBgm;
            uiClick = configuredUiClick;
            bgmSource = configuredBgmSource;
            sfxSource = configuredSfxSource;
            ConfigureSources();
        }

        public void ConfigureMusic(AudioClip configuredGameOverBgm, AudioClip configuredVictoryBgm,
            AudioClip configuredShopBgm, AudioClip configuredChapelBgm)
        {
            gameOverBgm = configuredGameOverBgm;
            victoryBgm = configuredVictoryBgm;
            shopBgm = configuredShopBgm;
            chapelBgm = configuredChapelBgm;
        }

        public void ConfigureMusicVolumes(MusicVolumeEntry[] entries)
        {
            musicVolumes = entries ?? Array.Empty<MusicVolumeEntry>();
            ApplyVolumes();
        }

        public float GetMusicVolume(AudioClip clip)
        {
            if (clip == null) return 1f;
            foreach (MusicVolumeEntry entry in musicVolumes)
                if (entry.clip == clip && entry.volume > 0f)
                    return Mathf.Clamp01(entry.volume);
            return 1f;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Instance.MergeClips(homeBgm, combatBgm, bossBgm, uiClick, combatSfx);
                Instance.MergeMusic(gameOverBgm, victoryBgm, shopBgm, chapelBgm, musicVolumes);
                Instance.ApplySceneAudio(SceneManager.GetActiveScene().name);
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            // Sound pass 2026-11-22: the movement and hazard loops follow whatever room is showing, so they live
            // on the one controller that survives scene loads.
            if (Application.isPlaying && GetComponent<CombatAmbienceAudio>() == null)
                gameObject.AddComponent<CombatAmbienceAudio>();
            ConfigureSources();
            LocalSettings.AudioVolumeChanged += ApplyVolumes;
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyVolumes();
            ApplySceneAudio(SceneManager.GetActiveScene().name);
            RefreshButtonBindings();
        }

        private void Update()
        {
            TickVoices(Time.unscaledTime);
            TickRoomMusic();
            TickBgm(Time.unscaledTime);
            TickPendingCues(Time.unscaledTime);
            // Esc backs out of whatever is open (the pause menu, the shop, a
            // frontend page), so it always sounds as a cancel.
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true) PlayUiCancel();
            if (Time.unscaledTime < nextButtonScanTime) return;
            nextButtonScanTime = Time.unscaledTime + 0.5f;
            RefreshButtonBindings();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            LocalSettings.AudioVolumeChanged -= ApplyVolumes;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnbindButtons();
            Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopLoopingVoices();
            ApplySceneAudio(scene.name);
            UnbindButtons();
            RefreshButtonBindings();
        }

        public void ApplySceneAudio(string sceneName)
        {
            // A scene change ends any boss music, pending start or fade the last scene left behind.
            ClearBgmSchedule();
            IsBossMusic = false;
            IsRunEndMusic = false;
            // Music-1: a new scene is a new run (or none), so the room lookup and the floor track's place restart.
            musicSceneName = sceneName;
            roomMusicProgress = null;
            nextRoomMusicSearchAt = -1f;
            roomMusicKey = null;
            roomMusicKind = RoomMusicKind.Floor;
            floorMusicTime = 0f;
            ApplyVolumes();
            AudioClip next = ResolveBgmForScene(sceneName);
            if (bgmSource == null || next == null || bgmSource.clip == next && bgmSource.isPlaying) return;
            bgmSource.Stop();
            bgmSource.clip = next;
            bgmSource.Play();
            ApplyVolumes();
        }

        // Boss-Music: the boss room has a track of its own. Entering it cuts the floor music so the VS cue
        // plays alone, and the boss track starts once that cue is over. The portal out fades the boss track
        // under the screen wipe and brings the floor music back as the screen opens. All timing is unscaled,
        // because the intro and the wipe both run with game time stopped.
        public const float BossEntryFadeSeconds = 0.25f;
        // 2026-12-07 사용자 결정: the boss track rises slowly once the VS cue is over.
        public const float BossMusicFadeInSeconds = 1.5f;
        public const float FloorMusicFadeInSeconds = 0.8f;

        private float bgmFade = 1f;
        private float bgmFadeFrom = 1f;
        private float bgmFadeTo = 1f;
        private float bgmFadeStartedAt = -1f;
        private float bgmFadeSeconds;
        private bool stopBgmWhenFaded;
        private AudioClip pendingBgm;
        private float pendingBgmAt = -1f;
        private float pendingBgmFadeIn;

        public bool IsBossMusic { get; private set; }
        public bool IsBgmStartPending => pendingBgm != null && pendingBgmAt >= 0f;
        public AudioClip PendingBgm => pendingBgm;
        public float BgmFade => bgmFade;

        // A boss intro has begun: silence whatever plays quickly (the floor music, or the last boss's track when
        // the development panel jumps between boss rooms). The boss track waits for StartBossMusic.
        public void EnterBossMusic()
        {
            if (IsRunEndMusic) return;
            IsBossMusic = true;
            ClearBgmSchedule();
            FadeBgmTo(0f, BossEntryFadeSeconds, true);
        }

        // Starts the boss track `delay` seconds from now. A second call while the start is pending or the
        // track is already playing does nothing, so the VS cue and the end of the intro can both ask for it.
        // A scene not yet given the boss track falls back to its own music rather than staying silent.
        // Music-1: `bossTrack` is the boss's own track (BossController.BossMusic); without one the shared boss track
        // plays.
        public void StartBossMusic(float delay, AudioClip bossTrack = null)
        {
            AudioClip track = bossTrack != null ? bossTrack
                : bossBgm != null ? bossBgm : ResolveBgmForScene(SceneManager.GetActiveScene().name);
            if (bgmSource == null || track == null || IsRunEndMusic) return;
            if (!IsBossMusic) EnterBossMusic();
            if (pendingBgm == track && IsBgmStartPending ||
                bgmSource.clip == track && bgmSource.isPlaying && !stopBgmWhenFaded) return;
            pendingBgm = track;
            pendingBgmAt = Time.unscaledTime + Mathf.Max(0f, delay);
            pendingBgmFadeIn = BossMusicFadeInSeconds;
        }

        // Leaving through the portal: fade the boss track out over `fadeOutSeconds` and start the floor music
        // again `resumeAfter` seconds from now. Without boss music this leaves the floor music alone.
        public void LeaveBossMusic(float fadeOutSeconds, float resumeAfter)
        {
            if (!IsBossMusic) return;
            IsBossMusic = false;
            pendingBgm = null;
            pendingBgmAt = -1f;
            FadeBgmTo(0f, fadeOutSeconds, true);
            AudioClip floorMusic = ResolveCurrentMusic();
            if (floorMusic == null || bgmSource == null) return;
            pendingBgm = floorMusic;
            pendingBgmAt = Time.unscaledTime + Mathf.Max(0f, resumeAfter);
            pendingBgmFadeIn = FloorMusicFadeInSeconds;
        }

        private void FadeBgmTo(float target, float seconds, bool stopWhenSilent)
        {
            stopBgmWhenFaded = stopWhenSilent && target <= 0f;
            if (seconds <= 0f || bgmSource == null || !bgmSource.isPlaying)
            {
                bgmFadeStartedAt = -1f;
                bgmFade = target;
                if (stopBgmWhenFaded && bgmSource != null) StopBgmKeepingPlace();
                stopBgmWhenFaded = false;
                ApplyVolumes();
                return;
            }

            bgmFadeFrom = bgmFade;
            bgmFadeTo = target;
            bgmFadeSeconds = seconds;
            bgmFadeStartedAt = Time.unscaledTime;
        }

        private void ClearBgmSchedule()
        {
            pendingBgm = null;
            pendingBgmAt = -1f;
            bgmFadeStartedAt = -1f;
            stopBgmWhenFaded = false;
            bgmFade = 1f;
        }

        private void TickBgm(float now)
        {
            if (bgmFadeStartedAt >= 0f)
            {
                float t = Mathf.Clamp01((now - bgmFadeStartedAt) / Mathf.Max(0.001f, bgmFadeSeconds));
                bgmFade = Mathf.Lerp(bgmFadeFrom, bgmFadeTo, t);
                if (t >= 1f)
                {
                    bgmFadeStartedAt = -1f;
                    if (stopBgmWhenFaded && bgmSource != null) StopBgmKeepingPlace();
                    stopBgmWhenFaded = false;
                }

                ApplyVolumes();
            }

            if (!IsBgmStartPending || now < pendingBgmAt || bgmSource == null) return;
            AudioClip next = pendingBgm;
            float fadeIn = pendingBgmFadeIn;
            pendingBgm = null;
            pendingBgmAt = -1f;
            StopBgmKeepingPlace();
            bgmSource.clip = next;
            bgmFade = 0f;
            bgmSource.Play();
            // Music-1: the floor track picks up where a shop, chapel or boss room left it.
            if (next == combatBgm && floorMusicTime > 0f && next.length > 0f)
                bgmSource.time = Mathf.Repeat(floorMusicTime, next.length);
            FadeBgmTo(1f, fadeIn, false);
            ApplyVolumes();
        }

        public AudioClip ResolveBgmForScene(string sceneName)
        {
            return sceneName == GameSceneName ? combatBgm : homeBgm;
        }

        // Music-1 (2026-12-06 사용자 결정): the shop, the 골디 shop and every treasure room (the key-locked one and a
        // secret room with the 3-pick reward) play the shop track; an
        // open 교단 plays the chapel track; every other room keeps the floor track. Moving between them fades the
        // last track out and the next one in, and the floor track resumes where it stopped.
        public enum RoomMusicKind
        {
            Floor,
            Shop,
            Chapel,
        }

        public const float RoomMusicFadeOutSeconds = 0.5f;
        public const float RoomMusicFadeInSeconds = 0.8f;
        // The run's end: the music playing fades out, then the GAME OVER or VICTORY track fades in.
        public const float RunEndFadeOutSeconds = 1.2f;
        public const float RunEndFadeInSeconds = 1.5f;
        // A boss changing form: its first track fades out under the change, the second fades in once it is over.
        public const float BossPhaseFadeOutSeconds = 1.2f;
        public const float BossPhaseFadeInSeconds = 0.8f;
        private const float RoomMusicSearchInterval = 0.5f;

        private string musicSceneName;
        private TrickalFanGame.Room.RunProgress roomMusicProgress;
        private float nextRoomMusicSearchAt = -1f;
        private string roomMusicKey;
        private RoomMusicKind roomMusicKind;
        private float floorMusicTime;

        public bool IsRunEndMusic { get; private set; }
        public RoomMusicKind CurrentRoomMusic => roomMusicKind;
        public float FloorMusicTime => floorMusicTime;

        public static RoomMusicKind ResolveRoomMusic(TrickalFanGame.Room.GeneratedRoomNode node,
            TrickalFanGame.Room.RunProgress progress)
        {
            if (node == null) return RoomMusicKind.Floor;
            // 2026-12-07 사용자 결정: the treasure room next to the first floor's start keeps the floor track.
            if (IsStartTreasureRoom(node)) return RoomMusicKind.Floor;
            if (node.Role is TrickalFanGame.Room.GeneratedRoomRole.Shop or TrickalFanGame.Room.GeneratedRoomRole.Treasure ||
                node.IsGoldiShop)
                return RoomMusicKind.Shop;
            if (node.Role != TrickalFanGame.Room.GeneratedRoomRole.Secret) return RoomMusicKind.Floor;
            // A secret room is a treasure room (its 3-pick reward altar, as RoomGraphAssembler shows it) unless it is
            // the chapel: an open chapel plays its own track, the one the player was thrown out of keeps the floor's.
            return TrickalFanGame.Room.ChapelRooms.Status(node, progress) switch
            {
                TrickalFanGame.Room.ChapelRoomStatus.Open => RoomMusicKind.Chapel,
                TrickalFanGame.Room.ChapelRoomStatus.Closed => RoomMusicKind.Floor,
                _ => RoomMusicKind.Shop,
            };
        }

        public static bool IsStartTreasureRoom(TrickalFanGame.Room.GeneratedRoomNode node) =>
            node != null && node.Role == TrickalFanGame.Room.GeneratedRoomRole.Treasure &&
            node.FloorNumber == TrickalFanGame.Room.FloorGenerator.StartTreasureFloor;

        public AudioClip ResolveRoomMusicClip(RoomMusicKind kind)
        {
            AudioClip clip = kind switch
            {
                RoomMusicKind.Shop => shopBgm,
                RoomMusicKind.Chapel => chapelBgm,
                _ => null,
            };
            return clip != null ? clip : combatBgm;
        }

        // The track the current place asks for when no boss and no run's end holds the music.
        public AudioClip ResolveCurrentMusic()
        {
            string sceneName = musicSceneName ?? SceneManager.GetActiveScene().name;
            return sceneName == GameSceneName ? ResolveRoomMusicClip(roomMusicKind) : ResolveBgmForScene(sceneName);
        }

        // Sets the room the music follows. Verification calls it directly; in play TickRoomMusic reads the room
        // from RunProgress.
        public void SetRoomMusic(RoomMusicKind kind)
        {
            roomMusicKind = kind;
            if (IsBossMusic || IsRunEndMusic || bgmSource == null) return;
            AudioClip desired = ResolveCurrentMusic();
            if (desired == null) return;
            if (IsBgmStartPending ? pendingBgm == desired
                    : bgmSource.clip == desired && bgmSource.isPlaying && !stopBgmWhenFaded)
                return;
            CrossfadeTo(desired, RoomMusicFadeOutSeconds, RoomMusicFadeInSeconds);
        }

        private void TickRoomMusic()
        {
            if (!Application.isPlaying || musicSceneName != GameSceneName) return;
            if (roomMusicProgress == null)
            {
                if (Time.unscaledTime < nextRoomMusicSearchAt) return;
                nextRoomMusicSearchAt = Time.unscaledTime + RoomMusicSearchInterval;
                roomMusicProgress = FindFirstObjectByType<TrickalFanGame.Room.RunProgress>();
                if (roomMusicProgress == null) return;
            }

            TrickalFanGame.Room.RunProgress progress = roomMusicProgress;
            string key = progress.CurrentFloor > 0 && progress.CurrentRoom > 0
                ? TrickalFanGame.Room.FloorGenerator.BuildRoomId(progress.CurrentFloor, progress.CurrentRoom) +
                  (progress.IsExpelledFromChapel ? "/expelled" : string.Empty)
                : null;
            if (key == roomMusicKey) return;
            roomMusicKey = key;
            SetRoomMusic(ResolveRoomMusic(FindRoom(progress), progress));
        }

        private static TrickalFanGame.Room.GeneratedRoomNode FindRoom(TrickalFanGame.Room.RunProgress progress)
        {
            if (progress == null || progress.GeneratedGraph == null || progress.CurrentFloor <= 0 ||
                progress.CurrentRoom <= 0)
                return null;
            string roomId = TrickalFanGame.Room.FloorGenerator.BuildRoomId(progress.CurrentFloor, progress.CurrentRoom);
            foreach (TrickalFanGame.Room.GeneratedRoomNode node in progress.GeneratedGraph.Nodes)
                if (node != null && string.Equals(node.RoomId, roomId, StringComparison.Ordinal))
                    return node;
            return null;
        }

        // The player died (cleared = false) or the last boss fell (cleared = true): whatever plays fades out and the
        // GAME OVER or VICTORY track fades in after it, `delay` seconds from now at the earliest. It holds until the
        // next scene, so no room or boss change takes the music back.
        public void PlayRunEndMusic(bool cleared, float delay = 0f)
        {
            AudioClip track = cleared ? victoryBgm : gameOverBgm;
            if (IsRunEndMusic || bgmSource == null || track == null) return;
            IsRunEndMusic = true;
            IsBossMusic = false;
            CrossfadeTo(track, RunEndFadeOutSeconds, RunEndFadeInSeconds, delay);
        }

        // Called every frame while a boss fights. A boss with a second-phase track fades its first track out while
        // it changes form and starts the second track once the new phase begins.
        public void FollowBossPhase(AudioClip phaseTwoTrack, bool changingForm, bool reachedPhaseTwo)
        {
            if (!IsBossMusic || IsRunEndMusic || phaseTwoTrack == null || bgmSource == null) return;
            if (reachedPhaseTwo)
            {
                if (IsBgmStartPending ? pendingBgm == phaseTwoTrack
                        : bgmSource.clip == phaseTwoTrack && bgmSource.isPlaying && !stopBgmWhenFaded)
                    return;
                CrossfadeTo(phaseTwoTrack, BossPhaseFadeOutSeconds, BossPhaseFadeInSeconds);
                return;
            }

            if (!changingForm || bgmSource.clip == phaseTwoTrack) return;
            pendingBgm = null;
            pendingBgmAt = -1f;
            if (bgmSource.isPlaying && !stopBgmWhenFaded) FadeBgmTo(0f, BossPhaseFadeOutSeconds, true);
        }

        // Fades what plays out over `fadeOut` and starts `next` with a `fadeIn` once it is silent (and no sooner
        // than `delay`). Nothing playing starts `next` right away.
        private void CrossfadeTo(AudioClip next, float fadeOut, float fadeIn, float delay = 0f)
        {
            bool audible = bgmSource.isPlaying && bgmFade > 0f;
            float silentAt = 0f;
            if (audible)
            {
                // A fade-out already under way keeps its own pace.
                if (!(stopBgmWhenFaded && bgmFadeStartedAt >= 0f)) FadeBgmTo(0f, fadeOut, true);
                silentAt = bgmFadeStartedAt >= 0f
                    ? Mathf.Max(0f, bgmFadeStartedAt + bgmFadeSeconds - Time.unscaledTime)
                    : 0f;
            }
            else if (bgmSource.isPlaying)
            {
                StopBgmKeepingPlace();
            }

            pendingBgm = next;
            pendingBgmAt = Time.unscaledTime + Mathf.Max(silentAt, delay);
            pendingBgmFadeIn = fadeIn;
        }

        // Stops the music source, remembering how far the floor track got.
        private void StopBgmKeepingPlace()
        {
            if (bgmSource == null) return;
            if (bgmSource.clip != null && bgmSource.clip == combatBgm && bgmSource.isPlaying)
                floorMusicTime = bgmSource.time;
            bgmSource.Stop();
        }

        public void ApplyVolumes()
        {
            if (bgmSource != null)
                bgmSource.volume = LocalSettings.MasterVolume * LocalSettings.BgmVolume * bgmFade *
                                   GetMusicVolume(bgmSource.clip);
            if (sfxSource != null) sfxSource.volume = LocalSettings.MasterVolume * LocalSettings.SfxVolume;
        }

        public void PlayUiClick()
        {
            UiClickPlayCount++;
            if (sfxSource != null && uiClick != null) sfxSource.PlayOneShot(uiClick);
        }

        // Sound-2: backing out with a back, cancel, close or resume button, or Esc.
        public void PlayUiCancel()
        {
            UiCancelPlayCount++;
            PlayCombatCue(CombatSfxCue.UiCancel);
        }

        // Buttons are named by what they do, and the ones that back out of a
        // screen carry Back, Cancel, Close or Resume in their names.
        public static bool IsCancelButtonName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            return objectName.EndsWith("BackButton", StringComparison.Ordinal) ||
                   objectName.Equals("Back", StringComparison.OrdinalIgnoreCase) ||
                   objectName.IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Close", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   objectName.IndexOf("Resume", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public void ConfigureCombatSfx(CombatSfxEntry[] entries)
        {
            combatSfx = entries ?? Array.Empty<CombatSfxEntry>();
            nextCueTime.Clear();
        }

        public AudioClip GetCombatClip(CombatSfxCue cue)
        {
            return TryGetCombatEntry(cue, out CombatSfxEntry entry) ? entry.clip : null;
        }

        public int GetCombatCuePlayCount(CombatSfxCue cue)
        {
            return cuePlayCounts.TryGetValue(cue, out int count) ? count : 0;
        }

        // Sound-0: a hit sound can be asked for several times in one frame (an
        // explosion catching four enemies), and identical one-shots stacked on
        // the same frame read as one loud click rather than four hits. The
        // per-cue interval drops the repeats; it runs on unscaled time so hit
        // stop does not hold the guard open.
        public bool PlayCombatCue(CombatSfxCue cue)
        {
            if (!TryGetCombatEntry(cue, out CombatSfxEntry entry) || entry.clip == null) return false;
            float now = Time.unscaledTime;
            if (nextCueTime.TryGetValue(cue, out float readyAt) && now < readyAt) return false;
            nextCueTime[cue] = now + Mathf.Max(0f, entry.minimumInterval);
            cuePlayCounts[cue] = GetCombatCuePlayCount(cue) + 1;
            if (sfxSource != null)
                sfxSource.PlayOneShot(entry.clip, entry.volume > 0f ? Mathf.Clamp01(entry.volume) : 1f);
            return true;
        }

        // Plays a cue on a voice of its own and returns a handle to stop it
        // with, or 0 when nothing played. The retrigger guard applies as it
        // does to a one-shot. With every voice busy the oldest is taken over.
        // A looping voice (the dash run) keeps going until it is stopped.
        // `pitch` plays the clip faster (and higher) as Unity's AudioSource
        // pitch does; 1 is the clip as recorded.
        // `startAt` begins that many seconds into the clip (wrapped), so several copies of one loop do not play in step.
        public int PlayCombatVoice(CombatSfxCue cue, bool loop = false, float pitch = 1f, float gain = 1f,
            float startAt = 0f, bool wrapStart = true)
        {
            if (!TryGetCombatEntry(cue, out CombatSfxEntry entry) || entry.clip == null) return 0;
            float now = Time.unscaledTime;
            if (nextCueTime.TryGetValue(cue, out float readyAt) && now < readyAt) return 0;
            nextCueTime[cue] = now + Mathf.Max(0f, entry.minimumInterval);
            cuePlayCounts[cue] = GetCombatCuePlayCount(cue) + 1;

            Voice voice = voices.Find(candidate => candidate.Source != null && !candidate.Source.isPlaying);
            if (voice == null && voices.Count < MaximumVoices)
            {
                AudioSource source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.ignoreListenerPause = true;
                voice = new Voice { Source = source };
                voices.Add(voice);
            }

            if (voice == null)
            {
                voice = voices[0];
                foreach (Voice candidate in voices)
                    if (candidate.Handle < voice.Handle) voice = candidate;
            }

            voice.Handle = ++nextVoiceHandle;
            voice.Cue = cue;
            voice.Volume = entry.volume > 0f ? Mathf.Clamp01(entry.volume) : 1f;
            voice.FadeStartedAt = -1f;
            voice.StopAt = -1f;
            voice.FadeInStartedAt = -1f;
            voice.Gain = Mathf.Clamp(gain, 0f, 2f);
            voice.Source.Stop();
            voice.Source.loop = loop;
            voice.Source.pitch = pitch > 0f ? pitch : 1f;
            voice.Source.clip = entry.clip;
            voice.Source.volume = voice.Volume * SfxLevel * voice.Gain;
            if (wrapStart)
                voice.Source.time = startAt > 0f ? Mathf.Repeat(startAt, Mathf.Max(0.01f, entry.clip.length - 0.01f)) : 0f;
            else
                voice.Source.timeSamples = Mathf.Clamp(Mathf.RoundToInt(startAt * entry.clip.frequency), 0, entry.clip.samples - 1);
            voice.Source.Play();
            return voice.Handle;
        }

        // Sound pass 2026-11-22: whether a voice handle still plays its own sound (not finished, not taken over).
        public bool IsCombatVoicePlaying(int handle)
        {
            if (handle <= 0) return false;
            foreach (Voice voice in voices)
                if (voice.Handle == handle) return voice.Source != null && voice.Source.isPlaying;
            return false;
        }

        // Sound pass 2026-11-22: scales a playing voice's volume (0-1) from the next frame on.
        public void SetCombatVoiceGain(int handle, float gain)
        {
            if (handle <= 0) return;
            foreach (Voice voice in voices)
            {
                if (voice.Handle != handle) continue;
                voice.Gain = Mathf.Clamp01(gain);
                return;
            }
        }

        // Defeat-6 sound (2026-11-30): makes a voice that just started rise from silence over `seconds`.
        public void FadeInCombatVoice(int handle, float seconds)
        {
            if (handle <= 0 || seconds <= 0f) return;
            foreach (Voice voice in voices)
            {
                if (voice.Handle != handle || voice.Source == null || !voice.Source.isPlaying) continue;
                voice.FadeInStartedAt = Time.unscaledTime;
                voice.FadeInSeconds = seconds;
                voice.Source.volume = 0f;
                return;
            }
        }

        // Fades a voice out. A handle that has been taken over is ignored, so a
        // late stop never cuts another sound short. The stop does not depend on
        // isPlaying: a voice that reads as not playing for a moment (focus loss,
        // a start the mixer has not picked up yet) would otherwise be skipped,
        // its handle dropped by the caller, and a loop left running for good.
        public void StopCombatVoice(int handle, float fadeSeconds = 0.08f)
        {
            if (handle <= 0) return;
            foreach (Voice voice in voices)
            {
                if (voice.Handle != handle || voice.Source == null) continue;
                if (fadeSeconds <= 0f || !voice.Source.isPlaying) voice.Source.Stop();
                else if (voice.FadeStartedAt < 0f)
                {
                    voice.FadeStartedAt = Time.unscaledTime;
                    voice.FadeSeconds = fadeSeconds;
                }
                return;
            }
        }

        // No loop (enemy wings, hazards, the dash run, the water stream) belongs to the next scene; a one-shot such
        // as a defeat sound may carry over and ends by itself, so only loops are cut on a scene change.
        public int StopLoopingVoices()
        {
            int stopped = 0;
            foreach (Voice voice in voices)
            {
                if (voice.Source == null || !voice.Source.loop || !voice.Source.isPlaying) continue;
                voice.Source.Stop();
                stopped++;
            }

            return stopped;
        }

        // Stops every looping voice of `cue` whose handle is not in `held`: a loop whose owner lost track of it.
        // Returns how many were stopped.
        public int StopUnheldLoops(CombatSfxCue cue, ICollection<int> held, float fadeSeconds = 0.08f)
        {
            int stopped = 0;
            foreach (Voice voice in voices)
            {
                if (voice.Source == null || !voice.Source.loop || voice.Cue != cue || voice.Handle <= 0) continue;
                if (!voice.Source.isPlaying || held.Contains(voice.Handle)) continue;
                StopCombatVoice(voice.Handle, fadeSeconds);
                stopped++;
            }

            return stopped;
        }

        // Sound pass 2026-11-21: lets a voice play for `delay` seconds and then fade out over
        // `fadeSeconds`, without the caller having to come back for it.
        public void StopCombatVoiceAfter(int handle, float delay, float fadeSeconds)
        {
            if (handle <= 0) return;
            foreach (Voice voice in voices)
            {
                if (voice.Handle != handle || voice.Source == null || !voice.Source.isPlaying) continue;
                voice.StopAt = Time.unscaledTime + Mathf.Max(0f, delay);
                voice.StopFadeSeconds = Mathf.Max(0f, fadeSeconds);
                return;
            }
        }

        // Sound pass 2026-11-21: plays a cue `delay` seconds from now (unscaled, like the
        // guards), so one moment can be layered from several clips.
        public void PlayCombatCueAfter(CombatSfxCue cue, float delay)
        {
            if (delay <= 0f)
            {
                PlayCombatCue(cue);
                return;
            }

            pendingCues.Add((Time.unscaledTime + delay, cue));
        }

        public int PendingCueCount => pendingCues.Count;

        private void TickPendingCues(float now)
        {
            for (int i = pendingCues.Count - 1; i >= 0; i--)
            {
                if (now < pendingCues[i].At) continue;
                CombatSfxCue cue = pendingCues[i].Cue;
                pendingCues.RemoveAt(i);
                PlayCombatCue(cue);
            }
        }

        private static float SfxLevel => LocalSettings.MasterVolume * LocalSettings.SfxVolume;

        private void TickVoices(float now)
        {
            foreach (Voice voice in voices)
            {
                if (voice.Source == null || !voice.Source.isPlaying) continue;
                if (voice.StopAt >= 0f && now >= voice.StopAt && voice.FadeStartedAt < 0f)
                {
                    voice.StopAt = -1f;
                    if (voice.StopFadeSeconds <= 0f)
                    {
                        voice.Source.Stop();
                        continue;
                    }

                    voice.FadeStartedAt = now;
                    voice.FadeSeconds = voice.StopFadeSeconds;
                }

                float fade = 1f;
                if (voice.FadeStartedAt >= 0f)
                {
                    fade = 1f - Mathf.Clamp01((now - voice.FadeStartedAt) / Mathf.Max(0.001f, voice.FadeSeconds));
                    if (fade <= 0f)
                    {
                        voice.Source.Stop();
                        continue;
                    }
                }

                if (voice.FadeInStartedAt >= 0f)
                {
                    float rise = Mathf.Clamp01((now - voice.FadeInStartedAt) / Mathf.Max(0.001f, voice.FadeInSeconds));
                    fade *= rise;
                    if (rise >= 1f) voice.FadeInStartedAt = -1f;
                }

                voice.Source.volume = voice.Volume * SfxLevel * fade * voice.Gain;
            }
        }

        private bool TryGetCombatEntry(CombatSfxCue cue, out CombatSfxEntry entry)
        {
            for (int i = 0; i < combatSfx.Length; i++)
            {
                if (combatSfx[i].cue != cue) continue;
                entry = combatSfx[i];
                return true;
            }

            entry = default;
            return false;
        }

        public bool IsButtonBound(Button button)
        {
            return button != null && boundButtons.Contains(button);
        }

        public bool IsCancelButtonBound(Button button)
        {
            return button != null && cancelButtons.Contains(button);
        }

        public void RefreshButtonBindings()
        {
            Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Button button in buttons)
            {
                if (button == null || !boundButtons.Add(button)) continue;
                if (IsCancelButtonName(button.gameObject.name))
                {
                    cancelButtons.Add(button);
                    button.onClick.AddListener(PlayUiCancel);
                }
                else button.onClick.AddListener(PlayUiClick);
            }
        }

        private void UnbindButtons()
        {
            foreach (Button button in boundButtons)
            {
                if (button == null) continue;
                button.onClick.RemoveListener(PlayUiClick);
                button.onClick.RemoveListener(PlayUiCancel);
            }
            boundButtons.Clear();
            cancelButtons.Clear();
        }

        private void MergeClips(AudioClip configuredHomeBgm, AudioClip configuredCombatBgm, AudioClip configuredBossBgm,
            AudioClip configuredUiClick, CombatSfxEntry[] configuredCombatSfx)
        {
            if (configuredHomeBgm != null) homeBgm = configuredHomeBgm;
            if (configuredCombatBgm != null) combatBgm = configuredCombatBgm;
            if (configuredBossBgm != null) bossBgm = configuredBossBgm;
            if (configuredUiClick != null) uiClick = configuredUiClick;
            // The surviving controller keeps whichever table has cues, so the
            // scene that carries the combat sounds can load in either order.
            if (configuredCombatSfx is { Length: > 0 } && combatSfx.Length == 0)
            {
                combatSfx = configuredCombatSfx;
                nextCueTime.Clear();
            }
        }

        private void MergeMusic(AudioClip configuredGameOverBgm, AudioClip configuredVictoryBgm,
            AudioClip configuredShopBgm, AudioClip configuredChapelBgm, MusicVolumeEntry[] configuredMusicVolumes)
        {
            if (configuredMusicVolumes is { Length: > 0 }) musicVolumes = configuredMusicVolumes;
            if (configuredGameOverBgm != null) gameOverBgm = configuredGameOverBgm;
            if (configuredVictoryBgm != null) victoryBgm = configuredVictoryBgm;
            if (configuredShopBgm != null) shopBgm = configuredShopBgm;
            if (configuredChapelBgm != null) chapelBgm = configuredChapelBgm;
        }

        private void ConfigureSources()
        {
            if (bgmSource != null)
            {
                bgmSource.playOnAwake = false;
                bgmSource.loop = true;
                bgmSource.spatialBlend = 0f;
            }
            if (sfxSource != null)
            {
                sfxSource.playOnAwake = false;
                sfxSource.loop = false;
                sfxSource.spatialBlend = 0f;
                sfxSource.ignoreListenerPause = true;
            }
        }
    }
}
