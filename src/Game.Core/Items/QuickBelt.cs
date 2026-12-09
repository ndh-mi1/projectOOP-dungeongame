using System;
using System.Collections.Generic;

namespace Game.Core.Items
{
    /// <summary>
    /// Quality-of-Life 4-slot hotbar (keys 1..4) for instant consumable/item usage in combat
    /// without opening the full inventory screen.
    /// Automatically refills a consumed slot from matching items still in <see cref="Inventory"/>.
    /// </summary>
    public sealed class QuickBelt
    {
        public const int SlotCount = 4;

        private readonly Item[] _slots = new Item[SlotCount];

        public int Capacity => SlotCount;

        public Item GetSlot(int slotIndex)
        {
            ValidateSlotIndex(slotIndex);
            return _slots[slotIndex];
        }

        public bool Assign(int slotIndex, Item item, Inventory inventory)
        {
            ValidateSlotIndex(slotIndex);
            if (item == null || inventory == null || !inventory.Contains(item))
            {
                return false;
            }

            // Prevent assigning the exact same item instance to two different hotbar slots
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] == item)
                {
                    _slots[i] = null;
                }
            }

            _slots[slotIndex] = item;
            return true;
        }

        public void ClearSlot(int slotIndex)
        {
            ValidateSlotIndex(slotIndex);
            _slots[slotIndex] = null;
        }

        /// <summary>
        /// Uses the item in <paramref name="slotIndex"/>. If consumed, attempts to auto-refill
        /// the slot with another item of the same kind from <see cref="ItemUseContext.Inventory"/>.
        /// </summary>
        public bool UseSlot(int slotIndex, ItemUseContext context)
        {
            ValidateSlotIndex(slotIndex);
            if (context == null) throw new ArgumentNullException(nameof(context));

            Item item = _slots[slotIndex];
            if (item == null)
            {
                return false;
            }

            if (!context.Inventory.Contains(item))
            {
                _slots[slotIndex] = null;
                return false;
            }

            string previousKind = item.Describe().Kind;
            bool used = context.Inventory.UseItem(item, context);
            if (!used)
            {
                return false;
            }

            if (!context.Inventory.Contains(item))
            {
                _slots[slotIndex] = FindReplacementByKind(context.Inventory, previousKind);
            }

            return true;
        }

        public IReadOnlyList<Item> GetAllSlots() => Array.AsReadOnly(_slots);

        public void ClearAll()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                _slots[i] = null;
            }
        }

        private Item FindReplacementByKind(Inventory inventory, string kind)
        {
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                Item candidate = inventory.Items[i];
                if (string.Equals(candidate.Describe().Kind, kind, StringComparison.OrdinalIgnoreCase) &&
                    !IsAssignedAnywhere(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private bool IsAssignedAnywhere(Item item)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (_slots[i] == item) return true;
            }

            return false;
        }

        private static void ValidateSlotIndex(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount)
            {
                throw new ArgumentOutOfRangeException(nameof(slotIndex), $"QuickBelt slot index must be in [0, {SlotCount - 1}].");
            }
        }
    }
}
