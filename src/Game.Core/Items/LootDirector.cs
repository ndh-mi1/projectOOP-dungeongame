using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    public sealed class GroundLoot
    {
        public GridPos Position { get; }
        public Item Item { get; }
        public int Gold { get; }

        public GroundLoot(GridPos position, Item item, int gold)
        {
            Position = position;
            Item = item;
            Gold = Math.Max(0, gold);
        }
    }

    public sealed class LootSpawnedEvent
    {
        public GridPos Position { get; }
        public Item Item { get; }
        public int Gold { get; }

        public LootSpawnedEvent(GridPos position, Item item, int gold)
        {
            Position = position;
            Item = item;
            Gold = gold;
        }
    }

    /// <summary>
    /// Observer bridge listening to TV1's <see cref="EnemyKilledEvent"/> on <see cref="IGameEventBus"/>.
    /// Uses <see cref="LootRoller"/> and <see cref="LootFactoryBase"/> to spawn floor loot and handle pickups.
    /// </summary>
    public sealed class LootDirector : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private readonly LootRoller _roller;
        private readonly LootFactoryBase _standardFactory;
        private readonly LootFactoryBase _bossFactory;
        private readonly Random _random;
        private readonly List<GroundLoot> _groundLoot = new List<GroundLoot>();

        private int _currentFloor = 1;
        private bool _disposed;

        public IReadOnlyList<GroundLoot> GroundLoot => _groundLoot.AsReadOnly();

        public LootDirector(
            IGameEventBus eventBus,
            LootRoller roller,
            LootFactoryBase standardFactory,
            LootFactoryBase bossFactory,
            Random random)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _roller = roller ?? throw new ArgumentNullException(nameof(roller));
            _standardFactory = standardFactory ?? throw new ArgumentNullException(nameof(standardFactory));
            _bossFactory = bossFactory ?? throw new ArgumentNullException(nameof(bossFactory));
            _random = random ?? throw new ArgumentNullException(nameof(random));

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }

        public void SetFloor(int floorNumber)
        {
            _currentFloor = Math.Max(1, floorNumber);
        }

        /// <summary>
        /// Picks up all loot at <paramref name="position"/> into the player's inventory and returns gold gained.
        /// </summary>
        public int PickupAt(GridPos position, Inventory inventory)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));

            int goldGained = 0;
            for (int i = _groundLoot.Count - 1; i >= 0; i--)
            {
                GroundLoot drop = _groundLoot[i];
                if (drop.Position != position) continue;

                bool itemCollected = drop.Item == null || inventory.AddItem(drop.Item);
                if (itemCollected)
                {
                    goldGained += drop.Gold;
                    _groundLoot.RemoveAt(i);
                }
            }

            return goldGained;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null) return;

            bool isBoss = evt.EnemyType.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0;
            LootFactoryBase factory = isBoss ? _bossFactory : _standardFactory;

            LootCategory category = _roller.RollCategory();
            Item item = category == LootCategory.None && !isBoss
                ? null
                : CreateItemForCategory(category, factory, isBoss);

            int gold = factory.RollGold(_random, _currentFloor);
            var drop = new GroundLoot(evt.Position, item, gold);
            _groundLoot.Add(drop);
            _eventBus.Publish(new LootSpawnedEvent(evt.Position, item, gold));
        }

        private Item CreateItemForCategory(LootCategory category, LootFactoryBase factory, bool isBoss)
        {
            if (isBoss)
            {
                return factory.CreateLoot(_random, _currentFloor);
            }

            switch (category)
            {
                case LootCategory.HealthPotion:
                    return new HealthPotion(25 + (_currentFloor * 5));
                case LootCategory.ManaPotion:
                    return new ManaPotion(20 + (_currentFloor * 3));
                default:
                    return factory.CreateLoot(_random, _currentFloor);
            }
        }
    }
}
