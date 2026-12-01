using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Abstract Decorator of the Decorator Pattern.
    /// Wraps any <see cref="IWeapon"/> (plain or already enchanted) and forwards every member by default;
    /// concrete enchantments override only what they change.
    /// </summary>
    public abstract class WeaponDecorator : IWeapon
    {
        protected IWeapon Inner { get; }

        /// <summary>
        /// Display/save identifier of this enchantment (e.g. "Fire").
        /// </summary>
        public abstract string EnchantmentName { get; }

        protected WeaponDecorator(IWeapon inner)
        {
            Inner = inner ?? throw new ArgumentNullException(nameof(inner));
        }

        public virtual string Name => $"{EnchantmentName} {Inner.Name}";
        public virtual int BaseDamage => Inner.BaseDamage;
        public virtual DamageType DamageType => Inner.DamageType;
        public virtual float CritChance => Inner.CritChance;
        public virtual bool IsBlunt => Inner.IsBlunt;

        public IReadOnlyList<string> EnchantmentNames
        {
            get
            {
                var names = new List<string>(Inner.EnchantmentNames) { EnchantmentName };
                return names.AsReadOnly();
            }
        }

        public IReadOnlyList<StatusEffect> CreateOnHitEffects()
        {
            var effects = new List<StatusEffect>(Inner.CreateOnHitEffects());
            StatusEffect own = CreateOwnOnHitEffect();
            if (own != null)
            {
                effects.Add(own);
            }

            return effects.AsReadOnly();
        }

        /// <summary>
        /// Hook for enchantments that inflict a status effect on hit. Returns null when none.
        /// </summary>
        protected abstract StatusEffect CreateOwnOnHitEffect();
    }
}
