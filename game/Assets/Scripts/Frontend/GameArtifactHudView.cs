using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Item;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    [DisallowMultipleComponent]
    public sealed class GameArtifactHudView : MonoBehaviour
    {
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private RectTransform slotsRoot;
        [SerializeField] private ArtifactHudSlotView slotTemplate;
        [SerializeField] private TMP_Text overflowText;
        // Every artifact is shown. The panel keeps its top edge and grows downward up to this height (stopping above
        // the skill icons); past that the grid takes more columns at a smaller scale, never below minimumScale.
        [SerializeField, Min(1f)] private float maximumHeight = 620f;
        [SerializeField, Range(0.1f, 1f)] private float minimumScale = 0.5f;

        private bool baseLayoutCaptured;
        private Vector2 basePanelPosition;
        private Vector2 basePanelSize;
        private Vector2 baseSlotsSize;
        private Vector2 baseOverflowPosition;
        private int baseColumns;
        private int baseRows;

        private readonly List<ArtifactHudSlotView> visibleSlots = new();
        private bool subscribed;

        public PlayerInventory Inventory => inventory;
        public RectTransform SlotsRoot => slotsRoot;
        public ArtifactHudSlotView SlotTemplate => slotTemplate;
        public TMP_Text OverflowText => overflowText;
        public IReadOnlyList<ArtifactHudSlotView> VisibleSlots => visibleSlots;
        public int VisibleSlotCount => visibleSlots.Count;
        public int OverflowCount { get; private set; }
        public float MaximumHeight => maximumHeight;
        public float SlotScale => slotsRoot != null ? slotsRoot.localScale.x : 1f;

        public void Configure(PlayerInventory configuredInventory, RectTransform configuredSlotsRoot,
            ArtifactHudSlotView configuredSlotTemplate, TMP_Text configuredOverflowText)
        {
            Unsubscribe();
            // Only new layout targets need a new base: re-capturing the same ones would keep a grown panel.
            if (configuredSlotsRoot != slotsRoot || configuredOverflowText != overflowText) baseLayoutCaptured = false;
            inventory = configuredInventory;
            slotsRoot = configuredSlotsRoot;
            slotTemplate = configuredSlotTemplate;
            overflowText = configuredOverflowText;
            if (isActiveAndEnabled)
            {
                Subscribe();
                RefreshNow();
            }
        }

        private void OnEnable()
        {
            Subscribe();
            RefreshNow();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        public void RefreshNow()
        {
            ClearVisibleSlots();
            if (inventory != null)
            {
                IReadOnlyList<ItemDefinition> definitions = inventory.AcquiredDefinitions;
                int visibleCount = ApplyLayout(definitions.Count);
                for (int i = 0; i < visibleCount; i++)
                {
                    AddSlot(definitions[i], inventory.GetStackCount(definitions[i].ItemId));
                }
                OverflowCount = definitions.Count - visibleCount;
            }
            else
            {
                ApplyLayout(0);
                OverflowCount = 0;
            }
            RefreshOverflow();
        }

        private void OnItemAcquired(ItemDefinition definition, int stackCount)
        {
            for (int i = 0; i < visibleSlots.Count; i++)
            {
                if (visibleSlots[i].Definition != null && visibleSlots[i].Definition.ItemId == definition.ItemId)
                {
                    visibleSlots[i].Bind(definition, stackCount, inventory.IsArtifactSpent(definition.ItemId));
                    return;
                }
            }

            int total = inventory.AcquiredDefinitions.Count;
            if (OverflowCount == 0 && ApplyLayout(total) == total)
            {
                AddSlot(definition, stackCount);
            }
            else
            {
                RefreshNow();
            }
        }

        // Lays the slot grid out for count artifacts and returns how many fit: all of them unless even the smallest
        // scale runs out of room, where the rest go to the +N overflow.
        private int ApplyLayout(int count)
        {
            RectTransform panel = transform as RectTransform;
            GridLayoutGroup grid = slotsRoot != null ? slotsRoot.GetComponent<GridLayoutGroup>() : null;
            if (panel == null || grid == null) return count;
            CaptureBaseLayout(panel, grid);

            float cell = grid.cellSize.y;
            float spacing = grid.spacing.y;
            float availableWidth = baseSlotsSize.x;
            float maximumSlotsHeight = Mathf.Max(baseSlotsSize.y, maximumHeight - (basePanelSize.y - baseSlotsSize.y));
            if (Mathf.CeilToInt(count / (float)baseColumns) <= baseRows)
            {
                SetLayout(panel, grid, baseColumns, baseRows, 1f);
                return count;
            }

            for (int columns = baseColumns; ; columns++)
            {
                float scale = Mathf.Min(1f, availableWidth / GridExtent(columns, grid.cellSize.x, grid.spacing.x));
                if (scale < minimumScale)
                {
                    // Even the smallest scale runs out of room: fill the panel at the last usable column count.
                    int lastColumns = Mathf.Max(baseColumns, columns - 1);
                    float lastScale = Mathf.Min(1f,
                        availableWidth / GridExtent(lastColumns, grid.cellSize.x, grid.spacing.x));
                    int fitRows = Mathf.Max(baseRows,
                        Mathf.FloorToInt((maximumSlotsHeight / lastScale + spacing) / (cell + spacing)));
                    SetLayout(panel, grid, lastColumns, fitRows, lastScale);
                    return Mathf.Min(count, lastColumns * fitRows);
                }

                int rows = Mathf.Max(baseRows, Mathf.CeilToInt(count / (float)columns));
                if (GridExtent(rows, cell, spacing) * scale <= maximumSlotsHeight)
                {
                    SetLayout(panel, grid, columns, rows, scale);
                    return count;
                }
            }
        }

        private static float GridExtent(int cells, float cellSize, float spacing) =>
            cells * cellSize + (cells - 1) * spacing;

        private void CaptureBaseLayout(RectTransform panel, GridLayoutGroup grid)
        {
            if (baseLayoutCaptured) return;
            basePanelPosition = panel.anchoredPosition;
            basePanelSize = panel.sizeDelta;
            baseSlotsSize = slotsRoot.sizeDelta;
            baseOverflowPosition = overflowText != null ? overflowText.rectTransform.anchoredPosition : Vector2.zero;
            baseColumns = Mathf.Max(1, grid.constraintCount);
            baseRows = Mathf.Max(1,
                Mathf.FloorToInt((baseSlotsSize.y + grid.spacing.y) / (grid.cellSize.y + grid.spacing.y) + 0.01f));
            baseLayoutCaptured = true;
        }

        private void SetLayout(RectTransform panel, GridLayoutGroup grid, int columns, int rows, float scale)
        {
            grid.constraintCount = columns;
            if (columns == baseColumns && rows == baseRows && Mathf.Approximately(scale, 1f))
            {
                panel.anchoredPosition = basePanelPosition;
                panel.sizeDelta = basePanelSize;
                slotsRoot.sizeDelta = baseSlotsSize;
                slotsRoot.localScale = Vector3.one;
                if (overflowText != null) overflowText.rectTransform.anchoredPosition = baseOverflowPosition;
                return;
            }

            float slotsHeight = GridExtent(rows, grid.cellSize.y, grid.spacing.y) * scale;
            float growth = slotsHeight - baseSlotsSize.y;
            // Keep the top edge where the setup placed it and grow downward.
            panel.sizeDelta = new Vector2(basePanelSize.x, basePanelSize.y + growth);
            panel.anchoredPosition = basePanelPosition - new Vector2(0f, growth * (1f - panel.pivot.y));
            slotsRoot.localScale = new Vector3(scale, scale, 1f);
            slotsRoot.sizeDelta = new Vector2(baseSlotsSize.x / scale, slotsHeight / scale);
            if (overflowText != null)
                overflowText.rectTransform.anchoredPosition = baseOverflowPosition - new Vector2(0f, growth * 0.5f);
        }

        private void AddSlot(ItemDefinition definition, int stackCount)
        {
            if (slotsRoot == null || slotTemplate == null || definition == null) return;
            ArtifactHudSlotView slot = Instantiate(slotTemplate, slotsRoot);
            slot.name = "Item " + definition.ItemId;
            slot.gameObject.SetActive(true);
            slot.Bind(definition, stackCount, inventory != null && inventory.IsArtifactSpent(definition.ItemId));
            visibleSlots.Add(slot);
        }

        private void OnArtifactSpent(string itemId)
        {
            foreach (ArtifactHudSlotView slot in visibleSlots)
            {
                if (slot == null || slot.Definition == null || slot.Definition.ItemId != itemId) continue;
                slot.Bind(slot.Definition, slot.StackCount, true);
                return;
            }
        }

        private void ClearVisibleSlots()
        {
            for (int i = visibleSlots.Count - 1; i >= 0; i--)
            {
                ArtifactHudSlotView slot = visibleSlots[i];
                if (slot == null) continue;
                if (Application.isPlaying) Destroy(slot.gameObject);
                else DestroyImmediate(slot.gameObject);
            }
            visibleSlots.Clear();
        }

        private void RefreshOverflow()
        {
            if (overflowText == null) return;
            overflowText.text = OverflowCount > 0 ? $"+{OverflowCount}" : string.Empty;
            overflowText.gameObject.SetActive(OverflowCount > 0);
        }

        private void Subscribe()
        {
            if (subscribed || inventory == null) return;
            inventory.ItemAcquired += OnItemAcquired;
            inventory.ArtifactSpent += OnArtifactSpent;
            inventory.ArtifactsReplaced += RefreshNow;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!subscribed) return;
            if (inventory != null)
            {
                inventory.ItemAcquired -= OnItemAcquired;
                inventory.ArtifactSpent -= OnArtifactSpent;
                inventory.ArtifactsReplaced -= RefreshNow;
            }
            subscribed = false;
        }
    }
}
