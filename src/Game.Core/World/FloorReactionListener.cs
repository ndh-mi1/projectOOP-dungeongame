using System;
using System.Collections.Generic;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Observer bridge listening to TV1's <see cref="ReactionTriggeredEvent"/>.
    /// Handles Solidify (Ice + Lava -> temporary Basalt tile for 5s, then reverts to Lava).
    /// </summary>
    public sealed class FloorReactionListener : IDisposable
    {
        private sealed class TimedTileRevert
        {
            public GridPos Position { get; }
            public TileKind OriginalTile { get; }
            public float RemainingSeconds { get; set; }

            public TimedTileRevert(GridPos position, TileKind originalTile, float duration)
            {
                Position = position;
                OriginalTile = originalTile;
                RemainingSeconds = duration;
            }
        }

        private readonly Floor _floor;
        private readonly IGameEventBus _eventBus;
        private readonly List<TimedTileRevert> _pendingReverts = new List<TimedTileRevert>();
        private bool _disposed;

        public int ActiveSolidifiedCount => _pendingReverts.Count;

        public FloorReactionListener(Floor floor, IGameEventBus eventBus)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));

            _eventBus.Subscribe<ReactionTriggeredEvent>(HandleReaction);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0.0f || _pendingReverts.Count == 0) return;

            for (int i = _pendingReverts.Count - 1; i >= 0; i--)
            {
                TimedTileRevert entry = _pendingReverts[i];
                entry.RemainingSeconds -= deltaTime;

                if (entry.RemainingSeconds <= 0.0f)
                {
                    if (_floor.IsInBounds(entry.Position.X, entry.Position.Y))
                    {
                        _floor.SetTile(entry.Position.X, entry.Position.Y, entry.OriginalTile);
                    }

                    _pendingReverts.RemoveAt(i);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus.Unsubscribe<ReactionTriggeredEvent>(HandleReaction);
        }

        private void HandleReaction(ReactionTriggeredEvent evt)
        {
            if (evt == null || evt.Type != ReactionType.Solidify || evt.TransformDuration <= 0.0f)
            {
                return;
            }

            foreach (GridPos pos in evt.AffectedTiles)
            {
                if (!_floor.IsInBounds(pos.X, pos.Y)) continue;

                TileKind current = _floor.GetTile(pos.X, pos.Y);
                if (current.Type == TileType.Lava)
                {
                    _floor.SetTile(pos.X, pos.Y, TileKind.Basalt);
                    _pendingReverts.Add(new TimedTileRevert(pos, TileKind.Lava, evt.TransformDuration));
                }
            }
        }
    }
}
