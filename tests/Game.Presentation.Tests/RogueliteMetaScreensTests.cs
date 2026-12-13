using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Infrastructure.Storage;
using Game.Presentation.UI;
using Game.Presentation.WorldViews;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class RogueliteMetaScreensTests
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

        [Test]
        public void TalentTreeAndChallengeScreens_UpgradePersistAndLoadDailyPreset()
        {
            // Arrange
            var storage = new FakeStorage();
            var serializer = new JsonSaveSerializer();
            using var tree = new TalentTree(initialSouls: 100);
            var talentScreen = new TalentTreeScreen(tree, storage, serializer);

            // Act: upgrade vitality and save
            Assert.IsTrue(talentScreen.TryUpgradeAndSave("vitality"));
            Assert.AreEqual(75, talentScreen.AvailableSouls);
            Assert.AreEqual(15, talentScreen.CurrentBonuses.BonusMaxHealth);

            // Challenge screen loads daily preset
            var challengeScreen = new ChallengeSetupScreen(new RunMutatorProfile());
            DailyChallengeSpec spec = challengeScreen.ApplyDailyChallenge(new DateTime(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc));

            Assert.AreEqual(2, challengeScreen.ActiveMutatorCount);
            Assert.Greater(challengeScreen.TotalScoreMultiplier, 1.0f);
            Assert.AreEqual("20261212", spec.DateKey);
        }

        [Test]
        public void CodexAndDialogueScreens_MaskLockedEntriesAndNavigateDialogue()
        {
            // Arrange
            var bus = new GameEventBus();
            using var codex = new BestiaryAndCodex(bus);
            var codexScreen = new CodexScreen(codex);

            // Locked entry masked as "???"
            codexScreen.SetCategoryFilter(CodexCategory.Enemy);
            Assert.IsTrue(codexScreen.GetVisibleRows()[0].DisplayTitle.StartsWith("???"));

            // Unlock Goblin via EnemyKilledEvent -> unmasked
            bus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 20));
            Assert.AreEqual("Goblin Raider", codexScreen.GetVisibleRows()[0].DisplayTitle);

            // DialogueScreen runs Merchant dialogue on floor 3 -> claims +10g tip
            var player = new RoguePlayer("Huy", 0f, 0f, 100, 5f, 50);
            var wallet = new Wallet(0);
            var dialogueScreen = new DialogueScreen();
            dialogueScreen.StartSession(DungeonNpcDialogueFactory.CreateMerchantDialogue(new DialogueContext(player, wallet, currentFloor: 3)));

            Assert.IsTrue(dialogueScreen.IsActive);
            Assert.AreEqual(2, dialogueScreen.GetOptionLabels().Count);
            Assert.IsTrue(dialogueScreen.SelectOption(0));
            Assert.AreEqual(10, wallet.Gold);
        }

        [Test]
        public void MinimapMarkerOverlay_FiltersOutUnexploredPOIsAndRevealsDiscoveredOnes()
        {
            // Arrange
            var floor = new Floor(1, 15, 15);
            floor.AddRoom(new RoomNode(0, 1, 1, 13, 13, RoomType.Normal));
            var fog = new FogOfWarMap(floor);
            var overlay = new MinimapMarkerOverlay(fog);

            var nearbyShop = new GridPos(4, 3);
            var farBoss = new GridPos(12, 12);
            overlay.AddMarker(nearbyShop, MinimapMarkerKind.Shop, "Merchant");
            overlay.AddMarker(farBoss, MinimapMarkerKind.BossRoom, "Dark Knight");

            // Act: update vision around (3, 3) with radius 2 -> shop visible, boss still unexplored
            fog.UpdateVision(new GridPos(3, 3), visionRadius: 2);
            IReadOnlyList<MinimapMarker> visible = overlay.GetVisibleMarkers(new GridPos(3, 3));

            // Assert: Player + Shop visible (2 markers), far Boss stays hidden
            Assert.AreEqual(2, visible.Count);
            Assert.AreEqual(MinimapMarkerKind.Player, visible[0].Kind);
            Assert.AreEqual(MinimapMarkerKind.Shop, visible[1].Kind);
        }
    }
}
