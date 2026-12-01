using System;
using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using NUnit.Framework;

namespace Game.Core.Tests.Entities
{
    [TestFixture]
    public class BossAndMimicEnemyTests
    {
        [Test]
        public void BossEnemy_DamageThresholds_TransitionsPhasesSwapsAIAndEnragesOnce()
        {
            // Arrange (PCU 4/7/8): MaxHP = 100, speed = 2.0f, P2 <= 60 HP, P3 <= 30 HP
            var aiPhase1 = new ChaseAI();
            var aiPhase2 = new SlamAI();
            var aiPhase3 = new ChargeAI();
            var boss = new BossEnemy(
                "Orc Chieftain",
                "orc_chieftain",
                5.0f,
                5.0f,
                100,
                2.0f,
                500,
                aiPhase1,
                aiPhase2,
                aiPhase3);

            int transitionsObserved = 0;
            boss.PhaseChanged += (prev, next) => transitionsObserved++;

            Assert.AreEqual(1, boss.CurrentPhase);
            Assert.AreSame(aiPhase1, boss.CurrentAI);

            // Act 1: Hạ máu xuống đúng 60 HP (60%) -> Pha 2 + đổi sang SlamAI
            boss.TakeDamage(new DamageInfo(40));

            Assert.AreEqual(2, boss.CurrentPhase);
            Assert.AreSame(aiPhase2, boss.CurrentAI);
            Assert.IsFalse(boss.IsEnraged);
            Assert.AreEqual(2.0f, boss.BaseSpeed, 0.001f);

            // Act 2: Hạ máu xuống 30 HP (30%) -> Pha 3 + ChargeAI + tăng tốc 1.5x (3.0f)
            boss.TakeDamage(new DamageInfo(30));

            Assert.AreEqual(3, boss.CurrentPhase);
            Assert.AreSame(aiPhase3, boss.CurrentAI);
            Assert.IsTrue(boss.IsEnraged);
            Assert.AreEqual(3.0f, boss.BaseSpeed, 0.001f);

            // Act 3: Nhận thêm sát thương khi vẫn ở Pha 3 -> không được nhân BaseSpeed thêm lần nữa
            boss.TakeDamage(new DamageInfo(10));

            Assert.AreEqual(3, boss.CurrentPhase);
            Assert.AreEqual(3.0f, boss.BaseSpeed, 0.001f);
            Assert.AreEqual(2, transitionsObserved);
        }

        [Test]
        public void BossEnemy_InvalidThresholds_ThrowsArgumentOutOfRangeException()
        {
            // Arrange & Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new BossEnemy(
                    Guid.NewGuid(),
                    "Boss",
                    "dark_knight_boss",
                    0,
                    0,
                    100,
                    2.0f,
                    500,
                    new ChaseAI(),
                    phase2Threshold: 0.40f,
                    phase3Threshold: 0.50f));
        }

        [Test]
        public void MimicEnemy_RemainsDisguisedOutsideRadius_AwakensInsideRadiusWithOneTimeCrit()
        {
            // Arrange: Mimic tại (5, 5), TriggerRadius = 1.5f
            var tiles = new FakeTileQuery();
            var mimic = new MimicEnemy("Mimic Chest", "mimic", 5.0f, 5.0f, 90, 3.0f, 150, new ChaseAI());
            var farPlayer = new RoguePlayer("Knight", 10.0f, 5.0f, 100, 4.0f, 50);

            // Act 1: Người chơi ở xa (5.0 >= 1.5) -> Mimic đứng im ngụy trang
            mimic.PerformAITurn(farPlayer, tiles, 0.5f);

            // Assert 1
            Assert.IsTrue(mimic.IsDisguised);
            Assert.AreEqual(5.0f, mimic.PositionX);
            Assert.IsFalse(mimic.ConsumeAmbushCrit());

            // Act 2: Người chơi tiến vào (5.5, 5.5) -> khoảng cách ~0.707 < 1.5f => thức tỉnh
            var nearPlayer = new RoguePlayer("Knight", 5.5f, 5.5f, 100, 4.0f, 50);
            mimic.PerformAITurn(nearPlayer, tiles, 0.1f);

            // Assert 2
            Assert.IsFalse(mimic.IsDisguised);
            Assert.IsTrue(mimic.ConsumeAmbushCrit());
            Assert.IsFalse(mimic.ConsumeAmbushCrit());
        }

        [Test]
        public void MimicEnemy_InteractOrAttackWhileDisguised_AwakensImmediately()
        {
            // Arrange
            var mimicA = new MimicEnemy("Mimic Gold", "mimic_gold", 2.0f, 2.0f, 90, 3.0f, 200, new ChaseAI());
            var mimicB = new MimicEnemy("Mimic", "mimic", 3.0f, 3.0f, 90, 3.0f, 150, new ChaseAI());

            // Act
            bool interacted = mimicA.Interact();
            mimicB.TakeDamage(new DamageInfo(15));

            // Assert
            Assert.IsTrue(interacted);
            Assert.IsFalse(mimicA.IsDisguised);
            Assert.IsFalse(mimicB.IsDisguised);
            Assert.AreEqual(75, mimicB.CurrentHealth);
        }
    }
}
