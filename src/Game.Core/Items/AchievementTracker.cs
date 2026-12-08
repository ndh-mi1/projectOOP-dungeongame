using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.World;

namespace Game.Core.Items
{
    public enum AchievementId
    {
        FirstBlood = 1,
        MonsterSlayer = 2,
        BossBane = 3,
        BigSpender = 4,
        DeepDelver = 5,
        CrystalSavior = 6
    }

    public sealed class AchievementUnlockedEvent
    {
        public AchievementId Id { get; }
        public string Title { get; }
        public string Description { get; }

        public AchievementUnlockedEvent(AchievementId id, string title, string description)
        {
            Id = id;
            Title = title;
            Description = description;
        }
    }

    /// <summary>
    /// Observer Pattern OCP extension (Blueprint Section 5):
    /// Listens to TV1 and TV2 gameplay events on <see cref="IGameEventBus"/> to unlock achievements
    /// with zero modifications to Combat, World, or Shop code.
    /// </summary>
    public sealed class AchievementTracker : IDisposable
    {
        private readonly IGameEventBus _eventBus;
        private readonly HashSet<AchievementId> _unlocked = new HashSet<AchievementId>();
        private int _kills;
        private int _goldSpent;
        private bool _disposed;

        public int UnlockedCount => _unlocked.Count;
        public bool IsUnlocked(AchievementId id) => _unlocked.Contains(id);

        public AchievementTracker(IGameEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Subscribe<RunEndedEvent>(HandleRunEnded);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Unsubscribe<RunEndedEvent>(HandleRunEnded);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null) return;
            _kills++;

            Unlock(AchievementId.FirstBlood, "First Blood", "Defeat your first dungeon enemy.");

            if (_kills >= 10)
            {
                Unlock(AchievementId.MonsterSlayer, "Monster Slayer", "Defeat 10 enemies in a single run.");
            }

            if (evt.EnemyType.IndexOf("Boss", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Unlock(AchievementId.BossBane, "Boss Bane", "Defeat a dungeon boss.");
            }
        }

        private void HandleShopPurchase(ShopPurchaseEvent evt)
        {
            if (evt == null) return;
            _goldSpent += evt.PricePaid;

            if (_goldSpent >= 100)
            {
                Unlock(AchievementId.BigSpender, "Big Spender", "Spend at least 100 gold at the dungeon shop.");
            }
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt == null) return;
            if (evt.FloorNumber >= 5)
            {
                Unlock(AchievementId.DeepDelver, "Deep Delver", "Reach Floor 5 or deeper.");
            }
        }

        private void HandleRunEnded(RunEndedEvent evt)
        {
            if (evt != null && evt.IsVictory)
            {
                Unlock(AchievementId.CrystalSavior, "Crystal Savior", "Reclaim the Crystal Heart and win the run.");
            }
        }

        private void Unlock(AchievementId id, string title, string description)
        {
            if (_unlocked.Add(id))
            {
                _eventBus.Publish(new AchievementUnlockedEvent(id, title, description));
            }
        }
    }
}
