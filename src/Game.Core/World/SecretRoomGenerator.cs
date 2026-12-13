using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Items;
using Game.Core.ValueObjects;

namespace Game.Core.World
{
    public sealed class SecretRoomDiscoveredEvent
    {
        public int SecretRoomId { get; }
        public GridPos DoorPosition { get; }

        public SecretRoomDiscoveredEvent(int secretRoomId, GridPos doorPosition)
        {
            SecretRoomId = secretRoomId;
            DoorPosition = doorPosition;
        }
    }

    /// <summary>
    /// Represents a hidden secret chamber sealed behind a crackable wall tile until discovered.
    /// </summary>
    public sealed class SecretPassage
    {
        public GridPos CrackableWallPosition { get; }
        public RoomNode SecretRoom { get; }
        public TreasureChest RewardChest { get; }
        public bool IsRevealed { get; private set; }

        public SecretPassage(GridPos crackableWallPosition, RoomNode secretRoom, TreasureChest rewardChest)
        {
            CrackableWallPosition = crackableWallPosition;
            SecretRoom = secretRoom ?? throw new ArgumentNullException(nameof(secretRoom));
            RewardChest = rewardChest ?? throw new ArgumentNullException(nameof(rewardChest));
        }

        internal void MarkRevealed() => IsRevealed = true;
    }

    /// <summary>
    /// Carves a hidden 3x3 or 5x5 secret treasure alcove adjacent to an existing square room,
    /// sealed behind a single <see cref="TileKind.Wall"/> tile until the player inspects/cracks it.
    /// </summary>
    public sealed class SecretRoomGenerator
    {
        private readonly IGameEventBus _eventBus;

        public SecretRoomGenerator(IGameEventBus eventBus = null)
        {
            _eventBus = eventBus;
        }

        /// <summary>
        /// Attempts to place a hidden secret room bordered by solid wall space on <paramref name="floor"/>.
        /// Returns null if the floor has no remaining solid wall alcove.
        /// </summary>
        public SecretPassage TryPlaceSecretRoom(Floor floor, LootFactoryBase chestLootFactory)
        {
            if (floor == null) throw new ArgumentNullException(nameof(floor));
            if (chestLootFactory == null) throw new ArgumentNullException(nameof(chestLootFactory));

            const int alcoveSize = 3;

            for (int i = 0; i < floor.Rooms.Count; i++)
            {
                RoomNode host = floor.Rooms[i];
                if (TryCarveEastAlcove(floor, host, alcoveSize, chestLootFactory, out SecretPassage east)) return east;
                if (TryCarveNorthAlcove(floor, host, alcoveSize, chestLootFactory, out SecretPassage north)) return north;
            }

            return null;
        }

        /// <summary>
        /// Reveals <paramref name="passage"/> if <paramref name="actorPosition"/> is adjacent to the crackable wall:
        /// turns the wall into a walkable <see cref="TileKind.Door"/>, reveals the secret room in fog-of-war,
        /// and publishes <see cref="SecretRoomDiscoveredEvent"/>.
        /// </summary>
        public bool TryReveal(Floor floor, SecretPassage passage, GridPos actorPosition, FogOfWarMap fog = null)
        {
            if (floor == null) throw new ArgumentNullException(nameof(floor));
            if (passage == null || passage.IsRevealed) return false;

            if (actorPosition.ManhattanDistance(passage.CrackableWallPosition) > 1)
            {
                return false;
            }

            floor.SetTile(passage.CrackableWallPosition.X, passage.CrackableWallPosition.Y, TileKind.Door);
            passage.MarkRevealed();
            fog?.RevealRoom(passage.SecretRoom);
            _eventBus?.Publish(new SecretRoomDiscoveredEvent(passage.SecretRoom.Id, passage.CrackableWallPosition));
            return true;
        }

        private bool TryCarveEastAlcove(Floor floor, RoomNode host, int size, LootFactoryBase factory, out SecretPassage passage)
        {
            int wallX = host.X + host.Width;
            int roomX = wallX + 1;
            int roomY = host.Center.Y - (size / 2);

            if (!IsSolidWallBlock(floor, roomX - 1, roomY - 1, size + 2, size + 2, skipX: wallX - 1))
            {
                passage = null;
                return false;
            }

            var secretRoom = new RoomNode(900 + floor.Rooms.Count, roomX, roomY, size, size, RoomType.Treasure);
            floor.AddRoom(secretRoom);
            // Re-seal the separating crackable wall explicitly
            var wallPos = new GridPos(wallX, host.Center.Y);
            floor.SetTile(wallPos.X, wallPos.Y, TileKind.Wall);

            var chest = new TreasureChest(secretRoom.Center, factory, _eventBus);
            passage = new SecretPassage(wallPos, secretRoom, chest);
            return true;
        }

        private bool TryCarveNorthAlcove(Floor floor, RoomNode host, int size, LootFactoryBase factory, out SecretPassage passage)
        {
            int wallY = host.Y + host.Height;
            int roomY = wallY + 1;
            int roomX = host.Center.X - (size / 2);

            if (!IsSolidWallBlock(floor, roomX - 1, roomY - 1, size + 2, size + 2, skipY: wallY - 1))
            {
                passage = null;
                return false;
            }

            var secretRoom = new RoomNode(900 + floor.Rooms.Count, roomX, roomY, size, size, RoomType.Treasure);
            floor.AddRoom(secretRoom);
            var wallPos = new GridPos(host.Center.X, wallY);
            floor.SetTile(wallPos.X, wallPos.Y, TileKind.Wall);

            var chest = new TreasureChest(secretRoom.Center, factory, _eventBus);
            passage = new SecretPassage(wallPos, secretRoom, chest);
            return true;
        }

        private static bool IsSolidWallBlock(Floor floor, int startX, int startY, int w, int h, int skipX = -1, int skipY = -1)
        {
            if (startX < 0 || startY < 0 || startX + w > floor.Width || startY + h > floor.Height)
            {
                return false;
            }

            for (int x = startX; x < startX + w; x++)
            {
                for (int y = startY; y < startY + h; y++)
                {
                    if (x == skipX || y == skipY) continue;
                    if (floor.GetTile(x, y).Type != TileType.Wall) return false;
                }
            }

            return true;
        }
    }
}
