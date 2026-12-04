using System;
using System.Collections.Generic;
using Game.Core.Exceptions;

namespace Game.Core.Items
{
    public enum LootCategory
    {
        None = 0,
        HealthPotion = 1,
        ManaPotion = 2,
        Weapon = 3,
        Armor = 4,
        EnchantScroll = 5
    }

    /// <summary>
    /// Single weighted entry in a loot table.
    /// </summary>
    public sealed class LootTableEntry
    {
        public LootCategory Category { get; }
        public int Weight { get; }

        public LootTableEntry(LootCategory category, int weight)
        {
            if (weight < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(weight), "Loot weight cannot be negative.");
            }

            Category = category;
            Weight = weight;
        }
    }

    /// <summary>
    /// Algorithm #6: Weighted Loot Roller with Pity Protection.
    /// Uses a cumulative weight array with O(log K) binary search.
    /// Guarantees a Health Potion drop after <see cref="PityThreshold"/> rooms without one.
    /// Throws <see cref="InvalidConfigDataException"/> if total weight is 0.
    /// </summary>
    public sealed class LootRoller
    {
        public const int PityThreshold = 5;

        private readonly List<LootTableEntry> _entries;
        private readonly int[] _cumulativeWeights;
        private readonly int _totalWeight;
        private readonly Random _random;

        public int RoomsWithoutHealthPotion { get; private set; }

        public LootRoller(IReadOnlyList<LootTableEntry> entries, Random random)
        {
            if (entries == null || entries.Count == 0)
            {
                throw new InvalidConfigDataException("Loot table cannot be null or empty.");
            }

            _random = random ?? throw new ArgumentNullException(nameof(random));
            _entries = new List<LootTableEntry>(entries);
            _cumulativeWeights = new int[_entries.Count];

            int runningSum = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i] == null)
                {
                    throw new InvalidConfigDataException($"Loot table entry at index {i} is null.");
                }

                runningSum += _entries[i].Weight;
                _cumulativeWeights[i] = runningSum;
            }

            if (runningSum <= 0)
            {
                throw new InvalidConfigDataException("Loot table total weight must be greater than 0.");
            }

            _totalWeight = runningSum;
        }

        /// <summary>
        /// Rolls a loot category using O(log K) binary search over cumulative weights.
        /// Forces a Health Potion when the pity counter reaches <see cref="PityThreshold"/>.
        /// </summary>
        public LootCategory RollCategory()
        {
            if (RoomsWithoutHealthPotion >= PityThreshold)
            {
                RoomsWithoutHealthPotion = 0;
                return LootCategory.HealthPotion;
            }

            int target = _random.Next(1, _totalWeight + 1);
            int index = BinarySearchCumulative(target);
            LootCategory picked = _entries[index].Category;

            if (picked == LootCategory.HealthPotion)
            {
                RoomsWithoutHealthPotion = 0;
            }
            else
            {
                RoomsWithoutHealthPotion++;
            }

            return picked;
        }

        /// <summary>
        /// Notifies the roller that a room was cleared without receiving a health potion.
        /// </summary>
        public void RecordRoomCleared(bool droppedHealthPotion)
        {
            if (droppedHealthPotion)
            {
                RoomsWithoutHealthPotion = 0;
            }
            else
            {
                RoomsWithoutHealthPotion++;
            }
        }

        private int BinarySearchCumulative(int target)
        {
            int left = 0;
            int right = _cumulativeWeights.Length - 1;

            while (left < right)
            {
                int mid = left + ((right - left) / 2);
                if (_cumulativeWeights[mid] < target)
                {
                    left = mid + 1;
                }
                else
                {
                    right = mid;
                }
            }

            return left;
        }
    }
}
