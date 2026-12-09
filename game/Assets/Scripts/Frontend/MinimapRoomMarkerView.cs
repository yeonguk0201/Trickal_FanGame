using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Room;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    public sealed class MinimapRoomMarkerView : MonoBehaviour
    {
        [SerializeField] private Image roomFill;
        [SerializeField] private Image currentOutline;
        [SerializeField] private TMP_Text symbolText;
        [SerializeField] private TMP_Text clearedBadgeText;

        public string RoomId { get; private set; }
        public RoomGridPosition GridPosition { get; private set; }
        public bool IsCurrent { get; private set; }
        public Image RoomFill => roomFill;
        public Image CurrentOutline => currentOutline;
        public TMP_Text SymbolText => symbolText;
        public TMP_Text ClearedBadgeText => clearedBadgeText;
        public bool HasVisited { get; private set; }
        public bool IsCleared { get; private set; }
        public bool IsSpecialRoomRevealed { get; private set; }
        public Vector2 SilhouetteSize { get; private set; }
        // Ell-1: the distance between room centers on the map, in marker units (GameMinimapView sets it before Bind).
        public float CellSpacing { get; set; } = 48f;
        // Ell-1: a multi-cell room's fill is two arm bars joined at its bend cell.
        public IReadOnlyList<Image> ShapeFills => shapeFills;
        private readonly List<Image> shapeFills = new();

        public void ConfigureVisuals(Image configuredRoomFill, Image configuredCurrentOutline,
            TMP_Text configuredSymbolText)
        {
            ConfigureVisuals(configuredRoomFill, configuredCurrentOutline, configuredSymbolText, null);
        }

        public void ConfigureVisuals(Image configuredRoomFill, Image configuredCurrentOutline,
            TMP_Text configuredSymbolText, TMP_Text configuredClearedBadgeText)
        {
            roomFill = configuredRoomFill;
            currentOutline = configuredCurrentOutline;
            symbolText = configuredSymbolText;
            clearedBadgeText = configuredClearedBadgeText;
        }

        // Chapel-1: the chapel status comes from the Run (an expulsion turns later chapels into secret rooms).
        public void Bind(GeneratedRoomNode node, RoomRunState state, bool isCurrent,
            ChapelRoomStatus chapel = ChapelRoomStatus.None)
        {
            RoomId = node?.RoomId;
            GridPosition = node != null ? node.GridPosition : default;
            IsCurrent = isCurrent;
            HasVisited = isCurrent || state?.HasVisited == true;
            IsCleared = state?.IsCleared == true;
            IsSpecialRoomRevealed = node != null && node.Role != GeneratedRoomRole.Intermediate;
            ApplySilhouette(node?.Template?.Profile);
            ApplyShape(node);
            bool showClearedBadge = HasVisited && IsCleared;

            Color fillColor = isCurrent ? CurrentFillColor
                : showClearedBadge ? new Color(0.2f, 0.42f, 0.34f, 1f)
                : HasVisited ? new Color(0.31f, 0.38f, 0.47f, 1f)
                : new Color(0.1f, 0.14f, 0.2f, 0.82f);
            if (roomFill != null) roomFill.color = fillColor;
            foreach (Image arm in shapeFills) arm.color = fillColor;
            // 2026-12-09: the current room is shown by its blue fill alone (no white frame, no "P").
            if (currentOutline != null) currentOutline.gameObject.SetActive(false);
            if (symbolText != null) symbolText.text = Symbol(node, isCurrent, HasVisited, chapel);
            if (clearedBadgeText != null)
            {
                clearedBadgeText.text = showClearedBadge ? "V" : string.Empty;
                clearedBadgeText.gameObject.SetActive(showClearedBadge);
            }
            gameObject.name = isCurrent ? "Current Room" : HasVisited
                ? $"Visited Room {RoomId}"
                : $"Unknown Room {RoomId}";
        }

        public static readonly Color CurrentFillColor = new(0.24f, 0.67f, 0.95f, 1f);

        private void ApplySilhouette(RoomProfile profile)
        {
            RectTransform markerRect = transform as RectTransform;
            if (markerRect == null) return;

            SilhouetteSize = MinimapRoomShape.From(profile).MarkerSize;
            markerRect.sizeDelta = SilhouetteSize;
        }

        // Ell-1: an ㄱ/ㄴ room draws its own cells (each the size of a Basic room's marker) instead of its bounding box.
        private void ApplyShape(GeneratedRoomNode node)
        {
            foreach (Image arm in shapeFills) DestroyBar(arm);
            shapeFills.Clear();
            bool multiCell = node != null && node.IsMultiCell;
            if (roomFill != null) roomFill.enabled = !multiCell;
            if (!multiCell) return;

            RoomShapeKind shape = node.Shape;
            RoomGridPosition hub = RoomShapes.HubCell(shape);
            RoomGridPosition empty = RoomShapes.EmptyCell(shape);
            Vector2 Local(RoomGridPosition cell) => new((cell.X - 0.5f) * CellSpacing, (cell.Y - 0.5f) * CellSpacing);
            Vector2 bend = Local(hub);
            float cellSize = MinimapRoomShape.BasicMarkerSize;
            foreach (RoomGridPosition arm in new[] { new RoomGridPosition(empty.X, hub.Y), new RoomGridPosition(hub.X, empty.Y) })
                if (roomFill != null) shapeFills.Add(Bar("Ell Fill", roomFill, bend, Local(arm), cellSize, 0));

            // The symbol and badge sit on the bend cell, not on the block's (blocked) middle.
            if (symbolText != null) symbolText.rectTransform.anchoredPosition += bend;
            if (clearedBadgeText != null) clearedBadgeText.rectTransform.anchoredPosition += bend;
        }

        private static void DestroyBar(Image bar)
        {
            if (bar == null) return;
            if (Application.isPlaying) Destroy(bar.gameObject);
            else DestroyImmediate(bar.gameObject);
        }

        private Image Bar(string name, Image style, Vector2 from, Vector2 to, float thickness, int siblingIndex)
        {
            GameObject bar = new(name, typeof(RectTransform), typeof(Image));
            RectTransform rect = (RectTransform)bar.transform;
            rect.SetParent(transform, false);
            rect.SetSiblingIndex(siblingIndex);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = (from + to) * 0.5f;
            Vector2 span = to - from;
            rect.sizeDelta = new Vector2(Mathf.Abs(span.x) + thickness, Mathf.Abs(span.y) + thickness);
            Image image = bar.GetComponent<Image>();
            image.sprite = style.sprite;
            image.type = style.type;
            image.color = style.color;
            image.raycastTarget = false;
            return image;
        }

        public const string ChapelSymbol = "C";

        private static string Symbol(GeneratedRoomNode node, bool isCurrent, bool hasVisited,
            ChapelRoomStatus chapel)
        {
            if (!hasVisited && node?.Role == GeneratedRoomRole.Intermediate) return "?";
            if (node?.IsGoldiShop == true) return "G";
            if (chapel != ChapelRoomStatus.None) return ChapelSymbol;
            return node?.Role switch
            {
                GeneratedRoomRole.Start => "S",
                GeneratedRoomRole.Treasure => "T",
                GeneratedRoomRole.Boss => "B",
                GeneratedRoomRole.Secret => "H",
                GeneratedRoomRole.Shop => "$",
                _ => string.Empty,
            };
        }
    }
}
