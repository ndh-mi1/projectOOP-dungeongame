using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Presentation.Bootstrap;
using Game.Presentation.CombatViews;
using Game.Presentation.UnityBridge;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class FxPlayerAndBootstrapTests
    {
        private static MasterManifestSpriteProvider CreateProvider()
        {
            return new MasterManifestSpriteProvider(new List<SpriteClipInfo>
            {
                new SpriteClipInfo("knight", "down", "idle", "heroes/knight_down_idle.png", 64, 64, 4, new[] { 150, 150, 150, 150 }),
                new SpriteClipInfo("knight", "side", "walk", "heroes/knight_side_walk.png", 64, 64, 6, new[] { 100, 100, 100, 100, 100, 100 })
            });
        }

        [Test]
        public void FxPlayer_SpawnsPooledFxOnEvents_AndRecyclesWithoutExtraAllocation()
        {
            // Arrange
            var eventBus = new GameEventBus();
            using (var fxPlayer = new FxPlayer(eventBus, poolPrewarm: 4, poolMaxCapacity: 8))
            {
                // Act
                eventBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "slime", new GridPos(3, 4), 25));
                eventBus.Publish(new ReactionTriggeredEvent(ReactionType.Electrocute, new GridPos(5, 5), new[] { new GridPos(5, 5) }, 30));

                int activeDuring = fxPlayer.ActiveFxCount;
                bool hitStopDuring = fxPlayer.IsHitStopActive;
                float traumaDuring = fxPlayer.CameraShakeTrauma;

                // Advance past all FX durations & shake decay
                fxPlayer.Update(1.0f);

                // Assert
                Assert.That(activeDuring, Is.EqualTo(2));
                Assert.That(hitStopDuring, Is.True);
                Assert.That(traumaDuring, Is.GreaterThan(0.5f));
                Assert.That(fxPlayer.ActiveFxCount, Is.EqualTo(0));
                Assert.That(fxPlayer.PooledIdleFxCount, Is.EqualTo(4));
                Assert.That(fxPlayer.TotalPoolCreatedCount, Is.EqualTo(4), "FxPlayer must reuse prewarmed FxRequest pool.");
                Assert.That(fxPlayer.IsHitStopActive, Is.False);
                Assert.That(fxPlayer.CameraShakeTrauma, Is.EqualTo(0.0f));
            }
        }

        [Test]
        public void FxPlayer_StopsReceivingEvents_AfterDispose()
        {
            // Arrange
            var eventBus = new GameEventBus();
            var fxPlayer = new FxPlayer(eventBus, poolPrewarm: 2, poolMaxCapacity: 4);
            fxPlayer.Dispose();

            // Act
            eventBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "bat", new GridPos(1, 1), 10));

            // Assert
            Assert.That(fxPlayer.ActiveFxCount, Is.EqualTo(0));
            Assert.That(fxPlayer.CameraShakeTrauma, Is.EqualTo(0.0f));
        }

        [Test]
        public void GameBootstrap_CreateCombatSession_WiresLoopInputHudFxOnRealFloor()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(20261202));
            Floor floor = generator.Generate(floorNumber: 1, width: 32, height: 32, maxBspDepth: 3);
            GridPos start = floor.StartPosition;
            var player = new RoguePlayer("Knight", start.X + 0.5f, start.Y + 0.5f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 60);
            var bootstrap = new GameBootstrap();

            using (CombatSessionContext session = bootstrap.CreateCombatSession(player, floor, CreateProvider()))
            {
                session.Loop.Start();
                session.InputAdapter.SetMoveInput(1.0f, 0.0f);

                // Act — normal frame advances simulation
                int normalTicks = session.TickFrame(GameLoop.FixedDeltaTime);

                // Trigger hit-stop via FX -> next short frame should freeze simulation ticks
                session.FxPlayer.SpawnFx("fx_crit", player.PositionX, player.PositionY, 0.25f, shakeTrauma: 0.4f, hitStopSeconds: 0.08f);
                int hitStopTicks = session.TickFrame(GameLoop.FixedDeltaTime);

                // Assert
                Assert.That(normalTicks, Is.EqualTo(1));
                Assert.That(hitStopTicks, Is.EqualTo(0), "Hit-stop must pause simulation ticks while FX timer runs.");
                Assert.That(session.PlayerView.LastSnapshot, Is.Not.Null);
                Assert.That(session.HudView.PlayerMaxHealth, Is.EqualTo(100));
                Assert.That(session.HudView.PlayerCurrentMana, Is.EqualTo(60));
            }
        }

        [Test]
        public void DungeonRunConfiguration_ValidatesFloorAndDimensions()
        {
            // Act
            var config = new DungeonRunConfiguration(floorNumber: 2, mapWidth: 48, mapHeight: 48, maxBspDepth: 3, dungeonSeed: 777, playerEntityKey: "mage");

            // Assert
            Assert.That(config.FloorNumber, Is.EqualTo(2));
            Assert.That(config.MapWidth, Is.EqualTo(48));
            Assert.That(config.PlayerEntityKey, Is.EqualTo("mage"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DungeonRunConfiguration(floorNumber: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DungeonRunConfiguration(mapWidth: 8, mapHeight: 8));
        }

        [Test]
        public void AtlasAnimationImporter_SummarizesLoopingAndOneShotClips()
        {
            // Arrange
            var clips = new List<SpriteClipInfo>
            {
                new SpriteClipInfo("knight", "down", "idle", "heroes/knight_down_idle.png", 64, 64, 4, new[] { 150, 150, 150, 150 }),
                new SpriteClipInfo("knight", "side", "walk", "heroes/knight_side_walk.png", 64, 64, 6, new[] { 100, 100, 100, 100, 100, 100 }),
                new SpriteClipInfo("knight", "down", "attack", "heroes/knight_down_attack.png", 64, 64, 4, new[] { 80, 80, 80, 80 })
            };

            // Act
            AtlasImportSummary summary = AtlasAnimationImporter.SummarizeDescriptors(clips);

            // Assert
            Assert.That(summary.DescriptorCount, Is.EqualTo(3));
            Assert.That(summary.TotalFrameCount, Is.EqualTo(14));
            Assert.That(summary.LoopingClipCount, Is.EqualTo(2));
            Assert.That(summary.OneShotClipCount, Is.EqualTo(1));
        }
    }
}
