using System;
using System.Collections.Generic;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Procedural dungeon generator using Binary Space Partition (BSP) for room placement
    /// and Minimum Spanning Tree (MST via Prim's algorithm) for corridor connectivity.
    /// Guarantees 100% reachability from the start room to the boss room.
    /// 
    /// Complexity: O(R log R) for R rooms; BFS validation O(V + E).
    /// </summary>
    public sealed class DungeonGenerator
    {
        private const int MinExtraEdgePercent = 15;

        private readonly Random _random;

        public DungeonGenerator(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Generates a complete dungeon floor with rooms connected by corridors.
        /// </summary>
        /// <param name="floorNumber">The floor level number.</param>
        /// <param name="width">Grid width in tiles.</param>
        /// <param name="height">Grid height in tiles.</param>
        /// <param name="maxBspDepth">Maximum BSP recursion depth (controls room count).</param>
        /// <returns>A fully connected <see cref="Floor"/> with start and exit positions.</returns>
        public Floor Generate(int floorNumber, int width, int height, int maxBspDepth = 4)
        {
            var floor = new Floor(floorNumber, width, height);
            var root = new BspNode(0, 0, width, height);

            root.Split(_random, 0, maxBspDepth);

            var leaves = new List<BspNode>();
            CollectLeaves(root, leaves);

            var rooms = new List<RoomNode>();
            int roomId = 0;
            foreach (BspNode leaf in leaves)
            {
                RoomNode room = leaf.CreateRoom(_random, roomId++);
                rooms.Add(room);
                floor.AddRoom(room);
            }

            if (rooms.Count < 2)
            {
                throw new InvalidOperationException("Dungeon generation requires at least 2 rooms.");
            }

            List<(int, int)> mstEdges = BuildMst(rooms);

            foreach ((int a, int b) in mstEdges)
            {
                CarveCorridor(floor, rooms[a].Center, rooms[b].Center);
            }

            int extraEdgeCount = Math.Max(1, rooms.Count * MinExtraEdgePercent / 100);
            AddExtraCorridors(floor, rooms, mstEdges, extraEdgeCount);

            AssignSpecialRooms(floor, rooms);

            if (!ValidateConnectivity(floor, rooms))
            {
                throw new InvalidOperationException("Dungeon connectivity validation failed: not all rooms are reachable.");
            }

            return floor;
        }

        private void CollectLeaves(BspNode node, List<BspNode> leaves)
        {
            if (node == null)
            {
                return;
            }

            if (node.IsLeaf)
            {
                leaves.Add(node);
                return;
            }

            CollectLeaves(node.Left, leaves);
            CollectLeaves(node.Right, leaves);
        }

        /// <summary>
        /// Builds a Minimum Spanning Tree using Prim's algorithm on room center distances.
        /// Guarantees every room is connected with minimal total corridor length.
        /// </summary>
        private List<(int, int)> BuildMst(List<RoomNode> rooms)
        {
            int n = rooms.Count;
            var inMst = new bool[n];
            var minCost = new int[n];
            var nearestNode = new int[n];
            var edges = new List<(int, int)>();

            for (int i = 0; i < n; i++)
            {
                minCost[i] = int.MaxValue;
                nearestNode[i] = -1;
            }

            inMst[0] = true;
            for (int i = 1; i < n; i++)
            {
                int dist = rooms[0].Center.ManhattanDistance(rooms[i].Center);
                minCost[i] = dist;
                nearestNode[i] = 0;
            }

            for (int added = 1; added < n; added++)
            {
                int best = -1;
                int bestCost = int.MaxValue;

                for (int i = 0; i < n; i++)
                {
                    if (!inMst[i] && minCost[i] < bestCost)
                    {
                        bestCost = minCost[i];
                        best = i;
                    }
                }

                if (best == -1)
                {
                    break;
                }

                inMst[best] = true;
                edges.Add((nearestNode[best], best));

                for (int i = 0; i < n; i++)
                {
                    if (!inMst[i])
                    {
                        int dist = rooms[best].Center.ManhattanDistance(rooms[i].Center);
                        if (dist < minCost[i])
                        {
                            minCost[i] = dist;
                            nearestNode[i] = best;
                        }
                    }
                }
            }

            return edges;
        }

        /// <summary>
        /// Adds ~15% extra corridor connections to create shortcuts and loops for interesting gameplay.
        /// </summary>
        private void AddExtraCorridors(Floor floor, List<RoomNode> rooms, List<(int, int)> existingEdges, int count)
        {
            var edgeSet = new HashSet<(int, int)>();
            foreach ((int a, int b) in existingEdges)
            {
                edgeSet.Add((Math.Min(a, b), Math.Max(a, b)));
            }

            int attempts = 0;
            int added = 0;
            while (added < count && attempts < count * 10)
            {
                attempts++;
                int a = _random.Next(rooms.Count);
                int b = _random.Next(rooms.Count);
                if (a == b) continue;

                var edge = (Math.Min(a, b), Math.Max(a, b));
                if (edgeSet.Contains(edge)) continue;

                edgeSet.Add(edge);
                CarveCorridor(floor, rooms[a].Center, rooms[b].Center);
                added++;
            }
        }

        /// <summary>
        /// Carves an L-shaped corridor between two grid positions.
        /// Randomly chooses horizontal-first or vertical-first path.
        /// </summary>
        internal void CarveCorridor(Floor floor, GridPos from, GridPos to)
        {
            int x = from.X;
            int y = from.Y;

            bool horizontalFirst = _random.NextDouble() < 0.5;

            if (horizontalFirst)
            {
                CarveHorizontal(floor, x, to.X, y);
                CarveVertical(floor, y, to.Y, to.X);
            }
            else
            {
                CarveVertical(floor, y, to.Y, x);
                CarveHorizontal(floor, x, to.X, to.Y);
            }
        }

        private void CarveHorizontal(Floor floor, int fromX, int toX, int y)
        {
            int minX = Math.Min(fromX, toX);
            int maxX = Math.Max(fromX, toX);
            for (int x = minX; x <= maxX; x++)
            {
                if (floor.IsInBounds(x, y))
                {
                    floor.SetTile(x, y, TileKind.Floor);
                }
            }
        }

        private void CarveVertical(Floor floor, int fromY, int toY, int x)
        {
            int minY = Math.Min(fromY, toY);
            int maxY = Math.Max(fromY, toY);
            for (int y = minY; y <= maxY; y++)
            {
                if (floor.IsInBounds(x, y))
                {
                    floor.SetTile(x, y, TileKind.Floor);
                }
            }
        }

        /// <summary>
        /// Assigns Start room (first) and Boss room (farthest from start) based on BFS distance.
        /// </summary>
        private void AssignSpecialRooms(Floor floor, List<RoomNode> rooms)
        {
            RoomNode startRoom = rooms[0];
            floor.SetStartPosition(startRoom.Center);

            RoomNode farthestRoom = rooms[0];
            int maxDist = 0;
            for (int i = 1; i < rooms.Count; i++)
            {
                int dist = startRoom.Center.ManhattanDistance(rooms[i].Center);
                if (dist > maxDist)
                {
                    maxDist = dist;
                    farthestRoom = rooms[i];
                }
            }

            floor.SetExitPosition(farthestRoom.Center);
        }

        /// <summary>
        /// Validates that all rooms are reachable from the start room using BFS flood fill
        /// on walkable tiles. Guarantees 100% connectivity and playability.
        /// Complexity: O(W * H).
        /// </summary>
        internal bool ValidateConnectivity(Floor floor, List<RoomNode> rooms)
        {
            if (rooms.Count == 0) return false;

            GridPos start = rooms[0].Center;
            var visited = new bool[floor.Width, floor.Height];
            var queue = new Queue<GridPos>();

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

            for (int i = 1; i < rooms.Count; i++)
            {
                GridPos center = rooms[i].Center;
                if (!visited[center.X, center.Y])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
