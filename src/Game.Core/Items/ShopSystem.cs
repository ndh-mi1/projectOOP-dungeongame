using System;
using System.Collections.Generic;
using Game.Core.Contracts;

namespace Game.Core.Items
{
    public sealed class ShopPurchaseEvent
    {
        public string OfferId { get; }
        public string ItemName { get; }
        public int PricePaid { get; }

        public ShopPurchaseEvent(string offerId, string itemName, int pricePaid)
        {
            OfferId = offerId;
            ItemName = itemName;
            PricePaid = pricePaid;
        }
    }

    /// <summary>
    /// Represents a single purchasable stock entry in a dungeon shop.
    /// </summary>
    public sealed class ShopOffer
    {
        private readonly Func<Item> _itemFactory;

        public string OfferId { get; }
        public string DisplayName { get; }
        public int Price { get; }
        public int Stock { get; private set; }
        public bool IsSoldOut => Stock <= 0;

        public ShopOffer(string offerId, string displayName, int price, int stock, Func<Item> itemFactory)
        {
            if (string.IsNullOrWhiteSpace(offerId))
            {
                throw new ArgumentException("OfferId cannot be empty.", nameof(offerId));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("DisplayName cannot be empty.", nameof(displayName));
            }

            if (price < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(price), "Price must be at least 1.");
            }

            if (stock < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(stock), "Stock cannot be negative.");
            }

            OfferId = offerId;
            DisplayName = displayName;
            Price = price;
            Stock = stock;
            _itemFactory = itemFactory ?? throw new ArgumentNullException(nameof(itemFactory));
        }

        internal Item CreateItem() => _itemFactory() ?? throw new InvalidOperationException("Shop offer factory returned null.");

        internal void DecrementStock()
        {
            if (Stock > 0)
            {
                Stock--;
            }
        }
    }

    /// <summary>
    /// Manages buying and selling items between <see cref="Wallet"/> and <see cref="Inventory"/>.
    /// Enforces atomic transactions: never deducts gold if inventory is full or stock is empty.
    /// </summary>
    public sealed class ShopSystem
    {
        public const float SellRefundRatio = 0.5f;

        private readonly List<ShopOffer> _offers = new List<ShopOffer>();
        private readonly IGameEventBus _eventBus;

        public IReadOnlyList<ShopOffer> Offers => _offers.AsReadOnly();

        public ShopSystem(IEnumerable<ShopOffer> offers, IGameEventBus eventBus = null)
        {
            if (offers == null)
            {
                throw new ArgumentNullException(nameof(offers));
            }

            foreach (ShopOffer offer in offers)
            {
                if (offer != null)
                {
                    _offers.Add(offer);
                }
            }

            _eventBus = eventBus;
        }

        /// <summary>
        /// Attempts to buy an item by offer ID. Atomic: checks stock, gold, and inventory space before mutating.
        /// </summary>
        public bool TryBuy(string offerId, Wallet wallet, Inventory inventory)
        {
            if (string.IsNullOrWhiteSpace(offerId) || wallet == null || inventory == null)
            {
                return false;
            }

            ShopOffer offer = FindOffer(offerId);
            if (offer == null || offer.IsSoldOut || inventory.IsFull || wallet.Gold < offer.Price)
            {
                return false;
            }

            Item item = offer.CreateItem();
            if (!wallet.TrySpend(offer.Price))
            {
                return false;
            }

            if (!inventory.AddItem(item))
            {
                wallet.AddGold(offer.Price);
                return false;
            }

            offer.DecrementStock();
            _eventBus?.Publish(new ShopPurchaseEvent(offer.OfferId, item.Name, offer.Price));
            return true;
        }

        /// <summary>
        /// Sells an item from the player's inventory for half its base value (minimum 1 gold).
        /// </summary>
        public int Sell(Item item, int basePrice, Wallet wallet, Inventory inventory)
        {
            if (item == null || wallet == null || inventory == null || basePrice < 1)
            {
                return 0;
            }

            if (!inventory.RemoveItem(item))
            {
                return 0;
            }

            int refund = Math.Max(1, (int)Math.Round(basePrice * SellRefundRatio));
            wallet.AddGold(refund);
            return refund;
        }

        private ShopOffer FindOffer(string offerId)
        {
            foreach (ShopOffer offer in _offers)
            {
                if (string.Equals(offer.OfferId, offerId, StringComparison.OrdinalIgnoreCase))
                {
                    return offer;
                }
            }

            return null;
        }
    }
}
