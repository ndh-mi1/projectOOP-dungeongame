using System;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public sealed class RelicSlotsTests
    {
        [Test]
        public void VampiricRingAndManaConduit_OnHitDealt_HealAndRestoreManaPolymorphically()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            player.TakeDamage(new DamageInfo(40));
            player.ConsumeMana(20);

            var slots = new RelicSlots();
            Assert.IsTrue(slots.Equip(new VampiricRing()));
            Assert.IsTrue(slots.Equip(new ManaConduit()));
            Assert.IsTrue(slots.Equip(new CrystalAmulet()));
            Assert.IsFalse(slots.Equip(new SwiftBoots()), "RelicSlots must enforce MaxSlots = 3 cap.");

            // Act: deal 25 damage -> VampiricRing heals 5 HP (20%), ManaConduit restores 5 mana
            slots.NotifyHitDealt(player, damageDealt: 25);
            slots.NotifyFloorEntered(player); // CrystalAmulet heals 10 HP

            // Assert
            Assert.AreEqual(75, player.CurrentHealth); // 60 + 5 + 10
            Assert.AreEqual(35, player.CurrentMana);   // 30 + 5
            Assert.AreEqual(3, slots.TotalBonusArmor);
            Assert.AreEqual(2, slots.TotalBonusDamage);
        }

        [Test]
        public void SwiftBoots_ContributesSpeedAndDamageBonusAndCanBeUnequipped()
        {
            // Arrange
            var slots = new RelicSlots();
            var boots = new SwiftBoots();
            slots.Equip(boots);

            // Assert equipped
            Assert.AreEqual(1.2f, slots.TotalBonusSpeed, 0.0001f);
            Assert.AreEqual(1, slots.TotalBonusDamage);

            // Act & Assert unequip
            Assert.IsTrue(slots.Unequip(boots));
            Assert.AreEqual(0, slots.Count);
            Assert.AreEqual(0.0f, slots.TotalBonusSpeed, 0.0001f);
        }
    }

    [TestFixture]
    public sealed class BlacksmithServiceTests
    {
        [Test]
        public void TryUpgradeWeaponAndArmor_DeductsScalingGoldIncreasesStatsAndEnforcesMaxTier()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var blacksmith = new BlacksmithService(spyBus);
            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Sword", baseDamage: 10));
            equipment.EquipArmor(new Armor("Mail", armorValue: 5));
            var wallet = new Wallet(1000);

            // Act: upgrade weapon 5 times (costs 30+60+90+120+150 = 450)
            for (int tier = 1; tier <= BlacksmithService.MaxUpgradeTier; tier++)
            {
                Assert.IsTrue(blacksmith.TryUpgradeWeapon(equipment, wallet));
                Assert.AreEqual(tier, blacksmith.WeaponTier);
            }

            // Assert: 6th upgrade blocked, damage = 10 + 5*2 = 20
            Assert.IsFalse(blacksmith.TryUpgradeWeapon(equipment, wallet));
            Assert.AreEqual(20, equipment.ActiveWeapon.BaseDamage);
            Assert.AreEqual("Sword +5", equipment.WeaponItem.Name);
            Assert.AreEqual(550, wallet.Gold);

            // Act: upgrade armor once (cost 30)
            Assert.IsTrue(blacksmith.TryUpgradeArmor(equipment, wallet));
            Assert.AreEqual(7, equipment.TotalArmor);
            Assert.AreEqual(520, wallet.Gold);
        }

        [Test]
        public void TryUpgradeWeapon_InsufficientGoldOrNoWeapon_ReturnsFalse()
        {
            // Arrange
            var blacksmith = new BlacksmithService();
            var equipment = new EquipmentSlots();
            var wallet = new Wallet(10);

            // Act & Assert
            Assert.IsFalse(blacksmith.TryUpgradeWeapon(equipment, wallet));

            equipment.EquipWeapon(new Weapon("Dagger", 6));
            Assert.IsFalse(blacksmith.TryUpgradeWeapon(equipment, wallet));
            Assert.AreEqual(10, wallet.Gold);
        }
    }

    [TestFixture]
    public sealed class AchievementTrackerTests
    {
        [Test]
        public void AchievementTracker_UnlocksAllSixAchievementsViaEventBusAndDisposesCleanly()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var tracker = new AchievementTracker(spyBus);

            // Act: trigger kills, boss kill, shop purchase, floor 5, victory
            for (int i = 0; i < 9; i++)
            {
                spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 10));
            }

            spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "DarkKnightBoss", new GridPos(2, 2), 300));
            spyBus.Publish(new ShopPurchaseEvent("hammer", "Crystal Warhammer", 120));
            spyBus.Publish(new FloorTransitionEvent(GameMode.Story, 5, "Floor 5", "Crypt", false, "", 12, 1.48f));
            spyBus.Publish(new RunEndedEvent(true, 4500, 200f, 8, 10, 1));

            // Assert all 6 unlocked
            Assert.AreEqual(6, tracker.UnlockedCount);
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.FirstBlood));
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.MonsterSlayer));
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.BossBane));
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.BigSpender));
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.DeepDelver));
            Assert.IsTrue(tracker.IsUnlocked(AchievementId.CrystalSavior));

            // Dispose -> zero subscription leaks
            tracker.Dispose();
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
        }
    }
}
