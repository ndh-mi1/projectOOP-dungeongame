using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.ValueObjects;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public class WeaponDecoratorTests
    {
        private static Weapon CreateSword() => new Weapon("Sword", baseDamage: 10, critChance: 0.0f);

        [Test]
        public void RollDamage_PlainWeaponWithZeroCrit_ReturnsBaseDamageNonCritical()
        {
            // Arrange
            Weapon sword = CreateSword();

            // Act
            DamageInfo damage = sword.RollDamage(new Random(1));

            // Assert
            Assert.AreEqual(10, damage.Amount);
            Assert.AreEqual(DamageType.Physical, damage.Type);
            Assert.IsFalse(damage.IsCritical);
        }

        [Test]
        public void FireEnchantment_AddsBonusDamage_ConvertsTypeAndAddsBurnOnHit()
        {
            // Arrange
            IWeapon fireSword = new FireEnchantment(CreateSword());

            // Act
            IReadOnlyList<StatusEffect> effects = fireSword.CreateOnHitEffects();

            // Assert
            Assert.AreEqual(15, fireSword.BaseDamage);
            Assert.AreEqual(DamageType.Fire, fireSword.DamageType);
            Assert.AreEqual("Fire Sword", fireSword.Name);
            Assert.AreEqual(1, effects.Count);
            Assert.AreEqual(StatusEffectType.Burn, effects[0].EffectType);
        }

        [Test]
        public void StackedDecorators_SharpOverPoisonOverFire_AccumulateStatsAndEffectsInOrder()
        {
            // Arrange
            IWeapon weapon = new SharpnessEnchantment(new PoisonEnchantment(new FireEnchantment(CreateSword())));

            // Act
            IReadOnlyList<StatusEffect> effects = weapon.CreateOnHitEffects();

            // Assert: 10 + 5 (Fire) + 3 (Sharp) = 18, type stays Fire, crit 0 + 0.15
            Assert.AreEqual(18, weapon.BaseDamage);
            Assert.AreEqual(DamageType.Fire, weapon.DamageType);
            Assert.AreEqual(0.15f, weapon.CritChance, 0.0001f);
            CollectionAssert.AreEqual(new[] { "Fire", "Venomous", "Sharp" }, weapon.EnchantmentNames);
            Assert.AreEqual(2, effects.Count);
            Assert.AreEqual(StatusEffectType.Burn, effects[0].EffectType);
            Assert.AreEqual(StatusEffectType.Poison, effects[1].EffectType);
        }

        [Test]
        public void SharpnessEnchantment_CritChanceIsCappedAtOne()
        {
            // Arrange
            var nearPerfect = new Weapon("Rapier", 5, critChance: 0.95f);

            // Act
            IWeapon sharp = new SharpnessEnchantment(nearPerfect);

            // Assert
            Assert.AreEqual(1.0f, sharp.CritChance, 0.0001f);
            Assert.IsTrue(sharp.RollDamage(new Random(7)).IsCritical);
        }

        [Test]
        public void WeaponDecorator_NullInner_ThrowsArgumentNullException()
        {
            // Arrange, Act & Assert
            Assert.Throws<ArgumentNullException>(() => new FrostEnchantment(null));
        }
    }

    [TestFixture]
    public class InventoryAndEquipmentTests
    {
        private RoguePlayer _player;
        private EquipmentSlots _equipment;
        private Inventory _inventory;
        private ItemUseContext _context;

        [SetUp]
        public void SetUp()
        {
            _player = new RoguePlayer("Hero", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            _equipment = new EquipmentSlots();
            _inventory = new Inventory(capacity: 3);
            _context = new ItemUseContext(_player, _equipment, _inventory);
        }

        [Test]
        public void AddItem_WhenFullOrDuplicate_ReturnsFalseAndKeepsCount()
        {
            // Arrange
            var potion = new HealthPotion();
            _inventory.AddItem(potion);
            _inventory.AddItem(new ManaPotion());
            _inventory.AddItem(new HealthPotion());

            // Act
            bool addedWhenFull = _inventory.AddItem(new HealthPotion());
            _inventory.RemoveItem(potion);
            bool addedDuplicate = _inventory.AddItem(_inventory.Items[0]);

            // Assert
            Assert.IsFalse(addedWhenFull);
            Assert.IsFalse(addedDuplicate);
            Assert.AreEqual(2, _inventory.Count);
        }

        [Test]
        public void HealthPotion_UseWhenWounded_HealsAndIsConsumed()
        {
            // Arrange
            var potion = new HealthPotion(healAmount: 30);
            _inventory.AddItem(potion);
            _player.TakeDamage(new DamageInfo(50));

            // Act
            bool used = _inventory.UseItem(potion, _context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreEqual(80, _player.CurrentHealth);
            Assert.IsFalse(_inventory.Contains(potion));
        }

        [Test]
        public void HealthPotion_UseAtFullHealth_IsNotWasted()
        {
            // Arrange
            var potion = new HealthPotion();
            _inventory.AddItem(potion);

            // Act
            bool used = _inventory.UseItem(potion, _context);

            // Assert
            Assert.IsFalse(used);
            Assert.IsTrue(_inventory.Contains(potion));
        }

        [Test]
        public void ManaPotion_UseAfterSpendingMana_RestoresMana()
        {
            // Arrange
            var potion = new ManaPotion(manaAmount: 25);
            _inventory.AddItem(potion);
            _player.ConsumeMana(40);

            // Act
            bool used = _inventory.UseItem(potion, _context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreEqual(35, _player.CurrentMana);
        }

        [Test]
        public void Weapon_Use_EquipsAndSwapsPreviousWeaponBackIntoInventory()
        {
            // Arrange
            var dagger = new Weapon("Dagger", 6);
            var axe = new Weapon("Axe", 12);
            _inventory.AddItem(dagger);
            _inventory.AddItem(axe);
            _inventory.UseItem(dagger, _context);

            // Act
            bool used = _inventory.UseItem(axe, _context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreSame(axe, _equipment.WeaponItem);
            Assert.IsTrue(_inventory.Contains(dagger));
            Assert.IsFalse(_inventory.Contains(axe));
        }

        [Test]
        public void Armor_Use_EquipsAndProvidesTotalArmor()
        {
            // Arrange
            var plate = new Armor("Plate", 8);
            _inventory.AddItem(plate);

            // Act
            bool used = _inventory.UseItem(plate, _context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreEqual(8, _equipment.TotalArmor);
            Assert.AreEqual(0, _inventory.Count);
        }

        [Test]
        public void EnchantScroll_WithoutWeapon_IsRejectedAndKept()
        {
            // Arrange
            var scroll = new EnchantScroll("Scroll of Fire", w => new FireEnchantment(w));
            _inventory.AddItem(scroll);

            // Act
            bool used = _inventory.UseItem(scroll, _context);

            // Assert
            Assert.IsFalse(used);
            Assert.IsTrue(_inventory.Contains(scroll));
        }

        [Test]
        public void EnchantScroll_WithWeapon_DecoratesActiveWeaponButKeepsBaseItem()
        {
            // Arrange
            var sword = new Weapon("Sword", 10);
            _equipment.EquipWeapon(sword);
            var scroll = new EnchantScroll("Scroll of Frost", w => new FrostEnchantment(w));
            _inventory.AddItem(scroll);

            // Act
            bool used = _inventory.UseItem(scroll, _context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreEqual(DamageType.Ice, _equipment.ActiveWeapon.DamageType);
            Assert.AreSame(sword, _equipment.WeaponItem);
            Assert.IsFalse(_inventory.Contains(scroll));
        }

        [Test]
        public void EquipmentSlots_Enchant_BeyondMaxEnchantments_IsBlocked()
        {
            // Arrange
            _equipment.EquipWeapon(new Weapon("Sword", 10));
            for (int i = 0; i < EquipmentSlots.MaxEnchantments; i++)
            {
                _equipment.Enchant(w => new SharpnessEnchantment(w));
            }

            // Act
            bool fourth = _equipment.Enchant(w => new SharpnessEnchantment(w));

            // Assert: 10 + 3 * 3 = 19, fourth enchant rejected
            Assert.IsFalse(fourth);
            Assert.AreEqual(19, _equipment.ActiveWeapon.BaseDamage);
        }

        [Test]
        public void Inventory_PublishesInventoryChangedEventThroughTV1EventBus()
        {
            // Arrange
            var bus = new GameEventBus();
            var inventory = new Inventory(5, bus);
            InventoryChangedEvent received = null;
            bus.Subscribe<InventoryChangedEvent>(e => received = e);

            // Act
            inventory.AddItem(new HealthPotion());

            // Assert
            Assert.IsNotNull(received);
            Assert.AreEqual(1, received.ItemCount);
            Assert.AreEqual(5, received.Capacity);
        }
    }

    [TestFixture]
    public class WeaponAttackExecutorTests
    {
        [Test]
        public void Strike_PoisonEnchantedWeapon_DealsDamageAndPoisonsTarget()
        {
            // Arrange
            var executor = new WeaponAttackExecutor(new CombatResolver(), new Random(3));
            var target = new RoguePlayer("Dummy", 1f, 1f, maxHealth: 100, baseSpeed: 1f, maxMana: 10);
            var effects = new StatusEffectManager(target);
            IWeapon weapon = new PoisonEnchantment(new Weapon("Sword", 10, critChance: 0.0f));

            // Act
            int dealt = executor.Strike(weapon, target, targetArmor: 2, targetEffects: effects);

            // Assert: 10 - 2 armor = 8
            Assert.AreEqual(8, dealt);
            Assert.AreEqual(92, target.CurrentHealth);
            Assert.IsTrue(effects.HasEffect(StatusEffectType.Poison));
        }

        [Test]
        public void Strike_FrostThenBluntHammer_TriggersTV1ShatterReaction()
        {
            // Arrange
            var executor = new WeaponAttackExecutor(new CombatResolver(), new Random(3));
            var target = new RoguePlayer("Dummy", 1f, 1f, maxHealth: 100, baseSpeed: 1f, maxMana: 10);
            var effects = new StatusEffectManager(target);
            IWeapon frostSword = new FrostEnchantment(new Weapon("Sword", 10, critChance: 0.0f));
            var hammer = new Weapon("Hammer", 10, critChance: 0.0f, isBlunt: true);

            // Act
            executor.Strike(frostSword, target, targetEffects: effects);
            int shatterDamage = executor.Strike(hammer, target, targetEffects: effects);

            // Assert: 10 * 2.5 shatter = 25, freeze consumed
            Assert.AreEqual(25, shatterDamage);
            Assert.AreEqual(65, target.CurrentHealth);
            Assert.IsFalse(effects.HasEffect(StatusEffectType.Freeze));
        }
    }
}
