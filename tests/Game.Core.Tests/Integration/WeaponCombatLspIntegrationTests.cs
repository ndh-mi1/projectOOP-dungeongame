using System;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.ValueObjects;
using NUnit.Framework;

namespace Game.Core.Tests.Integration
{
    /// <summary>
    /// Cross-Module Liskov Substitution Principle (LSP) integration tests proving that TV2's
    /// <see cref="Weapon"/> and <see cref="WeaponDecorator"/> stack substitute transparently into
    /// TV1's <see cref="CombatResolver"/> and <see cref="StatusEffectManager"/> with zero downcasts.
    /// Directly evidences P4 Comprehension Gate (LSP) & Checklist 4.4 / 5.2.
    /// </summary>
    [TestFixture]
    public sealed class WeaponCombatLspIntegrationTests
    {
        [Test]
        public void DecoratedWeapon_StacksFireAndSharpness_AndAppliesBurnThroughCombatResolver()
        {
            // Arrange
            var resolver = new CombatResolver();
            var executor = new WeaponAttackExecutor(resolver, new Random(12345));
            var enemy = new Enemy(Guid.NewGuid(), "Goblin", "goblin", 2.0f, 2.0f, maxHealth: 100, baseSpeed: 3.0f, experienceReward: 20, new ChaseAI());
            var effects = new StatusEffectManager(enemy);

            IWeapon baseSword = new Weapon("Iron Sword", baseDamage: 10, DamageType.Physical, critChance: 0.0f, isBlunt: false);
            IWeapon enchantedSword = new SharpnessEnchantment(new FireEnchantment(baseSword)); // 10 + 5 + 3 = 18 Fire

            // Act
            int dealt = executor.Strike(enchantedSword, enemy, targetArmor: 3, targetEffects: effects);

            // Assert
            Assert.That(enchantedSword.BaseDamage, Is.EqualTo(18));
            Assert.That(enchantedSword.DamageType, Is.EqualTo(DamageType.Fire));
            Assert.That(dealt, Is.GreaterThanOrEqualTo(15)); // 18 - 3 = 15 (or higher if Sharpness crit triggers)
            Assert.That(effects.HasEffect(StatusEffectType.Burn), Is.True, "FireEnchantment must apply TV1 BurnEffect.");
        }

        [Test]
        public void FrostDecoratedWeapon_FollowedByBluntWeapon_TriggersTV1ShatterMultiplier()
        {
            // Arrange
            var resolver = new CombatResolver();
            var executor = new WeaponAttackExecutor(resolver, new Random(999));
            var golem = new Enemy(Guid.NewGuid(), "Stone Golem", "golem", 4.0f, 4.0f, maxHealth: 200, baseSpeed: 2.0f, experienceReward: 50, new ChaseAI());
            var effects = new StatusEffectManager(golem);

            IWeapon frostDagger = new FrostEnchantment(new Weapon("Dagger", baseDamage: 10, DamageType.Physical, critChance: 0.0f, isBlunt: false));
            IWeapon warHammer = new Weapon("War Hammer", baseDamage: 20, DamageType.Physical, critChance: 0.0f, isBlunt: true);

            // Act
            int frostDamage = executor.Strike(frostDagger, golem, targetArmor: 0, targetEffects: effects);
            bool isFrozenAfterFirstHit = effects.HasEffect(StatusEffectType.Freeze);
            int shatterDamage = executor.Strike(warHammer, golem, targetArmor: 0, targetEffects: effects);

            // Assert
            Assert.That(frostDamage, Is.EqualTo(10));
            Assert.That(isFrozenAfterFirstHit, Is.True, "FrostEnchantment must apply FreezeEffect.");
            Assert.That(shatterDamage, Is.EqualTo(50), "Blunt hit on Frozen target must trigger TV1 Shatter (20 * 2.5 = 50).");
            Assert.That(golem.CurrentHealth, Is.EqualTo(140));
        }

        [Test]
        public void DecoratedWeapon_RespectsTargetIFrames_AndDealsZeroDamage()
        {
            // Arrange
            var resolver = new CombatResolver();
            var executor = new WeaponAttackExecutor(resolver, new Random(7));
            var eventBus = new GameEventBus();
            var boss = new BossEnemy(Guid.NewGuid(), "Orc Chief", "orc_chieftain", 5.0f, 5.0f, maxHealth: 150, baseSpeed: 3.0f, experienceReward: 100, new ChaseAI(), eventBus: eventBus);
            boss.TriggerInvulnerability(0.3f);

            IWeapon fireSword = new FireEnchantment(new Weapon("Blade", baseDamage: 20, critChance: 0.0f));
            var effects = new StatusEffectManager(boss);

            // Act
            int dealt = executor.Strike(fireSword, boss, targetArmor: 0, targetEffects: effects);

            // Assert
            Assert.That(dealt, Is.EqualTo(0));
            Assert.That(boss.CurrentHealth, Is.EqualTo(150));
            Assert.That(effects.HasEffect(StatusEffectType.Burn), Is.False, "Blocked i-frame hit must not apply Burn.");
        }
    }
}
