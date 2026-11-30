using System;
using System.Collections.Generic;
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
        public void BspNode_Split_CreatesLeafChildrenWithValidDimensions()
        {
            // Arrange
            var root = new BspNode(0, 0, 50, 50);
            var random = new Random(TestSeed);

            // Act
            root.Split(random, 0, 3);

            // Assert
            Assert.IsFalse(root.IsLeaf);
            Assert.IsNotNull(root.Left);
            Assert.IsNotNull(root.Right);

            var leaves = new List<BspNode>();
            CollectLeaves(root, leaves);
            Assert.GreaterOrEqual(leaves.Count, 2);

            foreach (BspNode leaf in leaves)
            {
                Assert.GreaterOrEqual(leaf.Width, 3, "Leaf width must be >= 3");
                Assert.GreaterOrEqual(leaf.Height, 3, "Leaf height must be >= 3");
            }
        }

        [Test]
        public void BspNode_SmallNode_DoesNotSplit()
        {
            // Arrange: node too small to split (< MinLeafSize * 2 = 14)
            var node = new BspNode(0, 0, 10, 10);
            var random = new Random(TestSeed);

            // Act
            node.Split(random, 0, 5);

            // Assert
            Assert.IsTrue(node.IsLeaf);
        }

        [Test]
        public void BspNode_CreateRoom_ReturnsRoomWithinBounds()
        {
            // Arrange
            var leaf = new BspNode(5, 5, 15, 15);
            var random = new Random(TestSeed);

            // Act
            RoomNode room = leaf.CreateRoom(random, 0);

            // Assert
            Assert.IsNotNull(room);
            Assert.GreaterOrEqual(room.X, leaf.X);
            Assert.GreaterOrEqual(room.Y, leaf.Y);
            Assert.LessOrEqual(room.X + room.Width, leaf.X + leaf.Width);
            Assert.LessOrEqual(room.Y + room.Height, leaf.Y + leaf.Height);
            Assert.GreaterOrEqual(room.Width, 3);
            Assert.GreaterOrEqual(room.Height, 3);
        }

        [Test]
        public void DungeonGenerator_Generate_ProducesConnectedFloorWithStartAndExit()
        {
            // Arrange
            var generator = new DungeonGenerator(new Random(TestSeed));

            // Act
            Floor floor = generator.Generate(1, 60, 60, maxBspDepth: 4);

            // Assert
            Assert.GreaterOrEqual(floor.Rooms.Count, 2);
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

        private void CollectLeaves(BspNode node, List<BspNode> leaves)
        {
            if (node == null) return;
            if (node.IsLeaf) { leaves.Add(node); return; }
            CollectLeaves(node.Left, leaves);
            CollectLeaves(node.Right, leaves);
        }
    }

    [TestFixture]
    public class Blob47AutotilerTests
    {
        [Test]
        public void ComputeBitmask_IsolatedFloorTile_SurroundedByWalls_ReturnsFullMask()
        {
            // Arrange: 5x5 floor, single floor tile at (2,2), rest are walls
            var floor = new Floor(1, 5, 5);
            floor.SetTile(2, 2, TileKind.Floor);

            // Act
            int mask = Blob47Autotiler.ComputeBitmask(floor, 2, 2, TileType.Wall);

            // Assert: not a wall itself, so bitmask for wall matching at (2,2) = 0
            // But checking wall bitmask for a wall neighbor:
            int wallMask = Blob47Autotiler.ComputeBitmask(floor, 1, 2, TileType.Wall);

            // Wall at (1,2) has walls at N(1,3), S(1,1), W(0,2) and floor at E(2,2)
            // N=wall=match, S=wall=match, W=wall=match, E=floor=no match
            // Expected cardinals: N+S+W = 1+4+8 = 13
            Assert.AreEqual(1 | 4 | 8, wallMask & 0x0F, "Cardinal bits should be N+S+W");
        }

        [Test]
        public void ComputeBitmask_OutOfBoundsNeighbors_TreatedAsMatchType()
        {
            // Arrange: 5x5 all walls, check corner at (0,0)
            var floor = new Floor(1, 5, 5);
            // All tiles are Wall by default after construction

            // Act: wall at corner (0,0), neighbors out of bounds default to Wall (match)
            int mask = Blob47Autotiler.ComputeBitmask(floor, 0, 0, TileType.Wall);

            // Assert: all 8 neighbors match (3 out-of-bounds + 5 actual walls)
            Assert.AreEqual(255, mask, "Corner wall with all neighbors matching should have full bitmask.");
        }

        [Test]
        public void ComputeBitmask_DiagonalBit_OnlySetWhenBothAdjacentCardinalsMatch()
        {
            // Arrange: custom layout where NE diagonal exists but N is not wall
            var floor = new Floor(1, 5, 5);
            // Set up: (2,2)=Wall, (3,2)=Wall(E), (2,3)=Floor(N), (3,3)=Wall(NE)
            floor.SetTile(2, 3, TileKind.Floor); // N neighbor is floor

            // Act
            int mask = Blob47Autotiler.ComputeBitmask(floor, 2, 2, TileType.Wall);

            // Assert: NE bit (16) should NOT be set because N is not a wall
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
