using System;
using System.Collections.Generic;
using Game.Core.AI;
using Game.Core.Combat;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.ValueObjects;
using Game.Core.World;
using Game.Infrastructure.Storage;
using Game.Presentation.Audio;
using Game.Presentation.Bootstrap;
using Game.Presentation.CombatViews;
using Game.Presentation.UI;
using Game.Presentation.WorldViews;
using NUnit.Framework;

namespace Game.Presentation.Tests
{
    [TestFixture]
    public sealed class WorldPresentationTests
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
            public string LastBgm { get; private set; }
            public float LastBgmVolume { get; private set; }
            public List<string> PlayedSfx { get; } = new List<string>();

            public void PlayBgm(string trackKey, float volume)
            {
                LastBgm = trackKey;
                LastBgmVolume = volume;
            }

            public void StopBgm() => LastBgm = string.Empty;

            public void PlaySfx(string clipKey, float volume)
            {
                PlayedSfx.Add(clipKey);
            }
        }

        private sealed class StubSpriteProvider : ISpriteFrameProvider
        {
            public int RegisteredClipCount => 1;
            public bool HasEntity(string entityKey) => true;

            public bool TryGetClip(string entityKey, string facing, string stateName, out SpriteClipInfo clip)
            {
                clip = new SpriteClipInfo(entityKey, facing, stateName, "stub.png", 32, 32, 1, new[] { 100 });
                return true;
            }
        }

        [Test]
        public void TilemapView_RebuildAndSolidifyEvent_UpdatesCellFromLavaToBasalt()
        {
            // Arrange
            var bus = new GameEventBus();
            var floor = new Floor(1, 10, 10);
            var lavaPos = new GridPos(4, 4);
            floor.SetTile(lavaPos.X, lavaPos.Y, TileKind.Lava);

            using var floorReactions = new FloorReactionListener(floor, bus);
            using var view = new TilemapView(floor, "Forge", bus);

            Assert.AreEqual(TileType.Lava, view.GetCell(4, 4).TileType);
            Assert.AreEqual(1, view.RebuildCount);

            // Act: Solidify reaction turns Lava into Basalt, TilemapView refreshes affected region
            bus.Publish(new ReactionTriggeredEvent(ReactionType.Solidify, lavaPos, new[] { lavaPos }, 0, transformDuration: 5.0f));

            // Assert
            Assert.AreEqual(TileType.Basalt, view.GetCell(4, 4).TileType);
            Assert.AreEqual(1, view.PartialRefreshCount);
        }

        [Test]
        public void AudioManager_PersistsVolumeAcrossRestartsAndReactsToEvents()
        {
            // Arrange
            var storage = new FakeStorage();
            var loader = new GameConfigLoader(storage, new JsonSaveSerializer());
            var spy = new SpyAudioOutput();
            var bus = new GameEventBus();

            using (var audio = new AudioManager(spy, loader, bus))
            {
                audio.PlayBiomeBgm("Forge");
                audio.SetMasterVolume(0.5f);
                audio.SetBgmVolume(0.4f);
                audio.SetSfxVolume(0.6f);

                // Trigger events
                bus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 10));
                bus.Publish(new ReactionTriggeredEvent(ReactionType.Electrocute, new GridPos(1, 1), Array.Empty<GridPos>(), 20));

                Assert.AreEqual("bgm_forge", spy.LastBgm);
                Assert.AreEqual(0.20f, spy.LastBgmVolume, 0.0001f);
                CollectionAssert.Contains(spy.PlayedSfx, "sfx_enemy_death");
                CollectionAssert.Contains(spy.PlayedSfx, "sfx_lightning_zap");
            }

            // Act: recreate AudioManager (simulating app restart) and verify volume persisted
            using var reloadedAudio = new AudioManager(spy, loader, bus);
            Assert.AreEqual(0.5f, reloadedAudio.MasterVolume, 0.0001f);
            Assert.AreEqual(0.4f, reloadedAudio.BgmVolume, 0.0001f);
            Assert.AreEqual(0.6f, reloadedAudio.SfxVolume, 0.0001f);
        }

        [Test]
        public void GameBootstrap_ComposesTV1CombatAndTV2WorldOnSharedEventBus()
        {
            // Arrange
            var bootstrap = new GameBootstrap();
            var bus = new GameEventBus();
            var storage = new FakeStorage();
            var audioSpy = new SpyAudioOutput();
            var player = new RoguePlayer("Huy", 5f, 5f, maxHealth: 100, baseSpeed: 5f, maxMana: 50);

            using WorldSessionContext world = bootstrap.CreateWorldSession(
                player, storage, audioSpy, dungeonSeed: 42, floorNumber: 1, biome: "Crypt", sharedEventBus: bus);
            using CombatSessionContext combat = bootstrap.CreateCombatSession(
                player, world.Floor, new StubSpriteProvider(), "knight", sharedEventBus: bus);

            world.Screens.SwitchTo(ScreenId.Playing);
            combat.Loop.Start();

            var goblin = new Enemy("Goblin", "Goblin", 6f, 6f, maxHealth: 10, baseSpeed: 2f, experienceReward: 25, initialAI: new ChaseAI(), eventBus: bus);
            combat.Loop.AddEnemy(goblin);

            // Act: kill enemy (TV1) -> spawns loot (TV2) & plays audio (TV2)
            goblin.TakeDamage(new DamageInfo(20));

            // Assert TV1 -> TV2 pipeline worked over shared EventBus
            Assert.AreEqual(1, world.LootDirector.GroundLoot.Count);
            Assert.AreEqual(1, combat.Loop.EnemiesKilled);
            CollectionAssert.Contains(audioSpy.PlayedSfx, "sfx_enemy_death");
            CollectionAssert.Contains(audioSpy.PlayedSfx, "sfx_pickup");

            // Act: end run via RunEndedEvent -> ScreenManager switches to Victory & HighScoreTracker records score
            bus.Publish(new RunEndedEvent(true, finalScore: 5000, elapsedSeconds: 180f, floorsCleared: 8, enemiesKilled: 35, bossesKilled: 3));

            Assert.AreEqual(ScreenId.Victory, world.Screens.CurrentScreen.Id);
            Assert.AreEqual(1, world.HighScores.GetTopScores().Count);
            Assert.AreEqual(5000, world.HighScores.GetTopScores()[0].Score);
        }
    }
}
