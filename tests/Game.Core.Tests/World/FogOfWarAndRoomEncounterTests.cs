using System;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public sealed class FogOfWarAndRoomEncounterTests
    {
        [Test]
        public void FogOfWarMap_UpdateVision_RevealsVisibleTilesBlocksBehindWallsAndDowngradesToExplored()
        {
            // Arrange: 15x15 floor with an open room and an opaque wall pillar at (6, 5)
            var floor = new Floor(1, 15, 15);
            floor.AddRoom(new RoomNode(0, 1, 1, 13, 13, RoomType.Normal));
            floor.SetTile(6, 5, TileKind.Wall);

            var fog = new FogOfWarMap(floor);

            // Act: look from (4, 5) with radius 4
            fog.UpdateVision(new GridPos(4, 5), visionRadius: 4);

            // Assert: origin & adjacent floor visible; tile behind wall (7, 5) stays Unexplored
            Assert.AreEqual(TileVisibility.Visible, fog.GetVisibility(4, 5));
            Assert.AreEqual(TileVisibility.Visible, fog.GetVisibility(5, 5));
            Assert.AreEqual(TileVisibility.Unexplored, fog.GetVisibility(7, 5));
            Assert.Greater(fog.ExploredTileCount, 0);

            // Act: move far away to (12, 12) -> old visible cell (4, 5) becomes Explored
            fog.UpdateVision(new GridPos(12, 12), visionRadius: 2);
            Assert.AreEqual(TileVisibility.Explored, fog.GetVisibility(4, 5));
            Assert.AreEqual(TileVisibility.Visible, fog.GetVisibility(12, 12));
        }

        [Test]
        public void RoomEncounterDirector_ActivatesOnEntryClearsOnLastEnemyKilledAndUpdatesPityRoller()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var floor = new Floor(1, 20, 20);
            var startRoom = new RoomNode(0, 1, 1, 5, 5, RoomType.Start);
            var combatRoom = new RoomNode(1, 8, 8, 6, 6, RoomType.Normal);
            Guid enemy1 = Guid.NewGuid();
            Guid enemy2 = Guid.NewGuid();
            combatRoom.AddEnemy(enemy1);
            combatRoom.AddEnemy(enemy2);

            floor.AddRoom(startRoom);
            floor.AddRoom(combatRoom);

            var roller = new LootRoller(new[] { new LootTableEntry(LootCategory.Weapon, 100) }, new Random(1));
            using var director = new RoomEncounterDirector(floor, spyBus, roller);

            // Act: player enters combat room -> Locked -> Active
            director.OnPlayerEnteredCell(10, 10);
            Assert.AreEqual(RoomState.Active, combatRoom.State);

            // Kill enemy 1 -> still Active
            spyBus.Publish(new EnemyKilledEvent(enemy1, "Goblin", new GridPos(10, 10), 20));
            Assert.AreEqual(RoomState.Active, combatRoom.State);

            // Kill enemy 2 -> automatically transitions Active -> Cleared and notifies LootRoller
            spyBus.Publish(new EnemyKilledEvent(enemy2, "Goblin", new GridPos(11, 10), 20));

            // Assert
            Assert.AreEqual(RoomState.Cleared, combatRoom.State);
            Assert.IsTrue(director.AreAllRoomsCleared);
            Assert.AreEqual(1, roller.RoomsWithoutHealthPotion);
        }

        [Test]
        public void RoomEncounterDirector_SealsPerimeterDoorsOnEntryAndReopensWhenCleared()
        {
            // Arrange: real generated square-room dungeon with perimeter Door tiles
            var spyBus = new SpyGameEventBus();
            Floor floor = new DungeonGenerator(new Random(42)).Generate(1, 48, 48, maxBspDepth: 3);
            RoomNode combatRoom = floor.Rooms[1];
            Guid enemyId = Guid.NewGuid();
            combatRoom.AddEnemy(enemyId);

            // Locate at least one Door tile on combatRoom's perimeter
            GridPos? doorPos = FindPerimeterDoor(floor, combatRoom);
            Assert.IsTrue(doorPos.HasValue, "Generated square room must have at least one perimeter Door.");
            Assert.IsTrue(floor.IsWalkable(doorPos.Value.X, doorPos.Value.Y));

            using var director = new RoomEncounterDirector(floor, spyBus);

            // Act 1: player enters combatRoom -> door locks into LockedDoor (not walkable!)
            director.OnPlayerEnteredCell(combatRoom.Center.X, combatRoom.Center.Y);
            Assert.AreEqual(RoomState.Active, combatRoom.State);
            Assert.AreEqual(TileType.LockedDoor, floor.GetTile(doorPos.Value.X, doorPos.Value.Y).Type);
            Assert.IsFalse(floor.IsWalkable(doorPos.Value.X, doorPos.Value.Y));

            // Act 2: kill the last enemy -> room clears & door unlocks back to walkable Door!
            spyBus.Publish(new EnemyKilledEvent(enemyId, "Goblin", combatRoom.Center, 20));
            Assert.AreEqual(RoomState.Cleared, combatRoom.State);
            Assert.AreEqual(TileType.Door, floor.GetTile(doorPos.Value.X, doorPos.Value.Y).Type);
            Assert.IsTrue(floor.IsWalkable(doorPos.Value.X, doorPos.Value.Y));
        }

        private static GridPos? FindPerimeterDoor(Floor floor, RoomNode room)
        {
            for (int x = room.X; x < room.X + room.Width; x++)
            {
                if (floor.GetTile(x, room.Y - 1).Type == TileType.Door) return new GridPos(x, room.Y - 1);
                if (floor.GetTile(x, room.Y + room.Height).Type == TileType.Door) return new GridPos(x, room.Y + room.Height);
            }

            for (int y = room.Y; y < room.Y + room.Height; y++)
            {
                if (floor.GetTile(room.X - 1, y).Type == TileType.Door) return new GridPos(room.X - 1, y);
                if (floor.GetTile(room.X + room.Width, y).Type == TileType.Door) return new GridPos(room.X + room.Width, y);
            }

            return null;
        }
    }
}
