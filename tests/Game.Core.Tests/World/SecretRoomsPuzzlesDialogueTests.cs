using System;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public sealed class SecretRoomsPuzzlesDialogueTests
    {
        [Test]
        public void SecretRoomGenerator_CarvesSealedAlcoveAndRevealsDoorWhenAdjacent()
        {
            // Arrange: 30x30 floor with a centered room surrounded by thick solid walls
            var spyBus = new SpyGameEventBus();
            var floor = new Floor(1, 30, 30);
            floor.AddRoom(new RoomNode(0, 8, 8, 7, 7, RoomType.Start));
            var fog = new FogOfWarMap(floor);
            var secretGen = new SecretRoomGenerator(spyBus);

            // Act 1: place secret alcove -> separating wall is solid (unwalkable)
            SecretPassage passage = secretGen.TryPlaceSecretRoom(floor, new TreasureChestLootFactory());
            Assert.IsNotNull(passage);
            Assert.IsFalse(passage.IsRevealed);
            Assert.IsFalse(floor.IsWalkable(passage.CrackableWallPosition.X, passage.CrackableWallPosition.Y));

            // Act 2: player too far away cannot reveal
            Assert.IsFalse(secretGen.TryReveal(floor, passage, new GridPos(0, 0), fog));

            // Act 3: player stands adjacent -> wall cracks open into Door, room revealed in FogOfWar
            var adjacent = new GridPos(passage.CrackableWallPosition.X - 1, passage.CrackableWallPosition.Y);
            if (adjacent.ManhattanDistance(passage.CrackableWallPosition) > 1)
            {
                adjacent = new GridPos(passage.CrackableWallPosition.X, passage.CrackableWallPosition.Y - 1);
            }

            Assert.IsTrue(secretGen.TryReveal(floor, passage, adjacent, fog));
            Assert.IsTrue(passage.IsRevealed);
            Assert.IsTrue(floor.IsWalkable(passage.CrackableWallPosition.X, passage.CrackableWallPosition.Y));
            Assert.AreEqual(TileType.Door, floor.GetTile(passage.CrackableWallPosition.X, passage.CrackableWallPosition.Y).Type);
            Assert.AreNotEqual(TileVisibility.Unexplored, fog.GetVisibility(passage.SecretRoom.Center.X, passage.SecretRoom.Center.Y));
            Assert.AreEqual(1, spyBus.PublishedEvents.Count);
        }

        [Test]
        public void PressurePlatePuzzle_ResetsOnWrongOrderAndSolvesOnExactSequence()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var p1 = new GridPos(2, 2);
            var p2 = new GridPos(4, 2);
            var p3 = new GridPos(6, 2);
            var puzzle = new PressurePlatePuzzle("crystal_plates", new[] { p1, p2, p3 }, spyBus);

            // Act 1: step p1 then wrong p3 -> resets progress & increments WrongAttemptCount
            Assert.IsTrue(puzzle.StepOn(p1));
            Assert.AreEqual(1, puzzle.CurrentStepIndex);
            Assert.IsFalse(puzzle.StepOn(p3));
            Assert.AreEqual(0, puzzle.CurrentStepIndex);
            Assert.AreEqual(1, puzzle.WrongAttemptCount);

            // Act 2: step exact order p1 -> p2 -> p3
            Assert.IsTrue(puzzle.StepOn(p1));
            Assert.IsTrue(puzzle.StepOn(p2));
            Assert.IsTrue(puzzle.StepOn(p3));

            // Assert solved and PuzzleSolvedEvent published
            Assert.IsTrue(puzzle.IsSolved);
            Assert.AreEqual(1, spyBus.PublishedEvents.Count);
            Assert.IsFalse(puzzle.StepOn(p1), "Solved puzzle ignores further steps.");
        }

        [Test]
        public void CrystalSageDialogue_FiltersOptionByGoldExecutesBlessingAndEndsCleanly()
        {
            // Arrange: player wounded & low mana with 50 gold
            var player = new RoguePlayer("Huy", 0f, 0f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            player.TakeDamage(new DamageInfo(50));
            player.ConsumeMana(40);
            var wallet = new Wallet(50);

            DialogueSession session = DungeonNpcDialogueFactory.CreateCrystalSageDialogue(new DialogueContext(player, wallet, currentFloor: 2));

            // Act: option 0 is Crystal Blessing (-30g: +40 HP & Full Mana)
            Assert.AreEqual(3, session.GetAvailableOptions().Count);
            Assert.IsTrue(session.ChooseOption(0));

            // Assert blessing applied & moved to "blessed" node
            Assert.AreEqual(20, wallet.Gold);
            Assert.AreEqual(90, player.CurrentHealth);
            Assert.AreEqual(50, player.CurrentMana);
            Assert.AreEqual("blessed", session.CurrentNode.NodeId);

            // Choose farewell -> ends cleanly
            Assert.IsTrue(session.ChooseOption(0));
            Assert.IsTrue(session.IsEnded);
        }
    }
}
