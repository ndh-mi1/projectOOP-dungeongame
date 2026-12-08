using System;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Summary report produced by <see cref="HazardPlacer"/> describing placed hazards and doors.
    /// </summary>
    public sealed class HazardPlacementReport
    {
        public int WaterCount { get; }
        public int LavaCount { get; }
        public int TrapCount { get; }
        public int DoorCount { get; }
        public int TotalHazards => WaterCount + LavaCount + TrapCount;

        public HazardPlacementReport(int waterCount, int lavaCount, int trapCount, int doorCount)
        {
            WaterCount = waterCount;
            LavaCount = lavaCount;
            TrapCount = trapCount;
            DoorCount = doorCount;
        }
    }

    /// <summary>
    /// Populates a generated <see cref="Floor"/> with biome-themed hazards (Water, Lava, Spike Traps)
    /// and doorway tiles at corridor-to-room entrances.
    /// Enforces safety invariants: never places hazards on Start/Exit positions or within a 1-tile safe zone,
    /// and preserves 100% walkability across all rooms.
    /// </summary>
    public sealed class HazardPlacer
    {
        private const int SafeSpawnRadius = 1;
        private const float MaxAllowedDensity = 0.5f;

        private readonly Random _random;

        public HazardPlacer(Random random)
        {
            _random = random ?? throw new ArgumentNullException(nameof(random));
        }

        /// <summary>
        /// Places biome hazards inside non-Start rooms and doorway tiles at room entrances.
        /// </summary>
        public HazardPlacementReport Populate(Floor floor, string biome, float hazardDensity)
        {
            if (floor == null)
            {
                throw new ArgumentNullException(nameof(floor));
            }

            if (float.IsNaN(hazardDensity) || hazardDensity < 0.0f || hazardDensity > MaxAllowedDensity)
            {
                throw new ArgumentOutOfRangeException(nameof(hazardDensity), $"Hazard density must be in [0.0, {MaxAllowedDensity}].");
            }

            string normalizedBiome = string.IsNullOrWhiteSpace(biome) ? "crypt" : biome.Trim().ToLowerInvariant();
            int waterCount = 0;
            int lavaCount = 0;
            int trapCount = 0;

            if (hazardDensity > 0.0f)
            {
                for (int i = 0; i < floor.Rooms.Count; i++)
                {
                    RoomNode room = floor.Rooms[i];
                    if (room.Type == RoomType.Start || IsRoomContainingPosition(room, floor.StartPosition))
                    {
                        continue;
                    }

                    for (int x = room.X + 1; x < room.X + room.Width - 1; x++)
                    {
                        for (int y = room.Y + 1; y < room.Y + room.Height - 1; y++)
                        {
                            if (!floor.IsInBounds(x, y) || floor.GetTile(x, y).Type != TileType.Floor)
                            {
                                continue;
                            }

                            if (IsWithinSafeZone(x, y, floor.StartPosition) || IsWithinSafeZone(x, y, floor.ExitPosition))
                            {
                                continue;
                            }

                            if (_random.NextDouble() >= hazardDensity)
                            {
                                continue;
                            }

                            TileKind hazard = PickHazardForBiome(normalizedBiome);
                            floor.SetTile(x, y, hazard);

                            if (hazard.Type == TileType.Water) waterCount++;
                            else if (hazard.Type == TileType.Lava) lavaCount++;
                            else if (hazard.Type == TileType.Trap) trapCount++;
                        }
                    }
                }
            }

            int doorCount = PlaceRoomDoors(floor);
            return new HazardPlacementReport(waterCount, lavaCount, trapCount, doorCount);
        }

        private TileKind PickHazardForBiome(string normalizedBiome)
        {
            double roll = _random.NextDouble();
            switch (normalizedBiome)
            {
                case "forge":
                    return roll < 0.65 ? TileKind.Lava : TileKind.Trap;
                case "cryo":
                case "storm":
                    return roll < 0.70 ? TileKind.Water : TileKind.Trap;
                case "crystal":
                    if (roll < 0.35) return TileKind.Lava;
                    return roll < 0.70 ? TileKind.Water : TileKind.Trap;
                default: // crypt, fungal
                    return roll < 0.45 ? TileKind.Water : TileKind.Trap;
            }
        }

        private static int PlaceRoomDoors(Floor floor)
        {
            int doors = 0;
            for (int i = 0; i < floor.Rooms.Count; i++)
            {
                RoomNode room = floor.Rooms[i];
                doors += ScanHorizontalEdge(floor, room, room.Y - 1, room.Y);
                doors += ScanHorizontalEdge(floor, room, room.Y + room.Height, room.Y + room.Height - 1);
                doors += ScanVerticalEdge(floor, room, room.X - 1, room.X);
                doors += ScanVerticalEdge(floor, room, room.X + room.Width, room.X + room.Width - 1);
            }

            return doors;
        }

        private static int ScanHorizontalEdge(Floor floor, RoomNode room, int outsideY, int insideY)
        {
            int placed = 0;
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                if (IsCorridorDoorCandidate(floor, x, outsideY, x, insideY, horizontalCorridor: false))
                {
                    floor.SetTile(x, outsideY, TileKind.Door);
                    placed++;
                }
            }

            return placed;
        }

        private static int ScanVerticalEdge(Floor floor, RoomNode room, int outsideX, int insideX)
        {
            int placed = 0;
            for (int y = room.Y; y < room.Y + room.Height; y++)
            {
                if (IsCorridorDoorCandidate(floor, outsideX, y, insideX, y, horizontalCorridor: true))
                {
                    floor.SetTile(outsideX, y, TileKind.Door);
                    placed++;
                }
            }

            return placed;
        }

        private static bool IsCorridorDoorCandidate(Floor floor, int x, int y, int roomX, int roomY, bool horizontalCorridor)
        {
            if (!floor.IsInBounds(x, y) || !floor.IsInBounds(roomX, roomY))
            {
                return false;
            }

            if (floor.GetTile(x, y).Type != TileType.Floor || floor.GetTile(roomX, roomY).Type != TileType.Floor)
            {
                return false;
            }

            if (floor.GetRoomAt(x, y) != null)
            {
                return false;
            }

            // Door must sit between two flanking walls perpendicular to the corridor direction
            if (horizontalCorridor)
            {
                return floor.GetTile(x, y - 1).Type == TileType.Wall && floor.GetTile(x, y + 1).Type == TileType.Wall;
            }

            return floor.GetTile(x - 1, y).Type == TileType.Wall && floor.GetTile(x + 1, y).Type == TileType.Wall;
        }

        private static bool IsRoomContainingPosition(RoomNode room, GridPos pos)
        {
            return room.Contains(pos.X, pos.Y);
        }

        private static bool IsWithinSafeZone(int x, int y, GridPos anchor)
        {
            return Math.Abs(x - anchor.X) <= SafeSpawnRadius && Math.Abs(y - anchor.Y) <= SafeSpawnRadius;
        }
    }
}
