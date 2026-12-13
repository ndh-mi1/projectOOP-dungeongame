using System;
using Game.Core.World;
using NUnit.Framework;

namespace Game.Core.Tests.World
{
    [TestFixture]
    public sealed class MutatorsAndDailyChallengeTests
    {
        [Test]
        public void RunMutatorProfile_CombinesMutatorsClampsSafelyAndTransformsFloorDescriptor()
        {
            // Arrange
            var profile = new RunMutatorProfile();
            profile.Enable("glass_cannon");
            profile.Enable("swarming_depths");
            profile.Enable("hazardous_biomes");
            profile.Enable("ironman_no_shop");
            profile.Enable("boss_frenzy");

            var baseFloor = new FloorDescriptor(
                GameMode.Story, 1, "Floor 1", "Crypt", 48, 48, 3,
                enemyBudget: 5, hasBoss: false, bossType: "", hazardDensity: 0.05f,
                difficultyMultiplier: 1.0f, isFinalFloor: false);

            // Act
            FloorDescriptor modified = profile.ApplyTo(baseFloor);

            // Assert
            Assert.AreEqual(5, profile.ActiveCount);
            Assert.AreEqual(0.50f, profile.EffectivePlayerHpScale, 0.001f);
            Assert.IsFalse(profile.IsShopAllowed);
            Assert.AreEqual(1.0f + 0.40f + 0.35f + 0.30f + 0.35f + 0.50f, profile.TotalScoreMultiplier, 0.001f);
            Assert.AreEqual(9, modified.EnemyBudget);
            Assert.IsTrue(modified.HasBoss, "BossFrenzy must force a boss on non-boss floors.");
            Assert.AreEqual(0.17f, modified.HazardDensity, 0.001f);
        }

        [Test]
        public void DailyChallengeGenerator_ProducesDeterministicSeedAndMutatorsPerCalendarDate()
        {
            // Arrange
            var dateA1 = new DateTime(2026, 12, 12, 8, 30, 0, DateTimeKind.Utc);
            var dateA2 = new DateTime(2026, 12, 12, 23, 45, 0, DateTimeKind.Utc);
            var dateB = new DateTime(2026, 12, 13, 8, 30, 0, DateTimeKind.Utc);

            // Act
            DailyChallengeSpec specA1 = DailyChallengeGenerator.CreateForDate(dateA1);
            DailyChallengeSpec specA2 = DailyChallengeGenerator.CreateForDate(dateA2);
            DailyChallengeSpec specB = DailyChallengeGenerator.CreateForDate(dateB);

            // Assert same UTC date -> identical daily challenge; next date -> different seed
            Assert.AreEqual("20261212", specA1.DateKey);
            Assert.AreEqual(specA1.Seed, specA2.Seed);
            Assert.AreEqual(specA1.FeaturedBiome, specA2.FeaturedBiome);
            CollectionAssert.AreEqual(specA1.MutatorIds, specA2.MutatorIds);
            Assert.AreEqual(2, specA1.MutatorIds.Count);
            Assert.AreNotEqual(specA1.Seed, specB.Seed);
            Assert.AreEqual("highscores_daily_20261212", specA1.LeaderboardStorageKey);
        }
    }
}
