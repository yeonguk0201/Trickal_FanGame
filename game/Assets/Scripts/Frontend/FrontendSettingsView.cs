using System;
using TMPro;
using TrickalFanGame.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public sealed class FrontendSettingsView : MonoBehaviour
    {
        [Header("Volume Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeLabel;
        [SerializeField] private Slider bgmVolumeSlider;
        [SerializeField] private TMP_Text bgmVolumeLabel;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TMP_Text sfxVolumeLabel;

        [Header("Display Controls")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Toggle fullscreenToggle;

        [Header("HUD Controls")]
        [SerializeField] private Toggle detailedStatsHudToggle;
        // Help-0: shows the first-room control guide (and the bomb notice) again on the next Run.
        [SerializeField] private Toggle controlGuideToggle;

        [SerializeField] private Slider statsTransparencySlider;
        [SerializeField] private TMP_Text statsTransparencyValue;
        public Slider StatsTransparencySlider => statsTransparencySlider;
        public TMP_Text StatsTransparencyValue => statsTransparencyValue;

        [SerializeField] private Slider mapTransparencySlider;
        [SerializeField] private TMP_Text mapTransparencyValue;
        public Slider MapTransparencySlider => mapTransparencySlider;
        public TMP_Text MapTransparencyValue => mapTransparencyValue;

        [Header("Navigation")]
        [SerializeField] private Button backButton;

        public Slider MasterVolumeSlider => masterVolumeSlider;
        public TMP_Text MasterVolumeLabel => masterVolumeLabel;
        public Slider BgmVolumeSlider => bgmVolumeSlider;
        public TMP_Text BgmVolumeLabel => bgmVolumeLabel;
        public Slider SfxVolumeSlider => sfxVolumeSlider;
        public TMP_Text SfxVolumeLabel => sfxVolumeLabel;
        public TMP_Dropdown ResolutionDropdown => resolutionDropdown;
        public Toggle FullscreenToggle => fullscreenToggle;
        public Toggle DetailedStatsHudToggle => detailedStatsHudToggle;
        public Toggle ControlGuideToggle => controlGuideToggle;
        public Button BackButton => backButton;

        public event Action OnBackRequested;

        public void Configure(
            Slider masterSlider, TMP_Text masterLabel,
            Slider bgmSlider, TMP_Text bgmLabel,
            Slider sfxSlider, TMP_Text sfxLabel,
            TMP_Dropdown resolution,
            Toggle fullscreen,
            Button back,
            Toggle detailedStatsHud = null)
        {
            masterVolumeSlider = masterSlider;
            masterVolumeLabel = masterLabel;
            bgmVolumeSlider = bgmSlider;
            bgmVolumeLabel = bgmLabel;
            sfxVolumeSlider = sfxSlider;
            sfxVolumeLabel = sfxLabel;
            resolutionDropdown = resolution;
            fullscreenToggle = fullscreen;
            backButton = back;
            detailedStatsHudToggle = detailedStatsHud;
        }

        public void ConfigureStatsTransparency(Slider slider, TMP_Text label)
        {
            statsTransparencySlider = slider;
            statsTransparencyValue = label;
        }

        public void ConfigureMapTransparency(Slider slider, TMP_Text label)
        {
            mapTransparencySlider = slider;
            mapTransparencyValue = label;
        }

        public void ConfigureControlGuide(Toggle toggle)
        {
            controlGuideToggle = toggle;
        }

        private void OnEnable()
        {
            LoadCurrentSettings();
            BindEvents();
            FocusMasterSlider();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void LoadCurrentSettings()
        {
            if (statsTransparencySlider != null)
            {
                statsTransparencySlider.SetValueWithoutNotify(LocalSettings.StatsTransparency);
                statsTransparencyValue.text = $"{LocalSettings.StatsTransparency}%";
            }
            if (mapTransparencySlider != null)
            {
                mapTransparencySlider.SetValueWithoutNotify(LocalSettings.MapTransparency);
                mapTransparencyValue.text = $"{LocalSettings.MapTransparency}%";
            }
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = LocalSettings.MasterVolume;
                UpdateVolumeLabel(masterVolumeLabel, LocalSettings.MasterVolume);
            }
            if (bgmVolumeSlider != null)
            {
                bgmVolumeSlider.value = LocalSettings.BgmVolume;
                UpdateVolumeLabel(bgmVolumeLabel, LocalSettings.BgmVolume);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.value = LocalSettings.SfxVolume;
                UpdateVolumeLabel(sfxVolumeLabel, LocalSettings.SfxVolume);
            }
            if (resolutionDropdown != null)
            {
                resolutionDropdown.ClearOptions();
                var options = new System.Collections.Generic.List<string>();
                foreach (var (width, height) in LocalSettings.SupportedResolutions)
                    options.Add($"{width} x {height}");
                resolutionDropdown.AddOptions(options);
                resolutionDropdown.value = LocalSettings.GetResolutionIndex();
            }
            if (fullscreenToggle != null)
                fullscreenToggle.isOn = LocalSettings.Fullscreen;
            if (detailedStatsHudToggle != null)
                detailedStatsHudToggle.isOn = LocalSettings.DetailedStatsHud;
            if (controlGuideToggle != null)
                controlGuideToggle.isOn = LocalSettings.ControlGuidePending;
        }

        private void BindEvents()
        {
            if (mapTransparencySlider != null) mapTransparencySlider.onValueChanged.AddListener(OnMapTransparencyChanged);
            if (statsTransparencySlider != null) statsTransparencySlider.onValueChanged.AddListener(OnStatsTransparencyChanged);
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.AddListener(OnBgmVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);
            if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
            if (detailedStatsHudToggle != null) detailedStatsHudToggle.onValueChanged.AddListener(OnDetailedStatsHudChanged);
            if (controlGuideToggle != null) controlGuideToggle.onValueChanged.AddListener(OnControlGuideChanged);
            if (backButton != null) backButton.onClick.AddListener(RequestBack);
        }

        private void UnbindEvents()
        {
            if (mapTransparencySlider != null) mapTransparencySlider.onValueChanged.RemoveListener(OnMapTransparencyChanged);
            if (statsTransparencySlider != null) statsTransparencySlider.onValueChanged.RemoveListener(OnStatsTransparencyChanged);
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
            if (bgmVolumeSlider != null) bgmVolumeSlider.onValueChanged.RemoveListener(OnBgmVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(OnSfxVolumeChanged);
            if (resolutionDropdown != null) resolutionDropdown.onValueChanged.RemoveListener(OnResolutionChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);
            if (detailedStatsHudToggle != null) detailedStatsHudToggle.onValueChanged.RemoveListener(OnDetailedStatsHudChanged);
            if (controlGuideToggle != null) controlGuideToggle.onValueChanged.RemoveListener(OnControlGuideChanged);
            if (backButton != null) backButton.onClick.RemoveListener(RequestBack);
        }

        private void OnStatsTransparencyChanged(float value)
        {
            LocalSettings.StatsTransparency = Mathf.RoundToInt(value);
            statsTransparencyValue.text = $"{LocalSettings.StatsTransparency}%";
        }

        private void OnMapTransparencyChanged(float value)
        {
            LocalSettings.MapTransparency = Mathf.RoundToInt(value);
            mapTransparencyValue.text = $"{LocalSettings.MapTransparency}%";
        }

        private void OnMasterVolumeChanged(float value)
        {
            LocalSettings.MasterVolume = value;
            UpdateVolumeLabel(masterVolumeLabel, value);
        }

        private void OnBgmVolumeChanged(float value)
        {
            LocalSettings.BgmVolume = value;
            UpdateVolumeLabel(bgmVolumeLabel, value);
        }

        private void OnSfxVolumeChanged(float value)
        {
            LocalSettings.SfxVolume = value;
            UpdateVolumeLabel(sfxVolumeLabel, value);
        }

        private void OnResolutionChanged(int index)
        {
            if (index < 0 || index >= LocalSettings.SupportedResolutions.Length) return;
            var (width, height) = LocalSettings.SupportedResolutions[index];
            LocalSettings.SetResolution(width, height);
            LocalSettings.ApplyDisplay();
        }

        private void OnFullscreenChanged(bool isFullscreen)
        {
            LocalSettings.Fullscreen = isFullscreen;
            LocalSettings.ApplyDisplay();
        }

        private static void OnDetailedStatsHudChanged(bool visible)
        {
            LocalSettings.DetailedStatsHud = visible;
        }

        private static void OnControlGuideChanged(bool show)
        {
            LocalSettings.ControlGuidePending = show;
        }

        private void RequestBack()
        {
            OnBackRequested?.Invoke();
        }

        public void Show()
        {
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        public void FocusMasterSlider()
        {
            if (masterVolumeSlider != null && masterVolumeSlider.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(masterVolumeSlider.gameObject);
        }

        private static void UpdateVolumeLabel(TMP_Text label, float value)
        {
            if (label != null) label.text = $"{Mathf.RoundToInt(value * 100)}%";
        }
    }
}
