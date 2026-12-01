using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Loop;
using Game.Core.State;
using NUnit.Framework;

namespace Game.Core.Tests.Loop
{
    [TestFixture]
    public class RuleEngineTests
    {
        [Test]
        public void ApplyPitFall_AliveActor_Reduces20PercentHpStunsAndTeleportsToSafePos()
        {
            // Arrange (R-08): 100 HP -> -20 HP = 80 HP, Stunned 0.8s, đưa về (2.5, 3.5)
            var rules = new RuleEngine();
            var player = new RoguePlayer("Knight", 9.0f, 9.0f, 100, 4.0f, 100);

            // Act
            int damageTaken = rules.ApplyPitFall(player, 2.5f, 3.5f);

            // Assert
            Assert.AreEqual(20, damageTaken);
            Assert.AreEqual(80, player.CurrentHealth);
            Assert.AreEqual(2.5f, player.PositionX);
            Assert.AreEqual(3.5f, player.PositionY);
            Assert.IsInstanceOf<StunnedState>(player.StateMachine.CurrentState);
        }

        [Test]
        public void ApplyPitFall_ActorAtOneHp_KillsActorWithoutRevivingOrTeleporting()
        {
            // Arrange (BVA): MaxHP 10, nhận 9 sát thương còn 1 HP -> rơi hố tối thiểu mất 1 HP => chết
            var rules = new RuleEngine();
            var player = new RoguePlayer("Mage", 7.0f, 8.0f, 10, 4.0f, 100);
            player.TakeDamage(new ValueObjects.DamageInfo(9));

            // Act
            int damageTaken = rules.ApplyPitFall(player, 1.0f, 1.0f);

            // Assert
            Assert.AreEqual(1, damageTaken);
            Assert.AreEqual(0, player.CurrentHealth);
            Assert.IsTrue(player.IsDead);
            Assert.AreEqual(7.0f, player.PositionX);
        }

        [TestCase(0.0f, SpikeTrapPhase.Safe)]
        [TestCase(1.49f, SpikeTrapPhase.Safe)]
        [TestCase(1.50f, SpikeTrapPhase.Warning)]
        [TestCase(1.99f, SpikeTrapPhase.Warning)]
        [TestCase(2.00f, SpikeTrapPhase.Active)]
        [TestCase(2.95f, SpikeTrapPhase.Active)]
        [TestCase(3.05f, SpikeTrapPhase.Safe)]
        public void EvaluateSpikeTrapPhase_CycleBoundaries_ReturnsExactPhase(float elapsed, SpikeTrapPhase expected)
        {
            // Arrange (R-09)
            var rules = new RuleEngine();

            // Act
            SpikeTrapPhase actual = rules.EvaluateSpikeTrapPhase(elapsed);

            // Assert
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void IsRoomCleared_WhenAllEnemiesDeadOrEmpty_ReturnsTrueOtherwiseFalse()
        {
            // Arrange (R-10)
            var rules = new RuleEngine();
            var ai = new ChaseAI();
            var e1 = new Enemy("Slime1", "slime_green", 1, 1, 20, 2.0f, 10, ai);
            var e2 = new Enemy("Slime2", "slime_green", 2, 2, 20, 2.0f, 10, ai);
            var list = new List<Enemy> { e1, e2 };

            // Act & Assert 1: Cả 2 còn sống -> false
            Assert.IsFalse(rules.IsRoomCleared(list));

            // Act & Assert 2: 1 chết 1 sống -> false
            e1.TakeDamage(new ValueObjects.DamageInfo(20));
            Assert.IsFalse(rules.IsRoomCleared(list));

            // Act & Assert 3: Cả 2 chết -> true
            e2.TakeDamage(new ValueObjects.DamageInfo(20));
            Assert.IsTrue(rules.IsRoomCleared(list));
            Assert.IsTrue(rules.IsRoomCleared(new List<Enemy>()));
        }

        [Test]
        public void CalculateRunScore_ExactArithmeticAndZeroFloorClamp_ReturnsExpectedValue()
        {
            // Arrange (R-17): 2*50 + 1*1000 + 10*5 + 2*500 - 30*2 = 100 + 1000 + 50 + 1000 - 60 = 2090
            var rules = new RuleEngine();

            // Act
            int score = rules.CalculateRunScore(enemiesKilled: 2, bossesKilled: 1, goldCollected: 10, floorsCleared: 2, elapsedSeconds: 30.8f);
            int clampedZero = rules.CalculateRunScore(enemiesKilled: 0, bossesKilled: 0, goldCollected: 0, floorsCleared: 0, elapsedSeconds: 500.0f);

            // Assert
            Assert.AreEqual(2090, score);
            Assert.AreEqual(0, clampedZero);
        }

        [Test]
        public void ShouldTriggerVictoryAndGameOver_EnforceWinLossInvariants()
        {
            // Arrange (R-18 & R-19)
            var rules = new RuleEngine();
            var player = new RoguePlayer("Knight", 0, 0, 10, 4.0f, 50);

            // Act & Assert: Victory cần đủ Boss cuối chết + >= 3 Mảnh Pha Lê
            Assert.IsFalse(rules.ShouldTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 2));
            Assert.IsFalse(rules.ShouldTriggerVictory(finalBossDefeated: false, crystalShardsCollected: 3));
            Assert.IsTrue(rules.ShouldTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 3));

            Assert.IsFalse(rules.ShouldTriggerGameOver(player));
            player.TakeDamage(new ValueObjects.DamageInfo(10));
            Assert.IsTrue(rules.ShouldTriggerGameOver(player));
        }
    }
}
