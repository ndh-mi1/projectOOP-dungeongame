using System;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    /// <summary>
    /// Summary report produced by <see cref="HazardPlacer"/> describing placed room obstacles and doors.
    /// </summary>
    public sealed class HazardPlacementReport
    {
        public int WaterCount { get; }
        public int LavaCount { get; }
        public int TrapCount { get; }
        public int IceCount { get; }
        public int PoisonCount { get; }
        public int FireCount { get; }
        public int DoorCount { get; }
        public int TotalHazards => WaterCount + LavaCount + TrapCount + IceCount + PoisonCount + FireCount;

        public HazardPlacementReport(
            int waterCount,
            int lavaCount,
            int trapCount,
            int doorCount,
            int iceCount = 0,
            int poisonCount = 0,
            int fireCount = 0)
        {
            WaterCount = waterCount;
            LavaCount = lavaCount;
            TrapCount = trapCount;
            DoorCount = doorCount;
            IceCount = iceCount;
            PoisonCount = poisonCount;
            FireCount = fireCount;
        }
    }

    /// <summary>
    /// Populates generated square rooms with elemental obstacles (Ice, Poison, Fire, Spike Traps, Water, Lava).
    /// Enforces safety invariants: never places obstacles on Start/Exit positions, within 1 tile of room
    /// entrances/doors, or inside the Start room.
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
        /// Places biome-themed obstacles (Ice, Poison, Fire, Trap, Water, Lava) inside non-Start rooms.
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
            int iceCount = 0;
            int poisonCount = 0;
            int fireCount = 0;

            if (hazardDensity > 0.0f)
            {
                for (int i = 0; i < floor.Rooms.Count; i++)
                {
                    RoomNode room = floor.Rooms[i];
                    if (room.Type == RoomType.Start || room.Contains(floor.StartPosition.X, floor.StartPosition.Y))
                    {
                        continue;
                    }

                    // Leave a 1-tile walking ring around the room walls so players never spawn-trap at doors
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

                            switch (hazard.Type)
                            {
                                case TileType.Water: waterCount++; break;
                                case TileType.Lava: lavaCount++; break;
                                case TileType.Trap: trapCount++; break;
                                case TileType.Ice: iceCount++; break;
                                case TileType.Poison: poisonCount++; break;
                                case TileType.Fire: fireCount++; break;
                            }
                        }
                    }
                }
            }

            int doorCount = CountDoors(floor);
            return new HazardPlacementReport(waterCount, lavaCount, trapCount, doorCount, iceCount, poisonCount, fireCount);
        }

        private TileKind PickHazardForBiome(string normalizedBiome)
        {
            double roll = _random.NextDouble();
            switch (normalizedBiome)
            {
                case "forge":
                    if (roll < 0.45) return TileKind.Lava;
                    if (roll < 0.75) return TileKind.Fire;
                    return TileKind.Trap;
                case "cryo":
                    if (roll < 0.50) return TileKind.Ice;
                    if (roll < 0.80) return TileKind.Water;
                    return TileKind.Trap;
                case "fungal":
                    if (roll < 0.55) return TileKind.Poison;
                    if (roll < 0.80) return TileKind.Water;
                    return TileKind.Trap;
                case "storm":
                    if (roll < 0.45) return TileKind.Water;
                    if (roll < 0.75) return TileKind.Ice;
                    return TileKind.Trap;
                case "crystal":
                    if (roll < 0.25) return TileKind.Ice;
                    if (roll < 0.50) return TileKind.Fire;
                    if (roll < 0.75) return TileKind.Poison;
                    return TileKind.Trap;
                default: // crypt: mix of all 4 core obstacles (Ice, Poison, Fire, Trap)
                    if (roll < 0.25) return TileKind.Fire;
                    if (roll < 0.50) return TileKind.Poison;
                    if (roll < 0.75) return TileKind.Ice;
                    return TileKind.Trap;
            }
        }

        private static int CountDoors(Floor floor)
        {
            int count = 0;
            for (int x = 0; x < floor.Width; x++)
            {
                for (int y = 0; y < floor.Height; y++)
                {
                    TileType t = floor.GetTile(x, y).Type;
                    if (t == TileType.Door || t == TileType.LockedDoor)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static bool IsWithinSafeZone(int x, int y, GridPos anchor)
        {
            return Math.Abs(x - anchor.X) <= SafeSpawnRadius && Math.Abs(y - anchor.Y) <= SafeSpawnRadius;
        }
    }
}
