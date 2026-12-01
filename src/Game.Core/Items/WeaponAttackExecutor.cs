using System;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.ValueObjects;

namespace Game.Core.Items
{
    /// <summary>
    /// Bridge between TV2's weapon/decorator module and TV1's <see cref="CombatResolver"/>.
    /// Rolls damage from any <see cref="IWeapon"/> (plain or enchanted), delegates the
    /// damage formula to the resolver, then applies on-hit status effects.
    /// </summary>
    public sealed class WeaponAttackExecutor
    {
        private readonly CombatResolver _combatResolver;
        private readonly Random _random;

        public WeaponAttackExecutor(CombatResolver combatResolver, Random random)
        {
            _combatResolver = combatResolver ?? throw new ArgumentNullException(nameof(combatResolver));
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Performs one weapon strike on the target.
        /// </summary>
        /// <returns>Actual damage dealt (0 if blocked by i-frames, death, etc.).</returns>
        public int Strike(IWeapon weapon, Actor target, int targetArmor = 0, StatusEffectManager targetEffects = null)
        {
            if (weapon == null)
            {
                throw new ArgumentNullException(nameof(weapon));
            }

            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            DamageInfo damage = weapon.RollDamage(_random);
            int dealt = _combatResolver.ExecuteAttack(target, damage, targetArmor, weapon.IsBlunt, targetEffects);

            if (dealt > 0 && targetEffects != null && !target.IsDead)
            {
                foreach (StatusEffect effect in weapon.CreateOnHitEffects())
                {
                    targetEffects.ApplyEffect(effect);
                }
            }

            return dealt;
        }
    }
}
