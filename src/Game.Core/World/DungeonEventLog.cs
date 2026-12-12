using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;

namespace Game.Core.World
{
    public enum LogCategory
    {
        Combat = 0,
        World = 1,
        Loot = 2,
        Economy = 3,
        Achievement = 4
    }

    /// <summary>
    /// Immutable chronicle entry recording a single notable event during a dungeon run.
    /// </summary>
    public sealed class RunEventEntry
    {
        public int SequenceNumber { get; }
        public LogCategory Category { get; }
        public string Message { get; }

        public RunEventEntry(int sequenceNumber, LogCategory category, string message)
        {
            SequenceNumber = sequenceNumber;
            Category = category;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// Bounded ring-buffer event chronicle subscribing to TV1 and TV2 events on <see cref="IGameEventBus"/>.
    /// Feeds in-game combat/adventure logs and post-run summaries without unbounded memory growth.
    /// </summary>
    public sealed class DungeonEventLog : IDisposable
    {
        public const int DefaultMaxEntries = 100;

        private readonly IGameEventBus _eventBus;
        private readonly int _maxEntries;
        private readonly LinkedList<RunEventEntry> _entries = new LinkedList<RunEventEntry>();
        private int _nextSequence = 1;
        private bool _disposed;

        public int Count => _entries.Count;
        public int MaxEntries => _maxEntries;

        public DungeonEventLog(IGameEventBus eventBus, int maxEntries = DefaultMaxEntries)
        {
            if (maxEntries < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxEntries), "MaxEntries must be at least 1.");
            }

            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _maxEntries = maxEntries;

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReaction);
            _eventBus.Subscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
            _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Subscribe<ChestOpenedEvent>(HandleChestOpened);
            _eventBus.Subscribe<ShrineUsedEvent>(HandleShrineUsed);
            _eventBus.Subscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Subscribe<ItemCraftedEvent>(HandleItemCrafted);
            _eventBus.Subscribe<BountyClaimedEvent>(HandleBountyClaimed);
            _eventBus.Subscribe<AchievementUnlockedEvent>(HandleAchievement);
        }

        public void Append(LogCategory category, string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;

            var entry = new RunEventEntry(_nextSequence++, category, message);
            _entries.AddLast(entry);
            while (_entries.Count > _maxEntries)
            {
                _entries.RemoveFirst();
            }
        }

        public IReadOnlyList<RunEventEntry> GetEntries(LogCategory? filterCategory = null)
        {
            var result = new List<RunEventEntry>(_entries.Count);
            foreach (RunEventEntry entry in _entries)
            {
                if (!filterCategory.HasValue || entry.Category == filterCategory.Value)
                {
                    result.Add(entry);
                }
            }

            return result.AsReadOnly();
        }

        public IReadOnlyList<RunEventEntry> GetRecent(int maxCount)
        {
            if (maxCount < 1) return Array.Empty<RunEventEntry>();

            var all = GetEntries();
            int start = Math.Max(0, all.Count - maxCount);
            var slice = new List<RunEventEntry>(all.Count - start);
            for (int i = start; i < all.Count; i++)
            {
                slice.Add(all[i]);
            }

            return slice.AsReadOnly();
        }

        public void Clear()
        {
            _entries.Clear();
            _nextSequence = 1;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
            _eventBus.Unsubscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
            _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
            _eventBus.Unsubscribe<ChestOpenedEvent>(HandleChestOpened);
            _eventBus.Unsubscribe<ShrineUsedEvent>(HandleShrineUsed);
            _eventBus.Unsubscribe<ShopPurchaseEvent>(HandleShopPurchase);
            _eventBus.Unsubscribe<ItemCraftedEvent>(HandleItemCrafted);
            _eventBus.Unsubscribe<BountyClaimedEvent>(HandleBountyClaimed);
            _eventBus.Unsubscribe<AchievementUnlockedEvent>(HandleAchievement);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt != null) Append(LogCategory.Combat, $"Defeated {evt.EnemyType} (+{evt.ExperienceReward} XP)");
        }

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt != null) Append(LogCategory.Combat, $"Elemental Reaction: {evt.Type} ({evt.DamageDealt} dmg)");
        }

        private void HandleRoomStateChanged(RoomStateChangedEvent evt)
        {
            if (evt != null) Append(LogCategory.World, $"Room #{evt.RoomId} ({evt.RoomType}) -> {evt.NewState}");
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt != null) Append(LogCategory.World, $"Entered Floor {evt.FloorNumber}: {evt.FloorName} ({evt.Biome})");
        }

        private void HandleChestOpened(ChestOpenedEvent evt)
        {
            if (evt != null) Append(LogCategory.Loot, $"Opened chest: {evt.LootItem?.Name ?? "Empty"} + {evt.GoldAwarded}g");
        }

        private void HandleShrineUsed(ShrineUsedEvent evt)
        {
            if (evt != null) Append(LogCategory.World, $"Shrine ({evt.Type}): {evt.OutcomeSummary}");
        }

        private void HandleShopPurchase(ShopPurchaseEvent evt)
        {
            if (evt != null) Append(LogCategory.Economy, $"Bought {evt.ItemName} for {evt.PricePaid}g");
        }

        private void HandleItemCrafted(ItemCraftedEvent evt)
        {
            if (evt != null) Append(LogCategory.Economy, $"Crafted {evt.OutputItemName} (-{evt.GoldSpent}g)");
        }

        private void HandleBountyClaimed(BountyClaimedEvent evt)
        {
            if (evt != null) Append(LogCategory.Economy, $"Claimed bounty '{evt.BountyId}' (+{evt.GoldReward}g)");
        }

        private void HandleAchievement(AchievementUnlockedEvent evt)
        {
            if (evt != null) Append(LogCategory.Achievement, $"Unlocked [{evt.Title}]: {evt.Description}");
        }
    }
}
