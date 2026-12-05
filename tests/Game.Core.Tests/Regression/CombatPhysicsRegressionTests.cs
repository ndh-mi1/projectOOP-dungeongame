using System;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.Physics;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Core.Tests.Fakes;
using NUnit.Framework;

namespace Game.Core.Tests.Regression
{
    /// <summary>
    /// Regression test suite locking critical invariants and recorded Bug Log items (W5.5 / Checklist 5.2).
    /// Every test corresponds to a concrete Bug ID (BUG-01 .. BUG-06) in docs/test/bug_log.md.
    /// </summary>
    [TestFixture]
    public sealed class CombatPhysicsRegressionTests
    {
        [Test]
        public void BUG01_HighVelocityDash_DoesNotTunnelThroughSingleTileWall()
        {
            // Arrange — thin 1-tile vertical wall at x = 5 separating two open rooms
            var floor = new Floor(floorNumber: 1, width: 12, height: 8);
            floor.CarveRect(1, 1, 10, 6, TileKind.Floor);
            for (int y = 0; y < floor.Height; y++)
            {
                floor.SetTile(5, y, TileKind.Wall);
            }

            var player = new RoguePlayer("Hero", 4.4f, 3.5f, maxHealth: 100, baseSpeed: 40.0f, maxMana: 50);
            var dash = new DashCommand(directionX: 1.0f, directionY: 0.0f, dashSpeedMultiplier: 3.0f);

            // Act — attempt to dash 120 * 0.05 = 6.0 tiles in a single step through the 1-tile wall
            dash.Execute(player, floor, deltaTime: 0.05f);

            // Assert — Swept AABB must clamp player strictly before x = 5.0
            Assert.That(player.PositionX, Is.LessThan(5.0f), "High-velocity dash must never tunnel past a 1-tile wall.");
            int cellX = (int)Math.Floor(player.PositionX);
            Assert.That(floor.IsWalkable(cellX, (int)Math.Floor(player.PositionY)), Is.True);
        }

        [Test]
        public void BUG02_DeadActor_CannotBeHealedOrPerformAttack()
        {
            // Arrange
            var player = new RoguePlayer("Hero", 2.0f, 2.0f, maxHealth: 50, baseSpeed: 5.0f, maxMana: 50);
            player.TakeDamage(new DamageInfo(100, DamageType.Physical, isCritical: false));

            // Act
            player.Heal(50);
            bool attackSucceeded = player.TryPerformAttack();

            // Assert
            Assert.That(player.IsDead, Is.True);
            Assert.That(player.CurrentHealth, Is.EqualTo(0), "Dead actor must never be resurrected by Heal.");
            Assert.That(attackSucceeded, Is.False, "DeadState is terminal and must reject Attack transitions.");
        }

        [Test]
        public void BUG03_BossEnrageSpeedMultiplier_AppliesExactlyOnceAtPhase3()
        {
            // Arrange
            var boss = new BossEnemy(
                Guid.NewGuid(),
                "Dark Knight",
                "dark_knight_boss",
                initialX: 5.0f,
                initialY: 5.0f,
                maxHealth: 100,
                baseSpeed: 4.0f,
                experienceReward: 200,
                phase1AI: new ChaseAI(),
                enrageSpeedMultiplier: 1.5f);

            // Act — drop below 30% HP in multiple hits (25 HP then 10 HP)
            boss.TakeDamage(new DamageInfo(75, DamageType.Fire, false));
            float speedAfterFirstEnrageHit = boss.BaseSpeed;
            boss.TakeDamage(new DamageInfo(15, DamageType.Fire, false));
            float speedAfterSecondEnrageHit = boss.BaseSpeed;

            // Assert — speed multiplied once (4.0 * 1.5 = 6.0), never compounded to 9.0
            Assert.That(boss.CurrentPhase, Is.EqualTo(3));
            Assert.That(boss.IsEnraged, Is.True);
            Assert.That(speedAfterFirstEnrageHit, Is.EqualTo(6.0f).Within(0.001f));
            Assert.That(speedAfterSecondEnrageHit, Is.EqualTo(6.0f).Within(0.001f));
        }

        [Test]
        public void BUG04_GameLoop_PausedState_BlocksBothStepAndVictory()
        {
            // Arrange
            var floor = new Floor(floorNumber: 1, width: 10, height: 10);
            floor.CarveRect(1, 1, 8, 8, TileKind.Floor);
            var player = new RoguePlayer("Hero", 3.5f, 3.5f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            var input = new FakeInputProvider();
            input.Enqueue(new MoveCommand(1.0f, 0.0f));
            var eventBus = new GameEventBus();
            var ruleEngine = new RuleEngine();

            using (var loop = new GameLoop(player, floor, input, eventBus, ruleEngine))
            {
                loop.Start();
                loop.Pause();

                // Act
                int ticksWhilePaused = loop.Step(0.10f);
                bool victoryWhilePaused = loop.TryTriggerVictory(finalBossDefeated: true, crystalShardsCollected: 3);

                // Assert
                Assert.That(ticksWhilePaused, Is.EqualTo(0));
                Assert.That(victoryWhilePaused, Is.False);
                Assert.That(loop.LifecycleState, Is.EqualTo(GameLifecycleState.Paused));
            }
        }

        [Test]
        public void BUG05_GameLoop_DisposedRun_DoesNotDoubleCountEnemyKillsAcrossRestarts()
        {
            // Arrange
            var floor = new Floor(floorNumber: 1, width: 10, height: 10);
            floor.CarveRect(1, 1, 8, 8, TileKind.Floor);
            var eventBus = new GameEventBus();
            var ruleEngine = new RuleEngine();

            // Simulate 5 consecutive dungeon restarts sharing the same EventBus
            for (int run = 0; run < 5; run++)
            {
                var oldPlayer = new RoguePlayer($"Hero_{run}", 3.5f, 3.5f, 100, 5.0f, 50);
                using (var oldLoop = new GameLoop(oldPlayer, floor, new FakeInputProvider(), eventBus, ruleEngine))
                {
                    oldLoop.Start();
                }
            }

            var activePlayer = new RoguePlayer("ActiveHero", 3.5f, 3.5f, 100, 5.0f, 50);
            using (var activeLoop = new GameLoop(activePlayer, floor, new FakeInputProvider(), eventBus, ruleEngine))
            {
                activeLoop.Start();

                // Act — publish 1 kill event after 5 disposed loops
                eventBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "slime", new GridPos(4, 4), 20));

                // Assert — active loop receives exactly 1 kill and disposed loops do not leak/interfere
                Assert.That(activeLoop.EnemiesKilled, Is.EqualTo(1));
            }
        }

        [Test]
        public void BUG06_CombatResolver_MinimumDamageIsAlwaysOne_WhenArmorExceedsRawDamage()
        {
            // Arrange
            var resolver = new CombatResolver();

            // Act — Rule R-01: rawDamage > 0 with massive armor must still deal >= 1 damage
            int actualDamage = resolver.CalculateDamage(rawDamage: 5, armorValue: 999, isCritical: false);

            // Assert
            Assert.That(actualDamage, Is.EqualTo(1), "Rule R-01 requires minimum 1 damage when rawDamage > 0.");
        }

        [Test]
        public void BUG07_EnemyPerformAITurn_UsesSweptAABB_AndNeverEntersWallTile()
        {
            // Arrange — narrow 1-tile corridor surrounded by walls
            var floor = new Floor(floorNumber: 1, width: 10, height: 10);
            floor.CarveRect(2, 5, 6, 1, TileKind.Floor);
            floor.CarveRect(7, 2, 1, 4, TileKind.Floor);

            var player = new RoguePlayer("Hero", 7.5f, 2.5f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            var enemy = new Enemy(
                Guid.NewGuid(),
                "Corridor Slime",
                "slime",
                initialX: 2.5f,
                initialY: 5.5f,
                maxHealth: 40,
                baseSpeed: 6.0f,
                experienceReward: 20,
                initialAI: new ChaseAI());

            // Act — run 120 AI ticks around the L-corner
            for (int i = 0; i < 120; i++)
            {
                enemy.PerformAITurn(player, floor, GameLoop.FixedDeltaTime);

                // Assert every single tick stays strictly on walkable floor
                int cx = (int)Math.Floor(enemy.PositionX);
                int cy = (int)Math.Floor(enemy.PositionY);
                Assert.That(floor.IsWalkable(cx, cy), Is.True, $"Enemy entered wall at ({cx}, {cy}) on tick {i}.");
            }
        }
    }
}
