using System;

namespace Game.Core.Items
{
    /// <summary>
    /// Defensive equipment that reduces incoming damage via flat armor value (rule R-01).
    /// </summary>
    public sealed class Armor : Item
    {
        public const int MaxArmorValue = 50;

        public int ArmorValue { get; }

        public Armor(string name, int armorValue, ItemRarity rarity = ItemRarity.Common)
            : base(name, rarity)
        {
            if (armorValue < 0 || armorValue > MaxArmorValue)
            {
                throw new ArgumentOutOfRangeException(nameof(armorValue), $"Armor value must be in range [0, {MaxArmorValue}].");
            }

            ArmorValue = armorValue;
        }

        /// <summary>
        /// Equips this armor; the previously equipped armor returns to the inventory.
        /// </summary>
        public override bool Use(ItemUseContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!context.Inventory.RemoveItem(this))
            {
                return false;
            }

            Armor previous = context.Equipment.EquipArmor(this);
            if (previous != null)
            {
                context.Inventory.AddItem(previous);
            }

            return true;
        }

        public override ItemDescriptor Describe() =>
            new ItemDescriptor("Armor", Name, Rarity, ArmorValue);
    }
}
