using System;

namespace Game.Core.Items
{
    /// <summary>
    /// Rarity tier of an item, used by loot tables and UI color coding.
    /// </summary>
    public enum ItemRarity
    {
        Common = 0,
        Uncommon = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4
    }

    /// <summary>
    /// Abstract base class for every item in the game.
    /// Each concrete item defines its own polymorphic <see cref="Use"/> behavior,
    /// so callers never need type checks (is/as) to decide what an item does.
    /// </summary>
    public abstract class Item
    {
        public Guid Id { get; }
        public string Name { get; }
        public ItemRarity Rarity { get; }

        protected Item(string name, ItemRarity rarity = ItemRarity.Common)
            : this(Guid.NewGuid(), name, rarity)
        {
        }

        protected Item(Guid id, string name, ItemRarity rarity)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Item name cannot be empty.", nameof(name));
            }

            Id = id == Guid.Empty ? Guid.NewGuid() : id;
            Name = name;
            Rarity = rarity;
        }

        /// <summary>
        /// Applies this item's effect within the given context (equip, drink, read...).
        /// </summary>
        /// <returns>True if the item was used successfully.</returns>
        public abstract bool Use(ItemUseContext context);

        /// <summary>
        /// Produces a polymorphic serialization descriptor for save/load without type casting.
        /// </summary>
        public virtual ItemDescriptor Describe() => new ItemDescriptor("Unknown", Name, Rarity);

        public override string ToString() => $"{Name} [{Rarity}]";
    }

    /// <summary>
    /// Immutable value object describing an <see cref="Item"/> for persistence.
    /// </summary>
    public sealed class ItemDescriptor
    {
        public string Kind { get; }
        public string Name { get; }
        public ItemRarity Rarity { get; }
        public int PrimaryValue { get; }
        public int DamageTypeCode { get; }
        public float CritChance { get; }
        public bool IsBlunt { get; }

        public ItemDescriptor(
            string kind,
            string name,
            ItemRarity rarity,
            int primaryValue = 0,
            int damageTypeCode = 0,
            float critChance = 0.0f,
            bool isBlunt = false)
        {
            Kind = kind;
            Name = name;
            Rarity = rarity;
            PrimaryValue = primaryValue;
            DamageTypeCode = damageTypeCode;
            CritChance = critChance;
            IsBlunt = isBlunt;
        }
    }
}
