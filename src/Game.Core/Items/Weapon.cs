using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Concrete Component of the Decorator Pattern: a plain, un-enchanted weapon item.
    /// </summary>
    public sealed class Weapon : Item, IWeapon
    {
        private static readonly IReadOnlyList<string> NoEnchantments = Array.Empty<string>();
        private static readonly IReadOnlyList<StatusEffect> NoEffects = Array.Empty<StatusEffect>();

        public int BaseDamage { get; }
        public DamageType DamageType { get; }
        public float CritChance { get; }
        public bool IsBlunt { get; }
        public IReadOnlyList<string> EnchantmentNames => NoEnchantments;

        public Weapon(
            string name,
            int baseDamage,
            DamageType damageType = DamageType.Physical,
            float critChance = 0.05f,
            bool isBlunt = false,
            ItemRarity rarity = ItemRarity.Common)
            : base(name, rarity)
        {
            if (baseDamage < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(baseDamage), "Weapon base damage must be at least 1.");
            }

            if (critChance < 0.0f || critChance > 1.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(critChance), "Crit chance must be in range [0, 1].");
            }

            BaseDamage = baseDamage;
            DamageType = damageType;
            CritChance = critChance;
            IsBlunt = isBlunt;
        }

        public IReadOnlyList<StatusEffect> CreateOnHitEffects() => NoEffects;

        /// <summary>
        /// Equips this weapon; the previously equipped weapon returns to the inventory.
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

            Weapon previous = context.Equipment.EquipWeapon(this);
            if (previous != null)
            {
                context.Inventory.AddItem(previous);
            }

            return true;
        }

        public override ItemDescriptor Describe() =>
            new ItemDescriptor("Weapon", Name, Rarity, BaseDamage, (int)DamageType, CritChance, IsBlunt);
    }
}
