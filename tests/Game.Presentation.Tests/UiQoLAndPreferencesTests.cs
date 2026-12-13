using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Infrastructure.Storage;
using Game.Presentation.UI;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class UiQoLAndPreferencesTests
    {
        private sealed class FakeStorage : ISaveStorage
        {
            private readonly Dictionary<string, string> _data = new Dictionary<string, string>();
            public void Write(string key, string payload) => _data[key] = payload;
            public bool Exists(string key) => _data.ContainsKey(key);
            public string Read(string key) => _data[key];
            public bool Delete(string key) => _data.Remove(key);
            public IReadOnlyList<string> ListKeys() => new List<string>(_data.Keys).AsReadOnly();
        }

        [Test]
        public void NotificationFeed_QueuesOverflowPromotesOnExpiryAndPreemptsForAchievement()
        {
            // Arrange
            var bus = new GameEventBus();
            using var feed = new NotificationFeed(bus, maxVisible: 2);

            // Act: enqueue 3 Info toasts -> 2 visible, 1 pending
            feed.Enqueue("A", "Msg A", NotificationPriority.Info, 1.0f);
            feed.Enqueue("B", "Msg B", NotificationPriority.Info, 3.0f);
            feed.Enqueue("C", "Msg C", NotificationPriority.Info, 2.0f);

            Assert.AreEqual(2, feed.ActiveNotifications.Count);
            Assert.AreEqual(1, feed.PendingCount);

            // Act: Achievement event preempts lowest-priority active toast immediately
            bus.Publish(new AchievementUnlockedEvent(AchievementId.FirstBlood, "First Blood", "Slay 1 enemy"));
            Assert.AreEqual(2, feed.ActiveNotifications.Count);
            Assert.AreEqual(NotificationPriority.Achievement, feed.ActiveNotifications[1].Priority);

            // Tick 3.5s -> Info toast expires and pending toast "C" is promoted
            feed.Tick(3.5f);
            Assert.AreEqual(2, feed.ActiveNotifications.Count);
            Assert.AreEqual(0, feed.PendingCount);
        }

        [Test]
        public void ItemTooltipBuilder_ComputesPositiveAndNegativeStatDeltasAgainstEquippedGear()
        {
            // Arrange
            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Iron Sword", 10, DamageType.Physical, critChance: 0.10f));
            equipment.EquipArmor(new Armor("Iron Mail", 8));

            var betterHammer = new Weapon("Crystal Hammer", 16, DamageType.Physical, critChance: 0.05f, isBlunt: true, ItemRarity.Rare);
            var lighterVest = new Armor("Cloth Vest", 3);

            // Act
            ItemTooltip weaponTip = ItemTooltipBuilder.Build(betterHammer, equipment);
            ItemTooltip armorTip = ItemTooltipBuilder.Build(lighterVest, equipment);

            // Assert: +6 DMG improvement, -5% CRIT downgrade; -5 ARM downgrade
            Assert.AreEqual(2, weaponTip.ComparisonDeltas.Count);
            Assert.AreEqual(6.0f, weaponTip.ComparisonDeltas[0].Delta, 0.001f);
            Assert.IsTrue(weaponTip.ComparisonDeltas[0].IsImprovement);
            Assert.AreEqual(-5.0f, weaponTip.ComparisonDeltas[1].Delta, 0.001f);
            Assert.IsTrue(weaponTip.ComparisonDeltas[1].IsDowngrade);

            Assert.AreEqual(1, armorTip.ComparisonDeltas.Count);
            Assert.AreEqual(-5.0f, armorTip.ComparisonDeltas[0].Delta, 0.001f);
            Assert.IsTrue(armorTip.ComparisonDeltas[0].IsDowngrade);
        }

        [Test]
        public void KeyBindingsScreen_SwapsConflictingKeysAndPersistsAcrossReload()
        {
            // Arrange
            var storage = new FakeStorage();
            var serializer = new JsonSaveSerializer();
            var profile = new KeyBindingProfile();
            var screen = new KeyBindingsScreen(profile, storage, serializer);

            // Default: Inventory = "I", Shop = "B"
            Assert.AreEqual("I", screen.GetBindingLabel(GameAction.Inventory));
            Assert.AreEqual("B", screen.GetBindingLabel(GameAction.Shop));

            // Act: rebind Inventory to "B" -> automatically swaps Shop to "I" and saves
            Assert.IsTrue(screen.RebindAndSave(GameAction.Inventory, "b"));
            screen.SetAccessibility(screenShakeScale: 0.4f, highContrastHazards: true);

            // Assert reloaded profile matches
            var reloaded = new KeyBindingProfile();
            reloaded.LoadOrDefault(storage, serializer);
            Assert.AreEqual("B", reloaded.GetKey(GameAction.Inventory));
            Assert.AreEqual("I", reloaded.GetKey(GameAction.Shop));
            Assert.AreEqual(0.4f, reloaded.Accessibility.ScreenShakeScale, 0.001f);
            Assert.IsTrue(reloaded.Accessibility.HighContrastHazards);
        }

        [Test]
        public void MetaScreens_BlacksmithRelicCraftingBountyAndStats_WorkEndToEnd()
        {
            // Arrange
            var bus = new GameEventBus();
            var wallet = new Wallet(300, bus);
            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Sword", 10));
            var inventory = new Inventory(6, bus);
            inventory.AddItem(new ManaPotion(25));

            var blacksmithScreen = new BlacksmithScreen(new BlacksmithService(bus), equipment, wallet);
            var relicScreen = new RelicLoadoutScreen(new RelicSlots());
            var craftingScreen = new CraftingScreen(CraftingSystem.CreateDefault(bus), inventory, wallet);
            using var board = new BountyBoard(bus);
            var bountyScreen = new BountyBoardScreen(board, wallet);
            using var stats = new RunStatsTracker(bus);
            var statsScreen = new RunStatisticsScreen(stats);

            // Act
            Assert.IsTrue(blacksmithScreen.TryUpgradeWeapon());
            Assert.IsTrue(relicScreen.TryEquip(new CrystalAmulet()));
            Assert.IsTrue(craftingScreen.TryCraft("fire_scroll"));
            bus.Publish(new FloorTransitionEvent(GameMode.Story, 3, "Cryo", "Cryo", true, "CryoWardenBoss", 9, 1.24f));
            Assert.IsTrue(bountyScreen.TryClaim("bounty_floor"));

            // Assert
            Assert.AreEqual(1, blacksmithScreen.WeaponTier);
            Assert.AreEqual(3, relicScreen.TotalBonusArmor);
            Assert.AreEqual(1, inventory.Count); // ManaPotion replaced by Scroll of Fire
            Assert.AreEqual(3, statsScreen.HighestFloorReached);
            Assert.AreEqual(300 - 30 - 40 + 80, wallet.Gold);
        }
    }
}
