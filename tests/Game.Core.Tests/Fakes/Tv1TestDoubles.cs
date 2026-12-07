using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.ValueObjects;

namespace Game.Core.Tests.Fakes
{
    /// <summary>
    /// Spy/Mock implementation of TV1's <see cref="IGameEventBus"/> (Checklist 5.1).
    /// Allows TV2 tests to verify published events and exact Subscribe/Unsubscribe balance
    /// without depending on TV1's concrete <c>GameEventBus</c>.
    /// </summary>
    public sealed class SpyGameEventBus : IGameEventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();
        private readonly List<object> _publishedEvents = new List<object>();

        public int SubscribeCount { get; private set; }
        public int UnsubscribeCount { get; private set; }
        public IReadOnlyList<object> PublishedEvents => _publishedEvents.AsReadOnly();

        public void Publish<T>(T @event)
        {
            _publishedEvents.Add(@event);
            if (_handlers.TryGetValue(typeof(T), out List<Delegate> list))
            {
                foreach (Delegate del in list.ToArray())
                {
                    ((Action<T>)del)(@event);
                }
            }
        }

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            SubscribeCount++;
            if (!_handlers.TryGetValue(typeof(T), out List<Delegate> list))
            {
                list = new List<Delegate>();
                _handlers[typeof(T)] = list;
            }

            list.Add(handler);
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;
            if (_handlers.TryGetValue(typeof(T), out List<Delegate> list) && list.Remove(handler))
            {
                UnsubscribeCount++;
            }
        }
    }

    /// <summary>
    /// Stub implementation of TV1's <see cref="IDamageable"/> (Checklist 5.1).
    /// Isolates TV2 damage/healing tests from TV1's concrete <c>Actor</c> hierarchy.
    /// </summary>
    public sealed class StubDamageableTarget : IDamageable
    {
        private readonly List<DamageInfo> _receivedDamages = new List<DamageInfo>();

        public int CurrentHealth { get; private set; }
        public int MaxHealth { get; }
        public bool IsDead => CurrentHealth <= 0;
        public int HealCallCount { get; private set; }
        public IReadOnlyList<DamageInfo> ReceivedDamages => _receivedDamages.AsReadOnly();

        public StubDamageableTarget(int maxHealth = 100)
        {
            MaxHealth = Math.Max(1, maxHealth);
            CurrentHealth = MaxHealth;
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (IsDead) return;
            _receivedDamages.Add(damageInfo);
            CurrentHealth = Math.Max(0, CurrentHealth - damageInfo.Amount);
        }

        public void Heal(int amount)
        {
            if (IsDead || amount <= 0) return;
            HealCallCount++;
            CurrentHealth = Math.Min(MaxHealth, CurrentHealth + amount);
        }
    }

    /// <summary>
    /// Deterministic stub for TV1's <see cref="IEnemyAI"/> (Checklist 5.1).
    /// Enables TV2 tests to exercise enemy save/load without invoking TV1's A* pathfinding.
    /// </summary>
    public sealed class StubEnemyAI : IEnemyAI
    {
        public string BehaviorName { get; }
        public GridPos FixedNextCell { get; }
        public int DecisionCount { get; private set; }

        public StubEnemyAI(string behaviorName = "StubPatrol", GridPos? fixedNextCell = null)
        {
            BehaviorName = behaviorName;
            FixedNextCell = fixedNextCell ?? GridPos.Zero;
        }

        public GridPos DecideNextCell(Actor enemy, Actor target, ITileQuery tileQuery)
        {
            DecisionCount++;
            return FixedNextCell;
        }
    }
}
