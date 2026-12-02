using System;

namespace Game.Core.Items
{
    /// <summary>
    /// Template Method base for single-use items: validates, applies the effect,
    /// then removes itself from the inventory only when the effect succeeded.
    /// </summary>
    public abstract class Consumable : Item
    {
        protected Consumable(string name, ItemRarity rarity)
            : base(name, rarity)
        {
        }

        public sealed override bool Use(ItemUseContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.User.IsDead || !context.Inventory.Contains(this))
            {
                return false;
            }

            if (!ApplyEffect(context))
            {
                return false;
            }

            context.Inventory.RemoveItem(this);
            return true;
        }

        /// <summary>
        /// Applies the concrete consumable effect. Returns false to keep the item (e.g. nothing to do).
        /// </summary>
        protected abstract bool ApplyEffect(ItemUseContext context);
    }

    /// <summary>
    /// Restores a fixed amount of health. Refuses to be wasted at full health.
    /// </summary>
    public sealed class HealthPotion : Consumable
    {
        public int HealAmount { get; }

        public HealthPotion(int healAmount = 30, ItemRarity rarity = ItemRarity.Common)
            : base("Health Potion", rarity)
        {
            if (healAmount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(healAmount), "Heal amount must be at least 1.");
            }

            HealAmount = healAmount;
        }

        protected override bool ApplyEffect(ItemUseContext context)
        {
            if (context.User.CurrentHealth >= context.User.MaxHealth)
            {
                return false;
            }

            context.User.Heal(HealAmount);
            return true;
        }

        public override ItemDescriptor Describe() =>
            new ItemDescriptor("HealthPotion", Name, Rarity, HealAmount);
    }

    /// <summary>
    /// Restores a fixed amount of mana. Refuses to be wasted at full mana.
    /// </summary>
    public sealed class ManaPotion : Consumable
    {
        public int ManaAmount { get; }

        public ManaPotion(int manaAmount = 25, ItemRarity rarity = ItemRarity.Common)
            : base("Mana Potion", rarity)
        {
            if (manaAmount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(manaAmount), "Mana amount must be at least 1.");
            }

            ManaAmount = manaAmount;
        }

        protected override bool ApplyEffect(ItemUseContext context)
        {
            if (context.User.CurrentMana >= context.User.MaxMana)
            {
                return false;
            }

            context.User.RestoreMana(ManaAmount);
            return true;
        }

        public override ItemDescriptor Describe() =>
            new ItemDescriptor("ManaPotion", Name, Rarity, ManaAmount);
    }

    /// <summary>
    /// Scroll that wraps the currently equipped weapon with an enchantment decorator.
    /// The decorator is created through an injected factory so new enchantments need 0 changes here.
    /// </summary>
    public sealed class EnchantScroll : Consumable
    {
        private readonly Func<IWeapon, WeaponDecorator> _enchantmentFactory;

        public EnchantScroll(string name, Func<IWeapon, WeaponDecorator> enchantmentFactory, ItemRarity rarity = ItemRarity.Uncommon)
            : base(name, rarity)
        {
            _enchantmentFactory = enchantmentFactory ?? throw new ArgumentNullException(nameof(enchantmentFactory));
        }

        protected override bool ApplyEffect(ItemUseContext context)
        {
            return context.Equipment.Enchant(_enchantmentFactory);
        }
    }
}
