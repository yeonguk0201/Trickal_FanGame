using System;
using UnityEngine;

namespace TrickalFanGame.Data
{
    public static class LocalSettings
    {
        private const string KeyMasterVolume = "Settings_MasterVolume";
        private const string KeyBgmVolume = "Settings_BgmVolume";
        private const string KeySfxVolume = "Settings_SfxVolume";
        private const string KeyFullscreen = "Settings_Fullscreen";
        private const string KeyResolutionWidth = "Settings_ResolutionWidth";
        private const string KeyResolutionHeight = "Settings_ResolutionHeight";
        private const string KeyStatsTransparency = "Settings_StatsBackgroundTransparency";
        public const int DefaultStatsTransparency = 43;
        private static int statsTransparency = DefaultStatsTransparency;

        public static int StatsTransparency
        {
            get => statsTransparency;
            set
            {
                int percent = Mathf.Clamp(value, 0, 100);
                if (statsTransparency == percent) return;
                statsTransparency = percent;
                PlayerPrefs.SetInt(KeyStatsTransparency, percent);
                PlayerPrefs.Save();
                DetailedStatsHudChanged?.Invoke();
            }
        }

        private const string KeyMapTransparency = "Settings_MinimapBackgroundTransparency";
        public const int DefaultMapTransparency = 4;
        private static int mapTransparency = DefaultMapTransparency;
        public static event Action MapTransparencyChanged;

        // Percentage of the floor visible through the map background. Markers remain opaque.
        public static int MapTransparency
        {
            get => mapTransparency;
            set
            {
                int percent = Mathf.Clamp(value, 0, 100);
                if (mapTransparency == percent) return;
                mapTransparency = percent;
                PlayerPrefs.SetInt(KeyMapTransparency, percent);
                PlayerPrefs.Save();
                MapTransparencyChanged?.Invoke();
            }
        }

        private const string KeyDetailedStatsHud = "Settings_DetailedStatsHud";
        private const string KeyControlGuidePending = "Settings_ControlGuidePending";
        private const string KeyBombNoticePending = "Settings_BombNoticePending";

        public const float DefaultVolume = 1f;
        public const int DefaultWidth = 1920;
        public const int DefaultHeight = 1080;
        public const bool DefaultFullscreen = true;
        public const bool DefaultDetailedStatsHud = false;
        // Help-0: the first Run's first room shows the short control guide, and the first bomb pickup shows the bomb
        // key. Both are one-shot; the settings toggle turns them on again for the next Run.
        public const bool DefaultControlGuidePending = true;

        public static readonly (int width, int height)[] SupportedResolutions =
        {
            (1280, 720),
            (1920, 1080),
            (2560, 1440)
        };

        private static float masterVolume = DefaultVolume;
        private static float bgmVolume = DefaultVolume;
        private static float sfxVolume = DefaultVolume;
        private static bool fullscreen = DefaultFullscreen;
        private static int resolutionWidth = DefaultWidth;
        private static int resolutionHeight = DefaultHeight;
        private static bool detailedStatsHud = DefaultDetailedStatsHud;
        private static bool controlGuidePending = DefaultControlGuidePending;
        private static bool bombNoticePending = DefaultControlGuidePending;

        public static event Action AudioVolumeChanged;
        public static event Action DetailedStatsHudChanged;

        public static float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeyMasterVolume, masterVolume);
                PlayerPrefs.Save();
                AudioVolumeChanged?.Invoke();
            }
        }

        public static float BgmVolume
        {
            get => bgmVolume;
            set
            {
                bgmVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeyBgmVolume, bgmVolume);
                PlayerPrefs.Save();
                AudioVolumeChanged?.Invoke();
            }
        }

        public static float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeySfxVolume, sfxVolume);
                PlayerPrefs.Save();
                AudioVolumeChanged?.Invoke();
            }
        }

        public static bool Fullscreen
        {
            get => fullscreen;
            set
            {
                if (fullscreen == value) return;
                fullscreen = value;
                PlayerPrefs.SetInt(KeyFullscreen, fullscreen ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static int ResolutionWidth
        {
            get => resolutionWidth;
            private set => resolutionWidth = value;
        }

        public static int ResolutionHeight
        {
            get => resolutionHeight;
            private set => resolutionHeight = value;
        }

        public static bool DetailedStatsHud
        {
            get => detailedStatsHud;
            set
            {
                if (detailedStatsHud == value) return;
                detailedStatsHud = value;
                PlayerPrefs.SetInt(KeyDetailedStatsHud, detailedStatsHud ? 1 : 0);
                PlayerPrefs.Save();
                DetailedStatsHudChanged?.Invoke();
            }
        }

        // Help-0: whether the next Run's first room shows the control guide. Turning it on in the settings also shows
        // the bomb notice again on the next bomb pickup.
        public static bool ControlGuidePending
        {
            get => controlGuidePending;
            set
            {
                if (value) BombNoticePending = true;
                if (controlGuidePending == value) return;
                controlGuidePending = value;
                PlayerPrefs.SetInt(KeyControlGuidePending, controlGuidePending ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        // Help-0: whether the next bomb pickup shows the "F로 폭탄 놓기" notice.
        public static bool BombNoticePending
        {
            get => bombNoticePending;
            set
            {
                if (bombNoticePending == value) return;
                bombNoticePending = value;
                PlayerPrefs.SetInt(KeyBombNoticePending, bombNoticePending ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void SetResolution(int width, int height)
        {
            if (!IsValidResolution(width, height))
                throw new ArgumentOutOfRangeException(nameof(width), $"Unsupported display resolution: {width}x{height}");
            if (resolutionWidth == width && resolutionHeight == height) return;
            resolutionWidth = width;
            resolutionHeight = height;
            PlayerPrefs.SetInt(KeyResolutionWidth, width);
            PlayerPrefs.SetInt(KeyResolutionHeight, height);
            PlayerPrefs.Save();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Load()
        {
            masterVolume = PlayerPrefs.GetFloat(KeyMasterVolume, DefaultVolume);
            bgmVolume = PlayerPrefs.GetFloat(KeyBgmVolume, DefaultVolume);
            sfxVolume = PlayerPrefs.GetFloat(KeySfxVolume, DefaultVolume);
            fullscreen = PlayerPrefs.GetInt(KeyFullscreen, DefaultFullscreen ? 1 : 0) == 1;
            resolutionWidth = PlayerPrefs.GetInt(KeyResolutionWidth, DefaultWidth);
            resolutionHeight = PlayerPrefs.GetInt(KeyResolutionHeight, DefaultHeight);
            statsTransparency = Mathf.Clamp(PlayerPrefs.GetInt(KeyStatsTransparency, DefaultStatsTransparency), 0, 100);
            mapTransparency = Mathf.Clamp(PlayerPrefs.GetInt(KeyMapTransparency, DefaultMapTransparency), 0, 100);
            detailedStatsHud = PlayerPrefs.GetInt(KeyDetailedStatsHud, DefaultDetailedStatsHud ? 1 : 0) == 1;
            controlGuidePending = PlayerPrefs.GetInt(KeyControlGuidePending, DefaultControlGuidePending ? 1 : 0) == 1;
            bombNoticePending = PlayerPrefs.GetInt(KeyBombNoticePending, DefaultControlGuidePending ? 1 : 0) == 1;

            if (!IsValidResolution(resolutionWidth, resolutionHeight))
            {
                resolutionWidth = DefaultWidth;
                resolutionHeight = DefaultHeight;
            }

            ApplyDisplay();
            AudioVolumeChanged?.Invoke();
            MapTransparencyChanged?.Invoke();
            DetailedStatsHudChanged?.Invoke();
        }

        public static void ApplyDisplay()
        {
            FullScreenMode mode = fullscreen
                ? FullScreenMode.FullScreenWindow
                : FullScreenMode.Windowed;
            Screen.SetResolution(resolutionWidth, resolutionHeight, mode);
        }

        public static bool IsValidResolution(int width, int height)
        {
            foreach (var (w, h) in SupportedResolutions)
            {
                if (w == width && h == height) return true;
            }
            return false;
        }

        public static int GetResolutionIndex()
        {
            for (int i = 0; i < SupportedResolutions.Length; i++)
            {
                if (SupportedResolutions[i].width == resolutionWidth &&
                    SupportedResolutions[i].height == resolutionHeight)
                    return i;
            }
            return 1; // Default to 1920x1080
        }

        public static void ResetToDefaults()
        {
            MasterVolume = DefaultVolume;
            BgmVolume = DefaultVolume;
            SfxVolume = DefaultVolume;
            Fullscreen = DefaultFullscreen;
            SetResolution(DefaultWidth, DefaultHeight);
            StatsTransparency = DefaultStatsTransparency;
            MapTransparency = DefaultMapTransparency;
            DetailedStatsHud = DefaultDetailedStatsHud;
        }
    }
}
