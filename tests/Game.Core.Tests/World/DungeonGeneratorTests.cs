using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Entities;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public class DungeonGeneratorTests
    {
        private const int TestSeed = 42;

        [Test]
        public void Generate_ProducesUniformSquareRoomsWithStartAndBossRoom()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(TestSeed));

            // Act
            Floor floor = generator.Generate(1, 50, 50, maxBspDepth: 4);

            // Assert: 3x3 = 9 rooms, all identical squares
            Assert.AreEqual(9, floor.Rooms.Count);
            int expectedSize = floor.Rooms[0].Width;
            Assert.GreaterOrEqual(expectedSize, 5);

            bool hasBossRoom = false;
            foreach (RoomNode room in floor.Rooms)
            {
                Assert.AreEqual(expectedSize, room.Width, "Every room must share identical square width.");
                Assert.AreEqual(expectedSize, room.Height, "Every room must be a square (Width == Height).");
                if (room.Type == RoomType.Boss) hasBossRoom = true;
            }

            Assert.AreEqual(RoomType.Start, floor.Rooms[0].Type);
            Assert.AreEqual(RoomState.Cleared, floor.Rooms[0].State);
            Assert.IsTrue(hasBossRoom, "Farthest room must be marked as RoomType.Boss.");
        }

        [Test]
        public void Generate_PlacesWalkableDoorsAtCorridorEntrances()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(TestSeed));

            // Act
            Floor floor = generator.Generate(1, 48, 48, maxBspDepth: 3);

            // Assert: at least one Door tile exists and is walkable
            int doorCount = 0;
            for (int x = 0; x < floor.Width; x++)
            {
                for (int y = 0; y < floor.Height; y++)
                {
                    if (floor.GetTile(x, y).Type == TileType.Door)
                    {
                        doorCount++;
                        Assert.IsTrue(floor.IsWalkable(x, y));
                    }
                }
            }

            Assert.GreaterOrEqual(doorCount, 6, "Rooms must be joined by 3-tile wide doors.");
        }

        [Test]
        public void DungeonGenerator_Generate_ProducesConnectedFloorWithStartAndExit()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(TestSeed));

            // Act
            Floor floor = generator.Generate(1, 60, 60, maxBspDepth: 4);

            // Assert
            Assert.GreaterOrEqual(floor.Rooms.Count, 4);
            Assert.IsTrue(floor.IsWalkable(floor.StartPosition.X, floor.StartPosition.Y),
                "Start position must be walkable.");
            Assert.IsTrue(floor.IsWalkable(floor.ExitPosition.X, floor.ExitPosition.Y),
                "Exit position must be walkable.");
            Assert.AreNotEqual(floor.StartPosition, floor.ExitPosition,
                "Start and exit must be different rooms.");
        }

        [Test]
        public void DungeonGenerator_DeterministicSeed_ProducesSameFloor()
        {
            // Arrange
            var gen1 = new DungeonGenerator(new Random(TestSeed));
            var gen2 = new DungeonGenerator(new Random(TestSeed));

            // Act
            Floor floor1 = gen1.Generate(1, 50, 50, 3);
            Floor floor2 = gen2.Generate(1, 50, 50, 3);

            // Assert
            Assert.AreEqual(floor1.Rooms.Count, floor2.Rooms.Count);
            Assert.AreEqual(floor1.StartPosition, floor2.StartPosition);
            Assert.AreEqual(floor1.ExitPosition, floor2.ExitPosition);

            for (int x = 0; x < floor1.Width; x++)
            {
                for (int y = 0; y < floor1.Height; y++)
                {
                    Assert.AreEqual(floor1.GetTile(x, y).Type, floor2.GetTile(x, y).Type,
                        $"Tile mismatch at ({x},{y})");
                }
            }
        }

        [Test]
        public void DungeonGenerator_AllRoomsReachableFromStart_ValidatesBFS()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(12345));

            // Act
            Floor floor = generator.Generate(1, 80, 80, maxBspDepth: 5);

            // Assert: BFS from start reaches all room centers
            var visited = new bool[floor.Width, floor.Height];
            var queue = new Queue<GridPos>();
            GridPos start = floor.StartPosition;

            visited[start.X, start.Y] = true;
            queue.Enqueue(start);

            while (queue.Count > 0)
            {
                GridPos current = queue.Dequeue();
                foreach (GridPos dir in GridPos.CardinalDirections)
                {
                    GridPos next = current + dir;
                    if (next.X >= 0 && next.X < floor.Width &&
                        next.Y >= 0 && next.Y < floor.Height &&
                        !visited[next.X, next.Y] &&
                        floor.IsWalkable(next.X, next.Y))
                    {
                        visited[next.X, next.Y] = true;
                        queue.Enqueue(next);
                    }
                }
            }

            foreach (RoomNode room in floor.Rooms)
            {
                Assert.IsTrue(visited[room.Center.X, room.Center.Y],
                    $"Room {room.Id} at center ({room.Center.X},{room.Center.Y}) is unreachable from start!");
            }
        }

        [Test]
        public void TileKind_ElementalObstacles_ApplyDamageAndTV1StatusEffects()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            var effects = new StatusEffectManager(player);

            // Act: step on Fire, Poison, Ice, Trap
            TileKind.Fire.OnStep(player, effects);
            TileKind.Poison.OnStep(player, effects);
            TileKind.Ice.OnStep(player, effects);
            TileKind.Trap.OnStep(player, effects);

            // Assert: 8 (Fire) + 6 (Poison) + 4 (Ice) + 10 (Trap) = 28 damage, all 3 status effects applied
            Assert.AreEqual(72, player.CurrentHealth);
            Assert.IsTrue(effects.HasEffect(StatusEffectType.Burn));
            Assert.IsTrue(effects.HasEffect(StatusEffectType.Poison));
            Assert.IsTrue(effects.HasEffect(StatusEffectType.Freeze));
            Assert.IsFalse(TileKind.LockedDoor.IsWalkable);
            Assert.IsTrue(TileKind.LockedDoor.IsOpaque);
        }
    }

    [TestFixture]
    public class Blob47AutotilerTests
    {
        [Test]
        public void ComputeBitmask_IsolatedFloorTile_SurroundedByWalls_ReturnsFullMask()
        {
            // Arrange
            var floor = new Floor(1, 5, 5);
            floor.SetTile(2, 2, TileKind.Floor);

            // Act
            int wallMask = Blob47Autotiler.ComputeBitmask(floor, 1, 2, TileType.Wall);

            // Assert: N+S+W = 1+4+8 = 13
            Assert.AreEqual(1 | 4 | 8, wallMask & 0x0F, "Cardinal bits should be N+S+W");
        }

        [Test]
        public void ComputeBitmask_OutOfBoundsNeighbors_TreatedAsMatchType()
        {
            // Arrange
            var floor = new Floor(1, 5, 5);

            // Act
            int mask = Blob47Autotiler.ComputeBitmask(floor, 0, 0, TileType.Wall);

            // Assert
            Assert.AreEqual(255, mask, "Corner wall with all neighbors matching should have full bitmask.");
        }

        [Test]
        public void ComputeBitmask_DiagonalBit_OnlySetWhenBothAdjacentCardinalsMatch()
        {
            // Arrange
            var floor = new Floor(1, 5, 5);
            floor.SetTile(2, 3, TileKind.Floor);

            // Act
            int mask = Blob47Autotiler.ComputeBitmask(floor, 2, 2, TileType.Wall);

            // Assert
            Assert.AreEqual(0, mask & 16, "NE diagonal bit must not be set when N cardinal is not matching.");
        }

        [Test]
        public void ComputeBitmaskMap_ReturnsCorrectDimensions()
        {
            // Arrange
            var floor = new Floor(1, 10, 8);

            // Act
            int[,] map = Blob47Autotiler.ComputeBitmaskMap(floor);

            // Assert
            Assert.AreEqual(10, map.GetLength(0));
            Assert.AreEqual(8, map.GetLength(1));
        }

        [Test]
        public void BitmaskToSpriteIndex_InvalidValue_ThrowsException()
        {
            // Arrange, Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => Blob47Autotiler.BitmaskToSpriteIndex(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Blob47Autotiler.BitmaskToSpriteIndex(256));
        }
    }
}
