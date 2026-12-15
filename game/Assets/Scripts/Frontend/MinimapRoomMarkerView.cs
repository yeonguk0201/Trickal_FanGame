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
            if (roomFill != null)
            {
                roomFill.sprite = RunResultStageView.Rounded;
                roomFill.type = Image.Type.Sliced;
                roomFill.pixelsPerUnitMultiplier = 2.67f;
            }
            ApplyShape(node);
            bool showClearedBadge = HasVisited && IsCleared;

            string symbol = Symbol(node, isCurrent, HasVisited, chapel);
            Color fillColor = FillColor(symbol, isCurrent, showClearedBadge, HasVisited);
            Color border = new Color32(209, 227, 255, 255);
            if (roomFill != null)
            {
                roomFill.color = fillColor;
                Outline edge = roomFill.GetComponent<Outline>();
                if (isCurrent && roomFill.enabled)
                {
                    if (edge == null) edge = roomFill.gameObject.AddComponent<Outline>();
                    edge.enabled = true;
                    edge.effectDistance = new Vector2(2, -2);
                    edge.effectColor = border;
                }
                else if (edge != null) edge.enabled = false;
            }
            foreach (Image arm in shapeFills) arm.color = fillColor;
            foreach (Image edge in shapeEdges) edge.color = border;
            if (currentOutline != null) currentOutline.gameObject.SetActive(false);
            if (symbolText != null)
            {
                symbolText.text = symbol;
                symbolText.color = SymbolColor(symbol);
                symbolText.fontSize = 21;
            }
            if (clearedBadgeText != null)
            {
                clearedBadgeText.color = symbol == "T" ? new Color32(18, 97, 76, 255) : new Color32(172, 255, 228, 255);
                clearedBadgeText.text = showClearedBadge ? "V" : string.Empty;
                clearedBadgeText.gameObject.SetActive(showClearedBadge);
            }
            gameObject.name = isCurrent ? "Current Room" : HasVisited
                ? $"Visited Room {RoomId}"
                : $"Unknown Room {RoomId}";
        }

        public static readonly Color CurrentFillColor = new(0.24f, 0.67f, 0.95f, 1f);

        public static Color32 SymbolColor(string symbol) => symbol switch
        {
            "$" => new Color32(251, 255, 0, 255),
            "B" => new Color32(255, 51, 51, 255),
            "T" => new Color32(46, 98, 255, 255),
            _ => new Color32(255, 255, 255, 255)
        };

        public static Color FillColor(string symbol, bool current, bool cleared, bool visited) => symbol switch
        {
            "B" => new Color32(24, 27, 32, 255),
            "T" => Color.white,
            _ when current => CurrentFillColor,
            _ when cleared => new Color32(51, 107, 87, 255),
            _ when visited => new Color32(79, 97, 120, 255),
            _ => new Color32(54, 75, 104, 255)
        };

        private readonly List<Image> shapeEdges = new();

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
            foreach (Image edge in shapeEdges) DestroyBar(edge);
            shapeEdges.Clear();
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
            if (!IsCurrent) return;
            // Both borders go behind both arms to avoid drawing a seam across the bend.
            foreach (Image arm in shapeFills)
                shapeEdges.Add(Bar("Ell Border", roomFill, arm.rectTransform.anchoredPosition * 2 - bend,
                    bend, cellSize + 4, 0));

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
            image.pixelsPerUnitMultiplier = style.pixelsPerUnitMultiplier;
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
