using System;

namespace Game.Core.World
{
    /// <summary>
    /// A node in a Binary Space Partition tree used for procedural dungeon generation.
    /// Each leaf node contains exactly one room; internal nodes represent recursive splits.
    /// </summary>
    public sealed class BspNode
    {
        private const int MinLeafSize = 7;
        private const float MinSplitRatio = 0.35f;
        private const float MaxSplitRatio = 0.65f;

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public BspNode Left { get; private set; }
        public BspNode Right { get; private set; }
        public RoomNode Room { get; private set; }

        public bool IsLeaf => Left == null && Right == null;

        public BspNode(int x, int y, int width, int height)
        {
            if (width < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "BSP node width must be at least 1.");
            }

            if (height < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(height), "BSP node height must be at least 1.");
            }

            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        /// <summary>
        /// Recursively splits this node into child partitions using BSP algorithm.
        /// Uses the provided random number generator for deterministic testing.
        /// </summary>
        /// <param name="random">Random number generator for split decisions.</param>
        /// <param name="depth">Current recursion depth (stops at maxDepth).</param>
        /// <param name="maxDepth">Maximum recursion depth.</param>
        public void Split(Random random, int depth = 0, int maxDepth = 5)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (!IsLeaf || depth >= maxDepth)
            {
                return;
            }

            bool canSplitHorizontally = Height >= MinLeafSize * 2;
            bool canSplitVertically = Width >= MinLeafSize * 2;

            if (!canSplitHorizontally && !canSplitVertically)
            {
                return;
            }

            bool splitHorizontally;
            if (canSplitHorizontally && canSplitVertically)
            {
                splitHorizontally = (float)Width / Height < 1.25f
                    ? true
                    : (float)Height / Width < 1.25f
                        ? false
                        : random.NextDouble() < 0.5;
            }
            else
            {
                splitHorizontally = canSplitHorizontally;
            }

            if (splitHorizontally)
            {
                int splitRange = Height - (MinLeafSize * 2);
                int splitAt = MinLeafSize + (int)(splitRange * (MinSplitRatio + (random.NextDouble() * (MaxSplitRatio - MinSplitRatio))));

                Left = new BspNode(X, Y, Width, splitAt);
                Right = new BspNode(X, Y + splitAt, Width, Height - splitAt);
            }
            else
            {
                int splitRange = Width - (MinLeafSize * 2);
                int splitAt = MinLeafSize + (int)(splitRange * (MinSplitRatio + (random.NextDouble() * (MaxSplitRatio - MinSplitRatio))));

                Left = new BspNode(X, Y, splitAt, Height);
                Right = new BspNode(X + splitAt, Y, Width - splitAt, Height);
            }

            Left.Split(random, depth + 1, maxDepth);
            Right.Split(random, depth + 1, maxDepth);
        }

        /// <summary>
        /// Creates a room inside this leaf node with random position and size.
        /// Room dimensions are constrained by minimum size (3x3) and node boundaries.
        /// </summary>
        /// <param name="random">Random number generator.</param>
        /// <param name="roomId">Unique ID to assign to the room.</param>
        /// <param name="roomPadding">Padding from node edges (default 1 tile).</param>
        public RoomNode CreateRoom(Random random, int roomId, int roomPadding = 1)
        {
            if (random == null)
            {
                throw new ArgumentNullException(nameof(random));
            }

            if (!IsLeaf)
            {
                throw new InvalidOperationException("Rooms can only be created in leaf nodes.");
            }

            int minRoomW = 3;
            int minRoomH = 3;
            int maxRoomW = Width - (roomPadding * 2);
            int maxRoomH = Height - (roomPadding * 2);

            if (maxRoomW < minRoomW || maxRoomH < minRoomH)
            {
                maxRoomW = Math.Max(minRoomW, maxRoomW);
                maxRoomH = Math.Max(minRoomH, maxRoomH);
            }

            int roomW = minRoomW + random.Next(maxRoomW - minRoomW + 1);
            int roomH = minRoomH + random.Next(maxRoomH - minRoomH + 1);

            int roomX = X + roomPadding + random.Next(Math.Max(1, Width - roomW - (roomPadding * 2) + 1));
            int roomY = Y + roomPadding + random.Next(Math.Max(1, Height - roomH - (roomPadding * 2) + 1));

            Room = new RoomNode(roomId, roomX, roomY, roomW, roomH);
            return Room;
        }

        /// <summary>
        /// Finds the room inside this subtree closest to the given position.
        /// Used for connecting corridors between BSP siblings.
        /// </summary>
        public RoomNode FindClosestRoom(int targetX, int targetY)
        {
            if (IsLeaf)
            {
                return Room;
            }

            RoomNode leftRoom = Left?.FindClosestRoom(targetX, targetY);
            RoomNode rightRoom = Right?.FindClosestRoom(targetX, targetY);

            if (leftRoom == null) return rightRoom;
            if (rightRoom == null) return leftRoom;

            int leftDist = Math.Abs(leftRoom.Center.X - targetX) + Math.Abs(leftRoom.Center.Y - targetY);
            int rightDist = Math.Abs(rightRoom.Center.X - targetX) + Math.Abs(rightRoom.Center.Y - targetY);

            return leftDist <= rightDist ? leftRoom : rightRoom;
        }
    }
}
