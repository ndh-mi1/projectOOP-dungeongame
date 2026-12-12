using System;
using Game.Core.Combat;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Loop;
using Game.Core.Storage;
using Game.Core.Tests.Fakes;
using Game.Core.ValueObjects;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.Storage
{
    [TestFixture]
    public sealed class TalentTreeTests
    {
        [Test]
        public void TalentTree_EnforcesPrerequisitesUpgradesPersistsAndRespecsFullRefund()
        {
            // Arrange
            var storage = new InMemorySaveStorage();
            var serializer = new TestJsonSerializer();
            var spyBus = new SpyGameEventBus();
            var tree = new TalentTree(spyBus, initialSouls: 200);

            // Prerequisite guard: iron_skin requires vitality rank >= 1
            Assert.IsFalse(tree.CanUpgrade("iron_skin"));
            Assert.IsFalse(tree.TryUpgrade("iron_skin"));

            // Act: upgrade vitality (25), then iron_skin (35), then warlord_might (45)
            Assert.IsTrue(tree.TryUpgrade("vitality"));
            Assert.IsTrue(tree.TryUpgrade("iron_skin"));
            Assert.IsTrue(tree.TryUpgrade("warlord_might"));

            PermanentTalentBonuses bonuses = tree.ComputePermanentBonuses();
            Assert.AreEqual(15, bonuses.BonusMaxHealth);
            Assert.AreEqual(2, bonuses.BonusArmor);
            Assert.AreEqual(3, bonuses.BonusDamage);
            Assert.AreEqual(200 - 25 - 35 - 45, tree.SoulShards);

            // Persist & reload into fresh instance
            tree.Save(storage, serializer);
            var reloaded = new TalentTree();
            reloaded.LoadOrDefault(storage, serializer);
            Assert.AreEqual(tree.SoulShards, reloaded.SoulShards);
            Assert.AreEqual(1, reloaded.GetNode("warlord_might").CurrentRank);

            // Respec refunds 100% of spent souls (105)
            int refunded = reloaded.RespecAll();
            Assert.AreEqual(105, refunded);
            Assert.AreEqual(200, reloaded.SoulShards);
            Assert.AreEqual(0, reloaded.GetNode("vitality").CurrentRank);

            // Dispose -> zero leaks
            tree.Dispose();
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
        }

        [Test]
        public void TalentTree_RunEndedEvent_AwardsSoulShardsAutomaticallyEvenOnDefeat()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            using var tree = new TalentTree(spyBus, initialSouls: 0);

            // Act: defeated run on floor 3 (2 floors cleared, 8 kills, 1 boss)
            spyBus.Publish(new RunEndedEvent(isVictory: false, finalScore: 1400, elapsedSeconds: 95f, floorsCleared: 2, enemiesKilled: 8, bossesKilled: 1));

            // Assert: 10 + 30 + 16 + 40 = 96 Soul Shards
            Assert.AreEqual(96, tree.SoulShards);
        }
    }

    [TestFixture]
    public sealed class BestiaryAndCodexTests
    {
        [Test]
        public void BestiaryAndCodex_DiscoversEntriesAcrossFourCategoriesAndPersistsProgress()
        {
            // Arrange
            var spyBus = new SpyGameEventBus();
            var storage = new InMemorySaveStorage();
            var serializer = new TestJsonSerializer();
            var codex = new BestiaryAndCodex(spyBus);

            Assert.AreEqual(23, codex.TotalCount);
            Assert.AreEqual(0, codex.UnlockedCount);

            // Act: publish events across Enemy, Reaction, Biome, and Relic categories
            spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(1, 1), 20));
            spyBus.Publish(new EnemyKilledEvent(Guid.NewGuid(), "Goblin", new GridPos(2, 2), 20));
            spyBus.Publish(new ReactionTriggeredEvent(ReactionType.Shatter, new GridPos(1, 1), Array.Empty<GridPos>(), 50));
            spyBus.Publish(new FloorTransitionEvent(GameMode.Story, 4, "Forge", "Forge", false, "", 10, 1.36f));
            spyBus.Publish(new LootSpawnedEvent(new GridPos(3, 3), new VampiricRing(), 25));

            // Assert
            Assert.AreEqual(4, codex.UnlockedCount);
            Assert.AreEqual(2, codex.GetEntry("enemy_goblin").EncounterCount);
            Assert.IsTrue(codex.GetEntry("reaction_shatter").IsUnlocked);
            Assert.IsTrue(codex.GetEntry("biome_forge").IsUnlocked);
            Assert.IsTrue(codex.GetEntry("relic_vampiric_ring").IsUnlocked);
            Assert.Greater(codex.CompletionPercent, 15.0f);

            // Save & reload
            codex.Save(storage, serializer);
            var reloaded = new BestiaryAndCodex();
            reloaded.LoadOrDefault(storage, serializer);
            Assert.AreEqual(4, reloaded.UnlockedCount);
            Assert.AreEqual(2, reloaded.GetEntry("enemy_goblin").EncounterCount);

            // Dispose -> zero leaks
            codex.Dispose();
            Assert.AreEqual(spyBus.SubscribeCount, spyBus.UnsubscribeCount);
        }
    }
}
