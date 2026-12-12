using System;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public sealed class RoomTemplatesAndInteractablesTests
    {
        [Test]
        public void RoomTemplateLibrary_AppliesAllFiveObstacleTemplatesWithoutOverwritingStartOrExit()
        {
            // Arrange
            var floor = new DungeonGenerator(new Random(42)).Generate(1, 50, 50, maxBspDepth: 3);
            RoomTemplateKind[] templates =
            {
                RoomTemplateKind.FourPillars,
                RoomTemplateKind.ElementalCross,
                RoomTemplateKind.FrozenRing,
                RoomTemplateKind.PoisonCorners,
                RoomTemplateKind.FireGauntlet
            };

            // Act & Assert: apply each template to a distinct non-Start room
            for (int i = 0; i < templates.Length; i++)
            {
                RoomNode room = floor.Rooms[i + 1];
                int placed = RoomTemplateLibrary.ApplyTemplate(floor, room, templates[i]);
                Assert.Greater(placed, 0, $"Template {templates[i]} should place obstacles in room {room.Id}.");
            }

            // Start & Exit remain untouched
            Assert.AreEqual(TileType.Floor, floor.GetTile(floor.StartPosition.X, floor.StartPosition.Y).Type);
            Assert.AreEqual(TileType.StairsDown, floor.GetTile(floor.ExitPosition.X, floor.ExitPosition.Y).Type);
        }

        [Test]
        public void TreasureChest_OpensOnceAwardsLootAndGoldAndBlocksSecondOpen()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var chest = new TreasureChest(new GridPos(5, 5), new TreasureChestLootFactory(), spyBus);
            var inventory = new Inventory(5);
            var wallet = new Wallet(0);

            // Act
            bool firstOpen = chest.TryOpen(2, new Random(7), inventory, wallet, out Item item, out int gold);
            bool secondOpen = chest.TryOpen(2, new Random(7), inventory, wallet, out Item secondItem, out int secondGold);

            // Assert
            Assert.IsTrue(firstOpen);
            Assert.IsNotNull(item);
            Assert.Greater(gold, 0);
            Assert.AreEqual(1, inventory.Count);
            Assert.AreEqual(gold, wallet.Gold);
            Assert.IsFalse(secondOpen);
            Assert.IsNull(secondItem);
            Assert.AreEqual(0, secondGold);
            Assert.AreEqual(1, spyBus.PublishedEvents.Count);
        }

        [Test]
        public void DungeonShrine_AllThreeTypesApplyEffectsAndBloodAltarBlocksLethalSacrifice()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            var wallet = new Wallet(0);

            // 1. Blood Altar sacrifices 20 HP for 60 gold
            var bloodAltar = new DungeonShrine(new GridPos(2, 2), ShrineType.BloodAltar);
            Assert.IsTrue(bloodAltar.TryActivate(player, wallet));
            Assert.AreEqual(80, player.CurrentHealth);
            Assert.AreEqual(DungeonShrine.BloodAltarGoldReward, wallet.Gold);
            Assert.IsFalse(bloodAltar.TryActivate(player, wallet), "Consumed shrine cannot be reused.");

            // 2. Healing Fountain restores 40% HP (capped at MaxHealth)
            player.TakeDamage(new DamageInfo(50)); // HP -> 30
            var fountain = new DungeonShrine(new GridPos(3, 3), ShrineType.HealingFountain);
            Assert.IsTrue(fountain.TryActivate(player, wallet));
            Assert.AreEqual(70, player.CurrentHealth);

            // 3. Crystal Obelisk restores full mana + 50 XP
            player.ConsumeMana(40);
            var obelisk = new DungeonShrine(new GridPos(4, 4), ShrineType.CrystalObelisk);
            Assert.IsTrue(obelisk.TryActivate(player, wallet));
            Assert.AreEqual(50, player.CurrentMana);
            Assert.AreEqual(50, player.Experience);

            // 4. Blood Altar safety guard refuses lethal sacrifice when HP <= 20
            player.TakeDamage(new DamageInfo(55)); // HP -> 15
            var secondAltar = new DungeonShrine(new GridPos(5, 5), ShrineType.BloodAltar);
            Assert.IsFalse(secondAltar.TryActivate(player, wallet));
            Assert.AreEqual(15, player.CurrentHealth);
            Assert.IsFalse(secondAltar.IsConsumed);
        }
    }
}
