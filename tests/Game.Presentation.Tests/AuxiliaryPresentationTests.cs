using System;
using System.Collections.Generic;
using System.IO;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Infrastructure.Storage;
using Game.Presentation.Audio;
using Game.Presentation.UI;
using Game.Presentation.WorldViews;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class AuxiliaryPresentationTests
    {
        private sealed class FakeStorage : ISaveStorage
        {
            private readonly Dictionary<string, string> _data = new Dictionary<string, string>();
            public void Write(string key, string payload) => _data[key] = payload;
            public bool Exists(string key) => _data.ContainsKey(key);
            public string Read(string key) => _data[key];
            public bool Delete(string key) => _data.Remove(key);
            public IReadOnlyList<string> ListKeys() => new List<string>(_data.Keys).AsReadOnly();
        }

        private sealed class SpyAudioOutput : IAudioOutput
        {
            public float LastBgmVolume { get; private set; }
            public void PlayBgm(string trackKey, float volume) => LastBgmVolume = volume;
            public void StopBgm() { }
            public void PlaySfx(string clipKey, float volume) { }
        }

        [Test]
        public void MinimapView_MasksUnexploredCellsAndShowsPlayerPosition()
        {
            // Arrange
            var floor = new Floor(1, 14, 14);
            floor.AddRoom(new RoomNode(0, 1, 1, 12, 12, RoomType.Normal));
            floor.SetExitPosition(new GridPos(11, 11));
            var fog = new FogOfWarMap(floor);
            var minimap = new MinimapView(floor, fog);

            // Act: sync at (3, 3) with radius 2 (exit at (11, 11) is out of sight)
            minimap.Sync(new GridPos(3, 3), visionRadius: 2);

            // Assert
            MinimapCell playerCell = minimap.GetCell(3, 3);
            MinimapCell hiddenExit = minimap.GetCell(11, 11);

            Assert.IsTrue(playerCell.IsPlayer);
            Assert.AreEqual(TileVisibility.Visible, playerCell.Visibility);
            Assert.AreEqual(TileType.Floor, playerCell.TileType);

            Assert.AreEqual(TileVisibility.Unexplored, hiddenExit.Visibility);
            Assert.AreEqual(TileType.Void, hiddenExit.TileType, "Unexplored cells must be masked as Void.");
            Assert.IsFalse(hiddenExit.IsExit, "Unexplored exit must not leak on minimap.");
        }

        [Test]
        public void SettingsScreenAndSaveSlotBrowser_PersistAudioAndHandleCorruptSlotsSafely()
        {
            // Arrange
            var storage = new FakeStorage();
            var serializer = new JsonSaveSerializer();
            var configLoader = new GameConfigLoader(storage, serializer);
            using var audio = new AudioManager(new SpyAudioOutput(), configLoader);
            var settings = new SettingsScreen(audio);

            // Act: adjust volumes via SettingsScreen
            settings.SetMasterVolume(0.6f);
            settings.SetBgmVolume(0.5f);
            settings.SetSfxVolume(0.75f);

            // Assert persisted
            GameConfig reloadedConfig = configLoader.LoadOrDefault();
            Assert.AreEqual(0.6f, reloadedConfig.MasterVolume, 0.0001f);
            Assert.AreEqual(0.5f, reloadedConfig.BgmVolume, 0.0001f);
            Assert.AreEqual(0.75f, reloadedConfig.SfxVolume, 0.0001f);

            // Arrange SaveSlotBrowser with 1 valid slot and 1 corrupt slot
            var saveManager = new SaveManager(storage, serializer);
            var player = new RoguePlayer("Huy", 2f, 2f, 100, 5f, 50);
            GameSaveData validSave = SaveManager.CaptureSnapshot(player, new EquipmentSlots(), new Inventory(4), new Floor(2, 10, 10), 10, gold: 88);
            saveManager.Save("good", validSave);
            storage.Write("save_bad", "{ corrupt");

            var browser = new SaveSlotBrowserScreen(saveManager);
            browser.OnEnter();

            // Assert: both slots listed safely, corrupt slot cannot be selected, valid slot can be selected & deleted
            Assert.AreEqual(2, browser.Slots.Count);
            Assert.IsFalse(browser.SelectSlot("bad"));
            Assert.IsTrue(browser.SelectSlot("good"));
            Assert.AreEqual("good", browser.SelectedSlotName);
            Assert.IsTrue(browser.DeleteSlot("good"));
            Assert.AreEqual(1, browser.Slots.Count);
        }

        [Test]
        public void RunStatsTracker_TracksCrossModuleEventsAndResetsCleanlyForReplay()
        {
            // Arrange
            var bus = new GameEventBus();
            using var stats = new RunStatsTracker(bus);

            // Act
            bus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 20));
            bus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "CryoWardenBoss", new GridPos(2, 2), 200));
            bus.Publish(new ReactionTriggeredEvent(ReactionType.Combustion, new GridPos(1, 1), Array.Empty<GridPos>(), 60));
            bus.Publish(new ShopPurchaseEvent("hp", "Health Potion", 20));
            bus.Publish(new FloorTransitionEvent(GameMode.Story, 4, "Forge", "Forge", false, "", 10, 1.36f));

            // Assert
            Assert.AreEqual(2, stats.EnemiesKilled);
            Assert.AreEqual(1, stats.BossesKilled);
            Assert.AreEqual(1, stats.ReactionsTriggered);
            Assert.AreEqual(1, stats.ItemsPurchased);
            Assert.AreEqual(20, stats.GoldSpent);
            Assert.AreEqual(4, stats.HighestFloorReached);

            // Act: Reset for Replay
            stats.Reset();
            Assert.AreEqual(0, stats.EnemiesKilled);
            Assert.AreEqual(1, stats.HighestFloorReached);
        }

        [Test]
        public void FileContentLoader_ReadsRealStreamingAssetsJsonFromDisk()
        {
            // Arrange
            string dataDir = Path.Combine(TestContext.CurrentContext.TestDirectory, "StreamingAssets", "Data");
            var loader = new FileContentLoader(dataDir);

            // Act
            LevelCatalogData levels = loader.LoadLevels();
            BalancingCatalogData balancing = loader.LoadBalancing();

            // Assert
            Assert.AreEqual(10, levels.Levels.Count);
            Assert.GreaterOrEqual(balancing.Enemies.Count, 7);
            Assert.GreaterOrEqual(balancing.Items.Count, 7);
        }
    }
}
