using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Help-0 (docs/42): the 도움말 screen opened from the home menu. The left column lists one tab per HelpCatalog
    // topic; clicking a tab shows its screenshot, title and description on the right. Hovering never changes the
    // shown topic (beta feedback F8 7: only a click selects). Help-0 setup builds the objects and references.
    public sealed class FrontendHelpView : MonoBehaviour
    {
        public const string ScreenTitle = "도움말";
        public const string MissingScreenshotLabel = "스크린샷 준비 중";
        public static readonly Color TabActiveColor = FrontendCodexView.TabActiveColor;
        public static readonly Color TabActiveText = FrontendCodexView.TabActiveText;
        public static readonly Color TabIdleColor = FrontendCodexView.TabIdleColor;
        // The orange of a hand-drawn note on a screenshot.
        public static readonly Color CalloutColor = new(1f, 0.56f, 0.16f, 1f);
        public const float CalloutLineWidth = 4f;
        public const float CalloutBoxPadding = 6f;
        public static readonly Vector2 CalloutLabelPadding = new(28f, 12f);

        [SerializeField] private HelpCatalog catalog;
        [SerializeField] private Button backButton;
        [SerializeField] private ScrollRect tabScroll;
        [SerializeField] private RectTransform tabContent;
        [SerializeField] private Button tabTemplate;
        [SerializeField] private Image screenshot;
        [SerializeField] private GameObject screenshotPlaceholder;
        [SerializeField] private TMP_Text topicTitle;
        [SerializeField] private ScrollRect bodyScroll;
        [SerializeField] private TMP_Text bodyText;
        [Header("Callouts and text-only layout")]
        [SerializeField] private RectTransform screenshotFrame;
        [SerializeField] private RectTransform calloutLayer;
        [SerializeField] private RectTransform calloutTemplate;
        [SerializeField] private Vector2 titlePosition;
        [SerializeField] private Vector2 textOnlyTitlePosition;
        [SerializeField] private Rect bodyRect;
        [SerializeField] private Rect textOnlyBodyRect;

        private readonly List<Button> tabs = new();
        private readonly List<RectTransform> callouts = new();
        private bool listening;

        public HelpCatalog Catalog => catalog;
        public Button BackButton => backButton;
        public RectTransform TabContent => tabContent;
        public Button TabTemplate => tabTemplate;
        public Image Screenshot => screenshot;
        public GameObject ScreenshotPlaceholder => screenshotPlaceholder;
        public TMP_Text TopicTitle => topicTitle;
        public ScrollRect BodyScroll => bodyScroll;
        public TMP_Text BodyText => bodyText;
        public IReadOnlyList<Button> Tabs => tabs;
        public RectTransform ScreenshotFrame => screenshotFrame;
        public IReadOnlyList<RectTransform> CalloutViews => callouts;
        public int SelectedIndex { get; private set; }
        public HelpTopic SelectedTopic => TopicAt(SelectedIndex);

        public event Action OnBackRequested;

        public void ConfigureCatalog(HelpCatalog configuredCatalog) => catalog = configuredCatalog;

        public void ConfigureControls(Button back, ScrollRect tabList, RectTransform tabListContent, Button template)
        {
            backButton = back;
            tabScroll = tabList;
            tabContent = tabListContent;
            tabTemplate = template;
        }

        public void ConfigureDetail(Image picture, GameObject placeholder, TMP_Text title, ScrollRect body,
            TMP_Text bodyLabel)
        {
            screenshot = picture;
            screenshotPlaceholder = placeholder;
            topicTitle = title;
            bodyScroll = body;
            bodyText = bodyLabel;
        }

        // bodyArea / textOnlyBodyArea: centre (x, y) and size (width, height) of the description pane.
        public void ConfigureLayout(RectTransform frame, RectTransform noteLayer, RectTransform noteTemplate,
            Vector2 title, Vector2 textOnlyTitle, Rect bodyArea, Rect textOnlyBodyArea)
        {
            screenshotFrame = frame;
            calloutLayer = noteLayer;
            calloutTemplate = noteTemplate;
            titlePosition = title;
            textOnlyTitlePosition = textOnlyTitle;
            bodyRect = bodyArea;
            textOnlyBodyRect = textOnlyBodyArea;
        }

        private void OnEnable()
        {
            FrontendHomeView.AddArtwork(transform, FrontendHomeView.LibraryArtworkKey);
            if (!listening && backButton != null)
            {
                listening = true;
                backButton.onClick.AddListener(RequestBack);
            }
        }

        private void OnDestroy()
        {
            if (listening && backButton != null) backButton.onClick.RemoveListener(RequestBack);
        }

        // Rebuilds the tabs on every open, so an edited catalog shows at once.
        public void Show()
        {
            gameObject.SetActive(true);
            Refresh();
            Focus(SelectedIndex < tabs.Count ? tabs[SelectedIndex] : backButton);
        }

        public void Hide() => gameObject.SetActive(false);

        public void Refresh()
        {
            BuildTabs();
            Select(Mathf.Clamp(SelectedIndex, 0, Mathf.Max(0, TopicCount - 1)));
        }

        public int TopicCount => catalog != null ? catalog.Topics.Count : 0;

        private HelpTopic TopicAt(int index) =>
            catalog != null && index >= 0 && index < catalog.Topics.Count ? catalog.Topics[index] : null;

        public void Select(int index)
        {
            SelectedIndex = index;
            for (int i = 0; i < tabs.Count; i++) Paint(tabs[i], i == index);
            LinkBack();
            HelpTopic topic = TopicAt(index);
            bool textOnly = topic != null && topic.IsTextOnly;
            Sprite picture = textOnly ? null : topic?.Screenshot;
            ApplyLayout(textOnly);
            if (screenshot != null)
            {
                screenshot.sprite = picture;
                screenshot.enabled = picture != null;
                screenshot.preserveAspect = false;
                if (picture != null) FitPicture(topic.PictureArea, picture);
            }
            if (screenshotPlaceholder != null)
                screenshotPlaceholder.SetActive(topic != null && !textOnly && picture == null);
            BuildCallouts(picture != null ? topic.Callouts : null);
            if (topicTitle != null) topicTitle.text = topic?.Title ?? string.Empty;
            if (bodyText != null) bodyText.text = topic?.DisplayBody ?? string.Empty;
            if (bodyScroll != null && bodyScroll.content != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(bodyScroll.content);
                bodyScroll.verticalNormalizedPosition = 1f;
            }
        }

        // A text-only topic hides the frame and lifts the title and description into its place.
        private void ApplyLayout(bool textOnly)
        {
            if (screenshotFrame != null) screenshotFrame.gameObject.SetActive(!textOnly);
            Rect body = textOnly ? textOnlyBodyRect : bodyRect;
            if (body.width <= 0f || body.height <= 0f) return;
            if (topicTitle != null) topicTitle.rectTransform.anchoredPosition = textOnly ? textOnlyTitlePosition : titlePosition;
            if (bodyScroll != null)
            {
                var rect = (RectTransform)bodyScroll.transform;
                rect.anchoredPosition = body.position;
                rect.sizeDelta = body.size;
            }
        }

        private Vector2 FrameSize => screenshotFrame != null ? screenshotFrame.rect.size : Vector2.zero;

        // Frame-local point (origin at the frame centre) from fractions measured from the top-left corner.
        private Vector2 FramePoint(Vector2 fraction)
        {
            Vector2 size = FrameSize;
            return new Vector2((fraction.x - 0.5f) * size.x, (0.5f - fraction.y) * size.y);
        }

        // The screenshot keeps its aspect inside the topic's picture area of the frame.
        private void FitPicture(Rect area, Sprite picture)
        {
            Vector2 min = FramePoint(new Vector2(area.xMin, area.yMax));
            Vector2 max = FramePoint(new Vector2(area.xMax, area.yMin));
            var box = new Rect(min, max - min);
            float aspect = picture.rect.width / Mathf.Max(1f, picture.rect.height);
            Vector2 size = box.width / box.height > aspect
                ? new Vector2(box.height * aspect, box.height)
                : new Vector2(box.width, box.width / aspect);
            RectTransform rect = screenshot.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = box.center;
            rect.sizeDelta = size;
        }

        // Frame-local rectangle of a callout's area on the fitted screenshot.
        public Rect CalloutArea(HelpCallout note)
        {
            RectTransform picture = screenshot.rectTransform;
            Vector2 size = picture.sizeDelta;
            Vector2 topLeft = picture.anchoredPosition + new Vector2(-size.x, size.y) * 0.5f;
            Rect area = note.Area;
            return new Rect(topLeft.x + area.xMin * size.x, topLeft.y - area.yMax * size.y,
                area.width * size.x, area.height * size.y);
        }

        private void BuildCallouts(IReadOnlyList<HelpCallout> notes)
        {
            foreach (RectTransform old in callouts)
            {
                if (old == null) continue;
                old.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
            }
            callouts.Clear();
            if (calloutLayer == null || calloutTemplate == null || screenshot == null) return;
            calloutTemplate.gameObject.SetActive(false);
            if (notes == null) return;
            foreach (HelpCallout note in notes)
            {
                if (note == null) continue;
                RectTransform view = Instantiate(calloutTemplate, calloutLayer);
                view.name = "Callout " + note.Label;
                view.gameObject.SetActive(true);
                PlaceCallout(view, note);
                callouts.Add(view);
            }
        }

        private void PlaceCallout(RectTransform view, HelpCallout note)
        {
            Rect area = CalloutArea(note);
            RectTransform box = Child(view, "Box");
            if (box != null)
            {
                box.gameObject.SetActive(note.Outline);
                Center(box, area.center, area.size + Vector2.one * CalloutBoxPadding * 2f);
            }

            Vector2 labelCenter = FramePoint(note.LabelPosition);
            RectTransform label = Child(view, "Label");
            if (label != null)
            {
                TMP_Text text = label.GetComponentInChildren<TMP_Text>(true);
                if (text != null) text.text = note.Label;
                Vector2 textSize = text != null ? text.GetPreferredValues(note.Label) : Vector2.zero;
                Center(label, labelCenter, textSize + CalloutLabelPadding);
            }

            // From the edge of the marked area nearest the label, to the label (drawn under it).
            Rect edge = note.Outline
                ? new Rect(area.position - Vector2.one * CalloutBoxPadding, area.size + Vector2.one * CalloutBoxPadding * 2f)
                : area;
            Vector2 start = new(Mathf.Clamp(labelCenter.x, edge.xMin, edge.xMax),
                Mathf.Clamp(labelCenter.y, edge.yMin, edge.yMax));
            RectTransform line = Child(view, "Line");
            if (line != null)
            {
                Vector2 delta = labelCenter - start;
                line.anchorMin = line.anchorMax = new Vector2(0.5f, 0.5f);
                line.pivot = new Vector2(0f, 0.5f);
                line.anchoredPosition = start;
                line.sizeDelta = new Vector2(delta.magnitude, CalloutLineWidth);
                line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
        }

        private static RectTransform Child(RectTransform parent, string name) => parent.Find(name) as RectTransform;

        private static void Center(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // One button per topic from the template.
        private void BuildTabs()
        {
            foreach (Button tab in tabs)
            {
                if (tab == null) continue;
                tab.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(tab.gameObject); else DestroyImmediate(tab.gameObject);
            }
            tabs.Clear();
            if (tabContent == null || tabTemplate == null) return;
            tabTemplate.gameObject.SetActive(false);
            for (int i = 0; i < TopicCount; i++)
            {
                HelpTopic topic = TopicAt(i);
                Button tab = Instantiate(tabTemplate, tabContent);
                tab.name = "Help Tab " + (topic?.Id ?? i.ToString());
                tab.gameObject.SetActive(true);
                TMP_Text label = tab.GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = topic?.TabLabel ?? string.Empty;
                int index = i;
                tab.onClick.AddListener(() => Select(index));
                tabs.Add(tab);
            }
            // QoL-2: the back button sits under the tab column at the bottom left, so the last tab leads down to it.
            for (int i = 0; i < tabs.Count; i++)
            {
                tabs[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? tabs[i - 1] : null,
                    selectOnDown = i + 1 < tabs.Count ? tabs[i + 1] : backButton,
                };
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(tabContent);
        }

        private static void Paint(Button tab, bool active)
        {
            if (tab == null) return;
            if (tab.targetGraphic != null) tab.targetGraphic.color = active ? TabActiveColor : TabIdleColor;
            TMP_Text label = tab.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = active ? TabActiveText : Color.white;
        }

        // Up from the back button returns to the shown topic's tab.
        private void LinkBack()
        {
            if (backButton == null) return;
            backButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = SelectedIndex >= 0 && SelectedIndex < tabs.Count ? tabs[SelectedIndex] : null,
            };
        }

        private void RequestBack() => OnBackRequested?.Invoke();

        private static void Focus(Selectable selectable)
        {
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
