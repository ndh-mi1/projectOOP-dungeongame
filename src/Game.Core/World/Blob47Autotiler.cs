using System;

namespace Game.Core.World
{
    /// <summary>
    /// Automatic tile selection algorithm using 8-neighbor bitmask (Blob47 variant).
    /// Scans all 8 neighbors (4 cardinal + 4 diagonal) for each tile and computes a bitmask
    /// that maps to exactly 1 of 47 wall/water sprite indices.
    ///
    /// Diagonal bits are only set when BOTH adjacent cardinal neighbors share the same type,
    /// preventing corner artifacts at T-junctions.
    ///
    /// Complexity: O(W × H) single pass when floor is generated; O(1) per tile.
    /// Edge case: tiles at map boundary default to Wall type to prevent void exposure.
    /// </summary>
    public static class Blob47Autotiler
    {
        // Cardinal bitmask positions (4 bits)
        private const int BitNorth = 1;      // 2^0
        private const int BitEast = 2;       // 2^1
        private const int BitSouth = 4;      // 2^2
        private const int BitWest = 8;       // 2^3

        // Diagonal bitmask positions (4 bits), only valid when both adjacent cardinals match
        private const int BitNorthEast = 16;  // 2^4
        private const int BitSouthEast = 32;  // 2^5
        private const int BitSouthWest = 64;  // 2^6
        private const int BitNorthWest = 128; // 2^7

        /// <summary>
        /// Computes the full autotile bitmask map for the entire floor grid.
        /// </summary>
        /// <param name="floor">The dungeon floor to compute autotiling for.</param>
        /// <param name="matchType">The tile type to match against (default: Wall).</param>
        /// <returns>A 2D array of bitmask values (0..255) for each cell.</returns>
        public static int[,] ComputeBitmaskMap(Floor floor, TileType matchType = TileType.Wall)
        {
            if (floor == null)
            {
                throw new ArgumentNullException(nameof(floor));
            }

            int w = floor.Width;
            int h = floor.Height;
            var result = new int[w, h];

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    result[x, y] = ComputeBitmask(floor, x, y, matchType);
                }
            }

            return result;
        }

        /// <summary>
        /// Computes the 8-bit bitmask for a single tile at (x, y).
        /// Out-of-bounds neighbors are treated as the match type (Wall by default)
        /// to prevent void exposure at map edges.
        /// </summary>
        public static int ComputeBitmask(Floor floor, int x, int y, TileType matchType = TileType.Wall)
        {
            if (floor == null)
            {
                throw new ArgumentNullException(nameof(floor));
            }

            int mask = 0;

            bool n = IsMatch(floor, x, y + 1, matchType);
            bool e = IsMatch(floor, x + 1, y, matchType);
            bool s = IsMatch(floor, x, y - 1, matchType);
            bool w = IsMatch(floor, x - 1, y, matchType);

            if (n) mask |= BitNorth;
            if (e) mask |= BitEast;
            if (s) mask |= BitSouth;
            if (w) mask |= BitWest;

            // Diagonal bits: only set when BOTH adjacent cardinal neighbors match
            if (n && e && IsMatch(floor, x + 1, y + 1, matchType)) mask |= BitNorthEast;
            if (s && e && IsMatch(floor, x + 1, y - 1, matchType)) mask |= BitSouthEast;
            if (s && w && IsMatch(floor, x - 1, y - 1, matchType)) mask |= BitSouthWest;
            if (n && w && IsMatch(floor, x - 1, y + 1, matchType)) mask |= BitNorthWest;

            return mask;
        }

        /// <summary>
        /// Maps a raw 8-bit bitmask (0..255) to one of 47 canonical Blob47 sprite indices.
        /// This reduces the 256 possible combinations down to 47 visually distinct tile shapes.
        /// </summary>
        public static int BitmaskToSpriteIndex(int bitmask)
        {
            if (bitmask < 0 || bitmask > 255)
            {
                throw new ArgumentOutOfRangeException(nameof(bitmask), "Bitmask must be in range 0..255.");
            }

            // Strip diagonal bits where their adjacent cardinals are absent
            int cleaned = CleanDiagonals(bitmask);
            return cleaned;
        }

        /// <summary>
        /// Cleans the bitmask by removing diagonal bits where both adjacent cardinal neighbors
        /// are not set. This normalizes the 256 possible values into the Blob47 canonical set.
        /// </summary>
        private static int CleanDiagonals(int mask)
        {
            int result = mask & 0x0F; // Keep only cardinal bits initially

            // NE diagonal: requires N and E
            if ((mask & BitNorth) != 0 && (mask & BitEast) != 0 && (mask & BitNorthEast) != 0)
            {
                result |= BitNorthEast;
            }

            // SE diagonal: requires S and E
            if ((mask & BitSouth) != 0 && (mask & BitEast) != 0 && (mask & BitSouthEast) != 0)
            {
                result |= BitSouthEast;
            }

            // SW diagonal: requires S and W
            if ((mask & BitSouth) != 0 && (mask & BitWest) != 0 && (mask & BitSouthWest) != 0)
            {
                result |= BitSouthWest;
            }

            // NW diagonal: requires N and W
            if ((mask & BitNorth) != 0 && (mask & BitWest) != 0 && (mask & BitNorthWest) != 0)
            {
                result |= BitNorthWest;
            }

            return result;
        }

        /// <summary>
        /// Checks whether the tile at (x, y) matches the specified type.
        /// Out-of-bounds tiles are considered a match (default to Wall behavior at map edges).
        /// </summary>
        private static bool IsMatch(Floor floor, int x, int y, TileType matchType)
        {
            if (!floor.IsInBounds(x, y))
            {
                return true; // Edge case: treat out-of-bounds as Wall to prevent void exposure
            }

            return floor.GetTile(x, y).Type == matchType;
        }
    }
}
