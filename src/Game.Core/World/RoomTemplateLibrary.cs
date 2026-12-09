using System;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    public enum RoomTemplateKind
    {
        SafeSanctuary = 0,
        FourPillars = 1,
        ElementalCross = 2,
        FrozenRing = 3,
        PoisonCorners = 4,
        FireGauntlet = 5
    }

    /// <summary>
    /// Applies handcrafted symmetrical obstacle layouts inside uniform square rooms
    /// (Soul-Knight-style room variety) while strictly preserving a 1-tile safe perimeter around doors
    /// and never overwriting Start/Exit positions.
    /// </summary>
    public static class RoomTemplateLibrary
    {
        public static int ApplyTemplate(Floor floor, RoomNode room, RoomTemplateKind template)
        {
            if (floor == null) throw new ArgumentNullException(nameof(floor));
            if (room == null) throw new ArgumentNullException(nameof(room));

            if (template == RoomTemplateKind.SafeSanctuary || room.Width < 5 || room.Height < 5)
            {
                return 0;
            }

            switch (template)
            {
                case RoomTemplateKind.FourPillars:
                    return ApplyFourPillars(floor, room);
                case RoomTemplateKind.ElementalCross:
                    return ApplyElementalCross(floor, room);
                case RoomTemplateKind.FrozenRing:
                    return ApplyFrozenRing(floor, room);
                case RoomTemplateKind.PoisonCorners:
                    return ApplyPoisonCorners(floor, room);
                case RoomTemplateKind.FireGauntlet:
                    return ApplyFireGauntlet(floor, room);
                default:
                    return 0;
            }
        }

        private static int ApplyFourPillars(Floor floor, RoomNode room)
        {
            int left = room.X + 2;
            int right = room.X + room.Width - 3;
            int bottom = room.Y + 2;
            int top = room.Y + room.Height - 3;

            int placed = 0;
            placed += TryPlace(floor, left, bottom, TileKind.Trap);
            placed += TryPlace(floor, right, bottom, TileKind.Trap);
            placed += TryPlace(floor, left, top, TileKind.Trap);
            placed += TryPlace(floor, right, top, TileKind.Trap);
            return placed;
        }

        private static int ApplyElementalCross(Floor floor, RoomNode room)
        {
            GridPos c = room.Center;
            int placed = 0;
            placed += TryPlace(floor, c.X - 2, c.Y, TileKind.Fire);
            placed += TryPlace(floor, c.X + 2, c.Y, TileKind.Ice);
            placed += TryPlace(floor, c.X, c.Y - 2, TileKind.Poison);
            placed += TryPlace(floor, c.X, c.Y + 2, TileKind.Trap);
            return placed;
        }

        private static int ApplyFrozenRing(Floor floor, RoomNode room)
        {
            int placed = 0;
            int minX = room.X + 2;
            int maxX = room.X + room.Width - 3;
            int minY = room.Y + 2;
            int maxY = room.Y + room.Height - 3;

            for (int x = minX; x <= maxX; x++)
            {
                placed += TryPlace(floor, x, minY, TileKind.Ice);
                placed += TryPlace(floor, x, maxY, TileKind.Ice);
            }

            for (int y = minY + 1; y < maxY; y++)
            {
                placed += TryPlace(floor, minX, y, TileKind.Ice);
                placed += TryPlace(floor, maxX, y, TileKind.Ice);
            }

            return placed;
        }

        private static int ApplyPoisonCorners(Floor floor, RoomNode room)
        {
            int placed = 0;
            int left = room.X + 1;
            int right = room.X + room.Width - 2;
            int bottom = room.Y + 1;
            int top = room.Y + room.Height - 2;

            placed += TryPlace(floor, left, bottom, TileKind.Poison);
            placed += TryPlace(floor, right, bottom, TileKind.Poison);
            placed += TryPlace(floor, left, top, TileKind.Poison);
            placed += TryPlace(floor, right, top, TileKind.Poison);
            return placed;
        }

        private static int ApplyFireGauntlet(Floor floor, RoomNode room)
        {
            int placed = 0;
            GridPos c = room.Center;
            for (int offset = -2; offset <= 2; offset += 2)
            {
                if (offset == 0) continue;
                placed += TryPlace(floor, c.X + offset, c.Y - 1, TileKind.Fire);
                placed += TryPlace(floor, c.X + offset, c.Y + 1, TileKind.Fire);
            }

            return placed;
        }

        private static int TryPlace(Floor floor, int x, int y, TileKind kind)
        {
            if (!floor.IsInBounds(x, y)) return 0;

            var pos = new GridPos(x, y);
            if (pos == floor.StartPosition || pos == floor.ExitPosition) return 0;
            if (floor.GetTile(x, y).Type != TileType.Floor) return 0;

            floor.SetTile(x, y, kind);
            return 1;
        }
    }
}
