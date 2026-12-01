using System;

namespace Game.Core.Items
{
    /// <summary>
    /// Holds the player's equipped weapon and armor.
    /// Keeps the base <see cref="Weapon"/> item separate from the decorated <see cref="IWeapon"/> chain,
    /// and caps the number of stacked enchantments to prevent balance-breaking combos.
    /// </summary>
    public sealed class EquipmentSlots
    {
        public const int MaxEnchantments = 3;

        private int _enchantmentCount;

        /// <summary>The underlying weapon item (what returns to the bag on swap).</summary>
        public Weapon WeaponItem { get; private set; }

        /// <summary>The effective weapon used in combat, including all enchantment decorators.</summary>
        public IWeapon ActiveWeapon { get; private set; }

        public Armor Armor { get; private set; }

        public int TotalArmor => Armor?.ArmorValue ?? 0;
        public int EnchantmentCount => _enchantmentCount;
        public bool HasWeapon => WeaponItem != null;

        /// <summary>
        /// Equips a weapon and returns the previously equipped one (or null).
        /// Enchantments are bound to the slot and are discarded on swap.
        /// </summary>
        public Weapon EquipWeapon(Weapon weapon)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }

            Weapon previous = WeaponItem;
            WeaponItem = weapon;
            ActiveWeapon = weapon;
            _enchantmentCount = 0;
            return previous;
        }

        /// <summary>
        /// Equips armor and returns the previously equipped one (or null).
        /// </summary>
        public Armor EquipArmor(Armor armor)
        {
            Armor previous = Armor;
            Armor = armor ?? throw new ArgumentNullException(nameof(armor));
            return previous;
        }

        /// <summary>
        /// Wraps the active weapon with a new enchantment decorator.
        /// Guards: requires an equipped weapon and fewer than <see cref="MaxEnchantments"/> enchantments.
        /// </summary>
        public bool Enchant(Func<IWeapon, WeaponDecorator> enchantmentFactory)
        {
            if (enchantmentFactory == null)
            {
                throw new ArgumentNullException(nameof(enchantmentFactory));
            }

            if (!HasWeapon || _enchantmentCount >= MaxEnchantments)
            {
                return false;
            }

            WeaponDecorator decorated = enchantmentFactory(ActiveWeapon)
                ?? throw new InvalidOperationException("Enchantment factory returned null.");

            ActiveWeapon = decorated;
            _enchantmentCount++;
            return true;
        }
    }
}
