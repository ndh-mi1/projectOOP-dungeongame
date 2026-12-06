using System;
using System.Collections.Generic;
using Game.Core.Contracts;
using Game.Core.Entities;
using Game.Core.Events;
using Game.Core.Items;
using Game.Core.Storage;
using Game.Core.World;
using Game.Infrastructure.Storage;
using Game.Presentation.Audio;
using Game.Presentation.UI;
using Game.Presentation.WorldViews;

namespace Game.Presentation.Bootstrap
{
    /// <summary>
    /// Disposable runtime container holding TV2's wired World, Inventory, Loot, Storage, UI, and Audio adapters.
    /// Complements TV1's <see cref="CombatSessionContext"/> over the same shared <see cref="IGameEventBus"/>.
    /// </summary>
    public sealed class WorldSessionContext : IDisposable
    {
        private bool _disposed;

        public IGameEventBus EventBus { get; }
        public Floor Floor { get; }
        public TilemapView TilemapView { get; }
        public Inventory Inventory { get; }
        public EquipmentSlots Equipment { get; }
        public Wallet Wallet { get; }
        public LootDirector LootDirector { get; }
        public FloorReactionListener FloorReactions { get; }
        public SaveManager SaveManager { get; }
        public HighScoreTracker HighScores { get; }
        public HighScoreRunListener HighScoreListener { get; }
        public GameConfigLoader ConfigLoader { get; }
        public ScreenManager Screens { get; }
        public AudioManager Audio { get; }

        public WorldSessionContext(
            IGameEventBus eventBus,
            Floor floor,
            TilemapView tilemapView,
            Inventory inventory,
            EquipmentSlots equipment,
            Wallet wallet,
            LootDirector lootDirector,
            FloorReactionListener floorReactions,
            SaveManager saveManager,
            HighScoreTracker highScores,
            HighScoreRunListener highScoreListener,
            GameConfigLoader configLoader,
            ScreenManager screens,
            AudioManager audio)
        {
            EventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            Floor = floor ?? throw new ArgumentNullException(nameof(floor));
            TilemapView = tilemapView ?? throw new ArgumentNullException(nameof(tilemapView));
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            Equipment = equipment ?? throw new ArgumentNullException(nameof(equipment));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            LootDirector = lootDirector ?? throw new ArgumentNullException(nameof(lootDirector));
            FloorReactions = floorReactions ?? throw new ArgumentNullException(nameof(floorReactions));
            SaveManager = saveManager ?? throw new ArgumentNullException(nameof(saveManager));
            HighScores = highScores ?? throw new ArgumentNullException(nameof(highScores));
            HighScoreListener = highScoreListener ?? throw new ArgumentNullException(nameof(highScoreListener));
            ConfigLoader = configLoader ?? throw new ArgumentNullException(nameof(configLoader));
            Screens = screens ?? throw new ArgumentNullException(nameof(screens));
            Audio = audio ?? throw new ArgumentNullException(nameof(audio));
        }

        /// <summary>
        /// Advances time-based world mechanics (e.g. Solidify Basalt -> Lava revert timer).
        /// </summary>
        public void TickWorld(float deltaTime)
        {
            if (_disposed || deltaTime <= 0.0f) return;
            FloorReactions.Tick(deltaTime);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Audio.Dispose();
            Screens.Dispose();
            HighScoreListener.Dispose();
            TilemapView.Dispose();
            FloorReactions.Dispose();
            LootDirector.Dispose();
        }
    }

    /// <summary>
    /// Partial Composition Root (TV2 side: World, Loot, Storage, UI ScreenManager, Audio).
    /// Shares <c>partial class GameBootstrap</c> with TV1's <c>GameBootstrap.Combat.cs</c> with zero file conflicts.
    /// </summary>
    public partial class GameBootstrap
    {
        public WorldSessionContext CreateWorldSession(
            RoguePlayer player,
            ISaveStorage storage,
            IAudioOutput audioOutput,
            int dungeonSeed = 42,
            int floorNumber = 1,
            string biome = "Crypt",
            IGameEventBus sharedEventBus = null,
            ISaveSerializer serializer = null,
            IReadOnlyList<LevelDefinition> levels = null,
            IEnumerable<ShopOffer> shopOffers = null)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            if (storage == null) throw new ArgumentNullException(nameof(storage));
            if (audioOutput == null) throw new ArgumentNullException(nameof(audioOutput));

            IGameEventBus eventBus = sharedEventBus ?? new GameEventBus();
            ISaveSerializer activeSerializer = serializer ?? new JsonSaveSerializer();

            var configLoader = new GameConfigLoader(storage, activeSerializer);
            GameConfig config = configLoader.LoadOrDefault();

            var random = new Random(dungeonSeed);
            var generator = new DungeonGenerator(random);
            Floor floor = generator.Generate(floorNumber, config.DefaultFloorWidth, config.DefaultFloorHeight);
            var tilemapView = new TilemapView(floor, biome, eventBus);
            var floorReactions = new FloorReactionListener(floor, eventBus);

            var inventory = new Inventory(config.InventoryCapacity, eventBus);
            var equipment = new EquipmentSlots();
            var wallet = new Wallet(0, eventBus);

            var lootTable = new List<LootTableEntry>
            {
                new LootTableEntry(LootCategory.HealthPotion, 40),
                new LootTableEntry(LootCategory.ManaPotion, 25),
                new LootTableEntry(LootCategory.Weapon, 20),
                new LootTableEntry(LootCategory.Armor, 15)
            };
            var lootRoller = new LootRoller(lootTable, random);
            var lootDirector = new LootDirector(
                eventBus,
                lootRoller,
                new StandardEnemyLootFactory(),
                new BossChestLootFactory(),
                random);
            lootDirector.SetFloor(floorNumber);

            var saveManager = new SaveManager(storage, activeSerializer);
            var highScores = new HighScoreTracker(storage, activeSerializer);
            var highScoreListener = new HighScoreRunListener(eventBus, highScores, player.Name);

            var shop = new ShopSystem(shopOffers ?? Array.Empty<ShopOffer>(), eventBus);
            var screens = new ScreenManager(eventBus);
            screens.Register(new MainMenuScreen(saveManager));
            screens.Register(new LevelSelectScreen(levels ?? Array.Empty<LevelDefinition>()));
            screens.Register(new PlayingScreen());
            screens.Register(new PauseScreen());
            screens.Register(new InventoryScreen(player, equipment, inventory));
            screens.Register(new ShopScreen(shop, wallet, inventory));
            screens.Register(new HighScoreScreen(highScores));
            screens.Register(new RunSummaryScreen(ScreenId.Victory, "Victory"));
            screens.Register(new RunSummaryScreen(ScreenId.GameOver, "Game Over"));
            screens.SwitchTo(ScreenId.MainMenu);

            var audio = new AudioManager(audioOutput, configLoader, eventBus);
            audio.PlayBiomeBgm(biome);

            return new WorldSessionContext(
                eventBus,
                floor,
                tilemapView,
                inventory,
                equipment,
                wallet,
                lootDirector,
                floorReactions,
                saveManager,
                highScores,
                highScoreListener,
                configLoader,
                screens,
                audio);
        }
    }
}
