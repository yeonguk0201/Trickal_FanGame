using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Item;
using UnityEngine;
using UnityEngine.UI;

namespace TrickalFanGame.Frontend
{
    // Buff-0: the player's timed and current-room effects as rounded, half-transparent icons at the bottom-left of
    // the HUD. Timed icons darken clockwise as time passes and blink in their last seconds; every icon fades out when
    // its effect ends. Spell and power cards fill the icon; artifact art sits on a gradient of its rarity color.
    // Timing lives in StatusEffectRowModel; this view only draws it.
    public sealed class GameStatusEffectsView : MonoBehaviour
    {
        public const string RarityName = "Rarity";
        public const string ArtName = "Art";
        public const string SweepName = "Sweep";
        public const string StacksName = "Stacks";
        // The card art shows a little more of its top than an even crop (the mockup's 32 % object position).
        public const float CardCropFromTop = 0.32f;
        public const float ArtifactPadding = 0.09f;
        public static readonly Color BackgroundColor = new(0.04f, 0.05f, 0.07f, 0.55f);
        public static readonly Color SweepColor = new(0f, 0f, 0f, 0.62f);

        [SerializeField] private GameObject player;
        [SerializeField] private RectTransform row;
        [SerializeField] private RectTransform tileTemplate;

        private readonly StatusEffectRowModel model = new();
        private readonly List<StatusEffectState> states = new();
        private readonly Dictionary<StatusEffectRowModel.Tile, TileView> views = new();
        private readonly List<StatusEffectRowModel.Tile> removed = new();
        private bool externalStates;
        private static Sprite gradientSprite;

        public GameObject Player => player;
        public RectTransform Row => row;
        public RectTransform TileTemplate => tileTemplate;
        public StatusEffectRowModel Model => model;

        private sealed class TileView
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Rarity;
            public Image Art;
            public Image Sweep;
            public TMP_Text Stacks;
            public string ArtworkKey;
            public int ShownStacks = -1;
        }

        public void Configure(GameObject configuredPlayer, RectTransform configuredRow, RectTransform configuredTemplate)
        {
            player = configuredPlayer;
            row = configuredRow;
            tileTemplate = configuredTemplate;
        }

        // Verification: draw these states instead of the player's.
        public void SetStatesForTesting(IEnumerable<StatusEffectState> testStates)
        {
            externalStates = true;
            states.Clear();
            states.AddRange(testStates);
        }

        // Verification: advance one frame by the given game time.
        public void StepForTesting(float deltaSeconds) => Step(deltaSeconds);

        public bool TryGetTileForTesting(string key, out RectTransform root, out CanvasGroup group, out Image art,
            out Image sweep, out Image rarity, out TMP_Text stacks)
        {
            foreach (KeyValuePair<StatusEffectRowModel.Tile, TileView> pair in views)
            {
                if (pair.Key.Key != key || pair.Key.IsEnding) continue;
                (root, group, art, sweep, rarity, stacks) = (pair.Value.Root, pair.Value.Group, pair.Value.Art,
                    pair.Value.Sweep, pair.Value.Rarity, pair.Value.Stacks);
                return true;
            }

            (root, group, art, sweep, rarity, stacks) = (null, null, null, null, null, null);
            return false;
        }

        private void LateUpdate() => Step(Time.deltaTime);

        private void Step(float deltaSeconds)
        {
            if (row == null || tileTemplate == null) return;
            if (!externalStates) PlayerStatusEffectSource.Collect(player, states);
            model.Step(states, deltaSeconds);

            removed.Clear();
            foreach (StatusEffectRowModel.Tile tile in views.Keys)
                if (!Contains(model.Tiles, tile)) removed.Add(tile);
            foreach (StatusEffectRowModel.Tile tile in removed)
            {
                if (Application.isPlaying) Destroy(views[tile].Root.gameObject);
                else DestroyImmediate(views[tile].Root.gameObject);
                views.Remove(tile);
            }

            for (int i = 0; i < model.Tiles.Count; i++)
            {
                StatusEffectRowModel.Tile tile = model.Tiles[i];
                if (!views.TryGetValue(tile, out TileView view))
                {
                    view = CreateView();
                    views.Add(tile, view);
                }

                Draw(tile, view, i);
            }
        }

        private TileView CreateView()
        {
            RectTransform root = Instantiate(tileTemplate, row);
            root.name = "Status Effect";
            root.gameObject.SetActive(true);
            TileView view = new()
            {
                Root = root,
                Group = root.GetComponent<CanvasGroup>(),
                Rarity = root.Find(RarityName).GetComponent<Image>(),
                Art = root.Find(ArtName).GetComponent<Image>(),
                Sweep = root.Find(SweepName).GetComponent<Image>(),
                Stacks = root.Find(StacksName).GetComponent<TMP_Text>(),
            };
            return view;
        }

        private void Draw(StatusEffectRowModel.Tile tile, TileView view, int index)
        {
            view.Root.anchoredPosition = StatusEffectRowModel.SlotCenter(index);
            view.Root.localScale = Vector3.one * tile.Scale;
            view.Group.alpha = tile.Opacity;
            view.Sweep.fillAmount = tile.Elapsed01;
            view.Sweep.enabled = tile.Timed;

            int stacks = tile.State.Stacks;
            if (view.ShownStacks != stacks)
            {
                view.ShownStacks = stacks;
                view.Stacks.text = stacks > 1 ? stacks.ToString() : string.Empty;
            }

            if (view.ArtworkKey != tile.State.ArtworkKey) ApplyArtwork(view, tile.State);
        }

        private static void ApplyArtwork(TileView view, StatusEffectState state)
        {
            view.ArtworkKey = state.ArtworkKey;
            Sprite sprite = string.IsNullOrEmpty(state.ArtworkKey) ? null : UserArtwork.Load(state.ArtworkKey);
            view.Art.sprite = sprite;
            view.Art.enabled = sprite != null;
            bool artifact = state.Definition != null && state.Definition.Kind == ItemKind.Artifact;
            view.Rarity.enabled = artifact;
            if (artifact)
            {
                view.Rarity.sprite = GradientSprite();
                view.Rarity.color = Lighten(UserArtwork.FrameColor(state.Definition.Rarity), 0.3f);
            }

            RectTransform art = view.Art.rectTransform;
            float size = StatusEffectRowModel.IconSize;
            if (sprite == null) return;
            if (artifact)
            {
                // Artifact art keeps its whole silhouette inside a small margin.
                view.Art.preserveAspect = true;
                art.sizeDelta = Vector2.one * size * (1f - ArtifactPadding * 2f);
                art.anchoredPosition = Vector2.zero;
                return;
            }

            // A card fills the icon; the longer side overflows and the round mask cuts it.
            view.Art.preserveAspect = false;
            float aspect = sprite.rect.width / sprite.rect.height;
            Vector2 cover = aspect >= 1f ? new Vector2(size * aspect, size) : new Vector2(size, size / aspect);
            art.sizeDelta = cover;
            float overflowY = cover.y - size;
            art.anchoredPosition = new Vector2(0f, -(0.5f - CardCropFromTop) * overflowY);
        }

        private static Color Lighten(Color color, float amount) =>
            new(Mathf.Lerp(color.r, 1f, amount), Mathf.Lerp(color.g, 1f, amount), Mathf.Lerp(color.b, 1f, amount), 1f);

        // A white-to-grey diagonal gradient, tinted with the rarity color: light top-left, dark bottom-right.
        public static Sprite GradientSprite()
        {
            if (gradientSprite != null) return gradientSprite;
            const int size = 32;
            Texture2D texture = new(size, size, TextureFormat.RGBA32, false)
            {
                name = "Status Effect Rarity Gradient",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float t = (x + (size - 1 - y)) / (2f * (size - 1));
                float v = Mathf.Lerp(1f, 0.42f, t);
                texture.SetPixel(x, y, new Color(v, v, v, 1f));
            }

            texture.Apply(false, true);
            gradientSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
            gradientSprite.name = texture.name;
            gradientSprite.hideFlags = HideFlags.DontSave;
            return gradientSprite;
        }

        private static bool Contains(IReadOnlyList<StatusEffectRowModel.Tile> tiles, StatusEffectRowModel.Tile tile)
        {
            foreach (StatusEffectRowModel.Tile candidate in tiles)
                if (candidate == tile) return true;
            return false;
        }
    }
}
