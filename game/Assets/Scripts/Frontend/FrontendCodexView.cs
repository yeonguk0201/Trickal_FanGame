using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using TrickalFanGame.Item;
using TrickalFanGame.Meta;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public enum CodexTab
    {
        Artifact = 0,
        Spell = 1,
        Power = 2,
        // Codex-1 (docs/42): obstacles and traps.
        Obstacle = 3,
    }

    // Codex-0 (docs/39): the 도감 opened from the home menu. Tabs split artifacts, spells (one-use spells, then
    // 짱셈스펠 under a divider) and 권능. The grid shows every item as a glass slot (unfound: silhouette); the pane
    // on the right shows the selected item's picture, name, rarity and description, and for an artifact how more
    // stacks change it. The grid and the description scroll with the wheel or by dragging.
    // Items come from the serialized list Codex setup collects from Assets/Items; what is found comes from
    // ItemDiscoveryLog.
    // Codex-1 (docs/42): a fourth tab, 장애물, lists the obstacle kinds (rock and tree first, then the special ones)
    // and under a 함정 divider the traps. An obstacle shows once it has been broken (ObstacleDiscoveryLog); traps
    // always show. The detail pane gives how it breaks, its description, and what it leaves in words
    // (CodexObstacleDrops) or, for a trap, its damage and effects.
    public sealed class FrontendCodexView : MonoBehaviour
    {
        public const string ScreenTitle = "도감";
        public const string JjangsemDividerLabel = "짱셈스펠";
        public const string StackDividerLabel = "스택 효과";
        public const string UnknownName = "???";
        public const string UnknownRarity = "미획득";
        public static readonly string[] TabLabels = { "아티팩트", "스펠", "권능", "장애물" };
        public static readonly Color TabActiveColor = new(1f, 0.914f, 0.659f, 1f);
        public static readonly Color TabActiveText = new(0.165f, 0.13f, 0.25f, 1f);
        public static readonly Color TabIdleColor = new(0.086f, 0.102f, 0.204f, 0.72f);
        public static readonly Color UnknownBadgeColor = new(1f, 1f, 1f, 0.18f);

        [SerializeField] private List<ItemDefinition> items = new();
        [SerializeField] private List<CodexObstacleEntry> obstacles = new();
        [SerializeField] private Button backButton;
        [SerializeField] private Button[] tabButtons = new Button[4];
        [SerializeField] private TMP_Text[] tabLabels = new TMP_Text[4];
        [SerializeField] private ScrollRect gridScroll;
        [SerializeField] private RectTransform gridContent;
        [SerializeField] private GridLayoutGroup sectionTemplate;
        [SerializeField] private GameObject dividerTemplate;
        [SerializeField] private CodexItemSlotView slotTemplate;
        [SerializeField] private CodexItemSlotView detailArt;
        [SerializeField] private TMP_Text detailName;
        [SerializeField] private Image rarityBadge;
        [SerializeField] private TMP_Text rarityLabel;
        [SerializeField] private ScrollRect descriptionScroll;
        [SerializeField] private TMP_Text kindText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private GameObject stackDivider;
        [SerializeField] private TMP_Text stackText;

        private readonly List<GameObject> built = new();
        private readonly List<CodexItemSlotView> slots = new();
        private readonly Dictionary<CodexTab, string> selectedIds = new();
        private readonly Dictionary<CodexTab, float> gridPositions = new();
        private bool listening;

        public IReadOnlyList<ItemDefinition> Items => items;
        public IReadOnlyList<CodexObstacleEntry> Obstacles => obstacles;
        public Button BackButton => backButton;
        public IReadOnlyList<Button> TabButtons => tabButtons;
        public IReadOnlyList<TMP_Text> TabLabelTexts => tabLabels;
        public ScrollRect GridScroll => gridScroll;
        public RectTransform GridContent => gridContent;
        public CodexItemSlotView SlotTemplate => slotTemplate;
        public CodexItemSlotView DetailArt => detailArt;
        public TMP_Text DetailName => detailName;
        public TMP_Text RarityLabel => rarityLabel;
        public ScrollRect DescriptionScroll => descriptionScroll;
        public TMP_Text DescriptionText => descriptionText;
        public TMP_Text KindText => kindText;
        public GameObject StackDivider => stackDivider;
        public TMP_Text StackText => stackText;
        public IReadOnlyList<CodexItemSlotView> Slots => slots;
        public IReadOnlyList<GameObject> BuiltRows => built;
        public CodexTab CurrentTab { get; private set; }
        public ItemDefinition SelectedItem { get; private set; }
        public CodexObstacleEntry SelectedObstacle { get; private set; }

        public event Action OnBackRequested;

        public void ConfigureItems(IEnumerable<ItemDefinition> configuredItems)
        {
            items = configuredItems?.Where(item => item != null).ToList() ?? new List<ItemDefinition>();
        }

        public void ConfigureObstacles(IEnumerable<CodexObstacleEntry> configuredObstacles)
        {
            obstacles = configuredObstacles?.Where(entry => entry != null).ToList() ?? new List<CodexObstacleEntry>();
        }

        public void ConfigureControls(Button back, Button[] tabs, TMP_Text[] labels, ScrollRect grid,
            RectTransform content, GridLayoutGroup section, GameObject divider, CodexItemSlotView slot)
        {
            backButton = back;
            tabButtons = tabs;
            tabLabels = labels;
            gridScroll = grid;
            gridContent = content;
            sectionTemplate = section;
            dividerTemplate = divider;
            slotTemplate = slot;
        }

        public void ConfigureDetail(CodexItemSlotView art, TMP_Text nameText, Image badge, TMP_Text badgeLabel,
            ScrollRect description, TMP_Text kind, TMP_Text body, GameObject stackHeading, TMP_Text stacks)
        {
            detailArt = art;
            detailName = nameText;
            rarityBadge = badge;
            rarityLabel = badgeLabel;
            descriptionScroll = description;
            kindText = kind;
            descriptionText = body;
            stackDivider = stackHeading;
            stackText = stacks;
        }

        private void OnEnable()
        {
            FrontendHomeView.AddArtwork(transform, FrontendHomeView.LibraryArtworkKey);
            if (!listening)
            {
                listening = true;
                if (backButton != null) backButton.onClick.AddListener(RequestBack);
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    var tab = (CodexTab)i;
                    if (tabButtons[i] != null) tabButtons[i].onClick.AddListener(() => ShowTab(tab));
                }
            }
            ShowTab(CurrentTab);
        }

        private void OnDisable()
        {
            if (gridScroll != null) gridPositions[CurrentTab] = gridScroll.verticalNormalizedPosition;
        }

        private void OnDestroy()
        {
            if (!listening) return;
            if (backButton != null) backButton.onClick.RemoveListener(RequestBack);
            foreach (Button tab in tabButtons)
                if (tab != null) tab.onClick.RemoveAllListeners();
        }

        // Activating the panel runs OnEnable, which rebuilds the grid, so a reopened codex shows new finds. Keyboard
        // focus starts on the open tab at the top left; the back button waits at the bottom left (QoL-2).
        public void Show()
        {
            gameObject.SetActive(true);
            Focus(CurrentTabButton != null ? CurrentTabButton : backButton);
        }

        public Button CurrentTabButton =>
            (int)CurrentTab >= 0 && (int)CurrentTab < tabButtons.Length ? tabButtons[(int)CurrentTab] : null;

        public void Hide() => gameObject.SetActive(false);

        // Rebuilds the open tab from the current record (the development menu fills or clears it).
        public void Refresh()
        {
            if (isActiveAndEnabled) ShowTab(CurrentTab);
        }

        public static ItemKind[] SectionsOf(CodexTab tab) => tab switch
        {
            CodexTab.Spell => new[] { ItemKind.SingleUseSpell, ItemKind.JjangsemSpell },
            CodexTab.Power => new[] { ItemKind.Active },
            _ => new[] { ItemKind.Artifact },
        };

        // Highest rarity first; within a rarity the collected (item ID) order.
        public List<ItemDefinition> ItemsOf(ItemKind kind) => items
            .Where(item => item != null && item.Kind == kind)
            .Select((item, index) => (item, index))
            .OrderByDescending(entry => entry.item.Rarity)
            .ThenBy(entry => entry.index)
            .Select(entry => entry.item)
            .ToList();

        public void ShowTab(CodexTab tab)
        {
            if (gridScroll != null && tab != CurrentTab) gridPositions[CurrentTab] = gridScroll.verticalNormalizedPosition;
            CurrentTab = tab;
            UpdateTabs();
            BuildGrid();
            if (tab == CodexTab.Obstacle)
            {
                ShowObstacleTab();
                return;
            }
            SelectedObstacle = null;
            List<ItemDefinition> tabItems = SectionsOf(tab).SelectMany(ItemsOf).ToList();
            selectedIds.TryGetValue(tab, out string selectedId);
            ItemDefinition selected = tabItems.FirstOrDefault(item => item.ItemId == selectedId) ??
                                      tabItems.FirstOrDefault(item => ItemDiscoveryLog.IsDiscovered(item.ItemId)) ??
                                      tabItems.FirstOrDefault();
            LinkNavigation();
            Select(selected);
            if (gridScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                gridScroll.verticalNormalizedPosition = gridPositions.TryGetValue(tab, out float position) ? position : 1f;
            }
        }

        // The 장애물 tab keeps its selection as an obstacle entry; the grid scroll restores like the other tabs.
        private void ShowObstacleTab()
        {
            SelectedItem = null;
            List<CodexObstacleEntry> entries = ObstaclesOf(CodexObstacleGroup.Obstacle)
                .Concat(ObstaclesOf(CodexObstacleGroup.Trap)).ToList();
            selectedIds.TryGetValue(CodexTab.Obstacle, out string selectedId);
            CodexObstacleEntry selected = entries.FirstOrDefault(entry => entry.Id == selectedId) ??
                                          entries.FirstOrDefault(IsObstacleVisible) ?? entries.FirstOrDefault();
            LinkNavigation();
            SelectObstacle(selected);
            if (gridScroll != null)
            {
                Canvas.ForceUpdateCanvases();
                gridScroll.verticalNormalizedPosition =
                    gridPositions.TryGetValue(CodexTab.Obstacle, out float position) ? position : 1f;
            }
        }

        public List<CodexObstacleEntry> ObstaclesOf(CodexObstacleGroup group) => obstacles
            .Where(entry => entry != null && entry.Group == group)
            .Select((entry, index) => (entry, index))
            .OrderBy(pair => CodexObstacleCatalog.OrderOf(pair.entry.Id) < 0 ? int.MaxValue
                : CodexObstacleCatalog.OrderOf(pair.entry.Id))
            .ThenBy(pair => pair.index)
            .Select(pair => pair.entry)
            .ToList();

        public static bool IsObstacleVisible(CodexObstacleEntry entry) =>
            CodexObstacleCatalog.IsVisible(entry, ObstacleDiscoveryLog.IsDiscovered);

        public void SelectObstacle(CodexObstacleEntry entry)
        {
            SelectedObstacle = entry;
            SelectedItem = null;
            if (entry != null) selectedIds[CodexTab.Obstacle] = entry.Id;
            foreach (CodexItemSlotView slot in slots) slot.SetSelected(entry != null && slot.Obstacle == entry);
            BindObstacleDetail(entry);
            LinkBack();
        }

        public void Select(ItemDefinition item)
        {
            SelectedItem = item;
            if (item != null) selectedIds[CurrentTab] = item.ItemId;
            foreach (CodexItemSlotView slot in slots) slot.SetSelected(slot.Definition == item);
            BindDetail(item);
            LinkBack();
        }

        public CodexItemSlotView SelectedSlot =>
            SelectedObstacle != null ? slots.FirstOrDefault(slot => slot.Obstacle == SelectedObstacle)
            : SelectedItem == null ? null : slots.FirstOrDefault(slot => slot.Definition == SelectedItem);

        // The grid as rows of slot buttons, top to bottom; each section starts a new row.
        public List<List<Button>> GridRows()
        {
            var rows = new List<List<Button>>();
            foreach (GameObject entry in built)
            {
                if (entry == null || !entry.TryGetComponent(out GridLayoutGroup grid)) continue;
                List<Button> buttons = entry.GetComponentsInChildren<CodexItemSlotView>(true)
                    .Where(slot => slot.Button != null).Select(slot => slot.Button).ToList();
                int columns = grid.constraint == GridLayoutGroup.Constraint.FixedColumnCount
                    ? Mathf.Max(1, grid.constraintCount)
                    : Mathf.Max(1, buttons.Count);
                for (int start = 0; start < buttons.Count; start += columns)
                    rows.Add(buttons.Skip(start).Take(columns).ToList());
            }
            return rows;
        }

        // QoL-2: screen order is tabs (top) → grid → back button (bottom left). Tabs run left and right and lead down
        // into the grid; the grid moves by row and column; its last row leads down to the back button.
        private void LinkNavigation()
        {
            List<List<Button>> rows = GridRows();
            Button first = rows.Count > 0 ? rows[0][0] : null;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                tabButtons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i > 0 ? tabButtons[i - 1] : null,
                    selectOnRight = i + 1 < tabButtons.Length ? tabButtons[i + 1] : null,
                    selectOnDown = first != null ? first : backButton,
                };
            }
            for (int r = 0; r < rows.Count; r++)
            for (int c = 0; c < rows[r].Count; c++)
            {
                rows[r][c].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = c > 0 ? rows[r][c - 1] : null,
                    selectOnRight = c + 1 < rows[r].Count ? rows[r][c + 1] : null,
                    selectOnUp = r > 0 ? rows[r - 1][Mathf.Min(c, rows[r - 1].Count - 1)] : CurrentTabButton,
                    selectOnDown = r + 1 < rows.Count ? rows[r + 1][Mathf.Min(c, rows[r + 1].Count - 1)] : backButton,
                };
            }
        }

        // Up from the back button returns to the selected item, or to the open tab when nothing is selected.
        private void LinkBack()
        {
            if (backButton == null) return;
            CodexItemSlotView selected = SelectedSlot;
            backButton.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = selected != null && selected.Button != null ? selected.Button : CurrentTabButton,
            };
        }

        private void UpdateTabs()
        {
            for (int i = 0; i < tabButtons.Length; i++)
            {
                var tab = (CodexTab)i;
                int found, total;
                if (tab == CodexTab.Obstacle)
                {
                    found = obstacles.Count(IsObstacleVisible);
                    total = obstacles.Count(entry => entry != null);
                }
                else
                {
                    List<ItemDefinition> tabItems = SectionsOf(tab).SelectMany(ItemsOf).ToList();
                    found = tabItems.Count(item => ItemDiscoveryLog.IsDiscovered(item.ItemId));
                    total = tabItems.Count;
                }
                bool active = tab == CurrentTab;
                if (tabButtons[i] != null && tabButtons[i].targetGraphic != null)
                    tabButtons[i].targetGraphic.color = active ? TabActiveColor : TabIdleColor;
                if (i < tabLabels.Length && tabLabels[i] != null)
                {
                    tabLabels[i].text = $"{TabLabels[i]}  <size=62%>{found} / {total}</size>";
                    tabLabels[i].color = active ? TabActiveText : Color.white;
                }
            }
        }

        private void BuildGrid()
        {
            if (gridContent == null || sectionTemplate == null || slotTemplate == null) return;
            Clear();
            if (CurrentTab == CodexTab.Obstacle)
            {
                BuildObstacleGrid();
                return;
            }
            ItemKind[] sections = SectionsOf(CurrentTab);
            for (int s = 0; s < sections.Length; s++)
            {
                if (s > 0 && dividerTemplate != null)
                {
                    GameObject divider = Instantiate(dividerTemplate, gridContent);
                    divider.name = "Codex Divider";
                    divider.SetActive(true);
                    TMP_Text label = divider.GetComponentInChildren<TMP_Text>(true);
                    if (label != null) label.text = JjangsemDividerLabel;
                    built.Add(divider);
                }

                GridLayoutGroup section = Instantiate(sectionTemplate, gridContent);
                section.name = "Codex Section " + sections[s];
                section.gameObject.SetActive(true);
                built.Add(section.gameObject);
                foreach (ItemDefinition item in ItemsOf(sections[s]))
                {
                    CodexItemSlotView slot = Instantiate(slotTemplate, section.transform);
                    slot.name = "Codex Slot " + item.ItemId;
                    slot.gameObject.SetActive(true);
                    slot.Bind(item, ItemDiscoveryLog.IsDiscovered(item.ItemId), false);
                    slot.Clicked += clicked => Select(clicked.Definition);
                    slots.Add(slot);
                }
            }
            FinishGrid();
        }

        private void FinishGrid()
        {
            sectionTemplate.gameObject.SetActive(false);
            slotTemplate.gameObject.SetActive(false);
            if (dividerTemplate != null) dividerTemplate.SetActive(false);
            LayoutRebuilder.ForceRebuildLayoutImmediate(gridContent);
            AlignSectionsLeft();
        }

        // Codex-1: obstacles, then traps under a 함정 divider, like the spell tab's 짱셈스펠 split.
        private void BuildObstacleGrid()
        {
            CodexObstacleGroup[] groups = { CodexObstacleGroup.Obstacle, CodexObstacleGroup.Trap };
            for (int g = 0; g < groups.Length; g++)
            {
                if (g > 0) AddDivider(CodexObstacleCatalog.TrapDividerLabel);
                GridLayoutGroup section = Instantiate(sectionTemplate, gridContent);
                section.name = "Codex Section " + groups[g];
                section.gameObject.SetActive(true);
                built.Add(section.gameObject);
                foreach (CodexObstacleEntry entry in ObstaclesOf(groups[g]))
                {
                    CodexItemSlotView slot = Instantiate(slotTemplate, section.transform);
                    slot.name = "Codex Slot " + entry.Id;
                    slot.gameObject.SetActive(true);
                    slot.BindObstacle(entry, ObstacleSprite(entry), IsObstacleVisible(entry), false);
                    slot.Clicked += clicked => SelectObstacle(clicked.Obstacle);
                    slots.Add(slot);
                }
            }
            FinishGrid();
        }

        private void AddDivider(string text)
        {
            if (dividerTemplate == null) return;
            GameObject divider = Instantiate(dividerTemplate, gridContent);
            divider.name = "Codex Divider";
            divider.SetActive(true);
            TMP_Text label = divider.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = text;
            built.Add(divider);
        }

        // The room drawing of the kind (FairyKingdomArtwork catalog), fitted one unit wide; UI only reads its rect.
        public static Sprite ObstacleSprite(CodexObstacleEntry entry) =>
            entry == null ? null : FairyKingdomArtwork.Fit(entry.ArtworkId, 1f);

        // A centred grid narrows to its child count, so a section shorter than one row (six powers) would sit
        // off the full-row columns. Fill from the left inside the centred full-row block instead.
        private void AlignSectionsLeft()
        {
            bool changed = false;
            foreach (GameObject entry in built)
            {
                if (!entry.TryGetComponent(out GridLayoutGroup grid) ||
                    grid.constraint != GridLayoutGroup.Constraint.FixedColumnCount) continue;
                int columns = grid.constraintCount;
                float block = columns * grid.cellSize.x + (columns - 1) * grid.spacing.x;
                int inset = Mathf.Max(0, Mathf.FloorToInt((((RectTransform)grid.transform).rect.width - block) * 0.5f));
                grid.childAlignment = TextAnchor.UpperLeft;
                grid.padding = new RectOffset(inset, 0, grid.padding.top, grid.padding.bottom);
                changed = true;
            }
            if (changed) LayoutRebuilder.ForceRebuildLayoutImmediate(gridContent);
        }

        private void BindDetail(ItemDefinition item)
        {
            bool found = item != null && ItemDiscoveryLog.IsDiscovered(item.ItemId);
            if (detailArt != null)
            {
                detailArt.gameObject.SetActive(item != null);
                if (item != null) detailArt.Bind(item, found, true);
            }
            if (item == null)
            {
                SetText(detailName, string.Empty);
                SetText(kindText, string.Empty);
                SetText(descriptionText, string.Empty);
                if (rarityBadge != null) rarityBadge.gameObject.SetActive(false);
                if (stackDivider != null) stackDivider.SetActive(false);
                if (stackText != null) stackText.gameObject.SetActive(false);
                return;
            }

            string kind = ItemKindText.GetDisplayName(item.Kind);
            SetText(detailName, found ? item.DisplayName : UnknownName);
            SetText(kindText, kind);
            SetText(descriptionText, found ? ArtifactEffectDescription.Build(item) : $"아직 획득하지 않은 {kind}입니다.");
            if (descriptionText != null) descriptionText.alpha = found ? 1f : 0.6f;
            if (rarityBadge != null)
            {
                rarityBadge.gameObject.SetActive(true);
                rarityBadge.color = found ? BadgeColor(item.Rarity) : UnknownBadgeColor;
            }
            if (rarityLabel != null)
            {
                rarityLabel.text = found ? ItemRewardCardView.RewardRarityLabel(item.Rarity) : UnknownRarity;
                rarityLabel.color = found && item.Rarity == ItemRarity.Common ? TabActiveText : Color.white;
            }

            SetStackHeading(StackDividerLabel);
            List<string> stacks = found ? CodexStackSummary.Lines(item) : new List<string>();
            if (stackDivider != null) stackDivider.SetActive(stacks.Count > 0);
            if (stackText != null)
            {
                stackText.gameObject.SetActive(stacks.Count > 0);
                stackText.text = BulletList(stacks);
            }
            if (descriptionScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(descriptionScroll.content);
                descriptionScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void BindObstacleDetail(CodexObstacleEntry entry)
        {
            bool visible = IsObstacleVisible(entry);
            if (detailArt != null)
            {
                detailArt.gameObject.SetActive(entry != null);
                if (entry != null) detailArt.BindObstacle(entry, ObstacleSprite(entry), visible, true);
            }
            if (entry == null)
            {
                BindDetail(null);
                return;
            }

            CodexObstacleText text = entry.Text;
            SetText(detailName, visible ? text?.Name ?? entry.Id : UnknownName);
            SetText(kindText, visible ? CodexObstacleCatalog.RemovalLine(entry) : string.Empty);
            SetText(descriptionText, visible ? text?.Description ?? string.Empty : CodexObstacleCatalog.UnknownDescription);
            if (descriptionText != null) descriptionText.alpha = visible ? 1f : 0.6f;
            if (rarityBadge != null)
            {
                rarityBadge.gameObject.SetActive(true);
                rarityBadge.color = visible ? BadgeShade(CodexItemSlotView.ObstacleColor(entry.Group)) : UnknownBadgeColor;
            }
            if (rarityLabel != null)
            {
                rarityLabel.text = !visible ? CodexObstacleCatalog.UnknownBadge
                    : entry.IsTrap ? CodexObstacleCatalog.TrapBadge : CodexObstacleCatalog.ObstacleBadge;
                rarityLabel.color = Color.white;
            }

            SetStackHeading(entry.IsTrap ? CodexObstacleCatalog.EffectsHeading : CodexObstacleCatalog.DropsHeading);
            string body = visible ? ObstacleDetailBody(entry) : string.Empty;
            if (stackDivider != null) stackDivider.SetActive(body.Length > 0);
            if (stackText != null)
            {
                stackText.gameObject.SetActive(body.Length > 0);
                stackText.text = body;
            }
            if (descriptionScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(descriptionScroll.content);
                descriptionScroll.verticalNormalizedPosition = 1f;
            }
        }

        // Under the heading: a trap's effects, then (a trap that breaks into pickups) its drops under a small heading;
        // an obstacle's drops.
        public static string ObstacleDetailBody(CodexObstacleEntry entry)
        {
            if (entry == null) return string.Empty;
            List<string> drops = CodexObstacleDrops.Lines(entry);
            if (!entry.IsTrap) return BulletList(drops);
            string effects = BulletList(entry.Text?.Effects ?? Array.Empty<string>());
            bool hasDrops = entry.Breakable && CodexObstacleDrops.Chances(entry).Count > 0;
            if (!hasDrops) return effects;
            return effects + $"\n\n<color=#FFE9A8><b>{CodexObstacleCatalog.DropsHeading}</b></color>\n" + BulletList(drops);
        }

        private void SetStackHeading(string heading)
        {
            if (stackDivider == null) return;
            Transform label = stackDivider.transform.Find("Label");
            if (label != null && label.TryGetComponent(out TMP_Text text)) text.text = heading;
        }

        private static Color BadgeShade(Color color) => color * new Color(0.72f, 0.72f, 0.72f, 1f);

        // The rarity badge: a darker shade of the rarity color so white text reads; 일반 stays a white pill.
        public static Color BadgeColor(ItemRarity rarity)
        {
            Color color = UserArtwork.FrameColor(rarity);
            return rarity == ItemRarity.Common ? new Color(0.93f, 0.94f, 0.96f) : color * new Color(0.72f, 0.72f, 0.72f, 1f);
        }

        public static string BulletList(IEnumerable<string> lines)
        {
            StringBuilder builder = new();
            foreach (string line in lines)
            {
                if (builder.Length > 0) builder.Append('\n');
                builder.Append("<color=#FFE9A8><b>·</b></color> ").Append(line);
            }
            return builder.ToString();
        }

        private void Clear()
        {
            foreach (GameObject row in built)
            {
                if (row == null) continue;
                // Destroy waits for the frame end; inactive, the old rows leave the layout rebuilt below at once.
                row.SetActive(false);
                if (Application.isPlaying) Destroy(row); else DestroyImmediate(row);
            }
            built.Clear();
            slots.Clear();
        }

        private void RequestBack() => OnBackRequested?.Invoke();

        private static void SetText(TMP_Text text, string value)
        {
            if (text != null) text.text = value;
        }

        private static void Focus(Selectable selectable)
        {
            if (selectable != null && selectable.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        }
    }
}
