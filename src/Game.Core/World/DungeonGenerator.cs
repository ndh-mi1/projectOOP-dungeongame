using System;
using System.Collections.Generic;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Procedural Soul-Knight-style dungeon generator that divides the floor into uniform square rooms
    /// arranged on a regular grid (2x2, 3x3, or 4x4) connected by 3-tile wide corridors with lockable doors
    /// via Prim's Minimum Spanning Tree (MST) and validated with BFS connectivity.
    ///
    /// Complexity: O(R log R) for R rooms; BFS validation O(W * H).
    /// </summary>
    public sealed class DungeonGenerator
    {
        private const int MinExtraEdgePercent = 15;
        private const int CorridorGap = 3;
        private const int CorridorHalfWidth = 1; // 3 tiles wide (-1, 0, +1)

        private readonly Random _random;

        public DungeonGenerator(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Generates a complete dungeon floor composed of uniform square rooms connected by corridors with doors.
        /// </summary>
        /// <param name="floorNumber">The floor level number.</param>
        /// <param name="width">Grid width in tiles.</param>
        /// <param name="height">Grid height in tiles.</param>
        /// <param name="maxBspDepth">Controls grid density (2 -> 2x2, 3..4 -> 3x3, >=5 -> 4x4 when space allows).</param>
        /// <returns>A 100% connected <see cref="Floor"/> with uniform square rooms, Start and Boss rooms.</returns>
        public Floor Generate(int floorNumber, int width, int height, int maxBspDepth = 4)
        {
            var floor = new Floor(floorNumber, width, height);
            int minDim = Math.Min(width, height);

            int gridDim = ResolveGridDimension(minDim, maxBspDepth);
            int roomSize = ResolveSquareRoomSize(minDim, gridDim);

            int totalUsed = (gridDim * roomSize) + ((gridDim - 1) * CorridorGap);
            int offsetX = Math.Max(1, (width - totalUsed) / 2);
            int offsetY = Math.Max(1, (height - totalUsed) / 2);

            var rooms = new List<RoomNode>();
            var gridIndices = new List<GridPos>();
            int roomId = 0;

            for (int gx = 0; gx < gridDim; gx++)
            {
                for (int gy = 0; gy < gridDim; gy++)
                {
                    int rx = offsetX + (gx * (roomSize + CorridorGap));
                    int ry = offsetY + (gy * (roomSize + CorridorGap));
                    gridIndices.Add(new GridPos(gx, gy));

                    // Assign Start to room 0; Boss room will be reassigned once farthest room is found
                    RoomType type = roomId == 0 ? RoomType.Start : RoomType.Normal;
                    rooms.Add(new RoomNode(roomId++, rx, ry, roomSize, roomSize, type));
                }
            }

            if (rooms.Count < 2)
            {
                throw new InvalidOperationException("Dungeon generation requires at least 2 rooms.");
            }

            // Pick Boss room as the farthest room from Start (index 0) and rebuild with RoomType.Boss
            int bossIndex = FindFarthestRoomIndex(rooms);
            RoomNode oldBoss = rooms[bossIndex];
            rooms[bossIndex] = new RoomNode(oldBoss.Id, oldBoss.X, oldBoss.Y, oldBoss.Width, oldBoss.Height, RoomType.Boss);

            for (int i = 0; i < rooms.Count; i++)
            {
                floor.AddRoom(rooms[i]);
            }

            List<(int, int)> mstEdges = BuildAdjacentMst(rooms, gridIndices);
            foreach ((int a, int b) in mstEdges)
            {
                CarveWideCorridorWithDoors(floor, rooms[a], rooms[b]);
            }

            int extraEdgeCount = Math.Max(1, rooms.Count * MinExtraEdgePercent / 100);
            AddExtraAdjacentCorridors(floor, rooms, gridIndices, mstEdges, extraEdgeCount);

            floor.SetStartPosition(rooms[0].Center);
            floor.SetExitPosition(rooms[bossIndex].Center);

            if (!ValidateConnectivity(floor, rooms))
            {
                throw new InvalidOperationException("Dungeon connectivity validation failed: not all rooms are reachable.");
            }

            return floor;
        }

        private static int ResolveGridDimension(int minDim, int depthHint)
        {
            int target = depthHint <= 2 ? 2 : depthHint >= 5 ? 4 : 3;

            // Ensure each square room has at least 5x5 interior tiles plus 1-tile outer wall margin
            while (target > 2)
            {
                int availableForRooms = minDim - 2 - ((target - 1) * CorridorGap);
                if (availableForRooms / target >= 5)
                {
                    break;
                }

                target--;
            }

            return target;
        }

        private static int ResolveSquareRoomSize(int minDim, int gridDim)
        {
            int available = minDim - 2 - ((gridDim - 1) * CorridorGap);
            int size = available / gridDim;
            return Math.Max(3, size);
        }

        private static int FindFarthestRoomIndex(List<RoomNode> rooms)
        {
            GridPos start = rooms[0].Center;
            int bestIndex = rooms.Count - 1;
            int maxDist = -1;

            for (int i = 1; i < rooms.Count; i++)
            {
                int dist = start.ManhattanDistance(rooms[i].Center);
                if (dist > maxDist)
                {
                    maxDist = dist;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// Builds a randomized Minimum Spanning Tree over orthogonal grid-adjacent rooms (Prim's algorithm).
        /// </summary>
        private List<(int, int)> BuildAdjacentMst(List<RoomNode> rooms, List<GridPos> gridIndices)
        {
            int n = rooms.Count;
            var inMst = new bool[n];
            var edges = new List<(int, int)>();
            var frontier = new List<(int From, int To, int Weight)>();

            inMst[0] = true;
            AddAdjacentFrontier(0, gridIndices, inMst, frontier);

            while (edges.Count < n - 1 && frontier.Count > 0)
            {
                int bestIdx = 0;
                for (int i = 1; i < frontier.Count; i++)
                {
                    if (frontier[i].Weight < frontier[bestIdx].Weight)
                    {
                        bestIdx = i;
                    }
                }

                (int from, int to, int _) = frontier[bestIdx];
                frontier.RemoveAt(bestIdx);

                if (inMst[to]) continue;

                inMst[to] = true;
                edges.Add((from, to));
                AddAdjacentFrontier(to, gridIndices, inMst, frontier);
            }

            return edges;
        }

        private void AddAdjacentFrontier(int roomIdx, List<GridPos> gridIndices, bool[] inMst, List<(int, int, int)> frontier)
        {
            GridPos pos = gridIndices[roomIdx];
            for (int j = 0; j < gridIndices.Count; j++)
            {
                if (!inMst[j] && pos.ManhattanDistance(gridIndices[j]) == 1)
                {
                    frontier.Add((roomIdx, j, _random.Next(1, 1000)));
                }
            }
        }

        private void AddExtraAdjacentCorridors(
            Floor floor,
            List<RoomNode> rooms,
            List<GridPos> gridIndices,
            List<(int, int)> existingEdges,
            int count)
        {
            var edgeSet = new HashSet<(int, int)>();
            foreach ((int a, int b) in existingEdges)
            {
                edgeSet.Add((Math.Min(a, b), Math.Max(a, b)));
            }

            var candidates = new List<(int, int)>();
            for (int i = 0; i < rooms.Count; i++)
            {
                for (int j = i + 1; j < rooms.Count; j++)
                {
                    if (gridIndices[i].ManhattanDistance(gridIndices[j]) == 1 && !edgeSet.Contains((i, j)))
                    {
                        candidates.Add((i, j));
                    }
                }
            }

            int added = 0;
            while (added < count && candidates.Count > 0)
            {
                int pick = _random.Next(candidates.Count);
                (int a, int b) = candidates[pick];
                candidates.RemoveAt(pick);
                CarveWideCorridorWithDoors(floor, rooms[a], rooms[b]);
                added++;
            }
        }

        /// <summary>
        /// Carves a 3-tile wide straight corridor connecting two adjacent square rooms
        /// and places <see cref="TileKind.Door"/> gates directly at both room entrances.
        /// </summary>
        private static void CarveWideCorridorWithDoors(Floor floor, RoomNode a, RoomNode b)
        {
            bool horizontal = Math.Abs(a.Center.X - b.Center.X) >= Math.Abs(a.Center.Y - b.Center.Y);

            if (horizontal)
            {
                RoomNode left = a.X < b.X ? a : b;
                RoomNode right = a.X < b.X ? b : a;
                int midY = left.Center.Y;
                int startX = left.X + left.Width;
                int endX = right.X - 1;

                for (int x = startX; x <= endX; x++)
                {
                    bool isDoorColumn = x == startX || x == endX;
                    TileKind kind = isDoorColumn ? TileKind.Door : TileKind.Floor;

                    for (int dy = -CorridorHalfWidth; dy <= CorridorHalfWidth; dy++)
                    {
                        int y = midY + dy;
                        if (floor.IsInBounds(x, y))
                        {
                            floor.SetTile(x, y, kind);
                        }
                    }
                }
            }
            else
            {
                RoomNode bottom = a.Y < b.Y ? a : b;
                RoomNode top = a.Y < b.Y ? b : a;
                int midX = bottom.Center.X;
                int startY = bottom.Y + bottom.Height;
                int endY = top.Y - 1;

                for (int y = startY; y <= endY; y++)
                {
                    bool isDoorRow = y == startY || y == endY;
                    TileKind kind = isDoorRow ? TileKind.Door : TileKind.Floor;

                    for (int dx = -CorridorHalfWidth; dx <= CorridorHalfWidth; dx++)
                    {
                        int x = midX + dx;
                        if (floor.IsInBounds(x, y))
                        {
                            floor.SetTile(x, y, kind);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Validates that every room center is reachable from the start room via BFS flood fill.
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
