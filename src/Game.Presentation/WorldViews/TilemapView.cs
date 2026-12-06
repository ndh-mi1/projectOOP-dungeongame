using System;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.ValueObjects;
using Game.Core.World;

namespace Game.Presentation.WorldViews
{
    /// <summary>
    /// Immutable visual snapshot for a single tile cell produced by <see cref="TilemapView"/>.
    /// Unity's Tilemap renderer reads these cells without containing any autotiling logic.
    /// </summary>
    public readonly struct TileVisualCell
    {
        public GridPos Position { get; }
        public TileType TileType { get; }
        public int Bitmask { get; }
        public int SpriteIndex { get; }
        public string Biome { get; }

        public TileVisualCell(GridPos position, TileType tileType, int bitmask, int spriteIndex, string biome)
        {
            Position = position;
            TileType = tileType;
            Bitmask = bitmask;
            SpriteIndex = spriteIndex;
            Biome = biome;
        }
    }

    /// <summary>
    /// Thin presentation adapter bridging <see cref="Floor"/> and <see cref="Blob47Autotiler"/>
    /// to Unity's Tilemap layer. Subscribes to <see cref="ReactionTriggeredEvent"/> to refresh
    /// tiles dynamically when Lava solidifies into Basalt.
    /// </summary>
    public sealed class TilemapView : IDisposable
    {
        private readonly Floor _floor;
        private readonly IGameEventBus _eventBus;
        private readonly TileVisualCell[,] _cells;
        private bool _disposed;

        public int Width => _floor.Width;
        public int Height => _floor.Height;
        public string Biome { get; }
        public int RebuildCount { get; private set; }
        public int PartialRefreshCount { get; private set; }

        public TilemapView(Floor floor, string biome = "Crypt", IGameEventBus eventBus = null)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            Biome = string.IsNullOrWhiteSpace(biome) ? "Crypt" : biome;
            _eventBus = eventBus;
            _cells = new TileVisualCell[_floor.Width, _floor.Height];

            Rebuild();
            _eventBus?.Subscribe<ReactionTriggeredEvent>(HandleReaction);
        }

        /// <summary>
        /// Computes Blob47 bitmasks and sprite indices across the entire floor grid once.
        /// </summary>
        public void Rebuild()
        {
            int[,] masks = Blob47Autotiler.ComputeBitmaskMap(_floor, TileType.Wall);

            for (int x = 0; x < _floor.Width; x++)
            {
                for (int y = 0; y < _floor.Height; y++)
                {
                    TileType type = _floor.GetTile(x, y).Type;
                    int mask = masks[x, y];
                    int spriteIndex = Blob47Autotiler.BitmaskToSpriteIndex(mask);
                    _cells[x, y] = new TileVisualCell(new GridPos(x, y), type, mask, spriteIndex, Biome);
                }
            }

            RebuildCount++;
        }

        /// <summary>
        /// Recomputes visual cells only within a small neighborhood around <paramref name="center"/>.
        /// </summary>
        public void RefreshRegion(GridPos center, int radius = 1)
        {
            int r = Math.Max(0, radius);
            int minX = Math.Max(0, center.X - r);
            int maxX = Math.Min(_floor.Width - 1, center.X + r);
            int minY = Math.Max(0, center.Y - r);
            int maxY = Math.Min(_floor.Height - 1, center.Y + r);

            for (int x = minX; x <= maxX; x++)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    TileType type = _floor.GetTile(x, y).Type;
                    int mask = Blob47Autotiler.ComputeBitmask(_floor, x, y, TileType.Wall);
                    int spriteIndex = Blob47Autotiler.BitmaskToSpriteIndex(mask);
                    _cells[x, y] = new TileVisualCell(new GridPos(x, y), type, mask, spriteIndex, Biome);
                }
            }

            PartialRefreshCount++;
        }

        public TileVisualCell GetCell(int x, int y)
        {
            if (!_floor.IsInBounds(x, y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Cell ({x}, {y}) is outside tilemap bounds.");
            }

            return _cells[x, y];
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus?.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
        }

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt == null || evt.Type != ReactionType.Solidify)
            {
                return;
            }

            foreach (GridPos pos in evt.AffectedTiles)
            {
                if (_floor.IsInBounds(pos.X, pos.Y))
                {
                    RefreshRegion(pos, radius: 1);
                }
            }
        }
    }
}
