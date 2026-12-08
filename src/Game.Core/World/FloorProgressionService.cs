using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Storage;

namespace Game.Core.World
{
    /// <summary>
    /// Supported game modes across Crystal Depths' 10 PCUs (8 Story floors + Endless Descent + Boss Rush).
    /// </summary>
    public enum GameMode
    {
        Story = 0,
        EndlessDescent = 1,
        BossRush = 2
    }

    /// <summary>
    /// Event published on <see cref="IGameEventBus"/> whenever the player descends to a new floor.
    /// </summary>
    public sealed class FloorTransitionEvent
    {
        public GameMode Mode { get; }
        public int FloorNumber { get; }
        public string FloorName { get; }
        public string Biome { get; }
        public bool HasBoss { get; }
        public string BossType { get; }
        public int EnemyBudget { get; }
        public float DifficultyMultiplier { get; }

        public FloorTransitionEvent(
            GameMode mode,
            int floorNumber,
            string floorName,
            string biome,
            bool hasBoss,
            string bossType,
            int enemyBudget,
            float difficultyMultiplier)
        {
            Mode = mode;
            FloorNumber = floorNumber;
            FloorName = floorName ?? string.Empty;
            Biome = biome ?? "Crypt";
            HasBoss = hasBoss;
            BossType = bossType ?? string.Empty;
            EnemyBudget = enemyBudget;
            DifficultyMultiplier = difficultyMultiplier;
        }
    }

    /// <summary>
    /// Resolved blueprint for generating and populating a specific dungeon floor.
    /// </summary>
    public sealed class FloorDescriptor
    {
        public GameMode Mode { get; }
        public int FloorNumber { get; }
        public string Name { get; }
        public string Biome { get; }
        public int Width { get; }
        public int Height { get; }
        public int MaxBspDepth { get; }
        public int EnemyBudget { get; }
        public bool HasBoss { get; }
        public string BossType { get; }
        public float HazardDensity { get; }
        public float DifficultyMultiplier { get; }
        public bool IsFinalFloor { get; }

        public FloorDescriptor(
            GameMode mode,
            int floorNumber,
            string name,
            string biome,
            int width,
            int height,
            int maxBspDepth,
            int enemyBudget,
            bool hasBoss,
            string bossType,
            float hazardDensity,
            float difficultyMultiplier,
            bool isFinalFloor)
        {
            Mode = mode;
            FloorNumber = floorNumber;
            Name = name;
            Biome = biome;
            Width = width;
            Height = height;
            MaxBspDepth = maxBspDepth;
            EnemyBudget = enemyBudget;
            HasBoss = hasBoss;
            BossType = bossType ?? string.Empty;
            HazardDensity = hazardDensity;
            DifficultyMultiplier = difficultyMultiplier;
            IsFinalFloor = isFinalFloor;
        }
    }

    /// <summary>
    /// Generated floor bundle returned by <see cref="FloorProgressionService.GenerateCurrentFloor"/>.
    /// </summary>
    public sealed class GeneratedFloorBundle
    {
        public Floor Floor { get; }
        public FloorDescriptor Descriptor { get; }
        public HazardPlacementReport Hazards { get; }
        public int FloorSeed { get; }

        public GeneratedFloorBundle(Floor floor, FloorDescriptor descriptor, HazardPlacementReport hazards, int floorSeed)
        {
            Floor = floor ?? throw new ArgumentNullException(nameof(floor));
            Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
            Hazards = hazards ?? throw new ArgumentNullException(nameof(hazards));
            FloorSeed = floorSeed;
        }
    }

    /// <summary>
    /// Orchestrates multi-floor progression across Story (8 floors), Endless Descent, and Boss Rush modes.
    /// Computes deterministic per-floor seeds, difficulty scaling, and coordinates <see cref="DungeonGenerator"/>
    /// with <see cref="HazardPlacer"/>.
    /// </summary>
    public sealed class FloorProgressionService
    {
        private static readonly string[] EndlessBiomes = { "Crypt", "Fungal", "Cryo", "Forge", "Storm", "Crystal" };
        private static readonly string[] BossRotation = { "CryoWardenBoss", "ForgeTitanBoss", "DarkKnightBoss" };

        private readonly List<LevelDefinition> _storyLevels = new List<LevelDefinition>();
        private readonly LevelDefinition _endlessTemplate;
        private readonly LevelDefinition _bossRushTemplate;
        private readonly IGameEventBus _eventBus;
        private readonly int _baseSeed;

        public GameMode Mode { get; }
        public int CurrentFloorNumber { get; private set; }
        public int TotalStoryFloors => _storyLevels.Count;

        public FloorProgressionService(
            LevelCatalogData catalog,
            GameMode mode,
            int baseSeed = 42,
            IGameEventBus eventBus = null)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            catalog.Validate();

            foreach (LevelDefinition level in catalog.Levels)
            {
                if (string.Equals(level.Mode, "Story", StringComparison.OrdinalIgnoreCase))
                {
                    _storyLevels.Add(level);
                }
                else if (string.Equals(level.Mode, "Endless", StringComparison.OrdinalIgnoreCase))
                {
                    _endlessTemplate = level;
                }
                else if (string.Equals(level.Mode, "BossRush", StringComparison.OrdinalIgnoreCase))
                {
                    _bossRushTemplate = level;
                }
            }

            _storyLevels.Sort((a, b) => a.FloorNumber.CompareTo(b.FloorNumber));

            if (mode == GameMode.Story && _storyLevels.Count == 0)
            {
                throw new InvalidOperationException("Catalog contains no Story mode levels.");
            }

            Mode = mode;
            _baseSeed = baseSeed;
            _eventBus = eventBus;
            CurrentFloorNumber = 1;
        }

        /// <summary>
        /// Resolves the <see cref="FloorDescriptor"/> for the current floor number and game mode.
        /// </summary>
        public FloorDescriptor GetCurrentDescriptor() => ResolveDescriptor(CurrentFloorNumber);

        /// <summary>
        /// Generates the current floor using deterministic seed derivation (<c>baseSeed + floor * 31</c>)
        /// and populates biome hazards and doorway tiles.
        /// </summary>
        public GeneratedFloorBundle GenerateCurrentFloor()
        {
            FloorDescriptor descriptor = GetCurrentDescriptor();
            int floorSeed = unchecked(_baseSeed + (descriptor.FloorNumber * 31));
            var random = new Random(floorSeed);

            var generator = new DungeonGenerator(random);
            Floor floor = generator.Generate(
                descriptor.FloorNumber,
                descriptor.Width,
                descriptor.Height,
                descriptor.MaxBspDepth);

            var hazardPlacer = new HazardPlacer(random);
            HazardPlacementReport report = hazardPlacer.Populate(floor, descriptor.Biome, descriptor.HazardDensity);

            return new GeneratedFloorBundle(floor, descriptor, report, floorSeed);
        }

        /// <summary>
        /// Advances to the next floor if the current floor is not the final floor of the selected mode.
        /// Publishes <see cref="FloorTransitionEvent"/> on success.
        /// </summary>
        public bool TryAdvanceFloor(out FloorDescriptor nextDescriptor)
        {
            FloorDescriptor current = GetCurrentDescriptor();
            if (current.IsFinalFloor)
            {
                nextDescriptor = null;
                return false;
            }

            CurrentFloorNumber++;
            nextDescriptor = GetCurrentDescriptor();

            _eventBus?.Publish(new FloorTransitionEvent(
                Mode,
                nextDescriptor.FloorNumber,
                nextDescriptor.Name,
                nextDescriptor.Biome,
                nextDescriptor.HasBoss,
                nextDescriptor.BossType,
                nextDescriptor.EnemyBudget,
                nextDescriptor.DifficultyMultiplier));

            return true;
        }

        private FloorDescriptor ResolveDescriptor(int floorNumber)
        {
            switch (Mode)
            {
                case GameMode.Story:
                    return BuildStoryDescriptor(floorNumber);
                case GameMode.EndlessDescent:
                    return BuildEndlessDescriptor(floorNumber);
                case GameMode.BossRush:
                    return BuildBossRushDescriptor(floorNumber);
                default:
                    throw new ArgumentOutOfRangeException(nameof(Mode), $"Unsupported GameMode: {Mode}");
            }
        }

        private FloorDescriptor BuildStoryDescriptor(int floorNumber)
        {
            int index = Math.Min(Math.Max(0, floorNumber - 1), _storyLevels.Count - 1);
            LevelDefinition def = _storyLevels[index];
            float difficulty = 1.0f + ((floorNumber - 1) * 0.12f);
            bool isFinal = floorNumber >= _storyLevels.Count;

            return new FloorDescriptor(
                GameMode.Story,
                def.FloorNumber,
                def.Name,
                def.Biome,
                def.Width,
                def.Height,
                def.MaxBspDepth,
                def.EnemyBudget,
                def.HasBoss,
                def.BossType,
                def.HazardDensity,
                difficulty,
                isFinal);
        }

        private FloorDescriptor BuildEndlessDescriptor(int floorNumber)
        {
            string biome = EndlessBiomes[(floorNumber - 1) % EndlessBiomes.Length];
            bool hasBoss = floorNumber % 3 == 0;
            string bossType = hasBoss ? BossRotation[((floorNumber / 3) - 1) % BossRotation.Length] : string.Empty;
            int width = _endlessTemplate?.Width ?? 60;
            int height = _endlessTemplate?.Height ?? 60;
            int bspDepth = _endlessTemplate?.MaxBspDepth ?? 4;
            int baseBudget = _endlessTemplate?.EnemyBudget ?? 12;
            int scaledBudget = baseBudget + ((floorNumber - 1) * 2);
            float density = Math.Min(0.25f, (_endlessTemplate?.HazardDensity ?? 0.08f) + ((floorNumber - 1) * 0.01f));
            float difficulty = 1.0f + ((floorNumber - 1) * 0.15f);

            return new FloorDescriptor(
                GameMode.EndlessDescent,
                floorNumber,
                $"Endless Depth #{floorNumber}",
                biome,
                width,
                height,
                bspDepth,
                scaledBudget,
                hasBoss,
                bossType,
                density,
                difficulty,
                isFinalFloor: false);
        }

        private FloorDescriptor BuildBossRushDescriptor(int floorNumber)
        {
            int index = Math.Min(Math.Max(0, floorNumber - 1), BossRotation.Length - 1);
            string bossType = BossRotation[index];
            string biome = index == 0 ? "Cryo" : index == 1 ? "Forge" : "Crystal";
            int width = _bossRushTemplate?.Width ?? 40;
            int height = _bossRushTemplate?.Height ?? 40;
            int bspDepth = _bossRushTemplate?.MaxBspDepth ?? 2;
            float density = _bossRushTemplate?.HazardDensity ?? 0.05f;
            float difficulty = 1.15f + (index * 0.25f);
            bool isFinal = floorNumber >= BossRotation.Length;

            return new FloorDescriptor(
                GameMode.BossRush,
                floorNumber,
                $"Boss Rush {floorNumber}/{BossRotation.Length}: {bossType}",
                biome,
                width,
                height,
                bspDepth,
                enemyBudget: 1,
                hasBoss: true,
                bossType: bossType,
                hazardDensity: density,
                difficultyMultiplier: difficulty,
                isFinalFloor: isFinal);
        }
    }
}
