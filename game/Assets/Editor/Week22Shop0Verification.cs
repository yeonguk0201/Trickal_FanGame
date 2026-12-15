using System;
using System.Linq;
using System.Reflection;
using TMPro;
using TrickalFanGame.Combat;
using TrickalFanGame.Frontend;
using TrickalFanGame.Item;
using TrickalFanGame.Player;
using TrickalFanGame.Resource;
using TrickalFanGame.Room;
using TrickalFanGame.Shop;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrickalFanGame.Editor
{
    // Shop-0: the shop sells three Items and three consumables through a 3×3 screen opened at the shopkeeper. The
    // screen shows the stored stock, moves its focus inside the grid, buys through the same ShopRoom rules, keeps
    // sold and free (멤버십카드) state across closing, reopening and floor rebuilds, and blocks the player meanwhile.
    public static class Week22Shop0Verification
    {
        public static void SetupAndVerifyBatch()
        {
            Week22Shop0Setup.Setup();
            string[] paths =
            {
                Week20Special4Setup.ShopRoomPrefabPath, Week20Special4Setup.CatalogPath,
                Week20Special4Setup.ShopDefinitionPath, Week13FrontendSetup.GameScenePath,
            };
            string[] guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            Week22Shop0Setup.Setup();
            Assert(guids.All(guid => !string.IsNullOrWhiteSpace(guid)) &&
                   guids.SequenceEqual(paths.Select(AssetDatabase.AssetPathToGUID)),
                "Shop-0 setup changed the shop Prefab, catalog, definition, or Game Scene GUID.");
            Verify();
        }

        // Also re-runs the shop generation and purchase rules, their gold texts, 멤버십카드, the reward selection
        // screen that shares the HUD raycaster, and the development panel.
        public static void VerifyWithRegressionsBatch()
        {
            Verify();
            // Gold-0 runs the Special-4 shop verification itself.
            Week21Gold0Verification.Verify();
            Week22Spell4Verification.Verify();
            Week21Slot0Verification.Verify();
            Week16Reward3Verification.Verify();
            Week20DevPanelVerification.Verify();
            Debug.Log("Shop-0 regression verification passed.");
        }

        [MenuItem("Trickal Fan Game/Week 22/Verify Shop-0 Shop UI")]
        public static void Verify()
        {
            ValidateContract();
            Scene scene = EditorSceneManager.OpenScene(Week13FrontendSetup.GameScenePath, OpenSceneMode.Single);
            (RoomGraphAssembler assembler, ShopSession session, ShopView view) = ValidateScene(scene);
            try
            {
                ValidateRuntime(assembler, session, view);
            }
            finally
            {
                // The runtime checks build a floor in the Game Scene; discard it without saving.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            Debug.Log("Shop-0 verification passed: the shop sells three Items and three consumables in a 3x3 screen " +
                      "opened at the shopkeeper, the focus stays inside the grid, purchases spend gold once and " +
                      "sell out their cell, consumables drop in front of the shopkeeper, the player is blocked " +
                      "while the screen is open, and sold and free state survive closing, reopening and a floor " +
                      "rebuild.");
        }

        private static void ValidateContract()
        {
            Assert(ShopCatalog.ItemOfferCount == 3 && ShopCatalog.ConsumableOfferCount == 3 &&
                   ShopCatalog.OfferCount == 6 && ShopCatalog.GridColumns == 3 && ShopCatalog.GridSlotCount == 9,
                "Shop-0 sells three Items and three consumables in a 3x3 grid (D5).");
            Assert(ShopView.FormatPrice(10) == "10 골드" && ShopView.FormatPrice(0) == ShopView.FreeLabel &&
                   ShopView.FormatPriceLabel(ShopOfferStatus.SoldOut, 10) == ShopView.SoldOutLabel &&
                   ShopView.FormatPriceLabel(ShopOfferStatus.ItemUnavailable, 10) == ShopView.ItemUnavailableLabel &&
                   ShopView.FormatPriceLabel(ShopOfferStatus.Empty, 10) == string.Empty,
                "Shop cells must show a gold price, the free label, sold out, the stack limit, or nothing.");

            ShopCatalog catalog = AssetDatabase.LoadAssetAtPath<ShopCatalog>(Week20Special4Setup.CatalogPath);
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Week13FrontendSetup.FontPath);
            Assert(catalog != null && catalog.TryValidate(out _) &&
                   catalog.Consumables.Count >= ShopCatalog.ConsumableOfferCount,
                "Run Shop-0 setup first: the shop catalog is missing or too small.");
            Assert(font != null && font.HasCharacters(Week22Shop0Setup.RequiredGlyphs(catalog)),
                "The Frontend font is missing a shop screen glyph.");
        }

        private static (RoomGraphAssembler, ShopSession, ShopView) ValidateScene(Scene scene)
        {
            ShopSession[] sessions = FindAll<ShopSession>(scene);
            ShopView[] views = FindAll<ShopView>(scene);
            RoomGraphAssembler assembler = FindAll<RoomGraphAssembler>(scene).Single();
            Assert(sessions.Length == 1 && views.Length == 1 && views[0].gameObject == sessions[0].gameObject &&
                   views[0].name == Week22Shop0Setup.OverlayName,
                "Run Shop-0 setup first: the Game Scene needs exactly one shop overlay with its session and view.");
            ShopSession session = sessions[0];
            ShopView view = views[0];
            PlayerInventory inventory = FindAll<PlayerInventory>(scene).Single();
            Assert(view.Session == session && assembler.ShopSession == session &&
                   session.PlayerActionState == inventory.GetComponent<PlayerActionState>() &&
                   session.PlayerHealth == inventory.GetComponent<Health>() && session.PlayerActionState != null &&
                   session.PlayerHealth != null,
                "The shop view, the room assembler, and the player must share the one shop session.");
            Assert(view.Overlay != null && view.Overlay.alpha == 0f && !view.Overlay.interactable &&
                   !view.Overlay.blocksRaycasts && view.GraphicRaycaster != null && view.KeeperPortrait != null &&
                   view.GoldText != null && view.DetailNameText != null && view.DetailKindText != null &&
                   view.DetailEffectText != null && view.DetailPriceText != null && view.FeedbackText != null &&
                   view.BuyButton != null && view.BuyButtonLabel != null && view.CloseButton != null,
                "The shop overlay must be saved hidden with every text and button connected.");
            Assert(view.Cells.Length == ShopCatalog.GridSlotCount &&
                   view.Cells.Distinct().Count() == ShopCatalog.GridSlotCount,
                "The shop screen needs nine distinct grid cells.");
            for (int index = 0; index < view.Cells.Length; index++)
            {
                ShopOfferCellView cell = view.Cells[index];
                Assert(cell != null && cell.CellIndex == index && cell.Button != null && cell.Content != null &&
                       cell.FocusFrame != null && cell.Icon != null && cell.IconText != null &&
                       cell.NameText != null && cell.PriceText != null &&
                       cell.Button.navigation.mode == UnityEngine.UI.Navigation.Mode.None &&
                       ((RectTransform)cell.transform).anchoredPosition == (view.UsesArtwork
                           ? ShopUiArtworkSetup.CellPosition(index)
                           : Week22Shop0Setup.CellPosition(index)),
                    $"Shop cell {index + 1} must sit at its grid position with icon, name, price, and focus frame.");
            }

            for (int row = 0; row < ShopCatalog.GridColumns; row++)
            for (int column = 1; column < ShopCatalog.GridColumns; column++)
            {
                Vector2 left = Week22Shop0Setup.CellPosition(row * ShopCatalog.GridColumns + column - 1);
                Vector2 right = Week22Shop0Setup.CellPosition(row * ShopCatalog.GridColumns + column);
                Assert(right.x - left.x >= Week22Shop0Setup.CellSize.x && Mathf.Approximately(left.y, right.y),
                    "Shop grid cells must not overlap.");
            }

            ShopRoom prefab = assembler.ShopRoomPrefab;
            Assert(prefab != null && prefab.Keeper != null &&
                   prefab.GetComponentsInChildren<Transform>(true).All(part =>
                       GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(part.gameObject) == 0),
                "The ShopRoom Prefab must have the shopkeeper and no missing scripts.");
            return (assembler, session, view);
        }

        private static void ValidateRuntime(RoomGraphAssembler assembler, ShopSession session, ShopView view)
        {
            // Edit mode skips Awake/OnEnable; the view subscribes to its session there.
            InvokeLifecycle(view, "OnEnable");
            foreach (ShopOfferCellView cell in view.Cells) InvokeLifecycle(cell, "OnEnable");

            RunProgress progress = assembler.Progress;
            progress.ResetProgress();
            int seed = FindFloorOneShopSeed(assembler.Generator);
            Assert(assembler.TryApplyGeneratedGraphForVerification(seed, out string error), error);
            GeneratedRoomNode shopNode = assembler.GeneratedGraph.FindFloor(1).Nodes
                .Single(node => node.Role == GeneratedRoomRole.Shop);
            GeneratedRoomConnection back = shopNode.DirectionalConnections[0];
            RoomPrefab parentRoom = FindRuntimeRoom(assembler, back.DestinationRoomId);
            RoomPrefab shopRoom = FindRuntimeRoom(assembler, shopNode.RoomId);
            ShopRoom shop = shopRoom.GetComponentInChildren<ShopRoom>(true);
            ShopStockState stock = progress.GetShopStock(ShopStockBuilder.BuildShopId(shopNode.RoomId));
            Assert(shop != null && stock != null && shop.Stock == stock && shop.Session == session &&
                   shop.Keeper != null && stock.Offers.Count == ShopCatalog.OfferCount &&
                   stock.Offers.Take(ShopCatalog.ItemOfferCount).All(offer => offer.Kind == ShopOfferKind.Item) &&
                   stock.Offers.Skip(ShopCatalog.ItemOfferCount).All(offer => offer.Kind == ShopOfferKind.Consumable),
                "The shop room must hold three Items then three consumables and share the scene's shop session.");

            GameObject player = assembler.Graph.Player.gameObject;
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            Health health = player.GetComponent<Health>();
            PlayerActionState actionState = player.GetComponent<PlayerActionState>();
            InvokeLifecycle(health, "Awake");
            // A bought Item can change the player's stats (max health, for one).
            InvokeLifecycle(player.GetComponent<PlayerStats>(), "Awake");
            InvokeLifecycle(inventory, "Awake");
            ShopKeeper keeper = shop.Keeper;

            // Outside the trigger the shop does not open.
            Assert(!keeper.CanInteract && !keeper.TryOpen() && !session.IsOpen && !view.IsVisible,
                "The shop must not open while the player is away from the shopkeeper.");

            parentRoom.Controller.BindRunState(progress.GetRoomState(parentRoom.Node.RoomId), true);
            Assert(assembler.Graph.TryReplaceFloor(assembler.Graph.Nodes.ToArray(), parentRoom.Node,
                assembler.Graph.Player, out error), error);
            RoomDoorSlot door = parentRoom.FindSlot(GeneratedFloorGraph.Opposite(back.Direction));
            // Drop-1: the floor-1 shop has no lock (Special-4 checks the key lock on floor 2). An earlier verifier's
            // door transition would still be inside the graph's cooldown in batch mode.
            typeof(RoomGraphController).GetField("nextTransitionTime", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(assembler.Graph, 0f);
            Assert(progress.GetResourceCount(RunResourceType.Key) == 0 && door.Doorway.TryEnter(assembler.Graph.Player) &&
                   assembler.Graph.CurrentNode == shopRoom.Node,
                "Entering the floor-1 shop must not need a key.");

            keeper.SetPlayerPresence(true, inventory, health, actionState);
            Assert(keeper.CanInteract && keeper.Prompt.gameObject.activeSelf && actionState.CanMove,
                "Next to the shopkeeper the open prompt must show.");
            Assert(keeper.TryOpen() && session.IsOpen && session.Shop == shop && session.Inventory == inventory &&
                   view.IsVisible && view.Overlay.alpha == 1f && view.Overlay.blocksRaycasts &&
                   view.GraphicRaycaster.enabled && session.BlocksPause,
                "E at the shopkeeper must open the shop screen.");
            Assert(actionState.IsShopBlocked && !actionState.CanMove && !actionState.CanBasicAttack &&
                   !actionState.CanUseLowerGradeSkill && !actionState.CanStartUltimate && !actionState.CanTransition &&
                   !keeper.CanInteract && !keeper.Prompt.gameObject.activeSelf && !keeper.TryOpen(),
                "While the shop screen is open the player must not move, attack, change rooms, or open it again.");

            // The grid shows the stored stock; the last row is empty.
            Assert(progress.GetResourceCount(RunResourceType.Gold) == 0 && view.FocusedIndex == 0 &&
                   view.GoldText.text == view.FormatGold(0),
                "The shop screen must open on the first offer and show the wallet.");
            for (int index = 0; index < view.Cells.Length; index++)
            {
                ShopOfferCellView cell = view.Cells[index];
                if (index >= stock.Offers.Count)
                {
                    Assert(cell.Offer == null && cell.Status == ShopOfferStatus.Empty && cell.Content.alpha == 0f,
                        $"Shop cell {index + 1} has no offer and must be empty.");
                    continue;
                }

                ShopOffer offer = stock.Offers[index];
                Assert(cell.Offer == offer && cell.Status == ShopOfferStatus.NotEnoughGold &&
                       cell.Content.alpha == 1f && cell.NameText.text == offer.DisplayName &&
                       cell.PriceText.text == PriceLabel(view, cell.Status, offer.Price) &&
                       cell.IsFocused == (index == 0) &&
                       cell.FocusFrame.enabled == (index == 0),
                    $"Shop cell {index + 1} must show {offer.OfferId} at its gold price.");
                // An Item shows its supplied artwork when there is one, and the short-ID placeholder otherwise.
                Sprite artwork = offer.Kind == ShopOfferKind.Item ? UserArtwork.Load(offer.Item.ItemId) : null;
                Assert(offer.Kind == ShopOfferKind.Item
                        ? cell.Icon.sprite == artwork && cell.IconText.gameObject.activeSelf == (artwork == null) &&
                          cell.IconText.text == ArtifactHudSlotView.GetShortStableId(offer.Item.ItemId)
                        : cell.Icon.sprite != null && cell.IconText.text == string.Empty,
                    $"Shop cell {index + 1} must show the Item artwork or placeholder, or the consumable's pickup " +
                    "sprite.");
            }

            // Focus moves one cell at a time. Without the artwork it stops at the edges; with it, it wraps around
            // its row and column, and the second and third columns reach 투자 and 닫기 below the grid.
            if (view.UsesArtwork)
            {
                view.MoveFocus(-1, 0);
                Assert(view.FocusedIndex == 2, "Left from the first cell must wrap to the end of the row.");
                view.MoveFocus(1, 0);
                view.MoveFocus(0, -1);
                Assert(view.FocusedIndex == 6 && view.FocusedAction == ShopFocusAction.None,
                    "Up from the first column must wrap to its bottom cell.");
                view.MoveFocus(0, 1);
                Assert(view.FocusedIndex == 0, "Down from the bottom of the first column must wrap to its top.");
            }
            else
            {
                view.MoveFocus(-1, 0);
                view.MoveFocus(0, -1);
                Assert(view.FocusedIndex == 0, "The focus must stop at the top-left edge.");
            }
            view.MoveFocus(1, 0);
            Assert(view.FocusedIndex == 1 && view.Cells[1].IsFocused && !view.Cells[0].IsFocused,
                "Right must focus the next cell.");
            view.MoveFocus(0, 1);
            Assert(view.FocusedIndex == 4 && view.DetailNameText.text == stock.Offers[4].DisplayName &&
                   view.DetailKindText.text == ShopView.ConsumableKind,
                "Down must focus the consumable row and describe it.");
            if (view.UsesArtwork) ValidateArtworkButtonRow(view);
            else
            {
                view.MoveFocus(1, 0);
                view.MoveFocus(1, 0);
                view.MoveFocus(0, 1);
                view.MoveFocus(0, 1);
            }
            Assert(view.FocusedIndex == 8 && view.Cells[8].IsFocused && !view.BuyButton.interactable &&
                   view.DetailEffectText.text == ShopView.EmptyCellMessage &&
                   view.TryPurchaseFocused() == ShopPurchaseResult.Unavailable &&
                   view.FeedbackText.text == ShopView.EmptyCellMessage,
                "The focus must stop at the bottom-right edge, and an empty cell sells nothing.");

            // An Item: refused without gold, then bought once.
            ShopOffer item = stock.Offers[0];
            view.SetFocus(item.SlotIndex);
            int stacks = inventory.GetStackCount(item.Item.ItemId);
            Assert(view.FeedbackText.text == string.Empty && view.DetailNameText.text == item.DisplayName &&
                   view.DetailKindText.text.Contains(ItemKindText.GetDisplayName(item.Item.Kind)) &&
                   view.DetailEffectText.text.StartsWith(ArtifactEffectDescription.Build(item.Item),
                       StringComparison.Ordinal) &&
                   view.DetailPriceText.text == PriceLabel(view, ShopOfferStatus.NotEnoughGold, item.Price) &&
                   !view.BuyButton.interactable &&
                   view.BuyButtonLabel.text == ShopView.BuyLabel,
                "The detail column must describe the focused Item and its price.");
            Assert(view.TryPurchaseFocused() == ShopPurchaseResult.NotEnoughGold &&
                   view.FeedbackText.text == ShopView.NotEnoughGoldMessage && !stock.IsPurchased(item.SlotIndex) &&
                   inventory.GetStackCount(item.Item.ItemId) == stacks,
                "Without enough gold the shop screen must refuse and change nothing.");
            if (view.UsesArtwork) ValidateArtworkRefusal(view, item);

            int budget = stock.Offers.Sum(offer => offer.Price);
            Assert(progress.TryAddResource(RunResourceType.Gold, budget) == budget, "Verification gold must fit.");
            view.Refresh();
            Assert(view.GoldText.text == view.FormatGold(budget) && view.BuyButton.interactable &&
                   view.Cells[item.SlotIndex].Status == ShopOfferStatus.Available,
                "Gained gold must show at once and make the focused offer buyable.");
            if (view.UsesArtwork) ValidateArtworkPopup(view, stock, item);
            Assert(Buy(view) &&
                   view.FeedbackText.text == ShopView.PurchasedMessage && stock.IsPurchased(item.SlotIndex) &&
                   inventory.GetStackCount(item.Item.ItemId) == stacks + 1 &&
                   progress.GetResourceCount(RunResourceType.Gold) == budget - item.Price &&
                   view.GoldText.text == view.FormatGold(budget - item.Price) &&
                   view.Cells[item.SlotIndex].Status == ShopOfferStatus.SoldOut &&
                   view.Cells[item.SlotIndex].PriceText.text == ShopView.SoldOutLabel &&
                   !view.BuyButton.interactable && view.FocusedIndex == item.SlotIndex && session.IsOpen,
                "Buying an Item must spend its price once, sell out its cell, and keep the screen open.");
            Assert(view.TryPurchaseFocused() == ShopPurchaseResult.SoldOut &&
                   view.FeedbackText.text == ShopView.SoldOutMessage &&
                   inventory.GetStackCount(item.Item.ItemId) == stacks + 1 &&
                   progress.GetResourceCount(RunResourceType.Gold) == budget - item.Price,
                "A sold cell must not be bought again.");

            // A consumable drops in front of the shopkeeper.
            ShopOffer consumable = stock.Offers[ShopCatalog.ItemOfferCount];
            view.SetFocus(consumable.SlotIndex);
            Assert(view.TryPurchaseFocused() == ShopPurchaseResult.Purchased && shop.LastDroppedPickup != null &&
                   shop.LastDroppedPickup.transform.parent == shopRoom.Node.ContentRoot.transform &&
                   Vector2.Distance(shop.LastDroppedPickup.transform.position,
                       shop.GetDropPosition(consumable.SlotIndex)) < 0.01f &&
                   progress.GetResourceCount(RunResourceType.Gold) == budget - item.Price - consumable.Price,
                "Buying a consumable must drop its floor pickup in front of the shopkeeper.");

            // A cell that last showed a spell card must not keep the card's black square and rarity frame for a
            // consumable's pickup art.
            ShopOfferCellView reused = view.Cells[consumable.SlotIndex];
            reused.Icon.material = UserArtwork.ItemMaterial(true, false, ItemRarity.Rare);
            reused.Bind(consumable.SlotIndex, consumable, ShopOfferStatus.Available, consumable.Price, false);
            Assert(reused.Icon.material == reused.Icon.defaultMaterial,
                "A consumable cell must drop the item artwork material a previous offer left on its icon.");
            view.Refresh();

            // Closing gives control back; reopening shows the same stock on the first offer still on sale.
            view.Close();
            Assert(!session.IsOpen && !view.IsVisible && view.Overlay.alpha == 0f && !view.Overlay.blocksRaycasts &&
                   !view.GraphicRaycaster.enabled && !actionState.IsShopBlocked && actionState.CanMove &&
                   session.BlocksPause && keeper.CanInteract,
                "Closing the shop screen must give control back, and the closing Escape must not open the pause menu.");
            Assert(keeper.TryOpen() && view.IsVisible && view.FocusedIndex == 1 &&
                   view.Cells[item.SlotIndex].Status == ShopOfferStatus.SoldOut &&
                   view.Cells[consumable.SlotIndex].Status == ShopOfferStatus.SoldOut &&
                   view.Cells.Count(cell => cell.Status == ShopOfferStatus.Available) == ShopCatalog.OfferCount - 2,
                "Reopening must show the same stock with its sold cells.");

            // 멤버십카드 while the screen is open: every offer on sale becomes free at once.
            int goldBeforeFree = progress.GetResourceCount(RunResourceType.Gold);
            Assert(stock.TryMakeFree(), "The verification shop must accept the free state.");
            view.Refresh();
            ShopOffer freeItem = stock.Offers[1];
            Assert(view.Cells.Where(cell => cell.Offer != null && !stock.IsPurchased(cell.Offer.SlotIndex)).All(cell =>
                       cell.Status == ShopOfferStatus.Free && cell.PriceText.text == ShopView.FreeLabel) &&
                   view.Cells[item.SlotIndex].PriceText.text == ShopView.SoldOutLabel &&
                   view.DetailPriceText.text == ShopView.FreeLabel && view.BuyButton.interactable &&
                   view.BuyButtonLabel.text == ShopView.TakeLabel,
                "Free offers must show the free label and the take button; sold cells stay sold.");
            int freeStacks = inventory.GetStackCount(freeItem.Item.ItemId);
            Assert(view.TryPurchaseFocused() == ShopPurchaseResult.Purchased &&
                   inventory.GetStackCount(freeItem.Item.ItemId) == freeStacks + 1 &&
                   progress.GetResourceCount(RunResourceType.Gold) == goldBeforeFree &&
                   view.TryPurchaseFocused() == ShopPurchaseResult.SoldOut,
                "A free offer must be taken once without spending gold.");

            // A floor rebuild destroys the room: the screen closes, and the rebuilt shop shows the same state.
            Assert(assembler.TryLoadFloor(2, null, out error), error);
            // Edit mode skips the room's OnDestroy; the session's own check closes it on the next frame either way.
            InvokeLifecycle(session, "Update");
            Assert(!session.IsOpen && !view.IsVisible && !actionState.IsShopBlocked,
                "Leaving the floor must close the shop screen and unblock the player.");
            Assert(assembler.TryLoadFloor(1, null, out error), error);
            ShopRoom rebuilt = FindRuntimeRoom(assembler, shopNode.RoomId).GetComponentInChildren<ShopRoom>(true);
            Assert(rebuilt != null && rebuilt != shop && rebuilt.Stock == stock && rebuilt.Session == session,
                "A rebuilt shop room must reuse its stock and the shop session.");
            rebuilt.Keeper.SetPlayerPresence(true, inventory, health, actionState);
            Assert(rebuilt.Keeper.TryOpen() && session.Shop == rebuilt && view.IsVisible &&
                   view.Cells.Count(cell => cell.Status == ShopOfferStatus.SoldOut) == 3 &&
                   view.Cells.Count(cell => cell.Status == ShopOfferStatus.Free) == ShopCatalog.OfferCount - 3 &&
                   view.FocusedIndex == 2,
                "A revisit must keep the sold cells and the free prices.");

            // The Run ending closes the screen and keeps it closed.
            progress.StopProgression();
            InvokeLifecycle(session, "Update");
            Assert(!session.IsOpen && !view.IsVisible && !actionState.IsShopBlocked && !rebuilt.Keeper.TryOpen(),
                "A stopped Run must close the shop screen and keep it closed.");
            progress.ResetProgress();
        }

        private static int FindFloorOneShopSeed(FloorGenerator generator)
        {
            for (int seed = 1; seed <= 512; seed++)
            {
                if (generator.TryGenerateForSeed(seed, out GeneratedFloorGraph graph, out _) &&
                    graph.FindFloor(1).Nodes.Any(node => node.Role == GeneratedRoomRole.Shop))
                    return seed;
            }

            throw new InvalidOperationException("No seed with a floor-1 shop was found.");
        }

        private static RoomPrefab FindRuntimeRoom(RoomGraphAssembler assembler, string roomId)
        {
            foreach (RoomNode node in assembler.Graph.Nodes)
                if (node.RoomId == roomId) return node.GetComponent<RoomPrefab>();
            throw new InvalidOperationException($"Runtime room {roomId} is missing.");
        }

        private static T[] FindAll<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static void InvokeLifecycle(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            method?.Invoke(target, null);
        }

        // Shop UI artwork: prices show a number beside the gold or elif picture instead of "10 골드".
        private static string PriceLabel(ShopView view, ShopOfferStatus status, int price) =>
            view.UsesArtwork ? ShopView.FormatCompactPriceLabel(status, price) : ShopView.FormatPriceLabel(status, price);

        // With the artwork the offer is bought through the purchase popup: Enter opens it and Enter there buys.
        private static bool Buy(ShopView view)
        {
            if (!view.UsesArtwork) return view.TryPurchaseFocused() == ShopPurchaseResult.Purchased;
            return view.OpenConfirm(true) && view.ConfirmFocused() && !view.IsConfirming &&
                   view.ConfirmPopup.alpha == 0f;
        }

        // From cell 5 (second row, third column) down to 닫기, across the button row, and back into the grid.
        private static void ValidateArtworkButtonRow(ShopView view)
        {
            view.MoveFocus(1, 0);
            view.MoveFocus(0, 1);
            Assert(view.FocusedIndex == 8, "Down must reach the bottom cell of the third column.");
            view.MoveFocus(0, 1);
            Assert(view.FocusedAction == ShopFocusAction.Close &&
                   view.IsActionButtonFocused(ShopFocusAction.Close) && !view.Cells[8].IsFocused,
                "Down from the third column's bottom cell must focus 닫기 and mark it.");
            view.MoveFocus(-1, 0);
            bool investShown = view.InvestButton != null && view.InvestButton.gameObject.activeSelf;
            Assert(view.FocusedAction == (investShown ? ShopFocusAction.Invest : ShopFocusAction.Close) &&
                   (!investShown || (view.IsActionButtonFocused(ShopFocusAction.Invest) &&
                                     !view.IsActionButtonFocused(ShopFocusAction.Close))),
                "Left on the button row must move to 투자 when it is shown.");
            view.MoveFocus(0, 1);
            Assert(view.FocusedAction == ShopFocusAction.None &&
                   view.FocusedIndex == (investShown ? 1 : 2) &&
                   !view.IsActionButtonFocused(ShopFocusAction.Close) &&
                   !view.IsActionButtonFocused(ShopFocusAction.Invest),
                "Down from a button must wrap to the top of its column.");
            view.SetFocus(8);
        }

        private static void ValidateArtworkRefusal(ShopView view, ShopOffer item)
        {
            ShopOfferCellView cell = view.Cells[item.SlotIndex];
            // QoL-0: an offer the player cannot pay still opens the popup to read it; only 구매 is refused.
            Assert(cell.Button.interactable && cell.CanOpenPurchase &&
                   cell.PriceText.color == ShopOfferCellView.ArtworkBlockedColor && cell.CurrencyIcon.enabled,
                "An offer the player cannot pay must show a red price and stay clickable to read it (QoL-0).");
            Assert(view.OpenConfirm(true) && view.IsConfirming && view.ConfirmPopup.alpha == 1f &&
                   view.IsTooltipShown && view.DetailNameText.text == item.DisplayName &&
                   view.DetailEffectText.text == ArtifactEffectDescription.Build(item.Item) &&
                   !view.BuyButton.interactable && !view.CanBuyFocused() &&
                   !view.ConfirmChoosesBuy && view.CancelFocusMark.activeSelf && !view.BuyFocusMark.activeSelf,
                "Without gold the purchase popup must still open with the description, a disabled 구매 and 취소 " +
                "chosen (QoL-0).");
            int gold = view.Session.Shop.Progress.GetResourceCount(RunResourceType.Gold);
            view.SetConfirmChoice(true);
            view.Submit(true);
            Assert(!view.IsConfirming && !view.Session.Shop.Stock.IsPurchased(item.SlotIndex) &&
                   view.Session.Shop.Progress.GetResourceCount(RunResourceType.Gold) == gold &&
                   view.FeedbackText.text == ShopView.NotEnoughGoldMessage,
                "Pressing 구매 without gold must refuse with the 골드 부족 message and buy nothing (QoL-0).");
            Assert(view.OpenConfirm(false) && !view.ConfirmChoosesBuy, "Reopening to read must choose 취소 again.");
            view.Submit(true);
            Assert(!view.IsConfirming && !view.Session.Shop.Stock.IsPurchased(item.SlotIndex),
                "Enter on 취소 must close the reading popup without buying.");
            int empty = Array.FindIndex(view.Cells, candidate => candidate.Offer == null);
            Assert(empty >= 0 && view.Cells[empty].Frame.color.a < 1f && !view.Cells[empty].Button.interactable,
                "An empty cell keeps a faded frame and opens nothing.");
            view.SetFocus(empty);
            Assert(!view.OpenConfirm(true), "An empty cell must not open the purchase popup.");
            view.SetFocus(item.SlotIndex);
        }

        private static void ValidateArtworkPopup(ShopView view, ShopStockState stock, ShopOffer item)
        {
            Assert(view.Cells[item.SlotIndex].Button.interactable && view.OpenConfirm(true) && view.IsConfirming &&
                   view.ConfirmPopup.alpha == 1f && view.ConfirmPopup.blocksRaycasts && view.IsTooltipShown &&
                   view.ConfirmTitleText.text == ShopView.PurchaseTitle &&
                   view.DetailNameText.text == item.DisplayName && view.TooltipNameText.text == item.DisplayName &&
                   view.DetailPriceText.text == item.Price.ToString() && view.ConfirmCurrencyIcon.enabled &&
                   view.ConfirmIcon.enabled && view.ConfirmIcon.sprite == view.Cells[item.SlotIndex].Icon.sprite &&
                   view.DetailEffectText.text == ArtifactEffectDescription.Build(item.Item) &&
                   view.ConfirmNoteText.text.StartsWith("현재 스택", StringComparison.Ordinal),
                "Enter on a buyable offer must open the purchase popup with its name, price, picture and tooltip.");
            RectTransform effect = view.DetailEffectText.rectTransform;
            float needed = -effect.anchoredPosition.y + ShopView.TooltipBottomPadding +
                           view.DetailEffectText.GetPreferredValues(view.DetailEffectText.text, effect.rect.width, 0f).y;
            Assert(view.Tooltip.sizeDelta.y + 0.5f >= needed && effect.sizeDelta.y + 0.5f >=
                   view.DetailEffectText.GetPreferredValues(view.DetailEffectText.text, effect.rect.width, 0f).y,
                "The tooltip must fit its effect text with the bottom padding.");
            Assert(view.ConfirmChoosesBuy && view.BuyFocusMark.activeSelf && !view.CancelFocusMark.activeSelf,
                "The purchase popup must open with 구매 chosen and ringed.");
            view.SetConfirmChoice(false);
            Assert(!view.ConfirmChoosesBuy && !view.BuyFocusMark.activeSelf && view.CancelFocusMark.activeSelf,
                "Left must move the choice and the ring to 취소.");
            view.Submit(true);
            Assert(!view.IsConfirming && !stock.IsPurchased(item.SlotIndex) && !view.BuyFocusMark.activeSelf &&
                   !view.CancelFocusMark.activeSelf,
                "Enter on 취소 must close the popup without buying.");
            Assert(view.OpenConfirm(true) && view.ConfirmChoosesBuy,
                "Reopening the popup must choose 구매 again.");
            view.MoveFocus(1, 0);
            Assert(view.FocusedIndex == item.SlotIndex && !view.ToggleInvesting(),
                "The focus and the invest list must stay put while the purchase popup is open.");
            view.CancelConfirm();
            Assert(!view.IsConfirming && view.ConfirmPopup.alpha == 0f && !view.ConfirmPopup.blocksRaycasts &&
                   !view.IsTooltipShown && !stock.IsPurchased(item.SlotIndex),
                "Cancel must close the purchase popup without buying.");
            Assert(view.OpenConfirm(false) && !view.IsTooltipShown,
                "A popup opened with the mouse shows the tooltip only while the mouse rests on the item picture.");
            view.CancelConfirm();
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
