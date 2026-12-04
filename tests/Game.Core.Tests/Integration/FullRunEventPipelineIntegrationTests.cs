using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Integration
{
    /// <summary>
    /// End-to-end cross-module EventBus integration tests verifying all 3 TV1 -> TV2 Observer bridges:
    /// 1. EnemyKilledEvent (TV1) -> LootDirector / LootFactory / LootRoller (TV2)
    /// 2. RunEndedEvent (TV1 GameLoop) -> HighScoreRunListener / HighScoreTracker (TV2)
    /// 3. ReactionTriggeredEvent Solidify (TV1) -> FloorReactionListener (TV2 Floor Lava -> Basalt -> Lava)
    /// </summary>
    [TestFixture]
    public sealed class FullRunEventPipelineIntegrationTests
    {
        [Test]
        public void EnemyKilledEvent_FromTV1Enemy_SpawnsLootViaTV2LootDirector()
        {
            // Arrange
            var eventBus = new GameEventBus();
            var rng = new Random(20261204);
            var entries = new List<LootTableEntry>
            {
                new LootTableEntry(LootCategory.HealthPotion, 50),
                new LootTableEntry(LootCategory.Weapon, 50)
            };
            var roller = new LootRoller(entries, rng);
            var standardFactory = new StandardEnemyLootFactory();
            var bossFactory = new BossChestLootFactory();

            using (var director = new LootDirector(eventBus, roller, standardFactory, bossFactory, rng))
            {
                var enemy = new Enemy(
                    Guid.NewGuid(),
                    "Goblin Raider",
                    "goblin",
                    initialX: 4.5f,
                    initialY: 4.5f,
                    maxHealth: 20,
                    baseSpeed: 3.0f,
                    experienceReward: 30,
                    initialAI: new ChaseAI(),
                    eventBus: eventBus);

                // Act — kill TV1 Enemy -> automatically publishes EnemyKilledEvent on shared bus
                enemy.TakeDamage(new DamageInfo(50, DamageType.Physical, isCritical: false));

                // Assert — TV2 LootDirector received the event and spawned ground loot at enemy position
                Assert.That(enemy.IsDead, Is.True);
                Assert.That(director.GroundLoot.Count, Is.EqualTo(1));
                Assert.That(director.GroundLoot[0].Position, Is.EqualTo(enemy.GridPosition));
            }
        }

        [Test]
        public void RunEndedEvent_FromTV1GameLoopVictory_PersistsEntryInTV2HighScoreTracker()
        {
            // Arrange
            var eventBus = new GameEventBus();
            var floor = new Floor(floorNumber: 1, width: 10, height: 10);
            floor.CarveRect(1, 1, 8, 8, TileKind.Floor);
            var player = new RoguePlayer("Hero", 3.5f, 3.5f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            var tracker = new HighScoreTracker(new InMemorySaveStorage(), new TestJsonSerializer());

            using (var listener = new HighScoreRunListener(eventBus, tracker, "DinhHuy"))
            using (var loop = new GameLoop(player, floor, new FakeInputProvider(), eventBus, new RuleEngine()))
            {
                loop.Start();
                loop.AddGold(120);
                loop.RecordFloorCleared();

                // Act — trigger Victory (Rule R-19) on TV1 GameLoop
                bool won = loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 3);
                IReadOnlyList<HighScoreEntry> scores = tracker.GetTopScores();

                // Assert — TV2 HighScoreRunListener automatically recorded the run
                Assert.That(won, Is.True);
                Assert.That(scores.Count, Is.EqualTo(1));
                Assert.That(scores[0].PlayerName, Is.EqualTo("DinhHuy"));
                Assert.That(scores[0].Victory, Is.True);
                Assert.That(scores[0].Score, Is.GreaterThan(0));
            }
        }

        [Test]
        public void SolidifyReactionEvent_FromTV1_TemporarilyConvertsTV2LavaToWalkableAndReverts()
        {
            // Arrange
            var eventBus = new GameEventBus();
            var floor = new Floor(floorNumber: 2, width: 8, height: 8);
            floor.CarveRect(1, 1, 6, 6, TileKind.Floor);
            var lavaPos = new GridPos(3, 3);
            floor.SetTile(lavaPos.X, lavaPos.Y, TileKind.Lava);

            using (var listener = new FloorReactionListener(floor, eventBus))
            {
                // Act — TV1 publishes Solidify reaction (5.0s basalt bridge over Lava)
                eventBus.Publish(new ReactionTriggeredEvent(
                    ReactionType.Solidify,
                    lavaPos,
                    new[] { lavaPos },
                    damageDealt: 0,
                    smokeDuration: 0.0f,
                    transformDuration: 5.0f));

                bool walkableDuringBridge = floor.IsWalkable(lavaPos.X, lavaPos.Y);
                int activeBeforeRevert = listener.ActiveSolidifiedCount;

                // Advance past 5.0s -> must revert to Lava
                listener.Tick(5.5f);

                // Assert
                Assert.That(walkableDuringBridge, Is.True, "Solidified lava tile must become walkable.");
                Assert.That(activeBeforeRevert, Is.EqualTo(1));
                Assert.That(listener.ActiveSolidifiedCount, Is.EqualTo(0));
                Assert.That(floor.GetTile(lavaPos.X, lavaPos.Y).Type, Is.EqualTo(TileType.Lava));
            }
        }
    }
}
