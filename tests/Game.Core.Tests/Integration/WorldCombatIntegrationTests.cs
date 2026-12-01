using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.Physics;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Core.Tests.Fakes;
using NUnit.Framework;

namespace Game.Core.Tests.Integration
{
    /// <summary>
    /// Cross-module integration tests verifying TV1 (Pathfinder, Swept AABB, GameLoop, AI, Combat)
    /// operating directly on TV2's real <see cref="DungeonGenerator"/> and <see cref="Floor"/> (<see cref="ITileQuery"/>).
    /// Directly evidences Checklist 5.2 (TV1 <-> TV2 integration).
    /// </summary>
    [TestFixture]
    public sealed class WorldCombatIntegrationTests
    {
        [Test]
        public void Pathfinder_FindsWalkableRoute_FromStartToExit_OnGeneratedFloor()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(20261201));
            Floor floor = generator.Generate(floorNumber: 1, width: 48, height: 48, maxBspDepth: 3);

            // Act
            IReadOnlyList<GridPos> path = Pathfinder.FindPath(floor.StartPosition, floor.ExitPosition, floor, maxSearchNodes: 5000);

            // Assert
            Assert.That(path, Is.Not.Empty, "A* must find a valid path between Start and Exit on any generated floor.");
            Assert.That(path[0], Is.EqualTo(floor.StartPosition));
            Assert.That(path[path.Count - 1], Is.EqualTo(floor.ExitPosition));

            foreach (GridPos cell in path)
            {
                Assert.That(floor.IsWalkable(cell.X, cell.Y), Is.True, $"Path cell {cell} must be walkable.");
            }
        }

        [Test]
        public void GameLoop_WithRealFloor_BlocksPlayerSweptMovement_AtRoomWall()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(42));
            Floor floor = generator.Generate(floorNumber: 1, width: 40, height: 40, maxBspDepth: 3);
            GridPos start = floor.StartPosition;

            var player = new RoguePlayer("Hero", start.X + 0.5f, start.Y + 0.5f, maxHealth: 100, baseSpeed: 10.0f, maxMana: 50);
            var input = new FakeInputProvider();
            input.Enqueue(new MoveCommand(directionX: 1.0f, directionY: 0.0f));
            var eventBus = new GameEventBus();
            var ruleEngine = new RuleEngine();

            using (var loop = new GameLoop(player, floor, input, eventBus, ruleEngine))
            {
                loop.Start();

                // Act — push continuously right for 2 seconds; Swept AABB must keep player on walkable tiles
                for (int i = 0; i < 120; i++)
                {
                    input.Enqueue(new MoveCommand(directionX: 1.0f, directionY: 0.0f));
                    loop.Step(GameLoop.FixedDeltaTime);
                }

                // Assert
                int cellX = (int)Math.Floor(player.PositionX);
                int cellY = (int)Math.Floor(player.PositionY);
                Assert.That(floor.IsInBounds(cellX, cellY), Is.True);
                Assert.That(floor.IsWalkable(cellX, cellY), Is.True, "Swept AABB must prevent player from tunneling into a wall.");
            }
        }

        [Test]
        public void GameLoop_EnemyChaseAI_NavigatesRealFloor_AndEmitsKillEvent()
        {
            // Arrange
            var floor = new Floor(floorNumber: 1, width: 16, height: 16);
            var room = new RoomNode(id: 0, x: 2, y: 2, width: 10, height: 10, type: RoomType.Normal);
            floor.AddRoom(room);
            floor.SetStartPosition(new GridPos(3, 5));
            floor.SetExitPosition(new GridPos(10, 5));

            var eventBus = new GameEventBus();
            var player = new RoguePlayer("Hero", 3.5f, 5.5f, maxHealth: 100, baseSpeed: 5.0f, maxMana: 50);
            var slime = new Enemy(
                Guid.NewGuid(),
                "Crystal Slime",
                "slime",
                initialX: 9.5f,
                initialY: 5.5f,
                maxHealth: 30,
                baseSpeed: 4.0f,
                experienceReward: 25,
                initialAI: new ChaseAI(),
                eventBus: eventBus);

            var input = new FakeInputProvider();
            var ruleEngine = new RuleEngine();
            float initialDistance = Math.Abs(slime.PositionX - player.PositionX);

            using (var loop = new GameLoop(player, floor, input, eventBus, ruleEngine))
            {
                loop.AddEnemy(slime);
                loop.Start();

                // Act — simulate 30 ticks (0.5s) of AI chasing across TV2 Floor
                for (int i = 0; i < 30; i++)
                {
                    loop.Step(GameLoop.FixedDeltaTime);
                }

                float afterMoveDistance = Math.Abs(slime.PositionX - player.PositionX);

                // Kill enemy and verify EventBus -> GameLoop telemetry
                slime.TakeDamage(new DamageInfo(50, DamageType.Physical, isCritical: false));

                // Assert
                Assert.That(afterMoveDistance, Is.LessThan(initialDistance), "ChaseAI should close distance on real Floor.");
                Assert.That(slime.IsDead, Is.True);
                Assert.That(loop.EnemiesKilled, Is.EqualTo(1));
            }
        }

        [Test]
        public void LineOfSight_RespectsOpaqueWall_OnRealFloor()
        {
            // Arrange
            var floor = new Floor(floorNumber: 1, width: 12, height: 12);
            floor.CarveRect(1, 1, 10, 10, TileKind.Floor);
            floor.SetTile(5, 5, TileKind.Wall);

            // Act
            bool blocked = LineOfSight.HasLineOfSight(new GridPos(2, 5), new GridPos(8, 5), floor);
            bool clear = LineOfSight.HasLineOfSight(new GridPos(2, 3), new GridPos(8, 3), floor);

            // Assert
            Assert.That(blocked, Is.False, "Wall tile on Floor must block Bresenham LOS.");
            Assert.That(clear, Is.True, "Open Floor corridor must allow Bresenham LOS.");
        }

        [Test]
        public void Blob47Autotiler_ProducesValidTileIndices_ForGeneratedFloor()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(99));
            Floor floor = generator.Generate(floorNumber: 1, width: 32, height: 32, maxBspDepth: 3);

            // Act
            int[,] masks = Blob47Autotiler.ComputeBitmaskMap(floor);

            // Assert
            Assert.That(masks.GetLength(0), Is.EqualTo(floor.Width));
            Assert.That(masks.GetLength(1), Is.EqualTo(floor.Height));

            for (int x = 0; x < floor.Width; x++)
            {
                for (int y = 0; y < floor.Height; y++)
                {
                    Assert.That(masks[x, y], Is.InRange(0, 255));
                }
            }
        }
    }
}
