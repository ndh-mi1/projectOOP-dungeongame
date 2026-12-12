using System;
using System.Collections.Generic;
using Game.Core.ValueObjects;
using Game.Core.World;

namespace Game.Presentation.WorldViews
{
    public enum MinimapMarkerKind
    {
        Player = 0,
        ExitStairs = 1,
        BossRoom = 2,
        Shop = 3,
        Shrine = 4,
        Chest = 5,
        SecretRoom = 6,
        Blacksmith = 7
    }

    public readonly struct MinimapMarker
    {
        public GridPos Position { get; }
        public MinimapMarkerKind Kind { get; }
        public string Label { get; }

        public MinimapMarker(GridPos position, MinimapMarkerKind kind, string label)
        {
            Position = position;
            Kind = kind;
            Label = label ?? string.Empty;
        }
    }

    /// <summary>
    /// Presentation overlay projecting world Points-of-Interest (Boss, Shop, Shrine, Chest, Secret Room, Stairs)
    /// onto the Minimap, strictly filtered by <see cref="FogOfWarMap"/> so unexplored POIs never leak.
    /// </summary>
    public sealed class MinimapMarkerOverlay
    {
        private readonly FogOfWarMap _fog;
        private readonly List<MinimapMarker> _allMarkers = new List<MinimapMarker>();

        public int RegisteredCount => _allMarkers.Count;

        public MinimapMarkerOverlay(FogOfWarMap fog)
        {
            _fog = fog ?? throw new ArgumentNullException(nameof(fog));
        }

        public void AddMarker(GridPos position, MinimapMarkerKind kind, string label)
        {
            _allMarkers.Add(new MinimapMarker(position, kind, label));
        }

        public int RemoveMarkersAt(GridPos position, MinimapMarkerKind kind)
        {
            int removed = 0;
            for (int i = _allMarkers.Count - 1; i >= 0; i--)
            {
                if (_allMarkers[i].Position == position && _allMarkers[i].Kind == kind)
                {
                    _allMarkers.RemoveAt(i);
                    removed++;
                }
            }

            return removed;
        }

        /// <summary>
        /// Returns all markers located on Explored/Visible tiles, plus the live player pin.
        /// </summary>
        public IReadOnlyList<MinimapMarker> GetVisibleMarkers(GridPos playerPosition)
        {
            var visible = new List<MinimapMarker>
            {
                new MinimapMarker(playerPosition, MinimapMarkerKind.Player, "You")
            };

            for (int i = 0; i < _allMarkers.Count; i++)
            {
                MinimapMarker marker = _allMarkers[i];
                if (_fog.GetVisibility(marker.Position.X, marker.Position.Y) != TileVisibility.Unexplored)
                {
                    visible.Add(marker);
                }
            }

            return visible.AsReadOnly();
        }

        public void Clear() => _allMarkers.Clear();
    }
}
