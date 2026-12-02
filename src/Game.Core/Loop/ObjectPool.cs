using System;
using System.Collections.Generic;

namespace Game.Core.Loop
{
    /// <summary>
    /// Lifecycle hook contract for reusable pooled objects (projectiles, enemies, VFX descriptors).
    /// Eliminates runtime GC allocation spikes during 60Hz gameplay (W4.16, Checklist 2.3).
    /// </summary>
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>
    /// Generic O(1) object pool with pre-warming, bounded capacity, and double-return protection.
    /// Completely engine-agnostic (0 UnityEngine references) for deterministic headless testing.
    /// </summary>
    /// <typeparam name="T">Reference type managed by the pool.</typeparam>
    public sealed class ObjectPool<T> where T : class
    {
        public const int DefaultMaxCapacity = 256;

        private readonly Func<T> _factory;
        private readonly Action<T> _onRent;
        private readonly Action<T> _onReturn;
        private readonly Stack<T> _available;
        private readonly HashSet<T> _availableSet;
        private readonly HashSet<T> _activeSet;

        public int MaxCapacity { get; }
        public int AvailableCount => _available.Count;
        public int ActiveCount => _activeSet.Count;
        public int TotalCreatedCount { get; private set; }

        public ObjectPool(
            Func<T> factory,
            int initialCapacity = 0,
            int maxCapacity = DefaultMaxCapacity,
            Action<T> onRent = null,
            Action<T> onReturn = null)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));

            if (maxCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCapacity), "MaxCapacity must be greater than 0.");
            }

            if (initialCapacity < 0 || initialCapacity > maxCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity), "InitialCapacity must be between 0 and MaxCapacity.");
            }

            MaxCapacity = maxCapacity;
            _onRent = onRent;
            _onReturn = onReturn;
            _available = new Stack<T>(initialCapacity);
            _availableSet = new HashSet<T>();
            _activeSet = new HashSet<T>();

            Prewarm(initialCapacity);
        }

        /// <summary>
        /// Pre-allocates <paramref name="count"/> idle instances up to <see cref="MaxCapacity"/>.
        /// </summary>
        public void Prewarm(int count)
        {
            if (count < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(count), "Prewarm count must not be negative.");
            }

            for (int i = 0; i < count && _available.Count < MaxCapacity; i++)
            {
                T instance = CreateInstance();
                _available.Push(instance);
                _availableSet.Add(instance);
            }
        }

        /// <summary>
        /// Rents an instance from the pool in O(1), creating a new one only when no idle instance is available.
        /// </summary>
        public T Rent()
        {
            T instance;
            if (_available.Count > 0)
            {
                instance = _available.Pop();
                _availableSet.Remove(instance);
            }
            else
            {
                instance = CreateInstance();
            }

            _activeSet.Add(instance);
            _onRent?.Invoke(instance);
            return instance;
        }

        /// <summary>
        /// Returns an active instance to the pool in O(1).
        /// Guards against null and duplicate returns; drops excess instances when at <see cref="MaxCapacity"/>.
        /// </summary>
        /// <returns>True if stored back in the pool; false if ignored (duplicate) or discarded (at capacity).</returns>
        public bool Return(T item)
        {
            if (item == null)
            {
                throw new ArgumentNullException(nameof(item));
            }

            if (_availableSet.Contains(item))
            {
                return false;
            }

            _activeSet.Remove(item);
            _onReturn?.Invoke(item);

            if (_available.Count >= MaxCapacity)
            {
                return false;
            }

            _available.Push(item);
            _availableSet.Add(item);
            return true;
        }

        /// <summary>
        /// Clears all pooled idle instances (does not affect currently active references).
        /// </summary>
        public void ClearIdle()
        {
            _available.Clear();
            _availableSet.Clear();
        }

        private T CreateInstance()
        {
            T created = _factory();
            if (created == null)
            {
                throw new InvalidOperationException("ObjectPool factory returned null.");
            }

            TotalCreatedCount++;
            return created;
        }
    }

    /// <summary>
    /// Type-safe factory helpers for creating <see cref="ObjectPool{T}"/> bound to <see cref="IPoolable"/> hooks
    /// without runtime type-checking downcasts.
    /// </summary>
    public static class ObjectPoolFactory
    {
        public static ObjectPool<T> CreatePoolable<T>(
            Func<T> factory,
            int initialCapacity = 0,
            int maxCapacity = ObjectPool<T>.DefaultMaxCapacity)
            where T : class, IPoolable
        {
            return new ObjectPool<T>(
                factory,
                initialCapacity,
                maxCapacity,
                onRent: item => item.OnSpawn(),
                onReturn: item => item.OnDespawn());
        }
    }
}
