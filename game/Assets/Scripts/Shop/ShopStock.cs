using System;
using System.Collections.Generic;
using TrickalFanGame.Item;
using TrickalFanGame.Room;

namespace TrickalFanGame.Shop
{
    public enum ShopOfferKind
    {
        Item,
        Consumable,
        // Shop-2: a single-use spell in a consumable slot. Item holds the spell; buying it drops a floor pickup.
        Spell,
    }

    // Shop-1: who runs the shop. 골디 sells better Items from a secret room; rules and prices are the same.
    public enum ShopKind
    {
        General,
        Goldi,
    }

    public sealed class ShopOffer
    {
        private ShopOffer(int slotIndex, ShopOfferKind kind, ItemDefinition item, ShopConsumable consumable, int price,
            int elifPrice, SingleUseItemPickup spellPickupPrefab = null)
        {
            SpellPickupPrefab = spellPickupPrefab;
            SlotIndex = slotIndex;
            Kind = kind;
            Item = item;
            Consumable = consumable;
            Price = price;
            ElifPrice = elifPrice;
        }

        public int SlotIndex { get; }
        public ShopOfferKind Kind { get; }
        public ItemDefinition Item { get; }
        public ShopConsumable Consumable { get; }
        // The listed gold price. An elif offer keeps it as the base of its elif price.
        public int Price { get; }
        // Elif-3: above zero, the offer is sold for this much permanent elif only (never gold, never discounted).
        public int ElifPrice { get; }
        public bool IsElifPriced => ElifPrice > 0;
        public SingleUseItemPickup SpellPickupPrefab { get; }
        public string OfferId => Kind switch
        {
            ShopOfferKind.Item => $"item:{Item.ItemId}",
            ShopOfferKind.Spell => $"spell:{Item.ItemId}",
            _ => $"consumable:{Consumable.ConsumableId}",
        };
        public string DisplayName => Kind == ShopOfferKind.Consumable ? Consumable.DisplayName : Item.DisplayName;

        public static ShopOffer ForItem(int slotIndex, ItemDefinition item, int price) =>
            new(slotIndex, ShopOfferKind.Item, item, null, price, 0);

        public static ShopOffer ForSpell(int slotIndex, ItemDefinition spell, int price,
            SingleUseItemPickup pickupPrefab) =>
            new(slotIndex, ShopOfferKind.Spell, spell, null, price, 0, pickupPrefab);

        public static ShopOffer ForConsumable(int slotIndex, ShopConsumable consumable) =>
            new(slotIndex, ShopOfferKind.Consumable, null, consumable, consumable.Price, 0);

        // The same Item at gold price ÷ 10 (rounded up) in elif.
        public ShopOffer WithElifPrice() => Kind == ShopOfferKind.Item
            ? new ShopOffer(SlotIndex, Kind, Item, null, Price, ShopUpgrades.ElifPriceOf(Price))
            : this;
    }

    // One shop's rolled offers and which slots are sold. RunProgress keeps it for the whole Run, so revisits and floor
    // rebuilds show the same offers and never sell a slot twice. Offers are listed in slot order; the base offers take
    // slots 0..5 and Elif-3's extra offers (상품 칸 추가) take the empty last grid row, slots 6..8.
    public sealed class ShopStockState
    {
        private readonly List<ShopOffer> offers;
        private readonly bool[] purchased = new bool[ShopCatalog.GridSlotCount];
        private readonly Func<int, ShopOffer> extraOfferFactory;
        // Reroll-0: new offers for the unsold slots from a reroll index (ShopStockBuilder.RerollOffers).
        private Func<int, ShopStockState, IReadOnlyList<ShopOffer>> rerollFactory;

        public ShopStockState(string shopId, ShopOffer[] configuredOffers, ShopKind kind = ShopKind.General,
            Func<int, ShopOffer> configuredExtraOfferFactory = null, int configuredDiscountSeed = 0)
        {
            ShopId = shopId;
            Kind = kind;
            offers = new List<ShopOffer>(configuredOffers ?? Array.Empty<ShopOffer>());
            extraOfferFactory = configuredExtraOfferFactory;
            DiscountSeed = configuredDiscountSeed;
        }

        public string ShopId { get; }
        // 상점 할인: the shop's sale roll and which offers it covers come from this seed, so they stay the same on
        // revisits, and a higher level only adds to the sale (a roll that hit still hits, chosen offers stay chosen).
        public int DiscountSeed { get; }
        public ShopKind Kind { get; }
        public IReadOnlyList<ShopOffer> Offers => offers;
        public int ExtraSlotCount { get; private set; }
        // Spell-4 (멤버십카드): once set, every offer still on sale costs nothing, including an elif offer and extra
        // offers added afterwards. Kept with the stock for the Run.
        public bool IsFree { get; private set; }
        public event Action<int> Purchased;
        public event Action PricesChanged;
        public event Action OffersChanged;

        public static int FirstExtraSlot => ShopCatalog.OfferCount;
        public static int MaxExtraSlots => ShopCatalog.GridSlotCount - ShopCatalog.OfferCount;

        public ShopOffer GetOffer(int slotIndex)
        {
            foreach (ShopOffer offer in offers)
                if (offer.SlotIndex == slotIndex) return offer;
            return null;
        }

        // The listed price before discounts: 0 when free, otherwise the gold price (an elif offer's elif price is
        // ShopOffer.ElifPrice). ShopRoom.GetPrice is what a purchase pays.
        public int GetPrice(int slotIndex)
        {
            ShopOffer offer = GetOffer(slotIndex);
            return IsFree || offer == null ? 0 : offer.Price;
        }

        public bool HasSale(int discountLevel)
        {
            ShopDiscountTier tier = ShopUpgrades.DiscountTierOf(discountLevel);
            if (tier.OfferCount <= 0 || tier.RatePercent <= 0) return false;
            uint roll = unchecked((uint)FloorGenerator.DeriveSeed(DiscountSeed, 0, ShopStockBuilder.DiscountSalt));
            return roll % 100u < (uint)tier.ChancePercent;
        }

        // The discount rate on this slot at this 상점 할인 level, 0 when it is not on sale. Artifacts, 권능 and spells
        // can be on sale; consumables and elif offers never are. Sold offers keep their place in the order, so
        // buying a sale offer never moves the sale to another one.
        public int GetDiscountPercent(int slotIndex, int discountLevel)
        {
            if (!HasSale(discountLevel)) return 0;
            ShopDiscountTier tier = ShopUpgrades.DiscountTierOf(discountLevel);
            List<ShopOffer> candidates = offers.FindAll(IsDiscountable);
            candidates.Sort((left, right) =>
            {
                int order = DiscountOrderOf(left.SlotIndex).CompareTo(DiscountOrderOf(right.SlotIndex));
                return order != 0 ? order : left.SlotIndex.CompareTo(right.SlotIndex);
            });
            for (int index = 0; index < candidates.Count && index < tier.OfferCount; index++)
                if (candidates[index].SlotIndex == slotIndex) return tier.RatePercent;
            return 0;
        }

        public static bool IsDiscountable(ShopOffer offer) =>
            offer != null && offer.Kind != ShopOfferKind.Consumable && !offer.IsElifPriced && offer.Price > 0;

        private uint DiscountOrderOf(int slotIndex) =>
            unchecked((uint)FloorGenerator.DeriveSeed(DiscountSeed, slotIndex + 1, ShopStockBuilder.DiscountSalt));

        public bool TryMakeFree()
        {
            if (IsFree) return false;
            IsFree = true;
            PricesChanged?.Invoke();
            return true;
        }

        // Elif-3: 상품 칸 추가 fills empty last-row slots up to count. Each extra offer depends only on the shop and
        // its slot, so buying the upgrade earlier or later gives the same offer. Existing offers never change.
        public bool EnsureExtraSlots(int count)
        {
            int target = Math.Min(Math.Max(0, count), MaxExtraSlots);
            bool added = false;
            while (ExtraSlotCount < target && extraOfferFactory != null)
            {
                int slot = FirstExtraSlot + ExtraSlotCount;
                ShopOffer offer = extraOfferFactory(slot);
                if (offer == null || offer.SlotIndex != slot || GetOffer(slot) != null) break;
                offers.Add(offer);
                ExtraSlotCount++;
                added = true;
            }

            if (added) OffersChanged?.Invoke();
            return added;
        }

        // Development panel: makes one Item offer still on sale an elif offer, to test elif purchases on demand.
        public bool TryConvertToElifPrice(int slotIndex)
        {
            int index = offers.FindIndex(offer => offer.SlotIndex == slotIndex);
            if (index < 0 || IsPurchased(slotIndex) || offers[index].Kind != ShopOfferKind.Item ||
                offers[index].IsElifPriced)
                return false;
            offers[index] = offers[index].WithElifPrice();
            PricesChanged?.Invoke();
            return true;
        }

        public bool HasUnsoldOffers => offers.Exists(offer => !IsPurchased(offer.SlotIndex));
        public bool CanReroll => rerollFactory != null && HasUnsoldOffers;

        public void ConfigureReroll(Func<int, ShopStockState, IReadOnlyList<ShopOffer>> configuredFactory)
        {
            rerollFactory = configuredFactory;
        }

        // Reroll-0 (리스티의 게임 컨트롤러): replaces every unsold offer with the one the reroll rolled for its slot. Sold
        // slots stay sold, a free shop stays free, and extra slots opened later still roll their usual offers.
        public bool TryReroll(int rerollIndex)
        {
            if (!CanReroll) return false;
            bool changed = false;
            foreach (ShopOffer replacement in rerollFactory(rerollIndex, this) ?? Array.Empty<ShopOffer>())
            {
                if (replacement == null || IsPurchased(replacement.SlotIndex)) continue;
                int index = offers.FindIndex(offer => offer.SlotIndex == replacement.SlotIndex);
                if (index < 0) continue;
                offers[index] = replacement;
                changed = true;
            }

            if (!changed) return false;
            OffersChanged?.Invoke();
            PricesChanged?.Invoke();
            return true;
        }

        public bool IsPurchased(int slotIndex) => slotIndex >= 0 && slotIndex < purchased.Length && purchased[slotIndex];

        public bool TryMarkPurchased(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= purchased.Length || purchased[slotIndex] || GetOffer(slotIndex) == null)
                return false;
            purchased[slotIndex] = true;
            Purchased?.Invoke(slotIndex);
            return true;
        }
    }

    public static class ShopStockBuilder
    {
        public const uint StockSalt = 0x53544F4Bu;
        // Elif-3: the elif offer roll and the extra-slot offers hash the stock seed apart from the offers' own rolls,
        // so a seed lists the same Items with or without them.
        public const uint ElifOfferSalt = 0x454C4F46u;
        public const uint ExtraSlotSalt = 0x45585452u;
        // Shop-2: spell rolls hash apart too, so the Items and the consumable draw order do not depend on them.
        public const uint SpellSlotSalt = 0x5350454Cu;
        // Reroll-0: each reroll of a shop seeds its offers from the stock seed and the reroll index.
        public const uint RerollSalt = 0x52524C53u;
        // 상점 할인: the sale roll and the sale order hash the stock seed apart from every other roll.
        public const uint DiscountSalt = 0x44495343u;
        private const int SpellPickSeedOffset = 16;
        // Shop-1: 골디 sells Items of this rarity or better.
        public const ItemRarity GoldiMinimumRarity = ItemRarity.Rare;

        // Pool-0: shop artifact offers (base and extra slots, general and 골디) draw from the shop pool first.
        public const ItemPoolSource RewardPoolSource = ItemPoolSource.Shop;

        public static string BuildShopId(string roomId) => $"{roomId}:shop";

        // Items use the treasure-room rarity weights (distinct, skipping maxed stacks at roll time); consumables are
        // distinct picks from the catalog. If too few Items are eligible, extra consumables fill the empty slots.
        // The 골디 shop rolls among Items of GoldiMinimumRarity or better first and fills what is left from the rest.
        // Power-2: when the room's 권능 roll hits (ActivePowerOffers.ShopPercent), the last Item slot sells one
        // 교주의 권능 from powerPool at the Rare price instead.
        // Elif-3: with rollElifPrice, ShopUpgrades.ElifOfferPercent of shops sell one artifact offer for elif (never
        // the 권능 or a consumable). The stock also knows how to fill the extra slots 상품 칸 추가 opens.
        // Shop-2: with a spellPool, each of the three consumable slots independently sells a distinct spell at
        // ShopCatalog.SpellSlotPercent. Slots that only fill in for missing Items stay consumables.
        public static ShopStockState Build(string roomId, int roomContentSeed, ShopCatalog catalog,
            IReadOnlyList<ItemDefinition> itemPool, PlayerInventory inventory, ShopKind kind = ShopKind.General,
            IReadOnlyList<ItemDefinition> powerPool = null, bool rollElifPrice = false,
            IReadOnlyList<ItemDefinition> spellPool = null, SingleUseItemPickup spellPickupPrefab = null)
        {
            itemPool = WithoutMoneyItems(itemPool);
            string shopId = BuildShopId(roomId);
            int stockSeed = StockSeedOf(roomContentSeed);
            List<ShopOffer> offers = new(ShopCatalog.OfferCount);
            ItemDefinition power = ActivePowerOffers.RollShop(roomContentSeed)
                ? ActivePowerOffers.Choose(powerPool, ActivePowerOffers.HeldPower(inventory),
                    unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, 0, ActivePowerOffers.ShopSalt)))
                : null;
            int itemLimit = ShopCatalog.ItemOfferCount - (power != null ? 1 : 0);
            SplitByRarity(itemPool, out List<ItemDefinition> better, out List<ItemDefinition> rest);
            if (kind == ShopKind.Goldi)
            {
                AddItemOffers(offers, better, inventory, stockSeed, shopId, catalog, itemLimit);
                AddItemOffers(offers, rest, inventory, stockSeed, shopId + ":fill", catalog, itemLimit);
            }
            else
            {
                AddItemOffers(offers, itemPool, inventory, stockSeed, shopId, catalog, itemLimit);
            }

            if (rollElifPrice && RollElifOffer(stockSeed, offers.Count, out int elifIndex))
                offers[elifIndex] = offers[elifIndex].WithElifPrice();

            if (power != null) offers.Add(ShopOffer.ForItem(offers.Count, power, catalog.GetItemPrice(power.Rarity)));

            List<ShopConsumable> consumables = new(catalog.Consumables);
            consumables.Sort((left, right) => string.CompareOrdinal(left.ConsumableId, right.ConsumableId));
            uint state = unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, 1, StockSalt));
            List<ItemDefinition> spells = SellableSpells(spellPool, spellPickupPrefab);
            while (offers.Count < ShopCatalog.OfferCount)
            {
                if (TryRollSpell(offers.Count, stockSeed, catalog, spells, out ItemDefinition spell))
                {
                    offers.Add(ShopOffer.ForSpell(offers.Count, spell, catalog.SpellPrice, spellPickupPrefab));
                    continue;
                }

                if (consumables.Count == 0) break;
                state = state == 0u ? 0x6D2B79F5u : state;
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                int index = (int)(state % (uint)consumables.Count);
                offers.Add(ShopOffer.ForConsumable(offers.Count, consumables[index]));
                consumables.RemoveAt(index);
            }

            ShopOffer[] baseOffers = offers.ToArray();
            IReadOnlyList<ItemDefinition> extraPool = kind == ShopKind.Goldi && better.Count > 0 ? better : itemPool;
            ShopStockState stock = new(shopId, baseOffers, kind,
                slot => BuildExtraOffer(slot, baseOffers, extraPool, stockSeed, shopId, catalog), stockSeed);
            List<ItemDefinition> sellableSpells = SellableSpells(spellPool, spellPickupPrefab);
            stock.ConfigureReroll((rerollIndex, current) => RerollOffers(current, rerollIndex, stockSeed, catalog,
                itemPool, better, rest, inventory, powerPool, sellableSpells, spellPickupPrefab));
            return stock;
        }

        // Reroll-0 (plan 33 §3.5, 사용자 결정 2026-12-02): every unsold slot rolls again and keeps its kind. Artifact
        // slots draw distinct artifacts the way the stock did (골디 better rarities first) and keep an elif price, the
        // 권능 slot draws from the 권능 list, and the consumable slots roll spell or consumable again with the shop's
        // spell chance. Prices follow the new offers.
        public static List<ShopOffer> RerollOffers(ShopStockState stock, int rerollIndex, int stockSeed,
            ShopCatalog catalog, IReadOnlyList<ItemDefinition> itemPool, IReadOnlyList<ItemDefinition> better,
            IReadOnlyList<ItemDefinition> rest, PlayerInventory inventory, IReadOnlyList<ItemDefinition> powerPool,
            IReadOnlyList<ItemDefinition> spells, SingleUseItemPickup spellPickupPrefab)
        {
            List<ShopOffer> result = new();
            if (stock == null || catalog == null) return result;
            int seed = FloorGenerator.DeriveSeed(stockSeed, rerollIndex, RerollSalt);
            string key = $"{stock.ShopId}:reroll-{rerollIndex}";

            List<ShopOffer> artifactSlots = new();
            List<ShopOffer> powerSlots = new();
            List<ShopOffer> consumableSlots = new();
            foreach (ShopOffer offer in stock.Offers)
            {
                if (stock.IsPurchased(offer.SlotIndex)) continue;
                if (offer.Kind != ShopOfferKind.Item) consumableSlots.Add(offer);
                else if (offer.Item.IsActivePower) powerSlots.Add(offer);
                else artifactSlots.Add(offer);
            }

            if (artifactSlots.Count > 0)
            {
                List<ItemDefinition> picks = new();
                if (stock.Kind == ShopKind.Goldi)
                {
                    AddArtifactPicks(picks, better, inventory, seed, key, artifactSlots.Count);
                    AddArtifactPicks(picks, rest, inventory, seed, key + ":fill", artifactSlots.Count);
                }
                else
                {
                    AddArtifactPicks(picks, itemPool, inventory, seed, key, artifactSlots.Count);
                }

                for (int index = 0; index < artifactSlots.Count && index < picks.Count; index++)
                {
                    ShopOffer old = artifactSlots[index];
                    ShopOffer offer = ShopOffer.ForItem(old.SlotIndex, picks[index],
                        catalog.GetItemPrice(picks[index].Rarity));
                    result.Add(old.IsElifPriced ? offer.WithElifPrice() : offer);
                }
            }

            foreach (ShopOffer old in powerSlots)
            {
                ItemDefinition power = ActivePowerOffers.Choose(powerPool, ActivePowerOffers.HeldPower(inventory),
                    unchecked((uint)FloorGenerator.DeriveSeed(seed, old.SlotIndex, ActivePowerOffers.ShopSalt)));
                if (power != null)
                    result.Add(ShopOffer.ForItem(old.SlotIndex, power, catalog.GetItemPrice(power.Rarity)));
            }

            List<ShopConsumable> allConsumables = new(catalog.Consumables);
            allConsumables.Sort((left, right) => string.CompareOrdinal(left.ConsumableId, right.ConsumableId));
            List<ShopConsumable> consumables = new(allConsumables);
            List<ItemDefinition> spellsLeft = spellPickupPrefab != null && spells != null
                ? new List<ItemDefinition>(spells)
                : new List<ItemDefinition>();
            uint state = unchecked((uint)FloorGenerator.DeriveSeed(seed, 1, StockSalt));
            foreach (ShopOffer old in consumableSlots)
            {
                if (TryRollSpell(old.SlotIndex, seed, catalog, spellsLeft, out ItemDefinition spell))
                {
                    result.Add(ShopOffer.ForSpell(old.SlotIndex, spell, catalog.SpellPrice, spellPickupPrefab));
                    continue;
                }

                if (consumables.Count == 0) consumables.AddRange(allConsumables);
                if (consumables.Count == 0) continue;
                state = state == 0u ? 0x6D2B79F5u : state;
                state ^= state << 13; state ^= state >> 17; state ^= state << 5;
                int pick = (int)(state % (uint)consumables.Count);
                result.Add(ShopOffer.ForConsumable(old.SlotIndex, consumables[pick]));
                consumables.RemoveAt(pick);
            }

            return result;
        }

        private static void AddArtifactPicks(List<ItemDefinition> picks, IReadOnlyList<ItemDefinition> pool,
            PlayerInventory inventory, int seed, string key, int count)
        {
            if (picks.Count >= count || pool == null) return;
            List<ItemDefinition> remaining = new();
            foreach (ItemDefinition item in pool)
                if (item != null && !picks.Contains(item)) remaining.Add(item);
            foreach (ItemRewardCandidate candidate in ArtifactRewardSelector.BuildCandidates(remaining, inventory,
                         seed, key, null, RewardPoolSource))
            {
                if (picks.Count >= count) break;
                if (candidate.IsItem) picks.Add(candidate.Definition);
            }
        }

        public static int StockSeedOf(int roomContentSeed) => FloorGenerator.DeriveSeed(roomContentSeed, 0, StockSalt);

        // Shop-2 (user decision, 2026-11-23): a shop never sells anything that pays out money or waives its prices,
        // whether spell or artifact. A new effect of that sort must join this list.
        public static bool IsMoneyEffect(ItemEffectType type) => type is ItemEffectType.GainGold or
            ItemEffectType.GainRandomGold or ItemEffectType.GainGoldOnAcquire or
            ItemEffectType.GainPermanentElifRollOnAcquire or ItemEffectType.FreeCurrentShopOffers;

        public static bool IsMoneyItem(ItemDefinition item)
        {
            if (item == null) return false;
            if (item.Effects.Count == 0) return IsMoneyEffect(item.EffectType);
            foreach (ItemEffectEntry effect in item.Effects)
                if (IsMoneyEffect(effect.EffectType)) return true;
            return false;
        }

        public static bool IsSellableSpell(ItemDefinition item) =>
            item != null && item.IsValid && item.IsActive && item.Kind == ItemKind.SingleUseSpell && !IsMoneyItem(item);

        private static List<ItemDefinition> WithoutMoneyItems(IReadOnlyList<ItemDefinition> pool)
        {
            if (pool == null) return null;
            List<ItemDefinition> sellable = new(pool.Count);
            foreach (ItemDefinition item in pool)
                if (!IsMoneyItem(item)) sellable.Add(item);
            return sellable;
        }

        // Sorted by stable ID, so reordering the source list never changes what a seed sells.
        private static List<ItemDefinition> SellableSpells(IReadOnlyList<ItemDefinition> pool,
            SingleUseItemPickup pickupPrefab)
        {
            List<ItemDefinition> spells = new();
            if (pool == null || pickupPrefab == null) return spells;
            foreach (ItemDefinition item in pool)
                if (IsSellableSpell(item)) spells.Add(item);
            spells.Sort((left, right) => string.CompareOrdinal(left.ItemId, right.ItemId));
            return spells;
        }

        private static bool TryRollSpell(int slot, int stockSeed, ShopCatalog catalog, List<ItemDefinition> spells,
            out ItemDefinition spell)
        {
            spell = null;
            if (slot < ShopCatalog.ItemOfferCount || spells.Count == 0) return false;
            uint roll = unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, slot, SpellSlotSalt));
            if (roll % 100u >= (uint)catalog.SpellSlotPercent) return false;
            uint pick = unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, slot + SpellPickSeedOffset, SpellSlotSalt));
            // Rarity-0: the spell weighs by its rarity.
            int index = SpellRaritySelector.PickIndex(spells, pick);
            spell = spells[index];
            spells.RemoveAt(index);
            return true;
        }

        // Elif-3: whether this shop sells an elif offer and which of its first artifactCount offers it is.
        public static bool RollElifOffer(int stockSeed, int artifactCount, out int index)
        {
            index = -1;
            if (artifactCount <= 0) return false;
            uint roll = unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, 0, ElifOfferSalt));
            if (roll % 100u >= ShopUpgrades.ElifOfferPercent) return false;
            index = (int)(unchecked((uint)FloorGenerator.DeriveSeed(stockSeed, 1, ElifOfferSalt)) %
                          (uint)artifactCount);
            return true;
        }

        // Extra slot k rolls from the pool minus the shop's base Items and the Items of the extra slots before it.
        // It ignores the inventory so the offer never depends on when the upgrade was bought; a maxed Item shows as
        // "보유 한도" like any other offer.
        private static ShopOffer BuildExtraOffer(int slot, IReadOnlyList<ShopOffer> baseOffers,
            IReadOnlyList<ItemDefinition> pool, int stockSeed, string shopId, ShopCatalog catalog)
        {
            int extraIndex = slot - ShopStockState.FirstExtraSlot;
            if (extraIndex < 0 || extraIndex >= ShopStockState.MaxExtraSlots || pool == null || catalog == null)
                return null;
            HashSet<string> taken = new(StringComparer.Ordinal);
            foreach (ShopOffer offer in baseOffers)
                if (offer.Kind == ShopOfferKind.Item) taken.Add(offer.Item.ItemId);

            ItemDefinition chosen = null;
            for (int index = 0; index <= extraIndex; index++)
            {
                List<ItemDefinition> remaining = new();
                foreach (ItemDefinition item in pool)
                    if (item != null && !taken.Contains(item.ItemId)) remaining.Add(item);
                chosen = null;
                foreach (ItemRewardCandidate candidate in ArtifactRewardSelector.BuildCandidates(remaining, null,
                             FloorGenerator.DeriveSeed(stockSeed, index, ExtraSlotSalt), $"{shopId}:extra-{index}",
                             null, RewardPoolSource))
                {
                    if (!candidate.IsItem) continue;
                    chosen = candidate.Definition;
                    break;
                }

                if (chosen == null) return null;
                taken.Add(chosen.ItemId);
            }

            return ShopOffer.ForItem(slot, chosen, catalog.GetItemPrice(chosen.Rarity));
        }

        private static void SplitByRarity(IReadOnlyList<ItemDefinition> itemPool, out List<ItemDefinition> better,
            out List<ItemDefinition> rest)
        {
            better = new List<ItemDefinition>();
            rest = new List<ItemDefinition>();
            if (itemPool == null) return;
            foreach (ItemDefinition item in itemPool)
                if (item != null) (item.Rarity >= GoldiMinimumRarity ? better : rest).Add(item);
        }

        private static void AddItemOffers(List<ShopOffer> offers, IReadOnlyList<ItemDefinition> itemPool,
            PlayerInventory inventory, int stockSeed, string rewardId, ShopCatalog catalog, int itemLimit)
        {
            if (offers.Count >= itemLimit) return;
            foreach (ItemRewardCandidate candidate in ArtifactRewardSelector.BuildCandidates(
                         itemPool, inventory, stockSeed, rewardId, null, RewardPoolSource))
            {
                if (offers.Count >= itemLimit) break;
                if (candidate.IsItem)
                    offers.Add(ShopOffer.ForItem(offers.Count, candidate.Definition,
                        catalog.GetItemPrice(candidate.Definition.Rarity)));
            }
        }
    }
}
