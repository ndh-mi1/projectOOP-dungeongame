using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Entities;
using Game.Core.Exceptions;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Storage
{
    [TestFixture]
    public class SaveManagerTests
    {
        private InMemorySaveStorage _storage;
        private TestJsonSerializer _serializer;
        private SaveManager _saveManager;

        [SetUp]
        public void SetUp()
        {
            _storage = new InMemorySaveStorage();
            _serializer = new TestJsonSerializer();
            _saveManager = new SaveManager(_storage, _serializer);
        }

        [Test]
        public void SaveAndLoad_FullTV1AndTV2Snapshot_Restores100PercentState()
        {
            // Arrange: build live TV1 + TV2 objects
            var player = new RoguePlayer("Huy", 12.5f, 8.25f, maxHealth: 100, baseSpeed: 5.5f, maxMana: 50);
            player.TakeDamage(new DamageInfo(25));
            player.ConsumeMana(15);
            player.GainExperience(40);

            var equipment = new EquipmentSlots();
            equipment.EquipWeapon(new Weapon("Crystal Blade", 14, DamageType.Physical, critChance: 0.1f, rarity: ItemRarity.Rare));
            equipment.Enchant(w => new FireEnchantment(w));
            equipment.Enchant(w => new SharpnessEnchantment(w));
            equipment.EquipArmor(new Armor("Iron Mail", 7, ItemRarity.Uncommon));

            var inventory = new Inventory(capacity: 6);
            inventory.AddItem(new HealthPotion(30));
            inventory.AddItem(new ManaPotion(25));
            inventory.AddItem(new Weapon("Backup Dagger", 6));

            var generator = new DungeonGenerator(new Random(77));
            Floor floor = generator.Generate(floorNumber: 3, width: 40, height: 40, maxBspDepth: 3);
            floor.Rooms[0].Activate();
            floor.Rooms[0].Clear();

            var goblin = new Enemy("Goblin", "Goblin", 15f, 10f, maxHealth: 40, baseSpeed: 3f, experienceReward: 25, initialAI: new ChaseAI());
            goblin.TakeDamage(new DamageInfo(12));
            var enemies = new List<Enemy> { goblin };

            GameSaveData snapshot = SaveManager.CaptureSnapshot(
                player, equipment, inventory, floor, dungeonSeed: 77,
                enemies: enemies, elapsedSeconds: 123.5f, crystalShards: 2,
                enemiesDefeated: 14, bossesDefeated: 1, gold: 250);

            // Act: save to JSON and load back
            _saveManager.Save("slot1", snapshot);
            GameSaveData loaded = _saveManager.Load("slot1");

            RoguePlayer restoredPlayer = SaveManager.RestorePlayer(loaded.Player);
            var restoredEquipment = new EquipmentSlots();
            SaveManager.RestoreEquipment(loaded.Equipment, restoredEquipment);
            var restoredInventory = new Inventory(capacity: 6);
            SaveManager.RestoreInventory(loaded.Inventory, restoredInventory);

            // Assert TV1 state
            Assert.AreEqual("Huy", restoredPlayer.Name);
            Assert.AreEqual(12.5f, restoredPlayer.PositionX, 0.001f);
            Assert.AreEqual(8.25f, restoredPlayer.PositionY, 0.001f);
            Assert.AreEqual(75, restoredPlayer.CurrentHealth);
            Assert.AreEqual(35, restoredPlayer.CurrentMana);
            Assert.AreEqual(40, restoredPlayer.Experience);
            Assert.AreEqual(1, loaded.Enemies.Count);
            Assert.AreEqual(28, loaded.Enemies[0].CurrentHealth);
            Assert.AreEqual("Chase", loaded.Enemies[0].BehaviorName);

            // Assert TV2 state
            Assert.AreEqual(3, loaded.FloorNumber);
            Assert.AreEqual(77, loaded.DungeonSeed);
            Assert.AreEqual(2, loaded.CrystalShardsCollected);
            Assert.AreEqual(250, loaded.Gold);
            Assert.AreEqual("Crystal Blade", restoredEquipment.WeaponItem.Name);
            Assert.AreEqual(22, restoredEquipment.ActiveWeapon.BaseDamage); // 14 + 5 (Fire) + 3 (Sharp)
            Assert.AreEqual(DamageType.Fire, restoredEquipment.ActiveWeapon.DamageType);
            CollectionAssert.AreEqual(new[] { "Fire", "Sharp" }, restoredEquipment.ActiveWeapon.EnchantmentNames);
            Assert.AreEqual(7, restoredEquipment.TotalArmor);
            Assert.AreEqual(3, restoredInventory.Count);
        }

        [Test]
        public void Load_CorruptedJson_ThrowsSaveDataCorruptedExceptionAndTryLoadFailsSafely()
        {
            // Arrange
            _storage.Write("save_broken", "{ this is not valid json !!!");

            // Act & Assert
            Assert.Throws<SaveDataCorruptedException>(() => _saveManager.Load("broken"));

            bool ok = _saveManager.TryLoad("broken", out GameSaveData data, out string error);
            Assert.IsFalse(ok);
            Assert.IsNull(data);
            Assert.IsFalse(string.IsNullOrWhiteSpace(error));
        }

        [Test]
        public void Load_MissingRequiredPlayerSection_ThrowsSaveDataCorruptedException()
        {
            // Arrange: valid JSON, but Player is null
            _storage.Write("save_incomplete", "{\"SchemaVersion\":1,\"FloorNumber\":1}");

            // Act & Assert
            Assert.Throws<SaveDataCorruptedException>(() => _saveManager.Load("incomplete"));
        }

        [Test]
        public void Load_MissingSlot_ThrowsSaveSlotNotFoundException()
        {
            // Arrange, Act & Assert
            Assert.Throws<SaveSlotNotFoundException>(() => _saveManager.Load("nonexistent"));
        }

        [Test]
        public void ListSlotsAndDelete_ManagesMultipleSaveSlots()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 1f, 1f, 100, 5f, 50);
            var floor = new Floor(1, 10, 10);
            GameSaveData data = SaveManager.CaptureSnapshot(player, new EquipmentSlots(), new Inventory(4), floor, 1);
            _saveManager.Save("alpha", data);
            _saveManager.Save("beta", data);

            // Act
            IReadOnlyList<string> slotsBefore = _saveManager.ListSlots();
            bool deleted = _saveManager.Delete("alpha");

            // Assert
            Assert.AreEqual(2, slotsBefore.Count);
            Assert.IsTrue(deleted);
            Assert.IsFalse(_saveManager.HasSave("alpha"));
            Assert.IsTrue(_saveManager.HasSave("beta"));
        }
    }

    [TestFixture]
    public class HighScoreAndConfigTests
    {
        private InMemorySaveStorage _storage;
        private TestJsonSerializer _serializer;

        [SetUp]
        public void SetUp()
        {
            _storage = new InMemorySaveStorage();
            _serializer = new TestJsonSerializer();
        }

        [Test]
        public void HighScoreTracker_SortsDescendingAndCapsAtMaxEntries()
        {
            // Arrange
            var tracker = new HighScoreTracker(_storage, _serializer, maxEntries: 3);

            // Act
            tracker.RecordScore(new HighScoreEntry { PlayerName = "A", Score = 500, FloorReached = 2 });
            tracker.RecordScore(new HighScoreEntry { PlayerName = "B", Score = 2000, FloorReached = 6, Victory = true });
            tracker.RecordScore(new HighScoreEntry { PlayerName = "C", Score = 1200, FloorReached = 4 });
            tracker.RecordScore(new HighScoreEntry { PlayerName = "D", Score = 300, FloorReached = 1 });

            IReadOnlyList<HighScoreEntry> top = tracker.GetTopScores();

            // Assert
            Assert.AreEqual(3, top.Count);
            Assert.AreEqual("B", top[0].PlayerName);
            Assert.AreEqual("C", top[1].PlayerName);
            Assert.AreEqual("A", top[2].PlayerName);
        }

        [Test]
        public void HighScoreTracker_CorruptedFile_RecoversGracefullyToEmptyList()
        {
            // Arrange
            _storage.Write(HighScoreTracker.StorageKey, "CORRUPT_DATA");
            var tracker = new HighScoreTracker(_storage, _serializer);

            // Act
            IReadOnlyList<HighScoreEntry> top = tracker.GetTopScores();

            // Assert
            Assert.AreEqual(0, top.Count);
        }

        [Test]
        public void GameConfigLoader_RoundTripAndRejectsAbsolutePathsOrInvalidVolume()
        {
            // Arrange
            var loader = new GameConfigLoader(_storage, _serializer);
            GameConfig custom = GameConfig.CreateDefault();
            custom.MasterVolume = 0.5f;
            custom.InventoryCapacity = 16;

            // Act
            loader.Save(custom);
            GameConfig loaded = loader.LoadOrDefault();

            // Assert round-trip
            Assert.AreEqual(0.5f, loaded.MasterVolume, 0.0001f);
            Assert.AreEqual(16, loaded.InventoryCapacity);

            // Assert validation rejects absolute path and out-of-range volume
            custom.DataRelativePath = "C:/Hardcoded/Path";
            Assert.Throws<InvalidConfigDataException>(() => loader.Save(custom));

            custom.DataRelativePath = "StreamingAssets/Data";
            custom.BgmVolume = 1.5f;
            Assert.Throws<InvalidConfigDataException>(() => loader.Save(custom));
        }

        [Test]
        public void RestorePlayer_LeveledUpPlayer_PreservesLevelMaxStatsAndDamageBonuses()
        {
            // Arrange: Player levels up to LV.3 (+20 MaxHP, +10 MaxMP, 50 leftover XP)
            var player = new RoguePlayer("Huy", 4f, 6f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);
            player.GainExperience(350);
            player.TakeDamage(new DamageInfo(15));
            player.ConsumeMana(10);

            var floor = new DungeonGenerator(new Random(99)).Generate(2, 40, 40, 3);
            GameSaveData snapshot = SaveManager.CaptureSnapshot(
                player, new EquipmentSlots(), new Inventory(6), floor, dungeonSeed: 99);

            // Act
            var saveManager = new SaveManager(_storage, _serializer);
            saveManager.Save("slot_lvl", snapshot);
            GameSaveData loaded = saveManager.Load("slot_lvl");
            RoguePlayer restored = SaveManager.RestorePlayer(loaded.Player);

            // Assert
            Assert.AreEqual(3, restored.Level);
            Assert.AreEqual(50, restored.Experience);
            Assert.AreEqual(120, restored.MaxHealth);
            Assert.AreEqual(105, restored.CurrentHealth);
            Assert.AreEqual(60, restored.MaxMana);
            Assert.AreEqual(50, restored.CurrentMana);
            Assert.AreEqual(4, restored.BonusAttackDamage);
            Assert.AreEqual(1.16f, restored.LevelDamageMultiplier, 0.0001f);
        }
    }
}
