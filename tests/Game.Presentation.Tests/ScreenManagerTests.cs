using System;
using System.Collections.Generic;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Infrastructure.Storage;
using Game.Presentation.UI;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class ScreenManagerTests
    {
        private sealed class FakeStorage : Game.Core.Contracts.ISaveStorage
        {
            private readonly Dictionary<string, string> _data = new Dictionary<string, string>();
            public void Write(string key, string payload) => _data[key] = payload;
            public bool Exists(string key) => _data.ContainsKey(key);
            public string Read(string key) => _data[key];
            public bool Delete(string key) => _data.Remove(key);
            public IReadOnlyList<string> ListKeys() => new List<string>(_data.Keys).AsReadOnly();
        }

        [Test]
        public void FullNavigationFlow_MenuToPlayToPauseOverlayToResumeToReplay_TracksStackAndVisibility()
        {
            // Arrange
            var bus = new GameEventBus();
            using var manager = new ScreenManager(bus);
            var menu = new MainMenuScreen();
            var playing = new PlayingScreen();
            var pause = new PauseScreen();
            manager.Register(menu);
            manager.Register(playing);
            manager.Register(pause);

            // Act & Assert: Menu -> Playing
            Assert.IsTrue(manager.SwitchTo(ScreenId.MainMenu));
            Assert.IsTrue(menu.IsVisible);
            Assert.IsFalse(manager.IsGameplayPaused);

            Assert.IsTrue(manager.SwitchTo(ScreenId.Playing));
            Assert.IsFalse(menu.IsVisible);
            Assert.IsTrue(playing.IsVisible);

            // Push Pause overlay on top of Playing
            Assert.IsTrue(manager.PushOverlay(ScreenId.Pause));
            Assert.AreEqual(2, manager.StackDepth);
            Assert.IsTrue(manager.IsGameplayPaused);

            // Blueprint 7.1 Guard: cannot switch directly from Pause to GameOver
            manager.Register(new RunSummaryScreen(ScreenId.GameOver, "Game Over"));
            Assert.IsFalse(manager.SwitchTo(ScreenId.GameOver));
            Assert.AreEqual(ScreenId.Pause, manager.CurrentScreen.Id);

            // Pop Pause -> back to Playing
            Assert.IsTrue(manager.PopOverlay());
            Assert.AreEqual(ScreenId.Playing, manager.CurrentScreen.Id);
            Assert.IsFalse(manager.IsGameplayPaused);

            // Replay reset -> MainMenu
            Assert.IsTrue(manager.ResetToMainMenu());
            Assert.AreEqual(ScreenId.MainMenu, manager.CurrentScreen.Id);
            Assert.AreEqual(1, manager.StackDepth);
        }

        [Test]
        public void RunEndedEvent_AutoSwitchesToVictoryScreenAndBindsScore()
        {
            // Arrange
            var bus = new GameEventBus();
            using var manager = new ScreenManager(bus);
            var playing = new PlayingScreen();
            var victory = new RunSummaryScreen(ScreenId.Victory, "Victory");
            manager.Register(playing);
            manager.Register(victory);
            manager.SwitchTo(ScreenId.Playing);

            // Act: TV1 GameLoop publishes RunEndedEvent
            bus.Publish(new RunEndedEvent(true, finalScore: 3500, elapsedSeconds: 240f, floorsCleared: 8, enemiesKilled: 30, bossesKilled: 3));

            // Assert
            Assert.AreEqual(ScreenId.Victory, manager.CurrentScreen.Id);
            Assert.IsTrue(victory.IsVisible);
            Assert.AreEqual(3500, victory.FinalScore);
            Assert.AreEqual(3, victory.BossesKilled);
        }

        [Test]
        public void InventoryAndShopScreens_ExecuteBuyAndEquipPolymorphically()
        {
            // Arrange
            var player = new RoguePlayer("Huy", 0f, 0f, 100, 5f, 50);
            var equipment = new EquipmentSlots();
            var inventory = new Inventory(6);
            var wallet = new Wallet(100);
            var shop = new ShopSystem(new[]
            {
                new ShopOffer("sword", "Iron Sword", price: 40, stock: 1, () => new Weapon("Iron Sword", 12))
            });

            var shopScreen = new ShopScreen(shop, wallet, inventory);
            var inventoryScreen = new InventoryScreen(player, equipment, inventory);

            // Act: buy via ShopScreen, then equip via InventoryScreen
            bool bought = shopScreen.TryBuy("sword");
            bool equipped = inventoryScreen.TryUseItemAt(0);

            // Assert
            Assert.IsTrue(bought);
            Assert.IsTrue(equipped);
            Assert.AreEqual(60, shopScreen.PlayerGold);
            Assert.AreEqual("Iron Sword", inventoryScreen.EquippedWeaponName);
        }

        [Test]
        public void HighScoreAndMainMenuScreens_RefreshFromPersistence()
        {
            // Arrange
            var storage = new FakeStorage();
            var serializer = new JsonSaveSerializer();
            var tracker = new HighScoreTracker(storage, serializer);
            tracker.RecordScore(new HighScoreEntry { PlayerName = "Huy", Score = 1800, FloorReached = 5 });

            var highScoreScreen = new HighScoreScreen(tracker);
            var saveManager = new SaveManager(storage, serializer);
            var menuScreen = new MainMenuScreen(saveManager, "slot1");

            // Act
            highScoreScreen.OnEnter();
            menuScreen.OnEnter();

            // Assert
            Assert.AreEqual(1, highScoreScreen.Entries.Count);
            Assert.AreEqual(1800, highScoreScreen.Entries[0].Score);
            Assert.IsFalse(menuScreen.CanContinue);
        }
    }
}
