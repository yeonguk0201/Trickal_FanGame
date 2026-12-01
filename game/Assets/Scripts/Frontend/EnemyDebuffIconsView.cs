using System.Collections.Generic;
using TMPro;
using TrickalFanGame.Combat;
using UnityEngine;

namespace TrickalFanGame.Frontend
{
    // Debuff-0: small icons, one per active debuff in DebuffKind order, right of a regular enemy's world health bar or
    // right of the boss name on the boss HUD. A debuff with two or more stacks shows "×N" beside its icon. The icons
    // follow EnemyStatusEffects.DebuffKinds, so a new debuff only needs its icon at
    // Resources/StatusIcons/<DebuffId>.png. They live on the bar's canvas, so they show and hide with it.
    public sealed class EnemyDebuffIconsView : MonoBehaviour
    {
        public const string IconFolder = "StatusIcons/";

        [SerializeField] private EnemyWorldHealthBarView healthBar;
        // Boss HUD: the observed boss, and the name whose rendered end the row follows.
        [SerializeField] private GameBossHudView bossHud;
        [SerializeField] private TMP_Text followText;
        [SerializeField, Min(0f)] private float followGap = 8f;
        [SerializeField] private RectTransform row;
        [SerializeField] private RectTransform slotTemplate;
        [SerializeField, Min(0f)] private float spacing = 3f;

        private static readonly Dictionary<DebuffKind, Sprite> IconCache = new();
        private readonly Dictionary<DebuffKind, Slot> slots = new();
        private Health boundHealth;
        private EnemyStatusEffects status;
        private string followedText;
        private Health observedForTesting;

        public RectTransform Row => row;
        public RectTransform SlotTemplate => slotTemplate;
        public TMP_Text FollowText => followText;
        public int VisibleCount { get; private set; }

        private sealed class Slot
        {
            public RectTransform Root;
            public UnityEngine.UI.Image Icon;
            public TMP_Text Stacks;
            public int ShownStacks = -1;
        }

        public void Configure(EnemyWorldHealthBarView configuredHealthBar, RectTransform configuredRow,
            RectTransform configuredSlotTemplate)
        {
            healthBar = configuredHealthBar;
            row = configuredRow;
            slotTemplate = configuredSlotTemplate;
        }

        // Verification: watch this Health instead of the bar's or the boss HUD's.
        public void ObserveForTesting(Health health)
        {
            observedForTesting = health;
            followedText = null;
        }

        public void ConfigureBoss(GameBossHudView configuredBossHud, TMP_Text configuredFollowText, RectTransform configuredRow,
            RectTransform configuredSlotTemplate)
        {
            healthBar = null;
            bossHud = configuredBossHud;
            followText = configuredFollowText;
            row = configuredRow;
            slotTemplate = configuredSlotTemplate;
        }

        public static Sprite LoadIcon(DebuffKind kind)
        {
            if (IconCache.TryGetValue(kind, out Sprite cached) && cached != null) return cached;
            Sprite loaded = Resources.Load<Sprite>(IconFolder + EnemyStatusEffects.DebuffId(kind));
            IconCache[kind] = loaded;
            return loaded;
        }

        // The icon and stack label shown for a debuff, or false while it is off.
        public bool TryGetShown(DebuffKind kind, out UnityEngine.UI.Image icon, out TMP_Text stacks)
        {
            icon = null;
            stacks = null;
            if (!slots.TryGetValue(kind, out Slot slot) || !slot.Root.gameObject.activeSelf) return false;
            icon = slot.Icon;
            stacks = slot.Stacks;
            return true;
        }

        private void LateUpdate() => Refresh();

        public void Refresh()
        {
            Health health = observedForTesting != null ? observedForTesting
                : healthBar != null ? healthBar.ObservedHealth
                : bossHud != null && bossHud.ObservedBoss != null ? bossHud.ObservedBoss.Health
                : null;
            FollowName();
            if (health != boundHealth)
            {
                boundHealth = health;
                status = null;
            }

            // The status component is added when the first status lands, so look for it until it exists.
            if (status == null && health != null) status = health.GetComponent<EnemyStatusEffects>();
            bool alive = health != null && !health.IsDead;
            float x = 0f;
            VisibleCount = 0;
            foreach (DebuffKind kind in EnemyStatusEffects.DebuffKinds)
            {
                int stacks = alive && status != null ? status.DebuffStacks(kind) : 0;
                if (stacks <= 0)
                {
                    if (slots.TryGetValue(kind, out Slot hidden)) hidden.Root.gameObject.SetActive(false);
                    continue;
                }

                Slot slot = GetSlot(kind);
                if (slot == null) continue;
                slot.Root.gameObject.SetActive(true);
                if (slot.ShownStacks != stacks)
                {
                    slot.ShownStacks = stacks;
                    if (slot.Stacks != null)
                    {
                        slot.Stacks.text = stacks > 1 ? "×" + stacks : string.Empty;
                        slot.Stacks.gameObject.SetActive(stacks > 1);
                    }
                }

                slot.Root.anchoredPosition = new Vector2(x, 0f);
                float width = slot.Root.sizeDelta.x;
                if (stacks > 1 && slot.Stacks != null)
                    width += slot.Stacks.rectTransform.anchoredPosition.x + slot.Stacks.preferredWidth;
                x += width + spacing;
                VisibleCount++;
            }
        }

        // The boss name changes length per boss, so the row sits just after its last rendered letter.
        private void FollowName()
        {
            if (followText == null || row == null || followedText == followText.text) return;
            followedText = followText.text;
            // Measured from the text settings rather than the rendered mesh, so it also works before the first draw.
            Rect rect = followText.rectTransform.rect;
            float width = string.IsNullOrEmpty(followedText)
                ? 0f
                : Mathf.Min(followText.GetPreferredValues(followedText).x, rect.width);
            float end = followText.horizontalAlignment switch
            {
                HorizontalAlignmentOptions.Right => rect.xMax,
                HorizontalAlignmentOptions.Center => rect.center.x + width * 0.5f,
                _ => rect.xMin + width,
            };
            row.anchoredPosition = new Vector2(end + followGap, rect.center.y);
        }

        private Slot GetSlot(DebuffKind kind)
        {
            if (slots.TryGetValue(kind, out Slot existing)) return existing;
            if (row == null || slotTemplate == null) return null;

            RectTransform root = Instantiate(slotTemplate, row);
            root.name = "Debuff " + EnemyStatusEffects.DebuffId(kind);
            Slot slot = new()
            {
                Root = root,
                Icon = root.GetComponent<UnityEngine.UI.Image>(),
                Stacks = root.GetComponentInChildren<TMP_Text>(true),
            };
            if (slot.Icon != null) slot.Icon.sprite = LoadIcon(kind);
            slots.Add(kind, slot);
            return slot;
        }
    }
}
