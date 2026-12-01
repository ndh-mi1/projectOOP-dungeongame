using System;
using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Loop;
using Game.Core.State;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using NUnit.Framework;

namespace Game.Core.Tests.Loop
{
    [TestFixture]
    public class PlayerCommandTests
    {
        [Test]
        public void MoveCommand_DiagonalDirection_NormalizesDisplacementVector()
        {
            // Arrange: Speed = 4.0f, dt = 0.5f => max displacement = 2.0f; diagonal (1, 1) -> 2 / sqrt(2) ~= 1.4142135f
            var player = new RoguePlayer("Knight", 5.0f, 5.0f, 120, 4.0f, 100);
            var tiles = new FakeTileQuery();
            var cmd = new MoveCommand(1.0f, 1.0f);

            // Act
            bool executed = cmd.Execute(player, tiles, 0.5f);

            // Assert
            float expectedCoord = 5.0f + (float)(2.0 / Math.Sqrt(2.0));
            Assert.IsTrue(executed);
            Assert.AreEqual(expectedCoord, player.PositionX, 0.001f);
            Assert.AreEqual(expectedCoord, player.PositionY, 0.001f);
        }

        [Test]
        public void MoveCommand_HighVelocityTowardThinWall_BlocksTunnelingViaSweptAABB()
        {
            // Arrange (R-07): Tường 1 ô tại X=3 ([3.0, 4.0]), player ở tâm (2.0, 2.5), hộp 0.70 (MaxX=2.35), lao phải 10 ô
            var player = new RoguePlayer("Knight", 2.0f, 2.5f, 120, 20.0f, 100);
            var tiles = new FakeTileQuery();
            tiles.Block(3, 2);
            var cmd = new MoveCommand(1.0f, 0.0f, colliderSize: 0.70f);

            // Act
            bool executed = cmd.Execute(player, tiles, 0.5f);

            // Assert: Không bao giờ vượt qua x=3.0 (tâm tối đa <= 3.0 - 0.35 = 2.65)
            Assert.IsTrue(executed);
            Assert.LessOrEqual(player.PositionX, 2.65f + 0.002f);
            Assert.Greater(player.PositionX, 2.0f);
        }

        [Test]
        public void MoveCommand_WhenPlayerStunned_ReturnsFalseAndDoesNotMove()
        {
            // Arrange
            var player = new RoguePlayer("Knight", 4.0f, 4.0f, 120, 4.0f, 100);
            player.ApplyStun(1.0f);
            var tiles = new FakeTileQuery();
            var cmd = new MoveCommand(1.0f, 0.0f);

            // Act
            bool executed = cmd.Execute(player, tiles, 0.5f);

            // Assert
            Assert.IsFalse(executed);
            Assert.AreEqual(4.0f, player.PositionX);
            Assert.AreEqual(4.0f, player.PositionY);
        }

        [Test]
        public void AttackCommand_IdleVsStunned_RespectsStateMachineGuard()
        {
            // Arrange
            var player = new RoguePlayer("Knight", 0.0f, 0.0f, 120, 4.0f, 100);
            var tiles = new FakeTileQuery();
            var cmd = new AttackCommand();

            // Act 1 (Idle -> Attack)
            bool okIdle = cmd.Execute(player, tiles, 0.016f);

            // Assert 1
            Assert.IsTrue(okIdle);
            Assert.IsInstanceOf<AttackState>(player.StateMachine.CurrentState);

            // Arrange 2 (Stunned blocks Attack)
            player.ApplyStun(1.0f);

            // Act 2
            bool blockedStunned = cmd.Execute(player, tiles, 0.016f);

            // Assert 2
            Assert.IsFalse(blockedStunned);
            Assert.IsInstanceOf<StunnedState>(player.StateMachine.CurrentState);
        }

        [Test]
        public void DashCommand_ValidDash_MovesFasterActivatesIFramesAndStopsAtWall()
        {
            // Arrange (R-02 & R-07): Tường tại X=5 ([5.0, 6.0]), Speed=4, Dash x2.5 -> vel=5.0 trong 0.5s
            var player = new RoguePlayer("Mage", 2.0f, 2.5f, 80, 4.0f, 120);
            var tiles = new FakeTileQuery();
            tiles.Block(5, 2);
            var cmd = new DashCommand(1.0f, 0.0f);

            // Act
            bool dashed = cmd.Execute(player, tiles, 0.5f);

            // Assert
            Assert.IsTrue(dashed);
            Assert.LessOrEqual(player.PositionX, 4.65f + 0.002f);
            Assert.IsFalse(player.StateMachine.CanTakeDamage);
            Assert.IsInstanceOf<HurtState>(player.StateMachine.CurrentState);
        }
    }
}
