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
        [SerializeField] private RectTransform usagePill;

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

        // The usage pill keeps its width and top edge; long usage text wraps and the pill grows downward. Once it reaches
        // the licence line, the licence narrows to end left of the pill, and the row grows when either runs past its
        // bottom. Every element keeps its place measured from the row's top.
        public const float RowWidth = 1180f;
        public const float UsagePillRightInset = 22f;
        public const float UsagePillWidth = 250f;
        public const float UsagePillPadding = 18f;
        public const float UsageSize = 18f;
        public const float UsageWrappedSize = 16f;
        public const float UsagePillTop = 44f; // from the row centre at the base height
        public const float UsagePillMinimumHeight = 36f;
        public const float UsageTextHeight = 32f; // one line
        public const float UsagePillTextInset = 16f; // vertical, each side, for wrapped text
        public const float LicenceGap = 16f;
        public const float RowBottomMargin = 12f;

        private bool primaryBaseCaptured;
        private float primaryBaseSize;
        private Vector2 primaryBasePosition;
        private Vector2 primaryBaseBox;

        private bool rowBaseCaptured;
        private float rowBaseHeight;
        private RectTransform[] rowChildren;
        private Vector2[] rowChildBasePositions;
        private Vector2 licenceBaseBox;

        public CreditsCatalog.Entry Entry { get; private set; }
        public TMP_Text PrimaryText => primaryText;
        public TMP_Text LicenseText => licenseText;
        public TMP_Text UsageText => usageText;
        public RectTransform UsagePill => usagePill;

        public void ConfigureVisuals(TMP_Text primary, TMP_Text license, TMP_Text usage)
        {
            primaryText = primary;
            licenseText = license;
            usageText = usage;
        }

        public void ConfigureUsagePill(RectTransform pill) => usagePill = pill;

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
            CaptureRowBase();
            if (usageText != null) usageText.text = entry != null && !string.IsNullOrWhiteSpace(entry.usage)
                ? entry.usage.Trim() : string.Empty;
            if (primaryText != null)
            {
                primaryText.text = entry != null ? entry.PrimaryLine : string.Empty;
                FitPrimaryText();
            }
            if (licenseText != null) licenseText.text = entry != null ? entry.LicenseLine : string.Empty;
            FitRowHeight();
        }

        public float RowBaseHeight => rowBaseHeight;

        // Positions below are measured at the base row height; FitRowHeight shifts everything by the growth.
        private void CaptureRowBase()
        {
            if (rowBaseCaptured) return;
            rowBaseCaptured = true;
            var row = (RectTransform)transform;
            rowBaseHeight = row.sizeDelta.y;
            rowChildren = new RectTransform[row.childCount];
            rowChildBasePositions = new Vector2[row.childCount];
            for (int i = 0; i < row.childCount; i++)
            {
                rowChildren[i] = (RectTransform)row.GetChild(i);
                rowChildBasePositions[i] = rowChildren[i].anchoredPosition;
            }
            if (licenseText != null) licenceBaseBox = licenseText.rectTransform.sizeDelta;
        }

        private void FitRowHeight()
        {
            RectTransform title = primaryText != null ? primaryText.rectTransform : null;
            for (int i = 0; i < rowChildren.Length; i++)
                if (rowChildren[i] != title) rowChildren[i].anchoredPosition = rowChildBasePositions[i]; // FitPrimaryText placed the title

            float bottom = -rowBaseHeight * 0.5f + RowBottomMargin; // the lowest edge content may reach
            float pillBottom = UsagePillTop - UsagePillMinimumHeight;
            if (usageText != null && usagePill != null)
            {
                RectTransform textBox = usageText.rectTransform;
                float textWidth = UsagePillWidth - UsagePillPadding * 2f;
                usageText.textWrappingMode = TextWrappingModes.NoWrap;
                usageText.fontSize = UsageSize;
                bool wraps = usageText.GetPreferredValues(usageText.text).x > textWidth;
                usageText.fontSize = wraps ? UsageWrappedSize : UsageSize;
                usageText.textWrappingMode = TextWrappingModes.Normal;
                float textHeight = string.IsNullOrEmpty(usageText.text)
                    ? 0f : Mathf.Ceil(usageText.GetPreferredValues(usageText.text, textWidth, 0f).y);
                // One line keeps the base pill; wrapped lines get a wider inset to clear the pill's rounded rim.
                float pillHeight = wraps
                    ? Mathf.Max(UsagePillMinimumHeight, textHeight + UsagePillTextInset * 2f)
                    : UsagePillMinimumHeight;
                float textBoxHeight = wraps ? pillHeight - UsagePillTextInset * 2f : UsageTextHeight;
                usagePill.sizeDelta = new Vector2(UsagePillWidth, pillHeight);
                usagePill.anchoredPosition = new Vector2(usagePill.anchoredPosition.x, UsagePillTop - pillHeight * 0.5f);
                textBox.sizeDelta = new Vector2(textWidth, textBoxHeight);
                textBox.anchoredPosition = usagePill.anchoredPosition + new Vector2(-UsagePillPadding, 0f);
                pillBottom = UsagePillTop - pillHeight;
            }

            float lowest = pillBottom;
            if (licenseText != null)
            {
                RectTransform licence = licenseText.rectTransform;
                float licenceTop = licence.anchoredPosition.y + licenceBaseBox.y * 0.5f;
                float width = licenceBaseBox.x;
                if (pillBottom < licenceTop)
                    width = Mathf.Min(width, RowWidth - UsagePillRightInset - UsagePillWidth - LicenceGap - licence.anchoredPosition.x);
                float height = Mathf.Max(licenceBaseBox.y,
                    Mathf.Ceil(licenseText.GetPreferredValues(licenseText.text, width, 0f).y));
                licence.sizeDelta = new Vector2(width, height);
                licence.anchoredPosition = new Vector2(licence.anchoredPosition.x, licenceTop - height * 0.5f);
                lowest = Mathf.Min(lowest, licenceTop - height);
            }

            // Grow the row by however far content runs below its margin, keeping every element's distance from the top.
            float growth = Mathf.Max(0f, bottom - lowest);
            float rowHeight = rowBaseHeight + growth;
            var row = (RectTransform)transform;
            row.sizeDelta = new Vector2(row.sizeDelta.x, rowHeight);
            LayoutElement element = GetComponent<LayoutElement>();
            if (element != null) element.preferredHeight = rowHeight;
            foreach (RectTransform child in rowChildren)
                child.anchoredPosition += new Vector2(0f, growth * 0.5f);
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

            float width = primaryBaseBox.x;
            box.anchoredPosition = primaryBasePosition;
            box.sizeDelta = primaryBaseBox;
            primaryText.textWrappingMode = TextWrappingModes.NoWrap;
            primaryText.fontSize = primaryBaseSize;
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
