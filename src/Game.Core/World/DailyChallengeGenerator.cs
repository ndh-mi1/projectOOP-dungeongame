using System;
using System.Collections.Generic;

namespace Game.Core.World
{
    /// <summary>
    /// Immutable specification for a deterministic Daily Challenge run derived from a calendar date.
    /// Every player on the same UTC date receives the exact same dungeon seed, biome theme, and mutators.
    /// </summary>
    public sealed class DailyChallengeSpec
    {
        public string DateKey { get; }
        public int Seed { get; }
        public GameMode Mode { get; }
        public string FeaturedBiome { get; }
        public IReadOnlyList<string> MutatorIds { get; }
        public string LeaderboardStorageKey => $"highscores_daily_{DateKey}";

        public DailyChallengeSpec(
            string dateKey,
            int seed,
            GameMode mode,
            string featuredBiome,
            IReadOnlyList<string> mutatorIds)
        {
            DateKey = dateKey;
            Seed = seed;
            Mode = mode;
            FeaturedBiome = featuredBiome;
            MutatorIds = mutatorIds;
        }
    }

    /// <summary>
    /// Generates deterministic Daily Challenge presets from UTC calendar dates.
    /// </summary>
    public static class DailyChallengeGenerator
    {
        private static readonly string[] Biomes = { "Crypt", "Fungal", "Cryo", "Forge", "Storm", "Crystal" };

        public static DailyChallengeSpec CreateForDate(DateTime utcDate)
        {
            DateTime normalized = utcDate.Date;
            string dateKey = normalized.ToString("yyyyMMdd");
            int numericDate = (normalized.Year * 10000) + (normalized.Month * 100) + normalized.Day;
            int seed = ComputeStableSeed(numericDate);

            var rng = new Random(seed);
            GameMode mode = rng.Next(3) == 0 ? GameMode.BossRush : GameMode.EndlessDescent;
            string biome = Biomes[rng.Next(Biomes.Length)];

            var profile = new RunMutatorProfile();
            var pool = new List<RunMutator>(profile.AllMutators);
            var chosen = new List<string>(2);

            for (int i = 0; i < 2 && pool.Count > 0; i++)
            {
                int pick = rng.Next(pool.Count);
                chosen.Add(pool[pick].Id);
                pool.RemoveAt(pick);
            }

            return new DailyChallengeSpec(dateKey, seed, mode, biome, chosen.AsReadOnly());
        }

        public static RunMutatorProfile BuildProfile(DailyChallengeSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));

            var profile = new RunMutatorProfile();
            for (int i = 0; i < spec.MutatorIds.Count; i++)
            {
                profile.Enable(spec.MutatorIds[i]);
            }

            return profile;
        }

        private static int ComputeStableSeed(int numericDate)
        {
            unchecked
            {
                int hash = (numericDate * 1103515245) + 12345;
                return (hash & 0x7FFFFFFF) == 0 ? 1 : (hash & 0x7FFFFFFF);
            }
        }
    }
}
