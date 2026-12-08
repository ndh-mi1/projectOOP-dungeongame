using System;
using System.Collections.Generic;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public sealed class HazardPlacerTests
    {
        [Test]
        public void Populate_ForgeBiome_PlacesLavaAndTrapsButProtectsStartAndExitSafeZones()
        {
            // Arrange
            var floor = new DungeonGenerator(new Random(101)).Generate(floorNumber: 4, width: 50, height: 50, maxBspDepth: 4);
            var placer = new HazardPlacer(new Random(202));

            // Act
            HazardPlacementReport report = placer.Populate(floor, "Forge", hazardDensity: 0.25f);

            // Assert
            Assert.Greater(report.TotalHazards, 0);
            Assert.AreEqual(0, report.WaterCount, "Forge biome should not spawn water hazards.");
            Assert.Greater(report.LavaCount + report.FireCount, 0);

            Assert.AreEqual(TileType.Floor, floor.GetTile(floor.StartPosition.X, floor.StartPosition.Y).Type);
            Assert.AreEqual(TileType.StairsDown, floor.GetTile(floor.ExitPosition.X, floor.ExitPosition.Y).Type);

            // Verify 1-tile safe zone around StartPosition has zero Lava/Trap
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    TileType t = floor.GetTile(floor.StartPosition.X + dx, floor.StartPosition.Y + dy).Type;
                    Assert.AreNotEqual(TileType.Lava, t);
                    Assert.AreNotEqual(TileType.Trap, t);
                }
            }
        }

        [Test]
        public void Populate_CryoBiome_PlacesWaterAndTrapsWithoutLava()
        {
            // Arrange
            var floor = new DungeonGenerator(new Random(55)).Generate(floorNumber: 3, width: 50, height: 50, maxBspDepth: 4);
            var placer = new HazardPlacer(new Random(66));

            // Act
            HazardPlacementReport report = placer.Populate(floor, "Cryo", hazardDensity: 0.20f);

            // Assert
            Assert.Greater(report.IceCount + report.WaterCount, 0);
            Assert.AreEqual(0, report.LavaCount);
        }

        [Test]
        public void Populate_InvalidDensity_ThrowsArgumentOutOfRangeException()
        {
            // Arrange
            var floor = new Floor(1, 20, 20);
            var placer = new HazardPlacer(new Random(1));

            // Act & Assert
            Assert.Throws<ArgumentOutOfRangeException>(() => placer.Populate(floor, "Crypt", -0.1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => placer.Populate(floor, "Crypt", 0.6f));
        }
    }

    [TestFixture]
    public sealed class FloorProgressionServiceTests
    {
        private static LevelCatalogData CreateSampleCatalog()
        {
            var catalog = new LevelCatalogData();
            string[] biomes = { "Crypt", "Fungal", "Cryo", "Forge", "Crypt", "Storm", "Crystal", "Crystal" };
            for (int i = 1; i <= 8; i++)
            {
                catalog.Levels.Add(new LevelDefinition
                {
                    Id = $"floor_{i:00}",
                    FloorNumber = i,
                    Name = $"Floor {i}",
                    Mode = "Story",
                    Biome = biomes[i - 1],
                    Width = 45,
                    Height = 45,
                    MaxBspDepth = 3,
                    EnemyBudget = 4 + (i * 2),
                    HasBoss = i == 3 || i == 6 || i == 8,
                    BossType = i == 3 ? "CryoWardenBoss" : i == 6 ? "ForgeTitanBoss" : i == 8 ? "DarkKnightBoss" : "",
                    HazardDensity = 0.05f
                });
            }

            catalog.Levels.Add(new LevelDefinition
            {
                Id = "mode_endless",
                FloorNumber = 1,
                Name = "Endless Descent",
                Mode = "Endless",
                Biome = "Crystal",
                Width = 50,
                Height = 50,
                MaxBspDepth = 3,
                EnemyBudget = 12,
                HazardDensity = 0.08f
            });

            catalog.Levels.Add(new LevelDefinition
            {
                Id = "mode_boss_rush",
                FloorNumber = 1,
                Name = "Boss Rush Arena",
                Mode = "BossRush",
                Biome = "Forge",
                Width = 40,
                Height = 40,
                MaxBspDepth = 2,
                EnemyBudget = 1,
                HasBoss = true,
                BossType = "DarkKnightBoss",
                HazardDensity = 0.05f
            });

            return catalog;
        }

        [Test]
        public void StoryMode_AdvancesThrough8FloorsPublishesEventsAndStopsAtFinalFloor()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var service = new FloorProgressionService(CreateSampleCatalog(), GameMode.Story, baseSeed: 42, eventBus: spyBus);

            // Act: advance from floor 1 to floor 8
            for (int expectedFloor = 2; expectedFloor <= 8; expectedFloor++)
            {
                Assert.IsTrue(service.TryAdvanceFloor(out FloorDescriptor next));
                Assert.AreEqual(expectedFloor, next.FloorNumber);
            }

            // Assert: floor 8 is final with DarkKnightBoss; cannot advance further
            FloorDescriptor finalDesc = service.GetCurrentDescriptor();
            Assert.IsTrue(finalDesc.IsFinalFloor);
            Assert.IsTrue(finalDesc.HasBoss);
            Assert.AreEqual("DarkKnightBoss", finalDesc.BossType);
            Assert.IsFalse(service.TryAdvanceFloor(out FloorDescriptor beyondFinal));
            Assert.IsNull(beyondFinal);
            Assert.AreEqual(7, spyBus.PublishedEvents.Count);
        }

        [Test]
        public void EndlessDescent_NeverEndsScalesDifficultyAndSpawnsBossEveryThirdFloor()
        {
            // Arrange
            var service = new FloorProgressionService(CreateSampleCatalog(), GameMode.EndlessDescent, baseSeed: 7);
            float prevDifficulty = service.GetCurrentDescriptor().DifficultyMultiplier;

            // Act & Assert across floors 2..9
            for (int f = 2; f <= 9; f++)
            {
                Assert.IsTrue(service.TryAdvanceFloor(out FloorDescriptor desc));
                Assert.IsFalse(desc.IsFinalFloor);
                Assert.Greater(desc.DifficultyMultiplier, prevDifficulty);
                Assert.AreEqual(f % 3 == 0, desc.HasBoss, $"Boss cadence mismatch on floor {f}");
                prevDifficulty = desc.DifficultyMultiplier;
            }
        }

        [Test]
        public void BossRush_CyclesThreeBossesAndGeneratesConnectedDeterministicArenas()
        {
            // Arrange
            var serviceA = new FloorProgressionService(CreateSampleCatalog(), GameMode.BossRush, baseSeed: 99);
            var serviceB = new FloorProgressionService(CreateSampleCatalog(), GameMode.BossRush, baseSeed: 99);

            // Act: generate floor 1 on both services
            GeneratedFloorBundle bundleA = serviceA.GenerateCurrentFloor();
            GeneratedFloorBundle bundleB = serviceB.GenerateCurrentFloor();

            // Assert deterministic generation
            Assert.AreEqual("CryoWardenBoss", bundleA.Descriptor.BossType);
            Assert.AreEqual(bundleA.FloorSeed, bundleB.FloorSeed);
            Assert.AreEqual(bundleA.Floor.Rooms.Count, bundleB.Floor.Rooms.Count);
            Assert.AreEqual(bundleA.Hazards.TotalHazards, bundleB.Hazards.TotalHazards);

            // Advance through remaining 2 bosses
            Assert.IsTrue(serviceA.TryAdvanceFloor(out FloorDescriptor boss2));
            Assert.AreEqual("ForgeTitanBoss", boss2.BossType);
            Assert.IsTrue(serviceA.TryAdvanceFloor(out FloorDescriptor boss3));
            Assert.AreEqual("DarkKnightBoss", boss3.BossType);
            Assert.IsTrue(boss3.IsFinalFloor);
            Assert.IsFalse(serviceA.TryAdvanceFloor(out _));
        }
    }
}
