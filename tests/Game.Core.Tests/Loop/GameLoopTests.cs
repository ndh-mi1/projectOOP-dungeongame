using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using NUnit.Framework;

namespace Game.Core.Tests.Loop
{
    [TestFixture]
    public class GameLoopTests
    {
        [Test]
        public void Step_FixedTimestep60HzAccumulator_ExecutesExactTicksAndClampsSpiralOfDeath()
        {
            // Arrange
            var player = new RoguePlayer("Knight", 0, 0, 100, 4.0f, 50);
            var tiles = new FakeTileQuery();
            var input = new FakeInputProvider();
            var bus = new GameEventBus();
            var rules = new RuleEngine();
            using (var loop = new GameLoop(player, tiles, input, bus, rules))
            {
                loop.Start();

                // Act 1: 0.008s < 1/60s (~0.01666s) => 0 tick, tích lũy chờ khung sau
                int ticksPart1 = loop.Step(0.008f);
                // Act 2: +0.010s => 0.018s >= 1/60s => đúng 1 tick
                int ticksPart2 = loop.Step(0.010f);
                // Act 3: Spike lag 5.0s phải bị kẹp về MaxFrameDeltaTime (0.25s) => đúng 15 tick (không phải 300)
                int ticksClamped = loop.Step(5.0f);

                // Assert
                Assert.AreEqual(0, ticksPart1);
                Assert.AreEqual(1, ticksPart2);
                Assert.AreEqual(15, ticksClamped);
                Assert.AreEqual(16, loop.FixedTickCount);
            }
        }

        [Test]
        public void LifecycleGuard_WhenPaused_FreezesTicksAndBlocksVictoryTransition()
        {
            // Arrange (Blueprint 7.1): Không thể kích hoạt Victory hoặc chạy Step khi đang Paused
            var player = new RoguePlayer("Mage", 1, 1, 80, 4.0f, 120);
            var loop = new GameLoop(player, new FakeTileQuery(), new FakeInputProvider(), new GameEventBus(), new RuleEngine());
            loop.Start();
            loop.Pause();

            // Act
            int pausedTicks = loop.Step(0.10f);
            bool blockedVictory = loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 3);

            // Assert
            Assert.AreEqual(GameLifecycleState.Paused, loop.LifecycleState);
            Assert.AreEqual(0, pausedTicks);
            Assert.IsFalse(blockedVictory);

            // Resume -> Victory mới hợp lệ
            Assert.IsTrue(loop.Resume());
            bool okVictory = loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 3);
            Assert.IsTrue(okVictory);
            Assert.AreEqual(GameLifecycleState.Victory, loop.LifecycleState);
            loop.Dispose();
        }

        [Test]
        public void Step_EndToEndTickSequence_ExecutesCommandTracksKillsAndEndsOnPlayerDeath()
        {
            // Arrange (Blueprint 7.4): Input Move + EnemyKill tracking + GameOver EventBus
            var player = new RoguePlayer("Knight", 2.0f, 2.0f, 50, 6.0f, 100);
            var tiles = new FakeTileQuery();
            var input = new FakeInputProvider();
            var bus = new GameEventBus();
            var rules = new RuleEngine();
            var loop = new GameLoop(player, tiles, input, bus, rules);

            RunEndedEvent receivedEnd = null;
            bus.Subscribe<RunEndedEvent>(e => receivedEnd = e);

            loop.Start();
            var slime = new Enemy("Slime", "slime_green", 6.0f, 2.0f, 20, 2.0f, 10, new ChaseAI(), bus);
            loop.AddEnemy(slime);

            input.Enqueue(new MoveCommand(1.0f, 0.0f));

            // Act 1: Chạy 1 tick (0.02s) thực thi MoveCommand + Slime tiến về phía player
            int ticks = loop.Step(0.02f);
            // Giết 1 quái thường -> EnemyKilledEvent tự cập nhật bộ đếm EnemiesKilled
            slime.TakeDamage(new DamageInfo(20));
            loop.AddGold(10);
            loop.RecordFloorCleared();

            // Assert 1
            Assert.AreEqual(1, ticks);
            Assert.Greater(player.PositionX, 2.0f);
            Assert.Less(slime.PositionX, 6.0f);
            Assert.AreEqual(1, loop.EnemiesKilled);
            Assert.IsNull(receivedEnd);

            // Act 2: Người chơi tử trận trong lượt tick kế tiếp -> GameOver (R-18) + phát RunEndedEvent
            player.TakeDamage(new DamageInfo(50));
            loop.Step(0.02f);

            // Assert 2: Score = 1*50 + 0*1000 + 10*5 + 1*500 - floor(0.0333)*2 = 600
            Assert.AreEqual(GameLifecycleState.GameOver, loop.LifecycleState);
            Assert.IsNotNull(receivedEnd);
            Assert.IsFalse(receivedEnd.IsVictory);
            Assert.AreEqual(600, receivedEnd.FinalScore);
            Assert.AreEqual(1, receivedEnd.EnemiesKilled);
            loop.Dispose();
        }

        [Test]
        public void Dispose_UnsubscribesFromEventBus_IgnoresSubsequentEnemyKills()
        {
            // Arrange
            var bus = new GameEventBus();
            var player = new RoguePlayer("Knight", 0, 0, 100, 4.0f, 50);
            var loop = new GameLoop(player, new FakeTileQuery(), new FakeInputProvider(), bus, new RuleEngine());
            loop.Start();

            // Act
            loop.Dispose();
            bus.Publish(new EnemyKilledEvent(System.Guid.NewGuid(), "rat", new GridPos(1, 1), 5));

            // Assert: Không rò rỉ listener xử lý sự kiện sau khi Dispose
            Assert.AreEqual(0, loop.EnemiesKilled);
        }
    }
}
