using System;
using System.IO;
using Game.Core.Entities;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Infrastructure.Storage;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    /// <summary>
    /// Disk-level integration tests for <see cref="FileSaveStorage"/> and <see cref="JsonSaveSerializer"/>.
    /// Simulates full app restart, atomic overwrite, corrupt disk file recovery, and path traversal defense.
    /// </summary>
    [TestFixture]
    public sealed class FileSaveStorageIntegrationTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "CrystalDepths_Test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }

        [Test]
        public void SaveThenRestartApp_RealDiskJson_Restores100PercentStateAndLeavesNoTempFiles()
        {
            // Arrange: Session 1 writes to disk
            var storage1 = new FileSaveStorage(_tempDir);
            var serializer1 = new JsonSaveSerializer();
            var saveManager1 = new SaveManager(storage1, serializer1);

            var player = new RoguePlayer("CongHuy", 7.5f, 9.25f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            player.TakeDamage(new DamageInfo(30));

            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Frost Hammer", 16, DamageType.Physical, 0.1f, isBlunt: true, ItemRarity.Rare));
            equipment.Enchant(w => new FrostEnchantment(w));

            var inventory = new Inventory(6);
            inventory.AddItem(new HealthPotion(35));

            var floor = new DungeonGenerator(new Random(99)).Generate(floorNumber: 4, width: 40, height: 40, maxBspDepth: 3);
            GameSaveData snapshot = SaveManager.CaptureSnapshot(player, equipment, inventory, floor, dungeonSeed: 99, gold: 175);

            // Act: save twice (tests atomic overwrite), then simulate app restart with fresh instances
            saveManager1.Save("run1", snapshot);
            saveManager1.Save("run1", snapshot);

            var storage2 = new FileSaveStorage(_tempDir);
            var saveManager2 = new SaveManager(storage2, new JsonSaveSerializer());
            GameSaveData reloaded = saveManager2.Load("run1");

            // Assert
            Assert.AreEqual(4, reloaded.FloorNumber);
            Assert.AreEqual(99, reloaded.DungeonSeed);
            Assert.AreEqual(175, reloaded.Gold);
            Assert.AreEqual(70, reloaded.Player.CurrentHealth);
            Assert.AreEqual(1, reloaded.Inventory.Count);
            CollectionAssert.AreEqual(new[] { "Frost" }, reloaded.Equipment.Enchantments);
            Assert.AreEqual(0, Directory.GetFiles(_tempDir, "*.tmp").Length, "Atomic write must not leave .tmp files.");
        }

        [Test]
        public void CorruptDiskFile_TryLoadFailsGracefullyWithoutCrash()
        {
            // Arrange
            var storage = new FileSaveStorage(_tempDir);
            var saveManager = new SaveManager(storage, new JsonSaveSerializer());
            File.WriteAllText(Path.Combine(_tempDir, "save_corrupt.json"), "{ truncated...");

            // Act
            bool ok = saveManager.TryLoad("corrupt", out GameSaveData data, out string error);

            // Assert
            Assert.IsFalse(ok);
            Assert.IsNull(data);
            Assert.IsFalse(string.IsNullOrWhiteSpace(error));
        }

        [Test]
        public void FileSaveStorage_PathTraversalKey_ThrowsArgumentException()
        {
            // Arrange
            var storage = new FileSaveStorage(_tempDir);

            // Act & Assert
            Assert.Throws<ArgumentException>(() => storage.Write("../escape", "{}"));
            Assert.Throws<ArgumentException>(() => storage.Write("sub/dir", "{}"));
            Assert.Throws<ArgumentException>(() => storage.Exists("C:bad"));
        }
    }
}
