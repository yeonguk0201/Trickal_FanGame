using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TrickalFanGame.Item
{
    [CreateAssetMenu(fileName = "ItemDefinition", menuName = "Trickal Fan Game/Item Definition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string itemId;
        [SerializeField] private string displayName;
        [SerializeField] private ItemKind kind;
        [SerializeField] private ItemRarity rarity;
        [SerializeField] private bool isActive = true;
        [SerializeField] private List<ItemEffectEntry> effects = new();

        // Retained while older verification helpers and assets migrate to the compound contract.
        [SerializeField] private ItemEffectType effectType;
        [SerializeField] private float effectValue = 1f;
        [SerializeField] private ItemStackMode stackMode = ItemStackMode.Additive;
        // Stack-0: for an artifact this is the effect cap, not an acquisition limit. An artifact can always be acquired;
        // past maxStacks held (0 = never) another one changes nothing, so rewards stop offering it. It equals
        // DerivedEffectStackCap. A single-use spell or 권능 keeps 1.
        [SerializeField, Min(0)] private int maxStacks;
        // 교주의 권능 only: combat or boss rooms to clear for a full gauge (Power-1).
        [SerializeField, Min(0)] private int activeChargeRooms;
        // Pool-0: the reward sources (boss, treasure room, shop) that draw this artifact first. Other sources still
        // reach it through the shared-pool fallback. Older setups that rewrite the contract leave this untouched.
        [SerializeField] private ItemPoolSource poolSources;
        // Exclusive-0: a character-exclusive artifact adds these effects only when the Run's character is
        // exclusiveCharacterId. Every character still gets the effects above.
        [SerializeField] private string exclusiveCharacterId;
        [SerializeField] private List<ItemEffectEntry> exclusiveEffects = new();
        // Stack-0 (plan 33 §3.7): how each effect type of this artifact limits or grows with held stacks, for its base
        // and exclusive effects alike. An effect type without a rule repeats in full with every stack. Older setups
        // that rewrite the contract leave this untouched.
        [SerializeField] private List<ItemEffectStackRule> stackRules = new();

        public string ItemId => itemId;
        public string DisplayName => displayName;
        public ItemKind Kind => kind;
        public ItemRarity Rarity => rarity;
        public bool IsActive => isActive;
        public IReadOnlyList<ItemEffectEntry> Effects => effects ?? (IReadOnlyList<ItemEffectEntry>)System.Array.Empty<ItemEffectEntry>();
        public ItemEffectType EffectType => effects != null && effects.Count > 0 ? effects[0].EffectType : effectType;
        public float EffectValue => effects != null && effects.Count > 0 ? effects[0].Magnitude : effectValue;
        public ItemStackMode StackMode => stackMode;
        public int MaxStacks => maxStacks;
        public bool IsSingleUse => ItemKindText.IsSingleUse(kind);
        public bool IsActivePower => ItemKindText.IsActivePower(kind);
        public int ActiveChargeRooms => activeChargeRooms;
        public ItemPoolSource PoolSources => poolSources;
        public bool IsInPool(ItemPoolSource source) => source != ItemPoolSource.None && (poolSources & source) == source;
        public string ExclusiveCharacterId => exclusiveCharacterId;
        public IReadOnlyList<ItemEffectEntry> ExclusiveEffects =>
            exclusiveEffects ?? (IReadOnlyList<ItemEffectEntry>)System.Array.Empty<ItemEffectEntry>();
        public IReadOnlyList<ItemEffectStackRule> StackRules =>
            stackRules ?? (IReadOnlyList<ItemEffectStackRule>)System.Array.Empty<ItemEffectStackRule>();

        public ItemEffectStackRule GetStackRule(ItemEffectType type)
        {
            if (stackRules == null) return null;
            foreach (ItemEffectStackRule rule in stackRules)
                if (rule != null && rule.EffectType == type) return rule;
            return null;
        }

        // The stack count after which no effect of this artifact changes: the largest effect limit when every effect
        // (exclusive ones included) has one, otherwise 0 because something keeps growing.
        public int DerivedEffectStackCap
        {
            get
            {
                int cap = 0;
                foreach (ItemEffectEntry effect in Effects.Concat(ExclusiveEffects))
                {
                    if (effect == null) continue;
                    ItemEffectStackRule rule = GetStackRule(effect.EffectType);
                    if (rule == null || rule.StackLimit == 0) return 0;
                    cap = Mathf.Max(cap, rule.StackLimit);
                }

                return cap;
            }
        }

        public bool HasExclusiveEffects => !string.IsNullOrWhiteSpace(exclusiveCharacterId) && ExclusiveEffects.Count > 0;
        public bool IsExclusiveTo(string characterId) =>
            HasExclusiveEffects && string.Equals(exclusiveCharacterId, characterId, System.StringComparison.Ordinal);

        public bool IsValid => IsItemIdValidForKind(itemId, kind) &&
                               !string.IsNullOrWhiteSpace(displayName) &&
                               maxStacks >= 0 &&
                               (!IsSingleUse || maxStacks == 1) &&
                               (!IsActivePower || (maxStacks == 1 && activeChargeRooms > 0)) &&
                               (effects != null && effects.Count > 0
                                   ? effects.All(effect => effect != null && effect.TryValidate(out _))
                                   : effectValue > 0f) &&
                               IsExclusiveContractValid &&
                               AreStackRulesValid;

        // Stack-0: rules only for artifacts, at most one per effect type, each naming an effect the artifact has.
        private bool AreStackRulesValid
        {
            get
            {
                if (StackRules.Count == 0) return true;
                if (kind != ItemKind.Artifact) return false;
                HashSet<ItemEffectType> seen = new();
                foreach (ItemEffectStackRule rule in StackRules)
                {
                    if (rule == null || !seen.Add(rule.EffectType) || !rule.TryValidate(out _)) return false;
                    if (!Effects.Concat(ExclusiveEffects).Any(effect => effect != null &&
                                                                       effect.EffectType == rule.EffectType))
                        return false;
                }

                return true;
            }
        }

        // Only a passive artifact can be exclusive, and exclusive effects always name their character.
        private bool IsExclusiveContractValid => ExclusiveEffects.Count == 0
            ? string.IsNullOrWhiteSpace(exclusiveCharacterId)
            : kind == ItemKind.Artifact && !string.IsNullOrWhiteSpace(exclusiveCharacterId) &&
              ExclusiveEffects.All(effect => effect != null && effect.TryValidate(out _));

        public static bool IsItemIdValidForKind(string configuredItemId, ItemKind configuredKind)
        {
            if (string.IsNullOrWhiteSpace(configuredItemId))
            {
                return false;
            }

            return configuredKind switch
            {
                ItemKind.Artifact => configuredItemId.StartsWith("item-", System.StringComparison.Ordinal) ||
                                     configuredItemId.StartsWith("artifact-", System.StringComparison.Ordinal),
                ItemKind.Spell => configuredItemId.StartsWith("spell-", System.StringComparison.Ordinal),
                ItemKind.SingleUseSpell => configuredItemId.StartsWith("single-spell-", System.StringComparison.Ordinal),
                ItemKind.JjangsemSpell => configuredItemId.StartsWith("jjangsem-", System.StringComparison.Ordinal),
                ItemKind.Active => configuredItemId.StartsWith("active-", System.StringComparison.Ordinal),
                _ => false,
            };
        }

#if UNITY_EDITOR
        public void ConfigurePoolSources(ItemPoolSource configuredSources)
        {
            poolSources = configuredSources;
        }

        // Pool-1: pure-stat artifacts stack without limit (0).
        public void ConfigureMaxStacks(int configuredMaxStacks)
        {
            maxStacks = Mathf.Max(0, configuredMaxStacks);
        }

        // Exclusive-0: ConfigureContract leaves these alone, so older setups that rewrite the base contract keep them.
        public void ConfigureExclusive(string configuredCharacterId, params ItemEffectEntry[] configuredEffects)
        {
            List<ItemEffectEntry> configured = configuredEffects?.ToList() ?? new List<ItemEffectEntry>();
            exclusiveCharacterId = configured.Count > 0 ? configuredCharacterId : string.Empty;
            exclusiveEffects = configured;
        }

        // Stack-0: the stack rules and the effect cap they imply. ConfigureContract leaves both alone.
        public void ConfigureStackRules(params ItemEffectStackRule[] configuredRules)
        {
            stackRules = configuredRules?.ToList() ?? new List<ItemEffectStackRule>();
            maxStacks = DerivedEffectStackCap;
        }

        public void ConfigureActiveCharge(int configuredChargeRooms)
        {
            activeChargeRooms = Mathf.Max(0, configuredChargeRooms);
        }

        public void ConfigureContract(
            string configuredItemId,
            string configuredDisplayName,
            ItemRarity configuredRarity,
            bool configuredIsActive,
            int configuredMaxStacks,
            params ItemEffectEntry[] configuredEffects)
        {
            ConfigureContract(
                configuredItemId,
                configuredDisplayName,
                ItemKind.Artifact,
                configuredRarity,
                configuredIsActive,
                configuredMaxStacks,
                configuredEffects);
        }

        public void ConfigureContract(
            string configuredItemId,
            string configuredDisplayName,
            ItemKind configuredKind,
            ItemRarity configuredRarity,
            bool configuredIsActive,
            int configuredMaxStacks,
            params ItemEffectEntry[] configuredEffects)
        {
            itemId = configuredItemId;
            displayName = configuredDisplayName;
            kind = configuredKind;
            rarity = configuredRarity;
            isActive = configuredIsActive;
            maxStacks = configuredMaxStacks;
            stackMode = ItemStackMode.Additive;
            effects = configuredEffects?.ToList() ?? new List<ItemEffectEntry>();

            if (effects.Count > 0)
            {
                effectType = effects[0].EffectType;
                effectValue = effects[0].Magnitude > 0f
                    ? effects[0].Magnitude
                    : Mathf.Max(1, effects[0].IntegerAmount);
            }
        }
#endif
    }
}
