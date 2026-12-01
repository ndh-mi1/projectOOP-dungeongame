using System;
using System.Collections.Generic;
using Game.Core.Contracts;

namespace Game.Core.Items
{
    /// <summary>
    /// Event published whenever the inventory content changes (Observer bridge to HUD/UI).
    /// </summary>
    public sealed class InventoryChangedEvent
    {
        public int ItemCount { get; }
        public int Capacity { get; }

        public InventoryChangedEvent(int itemCount, int capacity)
        {
            ItemCount = itemCount;
            Capacity = capacity;
        }
    }

    /// <summary>
    /// Player bag with a fixed capacity (Aggregation: items live independently of the bag).
    /// Protects invariants: 0 &lt;= Count &lt;= Capacity, no null items, no duplicate instances.
    /// Exposes content only as <see cref="IReadOnlyList{T}"/>.
    /// </summary>
    public sealed class Inventory
    {
        private readonly List<Item> _items = new List<Item>();
        private readonly IGameEventBus _eventBus;

        public int Capacity { get; }
        public int Count => _items.Count;
        public bool IsFull => _items.Count >= Capacity;
        public IReadOnlyList<Item> Items => _items.AsReadOnly();

        public Inventory(int capacity, IGameEventBus eventBus = null)
        {
            if (capacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(capacity), "Inventory capacity must be at least 1.");
            }

            Capacity = capacity;
            _eventBus = eventBus;
        }

        /// <summary>
        /// Adds an item. Returns false if the bag is full or the same instance is already inside.
        /// </summary>
        public bool AddItem(Item item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (IsFull || _items.Contains(item))
            {
                return false;
            }

            _items.Add(item);
            PublishChanged();
            return true;
        }

        /// <summary>
        /// Removes an item instance. Returns false if it was not in the bag.
        /// </summary>
        public bool RemoveItem(Item item)
        {
            if (item == null || !_items.Remove(item))
            {
                return false;
            }

            PublishChanged();
            return true;
        }

        public bool Contains(Item item) => item != null && _items.Contains(item);

        /// <summary>
        /// Uses an item from this bag through its polymorphic <see cref="Item.Use"/> behavior.
        /// </summary>
        public bool UseItem(Item item, ItemUseContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.Inventory != this)
            {
                throw new ArgumentException("Context must reference this inventory.", nameof(context));
            }

            if (!Contains(item))
            {
                return false;
            }

            return item.Use(context);
        }

        /// <summary>
        /// Removes all items (used when starting a new run).
        /// </summary>
        public void Clear()
        {
            if (_items.Count == 0)
            {
                return;
            }

            _items.Clear();
            PublishChanged();
        }

        private void PublishChanged()
        {
            _eventBus?.Publish(new InventoryChangedEvent(_items.Count, Capacity));
        }
    }
}
