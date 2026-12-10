using System;
using Game.Core.Contracts;
using Game.Core.Events;
using Game.Core.Items;

namespace Game.Core.World
{
    public sealed class RoomStateChangedEvent
    {
        public int RoomId { get; }
        public RoomType RoomType { get; }
        public RoomState NewState { get; }

        public RoomStateChangedEvent(int roomId, RoomType roomType, RoomState newState)
        {
            RoomId = roomId;
            RoomType = roomType;
            NewState = newState;
        }
    }

    /// <summary>
    /// Coordinates Soul-Knight-style room combat encounters across a <see cref="Floor"/>:
    /// entering a locked combat room seals all perimeter <see cref="TileKind.Door"/> gates into
    /// <see cref="TileKind.LockedDoor"/> (<c>IsWalkable == false</c>); clearing every enemy in the room
    /// unlocks all perimeter gates back to <see cref="TileKind.Door"/> (<c>IsWalkable == true</c>),
    /// publishes <see cref="RoomStateChangedEvent"/>, and notifies <see cref="LootRoller"/>.
    /// </summary>
    public sealed class RoomEncounterDirector : IDisposable
    {
        private readonly Floor _floor;
        private readonly IGameEventBus _eventBus;
        private readonly LootRoller _lootRoller;
        private bool _disposed;

        public int ClearedRoomsCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _floor.Rooms.Count; i++)
                {
                    if (_floor.Rooms[i].State == RoomState.Cleared) count++;
                }

                return count;
            }
        }

        public bool AreAllRoomsCleared => _floor.Rooms.Count > 0 && ClearedRoomsCount == _floor.Rooms.Count;

        public RoomEncounterDirector(Floor floor, IGameEventBus eventBus, LootRoller lootRoller = null)
        {
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _lootRoller = lootRoller;

            _eventBus.Subscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }

        /// <summary>
        /// Activates the room containing (<paramref name="tileX"/>, <paramref name="tileY"/>) if it is Locked:
        /// seals all perimeter doors into <see cref="TileKind.LockedDoor"/> while enemies remain alive.
        /// If the room has zero enemies, clears it immediately and leaves doors open.
        /// </summary>
        public RoomNode OnPlayerEnteredCell(int tileX, int tileY)
        {
            RoomNode room = _floor.GetRoomAt(tileX, tileY);
            if (room == null || room.State != RoomState.Locked)
            {
                return room;
            }

            if (room.Activate())
            {
                _eventBus.Publish(new RoomStateChangedEvent(room.Id, room.Type, RoomState.Active));

                if (room.EnemyIds.Count == 0 && room.Clear())
                {
                    SetRoomPerimeterDoors(room, TileKind.Door);
                    _eventBus.Publish(new RoomStateChangedEvent(room.Id, room.Type, RoomState.Cleared));
                    _lootRoller?.RecordRoomCleared(droppedHealthPotion: false);
                }
                else
                {
                    SetRoomPerimeterDoors(room, TileKind.LockedDoor);
                }
            }

            return room;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _eventBus.Unsubscribe<EnemyKilledEvent>(HandleEnemyKilled);
        }

        private void HandleEnemyKilled(EnemyKilledEvent evt)
        {
            if (evt == null) return;

            for (int i = 0; i < _floor.Rooms.Count; i++)
            {
                RoomNode room = _floor.Rooms[i];
                if (room.State != RoomState.Active) continue;

                if (room.MarkEnemyDefeated(evt.EnemyId))
                {
                    if (room.State == RoomState.Cleared)
                    {
                        SetRoomPerimeterDoors(room, TileKind.Door);
                        _eventBus.Publish(new RoomStateChangedEvent(room.Id, room.Type, RoomState.Cleared));
                        _lootRoller?.RecordRoomCleared(droppedHealthPotion: false);
                    }

                    break;
                }
            }
        }

        /// <summary>
        /// Updates all door tiles immediately bordering <paramref name="room"/> to either
        /// <see cref="TileKind.LockedDoor"/> (sealed) or <see cref="TileKind.Door"/> (open).
        /// </summary>
        private void SetRoomPerimeterDoors(RoomNode room, TileKind targetDoorKind)
        {
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                TrySwitchDoorTile(x, room.Y - 1, targetDoorKind);
                TrySwitchDoorTile(x, room.Y + room.Height, targetDoorKind);
            }

            for (int y = room.Y; y < room.Y + room.Height; y++)
            {
                TrySwitchDoorTile(room.X - 1, y, targetDoorKind);
                TrySwitchDoorTile(room.X + room.Width, y, targetDoorKind);
            }
        }

        private void TrySwitchDoorTile(int x, int y, TileKind targetDoorKind)
        {
            if (!_floor.IsInBounds(x, y)) return;

            TileType current = _floor.GetTile(x, y).Type;
            if (current == TileType.Door || current == TileType.LockedDoor)
            {
                _floor.SetTile(x, y, targetDoorKind);
            }
        }
    }
}
