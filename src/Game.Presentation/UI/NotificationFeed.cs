using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Items;
using Game.Core.World;

namespace Game.Presentation.UI
{
    public enum NotificationPriority
    {
        Info = 0,
        Loot = 1,
        Warning = 2,
        Achievement = 3
    }

    /// <summary>
    /// Immutable UI toast notification payload with countdown lifetime.
    /// </summary>
    public sealed class ToastNotification
    {
        public Guid Id { get; }
        public string Title { get; }
        public string Message { get; }
        public NotificationPriority Priority { get; }
        public float RemainingSeconds { get; private set; }
        public bool IsExpired => RemainingSeconds <= 0.0f;

        public ToastNotification(
            string title,
            string message,
            NotificationPriority priority = NotificationPriority.Info,
            float durationSeconds = 3.0f)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                throw new ArgumentException("Notification title cannot be empty.", nameof(title));
            }

            if (durationSeconds <= 0.0f || float.IsNaN(durationSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(durationSeconds), "Notification duration must be positive.");
            }

            Id = Guid.NewGuid();
            Title = title;
            Message = message ?? string.Empty;
            Priority = priority;
            RemainingSeconds = durationSeconds;
        }

        internal void Advance(float deltaTime)
        {
            if (deltaTime > 0.0f)
            {
                RemainingSeconds = Math.Max(0.0f, RemainingSeconds - deltaTime);
            }
        }
    }

    /// <summary>
    /// Quality-of-Life FIFO toast notification queue that prevents overlapping UI popups.
    /// Subscribes to TV2 gameplay events on <see cref="IGameEventBus"/> and promotes queued toasts
    /// as active toasts expire.
    /// </summary>
    public sealed class NotificationFeed : IDisposable
    {
        public const int DefaultMaxVisible = 4;

        private readonly IGameEventBus _eventBus;
        private readonly int _maxVisible;
        private readonly List<ToastNotification> _active = new List<ToastNotification>();
        private readonly Queue<ToastNotification> _pending = new Queue<ToastNotification>();
        private bool _disposed;

        public IReadOnlyList<ToastNotification> ActiveNotifications => _active.AsReadOnly();
        public int PendingCount => _pending.Count;

        public NotificationFeed(IGameEventBus eventBus = null, int maxVisible = DefaultMaxVisible)
        {
            if (maxVisible < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxVisible), "MaxVisible must be at least 1.");
            }

            _eventBus = eventBus;
            _maxVisible = maxVisible;

            if (_eventBus != null)
            {
                _eventBus.Subscribe<LootSpawnedEvent>(HandleLootSpawned);
                _eventBus.Subscribe<AchievementUnlockedEvent>(HandleAchievement);
                _eventBus.Subscribe<ItemUpgradedEvent>(HandleItemUpgraded);
                _eventBus.Subscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
                _eventBus.Subscribe<FloorTransitionEvent>(HandleFloorTransition);
                _eventBus.Subscribe<ShopPurchaseEvent>(HandleShopPurchase);
            }
        }

        /// <summary>
        /// Enqueues a toast notification. Higher-priority notifications can preempt the lowest-priority
        /// visible notification if the active list is full.
        /// </summary>
        public void Enqueue(string title, string message, NotificationPriority priority = NotificationPriority.Info, float durationSeconds = 3.0f)
        {
            var toast = new ToastNotification(title, message, priority, durationSeconds);
            if (_active.Count < _maxVisible)
            {
                _active.Add(toast);
                return;
            }

            if (priority == NotificationPriority.Achievement)
            {
                int lowestIdx = FindLowestPriorityIndex();
                if (lowestIdx >= 0 && _active[lowestIdx].Priority < priority)
                {
                    _active.RemoveAt(lowestIdx);
                    _active.Add(toast);
                    return;
                }
            }

            _pending.Enqueue(toast);
        }

        /// <summary>
        /// Advances countdown timers on active toasts, removes expired ones, and promotes queued toasts.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0.0f) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].Advance(deltaTime);
                if (_active[i].IsExpired)
                {
                    _active.RemoveAt(i);
                }
            }

            while (_active.Count < _maxVisible && _pending.Count > 0)
            {
                _active.Add(_pending.Dequeue());
            }
        }

        public void Clear()
        {
            _active.Clear();
            _pending.Clear();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            if (_eventBus != null)
            {
                _eventBus.Unsubscribe<LootSpawnedEvent>(HandleLootSpawned);
                _eventBus.Unsubscribe<AchievementUnlockedEvent>(HandleAchievement);
                _eventBus.Unsubscribe<ItemUpgradedEvent>(HandleItemUpgraded);
                _eventBus.Unsubscribe<RoomStateChangedEvent>(HandleRoomStateChanged);
                _eventBus.Unsubscribe<FloorTransitionEvent>(HandleFloorTransition);
                _eventBus.Unsubscribe<ShopPurchaseEvent>(HandleShopPurchase);
            }
        }

        private int FindLowestPriorityIndex()
        {
            int best = -1;
            for (int i = 0; i < _active.Count; i++)
            {
                if (best == -1 || _active[i].Priority < _active[best].Priority)
                {
                    best = i;
                }
            }

            return best;
        }

        private void HandleLootSpawned(LootSpawnedEvent evt)
        {
            if (evt == null) return;
            string itemPart = evt.Item != null ? $"{evt.Item.Name} + " : string.Empty;
            Enqueue("Loot Dropped", $"{itemPart}{evt.Gold} Gold", NotificationPriority.Loot, 2.5f);
        }

        private void HandleAchievement(AchievementUnlockedEvent evt)
        {
            if (evt == null) return;
            Enqueue($"Achievement: {evt.Title}", evt.Description, NotificationPriority.Achievement, 4.5f);
        }

        private void HandleItemUpgraded(ItemUpgradedEvent evt)
        {
            if (evt == null) return;
            Enqueue("Forged!", $"{evt.ItemName} (Tier +{evt.NewTier})", NotificationPriority.Info, 3.0f);
        }

        private void HandleRoomStateChanged(RoomStateChangedEvent evt)
        {
            if (evt == null) return;
            if (evt.NewState == RoomState.Active)
            {
                Enqueue("Room Sealed!", "Defeat all enemies to unlock the gates.", NotificationPriority.Warning, 2.5f);
            }
            else if (evt.NewState == RoomState.Cleared)
            {
                Enqueue("Room Cleared!", "Gates unlocked. Proceed onward.", NotificationPriority.Info, 2.5f);
            }
        }

        private void HandleFloorTransition(FloorTransitionEvent evt)
        {
            if (evt == null) return;
            Enqueue($"Floor {evt.FloorNumber}", $"{evt.FloorName} ({evt.Biome})", NotificationPriority.Info, 3.5f);
        }

        private void HandleShopPurchase(ShopPurchaseEvent evt)
        {
            if (evt == null) return;
            Enqueue("Purchased", $"{evt.ItemName} (-{evt.PricePaid}g)", NotificationPriority.Info, 2.5f);
        }
    }
}
