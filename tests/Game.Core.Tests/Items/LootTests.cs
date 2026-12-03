using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Items
{
    [TestFixture]
    public class LootFactoryAndRollerTests
    {
        [Test]
        public void LootRoller_ZeroTotalWeight_ThrowsInvalidConfigDataException()
        {
            // Arrange
            var entries = new List<LootTableEntry>
            {
                new LootTableEntry(LootCategory.HealthPotion, 0),
                new LootTableEntry(LootCategory.Weapon, 0)
            };

            // Act & Assert
            Assert.Throws<InvalidConfigDataException>(() => new LootRoller(entries, new Random(1)));
        }

        [Test]
        public void LootRoller_PityThresholdReached_ForcesHealthPotionAndResetsCounter()
        {
            // Arrange: table has only ManaPotion (weight 100) so HealthPotion never rolls naturally
            var entries = new List<LootTableEntry>
            {
                new LootTableEntry(LootCategory.ManaPotion, 100)
            };
            var roller = new LootRoller(entries, new Random(1));

            // Act: roll 5 times without health potion -> pity triggers on 6th roll
            for (int i = 0; i < LootRoller.PityThreshold; i++)
            {
                Assert.AreEqual(LootCategory.ManaPotion, roller.RollCategory());
            }

            LootCategory pityRoll = roller.RollCategory();

            // Assert
            Assert.AreEqual(LootCategory.HealthPotion, pityRoll);
            Assert.AreEqual(0, roller.RoomsWithoutHealthPotion);
        }

        [Test]
        public void LootFactory_BossChest_CreatesEpicOrLegendaryLootAndBonusGold()
        {
            // Arrange
            LootFactoryBase bossFactory = new BossChestLootFactory();
            var random = new Random(42);

            // Act
            Item loot = bossFactory.CreateLoot(random, floorNumber: 3);
            int gold = bossFactory.RollGold(random, floorNumber: 3);

            // Assert
            Assert.IsNotNull(loot);
            Assert.IsTrue(loot.Rarity == ItemRarity.Epic || loot.Rarity == ItemRarity.Legendary);
            Assert.AreEqual(95, gold);
        }
    }

    [TestFixture]
    public class EventBridgeIntegrationTests
    {
        [Test]
        public void LootDirector_OnEnemyKilledEvent_SpawnsLootAndAllowsPickup()
        {
            // Arrange
            var bus = new GameEventBus();
            var roller = new LootRoller(new[] { new LootTableEntry(LootCategory.HealthPotion, 100) }, new Random(1));
            using var director = new LootDirector(bus, roller, new StandardEnemyLootFactory(), new BossChestLootFactory(), new Random(1));
            var inventory = new Inventory(5);
            var dropPos = new GridPos(4, 7);

            LootSpawnedEvent spawned = null;
            bus.Subscribe<LootSpawnedEvent>(e => spawned = e);

            // Act: TV1 publishes EnemyKilledEvent
            bus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Skeleton", dropPos, 25));

            // Assert loot spawned at exact position
            Assert.IsNotNull(spawned);
            Assert.AreEqual(dropPos, spawned.Position);
            Assert.AreEqual(1, director.GroundLoot.Count);

            // Act: player steps onto tile and picks up
            int gold = director.PickupAt(dropPos, inventory);

            // Assert
            Assert.Greater(gold, 0);
            Assert.AreEqual(1, inventory.Count);
            Assert.AreEqual(0, director.GroundLoot.Count);
        }

        [Test]
        public void HighScoreRunListener_OnRunEndedEvent_RecordsMatchInTracker()
        {
            // Arrange
            var bus = new GameEventBus();
            var tracker = new HighScoreTracker(new InMemorySaveStorage(), new TestJsonSerializer());
            using var listener = new HighScoreRunListener(bus, tracker, "CongHuy");

            // Act: TV1 GameLoop publishes RunEndedEvent
            bus.Publish(new RunEndedEvent(isVictory: true, finalScore: 4200, elapsedSeconds: 310.5f, floorsCleared: 7, enemiesKilled: 42, bossesKilled: 3));
            IReadOnlyList<HighScoreEntry> scores = tracker.GetTopScores();

            // Assert
            Assert.AreEqual(1, scores.Count);
            Assert.AreEqual("CongHuy", scores[0].PlayerName);
            Assert.AreEqual(4200, scores[0].Score);
            Assert.AreEqual(8, scores[0].FloorReached);
            Assert.IsTrue(scores[0].Victory);
        }

        [Test]
        public void FloorReactionListener_SolidifyEvent_TurnsLavaIntoBasaltAndRevertsAfterDuration()
        {
            // Arrange
            var bus = new GameEventBus();
            var floor = new Floor(1, 10, 10);
            var lavaPos = new GridPos(3, 3);
            floor.SetTile(lavaPos.X, lavaPos.Y, TileKind.Lava);
            using var listener = new FloorReactionListener(floor, bus);

            // Act: TV1 ReactionResolver publishes Solidify (5.0s)
            bus.Publish(new ReactionTriggeredEvent(ReactionType.Solidify, lavaPos, new[] { lavaPos }, 0, transformDuration: 5.0f));

            // Assert: Lava is now safe Basalt
            Assert.AreEqual(TileType.Basalt, floor.GetTile(lavaPos.X, lavaPos.Y).Type);
            Assert.AreEqual(0, floor.GetTile(lavaPos.X, lavaPos.Y).StepDamage);

            // Act: advance 5.0s
            listener.Tick(5.0f);

            // Assert: reverted back to Lava
            Assert.AreEqual(TileType.Lava, floor.GetTile(lavaPos.X, lavaPos.Y).Type);
        }
    }
}
