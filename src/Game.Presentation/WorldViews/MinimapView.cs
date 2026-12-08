using System;
using Game.Core.ValueObjects;
using Game.Core.World;

namespace Game.Presentation.WorldViews
{
    public readonly struct MinimapCell
    {
        public GridPos Position { get; }
        public TileVisibility Visibility { get; }
        public TileType TileType { get; }
        public bool IsPlayer { get; }
        public bool IsExit { get; }

        public MinimapCell(GridPos position, TileVisibility visibility, TileType tileType, bool isPlayer, bool isExit)
        {
            Position = position;
            Visibility = visibility;
            TileType = tileType;
            IsPlayer = isPlayer;
            IsExit = isExit;
        }
    }

    /// <summary>
    /// Thin presentation adapter exposing fog-of-war filtered minimap snapshots for Unity HUD binding.
    /// Masks unexplored cells as <see cref="TileType.Void"/> to prevent leaking hidden map layout.
    /// </summary>
    public sealed class MinimapView
    {
        private readonly Floor _floor;
        private readonly FogOfWarMap _fog;
        private readonly MinimapCell[,] _cells;

        public int Width => _floor.Width;
        public int Height => _floor.Height;
        public GridPos LastPlayerPosition { get; private set; }
        public float ExplorationRatio => _fog.ExplorationRatio;

        public MinimapView(Floor floor, FogOfWarMap fog)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _fog = fog ?? throw new ArgumentNullException(nameof(fog));
            _cells = new MinimapCell[floor.Width, floor.Height];
        }

        /// <summary>
        /// Updates fog-of-war around <paramref name="playerPos"/> and rebuilds the minimap cell snapshot.
        /// </summary>
        public void Sync(GridPos playerPos, int visionRadius = 6)
        {
            LastPlayerPosition = playerPos;
            _fog.UpdateVision(playerPos, visionRadius);

            for (int x = 0; x < Width; x++)
            {
                for (int y = 0; y < Height; y++)
                {
                    TileVisibility vis = _fog.GetVisibility(x, y);
                    var pos = new GridPos(x, y);
                    TileType displayedType = vis == TileVisibility.Unexplored
                        ? TileType.Void
                        : _floor.GetTile(x, y).Type;

                    bool isPlayer = pos == playerPos;
                    bool isExit = vis != TileVisibility.Unexplored && pos == _floor.ExitPosition;

                    _cells[x, y] = new MinimapCell(pos, vis, displayedType, isPlayer, isExit);
                }
            }
        }

        public MinimapCell GetCell(int x, int y)
        {
            if (!_floor.IsInBounds(x, y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Minimap cell ({x}, {y}) is out of bounds.");
            }

            return _cells[x, y];
        }
    }
}
