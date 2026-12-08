using System;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.World;

namespace Game.Core.Storage
{
    /// <summary>
    /// Live run statistics tracker subscribing to TV1 and TV2 events on <see cref="IGameEventBus"/>.
    /// Feeds post-run summary screens and resets cleanly on Replay (Checklist 1.1, 1.2, 2.1).
    /// </summary>
    public sealed class RunStatsTracker : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private bool _disposed;

        public int EnemiesKilled { get; private set; }
        public int BossesKilled { get; private set; }
        public int ReactionsTriggered { get; private set; }
        public int ItemsPurchased { get; private set; }
        public int GoldSpent { get; private set; }
        public int LootDropsSpawned { get; private set; }
        public int HighestFloorReached { get; private set; } = 1;
        public int AchievementsUnlocked { get; private set; }

        public RunStatsTracker(IGameEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReaction);
            _eventBus.Subscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);
            _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Subscribe<AchievementUnlockedEvent>(HandleAchievement);
        }

        /// <summary>
        /// Clears all counters cleanly for a new run / Replay.
        /// </summary>
        public void Reset()
        {
            EnemiesKilled = 0;
            BossesKilled = 0;
            ReactionsTriggered = 0;
            ItemsPurchased = 0;
            GoldSpent = 0;
            LootDropsSpawned = 0;
            HighestFloorReached = 1;
            AchievementsUnlocked = 0;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
            _eventBus.Unsubscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Unsubscribe<LootSpawnedEvent>(HandleLootSpawned);
            _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Unsubscribe<AchievementUnlockedEvent>(HandleAchievement);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null) return;
            EnemiesKilled++;
            if (evt.EnemyType.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                BossesKilled++;
            }
        }

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt != null) ReactionsTriggered++;
        }

        private void HandleShopPurchase(ShopPurchaseEvent evt)
        {
            if (evt == null) return;
            ItemsPurchased++;
            GoldSpent += evt.PricePaid;
        }

        private void HandleLootSpawned(LootSpawnedEvent evt)
        {
            if (evt != null) LootDropsSpawned++;
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt != null && evt.FloorNumber > HighestFloorReached)
            {
                HighestFloorReached = evt.FloorNumber;
            }
        }

        private void HandleAchievement(AchievementUnlockedEvent evt)
        {
            if (evt != null) AchievementsUnlocked++;
        }
    }
}
