using System;
using TMPro;
using TrickalFanGame.Item;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Codex-0 (docs/39): one rounded glass slot of the codex grid, also used for the large picture in the detail pane.
    // A found artifact sits on its rarity color (UserArtwork.FrameColor); a found spell or 권능 card fills the slot
    // inside a rarity frame. An unfound artifact is a dark silhouette and an unfound card a dimmed card with "?".
    // The selected slot gets a thick ring and glow in its rarity color.
    public sealed class CodexItemSlotView : MonoBehaviour
    {
        public static readonly Color GlassColor = new(1f, 1f, 1f, 0.14f);
        public static readonly Color EdgeColor = new(1f, 1f, 1f, 0.38f);
        public static readonly Color SilhouetteColor = new(0f, 0f, 0f, 0.6f);
        public static readonly Color UnknownCardColor = new(0.22f, 0.22f, 0.26f, 1f);
        public static readonly Color UnknownRingColor = new(1f, 1f, 1f, 0.9f);
        public const float RarityAlpha = 0.9f;
        // Share of the slot left empty around transparent artifact art.
        public const float ArtifactPadding = 0.12f;

        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private Image art;
        [SerializeField] private Image rim;
        [SerializeField] private GameObject selectedRing;
        [SerializeField] private GameObject glow;
        [SerializeField] private TMP_Text question;

        public Button Button => button;
        public Image Background => background;
        public Image Art => art;
        public Image Rim => rim;
        public GameObject SelectedRing => selectedRing;
        public GameObject Glow => glow;
        public TMP_Text Question => question;
        public ItemDefinition Definition { get; private set; }
        // Codex-1: the 장애물 tab entry this slot shows (null for an item slot).
        public CodexObstacleEntry Obstacle { get; private set; }
        public bool Discovered { get; private set; }
        public bool Selected { get; private set; }

        public event Action<CodexItemSlotView> Clicked;

        public void Configure(Button configuredButton, Image configuredBackground, Image configuredArt,
            Image configuredRim, GameObject configuredSelectedRing, GameObject configuredGlow, TMP_Text configuredQuestion)
        {
            button = configuredButton;
            background = configuredBackground;
            art = configuredArt;
            rim = configuredRim;
            selectedRing = configuredSelectedRing;
            glow = configuredGlow;
            question = configuredQuestion;
        }

        private void Awake()
        {
            if (button != null) button.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Bind(ItemDefinition definition, bool discovered, bool selected)
        {
            Definition = definition;
            Obstacle = null;
            Discovered = discovered;
            Selected = selected;
            if (definition == null) return;
            bool artifact = definition.Kind == ItemKind.Artifact;
            Color rarity = UserArtwork.FrameColor(definition.Rarity);

            if (background != null)
                background.color = artifact && discovered ? WithAlpha(rarity, RarityAlpha) : GlassColor;

            if (art != null)
            {
                if (discovered)
                {
                    UserArtwork.Apply(art, definition);
                }
                else
                {
                    art.sprite = UserArtwork.Load(definition.ItemId);
                    art.material = null;
                    art.color = artifact ? SilhouetteColor : UnknownCardColor;
                }
                art.preserveAspect = true;
                // Transparent artifact art keeps a margin; card art fills the slot inside the rounded mask.
                RectTransform rect = art.rectTransform;
                float inset = artifact ? ((RectTransform)transform).rect.width * ArtifactPadding : 0f;
                rect.offsetMin = new Vector2(inset, inset);
                rect.offsetMax = new Vector2(-inset, -inset);
            }

            if (rim != null) rim.color = !artifact && discovered ? rarity : EdgeColor;
            if (question != null) question.gameObject.SetActive(!discovered && !artifact);
            selectedColor = discovered ? rarity : UnknownRingColor;
            SetSelected(selected);
        }

        // Codex-1: an obstacle or trap drawing on its group color, or a dark silhouette on grey glass while the kind
        // has not been broken yet (the artifact look, docs/39).
        public void BindObstacle(CodexObstacleEntry entry, Sprite sprite, bool discovered, bool selected)
        {
            Definition = null;
            Obstacle = entry;
            Discovered = discovered;
            Selected = selected;
            if (entry == null) return;
            Color group = ObstacleColor(entry.Group);
            if (background != null) background.color = discovered ? WithAlpha(group, RarityAlpha) : GlassColor;
            if (art != null)
            {
                art.sprite = sprite;
                art.material = null;
                art.color = discovered ? Color.white : SilhouetteColor;
                art.preserveAspect = true;
                RectTransform rect = art.rectTransform;
                float inset = ((RectTransform)transform).rect.width * ArtifactPadding;
                rect.offsetMin = new Vector2(inset, inset);
                rect.offsetMax = new Vector2(-inset, -inset);
            }
            if (rim != null) rim.color = EdgeColor;
            if (question != null) question.gameObject.SetActive(false);
            selectedColor = discovered ? group : UnknownRingColor;
            SetSelected(selected);
        }

        // Codex-1: slot colors of the two groups of the 장애물 tab (obstacles sandy, traps a muted red).
        public static readonly Color ObstacleGroupColor = new(0.78f, 0.66f, 0.45f, 1f);
        public static readonly Color TrapGroupColor = new(0.8f, 0.42f, 0.42f, 1f);

        public static Color ObstacleColor(CodexObstacleGroup group) =>
            group == CodexObstacleGroup.Trap ? TrapGroupColor : ObstacleGroupColor;

        private Color selectedColor = UnknownRingColor;

        public void SetSelected(bool selected)
        {
            Selected = selected;
            Color color = selectedColor;
            if (selectedRing != null)
            {
                selectedRing.SetActive(selected);
                if (selectedRing.TryGetComponent(out Image ring)) ring.color = color;
            }
            if (glow != null)
            {
                glow.SetActive(selected);
                if (glow.TryGetComponent(out Image image)) image.color = WithAlpha(color, 0.75f);
            }
        }

        private static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
    }
}
