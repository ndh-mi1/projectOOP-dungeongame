using System;
using Game.Core.Combat;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Concrete Decorator: converts damage to Fire, adds flat bonus damage and ignites the target (Burn).
    /// </summary>
    public sealed class FireEnchantment : WeaponDecorator
    {
        public const int BonusDamage = 5;

        public FireEnchantment(IWeapon inner) : base(inner)
        {
        }

        public override string EnchantmentName => "Fire";
        public override int BaseDamage => Inner.BaseDamage + BonusDamage;
        public override DamageType DamageType => DamageType.Fire;

        protected override StatusEffect CreateOwnOnHitEffect() => new BurnEffect();
    }

    /// <summary>
    /// Concrete Decorator: converts damage to Ice and freezes the target,
    /// enabling TV1's Shatter reaction when followed by a blunt weapon hit.
    /// </summary>
    public sealed class FrostEnchantment : WeaponDecorator
    {
        public const float FreezeDuration = 1.5f;

        public FrostEnchantment(IWeapon inner) : base(inner)
        {
        }

        public override string EnchantmentName => "Frost";
        public override DamageType DamageType => DamageType.Ice;

        protected override StatusEffect CreateOwnOnHitEffect() => new FreezeEffect(FreezeDuration);
    }

    /// <summary>
    /// Concrete Decorator: keeps the damage type but poisons the target on hit.
    /// </summary>
    public sealed class PoisonEnchantment : WeaponDecorator
    {
        public PoisonEnchantment(IWeapon inner) : base(inner)
        {
        }

        public override string EnchantmentName => "Venomous";

        protected override StatusEffect CreateOwnOnHitEffect() => new PoisonEffect();
    }

    /// <summary>
    /// Concrete Decorator: pure stat boost (+damage, +crit chance capped at 100%), no status effect.
    /// </summary>
    public sealed class SharpnessEnchantment : WeaponDecorator
    {
        public const int BonusDamage = 3;
        public const float BonusCritChance = 0.15f;

        public SharpnessEnchantment(IWeapon inner) : base(inner)
        {
        }

        public override string EnchantmentName => "Sharp";
        public override int BaseDamage => Inner.BaseDamage + BonusDamage;
        public override float CritChance => Math.Min(1.0f, Inner.CritChance + BonusCritChance);

        protected override StatusEffect CreateOwnOnHitEffect() => null;
    }
}
