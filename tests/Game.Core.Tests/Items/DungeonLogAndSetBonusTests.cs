using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public sealed class DungeonLogAndSetBonusTests
    {
        [Test]
        public void DungeonEventLog_RingBufferCapsEntriesFiltersByCategoryAndDisposesCleanly()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var log = new DungeonEventLog(spyBus, maxEntries: 3);

            // Act: publish 4 events across Combat, World, Economy, Achievement -> oldest evicted
            spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 20));
            spyBus.Publish(new ReactionTriggeredEvent(ReactionType.Shatter, new GridPos(1, 1), Array.Empty<GridPos>(), 50));
            spyBus.Publish(new RoomStateChangedEvent(2, RoomType.Normal, RoomState.Cleared));
            spyBus.Publish(new AchievementUnlockedEvent(AchievementId.FirstBlood, "First Blood", "Slay 1"));

            // Assert ring buffer keeps latest 3
            Assert.AreEqual(3, log.Count);
            Assert.AreEqual(1, log.GetEntries(LogCategory.Combat).Count);
            Assert.AreEqual(1, log.GetEntries(LogCategory.World).Count);
            Assert.AreEqual(1, log.GetEntries(LogCategory.Achievement).Count);
            Assert.AreEqual(2, log.GetRecent(2).Count);

            // Dispose -> zero leaks
            log.Dispose();
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
        }

        [Test]
        public void ItemSetBonusEvaluator_UnlocksCrystalCryoFireAndVenomSynergies()
        {
            // Arrange: Crystal Warhammer (Blunt) + Frost + Fire + Venomous, Crystal Mail, Crystal Amulet + Swift Boots + Vampiric Ring
            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Crystal Warhammer", 16, DamageType.Physical, 0.1f, isBlunt: true, ItemRarity.Rare));
            equipment.Enchant(w => new FrostEnchantment(w));
            equipment.Enchant(w => new FireEnchantment(w));
            equipment.Enchant(w => new PoisonEnchantment(w));
            equipment.EquipArmor(new Armor("Crystal Mail", 8, ItemRarity.Rare));

            var relics = new RelicSlots();
            relics.Equip(new CrystalAmulet());
            relics.Equip(new SwiftBoots());
            relics.Equip(new VampiricRing());

            // Act
            IReadOnlyList<ActiveSetBonus> active = ItemSetBonusEvaluator.Evaluate(equipment, relics);

            // Assert: all 4 synergies activated (4 + 5 + 3 + 3 = 15 bonus damage, 3 bonus armor)
            Assert.AreEqual(4, active.Count);
            Assert.AreEqual(15, ItemSetBonusEvaluator.SumBonusDamage(active));
            Assert.AreEqual(3, ItemSetBonusEvaluator.SumBonusArmor(active));
        }

        [Test]
        public void ItemSetBonusEvaluator_PlainUnrelatedGear_ReturnsNoSetBonuses()
        {
            // Arrange
            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Rusty Dagger", 5));
            equipment.EquipArmor(new Armor("Cloth Tunic", 2));

            // Act
            IReadOnlyList<ActiveSetBonus> active = ItemSetBonusEvaluator.Evaluate(equipment, new RelicSlots());

            // Assert
            Assert.AreEqual(0, active.Count);
        }
    }
}
