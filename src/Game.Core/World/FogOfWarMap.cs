using System;
using Game.Core.Physics;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Exploration visibility state for each dungeon grid cell.
    /// </summary>
    public enum TileVisibility
    {
        Unexplored = 0,
        Explored = 1,
        Visible = 2
    }

    /// <summary>
    /// Tracks dungeon fog-of-war visibility using TV1's Bresenham <see cref="LineOfSight"/>
    /// over TV2's <see cref="Floor"/> (<c>ITileQuery</c>).
    /// Downgrades previously visible cells to <see cref="TileVisibility.Explored"/> as the player moves.
    /// </summary>
    public sealed class FogOfWarMap
    {
        private readonly Floor _floor;
        private readonly TileVisibility[,] _visibility;

        public int Width => _floor.Width;
        public int Height => _floor.Height;
        public int ExploredTileCount { get; private set; }
        public int VisibleTileCount { get; private set; }
        public float ExplorationRatio => (Width * Height) > 0 ? (float)ExploredTileCount / (Width * Height) : 0.0f;

        public FogOfWarMap(Floor floor)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _visibility = new TileVisibility[floor.Width, floor.Height];
        }

        /// <summary>
        /// Recomputes currently visible tiles around <paramref name="origin"/> within <paramref name="visionRadius"/>.
        /// </summary>
        public void UpdateVision(GridPos origin, int visionRadius = 6)
        {
            if (visionRadius < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(visionRadius), "Vision radius must be at least 1.");
            }

            // Downgrade currently visible cells to Explored
            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    if (_visibility[x, y] == TileVisibility.Visible)
                    {
                        _visibility[x, y] = TileVisibility.Explored;
                    }
                }
            }

            VisibleTileCount = 0;
            int minX = Math.Max(0, origin.X - visionRadius);
            int maxX = Math.Min(Width - 1, origin.X + visionRadius);
            int minY = Math.Max(0, origin.Y - visionRadius);
            int maxY = Math.Min(Height - 1, origin.Y + visionRadius);
            int radiusSq = visionRadius * visionRadius;

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    int dx = x - origin.X;
                    int dy = y - origin.Y;
                    if ((dx * dx) + (dy * dy) > radiusSq)
                    {
                        continue;
                    }

                    var target = new GridPos(x, y);
                    if (LineOfSight.HasLineOfSight(origin, target, _floor))
                    {
                        if (_visibility[x, y] == TileVisibility.Unexplored)
                        {
                            ExploredTileCount++;
                        }

                        _visibility[x, y] = TileVisibility.Visible;
                        VisibleTileCount++;
                    }
                }
            }
        }

        /// <summary>
        /// Immediately reveals an entire room (e.g. when the player enters a cleared/safe room).
        /// </summary>
        public void RevealRoom(RoomNode room)
        {
            if (room == null) throw new ArgumentNullException(nameof(room));

            int minX = Math.Max(0, room.X - 1);
            int maxX = Math.Min(Width - 1, room.X + room.Width);
            int minY = Math.Max(0, room.Y - 1);
            int maxY = Math.Min(Height - 1, room.Y + room.Height);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    if (_visibility[x, y] == TileVisibility.Unexplored)
                    {
                        _visibility[x, y] = TileVisibility.Explored;
                        ExploredTileCount++;
                    }
                }
            }
        }

        public TileVisibility GetVisibility(int x, int y)
        {
            if (!_floor.IsInBounds(x, y))
            {
                return TileVisibility.Unexplored;
            }

            return _visibility[x, y];
        }
    }
}
