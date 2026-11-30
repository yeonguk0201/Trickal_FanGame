using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    [DisallowMultipleComponent]
    public sealed class FrontendCreditsEntryView : MonoBehaviour
    {
        [SerializeField] private TMP_Text primaryText;
        [SerializeField] private TMP_Text licenseText;
        [SerializeField] private TMP_Text usageText;

        // Menu-5: music note for BGM rows, starburst for sound effects.
        [SerializeField] private Image kindIcon;
        [SerializeField] private Sprite soundIcon;
        [SerializeField] private Sprite musicIcon;

        // A long title first shrinks to SingleLineMinimumSize, then wraps to two lines at TwoLineSize in the free space
        // above the licence line, so it never runs out of its box or into the usage pill.
        public const float SingleLineMinimumSize = 18f;
        public const float TwoLineSize = 16f;
        public const float TwoLineMaximumHeight = 46f;
        private const float TwoLineBottom = 6f;

        private bool primaryBaseCaptured;
        private float primaryBaseSize;
        private Vector2 primaryBasePosition;
        private Vector2 primaryBaseBox;

        public CreditsCatalog.Entry Entry { get; private set; }
        public TMP_Text PrimaryText => primaryText;
        public TMP_Text LicenseText => licenseText;
        public TMP_Text UsageText => usageText;

        public void ConfigureVisuals(TMP_Text primary, TMP_Text license, TMP_Text usage)
        {
            primaryText = primary;
            licenseText = license;
            usageText = usage;
        }

        public void ConfigureKindIcon(Image icon, Sprite sound, Sprite music)
        {
            kindIcon = icon;
            soundIcon = sound;
            musicIcon = music;
        }

        public void Bind(CreditsCatalog.Entry entry)
        {
            if (kindIcon != null)
            {
                bool music = entry != null && entry.usage != null &&
                             entry.usage.IndexOf("BGM", System.StringComparison.OrdinalIgnoreCase) >= 0;
                kindIcon.sprite = music ? musicIcon : soundIcon;
            }
            Entry = entry;
            if (primaryText != null)
            {
                primaryText.text = entry != null ? entry.PrimaryLine : string.Empty;
                FitPrimaryText();
            }
            if (licenseText != null) licenseText.text = entry != null ? entry.LicenseLine : string.Empty;
            if (usageText != null) usageText.text = entry != null && !string.IsNullOrWhiteSpace(entry.usage)
                ? entry.usage.Trim() : string.Empty;
        }

        private void FitPrimaryText()
        {
            RectTransform box = primaryText.rectTransform;
            if (!primaryBaseCaptured)
            {
                primaryBaseCaptured = true;
                primaryBaseSize = primaryText.fontSize;
                primaryBasePosition = box.anchoredPosition;
                primaryBaseBox = box.sizeDelta;
            }

            box.anchoredPosition = primaryBasePosition;
            box.sizeDelta = primaryBaseBox;
            primaryText.textWrappingMode = TextWrappingModes.NoWrap;
            primaryText.fontSize = primaryBaseSize;
            float width = primaryBaseBox.x;
            float preferred = primaryText.GetPreferredValues(primaryText.text).x;
            if (preferred <= width) return;

            float shrunk = Mathf.Floor(primaryBaseSize * width / preferred);
            if (shrunk >= SingleLineMinimumSize)
            {
                primaryText.fontSize = shrunk;
                if (primaryText.GetPreferredValues(primaryText.text).x <= width) return;
            }

            // Two lines: the box grows upward from just above the licence line.
            primaryText.fontSize = Mathf.Min(primaryBaseSize, TwoLineSize);
            primaryText.textWrappingMode = TextWrappingModes.Normal;
            float height = Mathf.Max(primaryBaseBox.y,
                Mathf.Min(TwoLineMaximumHeight, primaryText.GetPreferredValues(primaryText.text, width, 0f).y));
            float bottom = Mathf.Min(primaryBasePosition.y - primaryBaseBox.y * 0.5f, TwoLineBottom);
            box.sizeDelta = new Vector2(width, height);
            box.anchoredPosition = new Vector2(primaryBasePosition.x, bottom + height * 0.5f);
        }
    }
}
