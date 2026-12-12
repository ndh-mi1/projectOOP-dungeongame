using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public sealed class QuickBeltAndOrganizerTests
    {
        [Test]
        public void QuickBelt_UseSlot_ConsumesPotionAndAutoRefillsFromInventory()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            player.TakeDamage(new DamageInfo(70));
            var inventory = new Inventory(6);
            var potion1 = new HealthPotion(25);
            var potion2 = new HealthPotion(25);
            inventory.AddItem(potion1);
            inventory.AddItem(potion2);

            var belt = new QuickBelt();
            Assert.IsTrue(belt.Assign(0, potion1, inventory));
            var context = new ItemUseContext(player, new EquipmentSlots(), inventory);

            // Act: drink slot 0 -> consumes potion1 and auto-refills slot 0 with potion2
            bool used = belt.UseSlot(0, context);

            // Assert
            Assert.IsTrue(used);
            Assert.AreEqual(55, player.CurrentHealth);
            Assert.AreSame(potion2, belt.GetSlot(0), "QuickBelt must auto-refill with matching HealthPotion.");
            Assert.AreEqual(1, inventory.Count);
        }

        [Test]
        public void InventoryOrganizer_SortFilterAndSellAllCommonGear_WorkCleanly()
        {
            // Arrange
            var inventory = new Inventory(8);
            var commonSword = new Weapon("Rusty Sword", 5, rarity: ItemRarity.Common);
            var rareHammer = new Weapon("Crystal Hammer", 16, isBlunt: true, rarity: ItemRarity.Rare);
            var commonArmor = new Armor("Torn Tunic", 2, rarity: ItemRarity.Common);
            var potion = new HealthPotion(30, ItemRarity.Common);

            inventory.AddItem(commonSword);
            inventory.AddItem(rareHammer);
            inventory.AddItem(commonArmor);
            inventory.AddItem(potion);

            // Act: sort by RarityDescending & filter Weapons
            IReadOnlyList<Item> sorted = InventoryOrganizer.GetSortedView(inventory, InventorySortMode.RarityDescending);
            IReadOnlyList<Item> weapons = InventoryOrganizer.FilterByKind(inventory, "Weapon");

            Assert.AreSame(rareHammer, sorted[0]);
            Assert.AreEqual(2, weapons.Count);

            // Act: one-click sell all Common gear (sells Rusty Sword + Torn Tunic, keeps Rare Hammer & HealthPotion!)
            var wallet = new Wallet(0);
            var shop = new ShopSystem(Array.Empty<ShopOffer>());
            int earned = InventoryOrganizer.SellAllCommonGear(inventory, wallet, shop, basePricePerItem: 20);

            // Assert: 2 common gear items * 10g refund = 20g; Rare Hammer + Potion remain
            Assert.AreEqual(20, earned);
            Assert.AreEqual(20, wallet.Gold);
            Assert.AreEqual(2, inventory.Count);
            Assert.IsTrue(inventory.Contains(rareHammer));
            Assert.IsTrue(inventory.Contains(potion));
        }
    }

    [TestFixture]
    public sealed class CraftingAndBountyTests
    {
        [Test]
        public void CraftingSystem_TryCraft_ConsumesIngredientsAndGoldAtomically()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var crafting = CraftingSystem.CreateDefault(spyBus);
            var inventory = new Inventory(4);
            inventory.AddItem(new HealthPotion(25));
            inventory.AddItem(new HealthPotion(25));
            var wallet = new Wallet(50);

            // Act: craft Greater Health Potion (costs 25g + 2 HealthPotions)
            Assert.IsTrue(crafting.CanCraft("greater_hp", inventory, wallet));
            bool crafted = crafting.TryCraft("greater_hp", inventory, wallet);

            // Assert
            Assert.IsTrue(crafted);
            Assert.AreEqual(25, wallet.Gold);
            Assert.AreEqual(1, inventory.Count);
            Assert.AreEqual(80, inventory.Items[0].Describe().PrimaryValue);
            Assert.AreEqual(ItemRarity.Rare, inventory.Items[0].Rarity);
        }

        [Test]
        public void CraftingSystem_InsufficientIngredientsOrGold_RefusesAndLeavesStateUnchanged()
        {
            // Arrange
            var crafting = CraftingSystem.CreateDefault();
            var inventory = new Inventory(4);
            inventory.AddItem(new HealthPotion(25)); // only 1, needs 2
            var wallet = new Wallet(100);

            // Act
            bool crafted = crafting.TryCraft("greater_hp", inventory, wallet);

            // Assert
            Assert.IsFalse(crafted);
            Assert.AreEqual(100, wallet.Gold);
            Assert.AreEqual(1, inventory.Count);
        }

        [Test]
        public void BountyBoard_TracksKillsRoomsAndFloorsAndPaysGoldOnceOnClaim()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var wallet = new Wallet(0);
            var board = new BountyBoard(spyBus);

            // Act: kill 5 enemies, clear 3 rooms, reach floor 3
            for (int i = 0; i < 5; i++)
            {
                spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 15));
            }

            for (int r = 1; r <= 3; r++)
            {
                spyBus.Publish(new RoomStateChangedEvent(r, RoomType.Normal, RoomState.Cleared));
            }

            spyBus.Publish(new FloorTransitionEvent(GameMode.Story, 3, "Cryo", "Cryo", true, "CryoWardenBoss", 9, 1.24f));

            // Assert all 3 bounties completed and claimable exactly once
            Assert.IsTrue(board.TryClaimReward("bounty_kills", wallet));
            Assert.IsFalse(board.TryClaimReward("bounty_kills", wallet), "Double-claim must be blocked.");
            Assert.IsTrue(board.TryClaimReward("bounty_rooms", wallet));
            Assert.IsTrue(board.TryClaimReward("bounty_floor", wallet));
            Assert.AreEqual(45 + 60 + 80, wallet.Gold);

            // Dispose -> zero subscription leaks
            board.Dispose();
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
        }
    }
}
