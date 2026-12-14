using TMPro;
using TrickalFanGame.Room;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Wave-0 (docs/42): "WAVE 2/3" at the top of the screen when a wave of a multi-wave room begins. A later wave
    // counts down after landing, using the same scaled deadline as its spawn markers.
    [DisallowMultipleComponent]
    public sealed class GameWaveBannerView : MonoBehaviour
    {
        public const string LabelFormat = "WAVE {0}/{1}";
        public const float DefaultDisplaySeconds = 1.8f;
        public const float DefaultFadeSeconds = 0.2f;
        public const float BannerScale = 1.45f;
        private const float DropSeconds = RoomController.WaveDropSeconds;
        private const float DropHeight = 230f;
        private Vector2 restingPosition;

        public const float NumberPivotY = 0.76f;
        private const float SettleSeconds = 0.34f;
        private const float SwingPeriod = 0.65f;

        [SerializeField] private TMP_Text current;
        [SerializeField] private TMP_Text total;
        [SerializeField] private Image numberArt;
        [SerializeField] private Image countArt;
        [SerializeField] private Sprite[] numbers;
        [SerializeField] private Sprite[] counts;
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Image label;
        [SerializeField, Min(0.1f)] private float displaySeconds = DefaultDisplaySeconds;
        [SerializeField, Min(0f)] private float fadeSeconds = DefaultFadeSeconds;

        [SerializeField] private CanvasGroup countdown;
        [SerializeField] private Image ring;
        [SerializeField] private Image digit;
        [SerializeField] private Sprite[] seconds;
        private RoomController sourceRoom;
        private bool counting;
        private float remainingSeconds;

        public CanvasGroup Countdown => countdown;
        public Image Ring => ring;
        public Image Digit => digit;

        public void ConfigureCountdown(CanvasGroup row, Image gauge, Image counter, Sprite[] digits)
        {
            countdown = row;
            ring = gauge;
            digit = counter;
            seconds = digits;
            countdown.alpha = 0f;
        }

        public CanvasGroup CanvasGroup => canvasGroup;
        public Image Label => label;
        public Image NumberArt => numberArt;
        public Image CountArt => countArt;
        public TMP_Text Current => current;
        public TMP_Text Total => total;
        public float DisplaySeconds => displaySeconds;
        public bool IsShowing { get; private set; }
        public int ShownWave { get; private set; }
        public int ShownWaveCount { get; private set; }

        public static string Format(int waveNumber, int waveCount) =>
            string.Format(LabelFormat, Mathf.Max(1, waveNumber), Mathf.Max(1, waveCount));

        public void Configure(CanvasGroup configuredCanvasGroup, Image configuredLabel, TMP_Text number, TMP_Text count,
            Image numberImage, Image countImage, Sprite[] numberSprites, Sprite[] countSprites)
        {
            canvasGroup = configuredCanvasGroup;
            label = configuredLabel;
            displaySeconds = DefaultDisplaySeconds;
            current = number;
            total = count;
            numberArt = numberImage;
            countArt = countImage;
            numbers = numberSprites;
            counts = countSprites;
            Hide();
        }

        private void OnEnable()
        {
            RoomController.WaveAnnounced += HandleWaveAnnounced;
            Hide();
        }

        private void OnDisable()
        {
            RoomController.WaveAnnounced -= HandleWaveAnnounced;
            Hide();
        }

        private void HandleWaveAnnounced(RoomController room, int waveNumber, int waveCount)
        {
            Show(waveNumber, waveCount, room.IsWaveIncoming ? room : null);
        }

        public void Show(int waveNumber, int waveCount, RoomController incoming = null)
        {
            if (!IsShowing) restingPosition = ((RectTransform)transform).anchoredPosition;
            ShownWave = waveNumber;
            ShownWaveCount = waveCount;
            SetNumber(current, numberArt, numbers, Mathf.Max(1, waveNumber), "");
            SetNumber(total, countArt, counts, Mathf.Max(1, waveCount), "/");
            sourceRoom = incoming;
            counting = incoming != null;
            remainingSeconds = counting ? incoming.IncomingWaveRemaining : displaySeconds;
            IsShowing = true;
            Apply();
        }

        // Keep custom encounters with two-digit wave counts readable without clamping them.
        private static void SetNumber(TMP_Text fallback, Image art, Sprite[] sprites, int value, string prefix)
        {
            bool useArt = value <= sprites.Length && sprites[value - 1] != null;
            art.enabled = useArt;
            fallback.enabled = !useArt;
            if (useArt) art.sprite = sprites[value - 1];
            else fallback.text = prefix + value;
        }

        private void LateUpdate()
        {
            if (!IsShowing) return;
            if (!counting)
            {
                Advance(Mathf.Min(Time.unscaledDeltaTime, GameFloorNameView.MaxFrameStep));
                return;
            }

            // LateUpdate sees skips, deaths and room exits from this frame before drawing.
            if (sourceRoom == null || sourceRoom.IncomingWaveNumber != ShownWave ||
                !sourceRoom.isActiveAndEnabled)
            {
                Hide();
                return;
            }
            remainingSeconds = sourceRoom.IncomingWaveRemaining;
            Apply();
        }

        public void Advance(float unscaledDeltaTime)
        {
            if (!IsShowing || unscaledDeltaTime <= 0f) return;
            remainingSeconds -= unscaledDeltaTime;
            if (remainingSeconds <= 0f) Hide();
            else Apply();
        }

        private void Apply()
        {
            // No fade-in: the top edge of the screen reveals the falling banner.
            canvasGroup.alpha = fadeSeconds > 0f ? Mathf.Clamp01(remainingSeconds / fadeSeconds) : 1f;
            float elapsed = (counting ? RoomController.WaveTransitionSeconds : displaySeconds) - remainingSeconds;
            countdown.alpha = counting ? Mathf.SmoothStep(0f, 1f, (elapsed - DropSeconds) / 0.12f) : 0f;
            if (counting)
            {
                float left = Mathf.Min(RoomController.WaveCountdownSeconds, remainingSeconds);
                int value = Mathf.Clamp(Mathf.CeilToInt(left), 1, seconds.Length);
                digit.sprite = seconds[value - 1];
                digit.rectTransform.localScale = Vector3.one * Mathf.SmoothStep(1.46f, 1f, (value - left) / 0.24f);
                ring.fillAmount = left / RoomController.WaveCountdownSeconds;
            }
            float afterLanding = Mathf.Max(0f, elapsed - DropSeconds);
            if (elapsed < DropSeconds)
            {
                float t = elapsed / DropSeconds;
                PoseBanner(DropHeight * (1f - t * t), 1f - 0.10f * t, 1f + 0.21f * t);
            }
            else
            {
                // Compress on contact, spring up and land a second time.
                float crush = Mathf.SmoothStep(0f, 1f, afterLanding / 0.055f);
                float rebound = Mathf.SmoothStep(0f, 1f, (afterLanding - 0.055f) / 0.105f);
                float settle = Mathf.SmoothStep(0f, 1f, (afterLanding - 0.16f) / 0.14f);
                float arc = Mathf.Clamp01((afterLanding - 0.055f) / 0.245f);
                float y = -13f * crush * (1f - rebound) + 4f * 21f * arc * (1f - arc);
                PoseBanner(y, 0.90f + 0.30f * crush - 0.24f * rebound + 0.04f * settle,
                    1.21f - 0.44f * crush + 0.32f * rebound - 0.09f * settle);
            }

            // Start the number's own pop and swing at contact, while it is fully visible.
            float shrink = 1f - Mathf.InverseLerp(0.09f, SettleSeconds, afterLanding);
            float swingTime = Mathf.Max(0f, afterLanding - SettleSeconds);
            float clockwise = 10f * Mathf.Sin(2f * Mathf.PI * swingTime / SwingPeriod)
                              * Mathf.Exp(-swingTime / 0.82f);
            PoseNumber(1f + 0.34f * shrink * shrink, clockwise);
        }

        private void PoseBanner(float offset, float width, float height)
        {
            ((RectTransform)transform).anchoredPosition = restingPosition + Vector2.up * offset;
            transform.localScale = new Vector3(BannerScale * width, BannerScale * height, 1f);
        }

        private void PoseNumber(float scale, float clockwise)
        {
            RectTransform rect = current.rectTransform;
            rect.localScale = Vector3.one * scale;
            rect.anchoredPosition = Vector2.up * ((NumberPivotY - 0.5f) * rect.sizeDelta.y * scale);
            rect.localRotation = Quaternion.Euler(0f, 0f, -clockwise);
        }

        private void Hide()
        {
            if (IsShowing) PoseBanner(0f, 1f, 1f);
            counting = false;
            sourceRoom = null;
            if (countdown != null) countdown.alpha = 0f;
            IsShowing = false;
            remainingSeconds = 0f;
            if (current != null) PoseNumber(1f, 0f);
            if (canvasGroup == null) return;
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }
}
