using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Component interface of the Decorator Pattern.
    /// Implemented by the concrete <see cref="Weapon"/> and by every <see cref="WeaponDecorator"/>,
    /// so enchantments can be stacked at runtime without subclass explosion.
    /// </summary>
    public interface IWeapon
    {
        string Name { get; }
        int BaseDamage { get; }
        DamageType DamageType { get; }
        float CritChance { get; }
        bool IsBlunt { get; }

        /// <summary>
        /// Ordered list of enchantment names applied to this weapon (innermost first).
        /// </summary>
        IReadOnlyList<string> EnchantmentNames { get; }

        /// <summary>
        /// Creates fresh status effects to apply on the target after a successful hit.
        /// </summary>
        IReadOnlyList<StatusEffect> CreateOnHitEffects();
    }

    /// <summary>
    /// Shared weapon helpers (DRY): damage rolling works identically for plain and decorated weapons.
    /// </summary>
    public static class WeaponExtensions
    {
        /// <summary>
        /// Rolls a <see cref="DamageInfo"/> from the weapon's current (possibly decorated) stats.
        /// </summary>
        public static DamageInfo RollDamage(this IWeapon weapon, Random random)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }

            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            bool isCritical = random.NextDouble() < weapon.CritChance;
            return new DamageInfo(weapon.BaseDamage, weapon.DamageType, isCritical);
        }
    }
}
