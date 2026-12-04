using System;
using Game.Core.Contracts;

namespace Game.Core.Items
{
    public sealed class GoldChangedEvent
    {
        public int CurrentGold { get; }
        public int Delta { get; }

        public GoldChangedEvent(int currentGold, int delta)
        {
            CurrentGold = currentGold;
            Delta = delta;
        }
    }

    /// <summary>
    /// Encapsulates player gold with non-negative invariant protection.
    /// Publishes <see cref="GoldChangedEvent"/> via <see cref="IGameEventBus"/> when mutated.
    /// </summary>
    public sealed class Wallet
    {
        private readonly IGameEventBus _eventBus;

        public int Gold { get; private set; }

        public Wallet(int initialGold = 0, IGameEventBus eventBus = null)
        {
            if (initialGold < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialGold), "Initial gold cannot be negative.");
            }

            Gold = initialGold;
            _eventBus = eventBus;
        }

        public void AddGold(int amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Gold amount to add must be positive.");
            }

            Gold += amount;
            _eventBus?.Publish(new GoldChangedEvent(Gold, amount));
        }

        /// <summary>
        /// Attempts to spend <paramref name="amount"/> gold. Returns false if insufficient.
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Spend amount must be positive.");
            }

            if (Gold < amount)
            {
                return false;
            }

            Gold -= amount;
            _eventBus?.Publish(new GoldChangedEvent(Gold, -amount));
            return true;
        }
    }
}
